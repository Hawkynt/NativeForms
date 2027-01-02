using Microsoft.CodeAnalysis;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// Toolkit types no class can derive from although their Windows Forms counterpart allows it (#1175): sealed, a struct, or
/// without a constructor a derived class could call. Each type that stays so has a way out here, which the import report names.
/// </summary>
internal static class SealedTypes {
  private const string Root = "Hawkynt.NativeForms.";

  private const string Any = "Write a class that holds one and forwards what the project uses, or extension methods.";
  private const string Collection = "Its owner makes it: write the additions as extension methods.";
  private const string HitTest = "It is only a result: copy what the project needs from it into a class of its own.";
  private const string Cell = "The grid makes its cells: set the kind and the settings of the column, and paint in CellPainting.";
  private const string PaintArgs = "The grid makes it for its paint event: hand what is added to the painting code as a parameter of its own.";
  private const string ChartPart = "The chart makes it: set its properties, or write the additions as extension methods.";

  private static readonly Dictionary<string, string> _ways = Ways();

  private static Dictionary<string, string> Ways() {
    var ways = new Dictionary<string, string>(StringComparer.Ordinal) {
      ["DataGridViewCellStyle"] = "It is a value: write a method that returns one with the settings.",
      ["DataGridViewColumn"] = "It has one kind for each sort of cell: set Kind and the typed selectors, and paint in CellPainting.",
      ["DataGridViewRow"] = "The grid makes its rows: keep what is added in the bound item or in Tag.",
      ["PropertyGridRow"] = "The property grid makes its rows: describe the property instead.",
      ["Charting.ChartAnnotation"] = "Take the annotation closest to it, and draw the rest in PostPaint of the chart.",
      ["Charting.ChartPoint3D"] = "It is a value: write a method that returns one, or extension methods.",
      ["ListControl"] = "Derive from ComboBox or ListBox.",
      ["LayoutSettings"] = "Its panel makes it: set the columns, rows and styles of the panel.",
      ["TableLayoutStyle"] = "Derive from ColumnStyle or RowStyle.",
      ["ScrollProperties"] = "Its control makes it: set HorizontalScroll and VerticalScroll.",
    };
    Add(Collection, "ControlCollection", "TabPageCollection", "DataGridViewCellCollection", "DataGridViewColumnCollection", "DataGridViewRowCollection", "FileDialogCustomPlacesCollection", "FormCollection",
      "LinkLabel.LinkCollection", "ListBox.IntegerCollection", "ListBox.SelectedIndexCollection", "ListBox.SelectedObjectCollection", "ListView.CheckedIndexCollection",
      "ListView.CheckedListViewItemCollection", "ListView.SelectedIndexCollection", "ListView.SelectedListViewItemCollection", "ListViewItem.ListViewSubItemCollection",
      "NumericUpDownAccelerationCollection", "Printing.PrinterSettings.PaperSizeCollection", "Printing.PrinterSettings.PaperSourceCollection",
      "Printing.PrinterSettings.PrinterResolutionCollection", "Printing.PrinterSettings.StringCollection", "TableLayoutControlCollection", "ToolStripItemCollection");
    Add(HitTest, "ListViewHitTestInfo", "TreeViewHitTestInfo", "Charting.ChartHitTestResult");
    Add(Cell, "DataGridViewCell", "DataGridViewButtonCell", "DataGridViewCheckBoxCell", "DataGridViewComboBoxCell", "DataGridViewImageCell", "DataGridViewLinkCell", "DataGridViewTextBoxCell",
      "DataGridViewColumnHeaderCell", "DataGridViewRowHeaderCell");
    Add(PaintArgs, "DataGridViewCellPaintingEventArgs", "DataGridViewRowPrePaintEventArgs", "DataGridViewRowPostPaintEventArgs", "Charting.ChartPaintEventArgs");
    Add(ChartPart, "Charting.ChartAxis", "Charting.ChartCursor", "Charting.ChartDataManipulator", "Charting.ChartGraphics", "Charting.ChartPrinting", "Charting.ChartScaleView", "Charting.ChartScrollBar",
      "Charting.ChartSerializer", "Charting.ChartStatisticFormula");
    return ways;

    void Add(string way, params ReadOnlySpan<string> types) {
      foreach (var type in types)
        ways[type] = way;
    }
  }

  /// <summary>The types with a way out of their own, without the toolkit's root namespace.</summary>
  internal static IReadOnlyCollection<string> Decided => _ways.Keys;

  /// <summary>Why no class can derive from <paramref name="type"/>, or <see langword="null"/> when one can.</summary>
  internal static string? Obstacle(INamedTypeSymbol type) => type switch {
    { TypeKind: TypeKind.Struct } => "is a struct",
    { TypeKind: not TypeKind.Class } => null,
    { IsSealed: true } or { IsStatic: true } => "is sealed",
    _ when type.InstanceConstructors.Any(static c => c.DeclaredAccessibility is Accessibility.Public or Accessibility.Protected or Accessibility.ProtectedOrInternal) => null,
    _ => "has no constructor a derived class could call",
  };

  /// <summary>What to do instead of deriving from <paramref name="type"/>.</summary>
  internal static string WayOut(INamedTypeSymbol type) => _ways.GetValueOrDefault(Name(type), Any);

  /// <summary>A toolkit type without its root namespace: <c>Printing.PaperSize</c>, <c>ListView.CheckedIndexCollection</c>.</summary>
  internal static string Name(INamedTypeSymbol type) => type.OriginalDefinition.ToDisplayString() is var name && name.StartsWith(Root, StringComparison.Ordinal) ? name[Root.Length..] : name;
}
