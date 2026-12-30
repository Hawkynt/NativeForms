using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Backends.Gtk;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// A letter typed on a real GTK list or closed combo box selects the next item starting with it, as in Windows Forms, and
/// GTK's search box, a window that takes the keyboard, stays shut (#1092). Without a display the fixture is ignored.
/// </summary>
[TestFixture]
public sealed class GtkTypeAheadTests {
  [Test]
  public void Given_a_native_list_When_letters_are_typed_Then_each_selects_the_next_match_and_the_list_keeps_the_keyboard([Values] bool combo) {
    if (!OperatingSystem.IsLinux() || string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY")))
      Assert.Ignore("Works on real GTK widgets, which need a display.");

    string[] items = ["alpha", "beta", "gamma", "Beer"];
    var form = new Form { ClientSize = new(240, 200) };
    var list = new ListBox { Bounds = new(10, 10, 160, 120) };
    var box = new ComboBox { Bounds = new(10, 10, 160, 28), DropDownStyle = ComboBoxStyle.DropDownList };
    list.Items.AddRange(items);
    box.Items.AddRange(items);
    ListControl control = combo ? box : list;
    form.Controls.Add(control);
    control.SelectedIndex = 0;
    var selected = new List<int>();
    var released = new List<Keys>();
    control.SelectedValueChanged += (_, _) => selected.Add(control.SelectedIndex);
    control.KeyUp += (_, e) => released.Add(e.KeyCode);

    Keys[] typed = [Keys.B, Keys.B, Keys.B, Keys.G, Keys.X, Keys.F | Keys.Control, Keys.A];
    var step = -2;
    var waited = 0;
    bool native = false, focused = false;
    var timer = new Timer { Interval = 30 };
    timer.Tick += (_, _) => {
      if (step >= 0 && released.Count <= step && ++waited < 100)
        return;
      waited = 0;
      switch (++step) {
        case -1:
          form.Activate();
          control.Focus();
          return;
        case var at when at < typed.Length:
          var key = typed[at];
          var chord = (key & Keys.Control) != 0;
          KeyStroke[] strokes = [new(key & Keys.KeyCode, true), new(key & Keys.KeyCode, false)];
          Application.Current!.SendKeys(chord ? [new(Keys.ControlKey, true), .. strokes, new(Keys.ControlKey, false)] : strokes);
          return;
        default:
          (native, focused) = (control.IsNativeWidget, control.Focused);
          timer.Stop();
          form.Close();
          return;
      }
    };
    timer.Start();
    Application.Run(form, new GtkBackend());

    Assert.Multiple(() => {
      Assert.That(native, Is.True);
      Assert.That(selected, Is.EqualTo(new[] { 1, 3, 1, 2, 0 }));
      Assert.That(released.Where(k => k != Keys.ControlKey), Is.EqualTo(typed.Select(k => k & Keys.KeyCode)), "every release is the list's");
      Assert.That(focused, Is.True);
    });
  }
}
