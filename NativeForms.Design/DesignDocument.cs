using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// The code model of a form's <c>.Designer.cs</c>: the components, the statements of
/// <c>InitializeComponent</c> and the type header, read from source and written back with minimal text
/// edits. The user's type is never constructed; the document is plain syntax.
/// </summary>
/// <example>
/// <code>
/// var doc = DesignDocument.Parse(File.ReadAllText("MainForm.Designer.cs"));
/// doc.SetProperty("okButton", "Text", DesignValue.String("Save"));
/// File.WriteAllText("MainForm.Designer.cs", doc.Write());   // one line differs
/// </code>
/// </example>
public sealed partial class DesignDocument {
  /// <summary>The name the form itself goes by in <see cref="DesignStatement.Target"/> and the editing methods.</summary>
  public const string RootName = "this";

  private const string ContainerField = "components";

  private readonly List<DesignStatement> _statements = [];
  private readonly List<DesignField> _fields = [];
  private readonly Dictionary<string, DesignComponent> _components = [];
  private readonly Dictionary<string, DesignComponent> _inherited = new(StringComparer.Ordinal);
  private readonly List<DesignDiagnostic> _diagnostics = [];
  private bool _seeded;

  /// <summary>The declaration of the designed type.</summary>
  public DesignTypeHeader Header { get; private set; } = new("", "", "", "", "", "", "", []);

  /// <summary>The toolkit base the designer replays onto: <c>Form</c> or <c>UserControl</c>.</summary>
  public string RootType { get; private set; } = "Form";

  /// <summary>The form itself.</summary>
  public DesignComponent RootComponent { get; private set; } = null!;

  /// <summary>The design of the base form or user control this one derives from, or <see langword="null"/>; see <see cref="Parse"/>.</summary>
  public DesignDocument? BaseDesign { get; private set; }

  /// <summary>The project's named constants the values are read with, or <see langword="null"/>; see <see cref="Parse"/>.</summary>
  public DesignConstants? Constants { get; private set; }

  /// <summary>
  /// The controls this type inherits from <see cref="BaseDesign"/>, in the base's creation order. This file sets
  /// their properties and events (<c>this.okButton.Text = …</c>) but never creates or removes them. One the base
  /// declares <c>private</c> is <see cref="DesignComponent.IsLocked"/>: nothing of it can change here, as in Visual Studio.
  /// </summary>
  public IReadOnlyList<DesignComponent> InheritedComponents => [.. _inherited.Values];

  /// <summary>The base's components a derived file can see: its own, reachable unless private, then its inherited ones.</summary>
  private static IEnumerable<(string Name, string TypeName, bool Locked)> Inheritable(DesignDocument design) {
    foreach (var component in design.Components)
      yield return (component.Name, component.TypeName, !design.IsReachable(component.Name));
    foreach (var component in design.InheritedComponents)
      yield return (component.Name, component.TypeName, component.IsLocked);
  }

  /// <summary>Whether a derived type sees the field: declared protected, internal or public.</summary>
  private bool IsReachable(string field)
    => _fields.Find(f => !f.Removed && f.Name == field)?.Declaration?.Modifiers.Any(m => m.Text is "protected" or "internal" or "public") == true;

  /// <summary>Whether the file declares <c>InitializeComponent</c>; when not, the writer creates it on the first edit.</summary>
  public bool HasInitializeComponent { get; private set; }

  /// <summary>Problems found while reading, with 1-based line and column.</summary>
  public IReadOnlyList<DesignDiagnostic> Diagnostics => _diagnostics;

  /// <summary>Whether any diagnostic is an error; such a document refuses to <see cref="Write"/>.</summary>
  public bool HasErrors => _diagnostics.Exists(d => d.IsError);

  /// <summary>The statements of <c>InitializeComponent</c>, in order.</summary>
  public IReadOnlyList<DesignStatement> Statements => [.. this.LiveStatements];

  /// <summary>The designer components (excluding the form and the <c>components</c> container), in creation order.</summary>
  public IReadOnlyList<DesignComponent> Components
    => [.. this.LiveStatements.Where(s => s.Kind == DesignStatementKind.Creation).Select(s => s.Target!).Distinct().Select(n => _components[n])];

  internal IEnumerable<DesignStatement> LiveStatements => _statements.Where(s => !s.Removed);

  /// <summary>The component of that name, the form for <see cref="RootName"/>, or <see langword="null"/>.</summary>
  public DesignComponent? FindComponent(string name)
    => name == RootName ? this.RootComponent : _components.GetValueOrDefault(name) ?? _inherited.GetValueOrDefault(name);

  /// <summary>
  /// Whether <see cref="AddComponent"/> would refuse the name: the form itself, the <c>components</c>
  /// container, a component, or any other field of the designed type.
  /// </summary>
  public bool IsNameInUse(string name) {
    ArgumentNullException.ThrowIfNull(name);
    return name == RootName || name == ContainerField || _components.ContainsKey(name) || _inherited.ContainsKey(name) || _fields.Exists(f => !f.Removed && f.Name == name);
  }

  /// <summary>Sets a property, replacing only its value in the file, or inserting the assignment into the component's block.</summary>
  /// <param name="component">The component, or <see cref="RootName"/>.</param>
  /// <param name="property">The property path (<c>Text</c>, <c>FlatAppearance.BorderSize</c>).</param>
  /// <param name="value">The new value.</param>
  /// <exception cref="ArgumentException">Unknown component or invalid property path.</exception>
  /// <exception cref="InvalidOperationException">The property is assigned by a statement the designer cannot model (read-only).</exception>
  public void SetProperty(string component, string property, DesignValue value) {
    ArgumentNullException.ThrowIfNull(value);
    this.ThrowIfUnknown(component);
    CodeNames.ThrowIfInvalidPath(property, nameof(property));
    this.ThrowIfLocked(component);
    this.ThrowIfReadOnly(component, property);

    var existing = this.LiveStatements.LastOrDefault(s => s.Kind == DesignStatementKind.Property && s.Target == component && s.Member == property);
    if (existing is not null) {
      value = QualifiedLike(existing.Value, value);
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
    statement = new(DesignStatementKind.Property, component, property) {
      Value = value,
      Renderer = () => $"{this.Access(component, property)} = {statement.Value!.Code};",
    };
    this.InsertInBlock(component, statement);
  }

  /// <summary>
  /// <paramref name="value"/> with its type written in full where the value it replaces has it so: the short name means
  /// something else in this file's namespace (#1200).
  /// </summary>
  private static DesignValue QualifiedLike(DesignValue? old, DesignValue value) {
    if (old?.Code is not { } before || !before.StartsWith("new global::", StringComparison.Ordinal) || !value.Code.StartsWith("new ", StringComparison.Ordinal))
      return value;

    var type = before[4..before.IndexOfAny(['(', ' ', '{'], 4)];
    var name = type[(type.LastIndexOf('.') + 1)..];
    return value.Code.StartsWith($"new {name}(", StringComparison.Ordinal) ? new(value.Kind, "new " + type + value.Code[(4 + name.Length)..]) : value;
  }

  /// <summary>Removes a property assignment, so the property goes back to its default.</summary>
  /// <returns>Whether an assignment was removed.</returns>
  public bool RemoveProperty(string component, string property) {
    this.ThrowIfUnknown(component);
    CodeNames.ThrowIfInvalidPath(property, nameof(property));
    this.ThrowIfLocked(component);
    this.ThrowIfReadOnly(component, property);

    var removed = false;
    foreach (var s in this.LiveStatements.Where(s => s.Kind == DesignStatementKind.Property && s.Target == component && s.Member == property).ToList()) {
      this.Remove(s);
      removed = true;
    }

    return removed;
  }

  /// <summary>Adds a component: its creation, its field and, for a control, the <c>Controls.Add</c> in its parent's block.</summary>
  /// <param name="name">The field name, unescaped (<c>class</c> is written <c>@class</c>).</param>
  /// <param name="typeName">The type to create, as it should be written.</param>
  /// <param name="parent">The containing control, <see cref="RootName"/>, or <see langword="null"/> for a non-visual component.</param>
  /// <exception cref="ArgumentException">Invalid or taken name, invalid type, or unknown parent.</exception>
  public DesignComponent AddComponent(string name, string typeName, string? parent) {
    CodeNames.ThrowIfInvalid(name, nameof(name));
    CodeNames.ThrowIfInvalidType(typeName, nameof(typeName));
    if (this.IsNameInUse(name))
      throw new ArgumentException($"'{name}' is already declared.", nameof(name));
    if (parent is not null) {
      this.ThrowIfUnknown(parent, nameof(parent));
      this.ThrowIfLocked(parent);
    }

    this.ThrowIfErrors();
    this.EnsureSeeded();

    var creation = new DesignStatement(DesignStatementKind.Creation, name, null) {
      TypeName = typeName,
      Renderer = () => $"{this.Ref(name)} = new {typeName}();",
    };
    _statements.Insert(this.CreationIndex(), creation);
    _fields.Add(new(name, typeName, null, null));

    var component = new DesignComponent(this, name, typeName);
    _components[name] = component;

    if (parent is not null)
      this.AddToParent(name, parent);

    return component;
  }

  /// <summary>
  /// Removes a component with its children: every statement that targets it, adds it, or references it as
  /// a value, and its field. Other statements that mention it are kept, as nothing is dropped silently.
  /// </summary>
  /// <returns>Whether the component existed.</returns>
  /// <exception cref="ArgumentException">The form itself was named.</exception>
  public bool RemoveComponent(string name) {
    ArgumentNullException.ThrowIfNull(name);
    if (name == RootName)
      throw new ArgumentException("The form itself cannot be removed.", nameof(name));
    this.ThrowIfInherited(name, "remove");
    if (!_components.Remove(name, out var component))
      return false;

    foreach (var child in component.Children)
      this.RemoveComponent(child.Name);

    foreach (var s in this.LiveStatements.ToList())
      if (s.Target == name || (s.Kind is DesignStatementKind.ControlsAdd or DesignStatementKind.ComponentsAdd && s.Arguments.Contains(name))
          || s.Kind == DesignStatementKind.ItemsAdd && ReferencedName(s.Arguments[0]) == name
          || s.Kind == DesignStatementKind.Extender && s.Arguments[0] == name
          || IsCellLayoutFor(s, name)) {
        s.RemoveBanner = s.Kind != DesignStatementKind.Extender || s.Arguments[0] == name;
        this.Remove(s);
      } else if (s.Kind == DesignStatementKind.ControlsAddRange && s.Arguments.Contains(name)
                 || s.Kind == DesignStatementKind.ItemsAddRange && s.Arguments.Any(a => ReferencedName(a) == name))
        this.CutRangeElement(s, name);
      else if (s.Value is { Kind: DesignValueKind.ComponentReference } v && ReferencedName(v.Code) == name)
        this.Remove(s);

    foreach (var field in _fields.Where(f => !f.Removed && f.Name == name).ToList())
      if (field.Declarator is null)
        _fields.Remove(field);
      else
        field.Removed = true;

    return true;
  }

  private static bool IsCellLayoutFor(DesignStatement statement, string name)
    => statement is { Kind: DesignStatementKind.Layout, Member: "SetColumnSpan" or "SetRowSpan" or "SetCellPosition" } && statement.Arguments[0] == name;

  /// <summary>
  /// Moves a control into another container: its <c>Controls.Add</c> (or its element of an
  /// <c>AddRange</c>) leaves the old parent's block and a <c>Controls.Add</c> is appended to the new
  /// parent's block. Its own statements, location included, stay as they are.
  /// </summary>
  /// <param name="name">The control to move.</param>
  /// <param name="parent">The new container, or <see cref="RootName"/> for the form.</param>
  /// <returns>Whether anything changed; <see langword="false"/> when it already is in that container.</returns>
  /// <exception cref="ArgumentException">The form itself, an unknown name or parent, or a parent that is the control or one of its descendants.</exception>
  public bool SetParent(string name, string parent) {
    ArgumentNullException.ThrowIfNull(name);
    if (name == RootName)
      throw new ArgumentException("The form itself has no parent.", nameof(name));

    this.ThrowIfUnknown(name, nameof(name));
    this.ThrowIfUnknown(parent, nameof(parent));
    this.ThrowIfInherited(name, "move");
    this.ThrowIfLocked(parent);
    HashSet<string> visited = [name];
    for (var p = this.FindComponent(parent); p is not null; p = p.Parent)
      if (!visited.Add(p.Name))
        throw new ArgumentException($"'{name}' cannot be moved into itself or one of its descendants.", nameof(parent));

    if (this.FindComponent(name)!.Parent?.Name == parent)
      return false;

    this.EnsureSeeded();
    foreach (var s in this.LiveStatements.Where(s => s.Kind is DesignStatementKind.ControlsAdd or DesignStatementKind.ControlsAddRange && s.Arguments.Contains(name) || IsCellLayoutFor(s, name)).ToList())
      if (s.Kind != DesignStatementKind.ControlsAddRange)
        this.Remove(s);
      else
        this.CutRangeElement(s, name);

    this.AddToParent(name, parent);
    return true;
  }

  private void AddToParent(string name, string parent) {
    var path = this.FindComponent(parent)!.TypeName.Split('.')[^1] == "TabControl" && _components[name].TypeName.Split('.')[^1] == "TabPage"
      ? "TabPages" : "Controls";
    this.InsertInBlock(parent, new(DesignStatementKind.ControlsAdd, parent, path) {
      Arguments = [name],
      Renderer = () => $"{this.Access(parent, path)}.Add({this.Ref(name)});",
    });
  }

  /// <summary>Wires an event to a handler method (<c>this.x.Click += this.Handler;</c>); a no-op when already wired.</summary>
  public void AddEventHandler(string component, string eventName, string handler) {
    this.ThrowIfUnknown(component);
    this.ThrowIfLocked(component);
    CodeNames.ThrowIfInvalid(eventName, nameof(eventName));
    CodeNames.ThrowIfInvalid(handler, nameof(handler));
    if (this.FindEvent(component, eventName, handler) is not null)
      return;

    this.EnsureSeeded();
    this.InsertInBlock(component, new(DesignStatementKind.Event, component, eventName) {
      Handler = handler,
      Renderer = () => $"{this.Access(component, eventName)} += {this.Ref(handler)};",
    });
  }

  /// <summary>Unwires an event from a handler method.</summary>
  /// <returns>Whether the wiring existed.</returns>
  public bool RemoveEventHandler(string component, string eventName, string handler) {
    this.ThrowIfUnknown(component);
    if (this.FindEvent(component, eventName, handler) is not { } statement)
      return false;

    this.Remove(statement);
    return true;
  }

  private DesignStatement? FindEvent(string component, string eventName, string handler)
    => this.LiveStatements.FirstOrDefault(s => s.Kind == DesignStatementKind.Event && s.Target == component && s.Member == eventName && s.Handler == handler);

  private void Remove(DesignStatement statement) {
    if (statement.Original is null)
      _statements.Remove(statement);
    else
      statement.Removed = true;
  }

  private void CutRangeElement(DesignStatement statement, string name) {
    var items = statement.Kind == DesignStatementKind.ItemsAddRange;
    var kept = statement.Arguments.Where(a => (items ? ReferencedName(a) : a) != name).ToList();
    if (kept.Count == 0) {
      this.Remove(statement);
      return;
    }

    statement.Arguments = kept;
    if (statement.Original is null)
      return;

    var elements = statement.RangeElements;
    var keep = new bool[elements.Count];
    for (var i = 0; i < elements.Count; ++i)
      keep[i] = kept.Contains(items ? elements[i].ToString() : ReferencedName(elements[i].ToString()) ?? string.Empty);

    statement.Edits.Clear();
    statement.Edits.AddRange(CutEdits(elements, keep));
  }

  /// <summary>
  /// The deletions that drop the elements not kept from a separated list, separators included: a run in the
  /// middle goes up to the next kept element, a run at the end goes from the last kept element on.
  /// </summary>
  private static IEnumerable<(Microsoft.CodeAnalysis.Text.TextSpan, string)> CutEdits(IReadOnlyList<Microsoft.CodeAnalysis.SyntaxNode> elements, bool[] keep) {
    for (var i = 0; i < elements.Count; ++i) {
      if (keep[i])
        continue;

      var j = i;
      while (j + 1 < elements.Count && !keep[j + 1])
        ++j;

      var span = j + 1 < elements.Count
        ? Microsoft.CodeAnalysis.Text.TextSpan.FromBounds(elements[i].SpanStart, elements[j + 1].SpanStart)
        : Microsoft.CodeAnalysis.Text.TextSpan.FromBounds(elements[i - 1].Span.End, elements[j].Span.End);
      yield return (span, string.Empty);
      i = j;
    }
  }

  /// <summary>The component a reference expression names (<c>this.x</c> or <c>x</c>), unescaped.</summary>
  internal static string? ReferencedName(string code) {
    var name = code.StartsWith("this.", StringComparison.Ordinal) ? code[5..] : code;
    name = name.StartsWith('@') ? name[1..] : name;
    return CodeNames.IsValid(name) ? name : null;
  }

  private void ThrowIfUnknown(string component, string parameter = "component") {
    ArgumentNullException.ThrowIfNull(component, parameter);
    this.ThrowIfErrors();
    if (this.FindComponent(component) is null)
      throw new ArgumentException($"There is no component '{component}'.", parameter);
  }

  private void ThrowIfLocked(string component) {
    if (_inherited.TryGetValue(component, out var inherited) && inherited.IsLocked)
      throw new InvalidOperationException($"'{component}' is inherited from {this.BaseDesign?.Header.Name} as private; change it there.");
  }

  private void ThrowIfInherited(string component, string action) {
    if (_inherited.ContainsKey(component))
      throw new InvalidOperationException($"'{component}' is inherited from {this.BaseDesign?.Header.Name}; {action} it there.");
  }

  private void ThrowIfReadOnly(string component, string property) {
    if (this.LiveStatements.Any(s => s.Kind == DesignStatementKind.Opaque && s.Target == component && s.Member == property))
      throw new InvalidOperationException($"'{component}.{property}' is assigned by code the designer cannot model; it is read-only.");
  }

  private void ThrowIfErrors() {
    if (this.HasErrors)
      throw new InvalidOperationException("The document has errors: " + _diagnostics.First(d => d.IsError));
  }

  /// <summary>A file without <c>InitializeComponent</c> gets the layout pair with its first edit.</summary>
  private void EnsureSeeded() {
    if (_seeded || this.HasInitializeComponent)
      return;

    _seeded = true;
    this.AddLayoutPair();
  }

  private void AddLayoutPair() {
    _statements.Add(new(DesignStatementKind.Layout, RootName, "SuspendLayout") { Renderer = () => $"{this.Access(RootName, "SuspendLayout")}();" });
    _statements.Add(new(DesignStatementKind.Layout, RootName, "ResumeLayout") {
      Arguments = ["false"],
      Renderer = () => $"{this.Access(RootName, "ResumeLayout")}(false);",
    });
  }

  private int CreationIndex() {
    var last = _statements.FindLastIndex(s => !s.Removed && s.Kind is DesignStatementKind.Creation or DesignStatementKind.ContainerCreation);
    if (last >= 0)
      return last + 1;

    var suspend = _statements.FindIndex(s => !s.Removed && s.Kind == DesignStatementKind.Layout && s.Member == "SuspendLayout");
    return Math.Max(suspend, 0);
  }

  /// <summary>Whether a statement belongs to a component's block; an extender call belongs to the control it extends.</summary>
  private static bool IsBlockStatement(DesignStatement s, string target)
    => !s.Removed && (s.Kind == DesignStatementKind.Extender ? s.Arguments[0] == target : s.Target == target && s.Kind switch {
      DesignStatementKind.Property or DesignStatementKind.Event or DesignStatementKind.ControlsAdd or DesignStatementKind.ControlsAddRange
        or DesignStatementKind.ItemsAdd or DesignStatementKind.ItemsAddRange => true,
      DesignStatementKind.Opaque => s.Member is not null,
      _ => false,
    });

  /// <summary>
  /// Inserts a statement at the end of its component's block; a component without one gets a new block,
  /// with a <c>// name</c> banner, just before the form's block (the form's own goes before the closing
  /// layout calls).
  /// </summary>
  private void InsertInBlock(string target, DesignStatement statement) {
    var last = _statements.FindLastIndex(s => IsBlockStatement(s, target));
    if (last >= 0) {
      _statements.Insert(last + 1, statement);
      return;
    }

    statement.Banner = target == RootName ? this.Header.Name : target;
    var closing = _statements.FindIndex(s => !s.Removed && s.Kind == DesignStatementKind.Layout && s.Member is "ResumeLayout" or "PerformLayout");
    var index = target == RootName ? closing : _statements.FindIndex(s => IsBlockStatement(s, RootName));
    if (index < 0)
      index = target == RootName || closing < 0 ? _statements.Count : closing;

    // The call of OnComponentsInitialized stays the last statement, and the culture values apply after every neutral one.
    var hook = _statements.FindIndex(s => !s.Removed && s.Kind is DesignStatementKind.ComponentsInitialized or DesignStatementKind.CultureResources);
    if (hook >= 0 && index > hook)
      index = hook;

    _statements.Insert(index, statement);
  }

  /// <summary><c>this.x</c>, or <c>x</c> in a file that does not qualify.</summary>
  private string Ref(string name) => (_qualify ? "this." : "") + CodeNames.Escape(name);

  /// <summary>A member of a component or of the form (<c>this.x.Text</c>, <c>this.Text</c>).</summary>
  private string Access(string target, string member)
    => target == RootName ? (_qualify ? "this." : "") + CodeNames.EscapePath(member) : $"{this.Ref(target)}.{CodeNames.EscapePath(member)}";

  /// <summary>A field of the designed type: parsed (with its declaration) or added by the designer.</summary>
  private sealed class DesignField(string name, string typeName, VariableDeclaratorSyntax? declarator, FieldDeclarationSyntax? declaration) {
    public string Name { get; } = name;
    public string TypeName { get; } = typeName;
    public VariableDeclaratorSyntax? Declarator { get; } = declarator;
    public FieldDeclarationSyntax? Declaration { get; } = declaration;
    public bool Removed { get; set; }
    public bool IsComponent { get; set; }
  }
}
