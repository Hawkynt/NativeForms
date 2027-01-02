using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Hawkynt.NativeForms.Design;

// The commands of a view (#485): those it names, the keys and clicks that start one, and the methods of the view that answer them.
internal sealed partial class ViewBindings {
  private const string _command = "System.Windows.Input.ICommand";

  /// <summary>The bindings of keys whose command was not found.</summary>
  private readonly HashSet<MarkupScope> _lost = new(ReferenceEqualityComparer.Instance);

  /// <summary>Gives the view its commands, after its bindings. What answers them comes last: no method of the view is asked before everything is there.</summary>
  private void ResolveCommands() {
    foreach (var command in _view.Commands.Where(static c => c.Kind == MarkupCommandKind.Source))
      this.SetCommand(command);
    foreach (var command in _view.Commands.Where(static c => c.Kind == MarkupCommandKind.Input))
      this.Bind(command);
    foreach (var command in _view.Commands.Where(static c => c.Kind == MarkupCommandKind.Binding))
      this.Attempt(command.Written, command.Line, "CommandBinding", () => {
        var (type, code, result) = this.CommandOf(command);
        if (!IsRouted(type))
          throw new UnresolvedException($"{type.ToDisplayString()} is no routed command.");
        if (command is { Executed: null, CanExecute: null })
          throw new UnresolvedException("It has no method that runs it.");

        this.Emit(command.Written, command.Line, "CommandBinding",
          $"{command.Target}.GetCommandBindings().Add(new {WpfCommands.Space}.CommandBinding({code}, {Method(command.Executed)}{(command.CanExecute is null ? "" : ", " + Method(command.CanExecute))}));", result);
      });
  }

  private static string Method(string? name)
    => name is null ? "null" : CodeNames.IsValid(name) ? "this." + CodeNames.Escape(name) : throw new UnresolvedException($"{name} is no method.");

  /// <summary>Sets the command of a button or an item, and what belongs to it. The command comes last, as it is asked at once.</summary>
  private void SetCommand(MarkupCommand command) {
    this.Attempt(command.ParameterNode is { } node ? SourceOf(node) : command.ParameterElement ?? command.Parameter ?? "", command.Scope.Element.LineOf("CommandParameter"), "CommandParameter", () => {
      if (this.ParameterOf(command) is { } parameter)
        this.Emit(command.Written, command.Line, "CommandParameter", $"{command.Target}.CommandParameter = {parameter};");
    });
    this.Attempt(command.StartsAt ?? "", command.Scope.Element.LineOf("CommandTarget"), "CommandTarget", () => {
      if (this.TargetOf(command) is { } target)
        this.Emit(command.Written, command.Line, "CommandTarget", $"{command.Target}.CommandTarget = {target};");
    });
    if (command is not { Name: null, Node: null })
      this.Attempt(command.Written, command.Line, "Command", () => {
        var (type, code, result) = this.CommandOf(command);
        if (command.NeedsText)
          if (Members(type, "Text").Any())
            this.Emit(command.Written, command.Line, "Header", $"{command.Target}.Text = {code}.Text;");
          else
            _view.Record(command.Line, command.Scope.Element.Kind, "Give the item a text; neither it nor its command has one.");
        this.Emit(command.Written, command.Line, "Command", $"{command.Target}.Command = {code};", result);
      });
  }

  /// <summary>Adds a binding of keys or of a click to its control.</summary>
  private void Bind(MarkupCommand command) {
    if (command.Scope is { Item: { Length: > 0 } item } scope) {
      if (_lost.Contains(scope)) {
        _view.BindingStatements.RemoveAll(s => s.Code.Contains(item + ".", StringComparison.Ordinal));
        return;
      }

      _view.ResourceFields.Add((item["this.".Length..], $"{WpfCommands.Space}.InputBinding", $"new {WpfCommands.Space}.InputBinding({command.Input})"));
      this.SetCommand(command with { Target = item });
      this.Emit(command.Written, command.Line, scope.Element.Kind, $"{scope.Target}.GetInputBindings().Add({item});");
      return;
    }

    this.Attempt(command.Written, command.Line, command.Scope.Element.Kind, () => {
      if (command is { Name: null, Node: null })
        throw new UnresolvedException("It has no command.");

      var (_, code, result) = this.CommandOf(command);
      var more = new List<string>();
      if (this.ParameterOf(command) is { } parameter)
        more.Add("CommandParameter = " + parameter);
      if (this.TargetOf(command) is { } target)
        more.Add("CommandTarget = " + target);
      // A click is told apart by its button, which has no constructor with a command.
      if (command.Input.StartsWith("MouseButtons.", StringComparison.Ordinal))
        more.Insert(0, "Command = " + code);
      this.Emit(command.Written, command.Line, command.Scope.Element.Kind,
        $"{command.Target}.GetInputBindings().Add(new {WpfCommands.Space}.InputBinding({(command.Input.StartsWith("MouseButtons.", StringComparison.Ordinal) ? "" : code + ", ")}{command.Input}){(more.Count == 0 ? "" : $" {{ {string.Join(", ", more)} }}")});", result);
    });
  }

  private static bool IsRouted(ITypeSymbol type) {
    for (var at = type; at is not null; at = at.BaseType)
      if (at.ToDisplayString() == WpfCommands.Space + ".RoutedCommand")
        return true;
    return false;
  }

  /// <summary>The command an element names: one of the project, one of WPF's own, or a resource.</summary>
  private (ITypeSymbol Type, string Code, string Result) CommandOf(MarkupCommand command) {
    var name = MarkupView.NameOf(command);
    if (name is null) {
      var (type, code) = this.ObjectOf(command.Scope, command.Node ?? throw new UnresolvedException("It has no command."));
      return Is(type, _command) ? (type, code, type.ToDisplayString()) : throw new UnresolvedException($"{type.ToDisplayString()} is no command.");
    }

    // The type without a prefix is WPF's.
    if (!name.Contains(':')) {
      if (WpfCommands.Library(name) is { } own)
        return (_compilation.GetTypeByMetadataName(WpfCommands.Space + ".RoutedUICommand")!, own.Code, name);
      throw new UnresolvedException($"The toolkit has no command {name}.");
    }

    var dot = name.LastIndexOf('.');
    var typeName = dot < 0 ? null : (command.Node ?? command.Scope.Element.Written)?.TypeNamed(name[..dot]);
    if (typeName is null || this.Type(typeName) is not { } owner || Members(owner, name[(dot + 1)..], isStatic: true).FirstOrDefault() is not { } member)
      throw new UnresolvedException($"The project has no {name}.");

    var found = member is IPropertySymbol property ? property.Type : ((IFieldSymbol)member).Type;
    return Is(found, _command) ? (found, $"{owner.ToDisplayString(_full)}.{CodeNames.Escape(member.Name)}", $"{owner.ToDisplayString()}.{member.Name}") : throw new UnresolvedException($"{name} is {found.ToDisplayString()}, no command.");
  }

  private string? ParameterOf(MarkupCommand command)
    => command.ParameterElement is { } element ? this.Converted(element).Target
      : command.Parameter is { } text ? SymbolDisplay.FormatLiteral(text, true)
      : command.ParameterNode is not { } node ? null
      : node.Type.Name == "Null" ? "null"
      : this.ObjectOf(command.Scope, node).Code;

  private string? TargetOf(MarkupCommand command) => command.StartsAtCode ?? (command.StartsAt is { } name ? this.Converted(name).Target : null);

  /// <summary>The control an element of a name became.</summary>
  private MarkupScope Converted(string name)
    => _view.Scopes.FirstOrDefault(s => s.Item is null && s.Element.Get("Name") == name) ?? throw new UnresolvedException($"The view has no converted element {name}.");
}
