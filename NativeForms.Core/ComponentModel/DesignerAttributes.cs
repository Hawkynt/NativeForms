namespace Hawkynt.NativeForms.ComponentModel;

/// <summary>
/// Hides a property or event from the designer, or keeps a type out of the toolbox. Read at compile
/// time by the <c>NativeForms.Generators</c> design-time catalog; it is metadata only, so trimming drops
/// it from an app that never builds a catalog.
/// </summary>
/// <example>
/// <code>
/// [DesignerBrowsable(false)]
/// public IntPtr NativeCookie { get; set; }
/// </code>
/// </example>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Property | AttributeTargets.Event)]
public sealed class DesignerBrowsableAttribute(bool browsable) : Attribute {
  /// <summary>Whether the designer shows the member (or offers the type in its toolbox).</summary>
  public bool Browsable { get; } = browsable;
}

/// <summary>
/// The toolbox group of a type, or the property-grid category of a property or event. Without it a
/// control lands in <c>Controls</c>, a component in <c>Components</c>, and a member in <c>Misc</c>.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Property | AttributeTargets.Event)]
public sealed class DesignerCategoryAttribute(string category) : Attribute {
  /// <summary>The category name.</summary>
  public string Category { get; } = category;
}

/// <summary>
/// States a property's design-time default: the value at which the designer does not write the
/// property into <c>InitializeComponent</c>. Without it, the default is whatever a freshly constructed
/// instance of the designed type reports, which is right for almost every property; use the attribute
/// when the constructor's value is not the one a designer should treat as "unchanged".
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class DesignerDefaultAttribute(object? value) : Attribute {
  /// <summary>The default value.</summary>
  public object? Value { get; } = value;
}

/// <summary>
/// Opts a <see langword="static partial"/> class into the generated design-time catalog: the
/// <c>NativeForms.Generators</c> source generator gives it a <c>Catalog</c> property listing every
/// public, non-abstract, non-generic <see cref="Control"/> and <see cref="Component"/> with a public
/// parameterless constructor, with their browsable properties and events, as delegates (no reflection).
/// Without arguments the class's own assembly is catalogued; otherwise the assemblies containing the
/// given types are.
/// </summary>
/// <example>
/// <code>
/// [GenerateDesignerCatalog(typeof(Button))]   // the toolkit's own controls
/// public static partial class ToolkitCatalog;
/// </code>
/// </example>
[AttributeUsage(AttributeTargets.Class)]
public sealed class GenerateDesignerCatalogAttribute(params Type[] assemblyOf) : Attribute {
  /// <summary>One type from each assembly to catalogue; empty for the declaring assembly.</summary>
  public Type[] AssemblyOf { get; } = assemblyOf;
}
