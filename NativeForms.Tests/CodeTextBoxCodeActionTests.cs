using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="CodeTextBox"/> code actions: a debounced asynchronous source, the lightbulb on the caret
/// line, the Ctrl+. / Alt+Enter menu grouped by kind with submenus and a diff preview, edits applied as
/// one undo step, and stale answers discarded and asked for again.
/// </summary>
[TestFixture]
internal sealed class CodeTextBoxCodeActionTests {
  private const string _Text = "int x = 1;\nvar y = x;\n";

  private static CodeTextBox Create(out HeadlessCanvasPeer canvas, out HeadlessBackend backend) {
    var box = new CodeTextBox { Bounds = new(0, 0, 400, 300) };
    backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(box);
    Application.Run(form, backend);
    canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    return box;
  }

  private static ValueTask<IReadOnlyList<TextEdit>?> Edits(params TextEdit[] edits) => ValueTask.FromResult<IReadOnlyList<TextEdit>?>(edits);

  /// <summary>A refactoring listed before a fix: the menu still shows the fix first.</summary>
  private static readonly IReadOnlyList<CodeAction> _TwoActions = [
    new("Use explicit type", CodeActionKind.Refactor) { GetEdits = _ => Edits(new TextEdit(11, 3, "int")) },
    new("Rename x to count") { GetEdits = _ => Edits(new TextEdit(4, 1, "count"), new TextEdit(19, 1, "count")) },
  ];

  /// <summary>Settles the debounce: paints (which notices the caret's span), then fires the code-action timer.</summary>
  private static void Settle(HeadlessCanvasPeer canvas, HeadlessBackend backend) {
    canvas.RaisePaint();
    backend.Timers.Last(t => t.IsRunning && t.StartedIntervals.LastOrDefault() == 300).FireTick();
  }

  private static HeadlessPopupPeer Menu(HeadlessBackend backend) => backend.Created.OfType<HeadlessPopupPeer>().First(p => p.LightDismiss);

  private static CodeTextBox WithActions(out HeadlessCanvasPeer canvas, out HeadlessBackend backend, IReadOnlyList<CodeAction> actions) {
    var box = Create(out canvas, out backend);
    box.Text = _Text;
    box.Select(5, 0);
    box.CodeActionsSource = (_, _) => ValueTask.FromResult<IReadOnlyList<CodeAction>?>(actions);
    return box;
  }

  [Test]
  public void Two_actions_show_the_lightbulb_and_ctrl_period_lists_both_fixes_first() {
    var box = WithActions(out var canvas, out var backend, _TwoActions);
    Settle(canvas, backend);

    Assert.That(box.LightbulbVisible, Is.True);
    var g = canvas.RaisePaint();
    Assert.That(g.Operations.Any(o => o.StartsWith("fillellipse #FFF2C811", StringComparison.Ordinal)), Is.True, "the bulb is drawn in the margin");

    canvas.RaiseKeyDown(Keys.OemPeriod, KeyModifiers.Control);

    Assert.That(box.CodeActionsVisible, Is.True);
    Assert.That(box.CodeActionMenuForTest, Is.EqualTo(new[] { "Rename x to count", "Use explicit type" }));
    var menu = Menu(backend).RaisePaint();
    Assert.That(menu.TextDraws.Select(t => t.Text), Is.SupersetOf(new[] { "Rename x to count", "Use explicit type" }));
  }

  [Test]
  public void The_source_is_asked_only_after_the_caret_rests() {
    var box = WithActions(out var canvas, out var backend, _TwoActions);
    canvas.RaisePaint();
    canvas.RaiseKeyDown(Keys.Right);
    canvas.RaisePaint();
    Assert.That(box.CodeActionQueriesForTest, Is.Zero, "not while the caret moves");

    Settle(canvas, backend);
    Assert.That(box.CodeActionQueriesForTest, Is.EqualTo(1));

    canvas.RaiseKeyDown(Keys.Down);
    canvas.RaisePaint();
    Assert.That(box.LightbulbVisible, Is.False, "the answer was for the old caret");
  }

  [Test]
  public void An_action_with_three_edits_is_applied_as_one_undo_step() {
    IReadOnlyList<CodeAction> actions = [
      new("Rename x to count") { GetEdits = _ => Edits(new TextEdit(4, 1, "count"), new TextEdit(19, 1, "count"), new TextEdit(22, 0, "// renamed")) },
    ];
    var box = WithActions(out var canvas, out var backend, actions);
    Settle(canvas, backend);

    canvas.RaiseKeyDown(Keys.Enter, KeyModifiers.Alt);
    Menu(backend).RaiseKeyDown(Keys.Enter);

    Assert.That(box.Text, Is.EqualTo("int count = 1;\nvar y = count;\n// renamed"));
    Assert.That(box.CodeActionsVisible, Is.False);
    box.Undo();
    Assert.That(box.Text, Is.EqualTo(_Text), "one undo takes back all three");
  }

  [Test]
  public void A_stale_action_is_discarded_and_asked_for_again() {
    var pending = new TaskCompletionSource<IReadOnlyList<TextEdit>?>();
    IReadOnlyList<CodeAction> actions = [new("Slow fix") { GetEdits = _ => new ValueTask<IReadOnlyList<TextEdit>?>(pending.Task) }];
    var box = WithActions(out var canvas, out var backend, actions);
    Settle(canvas, backend);
    canvas.RaiseKeyDown(Keys.OemPeriod, KeyModifiers.Control);
    Menu(backend).RaiseKeyDown(Keys.Enter);
    var asked = box.CodeActionQueriesForTest;

    canvas.RaiseKeyPress('z'); // the document changes before the edits arrive
    pending.SetResult([new TextEdit(0, 3, "long")]);

    Assert.That(box.Text, Is.EqualTo("int xz = 1;\nvar y = x;\n"), "the stale edits were discarded");
    Assert.That(box.CodeActionQueriesForTest, Is.EqualTo(asked + 1), "and the actions asked for again");
  }

  [Test]
  public void Ctrl_period_after_an_edit_asks_again_instead_of_listing_the_old_actions() {
    var calls = 0;
    var box = Create(out var canvas, out var backend);
    box.Text = _Text;
    box.Select(5, 0);
    box.CodeActionsSource = (_, _) => ValueTask.FromResult<IReadOnlyList<CodeAction>?>([new CodeAction($"Answer {++calls}")]);
    Settle(canvas, backend);

    canvas.RaiseKeyPress('z');
    canvas.RaiseKeyDown(Keys.OemPeriod, KeyModifiers.Control);

    Assert.That(box.CodeActionMenuForTest, Is.EqualTo(new[] { "Answer 2" }));
    Assert.That(box.Text, Does.Not.Contain("."), "Ctrl+. typed nothing");
  }

  [Test]
  public void The_selected_entry_previews_its_edits_as_removed_and_added_lines() {
    var box = WithActions(out var canvas, out var backend, _TwoActions);
    Settle(canvas, backend);
    canvas.RaiseKeyDown(Keys.OemPeriod, KeyModifiers.Control);

    Assert.That(box.CodeActionPreviewForTest, Is.EqualTo(new[] { "-int x = 1;", "-var y = x;", "+int count = 1;", "+var y = count;" }));

    Menu(backend).RaiseMouseMove(10, 16 + 3); // over the second entry
    Assert.That(box.CodeActionPreviewForTest, Is.EqualTo(new[] { "-var y = x;", "+int y = x;" }));
  }

  [Test]
  public void A_host_preview_text_is_shown_as_given() {
    IReadOnlyList<CodeAction> actions = [new("Add using") { Preview = "+using System;\n namespace Demo;" }];
    var box = WithActions(out var canvas, out var backend, actions);
    Settle(canvas, backend);
    canvas.RaiseKeyDown(Keys.OemPeriod, KeyModifiers.Control);

    Assert.That(box.CodeActionPreviewForTest, Is.EqualTo(new[] { "+using System;", " namespace Demo;" }));
  }

  [Test]
  public void Nested_actions_open_as_a_submenu_and_left_goes_back() {
    IReadOnlyList<CodeAction> actions = [
      new("Extract", CodeActionKind.Refactor) {
        Children = [new("Extract method", CodeActionKind.Refactor), new("Extract local", CodeActionKind.Refactor)],
      },
    ];
    var box = WithActions(out var canvas, out var backend, actions);
    Settle(canvas, backend);
    canvas.RaiseKeyDown(Keys.OemPeriod, KeyModifiers.Control);
    var menu = Menu(backend);

    menu.RaiseKeyDown(Keys.Right);
    Assert.That(box.CodeActionMenuForTest, Is.EqualTo(new[] { "Extract method", "Extract local" }));

    menu.RaiseKeyDown(Keys.Left);
    Assert.That(box.CodeActionMenuForTest, Is.EqualTo(new[] { "Extract" }));

    menu.RaiseKeyDown(Keys.Escape);
    Assert.That(box.CodeActionsVisible, Is.False);
  }

  [Test]
  public void A_click_on_the_lightbulb_opens_the_menu() {
    var box = WithActions(out var canvas, out var backend, _TwoActions);
    Settle(canvas, backend);

    canvas.RaiseMouseDown(4, 5);

    Assert.That(box.CodeActionsVisible, Is.True);
  }

  [Test]
  public void Without_a_source_there_is_no_margin_and_no_menu() {
    var box = Create(out var canvas, out _);
    box.Text = _Text;

    canvas.RaiseKeyDown(Keys.OemPeriod, KeyModifiers.Control);

    Assert.Multiple(() => {
      Assert.That(box.CodeActionsVisible, Is.False);
      Assert.That(box.LightbulbVisible, Is.False);
      Assert.That(box.GetCharIndexFromPosition(new(30 + 1, 2)), Is.Zero, "the text still starts where it did");
    });
  }
}
