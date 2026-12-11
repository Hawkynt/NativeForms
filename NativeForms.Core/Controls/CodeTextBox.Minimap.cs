using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

// The minimap: a strip at the right edge drawing every line as coloured blocks, scaled to fit, with the
// viewport rectangle (click to jump, drag to scroll) and ticks for markers (diagnostics, find hits). The
// blocks live in an off-screen bitmap redrawn per changed line, not per frame.
public partial class CodeTextBox {
  // Geometry in 96-dpi logical pixels.
  private const int _MinimapWidth = 90, _MinimapLine = 2, _MinimapTick = 4;

  /// <summary>The minimap's bitmap and what it shows, created when the minimap is first painted.</summary>
  private sealed class MinimapState {
    public IBitmapSurface? Surface;
    public Size Size;
    public int LineCount = -1;
    public double Scale;          // device pixels per document line
    public int DirtyFrom = int.MaxValue, DirtyTo = -1; // lines to redraw, inclusive
    public bool Dragging;
    public int DragOffset;        // pointer y minus the viewport's top when the drag started
    public readonly List<int> Redrawn = []; // the lines the last paint redrew
  }

  private MinimapState? _minimapState;

  /// <summary>Whether the minimap strip is shown at the right edge. Default <see langword="false"/>.</summary>
  public bool ShowMinimap {
    get => _minimapState is not null;
    set {
      if (value == this.ShowMinimap)
        return;

      if (value)
        _minimapState = new();
      else
        this.DisposeMinimap();

      this.Invalidate();
    }
  }

  /// <summary>The lines the minimap redrew during the last paint (test hook).</summary>
  internal IReadOnlyList<int> MinimapRedrawnForTest => _minimapState?.Redrawn ?? [];

  private int MinimapWidth => _minimapState is null ? 0 : Math.Min(this.LogicalToDevice(_MinimapWidth), Math.Max(0, this.Width / 3));

  private Rectangle MinimapBounds => new(this.Width - 1 - this.MinimapWidth, 1, this.MinimapWidth, Math.Max(1, this.Height - 2));

  /// <summary>An edit changed lines [<paramref name="from"/>, <paramref name="to"/>] (after the edit).</summary>
  private void MinimapLinesChanged(int from, int to) {
    if (_minimapState is not { } state)
      return;

    state.DirtyFrom = Math.Min(state.DirtyFrom, from);
    state.DirtyTo = Math.Max(state.DirtyTo, to);
  }

  private void DisposeMinimap() {
    _minimapState?.Surface?.Dispose();
    _minimapState = null;
  }

  /// <summary>The y of a line's band, from the strip's top.</summary>
  private static int MinimapY(MinimapState state, int line) => (int)Math.Floor(line * state.Scale);

  /// <summary>Paints the strip: the line bitmap (refreshed where needed), marker ticks and the viewport.</summary>
  private void PaintMinimap(IGraphics g, ITheme theme) {
    if (_minimapState is not { } state || this.Backend is not { } backend)
      return;

    var bounds = this.MinimapBounds;
    if (bounds.Width <= 0)
      return;

    var redrawn = state.Redrawn;
    redrawn.Clear();
    var lineHeight = this.LogicalToDevice(_MinimapLine);
    var scale = Math.Min(lineHeight, bounds.Height / (double)_lines.Count);
    if (state.Surface is null || state.Size != bounds.Size || state.LineCount != _lines.Count || state.Scale != scale) {
      // A new size or a different line count moves every band: redraw it all.
      state.Surface?.Dispose();
      state.Surface = backend.CreateBitmapSurface(bounds.Width, bounds.Height, this.BackColor);
      state.Size = bounds.Size;
      state.LineCount = _lines.Count;
      state.Scale = scale;
      state.DirtyFrom = 0;
      state.DirtyTo = _lines.Count - 1;
    }

    if (state.DirtyTo >= state.DirtyFrom) {
      var surface = state.Surface.Graphics;
      var last = Math.Min(state.DirtyTo, _lines.Count - 1);
      for (var line = Math.Max(0, state.DirtyFrom); line <= last; ++line) {
        this.PaintMinimapLine(surface, state, line, bounds.Width);
        redrawn.Add(line);
      }

      state.DirtyFrom = int.MaxValue;
      state.DirtyTo = -1;
    }

    g.DrawImage(state.Surface, bounds);
    g.DrawLine(theme.Border, bounds.X - 1, bounds.Y, bounds.X - 1, bounds.Bottom - 1);

    // Ticks at the right edge for markers: diagnostics in their colour, find hits and the rest in the accent.
    if (_markerState?.Markers is { Count: > 0 } markers) {
      var tick = this.LogicalToDevice(_MinimapTick);
      var height = Math.Max(2, (int)Math.Ceiling(scale));
      var previousY = int.MinValue;
      foreach (var marker in markers) {
        var y = bounds.Y + MinimapY(state, this.PositionOf(marker.StartOffset).Line);
        if (y == previousY)
          continue;

        previousY = y;
        var color = marker.Kind == TextMarkerKind.Squiggle
            ? (marker.Color.IsEmpty ? Color.FromArgb(0xE5, 0x14, 0x00) : marker.Color)
            : (marker.Color.IsEmpty ? theme.Accent : marker.Color);
        g.FillRectangle(color, new Rectangle(bounds.Right - tick, y, tick, height));
      }
    }

    // The viewport: the visible lines, outlined over a faint wash.
    var (top, bottom) = this.MinimapViewport(state);
    var view = new Rectangle(bounds.X, bounds.Y + top, bounds.Width - 1, Math.Max(2, bottom - top));
    g.FillRectangle(Color.FromArgb(0x30, theme.ControlText), view);
    g.DrawRectangle(theme.Border, view);
  }

  /// <summary>The viewport's top and bottom in strip pixels.</summary>
  private (int Top, int Bottom) MinimapViewport(MinimapState state) {
    var end = this.LastLineOfRows(this.TopRow, this.VisibleLines);
    return (MinimapY(state, _topLine), MinimapY(state, end));
  }

  /// <summary>Redraws one line's band: its background, then a block per token run, one pixel per column.</summary>
  private void PaintMinimapLine(IGraphics g, MinimapState state, int line, int width) {
    var y = MinimapY(state, line);
    var height = Math.Max(1, MinimapY(state, line + 1) - y);
    g.FillRectangle(this.BackColor, new Rectangle(0, y, width, height));
    var text = _lines[line];
    if (text.Length == 0)
      return;

    var column = Math.Max(1, this.LogicalToDevice(1));
    var tokens = this.TokensFor(line);
    var plain = this.ForeColor;
    var tokenIndex = 0;
    var runStart = -1;
    var runColor = Color.Empty;
    for (var col = 0; col <= text.Length; ++col) {
      Color color;
      if (col == text.Length || char.IsWhiteSpace(text[col]))
        color = Color.Empty;
      else {
        color = plain;
        if (tokens is not null) {
          while (tokenIndex < tokens.Count && tokens[tokenIndex].Start + tokens[tokenIndex].Length <= col)
            ++tokenIndex;

          if (tokenIndex < tokens.Count && tokens[tokenIndex].Start <= col) {
            var token = tokens[tokenIndex];
            color = token.Color.IsEmpty ? this.ColorFor(token.Kind) : token.Color;
          }
        }
      }

      if (color == runColor)
        continue;

      if (runStart >= 0 && !runColor.IsEmpty && runStart * column < width)
        g.FillRectangle(Blend(runColor, this.BackColor, 0.75), new Rectangle(runStart * column, y, Math.Min(width - (runStart * column), (col - runStart) * column), height));

      runStart = col;
      runColor = color;
    }
  }

  /// <summary>A press in the strip: jumps so the line under the pointer is centred, and starts a viewport drag.
  /// <see langword="true"/> when the press was in the strip.</summary>
  private bool HandleMinimapPress(MouseEventArgs e) {
    if (_minimapState is not { Scale: > 0 } state || !this.MinimapBounds.Contains(e.Location) || e.Button != MouseButtons.Left)
      return false;

    var y = e.Y - this.MinimapBounds.Y;
    var (top, bottom) = this.MinimapViewport(state);
    if (y < top || y >= bottom) {
      this.ScrollMinimapTo(state, y, centre: true);
      (top, _) = this.MinimapViewport(state);
    }

    state.Dragging = true;
    state.DragOffset = y - top;
    this.Invalidate();
    return true;
  }

  /// <summary>A drag of the viewport scrolls with the pointer; <see langword="true"/> while one is going on.</summary>
  private bool HandleMinimapDrag(MouseEventArgs e) {
    if (_minimapState is not { Dragging: true } state)
      return false;

    this.ScrollMinimapTo(state, e.Y - this.MinimapBounds.Y - state.DragOffset, centre: false);
    this.Invalidate();
    return true;
  }

  private void EndMinimapDrag() {
    if (_minimapState is { } state)
      state.Dragging = false;
  }

  /// <summary>Scrolls so the line at strip y is the top line (or centred in the view).</summary>
  private void ScrollMinimapTo(MinimapState state, int y, bool centre) {
    var line = Math.Clamp((int)(y / state.Scale), 0, _lines.Count - 1);
    var top = centre ? this.AdvanceRows(this.RowAt(line, 0), -(this.VisibleLines / 2)) : this.RowAt(line, 0);
    var lastLine = _lines.Count - 1;
    var maxTop = this.AdvanceRows(this.RowAt(lastLine, _lines[lastLine].Length), 1 - this.VisibleLines);
    this.SetTop(this.RowsBetween(maxTop, top, 1) > 0 ? maxTop : top);
  }
}
