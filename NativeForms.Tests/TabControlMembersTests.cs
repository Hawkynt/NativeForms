namespace Hawkynt.NativeForms.Tests;

/// <summary>#770: the <c>TabControl</c> and <c>TabPages</c> members Windows Forms code selects, inserts and removes pages with.</summary>
[TestFixture]
internal sealed class TabControlMembersTests {
  private static (TabControl Tabs, TabPage A, TabPage B, TabPage C) Three() {
    var tabs = new TabControl();
    TabPage a = new("A") { Name = "a" }, b = new("B") { Name = "b" }, c = new("C") { Name = "c" };
    tabs.TabPages.AddRange(a, b, c);
    return (tabs, a, b, c);
  }

  private static string[] Captions(TabControl tabs) => [.. tabs.TabPages.Select(static p => p.Text)];

  [Test]
  public void SelectTab_selects_by_index_page_and_name() {
    var (tabs, _, b, c) = Three();

    tabs.SelectTab(2);
    var byIndex = tabs.SelectedTab;
    tabs.SelectTab(b);
    var byPage = tabs.SelectedTab;
    tabs.SelectTab("C");

    Assert.Multiple(() => {
      Assert.That(byIndex, Is.SameAs(c));
      Assert.That(byPage, Is.SameAs(b));
      Assert.That(tabs.SelectedTab, Is.SameAs(c));
    });
  }

  [Test]
  public void SelectTab_of_something_that_is_no_page_throws() {
    var (tabs, _, _, _) = Three();

    Assert.Multiple(() => {
      Assert.That(() => tabs.SelectTab(3), Throws.InstanceOf<ArgumentOutOfRangeException>());
      Assert.That(() => tabs.SelectTab(-1), Throws.InstanceOf<ArgumentOutOfRangeException>());
      Assert.That(() => tabs.SelectTab(new TabPage()), Throws.ArgumentException);
      Assert.That(() => tabs.SelectTab("missing"), Throws.ArgumentException);
      Assert.That(tabs.SelectedIndex, Is.Zero);
    });
  }

  [Test]
  public void DeselectTab_moves_the_selection_to_the_next_page_and_wraps_from_the_last() {
    var (tabs, a, b, c) = Three();

    tabs.DeselectTab(a);
    var afterFirst = tabs.SelectedTab;
    tabs.DeselectTab(0);
    var unselected = tabs.SelectedTab;
    tabs.SelectTab(c);
    tabs.DeselectTab("c");

    Assert.Multiple(() => {
      Assert.That(afterFirst, Is.SameAs(b));
      Assert.That(unselected, Is.SameAs(b), "deselecting a page that is not selected changes nothing");
      Assert.That(tabs.SelectedTab, Is.SameAs(a));
    });
  }

  [Test]
  public void RemoveAll_removes_every_page() {
    var (tabs, a, _, _) = Three();

    tabs.RemoveAll();

    Assert.Multiple(() => {
      Assert.That(tabs.TabCount, Is.Zero);
      Assert.That(tabs.Controls, Is.Empty);
      Assert.That(a.Parent, Is.Null);
      Assert.That(tabs.SelectedIndex, Is.EqualTo(-1));
    });
  }

  [Test]
  public void GetControl_is_the_page_at_the_index() {
    var (tabs, _, b, _) = Three();

    Assert.That(tabs.GetControl(1), Is.SameAs(b));
  }

  [Test]
  public void GetTabPageOfComponent_finds_the_page_around_a_control() {
    var (_, _, b, _) = Three();
    var panel = new Panel();
    var box = new TextBox();
    panel.Controls.Add(box);
    b.Controls.Add(panel);

    Assert.Multiple(() => {
      Assert.That(TabPage.GetTabPageOfComponent(box), Is.SameAs(b));
      Assert.That(TabPage.GetTabPageOfComponent(b), Is.SameAs(b));
      Assert.That(TabPage.GetTabPageOfComponent(new Button()), Is.Null);
      Assert.That(TabPage.GetTabPageOfComponent("text"), Is.Null);
    });
  }

  [Test]
  public void The_key_members_of_TabPages_find_a_page_by_name_ignoring_case() {
    var (tabs, a, b, _) = Three();

    Assert.Multiple(() => {
      Assert.That(tabs.TabPages["B"], Is.SameAs(b));
      Assert.That(tabs.TabPages["missing"], Is.Null);
      Assert.That(tabs.TabPages.IndexOfKey("c"), Is.EqualTo(2));
      Assert.That(tabs.TabPages.IndexOfKey(null), Is.EqualTo(-1));
      Assert.That(tabs.TabPages.ContainsKey("A"), Is.True);
      Assert.That(tabs.TabPages.ContainsKey("d"), Is.False);
      Assert.That(tabs.TabPages.Contains(a), Is.True);
      Assert.That(tabs.TabPages.Contains(new TabPage()), Is.False);
      Assert.That(tabs.TabPages.IsReadOnly, Is.False);
    });

    tabs.TabPages.RemoveByKey("b");
    tabs.TabPages.RemoveByKey("missing");
    tabs.TabPages.RemoveAt(0);

    Assert.Multiple(() => {
      Assert.That(Captions(tabs), Is.EqualTo(new[] { "C" }));
      Assert.That(b.Parent, Is.Null);
      Assert.That(a.Parent, Is.Null);
    });
  }

  [Test]
  public void Add_with_a_key_and_a_caption_creates_the_page() {
    var tabs = new TabControl();

    tabs.TabPages.Add("Plain");
    tabs.TabPages.Add("general", "General");
    tabs.TabPages.Add("files", "Files", 2);
    tabs.TabPages.Add("help", "Help", "question");

    Assert.Multiple(() => {
      Assert.That(Captions(tabs), Is.EqualTo(new[] { "Plain", "General", "Files", "Help" }));
      Assert.That(tabs.TabPages[1].Name, Is.EqualTo("general"));
      Assert.That(tabs.TabPages[2].ImageIndex, Is.EqualTo(2));
      Assert.That(tabs.TabPages[3].ImageKey, Is.EqualTo("question"));
      Assert.That(tabs.TabPages.All(p => p.Parent == tabs), Is.True);
    });
  }

  [Test]
  public void Insert_puts_the_page_at_the_index_and_keeps_the_selected_page() {
    var (tabs, a, b, c) = Three();
    tabs.SelectTab(b);
    var first = new TabPage("First");

    tabs.TabPages.Insert(0, first);
    tabs.TabPages.Insert(2, "Middle");
    tabs.TabPages.Insert(5, "end", "End");
    tabs.TabPages.Insert(1, "icon", "Icon", 4);
    tabs.TabPages.Insert(1, "keyed", "Keyed", "star");

    Assert.Multiple(() => {
      Assert.That(Captions(tabs), Is.EqualTo(new[] { "First", "Keyed", "Icon", "A", "Middle", "B", "C", "End" }));
      Assert.That(tabs.SelectedTab, Is.SameAs(b));
      Assert.That(b.Visible, Is.True);
      Assert.That(first.Visible || a.Visible || c.Visible, Is.False);
      Assert.That(tabs.TabPages["icon"]!.ImageIndex, Is.EqualTo(4));
      Assert.That(tabs.TabPages["keyed"]!.ImageKey, Is.EqualTo("star"));
      Assert.That(tabs.TabPages["end"]!.Parent, Is.SameAs(tabs));
    });
  }

  [Test]
  public void Insert_into_an_empty_control_selects_the_page() {
    var tabs = new TabControl();
    var page = new TabPage("Only");

    tabs.TabPages.Insert(0, page);

    Assert.Multiple(() => {
      Assert.That(tabs.SelectedTab, Is.SameAs(page));
      Assert.That(page.Visible, Is.True);
    });
  }

  [Test]
  public void Assigning_an_index_replaces_the_page_there() {
    var (tabs, _, b, _) = Three();
    tabs.SelectTab(b);
    var other = new TabPage("Other");

    tabs.TabPages[1] = other;

    Assert.Multiple(() => {
      Assert.That(Captions(tabs), Is.EqualTo(new[] { "A", "Other", "C" }));
      Assert.That(b.Parent, Is.Null);
      Assert.That(other.Parent, Is.SameAs(tabs));
      Assert.That(tabs.SelectedTab, Is.SameAs(other));
    });
  }
}
