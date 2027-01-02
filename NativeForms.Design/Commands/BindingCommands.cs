using System.Text.Json.Nodes;
using Hawkynt.NativeForms.ComponentModel;
using static Hawkynt.NativeForms.Design.DesignerSchema;

namespace Hawkynt.NativeForms.Design;

/// <summary>The binding commands (#220): add, edit and remove a <c>Bind</c> statement as one undo step.</summary>
internal static partial class BuiltinCommands {
  private static readonly string[] _Modes = [.. Enum.GetNames<BindingMode>()];

  private static DesignerSchemaProperty[] BindingArguments(bool required) => [
    required ? Required("source", String("The member of the form that holds the view model (ViewModel).")) : Optional("source", String("The member of the form that holds the view model.")),
    required ? Required("path", String("The view-model property path (Name, Address.City).")) : Optional("path", String("The view-model property path.")),
    Optional("mode", String("The flow direction. Default: OneWay.", _Modes)),
    Optional("sourceType", String("The view model's type, for nameof(PersonViewModel.Name); empty for a string literal.")),
    Optional("event", String("The control's change event for TwoWay and OneWayToSource; empty for <property>Changed.")),
    Optional("converter", String("A method of the form that converts the source value; empty for none.")),
    Optional("convertBack", String("A method of the form that converts an edited value back; empty for none.")),
    Optional("defaultValue", String("Code used when reading the source throws; empty for none.")),
    Optional("nullReplacement", String("Code used when the source value is null; empty for none.")),
  ];

  private static DesignerCommand BindingAdd() => new(
    "binding.add",
    "Add binding",
    "Binds a property of a component to a view-model property: one Bind statement in InitializeComponent against a member of the form that the code-behind declares.",
    Object("The bound property and its source.", [
      Required("component", String("The component's name; this for the form.")),
      Required("property", String("The control property (Text).")),
      .. BindingArguments(required: true)]),
    _NoResult,
    static (c, a) => {
      var name = Component(c, a, "component", allowRoot: true);
      var property = BoundProperty(c, a, name, "property");
      var binding = ReadBinding(a, new(name, property, "", ""));
      if (c.History.Document.FindBinding(name, property) is not null)
        throw a.Error("property", $"'{name}.{property}' is bound already.");

      return DesignerCommandPlan.Edit(c.History, "Bind " + property, d => d.AddBinding(binding));
    });

  private static DesignerCommand BindingEdit() => new(
    "binding.edit",
    "Edit binding",
    "Changes a binding of a component; arguments that are not given keep their value, an empty string clears an optional one.",
    Object("The binding and what changes.", [
      Required("component", String("The component's name; this for the form.")),
      Required("property", String("The bound property.")),
      Optional("newProperty", String("Another property of the component to bind instead.")),
      .. BindingArguments(required: false)]),
    _NoResult,
    static (c, a) => {
      var name = Component(c, a, "component", allowRoot: true);
      var property = a.String("property");
      var existing = c.History.Document.FindBinding(name, property) ?? throw a.Error("property", $"'{name}.{property}' is not bound.");
      var target = a.Has("newProperty") ? BoundProperty(c, a, name, "newProperty") : property;
      var binding = ReadBinding(a, existing with { TargetProperty = target });
      if (target != property && c.History.Document.FindBinding(name, target) is not null)
        throw a.Error("newProperty", $"'{name}.{target}' is bound already.");

      return DesignerCommandPlan.Edit(c.History, "Edit binding of " + property, d => d.SetBinding(name, property, binding));
    });

  private static DesignerCommand BindingRemove() => new(
    "binding.remove",
    "Remove binding",
    "Removes the Bind statement of a component's property.",
    Object("The bound property.",
      Required("component", String("The component's name; this for the form.")),
      Required("property", String("The bound property."))),
    _NoResult,
    static (c, a) => {
      var name = Component(c, a, "component", allowRoot: true);
      var property = a.String("property");
      if (c.History.Document.FindBinding(name, property) is null)
        throw a.Error("property", $"'{name}.{property}' is not bound.");

      return DesignerCommandPlan.Edit(c.History, "Unbind " + property, d => d.RemoveBinding(name, property));
    });

  private static string BoundProperty(DesignerCommands c, DesignerCommandArguments a, string name, string field) {
    var property = a.String(field);
    if (DesignHandlers.TypeOf(c.History.Document, c.Catalog, name) is { } type && type.FindProperty(property) is null)
      throw a.Error(field, $"'{name}' has no property '{property}'.");

    return property;
  }

  /// <summary>Overlays the given arguments on a binding and checks the result.</summary>
  private static DesignBinding ReadBinding(DesignerCommandArguments a, DesignBinding start) {
    static string? Optional(string? value) => string.IsNullOrEmpty(value) ? null : value;

    var binding = start with {
      Source = a.OptionalString("source") ?? start.Source,
      SourcePath = a.OptionalString("path") ?? start.SourcePath,
      Mode = a.OptionalString("mode") is { } mode ? Enum.Parse<BindingMode>(mode) : start.Mode,
      SourceType = a.Has("sourceType") ? Optional(a.OptionalString("sourceType")) : start.SourceType,
      TargetChangedEvent = a.Has("event") ? Optional(a.OptionalString("event")) : start.TargetChangedEvent,
      Converter = a.Has("converter") ? Optional(a.OptionalString("converter")) : start.Converter,
      ConvertBack = a.Has("convertBack") ? Optional(a.OptionalString("convertBack")) : start.ConvertBack,
      DefaultValue = a.Has("defaultValue") ? Optional(a.OptionalString("defaultValue")) : start.DefaultValue,
      NullReplacement = a.Has("nullReplacement") ? Optional(a.OptionalString("nullReplacement")) : start.NullReplacement,
    };

    try {
      binding.Validate();
    } catch (ArgumentException e) {
      var field = e.ParamName switch {
        nameof(DesignBinding.Source) => "source",
        nameof(DesignBinding.SourcePath) => "path",
        nameof(DesignBinding.SourceType) => "sourceType",
        nameof(DesignBinding.TargetChangedEvent) => "event",
        nameof(DesignBinding.Converter) => "converter",
        nameof(DesignBinding.ConvertBack) => "convertBack",
        nameof(DesignBinding.DefaultValue) => "defaultValue",
        nameof(DesignBinding.NullReplacement) => "nullReplacement",
        _ => "property",
      };
      throw a.Error(field, e.Message, e);
    }

    return binding;
  }
}
