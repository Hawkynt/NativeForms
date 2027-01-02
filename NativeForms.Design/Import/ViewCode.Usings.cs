using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// The usings of the files with the code of a view (#491), so that <c>Process</c> or a type of the project means what it did. Those
/// of namespaces the converted project does not have go again. The ones of WPF come only with the types that are there for them.
/// </summary>
internal sealed partial class ViewCode {
  private const string _wpf = "System.Windows";

  /// <summary>The usings every converted file of a view starts with.</summary>
  private static readonly string[] _given = ["System", "Hawkynt.NativeForms", "System.Linq", "System.Collections.Generic", "System.Threading.Tasks", "System.IO"];

  private readonly Dictionary<MarkupView, SortedSet<string>> _usings = [];

  /// <summary>
  /// Whether the runtime of a converted project, .NET 10, has an assembly too: .NET 11, which the importer can run on, brings those of
  /// <c>Microsoft.Extensions</c> along.
  /// </summary>
  private static bool IsInTarget(MetadataReference reference) => !Path.GetFileName(reference.Display ?? "").StartsWith("Microsoft.Extensions.", StringComparison.OrdinalIgnoreCase);

  /// <summary>The usings for every file of the project.</summary>
  private readonly SortedSet<string> _global = new(StringComparer.Ordinal);

  /// <summary>Takes the usings of the project file.</summary>
  internal void AddUsings(IEnumerable<string> namespaces) => _global.UnionWith(namespaces.Where(static n => !n.StartsWith(_wpf, StringComparison.Ordinal) && Array.IndexOf(_given, n) < 0));

  /// <summary>Takes the usings of a file with the code of a view.</summary>
  private void ReadUsings(MarkupView view, CompilationUnitSyntax unit) {
    if (!_usings.TryGetValue(view, out var usings))
      _usings.Add(view, usings = new(_global, StringComparer.Ordinal));
    usings.UnionWith(UsingsIn(unit));
  }

  /// <summary>The usings of a file but WPF's, each as it is written between <c>using</c> and the semicolon.</summary>
  private static IEnumerable<string> UsingsIn(CompilationUnitSyntax unit, bool onlyGlobal = false) {
    foreach (var item in unit.DescendantNodes(static n => n is CompilationUnitSyntax or BaseNamespaceDeclarationSyntax).OfType<UsingDirectiveSyntax>()) {
      var (name, isStatic) = (item.NamespaceOrType.ToString(), item.StaticKeyword.ValueText.Length > 0);
      if (item.ContainsDiagnostics || onlyGlobal && item.GlobalKeyword.ValueText.Length == 0 || name.StartsWith(_wpf, StringComparison.Ordinal) || item.Alias is null && !isStatic && Array.IndexOf(_given, name) >= 0)
        continue;
      yield return $"{(isStatic ? "static " : "")}{(item.Alias is { } alias ? $"{alias.Name} = " : "")}{name}";
    }
  }

  /// <summary>The usings of a view's converted file, without the two every one has.</summary>
  private string UsingsOf(MarkupView view) {
    var usings = new SortedSet<string>(_usings.GetValueOrDefault(view) ?? [], StringComparer.Ordinal);
    if (_members[view].Exists(static m => m.Name == _notifies))
      usings.UnionWith(["System.ComponentModel", "System.Runtime.CompilerServices"]);
    if (_usesInput.Contains(view))
      usings.Add(_input);
    if (view.IsWpf && _members[view].Exists(static m => WpfCode.UsesThreading(m.Source)))
      usings.Add(_wpf + ".Threading");
    // An alias follows the namespaces.
    return string.Concat(usings.OrderBy(static u => u.Contains('=')).Select(static u => $"\nusing {u};"));
  }

  /// <summary>
  /// Takes out the usings that name nothing, and says which type a name means that the toolkit has too: WPF's code knew only the
  /// other one. Returns whether anything changed.
  /// </summary>
  private bool CorrectUsings(MarkupView view, CompilationUnitSyntax unit, IEnumerable<Diagnostic> errors, CSharpCompilation compilation) {
    if (!_usings.TryGetValue(view, out var usings))
      return false;

    var changed = false;
    foreach (var error in errors) {
      var node = unit.FindNode(error.Location.SourceSpan);
      if (node.FirstAncestorOrSelf<UsingDirectiveSyntax>() is { } item)
        changed |= usings.Remove(item.ToString()["using ".Length..^1]);
      else if (error.Id == "CS0104" && node is IdentifierNameSyntax { Identifier.ValueText: var name }
          && usings.Concat(hasUsings ? LaterUsings : []).FirstOrDefault(u => !u.Contains('=') && compilation.GetTypeByMetadataName($"{u}.{name}") is { DeclaredAccessibility: Accessibility.Public }) is { } space)
        changed |= usings.Add($"{name} = {space}.{name}");
    }

    return changed;
  }
}
