namespace Hawkynt.NativeForms.Design.Tests;

internal static partial class InspectorSamples {
  public static DesignInspector Inspector(string designer, string? code = null, params string[] selection) {
    var inspector = new DesignInspector(Surface(designer, code));
    if (selection.Length > 0)
      inspector.Surface.Selection.Set(selection);

    return inspector;
  }

  public static PropertyGridRow Row(this IReadOnlyList<PropertyGridRow> rows, string name) => rows.Single(r => r.Name == name);
}
