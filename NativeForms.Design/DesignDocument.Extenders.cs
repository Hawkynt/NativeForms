using Hawkynt.NativeForms.ComponentModel;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// Extender properties (#590): <c>this.toolTip1.SetToolTip(this.button1, "Saves");</c> and the like, for every
/// provider whose catalogued type declares the property (<see cref="DesignerProvidePropertyAttribute"/>). The
/// call is written in the extended control's block, so it always follows the creations, the way Visual Studio
/// orders it; it goes with the provider and with the control.
/// </summary>
public sealed partial class DesignDocument {
  private Func<string, string, string?> _extenderOf = ToolkitExtender;

  /// <summary>The property-grid row of an extender property, as Visual Studio names it: <c>ToolTip on toolTip1</c>.</summary>
  public static string ExtenderRowName(string property, string provider) => $"{property} on {provider}";

  /// <summary>The extender properties set in the file, in file order; a later call for the same provider, property and control wins.</summary>
  public IReadOnlyList<DesignExtenderProperty> ExtenderProperties {
    get {
      List<DesignExtenderProperty> result = [];
      foreach (var s in this.LiveStatements)
        if (s.Kind == DesignStatementKind.Extender) {
          result.RemoveAll(p => p.Provider == s.Target && p.Name == s.Member && p.Control == s.Arguments[0]);
          result.Add(new(s.Target!, s.Member!, s.Arguments[0], s.Value!));
        }

      return result;
    }
  }

  /// <summary>
  /// Sets an extender property: replaces only the value of an existing <c>provider.Set<i>Property</i>(control, …)</c>
  /// call, or writes a new one at the end of the control's block.
  /// </summary>
  /// <param name="provider">The providing component (<c>toolTip1</c>).</param>
  /// <param name="property">The property (<c>ToolTip</c>); the call is <c>Set</c> followed by it.</param>
  /// <param name="control">The extended control, or <see cref="RootName"/> for the form.</param>
  /// <param name="value">The new value.</param>
  /// <exception cref="ArgumentException">Unknown provider or control, the form as provider, or an invalid property name.</exception>
  public void SetExtenderProperty(string provider, string property, string control, DesignValue value) {
    ArgumentNullException.ThrowIfNull(value);
    this.ThrowIfUnknownExtender(provider, property, control);

    if (this.FindExtender(provider, property, control) is { } existing) {
      if (existing.Value == value)
        return;

      existing.Value = value;
      if (existing.ValueNode is { } node) {
        existing.Edits.Clear();
        if (node.ToString() != value.Code)
          existing.Edits.Add((node.Span, value.Code));
      }

      return;
    }

    this.EnsureSeeded();
    DesignStatement statement = null!;
    statement = new(DesignStatementKind.Extender, provider, property) {
      Arguments = [control],
      Value = value,
      Renderer = () => $"{this.Ref(provider)}.Set{property}({this.ExtendeeRef(control)}, {statement.Value!.Code});",
    };
    this.InsertInBlock(control, statement);
  }

  /// <summary>Removes an extender property's calls, so the control goes back to the provider's default.</summary>
  /// <returns>Whether a call was removed.</returns>
  public bool RemoveExtenderProperty(string provider, string property, string control) {
    this.ThrowIfUnknownExtender(provider, property, control);
    var removed = false;
    foreach (var s in this.LiveStatements.Where(s => IsExtender(s, provider, property, control)).ToList()) {
      this.Remove(s);
      removed = true;
    }

    return removed;
  }

  private DesignStatement? FindExtender(string provider, string property, string control)
    => this.LiveStatements.LastOrDefault(s => IsExtender(s, provider, property, control));

  private static bool IsExtender(DesignStatement s, string provider, string property, string control)
    => s is { Kind: DesignStatementKind.Extender } && s.Target == provider && s.Member == property && s.Arguments[0] == control;

  private void ThrowIfUnknownExtender(string provider, string property, string control) {
    this.ThrowIfUnknown(provider, nameof(provider));
    this.ThrowIfUnknown(control, nameof(control));
    if (provider == RootName)
      throw new ArgumentException("The form provides no extender properties.", nameof(provider));
    CodeNames.ThrowIfInvalid(property, nameof(property));
  }

  /// <summary>The extended control as an argument: <c>this</c> for the form, else its field.</summary>
  private string ExtendeeRef(string control) => control == RootName ? "this" : this.Ref(control);

  /// <summary>
  /// <c>provider.SetX(control, value)</c> where the provider's type declares the extender property <c>X</c>, the control
  /// is a component or <c>this</c> and the value is of the readable subset; otherwise <see langword="null"/>.
  /// </summary>
  private DesignStatement? ClassifyExtender(StatementSyntax statement, string provider, string method,
      Microsoft.CodeAnalysis.SeparatedSyntaxList<ArgumentSyntax> arguments, HashSet<string> components) {
    if (arguments is not [{ NameColon: null, RefKindKeyword.RawKind: 0 } extended, { NameColon: null, RefKindKeyword.RawKind: 0 } value]
        || _components.GetValueOrDefault(provider) is not { } component
        || _extenderOf(component.TypeName, method) is not { } property)
      return null;

    var control = extended.Expression is ThisExpressionSyntax ? RootName : ComponentName(extended.Expression, components);
    if (control is null || control == provider || DesignValue.Classify(value.Expression, new(components.Contains, _isEnumType, this.Constants)) is not { } classified)
      return null;

    return new(DesignStatementKind.Extender, provider, property) {
      Original = statement, Arguments = [control], Value = classified, ValueNode = value.Expression,
    };
  }

  /// <summary>The extender property a toolkit type's method writes (<c>ToolTip</c> for <c>ToolTip.SetToolTip</c>), or <see langword="null"/>.</summary>
  internal static string? ToolkitExtender(string typeName, string method) {
    var catalog = ToolkitCatalog.Catalog;
    var dot = typeName.LastIndexOf('.');
    var type = catalog.Find(typeName) ?? (dot < 0 ? null : catalog.Find(typeName[(dot + 1)..]));
    if (type is null)
      return null;

    foreach (var extender in type.Extenders)
      if (extender.SetMethod == method)
        return extender.Name;

    return null;
  }
}
