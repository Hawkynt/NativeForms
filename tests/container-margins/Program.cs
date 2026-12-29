using System.Globalization;
using System.Reflection;

// Lays out each case of the standard input in a Windows Forms container and writes the case back with what it measured: the
// container's size, its display rectangle, its preferred size and each child's bounds. "defaults" lists the margin and the
// padding every control starts with, and those of the items of each strip. A strip's line tells the bounds of its items. The result is the oracle of ContainerMarginTests.
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
if (args is ["defaults"]) {
  foreach (var type in typeof(Control).Assembly.GetExportedTypes().Where(t => t.IsSubclassOf(typeof(Control)) && !t.IsAbstract && t.GetConstructor([]) is not null).OrderBy(t => t.Name, StringComparer.Ordinal))
    try {
      using var control = (Control)Activator.CreateInstance(type)!;
      Console.WriteLine($"{type.Name} margin={Edges(control.Margin)} padding={Edges(control.Padding)}");
    } catch (Exception e) when (e is TargetInvocationException or ThreadStateException or NotSupportedException) {
      // One that needs a site or an engine has no default to tell.
    }
  foreach (var create in new Func<ToolStrip>[] { static () => new(), static () => new MenuStrip(), static () => new StatusStrip() })
    foreach (var type in typeof(Control).Assembly.GetExportedTypes().Where(t => t.IsSubclassOf(typeof(ToolStripItem)) && !t.IsAbstract && t.GetConstructor([]) is not null).OrderBy(t => t.Name, StringComparer.Ordinal)) {
      var item = (ToolStripItem)Activator.CreateInstance(type)!;
      using var strip = create();
      strip.Items.Add(item);
      Console.WriteLine($"{strip.GetType().Name}/{type.Name} margin={Edges(item.Margin)} padding={Edges(item.Padding)}");
    }
  return;
}

while (Console.ReadLine() is { } line)
  if (line.Length > 0)
    Console.WriteLine($"{line} => {Measure(line)}");

static string Measure(string line) {
  var parts = line.Split(" | ");
  var head = Fields(parts[0]);
  if (parts[0].Split(' ')[0] is "tool" or "menu" or "status")
    return MeasureStrip(parts, head);

  using var outer = new Panel { Size = new(600, 500) };
  Control container = parts[0].Split(' ')[0] switch { "flow" => new FlowLayoutPanel(), "group" => new GroupBox { Text = head.ContainsKey("untitled") ? "" : "Ag" }, "user" => new UserControl(), _ => new Panel() };
  container.Size = Pair(head["size"]);
  outer.Controls.Add(container);
  container.SuspendLayout();
  if (container is FlowLayoutPanel flow) {
    if (head.TryGetValue("dir", out var direction))
      flow.FlowDirection = Enum.Parse<FlowDirection>(direction);
    flow.WrapContents = !head.ContainsKey("nowrap");
  }

  if (head.TryGetValue("pad", out var pad))
    container.Padding = Sides(pad);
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
    if (fields.ContainsKey("break"))
      ((FlowLayoutPanel)container).SetFlowBreak(child, true);
  }

  if (head.ContainsKey("autosize")) {
    // The members are Control's own; every container here shows them.
    TypeDescriptor(container, "AutoSizeMode", AutoSizeMode.GrowAndShrink);
    container.AutoSize = true;
  }

  container.ResumeLayout(true);
  outer.PerformLayout();
  var (shown, preferred) = (container.DisplayRectangle, container.GetPreferredSize(Size.Empty));
  // The caption's height is the font's, which differs from machine to machine: a group box's heights are told without it.
  var caption = container is GroupBox ? container.Font.Height : 0;
  return $"{container.Width}x{container.Height} {shown.X},{shown.Y - caption},{shown.Width},{shown.Height + caption} {preferred.Width}x{preferred.Height - caption} | "
    + string.Join(" | ", container.Controls.Cast<Control>().Select(c => c.Dock == DockStyle.None ? $"{c.Left},{c.Top},{c.Width},{c.Height}" : $"{c.Left},{c.Top - (c.Dock == DockStyle.Bottom ? 0 : caption)},{c.Width},{c.Height + (c.Dock is DockStyle.Top or DockStyle.Bottom ? 0 : caption)}"));
}

static string MeasureStrip(string[] parts, Dictionary<string, string> head) {
  using var strip = parts[0].Split(' ')[0] switch { "menu" => new MenuStrip(), "status" => new StatusStrip { SizingGrip = !head.ContainsKey("nogrip") }, _ => new ToolStrip() };
  if (strip.GetType() == typeof(ToolStrip))
    strip.GripStyle = head.ContainsKey("grip") ? ToolStripGripStyle.Visible : ToolStripGripStyle.Hidden;
  strip.AutoSize = false;
  strip.Dock = DockStyle.None;
  strip.Size = Pair(head["size"]);
  if (head.TryGetValue("pad", out var pad))
    strip.Padding = Sides(pad);
  if (head.TryGetValue("layout", out var layout))
    strip.LayoutStyle = Enum.Parse<ToolStripLayoutStyle>(layout);
  foreach (var part in parts[1..]) {
    var fields = Fields(part);
    // Auto-sized items that ask for a given size, so no font counts.
    var size = Pair(fields["size"]);
    ToolStripItem item = part.Split(' ')[0] switch { "label" => new SizedLabel(size), "menu" => new SizedMenuItem(size), _ => new SizedButton(size) };
    if (fields.TryGetValue("margin", out var margin))
      item.Margin = Sides(margin);
    if (fields.ContainsKey("right"))
      item.Alignment = ToolStripItemAlignment.Right;
    if (fields.ContainsKey("spring"))
      ((ToolStripStatusLabel)item).Spring = true;
    strip.Items.Add(item);
  }

  strip.CreateControl();
  strip.PerformLayout();
  return $"{Bounds(strip.DisplayRectangle)} | " + string.Join(" | ", strip.Items.Cast<ToolStripItem>().Select(i => i.Placement == ToolStripItemPlacement.Main ? Bounds(i.Bounds) : i.Placement.ToString()));
}

static string Bounds(Rectangle r) => $"{r.X},{r.Y},{r.Width},{r.Height}";

static void TypeDescriptor(Control control, string property, object value) => control.GetType().GetProperty(property)!.SetValue(control, value);

static string Edges(Padding p) => $"{p.Left},{p.Top},{p.Right},{p.Bottom}";

// "3" for all four sides, else "left,top,right,bottom".
static Padding Sides(string text) => text.Split(',').Select(int.Parse).ToArray() is [var left, var top, var right, var bottom] ? new(left, top, right, bottom) : new(int.Parse(text));

static Dictionary<string, string> Fields(string part) => part.Split(' ').Select(f => f.Split('=')).ToDictionary(f => f[0], f => f.Length > 1 ? f[1] : "");

static Size Pair(string text) => new(int.Parse(text.Split('x')[0]), int.Parse(text.Split('x')[1]));

internal sealed class SizedButton(Size size) : ToolStripButton {
  public override Size GetPreferredSize(Size constrainingSize) => size;
}

internal sealed class SizedMenuItem(Size size) : ToolStripMenuItem {
  public override Size GetPreferredSize(Size constrainingSize) => size;
}

internal sealed class SizedLabel(Size size) : ToolStripStatusLabel {
  public override Size GetPreferredSize(Size constrainingSize) => size;
}
