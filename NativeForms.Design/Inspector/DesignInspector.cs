using System.Runtime.ExceptionServices;
using System.Text.Json.Nodes;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// The property grid and events tab of the designer without their display: the rows for the surface's
/// selection, built from the catalog, and the commands behind them. Every change is one command of the
/// surface's command layer (<c>property.set</c>, <c>component.rename</c>, <c>event.wire</c>…), one step on
/// its <see cref="DesignHistory"/>, so it can be undone and the files keep their exact text.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="PropertyRows"/> shows the properties the selected components have in common (same name and
/// type). A value is shown when every selected component has it, and is empty when they differ. A
/// component's value is the one its <c>.Designer.cs</c> assigns, else the catalog's default. Committing a
/// value equal to a component's default removes the assignment, so the file stays as short as the
/// Windows Forms designer keeps it. A property assigned by code the designer cannot model is read-only.
/// </para>
/// <para>
/// <see cref="EventRows"/> shows the events of a single selected component with the method wired to each.
/// Its drop-down offers the type's compatible methods and the default handler name; picking a method
/// that does not exist yet writes its stub into the code-behind (<see cref="DesignHistory.CodeBehind"/>).
/// </para>
/// </remarks>
/// <example>
/// <code>
/// var inspector = new DesignInspector(surface);
/// surface.Selection.Set("button1");
/// inspector.SetValue("Text", "Save");        // this.button1.Text = "Save";
/// inspector.Rename("saveButton");            // .Designer.cs and MyForm.cs
/// inspector.CreateDefaultHandler();          // saveButton_Click, stub and wiring
/// </code>
/// </example>
public sealed class DesignInspector {
  /// <summary>The name of the row that renames a component.</summary>
  public const string NameRow = "(Name)";

  /// <summary>The form's row that turns per-culture property values on (#231); see <see cref="DesignLocalization"/>.</summary>
  public const string LocalizableRow = "Localizable";

  /// <summary>The category of <see cref="NameRow"/>.</summary>
  public const string DesignCategory = "Design";

  /// <summary>Events that a type's double-click opens, by preference; the first one the type has wins.</summary>
  private static readonly string[] _DefaultEvents = ["Load", "Tick", "LinkClicked", "CheckedChanged", "SelectedIndexChanged", "ValueChanged", "AfterSelect", "CellContentClick", "Click"];

  private List<PropertyGridRow> _propertyRows = [];
  private List<PropertyGridRow> _eventRows = [];

  /// <summary>Inspects a surface's selection.</summary>
  public DesignInspector(DesignSurface surface) {
    ArgumentNullException.ThrowIfNull(surface);
    this.Surface = surface;
    surface.Selection.Changed += (_, _) => this.Refresh();
    surface.History.Changed += (_, _) => this.Refresh();
    this.Refresh();
  }

  /// <summary>The surface whose selection is inspected.</summary>
  public DesignSurface Surface { get; }

  private DesignHistory History => this.Surface.History;

  private DesignDocument Document => this.Surface.History.Document;

  /// <summary>The property rows for the current selection: <see cref="NameRow"/> first, then the catalog's properties.</summary>
  public IReadOnlyList<PropertyGridRow> PropertyRows => _propertyRows;

  /// <summary>The event rows for a single selected component; empty for none or several.</summary>
  public IReadOnlyList<PropertyGridRow> EventRows => _eventRows;

  /// <summary>Raised after the rows were rebuilt (selection or document changed).</summary>
  public event EventHandler? RowsChanged;

  /// <summary>Why the last command was refused, or <see langword="null"/>.</summary>
  public string? LastError { get; private set; }

  /// <summary>The event a double-click on a component of that type opens, or <see langword="null"/> when it has none.</summary>
  public static string? DefaultEvent(DesignerTypeInfo type) {
    ArgumentNullException.ThrowIfNull(type);
    if (type.DefaultEvent is { } stated && type.FindEvent(stated) is not null)
      return stated;
    if (type.Type.IsAssignableTo(typeof(TextBox)) && type.FindEvent("TextChanged") is not null)
      return "TextChanged";

    foreach (var name in _DefaultEvents)
      if (type.FindEvent(name) is not null)
        return name;

    return type.Events.Count > 0 ? type.Events[0].Name : null;
  }

  #region Properties

  /// <summary>Sets a property on every selected component, as one undo step.</summary>
  /// <param name="property">The property name.</param>
  /// <param name="text">The value as typed in the grid.</param>
  /// <returns>Whether the document changed; a refused command (a property assigned by code the designer
  /// cannot model) returns <see langword="false"/> and says why in <see cref="LastError"/>.</returns>
  /// <exception cref="FormatException">The text is not a value of the property's type.</exception>
  /// <exception cref="ArgumentException">The selection has no such editable property.</exception>
  public bool SetValue(string property, string text) {
    ArgumentNullException.ThrowIfNull(property);
    ArgumentNullException.ThrowIfNull(text);
    return this.Run("property.set", new() { ["components"] = this.SelectedArray(), ["property"] = property, ["value"] = text });
  }

  /// <summary>
  /// Puts a property of every selected component back to its default by removing its assignment, as one undo step;
  /// for an extender row (<c>ToolTip on toolTip1</c>) the provider's call goes.
  /// </summary>
  /// <returns>Whether any assignment was removed.</returns>
  public bool Reset(string property) {
    ArgumentNullException.ThrowIfNull(property);
    if (this.ExtenderRow(property) is var (provider, extender))
      return this.ResetExtender(provider, extender);

    return this.Run("property.reset", new() { ["components"] = this.SelectedArray(), ["property"] = property });
  }

  /// <summary>Whether any selected component assigns the property, so <see cref="Reset"/> would change something.</summary>
  public bool CanReset(string property) {
    ArgumentNullException.ThrowIfNull(property);
    var selected = this.Surface.Selection.Names;
    if (this.ExtenderRow(property) is var (provider, extender))
      return selected.Any(n => this.Document.FindComponent(n)?.ExtenderProperties.Any(p => p.Provider == provider && p.Name == extender) == true);

    return selected.Count > 0
      && selected.Any(n => this.Document.FindComponent(n)?.Properties.Any(p => p.Name == property) == true)
      && !this.IsReadOnly(selected, property);
  }

  /// <summary>
  /// Sets an extender property (the <c>ToolTip on toolTip1</c> row) of every selected control, as one undo step:
  /// <c>this.toolTip1.SetToolTip(this.button1, "…");</c> in each control's block; the provider's default removes the call.
  /// </summary>
  /// <param name="provider">The providing component.</param>
  /// <param name="property">The extender property (<c>ToolTip</c>).</param>
  /// <param name="text">The value as typed in the grid.</param>
  /// <returns>Whether the document changed.</returns>
  /// <exception cref="FormatException">The text is not a value of the property's type.</exception>
  /// <exception cref="ArgumentException">The provider does not give the selection that property.</exception>
  public bool SetExtender(string provider, string property, string text) {
    ArgumentNullException.ThrowIfNull(provider);
    ArgumentNullException.ThrowIfNull(property);
    ArgumentNullException.ThrowIfNull(text);
    return this.Run("extender.set", new() { ["components"] = this.SelectedArray(), ["provider"] = provider, ["property"] = property, ["value"] = text });
  }

  /// <summary>Removes an extender property's calls for every selected control, as one undo step.</summary>
  /// <returns>Whether any call was removed.</returns>
  public bool ResetExtender(string provider, string property) {
    ArgumentNullException.ThrowIfNull(provider);
    ArgumentNullException.ThrowIfNull(property);
    return this.Run("extender.reset", new() { ["components"] = this.SelectedArray(), ["provider"] = provider, ["property"] = property });
  }

  /// <summary>
  /// Renames the selected component: its field, every use in <c>InitializeComponent</c> (banner and
  /// <c>Name</c> value included) and its uses inside the designed type in the code-behind. Handler names
  /// stay. One undo step; the component stays selected.
  /// </summary>
  /// <returns>Whether the name changed.</returns>
  /// <exception cref="InvalidOperationException">Not exactly one component (other than the form) is selected.</exception>
  /// <exception cref="ArgumentException">The name is no valid identifier or is already taken.</exception>
  public bool Rename(string newName) {
    ArgumentNullException.ThrowIfNull(newName);
    var selection = this.Surface.Selection;
    if (selection.Count != 1 || selection.Primary is not { } old || old == DesignDocument.RootName)
      throw new InvalidOperationException("Select one component to rename.");
    return this.Run("component.rename", new() { ["component"] = old, ["name"] = newName });
  }

  #endregion

  #region Events

  /// <summary>The method wired to an event of the selected component, or <see langword="null"/>.</summary>
  public string? HandlerOf(string eventName) {
    ArgumentNullException.ThrowIfNull(eventName);
    return this.Single() is { } name ? this.Document.FindComponent(name)?.Events.FirstOrDefault(e => e.Name == eventName)?.Handler : null;
  }

  /// <summary>The methods of the designed type (both files) that can handle the selected component's event, in file order.</summary>
  public IReadOnlyList<string> CompatibleHandlers(string eventName)
    => DesignHandlers.Compatible(DesignHandlers.AllMethods(this.History), this.EventInfo(eventName));

  /// <summary>
  /// The handler name a double-click would use: <c>button1_Click</c> (the type's name for the form), reused
  /// when a compatible method of that name exists, else numbered (<c>button1_Click_1</c>) past any member
  /// of that name.
  /// </summary>
  public string DefaultHandlerName(string eventName)
    => DesignHandlers.SuggestName(this.Document, this.Single()!, this.EventInfo(eventName), DesignHandlers.AllMethods(this.History), DesignHandlers.TakenNames(this.History));

  /// <summary>
  /// Wires an event of the selected component to a method, replacing what was wired, as one undo step.
  /// A method that does not exist yet gets its stub in the code-behind; an existing one is only wired.
  /// An empty name unwires the event.
  /// </summary>
  /// <returns>Whether anything changed.</returns>
  /// <exception cref="ArgumentException">An invalid name, or an existing member of that name that cannot handle the event.</exception>
  public bool WireHandler(string eventName, string? method) {
    ArgumentNullException.ThrowIfNull(eventName);
    var name = this.Single() ?? throw new InvalidOperationException("Select one component.");
    return this.Run("event.wire", new() { ["component"] = name, ["event"] = eventName, ["handler"] = method ?? string.Empty });
  }

  /// <summary>
  /// What a double-click on an event row, or on a component, does: opens the wired handler, or creates
  /// the default one (<see cref="DefaultHandlerName"/>) with its stub and wiring.
  /// </summary>
  /// <param name="eventName">The event; <see langword="null"/> for the type's <see cref="DefaultEvent"/>.</param>
  /// <returns>The handler to show in the code-behind, or <see langword="null"/> when the component has no events.</returns>
  public string? CreateDefaultHandler(string? eventName = null) {
    var name = this.Single() ?? throw new InvalidOperationException("Select one component.");
    JsonObject arguments = new() { ["component"] = name };
    if (eventName is not null)
      arguments["event"] = eventName;

    return this.Execute("handler.create", arguments)?.Value as string;
  }

  #endregion

  /// <summary>
  /// Turns <see cref="LocalizableRow"/> on or off: the call of <c>ApplyCultureResources</c> in
  /// <c>InitializeComponent</c>, one undo step; the save brings the <c>.resx</c> in line.
  /// </summary>
  /// <returns>Whether the text was <c>True</c> or <c>False</c>; otherwise <see cref="LastError"/> says why not.</returns>
  public bool SetLocalizable(string text) {
    if (this.History.ValidateCultureEdit is not null) {
      this.LastError = "Switch to Default to change Localizable.";
      return false;
    }

    if (!bool.TryParse(text.Trim(), out var on)) {
      this.LastError = $"'{text}' is not True or False.";
      return false;
    }

    this.History.Execute(on ? "Make localizable" : "Make not localizable", d => d.SetAppliesCultureResources(on));
    return true;
  }

  /// <summary>Rebuilds the rows for the current selection and document.</summary>
  public void Refresh() {
    _propertyRows = this.BuildPropertyRows();
    _eventRows = this.BuildEventRows();
    this.RowsChanged?.Invoke(this, EventArgs.Empty);
  }

  private List<PropertyGridRow> BuildPropertyRows() {
    var selected = this.Surface.Selection.Names.Where(n => this.Document.FindComponent(n) is not null).ToList();
    if (selected.Count == 0)
      return [];

    List<PropertyGridRow> rows = [];
    if (selected.Count == 1) {
      var only = selected[0];
      var isRoot = only == DesignDocument.RootName;
      rows.Add(new(NameRow, () => isRoot ? this.Document.Header.Name : only, isRoot ? null : this.Command(s => this.Rename(s.Trim()))) {
        Category = DesignCategory,
        Description = isRoot ? "The designed type; rename it in code." : "The name of the component's field in code.",
      });
      if (isRoot)
        rows.Add(new(LocalizableRow, () => this.Document.AppliesCultureResources ? "True" : "False", this.Command(s => this.SetLocalizable(s))) {
          Category = DesignCategory,
          Description = "Whether property values can differ per language: the neutral ones stay in code, each language's go to MyForm.<culture>.resx.",
          Editor = DesignPropertyText.EditorOf(typeof(bool)),
          Choices = DesignPropertyText.ChoicesOf(typeof(bool)),
        });
    }

    var types = selected.Select(this.TypeOf).ToList();
    if (types.Any(t => t is null))
      return rows;

    var catalogRows = rows.Count;
    foreach (var property in types[0]!.Properties) {
      if (property.Name == "Name" || !types.TrueForAll(t => t!.FindProperty(property.Name)?.PropertyType == property.PropertyType))
        continue;

      var p = property.Name;
      var editable = DesignPropertyText.IsEditable(property.PropertyType) && !this.IsReadOnly(selected, p);
      rows.Add(new(p, () => this.ValueText(selected, p), editable ? this.Command(s => this.SetValue(p, s)) : null) {
        Category = property.Category.Length > 0 ? property.Category : "Misc",
        Description = this.Described(property.Description, selected, p),
        Editor = DesignPropertyText.EditorOf(property.PropertyType),
        Choices = DesignPropertyText.ChoicesOf(property.PropertyType),
        AllowNull = Nullable.GetUnderlyingType(property.PropertyType) is not null,
      });
    }

    this.AddExtenderRows(rows, catalogRows, selected, types);
    return rows;
  }

  /// <summary>
  /// One row per extender property a provider on the form gives every selected control, named as Visual Studio names
  /// it (<c>ToolTip on toolTip1</c>) and placed among the catalog's rows in their name order.
  /// </summary>
  private void AddExtenderRows(List<PropertyGridRow> rows, int catalogRows, List<string> selected, List<DesignerTypeInfo?> types) {
    foreach (var component in this.Document.Components) {
      var provider = component.Name;
      if (selected.Contains(provider) || this.TypeOf(provider) is not { Extenders.Count: > 0 } providerType)
        continue;

      foreach (var extender in providerType.Extenders) {
        if (!types.TrueForAll(t => extender.CanExtend(t!.Type)))
          continue;

        var e = extender;
        var editable = DesignPropertyText.IsEditable(e.PropertyType);
        var name = DesignDocument.ExtenderRowName(e.Name, provider);
        var at = catalogRows;
        while (at < rows.Count && string.CompareOrdinal(rows[at].Name, name) < 0)
          ++at;

        rows.Insert(at, new(name, () => this.ExtenderText(selected, provider, providerType, e),
            editable ? this.Command(s => this.SetExtender(provider, e.Name, s)) : null) {
          Category = e.Category.Length > 0 ? e.Category : "Misc",
          Description = e.Description,
          Editor = DesignPropertyText.EditorOf(e.PropertyType),
          Choices = DesignPropertyText.ChoicesOf(e.PropertyType),
          AllowNull = Nullable.GetUnderlyingType(e.PropertyType) is not null,
        });
      }
    }
  }

  private string ExtenderText(IReadOnlyList<string> selected, string provider, DesignerTypeInfo providerType, DesignerExtenderInfo extender) {
    string? shown = null;
    foreach (var name in selected) {
      var set = this.Document.FindComponent(name)!.ExtenderProperties.FirstOrDefault(p => p.Provider == provider && p.Name == extender.Name);
      var text = set is not null
        ? DesignValueConverter.TryConvert(set.Value, extender.PropertyType, null, out var value) ? DesignPropertyText.Format(value) : set.Value.Code
        : DesignPropertyText.Format(providerType.GetExtenderDefault(extender, this.TypeOf(name)!));
      if (shown is null)
        shown = text;
      else if (shown != text)
        return string.Empty;
    }

    return shown ?? string.Empty;
  }

  /// <summary>The provider and property of an extender row name (<c>ToolTip on toolTip1</c>) of the current rows, or <see langword="null"/>.</summary>
  private (string Provider, string Property)? ExtenderRow(string row) {
    var on = row.IndexOf(" on ", StringComparison.Ordinal);
    if (on <= 0)
      return null;

    var (property, provider) = (row[..on], row[(on + 4)..]);
    return this.TypeOf(provider)?.FindExtender(property) is not null ? (provider, property) : null;
  }

  private List<PropertyGridRow> BuildEventRows() {
    if (this.Single() is not { } name || this.TypeOf(name) is not { } type)
      return [];

    // Both files are read once for all rows, not once per event.
    var methods = DesignHandlers.AllMethods(this.History);
    var taken = DesignHandlers.TakenNames(this.History);
    List<PropertyGridRow> rows = [];
    foreach (var e in type.Events) {
      var eventName = e.Name;
      List<string> choices = ["", .. DesignHandlers.Compatible(methods, e)];
      var suggested = DesignHandlers.SuggestName(this.Document, name, e, methods, taken);
      if (!choices.Contains(suggested))
        choices.Add(suggested);

      rows.Add(new(eventName, () => this.HandlerOf(eventName) ?? string.Empty, this.Command(s => this.WireHandler(eventName, s))) {
        Category = e.Category.Length > 0 ? e.Category : "Misc",
        Description = e.Description,
        Editor = PropertyGridEditor.Choice,
        Choices = choices,
      });
    }

    return rows;
  }

  /// <summary>A grid commit: a refused command throws, so the grid shows the reason as the row's error.</summary>
  private Action<string> Command(Func<string, bool> command) => text => {
    this.LastError = null;
    command(text);
    if (this.LastError is { } error)
      throw new InvalidOperationException(error);
  };

  private string ValueText(IReadOnlyList<string> selected, string property) {
    string? shown = null;
    foreach (var name in selected) {
      var text = this.ValueTextOf(name, property);
      if (shown is null)
        shown = text;
      else if (shown != text)
        return string.Empty;
    }

    return shown ?? string.Empty;
  }

  /// <summary>A property's description, before it the constant its value comes from when all selected components have that one.</summary>
  private string? Described(string? description, IReadOnlyList<string> selected, string property) {
    var names = selected.Select(n => this.Document.FindComponent(n)!.Properties.FirstOrDefault(p => p.Name == property)?.Value.ConstantNames).Distinct().ToArray();
    return names is [{ } constant] ? $"From {constant}. {description}".TrimEnd() : description;
  }

  private string ValueTextOf(string name, string property) {
    var component = this.Document.FindComponent(name)!;
    var type = this.TypeOf(name)!;
    var info = type.FindProperty(property)!;
    if (component.Properties.FirstOrDefault(p => p.Name == property) is { } set)
      return DesignValueConverter.TryConvert(set.Value, info.PropertyType, null, out var value) ? DesignPropertyText.Format(value) : set.Value.Code;

    if (this.Document.Statements.FirstOrDefault(s => s.Kind == DesignStatementKind.Opaque && s.Target == name && s.Member == property) is { } opaque)
      return opaque.Text;

    return DesignPropertyText.Format(type.GetDefaultValue(info));
  }

  private bool IsReadOnly(IEnumerable<string> names, string property)
    => this.Document.Statements.Any(s => s.Kind == DesignStatementKind.Opaque && s.Member == property && names.Contains(s.Target));

  private DesignerTypeInfo? TypeOf(string name) => DesignHandlers.TypeOf(this.Document, this.Surface.Catalog, name);

  private string? Single() => this.Surface.Selection is { Count: 1, Primary: { } primary } && this.Document.FindComponent(primary) is not null ? primary : null;

  private DesignerEventInfo EventInfo(string eventName) {
    ArgumentNullException.ThrowIfNull(eventName);
    var name = this.Single() ?? throw new InvalidOperationException("Select one component.");
    return this.TypeOf(name)?.FindEvent(eventName) ?? throw new ArgumentException($"'{name}' has no event '{eventName}'.", nameof(eventName));
  }

  private JsonArray SelectedArray() {
    var names = this.Surface.Selection.Names.Where(n => this.Document.FindComponent(n) is not null).ToList();
    return names.Count > 0 ? new([.. names.Select(n => (JsonNode)n)]) : throw new ArgumentException("Nothing is selected.");
  }

  /// <summary>
  /// Executes a command. Arguments it cannot run with throw what they threw before the command layer
  /// existed (<see cref="FormatException"/> for a bad value, <see cref="ArgumentException"/> otherwise);
  /// a refused step returns <see langword="false"/> and says why in <see cref="LastError"/>.
  /// </summary>
  private bool Run(string command, JsonObject arguments) => this.Execute(command, arguments) is { Changed: true };

  /// <returns>The result, or <see langword="null"/> when the step was refused.</returns>
  private DesignerCommandResult? Execute(string command, JsonObject arguments) {
    this.LastError = null;
    DesignerCommandResult result;
    try {
      result = this.Surface.Commands.Execute(command, arguments);
    } catch (DesignerCommandException e) {
      if (e.InnerException is { } inner)
        ExceptionDispatchInfo.Capture(inner).Throw();

      throw new ArgumentException(e.Reason, e.Field, e);
    }

    this.LastError = result.Error;
    return result.Succeeded ? result : null;
  }
}
