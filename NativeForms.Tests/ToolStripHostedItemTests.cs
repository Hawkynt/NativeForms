using Hawkynt.NativeForms.Tests.Fakes;
#if !NETFRAMEWORK // there for every file
using ContentAlignment = Hawkynt.NativeForms.Drawing.ContentAlignment;
#endif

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
  public void A_hosted_item_raises_the_events_of_its_control_with_itself_as_the_sender() {
    // Converted handlers cast the sender to the item: (ToolStripComboBox)sender.
    var senders = new List<object?>();
    EventHandler record = (s, _) => senders.Add(s);
    var combo = new ToolStripComboBox();
    combo.Items.AddRange(["a", "b"]);
    combo.SelectedIndexChanged += record;
    combo.TextChanged += record;
    combo.ComboBox.SelectedIndex = 1;
    Assert.That(senders, Is.Not.Empty.And.All.SameAs(combo));

    senders.Clear();
    combo.SelectedIndexChanged -= record;
    combo.TextChanged -= record;
    combo.ComboBox.SelectedIndex = 0;
    Assert.That(senders, Is.Empty);

    var text = new ToolStripTextBox();
    text.TextChanged += record;
    text.TextChanged += record;
    text.TextBox.Text = "x";
    text.TextChanged -= record;
    text.TextBox.Text = "y";
    text.ReadOnlyChanged += record;
    text.TextBox.ReadOnly = true;
    Assert.That(senders, Has.Count.EqualTo(4).And.All.SameAs(text), "two handlers, then one, then ReadOnly");
  }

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
  // ---- forwarded members of the hosted controls (#559) ----

  [Test]
  public void Text_box_item_members_round_trip_through_the_hosted_box() {
    var item = new ToolStripTextBox {
      Multiline = true,
      WordWrap = false,
      HideSelection = false,
      ShortcutsEnabled = false,
      AutoCompleteMode = AutoCompleteMode.SuggestAppend,
      AutoCompleteSource = AutoCompleteSource.CustomSource,
      Lines = ["first", "second"],
    };
    item.AutoCompleteCustomSource.Add("needle");
    item.Modified = true;

    Assert.Multiple(() => {
      Assert.That(item.TextBox.WordWrap, Is.False);
      Assert.That(item.TextBox.HideSelection, Is.False);
      Assert.That(item.TextBox.ShortcutsEnabled, Is.False);
      Assert.That(item.TextBox.AutoCompleteMode, Is.EqualTo(AutoCompleteMode.SuggestAppend));
      Assert.That(item.TextBox.AutoCompleteSource, Is.EqualTo(AutoCompleteSource.CustomSource));
      Assert.That(item.TextBox.AutoCompleteCustomSource, Is.SameAs(item.AutoCompleteCustomSource).And.EquivalentTo(new[] { "needle" }));
      Assert.That(item.Text, Is.EqualTo("first\nsecond"));
      Assert.That(item.Lines, Is.EqualTo(new[] { "first", "second" }));
      Assert.That(item.TextLength, Is.EqualTo("first\nsecond".Length));
      Assert.That(item.TextBox.Modified, Is.True);
    });
  }

  [Test]
  public void A_text_box_items_completion_source_can_be_assigned_and_is_shared_with_its_box() {
    var item = new ToolStripTextBox { AutoCompleteMode = AutoCompleteMode.Suggest, AutoCompleteSource = AutoCompleteSource.CustomSource };
    var source = new AutoCompleteStringCollection { "alpha", "beta" };

    item.AutoCompleteCustomSource = source;
    var assigned = item.AutoCompleteCustomSource;
    item.AutoCompleteCustomSource = null;

    Assert.Multiple(() => {
      Assert.That(assigned, Is.SameAs(source));
      Assert.That(item.TextBox.AutoCompleteCustomSource, Is.Not.SameAs(source).And.Empty, "null leaves an empty collection, as on the box");
      Assert.That(item.AutoCompleteCustomSource, Is.SameAs(item.TextBox.AutoCompleteCustomSource));
    });
  }

  [Test]
  public void Text_box_item_change_events_are_the_hosted_box_events() {
    var item = new ToolStripTextBox();
    var raised = new List<string>();
    void Log(object? sender, EventArgs e) => raised.Add(sender == item ? "item" : "other");
    item.AcceptsTabChanged += (s, e) => raised.Add("AcceptsTab");
    item.BorderStyleChanged += (s, e) => raised.Add("BorderStyle");
    item.HideSelectionChanged += (s, e) => raised.Add("HideSelection");
    item.ModifiedChanged += (s, e) => raised.Add("Modified");
    item.MultilineChanged += (s, e) => raised.Add("Multiline");
    item.ReadOnlyChanged += (s, e) => raised.Add("ReadOnly");
    item.TextBoxTextAlignChanged += (s, e) => raised.Add("TextBoxTextAlign");
    item.ReadOnlyChanged += Log;

    item.AcceptsTab = true;
    item.BorderStyle = BorderStyle.None;
    item.HideSelection = false;
    item.Modified = true;
    item.Multiline = true;
    item.ReadOnly = true;
    item.TextBoxTextAlign = ContentAlignment.MiddleRight;
    item.ReadOnlyChanged -= Log;
    item.ReadOnly = false;

    Assert.That(raised, Is.EqualTo(new[] { "AcceptsTab", "BorderStyle", "HideSelection", "Modified", "Multiline", "ReadOnly", "item", "TextBoxTextAlign", "ReadOnly" }));
  }

  [Test]
  public void Typing_into_a_text_box_item_sets_Modified_and_raises_ModifiedChanged_once() {
    var item = new ToolStripTextBox { Text = "a" };
    CreateStrip(out _, out var backend, 300, item);
    var changes = 0;
    item.ModifiedChanged += (_, _) => ++changes;

    var editor = backend.Created.OfType<HeadlessTextBoxPeer>().Single();
    editor.SimulateUserInput("ab");
    editor.SimulateUserInput("abc");

    Assert.Multiple(() => {
      Assert.That(item.Modified, Is.True);
      Assert.That(changes, Is.EqualTo(1));
    });
  }

  [Test]
  public void Combo_box_item_members_round_trip_through_the_hosted_combo() {
    var item = new ToolStripComboBox {
      DropDownHeight = 150,
      DropDownWidth = 200,
      IntegralHeight = false,
      FlatStyle = FlatStyle.Flat,
      MaxLength = 8,
      Sorted = true,
      AutoCompleteSource = AutoCompleteSource.CustomSource,
    };
    item.AutoCompleteCustomSource.Add("Draft");
    item.Items.AddRange(["Final", "Draft", "Review"]);

    Assert.Multiple(() => {
      Assert.That(item.ComboBox.DropDownHeight, Is.EqualTo(150));
      Assert.That(item.ComboBox.DropDownWidth, Is.EqualTo(200));
      Assert.That(item.ComboBox.IntegralHeight, Is.False);
      Assert.That(item.ComboBox.FlatStyle, Is.EqualTo(FlatStyle.Flat));
      Assert.That(item.ComboBox.MaxLength, Is.EqualTo(8));
      Assert.That(item.ComboBox.Sorted, Is.True);
      Assert.That(item.Items, Is.EqualTo(new[] { "Draft", "Final", "Review" }), "sorted as they arrive");
      Assert.That(item.ComboBox.AutoCompleteSource, Is.EqualTo(AutoCompleteSource.CustomSource));
      Assert.That(item.AutoCompleteCustomSource, Is.SameAs(item.ComboBox.AutoCompleteCustomSource));
      Assert.That(item.GetItemHeight(0), Is.EqualTo(item.ComboBox.ItemHeight));
    });
  }

  [Test]
  public void Combo_box_item_finds_items_like_WinForms() {
    var item = new ToolStripComboBox();
    item.Items.AddRange(["Draft", "Final", "draft copy", "Review"]);

    Assert.Multiple(() => {
      Assert.That(item.FindString("dr"), Is.EqualTo(0), "prefix, ignoring case");
      Assert.That(item.FindString("DR", 0), Is.EqualTo(2), "starts after the given index");
      Assert.That(item.FindString("dr", 2), Is.EqualTo(0), "wraps past the end");
      Assert.That(item.FindString("x"), Is.EqualTo(-1));
      Assert.That(item.FindString(null), Is.EqualTo(-1));
      Assert.That(item.FindString(""), Is.EqualTo(0), "the empty prefix matches the first item");
      Assert.That(item.FindStringExact("draft"), Is.EqualTo(0));
      Assert.That(item.FindStringExact("draft", 0), Is.EqualTo(0), "the item itself is found last");
      Assert.That(item.FindStringExact("Draft c"), Is.EqualTo(-1), "exact means the whole text");
      Assert.That(() => item.FindString("d", 4), Throws.TypeOf<ArgumentOutOfRangeException>());
      Assert.That(() => item.FindString("d", -2), Throws.TypeOf<ArgumentOutOfRangeException>());
      Assert.That(new ToolStripComboBox().FindString("d", 3), Is.EqualTo(-1), "an empty list finds nothing");
    });
  }

  [Test]
  public void Combo_box_item_selects_in_the_editable_field_only() {
    var item = new ToolStripComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
    item.Items.AddRange(["Draft", "Final"]);
    item.SelectedIndex = 1;
    item.Select(1, 2);
    item.SelectedText = "x";

    Assert.Multiple(() => {
      Assert.That((item.SelectionStart, item.SelectionLength, item.SelectedText), Is.EqualTo((0, 0, "")), "the closed style has no field");
      Assert.That(item.Text, Is.EqualTo("Final"));
    });

    item.DropDownStyle = ComboBoxStyle.DropDown;
    item.Text = "needle";
    item.Select(1, 3);
    Assert.That((item.SelectionStart, item.SelectionLength, item.SelectedText), Is.EqualTo((1, 3, "eed")));

    item.SelectedText = "oo";
    Assert.That(item.Text, Is.EqualTo("noole"));

    item.SelectAll();
    Assert.That(item.SelectedText, Is.EqualTo("noole"));
    Assert.That(() => item.Select(-1, 0), Throws.TypeOf<ArgumentOutOfRangeException>());
  }

  [Test]
  public void Combo_box_item_events_are_the_hosted_combo_events() {
    var item = new ToolStripComboBox { DropDownStyle = ComboBoxStyle.DropDown };
    CreateStrip(out _, out var backend, 300, item);
    var raised = new List<string>();
    item.DropDownStyleChanged += (s, _) => raised.Add(s == item ? "DropDownStyle" : "other");
    item.TextUpdate += (_, _) => raised.Add("TextUpdate");
    item.TextChanged += (_, _) => raised.Add("TextChanged");

    item.Text = "set in code";
    backend.Created.OfType<HeadlessTextBoxPeer>().Single().SimulateUserInput("typed");
    item.DropDownStyle = ComboBoxStyle.DropDownList;

    Assert.That(raised, Is.EqualTo(new[] { "TextChanged", "TextUpdate", "TextChanged", "DropDownStyle" }), "code-set text raises no TextUpdate");
  }

  [Test]
  public void Combo_box_BeginUpdate_and_EndUpdate_bracket_item_changes() {
    var item = new ToolStripComboBox();
    item.BeginUpdate();
    item.Items.AddRange(["Draft", "Final"]);
    item.EndUpdate();

    Assert.That(item.Items, Is.EqualTo(new[] { "Draft", "Final" }));
  }
}
