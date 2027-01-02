using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Hawkynt.NativeForms.Design;

// Which files a simple name like MenuItem means a WinForms type in: the using can be the file's own, a global using of
// another file or the project file's (#1135).
internal static partial class WinFormsLegacy {
  private const string FormsNamespace = "System.Windows.Forms";

  /// <summary>Where the trial conversion puts the sources of referenced projects, whose global usings are their own.</summary>
  private const string ReferencedFolder = "<referenced>/";

  private sealed partial class Project {
    private readonly HashSet<SyntaxTree> _usesForms = [];

    /// <summary>Whether a file uses the WinForms namespace, so that simple names like <c>MenuItem</c> mean WinForms types.</summary>
    public bool UsesForms(SyntaxTree tree) => _usesForms.Contains(tree);

    private void ReadUsings(IReadOnlyList<SyntaxTree> trees, bool formsUsing) {
      foreach (var group in trees.GroupBy(t => t.FilePath.StartsWith(ReferencedFolder, StringComparison.Ordinal))) {
        var files = group.Select(t => (Tree: t, Usings: t.GetRoot().DescendantNodes(n => n is CompilationUnitSyntax or BaseNamespaceDeclarationSyntax).OfType<UsingDirectiveSyntax>().ToList())).ToList();
        var shared = files.SelectMany(f => f.Usings).Where(u => u.GlobalKeyword.IsKind(SyntaxKind.GlobalKeyword)).ToList();
        var everywhere = formsUsing && !group.Key || shared.Any(ImportsForms);
        this.Declared.UnionWith(shared.Where(RenamesRemoved).Select(u => u.Alias!.Name.Identifier.ValueText));
        foreach (var (tree, usings) in files)
          // Beside a namespace-wide import, a WPF file says itself whose MenuItem it means.
          if (usings.Any(ImportsForms) || everywhere && !usings.Any(u => RenamesRemoved(u) || u.Alias is null && Written(u) == "System.Windows.Controls"))
            _usesForms.Add(tree);
      }

      static string? Written(UsingDirectiveSyntax directive) => directive.NamespaceOrType.ToString().Replace("global::", "", StringComparison.Ordinal);
      static bool ImportsForms(UsingDirectiveSyntax directive) => directive.Alias is null && Written(directive) == FormsNamespace;
      static bool RenamesRemoved(UsingDirectiveSyntax directive) => directive.Alias is { Name.Identifier.ValueText: var alias }
        && (Successors.ContainsKey(alias) || Kinds.ContainsKey(alias)) && Written(directive)?.StartsWith(Forms, StringComparison.Ordinal) != true;
    }
  }
}
