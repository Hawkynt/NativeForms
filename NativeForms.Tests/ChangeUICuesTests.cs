using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="Control.ChangeUICues"/> (#441): the window starts or stops showing focus rectangles or
/// keyboard cues, and every control on it hears what changed; <see cref="Control.ShowFocusCues"/> and
/// <see cref="Control.ShowKeyboardCues"/> read what the window shows now.
/// </summary>
[TestFixture]
internal sealed class ChangeUICuesTests {
  private sealed class Surface : OwnerDrawnControl {
    public bool FocusCues => this.ShowFocusCues;
    public bool KeyboardCues => this.ShowKeyboardCues;
  }

  private static (Form Form, Panel Panel, Surface Inner, HeadlessWindowPeer Window) Create(UICues initial = UICues.None) {
    var form = new Form();
    var panel = new Panel();
    var inner = new Surface();
    panel.Controls.Add(inner);
    form.Controls.Add(panel);
    var window = (HeadlessWindowPeer)form.RealizeWindow(new HeadlessBackend());
    window.UICues = initial;
    return (form, panel, inner, window);
  }

  [Test]
  public void Given_AFormWithNestedControls_When_KeyboardCuesAppear_Then_EveryControlHearsIt_FormFirst() {
    var (form, panel, inner, window) = Create();
    var heard = new List<(object? Sender, bool ShowFocus, bool ShowKeyboard, UICues Changed)>();
    foreach (var control in new Control[] { inner, panel, form })
      control.ChangeUICues += (sender, e) => heard.Add((sender, e.ShowFocus, e.ShowKeyboard, e.Changed));

    window.FireUICuesChanged(UICues.ShowKeyboard);

    Assert.That(heard, Is.EqualTo(new[] {
      ((object?)form, false, true, UICues.ChangeKeyboard),
      ((object?)panel, false, true, UICues.ChangeKeyboard),
      ((object?)inner, false, true, UICues.ChangeKeyboard),
    }));
  }

  [Test]
  public void Given_AChange_Then_TheArgsSayWhatChanged() {
    var (form, _, _, window) = Create(UICues.ShowKeyboard);
    UICuesEventArgs? args = null;
    form.ChangeUICues += (_, e) => args = e;

    window.FireUICuesChanged(UICues.Shown);

    Assert.Multiple(() => {
      Assert.That(args?.ShowFocus, Is.True);
      Assert.That(args?.ShowKeyboard, Is.True);
      Assert.That(args?.ChangeFocus, Is.True);
      Assert.That(args?.ChangeKeyboard, Is.False);
    });
  }

  [Test]
  public void Given_NothingChanged_Then_NothingIsRaised() {
    var (form, _, _, window) = Create(UICues.ShowFocus);
    var raised = false;
    form.ChangeUICues += (_, _) => raised = true;

    window.FireUICuesChanged(UICues.ShowFocus);

    Assert.That(raised, Is.False);
  }

  [Test]
  public void Given_AWindowHidingCues_Then_ControlsReadWhatItShows() {
    var (_, _, inner, window) = Create(UICues.None);

    Assert.Multiple(() => {
      Assert.That(inner.FocusCues, Is.False);
      Assert.That(inner.KeyboardCues, Is.False);
    });

    window.FireUICuesChanged(UICues.ShowFocus);

    Assert.Multiple(() => {
      Assert.That(inner.FocusCues, Is.True);
      Assert.That(inner.KeyboardCues, Is.False);
    });
  }

  [Test]
  public void Given_AControlOnNoWindow_Then_ItShowsBothCues() {
    var inner = new Surface();

    Assert.Multiple(() => {
      Assert.That(inner.FocusCues, Is.True);
      Assert.That(inner.KeyboardCues, Is.True);
    });
  }
}
