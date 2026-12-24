using System.Drawing;
using Hawkynt.NativeForms;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// A control created without a size starts at its <see cref="Control.DefaultSize"/>, as in Windows
/// Forms: a docked <see cref="Label"/> or scroll bar that started at 0×0 kept its zero thickness and
/// was invisible.
/// </summary>
[TestFixture]
internal sealed class DefaultSizeTests {
  private sealed class Sized : OwnerDrawnControl {
    protected override Size DefaultSize => new(42, 7);
  }

  [Test]
  public void Label_starts_at_100_by_23()
      => Assert.That(new Label().Size, Is.EqualTo(new Size(100, 23)));

  [Test]
  public void VScrollBar_starts_at_scroll_bar_width_by_80()
      => Assert.That(new VScrollBar().Size, Is.EqualTo(new Size(17, 80)));

  [Test]
  public void HScrollBar_starts_at_80_by_scroll_bar_height()
      => Assert.That(new HScrollBar().Size, Is.EqualTo(new Size(80, 17)));

  private sealed class Plain : OwnerDrawnControl;

  [Test]
  public void A_control_without_a_default_stays_empty()
      => Assert.That(new Plain().Size, Is.EqualTo(Size.Empty));

  /// <summary>
  /// #606: every control with a Windows Forms counterpart starts at that counterpart's
  /// <c>DefaultSize</c> (dotnet/winforms, Segoe UI 9 pt at 96 DPI where WinForms derives a height from
  /// the font), so a designer file that leaves the size out shows the control as WinForms does.
  /// </summary>
  private static IEnumerable<TestCaseData> WinFormsDefaults() {
    yield return Case(() => new Button(), 75, 23);
    yield return Case(() => new CheckBox(), 104, 24);
    yield return Case(() => new RadioButton(), 104, 24);
    yield return Case(() => new Label(), 100, 23);
    yield return Case(() => new LinkLabel(), 100, 23);
    yield return Case(() => new TextBox(), 100, 23);
    yield return Case(() => new MaskedTextBox(), 100, 23);
    yield return Case(() => new RichTextBox(), 100, 96);
    yield return Case(() => new ComboBox(), 121, 23);
    yield return Case(() => new ListBox(), 120, 96);
    yield return Case(() => new CheckedListBox(), 120, 96);
    yield return Case(() => new ListView(), 121, 97);
    yield return Case(() => new TreeView(), 121, 97);
    yield return Case(() => new Panel(), 200, 100);
    yield return Case(() => new GroupBox(), 200, 100);
    yield return Case(() => new FlowLayoutPanel(), 200, 100);
    yield return Case(() => new TableLayoutPanel(), 200, 100);
    yield return Case(() => new TabControl(), 200, 100);
    yield return Case(() => new TabPage(), 200, 100);
    yield return Case(() => new SplitContainer(), 150, 100);
    yield return Case(() => new Splitter(), 3, 3);
    yield return Case(() => new UserControl(), 150, 150);
    yield return Case(() => new ProgressBar(), 100, 23);
    yield return Case(() => new TrackBar(), 104, 45);
    yield return Case(() => new DateTimePicker(), 200, 23);
    yield return Case(() => new NumericUpDown(), 120, 23);
    yield return Case(() => new DomainUpDown(), 120, 23);
    yield return Case(() => new PictureBox(), 100, 50);
    yield return Case(() => new DataGridView(), 240, 150);
    yield return Case(() => new PropertyGrid(), 130, 130);
    yield return Case(() => new WebView(), 250, 250);
    yield return Case(() => new HScrollBar(), 80, 17);
    yield return Case(() => new VScrollBar(), 17, 80);
    yield return Case(() => new ToolStrip(), 100, 25);
    yield return Case(() => new MenuStrip(), 200, 24);
    yield return Case(() => new StatusStrip(), 200, 22);

    static TestCaseData Case(Func<Control> create, int width, int height) {
      var control = create();
      return new TestCaseData(control, new Size(width, height)).SetArgDisplayNames(control.GetType().Name);
    }
  }

  [TestCaseSource(nameof(WinFormsDefaults))]
  public void A_control_starts_at_the_Windows_Forms_default_size(Control control, Size expected)
      => Assert.That(control.Size, Is.EqualTo(expected));

  [Test]
  public void A_user_control_without_a_designed_size_is_150_by_150() {
    var form = new Form { Size = new(400, 300) };
    var user = new UserControl();
    form.Controls.Add(user);

    Assert.That(user.Bounds, Is.EqualTo(new Rectangle(0, 0, 150, 150)));
  }

  [Test]
  public void A_derived_control_can_override_the_default()
      => Assert.That(new Sized().Size, Is.EqualTo(new Size(42, 7)));

  [Test]
  public void An_explicit_size_replaces_the_default() {
    Assert.Multiple(() => {
      Assert.That(new Label { Width = 10 }.Size, Is.EqualTo(new Size(10, 23)));
      Assert.That(new Label { Bounds = new(1, 2, 3, 4) }.Bounds, Is.EqualTo(new Rectangle(1, 2, 3, 4)));
      Assert.That(new Label { Size = Size.Empty }.Size, Is.EqualTo(Size.Empty));
    });
  }

  [Test]
  public void A_docked_label_keeps_its_default_height_and_takes_the_width() {
    var panel = new Panel { Bounds = new(0, 0, 600, 400) };
    var label = new Label { Text = "docked", Dock = DockStyle.Top };

    panel.Controls.Add(label);

    Assert.That(label.Bounds, Is.EqualTo(new Rectangle(0, 0, 600, 23)));
  }

  [Test]
  public void Docked_scroll_bars_keep_their_thickness() {
    var panel = new Panel { Bounds = new(0, 0, 300, 200) };
    var vertical = new VScrollBar { Dock = DockStyle.Right };
    var horizontal = new HScrollBar { Dock = DockStyle.Bottom };

    panel.Controls.Add(vertical);
    panel.Controls.Add(horizontal);

    Assert.Multiple(() => {
      Assert.That(vertical.Width, Is.EqualTo(17));
      Assert.That(vertical.Height, Is.GreaterThan(0));
      Assert.That(horizontal.Height, Is.EqualTo(17));
      Assert.That(horizontal.Width, Is.GreaterThan(0));
    });
  }
}
