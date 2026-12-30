using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Hawkynt.NativeForms.Design;

/// <summary>A problem found while reading a <c>.Designer.cs</c>; positions are 1-based.</summary>
/// <param name="Id">The compiler's id (<c>CS1002</c>) or the code model's own (<c>NFD001</c>).</param>
/// <param name="Message">What is wrong.</param>
/// <param name="Line">The 1-based line.</param>
/// <param name="Column">The 1-based column.</param>
/// <param name="IsError">Whether it blocks saving.</param>
public sealed record DesignDiagnostic(string Id, string Message, int Line, int Column, bool IsError) {
  /// <inheritdoc/>
  public override string ToString() => $"({this.Line},{this.Column}): {(this.IsError ? "error" : "warning")} {this.Id}: {this.Message}";
}

/// <summary>
/// The declaration of the designed type, copied verbatim so the code-behind can be given an identical
/// partial — type parameters, constraints, modifiers, attributes and nesting included.
/// </summary>
/// <param name="Name">The type's name, unescaped.</param>
/// <param name="TypeParameters">The type parameter list (<c>&lt;T&gt;</c>), or empty.</param>
/// <param name="Constraints">The constraint clauses (<c>where T : class</c>), or empty.</param>
/// <param name="Modifiers">The modifiers (<c>public partial</c>).</param>
/// <param name="Attributes">The attribute lists, or empty.</param>
/// <param name="BaseType">The first entry of the base list as written, or empty when the base list lives in the code-behind.</param>
/// <param name="Namespace">The containing namespace, or empty.</param>
/// <param name="ContainingTypes">Outer type declarations, outermost first (<c>partial class Outer</c>).</param>
public sealed record DesignTypeHeader(
  string Name,
  string TypeParameters,
  string Constraints,
  string Modifiers,
  string Attributes,
  string BaseType,
  string Namespace,
  IReadOnlyList<string> ContainingTypes);

/// <summary>What an <c>InitializeComponent</c> statement does.</summary>
public enum DesignStatementKind {
  /// <summary><c>this.x = new T(args);</c></summary>
  Creation,

  /// <summary><c>this.components = new Container();</c></summary>
  ContainerCreation,

  /// <summary><c>this.x.Property = value;</c> with a value of the readable subset.</summary>
  Property,

  /// <summary><c>this.x.Event += this.Handler;</c> or <c>+= new EventHandler(this.Handler)</c>.</summary>
  Event,

  /// <summary><c>this.x.Controls.Add(this.y);</c></summary>
  ControlsAdd,

  /// <summary><c>this.x.Controls.AddRange(new Control[] { ... });</c></summary>
  ControlsAddRange,

  /// <summary><c>this.x.Items.Add(item);</c></summary>
  ItemsAdd,

  /// <summary><c>this.x.Items.AddRange(new object[] { ... });</c></summary>
  ItemsAddRange,

  /// <summary><c>this.components.Add(this.x);</c></summary>
  ComponentsAdd,

  /// <summary><c>SuspendLayout()</c>, <c>ResumeLayout(...)</c> or <c>PerformLayout()</c>.</summary>
  Layout,

  /// <summary>UI initialization the designer cannot model; kept verbatim, in place, and shown read-only.</summary>
  Opaque,

  /// <summary>
  /// A statement that touches no designer component (<c>LoadSettings();</c>); kept verbatim until a save
  /// moves it into <c>OnComponentsInitialized()</c> in the code-behind (<see cref="DesignRelocation"/>).
  /// </summary>
  Foreign,

  /// <summary>
  /// <c>this.OnComponentsInitialized();</c>: the call that ends <c>InitializeComponent</c> and runs the
  /// statements a save moved to the code-behind.
  /// </summary>
  ComponentsInitialized,

  /// <summary>
  /// <c>this.x.Bind(this.ViewModel, ...);</c> in the shape the designer writes (<see cref="DesignBinding"/>);
  /// another shape of <c>Bind</c> call is <see cref="Opaque"/>.
  /// </summary>
  Binding,

  /// <summary>
  /// <c>this.ApplyCultureResources();</c> in a localizable form (#231): applies the property values of
  /// <c>Application.UICulture</c> from the form's culture <c>.resx</c> files after the neutral values, and
  /// again whenever the culture changes. The method is generated from the <c>.resx</c> files.
  /// </summary>
  CultureResources,

  /// <summary><c>this.Breakpoints.Add(new Breakpoint("Narrow", 0));</c> (<see cref="DesignBreakpoint"/>).</summary>
  Breakpoint,

  /// <summary>
  /// <c>this.AddBreakpointOverride("Narrow", this.x, "Visible", static c =&gt; c.Visible, static (c, v) =&gt; c.Visible = v, false);</c>
  /// in the shape the designer writes (<see cref="DesignBreakpointOverride"/>); another shape is <see cref="Opaque"/>.
  /// </summary>
  BreakpointOverride,

  /// <summary>
  /// <c>this.toolTip1.SetToolTip(this.button1, "Saves");</c>: an extender property (<see cref="DesignExtenderProperty"/>) the
  /// provider's catalogued type declares. <see cref="DesignStatement.Target"/> is the provider, <see cref="DesignStatement.Member"/>
  /// the property (<c>ToolTip</c>) and the only <see cref="DesignStatement.Arguments"/> entry the extended control.
  /// </summary>
  Extender,
}

/// <summary>One statement of <c>InitializeComponent</c>, as the designer understood it.</summary>
public sealed class DesignStatement {
  internal DesignStatement(DesignStatementKind kind, string? target, string? member) {
    this.Kind = kind;
    this.Target = target;
    this.Member = member;
  }

  /// <summary>What the statement does.</summary>
  public DesignStatementKind Kind { get; }

  /// <summary>The component it acts on (<see cref="DesignDocument.RootName"/> for the form itself), or <see langword="null"/>.</summary>
  public string? Target { get; }

  /// <summary>The property path, event, collection (<c>Controls</c>, <c>Items</c>) or layout method; or <see langword="null"/>.</summary>
  public string? Member { get; internal set; }

  /// <summary>The assigned value of a <see cref="DesignStatementKind.Property"/> statement.</summary>
  public DesignValue? Value { get; internal set; }

  /// <summary>The binding of a <see cref="DesignStatementKind.Binding"/> statement.</summary>
  public DesignBinding? Binding { get; internal set; }

  /// <summary>The breakpoint of a <see cref="DesignStatementKind.Breakpoint"/> statement.</summary>
  public DesignBreakpoint? Breakpoint { get; internal set; }

  /// <summary>The override of a <see cref="DesignStatementKind.BreakpointOverride"/> statement.</summary>
  public DesignBreakpointOverride? Override { get; internal set; }

  /// <summary>The handler method of an <see cref="DesignStatementKind.Event"/> statement.</summary>
  public string? Handler { get; internal init; }

  /// <summary>
  /// The created type of a creation, the added components of <c>Controls</c>/<c>components</c> statements,
  /// the item expressions of <c>Items</c> statements, or the arguments of a layout call.
  /// </summary>
  public IReadOnlyList<string> Arguments { get; internal set; } = [];

  /// <summary>The explicit table cell of a three-argument Controls.Add call.</summary>
  public TableLayoutPanelCellPosition? Cell { get; internal init; }

  /// <summary>The created type of a <see cref="DesignStatementKind.Creation"/>.</summary>
  public string? TypeName { get; internal init; }

  /// <summary>The statement's code as it will be written, without surrounding comments or whitespace.</summary>
  public string Text => this.Original is { } original && this.Edits.Count == 0 ? original.ToString() : this.Render();

  internal StatementSyntax? Original { get; init; }

  /// <summary>The value expression of a parsed property statement, replaced in place when the value changes.</summary>
  internal ExpressionSyntax? ValueNode { get; init; }

  /// <summary>The elements of a parsed <c>AddRange</c>, so one can be cut without touching the others.</summary>
  internal IReadOnlyList<ExpressionSyntax> RangeElements { get; init; } = [];

  /// <summary>Edits to apply inside a parsed statement, as (span, replacement) pairs in file coordinates.</summary>
  internal List<(Microsoft.CodeAnalysis.Text.TextSpan Span, string Text)> Edits { get; } = [];

  internal bool Removed { get; set; }

  /// <summary>Set when a whole component goes, so its <c>// name</c> banner goes with its first statement.</summary>
  internal bool RemoveBanner { get; set; }

  /// <summary>The banner written before a new statement that opens a component's block.</summary>
  internal string? Banner { get; set; }

  /// <summary>Renders the code of a new statement; for a parsed one, applies its edits to the original text.</summary>
  internal Func<string>? Renderer { get; set; }

  private string Render() {
    if (this.Original is not { } original)
      return this.Renderer!();

    var text = original.ToString();
    var start = original.SpanStart;
    foreach (var (span, replacement) in this.Edits.OrderByDescending(e => e.Span.Start))
      text = string.Concat(text.AsSpan(0, span.Start - start), replacement, text.AsSpan(span.End - start));

    return text;
  }
}

/// <summary>A property set on a component.</summary>
/// <param name="Name">The property path.</param>
/// <param name="Value">The value.</param>
public sealed record DesignProperty(string Name, DesignValue Value);

/// <summary>An extender property of a control: the value a provider stores for it, shown as "<c>ToolTip on toolTip1</c>".</summary>
/// <param name="Provider">The providing component (<c>toolTip1</c>).</param>
/// <param name="Name">The property (<c>ToolTip</c>), written through the provider's <c>Set</c><i>Name</i>.</param>
/// <param name="Control">The extended control, or <see cref="DesignDocument.RootName"/> for the form.</param>
/// <param name="Value">The value.</param>
public sealed record DesignExtenderProperty(string Provider, string Name, string Control, DesignValue Value) {
  /// <summary>The property-grid row name, as Visual Studio shows it: <c>ToolTip on toolTip1</c>.</summary>
  public string DisplayName => DesignDocument.ExtenderRowName(this.Name, this.Provider);
}

/// <summary>An event wired to a handler method.</summary>
/// <param name="Name">The event.</param>
/// <param name="Handler">The handler method.</param>
public sealed record DesignEvent(string Name, string Handler);

/// <summary>A component of the designed form, or the form itself; a live view over the document.</summary>
public sealed class DesignComponent {
  private readonly DesignDocument _document;

  internal DesignDocument Document => _document;

  internal IEnumerable<DesignStatement> Operations => _document.LiveStatements.Where(s => s.Target == this.Name);

  internal DesignComponent(DesignDocument document, string name, string typeName) {
    _document = document;
    this.Name = name;
    this.TypeName = typeName;
  }

  /// <summary>The field name, unescaped; <see cref="DesignDocument.RootName"/> for the form.</summary>
  public string Name { get; }

  /// <summary>Whether the component comes from the base form (<see cref="DesignDocument.InheritedComponents"/>): this file changes it but does not create it.</summary>
  public bool IsInherited { get; init; }

  /// <summary>Whether the component is inherited from a private field of the base: shown, but nothing of it can change here.</summary>
  public bool IsLocked { get; init; }

  /// <summary>The created type as written (<c>System.Windows.Forms.Button</c>), or the toolkit root type.</summary>
  public string TypeName { get; }

  /// <summary>The constructor arguments of the creation, as written; empty when there are none.</summary>
  public string CreationArguments
    => _document.LiveStatements.FirstOrDefault(s => s.Kind == DesignStatementKind.Creation && s.Target == this.Name)?.Arguments is { } arguments
      ? string.Join(", ", arguments)
      : string.Empty;

  /// <summary>The properties set in the designer, in file order; a later assignment of the same property wins.</summary>
  public IReadOnlyList<DesignProperty> Properties {
    get {
      List<DesignProperty> result = [];
      foreach (var s in _document.LiveStatements)
        if (s.Kind == DesignStatementKind.Property && s.Target == this.Name) {
          result.RemoveAll(p => p.Name == s.Member);
          result.Add(new(s.Member!, s.Value!));
        }

      return result;
    }
  }

  /// <summary>
  /// The extender properties providers set on this component (<c>this.toolTip1.SetToolTip(this.button1, "…")</c> for
  /// <c>button1</c>), in file order; a later call for the same provider and property wins.
  /// </summary>
  public IReadOnlyList<DesignExtenderProperty> ExtenderProperties {
    get {
      List<DesignExtenderProperty> result = [];
      foreach (var s in _document.LiveStatements)
        if (s.Kind == DesignStatementKind.Extender && s.Arguments[0] == this.Name) {
          result.RemoveAll(p => p.Provider == s.Target && p.Name == s.Member);
          result.Add(new(s.Target!, s.Member!, this.Name, s.Value!));
        }

      return result;
    }
  }

  /// <summary>The wired events, in file order.</summary>
  public IReadOnlyList<DesignEvent> Events
    => [.. _document.LiveStatements.Where(s => s.Kind == DesignStatementKind.Event && s.Target == this.Name).Select(s => new DesignEvent(s.Member!, s.Handler!))];

  /// <summary>The data bindings of this component, in file order.</summary>
  public IReadOnlyList<DesignBinding> Bindings
    => [.. _document.LiveStatements.Where(s => s.Kind == DesignStatementKind.Binding && s.Target == this.Name).Select(s => s.Binding!)];

  /// <summary>This component's per-breakpoint property overrides, in file order.</summary>
  public IReadOnlyList<DesignBreakpointOverride> BreakpointOverrides
    => [.. _document.LiveStatements.Where(s => s.Kind == DesignStatementKind.BreakpointOverride && s.Target == this.Name).Select(s => s.Override!)];

  /// <summary>The child controls, in <c>Controls.Add</c> order.</summary>
  public IReadOnlyList<DesignComponent> Children
    => [.. _document.LiveStatements
      .Where(s => s.Target == this.Name && s.Kind is DesignStatementKind.ControlsAdd or DesignStatementKind.ControlsAddRange)
      .SelectMany(s => s.Arguments)
      .Select(_document.FindComponent)
      .OfType<DesignComponent>()];

  /// <summary>The control this one was added to, or <see langword="null"/> for the form and for non-visual components.</summary>
  public DesignComponent? Parent
    => _document.LiveStatements.FirstOrDefault(s => s.Kind is DesignStatementKind.ControlsAdd or DesignStatementKind.ControlsAddRange && s.Arguments.Contains(this.Name)) is { Target: { } parent }
      ? _document.FindComponent(parent)
      : null;

  /// <inheritdoc/>
  public override string ToString() => $"{this.Name} : {this.TypeName}";
}
