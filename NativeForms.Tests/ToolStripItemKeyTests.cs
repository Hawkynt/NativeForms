using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The key hooks of a strip item, as Windows Forms has them: <see cref="ToolStripItem.ProcessCmdKey"/> sees the menu
/// shortcuts (a menu item clicks on its own), <see cref="ToolStripItem.ProcessDialogKey"/> the keys on the item the
/// keyboard is on, <see cref="ToolStripItem.ProcessMnemonic"/> its mnemonic, and <see cref="ToolStripItem.IsInputKey"/>
/// and <see cref="ToolStripItem.IsInputChar"/> claim keys and characters from the menu's own handling.
/// </summary>
[TestFixture]
internal sealed class ToolStripItemKeyTests {
  private sealed class KeyItem(string text) : ToolStripMenuItem(text) {
    public List<string> Calls { get; } = [];

    public Keys TakesDialogKey { get; init; }

    public bool TakesMnemonic { get; init; }

    public Keys InputKey { get; init; }

    public char InputChar { get; init; }

    protected internal override bool ProcessCmdKey(ref Message m, Keys keyData) {
      this.Calls.Add($"cmd {keyData}");
      return base.ProcessCmdKey(ref m, keyData);
    }

    protected internal override bool ProcessDialogKey(Keys keyData) {
      this.Calls.Add($"dialog {keyData}");
      return keyData == this.TakesDialogKey || base.ProcessDialogKey(keyData);
    }

    protected internal override bool ProcessMnemonic(char charCode) {
      this.Calls.Add($"mnemonic {charCode}");
      return this.TakesMnemonic || base.ProcessMnemonic(charCode);
    }

    protected internal override bool IsInputKey(Keys keyData) => keyData == this.InputKey && this.InputKey != Keys.None;

    protected internal override bool IsInputChar(char charCode) => charCode == this.InputChar && this.InputChar != '\0';
  }

  private sealed class PlainItem : ToolStripItem {
    public bool Cmd(Keys keyData) {
      var m = Message.Create(0, 0x0100, 0, 0);
      return this.ProcessCmdKey(ref m, keyData);
    }

    public bool Dialog(Keys keyData) => this.ProcessDialogKey(keyData);

    public bool Mnemonic(char c) => this.ProcessMnemonic(c);

    public bool Input(Keys keyData) => this.IsInputKey(keyData);

    public bool InputChar(char c) => this.IsInputChar(c);
  }

  private static MenuStrip Menu(ToolStripMenuItem file, out HeadlessCanvasPeer canvas) {
    var strip = new MenuStrip { Bounds = new(0, 0, 300, 24) };
    strip.Items.Add(file);
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(strip);
    Application.Run(form, backend);
    canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    return strip;
  }

  [Test]
  public void Given_a_plain_item_Then_its_hooks_leave_every_key_to_the_strip() {
    var item = new PlainItem();

    Assert.Multiple(() => {
      Assert.That(item.Cmd(Keys.Control | Keys.S), Is.False);
      Assert.That(item.Dialog(Keys.Enter), Is.False);
      Assert.That(item.Mnemonic('a'), Is.False);
      Assert.That(item.Input(Keys.Enter), Is.False);
      Assert.That(item.InputChar('a'), Is.False);
    });
  }

  [Test]
  public void Given_a_menu_item_with_a_shortcut_When_its_ProcessCmdKey_runs_Then_it_clicks_on_its_own_chord_only() {
    var clicks = 0;
    var save = new ToolStripMenuItem("Save") { ShortcutKeys = Keys.Control | Keys.S };
    save.Click += (_, _) => ++clicks;
    var file = new KeyItem("File");
    file.DropDownItems.Add(save);
    var strip = Menu(file, out _);

    Assert.Multiple(() => {
      Assert.That(strip.ProcessShortcut(Keys.Control | Keys.S), Is.True);
      Assert.That(clicks, Is.EqualTo(1));
      Assert.That(file.Calls, Is.EqualTo(new[] { $"cmd {Keys.Control | Keys.S}" }), "the strip asks every item on the way");
      Assert.That(strip.ProcessShortcut(Keys.Control | Keys.Q), Is.False);
    });
  }

  [Test]
  public void Given_an_item_that_takes_a_shortcut_When_the_chord_comes_Then_its_own_handling_wins() {
    var taken = new ShortcutTaker("Find");
    var strip = Menu(new ToolStripMenuItem("File", null, taken), out _);

    Assert.Multiple(() => {
      Assert.That(strip.ProcessShortcut(Keys.Control | Keys.F), Is.True);
      Assert.That(taken.Taken, Is.EqualTo(1));
    });
  }

  private sealed class ShortcutTaker(string text) : ToolStripMenuItem(text) {
    public int Taken { get; private set; }

    protected internal override bool ProcessCmdKey(ref Message m, Keys keyData) {
      if (keyData != (Keys.Control | Keys.F))
        return base.ProcessCmdKey(ref m, keyData);

      ++this.Taken;
      return true;
    }
  }

  [Test]
  public void Given_an_open_menu_When_a_key_comes_on_the_hovered_item_Then_the_item_sees_it_first_and_can_keep_it() {
    var clicks = 0;
    var open = new KeyItem("Open") { TakesDialogKey = Keys.Enter };
    open.Click += (_, _) => ++clicks;
    var file = new ToolStripMenuItem("File");
    file.DropDownItems.Add(open);
    var strip = Menu(file, out var canvas);
    canvas.RaiseKeyDown(Keys.Right);
    canvas.RaiseKeyDown(Keys.Enter);
    canvas.RaiseKeyDown(Keys.Down);

    canvas.RaiseKeyDown(Keys.Enter);

    Assert.Multiple(() => {
      Assert.That(open.Calls, Does.Contain($"dialog {Keys.Enter}"));
      Assert.That(clicks, Is.Zero, "the item kept Enter");
      Assert.That(strip.OpenIndex, Is.Zero, "the menu stays open");
    });
  }

  [Test]
  public void Given_an_item_that_leaves_a_key_When_it_comes_Then_the_menu_handles_it_as_before() {
    var clicks = 0;
    var open = new KeyItem("Open");
    open.Click += (_, _) => ++clicks;
    var file = new ToolStripMenuItem("File");
    file.DropDownItems.Add(open);
    var strip = Menu(file, out var canvas);
    canvas.RaiseKeyDown(Keys.Right);
    canvas.RaiseKeyDown(Keys.Enter);
    canvas.RaiseKeyDown(Keys.Down);

    canvas.RaiseKeyDown(Keys.Enter);

    Assert.Multiple(() => {
      Assert.That(open.Calls, Does.Contain($"dialog {Keys.Enter}"));
      Assert.That(clicks, Is.EqualTo(1));
      Assert.That(strip.OpenIndex, Is.EqualTo(-1));
    });
  }

  [Test]
  public void Given_an_open_menu_When_an_items_mnemonic_is_typed_Then_the_item_hears_it_and_may_keep_it() {
    var (clicks, kept) = (0, 0);
    var open = new KeyItem("&Open");
    open.Click += (_, _) => ++clicks;
    var close = new KeyItem("&Close") { TakesMnemonic = true };
    close.Click += (_, _) => ++kept;
    var file = new ToolStripMenuItem("File");
    file.DropDownItems.AddRange(open, close);
    var strip = Menu(file, out var canvas);
    canvas.RaiseKeyDown(Keys.Right);
    canvas.RaiseKeyDown(Keys.Enter);

    canvas.RaiseKeyPress('c');
    Assert.That((close.Calls.Contains("mnemonic c"), kept, strip.OpenIndex), Is.EqualTo((true, 0, 0)), "the item kept its mnemonic");

    canvas.RaiseKeyPress('o');
    Assert.Multiple(() => {
      Assert.That(open.Calls, Does.Contain("mnemonic o"));
      Assert.That(clicks, Is.EqualTo(1), "the base lets the menu click it");
    });
  }

  [Test]
  public void Given_the_hovered_item_claims_a_key_or_a_character_Then_the_menu_leaves_it_to_the_item() {
    var open = new KeyItem("&Open") { InputKey = Keys.Down, InputChar = 'o' };
    var exit = new ToolStripMenuItem("Exit");
    var file = new ToolStripMenuItem("File");
    file.DropDownItems.AddRange(open, exit);
    var clicks = 0;
    open.Click += (_, _) => ++clicks;
    var strip = Menu(file, out var canvas);
    canvas.RaiseKeyDown(Keys.Right);
    canvas.RaiseKeyDown(Keys.Enter);
    canvas.RaiseKeyDown(Keys.Down);

    canvas.RaiseKeyDown(Keys.Down);
    canvas.RaiseKeyPress('o');
    canvas.RaiseKeyDown(Keys.Enter);

    Assert.Multiple(() => {
      Assert.That(open.Calls, Does.Contain($"dialog {Keys.Down}"), "the item still hears the key it claimed");
      Assert.That(open.Calls, Does.Not.Contain("mnemonic o"), "a claimed character is no mnemonic");
      Assert.That(clicks, Is.EqualTo(1), "Down did not move the highlight off Open");
      Assert.That(strip.OpenIndex, Is.EqualTo(-1));
    });
  }
}
