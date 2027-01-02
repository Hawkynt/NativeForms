namespace Hawkynt.NativeForms.Design;

/// <summary>An element of a view as its bindings see it: where it is, and what it says about its data context.</summary>
/// <param name="outer">What is around it.</param>
/// <param name="element">The element.</param>
/// <param name="type">The control it became, or the part of one.</param>
/// <param name="target">The control in code; that around it for a part.</param>
/// <param name="isDetached">Whether its control is in no other one.</param>
/// <param name="item">In code, the part it became, which is no control: an item of a menu, a binding of keys.</param>
internal sealed class MarkupScope(MarkupScope? outer, ViewElement element, string type, string target, bool isDetached, string? item = null) {
  internal MarkupScope? Outer => outer;
  internal ViewElement Element => element;

  /// <summary>The control it became, and that in code.</summary>
  internal string Type => type;
  internal string Target => target;
  internal string? Item => item;

  /// <summary>Whether its control is in no other one, so that it inherits no data context: what a pop-up shows.</summary>
  internal bool IsDetached => isDetached;

  /// <summary>What the element sets as its data context.</summary>
  internal XamlObject? Context { get; init; } = item is null ? element.Node("DataContext") : null;

  /// <summary>What the designer of the original is told about it (<c>d:DataContext</c>).</summary>
  internal XamlObject? DesignContext { get; } = element.DesignContext;
}

/// <summary>A binding a view has on a member the import can bind.</summary>
internal sealed record MarkupBinding(MarkupScope Scope, BoundMember Member, XamlObject Node, int Line);

/// <summary>What the value of a control's property is.</summary>
internal enum BoundValue {
  Text,

  /// <summary>A text made of any object, whose binding has no say in the format.</summary>
  Content,
  Bool,
  Visible,
  Whole,
  Date,
  Object,
  Items,
  Command,
}

/// <summary>A member of WPF that can be bound, and the property of the control that stands for it.</summary>
/// <param name="Controls">The controls that have it; none for all.</param>
/// <param name="Name">WPF's name.</param>
/// <param name="Property">The control's.</param>
/// <param name="Value">What its value is.</param>
/// <param name="Event">What tells that it changed.</param>
internal sealed record BoundMember(string[] Controls, string Name, string Property, BoundValue Value, string? Event = null) {
  /// <summary>Whether WPF writes back without being told to.</summary>
  internal bool IsTwoWay { get; init; }

  /// <summary>Whether WPF writes back when the focus leaves, without being told otherwise.</summary>
  internal bool OnLostFocus { get; init; }

  /// <summary>WPF's default as code, where it is not the type's.</summary>
  internal string? Default { get; init; }
}

internal sealed partial class MarkupView {
  private const string _window = "Form";
  private static readonly string[] _captions = ["Label", "Button", "CheckBox", "RadioButton"];
  private static readonly string[] _scales = ["TrackBar", "HScrollBar", "VScrollBar"];

  /// <summary>What has a command and a parameter.</summary>
  private static readonly string[] _commanded = ["Button", "CheckBox", "RadioButton", "ToolStripMenuItem", "ToolStripButton", _inputBinding];

  /// <summary>In the order the statements have to come: a list before what is selected in it, a range before the value.</summary>
  private static readonly BoundMember[] _bound = [
    new(["ComboBox", "ListBox"], "ItemsSource", "DataSource", BoundValue.Items),
    new(["TrackBar"], "Maximum", "Maximum", BoundValue.Whole) { Default = "10" },
    new(["HScrollBar", "VScrollBar"], "Maximum", "Maximum", BoundValue.Whole) { Default = "1" },
    new(["ProgressBar"], "Maximum", "Maximum", BoundValue.Whole) { Default = "100" },
    new([.. _scales, "ProgressBar"], "Minimum", "Minimum", BoundValue.Whole),
    new(_scales, "Value", "Value", BoundValue.Whole, "ValueChanged") { IsTwoWay = true },
    new(["ProgressBar"], "Value", "Value", BoundValue.Whole, "ValueChanged"),
    new(["TextBox"], "Text", "Text", BoundValue.Text, "TextChanged") { IsTwoWay = true, OnLostFocus = true },
    new(["ComboBox"], "Text", "Text", BoundValue.Text, "TextChanged") { IsTwoWay = true },
    new(["Label"], "Text", "Text", BoundValue.Text, "TextChanged"),
    new(_captions, "Content", "Text", BoundValue.Content, "TextChanged"),
    new(["GroupBox", "Expander"], "Header", "Text", BoundValue.Content, "TextChanged"),
    new([_window], "Title", "Text", BoundValue.Text, "TextChanged"),
    new(["CheckBox", "RadioButton"], "IsChecked", "Checked", BoundValue.Bool, "CheckedChanged") { IsTwoWay = true },
    new(["Expander"], "IsExpanded", "Expanded", BoundValue.Bool, "ExpandedChanged") { IsTwoWay = true },
    new(["TextBox", "RichTextBox"], "IsReadOnly", "ReadOnly", BoundValue.Bool),
    new(["DateTimePicker"], "SelectedDate", "Value", BoundValue.Date, "ValueChanged") { IsTwoWay = true, Default = "System.DateTime.Today" },
    new(["ComboBox", "ListBox"], "SelectedItem", "SelectedItem", BoundValue.Object, "SelectedIndexChanged") { IsTwoWay = true },
    new(["ComboBox", "ListBox"], "SelectedValue", "SelectedValue", BoundValue.Object, "SelectedIndexChanged") { IsTwoWay = true },
    new(["ComboBox", "ListBox", "TabControl"], "SelectedIndex", "SelectedIndex", BoundValue.Whole, "SelectedIndexChanged") { IsTwoWay = true, Default = "-1" },
    // The parameter first: the command is asked as soon as it is there.
    new(_commanded, "CommandParameter", "CommandParameter", BoundValue.Object),
    new(_commanded, "Command", "Command", BoundValue.Command),
    new([], "IsEnabled", "Enabled", BoundValue.Bool, "EnabledChanged") { Default = "true" },
    new([], "Visibility", "Visible", BoundValue.Visible, "VisibleChanged") { Default = "true" },
  ];

  /// <summary>The members of a list that name a property of its items.</summary>
  internal static readonly string[] ItemPaths = ["DisplayMemberPath", "SelectedValuePath"];

  private readonly List<MarkupBinding> _bindings = [];
  private readonly List<MarkupScope> _scopes = [];
  private readonly Dictionary<ViewElement, MarkupScope?> _popupScopes = new(ReferenceEqualityComparer.Instance);
  private MarkupScope? _scope;

  /// <summary>What <see cref="ViewBindings"/> made of the bindings: one statement each, with what the report says when it does not compile.</summary>
  internal List<BindingStatement> BindingStatements { get; } = [];

  /// <summary>Objects among the view's resources that bindings read from: their fields.</summary>
  internal List<(string Name, string Type, string Value)> ResourceFields { get; } = [];
  internal IReadOnlyList<MarkupBinding> Bindings => _bindings;
  internal IReadOnlyList<MarkupScope> Scopes => _scopes;

  internal static BoundMember? FindBound(string type, string name)
    => Array.Find(_bound, b => b.Name == name && (b.Controls.Length == 0 ? type != _window || name != "Visibility" : b.Controls.Contains(type)));

  /// <summary>Takes a name for a field the view does not have yet.</summary>
  internal string FieldName(string name) {
    var result = name;
    for (var i = 2; !_names.Add(result); ++i)
      result = name + i.ToString(System.Globalization.CultureInfo.InvariantCulture);
    return result;
  }

  /// <summary>Notes what an element has bound, before its members are read. Its children are in its scope.</summary>
  private void Bind(ViewElement element, string type, string target, string? parent) {
    if (!this.IsWpf)
      return;

    _scopes.Add(_scope = element == _rootPanel && target != "this" ? new(_scope, element, type, target, false) { Context = null }
      : new(_scope, element, type, target, parent is null && target != "this"));
    // A panel that is the view sets the view's data context, and has its other bindings and commands itself.
    if (element == _rootPanel && target == "this")
      return;

    this.BindMembers(_scope);
    this.ReadCommands(_scope);

    // They belong to the items, and the type of those is known later.
    if (_bindings.LastOrDefault(b => b.Member.Value == BoundValue.Items)?.Scope == _scope)
      foreach (var name in ItemPaths)
        element.Get(name);
  }

  private void BindMembers(MarkupScope scope) {
    foreach (var member in _bound)
      // An element as it is stands for its control, which is no value that changes.
      if (FindBound(scope.Type, member.Name) == member && !(member.Name == "CommandParameter" && scope.Element.ElementTarget(member.Name) is not null) && (scope.Item is null || _commanded.Contains(scope.Type) && member.Controls == _commanded) && scope.Element.Node(member.Name, static n => n.Type.Name == "Binding") is { } node)
        _bindings.Add(new(scope, member, node, scope.Element.LineOf(member.Name)));
  }

  /// <summary>Adds an element; what comes after it is in the scope around it again.</summary>
  private string Add(ViewElement element, string? parent, string container, int availableWidth, int availableHeight, int index, Room room = default) {
    var outer = _scope;
    try {
      return this.Place(element, parent, container, availableWidth, availableHeight, index, room);
    } finally {
      _scope = outer;
    }
  }
}
