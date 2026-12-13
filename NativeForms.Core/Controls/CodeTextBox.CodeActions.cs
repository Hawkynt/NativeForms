using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Text;

namespace Hawkynt.NativeForms;

// Code actions: an asynchronous source is asked (debounced) for the quick fixes and refactorings at the
// caret or selection; when it has any, a lightbulb shows in the marker margin on the caret line. Ctrl+.,
// Alt+Enter or a click on the lightbulb opens a menu grouped by kind, with nested actions as submenus and
// a diff preview beside the selected entry. Applying asks the action for its edits and makes them as one
// undo step; an answer that arrives after the text changed is discarded and the actions are asked for again.
public partial class CodeTextBox {
  private const int _CodeActionDelay = 300;
  // Popup geometry in 96-dpi logical pixels.
  private const int _ActionPad = 4, _ActionMinWidth = 160, _ActionMaxWidth = 480, _PreviewMaxWidth = 600, _PreviewGap = 2;
  private const int _PreviewMaxLines = 20;

  /// <summary>One line of a diff preview: <c>'-'</c> removed, <c>'+'</c> added, <c>' '</c> context.</summary>
  private readonly record struct PreviewLine(char Sign, string Text);

  /// <summary>The span the actions are asked for: the text version and the selection.</summary>
  private readonly record struct ActionSpan(int Version, int Start, int Length);

  private sealed class ActionState {
    public Timer? Debounce;
    public CancellationTokenSource? Query, Session, Apply;
    public ActionSpan Span = new(-1, -1, -1);     // the span last scheduled or asked for
    public bool Answered, OpenWhenAnswered;
    public TextSnapshot? Snapshot;                 // the text the answer's edits refer to
    public IReadOnlyList<CodeAction> Actions = [];
    public int Line;                               // the caret line the lightbulb shows on
    public int Queries;                            // requests made — for tests
    public IPopupPeer? Menu, Preview;
    public bool MenuShown, PreviewShown;
    public readonly List<IReadOnlyList<CodeAction>> Levels = []; // the open menu and its open submenus
    public List<CodeAction> Rows = [];
    public int Selected;
    public Point MenuLocation;
    public Size MenuSize, PreviewSize;
    public List<PreviewLine> PreviewLines = [];
    public CodeAction? PreviewFor;
    public readonly Dictionary<CodeAction, IReadOnlyList<TextEdit>?> Resolved = new(ReferenceEqualityComparer.Instance);
  }

  private ActionState? _actionState;

  private ActionState Actions_ => _actionState ??= new();

  /// <summary>
  /// An asynchronous provider of code actions for the caret or selection. Asked a moment after the caret,
  /// the selection or the text stops changing; when it answers with any, a lightbulb shows in the gutter
  /// on the caret line. Ctrl+., Alt+Enter or a click on the lightbulb lists them; Enter applies one.
  /// </summary>
  public Func<CodeActionsRequest, CancellationToken, ValueTask<IReadOnlyList<CodeAction>?>>? CodeActionsSource {
    get;
    set {
      if (field == value)
        return;

      field = value;
      if (_actionState is { } state) {
        this.HideCodeActions();
        Cancel(ref state.Query);
        state.Answered = false;
        state.Span = new(-1, -1, -1);
      }

      this.Invalidate();
    }
  }

  /// <summary>Whether the code-action menu is open.</summary>
  public bool CodeActionsVisible => _actionState?.MenuShown == true;

  /// <summary>Whether the lightbulb shows: actions exist for the caret's span.</summary>
  public bool LightbulbVisible
      => _actionState is { Answered: true, Actions.Count: > 0 } state && state.Span == this.CurrentActionSpan() && state.Line == _caretLine;

  /// <summary>The open menu level's titles, in display order — for headless tests.</summary>
  internal IReadOnlyList<string> CodeActionMenuForTest => _actionState is { MenuShown: true } state ? state.Rows.ConvertAll(a => a.Title) : [];

  /// <summary>How many times the source was asked — for headless tests.</summary>
  internal int CodeActionQueriesForTest => _actionState?.Queries ?? 0;

  /// <summary>The preview's lines with their signs, or <see langword="null"/> when it is hidden — for headless tests.</summary>
  internal IReadOnlyList<string>? CodeActionPreviewForTest
      => _actionState is { PreviewShown: true } state ? state.PreviewLines.ConvertAll(l => l.Sign + l.Text) : null;

  /// <summary>
  /// Opens the code-action menu at the caret: at once when the actions for the caret's span are known,
  /// else as soon as the source answers. Nothing opens when there are none or no source is set.
  /// </summary>
  public void ShowCodeActions() {
    if (this.ReadOnly)
      return;

    if (this.CodeActionsSource is null)
      return;

    var state = this.Actions_;
    var span = this.CurrentActionSpan();
    if (state.Span == span && state.Answered) {
      this.OpenCodeActionMenu();
      return;
    }

    state.Debounce?.Stop();
    state.Span = span;
    state.OpenWhenAnswered = true;
    this.RequestCodeActions();
  }

  /// <summary>Closes the code-action menu and its preview.</summary>
  public void HideCodeActions() {
    if (_actionState is not { } state)
      return;

    state.OpenWhenAnswered = false;
    Cancel(ref state.Session);
    state.Resolved.Clear();
    state.Levels.Clear();
    this.HideActionPreview();
    if (!state.MenuShown)
      return;

    state.MenuShown = false;
    state.Menu?.Hide();
  }

  private ActionSpan CurrentActionSpan() => new(_version, this.SelectionStart, this.SelectionLength);

  // --- Asking --------------------------------------------------------------------------------

  /// <summary>Called on every paint: when the caret, the selection or the text moved on since the last
  /// request, restarts the debounce after which the actions are asked for again.</summary>
  private void TrackCodeActionSpan() {
    if (this.CodeActionsSource is null || this.Backend is not { } backend)
      return;

    var state = this.Actions_;
    var span = this.CurrentActionSpan();
    if (state.Span == span)
      return;

    state.Span = span;
    state.Answered = false;
    Cancel(ref state.Query);
    var timer = state.Debounce;
    if (timer is null) {
      state.Debounce = timer = new Timer(backend) { Interval = _CodeActionDelay };
      timer.Tick += (_, _) => {
        timer.Stop();
        this.RequestCodeActions();
      };
    }

    timer.Stop();
    timer.Start();
  }

  private void RequestCodeActions() {
    if (this.CodeActionsSource is not { } source)
      return;

    var state = this.Actions_;
    var token = Renew(ref state.Query).Token;
    var span = this.CurrentActionSpan();
    state.Span = span;
    state.Answered = false;
    ++state.Queries;
    var request = new CodeActionsRequest(this.CurrentSnapshot, span.Start, span.Length);
    this.Await(Invoke(source, request, token), token, actions => this.DeliverCodeActions(request, span, actions));
  }

  /// <summary>Takes an answer that is still for the current span: shows the lightbulb, and the menu when it was asked for.</summary>
  private void DeliverCodeActions(CodeActionsRequest request, ActionSpan span, IReadOnlyList<CodeAction>? actions) {
    var state = this.Actions_;
    if (span != this.CurrentActionSpan() || state.Span != span)
      return;

    state.Answered = true;
    state.Snapshot = request.Snapshot;
    state.Actions = actions is null ? [] : [.. actions.Where(a => a is not null)];
    state.Line = _caretLine;
    this.Invalidate();
    if (state.OpenWhenAnswered) {
      state.OpenWhenAnswered = false;
      this.OpenCodeActionMenu();
    }
  }

  /// <summary>The text changed: the open menu's actions are stale, so it closes.</summary>
  private void CodeActionsTextChanged() {
    if (_actionState is not { } state)
      return;

    this.HideCodeActions();
    Cancel(ref state.Query);
    state.Answered = false;
  }

  // --- The menu ------------------------------------------------------------------------------

  private void OpenCodeActionMenu() {
    var state = this.Actions_;
    if (state.Actions.Count == 0 || this.Backend is not { } backend)
      return;

    this.HideCodeActions();
    Renew(ref state.Session);
    state.Levels.Add(state.Actions);
    var caret = this.CaretBounds;
    state.MenuLocation = this.PointToScreen(new Point(caret.X, caret.Bottom));
    this.PresentActionLevel(backend);
  }

  /// <summary>Lays out and shows the innermost open level, grouped by kind, with its first entry selected.</summary>
  private void PresentActionLevel(IPlatformBackend backend) {
    var state = this.Actions_;
    state.Rows = [.. state.Levels[^1].OrderBy(a => a.Kind)];
    state.Selected = 0;

    var lineHeight = this.LineHeight;
    var pad = this.LogicalToDevice(_ActionPad);
    var content = 0;
    foreach (var action in state.Rows)
      content = Math.Max(content, this.MeasureWidth(action.Title) + (action.Children.Count > 0 ? lineHeight : 0));

    var width = Math.Clamp(pad + lineHeight + pad + content + pad, this.LogicalToDevice(_ActionMinWidth), this.LogicalToDevice(_ActionMaxWidth));
    var size = new Size(width, state.Rows.Count * lineHeight);
    var menu = state.Menu ??= this.CreateActionMenu(backend);
    if (state.MenuShown) {
      menu.Resize(size);
    } else {
      menu.ShowAt(state.MenuLocation, size);
      state.MenuShown = true;
    }

    state.MenuSize = size;
    menu.InvalidateAll();
    this.UpdateActionPreview();
  }

  private IPopupPeer CreateActionMenu(IPlatformBackend backend) {
    var popup = backend.CreatePopup(this.OwnerWindowPeer);
    popup.Paint += (_, e) => this.PaintActionMenu(e.Graphics);
    popup.MouseMove += (_, e) => this.SelectAction(e.Y / this.LineHeight);
    popup.MouseDown += (_, e) => {
      this.SelectAction(e.Y / this.LineHeight);
      this.ActivateAction();
    };
    popup.KeyDown += (_, e) => this.OnActionMenuKeyDown(e);
    popup.KeyPress += (_, e) => {
      // Typing past the menu closes it and goes to the text.
      if (char.IsControl(e.KeyChar))
        return;

      this.HideCodeActions();
      this.OnKeyPress(e);
    };
    popup.Dismissed += (_, _) => {
      if (_actionState is { } state)
        state.MenuShown = false;

      this.HideCodeActions();
    };
    return popup;
  }

  private void SelectAction(int index) {
    var state = this.Actions_;
    if (index < 0 || index >= state.Rows.Count || index == state.Selected)
      return;

    state.Selected = index;
    state.Menu?.InvalidateAll();
    this.UpdateActionPreview();
  }

  private void OnActionMenuKeyDown(KeyEventArgs e) {
    var state = this.Actions_;
    var count = state.Rows.Count;
    switch (e.KeyCode) {
      case Keys.Down when count > 0: this.SelectAction((state.Selected + 1) % count); break;
      case Keys.Up when count > 0: this.SelectAction((state.Selected + count - 1) % count); break;
      case Keys.Home: this.SelectAction(0); break;
      case Keys.End: this.SelectAction(count - 1); break;
      case Keys.Enter: this.ActivateAction(); break;
      case Keys.Right when state.Selected < count && state.Rows[state.Selected].Children.Count > 0: this.ActivateAction(); break;
      case Keys.Left or Keys.Back when state.Levels.Count > 1:
        state.Levels.RemoveAt(state.Levels.Count - 1);
        if (this.Backend is { } backend)
          this.PresentActionLevel(backend);
        break;
      case Keys.Escape:
        this.HideCodeActions();
        this.Focus();
        break;
      default: return;
    }

    e.Handled = true;
  }

  /// <summary>Opens the selected entry's submenu, or applies it.</summary>
  private void ActivateAction() {
    var state = this.Actions_;
    if (state.Selected < 0 || state.Selected >= state.Rows.Count)
      return;

    var action = state.Rows[state.Selected];
    if (action.Children.Count > 0) {
      state.Levels.Add(action.Children);
      if (this.Backend is { } backend)
        this.PresentActionLevel(backend);
      return;
    }

    var resolved = state.Resolved.TryGetValue(action, out var known) ? known : null;
    var hadResolved = resolved is not null;
    this.HideCodeActions();
    this.Focus();
    if (hadResolved) {
      this.ApplyAction(resolved, _version);
      return;
    }

    if (action.GetEdits is not { } getEdits)
      return;

    var version = _version;
    var token = Renew(ref state.Apply).Token;
    this.Await(Invoke(static (Func<CancellationToken, ValueTask<IReadOnlyList<TextEdit>?>> g, CancellationToken t) => g(t), getEdits, token),
        token, edits => this.ApplyAction(edits, version));
  }

  /// <summary>Makes an action's edits as one undo step — unless the text changed since the actions were
  /// asked for, in which case they are discarded and the actions are asked for again.</summary>
  private void ApplyAction(IReadOnlyList<TextEdit>? edits, int version) {
    var state = this.Actions_;
    if (version != _version || state.Snapshot?.Version != _version) {
      this.RequestCodeActions();
      return;
    }

    if (edits is not { Count: > 0 })
      return;

    try {
      this.ApplyEdits(edits);
    } catch (ArgumentException) {
      return; // overlapping or out-of-range edits from the host change nothing
    }

    this.EnsureCaretVisible();
    this.Invalidate();
  }

  // --- Preview -------------------------------------------------------------------------------

  /// <summary>Shows the preview of the selected entry: its own text, else a diff of its edits once known.</summary>
  private void UpdateActionPreview() {
    var state = this.Actions_;
    if (!state.MenuShown || state.Selected >= state.Rows.Count) {
      this.HideActionPreview();
      return;
    }

    var action = state.Rows[state.Selected];
    state.PreviewFor = action;
    if (action.Preview is { } text) {
      this.PresentActionPreview(ParsePreview(text));
      return;
    }

    if (action.Children.Count > 0 || action.GetEdits is not { } getEdits || state.Session is not { } session) {
      this.HideActionPreview();
      return;
    }

    if (state.Resolved.TryGetValue(action, out var known)) {
      this.ShowEditsPreview(known);
      return;
    }

    this.HideActionPreview();
    var token = session.Token;
    this.Await(Invoke(static (Func<CancellationToken, ValueTask<IReadOnlyList<TextEdit>?>> g, CancellationToken t) => g(t), getEdits, token), token, edits => {
      if (_actionState is not { } s || s.Snapshot?.Version != _version)
        return;

      s.Resolved[action] = edits;
      if (ReferenceEquals(s.PreviewFor, action) && s.MenuShown)
        this.ShowEditsPreview(edits);
    });
  }

  private void ShowEditsPreview(IReadOnlyList<TextEdit>? edits) {
    if (edits is not { Count: > 0 } || _actionState?.Snapshot is not { } snapshot) {
      this.HideActionPreview();
      return;
    }

    this.PresentActionPreview(DiffPreview(snapshot, edits));
  }

  private void PresentActionPreview(List<PreviewLine> lines) {
    var state = this.Actions_;
    if (lines.Count == 0 || this.Backend is not { } backend) {
      this.HideActionPreview();
      return;
    }

    var pad = this.LogicalToDevice(_ActionPad);
    var widest = 0;
    foreach (var line in lines)
      widest = Math.Max(widest, this.MeasureWidth(line.Sign + " " + line.Text));

    var size = new Size(Math.Min(widest + (2 * pad), this.LogicalToDevice(_PreviewMaxWidth)), (lines.Count * this.LineHeight) + (2 * pad));
    state.PreviewLines = lines;
    var popup = state.Preview;
    if (popup is null) {
      state.Preview = popup = backend.CreatePopup(this.OwnerWindowPeer);
      popup.LightDismiss = false; // passive: the menu keeps the keyboard and the pointer
      popup.Paint += (_, e) => this.PaintActionPreview(e.Graphics);
    }

    var location = new Point(state.MenuLocation.X + state.MenuSize.Width + this.LogicalToDevice(_PreviewGap), state.MenuLocation.Y);
    if (state.PreviewShown && state.PreviewSize == size) {
      popup.InvalidateAll();
      return;
    }

    if (state.PreviewShown)
      popup.Hide();

    state.PreviewSize = size;
    popup.ShowAt(location, size);
    state.PreviewShown = true;
    popup.InvalidateAll();
  }

  private void HideActionPreview() {
    if (_actionState is not { PreviewShown: true } state)
      return;

    state.PreviewShown = false;
    state.Preview?.Hide();
  }

  /// <summary>Splits a host's preview text into lines, reading a leading <c>-</c>, <c>+</c> or space as the line's sign (as in a unified diff).</summary>
  private static List<PreviewLine> ParsePreview(string text) {
    var lines = new List<PreviewLine>();
    foreach (var raw in text.Replace("\r\n", "\n").Split('\n'))
      lines.Add(raw.Length > 0 && raw[0] is '-' or '+' or ' ' ? new(raw[0], raw[1..]) : new(' ', raw));

    return lines;
  }

  /// <summary>
  /// The lines the edits touch, before (<c>-</c>) and after (<c>+</c>), with the lines that come out
  /// unchanged at either end left out; at most <see cref="_PreviewMaxLines"/> lines.
  /// </summary>
  private static List<PreviewLine> DiffPreview(TextSnapshot snapshot, IReadOnlyList<TextEdit> edits) {
    var sorted = edits.OrderBy(e => e.Offset).ToList();
    var length = snapshot.Length;
    var first = Math.Clamp(sorted[0].Offset, 0, length);
    var last = 0;
    foreach (var edit in sorted)
      last = Math.Max(last, Math.Clamp(edit.Offset + edit.Length, 0, length));

    // Widen to whole lines.
    var lines = snapshot.Lines;
    int blockStart = 0, offset = 0, endLine = lines.Count - 1;
    for (var i = 0; i < lines.Count; ++i) {
      var lineEnd = offset + lines[i].Length;
      if (offset <= first)
        blockStart = offset;

      if (last <= lineEnd) {
        endLine = i;
        break;
      }

      offset = lineEnd + 1;
    }

    var blockEnd = blockStart;
    offset = 0;
    for (var i = 0; i <= endLine; ++i) {
      blockEnd = offset + lines[i].Length;
      offset = blockEnd + 1;
    }

    var before = snapshot.GetText(blockStart, blockEnd - blockStart);
    var after = new System.Text.StringBuilder(before);
    for (var i = sorted.Count - 1; i >= 0; --i) {
      var edit = sorted[i];
      var at = Math.Clamp(edit.Offset, blockStart, blockEnd) - blockStart;
      var count = Math.Clamp(edit.Offset + edit.Length, blockStart, blockEnd) - blockStart - at;
      after.Remove(at, count).Insert(at, Normalize(edit.NewText));
    }

    var removed = before.Split('\n');
    var added = after.ToString().Split('\n');
    int head = 0, tail = 0;
    while (head < removed.Length && head < added.Length && removed[head] == added[head])
      ++head;
    while (tail < removed.Length - head && tail < added.Length - head && removed[^(tail + 1)] == added[^(tail + 1)])
      ++tail;

    var result = new List<PreviewLine>();
    for (var i = head; i < removed.Length - tail; ++i)
      result.Add(new('-', removed[i]));
    for (var i = head; i < added.Length - tail; ++i)
      result.Add(new('+', added[i]));

    if (result.Count > _PreviewMaxLines) {
      result.RemoveRange(_PreviewMaxLines, result.Count - _PreviewMaxLines);
      result.Add(new(' ', TextTrim.Ellipsis));
    }

    return result;
  }

  // --- Painting ------------------------------------------------------------------------------

  /// <summary>Paints the lightbulb into the marker margin cell of the caret line.</summary>
  private void PaintLightbulb(IGraphics g, int row, int y, int marginWidth, int lineHeight) {
    if (marginWidth == 0 || row != _caretLine || !this.LightbulbVisible)
      return;

    PaintActionGlyph(g, CodeActionKind.QuickFix, new Rectangle(0, y, marginWidth, lineHeight));
  }

  /// <summary>A press on the lightbulb opens the menu; <see langword="true"/> when it was there.</summary>
  private bool HandleLightbulbPress(MouseEventArgs e) {
    if (e.Button != MouseButtons.Left || e.X >= this.MarkerMarginWidth || !this.LightbulbVisible || this.RowLineAt(e.Y) != _caretLine)
      return false;

    this.OpenCodeActionMenu();
    return true;
  }

  /// <summary>The bulb of a quick fix, the diamond of a refactoring, a dot for anything else.</summary>
  private static void PaintActionGlyph(IGraphics g, CodeActionKind kind, Rectangle cell) {
    var size = Math.Max(6, cell.Height - 4);
    var glyph = new Rectangle(cell.X + ((cell.Width - size) / 2), cell.Y + ((cell.Height - size) / 2), size, size);
    switch (kind) {
      case CodeActionKind.QuickFix: {
        var bulb = new Rectangle(glyph.X + (size / 8), glyph.Y, size - (size / 4), size - (size / 4));
        g.FillEllipse(LightbulbColor, bulb);
        var mid = glyph.Left + (glyph.Width / 2);
        var baseWidth = Math.Max(2, size / 3);
        g.FillRectangle(Color.FromArgb(0x80, 0x80, 0x80), new Rectangle(mid - (baseWidth / 2), bulb.Bottom - 1, baseWidth, glyph.Bottom - bulb.Bottom + 1));
        break;
      }
      case CodeActionKind.Refactor: {
        var mid = new Point(glyph.Left + (glyph.Width / 2), glyph.Top + (glyph.Height / 2));
        Span<Point> diamond = [new(mid.X, glyph.Top), new(glyph.Right, mid.Y), new(mid.X, glyph.Bottom), new(glyph.Left, mid.Y)];
        g.FillPolygon(Color.FromArgb(0x1E, 0x6F, 0xD9), diamond);
        break;
      }
      default:
        g.FillEllipse(Color.FromArgb(0x80, 0x80, 0x80), Rectangle.Inflate(glyph, -size / 4, -size / 4));
        break;
    }
  }

  /// <summary>The lightbulb's yellow.</summary>
  internal static Color LightbulbColor => Color.FromArgb(0xF2, 0xC8, 0x11);

  private void PaintActionMenu(IGraphics g) {
    var state = this.Actions_;
    var theme = this.Theme;
    var lineHeight = this.LineHeight;
    var pad = this.LogicalToDevice(_ActionPad);
    var width = state.MenuSize.Width;
    g.FillRectangle(theme.FieldBackground, new Rectangle(Point.Empty, state.MenuSize));
    for (var i = 0; i < state.Rows.Count; ++i) {
      var action = state.Rows[i];
      var selected = i == state.Selected;
      var bounds = new Rectangle(0, i * lineHeight, width, lineHeight);
      if (selected)
        GlyphRenderer.FillSelection(g, theme, bounds);
      else if (i > 0 && state.Rows[i - 1].Kind != action.Kind)
        g.DrawLine(theme.Border, pad, bounds.Top, width - pad, bounds.Top); // between the groups

      PaintActionGlyph(g, action.Kind, new Rectangle(pad, bounds.Y, lineHeight, lineHeight));
      var x = pad + lineHeight + pad;
      var right = width - pad - (action.Children.Count > 0 ? lineHeight : 0);
      var color = selected ? theme.SelectionText : theme.ControlText;
      g.DrawText(action.Title, this.Font, color, new Rectangle(x, bounds.Y, Math.Max(1, right - x), lineHeight), ContentAlignment.MiddleLeft, TextTrimming.Ellipsis);
      if (action.Children.Count > 0)
        g.DrawText("›", this.Font, color, new Rectangle(right, bounds.Y, lineHeight, lineHeight), ContentAlignment.MiddleCenter);
    }

    g.DrawRectangle(theme.Border, new Rectangle(0, 0, width - 1, state.MenuSize.Height - 1));
  }

  private void PaintActionPreview(IGraphics g) {
    var state = this.Actions_;
    var theme = this.Theme;
    var lineHeight = this.LineHeight;
    var pad = this.LogicalToDevice(_ActionPad);
    var size = state.PreviewSize;
    g.FillRectangle(theme.ControlBackground, new Rectangle(Point.Empty, size));
    for (var i = 0; i < state.PreviewLines.Count; ++i) {
      var line = state.PreviewLines[i];
      var bounds = new Rectangle(1, pad + (i * lineHeight), size.Width - 2, lineHeight);
      var tint = line.Sign switch {
        '-' => Color.FromArgb(0xE5, 0x14, 0x00),
        '+' => Color.FromArgb(0x2E, 0xA0, 0x43),
        _ => Color.Empty,
      };
      if (!tint.IsEmpty)
        g.FillRectangle(Blend(tint, theme.ControlBackground, 0.18), bounds);

      g.DrawText(line.Sign + " " + line.Text, this.Font, theme.ControlText, bounds with { X = pad, Width = Math.Max(1, size.Width - (2 * pad)) }, ContentAlignment.MiddleLeft, TextTrimming.Ellipsis);
    }

    g.DrawRectangle(theme.Border, new Rectangle(0, 0, size.Width - 1, size.Height - 1));
  }

  private void DisposeActionState() {
    if (_actionState is not { } state)
      return;

    this.HideCodeActions();
    Cancel(ref state.Query);
    Cancel(ref state.Apply);
    state.Debounce?.Dispose();
    state.Debounce = null;
    state.Menu?.Hide();
    state.Preview?.Hide();
    state.Menu = state.Preview = null;
    state.Answered = false;
    state.Span = new(-1, -1, -1);
  }
}
