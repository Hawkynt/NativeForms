using System.Globalization;
using System.Reflection;

// Lays out each case of the standard input in a Windows Forms container and writes the case back with what it measured: the
// container's size, its display rectangle, its preferred size and each child's bounds. "defaults" lists the margin and the
// padding every control starts with. The result is the oracle of ContainerMarginTests.
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
if (args is ["defaults"]) {
  foreach (var type in typeof(Control).Assembly.GetExportedTypes().Where(t => t.IsSubclassOf(typeof(Control)) && !t.IsAbstract && t.GetConstructor([]) is not null).OrderBy(t => t.Name, StringComparer.Ordinal))
    try {
      using var control = (Control)Activator.CreateInstance(type)!;
      Console.WriteLine($"{type.Name} margin={Edges(control.Margin)} padding={Edges(control.Padding)}");
    } catch (Exception e) when (e is TargetInvocationException or ThreadStateException or NotSupportedException) {
      // One that needs a site or an engine has no default to tell.
    }
  return;
}

while (Console.ReadLine() is { } line)
  if (line.Length > 0)
    Console.WriteLine($"{line} => {Measure(line)}");

static string Measure(string line) {
  var parts = line.Split(" | ");
  var head = Fields(parts[0]);
  using var outer = new Panel { Size = new(600, 500) };
  Control container = parts[0].Split(' ')[0] switch { "flow" => new FlowLayoutPanel(), "group" => new GroupBox { Text = "Ag" }, "user" => new UserControl(), _ => new Panel() };
  container.Size = Pair(head["size"]);
  outer.Controls.Add(container);
  container.SuspendLayout();
  if (container is FlowLayoutPanel flow) {
    if (head.TryGetValue("dir", out var direction))
      flow.FlowDirection = Enum.Parse<FlowDirection>(direction);
    flow.WrapContents = !head.ContainsKey("nowrap");
  }

  if (head.TryGetValue("pad", out var pad))
    container.Padding = new(int.Parse(pad));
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
      child.Margin = new(int.Parse(margin));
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
    + string.Join(" | ", container.Controls.Cast<Control>().Select(c => c.Dock == DockStyle.None ? $"{c.Left},{c.Top},{c.Width},{c.Height}" : $"{c.Left},{c.Top - caption},{c.Width},{c.Height + (c.Dock is DockStyle.Top or DockStyle.Bottom ? 0 : caption)}"));
}

static void TypeDescriptor(Control control, string property, object value) => control.GetType().GetProperty(property)!.SetValue(control, value);

static string Edges(Padding p) => $"{p.Left},{p.Top},{p.Right},{p.Bottom}";

static Dictionary<string, string> Fields(string part) => part.Split(' ').Select(f => f.Split('=')).ToDictionary(f => f[0], f => f.Length > 1 ? f[1] : "");

static Size Pair(string text) => new(int.Parse(text.Split('x')[0]), int.Parse(text.Split('x')[1]));
