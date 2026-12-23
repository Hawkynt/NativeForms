using Hawkynt.NativeForms.Tests.Fakes;
using ContentAlignment = Hawkynt.NativeForms.Drawing.ContentAlignment;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="ToolStripComboBox"/> and <see cref="ToolStripTextBox"/>: tool strip items that host the
/// toolkit's own combo box and text box through <see cref="ToolStripControlHost"/> (#350).
/// </summary>
[TestFixture]
internal sealed class ToolStripHostedItemTests {
  /// <summary>Realizes a toolbar holding <paramref name="items"/> on a fresh form and paints it once;
  /// the bar has placed its hosted controls by then, in its layout pass.</summary>
  private static ToolStrip CreateStrip(out HeadlessCanvasPeer canvas, out HeadlessBackend backend, int width, params ToolStripItem[] items) {
    var strip = new ToolStrip { Bounds = new(0, 0, width, 28) };
    backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(strip);
    Application.Run(form, backend);
    canvas = backend.Created.OfType<HeadlessCanvasPeer>().First();
    strip.Items.AddRange(items);
    canvas.RaisePaint();
    return strip;
  }

  // ---- ToolStripTextBox ----

  [Test]
  public void Given_a_tool_strip_with_a_text_box_When_typing_Then_TextChanged_is_raised_and_the_item_keeps_its_width() {
    var item = new ToolStripTextBox();
    var strip = CreateStrip(out var canvas, out var backend, 300, new ToolStripButton("Go"), item);
    var widthBefore = strip.MeasureItemWidth(1);
    var boundsBefore = item.TextBox.Bounds;
    var changes = 0;
    item.TextChanged += (_, _) => ++changes;

    var editor = backend.Created.OfType<HeadlessTextBoxPeer>().Single();
    for (var typed = 1; typed <= "find me".Length; ++typed)
      editor.SimulateUserInput("find me"[..typed]); // one keystroke at a time, caret at the end
    canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(changes, Is.EqualTo("find me".Length), "one TextChanged per keystroke");
      Assert.That(item.Text, Is.EqualTo("find me"));
      Assert.That(strip.MeasureItemWidth(1), Is.EqualTo(widthBefore), "the slot does not grow with the text");
      Assert.That(item.TextBox.Bounds, Is.EqualTo(boundsBefore));
    });
  }

  [Test]
  public void A_text_box_item_hosts_a_TextBox_with_the_WinForms_default_width() {
    var item = new ToolStripTextBox();

    Assert.Multiple(() => {
      Assert.That(item.Control, Is.SameAs(item.TextBox));
      Assert.That(item.HostWidth, Is.EqualTo(100));
      Assert.That(item.TextBoxTextAlign, Is.EqualTo(ContentAlignment.MiddleLeft));
      Assert.That(item.ReadOnly, Is.False);
      Assert.That(item.MaxLength, Is.Zero);
    });
  }

  [Test]
  public void Text_box_settings_reach_the_hosted_box_and_its_native_editor() {
    var item = new ToolStripTextBox {
      Text = "abc",
      ReadOnly = true,
      MaxLength = 12,
      TextBoxTextAlign = ContentAlignment.MiddleRight,
      PlaceholderText = "Search",
      CharacterCasing = CharacterCasing.Upper,
    };
    CreateStrip(out _, out var backend, 300, item);

    var peer = backend.Created.OfType<HeadlessTextBoxPeer>().Single();
    Assert.Multiple(() => {
      Assert.That(item.TextBox.Text, Is.EqualTo("ABC"), "casing is the box's own normalization");
      Assert.That(peer.Text, Is.EqualTo("ABC"));
      Assert.That(peer.ReadOnly, Is.True);
      Assert.That(peer.MaxLength, Is.EqualTo(12));
      Assert.That(peer.TextAlign, Is.EqualTo(ContentAlignment.MiddleRight));
      Assert.That(peer.Placeholder, Is.EqualTo("Search"));
    });

    item.TextBoxTextAlign = ContentAlignment.MiddleCenter;
    Assert.That(peer.TextAlign, Is.EqualTo(ContentAlignment.MiddleCenter), "a change after realization forwards");
  }

  [Test]
  public void Selection_helpers_act_on_the_hosted_box() {
    var item = new ToolStripTextBox { Text = "hello" };

    item.SelectAll();
    Assert.That((item.SelectionStart, item.SelectionLength), Is.EqualTo((0, 5)));

    item.Select(1, 2);
    Assert.That(item.SelectedText, Is.EqualTo("el"));

    item.AppendText("!");
    Assert.That(item.Text, Is.EqualTo("hello!"));

    item.Clear();
    Assert.That(item.Text, Is.Empty);
  }

  [Test]
  public void Keys_typed_into_the_box_reach_the_items_KeyDown() {
    var item = new ToolStripTextBox();
    CreateStrip(out _, out var backend, 300, item);
    var keys = new List<Keys>();
    item.KeyDown += (_, e) => keys.Add(e.KeyCode);

    backend.Created.OfType<HeadlessTextBoxPeer>().Single().SimulateKeyDown(Keys.Enter);

    Assert.That(keys, Is.EqualTo(new[] { Keys.Enter }), "a search box commits on Enter");
  }

  [Test]
  public void The_overflow_row_of_a_text_box_shows_what_the_box_holds() {
    var item = new ToolStripTextBox { Text = "query" };
    item.Text = "a & b"; // an ampersand is data here, not a mnemonic marker

    Assert.That(((ToolStripItem)item).Text, Is.EqualTo("a & b"), "the item caption mirrors the box for the overflow menu");
    Assert.That(item.UseMnemonic, Is.False);
  }

  // ---- ToolStripComboBox ----

  [Test]
  public void Given_a_combo_box_item_with_three_items_When_one_is_selected_Then_SelectedIndexChanged_is_raised() {
    var item = new ToolStripComboBox();
    item.Items.AddRange(["Small", "Medium", "Large"]);
    CreateStrip(out _, out var backend, 300, item);
    var changes = 0;
    item.SelectedIndexChanged += (_, _) => ++changes;
    var field = backend.Created.OfType<HeadlessCanvasPeer>().Single(c => c.Bounds == item.ComboBox.Bounds);

    field.RaiseMouseDown(5, 5); // opens the list below the field
    var popup = backend.Created.OfType<HeadlessPopupPeer>().Last();
    popup.RaiseMouseMove(10, 25); // row 1
    popup.RaiseMouseDown(10, 25);

    Assert.Multiple(() => {
      Assert.That(changes, Is.EqualTo(1));
      Assert.That(item.SelectedIndex, Is.EqualTo(1));
      Assert.That(item.SelectedItem, Is.EqualTo("Medium"));
      Assert.That(item.Text, Is.EqualTo("Medium"));
    });
  }

  [Test]
  public void A_combo_box_item_hosts_a_ComboBox_with_the_WinForms_default_width() {
    var item = new ToolStripComboBox();

    Assert.Multiple(() => {
      Assert.That(item.Control, Is.SameAs(item.ComboBox));
      Assert.That(item.HostWidth, Is.EqualTo(121));
      Assert.That(item.Items, Is.SameAs(item.ComboBox.Items));
      Assert.That(item.SelectedIndex, Is.EqualTo(-1));
      Assert.That(item.DropDownStyle, Is.EqualTo(item.ComboBox.DropDownStyle));
    });
  }

  [Test]
  public void Combo_box_settings_and_events_forward_to_the_hosted_combo() {
    var item = new ToolStripComboBox { DropDownStyle = ComboBoxStyle.DropDown, MaxDropDownItems = 5 };
    item.Items.AddRange(["One", "Two", "Three"]);
    var opened = 0;
    var closed = 0;
    var texts = 0;
    item.DropDown += (_, _) => ++opened;
    item.DropDownClosed += (_, _) => ++closed;
    item.TextChanged += (_, _) => ++texts;
    CreateStrip(out _, out _, 300, item);

    item.Text = "Two";
    item.DroppedDown = true;
    item.DroppedDown = false;

    Assert.Multiple(() => {
      Assert.That(item.ComboBox.DropDownStyle, Is.EqualTo(ComboBoxStyle.DropDown));
      Assert.That(item.ComboBox.MaxDropDownItems, Is.EqualTo(5));
      Assert.That(item.ComboBox.Text, Is.EqualTo("Two"));
      Assert.That(texts, Is.GreaterThanOrEqualTo(1));
      Assert.That((opened, closed), Is.EqualTo((1, 1)));
    });
  }

  [Test]
  public void The_overflow_row_of_a_combo_box_shows_the_selection() {
    var item = new ToolStripComboBox();
    item.Items.AddRange(["Draft", "Final"]);

    item.SelectedIndex = 1;

    Assert.That(((ToolStripItem)item).Text, Is.EqualTo("Final"));
  }

  // ---- overflow ----

  [Test]
  public void Hosted_items_move_into_the_overflow_like_other_items() {
    var combo = new ToolStripComboBox();
    combo.Items.AddRange(["Draft", "Final"]);
    combo.SelectedIndex = 0;
    var search = new ToolStripTextBox { Text = "needle" };
    var strip = CreateStrip(out var canvas, out var backend, 140, new ToolStripButton("A"), combo, search);

    Assert.Multiple(() => {
      Assert.That(strip.HasOverflow, Is.True);
      Assert.That(combo.ComboBox.Visible, Is.False, "an overflowed host hides its control");
      Assert.That(search.TextBox.Visible, Is.False);
    });

    canvas.RaiseMouseDown(130, 5); // the chevron zone
    var popup = backend.Created.OfType<HeadlessPopupPeer>().Last();
    var g = popup.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(popup.IsShown, Is.True);
      Assert.That(g.DrewText("Draft"), Is.True, "the combo is listed with its selection");
      Assert.That(g.DrewText("needle"), Is.True, "the text box is listed with its text");
    });

    strip.Width = 400;
    canvas.RaisePaint();
    Assert.Multiple(() => {
      Assert.That(strip.HasOverflow, Is.False);
      Assert.That(combo.ComboBox.Visible, Is.True, "room again brings the control back");
      Assert.That(search.TextBox.Visible, Is.True);
    });
  }
}
