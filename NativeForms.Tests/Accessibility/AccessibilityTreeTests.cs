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
      tree = AccessibilityTreeHost.MacCase(name);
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

  /// <summary>
  /// The grid's rows are live elements: moving the current row in code is read back as the second row's
  /// current cell selected, as WinForms' RowHeaderSelect selects it. The parts of composite controls are
  /// published on GTK and Win32 so far.
  /// </summary>
  [Test]
  public void Moving_the_grids_current_row_selects_that_rows_element() {
    if (OperatingSystem.IsMacOS())
      Assert.Ignore("the grid's rows and cells are not published on macOS yet");

    const string name = "DataGridView 3x3";
    var grid = (DataGridView)AccessibilityCases.All.First(c => c.Name == name).Create();
    var form = AccessibilityCases.FormFor(name, grid);
    AccessibleNode? before = null, after = null;
    var failure = AccessibilityTreeHost.Run(form, session => {
      before = session.Read();
      session.OnUiThread(() => grid.SelectedRowIndex = 1);
      after = session.Read();
    });
    Assert.That(failure, Is.Null, failure);
    Assert.That(before?.Find("a2")?.States, Does.Not.Contain("selected"), before?.Format());
    Assert.That(after?.Find("a2")?.States, Does.Contain("selected"), after?.Format());
    Assert.That(after?.Find("a1")?.States, Does.Not.Contain("selected"), after?.Format());
    Assert.That(after?.Find("Row 2")?.States, Does.Not.Contain("selected"), after?.Format());
  }

  /// <summary>
  /// #1165: UI Automation reads sibling windows from the top one down, AT-SPI and NSAccessibility from the first added on,
  /// so what lies on top must not turn the reading order round: it is the order of <see cref="Control.Controls"/> on
  /// every platform, whether the siblings overlap or not.
  /// </summary>
  [Test]
  public void Siblings_are_read_in_the_order_of_the_collection(
      [ValueSource(typeof(SiblingOrder), nameof(SiblingOrder.Containers))] string container,
      [Values(ContainerChildOrder.LastOnTop, ContainerChildOrder.WindowsForms)] ContainerChildOrder order,
      [Values] bool overlap) {
    var name = SiblingOrder.ReadingCase(container, order, overlap);
    AccessibleNode? shown = null, raised = null;
    if (OperatingSystem.IsMacOS())
      AccessibilityTreeHost.ShowOnMac(name, (section, process) => {
        if (section.StartsWith("raised ", StringComparison.Ordinal))
          raised = AxTreeReader.ReadWindow(process);
        else
          shown = AxTreeReader.ReadWindow(process);
      });
    else {
      var (form, last) = SiblingOrder.ReadingForm(name)!.Value;
      var failure = AccessibilityTreeHost.Run(form, session => {
        shown = session.Read();
        session.OnUiThread(last.BringToFront);
        raised = session.Read();
      });
      Assert.That(failure, Is.Null, failure);
    }

    // With the first on top, the raised one becomes the first; else it is the last already.
    using (Assert.EnterMultipleScope()) {
      Assert.That(Names(shown), Is.EqualTo("B0 B1 B2 B3"), shown?.Format());
      Assert.That(Names(raised), Is.EqualTo(order == ContainerChildOrder.WindowsForms ? "B3 B0 B1 B2" : "B0 B1 B2 B3"), raised?.Format());
    }
  }

  /// <summary>The captions "B0" to "B9" in the order they are read.</summary>
  private static string Names(AccessibleNode? tree)
      => string.Join(' ', (tree?.Format() ?? "").Split('"').Where(static t => t is ['B', >= '0' and <= '9']));

  /// <summary>A container that says of itself what it paints, besides the controls in it.</summary>
  private sealed class HeadedPanel : Panel {
    protected override AccessibleObject CreateAccessibilityInstance() => new Root(this);

    private sealed class Root(HeadedPanel owner) : ControlAccessibleObject(owner) {
      private readonly Heading _heading = new(owner);

      public override int GetChildCount() => 1;

      public override AccessibleObject? GetChild(int index) => index == 0 ? _heading : null;
    }

    private sealed class Heading(HeadedPanel owner) : AccessibleObject {
      public override AccessibleObject? Parent => owner.AccessibilityObject;

      public override string? Name => "B4";

      public override AccessibleRole Role => AccessibleRole.StaticText;

      public override Rectangle Bounds => owner.RectangleToScreen(new(120, 5, 60, 20));
    }
  }

  [Test]
  public void Overlapping_controls_beside_a_containers_own_parts_all_stay_in_the_tree() {
    Assume.That(OperatingSystem.IsWindows(), "only there the windows and the parts of a control come from two providers");
    var host = new HeadedPanel { Bounds = new(10, 10, 220, 160), AccessibleRole = AccessibleRole.Grouping };
    for (var i = 0; i < 4; ++i)
      host.Controls.Add(new Label { Text = "B" + i, Bounds = new(20, 30 + i * 12, 80, 30) });
    var form = new Form { Text = "parts and controls", Bounds = new(20, 20, 300, 220) };
    form.Controls.Add(host);

    AccessibleNode? tree = null;
    var failure = AccessibilityTreeHost.Run(form, session => tree = session.Read());

    Assert.That(failure, Is.Null, failure);
    Assert.That(Names(tree).Split(' '), Is.EquivalentTo(new[] { "B0", "B1", "B2", "B3", "B4" }), tree?.Format());
  }

  /// <summary>
  /// #1180: on macOS a client reads the value of a native and of a painted control alike, and works both by their actions. A
  /// disabled button and a label offer none.
  /// </summary>
  [Test]
  public void On_macOS_a_client_works_native_and_painted_controls() {
    if (!OperatingSystem.IsMacOS())
      Assert.Ignore("macOS only: AT-SPI and UI Automation are read by the tests of their own backends.");

    AccessibilityTreeHost.ShowOnMac("actions", static (_, process) => {
      string[] States(string name) => [.. AxTreeReader.ReadWindow(process)?.Find(name)?.States ?? ["not found"]];
      using (Assert.EnterMultipleScope()) {
        foreach (var name in (string[])["Native check", "Painted check", "Painted radio", "Switch"]) {
          Assert.That(States(name), Is.Empty, name + " before");
          Assert.That(AxTreeReader.Perform(process, name, "AXPress"), Is.Zero, name);
          Assert.That(States(name), Is.EqualTo((string[])["checked"]), name + " after");
        }

        foreach (var name in (string[])["Native button", "Painted button"]) {
          Assert.That(AxTreeReader.Perform(process, name, "AXPress"), Is.Zero, name);
          Assert.That(AxTreeReader.ValueOf(process, "Status"), Is.EqualTo(name + " clicked"));
        }

        Assert.That(States("Painted volume"), Is.EqualTo((string[])["value 3"]));
        Assert.That(AxTreeReader.Perform(process, "Painted volume", "AXIncrement"), Is.Zero);
        Assert.That(States("Painted volume"), Is.EqualTo((string[])["value 4"]));
        Assert.That(AxTreeReader.Perform(process, "Painted volume", "AXDecrement"), Is.Zero);
        Assert.That(States("Painted volume"), Is.EqualTo((string[])["value 3"]));
        Assert.That(States("Painted size"), Is.EqualTo((string[])["value Large"]));

        Assert.That(States("Painted disabled"), Is.EqualTo((string[])["disabled"]));
        Assert.That(AxTreeReader.ActionsOf(process, "Painted disabled"), Does.Not.Contain("AXPress"));
        Assert.That(AxTreeReader.ActionsOf(process, "Status"), Does.Not.Contain("AXPress"));
      }
    });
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

      Check(page, tree, null, problems);
    }

    Assert.That(problems.Distinct(), Is.Empty);
  }

  /// <summary>
  /// Roles of native widgets whose inner parts (the arrow of a combo box, the steppers of a spin box) are
  /// the platform's own, unnamed by the platform itself, and announced through their parent.
  /// </summary>
  private static readonly HashSet<string> _nativeComposites = [
    "combo box", "spin button", "scroll bar", "AXComboBox", "AXIncrementor", "AXScrollBar", "AXDateTimeArea",
    "ComboBox", "Spinner", "ScrollBar",
  ];

  private static void Check(int page, AccessibleNode node, AccessibleNode? parent, List<string> problems) {
    var where = parent is null ? string.Empty : $" in {parent.Role} \"{parent.Name}\"";
    if (_unknownRoles.Contains(node.Role) || node.Role.StartsWith("ControlType", StringComparison.Ordinal))
      problems.Add($"page {page}: unknown role \"{node.Role}\" (name \"{node.Name}\"){where}");
    else if (_actionRoles.Contains(node.Role) && string.IsNullOrWhiteSpace(node.Name)
        && !(parent is not null && _nativeComposites.Contains(parent.Role)))
      problems.Add($"page {page}: unnamed {node.Role}{where}");

    foreach (var child in node.Children)
      Check(page, child, node, problems);
  }

  private List<AccessibleNode?>? _galleryPages;

  /// <summary>The window's tree with each gallery page in front in turn, read once for both gallery tests.</summary>
  private List<AccessibleNode?> GalleryPages() {
    if (_galleryPages is { } read)
      return read;

    var pages = new List<AccessibleNode?>();
    if (OperatingSystem.IsMacOS())
      AccessibilityTreeHost.ShowOnMac("gallery", (_, process) => pages.Add(AxTreeReader.ReadWindow(process)));
    else {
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
