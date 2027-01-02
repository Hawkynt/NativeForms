using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// The design-time catalog of the toolkit's own controls and components, generated from the toolkit
/// assembly and the chart package at compile time (<see cref="Catalog"/>). Third-party catalogs merge
/// in with <see cref="DesignerCatalog.Combine"/>.
/// </summary>
[GenerateDesignerCatalog(typeof(Control), typeof(Charting.Chart), typeof(Diagrams.DiagramControl), Parts = [typeof(Charting.ChartElement), typeof(Charting.LegendMargins)])]
public static partial class ToolkitCatalog {
  /// <summary>
  /// Whether a simple or full type name is one of the toolkit's enums: the default answer the code model
  /// gives to "is <c>DockStyle.Fill</c> a value or <c>Strings.Ok</c> a reference?".
  /// </summary>
  public static bool IsEnumType(string typeName) => Catalog.IsEnumType(typeName);
}
