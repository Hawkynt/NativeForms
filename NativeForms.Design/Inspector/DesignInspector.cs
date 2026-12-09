using System.Globalization;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// The property grid and events tab of the designer without their display: the rows for the surface's
/// selection, built from the catalog, and the commands behind them. Every change is one command on the
/// surface's <see cref="DesignHistory"/>, so it can be undone and the files keep their exact text.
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
    var targets = this.Targets(property);
    var info = targets[0].Property;
    if (!DesignPropertyText.IsEditable(info.PropertyType))
      throw new ArgumentException($"'{property}' cannot be edited here.", nameof(property));

    var value = DesignPropertyText.Parse(text, info.PropertyType);
    return this.Run("Set " + property, d => {
      foreach (var (name, type, p) in targets)
        if (Equals(value, type.GetDefaultValue(p)))
          d.RemoveProperty(name, property);
        else
          d.SetProperty(name, property, DesignPropertyText.ToCode(value));
    });
  }

  /// <summary>Puts a property of every selected component back to its default by removing its assignment, as one undo step.</summary>
  /// <returns>Whether any assignment was removed.</returns>
  public bool Reset(string property) {
    ArgumentNullException.ThrowIfNull(property);
    var targets = this.Targets(property);
    return this.Run("Reset " + property, d => {
      foreach (var (name, _, _) in targets)
        d.RemoveProperty(name, property);
    });
  }

  /// <summary>Whether any selected component assigns the property, so <see cref="Reset"/> would change something.</summary>
  public bool CanReset(string property) {
    ArgumentNullException.ThrowIfNull(property);
    var selected = this.Surface.Selection.Names;
    return selected.Count > 0
      && selected.Any(n => this.Document.FindComponent(n)?.Properties.Any(p => p.Name == property) == true)
      && !this.IsReadOnly(selected, property);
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
    if (newName == old)
      return false;

    if (!CodeNames.IsValid(newName))
      throw new ArgumentException($"'{newName}' is not a valid name.", nameof(newName));

    var header = this.Document.Header;
    if (this.Document.IsNameInUse(newName) || CodeBehind.MemberNames(this.History.CodeBehind, header).Contains(newName) || newName == header.Name)
      throw new ArgumentException($"'{newName}' is already in use.", nameof(newName));

    var designer = CodeBehind.Rename(this.History.Text, header, old, newName, designerExtras: true);
    var code = this.History.CodeBehind is { } behind ? CodeBehind.Rename(behind, header, old, newName) : null;
    if (!this.History.Replace("Rename " + old, designer, code))
      return false;

    selection.Set(newName);
    return true;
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
    => Compatible(this.AllMethods(), this.EventInfo(eventName));

  private static List<string> Compatible(List<CodeBehindMethod> methods, DesignerEventInfo info)
    => [.. methods.Where(m => m.IsCompatibleWith(info.ArgumentsTypeName)).Select(m => m.Name).Distinct()];

  /// <summary>
  /// The handler name a double-click would use: <c>button1_Click</c> (the type's name for the form), reused
  /// when a compatible method of that name exists, else numbered (<c>button1_Click_1</c>) past any member
  /// of that name.
  /// </summary>
  public string DefaultHandlerName(string eventName)
    => this.SuggestHandlerName(this.Single()!, this.EventInfo(eventName), this.AllMethods(), this.TakenNames());

  private string SuggestHandlerName(string name, DesignerEventInfo info, List<CodeBehindMethod> methods, HashSet<string> taken) {
    var stem = (name == DesignDocument.RootName ? this.Document.Header.Name : name) + "_" + info.Name;
    if (methods.Any(m => m.Name == stem && m.IsCompatibleWith(info.ArgumentsTypeName)) || !taken.Contains(stem))
      return stem;

    for (var i = 1; ; ++i) {
      var candidate = stem + "_" + i.ToString(CultureInfo.InvariantCulture);
      if (!taken.Contains(candidate))
        return candidate;
    }
  }

  /// <summary>
  /// Wires an event of the selected component to a method, replacing what was wired, as one undo step.
  /// A method that does not exist yet gets its stub in the code-behind; an existing one is only wired.
  /// An empty name unwires the event.
  /// </summary>
  /// <returns>Whether anything changed.</returns>
  /// <exception cref="ArgumentException">An invalid name, or an existing member of that name that cannot handle the event.</exception>
  public bool WireHandler(string eventName, string? method) {
    var info = this.EventInfo(eventName);
    var name = this.Single()!;
    var wired = this.Document.FindComponent(name)!.Events.Where(e => e.Name == eventName).Select(e => e.Handler).ToList();
    if (string.IsNullOrEmpty(method))
      return this.Run("Remove handler", d => {
        foreach (var handler in wired)
          d.RemoveEventHandler(name, eventName, handler);
      });

    CodeNames.ThrowIfInvalid(method, nameof(method));
    var methods = this.AllMethods();
    var exists = methods.Any(m => m.Name == method);
    if (exists && !methods.Any(m => m.Name == method && m.IsCompatibleWith(info.ArgumentsTypeName)) || !exists && this.TakenNames().Contains(method))
      throw new ArgumentException($"'{method}' cannot handle {eventName}: it needs (object sender, {CodeBehind.SimpleTypeName(info.ArgumentsTypeName)} e).", nameof(method));

    var header = this.Document.Header;
    var rootType = this.Document.RootType;
    var newLine = this.History.Text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
    return this.Run("Handle " + eventName, (d, code) => {
      foreach (var handler in wired.Where(h => h != method))
        d.RemoveEventHandler(name, eventName, handler);

      d.AddEventHandler(name, eventName, method);
      return exists ? code : CodeBehind.AddHandler(code, header, rootType, method, info.ArgumentsTypeName, newLine);
    });
  }

  /// <summary>
  /// What a double-click on an event row, or on a component, does: opens the wired handler, or creates
  /// the default one (<see cref="DefaultHandlerName"/>) with its stub and wiring.
  /// </summary>
  /// <param name="eventName">The event; <see langword="null"/> for the type's <see cref="DefaultEvent"/>.</param>
  /// <returns>The handler to show in the code-behind, or <see langword="null"/> when the component has no events.</returns>
  public string? CreateDefaultHandler(string? eventName = null) {
    var name = this.Single() ?? throw new InvalidOperationException("Select one component.");
    eventName ??= this.TypeOf(name) is { } type ? DefaultEvent(type) : null;
    if (eventName is null)
      return null;

    if (this.HandlerOf(eventName) is { } existing)
      return existing;

    var method = this.DefaultHandlerName(eventName);
    this.WireHandler(eventName, method);
    return method;
  }

  #endregion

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
    }

    var types = selected.Select(this.TypeOf).ToList();
    if (types.Any(t => t is null))
      return rows;

    foreach (var property in types[0]!.Properties) {
      if (property.Name == "Name" || !types.TrueForAll(t => t!.FindProperty(property.Name)?.PropertyType == property.PropertyType))
        continue;

      var p = property.Name;
      var editable = DesignPropertyText.IsEditable(property.PropertyType) && !this.IsReadOnly(selected, p);
      rows.Add(new(p, () => this.ValueText(selected, p), editable ? this.Command(s => this.SetValue(p, s)) : null) {
        Category = property.Category.Length > 0 ? property.Category : "Misc",
        Description = property.Description,
        Editor = DesignPropertyText.EditorOf(property.PropertyType),
        Choices = DesignPropertyText.ChoicesOf(property.PropertyType),
        AllowNull = Nullable.GetUnderlyingType(property.PropertyType) is not null,
      });
    }

    return rows;
  }

  private List<PropertyGridRow> BuildEventRows() {
    if (this.Single() is not { } name || this.TypeOf(name) is not { } type)
      return [];

    // Both files are read once for all rows, not once per event.
    var methods = this.AllMethods();
    var taken = this.TakenNames();
    List<PropertyGridRow> rows = [];
    foreach (var e in type.Events) {
      var eventName = e.Name;
      List<string> choices = ["", .. Compatible(methods, e)];
      var suggested = this.SuggestHandlerName(name, e, methods, taken);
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

  private List<(string Name, DesignerTypeInfo Type, DesignerPropertyInfo Property)> Targets(string property) {
    List<(string, DesignerTypeInfo, DesignerPropertyInfo)> targets = [];
    foreach (var name in this.Surface.Selection.Names) {
      if (this.Document.FindComponent(name) is null)
        continue;

      var type = this.TypeOf(name) ?? throw new ArgumentException($"'{name}' is of a type the catalog does not know.", nameof(property));
      var info = type.FindProperty(property) ?? throw new ArgumentException($"'{name}' has no property '{property}'.", nameof(property));
      targets.Add((name, type, info));
    }

    return targets.Count > 0 ? targets : throw new ArgumentException("Nothing is selected.", nameof(property));
  }

  private DesignerTypeInfo? TypeOf(string name)
    => this.Document.FindComponent(name) is { } component ? DesignScene.Resolve(this.Surface.Catalog, component.TypeName) : null;

  private string? Single() => this.Surface.Selection is { Count: 1, Primary: { } primary } && this.Document.FindComponent(primary) is not null ? primary : null;

  private DesignerEventInfo EventInfo(string eventName) {
    ArgumentNullException.ThrowIfNull(eventName);
    var name = this.Single() ?? throw new InvalidOperationException("Select one component.");
    return this.TypeOf(name)?.FindEvent(eventName) ?? throw new ArgumentException($"'{name}' has no event '{eventName}'.", nameof(eventName));
  }

  private List<CodeBehindMethod> AllMethods() {
    var header = this.Document.Header;
    return [.. CodeBehind.Methods(this.History.Text, header), .. CodeBehind.Methods(this.History.CodeBehind, header)];
  }

  private HashSet<string> TakenNames() {
    var header = this.Document.Header;
    HashSet<string> taken = [.. CodeBehind.MemberNames(this.History.Text, header), .. CodeBehind.MemberNames(this.History.CodeBehind, header)];
    taken.Add(header.Name);
    return taken;
  }

  private bool Run(string description, Action<DesignDocument> edit) => this.Run(description, (d, code) => {
    edit(d);
    return code;
  });

  private bool Run(string description, Func<DesignDocument, string?, string?> edit) {
    this.LastError = null;
    try {
      return this.History.Execute(description, edit);
    } catch (Exception e) when (e is InvalidOperationException or ArgumentException) {
      this.LastError = e.Message;
      return false;
    }
  }
}
