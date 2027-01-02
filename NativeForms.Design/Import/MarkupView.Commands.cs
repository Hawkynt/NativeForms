namespace Hawkynt.NativeForms.Design;

/// <summary>A command that an element of a view starts or answers, apart from what it binds (#485).</summary>
/// <param name="Scope">The element: a control, an item, or the binding of keys.</param>
/// <param name="Target">What has the command in code; for the binding of keys or of a command, the control it is on.</param>
/// <param name="Kind">What it is.</param>
/// <param name="Line">Its line in the view.</param>
internal sealed record MarkupCommand(MarkupScope Scope, string Target, MarkupCommandKind Kind, int Line) {
  /// <summary>The command: a name, or the object written for it.</summary>
  internal string? Name { get; init; }
  internal XamlObject? Node { get; init; }

  /// <summary>The parameter: a text, an object, or the name of an element.</summary>
  internal string? Parameter { get; init; }
  internal XamlObject? ParameterNode { get; init; }
  internal string? ParameterElement { get; init; }

  /// <summary>The name of the element it starts at, or that in code.</summary>
  internal string? StartsAt { get; init; }
  internal string? StartsAtCode { get; init; }

  /// <summary>The keys or the click, as arguments of an <c>InputBinding</c>.</summary>
  internal string Input { get; init; } = "";

  /// <summary>Whether the item shows the command's text.</summary>
  internal bool NeedsText { get; init; }

  /// <summary>The methods that run it and say whether it can.</summary>
  internal string? Executed { get; init; }
  internal string? CanExecute { get; init; }

  internal string Written => this.Node is { } node ? ViewBindings.SourceOf(node) : this.Name ?? "";
}

internal enum MarkupCommandKind {
  /// <summary>A button or an item.</summary>
  Source,

  /// <summary>A <c>KeyBinding</c> or <c>MouseBinding</c>.</summary>
  Input,

  /// <summary>A <c>CommandBinding</c>.</summary>
  Binding,
}

/// <summary>What an item of a menu shows where the view gives it no text.</summary>
/// <param name="Text">The text of its command.</param>
/// <param name="IsOfCommand">Whether it gets that of a command which is known later.</param>
internal readonly record struct ItemCaption(string? Text, bool IsOfCommand);

// The commands of a view: what starts one, the keys and clicks that do, and the methods that answer. ViewBindings finds the commands.
internal sealed partial class MarkupView {
  private const string _inputBinding = "InputBinding";

  private readonly List<MarkupCommand> _commands = [];

  /// <summary>The keys the view's own bindings have.</summary>
  private readonly HashSet<Keys> _boundKeys = [];
  internal IReadOnlyList<MarkupCommand> Commands => _commands;

  /// <summary>Notes the commands of an element: its own, and those its bindings of keys and commands have.</summary>
  private void ReadCommands(MarkupScope scope) {
    var element = scope.Element;
    if (_commanded.Contains(scope.Type)) {
      if (this.Source(scope, scope.Target, MarkupCommandKind.Source) is { } source)
        _commands.Add(source);
      if (element.Has("Command") && element.Has("IsEnabled"))
        this.Record(element.LineOf("IsEnabled"), "IsEnabled", "The button is enabled while its command can execute. Put this condition into the command.");
    }

    foreach (var input in element.Parts("InputBindings"))
      this.Input(scope, input);
    foreach (var answer in element.Parts("CommandBindings")) {
      _converted.Add(answer);
      if (answer.Kind != "CommandBinding") {
        this.Leave(answer, "collection of command bindings");
        continue;
      }

      _commands.Add(new(scope, scope.Target, MarkupCommandKind.Binding, answer.Line) {
        Name = answer.Raw("Command"), Node = answer.Node("Command", static n => n.Type.Name != "Binding"), Executed = answer.Get("Executed"), CanExecute = answer.Get("CanExecute"),
      });
    }
  }

  /// <summary>Notes what an element starts where that is no binding; <see langword="null"/> when there is nothing.</summary>
  private MarkupCommand? Source(MarkupScope scope, string target, MarkupCommandKind kind) {
    var element = scope.Element;
    var named = element.ElementTarget("CommandTarget");
    var result = new MarkupCommand(scope, target, kind, element.LineOf("Command")) {
      Name = element.Raw("Command"), Node = element.Node("Command", static n => n.Type.Name != "Binding"),
      Parameter = element.Get("CommandParameter"), ParameterElement = element.ElementTarget("CommandParameter"), ParameterNode = element.Node("CommandParameter", static n => n.Type.Name != "Binding"),
      StartsAt = named, StartsAtCode = named is null && element.Node("CommandTarget", IsPlacementTarget) is not null ? scope.Target : null,
    };
    return result is { Name: null, Node: null, Parameter: null, ParameterElement: null, ParameterNode: null, StartsAt: null, StartsAtCode: null } ? null : result;
  }

  /// <summary>Whether a binding in a context menu names what the menu was opened for.</summary>
  private static bool IsPlacementTarget(XamlObject node)
    => node.Type.Name == "Binding" && node.Text("Path") == "PlacementTarget" && (node["RelativeSource"]?.Value as XamlObject)?["AncestorType"]?.Value switch {
      XamlText text => text.Text == "ContextMenu",
      XamlObject { Type.Name: "Type" } type => type.Text("TypeName") == "ContextMenu",
      _ => false,
    };

  /// <summary>Notes a binding of keys or of a click.</summary>
  private void Input(MarkupScope scope, ViewElement element) {
    _converted.Add(element);
    string? input = null;
    if (element.Kind == "KeyBinding") {
      var gesture = element.Raw("Gesture");
      var (name, modifiers) = (element.Raw("Key"), element.Raw("Modifiers"));
      var keys = gesture is null ? WpfCommands.Modifiers(modifiers ?? "") | WpfCommands.Key(name ?? "") : WpfCommands.Gesture(gesture);
      if (keys is { } known) {
        _boundKeys.Add(known);
        input = WpfCommands.Code(known);
      }
    } else if (element.Kind == "MouseBinding") {
      var gesture = element.Raw("Gesture");
      if (WpfCommands.MouseGesture(gesture ?? element.Raw("MouseAction") ?? "") is var (button, clicks, held))
        input = $"MouseButtons.{button}, {clicks}{(held == Keys.None ? "" : ", " + WpfCommands.Code(held))}";
    }

    if (input is null) {
      // One entry is enough.
      this.Source(new(scope, element, _inputBinding, scope.Target, false, ""), "", MarkupCommandKind.Input);
      foreach (var name in (string[])["Command", "CommandParameter"])
        element.Node(name);
      this.Record(element.Line, element.Kind, $"Recreate this {element.Kind}: the toolkit has no such keys or mouse action.");
      return;
    }

    // What is bound needs a name to be set by.
    var isBound = element.Node("Command", static n => n.Type.Name == "Binding") is not null || element.Node("CommandParameter", static n => n.Type.Name == "Binding") is not null && element.ElementTarget("CommandParameter") is null;
    var own = new MarkupScope(scope, element, _inputBinding, scope.Target, false, isBound ? "this." + this.FieldName(element.Kind == "KeyBinding" ? "keyBinding" : "mouseBinding") : "");
    _scopes.Add(own);
    if (isBound)
      this.BindMembers(own);
    _commands.Add((this.Source(own, scope.Target, MarkupCommandKind.Input) ?? new(own, scope.Target, MarkupCommandKind.Input, element.Line)) with { Input = input });
  }

  /// <summary>Notes the command of an item, whose own items are in its scope, and says what it shows without a text of its own.</summary>
  private ItemCaption BindItem(ViewElement item, string type, string target) {
    // Bindings of an item with a data context of its own stay in the report, as that does.
    if (!this.IsWpf || _scope is null || item is AddedElement || type is not ("ToolStripMenuItem" or "ToolStripButton") || item.Has("DataContext"))
      return default;

    _scopes.Add(_scope = new(_scope, item, type, _scope.Target, false, target));
    this.BindMembers(_scope);
    if (this.Source(_scope, target, MarkupCommandKind.Source) is not { } source)
      return default;

    var shows = type == "ToolStripMenuItem" && !item.Has("Header") && (source.Name is not null || source.Node is not null);
    var text = shows && NameOf(source) is { } name ? WpfCommands.Library(name)?.Text : null;
    _commands.Add(source with { NeedsText = shows && text is null });
    return new(text, shows);
  }

  /// <summary>The name of a static member, written as a text or with <c>x:Static</c>.</summary>
  internal static string? NameOf(MarkupCommand command)
    => command.Name?.Trim() ?? (command.Node is { Form: XamlForm.Extension, Type.Name: "Static" } constant ? (constant["Member"] ?? constant.Arguments.FirstOrDefault())?.Text : null);

  /// <summary>Whether something else has the keys an item shows, so that they are not the item's own.</summary>
  private bool IsBoundElsewhere(ViewElement item, string gesture) => item.Has("Command") || WpfCommands.Gesture(gesture) is { } keys && _boundKeys.Contains(keys);
}
