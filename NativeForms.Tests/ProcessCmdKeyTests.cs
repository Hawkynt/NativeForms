using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>#770: <c>ProcessCmdKey</c> and <c>ProcessDialogKey(Keys)</c>, the Windows Forms key preprocessing, up the parent chain.</summary>
[TestFixture]
internal sealed class ProcessCmdKeyTests {
  private sealed class ShortcutForm : Form {
    public List<string> Log { get; } = [];
    public Keys Claim { get; set; } = Keys.Control | Keys.S;

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData) {
      this.Log.Add($"cmd {keyData} 0x{msg.Msg:X4} {(int)msg.WParam}");
      return keyData == this.Claim || base.ProcessCmdKey(ref msg, keyData);
    }

    protected override bool ProcessDialogKey(Keys keyData) {
      this.Log.Add($"dialog {keyData}");
      return keyData == Keys.F5 || base.ProcessDialogKey(keyData);
    }
  }

  private sealed class Pad : Panel {
    public bool WantsEnter { get; set; }
    protected override bool IsInputKey(Keys keyData) => this.WantsEnter && keyData == Keys.Enter;
  }

  private static (ShortcutForm Form, CheckBox Box, HeadlessCanvasPeer Canvas) Show(Control? container = null) {
    var backend = new HeadlessBackend();
    var form = new ShortcutForm { Bounds = new(0, 0, 300, 200) };
    var box = new CheckBox { Text = "x", Bounds = new(0, 0, 80, 20) };
    if (container is null)
      form.Controls.Add(box);
    else {
      form.Controls.Add(container);
      container.Controls.Add(box);
    }

    Application.Run(form, backend);
    var canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single(c => ReferenceEquals(c, box.Peer));
    return (form, box, canvas);
  }

  [Test]
  public void Given_A_form_overriding_ProcessCmdKey_When_its_key_goes_down_on_a_child_Then_the_key_is_consumed_before_KeyDown() {
    var (form, box, canvas) = Show();
    var downs = 0;
    box.KeyDown += (_, _) => ++downs;

    canvas.RaiseKeyDown(Keys.S, KeyModifiers.Control);

    Assert.Multiple(() => {
      Assert.That(form.Log, Is.EqualTo(new[] { $"cmd {Keys.Control | Keys.S} 0x0100 {(int)Keys.S}" }));
      Assert.That(downs, Is.Zero);
    });
  }

  [Test]
  public void Given_A_key_ProcessCmdKey_declines_When_it_goes_down_Then_ProcessDialogKey_runs_and_then_KeyDown() {
    var (form, box, canvas) = Show();
    var downs = 0;
    box.KeyDown += (_, _) => ++downs;

    canvas.RaiseKeyDown(Keys.A);

    Assert.Multiple(() => {
      Assert.That(form.Log, Is.EqualTo(new[] { $"cmd {Keys.A} 0x0100 {(int)Keys.A}", $"dialog {Keys.A}" }));
      Assert.That(downs, Is.EqualTo(1));
    });
  }

  [Test]
  public void Given_A_form_ProcessDialogKey_claiming_a_key_Then_the_key_is_consumed() {
    var (form, box, canvas) = Show();
    var downs = 0;
    box.KeyDown += (_, _) => ++downs;

    canvas.RaiseKeyDown(Keys.F5);

    Assert.That(downs, Is.Zero);
  }

  [Test]
  public void Given_An_Alt_key_Then_the_message_is_WM_SYSKEYDOWN() {
    var (form, _, canvas) = Show();

    canvas.RaiseKeyDown(Keys.X, KeyModifiers.Alt);

    Assert.That(form.Log[0], Is.EqualTo($"cmd {Keys.Alt | Keys.X} 0x0104 {(int)Keys.X}"));
  }

  [Test]
  public void Given_A_container_claiming_a_key_as_input_Then_ProcessDialogKey_does_not_run_but_ProcessCmdKey_does() {
    var pad = new Pad { Bounds = new(0, 0, 200, 100), WantsEnter = true };
    var backend = new HeadlessBackend();
    var form = new ShortcutForm { Bounds = new(0, 0, 300, 200) };
    form.Controls.Add(pad);
    Application.Run(form, backend);
    var canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single(c => ReferenceEquals(c, pad.Peer));

    canvas.RaiseKeyDown(Keys.Enter);

    Assert.That(form.Log, Is.EqualTo(new[] { $"cmd {Keys.Enter} 0x0100 {(int)Keys.Enter}" }));
  }

  [Test]
  public void Given_A_PreviewKeyDown_handler_claiming_the_key_Then_no_preprocessing_runs() {
    var (form, box, canvas) = Show();
    box.PreviewKeyDown += (_, e) => e.IsInputKey = true;

    canvas.RaiseKeyDown(Keys.S, KeyModifiers.Control);

    Assert.That(form.Log, Is.Empty);
  }

  [Test]
  public void Given_ProcessCmdKey_declines_Then_a_menu_shortcut_still_runs() {
    var (form, _, canvas) = Show();
    var clicked = 0;
    var item = new ToolStripMenuItem("&Open") { ShortcutKeys = Keys.Control | Keys.O };
    item.Click += (_, _) => ++clicked;
    var menu = new MenuStrip();
    menu.Items.Add(new ToolStripMenuItem("&File") { DropDownItems = { item } });
    form.Controls.Add(menu);
    form.MainMenuStrip = menu;

    canvas.RaiseKeyDown(Keys.O, KeyModifiers.Control);

    Assert.That(clicked, Is.EqualTo(1));
  }
}
