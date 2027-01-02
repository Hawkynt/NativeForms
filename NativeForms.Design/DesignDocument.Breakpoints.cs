using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Hawkynt.NativeForms.Design;

public sealed partial class DesignDocument {
  /// <summary>The form's breakpoints, in file order.</summary>
  public IReadOnlyList<DesignBreakpoint> Breakpoints
    => [.. this.LiveStatements.Where(s => s.Kind == DesignStatementKind.Breakpoint).Select(s => s.Breakpoint!)];

  /// <summary>The per-breakpoint property overrides, in file order.</summary>
  public IReadOnlyList<DesignBreakpointOverride> BreakpointOverrides
    => [.. this.LiveStatements.Where(s => s.Kind == DesignStatementKind.BreakpointOverride).Select(s => s.Override!)];

  /// <summary>A breakpoint by name, or <see langword="null"/>.</summary>
  public DesignBreakpoint? FindBreakpoint(string name) => this.FindBreakpointStatement(name)?.Breakpoint;

  /// <summary>The override of a component's property under a breakpoint, or <see langword="null"/>.</summary>
  public DesignBreakpointOverride? FindBreakpointOverride(string breakpoint, string component, string property)
    => this.FindOverrideStatement(breakpoint, component, property)?.Override;

  /// <summary>Adds a breakpoint after the last one (or before the overrides, else before <c>OnComponentsInitialized()</c>).</summary>
  /// <exception cref="ArgumentException">The breakpoint is not valid.</exception>
  /// <exception cref="InvalidOperationException">A breakpoint of that name exists.</exception>
  public void AddBreakpoint(DesignBreakpoint breakpoint) {
    ArgumentNullException.ThrowIfNull(breakpoint);
    this.ThrowIfErrors();
    breakpoint.Validate();
    if (this.FindBreakpointStatement(breakpoint.Name) is not null)
      throw new InvalidOperationException($"A breakpoint named '{breakpoint.Name}' exists already.");

    this.EnsureSeeded();
    var statement = new DesignStatement(DesignStatementKind.Breakpoint, RootName, breakpoint.Name) { Breakpoint = breakpoint };
    statement.Renderer = () => statement.Breakpoint!.Render(this.Access(RootName, "Breakpoints"));
    _statements.Insert(this.BreakpointIndex(), statement);
  }

  /// <summary>Changes a breakpoint in place; a new name carries its overrides along.</summary>
  /// <exception cref="ArgumentException">The new breakpoint is not valid.</exception>
  /// <exception cref="InvalidOperationException">There is no such breakpoint, or the new name is taken.</exception>
  public void SetBreakpoint(string name, DesignBreakpoint breakpoint) {
    ArgumentNullException.ThrowIfNull(breakpoint);
    this.ThrowIfErrors();
    breakpoint.Validate();
    var statement = this.FindBreakpointStatement(name) ?? throw new InvalidOperationException($"There is no breakpoint '{name}'.");
    if (breakpoint.Name != name && this.FindBreakpointStatement(breakpoint.Name) is not null)
      throw new InvalidOperationException($"A breakpoint named '{breakpoint.Name}' exists already.");

    if (statement.Breakpoint == breakpoint)
      return;

    statement.Breakpoint = breakpoint;
    statement.Member = breakpoint.Name;
    if (statement.Original is { } original) {
      statement.Edits.Clear();
      statement.Edits.Add((original.Span, statement.Breakpoint.Render(this.Access(RootName, "Breakpoints"))));
    }

    if (breakpoint.Name != name)
      foreach (var o in this.LiveStatements.Where(s => s.Kind == DesignStatementKind.BreakpointOverride && s.Override!.Breakpoint == name).ToList())
        this.ReplaceOverride(o, o.Override! with { Breakpoint = breakpoint.Name }, whole: true);
  }

  /// <summary>Removes a breakpoint and every override under it.</summary>
  /// <returns>Whether the breakpoint existed.</returns>
  public bool RemoveBreakpoint(string name) {
    this.ThrowIfErrors();
    if (this.FindBreakpointStatement(name) is not { } statement)
      return false;

    foreach (var o in this.LiveStatements.Where(s => s.Kind == DesignStatementKind.BreakpointOverride && s.Override!.Breakpoint == name).ToList())
      this.Remove(o);

    this.Remove(statement);
    return true;
  }

  /// <summary>
  /// Sets what a property is while a breakpoint is active: replaces the value of the existing override, or
  /// adds one after the last override. The property's ordinary assignment (the base value) is not touched.
  /// </summary>
  /// <exception cref="ArgumentException">Unknown component or invalid property path.</exception>
  /// <exception cref="InvalidOperationException">There is no such breakpoint.</exception>
  public void SetBreakpointOverride(string breakpoint, string component, string property, DesignValue value) {
    ArgumentNullException.ThrowIfNull(value);
    this.ThrowIfErrors();
    this.ThrowIfUnknown(component);
    CodeNames.ThrowIfInvalidPath(property, nameof(property));
    if (this.FindBreakpointStatement(breakpoint) is null)
      throw new InvalidOperationException($"There is no breakpoint '{breakpoint}'.");

    var wanted = new DesignBreakpointOverride(breakpoint, component, property, value);
    if (this.FindOverrideStatement(breakpoint, component, property) is { } existing) {
      if (existing.Override == wanted)
        return;

      this.ReplaceOverride(existing, wanted, whole: false);
      return;
    }

    this.EnsureSeeded();
    var statement = new DesignStatement(DesignStatementKind.BreakpointOverride, component, property) { Override = wanted };
    statement.Renderer = () => this.RenderOverride(statement.Override!);
    _statements.Insert(this.OverrideIndex(), statement);
  }

  /// <summary>Removes an override, so the base value applies under that breakpoint again.</summary>
  /// <returns>Whether the override existed.</returns>
  public bool RemoveBreakpointOverride(string breakpoint, string component, string property) {
    this.ThrowIfErrors();
    if (this.FindOverrideStatement(breakpoint, component, property) is not { } statement)
      return false;

    this.Remove(statement);
    return true;
  }

  private void ReplaceOverride(DesignStatement statement, DesignBreakpointOverride value, bool whole) {
    statement.Override = value;
    if (statement.Original is not { } original)
      return;

    statement.Edits.Clear();
    if (!whole && statement.ValueNode is { } node)
      statement.Edits.Add((node.Span, value.Value.Code));
    else
      statement.Edits.Add((original.Span, this.RenderOverride(value)));
  }

  private string RenderOverride(DesignBreakpointOverride value)
    => value.Render(this.Access(RootName, "AddBreakpointOverride"), value.Component == RootName ? "this" : this.Ref(value.Component));

  private DesignStatement? FindBreakpointStatement(string name)
    => this.LiveStatements.FirstOrDefault(s => s.Kind == DesignStatementKind.Breakpoint && s.Breakpoint!.Name == name);

  private DesignStatement? FindOverrideStatement(string breakpoint, string component, string property)
    => this.LiveStatements.FirstOrDefault(s => s.Kind == DesignStatementKind.BreakpointOverride && s.Override is { } o && o.Breakpoint == breakpoint && o.Component == component && o.Property == property);

  /// <summary>After the last breakpoint; else before the first override; else before <c>OnComponentsInitialized()</c>; else at the end.</summary>
  private int BreakpointIndex() {
    var last = _statements.FindLastIndex(s => !s.Removed && s.Kind == DesignStatementKind.Breakpoint);
    if (last >= 0)
      return last + 1;

    var first = _statements.FindIndex(s => !s.Removed && s.Kind == DesignStatementKind.BreakpointOverride);
    return first >= 0 ? first : this.EndIndex();
  }

  /// <summary>After the last override; else after the last breakpoint; else before <c>OnComponentsInitialized()</c>.</summary>
  private int OverrideIndex() {
    var last = _statements.FindLastIndex(s => !s.Removed && s.Kind is DesignStatementKind.BreakpointOverride or DesignStatementKind.Breakpoint);
    return last >= 0 ? last + 1 : this.EndIndex();
  }

  private int EndIndex() {
    var hook = _statements.FindIndex(s => !s.Removed && s.Kind == DesignStatementKind.ComponentsInitialized);
    return hook >= 0 ? hook : _statements.Count;
  }

  /// <summary>Reads a breakpoint statement: <c>this.Breakpoints.Add(new Breakpoint(...));</c>.</summary>
  private static DesignStatement? ClassifyBreakpoint(StatementSyntax statement, InvocationExpressionSyntax invocation) {
    if (invocation.ArgumentList.Arguments is not [{ NameColon: null } argument] || DesignBreakpoint.TryParse(argument.Expression) is not { } breakpoint)
      return null;

    return new(DesignStatementKind.Breakpoint, RootName, breakpoint.Name) { Original = statement, Breakpoint = breakpoint };
  }

  /// <summary>Reads an override statement in the shape the writer produces; another shape stays opaque.</summary>
  private DesignStatement? ClassifyOverride(StatementSyntax statement, InvocationExpressionSyntax invocation, HashSet<string> components) {
    if (invocation.ArgumentList.Arguments is not [var bp, var comp, var prop, var getter, var setter, var value]
        || invocation.ArgumentList.Arguments.Any(a => a.NameColon is not null || !a.RefKindKeyword.IsKind(SyntaxKind.None))
        || DesignBreakpoint.StringOf(bp.Expression) is not { Length: > 0 } breakpoint
        || DesignBreakpoint.StringOf(prop.Expression) is not { Length: > 0 } property
        || DesignBreakpointOverride.PathOf(getter.Expression, write: false) != property
        || DesignBreakpointOverride.PathOf(setter.Expression, write: true) != property
        || DesignValue.Classify(value.Expression, new(components.Contains, _isEnumType, this.Constants)) is not { } designValue)
      return null;

    var component = comp.Expression switch {
      ThisExpressionSyntax => RootName,
      _ => ComponentName(comp.Expression, components),
    };
    if (component is null)
      return null;

    return new(DesignStatementKind.BreakpointOverride, component, property) {
      Original = statement,
      Override = new(breakpoint, component, property, designValue),
      ValueNode = value.Expression,
    };
  }
}
