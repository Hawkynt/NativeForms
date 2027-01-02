using System.Drawing;
using System.Globalization;
using System.Text.Json.Nodes;
using Hawkynt.NativeForms.ComponentModel;
using static Hawkynt.NativeForms.Design.DesignerSchema;

namespace Hawkynt.NativeForms.Design;

/// <summary>The commands every <see cref="DesignerCommands"/> starts with: the operations of the surface, the property grid, the events tab, the outline, save, undo and render.</summary>
internal static partial class BuiltinCommands {
  private static readonly JsonObject _NoResult = Object("Nothing.");

  public static IEnumerable<DesignerCommand> Create() => [
    ComponentAdd(),
    ComponentRemove(),
    ComponentMove(),
    ComponentResize(),
    ComponentReparent(),
    ComponentRename(),
    PropertySet(),
    PropertyReset(),
    ExtenderSet(),
    ExtenderReset(),
    EventWire(),
    HandlerCreate(),
    BindingAdd(),
    BindingEdit(),
    BindingRemove(),
    BreakpointAdd(),
    BreakpointEdit(),
    BreakpointRemove(),
    BreakpointActivate(),
    CodeRelocate(),
    HistoryStep(undo: true),
    HistoryStep(undo: false),
    FormRender(),
  ];

  #region Components

  private static DesignerCommand ComponentAdd() => new(
    "component.add",
    "Add component",
    "Adds a component of a catalogued type. A control goes into a container (the form by default) at a location in its client area, with the given size, else its type's own, else 75×23; a non-visual component goes to the tray. The name is the next free button1, button2… unless one is given. The new component is selected.",
    Object("The component to add.",
      Required("type", String("The catalogued type, simple or full name (Button).")),
      Optional("name", String("The field name; default: the next free one for the type.")),
      Optional("parent", String("The container for a control: this (the form), a panel or a group box. Default: this.")),
      Optional("x", Integer("Left edge in the container's client area. Default: 0.")),
      Optional("y", Integer("Top edge in the container's client area. Default: 0.")),
      Optional("width", Integer("Width in pixels. Default: the type's own.", 1)),
      Optional("height", Integer("Height in pixels. Default: the type's own.", 1))),
    Object("The new component.", Required("name", String("The new component's name."))),
    static (c, a) => {
      var typeName = a.String("type");
      var type = DesignScene.Resolve(c.Catalog, typeName) ?? throw a.Error("type", $"'{typeName}' is not a type the catalog knows.");
      var document = c.History.Document;
      string name;
      if (a.OptionalString("name") is { } given) {
        if (!CodeNames.IsValid(given))
          throw a.Error("name", $"'{given}' is not a valid name.");
        if (document.IsNameInUse(given) || DesignHandlers.TakenNames(c.History).Contains(given))
          throw a.Error("name", $"'{given}' is already in use.");

        name = given;
      } else
        name = DesignNames.Unique(document, type.Name);

      // The designer file imports the toolkit's namespace only, so a type of another namespace (the chart
      // package's, another library's) goes in with its namespace.
      var written = type.FullName == "Hawkynt.NativeForms." + type.Name ? type.Name : type.FullName;
      DesignerCommandPlan plan;
      if (type.CreateInstance() is Control control) {
        var parent = a.OptionalString("parent") ?? DesignDocument.RootName;
        if (document.FindComponent(parent) is null || !c.Scene.IsContainer(parent))
          throw a.Error("parent", $"'{parent}' is not a container on the form.");

        var location = new Point(a.OptionalInt("x") ?? 0, a.OptionalInt("y") ?? 0);
        var own = control.Size.Width > 0 && control.Size.Height > 0 ? control.Size : DesignSurface.DropSize;
        var size = new Size(a.OptionalInt("width") ?? own.Width, a.OptionalInt("height") ?? own.Height);
        plan = DesignerCommandPlan.Edit(c.History, "Add " + name, d => {
          d.AddComponent(name, written, parent);
          d.SetProperty(name, "Location", DesignValue.Point(location.X, location.Y));
          d.SetProperty(name, "Name", DesignValue.String(name));
          d.SetProperty(name, "Size", DesignValue.Size(size.Width, size.Height));
        });
      } else {
        if (a.Has("parent"))
          throw a.Error("parent", $"'{type.Name}' is not a control; it goes to the component tray.");

        plan = DesignerCommandPlan.Edit(c.History, "Add " + name, d => d.AddComponent(name, written, null));
      }

      return plan.Returning(() => new() { ["name"] = name }).Then(() => c.Selection?.Set(name));
    });

  private static DesignerCommand ComponentRemove() => new(
    "component.remove",
    "Delete",
    "Removes components (never the form) with their children, their properties, events and fields.",
    Object("The components to remove.", Required("components", Array("The components' names.", String("A component's name."), 1))),
    _NoResult,
    static (c, a) => {
      var names = Components(c, a, "components", allowRoot: false);
      return DesignerCommandPlan.Edit(c.History, "Delete", d => {
        foreach (var name in names)
          d.RemoveComponent(name);
      });
    });

  private static DesignerCommand ComponentMove() => new(
    "component.move",
    "Move",
    "Sets the location of controls in their containers' client areas, as one step.",
    Object("Where each control goes.", Required("moves", Array("One entry per control.", Object("A control and its new location.",
      Required("component", String("The control's name.")),
      Required("x", Integer("The new left edge.")),
      Required("y", Integer("The new top edge."))), 1))),
    _NoResult,
    static (c, a) => {
      List<(string Name, Point Location)> moves = [];
      foreach (var m in a.Objects("moves"))
        moves.Add((Component(c, m, "component", allowRoot: false), new(m.Int("x"), m.Int("y"))));

      return DesignerCommandPlan.Edit(c.History, "Move", d => {
        foreach (var (name, location) in moves)
          d.SetProperty(name, "Location", DesignValue.Point(location.X, location.Y));
      });
    });

  private static DesignerCommand ComponentResize() => new(
    "component.resize",
    "Resize",
    "Sets the bounds of controls, as one step: the location when x and y are given, the size when width and height are. The form takes only a size, written as ClientSize (or Size when its file sizes it that way).",
    Object("The new bounds of each control.", Required("changes", Array("One entry per control.", Object("A control and its new bounds.",
      Required("component", String("The control's name; this for the form.")),
      Optional("x", Integer("The new left edge; with y.")),
      Optional("y", Integer("The new top edge; with x.")),
      Optional("width", Integer("The new width; with height.", 1)),
      Optional("height", Integer("The new height; with width.", 1))), 1))),
    _NoResult,
    static (c, a) => {
      List<(string Name, Point? Location, Size? Size)> changes = [];
      foreach (var ch in a.Objects("changes")) {
        var name = Component(c, ch, "component", allowRoot: true);
        if (ch.Has("x") != ch.Has("y"))
          throw ch.Error(ch.Has("x") ? "y" : "x", "is required with " + (ch.Has("x") ? "x" : "y"));
        if (ch.Has("width") != ch.Has("height"))
          throw ch.Error(ch.Has("width") ? "height" : "width", "is required with " + (ch.Has("width") ? "width" : "height"));
        if (name == DesignDocument.RootName && ch.Has("x"))
          throw ch.Error("x", "the form has no location");

        changes.Add((name, ch.Has("x") ? new Point(ch.Int("x"), ch.Int("y")) : null, ch.Has("width") ? new Size(ch.Int("width"), ch.Int("height")) : null));
      }

      return DesignerCommandPlan.Edit(c.History, "Resize", d => {
        foreach (var (name, location, size) in changes) {
          if (location is { } l)
            d.SetProperty(name, "Location", DesignValue.Point(l.X, l.Y));
          if (size is { } s)
            d.SetProperty(name, name == DesignDocument.RootName ? DesignSurface.RootSizeProperty(d) : "Size", DesignValue.Size(s.Width, s.Height));
        }
      });
    });

  private static DesignerCommand ComponentReparent() => new(
    "component.reparent",
    "Move into",
    "Moves a control into another container (the form, a panel or a group box), keeping its location; not into itself or a descendant. The control is selected.",
    Object("The control and its new container.",
      Required("component", String("The control's name.")),
      Required("parent", String("The new container; this for the form."))),
    _NoResult,
    static (c, a) => {
      var name = Component(c, a, "component", allowRoot: false);
      var parent = Component(c, a, "parent", allowRoot: true);
      if (!DesignOutline.CanReparentIn(c.History.Document, c.Scene, name, parent))
        throw a.Error("parent", $"'{name}' cannot be moved into '{parent}'.");

      return DesignerCommandPlan.Edit(c.History, "Move " + name, d => d.SetParent(name, parent)).Then(() => c.Selection?.Set(name));
    });

  private static DesignerCommand ComponentRename() => new(
    "component.rename",
    "Rename",
    "Renames a component: its field, every use in InitializeComponent (banner and Name value included) and its uses inside the designed type in the code-behind (semantically, across the project, when a renamer is set). Handler names stay. The component is selected.",
    Object("The component and its new name.",
      Required("component", String("The component's name.")),
      Required("name", String("The new name: a valid identifier not yet in use."))),
    _NoResult,
    static (c, a) => {
      var old = Component(c, a, "component", allowRoot: false);
      var newName = a.String("name");
      var history = c.History;
      if (history.Document.FindComponent(old) is { IsInherited: true })
        throw a.Error("component", $"'{old}' is inherited from {history.Document.BaseDesign?.Header.Name}; rename it there.");
      if (newName == old)
        return DesignerCommandPlan.Replace(history, "Rename " + old, history.Text, history.CodeBehind);
      if (!CodeNames.IsValid(newName))
        throw a.Error("name", $"'{newName}' is not a valid name.");

      var header = history.Document.Header;
      if (history.Document.IsNameInUse(newName) || CodeBehind.MemberNames(history.CodeBehind, header).Contains(newName) || newName == header.Name)
        throw a.Error("name", $"'{newName}' is already in use.");

      string designer;
      string? code;
      if (c.Renamer?.Rename(history.Text, history.CodeBehind, old, newName) is { } semantic) {
        if (!semantic.Succeeded)
          throw a.Error("name", semantic.Conflicts[0]);

        // Roslyn's code-behind; the designer file the designer's way, banner comments and Name value included.
        designer = CodeBehind.Rename(history.Text, header, old, newName, designerExtras: true);
        code = history.CodeBehind is null ? null : semantic.Files.GetValueOrDefault(c.Renamer.CodeFile, history.CodeBehind);
      } else {
        designer = CodeBehind.Rename(history.Text, header, old, newName, designerExtras: true);
        code = history.CodeBehind is { } behind ? CodeBehind.Rename(behind, header, old, newName) : null;
      }

      return DesignerCommandPlan.Replace(history, "Rename " + old, designer, code).Then(() => c.Selection?.Set(newName));
    });

  #endregion

  #region Properties

  private static readonly DesignerSchemaProperty[] _Targets = [
    Optional("component", String("The component's name; this for the form.")),
    Optional("components", Array("Several components' names, set together as one step.", String("A component's name."), 1)),
  ];

  private static DesignerCommand PropertySet() => new(
    "property.set",
    "Set property",
    "Sets a property of one or more components from its text as typed in the property grid (True, Fill, Top, Left, 10, 20, #FF0000). A value equal to the type's default removes the assignment. While a breakpoint is designed (breakpoint.activate), the value is written as that breakpoint's override and the base value stays. A value equal to the one a named constant of the project gives keeps the constant; another value replaces it on these components only. A property written by code the designer cannot model is refused.",
    Object("The components, the property and the value.", [.. _Targets,
      Required("property", String("The property name (Text).")),
      Required("value", Scalar("The value as typed in the grid."))]),
    _NoResult,
    static (c, a) => {
      var property = a.String("property");
      var text = a.Text("value")!;
      var targets = Targets(c, a, property);
      var info = targets[0].Property;
      if (!DesignPropertyText.IsEditable(info.PropertyType))
        throw a.Error("property", $"'{property}' cannot be edited here.");

      object? value;
      try {
        value = DesignPropertyText.Parse(text, info.PropertyType);
      } catch (FormatException e) {
        throw a.Error("value", e.Message, e);
      }

      // While a breakpoint is designed, the value becomes its override and the base value stays.
      if (c.ActiveBreakpoint is { } breakpoint && c.History.Document.FindBreakpoint(breakpoint) is not null)
        return DesignerCommandPlan.Edit(c.History, $"Set {property} at {breakpoint}", d => {
          foreach (var (name, _, _) in targets)
            d.SetBreakpointOverride(breakpoint, name, property, DesignPropertyText.ToCode(value));
        });

      return DesignerCommandPlan.Edit(c.History, "Set " + property, d => {
        foreach (var (name, type, p) in targets)
          if (d.FindComponent(name)?.Properties.FirstOrDefault(s => s.Name == property)?.Value is { Kind: DesignValueKind.Constant } constant
              && DesignValueConverter.TryConvert(constant, p.PropertyType, null, out var current) && DesignPropertyText.Format(current) == DesignPropertyText.Format(value)) {
            // It has the value already, and the constant stays the one place to change it.
          } else if (Equals(value, type.GetDefaultValue(p)))
            d.RemoveProperty(name, property);
          else
            d.SetProperty(name, property, DesignPropertyText.ToCode(value));
      });
    });

  private static DesignerCommand PropertyReset() => new(
    "property.reset",
    "Reset property",
    "Puts a property of one or more components back to its default by removing its assignment; while a breakpoint is designed (breakpoint.activate), removes that breakpoint's override instead.",
    Object("The components and the property.", [.. _Targets, Required("property", String("The property name."))]),
    _NoResult,
    static (c, a) => {
      var property = a.String("property");
      var targets = Targets(c, a, property);
      if (c.ActiveBreakpoint is { } breakpoint && c.History.Document.FindBreakpoint(breakpoint) is not null)
        return DesignerCommandPlan.Edit(c.History, $"Reset {property} at {breakpoint}", d => {
          foreach (var (name, _, _) in targets)
            d.RemoveBreakpointOverride(breakpoint, name, property);
        });

      return DesignerCommandPlan.Edit(c.History, "Reset " + property, d => {
        foreach (var (name, _, _) in targets)
          d.RemoveProperty(name, property);
      });
    });

  private static List<(string Name, DesignerTypeInfo Type, DesignerPropertyInfo Property)> Targets(DesignerCommands c, DesignerCommandArguments a, string property) {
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

    List<(string, DesignerTypeInfo, DesignerPropertyInfo)> targets = [];
    foreach (var name in names) {
      var type = DesignHandlers.TypeOf(c.History.Document, c.Catalog, name) ?? throw a.Error(field, $"'{name}' is of a type the catalog does not know.");
      var info = type.FindProperty(property) ?? throw a.Error("property", $"'{name}' has no property '{property}'.");
      targets.Add((name, type, info));
    }

    return targets;
  }

  #endregion

  #region Events

  private static DesignerCommand EventWire() => new(
    "event.wire",
    "Wire event",
    "Wires an event of a component to a method, replacing what was wired. A method that does not exist yet gets its stub in the code-behind; an existing one must take (object sender, TArgs e). An empty handler unwires the event.",
    Object("The component, the event and the method.",
      Required("component", String("The component's name; this for the form.")),
      Required("event", String("The event (Click).")),
      Required("handler", String("The method's name; empty to unwire."))),
    _NoResult,
    static (c, a) => {
      var name = Component(c, a, "component", allowRoot: true);
      var info = EventOf(c, a, name, a.String("event"));
      return WirePlan(c, a, name, info, a.String("handler"));
    });

  private static DesignerCommand HandlerCreate() => new(
    "handler.create",
    "Create handler",
    "What a double-click on a component or an event row does: returns the method wired to the event, or creates the default one (button1_Click) with its stub in the code-behind and its wiring.",
    Object("The component and the event.",
      Required("component", String("The component's name; this for the form.")),
      Optional("event", String("The event; default: the type's default event (Click, Load, TextChanged…)."))),
    Object("The handler.",
      Optional("handler", String("The method to show, absent when the component has no events.")),
      Required("created", Boolean("Whether a new stub was written."))),
    static (c, a) => {
      var name = Component(c, a, "component", allowRoot: true);
      var type = DesignHandlers.TypeOf(c.History.Document, c.Catalog, name) ?? throw a.Error("component", $"'{name}' is of a type the catalog does not know.");
      var eventName = a.OptionalString("event") ?? DesignInspector.DefaultEvent(type);
      if (eventName is null)
        return DesignerCommandPlan.Query(c.History, "Create handler", static () => { }).Returning(static () => new() { ["created"] = false });

      var info = EventOf(c, a, name, eventName);
      if (c.History.Document.FindComponent(name)!.Events.FirstOrDefault(e => e.Name == eventName)?.Handler is { } existing)
        return DesignerCommandPlan.Query(c.History, "Handle " + eventName, static () => { }).Returning(() => new() { ["handler"] = existing, ["created"] = false }, () => existing);

      var method = DesignHandlers.SuggestName(c.History.Document, name, info, DesignHandlers.AllMethods(c.History), DesignHandlers.TakenNames(c.History));
      return WirePlan(c, a, name, info, method).Returning(() => new() { ["handler"] = method, ["created"] = true }, () => method);
    });

  private static DesignerEventInfo EventOf(DesignerCommands c, DesignerCommandArguments a, string name, string eventName)
    => DesignHandlers.TypeOf(c.History.Document, c.Catalog, name)?.FindEvent(eventName) ?? throw a.Error("event", $"'{name}' has no event '{eventName}'.");

  private static DesignerCommandPlan WirePlan(DesignerCommands c, DesignerCommandArguments a, string name, DesignerEventInfo info, string method) {
    var history = c.History;
    var eventName = info.Name;
    var wired = history.Document.FindComponent(name)!.Events.Where(e => e.Name == eventName).Select(e => e.Handler).ToList();
    if (method.Length == 0)
      return DesignerCommandPlan.Edit(history, "Remove handler", d => {
        foreach (var handler in wired)
          d.RemoveEventHandler(name, eventName, handler);
      });

    if (!CodeNames.IsValid(method))
      throw a.Error("handler", $"'{method}' is not a valid name.");

    var methods = DesignHandlers.AllMethods(history);
    var exists = methods.Any(m => m.Name == method);
    if (exists && !methods.Any(m => m.Name == method && m.IsCompatibleWith(info.ArgumentsTypeName)) || !exists && DesignHandlers.TakenNames(history).Contains(method))
      throw a.Error("handler", $"'{method}' cannot handle {eventName}: it needs (object sender, {CodeBehind.SimpleTypeName(info.ArgumentsTypeName)} e).");

    var header = history.Document.Header;
    var rootType = history.Document.RootType;
    var newLine = history.Text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
    var style = c.CodeStyle;
    return DesignerCommandPlan.Edit(history, "Handle " + eventName, (d, code) => {
      foreach (var handler in wired.Where(h => h != method))
        d.RemoveEventHandler(name, eventName, handler);

      d.AddEventHandler(name, eventName, method);
      return exists ? code : CodeBehind.AddHandler(code, header, rootType, method, info.ArgumentsTypeName, newLine, style);
    });
  }

  #endregion

  #region Files, history, rendering

  private static DesignerCommand CodeRelocate() => new(
    "code.relocate",
    "Move code to the code-behind",
    "What a save does first: moves what is not UI initialization (foreign members, a customized Dispose, foreign statements) out of the .Designer.cs into the code-behind. Nothing is recorded when nothing moves.",
    Object("No arguments."),
    Object("The report.",
      Required("moved", Boolean("Whether anything moved.")),
      Required("summary", String("What moved where and what stayed, for a status line."))),
    static (c, _) => {
      DesignRelocationResult? report = null;
      return DesignerCommandPlan.Custom("Move code to the code-behind", () => {
        var preview = c.History.PreviewRelocation();
        return preview.HasMoves ? (preview.DesignerText, preview.CodeBehind) : (c.History.Text, c.History.CodeBehind);
      }, _ => {
        report = c.History.Relocate();
        return report.HasMoves;
      }).Returning(() => new() { ["moved"] = report!.HasMoves, ["summary"] = report.Summary(c.CodeFileName) }, () => report);
    });

  private static DesignerCommand HistoryStep(bool undo) => new(
    undo ? "history.undo" : "history.redo",
    undo ? "Undo" : "Redo",
    undo ? "Reverts the last step, in both files." : "Repeats the last undone step, in both files.",
    Object("No arguments."),
    Object("The step.", Optional("description", String("The step's undo-menu description; absent when there was none."))),
    (c, _) => {
      var history = c.History;
      var description = undo ? history.UndoDescription : history.RedoDescription;
      return DesignerCommandPlan.Custom(
        (undo ? "Undo " : "Redo ") + description,
        () => (undo ? history.UndoTexts : history.RedoTexts) ?? (history.Text, history.CodeBehind),
        _ => undo ? history.Undo() : history.Redo()).Returning(() => description is null ? [] : new() { ["description"] = description });
    });

  private static DesignerCommand FormRender() => new(
    "form.render",
    "Render form",
    "Renders the form's client area with its controls to a PNG through an off-screen bitmap: the platform's when a backend runs, a managed one in a headless host. It can show the form as seen with a colour-vision deficiency or low vision. Changes nothing.",
    Object("How to render.",
      Optional("scale", Number("The zoom factor, 0.25 to 4. Default: 1.", 0.25, 4)),
      Optional("vision", String("Simulates a way of seeing the form. Default: normal.", [.. Enum.GetValues<VisionMode>().Select(VisionSimulation.CommandName)])),
      Optional("severity", Number("The severity of an anomaly, blur or contrast loss, 0 to 1. Default: 0.6.", 0, 1)),
      Optional("file", String("Writes the PNG to this path; otherwise the result carries it as base64."))),
    Object("The picture.",
      Required("width", Integer("Its width in pixels.")),
      Required("height", Integer("Its height in pixels.")),
      Optional("file", String("Where it was written.")),
      Optional("png", String("The PNG as base64, when no file was given."))),
    static (c, a) => {
      var scale = a.OptionalNumber("scale") ?? 1;
      var vision = a.OptionalString("vision") is { } name
        ? Enum.GetValues<VisionMode>().First(m => VisionSimulation.CommandName(m) == name)
        : VisionMode.Normal;
      var severity = a.OptionalNumber("severity") ?? VisionSimulation.DefaultSeverity;
      var file = a.OptionalString("file");
      DesignRendering? picture = null;
      return DesignerCommandPlan.Query(c.History, "Render form", () => {
        picture = VisionSimulation.Apply(DesignRenderer.Render(c.Scene, scale, c.CreateBitmap), vision, severity);
        if (file is not null)
          File.WriteAllBytes(file, picture.Png);
      }).Returning(() => {
        JsonObject result = new() { ["width"] = picture!.Width, ["height"] = picture.Height };
        if (file is not null)
          result["file"] = file;
        else
          result["png"] = Convert.ToBase64String(picture.Png);

        return result;
      }, () => picture!.Png);
    });

  #endregion

  /// <summary>A component argument that must exist (and may have to be other than the form).</summary>
  private static string Component(DesignerCommands c, DesignerCommandArguments a, string field, bool allowRoot) {
    var name = a.String(field);
    return Check(c, name, a.FieldOf(field), allowRoot);
  }

  private static List<string> Components(DesignerCommands c, DesignerCommandArguments a, string field, bool allowRoot) {
    List<string> names = [];
    var list = a.Strings(field);
    for (var i = 0; i < list.Count; ++i)
      names.Add(Check(c, list[i], $"{a.FieldOf(field)}[{i.ToString(CultureInfo.InvariantCulture)}]", allowRoot));

    return names;
  }

  private static string Check(DesignerCommands c, string name, string field, bool allowRoot) {
    if (name == DesignDocument.RootName && !allowRoot)
      throw new DesignerCommandException("the form itself cannot take this command", field);
    if (c.History.Document.FindComponent(name) is null)
      throw new DesignerCommandException($"there is no component '{name}'", field);

    return name;
  }
}
