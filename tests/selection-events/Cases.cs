#if WINDOWS_FORMS
using System.Windows.Forms;
using ListViewView = System.Windows.Forms.View;
#else
using Hawkynt.NativeForms;
#endif

/// <summary>A change made in code to a control, and the events that follow.</summary>
/// <remarks>The same source runs on Windows Forms (this folder's project) and on the toolkit (<c>SelectionEventTests</c>).</remarks>
internal sealed record SelectionEventCase(string Name, Func<List<string>, (Control Control, Action Listen, Action Act, Func<string> State)> Create) {
  /// <summary>Runs the case, in a form given its window by <paramref name="show"/> before the change or after it.</summary>
  /// <returns>The events in order, each with the state its handler sees, and the state at the end; without a window during the change also what showing it brings.</returns>
  public string Run(bool shown, Action<Form> show) {
    var log = new List<string>();
    var (control, listen, act, state) = this.Create(log);
    using var form = new Form();
    form.Controls.Add(control);
    if (shown)
      show(form);
    listen();
    var failed = "";
    try {
      act();
    } catch (Exception e) {
      failed = " threw " + e.GetType().Name;
    }

    var result = $"{(log.Count == 0 ? "nothing" : string.Join(" ", log))}{failed} -> {state()}";
    if (shown)
      return result;

    log.Clear();
    show(form);
    return $"{result} | {(log.Count == 0 ? "nothing" : string.Join(" ", log))} -> {state()}";
  }
}

/// <summary>An item with a name to show and a value.</summary>
#if !WINDOWS_FORMS
[Bindable]
#endif
internal sealed partial class Entry(string name, int id) {
  public string Name { get; } = name;
  public int Id { get; } = id;
  public override string ToString() => this.Name;
}

/// <summary>The cases, by control.</summary>
internal static class SelectionEventCases {
  public static IEnumerable<SelectionEventCase> All => [.. Combos(), .. Lists(), .. CheckedLists(), .. ListViews(), .. Trees(), .. Tabs(), .. Numbers(), .. Tracks(), .. Dates(), .. Checks(), .. Radios()];

  private static List<object> Three => ["a", "b", "c"];

  private static SelectionEventCase Combo(string name, Action<ComboBox> act, int selected = 1, ComboBoxStyle style = ComboBoxStyle.DropDownList, Action<ComboBox>? prepare = null)
    => new($"ComboBox {(style == ComboBoxStyle.DropDownList ? "" : style + " ")}{name}", log => {
      var c = new ComboBox { DropDownStyle = style };
      if (prepare is null)
        foreach (var item in Three)
          c.Items.Add(item);
      prepare?.Invoke(c);
      if (selected >= 0)
        c.SelectedIndex = selected;
      string State() => $"{c.SelectedIndex}:{c.Text}";
      return (c, () => {
        c.SelectedIndexChanged += (_, _) => log.Add($"SelectedIndexChanged({State()})");
        c.SelectedValueChanged += (_, _) => log.Add($"SelectedValueChanged({State()})");
        c.TextChanged += (_, _) => log.Add($"TextChanged({State()})");
        c.SelectionChangeCommitted += (_, _) => log.Add("SelectionChangeCommitted");
        c.DataSourceChanged += (_, _) => log.Add("DataSourceChanged");
      }, () => act(c), State);
    });

  private static IEnumerable<SelectionEventCase> Combos() {
    foreach (var style in new[] { ComboBoxStyle.DropDownList, ComboBoxStyle.DropDown }) {
      yield return Combo("Items.Clear", static c => c.Items.Clear(), style: style);
      yield return Combo("Items.Clear without a selection", static c => c.Items.Clear(), -1, style);
      yield return Combo("Items.RemoveAt the selected", static c => c.Items.RemoveAt(1), style: style);
      yield return Combo("Items.Remove the selected", static c => c.Items.Remove("b"), style: style);
      yield return Combo("Items.RemoveAt before", static c => c.Items.RemoveAt(0), style: style);
      yield return Combo("Items.RemoveAt after", static c => c.Items.RemoveAt(2), style: style);
      yield return Combo("Items.RemoveAt the last selected", static c => c.Items.RemoveAt(2), 2, style);
      yield return Combo("Items.Insert before", static c => c.Items.Insert(0, "x"), style: style);
      yield return Combo("Items.Insert at the selected", static c => c.Items.Insert(1, "x"), style: style);
      yield return Combo("Items.Insert after", static c => c.Items.Insert(2, "x"), style: style);
      yield return Combo("Items.Add", static c => c.Items.Add("x"), style: style);
      yield return Combo("Items[selected] = other", static c => c.Items[1] = "x", style: style);
      yield return Combo("Items[selected] = same", static c => c.Items[1] = "b", style: style);
      yield return Combo("Items[other] = other", static c => c.Items[0] = "x", style: style);
      yield return Combo("Clear, Add, SelectedIndex = 0", static c => { c.Items.Clear(); c.Items.Add("x"); c.SelectedIndex = 0; }, style: style);
      yield return Combo("SelectedIndex = same", static c => c.SelectedIndex = 1, style: style);
      yield return Combo("SelectedIndex = other", static c => c.SelectedIndex = 2, style: style);
      yield return Combo("SelectedIndex = -1", static c => c.SelectedIndex = -1, style: style);
      yield return Combo("SelectedIndex = -1 without a selection", static c => c.SelectedIndex = -1, -1, style);
      yield return Combo("SelectedIndex = 0 without a selection", static c => c.SelectedIndex = 0, -1, style);
      yield return Combo("SelectedIndex out of range", static c => c.SelectedIndex = 7, style: style);
      yield return Combo("SelectedItem = same", static c => c.SelectedItem = "b", style: style);
      yield return Combo("SelectedItem = other", static c => c.SelectedItem = "c", style: style);
      yield return Combo("SelectedItem = unknown", static c => c.SelectedItem = "x", style: style);
      yield return Combo("SelectedItem = null", static c => c.SelectedItem = null, style: style);
      yield return Combo("Text = other item", static c => c.Text = "c", style: style);
      yield return Combo("Text = same", static c => c.Text = "b", style: style);
      yield return Combo("Text = unknown", static c => c.Text = "x", style: style);
      yield return Combo("Text = empty", static c => c.Text = "", style: style);
      yield return Combo("DropDownStyle = other", c => c.DropDownStyle = style == ComboBoxStyle.DropDown ? ComboBoxStyle.DropDownList : ComboBoxStyle.DropDown, style: style);
      yield return Combo("Sorted = true", static c => c.Sorted = true, style: style);
      yield return Combo("DataSource = list", static c => c.DataSource = Entries(), -1, style, static _ => { });
      yield return Combo("DataSource = list over selected items", static c => c.DataSource = Entries(), style: style);
      yield return Combo("DataSource = empty list", static c => c.DataSource = new List<Entry>(), -1, style, static _ => { });
      yield return Combo("DataSource = other list", static c => c.DataSource = Entries(), 1, style, Bound);
      yield return Combo("DataSource = other list at the same position", static c => c.DataSource = Entries(), 0, style, Bound);
      yield return Combo("DataSource = empty list after a list", static c => c.DataSource = new List<Entry>(), 1, style, Bound);
      yield return Combo("DataSource = null", static c => c.DataSource = null, 1, style, Bound);
      yield return Combo("SelectedValue = other", static c => c.SelectedValue = 30, 1, style, Bound);
      yield return Combo("SelectedValue = same", static c => c.SelectedValue = 20, 1, style, Bound);
      yield return Combo("SelectedValue = unknown", static c => c.SelectedValue = 99, 1, style, Bound);
    }

    static void Bound(ComboBox c) {
      c.BindingContext = new();
      (c.DisplayMember, c.ValueMember) = ("Name", "Id");
      c.DataSource = Entries();
    }
  }

  private static List<Entry> Entries() => [new("a", 10), new("b", 20), new("c", 30)];

  private static SelectionEventCase List(string name, Action<ListBox> act, int selected = 1, SelectionMode mode = SelectionMode.One, bool bound = false, bool empty = false)
    => new($"ListBox {(mode == SelectionMode.One ? "" : mode + " ")}{name}", log => {
      var c = new ListBox { SelectionMode = mode };
      if (bound) {
        c.BindingContext = new();
        (c.DisplayMember, c.ValueMember) = ("Name", "Id");
        c.DataSource = Entries();
      } else if (!empty)
        foreach (var item in Three)
          c.Items.Add(item);
      if (selected >= 0)
        c.SelectedIndex = selected;
      string State() => $"{string.Join(",", c.SelectedIndices.Cast<int>())}:{c.Text}";
      return (c, () => {
        c.SelectedIndexChanged += (_, _) => log.Add($"SelectedIndexChanged({State()})");
        c.SelectedValueChanged += (_, _) => log.Add($"SelectedValueChanged({State()})");
        c.DataSourceChanged += (_, _) => log.Add("DataSourceChanged");
      }, () => act(c), State);
    });

  private static IEnumerable<SelectionEventCase> Lists() {
    foreach (var mode in new[] { SelectionMode.One, SelectionMode.MultiExtended }) {
      yield return List("Items.Clear", static c => c.Items.Clear(), mode: mode);
      yield return List("Items.Clear without a selection", static c => c.Items.Clear(), -1, mode);
      yield return List("Items.RemoveAt the selected", static c => c.Items.RemoveAt(1), mode: mode);
      yield return List("Items.Remove the selected", static c => c.Items.Remove("b"), mode: mode);
      yield return List("Items.RemoveAt before", static c => c.Items.RemoveAt(0), mode: mode);
      yield return List("Items.RemoveAt after", static c => c.Items.RemoveAt(2), mode: mode);
      yield return List("Items.RemoveAt the last selected", static c => c.Items.RemoveAt(2), 2, mode);
      yield return List("Items.Insert before", static c => c.Items.Insert(0, "x"), mode: mode);
      yield return List("Items.Insert at the selected", static c => c.Items.Insert(1, "x"), mode: mode);
      yield return List("Items.Insert after", static c => c.Items.Insert(2, "x"), mode: mode);
      yield return List("Items.Add", static c => c.Items.Add("x"), mode: mode);
      yield return List("Items[selected] = other", static c => c.Items[1] = "x", mode: mode);
      yield return List("Items[selected] = same", static c => c.Items[1] = "b", mode: mode);
      yield return List("Items[other] = other", static c => c.Items[0] = "x", mode: mode);
      yield return List("Clear, Add, SelectedIndex = 0", static c => { c.Items.Clear(); c.Items.Add("x"); c.SelectedIndex = 0; }, mode: mode);
      yield return List("SelectedIndex = same", static c => c.SelectedIndex = 1, mode: mode);
      yield return List("SelectedIndex = other", static c => c.SelectedIndex = 2, mode: mode);
      yield return List("SelectedIndex = -1", static c => c.SelectedIndex = -1, mode: mode);
      yield return List("SelectedIndex = -1 without a selection", static c => c.SelectedIndex = -1, -1, mode);
      yield return List("SelectedIndex = 0 without a selection", static c => c.SelectedIndex = 0, -1, mode);
      yield return List("SelectedIndex out of range", static c => c.SelectedIndex = 7, mode: mode);
      yield return List("SelectedItem = same", static c => c.SelectedItem = "b", mode: mode);
      yield return List("SelectedItem = other", static c => c.SelectedItem = "c", mode: mode);
      yield return List("SelectedItem = unknown", static c => c.SelectedItem = "x", mode: mode);
      yield return List("SelectedItem = null", static c => c.SelectedItem = null, mode: mode);
      yield return List("SetSelected on", static c => c.SetSelected(2, true), mode: mode);
      yield return List("SetSelected on again", static c => c.SetSelected(1, true), mode: mode);
      yield return List("SetSelected off", static c => c.SetSelected(1, false), mode: mode);
      yield return List("SetSelected off again", static c => c.SetSelected(0, false), mode: mode);
      yield return List("ClearSelected", static c => c.ClearSelected(), mode: mode);
      yield return List("ClearSelected without a selection", static c => c.ClearSelected(), -1, mode);
      yield return List("Text = other item", static c => c.Text = "c", mode: mode);
      yield return List("Sorted = true", static c => c.Sorted = true, mode: mode);
      yield return List("SelectionMode = None", static c => c.SelectionMode = SelectionMode.None, mode: mode);
      yield return List("SelectionMode = MultiSimple", static c => c.SelectionMode = SelectionMode.MultiSimple, mode: mode);
      yield return List("DataSource = list", static c => c.DataSource = Entries(), -1, mode, empty: true);
      yield return List("DataSource = list over selected items", static c => c.DataSource = Entries(), mode: mode);
      yield return List("DataSource = empty list", static c => c.DataSource = new List<Entry>(), -1, mode, empty: true);
      yield return List("DataSource = other list", static c => c.DataSource = Entries(), 1, mode, true);
      yield return List("DataSource = other list at the same position", static c => c.DataSource = Entries(), 0, mode, true);
      yield return List("DataSource = empty list after a list", static c => c.DataSource = new List<Entry>(), 1, mode, true);
      yield return List("DataSource = null", static c => c.DataSource = null, 1, mode, true);
      yield return List("SelectedValue = other", static c => c.SelectedValue = 30, 1, mode, true);
      yield return List("SelectedValue = same", static c => c.SelectedValue = 20, 1, mode, true);
      yield return List("SelectedValue = unknown", static c => c.SelectedValue = 99, 1, mode, true);
    }
  }

  private static SelectionEventCase Checked(string name, Action<CheckedListBox> act, bool ticked = false)
    => new($"CheckedListBox {name}", log => {
      var c = new CheckedListBox();
      foreach (var item in Three)
        c.Items.Add(item);
      if (ticked)
        c.SetItemChecked(1, true);
      c.SelectedIndex = 1;
      string State() => $"{c.SelectedIndex}:{string.Join(",", c.CheckedIndices.Cast<int>())}";
      return (c, () => {
        c.SelectedIndexChanged += (_, _) => log.Add($"SelectedIndexChanged({State()})");
        c.SelectedValueChanged += (_, _) => log.Add($"SelectedValueChanged({State()})");
        c.ItemCheck += (_, e) => log.Add($"ItemCheck({e.Index}:{e.CurrentValue}>{e.NewValue} {State()})");
      }, () => act(c), State);
    });

  private static IEnumerable<SelectionEventCase> CheckedLists() => [
    Checked("Items.Clear", static c => c.Items.Clear(), true),
    Checked("Items.RemoveAt the selected", static c => c.Items.RemoveAt(1), true),
    Checked("Items.RemoveAt before", static c => c.Items.RemoveAt(0), true),
    Checked("Items.Insert before", static c => c.Items.Insert(0, "x"), true),
    Checked("SelectedIndex = same", static c => c.SelectedIndex = 1),
    Checked("SelectedIndex = other", static c => c.SelectedIndex = 2),
    Checked("SelectedIndex = -1", static c => c.SelectedIndex = -1),
    Checked("SetItemChecked on", static c => c.SetItemChecked(0, true)),
    Checked("SetItemChecked on again", static c => c.SetItemChecked(1, true), true),
    Checked("SetItemChecked off", static c => c.SetItemChecked(1, false), true),
    Checked("SetItemChecked off again", static c => c.SetItemChecked(0, false)),
    Checked("SetItemCheckState Indeterminate", static c => c.SetItemCheckState(1, CheckState.Indeterminate), true),
    Checked("ClearSelected", static c => c.ClearSelected(), true),
  ];

  private static SelectionEventCase View(string name, Action<ListView> act, int selected = 1, bool multi = true, bool ticked = false)
    => new($"ListView {(multi ? "" : "single ")}{name}", log => {
      var c = new ListView { View = ListViewView.List, MultiSelect = multi, CheckBoxes = true };
      foreach (var item in Three)
        c.Items.Add(new ListViewItem((string)item));
      if (ticked)
        c.Items[1].Checked = true;
      if (selected >= 0)
        c.Items[selected].Selected = true;
      string State() => string.Join(",", c.Items.Cast<ListViewItem>().Where(static i => i.Selected).Select(static i => i.Text));
      return (c, () => {
        c.SelectedIndexChanged += (_, _) => log.Add($"SelectedIndexChanged({State()})");
        c.ItemSelectionChanged += (_, e) => log.Add($"ItemSelectionChanged({e.ItemIndex}:{e.IsSelected})");
        c.ItemCheck += (_, e) => log.Add($"ItemCheck({e.Index}:{e.CurrentValue}>{e.NewValue})");
        c.ItemChecked += (_, e) => log.Add($"ItemChecked({e.Item!.Text}:{e.Item.Checked})");
      }, () => act(c), State);
    });

  private static IEnumerable<SelectionEventCase> ListViews() {
    foreach (var multi in new[] { true, false }) {
      yield return View("Items.Clear", static c => c.Items.Clear(), multi: multi);
      yield return View("Items.Clear without a selection", static c => c.Items.Clear(), -1, multi);
      yield return View("Items.RemoveAt the selected", static c => c.Items.RemoveAt(1), multi: multi);
      yield return View("Items.RemoveAt before", static c => c.Items.RemoveAt(0), multi: multi);
      yield return View("Items.RemoveAt after", static c => c.Items.RemoveAt(2), multi: multi);
      yield return View("Items.Insert before", static c => c.Items.Insert(0, new ListViewItem("x")), multi: multi);
      yield return View("Items.Add", static c => c.Items.Add(new ListViewItem("x")), multi: multi);
      yield return View("Items.Add selected", static c => c.Items.Add(new ListViewItem("x") { Selected = true }), multi: multi);
      yield return View("Items[selected] = other", static c => c.Items[1] = new ListViewItem("x"), multi: multi);
      yield return View("Selected = same", static c => c.Items[1].Selected = true, multi: multi);
      yield return View("Selected = true on another", static c => c.Items[2].Selected = true, multi: multi);
      yield return View("Selected = false", static c => c.Items[1].Selected = false, multi: multi);
      yield return View("Selected = false again", static c => c.Items[0].Selected = false, multi: multi);
      yield return View("SelectedIndices.Add", static c => c.SelectedIndices.Add(2), multi: multi);
      yield return View("SelectedIndices.Clear", static c => c.SelectedIndices.Clear(), multi: multi);
      yield return View("SelectedItems.Clear", static c => c.SelectedItems.Clear(), multi: multi);
    }

    yield return View("Checked = true", static c => c.Items[0].Checked = true);
    yield return View("Checked = same", static c => c.Items[1].Checked = true, ticked: true);
    yield return View("Checked = false", static c => c.Items[1].Checked = false, ticked: true);
    yield return View("Items.Add checked", static c => c.Items.Add(new ListViewItem("x") { Checked = true }));
    yield return View("Items.Clear checked", static c => c.Items.Clear(), ticked: true);
  }

  private static SelectionEventCase Tree(string name, Action<TreeView> act, int selected = 1)
    => new($"TreeView {name}", log => {
      var c = new TreeView { HideSelection = false };
      foreach (var item in Three)
        c.Nodes.Add((string)item).Nodes.Add(item + "1");
      if (selected >= 0)
        c.SelectedNode = c.Nodes[selected];
      string State() => c.SelectedNode?.Text ?? "none";
      return (c, () => {
        c.BeforeSelect += (_, e) => log.Add($"BeforeSelect({e.Node?.Text}:{e.Action} {State()})");
        c.AfterSelect += (_, e) => log.Add($"AfterSelect({e.Node?.Text}:{e.Action} {State()})");
        c.BeforeCheck += (_, e) => log.Add($"BeforeCheck({e.Node?.Text}:{e.Node?.Checked}:{e.Action})");
        c.AfterCheck += (_, e) => log.Add($"AfterCheck({e.Node?.Text}:{e.Node?.Checked}:{e.Action})");
        c.BeforeExpand += (_, e) => log.Add($"BeforeExpand({e.Node?.Text}:{e.Action})");
        c.AfterExpand += (_, e) => log.Add($"AfterExpand({e.Node?.Text}:{e.Action})");
        c.BeforeCollapse += (_, e) => log.Add($"BeforeCollapse({e.Node?.Text}:{e.Action})");
        c.AfterCollapse += (_, e) => log.Add($"AfterCollapse({e.Node?.Text}:{e.Action})");
      }, () => act(c), State);
    });

  /// <summary>Gives the first node <paramref name="more"/> further children, selects the one at <paramref name="index"/> and removes it.</summary>
  private static void RemoveChild(TreeView tree, int index, int more) {
    var children = tree.Nodes[0].Nodes;
    for (var i = 0; i < more; ++i)
      children.Add("more" + i);
    if (more > 0 && index < 2)
      children.Add("last");
    tree.Nodes[0].Expand();
    tree.SelectedNode = children[index];
    children.RemoveAt(index);
  }

  private static IEnumerable<SelectionEventCase> Trees() => [
    Tree("Nodes.Clear", static c => c.Nodes.Clear()),
    Tree("Nodes.RemoveAt the selected", static c => c.Nodes.RemoveAt(1)),
    Tree("Nodes.RemoveAt the last selected", static c => c.Nodes.RemoveAt(2), 2),
    Tree("Nodes.RemoveAt before", static c => c.Nodes.RemoveAt(0)),
    Tree("Nodes.RemoveAt the selected child", static c => RemoveChild(c, 1, 1)),
    Tree("Nodes.RemoveAt the last selected child", static c => RemoveChild(c, 2, 2)),
    Tree("Nodes.RemoveAt the only selected child", static c => RemoveChild(c, 0, 0)),
    Tree("Nodes.RemoveAt over the selected child", static c => { c.Nodes[1].Expand(); c.SelectedNode = c.Nodes[1].Nodes[0]; c.Nodes.RemoveAt(1); }),
    Tree("Nodes.Insert before", static c => c.Nodes.Insert(0, "x")),
    Tree("SelectedNode = same", static c => c.SelectedNode = c.Nodes[1]),
    Tree("SelectedNode = other", static c => c.SelectedNode = c.Nodes[2]),
    Tree("SelectedNode = null", static c => c.SelectedNode = null),
    Tree("SelectedNode = null without a selection", static c => c.SelectedNode = null, -1),
    Tree("SelectedNode without a selection", static c => c.SelectedNode = c.Nodes[0], -1),
    Tree("Checked = true", static c => c.Nodes[0].Checked = true),
    Tree("Checked = same", static c => c.Nodes[0].Checked = false),
    Tree("CheckBoxes, Checked = true", static c => { c.CheckBoxes = true; c.Nodes[0].Checked = true; }),
    Tree("Expand", static c => c.Nodes[0].Expand()),
    Tree("Expand again", static c => { c.Nodes[0].Expand(); c.Nodes[0].Expand(); }),
    Tree("Collapse without expanding", static c => c.Nodes[0].Collapse()),
    Tree("Expand, Collapse", static c => { c.Nodes[0].Expand(); c.Nodes[0].Collapse(); }),
    Tree("Collapse over the selected child", static c => { c.Nodes[0].Expand(); c.SelectedNode = c.Nodes[0].Nodes[0]; c.Nodes[0].Collapse(); }),
    Tree("ExpandAll", static c => c.ExpandAll()),
  ];

  private static SelectionEventCase Tab(string name, Action<TabControl> act, int selected = 1, int pages = 3)
    => new($"TabControl {name}", log => {
      var c = new TabControl();
      foreach (var item in Three.Take(pages))
        c.TabPages.Add(new TabPage((string)item));
      if (selected >= 0 && pages > 0)
        c.SelectedIndex = selected;
      string State() => $"{c.SelectedIndex}:{c.SelectedTab?.Text}";
      return (c, () => {
        c.SelectedIndexChanged += (_, _) => log.Add($"SelectedIndexChanged({State()})");
        c.Selecting += (_, e) => log.Add($"Selecting({e.TabPageIndex}:{e.Action} {State()})");
        c.Selected += (_, e) => log.Add($"Selected({e.TabPageIndex}:{e.Action} {State()})");
        c.Deselecting += (_, e) => log.Add($"Deselecting({e.TabPageIndex}:{e.Action} {State()})");
        c.Deselected += (_, e) => log.Add($"Deselected({e.TabPageIndex}:{e.Action} {State()})");
      }, () => act(c), State);
    });

  private static IEnumerable<SelectionEventCase> Tabs() => [
    Tab("TabPages.Clear", static c => c.TabPages.Clear()),
    Tab("TabPages.RemoveAt the selected", static c => c.TabPages.RemoveAt(1)),
    Tab("TabPages.RemoveAt the first selected", static c => c.TabPages.RemoveAt(0), 0),
    Tab("TabPages.RemoveAt the last selected", static c => c.TabPages.RemoveAt(2), 2),
    Tab("TabPages.RemoveAt before", static c => c.TabPages.RemoveAt(0)),
    Tab("TabPages.RemoveAt after", static c => c.TabPages.RemoveAt(2)),
    Tab("TabPages.RemoveAt the only", static c => c.TabPages.RemoveAt(0), 0, 1),
    Tab("TabPages.Insert before", static c => c.TabPages.Insert(0, new TabPage("x"))),
    Tab("TabPages.Insert at the selected", static c => c.TabPages.Insert(1, new TabPage("x"))),
    Tab("TabPages.Add", static c => c.TabPages.Add(new TabPage("x"))),
    Tab("TabPages.Add the first", static c => c.TabPages.Add(new TabPage("x")), pages: 0),
    Tab("SelectedIndex = same", static c => c.SelectedIndex = 1),
    Tab("SelectedIndex = other", static c => c.SelectedIndex = 2),
    Tab("SelectedIndex = -1", static c => c.SelectedIndex = -1),
    Tab("SelectedTab = same", static c => c.SelectedTab = c.TabPages[1]),
    Tab("SelectedTab = other", static c => c.SelectedTab = c.TabPages[0]),
    Tab("SelectTab(index)", static c => c.SelectTab(0)),
    Tab("DeselectTab(selected)", static c => c.DeselectTab(1)),
    Tab("DeselectTab(other)", static c => c.DeselectTab(0)),
  ];

  private static SelectionEventCase Number(string name, Action<NumericUpDown> act)
    => new($"NumericUpDown {name}", log => {
      var c = new NumericUpDown { Minimum = 0, Maximum = 100, Value = 50 };
      string State() => $"{c.Value}:{c.Text}";
      return (c, () => {
        c.ValueChanged += (_, _) => log.Add($"ValueChanged({State()})");
        c.TextChanged += (_, _) => log.Add($"TextChanged({State()})");
      }, () => act(c), State);
    });

  private static IEnumerable<SelectionEventCase> Numbers() => [
    Number("Value = same", static c => c.Value = 50),
    Number("Value = other", static c => c.Value = 7),
    Number("Value out of range", static c => c.Value = 700),
    Number("Maximum below the value", static c => c.Maximum = 10),
    Number("Minimum above the value", static c => c.Minimum = 60),
    Number("Maximum above the value", static c => c.Maximum = 1000),
    Number("Maximum below the minimum", static c => c.Maximum = -5),
    Number("UpButton", static c => c.UpButton()),
    Number("UpButton at the maximum", static c => { c.Value = 100; c.UpButton(); }),
    Number("DecimalPlaces = 2", static c => c.DecimalPlaces = 2),
    Number("Hexadecimal = true", static c => c.Hexadecimal = true),
    Number("Text = number", static c => c.Text = "33"),
    Number("Text = same number", static c => c.Text = "50"),
    Number("Text = no number", static c => c.Text = "x"),
  ];

  private static SelectionEventCase Track(string name, Action<TrackBar> act)
    => new($"TrackBar {name}", log => {
      var c = new TrackBar { Minimum = 0, Maximum = 100, Value = 50 };
      string State() => $"{c.Value}";
      return (c, () => {
        c.ValueChanged += (_, _) => log.Add($"ValueChanged({State()})");
        c.Scroll += (_, _) => log.Add($"Scroll({State()})");
      }, () => act(c), State);
    });

  private static IEnumerable<SelectionEventCase> Tracks() => [
    Track("Value = same", static c => c.Value = 50),
    Track("Value = other", static c => c.Value = 7),
    Track("Value out of range", static c => c.Value = 700),
    Track("Maximum below the value", static c => c.Maximum = 10),
    Track("Minimum above the value", static c => c.Minimum = 60),
    Track("Maximum above the value", static c => c.Maximum = 1000),
    Track("Maximum below the minimum", static c => c.Maximum = -5),
    Track("BeginInit, Maximum below the value, EndInit", static c => { c.BeginInit(); c.Maximum = 10; c.EndInit(); }),
    Track("SetRange below the value", static c => c.SetRange(0, 10)),
  ];

  private static SelectionEventCase Date(string name, Action<DateTimePicker> act, bool box = false)
    => new($"DateTimePicker {name}", log => {
      var c = new DateTimePicker { Format = DateTimePickerFormat.Short, ShowCheckBox = box, Value = new(2026, 5, 10, 8, 30, 0) };
      string State() => $"{c.Value:yyyy-MM-dd HH:mm}:{c.Checked}";
      return (c, () => {
        c.ValueChanged += (_, _) => log.Add($"ValueChanged({State()})");
        c.TextChanged += (_, _) => log.Add("TextChanged");
      }, () => act(c), State);
    });

  private static IEnumerable<SelectionEventCase> Dates() => [
    Date("Value = same", static c => c.Value = new(2026, 5, 10, 8, 30, 0)),
    Date("Value = other", static c => c.Value = new(2026, 6, 1)),
    Date("Value = other time", static c => c.Value = new(2026, 5, 10, 9, 0, 0)),
    Date("Value out of range", static c => c.Value = new(1700, 1, 1)),
    Date("MaxDate below the value", static c => c.MaxDate = new(2026, 1, 1)),
    Date("MinDate above the value", static c => c.MinDate = new(2027, 1, 1)),
    Date("Text = other", static c => c.Text = "2026-07-04"),
    Date("Checked = false", static c => c.Checked = false, true),
    Date("Checked = false, true", static c => { c.Checked = false; c.Checked = true; }, true),
    Date("Checked = same", static c => c.Checked = true, true),
    Date("Unchecked, Value = same", static c => { c.Checked = false; c.Value = new(2026, 5, 10, 8, 30, 0); }, true),
    Date("Format = Time", static c => c.Format = DateTimePickerFormat.Time),
  ];

  private static SelectionEventCase Check(string name, Action<CheckBox> act, CheckState state = CheckState.Unchecked)
    => new($"CheckBox {name}", log => {
      var c = new CheckBox { ThreeState = true, CheckState = state };
      string State() => $"{c.Checked}:{c.CheckState}";
      return (c, () => {
        c.CheckedChanged += (_, _) => log.Add($"CheckedChanged({State()})");
        c.CheckStateChanged += (_, _) => log.Add($"CheckStateChanged({State()})");
        c.Click += (_, _) => log.Add("Click");
      }, () => act(c), State);
    });

  private static IEnumerable<SelectionEventCase> Checks() => [
    Check("Checked = true", static c => c.Checked = true),
    Check("Checked = same", static c => c.Checked = false),
    Check("Checked = false", static c => c.Checked = false, CheckState.Checked),
    Check("CheckState = Indeterminate", static c => c.CheckState = CheckState.Indeterminate),
    Check("CheckState = Indeterminate from Checked", static c => c.CheckState = CheckState.Indeterminate, CheckState.Checked),
    Check("CheckState = Checked from Indeterminate", static c => c.CheckState = CheckState.Checked, CheckState.Indeterminate),
    Check("Checked = true from Indeterminate", static c => c.Checked = true, CheckState.Indeterminate),
    Check("CheckState = same", static c => c.CheckState = CheckState.Checked, CheckState.Checked),
  ];

  private static SelectionEventCase Radio(string name, Action<RadioButton, RadioButton> act)
    => new($"RadioButton {name}", log => {
      var box = new Panel();
      RadioButton a = new() { Text = "a", Checked = true }, b = new() { Text = "b" };
      box.Controls.Add(a);
      box.Controls.Add(b);
      string State() => $"{(a.Checked ? "a" : "")}{(b.Checked ? "b" : "")}";
      return (box, () => {
        foreach (var c in new[] { a, b }) {
          c.CheckedChanged += (_, _) => log.Add($"{c.Text}.CheckedChanged({State()})");
          c.Click += (_, _) => log.Add($"{c.Text}.Click");
        }
      }, () => act(a, b), State);
    });

  private static IEnumerable<SelectionEventCase> Radios() => [
    Radio("Checked = same", static (a, _) => a.Checked = true),
    Radio("Checked = true on another", static (_, b) => b.Checked = true),
    Radio("Checked = false", static (a, _) => a.Checked = false),
    Radio("Checked = false again", static (_, b) => b.Checked = false),
    Radio("AutoCheck = false, Checked = true on another", static (_, b) => { b.AutoCheck = false; b.Checked = true; }),
  ];
}
