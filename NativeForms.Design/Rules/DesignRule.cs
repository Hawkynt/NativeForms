using System.Text.Json.Nodes;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms.Design;

/// <summary>How much a <see cref="DesignFinding"/> matters; <see cref="None"/> turns a rule off.</summary>
public enum DesignRuleSeverity {
  /// <summary>The rule does not run (<c>none</c> or <c>silent</c> in <c>.editorconfig</c>).</summary>
  None,

  /// <summary>A hint (<c>suggestion</c> or <c>info</c>).</summary>
  Suggestion,

  /// <summary>Probably wrong (<c>warning</c>).</summary>
  Warning,

  /// <summary>Wrong (<c>error</c>).</summary>
  Error,
}

/// <summary>A fix a finding offers: a designer command (<see cref="DesignerCommands"/>) and its arguments, applied as one undo step.</summary>
/// <param name="Title">What the fix does, for a menu (<c>Move inside the form</c>).</param>
/// <param name="Command">The command's name (<c>component.move</c>).</param>
/// <param name="Arguments">The command's arguments.</param>
public sealed record DesignFix(string Title, string Command, JsonObject Arguments);

/// <summary>What a <see cref="DesignRule"/> reports about one component.</summary>
/// <param name="RuleId">The rule's id (<c>NFD2001</c>).</param>
/// <param name="Severity">The severity the rule set gives it.</param>
/// <param name="Component">The component; <see cref="DesignDocument.RootName"/> for the form.</param>
/// <param name="Property">The property it is about, or <see langword="null"/>.</param>
/// <param name="Message">One sentence for the user.</param>
/// <param name="Fixes">The fixes it offers; may be empty.</param>
public sealed record DesignFinding(string RuleId, DesignRuleSeverity Severity, string Component, string? Property, string Message, IReadOnlyList<DesignFix> Fixes) {
  /// <inheritdoc/>
  public override string ToString() => $"{this.Component}: {this.Severity.ToString().ToLowerInvariant()} {this.RuleId}: {this.Message}";
}

/// <summary>What a rule may look at while it checks: the document, its live scene and the catalog.</summary>
public sealed class DesignRuleContext {
  private readonly Func<DesignScene> _scene;

  internal DesignRuleContext(DesignDocument document, DesignerCatalog catalog, Func<DesignScene> scene) {
    this.Document = document;
    this.Catalog = catalog;
    _scene = scene;
  }

  /// <summary>The design document.</summary>
  public DesignDocument Document { get; }

  /// <summary>The catalog the document is designed with.</summary>
  public DesignerCatalog Catalog { get; }

  /// <summary>The live scene: the form's controls as configured, with their bounds. Built on first use.</summary>
  public DesignScene Scene => _scene();

  /// <summary>The live control of a component, or <see langword="null"/> for a tray component or one the scene does not show.</summary>
  public Control? ControlOf(string component) => component == DesignDocument.RootName ? this.Scene.Root : this.Scene.Find(component);

  /// <summary>A property's value as written in the designer file, or <see langword="null"/> when it is not set.</summary>
  public static DesignValue? ValueOf(DesignComponent component, string property) {
    ArgumentNullException.ThrowIfNull(component);
    return component.Properties.LastOrDefault(p => p.Name == property)?.Value;
  }
}

/// <summary>
/// A designer rule: one check over one component of the design document (accessibility, clipping, low
/// resources, tab order…), optionally with fixes. <see cref="DesignRuleEngine"/> runs the rules after
/// every edit, only for the components an edit touched.
/// </summary>
public abstract class DesignRule {
  /// <summary>Describes a rule.</summary>
  /// <param name="id">The stable id (<c>NFD2001</c>), as <c>.editorconfig</c> keys and the docs use it.</param>
  /// <param name="title">A short title.</param>
  /// <param name="category">The category (<c>Accessibility</c>, <c>Layout</c>, <c>Resources</c>…).</param>
  /// <param name="defaultSeverity">The severity without configuration.</param>
  protected DesignRule(string id, string title, string category, DesignRuleSeverity defaultSeverity) {
    ArgumentException.ThrowIfNullOrWhiteSpace(id);
    ArgumentException.ThrowIfNullOrWhiteSpace(title);
    ArgumentException.ThrowIfNullOrWhiteSpace(category);
    this.Id = id;
    this.Title = title;
    this.Category = category;
    this.DefaultSeverity = defaultSeverity;
  }

  /// <summary>The stable id (<c>NFD2001</c>).</summary>
  public string Id { get; }

  /// <summary>A short title.</summary>
  public string Title { get; }

  /// <summary>The category.</summary>
  public string Category { get; }

  /// <summary>The severity without configuration.</summary>
  public DesignRuleSeverity DefaultSeverity { get; }

  /// <summary>
  /// The properties whose change makes the rule re-check a component, or <see langword="null"/> for any
  /// change. A new component, a new type or a new parent always re-checks.
  /// </summary>
  public virtual IReadOnlySet<string>? Properties => null;

  /// <summary>Whether a change of a component's parent or children also re-checks it (a clipping check depends on the parent's size).</summary>
  public virtual bool WatchesRelatives => false;

  /// <summary>Whether a watched change anywhere in the form re-checks every component (a conflict between any two components of the form).</summary>
  public virtual bool WatchesForm => false;

  /// <summary>Whether the rule checks this component at all; by default every component and the form.</summary>
  public virtual bool AppliesTo(DesignComponent component, DesignRuleContext context) => true;

  /// <summary>Checks one component.</summary>
  /// <returns>The findings, made with <see cref="Finding"/>; none when it is fine.</returns>
  public abstract IEnumerable<DesignFinding> Check(DesignComponent component, DesignRuleContext context);

  /// <summary>A finding of this rule at its default severity; the engine applies the configured one.</summary>
  protected DesignFinding Finding(DesignComponent component, string? property, string message, params DesignFix[] fixes) {
    ArgumentNullException.ThrowIfNull(component);
    return new(this.Id, this.DefaultSeverity, component.Name, property, message, fixes);
  }

  /// <inheritdoc/>
  public override string ToString() => $"{this.Id} {this.Title}";
}
