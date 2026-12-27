using System.Windows.Input;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #771: the default-button contract of WinForms — <see cref="IButtonControl"/>, <see cref="Button.NotifyDefault"/>,
/// <see cref="ButtonBase.IsDefault"/>, <see cref="ButtonBase.OnRequestCommandExecute"/> and
/// <see cref="ButtonBase.ResetFlagsandPaint"/>.
/// </summary>
[TestFixture]
internal sealed class ButtonDefaultTests {
  private static HeadlessBackend Realize(Form form) {
    var backend = new HeadlessBackend();
    Application.Run(form, backend);
    return backend;
  }

  /// <summary>A button that never shows as the default, as dark-themed buttons do.</summary>
  private sealed class FlatDefaultButton : Button {
    public readonly List<bool> Notified = [];

    public override void NotifyDefault(bool value) {
      this.Notified.Add(value);
      base.NotifyDefault(false);
    }

    public bool ShowsDefault => this.IsDefault;
  }

  /// <summary>A painted control that works as a dialog button.</summary>
  private sealed class Tile : OwnerDrawnControl, IButtonControl {
    public int Clicks;
    public bool Default;

    public DialogResult DialogResult { get; set; }

    public void NotifyDefault(bool value) => this.Default = value;

    public new void PerformClick() => ++this.Clicks;
  }

  private sealed class GuardedButton : Button {
    public bool Allow;

    protected override void OnRequestCommandExecute(EventArgs e) {
      if (this.Allow)
        base.OnRequestCommandExecute(e);
    }

    public bool Pressed => this.IsPressed;
  }

  private sealed class Counting : ICommand {
    public int Runs;

    public event EventHandler? CanExecuteChanged { add { } remove { } }

    public bool CanExecute(object? parameter) => true;

    public void Execute(object? parameter) => ++this.Runs;
  }

  [Test]
  public void Given_AButton_Then_ItIsAnIButtonControl() {
    IButtonControl button = new Button { DialogResult = DialogResult.OK };
    var clicks = 0;
    ((Button)button).Click += (_, _) => ++clicks;

    button.PerformClick();

    Assert.Multiple(() => {
      Assert.That(button.DialogResult, Is.EqualTo(DialogResult.OK));
      Assert.That(clicks, Is.EqualTo(1));
    });
  }

  [Test]
  public void Given_NotifyDefault_When_Called_Then_IsDefaultAndThePeerFollow() {
    var form = new Form();
    var ok = new Button { Text = "OK" };
    form.Controls.Add(new CheckBox());
    form.Controls.Add(ok);
    Realize(form);

    ok.NotifyDefault(true);
    Assert.That(((HeadlessButtonPeer)ok.Peer!).IsDefault, Is.True);

    ok.NotifyDefault(false);
    Assert.That(((HeadlessButtonPeer)ok.Peer!).IsDefault, Is.False);
  }

  [Test]
  public void Given_AnOverriddenNotifyDefault_When_TheButtonBecomesTheAcceptButton_Then_TheFormCallsIt() {
    var form = new Form();
    var box = new CheckBox();
    var ok = new FlatDefaultButton { Text = "OK" };
    form.Controls.Add(box);
    form.Controls.Add(ok);
    Realize(form);
    box.Focus();

    form.AcceptButton = ok;

    Assert.Multiple(() => {
      Assert.That(ok.Notified, Is.EqualTo(new[] { true }), "the form asks the button through NotifyDefault, as WinForms' Form.SetDefaultButton");
      Assert.That(ok.ShowsDefault, Is.False, "the override keeps the default emphasis off");
      Assert.That(((HeadlessButtonPeer)ok.Peer!).IsDefault, Is.False);
    });
  }

  [Test]
  public void Given_ACustomIButtonControl_When_ItIsTheAcceptAndCancelButton_Then_EnterAndEscapeClickIt() {
    var form = new Form();
    var box = new CheckBox();
    var tile = new Tile();
    form.Controls.Add(box);
    form.Controls.Add(tile);
    form.AcceptButton = tile;
    Realize(form);
    box.Focus();

    ((HeadlessCanvasPeer)box.Peer!).RaiseKeyDown(Keys.Enter);
    Assert.Multiple(() => {
      Assert.That(tile.Clicks, Is.EqualTo(1));
      Assert.That(tile.Default, Is.True, "the form notifies it as its default");
      Assert.That(form.AcceptButton, Is.SameAs(tile));
    });

    form.AcceptButton = null;
    form.CancelButton = tile;
    Assert.That(tile.DialogResult, Is.EqualTo(DialogResult.Cancel), "a cancel button without a result gets Cancel, as in WinForms");

    ((HeadlessCanvasPeer)box.Peer!).RaiseKeyDown(Keys.Escape);
    Assert.Multiple(() => {
      Assert.That(tile.Clicks, Is.EqualTo(2));
      Assert.That(tile.Default, Is.False, "no longer the default");
    });
  }

  [Test]
  public void Given_AHiddenCustomAcceptButton_When_EnterIsPressed_Then_NothingIsClicked() {
    var form = new Form();
    var box = new CheckBox();
    var tile = new Tile { Visible = false };
    form.Controls.Add(box);
    form.Controls.Add(tile);
    form.AcceptButton = tile;
    Realize(form);
    box.Focus();

    ((HeadlessCanvasPeer)box.Peer!).RaiseKeyDown(Keys.Enter);

    Assert.That(tile.Clicks, Is.Zero);
  }

  [Test]
  public void Given_OnRequestCommandExecute_When_ItDoesNotCallTheBase_Then_TheCommandDoesNotRun() {
    var command = new Counting();
    var button = new GuardedButton { Command = command };

    button.PerformClick();
    Assert.That(command.Runs, Is.Zero, "the override held it back");

    button.Allow = true;
    button.PerformClick();
    Assert.That(command.Runs, Is.EqualTo(1));
  }

  [Test]
  public void Given_APressedButton_When_ResetFlagsandPaintIsCalled_Then_ItIsNoLongerPressed() {
    var form = new Form();
    var button = new GuardedButton { Text = "Go", UseNativeWidget = false };
    form.Controls.Add(button);
    Realize(form);
    ((HeadlessCanvasPeer)button.Peer!).RaiseMouseDown(1, 1);
    Assert.That(button.Pressed, Is.True);

    button.ResetFlagsandPaint();

    Assert.That(button.Pressed, Is.False);
  }
}
