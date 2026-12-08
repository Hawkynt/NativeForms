using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #146: a top-level item without a drop-down is a command on the bar, as Win32 menu bars allow. It
/// runs on a release over the press that started on it, or at once from its mnemonic or Enter, and
/// never opens an empty drop-down.
/// </summary>
[TestFixture]
internal sealed class MenuStripCommandItemTests {
  // Item spans with the headless 7-px font: "File" 0..44, "Edit" 44..88, "Direct" 88..146.
  private const int FileX = 5;
  private const int DirectX = 100;
  private const int Y = 5;

  private static MenuStrip Bar(out ToolStripMenuItem direct, out HeadlessCanvasPeer canvas, out HeadlessBackend backend, bool enabled = true) {
    var strip = new MenuStrip { Bounds = new(0, 0, 300, 24) };
    var file = new ToolStripMenuItem("&File");
    file.DropDownItems.Add(new ToolStripMenuItem("Open"));
    var edit = new ToolStripMenuItem("&Edit");
    edit.DropDownItems.Add(new ToolStripMenuItem("Undo"));
    direct = new ToolStripMenuItem("&Direct") { Enabled = enabled };
    strip.Items.AddRange(file, edit, direct);

    backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(strip);
    Application.Run(form, backend);
    canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    canvas.ScreenOrigin = new(100, 200);
    return strip;
  }

  [Test]
  public void Pressing_and_releasing_on_a_command_item_raises_Click_once() {
    var strip = Bar(out var direct, out var canvas, out var backend);
    var clicks = 0;
    direct.Click += (_, _) => ++clicks;

    canvas.RaiseMouseDown(DirectX, Y);
    var afterPress = clicks;
    canvas.RaiseMouseUp(DirectX, Y);

    Assert.Multiple(() => {
      Assert.That(afterPress, Is.Zero, "a press alone runs nothing");
      Assert.That(clicks, Is.EqualTo(1));
      Assert.That(strip.OpenIndex, Is.EqualTo(-1), "no drop-down opened");
      Assert.That(backend.Created.OfType<HeadlessPopupPeer>(), Is.Empty);
    });
  }

  [Test]
  public void Releasing_off_the_item_cancels_the_command() {
    Bar(out var direct, out var canvas, out _);
    var clicks = 0;
    direct.Click += (_, _) => ++clicks;

    canvas.RaiseMouseDown(DirectX, Y);
    canvas.RaiseMouseUp(250, Y); // past every item

    Assert.That(clicks, Is.Zero);
  }

  [Test]
  public void Releasing_on_a_command_item_the_press_did_not_start_on_runs_nothing() {
    Bar(out var direct, out var canvas, out _);
    var clicks = 0;
    direct.Click += (_, _) => ++clicks;

    canvas.RaiseMouseDown(250, Y);
    canvas.RaiseMouseUp(DirectX, Y);

    Assert.That(clicks, Is.Zero);
  }

  [Test]
  public void Alt_and_the_mnemonic_letter_run_the_command() {
    var strip = Bar(out var direct, out _, out _);
    var clicks = 0;
    direct.Click += (_, _) => ++clicks;

    var handled = strip.OpenMnemonic('D');

    Assert.Multiple(() => {
      Assert.That(handled, Is.True);
      Assert.That(clicks, Is.EqualTo(1));
    });
  }

  [Test]
  public void The_bare_mnemonic_letter_on_the_focused_bar_runs_the_command() {
    Bar(out var direct, out var canvas, out _);
    var clicks = 0;
    direct.Click += (_, _) => ++clicks;

    canvas.RaiseKeyPress('d');

    Assert.That(clicks, Is.EqualTo(1));
  }

  [Test]
  public void Enter_on_the_keyboard_hovered_command_item_runs_it() {
    Bar(out var direct, out var canvas, out _);
    var clicks = 0;
    direct.Click += (_, _) => ++clicks;

    canvas.RaiseKeyDown(Keys.Right); // File
    canvas.RaiseKeyDown(Keys.Right); // Edit
    canvas.RaiseKeyDown(Keys.Right); // Direct
    canvas.RaiseKeyDown(Keys.Enter);

    Assert.That(clicks, Is.EqualTo(1));
  }

  [Test]
  public void A_disabled_command_item_does_nothing() {
    var strip = Bar(out var direct, out var canvas, out _, enabled: false);
    var clicks = 0;
    direct.Click += (_, _) => ++clicks;

    canvas.RaiseMouseDown(DirectX, Y);
    canvas.RaiseMouseUp(DirectX, Y);
    var byMnemonic = strip.OpenMnemonic('D');
    canvas.RaiseKeyPress('d');

    Assert.Multiple(() => {
      Assert.That(clicks, Is.Zero);
      Assert.That(byMnemonic, Is.False, "a disabled item does not take the mnemonic");
    });
  }

  [Test]
  public void Clicking_a_command_item_while_a_menu_is_open_closes_the_menu_and_runs_the_command() {
    var strip = Bar(out var direct, out var canvas, out var backend);
    var clicks = 0;
    direct.Click += (_, _) => ++clicks;
    canvas.RaiseMouseDown(FileX, Y);
    canvas.RaiseMouseUp(FileX, Y);
    var popup = backend.Created.OfType<HeadlessPopupPeer>().Single();

    canvas.RaiseMouseDown(DirectX, Y);
    canvas.RaiseMouseUp(DirectX, Y);

    Assert.Multiple(() => {
      Assert.That(popup.IsShown, Is.False);
      Assert.That(strip.OpenIndex, Is.EqualTo(-1));
      Assert.That(clicks, Is.EqualTo(1));
    });
  }

  [Test]
  public void An_item_with_children_still_opens_its_menu_and_raises_no_Click() {
    var strip = Bar(out _, out var canvas, out var backend);
    var file = (ToolStripMenuItem)strip.Items[0];
    var clicks = 0;
    file.Click += (_, _) => ++clicks;

    canvas.RaiseMouseDown(FileX, Y);
    canvas.RaiseMouseUp(FileX, Y);
    strip.CloseDropDown();
    strip.OpenMnemonic('F');

    Assert.Multiple(() => {
      Assert.That(clicks, Is.Zero);
      Assert.That(strip.OpenIndex, Is.Zero);
      Assert.That(backend.Created.OfType<HeadlessPopupPeer>().Last().IsShown, Is.True, "each opening shows a fresh popup");
    });
  }
}
