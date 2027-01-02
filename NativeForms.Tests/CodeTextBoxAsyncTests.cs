using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hawkynt.NativeForms.Tests.Fakes;
using Hawkynt.NativeForms.Text;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="CodeTextBox"/>'s asynchronous providers: completion, semantic ranges and hover content
/// run on text snapshots under cancellation tokens; results are posted back through the backend's
/// loop and applied only while the text they were computed for is current.
/// </summary>
[TestFixture]
internal sealed class CodeTextBoxAsyncTests {
  private static CodeTextBox Create(out HeadlessCanvasPeer canvas, out HeadlessBackend backend) {
    var box = new CodeTextBox { Bounds = new(0, 0, 400, 200) };
    backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(box);
    Application.Run(form, backend);
    canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    return box;
  }

  /// <summary>A provider call the test answers by hand.</summary>
  private sealed class Pending<TRequest, TResult>(TRequest request, CancellationToken token) {
    public TRequest Request { get; } = request;
    public CancellationToken Token { get; } = token;
    public TaskCompletionSource<TResult> Answer { get; } = new();
  }

  private static (List<Pending<CompletionRequest, CompletionResult>> Calls, Func<CompletionRequest, CancellationToken, ValueTask<CompletionResult>> Source) CompletionRecorder() {
    var calls = new List<Pending<CompletionRequest, CompletionResult>>();
    return (calls, (request, token) => {
      var call = new Pending<CompletionRequest, CompletionResult>(request, token);
      calls.Add(call);
      return new ValueTask<CompletionResult>(call.Answer.Task);
    });
  }

  private static CompletionResult Items(params string[] texts) => new(texts.Select(t => new CodeCompletionItem(t)).ToArray());

  [Test]
  public void A_completion_superseded_by_typing_is_cancelled_and_never_shown() {
    var box = Create(out var canvas, out var backend);
    var (calls, source) = CompletionRecorder();
    box.CompletionSource = source;

    canvas.RaiseKeyPress('W');
    canvas.RaiseKeyPress('r');

    Assert.That(calls, Has.Count.EqualTo(2));
    Assert.That(calls[0].Token.IsCancellationRequested, Is.True, "the first request is cancelled");
    Assert.That(calls[1].Request.Prefix, Is.EqualTo("Wr"));

    calls[0].Answer.SetResult(Items("Wobble"));
    Assert.That(box.CompletionShownForTest, Is.False, "a superseded result is dropped");

    calls[1].Answer.SetResult(Items("Write", "WriteLine"));
    Assert.Multiple(() => {
      Assert.That(box.CompletionShownForTest, Is.True);
      Assert.That(box.CompletionsForTest, Is.EqualTo(new[] { "Write", "WriteLine" }));
      Assert.That(backend.PostedActions, Is.Not.Empty, "the result is marshalled through the loop");
    });
  }

  [Test]
  public void A_completion_result_arriving_after_the_text_changed_is_dropped() {
    var box = Create(out var canvas, out _);
    var (calls, source) = CompletionRecorder();
    box.CompletionSource = source;
    box.Text = "Co";
    box.Select(2, 0);

    box.ShowCompletion();
    box.SelectedText = "!"; // an edit that does not ask again
    calls[0].Answer.SetResult(Items("Console"));

    Assert.Multiple(() => {
      Assert.That(calls[0].Token.IsCancellationRequested, Is.True, "an edit cancels outstanding requests");
      Assert.That(box.CompletionShownForTest, Is.False);
    });
  }

  [Test]
  public void A_request_carries_the_snapshot_caret_and_trigger() {
    var box = Create(out var canvas, out _);
    var (calls, source) = CompletionRecorder();
    box.CompletionSource = source;
    box.CompletionTriggerCharacters = ".";
    box.Text = "Console";
    box.Select(7, 0);

    canvas.RaiseKeyPress('.');
    canvas.RaiseKeyDown(Keys.Space, KeyModifiers.Control);

    Assert.Multiple(() => {
      Assert.That(calls[0].Request.TriggerKind, Is.EqualTo(CompletionTriggerKind.TriggerCharacter));
      Assert.That(calls[0].Request.TriggerCharacter, Is.EqualTo('.'));
      Assert.That(calls[0].Request.CaretOffset, Is.EqualTo(8));
      Assert.That(calls[0].Request.WordStart, Is.EqualTo(8));
      Assert.That(calls[0].Request.Snapshot.GetText(), Is.EqualTo("Console."));
      Assert.That(calls[1].Request.TriggerKind, Is.EqualTo(CompletionTriggerKind.Invoked));
      Assert.That(calls[1].Request.Snapshot, Is.SameAs(calls[0].Request.Snapshot), "one snapshot per version");
    });
  }

  [Test]
  public void An_already_completed_answer_shows_at_once_and_accepting_replaces_the_word() {
    var box = Create(out var canvas, out var backend);
    box.CompletionSource = (request, _) => ValueTask.FromResult(Items(request.Prefix + "riteLine"));

    canvas.RaiseKeyPress('W');
    Assert.That(box.CompletionsForTest, Is.EqualTo(new[] { "WriteLine" }));

    backend.Created.OfType<HeadlessPopupPeer>().Last().RaiseKeyDown(Keys.Enter);
    Assert.Multiple(() => {
      Assert.That(box.Lines[0], Is.EqualTo("WriteLine"));
      Assert.That(box.CompletionShownForTest, Is.False);
    });
  }

  [Test]
  public void A_commit_character_accepts_the_selected_item_and_is_then_typed() {
    var box = Create(out var canvas, out var backend);
    box.CompletionSource = (request, _) => ValueTask.FromResult(new CompletionResult([new CodeCompletionItem("WriteLine") { CommitCharacters = "(.;" }]));

    canvas.RaiseKeyPress('W');
    backend.Created.OfType<HeadlessPopupPeer>().Last().RaiseKeyPress('.');

    Assert.Multiple(() => {
      Assert.That(box.Lines[0], Is.EqualTo("WriteLine."));
      Assert.That(box.SelectionStart, Is.EqualTo(10));
    });
  }

  [Test]
  public void A_character_that_is_not_a_commit_character_only_refilters() {
    var box = Create(out var canvas, out _);
    box.CompletionSource = (request, _) => ValueTask.FromResult(new CompletionResult([new CodeCompletionItem("Write" + request.Prefix) { CommitCharacters = "(" }]));

    canvas.RaiseKeyPress('W');
    canvas.RaiseKeyPress('x');

    Assert.Multiple(() => {
      Assert.That(box.Lines[0], Is.EqualTo("Wx"));
      Assert.That(box.CompletionsForTest, Is.EqualTo(new[] { "WriteWx" }));
    });
  }

  [Test]
  public void An_items_change_edits_outside_the_word_places_the_caret_and_undoes_in_one_step() {
    var box = Create(out var canvas, out var backend);
    CodeCompletionCommitRequest? asked = null;
    var item = new CodeCompletionItem("StringBuilder") {
      GetChange = (request, _) => {
        asked = request;
        return ValueTask.FromResult<CodeCompletionChange?>(new([
          new TextEdit(0, 0, "using System.Text;\n\n"),
          new TextEdit(request.WordStart, request.CaretOffset - request.WordStart, "StringBuilder()"),
        ], caretOffset: "using System.Text;\n\nvar b = new StringBuilder(".Length));
      },
    };
    box.Text = "var b = new Str";
    box.Select(15, 0);
    box.CompletionSource = (_, _) => ValueTask.FromResult(new CompletionResult([item]));

    box.ShowCompletion();
    backend.Created.OfType<HeadlessPopupPeer>().Last().RaiseKeyDown(Keys.Enter);

    Assert.Multiple(() => {
      Assert.That(asked!.WordStart, Is.EqualTo(12));
      Assert.That(asked.CaretOffset, Is.EqualTo(15));
      Assert.That(asked.CommitCharacter, Is.EqualTo('\0'));
      Assert.That(box.Text, Is.EqualTo("using System.Text;\n\nvar b = new StringBuilder()"));
      Assert.That(box.SelectionStart, Is.EqualTo("using System.Text;\n\nvar b = new StringBuilder(".Length));
    });

    box.Undo();
    Assert.That(box.Text, Is.EqualTo("var b = new Str"), "one undo step");
  }

  [Test]
  public void A_failing_change_falls_back_to_the_insert_text() {
    var box = Create(out var canvas, out var backend);
    var item = new CodeCompletionItem("Console") { InsertText = "Console", GetChange = (_, _) => throw new InvalidOperationException("boom") };
    box.CompletionSource = (_, _) => ValueTask.FromResult(new CompletionResult([item]));

    canvas.RaiseKeyPress('C');
    backend.Created.OfType<HeadlessPopupPeer>().Last().RaiseKeyDown(Keys.Enter);

    Assert.That(box.Lines[0], Is.EqualTo("Console"));
  }

  [Test]
  public void A_change_arriving_after_the_text_changed_is_dropped() {
    var box = Create(out var canvas, out var backend);
    var answer = new TaskCompletionSource<CodeCompletionChange?>();
    var item = new CodeCompletionItem("Console") { GetChange = (_, _) => new ValueTask<CodeCompletionChange?>(answer.Task) };
    box.CompletionSource = (_, _) => ValueTask.FromResult(new CompletionResult([item]));

    canvas.RaiseKeyPress('C');
    backend.Created.OfType<HeadlessPopupPeer>().Last().RaiseKeyDown(Keys.Enter);
    box.SelectedText = "!";
    answer.SetResult(new([new TextEdit(0, 1, "Console")]));

    Assert.That(box.Lines[0], Is.EqualTo("C!"));
  }

  [Test]
  public void A_faulting_or_cancelled_provider_shows_nothing() {
    var box = Create(out var canvas, out _);
    box.CompletionSource = (_, _) => throw new InvalidOperationException("boom");
    Assert.DoesNotThrow(() => canvas.RaiseKeyPress('a'));
    Assert.That(box.CompletionShownForTest, Is.False);

    box.CompletionSource = (_, _) => ValueTask.FromCanceled<CompletionResult>(new CancellationToken(true));
    Assert.DoesNotThrow(() => canvas.RaiseKeyPress('b'));
    Assert.That(box.CompletionShownForTest, Is.False);

    var failing = new TaskCompletionSource<CompletionResult>();
    box.CompletionSource = (_, _) => new ValueTask<CompletionResult>(failing.Task);
    canvas.RaiseKeyPress('c');
    Assert.DoesNotThrow(() => failing.SetException(new InvalidOperationException("late boom")));
    Assert.That(box.CompletionShownForTest, Is.False);
  }

  [Test]
  public void The_synchronous_providers_keep_working_unchanged() {
    var box = Create(out var canvas, out _);
    box.CompletionProvider = prefix => ["while", "write"];

    canvas.RaiseKeyPress('w');

    Assert.That(box.CompletionsForTest, Is.EqualTo(new[] { "while", "write" }));
  }

  // --- Semantic ranges -------------------------------------------------------------------------

  private static (List<Pending<SemanticRangesRequest, IReadOnlyList<CodeToken>>> Calls, Func<SemanticRangesRequest, CancellationToken, ValueTask<IReadOnlyList<CodeToken>>> Source) SemanticRecorder() {
    var calls = new List<Pending<SemanticRangesRequest, IReadOnlyList<CodeToken>>>();
    return (calls, (request, token) => {
      var call = new Pending<SemanticRangesRequest, IReadOnlyList<CodeToken>>(request, token);
      calls.Add(call);
      return new ValueTask<IReadOnlyList<CodeToken>>(call.Answer.Task);
    });
  }

  private static readonly Color Purple = Color.FromArgb(255, 0x80, 0x00, 0x80);

  [Test]
  public void Semantic_ranges_are_requested_debounced_and_painted_over_the_tokenizer() {
    var box = Create(out var canvas, out var backend);
    box.ShowLineNumbers = false;
    box.Text = "var list = Make();";
    box.Tokenizer = _ => [new CodeToken(0, 3, CodeTokenKind.Keyword)];
    var (calls, source) = SemanticRecorder();
    box.SemanticRangesSource = source;

    canvas.RaisePaint();
    Assert.That(calls, Is.Empty, "debounced, not asked on the first paint");
    var timer = box.SemanticTimerForTest!;
    Assert.That(timer.Enabled, Is.True);
    FireSemantic(backend);

    Assert.That(calls, Has.Count.EqualTo(1));
    Assert.That((calls[0].Request.StartOffset, calls[0].Request.Length), Is.EqualTo((0, 18)), "the visible text and a page around it");
    calls[0].Answer.SetResult([new CodeToken(11, 4, Purple)]); // "Make" as a method

    var g = canvas.RaisePaint();
    Assert.Multiple(() => {
      Assert.That(g.TextDraws.Select(t => t.Text), Does.Contain("Make"));
      Assert.That(g.Operations, Has.Some.StartsWith("text \"Make\" #FF800080"), "the semantic colour wins");
      Assert.That(g.Operations, Has.Some.StartsWith("text \"var\" #FF0000FF"), "the tokenizer's keyword colour stays");
    });
  }

  [Test]
  public void Semantic_ranges_for_an_old_version_are_discarded_and_asked_for_again() {
    var box = Create(out var canvas, out var backend);
    box.Text = "a b c";
    var (calls, source) = SemanticRecorder();
    box.SemanticRangesSource = source;
    canvas.RaisePaint();
    FireSemantic(backend);
    var version = calls[0].Request.Snapshot.Version;

    box.Select(0, 0);
    box.SelectedText = "x"; // the text moves on to a newer version
    Assert.That(box.TextVersion, Is.EqualTo(version + 1));

    calls[0].Answer.SetResult([new CodeToken(0, 1, Purple)]);
    Assert.That(box.SemanticRangesForTest, Is.Empty, "ranges for the old version are dropped");

    FireSemantic(backend);
    Assert.That(calls, Has.Count.EqualTo(2), "and asked for again");
    Assert.That(calls[1].Request.Snapshot.Version, Is.EqualTo(version + 1));
  }

  [Test]
  public void Held_semantic_ranges_follow_edits_until_fresh_ones_arrive() {
    var box = Create(out var canvas, out var backend);
    box.Text = "call Make";
    var (calls, source) = SemanticRecorder();
    box.SemanticRangesSource = source;
    canvas.RaisePaint();
    FireSemantic(backend);
    calls[0].Answer.SetResult([new CodeToken(5, 4, Purple)]);

    box.Select(0, 0);
    box.SelectedText = "  ";

    Assert.That(box.SemanticRangesForTest.Single().Start, Is.EqualTo(7));
  }

  /// <summary>Fires the debounce: the running headless timer started with the 250 ms semantic delay.</summary>
  private static void FireSemantic(HeadlessBackend backend) => backend.Timers.Last(t => t.IsRunning && t.StartedIntervals.LastOrDefault() == 250).FireTick();

  // --- Hover -----------------------------------------------------------------------------------

  [Test]
  public void Hover_content_shows_when_it_arrives_while_the_pointer_rests() {
    var box = Create(out var canvas, out var backend);
    box.ShowLineNumbers = false;
    box.Text = "Console.WriteLine();";
    var calls = new List<Pending<HoverRequest, string?>>();
    box.HoverSource = (request, token) => {
      var call = new Pending<HoverRequest, string?>(request, token);
      calls.Add(call);
      return new ValueTask<string?>(call.Answer.Task);
    };

    canvas.RaiseMouseMove(4 + (9 * 7) + 2, 5);
    backend.Timers.Single(t => t.StartedIntervals.Contains(500)).FireTick();
    Assert.That(calls.Single().Request.Offset, Is.EqualTo(9));

    calls[0].Answer.SetResult("void Console.WriteLine()");
    Assert.That(box.ToolTipShownForTest, Is.EqualTo("void Console.WriteLine()"));
  }

  [Test]
  public void Moving_the_pointer_cancels_a_pending_hover() {
    var box = Create(out var canvas, out var backend);
    box.ShowLineNumbers = false;
    box.Text = "Console.WriteLine();";
    var calls = new List<Pending<HoverRequest, string?>>();
    box.HoverSource = (request, token) => {
      var call = new Pending<HoverRequest, string?>(request, token);
      calls.Add(call);
      return new ValueTask<string?>(call.Answer.Task);
    };

    canvas.RaiseMouseMove(4 + 10, 5);
    backend.Timers.Single(t => t.StartedIntervals.Contains(500)).FireTick();
    canvas.RaiseMouseMove(4 + 40, 5);
    calls[0].Answer.SetResult("stale");

    Assert.Multiple(() => {
      Assert.That(calls[0].Token.IsCancellationRequested, Is.True);
      Assert.That(box.ToolTipShownForTest, Is.Null);
    });
  }

  [Test]
  public void Hover_content_shows_above_the_marker_tips() {
    var box = Create(out var canvas, out var backend);
    box.ShowLineNumbers = false;
    box.Text = "int unused = 1;";
    box.AddMarker(4, 6).ToolTipText = "CS0219: never used";
    box.HoverSource = (_, _) => ValueTask.FromResult<string?>("int unused");

    canvas.RaiseMouseMove(4 + (5 * 7) + 2, 5);
    backend.Timers.Single(t => t.StartedIntervals.Contains(500)).FireTick();

    Assert.That(box.ToolTipShownForTest, Is.EqualTo("int unused\nCS0219: never used"));
  }

  // --- Snapshot --------------------------------------------------------------------------------

  [Test]
  public void A_snapshot_is_immutable_and_maps_offsets() {
    var box = Create(out _, out _);
    box.Text = "ab\ncde\nf";

    var snapshot = box.CurrentSnapshot;
    box.Select(0, 0);
    box.SelectedText = "XYZ";

    Assert.Multiple(() => {
      Assert.That(snapshot.GetText(), Is.EqualTo("ab\ncde\nf"), "later edits do not reach it");
      Assert.That(snapshot.LineCount, Is.EqualTo(3));
      Assert.That(snapshot.Length, Is.EqualTo(8));
      Assert.That(snapshot.GetOffset(1, 2), Is.EqualTo(5));
      Assert.That(snapshot.GetPosition(5), Is.EqualTo((1, 2)));
      Assert.That(snapshot.GetPosition(3), Is.EqualTo((1, 0)));
      Assert.That(snapshot.GetText(1, 4), Is.EqualTo("b\ncd"));
      Assert.That(box.CurrentSnapshot, Is.Not.SameAs(snapshot));
      Assert.That(box.CurrentSnapshot.Version, Is.EqualTo(snapshot.Version + 1));
    });
  }

  [Test]
  public void A_snapshot_can_be_read_off_the_ui_thread() {
    var box = Create(out _, out _);
    box.Text = string.Join('\n', Enumerable.Range(0, 1000).Select(i => $"line {i}"));
    var snapshot = box.CurrentSnapshot;

    var text = Task.Run(() => snapshot.GetText(snapshot.GetOffset(500, 0), 8)).GetAwaiter().GetResult();

    Assert.That(text, Is.EqualTo("line 500"));
  }
}
