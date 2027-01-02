using System.ComponentModel;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The key members WinForms code uses beyond the toolkit's own (#769): <see cref="KeyEventArgs.SuppressKeyPress"/>, the
/// key-data constructor, a <see cref="KeyPressEventArgs.KeyChar"/> a handler rewrites, <see cref="PreviewKeyDownEventArgs.KeyValue"/>
/// and <see cref="KeysConverter"/>.
/// </summary>
[TestFixture]
internal sealed class KeyEventMembersTests {
  private sealed class Typist : OwnerDrawnControl {
    public readonly List<char> Typed = [];

    protected override void OnKeyPress(KeyPressEventArgs e) => this.Typed.Add(e.KeyChar);
  }

  private static HeadlessCanvasPeer Show(Control control) {
    var backend = new HeadlessBackend();
    var form = new Form { Bounds = new(0, 0, 300, 200) };
    control.Bounds = new(0, 0, 80, 20);
    form.Controls.Add(control);
    Application.Run(form, backend);
    return backend.Created.OfType<HeadlessCanvasPeer>().Single(c => ReferenceEquals(c, control.Peer));
  }

  [Test]
  public void The_key_data_constructor_splits_the_code_from_the_modifiers() {
    var e = new KeyEventArgs(Keys.Control | Keys.Shift | Keys.S);

    Assert.Multiple(() => {
      Assert.That(e.KeyCode, Is.EqualTo(Keys.S));
      Assert.That(e.Control && e.Shift && !e.Alt, Is.True);
      Assert.That(e.KeyData, Is.EqualTo(Keys.Control | Keys.Shift | Keys.S));
    });
  }

  [Test]
  public void SuppressKeyPress_also_handles_the_key_as_in_WinForms() {
    var e = new KeyEventArgs(Keys.A) { SuppressKeyPress = true };

    Assert.That(e.Handled, Is.True);

    e.SuppressKeyPress = false;
    Assert.That(e.Handled, Is.False);
  }

  [Test]
  public void A_suppressed_key_press_reaches_neither_the_event_nor_the_control() {
    var typist = new Typist();
    var pressed = new List<char>();
    typist.KeyDown += (_, e) => e.SuppressKeyPress = e.KeyCode == Keys.D1;
    typist.KeyPress += (_, e) => pressed.Add(e.KeyChar);
    var canvas = Show(typist);

    canvas.RaiseKeyDown(Keys.D1);
    canvas.RaiseKeyPress('1');
    canvas.RaiseKeyDown(Keys.D2);
    canvas.RaiseKeyPress('2');

    Assert.Multiple(() => {
      Assert.That(pressed, Is.EqualTo(new[] { '2' }), "the suppressed '1' is dropped, the next key types");
      Assert.That(typist.Typed, Is.EqualTo(new[] { '2' }));
    });
  }

  [Test]
  public void A_handled_key_without_SuppressKeyPress_still_types_its_character() {
    var typist = new Typist();
    typist.KeyDown += (_, e) => e.Handled = true;
    var canvas = Show(typist);

    canvas.RaiseKeyDown(Keys.A);
    canvas.RaiseKeyPress('a');

    Assert.That(typist.Typed, Is.EqualTo(new[] { 'a' }), "Handled alone keeps KeyPress, as in WinForms");
  }

  [Test]
  public void A_KeyPress_handler_that_rewrites_KeyChar_hands_the_new_character_on() {
    var typist = new Typist();
    typist.KeyPress += (_, e) => {
      if (e.KeyChar == ',')
        e.KeyChar = '.';
    };
    var canvas = Show(typist);

    canvas.RaiseKeyPress(',');

    Assert.That(typist.Typed, Is.EqualTo(new[] { '.' }));
  }

  [Test]
  public void PreviewKeyDownEventArgs_KeyValue_is_the_key_code() {
    var e = new PreviewKeyDownEventArgs(Keys.Control | Keys.F5);

    Assert.That(e.KeyValue, Is.EqualTo((int)Keys.F5));
  }

  // --- KeysConverter -------------------------------------------------------------------------------

  [TestCase(Keys.Control | Keys.S, "Ctrl+S")]
  [TestCase(Keys.Control | Keys.Shift | Keys.Alt | Keys.Delete, "Ctrl+Alt+Shift+Del")]
  [TestCase(Keys.Shift | Keys.D5, "Shift+5")]
  [TestCase(Keys.PageDown, "PgDn")]
  [TestCase(Keys.Return, "Enter")]
  [TestCase(Keys.Insert, "Insert")]
  [TestCase(Keys.F12, "F12")]
  [TestCase(Keys.None, "(none)")]
  [TestCase(Keys.Control | Keys.OemPeriod, "Ctrl+OemPeriod")]
  public void KeysConverter_writes_the_WinForms_text(Keys keys, string text) {
    var converter = new KeysConverter();

    Assert.Multiple(() => {
      Assert.That(converter.ConvertToString(keys), Is.EqualTo(text));
      Assert.That(converter.ConvertToInvariantString(keys), Is.EqualTo(text));
    });
  }

  [TestCase("Ctrl+S", Keys.Control | Keys.S)]
  [TestCase("Ctrl + Shift + F4", Keys.Control | Keys.Shift | Keys.F4)]
  [TestCase("Alt+PgUp", Keys.Alt | Keys.PageUp)]
  [TestCase("Control+A", Keys.Control | Keys.A)]
  [TestCase("Shift+Ins", Keys.Shift | Keys.Insert)] // as .NET Framework wrote it
  [TestCase("(none)", Keys.None)]
  public void KeysConverter_reads_the_text_back(string text, Keys keys) {
    var converter = new KeysConverter();

    Assert.That(converter.ConvertFromString(text), Is.EqualTo(keys));
  }

  [Test]
  public void KeysConverter_refuses_two_key_codes_and_unknown_names() {
    var converter = new KeysConverter();

    Assert.Multiple(() => {
      Assert.Throws<FormatException>(() => converter.ConvertFromString("A+B"));
      Assert.Throws<ArgumentException>(() => converter.ConvertFromString("Ctrl+Nope"));
      Assert.That(converter.ConvertFromString("   "), Is.Null);
    });
  }

  [Test]
  public void KeysConverter_converts_to_and_from_its_terms() {
    var converter = new KeysConverter();

    var terms = (Enum[])converter.ConvertTo(Keys.Control | Keys.Alt | Keys.F1, typeof(Enum[]))!;

    Assert.Multiple(() => {
      Assert.That(terms, Is.EqualTo(new Enum[] { Keys.Control, Keys.Alt, Keys.F1 }));
      Assert.That(converter.ConvertFrom(terms), Is.EqualTo(Keys.Control | Keys.Alt | Keys.F1));
      Assert.That(converter.CanConvertFrom(typeof(string)) && converter.CanConvertTo(typeof(Enum[])), Is.True);
    });
  }

  [Test]
  public void KeysConverter_compares_and_lists_its_standard_values() {
    var converter = new KeysConverter();

    var values = converter.GetStandardValues()!.Cast<Keys>().ToList();

    Assert.Multiple(() => {
      Assert.That(converter.Compare(Keys.A, Keys.B), Is.LessThan(0));
      Assert.That(converter.Compare(Keys.Control | Keys.A, Keys.Control | Keys.A), Is.Zero);
      Assert.That(values, Does.Contain(Keys.F1).And.Contain(Keys.D0).And.Not.Contain(Keys.None));
      Assert.That(values, Is.Ordered);
      Assert.That(converter.GetStandardValuesSupported() && !converter.GetStandardValuesExclusive(), Is.True);
    });
  }
}
