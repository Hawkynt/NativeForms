using System.Drawing;
using Hawkynt.NativeForms.Demo;

namespace Hawkynt.NativeForms.Tests.Accessibility;

/// <summary>
/// PRD §8: the accessibility tree of real forms, read back through each platform's assistive-technology
/// API (AT-SPI, UI Automation, NSAccessibility) and compared with committed snapshots — per control, and
/// for the gallery's Basics page.
/// </summary>
/// <remarks>
/// The trees are what a screen reader meets, so they are recorded in the platform's own words (an AT-SPI
/// role name, a UIA control type, an <c>AX</c> role) and differ per platform. On Linux the fixture needs a
/// display and an AT-SPI bus (<c>xvfb-run dbus-run-session</c>); without them it reports itself ignored.
/// </remarks>
[TestFixture]
[NonParallelizable]
public sealed class AccessibilityTreeTests {
  private const string ControlsFixture = "controls";
  private const string GalleryFixture = "gallery";

  [OneTimeSetUp]
  public void RegisterTheBackend() {
    if (AccessibilityTreeHost.Unavailable() is { } reason)
      Assert.Ignore(reason);

    AccessibilityTreeHost.RegisterBackend();
  }

  private static IEnumerable<string> Cases() => AccessibilityCases.All.Select(static c => c.Name);

  [TestCaseSource(nameof(Cases))]
  public void A_controls_tree_matches_its_snapshot(string name) {
    AccessibleNode? tree;
    if (OperatingSystem.IsMacOS())
      tree = AccessibilityTreeHost.MacTrees().GetValueOrDefault("case " + name);
    else {
      var form = AccessibilityCases.FormFor(name, AccessibilityCases.All.First(c => c.Name == name).Create());
      AccessibleNode? read = null;
      var failure = AccessibilityTreeHost.Run(form, session => read = session.Read());
      Assert.That(failure, Is.Null, failure);
      tree = read;
    }

    Assert.That(tree, Is.Not.Null, "the platform returned no tree for the window");
    AccessibilitySnapshots.Match(ControlsFixture, name, tree!);
  }

  /// <summary>
  /// The Basics page is the subtree holding its first caption; the rest of the window (the other pages,
  /// which GTK publishes too, and the chrome) belongs to other tests, so a change there does not move
  /// this snapshot.
  /// </summary>
  [Test]
  public void The_gallerys_basics_page_matches_its_snapshot() {
    var tree = this.GalleryPages()[0];
    Assert.That(tree, Is.Not.Null, "the platform returned no tree for the gallery");

    var page = tree!.ParentOf(BasicsFirstCaption);
    Assert.That(page, Is.Not.Null, $"no element holds \"{BasicsFirstCaption}\"; the platform reported:\n{tree.Format()}");
    AccessibilitySnapshots.Match(GalleryFixture, "Basics", page!);
  }

  private const string BasicsFirstCaption = "Button + MVVM counter";

  /// <summary>Roles a user acts on, per platform API; each needs a name to be announced as more than its role.</summary>
  private static readonly HashSet<string> _actionRoles = [
    "push button", "button", "check box", "radio button", "link", "page tab", "toggle button", "menu item",
    "Button", "CheckBox", "RadioButton", "Hyperlink", "TabItem", "MenuItem",
    "AXButton", "AXCheckBox", "AXRadioButton", "AXLink", "AXMenuItem",
  ];

  /// <summary>Roles that mean the platform could not tell what an element is.</summary>
  private static readonly HashSet<string> _unknownRoles = ["?", "unknown", "invalid", "AXUnknown"];

  /// <summary>
  /// Every page of the gallery, opened in turn: no element the platform reports has an unknown role, and
  /// every element a user acts on (button, check box, radio button, link, tab, menu item) has a name.
  /// </summary>
  [Test]
  public void Every_gallery_page_names_what_a_user_acts_on() {
    var problems = new List<string>();
    var pages = this.GalleryPages();
    for (var page = 0; page < pages.Count; ++page) {
      if (pages[page] is not { } tree) {
        problems.Add($"page {page}: no tree");
        continue;
      }

      foreach (var node in tree.Descendants()) {
        if (_unknownRoles.Contains(node.Role) || node.Role.StartsWith("ControlType", StringComparison.Ordinal))
          problems.Add($"page {page}: unknown role \"{node.Role}\" (name \"{node.Name}\")");
        else if (_actionRoles.Contains(node.Role) && string.IsNullOrWhiteSpace(node.Name))
          problems.Add($"page {page}: unnamed {node.Role}");
      }
    }

    Assert.That(problems.Distinct(), Is.Empty);
  }

  private List<AccessibleNode?>? _galleryPages;

  /// <summary>The window's tree with each gallery page in front in turn, read once for both gallery tests.</summary>
  private List<AccessibleNode?> GalleryPages() {
    if (_galleryPages is { } read)
      return read;

    var pages = new List<AccessibleNode?>();
    if (OperatingSystem.IsMacOS()) {
      var trees = AccessibilityTreeHost.MacTrees();
      for (var page = 0; trees.TryGetValue("page " + page, out var tree); ++page)
        pages.Add(tree);
    } else {
      var form = new MainForm();
      var failure = AccessibilityTreeHost.Run(form, session => {
        var count = 0;
        session.OnUiThread(() => count = form.Tabs.TabPages.Count);
        for (var page = 0; page < count; ++page) {
          var index = page;
          session.OnUiThread(() => form.OpenPage(index));
          pages.Add(session.Read());
        }
      });
      Assert.That(failure, Is.Null, failure);
    }

    Assert.That(pages, Is.Not.Empty, "no gallery page was read");
    return _galleryPages = pages;
  }
}
