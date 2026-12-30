using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Text;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

// Asynchronous language services: completion, semantic colouring and hover content, each running on
// a text snapshot under a cancellation token, its result applied on the UI thread only while the
// text it was computed for is still current.
[DesignerCategory("Text input")]
public partial class CodeTextBox {
  /// <summary>How long the editor waits after an edit or a scroll before asking for semantic ranges, in milliseconds.</summary>
  private const int _SemanticDelay = 250;

  /// <summary>A semantic colour range, kept in a segment tree so it follows edits until fresh ranges arrive.</summary>
  private sealed class SemanticSegment(int start, int length, Color color) : TextSegment(start, length) {
    public Color Color { get; } = color;
  }

  /// <summary>Everything the asynchronous providers need, created on first use.</summary>
  private sealed class AsyncState {
    public TextSnapshot? Snapshot;
    public CancellationTokenSource? Completion;
    public CancellationTokenSource? Semantic;
    public CancellationTokenSource? Hover;
    public TextSegmentCollection<SemanticSegment>? SemanticRanges;
    public readonly List<SemanticSegment> LineRanges = [];   // one line's ranges, refilled per painted line
    public Color[] LineColors = [];                           // one line's merged colours, grown as needed
    public Timer? SemanticTimer;
    public int CoveredVersion = -1;                           // the version the held ranges were computed for
    public int CoveredStart, CoveredEnd;                      // the offsets they cover
    public int SemanticRequests;                              // requests started — for tests
  }

  private AsyncState? _asyncState;
  private int _version;

  private AsyncState Async_ => _asyncState ??= new();

  /// <summary>The text version: incremented by every edit, so a provider's result can be matched to
  /// the text it was computed for.</summary>
  public int TextVersion => _version;

  /// <summary>An immutable copy of the current text, shared by every request made at this version.</summary>
  public TextSnapshot CurrentSnapshot {
    get {
      var state = this.Async_;
      if (state.Snapshot is { } snapshot && snapshot.Version == _version)
        return snapshot;

      return state.Snapshot = new TextSnapshot(_version, [.. _lines]);
    }
  }

  /// <summary>
  /// An asynchronous completion provider, asked on Ctrl+Space, as an identifier is typed and on a
  /// <see cref="CompletionTriggerCharacters"/> character. A newer request cancels the older one's
  /// token; a result shows only while the text version and caret are those it was asked for, so stale
  /// results are dropped. Takes precedence over <see cref="RichCompletionProvider"/> and
  /// <see cref="CompletionProvider"/>. A provider that throws or is cancelled shows nothing.
  /// </summary>
  public Func<CompletionRequest, CancellationToken, ValueTask<CompletionResult>>? CompletionSource { get; set; }

  /// <summary>Characters that ask <see cref="CompletionSource"/> for a list when typed — "." for member
  /// access, say. Empty by default.</summary>
  public string CompletionTriggerCharacters {
    get => field;
    set => field = value ?? string.Empty;
  } = string.Empty;

  /// <summary>
  /// An asynchronous provider of coloured ranges (<see cref="CodeToken"/>s whose <c>Start</c> is a
  /// document offset) for the visible text and a page around it, painted over the tokenizer's colours.
  /// Asked again, debounced, after edits and when scrolling past the covered range; ranges for an old
  /// version are discarded and asked for again. Until fresh ranges arrive the held ones follow edits.
  /// </summary>
  public Func<SemanticRangesRequest, CancellationToken, ValueTask<IReadOnlyList<CodeToken>>>? SemanticRangesSource {
    get => field;
    set {
      field = value;
      if (_asyncState is { } state) {
        state.Semantic?.Cancel();
        state.SemanticRanges?.Clear();
        state.CoveredVersion = -1;
      }

      this.Invalidate();
    }
  }

  /// <summary>
  /// An asynchronous provider of hover content for the character the pointer rests on, asked after
  /// <see cref="MouseHoverOffset"/> unless a handler took the hover. Its text shows above the tooltips of
  /// the markers there; moving the pointer cancels it.
  /// </summary>
  public Func<HoverRequest, CancellationToken, ValueTask<string?>>? HoverSource { get; set; }

  /// <summary>How many semantic-range requests were started — for headless tests.</summary>
  internal int SemanticRequestsForTest => _asyncState?.SemanticRequests ?? 0;

  /// <summary>The held semantic ranges as document-offset tokens — for headless tests.</summary>
  internal IReadOnlyList<CodeToken> SemanticRangesForTest {
    get {
      var result = new List<CodeToken>();
      if (_asyncState?.SemanticRanges is { } ranges)
        foreach (var range in ranges)
          result.Add(new CodeToken(range.StartOffset, range.Length, range.Color));

      return result;
    }
  }

  /// <summary>The debounce timer of semantic-range requests — for headless tests.</summary>
  internal Timer? SemanticTimerForTest => _asyncState?.SemanticTimer;

  // --- Plumbing --------------------------------------------------------------------------------

  /// <summary>Cancels and replaces a request's token source.</summary>
  private static CancellationTokenSource Renew(ref CancellationTokenSource? source) {
    source?.Cancel();
    source?.Dispose();
    return source = new CancellationTokenSource();
  }

  private static void Cancel(ref CancellationTokenSource? source) {
    source?.Cancel();
    source?.Dispose();
    source = null;
  }

  /// <summary>
  /// Runs <paramref name="deliver"/> with the provider's result on the UI thread — at once when the
  /// task already finished, else posted to the message loop (what <see cref="NativeFormsSynchronizationContext"/>
  /// does) — unless the token was cancelled meanwhile or the task failed.
  /// </summary>
  private void Await<T>(ValueTask<T> task, CancellationToken token, Action<T> deliver) {
    if (task.IsCompleted) {
      if (task.IsCompletedSuccessfully && !token.IsCancellationRequested)
        deliver(task.Result);
      else if (task.IsFaulted)
        _ = task.AsTask().Exception; // observed: a failing provider shows nothing

      return;
    }

    if (this.Backend is not { } backend)
      return;

    task.AsTask().ContinueWith(t => {
      if (!t.IsCompletedSuccessfully) {
        _ = t.Exception;
        return;
      }

      var result = t.Result;
      backend.Post(() => {
        if (!token.IsCancellationRequested)
          deliver(result);
      });
    }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
  }

  /// <summary>Calls a provider, turning a synchronous throw into a faulted task.</summary>
  private static ValueTask<T> Invoke<TRequest, T>(Func<TRequest, CancellationToken, ValueTask<T>> source, TRequest request, CancellationToken token) {
    try {
      return source(request, token);
    } catch (Exception exception) {
      return ValueTask.FromException<T>(exception);
    }
  }

  /// <summary>Every edit: bumps the version, cancels the requests made for the old text and restarts
  /// the semantic debounce.</summary>
  private void OnVersionChanged() {
    ++_version;
    this.CodeActionsTextChanged();
    this.LinkedTextChanged();
    if (_asyncState is not { } state)
      return;

    Cancel(ref state.Completion);
    Cancel(ref state.Hover);
    if (this.SemanticRangesSource is not null)
      this.ScheduleSemanticRanges();
  }

  // --- Completion ------------------------------------------------------------------------------

  private void RequestCompletion(Func<CompletionRequest, CancellationToken, ValueTask<CompletionResult>> source, CompletionTriggerKind kind, char trigger) {
    var state = this.Async_;
    var token = Renew(ref state.Completion).Token;
    var wordStart = this.WordStart();
    var request = new CompletionRequest(this.CurrentSnapshot, this.OffsetOf(_caretLine, _caretCol), this.OffsetOf(_caretLine, wordStart), kind, trigger);
    this.Await(Invoke(source, request, token), token, result => this.DeliverCompletion(request, result));
  }

  /// <summary>Shows an arrived completion list — when the text and the caret are still those it was asked for.</summary>
  private void DeliverCompletion(CompletionRequest request, CompletionResult? result) {
    if (request.Snapshot.Version != _version || request.CaretOffset != this.OffsetOf(_caretLine, _caretCol))
      return;

    _completions.Clear();
    foreach (var item in result?.Items ?? [])
      if (item is not null && this.AddCompletion(item))
        break;

    _completionWordStart = request.WordStart - this.OffsetOf(_caretLine, 0);
    this.PresentCompletion();
  }

  /// <summary>Cancels a pending completion request.</summary>
  private void CancelCompletionRequest() {
    if (_asyncState is { } state)
      Cancel(ref state.Completion);
  }

  // --- Semantic ranges -------------------------------------------------------------------------

  /// <summary>(Re)starts the debounce after which semantic ranges are asked for.</summary>
  private void ScheduleSemanticRanges() {
    if (this.Backend is not { } backend)
      return;

    var state = this.Async_;
    var timer = state.SemanticTimer;
    if (timer is null) {
      state.SemanticTimer = timer = new Timer(backend) { Interval = _SemanticDelay };
      timer.Tick += (_, _) => {
        timer.Stop();
        this.RequestSemanticRanges();
      };
    }

    timer.Stop();
    timer.Start();
  }

  /// <summary>Asks for the ranges of the visible lines and a page above and below them.</summary>
  private void RequestSemanticRanges() {
    if (this.SemanticRangesSource is not { } source)
      return;

    var state = this.Async_;
    var token = Renew(ref state.Semantic).Token;
    var page = this.VisibleLines;
    var first = Math.Max(0, _topLine - page);
    var last = Math.Min(_lines.Count - 1, _topLine + (2 * page));
    var start = this.OffsetOf(first, 0);
    var end = this.OffsetOf(last, _lines[last].Length);
    var request = new SemanticRangesRequest(this.CurrentSnapshot, start, end - start);
    ++state.SemanticRequests;
    this.Await(Invoke(source, request, token), token, ranges => this.DeliverSemanticRanges(request, ranges));
  }

  /// <summary>Adopts arrived ranges for the current version; ranges for an older one are discarded and asked for again.</summary>
  private void DeliverSemanticRanges(SemanticRangesRequest request, IReadOnlyList<CodeToken>? ranges) {
    var state = this.Async_;
    if (request.Snapshot.Version != _version) {
      this.ScheduleSemanticRanges();
      return;
    }

    var held = state.SemanticRanges ??= new();
    held.Clear();
    var total = this.TextLength;
    foreach (var range in ranges ?? []) {
      var start = Math.Clamp(range.Start, 0, total);
      var length = Math.Clamp(range.Length, 0, total - start);
      var color = range.Color.IsEmpty ? this.ColorFor(range.Kind) : range.Color;
      if (length > 0)
        held.Add(new SemanticSegment(start, length, color));
    }

    state.CoveredVersion = _version;
    state.CoveredStart = request.StartOffset;
    state.CoveredEnd = request.StartOffset + request.Length;
    this.Invalidate();
  }

  /// <summary>On paint: asks for ranges when the visible text is not covered by those held.</summary>
  private void EnsureSemanticCoverage(int firstOffset, int lastOffset) {
    if (this.SemanticRangesSource is null)
      return;

    var state = this.Async_;
    if (state.SemanticTimer is { Enabled: true } || (state.Semantic is { IsCancellationRequested: false } && state.CoveredVersion != _version))
      return; // a request is due or under way

    if (state.CoveredVersion == _version && firstOffset >= state.CoveredStart && lastOffset <= state.CoveredEnd)
      return;

    this.ScheduleSemanticRanges();
  }

  /// <summary>Draws the columns [<paramref name="from"/>, <paramref name="to"/>) of a line whose tokens are
  /// overlaid by semantic ranges: merges both into one colour per character (in a reused buffer) and
  /// draws each run of one colour from <paramref name="x0"/>.</summary>
  private bool PaintSemanticLine(IGraphics g, int lineIndex, int lineStart, int from, int to, int x0, int y, int charWidth, int lineHeight) {
    if (_asyncState is not { SemanticRanges.Count: > 0 } state)
      return false;

    var text = _lines[lineIndex];
    var ranges = state.LineRanges;
    ranges.Clear();
    state.SemanticRanges.FindOverlappingSegments(lineStart, text.Length, ranges);
    if (ranges.Count == 0)
      return false;

    if (state.LineColors.Length < text.Length)
      state.LineColors = new Color[Math.Max(text.Length, state.LineColors.Length * 2)];

    var colors = state.LineColors.AsSpan(0, text.Length);
    colors.Fill(this.ForeColor);
    if (this.TokensFor(lineIndex) is { } tokens)
      foreach (var token in tokens) {
        var start = Math.Clamp(token.Start, 0, text.Length);
        var length = Math.Clamp(token.Length, 0, text.Length - start);
        colors.Slice(start, length).Fill(token.Color.IsEmpty ? this.ColorFor(token.Kind) : token.Color);
      }

    foreach (var range in ranges) {
      var start = Math.Clamp(range.StartOffset - lineStart, 0, text.Length);
      var end = Math.Clamp(range.EndOffset - lineStart, 0, text.Length);
      colors[start..end].Fill(range.Color);
    }

    ranges.Clear();
    var runStart = from;
    for (var i = from + 1; i <= to; ++i)
      if (i == to || colors[i] != colors[runStart]) {
        this.DrawSpan(g, text, runStart, i - runStart, colors[runStart], x0, from, y, charWidth, lineHeight);
        runStart = i;
      }

    return true;
  }

  // --- Hover -----------------------------------------------------------------------------------

  /// <summary>Asks <see cref="HoverSource"/> for the content under the resting pointer; it shows above
  /// the markers' own tips when it arrives while the pointer is still there.</summary>
  private bool RequestHover(int offset, Point point, string? markerTips) {
    if (this.HoverSource is not { } source)
      return false;

    var state = this.Async_;
    var token = Renew(ref state.Hover).Token;
    var request = new HoverRequest(this.CurrentSnapshot, offset);
    this.Await(Invoke(source, request, token), token, content => {
      if (request.Snapshot.Version != _version || _markerState is not { Hovering: true } hover || hover.HoverPoint != point)
        return;

      var text = string.IsNullOrEmpty(content) ? markerTips : markerTips is null ? content : content + "\n" + markerTips;
      if (!string.IsNullOrEmpty(text))
        this.ShowToolTip(text);
    });
    return true;
  }

  /// <summary>Cancels a pending hover request.</summary>
  private void CancelHoverRequest() {
    if (_asyncState is { } state)
      Cancel(ref state.Hover);
  }

  private void DisposeAsyncState() {
    if (_asyncState is not { } state)
      return;

    Cancel(ref state.Completion);
    Cancel(ref state.Semantic);
    Cancel(ref state.Hover);
    state.SemanticTimer?.Dispose();
    state.SemanticTimer = null;
  }
}
