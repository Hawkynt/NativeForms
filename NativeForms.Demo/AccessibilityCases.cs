namespace Hawkynt.NativeForms.Demo;

/// <summary>
/// The controls whose accessibility trees are snapshotted one per window (<c>AccessibilityTreeTests</c>):
/// a plain and a disabled button, check boxes on both rendering paths, the text-bearing controls and the
/// composite ones (grid, tree, list view, tabs) whose children a screen reader has to reach.
/// </summary>
/// <remarks>
/// Here rather than in the test project because macOS reads its trees in this process
/// (<see cref="AccessibilityTree"/>), so both sides have to build exactly the same controls.
/// </remarks>
internal static class AccessibilityCases {
  /// <summary>Each case's name and a factory for its control.</summary>
  public static IReadOnlyList<(string Name, Func<Control> Create)> All { get; } = [
    ("Button", static () => new Button { Text = "OK" }),
    ("Button disabled", static () => new Button { Text = "Disabled", Enabled = false }),
    ("CheckBox painted checked", static () => new CheckBox { Text = "Remember me", Checked = true, UseNativeWidget = false }),
    ("CheckBox native", static () => new CheckBox { Text = "Native check", UseNativeWidget = true }),
    ("RadioButton", static () => new RadioButton { Text = "Option", Checked = true }),
    ("Label", static () => new Label { Text = "Caption" }),
    ("LinkLabel", static () => new LinkLabel { Text = "Project page" }),
    ("TextBox", static () => new TextBox { Text = "hello", AccessibleName = "Search" }),
    ("ComboBox", static () => {
      var combo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Size" };
      combo.Items.AddRange(["Small", "Medium", "Large"]);
      combo.SelectedIndex = 1;
      return combo;
    }),
    ("ListBox", static () => {
      var list = new ListBox { AccessibleName = "Colours" };
      list.Items.AddRange(["Red", "Green", "Blue"]);
      list.SelectedIndex = 0;
      return list;
    }),
    ("ProgressBar", static () => new ProgressBar { Value = 40, AccessibleName = "Progress" }),
    ("TrackBar", static () => new TrackBar { Maximum = 10, Value = 3, AccessibleName = "Volume" }),
    ("GroupBox", static () => {
      var group = new GroupBox { Text = "Group" };
      group.Controls.Add(new Button { Bounds = new(12, 24, 100, 26), Text = "Inside" });
      return group;
    }),
    ("DataGridView 3x3", static () => {
      var grid = new DataGridView { AccessibleName = "Grid" };
      grid.Columns.Add(new DataGridViewColumn("A", static o => ((string[])o!)[0]));
      grid.Columns.Add(new DataGridViewColumn("B", static o => ((string[])o!)[1]));
      grid.Columns.Add(new DataGridViewColumn("C", static o => ((string[])o!)[2]));
      grid.Items.AddRange([new[] { "a1", "b1", "c1" }, new[] { "a2", "b2", "c2" }, new[] { "a3", "b3", "c3" }]);
      return grid;
    }),
    ("TreeView", static () => {
      var tree = new TreeView { AccessibleName = "Folders" };
      var root = tree.Nodes.Add("Root");
      root.Nodes.Add("Child one");
      root.Nodes.Add("Child two");
      root.Expand();
      tree.Nodes.Add("Second");
      return tree;
    }),
    ("ListView", static () => {
      var list = new ListView { AccessibleName = "Files" };
      list.Items.Add(new ListViewItem("readme.md"));
      list.Items.Add(new ListViewItem("build.sh"));
      return list;
    }),
    ("TabControl", static () => {
      var tabs = new TabControl();
      tabs.TabPages.Add(new TabPage("General"));
      tabs.TabPages.Add(new TabPage("Advanced"));
      return tabs;
    }),
  ];

  /// <summary>A window holding only <paramref name="control"/>, titled after the case.</summary>
  public static Form FormFor(string name, Control control) {
    var form = new Form { Text = "a11y " + name, Width = 420, Height = 300 };
    control.Bounds = new(10, 10, 360, 200);
    form.Controls.Add(control);
    return form;
  }
}
