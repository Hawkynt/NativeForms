using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The rarer <see cref="ComboBox"/> settings (PRD §7.4, #446): owner drawing of the drop-down and the
/// field, drop-down sizing, sorting, the field's flat styles, completion sources, the input limit, and
/// the events that tell the user's doing from the code's.
/// </summary>
[TestFixture]
internal sealed class ComboBoxOwnerDrawTests {
  private static HeadlessCanvasPeer Realize(ComboBox combo, out HeadlessBackend backend, HeadlessBackend? offer = null) {
    backend = offer ?? new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(combo);
    Application.Run(form, backend);
    return backend.Created.OfType<HeadlessCanvasPeer>().FirstOrDefault(c => c is not HeadlessPopupPeer)!; // none while promoted
  }

  private static ComboBox ComboOf(params string[] items) {
    var combo = new ComboBox { Bounds = new(10, 10, 120, 24) };
    combo.Items.AddRange(items);
    return combo;
  }

  private static HeadlessPopupPeer PopupOf(HeadlessBackend backend) => backend.Created.OfType<HeadlessPopupPeer>().Single();

  private static TextBox EditorOf(ComboBox combo) => combo.Controls.OfType<TextBox>().Single();

  // --- SelectionChangeCommitted ------------------------------------------------------------------

  [Test]
  public void SelectionChangeCommitted_fires_on_a_pick_from_the_drop_down() {
    var combo = ComboOf("a", "b", "c");
    var canvas = Realize(combo, out var backend);
    var events = new List<string>();
    combo.SelectedIndexChanged += (_, _) => events.Add($"changed {combo.SelectedIndex}");
    combo.SelectionChangeCommitted += (_, _) => events.Add($"committed {combo.SelectedIndex}");

    canvas.RaiseMouseDown(5, 5);
    PopupOf(backend).RaiseMouseDown(10, 25); // the second row

    Assert.That(events, Is.EqualTo(new[] { "changed 1", "committed 1" }));
  }

  [Test]
  public void SelectionChangeCommitted_fires_on_closed_arrows_and_letters() {
    var combo = ComboOf("apple", "banana", "cherry");
    var canvas = Realize(combo, out _);
    var commits = 0;
    combo.SelectionChangeCommitted += (_, _) => ++commits;

    canvas.RaiseKeyDown(Keys.Down);
    canvas.RaiseKeyPress('c');

    Assert.Multiple(() => {
      Assert.That(combo.SelectedIndex, Is.EqualTo(2));
      Assert.That(commits, Is.EqualTo(2));
    });
  }

  [Test]
  public void SelectionChangeCommitted_never_fires_for_a_programmatic_selection() {
    var combo = ComboOf("a", "b", "c");
    Realize(combo, out _);
    var commits = 0;
    combo.SelectionChangeCommitted += (_, _) => ++commits;

    combo.SelectedIndex = 1;
    combo.SelectedItem = "c";
    combo.Text = "a";
    combo.SelectedValue = "b";

    Assert.Multiple(() => {
      Assert.That(combo.SelectedIndex, Is.EqualTo(1));
      Assert.That(commits, Is.Zero);
    });
  }

  [Test]
  public void A_pick_in_the_platform_combo_commits() {
    var combo = ComboOf("a", "b");
    Realize(combo, out var backend, new HeadlessBackend { OfferNativeComboBox = true });
    var commits = 0;
    combo.SelectionChangeCommitted += (_, _) => ++commits;

    backend.LastComboBox!.RaiseUserSelect(1);

    Assert.That(commits, Is.EqualTo(1));
  }

  // --- TextUpdate and DropDownStyleChanged -------------------------------------------------------

  [Test]
  public void TextUpdate_fires_for_typing_only() {
    var combo = ComboOf("apple", "banana");
    combo.DropDownStyle = ComboBoxStyle.DropDown;
    Realize(combo, out _);
    var events = new List<string>();
    combo.TextUpdate += (_, _) => events.Add("update " + combo.Text);
    combo.TextChanged += (_, _) => events.Add("changed " + combo.Text);

    EditorOf(combo).Text = "x"; // what a keystroke does
    combo.Text = "y";
    combo.SelectedIndex = 1;

    Assert.That(events.Where(e => e.StartsWith("update", StringComparison.Ordinal)), Is.EqualTo(new[] { "update x" }));
    Assert.That(events.Take(2), Is.EqualTo(new[] { "update x", "changed x" }), "before the text change it announces");
  }

  [Test]
  public void DropDownStyleChanged_fires_when_the_style_changes() {
    var combo = new ComboBox();
    var raised = 0;
    combo.DropDownStyleChanged += (_, _) => ++raised;

    combo.DropDownStyle = ComboBoxStyle.DropDown;
    combo.DropDownStyle = ComboBoxStyle.DropDown;
    combo.DropDownStyle = ComboBoxStyle.DropDownList;

    Assert.That(raised, Is.EqualTo(2));
  }

  [Test]
  public void MaxLength_limits_the_editor() {
    var combo = new ComboBox { MaxLength = 5 };
    combo.DropDownStyle = ComboBoxStyle.DropDown;
    var editor = EditorOf(combo);

    combo.MaxLength = 7;

    Assert.That(editor.MaxLength, Is.EqualTo(7));
    Assert.That(new ComboBox { DropDownStyle = ComboBoxStyle.DropDown, MaxLength = 3 }.Controls.OfType<TextBox>().Single().MaxLength, Is.EqualTo(3));
  }

  // --- Owner drawing -----------------------------------------------------------------------------

  [Test]
  public void An_owner_drawn_drop_down_raises_DrawItem_per_row_at_ItemHeight() {
    var combo = ComboOf("a", "b", "c");
    combo.DrawMode = DrawMode.OwnerDrawFixed;
    combo.ItemHeight = 30;
    var drawn = new List<(int Index, Rectangle Bounds, DrawItemState State)>();
    combo.DrawItem += (_, e) => drawn.Add((e.Index, e.Bounds, e.State));
    var canvas = Realize(combo, out var backend);

    canvas.RaiseMouseDown(5, 5);
    drawn.Clear();
    var popup = PopupOf(backend);
    popup.RaiseMouseMove(10, 35);
    popup.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(popup.ShowCalls[0].Size, Is.EqualTo(new Size(120, 90)));
      Assert.That(drawn.Select(d => d.Index), Is.EqualTo(new[] { 0, 1, 2 }));
      Assert.That(drawn[1].Bounds, Is.EqualTo(new Rectangle(0, 30, 120, 30)));
      Assert.That(drawn[1].State.HasFlag(DrawItemState.Selected), Is.True, "the row under the pointer");
      Assert.That(drawn[0].State, Is.EqualTo(DrawItemState.None));
    });
  }

  [Test]
  public void An_owner_drawn_closed_field_is_drawn_as_the_combo_edit() {
    var combo = ComboOf("a", "b");
    combo.DrawMode = DrawMode.OwnerDrawFixed;
    var drawn = new List<(int Index, DrawItemState State)>();
    combo.DrawItem += (_, e) => drawn.Add((e.Index, e.State));
    var canvas = Realize(combo, out _);

    canvas.RaisePaint();
    combo.SelectedIndex = 1;
    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(drawn.Select(d => d.Index), Is.EqualTo(new[] { -1, 1 }), "nothing selected is index -1");
      Assert.That(drawn.All(d => d.State.HasFlag(DrawItemState.ComboBoxEdit)), Is.True);
      Assert.That(g.TextDraws, Is.Empty, "the handler draws the text");
    });
  }

  [Test]
  public void A_variable_drop_down_asks_each_item_once_and_sizes_to_the_answers() {
    var combo = ComboOf("a", "b", "c");
    combo.DrawMode = DrawMode.OwnerDrawVariable;
    var measured = new List<int>();
    combo.MeasureItem += (_, e) => {
      measured.Add(e.Index);
      e.ItemHeight = 10 * (e.Index + 1);
    };
    var canvas = Realize(combo, out var backend);

    canvas.RaiseMouseDown(5, 5);
    var popup = PopupOf(backend);
    popup.RaisePaint();
    popup.RaiseMouseDown(10, 15); // inside the second, 20 px row

    Assert.Multiple(() => {
      Assert.That(measured, Is.EqualTo(new[] { 0, 1, 2 }));
      Assert.That(popup.ShowCalls[0].Size.Height, Is.EqualTo(60));
      Assert.That(combo.SelectedIndex, Is.EqualTo(1));
    });
  }

  [Test]
  public void GetItemHeight_reads_the_measured_row_and_measures_on_demand() {
    var fixedCombo = ComboOf("a", "b");
    fixedCombo.ItemHeight = 17;
    var combo = ComboOf("a", "b", "c");
    combo.DrawMode = DrawMode.OwnerDrawVariable;
    var measured = new List<int>();
    combo.MeasureItem += (_, e) => {
      measured.Add(e.Index);
      e.ItemHeight = 10 * (e.Index + 1);
    };
    Realize(combo, out _);

    Assert.Multiple(() => {
      Assert.That(fixedCombo.GetItemHeight(5), Is.EqualTo(17), "a fixed-height combo has one height for every row");
      Assert.That(combo.GetItemHeight(2), Is.EqualTo(30), "asked before the drop-down ever opened");
      Assert.That(combo.GetItemHeight(0), Is.EqualTo(10));
      Assert.That(measured, Is.EqualTo(new[] { 0, 1, 2 }), "each item is asked once");
      Assert.That(() => combo.GetItemHeight(3), Throws.TypeOf<ArgumentOutOfRangeException>());
    });
  }

  [Test]
  public void An_owner_drawn_combo_is_not_promoted() {
    var combo = ComboOf("a");
    combo.DrawMode = DrawMode.OwnerDrawFixed;
    Realize(combo, out _, new HeadlessBackend { OfferNativeComboBox = true });

    Assert.That(combo.IsNativeWidget, Is.False);
  }

  // --- Drop-down sizing --------------------------------------------------------------------------

  [Test]
  public void DropDownWidth_widens_the_drop_down_but_never_narrows_it() {
    var wide = ComboOf("a");
    wide.DropDownWidth = 200;
    var narrow = ComboOf("a");
    narrow.DropDownWidth = 50;
    var wideCanvas = Realize(wide, out var wideBackend);
    var narrowCanvas = Realize(narrow, out var narrowBackend);

    wideCanvas.RaiseMouseDown(5, 5);
    narrowCanvas.RaiseMouseDown(5, 5);

    Assert.Multiple(() => {
      Assert.That(PopupOf(wideBackend).ShowCalls[0].Size.Width, Is.EqualTo(200));
      Assert.That(PopupOf(narrowBackend).ShowCalls[0].Size.Width, Is.EqualTo(120));
    });
  }

  [TestCase(true, 66)]
  [TestCase(false, 80)]
  public void DropDownHeight_sets_the_height_and_IntegralHeight_rounds_it_to_rows(bool integral, int expected) {
    var combo = ComboOf("a", "b", "c", "d", "e", "f", "g", "h", "i", "j");
    combo.DropDownHeight = 80;
    combo.IntegralHeight = integral;
    var canvas = Realize(combo, out var backend);

    canvas.RaiseMouseDown(5, 5);

    Assert.That(PopupOf(backend).ShowCalls[0].Size.Height, Is.EqualTo(expected), "22 px rows");
  }

  [Test]
  public void DropDownHeight_never_grows_past_the_rows() {
    var combo = ComboOf("a", "b");
    combo.DropDownHeight = 300;
    var canvas = Realize(combo, out var backend);

    canvas.RaiseMouseDown(5, 5);

    Assert.That(PopupOf(backend).ShowCalls[0].Size.Height, Is.EqualTo(44));
  }

  // --- Sorted ------------------------------------------------------------------------------------

  [Test]
  public void A_sorted_combo_lists_its_items_in_culture_order_and_keeps_the_selection() {
    var combo = ComboOf("pear", "apple");
    combo.SelectedIndex = 0; // pear

    combo.Sorted = true;
    combo.Items.Add("banana");

    Assert.Multiple(() => {
      Assert.That(combo.Items, Is.EqualTo(new[] { "apple", "banana", "pear" }));
      Assert.That(combo.SelectedItem, Is.EqualTo("pear"));
    });
  }

  // --- FlatStyle ---------------------------------------------------------------------------------

  [Test]
  public void A_flat_field_sets_the_arrow_off_in_a_button_coloured_box() {
    var standard = ComboOf("a");
    var flat = ComboOf("a");
    flat.FlatStyle = FlatStyle.Flat;
    var theme = standard.Theme;
    var zone = $"fill #{theme.ControlBackground.A:X2}{theme.ControlBackground.R:X2}{theme.ControlBackground.G:X2}{theme.ControlBackground.B:X2} {120 - theme.ScrollBarSize - 1},0,";

    var standardOps = Realize(standard, out _).RaisePaint().Operations;
    var flatOps = Realize(flat, out _).RaisePaint().Operations;

    Assert.Multiple(() => {
      Assert.That(standardOps, Has.None.StartsWith(zone));
      Assert.That(flatOps, Has.Some.StartsWith(zone));
    });
  }

  [Test]
  public void A_popup_field_is_flat_until_the_pointer_is_over_it() {
    var combo = ComboOf("a");
    combo.FlatStyle = FlatStyle.Popup;
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(new Button { Text = "first" }); // takes the focus, which would lift the field too
    form.Controls.Add(combo);
    Application.Run(form, backend);
    var canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single(c => c is not HeadlessPopupPeer);
    var fills = () => canvas.RaisePaint().Operations.Count(op => op.StartsWith("fill ", StringComparison.Ordinal));

    var resting = fills();
    canvas.RaiseMouseMove(5, 5);
    var hovered = fills();
    canvas.RaiseMouseLeave();

    Assert.Multiple(() => {
      Assert.That(hovered, Is.EqualTo(resting - 1), "no flat arrow box while hovered");
      Assert.That(fills(), Is.EqualTo(resting));
    });
  }

  [TestCase(FlatStyle.Flat, false)]
  [TestCase(FlatStyle.Popup, false)]
  [TestCase(FlatStyle.System, true)]
  public void Only_the_standard_looks_are_promoted(FlatStyle style, bool native) {
    var combo = ComboOf("a");
    combo.FlatStyle = style;
    Realize(combo, out _, new HeadlessBackend { OfferNativeComboBox = true });

    Assert.That(combo.IsNativeWidget, Is.EqualTo(native));
  }

  // --- Completion sources ------------------------------------------------------------------------

  private static ComboBox Editable(AutoCompleteMode mode, AutoCompleteSource source, out HeadlessBackend backend, params string[] items) {
    var combo = ComboOf(items);
    combo.DropDownStyle = ComboBoxStyle.DropDown;
    combo.AutoCompleteMode = mode;
    combo.AutoCompleteSource = source;
    Realize(combo, out backend);
    return combo;
  }

  [Test]
  public void A_custom_source_completes_from_its_own_strings() {
    var combo = Editable(AutoCompleteMode.Append, AutoCompleteSource.CustomSource, out _, "apple");
    combo.AutoCompleteCustomSource.AddRange("Berlin", "Bern");

    EditorOf(combo).Text = "Ber";

    Assert.That(combo.Text, Is.EqualTo("Berlin"));
  }

  [Test]
  public void An_assigned_custom_source_replaces_the_strings_completions_come_from() {
    var combo = Editable(AutoCompleteMode.Append, AutoCompleteSource.CustomSource, out _, "apple");
    combo.AutoCompleteCustomSource.Add("Bern");
    var cities = new AutoCompleteStringCollection();
    cities.AddRange("Berlin");

    combo.AutoCompleteCustomSource = cities;
    EditorOf(combo).Text = "Ber";

    Assert.Multiple(() => {
      Assert.That(combo.AutoCompleteCustomSource, Is.SameAs(cities));
      Assert.That(combo.Text, Is.EqualTo("Berlin"));
    });
  }

  [Test]
  public void Assigning_no_custom_source_leaves_an_empty_one() {
    var combo = new ComboBox();
    combo.AutoCompleteCustomSource.Add("Bern");

    combo.AutoCompleteCustomSource = null;

    Assert.That(combo.AutoCompleteCustomSource, Is.Empty);
  }

  [Test]
  public void Committing_a_custom_suggestion_sets_the_text_and_selects_a_matching_item() {
    var combo = Editable(AutoCompleteMode.Suggest, AutoCompleteSource.CustomSource, out var backend, "Bern", "Rome");
    combo.AutoCompleteCustomSource.AddRange("Berlin", "Bern");
    var commits = 0;
    combo.SelectionChangeCommitted += (_, _) => ++commits;

    EditorOf(combo).Text = "Ber";
    var popup = PopupOf(backend);
    var rows = popup.RaisePaint().TextDraws.Select(d => d.Text).ToList();
    popup.RaiseMouseDown(10, 25); // "Bern"

    Assert.Multiple(() => {
      Assert.That(rows, Is.EqualTo(new[] { "Berlin", "Bern" }));
      Assert.That(combo.Text, Is.EqualTo("Bern"));
      Assert.That(combo.SelectedIndex, Is.Zero);
      Assert.That(commits, Is.EqualTo(1));
      Assert.That(combo.DroppedDown, Is.False);
    });
  }

  [Test]
  public void A_file_system_source_completes_paths() {
    var root = Path.Combine(TestContext.CurrentContext.WorkDirectory, "autocomplete-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(Path.Combine(root, "Documents"));
    File.WriteAllText(Path.Combine(root, "Downloads.txt"), "");
    try {
      var files = Editable(AutoCompleteMode.Append, AutoCompleteSource.FileSystem, out _);
      var folders = Editable(AutoCompleteMode.Append, AutoCompleteSource.FileSystemDirectories, out _);
      var prefix = root + Path.DirectorySeparatorChar + "Dow";

      EditorOf(files).Text = prefix;
      EditorOf(folders).Text = root + Path.DirectorySeparatorChar + "D";

      Assert.Multiple(() => {
        Assert.That(files.Text, Is.EqualTo(Path.Combine(root, "Downloads.txt")));
        Assert.That(folders.Text, Is.EqualTo(Path.Combine(root, "Documents")));
      });
    } finally {
      Directory.Delete(root, recursive: true);
    }
  }

  [Test]
  public void Source_None_completes_nothing() {
    var combo = Editable(AutoCompleteMode.Append, AutoCompleteSource.None, out _, "apple");

    EditorOf(combo).Text = "ap";

    Assert.That(combo.Text, Is.EqualTo("ap"));
  }
}
