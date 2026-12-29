using System.Drawing;
using System.Globalization;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #1139: with <see cref="ContainerSpacing.WindowsForms"/> a container gives its children the margins they have in Windows Forms.
/// <c>Fixtures/ContainerMargins.txt</c> holds containers and <c>Fixtures/ControlSpacing.txt</c> the margins and paddings controls
/// start with, both measured on Windows by <c>tests/container-margins</c>.
/// </summary>
[TestFixture]
internal sealed class ContainerMarginTests {
  private static IEnumerable<string> Fixture(string name) => File.ReadLines(Path.Combine(TestContext.CurrentContext.TestDirectory, "Fixtures", name));

  [Test]
  public void Given_ContainersMeasuredOnWindowsForms_When_LaidOut_Then_EveryRectangleIsTheSame() {
    var different = new List<string>();
    var count = 0;
    foreach (var line in Fixture("ContainerMargins.txt")) {
      var at = line.IndexOf(" => ", StringComparison.Ordinal);
      var (layout, expected) = (line[..at], line[(at + 4)..]);
      // Windows Forms hides a status panel that reaches under the size grip, and keeps a pixel of one with no height left.
      if (Differs(layout) || layout.StartsWith("status", StringComparison.Ordinal) && (expected.Contains("| None", StringComparison.Ordinal) || expected.EndsWith(",1", StringComparison.Ordinal)))
        continue;

      ++count;
      var actual = Measure(layout);
      if (actual != expected)
        different.Add($"{layout}\n    expected {expected}\n    but was  {actual}");
    }

    Assert.That(count, Is.GreaterThan(180));
    Assert.That(different, Is.Empty, $"{different.Count} of {count}:\n{string.Join("\n", different.Take(12))}");
  }

  /// <summary>What the toolkit still lays out in its own way.</summary>
  private static bool Differs(string layout) {
    var parts = layout.Split(" | ");
    var (head, docks) = (Fields(parts[0]), parts[1..].Select(p => Fields(p).GetValueOrDefault("dock")).ToArray());
    if (head.ContainsKey("tool") || head.ContainsKey("menu") || head.ContainsKey("status"))
      return false;

    return docks.Contains("Fill") && docks.Count(d => d is not null) > 1;
  }

  [Test]
  public void Given_ControlsWithoutAMargin_When_TheContainerFollowsWindowsForms_Then_EachReadsTheMarginItHasThere() {
    Control[] controls = [
      new Button(), new CheckBox(), new CheckedListBox(), new ComboBox(), new DataGridView(), new DateTimePicker(), new DomainUpDown(), new FlowLayoutPanel(),
      new GroupBox(), new HScrollBar(), new Label(), new LinkLabel(), new ListBox(), new ListView(), new MaskedTextBox(), new MenuStrip(), new MonthCalendar(),
      new NumericUpDown(), new Panel(), new PictureBox(), new ProgressBar(), new PropertyGrid(), new RadioButton(), new RichTextBox(), new SplitContainer(),
      new Splitter(), new StatusStrip(), new TabControl(), new TableLayoutPanel(), new TextBox(), new ToolStrip(), new ToolStripContainer(), new TrackBar(),
      new TreeView(), new UserControl(), new VScrollBar(),
    ];
    var measured = Fixture("ControlSpacing.txt").Where(l => !l.Contains('/')).Select(l => l.Split(' ')).ToDictionary(f => f[0], f => f[1]);
    var panel = new Panel { ChildSpacing = ContainerSpacing.WindowsForms };
    panel.Controls.AddRange(controls);

    Assert.That(controls.Select(c => $"{c.GetType().Name} margin={Edges(c.Margin)}"), Is.EqualTo(controls.Select(c => $"{c.GetType().Name} {measured[c.GetType().Name]}")));
  }

  [Test]
  public void Given_AFlow_When_NothingIsSet_Then_ChildrenSitSideBySide() {
    var flow = new FlowLayoutPanel { Size = new(300, 100) };
    Button first = new() { Size = new(75, 23) }, second = new() { Size = new(75, 23) };
    flow.Controls.AddRange([first, second]);
    Assert.That((flow.ChildSpacing, first.Margin, first.Left, second.Left), Is.EqualTo((ContainerSpacing.None, Padding.Empty, 0, 75)));

    flow.ChildSpacing = ContainerSpacing.WindowsForms;
    Assert.That((first.Margin, first.Left, second.Left), Is.EqualTo((new Padding(3), 3, 84)));

    flow.Controls.Remove(first);
    Assert.That((first.Margin, second.Left), Is.EqualTo((Padding.Empty, 3)));
  }

  [Test]
  public void Given_AChildWithTheDefault_When_AMarginIsAssigned_Then_OnlyARealChangeIsRaised() {
    var flow = new FlowLayoutPanel { Size = new(300, 100), ChildSpacing = ContainerSpacing.WindowsForms };
    var child = new Button { Size = new(75, 23) };
    flow.Controls.Add(child);
    var raised = 0;
    child.MarginChanged += (_, _) => ++raised;

    child.Margin = new(3);
    Assert.That((raised, child.Left), Is.EqualTo((0, 3)));
    child.Margin = Padding.Empty;
    Assert.That((raised, child.Left, child.Margin), Is.EqualTo((1, 0, Padding.Empty)));
  }

  [TestCase(3, 91)]
  [TestCase(8, 96)]
  public void Given_AnAutoSizedGroupBox_When_ItFollowsItsChildren_Then_ItIsAsWideAsInWindowsForms(int padding, int width) {
    var group = new GroupBox { Text = "Ag", ChildSpacing = ContainerSpacing.WindowsForms, Padding = new(padding), AutoSizeMode = AutoSizeMode.GrowAndShrink };
    group.Controls.Add(new Button { Bounds = new(10, 30, 75, 23) });
    group.AutoSize = true;
    Assert.That(group.GetPreferredSize(Size.Empty), Is.EqualTo(new Size(width, 53 + 3 + padding + 1)), "the caption is the frame line's pixel here");
  }

  [Test]
  public void Given_AGroupBoxWithoutAText_When_ItFollowsWindowsForms_Then_ItKeepsATextLineOnTopWithTheFrameThroughItsMiddle([Values] bool native) {
    var group = new GroupBox { Size = new(100, 60), ChildSpacing = ContainerSpacing.WindowsForms, UseNativeWidget = native };
    var plain = new GroupBox { Size = new(100, 60), UseNativeWidget = native };
    var (docked, higher) = (new Button { Dock = DockStyle.Fill }, new Button { Dock = DockStyle.Fill });
    group.Controls.Add(docked);
    plain.Controls.Add(higher);
    var form = new Form();
    form.Controls.AddRange([group, plain]);
    var backend = new HeadlessBackend { OfferNativeGroupBox = native };
    Application.Run(form, backend);

    Assert.That((docked.Bounds, higher.Bounds), Is.EqualTo((new Rectangle(0, 16, 100, 44), new Rectangle(1, 1, 98, 58))), "a text line is 16 pixels here");
    if (native) {
      Assert.That(backend.Created.OfType<HeadlessGroupBoxPeer>().Select(p => p.FrameTop), Is.EqualTo(new[] { 8, 0 }));
      group.Text = "Ag";
      Assert.That(backend.Created.OfType<HeadlessGroupBoxPeer>().First().FrameTop, Is.Zero, "a caption makes the widget lower its line itself");
    } else
      Assert.That(backend.Created.OfType<HeadlessCanvasPeer>().First(p => p.Bounds == group.Bounds).RaisePaint().Operations, Has.Some.Contains("0,8"));
  }

  [Test]
  public void Given_AFlow_When_Scaled_Then_TheDefaultMarginScalesToo() {
    var flow = new FlowLayoutPanel { Size = new(300, 100), ChildSpacing = ContainerSpacing.WindowsForms };
    var child = new Button { Size = new(75, 23) };
    flow.Controls.Add(child);
    flow.Scale(new SizeF(2, 2));
    Assert.That((child.Margin, child.Location), Is.EqualTo((new Padding(6), new Point(6, 6))));
  }

  [Test]
  public void Given_DerivedContainers_When_TheyOverrideTheDefault_Then_TheyStartWithIt()
      => Assert.That((new Flow().ChildSpacing, new Box().ChildSpacing, new Window().ChildSpacing),
          Is.EqualTo((ContainerSpacing.WindowsForms, ContainerSpacing.WindowsForms, ContainerSpacing.WindowsForms)));

  private sealed class Flow : FlowLayoutPanel { protected override ContainerSpacing DefaultChildSpacing => ContainerSpacing.WindowsForms; }

  private sealed class Box : GroupBox { protected override ContainerSpacing DefaultChildSpacing => ContainerSpacing.WindowsForms; }

  private sealed class Window : Form { protected override ContainerSpacing DefaultChildSpacing => ContainerSpacing.WindowsForms; }

  [Test]
  public void Given_StripItemsWithoutAMargin_When_TheStripFollowsWindowsForms_Then_EachReadsTheMarginItHasThere() {
    var measured = Fixture("ControlSpacing.txt").Where(l => l.Contains('/')).Select(l => l.Split(' ')).ToDictionary(f => f[0], f => f[1]);
    foreach (var create in new Func<ToolStripBase>[] { static () => new ToolStrip(), static () => new MenuStrip(), static () => new StatusStrip() })
      foreach (var item in new ToolStripItem[] {
        new ToolStripButton(), new ToolStripComboBox(), new ToolStripDropDownButton(), new ToolStripLabel(), new ToolStripMenuItem(), new ToolStripProgressBarItem(),
        new ToolStripSeparator(), new ToolStripSplitButton(), new ToolStripStatusLabel(), new ToolStripTextBox(),
      }) {
        var strip = create();
        strip.Items.Add(item);
        var (name, before) = ($"{strip.GetType().Name}/{item.GetType().Name}".Replace("BarItem", "Bar", StringComparison.Ordinal), item.Margin);
        strip.ChildSpacing = ContainerSpacing.WindowsForms;
        Assert.That((before, $"margin={Edges(item.Margin)}"), Is.EqualTo((Padding.Empty, measured[name])), name);
        item.Margin = Padding.Empty;
        Assert.That(item.Margin, Is.EqualTo(Padding.Empty), "an assigned margin counts, zero too");
        item.ResetMargin();
        Assert.That($"margin={Edges(item.Margin)}", Is.EqualTo(measured[name]));
      }
  }

  private static string MeasureStrip(string[] parts, Dictionary<string, string> head) {
    var kind = parts[0].Split(' ')[0];
    ToolStripBase strip = kind switch { "menu" => new MenuStrip(), "status" => new StatusStrip { SizingGrip = !head.ContainsKey("nogrip") }, _ => new ToolStrip() };
    strip.ChildSpacing = ContainerSpacing.WindowsForms;
    strip.AutoSize = false;
    strip.Size = Pair(head["size"]);
    // The paddings the importer writes where none is assigned.
    strip.Padding = head.TryGetValue("pad", out var pad) ? Sides(pad) : kind switch { "menu" => new(6, 2, 0, 2), "status" => new(1, 0, 14, 0), _ => new(0, 0, 1, 0) };
    strip.GripStyle = head.ContainsKey("grip") ? ToolStripGripStyle.Visible : ToolStripGripStyle.Hidden;
    if (head.TryGetValue("layout", out var layout))
      strip.LayoutStyle = Enum.Parse<ToolStripLayoutStyle>(layout);
    foreach (var part in parts[1..]) {
      var fields = Fields(part);
      ToolStripItem item = part.Split(' ')[0] switch { "label" => new ToolStripStatusLabel(), "menu" => new ToolStripMenuItem(), _ => new ToolStripButton() };
      item.AutoSize = false;
      item.Size = Pair(fields["size"]);
      if (fields.TryGetValue("margin", out var margin))
        item.Margin = Sides(margin);
      if (fields.ContainsKey("right"))
        item.Alignment = ToolStripItemAlignment.Right;
      if (fields.ContainsKey("spring"))
        ((ToolStripStatusLabel)item).Spring = true;
      strip.Items.Add(item);
    }

    // A tool strip's grip is not in the display rectangle here.
    var shown = strip.DisplayRectangle;
    var grip = strip.GripStyle == ToolStripGripStyle.Visible ? 7 : 0;
    return $"{shown.X + grip},{shown.Y},{shown.Width - grip},{shown.Height} | "
      + string.Join(" | ", strip.Items.Select(i => i.Placement != ToolStripItemPlacement.Main ? i.Placement.ToString() : $"{i.Bounds.X},{i.Bounds.Y},{i.Bounds.Width},{i.Bounds.Height}"));
  }

  private static string Measure(string line) {
    var parts = line.Split(" | ");
    var head = Fields(parts[0]);
    if (head.ContainsKey("tool") || head.ContainsKey("menu") || head.ContainsKey("status"))
      return MeasureStrip(parts, head);

    var outer = new Panel { Size = new(600, 500) };
    Control container = parts[0].Split(' ')[0] switch {
      "flow" => new FlowLayoutPanel { ChildSpacing = ContainerSpacing.WindowsForms },
      "group" => new GroupBox { Text = head.ContainsKey("untitled") ? "" : "Ag", ChildSpacing = ContainerSpacing.WindowsForms, Padding = new(3) },
      "user" => new UserControl { ChildSpacing = ContainerSpacing.WindowsForms },
      _ => new Panel { ChildSpacing = ContainerSpacing.WindowsForms },
    };
    outer.Controls.Add(container);
    container.SuspendLayout();
    if (container is FlowLayoutPanel flow) {
      if (head.TryGetValue("dir", out var direction))
        flow.FlowDirection = Enum.Parse<FlowDirection>(direction);
      flow.WrapContents = !head.ContainsKey("nowrap");
    }

    if (head.TryGetValue("pad", out var pad))
      container.Padding = Sides(pad);
    // Windows Forms puts the children of a flow from the far edge off by the near padding once more; the importer writes this for it.
    var given = container.Padding;
    if (container is FlowLayoutPanel { FlowDirection: FlowDirection.RightToLeft })
      container.Padding = new(0, given.Top, given.Horizontal, given.Bottom);
    else if (container is FlowLayoutPanel { FlowDirection: FlowDirection.BottomUp })
      container.Padding = new(given.Left, 0, given.Right, given.Vertical);
    foreach (var part in parts[1..]) {
      var fields = Fields(part);
      Control child = part.Split(' ')[0] switch {
        "label" => new Label { AutoSize = false },
        "scroll" => new HScrollBar(),
        "text" => new TextBox { Multiline = true },
        _ => new Button(),
      };
      child.Size = Pair(fields["size"]);
      if (fields.TryGetValue("at", out var at))
        child.Location = new(Pair(at));
      if (fields.TryGetValue("margin", out var margin))
        child.Margin = Sides(margin);
      if (fields.TryGetValue("dock", out var dock))
        child.Dock = Enum.Parse<DockStyle>(dock);
      container.Controls.Add(child);
      // Windows Forms ignores the breaks of a panel that does not wrap; the importer leaves them out.
      if (fields.ContainsKey("break") && !head.ContainsKey("nowrap"))
        ((FlowLayoutPanel)container).SetFlowBreak(child, true);
    }

    // The size last, as a designer file writes it.
    container.Size = Pair(head["size"]);
    if (head.ContainsKey("autosize")) {
      switch (container) {
        case GroupBox group: group.AutoSizeMode = AutoSizeMode.GrowAndShrink; break;
        case Panel panel: panel.AutoSizeMode = AutoSizeMode.GrowAndShrink; break;
      }

      container.AutoSize = true;
    }

    container.ResumeLayout(true);
    outer.PerformLayout();
    var (shown, preferred) = (container.DisplayRectangle, container.GetPreferredSize(Size.Empty));
    shown.Offset(given.Left - container.Padding.Left, given.Top - container.Padding.Top);
    // The fixture tells a group box's heights without its caption, whose height is the font's; unrealized, it is the frame line here.
    var caption = container is GroupBox ? 1 : 0;
    return $"{container.Width}x{container.Height} {shown.X},{shown.Y - caption},{shown.Width},{shown.Height + caption} {preferred.Width}x{preferred.Height - caption} | "
      + string.Join(" | ", container.Controls.Select(c => c.Dock == DockStyle.None ? $"{c.Left},{c.Top},{c.Width},{c.Height}" : $"{c.Left},{c.Top - (c.Dock == DockStyle.Bottom ? 0 : caption)},{c.Width},{c.Height + (c.Dock is DockStyle.Top or DockStyle.Bottom ? 0 : caption)}"));
  }

  private static string Edges(Padding p) => $"{p.Left},{p.Top},{p.Right},{p.Bottom}";

  private static Padding Sides(string text)
      => text.Split(',').Select(n => int.Parse(n, CultureInfo.InvariantCulture)).ToArray() is [var left, var top, var right, var bottom] ? new(left, top, right, bottom) : new(int.Parse(text, CultureInfo.InvariantCulture));

  private static Dictionary<string, string> Fields(string part) => part.Split(' ').Select(f => f.Split('=')).ToDictionary(f => f[0], f => f.Length > 1 ? f[1] : "");

  private static Size Pair(string text) => new(int.Parse(text.Split('x')[0], CultureInfo.InvariantCulture), int.Parse(text.Split('x')[1], CultureInfo.InvariantCulture));
}
