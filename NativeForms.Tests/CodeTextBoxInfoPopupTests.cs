using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="CodeTextBox"/> signature help and quick info: asynchronous sources, passive popups that
/// keep the editor's focus, overload cycling with the current parameter bold, closing when the caret
/// leaves the argument list, and rich hover content that hides when the pointer leaves.
/// </summary>
[TestFixture]
internal sealed class CodeTextBoxInfoPopupTests {
  private static CodeTextBox Create(out HeadlessCanvasPeer canvas, out HeadlessBackend backend) {
    var box = new CodeTextBox { Bounds = new(0, 0, 400, 300) };
    backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(box);
    Application.Run(form, backend);
    canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    return box;
  }

  private static readonly CodeSignature _OneArg = new("Foo(int a)", [new("int a")]);
  private static readonly CodeSignature _TwoArgs = new("Foo(int a, string b)", [new("int a"), new("string b", "The name.")], "Does foo.");

  /// <summary>Two overloads while the caret is inside <c>Foo( … )</c>; the parameter is the number of commas before the caret.</summary>
  private static ValueTask<SignatureHelp?> FooSignatures(SignatureHelpRequest request, CancellationToken token) {
    var text = request.Snapshot.GetText(0, request.CaretOffset);
    var open = text.LastIndexOf("Foo(", StringComparison.Ordinal);
    if (open < 0 || text.IndexOf(')', open) >= 0)
      return ValueTask.FromResult<SignatureHelp?>(null);

    var commas = text[open..].Count(c => c == ',');
    return ValueTask.FromResult<SignatureHelp?>(new([_OneArg, _TwoArgs], commas > 0 ? 1 : 0, commas));
  }

  private static HeadlessPopupPeer Popup(HeadlessBackend backend) => backend.Created.OfType<HeadlessPopupPeer>().Last();

  private static void Type(HeadlessCanvasPeer canvas, string text) {
    foreach (var c in text)
      canvas.RaiseKeyPress(c);
  }

  [Test]
  public void Typing_into_the_second_argument_of_two_overloads_shows_2_of_2_with_the_parameter_bold() {
    var box = Create(out var canvas, out var backend);
    box.AutoCloseBrackets = false;
    box.SignatureHelpSource = FooSignatures;

    Type(canvas, "Foo(1, ");

    Assert.That(box.SignatureStateForTest, Is.EqualTo((1, 2, 1)), "the overload with two parameters, its second");
    var popup = Popup(backend);
    Assert.That(popup.LightDismiss, Is.False, "passive: the editor keeps the keyboard");
    var g = popup.RaisePaint();
    Assert.Multiple(() => {
      Assert.That(string.Concat(g.TextDraws.Select(t => t.Text)), Does.StartWith("2 of 2  Foo(int a, string b)"));
      Assert.That(g.TextDraws.Where(t => t.Font.Style.HasFlag(FontStyle.Bold)).Select(t => t.Text.Trim()), Is.EquivalentTo(new[] { "string", "b", "string", "b:" }), "parameter 2 is bold, in the label and its documentation");
    });
  }

  [Test]
  public void Foo_1_comma_with_two_overloads_shows_1_of_2_with_parameter_2_bold_and_down_shows_overload_2() {
    var box = Create(out var canvas, out var backend);
    box.AutoCloseBrackets = false;
    box.SignatureHelpSource = (_, _) => ValueTask.FromResult<SignatureHelp?>(new([_TwoArgs, _OneArg], ActiveSignature: 0, ActiveParameter: 1));

    Type(canvas, "Foo(1, ");

    var g = Popup(backend).RaisePaint();
    Assert.Multiple(() => {
      Assert.That(string.Concat(g.TextDraws.Select(t => t.Text)), Does.StartWith("1 of 2  Foo(int a, string b)"));
      Assert.That(g.TextDraws.Where(t => t.Font.Style.HasFlag(FontStyle.Bold)).Select(t => t.Text.Trim()), Does.Contain("string").And.Contain("b"), "parameter 2 is bold");
    });

    canvas.RaiseKeyDown(Keys.Down);
    Assert.That(box.SignatureStateForTest?.Overload, Is.EqualTo(1), "overload 2");
    g = Popup(backend).RaisePaint();
    Assert.That(string.Concat(g.TextDraws.Select(t => t.Text)), Does.StartWith("2 of 2  Foo(int a)"));
  }

  [Test]
  public void Up_and_down_cycle_the_overloads() {
    var box = Create(out var canvas, out _);
    box.AutoCloseBrackets = false;
    box.SignatureHelpSource = FooSignatures;
    Type(canvas, "Foo(");
    Assert.That(box.SignatureStateForTest, Is.EqualTo((0, 2, 0)), "1 of 2");

    canvas.RaiseKeyDown(Keys.Down);
    Assert.That(box.SignatureStateForTest?.Overload, Is.EqualTo(1), "Down shows overload 2");
    Assert.That(box.CaretLine, Is.Zero, "and did not move the caret");

    canvas.RaiseKeyDown(Keys.Down);
    Assert.That(box.SignatureStateForTest?.Overload, Is.EqualTo(0), "wraps around");
    canvas.RaiseKeyDown(Keys.Up);
    Assert.That(box.SignatureStateForTest?.Overload, Is.EqualTo(1));
  }

  [Test]
  public void Moving_the_caret_out_of_the_argument_list_closes_the_popup() {
    var box = Create(out var canvas, out _);
    box.AutoCloseBrackets = false;
    box.SignatureHelpSource = FooSignatures;
    Type(canvas, "x = Foo(1");
    Assert.That(box.SignatureHelpVisible, Is.True);

    canvas.RaiseKeyDown(Keys.Home);

    Assert.That(box.SignatureHelpVisible, Is.False);
  }

  [Test]
  public void A_closing_parenthesis_or_escape_closes_the_popup() {
    var box = Create(out var canvas, out _);
    box.AutoCloseBrackets = false;
    box.SignatureHelpSource = FooSignatures;

    Type(canvas, "Foo(1)");
    Assert.That(box.SignatureHelpVisible, Is.False);

    Type(canvas, "; Foo(");
    Assert.That(box.SignatureHelpVisible, Is.True);
    canvas.RaiseKeyDown(Keys.Escape);
    Assert.That(box.SignatureHelpVisible, Is.False);
  }

  [Test]
  public void Ctrl_shift_space_asks_at_the_caret() {
    var box = Create(out var canvas, out _);
    box.SignatureHelpSource = FooSignatures;
    box.Text = "Foo(1, 2";
    box.Select(8, 0);

    canvas.RaiseKeyDown(Keys.Space, KeyModifiers.Control | KeyModifiers.Shift);

    Assert.That(box.SignatureStateForTest, Is.EqualTo((1, 2, 1)));
  }

  [Test]
  public void A_stale_answer_is_dropped() {
    var box = Create(out var canvas, out _);
    box.AutoCloseBrackets = false;
    var pending = new TaskCompletionSource<SignatureHelp?>();
    box.SignatureHelpSource = (_, _) => new ValueTask<SignatureHelp?>(pending.Task);
    Type(canvas, "Foo(");

    Type(canvas, "1"); // the text moved on before the answer came
    pending.SetResult(new([_OneArg]));

    Assert.That(box.SignatureHelpVisible, Is.False);
  }

  [Test]
  public void Quick_info_shows_after_the_hover_delay_and_hides_when_the_pointer_leaves() {
    var box = Create(out var canvas, out var backend);
    box.Text = "var total = 1;";
    box.QuickInfoSource = (request, _) => ValueTask.FromResult<IReadOnlyList<QuickInfoBlock>?>(
        request.Snapshot.GetText(request.Offset, 1) == "t"
            ? [QuickInfoBlock.Code("int total"), QuickInfoBlock.Separator, QuickInfoBlock.Paragraph(new("A ", Bold: true), new("running total."))]
            : null);

    canvas.RaiseMouseMove(30 + (4 * 7) + 3, 5); // over the 't' of total
    Assert.That(box.QuickInfoVisible, Is.False, "not before the delay");
    backend.Timers.Last(t => t.IsRunning && t.StartedIntervals.LastOrDefault() == 500).FireTick();

    Assert.That(box.QuickInfoVisible, Is.True);
    var g = Popup(backend).RaisePaint();
    Assert.That(g.TextDraws.Select(t => t.Text.Trim()), Is.SupersetOf(new[] { "int total", "A", "running", "total." }));

    canvas.RaiseMouseLeave();
    Assert.That(box.QuickInfoVisible, Is.False);
  }

  [Test]
  public void Long_quick_info_wraps_at_the_maximum_width() {
    var box = Create(out _, out var backend);
    box.Text = "x";
    var words = string.Join(' ', Enumerable.Repeat("word", 40)); // 40 × 5 chars × 7 px = 1400 px
    box.QuickInfoSource = (_, _) => ValueTask.FromResult<IReadOnlyList<QuickInfoBlock>?>([QuickInfoBlock.Paragraph(new QuickInfoRun(words))]);

    box.ShowQuickInfo();

    var popup = Popup(backend);
    var size = popup.ShowCalls[^1].Size;
    Assert.Multiple(() => {
      Assert.That(size.Width, Is.LessThanOrEqualTo(500));
      Assert.That(size.Height, Is.GreaterThan(3 * 16), "several rows");
    });
  }
}
