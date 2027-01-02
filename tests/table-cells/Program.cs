using System.Globalization;

// Lays out each case of the standard input in a Windows Forms TableLayoutPanel and writes the case back with what it measured:
// the table's size, its tracks, its preferred size and each child's bounds. The result is the oracle of TableLayoutWinFormsCellsTests.
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
while (Console.ReadLine() is { } line) {
  if (line.Length == 0)
    continue;
  string measured;
  try {
    measured = Measure(line);
  } catch (ArgumentException) {
    measured = "throws";
  }
  Console.WriteLine($"{line} => {measured}");
}

static string Measure(string line) {
  var parts = line.Split(" | ");
  var head = Fields(parts[0]);
  using var parent = new Panel { Size = new(600, 500) };
  var table = new TableLayoutPanel { Size = Pair(head["size"]) };
  parent.Controls.Add(table);
  table.SuspendLayout();
  if (head.ContainsKey("autosize")) {
    table.AutoSizeMode = AutoSizeMode.GrowAndShrink;
    table.AutoSize = true;
  }
  if (head.TryGetValue("cols", out var cols))
    table.ColumnCount = int.Parse(cols);
  if (head.TryGetValue("rows", out var rows))
    table.RowCount = int.Parse(rows);
  if (head.TryGetValue("grow", out var grow))
    table.GrowStyle = Enum.Parse<TableLayoutPanelGrowStyle>(grow);
  if (head.ContainsKey("border"))
    table.CellBorderStyle = TableLayoutPanelCellBorderStyle.Single;
  if (head.TryGetValue("pad", out var pad))
    table.Padding = new(int.Parse(pad));
  foreach (var (kind, size) in Styles(head, "cs"))
    table.ColumnStyles.Add(new(kind, size));
  foreach (var (kind, size) in Styles(head, "rs"))
    table.RowStyles.Add(new(kind, size));
  foreach (var part in parts[1..]) {
    var fields = Fields(part);
    var child = new Sized { Size = Pair(part.Split(' ')[0]) };
    if (fields.TryGetValue("auto", out var auto)) {
      child.Preferred = Pair(auto);
      child.AutoSize = true;
    }
    if (fields.TryGetValue("dock", out var dock))
      child.Dock = Enum.Parse<DockStyle>(dock);
    if (fields.TryGetValue("anchor", out var anchor))
      child.Anchor = Anchors(anchor);
    if (fields.TryGetValue("margin", out var margin))
      child.Margin = new(int.Parse(margin));
    child.Visible = !fields.ContainsKey("hidden");
    if (fields.TryGetValue("cell", out var cell))
      table.Controls.Add(child, int.Parse(cell.Split(',')[0]), int.Parse(cell.Split(',')[1]));
    else
      table.Controls.Add(child);
    if (fields.TryGetValue("span", out var span)) {
      table.SetColumnSpan(child, int.Parse(span.Split(',')[0]));
      table.SetRowSpan(child, int.Parse(span.Split(',')[1]));
    }
  }
  table.ResumeLayout(true);
  parent.PerformLayout();
  var preferred = table.GetPreferredSize(Size.Empty);
  return $"{table.Width}x{table.Height} [{string.Join(',', table.GetColumnWidths())}] [{string.Join(',', table.GetRowHeights())}] {preferred.Width}x{preferred.Height} | "
    + string.Join(" | ", table.Controls.Cast<Control>().Select(c => $"{c.Left},{c.Top},{c.Width},{c.Height}"));
}

static Dictionary<string, string> Fields(string part)
  => part.Split(' ').Select(f => f.Split('=')).ToDictionary(f => f[0], f => f.Length > 1 ? f[1] : "");

static Size Pair(string text) => new(int.Parse(text.Split('x')[0]), int.Parse(text.Split('x')[1]));

static IEnumerable<(SizeType Kind, float Size)> Styles(Dictionary<string, string> head, string key)
  => !head.TryGetValue(key, out var text) ? [] : text.Split(',').Select(s => (s[0] switch { 'A' => SizeType.AutoSize, 'P' => SizeType.Percent, _ => SizeType.Absolute }, s.Length > 1 ? float.Parse(s[1..], CultureInfo.InvariantCulture) : 0));

static AnchorStyles Anchors(string text) => text == "None" ? AnchorStyles.None
  : text.Aggregate(AnchorStyles.None, (a, c) => a | c switch { 'T' => AnchorStyles.Top, 'B' => AnchorStyles.Bottom, 'L' => AnchorStyles.Left, _ => AnchorStyles.Right });

internal sealed class Sized : Control {
  public Size Preferred;
  public override Size GetPreferredSize(Size proposed) => this.Preferred.IsEmpty ? base.GetPreferredSize(proposed) : this.Preferred;
}
