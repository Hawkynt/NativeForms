using Hawkynt.NativeForms.Design;

namespace Hawkynt.NativeForms.Designer.Tests;

/// <summary>#114: the toolbox lists the catalog's toolbox by category and hands out type names.</summary>
[TestFixture]
internal sealed class ToolboxViewTests {
  [Test]
  public void Given_TheToolkitCatalog_When_Grouped_Then_EveryToolboxTypeIsListedOnceByUsage() {
    var groups = ToolboxView.Groups(ToolkitCatalog.Catalog);
    var listed = groups.SelectMany(g => g.Types).Select(t => t.Name).ToList();
    Assert.Multiple(() => {
      Assert.That(listed, Is.EquivalentTo(ToolkitCatalog.Catalog.Toolbox.Select(t => t.Name)));
      Assert.That(listed, Does.Contain("Button").And.Not.Contain("Form"));
      Assert.That(groups.Select(g => g.Category), Is.EqualTo(new[] {
        "Common controls", "Text input", "Selectors", "Date and time", "Data and visualization",
        "Containers and layout", "Menus and navigation", "Components",
      }), "grouped by what they are for, not by name");
      Assert.That(groups.Single(g => g.Category == "Common controls").Types.Select(t => t.Name), Does.Contain("Button").And.Contain("TextBox").And.Contain("Label"));
      Assert.That(groups.Single(g => g.Category == "Menus and navigation").Types.Select(t => t.Name), Does.Contain("ContextMenuStrip"), "a menu component sits with the menus");
      Assert.That(groups.Single(g => g.Category == "Selectors").Types.Select(t => t.Name), Does.Contain("HScrollBar").And.Contain("VScrollBar").And.Contain("TrackBar"), "a scroll bar picks a value, like a track bar");
      Assert.That(groups.Single(g => g.Category == "Containers and layout").Types.Select(t => t.Name), Does.Contain("Splitter").And.Contain("SplitContainer"));
      foreach (var group in groups)
        Assert.That(group.Types.Select(t => t.Name), Is.Ordered.Using((IComparer<string>)StringComparer.OrdinalIgnoreCase), group.Category);
    });
  }

  [Test]
  public void Given_TheView_When_Built_Then_ItShowsOneExpandedNodePerCategory() {
    var view = new ToolboxView(ToolkitCatalog.Catalog);
    var groups = ToolboxView.Groups(ToolkitCatalog.Catalog);
    Assert.Multiple(() => {
      Assert.That(view.Nodes.Count, Is.EqualTo(groups.Count));
      Assert.That(view.Nodes[0].IsExpanded, Is.True);
      Assert.That(view.Nodes[0].Tag, Is.Null, "a category is no type");
      Assert.That(view.Nodes[0].Nodes[0].Tag, Is.EqualTo(groups[0].Types[0].Name));
    });
  }

  [Test]
  public void Given_AnItemSelected_When_Activated_Then_ItsTypeIsAnnounced() {
    var view = new ToolboxView(ToolkitCatalog.Catalog);
    string? announced = null;
    view.ItemActivated += (_, type) => announced = type;
    view.SelectedNode = view.Nodes[0].Nodes[0];

    Assert.That(view.ActivateSelected(), Is.True);
    Assert.That(announced, Is.EqualTo(view.Nodes[0].Nodes[0].Tag));
  }

  [Test]
  public void Given_ACategoryOrNothingSelected_When_Activated_Then_NothingIsAnnounced() {
    var view = new ToolboxView(ToolkitCatalog.Catalog);
    var announced = false;
    view.ItemActivated += (_, _) => announced = true;
    Assert.That(view.ActivateSelected(), Is.False);
    view.SelectedNode = view.Nodes[0];
    Assert.That(view.ActivateSelected(), Is.False);
    Assert.That(announced, Is.False);
  }

  [Test]
  public void Given_NoCatalog_When_Built_Then_Throws()
    => Assert.Throws<ArgumentNullException>(() => _ = new ToolboxView(null!));
}
