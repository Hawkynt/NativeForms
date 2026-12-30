using static Hawkynt.NativeForms.Design.Tests.NrbfWriter;

namespace Hawkynt.NativeForms.Design.Tests;

[TestFixture]
internal sealed class SerializedValueTests {
  /// <summary>A node as TreeNode.Serialize writes it (dotnet/winforms), with the members it always adds.</summary>
  internal static Obj Node(string text, string name = "", bool isChecked = false, int image = -1, string? imageKey = null,
      int selected = -1, string? tip = "", Obj? bag = null, params Obj[] children) {
    List<(string, object?)> members = [];
    if (bag is not null)
      members.Add(("PropBag", bag));
    members.AddRange([("Text", text), ("ToolTipText", tip), ("Name", name), ("IsChecked", isChecked), ("ImageIndex", image),
      ("ImageKey", imageKey ?? ""), ("SelectedImageIndex", selected), ("SelectedImageKey", ""), ("ChildCount", children.Length)]);
    for (var i = 0; i < children.Length; ++i)
      members.Add(("children" + i, children[i]));
    return new("System.Windows.Forms.TreeNode", Forms, false, [.. members]);
  }

  /// <summary>An item as ListViewItem.Serialize writes it, with the colours and font it inherits from its list.</summary>
  internal static Obj Item(string text, int image = -1, bool isChecked = false, Obj? font = null, Obj? back = null, Obj? group = null, params string[] subItems) {
    List<(string, object?)> members = [("Text", text), ("ImageIndex", image)];
    if (subItems.Length > 0) {
      members.Add(("SubItemCount", subItems.Length + 1));
      for (var i = 0; i < subItems.Length; ++i)
        members.Add(("SubItem" + (i + 1), new Obj("System.Windows.Forms.ListViewItem+ListViewSubItem", Forms, false,
          ("text", subItems[i]), ("name", null), ("style", null), ("userData", null))));
    }
    members.AddRange([("BackColor", back ?? Color(known: (short)System.Drawing.KnownColor.Window, state: 1)), ("Checked", isChecked),
      ("Font", font ?? NrbfWriter.Font("Microsoft Sans Serif", 8.25f)), ("ForeColor", Color(known: (short)System.Drawing.KnownColor.WindowText, state: 1)), ("UseItemStyleForSubItems", true)]);
    if (group is not null)
      members.Add(("Group", group));
    return new("System.Windows.Forms.ListViewItem", Forms, false, [.. members]);
  }

  [Test]
  public void Given_TheMarkerColoursOfAFastColoredTextBox_When_Decoded_Then_TheyAreCode() {
    var colors = new Obj("FastColoredTextBoxNS.ServiceColors", "FastColoredTextBox, Version=2.16.24.0, Culture=neutral, PublicKeyToken=fb8aa12b994ef61b", false,
      ("<CollapseMarkerForeColor>k__BackingField", NrbfWriter.Color("Silver", known: 150, state: 1)), ("<ExpandMarkerForeColor>k__BackingField", Argb(255, 1, 2, 3)));

    Assert.That(SerializedValues.Decode(Write(colors)).Code, Is.EqualTo("new global::FastColoredTextBoxNS.ServiceColors() { "
      + "CollapseMarkerForeColor = global::System.Drawing.Color.Silver, ExpandMarkerForeColor = global::System.Drawing.Color.FromArgb(255, 1, 2, 3) }"));
  }

  [Test]
  public void The_writer_lays_out_records_exactly_like_BinaryFormatter() {
    // The image list stream of the MIT dotnet/winforms TreeViewTest.resx, rebuilt from its own Data bytes.
    var original = Convert.FromBase64String(LegacyImageTests.Stream);
    var start = original.AsSpan().IndexOf("MSFt"u8);
    var data = original[start..^1];
    var rebuilt = Write(new Obj("System.Windows.Forms.ImageListStreamer", "System.Windows.Forms, Culture=neutral, PublicKeyToken=b77a5c561934e089", false, ("Data", data)));
    Assert.That(rebuilt, Is.EqualTo(original));
  }

  [Test]
  public void Tree_nodes_become_toolkit_nodes_with_their_children_and_report_what_has_no_counterpart() {
    var bag = new Obj("System.Windows.Forms.OwnerDrawPropertyBag", Forms, false,
      ("BackColor", Color()), ("ForeColor", Color(known: (short)System.Drawing.KnownColor.Red, state: 1)), ("Font", NrbfWriter.Font("Tahoma", 12, style: 1, unit: 2)));
    var leaf = Node("Leaf \"1\"", name: "Leaf", isChecked: true, image: 2, selected: 3, tip: "Tip", bag: bag);
    var root = Node("Root", name: "Root", imageKey: "folder", children: [leaf, Node("Second", name: "Node2")]);
    var result = SerializedValues.Decode(Write(root));
    Assert.Multiple(() => {
      Assert.That(result.TypeName, Is.EqualTo("System.Windows.Forms.TreeNode"));
      Assert.That(result.Code, Is.EqualTo("new global::Hawkynt.NativeForms.TreeNode(\"Root\") { Name = \"Root\", ImageKey = \"folder\", Nodes = { "
        + "new global::Hawkynt.NativeForms.TreeNode(\"Leaf \\\"1\\\"\") { Name = \"Leaf\", ToolTipText = \"Tip\", Checked = true, ImageIndex = 2, SelectedImageIndex = 3, ForeColor = global::System.Drawing.Color.Red, NodeFont = new global::Hawkynt.NativeForms.Drawing.Font(\"Tahoma\", 9F, global::Hawkynt.NativeForms.Drawing.FontStyle.Bold) }, "
        + "new global::Hawkynt.NativeForms.TreeNode(\"Second\") { Name = \"Node2\" } } }"));
      Assert.That(result.Notes, Is.Empty, "the node's Name is its key and its font its NodeFont in NativeForms too");
    });
  }

  [Test]
  public void List_items_carry_their_columns_image_and_check_and_report_their_own_style_and_group() {
    var plain = SerializedValues.Decode(Write(Item("Alpha", image: 1, isChecked: true, subItems: ["2 KB", "Text"])));
    Assert.That(plain.Code, Is.EqualTo("new global::Hawkynt.NativeForms.ListViewItem(\"Alpha\", \"2 KB\", \"Text\") { ImageIndex = 1, Checked = true }"));
    Assert.That(plain.Notes, Is.Empty, "colours and font inherited from the list are not news");

    var group = new Obj("System.Windows.Forms.ListViewGroup", Forms, false, ("Header", "Documents"), ("HeaderAlignment", Enum("System.Windows.Forms.HorizontalAlignment", Forms, 0)));
    var styled = SerializedValues.Decode(Write(Item("Beta", font: NrbfWriter.Font("Microsoft Sans Serif", 8.25f, style: 2), back: Argb(255, 1, 2, 3), group: group)));
    Assert.That(styled.Code, Is.EqualTo("new global::Hawkynt.NativeForms.ListViewItem(\"Beta\")"));
    Assert.That(styled.Notes.Select(n => n.Detail), Is.EqualTo(new[] {
      "List item 'Beta': its colours follow the list; NativeForms list items have no ForeColor or BackColor.",
      "List item 'Beta': its font (Microsoft Sans Serif, 8.25pt, style=Italic) follows the list's font.",
      "List item 'Beta': assign it to the group 'Documents' in code; the group is created by the list.",
    }));
  }

  [Test]
  public void String_arrays_and_value_types_written_by_older_designers_become_their_code() {
    Assert.Multiple(() => {
      Assert.That(SerializedValues.Decode(Write(new string?[] { "one", "two \"2\"", null })).Code, Is.EqualTo("new string[] { \"one\", \"two \\\"2\\\"\", null }"));
      Assert.That(SerializedValues.Decode(Write("plain")).Code, Is.EqualTo("\"plain\""));
      Assert.That(SerializedValues.Decode(Write(new Obj("System.Drawing.Point", DrawingLibrary, true, ("x", 5), ("y", -6)))).Code, Is.EqualTo("new Point(5, -6)"));
      Assert.That(SerializedValues.Decode(Write(new Obj("System.Drawing.Size", DrawingLibrary, true, ("width", 75), ("height", 23)))).Code, Is.EqualTo("new Size(75, 23)"));
      Assert.That(SerializedValues.Decode(Write(Argb(128, 1, 2, 3))).Code, Is.EqualTo("Color.FromArgb(128, 1, 2, 3)"));
      Assert.That(SerializedValues.Decode(Write(Color(known: (short)System.Drawing.KnownColor.Control, state: 1))).Code, Is.EqualTo("SystemColors.Control"));
      Assert.That(SerializedValues.Decode(Write(NrbfWriter.Font("Segoe UI", 16, style: 3, unit: 2))).Code, Is.EqualTo("new Font(\"Segoe UI\", 12F, FontStyle.Bold | FontStyle.Italic)"));
      Assert.That(SerializedValues.Decode(Write(new Obj("System.Windows.Forms.Padding", Forms, true,
        ("_all", false), ("_top", 2), ("_left", 1), ("_right", 3), ("_bottom", 4)))).Code, Is.EqualTo("new Padding(1, 2, 3, 4)"));
    });
  }

  [Test]
  public void Unknown_types_and_damaged_records_are_refused_with_the_type_and_size() {
    var custom = Write(new Obj("Contoso.Widget", "Contoso, Version=1.0.0.0", false, ("Count", 3)));
    var unknown = Assert.Throws<FormatException>(() => SerializedValues.Decode(custom))!;
    Assert.That(unknown.Message, Is.EqualTo($"Unsupported serialized resource type 'Contoso.Widget' ({custom.Length} bytes)."));
    Assert.That(SerializedValues.TypeOf(custom), Is.EqualTo("Contoso.Widget"));

    var node = Write(Node("Root", children: [Node("Child")]));
    Assert.Throws<FormatException>(() => SerializedValues.Decode(node[..^12]));
    Assert.That(SerializedValues.TypeOf(node[..^12]), Is.Null);
    Assert.Throws<FormatException>(() => SerializedValues.Decode([1, 2, 3]));
    var deep = Node("0");
    for (var i = 1; i < 80; ++i)
      deep = Node(i.ToString(System.Globalization.CultureInfo.InvariantCulture), children: [deep]);
    Assert.That(Assert.Throws<FormatException>(() => SerializedValues.Decode(Write(deep)))!.Message, Does.Contain("nested too deeply"));
  }
}
