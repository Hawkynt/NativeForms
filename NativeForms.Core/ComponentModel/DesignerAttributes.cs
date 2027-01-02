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
/// The key the designer looks a type's toolbox icon up by, such as <c>Table</c> or <c>Calendar</c>; without
/// it the key is the simple type name. The NativeForms Designer resolves the key against its icon set
/// (Fluent UI System Icons) and falls back to a generic component icon for a key it does not know.
/// </summary>
/// <example>
/// <code>
/// [DesignerIcon("Table")]
/// public class InvoiceGrid : DataGridView;
/// </code>
/// </example>
[AttributeUsage(AttributeTargets.Class)]
public sealed class DesignerIconAttribute(string key) : Attribute {
  /// <summary>The icon key.</summary>
  public string Key { get; } = key;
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
/// Declares an extender property, the moral equivalent of <c>System.ComponentModel.ProvidePropertyAttribute</c>:
/// the component gives every <see cref="ExtendeeType"/> it is designed beside a property it stores
/// itself, read and written through a public <c>Get</c><i>Name</i><c>(extendee)</c> and
/// <c>Set</c><i>Name</i><c>(extendee, value)</c> pair. The design-time catalog lists it with delegates for
/// both methods (<see cref="DesignerExtenderInfo"/>), so the designer shows it on the extended control as
/// "<i>Name</i> on <i>provider</i>" and writes <c>this.toolTip1.SetToolTip(this.button1, "...");</c>. Read at
/// compile time only; no reflection.
/// </summary>
/// <example>
/// <code>
/// [DesignerProvideProperty("ToolTip", typeof(Control))]
/// public sealed class ToolTip : Component {
///   public string GetToolTip(Control control) =&gt; ...;
///   public void SetToolTip(Control control, string? text) { ... }
/// }
/// </code>
/// </example>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
public sealed class DesignerProvidePropertyAttribute(string propertyName, Type extendeeType) : Attribute {
  /// <summary>The property name: <c>ToolTip</c> for <c>GetToolTip</c>/<c>SetToolTip</c>.</summary>
  public string PropertyName { get; } = propertyName;

  /// <summary>The type the property is given to: <see cref="Control"/> or a type derived from it.</summary>
  public Type ExtendeeType { get; } = extendeeType;
}

/// <summary>
/// The event a double-click on the control opens in the designer, as WinForms' <c>[DefaultEvent]</c>:
/// the designer wires a handler for it and jumps to the code. Without it the designer picks a common
/// event the type has (<c>Click</c>, <c>TextChanged</c>, <c>ValueChanged</c>, ...). A derived type inherits it.
/// </summary>
/// <example>
/// <code>
/// [DesignerDefaultEvent(nameof(ValueChanged))]
/// public class Gauge : OwnerDrawnControl {
///   public event EventHandler? ValueChanged;
/// }
/// </code>
/// </example>
[AttributeUsage(AttributeTargets.Class)]
public sealed class DesignerDefaultEventAttribute(string name) : Attribute {
  /// <summary>The event name.</summary>
  public string Name { get; } = name;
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

  /// <summary>
  /// Base types of the objects controls are built from and that are no components themselves (a chart's series,
  /// axes and legends): they and what derives from them are listed in <see cref="DesignerCatalog.Parts"/>, not in the toolbox.
  /// </summary>
  public Type[] Parts { get; set; } = [];
}

/// <summary>
/// Marks a field the WinForms importer turned into a placeholder: the control's WinForms type had no
/// NativeForms counterpart, so a <see cref="Panel"/> with the same name, bounds, docking and children
/// stands in for it, and this attribute keeps the original type for the migration report and for whoever
/// replaces the placeholder. Metadata only.
/// </summary>
/// <example>
/// <code>
/// [MigratedFrom("System.Windows.Forms.DataVisualization.Charting.Chart")]
/// private Panel chart1;
/// </code>
/// </example>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property | AttributeTargets.Class)]
public sealed class MigratedFromAttribute(string typeName) : Attribute {
  /// <summary>The full name of the original WinForms type.</summary>
  public string TypeName { get; } = typeName;
}
