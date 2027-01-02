using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #1175: components, dialogs, items and event data an application derives from as in Windows Forms: what it overrides is
/// called where Windows Forms calls it.
/// </summary>
[TestFixture]
internal sealed class DerivedTypesTests {
  private sealed class CountingTimer(IPlatformBackend backend) : Timer(backend) {
    public int Ticks, Switched;
    public bool Silent, Released;

    public override bool Enabled {
      get => base.Enabled;
      set {
        ++this.Switched;
        base.Enabled = value;
      }
    }

    protected override void OnTick(EventArgs e) {
      ++this.Ticks;
      if (!this.Silent)
        base.OnTick(e);
    }

    protected override void Dispose(bool disposing) {
      this.Released = disposing;
      base.Dispose(disposing);
    }
  }

  [Test]
  public void Given_ADerivedTimer_When_ItRuns_Then_ItsOverridesAreCalled() {
    var backend = new HeadlessBackend();
    var timer = new CountingTimer(backend);
    var raised = 0;
    timer.Tick += (_, _) => ++raised;

    timer.Start();
    backend.Timers[0].FireTick();
    timer.Silent = true;
    backend.Timers[0].FireTick();
    timer.Stop();
    timer.Dispose();

    Assert.Multiple(() => {
      Assert.That((timer.Ticks, raised), Is.EqualTo((2, 1)), "without the base call no handler runs");
      Assert.That(timer.Switched, Is.EqualTo(2), "Start and Stop set Enabled");
      Assert.That(timer.Released, Is.True);
    });
  }

  private sealed class ApplyingFontDialog(IPlatformBackend backend) : FontDialog(backend) {
    public string? Applied;

    protected override void OnApply(EventArgs e) {
      this.Applied = this.Font.Family;
      base.OnApply(e);
    }
  }

  [Test]
  public void Given_ADerivedFontDialog_When_TheUserApplies_Then_OnApplyIsCalled() {
    var backend = new HeadlessBackend();
    backend.FontDialogApplies.Add(new(new Font("Mono", 11f), Color.Red));
    var dialog = new ApplyingFontDialog(backend) { ShowApply = true };
    var raised = 0;
    dialog.Apply += (_, _) => ++raised;

    dialog.ShowDialog();

    Assert.That((dialog.Applied, raised), Is.EqualTo(("Mono", 1)));
  }

  private sealed class OpenColorDialog(IPlatformBackend backend) : ColorDialog(backend) {
    public override bool FullOpen => true;
    public override bool AllowFullOpen => false;
  }

  [Test]
  public void Given_ADerivedColorDialog_When_Shown_Then_ItsOptionsAreTheOverridden() {
    var backend = new HeadlessBackend();
    new OpenColorDialog(backend) { AnyColor = true }.ShowDialog();
    Assert.That(backend.LastColorDialog!.Value.Flags, Is.EqualTo(ColorDialogFlags.FullOpen | ColorDialogFlags.AnyColor));
  }

  private sealed class NamingHelpProvider : HelpProvider {
    public override string? GetHelpString(Control control) => $"Help for {control.Name}";
    public override bool GetShowHelp(Control control) => true;
  }

  [Test]
  public void Given_ADerivedHelpProvider_When_F1IsPressed_Then_ItsHelpStringShows() {
    var backend = new HeadlessBackend();
    var form = new Form();
    var box = new TextBox { Name = "amount", Bounds = new(20, 30, 150, 24) };
    form.Controls.Add(box);
    Application.Run(form, backend);
    using var provider = new NamingHelpProvider();
    provider.SetHelpKeyword(box, null);

    backend.Created.OfType<HeadlessTextBoxPeer>().Single().SimulateKeyDown(Keys.F1);

    Assert.That(backend.Created.OfType<HeadlessPopupPeer>().Single().RaisePaint().DrewText("Help for amount"), Is.True);
  }

  private sealed class MirroredErrorProvider : ErrorProvider {
    public int Changes;

    protected override void OnRightToLeftChanged(EventArgs e) {
      ++this.Changes;
      base.OnRightToLeftChanged(e);
    }
  }

  [Test]
  public void Given_ADerivedErrorProvider_When_TheDirectionChanges_Then_TheOverrideRaisesTheEvent() {
    using var provider = new MirroredErrorProvider();
    var raised = 0;
    provider.RightToLeftChanged += (_, _) => ++raised;
    provider.RightToLeft = true;
    provider.RightToLeft = true;
    Assert.That((provider.Changes, raised), Is.EqualTo((1, 1)));
  }

  private sealed class NoteItem(string text, string note) : ListViewItem(text) {
    public string Note { get; } = note;
  }

  [Test]
  public void Given_ADerivedItemInAList_When_Cloned_Then_TheCopyIsOfItsClassAndOnItsOwn() {
    var list = new ListView { View = ListViewView.Details };
    var item = new NoteItem("a", "remember") { Name = "key", ImageIndex = 2, ForeColor = Color.Red };
    item.SubItems.Add("b");
    list.Items.Add(item);
    item.Selected = true;

    var copy = (NoteItem)item.Clone();
    copy.SubItems.Add("c");
    copy.Cells[0].BackColor = Color.Blue;

    Assert.Multiple(() => {
      Assert.That((copy.Text, copy.Note, copy.ImageIndex, copy.ForeColor, copy.Name), Is.EqualTo(("a", "remember", 2, Color.Red, "")));
      Assert.That((copy.ListView, copy.Selected), Is.EqualTo(((ListView?)null, false)));
      Assert.That(item.SubItems, Is.EqualTo(new[] { "b" }));
      Assert.That(item.BackColor, Is.Not.EqualTo(Color.Blue));
      Assert.That((list.Items.Count, item.Selected), Is.EqualTo((1, true)));
    });
  }

  private sealed class FolderNode(string text, int size) : TreeNode(text) {
    public static readonly ContextMenuStrip Menu = new();

    public int Size { get; } = size;

    public override ContextMenuStrip? ContextMenuStrip => Menu;
  }

  [Test]
  public void Given_ADerivedNodeInATree_When_Cloned_Then_TheCopiesAreOfTheirClassesAndOnTheirOwn() {
    var tree = new TreeView();
    var node = new FolderNode("root", 7) { ToolTipText = "tip" };
    node.Nodes.Add(new FolderNode("child", 3));
    tree.Nodes.Add(node);
    node.Expand();

    var copy = (FolderNode)node.Clone();
    copy.ToolTipText = "other";
    copy.Nodes.Add(new TreeNode("new"));

    Assert.Multiple(() => {
      Assert.That((copy.Text, copy.Size, ((FolderNode)copy.Nodes[0]).Size), Is.EqualTo(("root", 7, 3)));
      Assert.That((copy.TreeView, copy.Parent, copy.IsExpanded), Is.EqualTo(((TreeView?)null, (TreeNode?)null, false)));
      Assert.That(copy.Nodes[0].Parent, Is.SameAs(copy));
      Assert.That((node.ToolTipText, node.Nodes.Count, node.Nodes[0].Parent), Is.EqualTo(("tip", 1, (TreeNode?)node)));
      Assert.That(copy.ContextMenuStrip, Is.SameAs(FolderNode.Menu));
    });
  }

  private sealed class WatchedItem : ListViewItem {
    public event EventHandler? Changed;
    public string Note = "new";
    public bool Fresh;

    public void Change() => this.Changed?.Invoke(this, EventArgs.Empty);

    protected override ListViewItem CreateCloneInstance() => this.Fresh ? new WatchedItem() : base.CreateCloneInstance();

    public override ListViewItem Clone() {
      var copy = (WatchedItem)base.Clone();
      copy.Note = this.Note + " copy";
      return copy;
    }
  }

  private sealed class WatchedNode : TreeNode {
    public event EventHandler? Changed;
    public string Note = "new";

    public WatchedNode() : base("made") { }

    public void Change() => this.Changed?.Invoke(this, EventArgs.Empty);

    protected override TreeNode CreateCloneInstance() => new WatchedNode();

    public override TreeNode Clone() {
      var copy = (WatchedNode)base.Clone();
      copy.Note = this.Note + " copy";
      return copy;
    }
  }

  [TestCase(false, 2)]
  [TestCase(true, 1)]
  public void Given_AnAttachedItemWithAnOverriddenClone_When_Cloned_Then_NothingTiesTheCopyToTheList(bool fresh, int raisedByBoth) {
    var backend = new HeadlessBackend();
    var form = new Form();
    var list = new ListView { View = ListViewView.Details, Bounds = new(0, 0, 300, 200), CheckBoxes = true };
    list.Columns.Add(new ColumnHeader("a"));
    form.Controls.Add(list);
    var item = new WatchedItem { Text = "a", Name = "key", Note = "mine", Fresh = fresh, Tag = this, ToolTipText = "tip" };
    item.SubItems.Add("b");
    list.Items.Add(new ListViewItem("first"));
    list.Items.Add(item);
    Application.Run(form, backend);
    item.Selected = item.Checked = item.Focused = true;
    var cell = item.Cells[1];
    cell.ForeColor = Color.Green;
    var raised = 0;
    item.Changed += (_, _) => ++raised;
    var selections = 0;
    var checks = 0;
    list.SelectedIndexChanged += (_, _) => ++selections;
    list.ItemChecked += (_, _) => ++checks;

    var copy = (WatchedItem)item.Clone();
    item.Change();
    copy.Change();
    copy.Selected = true;
    copy.Checked = false;
    copy.Remove();
    copy.Cells[1].Text = "changed";
    copy.Cells[1].ForeColor = Color.Blue;

    Assert.Multiple(() => {
      Assert.That((copy.ListView, copy.Index, copy.Focused, copy.Bounds), Is.EqualTo(((ListView?)null, -1, false, Rectangle.Empty)));
      Assert.That(((WatchedItem)item.Clone()).Selected, Is.False);
      Assert.That((copy.Text, copy.Note, copy.Name, copy.Tag, copy.ToolTipText), Is.EqualTo(("a", "mine copy", "", (object)this, "tip")));
      Assert.That(copy.SubItems, Is.Not.SameAs(item.SubItems));
      Assert.That(copy.Cells[1], Is.Not.SameAs(cell));
      Assert.That((item.SubItems[0], cell.ForeColor, item.Cells[1]), Is.EqualTo(("b", Color.Green, cell)));
      Assert.That((selections, checks), Is.EqualTo((0, 0)), "the list hears nothing of the copy");
      Assert.That((list.Items.Count, item.Selected, item.Checked, item.Note), Is.EqualTo((2, true, true, "mine")));
      Assert.That(raised, Is.EqualTo(raisedByBoth), "a copy made by the constructor has no subscribers, as in Windows Forms");
    });

    list.Items.Add(copy);
    Assert.That((copy.ListView, copy.Index, item.Index), Is.EqualTo(((ListView?)list, 2, 1)), "the copy can join the same list");
  }

  [Test]
  public void Given_AnAttachedNodeWithAnOverriddenClone_When_Cloned_Then_NothingTiesTheCopyToTheTree() {
    var backend = new HeadlessBackend();
    var form = new Form();
    var tree = new TreeView { Bounds = new(0, 0, 300, 200), CheckBoxes = true };
    form.Controls.Add(tree);
    var root = new TreeNode("root");
    var node = new WatchedNode { Text = "node", Name = "key", Note = "mine", ForeColor = Color.Green };
    var child = new WatchedNode { Text = "child", Note = "small" };
    node.Nodes.Add(child);
    root.Nodes.Add(new TreeNode("first"));
    root.Nodes.Add(node);
    tree.Nodes.Add(root);
    Application.Run(form, backend);
    root.Expand();
    node.Expand();
    tree.SelectedNode = node;
    var raised = 0;
    node.Changed += (_, _) => ++raised;
    var checks = 0;
    tree.AfterCheck += (_, _) => ++checks;

    var copy = (WatchedNode)node.Clone();
    copy.Change();
    copy.Checked = true;
    copy.ForeColor = Color.Blue;
    copy.Nodes[0].Text = "changed";
    copy.Remove();

    Assert.Multiple(() => {
      Assert.That((copy.TreeView, copy.Parent, copy.Index, copy.IsSelected, copy.IsExpanded), Is.EqualTo(((TreeView?)null, (TreeNode?)null, 0, false, false)), "a node in no collection has index 0, as in Windows Forms");
      Assert.That((copy.NextNode, copy.PrevNode, copy.Level), Is.EqualTo(((TreeNode?)null, (TreeNode?)null, 0)));
      Assert.That((copy.Text, copy.Name, copy.Note), Is.EqualTo(("node", "key", "mine copy")));
      Assert.That(copy.Nodes, Is.Not.SameAs(node.Nodes));
      Assert.That((copy.Nodes.Count, ((WatchedNode)copy.Nodes[0]).Note, copy.Nodes[0].Parent), Is.EqualTo((1, "small copy", (TreeNode?)copy)), "children are cloned through their own override");
      Assert.That((child.Text, child.Parent, node.ForeColor, node.Checked), Is.EqualTo(("child", (TreeNode?)node, Color.Green, false)));
      Assert.That((raised, checks), Is.EqualTo((0, 0)), "neither the class's subscribers nor the tree hear of the copy");
      Assert.That((tree.SelectedNode, root.Nodes.Count, node.IsExpanded), Is.EqualTo(((TreeNode?)node, 2, true)));
    });

    root.Nodes.Add(copy);
    Assert.That((copy.TreeView, copy.Index, node.Index), Is.EqualTo(((TreeView?)tree, 2, 1)), "the copy can join the same tree");
  }

  private sealed class ShiftedKey(Keys key) : KeyEventArgs(key) {
    public override bool Shift => true;
  }

  [Test]
  public void Given_DerivedKeyData_Then_TheOverrideAnswersShiftAlone()
    => Assert.That((new ShiftedKey(Keys.A).Shift, new ShiftedKey(Keys.A).KeyData), Is.EqualTo((true, Keys.A)));
}
