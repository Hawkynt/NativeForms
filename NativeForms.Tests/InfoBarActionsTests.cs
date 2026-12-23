using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="InfoBar.Actions"/> (#429): several action links laid out right to left before the close
/// button, each with its own <see cref="InfoBarAction.Click"/> and tip; <see cref="InfoBar.ToolTipText"/>
/// over the message; the legacy <see cref="InfoBar.ActionText"/> as a first implicit action; the
/// message ellipsizing before an action shrinks; Tab, Enter and Space between the actions.
/// </summary>
[TestFixture]
internal sealed class InfoBarActionsTests {
  private const int _Width = 400;
  private const int _Height = 40;

  // At 100 %: 7 px per character plus 8 px of padding on either side; the close zone is the last 26 px.
  private const int _CloseLeft = _Width - 26;

  private static InfoBar Create(out HeadlessCanvasPeer canvas, out HeadlessBackend backend, int width = _Width) {
    var bar = new InfoBar { Bounds = new(0, 0, width, _Height), Title = "Saved", Message = "Your changes are saved." };
    backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(bar);
    Application.Run(form, backend);
    canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    canvas.ScreenOrigin = new(50, 80);
    return bar;
  }

  private static Rectangle TextRectOf(RecordingGraphics g, string text)
      => g.TextRects.Single(t => t.Text == text).Bounds;

  private static HeadlessPopupPeer PopupOf(HeadlessBackend backend)
      => backend.Created.OfType<HeadlessPopupPeer>().Single();

  [Test]
  public void Two_actions_are_drawn_in_order_before_the_close_button() {
    var bar = Create(out var canvas, out _);
    bar.Actions.Add("Reload");
    bar.Actions.Add("Ignore");

    var g = canvas.RaisePaint();
    var reload = TextRectOf(g, "Reload");
    var ignore = TextRectOf(g, "Ignore");

    Assert.Multiple(() => {
      Assert.That(ignore.Right, Is.EqualTo(_CloseLeft), "the last action ends at the close zone");
      Assert.That(reload.Right, Is.EqualTo(ignore.Left), "the first action sits just before it");
      Assert.That(reload.Width, Is.EqualTo((6 * 7) + 16));
      Assert.That(g.Operations.FindIndex(o => o.StartsWith("text \"Reload\"")), Is.LessThan(g.Operations.FindIndex(o => o.StartsWith("text \"Ignore\""))));
    });
  }

  [Test]
  public void Clicking_each_action_raises_only_its_own_Click() {
    var bar = Create(out var canvas, out _);
    var reload = bar.Actions.Add("Reload");
    var ignore = bar.Actions.Add("Ignore");
    var reloads = 0;
    var ignores = 0;
    var legacy = 0;
    reload.Click += (_, _) => ++reloads;
    ignore.Click += (_, _) => ++ignores;
    bar.ActionClicked += (_, _) => ++legacy;

    canvas.RaiseMouseDown(_CloseLeft - 1, 20);
    Assert.That((reloads, ignores), Is.EqualTo((0, 1)));

    canvas.RaiseMouseDown(_CloseLeft - 58 - 1, 20);
    Assert.Multiple(() => {
      Assert.That((reloads, ignores), Is.EqualTo((1, 1)));
      Assert.That(legacy, Is.Zero, "a collection action is not the legacy action");
    });
  }

  [Test]
  public void Click_reports_the_action_as_sender() {
    var bar = Create(out var canvas, out _);
    var reload = bar.Actions.Add("Reload");
    object? sender = null;
    reload.Click += (s, _) => sender = s;

    canvas.RaiseMouseDown(_CloseLeft - 1, 20);

    Assert.That(sender, Is.SameAs(reload));
  }

  [Test]
  public void The_legacy_action_comes_first_and_keeps_raising_ActionClicked() {
    var bar = Create(out var canvas, out _);
    bar.ActionText = "Undo";
    var extra = bar.Actions.Add("Details");
    var legacy = 0;
    var details = 0;
    bar.ActionClicked += (_, _) => ++legacy;
    extra.Click += (_, _) => ++details;

    var g = canvas.RaisePaint();
    var undo = TextRectOf(g, "Undo");
    var detailsRect = TextRectOf(g, "Details");
    Assert.That(undo.Right, Is.EqualTo(detailsRect.Left), "the implicit action is the first, leftmost one");

    canvas.RaiseMouseDown(undo.Left, 20);
    Assert.That((legacy, details), Is.EqualTo((1, 0)));
    Assert.That(bar.Actions, Has.Count.EqualTo(1), "the implicit action is not part of the collection");
  }

  [Test]
  public void ActionText_alone_keeps_todays_layout() {
    var bar = Create(out var canvas, out _);
    bar.ActionText = "Undo";

    var g = canvas.RaisePaint();

    Assert.That(TextRectOf(g, "Undo"), Is.EqualTo(new Rectangle(330, 0, 44, _Height)));
  }

  [Test]
  public void Without_actions_the_message_uses_the_full_width() {
    var bar = Create(out var canvas, out _);

    var g = canvas.RaisePaint();
    var message = TextRectOf(g, bar.Message);

    Assert.That(message.Right, Is.EqualTo(_CloseLeft - 8), "the message runs up to the close zone's padding");
  }

  [Test]
  public void Actions_wider_than_the_bar_stay_whole_and_the_message_ellipsizes() {
    var bar = Create(out var canvas, out _, width: 300);
    bar.Message = "A very long message that cannot possibly fit next to all those actions.";
    bar.Actions.Add("Reload from disk");
    bar.Actions.Add("Keep mine");

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(TextRectOf(g, "Reload from disk").Width, Is.EqualTo((16 * 7) + 16), "the action keeps its full width");
      Assert.That(TextRectOf(g, "Keep mine").Width, Is.EqualTo((9 * 7) + 16));
      Assert.That(g.DrewText(bar.Message), Is.False, "the message no longer fits whole");
      Assert.That(g.TextDraws.Exists(t => t.Text.EndsWith('…')), Is.True, string.Join("\n", g.Operations));
    });
  }

  [Test]
  public void A_message_that_does_not_fit_ellipsizes_within_its_area() {
    var bar = Create(out var canvas, out _);
    bar.Message = new string('x', 60);
    bar.Actions.Add("Reload");

    var g = canvas.RaisePaint();
    var drawn = g.TextDraws.Single(t => t.Text.StartsWith("xxx")).Text;
    var rect = TextRectOf(g, drawn);

    Assert.Multiple(() => {
      Assert.That(drawn, Does.EndWith("…"));
      Assert.That(drawn.Length * 7, Is.LessThanOrEqualTo(rect.Width));
      Assert.That(rect.Right, Is.LessThanOrEqualTo(_CloseLeft - 58 - 8));
    });
  }

  [Test]
  public void Adding_a_null_action_throws() {
    var bar = new InfoBar();

    Assert.Multiple(() => {
      Assert.Throws<ArgumentNullException>(() => bar.Actions.Add((InfoBarAction)null!));
      Assert.Throws<ArgumentNullException>(() => bar.Actions.Insert(0, null!));
    });
  }

  [Test]
  public void The_collection_is_ordered_and_editable() {
    var bar = new InfoBar();
    var a = bar.Actions.Add("A");
    var c = bar.Actions.Add("C");
    var b = new InfoBarAction("B");
    bar.Actions.Insert(1, b);

    Assert.That(bar.Actions, Is.EqualTo(new[] { a, b, c }));

    Assert.That(bar.Actions.Remove(a), Is.True);
    bar.Actions.RemoveAt(0);
    Assert.Multiple(() => {
      Assert.That(bar.Actions, Is.EqualTo(new[] { c }));
      Assert.That(bar.Actions.IndexOf(c), Is.Zero);
      Assert.That(bar.Actions.Contains(b), Is.False);
    });

    bar.Actions.Clear();
    Assert.That(bar.Actions, Is.Empty);
  }

  [Test]
  public void Renaming_an_action_repaints_the_bar() {
    var bar = Create(out var canvas, out _);
    var action = bar.Actions.Add("Reload");
    canvas.RaisePaint();
    var before = canvas.InvalidateCount;

    action.Text = "Reload now";

    Assert.That(canvas.InvalidateCount, Is.GreaterThan(before));
  }

  // ---- tooltips ---------------------------------------------------------------------------------

  [Test]
  public void Hovering_an_action_shows_its_tip() {
    var bar = Create(out var canvas, out var backend);
    bar.Actions.Add("Reload").ToolTipText = "Read the file again";
    bar.Actions.Add("Ignore").ToolTipText = "Keep the edited text";

    canvas.RaiseMouseMove(_CloseLeft - 1, 20);
    var timer = backend.Timers.Single();
    Assert.That(timer.StartedIntervals, Is.EqualTo(new[] { 500 }));

    timer.FireTick();
    var popup = PopupOf(backend);
    Assert.Multiple(() => {
      Assert.That(popup.IsShown, Is.True);
      Assert.That(popup.RaisePaint().DrewText("Keep the edited text"), Is.True);
    });

    canvas.RaiseMouseMove(_CloseLeft - 58 - 1, 20); // the first action
    Assert.That(popup.IsShown, Is.False, "the previous tip goes with the hover");
    timer.FireTick();
    Assert.That(popup.RaisePaint().DrewText("Read the file again"), Is.True);
  }

  [Test]
  public void Hovering_the_message_shows_the_bars_tip() {
    var bar = Create(out var canvas, out var backend);
    bar.ToolTipText = "Saved to disk";
    bar.Actions.Add("Reload").ToolTipText = "Read the file again";

    canvas.RaiseMouseMove(100, 20);
    backend.Timers.Single().FireTick();

    Assert.That(PopupOf(backend).RaisePaint().DrewText("Saved to disk"), Is.True);
  }

  [Test]
  public void Leaving_or_pressing_hides_the_tip() {
    var bar = Create(out var canvas, out var backend);
    bar.ToolTipText = "Saved to disk";

    canvas.RaiseMouseMove(100, 20);
    backend.Timers.Single().FireTick();
    var popup = PopupOf(backend);
    Assert.That(popup.IsShown, Is.True);

    canvas.RaiseMouseLeave();
    Assert.That(popup.IsShown, Is.False);

    canvas.RaiseMouseMove(100, 20);
    backend.Timers.Single().FireTick();
    canvas.RaiseMouseDown(100, 20);
    Assert.That(popup.IsShown, Is.False);
  }

  [Test]
  public void Without_any_tip_text_hovering_arms_nothing() {
    var bar = Create(out var canvas, out var backend);
    bar.Actions.Add("Reload");

    canvas.RaiseMouseMove(100, 20);
    canvas.RaiseMouseMove(_CloseLeft - 1, 20);

    Assert.That(backend.Timers, Is.Empty);
  }

  // ---- keyboard ---------------------------------------------------------------------------------

  [Test]
  public void A_bar_without_actions_is_no_tab_stop() {
    var bar = Create(out _, out _);

    Assert.That(bar.TabStop, Is.False);

    bar.Actions.Add("Reload");
    Assert.That(bar.TabStop, Is.True);
  }

  [Test]
  public void Tab_moves_between_actions_and_Enter_or_Space_activates_the_focused_one() {
    var bar = Create(out var canvas, out _);
    var reload = bar.Actions.Add("Reload");
    var ignore = bar.Actions.Add("Ignore");
    var reloads = 0;
    var ignores = 0;
    reload.Click += (_, _) => ++reloads;
    ignore.Click += (_, _) => ++ignores;
    bar.Focus();

    canvas.RaiseKeyDown(Keys.Enter);
    Assert.That((reloads, ignores), Is.EqualTo((1, 0)), "focus arrives on the first action");

    canvas.RaiseKeyDown(Keys.Tab);
    canvas.RaiseKeyDown(Keys.Space);
    Assert.That((reloads, ignores), Is.EqualTo((1, 1)), "Tab moved to the second action");

    canvas.RaiseKeyDown(Keys.Tab, KeyModifiers.Shift);
    canvas.RaiseKeyDown(Keys.Space);
    Assert.That((reloads, ignores), Is.EqualTo((2, 1)), "Shift+Tab moved back");
  }

  [Test]
  public void Tab_on_the_last_action_leaves_the_bar() {
    var bar = Create(out var canvas, out _);
    var next = new Button { Bounds = new(0, 50, 80, 24), Text = "Next" };
    bar.FindForm()!.Controls.Add(next);
    bar.Actions.Add("Reload");
    bar.Actions.Add("Ignore");
    bar.Focus();

    canvas.RaiseKeyDown(Keys.Tab);
    Assert.That(bar.Focused, Is.True, "the first Tab stays inside");

    canvas.RaiseKeyDown(Keys.Tab);
    Assert.That(bar.Focused, Is.False, "the second Tab moves on");
  }

  [Test]
  public void The_focused_action_wears_the_focus_ring() {
    var bar = Create(out var canvas, out _);
    bar.Actions.Add("Reload");
    bar.Actions.Add("Ignore");

    var unfocused = canvas.RaisePaint();
    var ring = GlyphRendererFocusColor(bar);
    Assert.That(unfocused.Operations.Exists(o => o.StartsWith($"rect {ring}")), Is.False);

    bar.Focus();
    canvas.RaiseKeyDown(Keys.Tab);
    var g = canvas.RaisePaint();
    var ignore = TextRectOf(g, "Ignore");

    Assert.That(g.Operations.Exists(o => o.StartsWith($"rect {ring} {ignore.X + 2},")), Is.True, string.Join("\n", g.Operations));
  }

  [Test]
  public void The_legacy_action_is_reachable_by_keyboard() {
    var bar = Create(out var canvas, out _);
    bar.ActionText = "Undo";
    var legacy = 0;
    bar.ActionClicked += (_, _) => ++legacy;
    bar.Focus();

    canvas.RaiseKeyDown(Keys.Enter);

    Assert.That(legacy, Is.EqualTo(1));
  }

  // ---- footprint --------------------------------------------------------------------------------

  [Test]
  public void A_repaint_allocates_nothing() {
    var bar = Create(out var canvas, out _);
    bar.ActionText = "Undo";
    bar.Actions.Add("Reload").ToolTipText = "Read the file again";
    bar.Actions.Add("Ignore");
    bar.Message = new string('x', 60); // ellipsized, so the trim cache is on the path too
    bar.Focus();
    var graphics = new NullGraphics();
    canvas.RaisePaint(graphics); // warm up JIT and the ellipsis cache

    var before = GC.GetAllocatedBytesForCurrentThread();
    canvas.RaisePaint(graphics);
    canvas.RaisePaint(graphics);
    var bytes = GC.GetAllocatedBytesForCurrentThread() - before;

    Assert.That(bytes, Is.Zero);
  }

  private static string GlyphRendererFocusColor(InfoBar bar) {
    var g = new RecordingGraphics();
    Drawing.GlyphRenderer.DrawFocusRing(g, bar.Theme, new Rectangle(0, 0, 1, 1));
    return g.Operations.Single().Split(' ')[1];
  }
}
