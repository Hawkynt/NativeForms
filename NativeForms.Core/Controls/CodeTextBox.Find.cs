using System.Drawing;
using System.Text.RegularExpressions;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

// Find and replace: a search API over the text (plain, whole word, regex with a timeout, in selection)
// and an inline find bar (Ctrl+F) / replace bar (Ctrl+H) docked at the editor's top-right corner, whose
// text boxes are native TextBoxes. Behaviour modelled on AvalonEdit's SearchPanel (MIT).
public partial class CodeTextBox {
  // Find bar geometry in 96-dpi logical pixels.
  private const int _BarWidth = 440, _BarRow = 26, _BarPad = 4, _BarButton = 22, _BarCount = 76, _BarReplaceButton = 62, _BarAllButton = 40;
  private const int _FindRefreshDelay = 250;
  private const int _MaxHighlights = 5000;

  private static readonly object _FindTag = new();
  private static readonly object _ScopeTag = new();

  /// <summary>The find bar's controls and the last search, created on first use.</summary>
  private sealed class FindState {
    public TextBox? FindBox, ReplaceBox;
    public bool Visible, ReplaceVisible;
    public bool MatchCase, WholeWord, UseRegex, InSelection;
    public TextMarker? Scope;
    public List<CodeSearchMatch> Matches = [];
    public string? Error;
    public int Origin;
    public bool TimedOut;
    public Timer? Timer;
  }

  private FindState? _findState;

  /// <summary>Whether the find bar is shown.</summary>
  public bool FindBarVisible => _findState?.Visible == true;

  /// <summary>The find bar's search text; settable, which searches again while the bar is open.</summary>
  public string FindText {
    get => _findState?.FindBox?.Text ?? string.Empty;
    set {
      this.EnsureFindBoxes();
      _findState!.FindBox!.Text = value ?? string.Empty;
    }
  }

  /// <summary>The find bar's replacement text.</summary>
  public string ReplaceText {
    get => _findState?.ReplaceBox?.Text ?? string.Empty;
    set {
      this.EnsureFindBoxes();
      _findState!.ReplaceBox!.Text = value ?? string.Empty;
    }
  }

  /// <summary>The options the find bar searches with: its text and toggles.</summary>
  public CodeSearchOptions FindBarOptions {
    get {
      var state = _findState;
      return new(this.FindText) {
        MatchCase = state?.MatchCase == true,
        WholeWord = state?.WholeWord == true,
        UseRegex = state?.UseRegex == true,
        InSelection = state?.InSelection == true,
      };
    }
    set {
      ArgumentNullException.ThrowIfNull(value);
      this.EnsureFindBoxes();
      var state = _findState!;
      state.MatchCase = value.MatchCase;
      state.WholeWord = value.WholeWord;
      state.UseRegex = value.UseRegex;
      this.SetInSelection(value.InSelection);
      if (state.FindBox!.Text != value.Pattern)
        state.FindBox.Text = value.Pattern; // refreshes through TextChanged
      else
        this.RefreshFind();
    }
  }

  /// <summary>The find bar's current status: its matches, or the error it shows.</summary>
  public CodeSearchResult FindBarResult
      => _findState is { } state ? new(state.Matches, state.Error, state.TimedOut) : CodeSearchResult.Empty;

  // --- Search API ------------------------------------------------------------------------------

  /// <summary>Every match of <paramref name="options"/> in document order; does not move the selection.
  /// An invalid regular expression or a timeout yields no matches and an <see cref="CodeSearchResult.Error"/>.</summary>
  public CodeSearchResult Find(CodeSearchOptions options) {
    ArgumentNullException.ThrowIfNull(options);
    return this.Search(options, null, out _);
  }

  /// <summary>Selects the next match after the selection (or the previous one before it), wrapping
  /// around the document, and scrolls to it. <see langword="false"/> when there is none.</summary>
  public bool FindNext(CodeSearchOptions options, bool backward = false) {
    ArgumentNullException.ThrowIfNull(options);
    var matches = this.Search(options, null, out _).Matches;
    if (this.PickMatch(matches, backward) is not { } match)
      return false;

    this.SelectMatch(match);
    return true;
  }

  /// <summary>Replaces the selection when it is a match (expanding <c>$1</c> and the like for a regular
  /// expression), then selects the next match. <see langword="true"/> when something was replaced.</summary>
  public bool Replace(CodeSearchOptions options, string replacement) {
    if (this.ReadOnly)
      return false;

    ArgumentNullException.ThrowIfNull(options);
    ArgumentNullException.ThrowIfNull(replacement);
    var start = this.SelectionStart;
    var length = this.SelectionLength;
    var regexMatches = new List<Match>();
    var matches = this.Search(options, regexMatches, out _).Matches;
    var replaced = false;
    for (var i = 0; i < matches.Count; ++i) {
      if (matches[i].Offset != start || matches[i].Length != length)
        continue;

      var text = options.UseRegex ? regexMatches[i].Result(Normalize(replacement)) : Normalize(replacement);
      this.ApplyEdits([new(start, length, text)]);
      replaced = true;
      break;
    }

    this.FindNext(options);
    return replaced;
  }

  /// <summary>Replaces every match (expanding <c>$1</c> and the like for a regular expression) as one edit
  /// and one undo step. On an invalid pattern or a timeout nothing is replaced and the result says why.</summary>
  public CodeSearchResult ReplaceAll(CodeSearchOptions options, string replacement) {
    ArgumentNullException.ThrowIfNull(options);
    ArgumentNullException.ThrowIfNull(replacement);
    var regexMatches = new List<Match>();
    var result = this.Search(options, regexMatches, out _);
    if (!result.Succeeded || result.Matches.Count == 0 || this.ReadOnly)
      return result;

    replacement = Normalize(replacement);
    var edits = new TextEdit[result.Matches.Count];
    try {
      for (var i = 0; i < edits.Length; ++i) {
        var match = result.Matches[i];
        edits[i] = new(match.Offset, match.Length, options.UseRegex ? regexMatches[i].Result(replacement) : replacement);
      }
    } catch (ArgumentException e) {
      return new([], e.Message, false); // a malformed substitution
    }

    this.ApplyEdits(edits);
    return result;
  }

  /// <summary>Puts a caret (selecting the match) on every match — Alt+Enter in the find bar. Returns the count.</summary>
  public int SelectAllMatches(CodeSearchOptions options) {
    ArgumentNullException.ThrowIfNull(options);
    var matches = this.Search(options, null, out _).Matches;
    if (matches.Count == 0)
      return 0;

    var carets = new CaretSelection[matches.Count];
    for (var i = 0; i < carets.Length; ++i)
      carets[i] = new(matches[i].Offset, matches[i].Offset + matches[i].Length);

    this.SetCarets(carets);
    this.ScrollToCaret();
    return carets.Length;
  }

  /// <summary>Builds the expression for <paramref name="options"/>; <see langword="null"/> with the parser's message when it is invalid.</summary>
  private static Regex? BuildRegex(CodeSearchOptions options, out string? error) {
    error = null;
    var pattern = options.UseRegex ? options.Pattern : Regex.Escape(options.Pattern);
    var flags = RegexOptions.Multiline | RegexOptions.CultureInvariant | (options.MatchCase ? RegexOptions.None : RegexOptions.IgnoreCase);
    try {
      return new Regex(pattern, flags, options.Timeout > TimeSpan.Zero ? options.Timeout : Regex.InfiniteMatchTimeout);
    } catch (ArgumentException e) {
      error = e.Message;
      return null;
    }
  }

  /// <summary>The matches inside the scope, optionally with their regex matches for substitution.</summary>
  private CodeSearchResult Search(CodeSearchOptions options, List<Match>? regexMatches, out bool timedOut) {
    timedOut = false;
    if (options.Pattern.Length == 0)
      return CodeSearchResult.Empty;

    if (BuildRegex(options, out var error) is not { } regex)
      return new([], error, false);

    var text = this.Text;
    var (scopeStart, scopeEnd) = this.SearchScope(options);
    var matches = new List<CodeSearchMatch>();
    try {
      for (var match = regex.Match(text); match.Success; match = match.NextMatch()) {
        var end = match.Index + match.Length;
        if (match.Index < scopeStart || end > scopeEnd)
          continue;

        if (options.WholeWord && (!IsWordBorder(text, match.Index) || !IsWordBorder(text, end)))
          continue;

        matches.Add(new(match.Index, match.Length));
        regexMatches?.Add(match);
      }
    } catch (RegexMatchTimeoutException) {
      timedOut = true;
      regexMatches?.Clear();
      return new([], Strings.FindTimedOut, true);
    }

    return new(matches, null, false);
  }

  /// <summary>A word border: the document's ends, or between a word and a non-word character.</summary>
  private static bool IsWordBorder(string text, int offset)
      => offset <= 0 || offset >= text.Length || IsWordChar(text[offset - 1]) != IsWordChar(text[offset]);

  private (int Start, int End) SearchScope(CodeSearchOptions options) {
    if (!options.InSelection)
      return (0, int.MaxValue);

    if (_findState?.Scope is { IsAttached: true } scope)
      return (scope.StartOffset, scope.EndOffset);

    var start = this.SelectionStart;
    return (start, start + this.SelectionLength);
  }

  /// <summary>The match after the selection (before it, backward), wrapping; <see langword="null"/> when none.</summary>
  private CodeSearchMatch? PickMatch(IReadOnlyList<CodeSearchMatch> matches, bool backward) {
    if (matches.Count == 0)
      return null;

    var start = this.SelectionStart;
    var length = this.SelectionLength;
    if (backward) {
      for (var i = matches.Count - 1; i >= 0; --i)
        if (matches[i].Offset < start)
          return matches[i];

      return matches[^1];
    }

    foreach (var match in matches)
      if (match.Offset > start || (match.Offset == start && length == 0 && match.Length > 0))
        return match;

    return matches[0];
  }

  private void SelectMatch(CodeSearchMatch match) {
    this.Select(match.Offset, match.Length);
    this.ScrollToCaret();
  }

  // --- The find bar ----------------------------------------------------------------------------

  /// <summary>
  /// Opens the find bar (with the replace row when <paramref name="replace"/>) and focuses its search box.
  /// A selection on one line becomes the search text; a selection over several lines turns on
  /// "in selection" with it as the scope.
  /// </summary>
  public void ShowFindBar(bool replace = false) {
    this.EnsureFindBoxes();
    var state = _findState!;
    var start = this.SelectionStart;
    var length = this.SelectionLength;
    state.Origin = start;
    if (length > 0) {
      var selected = this.SelectedText;
      if (selected.Contains('\n'))
        this.SetInSelection(true);
      else {
        this.SetInSelection(false);
        state.FindBox!.Text = selected;
      }
    }

    state.Visible = true;
    state.ReplaceVisible = replace;
    state.FindBox!.Visible = true;
    state.ReplaceBox!.Visible = replace;
    this.LayoutFindBar();
    this.RefreshFind();
    state.FindBox.Focus();
    state.FindBox.SelectAll();
    this.Invalidate();
  }

  /// <summary>Closes the find bar, drops its highlights and returns the focus to the text.</summary>
  public void HideFindBar() {
    if (_findState is not { Visible: true } state)
      return;

    // The focus leaves the search box before it hides, so the platform does not pass it on elsewhere.
    this.Focus();
    state.Visible = state.ReplaceVisible = false;
    state.FindBox!.Visible = false;
    state.ReplaceBox!.Visible = false;
    state.Timer?.Stop();
    this.ClearFindHighlights();
    this.SetInSelection(false);
    this.Invalidate();
  }

  private void EnsureFindBoxes() {
    var state = _findState ??= new();
    if (state.FindBox is not null)
      return;

    state.FindBox = new TextBox { Visible = false, TabStop = false, PlaceholderText = Strings.FindPlaceholder };
    state.ReplaceBox = new TextBox { Visible = false, TabStop = false, PlaceholderText = Strings.ReplacePlaceholder };
    state.FindBox.TextChanged += (_, _) => this.OnFindTextChanged();
    state.FindBox.HostKeyDown += (_, e) => this.OnFindBoxKeyDown(e, replaceBox: false);
    state.ReplaceBox.HostKeyDown += (_, e) => this.OnFindBoxKeyDown(e, replaceBox: true);
    state.FindBox.PreviewKeyDown += static (_, e) => e.IsInputKey |= IsFindBarKey(e.KeyData);
    state.ReplaceBox.PreviewKeyDown += static (_, e) => e.IsInputKey |= IsFindBarKey(e.KeyData);
    this.Controls.Add(state.FindBox);
    this.Controls.Add(state.ReplaceBox);
  }

  /// <summary>The keys the bar's boxes claim from the form's dialog-key chain (Enter would press the
  /// accept button, Escape the cancel button, Alt+letter a mnemonic).</summary>
  private static bool IsFindBarKey(Keys keyData) => (keyData & Keys.KeyCode) switch {
    Keys.Enter or Keys.Escape or Keys.F3 => true,
    Keys.C or Keys.W or Keys.R or Keys.L => (keyData & Keys.Modifiers) == Keys.Alt,
    _ => false,
  };

  private void SetInSelection(bool on) {
    var state = _findState ??= new();
    state.InSelection = on;
    if (state.Scope is { } old) {
      state.Scope = null;
      this.RemoveMarker(old);
    }

    if (!on || this.SelectionLength == 0)
      return;

    // The scope follows edits as a faint background marker.
    var scope = this.AddMarker(this.SelectionStart, this.SelectionLength, TextMarkerKind.Background);
    scope.Tag = _ScopeTag;
    scope.Color = Blend(this.Theme.HeaderBackground, this.BackColor, 0.6);
    state.Scope = scope;
  }

  private void OnFindTextChanged() {
    if (_findState is not { Visible: true } state)
      return;

    this.RefreshFind();
    if (state.Matches.Count == 0)
      return;

    // Search as you type: the first match at or after where the bar was opened.
    foreach (var match in state.Matches)
      if (match.Offset >= state.Origin) {
        this.SelectMatch(match);
        return;
      }

    this.SelectMatch(state.Matches[0]);
  }

  private void OnFindBoxKeyDown(KeyEventArgs e, bool replaceBox) {
    var state = _findState!;
    switch (e.KeyCode) {
      case Keys.Escape:
        this.HideFindBar();
        break;
      case Keys.Enter when e.Alt && !e.Control:
        var count = this.SelectAllMatches(this.FindBarOptions);
        if (count > 0)
          this.HideFindBar();

        break;
      case Keys.Enter when replaceBox && e.Control && e.Alt:
        this.ReplaceAllFromBar();
        break;
      case Keys.Enter when replaceBox:
        this.ReplaceFromBar();
        break;
      case Keys.Enter:
      case Keys.F3:
        this.FindNextFromBar(e.Shift);
        break;
      case Keys.C when e.Alt: this.ToggleFindOption(ref state.MatchCase); break;
      case Keys.W when e.Alt: this.ToggleFindOption(ref state.WholeWord); break;
      case Keys.R when e.Alt: this.ToggleFindOption(ref state.UseRegex); break;
      case Keys.L when e.Alt:
        this.SetInSelection(!state.InSelection);
        this.RefreshFind();
        break;
      case Keys.H when e.Control:
        this.ShowReplaceRow();
        break;
      case Keys.F when e.Control:
        state.FindBox!.Focus();
        state.FindBox.SelectAll();
        break;
      default:
        return;
    }

    e.Handled = true;
  }

  private void ShowReplaceRow() {
    var state = _findState!;
    state.ReplaceVisible = true;
    state.ReplaceBox!.Visible = true;
    this.LayoutFindBar();
    state.ReplaceBox.Focus();
    this.Invalidate();
  }

  private void ToggleFindOption(ref bool option) {
    option = !option;
    this.RefreshFind();
  }

  private void FindNextFromBar(bool backward) {
    var state = _findState!;
    if (state.Error is not null || state.Matches.Count == 0)
      return;

    if (this.PickMatch(state.Matches, backward) is { } match)
      this.SelectMatch(match);
  }

  private void ReplaceFromBar() {
    var state = _findState!;
    if (state.Error is not null)
      return;

    this.Replace(this.FindBarOptions, this.ReplaceText);
    this.RefreshFind();
  }

  private void ReplaceAllFromBar() {
    var state = _findState!;
    if (state.Error is not null)
      return;

    var result = this.ReplaceAll(this.FindBarOptions, this.ReplaceText);
    this.RefreshFind();
    if (!result.Succeeded) {
      state.Error = result.Error;
      state.TimedOut = result.TimedOut;
      this.Invalidate();
    }
  }

  /// <summary>Searches with the bar's options and highlights every match.</summary>
  private void RefreshFind() {
    if (_findState is not { Visible: true } state)
      return;

    var result = this.Search(this.FindBarOptions, null, out _);
    state.Matches = result.Matches as List<CodeSearchMatch> ?? [.. result.Matches];
    state.Error = result.Error;
    state.TimedOut = result.TimedOut;
    this.ClearFindHighlights();
    var count = Math.Min(state.Matches.Count, _MaxHighlights);
    for (var i = 0; i < count; ++i) {
      var match = state.Matches[i];
      if (match.Length == 0)
        continue;

      var marker = this.AddMarker(match.Offset, match.Length, TextMarkerKind.Background);
      marker.Tag = _FindTag;
      marker.Color = Blend(Color.FromArgb(0xF2, 0xC0, 0x4C), this.BackColor, 0.55);
    }

    this.Invalidate();
  }

  private void ClearFindHighlights() => this.RemoveMarkers(static m => m.Tag == _FindTag);

  /// <summary>An edit while the bar is open searches again a moment later; the highlights follow the edit meanwhile.</summary>
  private void ScheduleFindRefresh() {
    if (_findState is not { Visible: true } state || this.Backend is not { } backend)
      return;

    var timer = state.Timer;
    if (timer is null) {
      state.Timer = timer = new Timer(backend) { Interval = _FindRefreshDelay };
      timer.Tick += (_, _) => {
        timer.Stop();
        this.RefreshFind();
      };
    }

    timer.Stop();
    timer.Start();
  }

  private void DisposeFindState() {
    if (_findState?.Timer is { } timer) {
      timer.Stop();
      timer.Dispose();
      _findState.Timer = null;
    }
  }

  /// <summary>Ctrl+F, Ctrl+H, F3/Shift+F3 and Escape (closing the bar) in the text; <see langword="true"/> when handled.</summary>
  private bool HandleFindKeys(KeyEventArgs e) {
    switch (e.KeyCode) {
      case Keys.F when e.Control && !e.Alt && !e.Shift:
        this.ShowFindBar(replace: false);
        return true;
      case Keys.H when e.Control && !e.Alt && !e.Shift:
        this.ShowFindBar(replace: true);
        return true;
      case Keys.F3 when !e.Control && !e.Alt:
        if (this.FindText.Length > 0)
          this.FindNext(this.FindBarOptions, e.Shift);

        return true;
      case Keys.Escape when this.FindBarVisible:
        this.HideFindBar();
        return true;
    }

    return false;
  }

  // --- Bar layout, painting and clicks -----------------------------------------------------------

  /// <summary>The bar's parts in client coordinates.</summary>
  private readonly record struct FindBarLayout(
      Rectangle Bounds, Rectangle FindBox, Rectangle MatchCase, Rectangle WholeWord, Rectangle Regex, Rectangle InSelection,
      Rectangle Count, Rectangle Previous, Rectangle Next, Rectangle Close,
      Rectangle ReplaceBox, Rectangle ReplaceOne, Rectangle ReplaceAll, Rectangle Status);

  private FindBarLayout ComputeFindBar() {
    var state = _findState!;
    var row = this.LogicalToDevice(_BarRow);
    var pad = this.LogicalToDevice(_BarPad);
    var button = this.LogicalToDevice(_BarButton);
    var width = Math.Max(row * 6, Math.Min(this.LogicalToDevice(_BarWidth), this.Width - 2));
    var rows = 1 + (state.ReplaceVisible ? 1 : 0) + (state.Error is not null ? 1 : 0);
    var bounds = new Rectangle(this.Width - 1 - width, 1, width, (rows * row) + pad);
    var top = bounds.Y + (pad / 2) + ((row - button) / 2);
    var right = bounds.Right - pad;

    Rectangle FromRight(int w) {
      right -= w;
      var r = new Rectangle(right, top, w, button);
      right -= 1;
      return r;
    }

    var close = FromRight(button);
    var next = FromRight(button);
    var previous = FromRight(button);
    var count = FromRight(this.LogicalToDevice(_BarCount));
    var inSelection = FromRight(button);
    var regex = FromRight(button);
    var wholeWord = FromRight(button);
    var matchCase = FromRight(button);
    var boxLeft = bounds.X + pad;
    var findBox = new Rectangle(boxLeft, top, Math.Max(row, right - pad - boxLeft), button);

    var replaceTop = top + row;
    var all = new Rectangle(bounds.Right - pad - this.LogicalToDevice(_BarAllButton), replaceTop, this.LogicalToDevice(_BarAllButton), button);
    var one = new Rectangle(all.X - 1 - this.LogicalToDevice(_BarReplaceButton), replaceTop, this.LogicalToDevice(_BarReplaceButton), button);
    var replaceBox = new Rectangle(boxLeft, replaceTop, findBox.Width, button);
    var statusTop = top + (state.ReplaceVisible ? 2 * row : row);
    var status = new Rectangle(boxLeft, statusTop, bounds.Width - (2 * pad), button);
    return new(bounds, findBox, matchCase, wholeWord, regex, inSelection, count, previous, next, close,
        state.ReplaceVisible ? replaceBox : Rectangle.Empty, state.ReplaceVisible ? one : Rectangle.Empty,
        state.ReplaceVisible ? all : Rectangle.Empty, state.Error is not null ? status : Rectangle.Empty);
  }

  private void LayoutFindBar() {
    if (_findState is not { Visible: true } state)
      return;

    var layout = this.ComputeFindBar();
    state.FindBox!.Bounds = layout.FindBox;
    if (state.ReplaceVisible)
      state.ReplaceBox!.Bounds = layout.ReplaceBox;
  }

  /// <inheritdoc/>
  private protected override void OnLayout() {
    base.OnLayout();
    this.LayoutFindBar();
  }

  /// <summary>The bar's status text: the parser's message, "3 of 17", or "No results".</summary>
  private string FindStatusText() {
    var state = _findState!;
    if (state.Error is not null)
      return Strings.FindNoResults;

    if (state.Matches.Count == 0)
      return this.FindText.Length == 0 ? string.Empty : Strings.FindNoResults;

    var start = this.SelectionStart;
    var length = this.SelectionLength;
    for (var i = 0; i < state.Matches.Count; ++i)
      if (state.Matches[i].Offset == start && state.Matches[i].Length == length)
        return string.Format(System.Globalization.CultureInfo.CurrentCulture, Strings.FindMatchCount, i + 1, state.Matches.Count);

    return string.Format(System.Globalization.CultureInfo.CurrentCulture, Strings.FindMatchCount, "?", state.Matches.Count);
  }

  private void PaintFindBar(IGraphics g, ITheme theme) {
    if (_findState is not { Visible: true } state)
      return;

    var layout = this.ComputeFindBar();
    g.FillRectangle(theme.HeaderBackground, layout.Bounds);
    g.DrawRectangle(theme.Border, layout.Bounds);
    var font = this.Font;
    this.PaintBarToggle(g, theme, layout.MatchCase, "Aa", state.MatchCase);
    this.PaintBarToggle(g, theme, layout.WholeWord, "ab", state.WholeWord);
    var wordLine = layout.WholeWord.Bottom - this.LogicalToDevice(5);
    g.DrawLine(theme.ControlText, layout.WholeWord.X + this.LogicalToDevice(5), wordLine, layout.WholeWord.Right - this.LogicalToDevice(6), wordLine);
    this.PaintBarToggle(g, theme, layout.Regex, ".*", state.UseRegex);
    this.PaintBarToggle(g, theme, layout.InSelection, string.Empty, state.InSelection);
    var inset = this.LogicalToDevice(6);
    for (var i = 0; i < 3; ++i) {
      var y = layout.InSelection.Y + inset + (i * this.LogicalToDevice(4));
      g.DrawLine(theme.ControlText, layout.InSelection.X + inset, y, layout.InSelection.Right - inset - (i == 1 ? inset / 2 : 0), y);
    }

    var countColor = state.Error is not null || (state.Matches.Count == 0 && this.FindText.Length > 0) ? ErrorColor : theme.ControlText;
    g.DrawText(this.FindStatusText(), font, countColor, layout.Count, ContentAlignment.MiddleCenter, TextTrimming.Ellipsis);
    PaintChevron(g, theme, layout.Previous, up: true);
    PaintChevron(g, theme, layout.Next, up: false);
    var x = this.LogicalToDevice(7);
    g.DrawLine(theme.ControlText, layout.Close.X + x, layout.Close.Y + x, layout.Close.Right - x - 1, layout.Close.Bottom - x - 1);
    g.DrawLine(theme.ControlText, layout.Close.Right - x - 1, layout.Close.Y + x, layout.Close.X + x, layout.Close.Bottom - x - 1);
    if (state.ReplaceVisible) {
      this.PaintBarButton(g, theme, layout.ReplaceOne, Strings.ReplaceButton);
      this.PaintBarButton(g, theme, layout.ReplaceAll, Strings.ReplaceAllButton);
    }

    if (state.Error is { } error)
      g.DrawText(error, font, ErrorColor, layout.Status, ContentAlignment.MiddleLeft, TextTrimming.Ellipsis);
  }

  private static Color ErrorColor => Color.FromArgb(0xD1, 0x34, 0x38);

  private void PaintBarToggle(IGraphics g, ITheme theme, Rectangle bounds, string text, bool on) {
    if (on) {
      g.FillRectangle(Blend(theme.Accent, theme.HeaderBackground, 0.3), bounds);
      g.DrawRectangle(theme.Accent, new Rectangle(bounds.X, bounds.Y, bounds.Width - 1, bounds.Height - 1));
    }

    if (text.Length > 0)
      g.DrawText(text, this.Font, theme.ControlText, bounds, ContentAlignment.MiddleCenter);
  }

  private void PaintBarButton(IGraphics g, ITheme theme, Rectangle bounds, string text) {
    g.FillRectangle(theme.ControlBackground, bounds);
    g.DrawRectangle(theme.Border, new Rectangle(bounds.X, bounds.Y, bounds.Width - 1, bounds.Height - 1));
    g.DrawText(text, this.Font, theme.ControlText, bounds, ContentAlignment.MiddleCenter, TextTrimming.Ellipsis);
  }

  private static void PaintChevron(IGraphics g, ITheme theme, Rectangle bounds, bool up) {
    var cx = bounds.X + (bounds.Width / 2);
    var cy = bounds.Y + (bounds.Height / 2);
    var half = Math.Max(2, bounds.Width / 5);
    var dy = up ? half / 2 : -half / 2;
    g.DrawLine(theme.ControlText, cx - half, cy + dy, cx, cy - dy);
    g.DrawLine(theme.ControlText, cx, cy - dy, cx + half, cy + dy);
  }

  /// <summary>A press on the bar: its buttons act, the rest of it swallows the press. <see langword="true"/> when on the bar.</summary>
  private bool HandleFindBarPress(MouseEventArgs e) {
    if (_findState is not { Visible: true } state)
      return false;

    var layout = this.ComputeFindBar();
    var p = e.Location;
    if (!layout.Bounds.Contains(p))
      return false;

    if (e.Button != MouseButtons.Left)
      return true;

    if (layout.MatchCase.Contains(p))
      this.ToggleFindOption(ref state.MatchCase);
    else if (layout.WholeWord.Contains(p))
      this.ToggleFindOption(ref state.WholeWord);
    else if (layout.Regex.Contains(p))
      this.ToggleFindOption(ref state.UseRegex);
    else if (layout.InSelection.Contains(p)) {
      this.SetInSelection(!state.InSelection);
      this.RefreshFind();
    } else if (layout.Previous.Contains(p))
      this.FindNextFromBar(backward: true);
    else if (layout.Next.Contains(p))
      this.FindNextFromBar(backward: false);
    else if (layout.Close.Contains(p))
      this.HideFindBar();
    else if (layout.ReplaceOne.Contains(p))
      this.ReplaceFromBar();
    else if (layout.ReplaceAll.Contains(p))
      this.ReplaceAllFromBar();

    this.Invalidate();
    return true;
  }
}
