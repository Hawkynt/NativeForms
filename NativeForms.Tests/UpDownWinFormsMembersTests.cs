using System.Drawing;
using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #447: the Windows Forms members of the spinner family — <c>ReadOnly</c>, <c>TextAlign</c>,
/// <c>UpDownAlign</c>, <c>InterceptArrowKeys</c>, <c>BorderStyle</c> on <see cref="UpDownBase"/>,
/// <c>Hexadecimal</c> and <c>Accelerations</c> on <see cref="NumericUpDown"/>.
/// </summary>
[TestFixture]
[NonParallelizable] // swaps the acceleration clock
internal sealed class UpDownWinFormsMembersTests {
  private long _now;

  [SetUp]
  public void FreezeClock() {
    _now = 1_000_000;
    NumericUpDownAccelerationCollection.Clock = () => _now;
  }

  [TearDown]
  public void RestoreClock() => NumericUpDownAccelerationCollection.Clock = static () => Environment.TickCount64;

  private static HeadlessBackend Realize(Control control) {
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(control);
    Application.Run(form, backend);
    return backend;
  }

  private static HeadlessCanvasPeer CanvasOf(HeadlessBackend backend) => backend.Created.OfType<HeadlessCanvasPeer>().Single();

  private static HeadlessTextBoxPeer EditorOf(HeadlessBackend backend) => backend.Created.OfType<HeadlessTextBoxPeer>().Single();

  [Test]
  public void Defaults_match_Windows_Forms() {
    var upDown = new NumericUpDown();

    Assert.Multiple(() => {
      Assert.That(upDown.ReadOnly, Is.False);
      Assert.That(upDown.TextAlign, Is.EqualTo(Drawing.ContentAlignment.MiddleLeft));
      Assert.That(upDown.UpDownAlign, Is.EqualTo(LeftRightAlignment.Right));
      Assert.That(upDown.InterceptArrowKeys, Is.True);
      Assert.That(upDown.BorderStyle, Is.EqualTo(BorderStyle.Fixed3D));
      Assert.That(upDown.Hexadecimal, Is.False);
      Assert.That(upDown.Accelerations, Is.Empty);
    });
  }

  [Test]
  public void Given_Hexadecimal_when_the_value_is_255_then_the_text_is_FF_and_typing_1A_sets_26() {
    var upDown = new NumericUpDown { Maximum = 1000, Hexadecimal = true, Bounds = new(0, 0, 120, 24) };
    var editor = EditorOf(Realize(upDown));

    upDown.Value = 255;
    Assert.That(editor.Text, Is.EqualTo("FF"));

    editor.SimulateUserInput("1A");
    Assert.Multiple(() => {
      Assert.That(upDown.Value, Is.EqualTo(26m));
      Assert.That(editor.Text, Is.EqualTo("1A"));
    });
  }

  [Test]
  public void Hexadecimal_reads_a_32_bit_pattern_and_reverts_what_is_no_hex_number() {
    var upDown = new NumericUpDown { Minimum = -10, Maximum = 1000, Hexadecimal = true, Value = 5 };

    upDown.Text = "0x10";
    Assert.That(upDown.Value, Is.EqualTo(16m), "Convert.ToInt32(text, 16) takes a 0x prefix");

    upDown.Text = "FFFFFFFF";
    Assert.That(upDown.Value, Is.EqualTo(-1m), "the 32-bit pattern of -1");

    upDown.Text = "XYZ";
    Assert.Multiple(() => {
      Assert.That(upDown.Value, Is.EqualTo(-1m));
      Assert.That(upDown.Text, Is.EqualTo("FFFFFFFFFFFFFFFF"), "reverted; a negative value shows as a 64-bit pattern, as in Windows Forms");
    });
  }

  [Test]
  public void Turning_Hexadecimal_on_and_off_rewrites_the_editor_and_drops_fractions() {
    var upDown = new NumericUpDown { DecimalPlaces = 1, Value = 42.7m };

    upDown.Hexadecimal = true;
    Assert.That(upDown.Text, Is.EqualTo("2A"));

    upDown.Hexadecimal = false;
    Assert.That(upDown.Text, Is.EqualTo(42.7m.ToString("F1")));
  }

  [Test]
  public void Given_UpDownAlign_Left_then_the_spinner_is_drawn_on_the_left() {
    var upDown = new NumericUpDown { Bounds = new(0, 0, 120, 24), UpDownAlign = LeftRightAlignment.Left };
    var backend = Realize(upDown);
    var canvas = CanvasOf(backend);

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(EditorOf(backend).Bounds, Is.EqualTo(new Rectangle(17, 0, 103, 24)), "the editor takes the field right of the column");
      Assert.That(g.Operations, Has.Some.Matches<string>(o => o.StartsWith("line ") && o.EndsWith(" 16,0-16,23")), "the seam at the column's right edge");
      Assert.That(g.Operations, Has.None.Matches<string>(o => o.StartsWith("line ") && o.Contains(" 103,")), "nothing at the right edge");
    });

    canvas.RaiseMouseDown(8, 5);
    canvas.RaiseMouseUp(8, 5);
    Assert.That(upDown.Value, Is.EqualTo(1m), "the upper button on the left steps up");

    canvas.RaiseMouseDown(110, 5);
    canvas.RaiseMouseUp(110, 5);
    Assert.That(upDown.Value, Is.EqualTo(1m), "the right edge is field, not a button");
  }

  [Test]
  public void Changing_UpDownAlign_after_realization_moves_the_editor() {
    var upDown = new NumericUpDown { Bounds = new(0, 0, 120, 24) };
    var editor = EditorOf(Realize(upDown));

    upDown.UpDownAlign = LeftRightAlignment.Left;
    Assert.That(editor.Bounds, Is.EqualTo(new Rectangle(17, 0, 103, 24)));

    upDown.UpDownAlign = LeftRightAlignment.Right;
    Assert.That(editor.Bounds, Is.EqualTo(new Rectangle(0, 0, 103, 24)));
  }

  [Test]
  public void UpDownAlign_rejects_undefined_values()
      => Assert.That(() => new NumericUpDown().UpDownAlign = (LeftRightAlignment)7, Throws.TypeOf<ArgumentOutOfRangeException>());

  [Test]
  public void Given_InterceptArrowKeys_false_then_Up_does_not_change_the_value() {
    var upDown = new NumericUpDown { Bounds = new(0, 0, 120, 24), InterceptArrowKeys = false };
    var backend = Realize(upDown);
    var editor = EditorOf(backend);

    var handled = editor.SimulateKeyDown(Keys.Up);
    CanvasOf(backend).RaiseKeyDown(Keys.Down);

    Assert.Multiple(() => {
      Assert.That(handled, Is.False, "the editor gets the key");
      Assert.That(upDown.Value, Is.Zero);
    });

    upDown.InterceptArrowKeys = true;
    editor.SimulateKeyDown(Keys.Up);
    Assert.That(upDown.Value, Is.EqualTo(1m));
  }

  [Test]
  public void InterceptArrowKeys_false_still_lets_the_buttons_step() {
    var upDown = new NumericUpDown { Bounds = new(0, 0, 120, 24), InterceptArrowKeys = false };
    var canvas = CanvasOf(Realize(upDown));

    canvas.RaiseMouseDown(110, 5);
    canvas.RaiseMouseUp(110, 5);

    Assert.That(upDown.Value, Is.EqualTo(1m));
  }

  [Test]
  public void ReadOnly_goes_to_the_native_editor_and_the_spinner_still_steps() {
    var upDown = new NumericUpDown { Bounds = new(0, 0, 120, 24), ReadOnly = true };
    var backend = Realize(upDown);
    var editor = EditorOf(backend);

    Assert.That(editor.ReadOnly, Is.True);

    editor.SimulateKeyDown(Keys.Up);
    CanvasOf(backend).RaiseMouseDown(110, 5);
    CanvasOf(backend).RaiseMouseUp(110, 5);
    Assert.That(upDown.Value, Is.EqualTo(2m), "as in Windows Forms, read-only only refuses typing");

    upDown.ReadOnly = false;
    Assert.That(editor.ReadOnly, Is.False);
  }

  [Test]
  public void TextAlign_goes_to_the_native_editor() {
    var upDown = new NumericUpDown { TextAlign = Drawing.ContentAlignment.MiddleRight };
    var editor = EditorOf(Realize(upDown));

    Assert.That(editor.TextAlign, Is.EqualTo(Drawing.ContentAlignment.MiddleRight));

    upDown.TextAlign = Drawing.ContentAlignment.TopCenter;
    Assert.Multiple(() => {
      Assert.That(editor.TextAlign, Is.EqualTo(Drawing.ContentAlignment.MiddleCenter));
      Assert.That(upDown.TextAlign, Is.EqualTo(Drawing.ContentAlignment.MiddleCenter), "only the column counts");
    });
  }

  [Test]
  public void BorderStyle_None_drops_the_editor_frame_and_the_outline() {
    var upDown = new NumericUpDown { Bounds = new(0, 0, 120, 24) };
    var backend = Realize(upDown);
    var canvas = CanvasOf(backend);
    Assert.That(canvas.RaisePaint().Operations, Has.Some.StartsWith("rect "), "Fixed3D outlines the field");

    upDown.BorderStyle = BorderStyle.None;

    Assert.Multiple(() => {
      Assert.That(EditorOf(backend).HasFrame, Is.False);
      Assert.That(canvas.RaisePaint().Operations, Has.None.StartsWith("rect "));
    });

    upDown.BorderStyle = BorderStyle.FixedSingle;
    Assert.Multiple(() => {
      Assert.That(EditorOf(backend).HasFrame, Is.True);
      Assert.That(canvas.RaisePaint().Operations, Has.Some.StartsWith("rect "));
    });
  }

  [Test]
  public void BorderStyle_rejects_undefined_values()
      => Assert.That(() => new DomainUpDown().BorderStyle = (BorderStyle)9, Throws.TypeOf<ArgumentOutOfRangeException>());

  [Test]
  public void Accelerations_keep_their_seconds_order() {
    var upDown = new NumericUpDown();
    var late = new NumericUpDownAcceleration(5, 100);
    var early = new NumericUpDownAcceleration(2, 10);
    var alsoEarly = new NumericUpDownAcceleration(2, 20);

    upDown.Accelerations.AddRange(late, early);
    upDown.Accelerations.Add(alsoEarly);

    Assert.Multiple(() => {
      Assert.That(upDown.Accelerations, Is.EqualTo(new[] { early, alsoEarly, late }), "a step with the same time goes after the others");
      Assert.That(upDown.Accelerations[2], Is.SameAs(late));
      Assert.That(() => new NumericUpDownAcceleration(-1, 1), Throws.TypeOf<ArgumentOutOfRangeException>());
      Assert.That(() => new NumericUpDownAcceleration(1, -1), Throws.TypeOf<ArgumentOutOfRangeException>());
      Assert.That(() => upDown.Accelerations.AddRange(early, null!), Throws.ArgumentNullException);
      Assert.That(upDown.Accelerations, Has.Count.EqualTo(3), "a range with a null adds nothing");
    });
  }

  [Test]
  public void Holding_a_button_switches_to_each_acceleration_after_its_seconds() {
    var upDown = new NumericUpDown { Maximum = 100_000, Bounds = new(0, 0, 120, 24) };
    upDown.Accelerations.AddRange(new NumericUpDownAcceleration(2, 10), new NumericUpDownAcceleration(3, 100));
    var backend = Realize(upDown);
    var canvas = CanvasOf(backend);

    canvas.RaiseMouseDown(110, 5); // the first step uses Increment
    Assert.That(upDown.Value, Is.EqualTo(1m));
    var timer = backend.Timers.Single();

    _now += 1_000;
    timer.FireTick();
    Assert.That(upDown.Value, Is.EqualTo(2m), "still Increment after one second");

    _now += 1_500;
    timer.FireTick();
    Assert.That(upDown.Value, Is.EqualTo(12m), "the 2-second step took over");

    _now += 2_000;
    timer.FireTick();
    Assert.That(upDown.Value, Is.EqualTo(22m), "the 3-second step counts from when the previous took over");

    _now += 1_500;
    timer.FireTick();
    Assert.That(upDown.Value, Is.EqualTo(122m));

    canvas.RaiseMouseUp(110, 5);
    canvas.RaiseMouseDown(110, 20);
    Assert.That(upDown.Value, Is.EqualTo(121m), "a new spin starts over at Increment");
    Assert.That(upDown.Increment, Is.EqualTo(1m), "Increment itself never changes");
  }

  [Test]
  public void Reaching_the_end_of_the_range_ends_the_accelerated_spin() {
    var upDown = new NumericUpDown { Maximum = 30, Bounds = new(0, 0, 120, 24) };
    upDown.Accelerations.Add(new NumericUpDownAcceleration(0, 25));
    var backend = Realize(upDown);
    var canvas = CanvasOf(backend);

    canvas.RaiseMouseDown(110, 5);
    _now += 10;
    backend.Timers.Single().FireTick();
    Assert.That(upDown.Value, Is.EqualTo(26m));

    _now += 10;
    backend.Timers.Single().FireTick();
    Assert.That(upDown.Value, Is.EqualTo(30m), "clamped at Maximum");

    canvas.RaiseMouseUp(110, 5);
    canvas.RaiseMouseDown(110, 20);
    canvas.RaiseMouseUp(110, 20);
    Assert.That(upDown.Value, Is.EqualTo(29m));
  }

  [Test]
  public void Held_arrow_keys_accelerate_and_a_pause_ends_the_spin() {
    var upDown = new NumericUpDown { Maximum = 100_000, Bounds = new(0, 0, 120, 24) };
    upDown.Accelerations.Add(new NumericUpDownAcceleration(1, 50));
    var backend = Realize(upDown);
    var editor = EditorOf(backend);

    editor.SimulateKeyDown(Keys.Up);
    for (var i = 0; i < 40; ++i) { // the key repeats every 30 ms for 1.2 s
      _now += 30;
      editor.SimulateKeyDown(Keys.Up);
    }

    var held = upDown.Value;
    Assert.That(held, Is.GreaterThan(41m), "the 1-second step took over while the key was held");

    _now += 2_000; // released and pressed again
    editor.SimulateKeyDown(Keys.Up);
    Assert.That(upDown.Value, Is.EqualTo(held + 1), "a new keyboard spin starts at Increment");

    _now += 30;
    CanvasOf(backend).RaiseKeyUp(Keys.Up);
    _now += 2_000;
    CanvasOf(backend).RaiseKeyDown(Keys.Up);
    Assert.That(upDown.Value, Is.EqualTo(held + 2));
  }

  [Test]
  public void Accelerations_need_InterceptArrowKeys_for_the_keyboard() {
    var upDown = new NumericUpDown { Maximum = 1000, Bounds = new(0, 0, 120, 24), InterceptArrowKeys = false };
    upDown.Accelerations.Add(new NumericUpDownAcceleration(0, 50));
    var editor = EditorOf(Realize(upDown));

    editor.SimulateKeyDown(Keys.Up);
    _now += 30;
    editor.SimulateKeyDown(Keys.Up);

    Assert.That(upDown.Value, Is.Zero);
  }

  [Test]
  public void DomainUpDown_gets_the_shared_members() {
    var spinner = new DomainUpDown { Bounds = new(0, 0, 120, 24), Items = { "Alpha", "Beta" }, UpDownAlign = LeftRightAlignment.Left, InterceptArrowKeys = false };
    var backend = Realize(spinner);

    EditorOf(backend).SimulateKeyDown(Keys.Down);
    Assert.That(spinner.SelectedIndex, Is.EqualTo(-1), "the arrow keys are not intercepted");

    CanvasOf(backend).RaiseMouseDown(8, 20);
    CanvasOf(backend).RaiseMouseUp(8, 20);
    Assert.That(spinner.SelectedItem, Is.EqualTo("Alpha"), "the buttons on the left still step");
  }

  [Test]
  public void A_read_only_DomainUpDown_selects_the_next_item_starting_with_a_typed_letter() {
    var spinner = new DomainUpDown { Bounds = new(0, 0, 120, 24), Items = { "Apple", "banana", "Avocado", "Cherry" }, ReadOnly = true };
    var editor = EditorOf(Realize(spinner));

    Assert.Multiple(() => {
      Assert.That(editor.SimulateKeyDown(Keys.A), Is.True, "the letter is consumed");
      Assert.That(spinner.SelectedItem, Is.EqualTo("Apple"));
    });

    editor.SimulateKeyDown(Keys.A);
    Assert.That(spinner.SelectedItem, Is.EqualTo("Avocado"), "the next match after the selected item");

    editor.SimulateKeyDown(Keys.A);
    Assert.That(spinner.SelectedItem, Is.EqualTo("Apple"), "wraps around");

    editor.SimulateKeyDown(Keys.B);
    Assert.That(spinner.SelectedItem, Is.EqualTo("banana"), "in any case");

    editor.SimulateKeyDown(Keys.Z);
    Assert.That(spinner.SelectedItem, Is.EqualTo("banana"), "no match keeps the selection");

    spinner.ReadOnly = false;
    Assert.That(editor.SimulateKeyDown(Keys.C), Is.False, "an editable spinner leaves letters to the editor");
  }
}
