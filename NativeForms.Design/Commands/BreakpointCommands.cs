using System.Text.Json.Nodes;
using static Hawkynt.NativeForms.Design.DesignerSchema;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// The breakpoint commands (#265): add, edit and remove breakpoints, choose the one being designed, and
/// reset a property's override. While a breakpoint is active, <c>property.set</c> writes an override for it
/// instead of the base value, and <c>property.reset</c> removes that override.
/// </summary>
internal static partial class BuiltinCommands {
  private static readonly string[] _Orientations = ["Any", "Landscape", "Portrait"];

  private static DesignerCommand BreakpointAdd() => new(
    "breakpoint.add",
    "Add breakpoint",
    "Adds a responsive breakpoint: a named minimum client width (logical pixels) at which the form switches layout, optionally needing a DPI scale or an orientation.",
    Object("The breakpoint.",
      Required("name", String("The breakpoint's name (Narrow, Wide).")),
      Required("minWidth", Integer("The smallest client width at which it applies.", 0)),
      Optional("minDpiScale", Number("The smallest DPI scale it needs; 0 for any.", 0)),
      Optional("orientation", String("The orientation it needs.", _Orientations))),
    _NoResult,
    static (c, a) => {
      var breakpoint = new DesignBreakpoint(a.String("name"), a.Int("minWidth"), a.OptionalNumber("minDpiScale") ?? 0, Orientation(a.OptionalString("orientation")));
      ValidateBreakpoint(a, breakpoint, "name");
      if (c.History.Document.FindBreakpoint(breakpoint.Name) is not null)
        throw a.Error("name", $"a breakpoint '{breakpoint.Name}' exists already");

      return DesignerCommandPlan.Edit(c.History, "Add breakpoint " + breakpoint.Name, d => d.AddBreakpoint(breakpoint));
    });

  private static DesignerCommand BreakpointEdit() => new(
    "breakpoint.edit",
    "Edit breakpoint",
    "Changes a breakpoint; arguments that are not given keep their value. A new name carries the breakpoint's overrides along.",
    Object("The breakpoint and what changes.",
      Required("name", String("The breakpoint's name.")),
      Optional("newName", String("The new name.")),
      Optional("minWidth", Integer("The smallest client width at which it applies.", 0)),
      Optional("minDpiScale", Number("The smallest DPI scale it needs; 0 for any.", 0)),
      Optional("orientation", String("The orientation it needs.", _Orientations))),
    _NoResult,
    static (c, a) => {
      var name = a.String("name");
      var existing = c.History.Document.FindBreakpoint(name) ?? throw a.Error("name", $"there is no breakpoint '{name}'");
      var breakpoint = new DesignBreakpoint(
        a.OptionalString("newName") ?? existing.Name,
        a.OptionalInt("minWidth") ?? existing.MinWidth,
        a.OptionalNumber("minDpiScale") ?? existing.MinDpiScale,
        a.Has("orientation") ? Orientation(a.OptionalString("orientation")) : existing.Orientation);
      ValidateBreakpoint(a, breakpoint, "newName");
      if (breakpoint.Name != name && c.History.Document.FindBreakpoint(breakpoint.Name) is not null)
        throw a.Error("newName", $"a breakpoint '{breakpoint.Name}' exists already");

      var plan = DesignerCommandPlan.Edit(c.History, "Edit breakpoint " + name, d => d.SetBreakpoint(name, breakpoint));
      return c.ActiveBreakpoint == name && breakpoint.Name != name ? plan.Then(() => c.ActiveBreakpoint = breakpoint.Name) : plan;
    });

  private static DesignerCommand BreakpointRemove() => new(
    "breakpoint.remove",
    "Remove breakpoint",
    "Removes a breakpoint and every property override under it.",
    Object("The breakpoint.", Required("name", String("The breakpoint's name."))),
    _NoResult,
    static (c, a) => {
      var name = a.String("name");
      if (c.History.Document.FindBreakpoint(name) is null)
        throw a.Error("name", $"there is no breakpoint '{name}'");

      var plan = DesignerCommandPlan.Edit(c.History, "Remove breakpoint " + name, d => d.RemoveBreakpoint(name));
      return c.ActiveBreakpoint == name ? plan.Then(() => c.ActiveBreakpoint = null) : plan;
    });

  private static DesignerCommand BreakpointActivate() => new(
    "breakpoint.activate",
    "Design breakpoint",
    "Chooses the breakpoint being designed: while one is active, property.set writes an override for it and the base value stays; an empty name designs the base values again. Changes no file.",
    Object("The breakpoint.", Required("name", String("The breakpoint's name; empty for the base values."))),
    Object("The active breakpoint.", Required("active", String("The breakpoint now designed; empty for the base values."))),
    static (c, a) => {
      var name = a.String("name");
      if (name.Length > 0 && c.History.Document.FindBreakpoint(name) is null)
        throw a.Error("name", $"there is no breakpoint '{name}'");

      return DesignerCommandPlan.Query(c.History, name.Length == 0 ? "Design base values" : "Design " + name, () => c.ActiveBreakpoint = name.Length == 0 ? null : name)
        .Returning(() => new() { ["active"] = name });
    });

  private static string? Orientation(string? text) => text is null or "Any" ? null : text;

  private static void ValidateBreakpoint(DesignerCommandArguments a, DesignBreakpoint breakpoint, string field) {
    try {
      breakpoint.Validate();
    } catch (ArgumentException e) {
      throw a.Error(e.ParamName switch {
        nameof(DesignBreakpoint.MinWidth) => "minWidth",
        nameof(DesignBreakpoint.MinDpiScale) => "minDpiScale",
        nameof(DesignBreakpoint.Orientation) => "orientation",
        _ => field,
      }, e.Message, e);
    }
  }
}
