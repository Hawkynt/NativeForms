using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #771: the overridable editor hooks of <see cref="UpDownBase"/> (<c>OnTextBoxKeyPress</c>, <c>OnTextBoxLostFocus</c>,
/// <c>OnTextBoxTextChanged</c>, <c>OnChanged</c>, <c>ChangingText</c>, <c>UserEdit</c>, <c>Select</c>), the
/// initialization brackets of <see cref="NumericUpDown"/> and <see cref="TrackBar"/>, <c>TrackBar.SetRange</c>,
/// <c>ProgressBar.Increment</c> and the wheel's <see cref="HandledMouseEventArgs"/>.
/// </summary>
[TestFixture]
internal sealed class UpDownHooksTests {
  private static HeadlessBackend Realize(params Control[] controls) {
    var backend = new HeadlessBackend();
    var form = new Form();
    foreach (var control in controls)
      form.Controls.Add(control);
    Application.Run(form, backend);
    return backend;
  }

  private static HeadlessTextBoxPeer EditorOf(HeadlessBackend backend) => backend.Created.OfType<HeadlessTextBoxPeer>().Single();

  /// <summary>A spinner that takes digits only and records the hooks, as derived up-downs in the wild do.</summary>
  private sealed class DigitsUpDown : NumericUpDown {
    public readonly List<string> Calls = [];

    protected override void OnTextBoxKeyPress(object? source, KeyPressEventArgs e) {
      this.Calls.Add("KeyPress " + e.KeyChar);
      if (!char.IsDigit(e.KeyChar)) {
        e.Handled = true;
        return;
      }

      base.OnTextBoxKeyPress(source, e);
    }

    protected override void OnTextBoxLostFocus(object? source, EventArgs e) {
      this.Calls.Add("LostFocus");
      base.OnTextBoxLostFocus(source, e);
    }

    protected override void OnChanged(object? source, EventArgs e) => this.Calls.Add("Changed " + this.UserEdit);

    public void WriteQuietly(string text) {
      this.ChangingText = true;
      this.Text = text;
    }

    public bool Pending => this.UserEdit;

    public bool Changing => this.ChangingText;

    public void Parse() => this.ParseEditText();
  }

  [Test]
  public void Given_AnOverriddenOnTextBoxKeyPress_When_ALetterIsTyped_Then_ItIsKeptOut() {
    var upDown = new DigitsUpDown();
    var keyPresses = 0;
    upDown.KeyPress += (_, _) => ++keyPresses;
    var editor = EditorOf(Realize(upDown));
    editor.SimulateUserInput(string.Empty);

    editor.SimulateTyping("4a2");

    Assert.Multiple(() => {
      Assert.That(editor.Text, Is.EqualTo("42"));
      Assert.That(upDown.Calls.Where(c => c.StartsWith("KeyPress", StringComparison.Ordinal)), Is.EqualTo(new[] { "KeyPress 4", "KeyPress a", "KeyPress 2" }));
      Assert.That(keyPresses, Is.EqualTo(2), "the base raises KeyPress for what it lets through");
    });
  }

  [Test]
  public void Given_APendingEdit_When_TheEditorLosesTheFocus_Then_OnTextBoxLostFocusCommitsIt() {
    var upDown = new DigitsUpDown { Maximum = 100 };
    var other = new TextBox();
    var backend = Realize(upDown, other);
    var editor = backend.Created.OfType<HeadlessTextBoxPeer>().First(p => ReferenceEquals(p, upDown.Controls[0].Peer));
    upDown.Controls[0].Focus();
    editor.SimulateUserInput("37");
    Assert.That(upDown.Pending, Is.True);

    other.Focus();

    Assert.Multiple(() => {
      Assert.That(upDown.Calls, Does.Contain("LostFocus"));
      Assert.That(upDown.Pending, Is.False, "committed");
      Assert.That(upDown.Value, Is.EqualTo(37m));
    });
  }

  [Test]
  public void Given_ChangingText_When_CodeWritesTheText_Then_ItIsNoUserEditAndOnChangedRuns() {
    var upDown = new DigitsUpDown();

    upDown.WriteQuietly("12");

    Assert.Multiple(() => {
      Assert.That(upDown.Pending, Is.False, "ChangingText marks the write as code's");
      Assert.That(upDown.Changing, Is.False, "OnTextBoxTextChanged clears it");
      Assert.That(upDown.Calls, Does.Contain("Changed False"));
    });

    upDown.Text = "13";
    Assert.That(upDown.Calls[^1], Is.EqualTo("Changed True"), "a plain write is a user edit");
  }

  [Test]
  public void Given_ParseEditText_When_TheTextIsANumber_Then_TheValueFollowsAndTheEditEnds() {
    var upDown = new DigitsUpDown { Maximum = 50 };
    upDown.Text = "75";

    upDown.Parse();

    Assert.Multiple(() => {
      Assert.That(upDown.Value, Is.EqualTo(50m), "clamped");
      Assert.That(upDown.Pending, Is.False);
    });
  }

  [Test]
  public void Given_Select_Then_TheEditorSelectsThatPart() {
    var upDown = new NumericUpDown { Maximum = 1000, Value = 123 };
    var editor = EditorOf(Realize(upDown));

    upDown.Select(1, 2);

    Assert.That((editor.SelectionStart, editor.SelectionLength), Is.EqualTo((1, 2)));
  }

  [Test]
  public void Given_BeginInit_When_TheValueComesBeforeTheRange_Then_EndInitKeepsIt() {
    var upDown = new NumericUpDown();

    upDown.BeginInit();
    upDown.Value = 500;
    upDown.Minimum = 200;
    upDown.Maximum = 1000;
    upDown.EndInit();

    Assert.That(upDown.Value, Is.EqualTo(500m), "without the bracket the default maximum of 100 would have clamped it");
  }

  [Test]
  public void Given_EndInit_When_TheValueIsOutOfTheRange_Then_ItIsClamped() {
    var upDown = new NumericUpDown();

    upDown.BeginInit();
    upDown.Value = 500;
    upDown.EndInit();

    Assert.That(upDown.Value, Is.EqualTo(100m));
  }

  [Test]
  public void Given_ATrackBar_When_SetRangeIsCalled_Then_BothEndsAndTheValueFollow() {
    var bar = new TrackBar { Maximum = 10, Value = 8 };

    bar.SetRange(20, 40);
    Assert.That((bar.Minimum, bar.Maximum, bar.Value), Is.EqualTo((20, 40, 20)));

    bar.SetRange(5, 1);
    Assert.That((bar.Minimum, bar.Maximum, bar.Value), Is.EqualTo((5, 5, 5)), "a maximum below the minimum becomes the minimum");
  }

  [Test]
  public void Given_ATrackBarInitialization_When_TheValueComesFirst_Then_EndInitKeepsIt() {
    var bar = new TrackBar();

    bar.BeginInit();
    bar.Value = 50;
    bar.Maximum = 100;
    bar.EndInit();

    Assert.That(bar.Value, Is.EqualTo(50));
  }

  [Test]
  public void Given_AProgressBar_When_Incremented_Then_TheValueMovesWithinTheRange() {
    var bar = new ProgressBar { Value = 40 };

    bar.Increment(25);
    Assert.That(bar.Value, Is.EqualTo(65));

    bar.Increment(100);
    Assert.That(bar.Value, Is.EqualTo(100));

    bar.Increment(-250);
    Assert.That(bar.Value, Is.Zero);
  }

  [Test]
  public void Given_AWheelOverAnOwnerDrawnControl_Then_TheArgumentsAreHandledMouseEventArgs() {
    var canvas = new PictureBox();
    var seen = new List<HandledMouseEventArgs>();
    canvas.MouseWheel += (_, e) => {
      var handled = (HandledMouseEventArgs)e;
      handled.Handled = true;
      seen.Add(handled);
    };
    Realize(canvas);

    ((HeadlessCanvasPeer)canvas.Peer!).RaiseMouseWheel(120, 3, 4, KeyModifiers.Control);

    Assert.Multiple(() => {
      Assert.That(seen, Has.Count.EqualTo(1));
      Assert.That((seen[0].Delta, seen[0].X, seen[0].Y, seen[0].Control), Is.EqualTo((120, 3, 4, true)));
      Assert.That(seen[0].Handled, Is.True);
    });
  }

  [Test]
  public void Given_HandledMouseEventArgs_Then_ItTakesWinFormsArgumentOrder() {
    var e = new HandledMouseEventArgs(MouseButtons.Left, 2, 5, 6, -120, defaultHandledValue: true);

    Assert.That((e.Button, e.Clicks, e.X, e.Y, e.Delta, e.Handled), Is.EqualTo((MouseButtons.Left, 2, 5, 6, -120, true)));
    Assert.That(new HandledMouseEventArgs(MouseButtons.None, 0, 0, 0, 0).Handled, Is.False);
  }
}
