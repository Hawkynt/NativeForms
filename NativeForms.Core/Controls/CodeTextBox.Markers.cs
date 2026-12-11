using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Text;

namespace Hawkynt.NativeForms;

// Text markers (squiggles, highlights, borders), gutter markers and the hover tooltip.
public partial class CodeTextBox {
  /// <summary>The pointer must rest this long before <see cref="MouseHoverOffset"/> and a marker tooltip, in milliseconds.</summary>
  private const int _HoverDelay = 500;

  /// <summary>How far the pointer may drift, in pixels, before a shown hover tooltip closes.</summary>
  private const int _HoverSlop = 4;

  /// <summary>Everything markers and hovering need, created on first use so an editor without them
  /// pays one reference.</summary>
  private sealed class MarkerState {
    public TextSegmentCollection<TextMarker>? Markers;
    public TextSegmentCollection<GutterMarker>? GutterMarkers;
    public readonly List<TextMarker> Visible = [];        // the markers on screen, refilled per paint
    public readonly List<GutterMarker> LineGlyphs = [];   // one line's gutter markers, refilled per line
    public readonly List<TextMarker> Swallowed = [];      // markers an edit removed all text of
    public bool ShowMargin;

    public Timer? HoverTimer;
    public Point HoverPoint;
    public bool Hovering;               // the pointer is over the editor and has not left
    public IPopupPeer? TipPopup;
    public string TipText = string.Empty;
    public bool TipShown;
    public Point TipAnchor;

    /// <summary>Markers painted by the last paint — for the visible-only test.</summary>
    public int PaintedForTest;
  }

  private MarkerState? _markerState;
  private EventHandler<CodeHoverEventArgs>? _mouseHoverOffset;

  private MarkerState Markers_ => _markerState ??= new();

  /// <summary>
  /// Whether the marker margin — the glyph column left of the line numbers — is always shown. It also
  /// shows, without this, while any <see cref="GutterMarkers"/> exist. Defaults to <see langword="false"/>.
  /// </summary>
  public bool ShowMarkerMargin {
    get => _markerState?.ShowMargin ?? false;
    set {
      if (this.ShowMarkerMargin == value)
        return;

      this.Markers_.ShowMargin = value;
      this.Invalidate();
    }
  }

  /// <summary>The text markers, in start order.</summary>
  public IReadOnlyCollection<TextMarker> Markers => (IReadOnlyCollection<TextMarker>?)_markerState?.Markers ?? [];

  /// <summary>The gutter markers, in line order.</summary>
  public IReadOnlyCollection<GutterMarker> GutterMarkers => (IReadOnlyCollection<GutterMarker>?)_markerState?.GutterMarkers ?? [];

  /// <summary>Raised when a line's cell in the marker margin is clicked — toggle a breakpoint here.</summary>
  public event EventHandler<GutterMarkerClickEventArgs>? GutterMarkerClick;

  /// <summary>Raised when the pointer has rested on the text for the hover delay. Show own content with
  /// <see cref="ShowToolTip(string)"/>; otherwise the tooltips of the markers under the pointer show.</summary>
  public event EventHandler<CodeHoverEventArgs>? MouseHoverOffset {
    add => _mouseHoverOffset += value;
    remove => _mouseHoverOffset -= value;
  }

  /// <summary>Adds a marker over <paramref name="length"/> characters from <paramref name="startOffset"/>,
  /// both clamped to the document, and returns it.</summary>
  public TextMarker AddMarker(int startOffset, int length, TextMarkerKind kind = TextMarkerKind.Squiggle) {
    var total = this.TextLength;
    startOffset = Math.Clamp(startOffset, 0, total);
    var marker = new TextMarker(startOffset, Math.Clamp(length, 0, total - startOffset), kind);
    this.AddMarker(marker);
    return marker;
  }

  /// <summary>Adds a detached marker; from now on it follows edits.</summary>
  /// <exception cref="ArgumentException">The marker already belongs to an editor.</exception>
  public void AddMarker(TextMarker marker) {
    ArgumentNullException.ThrowIfNull(marker);
    if (marker.IsAttached)
      throw new ArgumentException("The marker already belongs to an editor.", nameof(marker));

    (this.Markers_.Markers ??= new()).Add(marker);
    marker._box = this;
    this.Invalidate();
  }

  /// <summary>Removes a marker; <see langword="true"/> when it was this editor's.</summary>
  public bool RemoveMarker(TextMarker marker) {
    if (marker is null || _markerState?.Markers is not { } markers || !markers.Remove(marker))
      return false;

    marker._box = null;
    this.Invalidate();
    return true;
  }

  /// <summary>Removes every marker <paramref name="match"/> accepts and returns how many went.</summary>
  public int RemoveMarkers(Predicate<TextMarker> match) {
    ArgumentNullException.ThrowIfNull(match);
    if (_markerState?.Markers is not { Count: > 0 } markers)
      return 0;

    var doomed = new List<TextMarker>();
    foreach (var marker in markers)
      if (match(marker))
        doomed.Add(marker);

    foreach (var marker in doomed)
      this.RemoveMarker(marker);

    return doomed.Count;
  }

  /// <summary>Removes every marker.</summary>
  public void ClearMarkers() => this.RemoveMarkers(static _ => true);

  /// <summary>The markers whose range contains <paramref name="offset"/> (start ≤ offset ≤ end), in start order.</summary>
  public IReadOnlyList<TextMarker> GetMarkersAt(int offset)
      => _markerState?.Markers is { } markers ? markers.FindSegmentsContaining(offset) : [];

  /// <summary>Adds a glyph beside <paramref name="line"/> (clamped to the document) and returns it.</summary>
  public GutterMarker AddGutterMarker(int line, GutterMarkerKind kind) {
    var marker = new GutterMarker(Math.Clamp(line, 0, _lines.Count - 1), kind);
    this.AddGutterMarker(marker);
    return marker;
  }

  /// <summary>Adds a detached gutter marker at its requested line (clamped); from now on it stays with that line.</summary>
  /// <exception cref="ArgumentException">The marker already belongs to an editor.</exception>
  public void AddGutterMarker(GutterMarker marker) {
    ArgumentNullException.ThrowIfNull(marker);
    if (marker.IsAttached)
      throw new ArgumentException("The marker already belongs to an editor.", nameof(marker));

    marker.StartOffset = this.OffsetOf(Math.Clamp(marker.RequestedLine, 0, _lines.Count - 1), 0);
    (this.Markers_.GutterMarkers ??= new()).Add(marker);
    marker._box = this;
    this.Invalidate();
  }

  /// <summary>Removes a gutter marker; <see langword="true"/> when it was this editor's.</summary>
  public bool RemoveGutterMarker(GutterMarker marker) {
    if (marker is null || _markerState?.GutterMarkers is not { } markers || !markers.Remove(marker))
      return false;

    marker._box = null;
    this.Invalidate();
    return true;
  }

  /// <summary>Removes every gutter marker <paramref name="match"/> accepts and returns how many went.</summary>
  public int RemoveGutterMarkers(Predicate<GutterMarker> match) {
    ArgumentNullException.ThrowIfNull(match);
    if (_markerState?.GutterMarkers is not { Count: > 0 } markers)
      return 0;

    var doomed = new List<GutterMarker>();
    foreach (var marker in markers)
      if (match(marker))
        doomed.Add(marker);

    foreach (var marker in doomed)
      this.RemoveGutterMarker(marker);

    return doomed.Count;
  }

  /// <summary>Removes every gutter marker.</summary>
  public void ClearGutterMarkers() => this.RemoveGutterMarkers(static _ => true);

  /// <summary>The gutter markers on <paramref name="line"/>, in the order they were placed.</summary>
  public IReadOnlyList<GutterMarker> GetGutterMarkers(int line) {
    if (line < 0 || line >= _lines.Count || _markerState?.GutterMarkers is not { } markers)
      return [];

    var result = new List<GutterMarker>();
    markers.FindOverlappingSegments(this.OffsetOf(line, 0), _lines[line].Length, result);
    return result;
  }

  /// <summary>The offset of the character boundary nearest to a client point, clamped to the document.</summary>
  public int GetCharIndexFromPosition(Point point) {
    this.CaretFromPoint(point.X, point.Y, out var line, out var col);
    return this.OffsetOf(line, col);
  }

  /// <summary>Shows <paramref name="text"/> in a tooltip below the pointer when it rests on the editor,
  /// else below the caret — call it from <see cref="MouseHoverOffset"/>. It closes when the pointer
  /// moves on, leaves, or a key is pressed.</summary>
  public void ShowToolTip(string text) {
    if (string.IsNullOrEmpty(text) || this.Backend is not { } backend) {
      this.HideToolTip();
      return;
    }

    var state = this.Markers_;
    var anchor = state.Hovering ? state.HoverPoint : new Point(this.CaretBounds.Left, this.CaretBounds.Top);
    var popup = state.TipPopup ??= this.CreateTipPopup(backend);
    state.TipText = text;
    state.TipAnchor = anchor;
    state.TipShown = true;
    popup.ShowAt(this.PointToScreen(new Point(anchor.X, anchor.Y + this.LogicalToDevice(ToolTip.CursorOffset))), ToolTip.MeasureTip(backend, text));
    popup.InvalidateAll();
  }

  /// <summary>Closes the hover tooltip, if one is up.</summary>
  public void HideToolTip() {
    this.HideQuickInfo();
    if (_markerState is not { TipShown: true } state)
      return;

    state.TipShown = false;
    state.TipPopup?.Hide();
  }

  /// <summary>The text of the hover tooltip while it is up — for headless tests.</summary>
  internal string? ToolTipShownForTest => _markerState is { TipShown: true } state ? state.TipText : null;

  /// <summary>How many markers the last paint drew — for headless tests.</summary>
  internal int MarkersPaintedForTest => _markerState?.PaintedForTest ?? 0;

  /// <summary>The marker collection — for the complexity tests.</summary>
  internal TextSegmentCollection<TextMarker>? MarkerTreeForTest => _markerState?.Markers;

  private IPopupPeer CreateTipPopup(IPlatformBackend backend) {
    var popup = backend.CreatePopup(this.OwnerWindowPeer);
    popup.LightDismiss = false; // passive: the next click must reach the editor, not close the tip
    popup.Paint += (_, e) => ToolTip.PaintTip(e.Graphics, this.Theme, _markerState?.TipText ?? string.Empty);
    popup.Dismissed += (_, _) => { if (_markerState is { } s) s.TipShown = false; };
    return popup;
  }

  // --- Layout ----------------------------------------------------------------------------------

  /// <summary>The marker margin's width: one line height when shown (also for the lightbulb of <see cref="CodeActionsSource"/>), else 0.</summary>
  private int MarkerMarginWidth
      => (_markerState is { } state && (state.ShowMargin || state.GutterMarkers is { Count: > 0 })) || this.CodeActionsSource is not null ? this.LineHeight : 0;

  // --- Edits -----------------------------------------------------------------------------------

  /// <summary>Whether anything holds offsets that edits must move — so an editor without markers or
  /// semantic ranges skips the offset arithmetic.</summary>
  private bool TracksOffsets => _markerState is not null || _foldState is not null || _asyncState?.SemanticRanges is not null;

  /// <summary>Moves the markers for an edit that replaced <paramref name="removed"/> characters at
  /// <paramref name="offset"/> with <paramref name="inserted"/>, dropping the
  /// <see cref="TextMarkerTrackingMode.Remove"/> ones whose text went entirely.</summary>
  private void UpdateMarkers(int offset, int removed, int inserted) {
    _asyncState?.SemanticRanges?.UpdateOffsets(offset, removed, inserted);
    this.ScheduleFindRefresh();
    if (_markerState is not { } state)
      return;

    state.GutterMarkers?.UpdateOffsets(offset, removed, inserted);
    if (state.Markers is not { } markers)
      return;

    var swallowed = state.Swallowed;
    swallowed.Clear();
    markers.UpdateOffsets(offset, removed, inserted, swallowed);
    foreach (var marker in swallowed)
      if (marker.TrackingMode == TextMarkerTrackingMode.Remove && markers.Remove(marker))
        marker._box = null;

    swallowed.Clear();
  }

  // --- Painting --------------------------------------------------------------------------------

  /// <summary>Collects the markers overlapping the visible lines into the reused list.</summary>
  private void CollectVisibleMarkers(int firstLine, int lastLineExclusive) {
    if (_markerState is not { } state)
      return;

    state.Visible.Clear();
    state.PaintedForTest = 0;
    if (state.Markers is not { Count: > 0 } markers || firstLine >= lastLineExclusive)
      return;

    var start = this.OffsetOf(firstLine, 0);
    var end = this.OffsetOf(lastLineExclusive - 1, _lines[lastLineExclusive - 1].Length);
    markers.FindOverlappingSegments(start, end - start, state.Visible);
  }

  /// <summary>Paints one line's markers of either the background layer (under the selection) or the
  /// line layer (squiggles, underlines, strikethroughs and borders, over the selection and text).</summary>
  private void PaintMarkers(IGraphics g, int lineIndex, int lineStart, int from, int to, int x0, int y, int lineHeight, bool background) {
    if (_markerState is not { Visible.Count: > 0 } state)
      return;

    var text = _lines[lineIndex];
    var pieceStart = lineStart + from;
    var pieceEnd = lineStart + to;
    foreach (var marker in state.Visible) {
      if ((marker.Kind == TextMarkerKind.Background) != background)
        continue;

      var start = marker.StartOffset;
      var end = start + marker.Length;
      if (end < pieceStart || start > pieceEnd || (marker.Length > 0 && (end == pieceStart || start == pieceEnd)))
        continue;

      var x1 = this.ColumnX(text, from, Math.Max(start, pieceStart) - lineStart, x0);
      var x2 = this.ColumnX(text, from, Math.Min(end, pieceEnd) - lineStart, x0);
      if (x2 <= x1)
        x2 = x1 + Math.Max(2, this.CharWidth / 2); // an empty marker still shows as a sliver

      ++state.PaintedForTest;
      this.PaintMarker(g, marker, x1, x2, y, lineHeight);
    }
  }

  private void PaintMarker(IGraphics g, TextMarker marker, int x1, int x2, int y, int lineHeight) {
    var theme = this.Theme;
    switch (marker.Kind) {
      case TextMarkerKind.Background:
        g.FillRectangle(marker.Color.IsEmpty ? Blend(theme.Accent, this.BackColor, 0.25) : marker.Color, new Rectangle(x1, y, x2 - x1, lineHeight));
        break;
      case TextMarkerKind.Border:
        g.DrawRectangle(marker.Color.IsEmpty ? theme.Accent : marker.Color, new Rectangle(x1, y, x2 - x1, lineHeight - 1));
        break;
      case TextMarkerKind.Underline:
        g.DrawLine(marker.Color.IsEmpty ? theme.Accent : marker.Color, x1, y + lineHeight - 1, x2, y + lineHeight - 1);
        break;
      case TextMarkerKind.Strikethrough:
        g.DrawLine(marker.Color.IsEmpty ? theme.ControlText : marker.Color, x1, y + (lineHeight / 2), x2, y + (lineHeight / 2));
        break;
      default:
        this.PaintSquiggle(g, marker.Color.IsEmpty ? GlyphRenderer.Warning : marker.Color, x1, x2, y + lineHeight - 1);
        break;
    }
  }

  /// <summary>A zig-zag wave along the line's bottom, built in stack chunks so it allocates nothing.</summary>
  private void PaintSquiggle(IGraphics g, Color color, int x1, int x2, int bottom) {
    var step = Math.Max(2, this.LogicalToDevice(2));
    Span<Point> points = stackalloc Point[64];
    var count = 0;
    for (int x = x1, i = 0; ; x += step, ++i) {
      var px = Math.Min(x, x2);
      points[count++] = new Point(px, (i & 1) == 0 ? bottom : bottom - step);
      if (px >= x2)
        break;

      if (count == points.Length) {
        g.DrawPolyline(color, points);
        points[0] = points[^1]; // the next chunk starts where this one ended
        count = 1;
      }
    }

    if (count >= 2)
      g.DrawPolyline(color, points[..count]);
  }

  /// <summary>Paints one line's gutter glyphs into the marker margin cell at <paramref name="y"/>.</summary>
  private void PaintGutterMarkers(IGraphics g, int lineIndex, int lineStart, int y, int marginWidth, int lineHeight) {
    if (_markerState?.GutterMarkers is not { Count: > 0 } markers)
      return;

    var glyphs = _markerState.LineGlyphs;
    glyphs.Clear();
    markers.FindOverlappingSegments(lineStart, _lines[lineIndex].Length, glyphs);

    // Back to front: a breakpoint dot under a bookmark under a diagnostic, the change bar at the edge.
    for (var kind = GutterMarkerKind.ChangedLine; kind >= GutterMarkerKind.Error; --kind)
      foreach (var marker in glyphs)
        if (marker.Kind == kind)
          this.PaintGutterGlyph(g, marker, new Rectangle(0, y, marginWidth, lineHeight));

    glyphs.Clear();
  }

  private void PaintGutterGlyph(IGraphics g, GutterMarker marker, Rectangle cell) {
    var size = Math.Max(6, cell.Height - 4);
    var glyph = new Rectangle(cell.X + ((cell.Width - size) / 2), cell.Y + ((cell.Height - size) / 2), size, size);
    var color = marker.Color;
    switch (marker.Kind) {
      case GutterMarkerKind.Breakpoint:
        g.FillEllipse(color.IsEmpty ? Color.FromArgb(0xE5, 0x14, 0x00) : color, glyph);
        break;
      case GutterMarkerKind.Bookmark: {
        var inset = size / 4;
        var tab = Rectangle.Inflate(glyph, -inset, 0);
        Span<Point> flag = [
          new(tab.Left, tab.Top), new(tab.Right, tab.Top), new(tab.Right, tab.Bottom),
          new(tab.Left + (tab.Width / 2), tab.Bottom - (tab.Width / 2)), new(tab.Left, tab.Bottom),
        ];
        g.FillPolygon(color.IsEmpty ? Color.FromArgb(0x1E, 0x6F, 0xD9) : color, flag);
        break;
      }
      case GutterMarkerKind.Error:
        g.FillEllipse(color.IsEmpty ? GlyphRenderer.Warning : color, glyph);
        DrawCross(g, Rectangle.Inflate(glyph, -size / 4 - 1, -size / 4 - 1));
        break;
      case GutterMarkerKind.Warning: {
        Span<Point> triangle = [new(glyph.Left + (glyph.Width / 2), glyph.Top), new(glyph.Right, glyph.Bottom), new(glyph.Left, glyph.Bottom)];
        g.FillPolygon(color.IsEmpty ? Color.FromArgb(0xE8, 0x8A, 0x00) : color, triangle);
        var mid = glyph.Left + (glyph.Width / 2);
        g.DrawLine(Color.White, mid, glyph.Top + (size / 3), mid, glyph.Bottom - (size / 3));
        g.DrawLine(Color.White, mid, glyph.Bottom - 2, mid, glyph.Bottom - 1);
        break;
      }
      case GutterMarkerKind.Information: {
        g.FillEllipse(color.IsEmpty ? Color.FromArgb(0x1E, 0x6F, 0xD9) : color, glyph);
        var mid = glyph.Left + (glyph.Width / 2);
        g.DrawLine(Color.White, mid, glyph.Top + 2, mid, glyph.Top + 3);
        g.DrawLine(Color.White, mid, glyph.Top + (size / 2) - 1, mid, glyph.Bottom - 2);
        break;
      }
      default: // ChangedLine: a bar at the margin's right edge
        var bar = Math.Max(2, this.LogicalToDevice(3));
        g.FillRectangle(color.IsEmpty ? Color.FromArgb(0x2E, 0x7D, 0x32) : color, new Rectangle(cell.Right - bar, cell.Y, bar, cell.Height));
        break;
    }
  }

  private static void DrawCross(IGraphics g, Rectangle r) {
    g.DrawLine(Color.White, r.Left, r.Top, r.Right, r.Bottom, 2);
    g.DrawLine(Color.White, r.Left, r.Bottom, r.Right, r.Top, 2);
  }

  // --- Input -----------------------------------------------------------------------------------

  /// <summary>A press in the marker margin raises <see cref="GutterMarkerClick"/>; <see langword="true"/> when it was there.</summary>
  private bool HandleMarginPress(MouseEventArgs e) {
    var margin = this.MarkerMarginWidth;
    if (margin == 0 || e.X >= margin)
      return false;

    var line = this.RowLineAt(e.Y);
    if (line < 0)
      return true;

    this.GutterMarkerClick?.Invoke(this, new GutterMarkerClickEventArgs(line, this.GetGutterMarkers(line), e.Button));
    return true;
  }

  /// <summary>Restarts the hover delay as the pointer moves over the editor; a shown tip closes once
  /// the pointer drifts away from where it opened.</summary>
  private void TrackHover(Point point) {
    if (_markerState is null && _mouseHoverOffset is null && this.HoverSource is null && this.QuickInfoSource is null && _foldState is null)
      return;

    var state = this.Markers_;
    if (state.TipShown && (Math.Abs(point.X - state.TipAnchor.X) > _HoverSlop || Math.Abs(point.Y - state.TipAnchor.Y) > _HoverSlop))
      this.HideToolTip();

    if (state.Hovering && state.HoverPoint == point)
      return;

    state.Hovering = true;
    state.HoverPoint = point;
    this.CancelHoverRequest();
    if (state.TipShown || this.Backend is not { } backend)
      return;

    var timer = state.HoverTimer;
    if (timer is null) {
      state.HoverTimer = timer = new Timer(backend) { Interval = _HoverDelay };
      timer.Tick += this.OnHoverTick;
    }

    timer.Stop();
    timer.Start();
  }

  /// <summary>Ends hovering: the pointer left, clicked, scrolled or a key was pressed.</summary>
  private void EndHover(bool left) {
    if (_markerState is not { } state)
      return;

    state.HoverTimer?.Stop();
    this.CancelHoverRequest();
    if (left)
      state.Hovering = false;

    this.HideToolTip();
  }

  /// <summary>The pointer rested: over the margin, shows the line's gutter marker tips; over text,
  /// raises <see cref="MouseHoverOffset"/> and then, unless handled, shows the markers' tips.</summary>
  private void OnHoverTick(object? sender, EventArgs e) {
    var state = this.Markers_;
    state.HoverTimer?.Stop();
    if (!state.Hovering)
      return;

    var point = state.HoverPoint;
    if (this.RowAtY(point.Y) is not { } row)
      return;

    var line = row.Line;

    if (point.X < this.MarkerMarginWidth) {
      this.ShowJoinedTips(this.GetGutterMarkers(line), static m => m.ToolTipText);
      return;
    }

    if (point.X < this.TextLeft)
      return;

    var inside = this.PositionInRow(row, point.X, nearest: false, out var hitLine, out var hitCol, out var placeholder);
    if (placeholder is not null) {
      if (inside && this.PlaceholderTip(placeholder) is { Length: > 0 } folded)
        this.ShowToolTip(folded);

      return;
    }

    if (!inside)
      return;

    var offset = this.OffsetOf(hitLine, hitCol);

    var args = new CodeHoverEventArgs(offset, point);
    _mouseHoverOffset?.Invoke(this, args);
    if (args.Handled || state.TipShown)
      return;

    var hits = new List<TextMarker>();
    if (state.Markers is { } markers)
      foreach (var marker in markers.FindSegmentsContaining(offset))
        if (offset < marker.EndOffset || marker.Length == 0)
          hits.Add(marker);

    var tips = JoinTips(hits, static m => m.ToolTipText);
    if (!this.RequestQuickInfo(offset, point, tips) && !this.RequestHover(offset, point, tips) && tips is not null)
      this.ShowToolTip(tips);
  }

  private void ShowJoinedTips<T>(IReadOnlyList<T> markers, Func<T, string?> tipOf) {
    if (JoinTips(markers, tipOf) is { } tips)
      this.ShowToolTip(tips);
  }

  /// <summary>The distinct tooltips of some markers, one per line, or <see langword="null"/> when none has one.</summary>
  private static string? JoinTips<T>(IReadOnlyList<T> markers, Func<T, string?> tipOf) {
    var tips = new List<string>();
    foreach (var marker in markers)
      if (tipOf(marker) is { Length: > 0 } tip && !tips.Contains(tip))
        tips.Add(tip);

    return tips.Count == 0 ? null : string.Join('\n', tips);
  }

  /// <inheritdoc/>
  private protected override void OnUnrealized() {
    base.OnUnrealized();
    this.DisposeAsyncState();
    this.DisposeFoldState();
    this.DisposeFindState();
    this.DisposeInfoState();
    this.DisposeActionState();
    _minimapState?.Surface?.Dispose();
    if (_minimapState is { } minimap)
      minimap.Surface = null;
    if (_markerState is not { } state)
      return;

    state.HoverTimer?.Dispose();
    state.HoverTimer = null;
    state.TipPopup?.Dispose();
    state.TipPopup = null;
    state.TipShown = false;
  }
}
