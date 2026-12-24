using Hawkynt.NativeForms.ComponentModel;
using static Hawkynt.NativeForms.Design.DesignerSchema;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// The extender-property commands (#590): the property grid's "<c>ToolTip on toolTip1</c>" rows. A value is written as
/// <c>this.toolTip1.SetToolTip(this.button1, "…");</c> in the control's block; the provider's default removes the call.
/// </summary>
internal static partial class BuiltinCommands {
  private static readonly DesignerSchemaProperty[] _ExtenderArguments = [
    Required("provider", String("The providing component (toolTip1).")),
    Required("property", String("The extender property the provider declares (ToolTip, Error, HelpString).")),
  ];

  private static DesignerCommand ExtenderSet() => new(
    "extender.set",
    "Set extender property",
    "Sets an extender property that a provider component gives one or more controls (ToolTip on toolTip1) from its text as typed in the property grid. The value is written as provider.SetProperty(control, value) in the control's block; a value equal to the provider's default removes the call.",
    Object("The controls, the provider, the property and the value.", [.. _Targets, .. _ExtenderArguments,
      Required("value", Scalar("The value as typed in the grid."))]),
    _NoResult,
    static (c, a) => {
      var (provider, extender, targets) = ExtenderTargets(c, a);
      if (!DesignPropertyText.IsEditable(extender.PropertyType))
        throw a.Error("property", $"'{extender.Name}' cannot be edited here.");

      object? value;
      try {
        value = DesignPropertyText.Parse(a.Text("value")!, extender.PropertyType);
      } catch (FormatException e) {
        throw a.Error("value", e.Message, e);
      }

      var providerType = DesignHandlers.TypeOf(c.History.Document, c.Catalog, provider)!;
      return DesignerCommandPlan.Edit(c.History, $"Set {DesignDocument.ExtenderRowName(extender.Name, provider)}", d => {
        foreach (var (name, type) in targets)
          if (Equals(value ?? string.Empty, providerType.GetExtenderDefault(extender, type) ?? string.Empty))
            d.RemoveExtenderProperty(provider, extender.Name, name);
          else
            d.SetExtenderProperty(provider, extender.Name, name, DesignPropertyText.ToCode(value));
      });
    });

  private static DesignerCommand ExtenderReset() => new(
    "extender.reset",
    "Reset extender property",
    "Puts an extender property of one or more controls back to the provider's default by removing its calls.",
    Object("The controls, the provider and the property.", [.. _Targets, .. _ExtenderArguments]),
    _NoResult,
    static (c, a) => {
      var (provider, extender, targets) = ExtenderTargets(c, a);
      return DesignerCommandPlan.Edit(c.History, $"Reset {DesignDocument.ExtenderRowName(extender.Name, provider)}", d => {
        foreach (var (name, _) in targets)
          d.RemoveExtenderProperty(provider, extender.Name, name);
      });
    });

  private static (string Provider, DesignerExtenderInfo Extender, List<(string Name, DesignerTypeInfo Type)> Targets) ExtenderTargets(DesignerCommands c, DesignerCommandArguments a) {
    var document = c.History.Document;
    var provider = Component(c, a, "provider", allowRoot: false);
    var property = a.String("property");
    var providerType = DesignHandlers.TypeOf(document, c.Catalog, provider) ?? throw a.Error("provider", $"'{provider}' is of a type the catalog does not know.");
    var extender = providerType.FindExtender(property) ?? throw a.Error("property", $"'{provider}' provides no property '{property}'.");

    IReadOnlyList<string> names;
    string field;
    if (a.Has("component")) {
      if (a.Has("components"))
        throw a.Error("components", "give component or components, not both");

      names = [Component(c, a, "component", allowRoot: true)];
      field = "component";
    } else if (a.Has("components")) {
      names = Components(c, a, "components", allowRoot: true);
      field = "components";
    } else
      throw a.Error("component", "is required (or components)");

    List<(string, DesignerTypeInfo)> targets = [];
    foreach (var name in names) {
      var type = DesignHandlers.TypeOf(document, c.Catalog, name) ?? throw a.Error(field, $"'{name}' is of a type the catalog does not know.");
      if (name == provider || !extender.CanExtend(type.Type))
        throw a.Error(field, $"'{provider}' does not extend '{name}' with '{property}'.");

      targets.Add((name, type));
    }

    return (provider, extender, targets);
  }
}
