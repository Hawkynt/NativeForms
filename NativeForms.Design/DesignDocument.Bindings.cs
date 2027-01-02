using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Hawkynt.NativeForms.Design;

public sealed partial class DesignDocument {
  /// <summary>The namespace of <c>Bind</c> and <c>BindingMode</c>, imported when the first binding is written.</summary>
  internal const string BindingNamespace = "Hawkynt.NativeForms.ComponentModel";

  /// <summary>The data bindings of the form, in file order (<see cref="DesignBinding"/>).</summary>
  public IReadOnlyList<DesignBinding> Bindings
    => [.. this.LiveStatements.Where(s => s.Kind == DesignStatementKind.Binding).Select(s => s.Binding!)];

  /// <summary>
  /// <c>Bind</c>, <c>BindPath</c> and <c>BindDataContext</c> calls in a shape the designer does not model, as written; they are kept verbatim and shown
  /// read-only.
  /// </summary>
  public IReadOnlyList<string> UnmodeledBindings
    => [.. this.LiveStatements
      .Where(s => s.Kind == DesignStatementKind.Opaque && s.Original is ExpressionStatementSyntax { Expression: InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Bind" or "BindPath" or "BindDataContext" } } })
      .Select(s => s.Text)];

  /// <summary>Finds the binding of a component's property.</summary>
  public DesignBinding? FindBinding(string component, string property) => this.FindBindingStatement(component, property)?.Binding;

  /// <summary>
  /// Adds a binding as one <c>Bind</c> statement after the last binding, or after the components are set up
  /// (before <c>OnComponentsInitialized()</c>). The file gets <c>using Hawkynt.NativeForms.ComponentModel;</c>
  /// when it has none.
  /// </summary>
  /// <exception cref="ArgumentException">The target is unknown, or a name or expression is not valid.</exception>
  /// <exception cref="InvalidOperationException">The property is bound already.</exception>
  public void AddBinding(DesignBinding binding) {
    ArgumentNullException.ThrowIfNull(binding);
    this.ThrowIfUnknown(binding.Target, nameof(binding));
    binding.Validate();
    if (this.FindBindingStatement(binding.Target, binding.TargetProperty) is not null)
      throw new InvalidOperationException($"'{binding.Target}.{binding.TargetProperty}' is bound already.");

    this.EnsureSeeded();
    var statement = new DesignStatement(DesignStatementKind.Binding, binding.Target, binding.TargetProperty) { Binding = binding };
    statement.Renderer = () => this.RenderBinding(statement);
    _statements.Insert(this.BindingIndex(), statement);
  }

  /// <summary>
  /// Replaces the binding of a component's property (the new one may bind another property of the same
  /// component); the statement stays where it is.
  /// </summary>
  /// <exception cref="ArgumentException">The new binding is not valid or targets another component.</exception>
  /// <exception cref="InvalidOperationException">There is no such binding, or the new property is bound already.</exception>
  public void SetBinding(string component, string property, DesignBinding binding) {
    ArgumentNullException.ThrowIfNull(binding);
    this.ThrowIfErrors();
    var statement = this.FindBindingStatement(component, property) ?? throw new InvalidOperationException($"'{component}.{property}' is not bound.");
    if (binding.Target != component)
      throw new ArgumentException("A binding cannot move to another component; remove it and add a new one.", nameof(binding));

    binding.Validate();
    if (binding.TargetProperty != property && this.FindBindingStatement(component, binding.TargetProperty) is not null)
      throw new InvalidOperationException($"'{component}.{binding.TargetProperty}' is bound already.");

    if (statement.Binding == binding)
      return;

    statement.Binding = binding;
    statement.Member = binding.TargetProperty;
    if (statement.Original is { } original) {
      statement.Edits.Clear();
      statement.Edits.Add((original.Span, this.RenderBinding(statement)));
    }
  }

  /// <summary>Removes the binding of a component's property: only its statement's lines go.</summary>
  /// <returns>Whether the binding existed.</returns>
  public bool RemoveBinding(string component, string property) {
    this.ThrowIfErrors();
    if (this.FindBindingStatement(component, property) is not { } statement)
      return false;

    this.Remove(statement);
    return true;
  }

  private DesignStatement? FindBindingStatement(string component, string property)
    => this.LiveStatements.FirstOrDefault(s => s.Kind == DesignStatementKind.Binding && s.Target == component && s.Binding!.TargetProperty == property);

  private string RenderBinding(DesignStatement statement)
    => statement.Binding!.Render(this.Ref, statement.Target == RootName ? "this" : this.Ref(statement.Target!));

  /// <summary>After the last binding; else before <c>OnComponentsInitialized()</c>; else at the end.</summary>
  private int BindingIndex() {
    var last = _statements.FindLastIndex(s => !s.Removed && s.Kind == DesignStatementKind.Binding);
    if (last >= 0)
      return last + 1;

    var hook = _statements.FindIndex(s => !s.Removed && s.Kind == DesignStatementKind.ComponentsInitialized);
    return hook >= 0 ? hook : _statements.Count;
  }

  /// <summary>Whether a new binding needs the using directive of <see cref="BindingNamespace"/>.</summary>
  private bool NeedsBindingUsing() {
    if (!_statements.Exists(s => !s.Removed && s.Original is null && s.Kind == DesignStatementKind.Binding))
      return false;

    if (_class is null)
      return true;

    var root = _class.SyntaxTree.GetCompilationUnitRoot();
    return !root.DescendantNodes(n => n is CompilationUnitSyntax or BaseNamespaceDeclarationSyntax).OfType<UsingDirectiveSyntax>()
      .Any(u => u.Alias is null && u.StaticKeyword.IsKind(SyntaxKind.None) && u.Name?.ToString() == BindingNamespace);
  }

  /// <summary>The using directive goes after the file's last top-level one, or first in the file.</summary>
  private void AddBindingUsing(List<(int, int, string)> edits) {
    if (!this.NeedsBindingUsing())
      return;

    var root = _class!.SyntaxTree.GetCompilationUnitRoot();
    var directive = $"using {BindingNamespace};";
    if (root.Usings.LastOrDefault() is { } last) {
      var position = last.FullSpan.End;
      var lead = _text[position - 1] == '\n' ? "" : _newLine;
      edits.Add((position, position, lead + directive + _newLine));
      return;
    }

    var start = root.FullSpan.Start;
    if (_text.Length > 0 && _text[0] == '\uFEFF')
      ++start;

    edits.Add((start, start, directive + _newLine + _newLine));
  }
}
