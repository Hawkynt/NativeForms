using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// The files with the code of a view (#1251). XAML ties a view to its class by <c>x:Class</c>: the class can be in a file of
/// any name, and in several. Without such a class, and for WebForms, the file named after the view counts.
/// </summary>
internal sealed partial class ViewCode {
  private readonly Dictionary<MarkupView, List<string>> _files = [];
  private readonly HashSet<string> _codeBehind = new(ProjectImporter.Paths);

  /// <summary>The views a part of whose class says that it is an <c>INotifyPropertyChanged</c>.</summary>
  private readonly HashSet<MarkupView> _notifying = [];

  /// <summary>The names of the types of the project.</summary>
  private readonly HashSet<string> _declared = new(StringComparer.Ordinal);

  /// <summary>Where the classes of the views are in their files.</summary>
  private readonly Dictionary<string, List<TextSpan>> _taken = new(ProjectImporter.Paths);

  /// <summary>The other types in the files with the code of a view: the file, and its text without the classes of the views.</summary>
  internal readonly Dictionary<string, string> Neighbours = new(ProjectImporter.Paths);

  /// <summary>Whether the file has code of a view, which goes into the converted class.</summary>
  internal bool IsCodeBehind(string file) => _codeBehind.Contains(file);

  /// <summary>Finds the files with the code of each view.</summary>
  internal void Find(List<MarkupView> views, IEnumerable<string> files) {
    // Platforms can have a view each for one class. Only the names of the files say then whose code it is.
    var byClass = views.Where(static v => v.CodeClass is not null).GroupBy(static v => v.CodeClass!).Where(static g => g.Count() == 1).ToDictionary(static g => g.Key, static g => g.First());
    foreach (var view in views) {
      _files[view] = [view.Path + ".cs"];
      _codeBehind.Add(view.Path + ".cs");
    }

    foreach (var file in files) {
      if (IsGenerated(file))
        continue;
      var unit = CSharpSyntaxTree.ParseText(File.ReadAllText(Path.Combine(root, file))).GetCompilationUnitRoot();
      _global.UnionWith(UsingsIn(unit, onlyGlobal: true));
      _declared.UnionWith(unit.DescendantNodes().OfType<BaseTypeDeclarationSyntax>().Select(static t => t.Identifier.ValueText));
      foreach (var group in unit.DescendantNodes().OfType<ClassDeclarationSyntax>().GroupBy(FullName))
        if (byClass.TryGetValue(group.Key, out var view) && !ProjectImporter.Paths.Equals(view.Path + ".cs", file)) {
          _files[view].Add(file);
          _codeBehind.Add(file);
          this.NoteNotifier(view, [.. group]);
        }
    }
  }

  /// <summary>The types a file means by a name WPF has too: those of the project, and those of other namespaces it uses.</summary>
  private HashSet<string> TypesBeside(CompilationUnitSyntax unit) {
    var result = new HashSet<string>(_declared, StringComparer.Ordinal);
    foreach (var used in unit.DescendantNodes().OfType<UsingDirectiveSyntax>())
      if (used.Alias is { Name.Identifier.ValueText: var alias })
        result.Add(alias);
      else if (used.Name?.ToString() switch { "System.Drawing" => "Image", "System.Globalization" => "Calendar", _ => null } is { } name)
        result.Add(name);
    return result;
  }

  private static bool IsGenerated(string file)
    => file.EndsWith(".Designer.cs", StringComparison.OrdinalIgnoreCase) || file.EndsWith(".g.cs", StringComparison.OrdinalIgnoreCase) || file.EndsWith(".g.i.cs", StringComparison.OrdinalIgnoreCase);

  private void NoteNotifier(MarkupView view, ClassDeclarationSyntax[] parts) {
    if (parts.Any(static t => t.BaseList?.Types.Any(static b => b.Type.ToString().Split('.')[^1] == "INotifyPropertyChanged") == true))
      _notifying.Add(view);
  }

  /// <summary>The parts of the view's class among the classes of a file; where there is none, the file is the view's by its name.</summary>
  private static ClassDeclarationSyntax[] PartsOf(MarkupView view, ClassDeclarationSyntax[] classes, ClassDeclarationSyntax named)
    => classes.Where(t => FullName(t) == view.CodeClass).ToArray() is { Length: > 0 } parts ? parts : [named];

  /// <summary>The name of a class with its namespace, or with the class it is in.</summary>
  private static string FullName(BaseTypeDeclarationSyntax type)
    => string.Join('.', type.Ancestors().Reverse().Select(static a => a switch {
      BaseNamespaceDeclarationSyntax space => string.Concat(space.Name.ToString().Where(static c => c != '@' && !char.IsWhiteSpace(c))),
      BaseTypeDeclarationSyntax outer => outer.Identifier.ValueText,
      _ => "",
    }).Where(static n => n.Length > 0).Append(type.Identifier.ValueText));

  /// <summary>Whether a file of code has the class a XAML file names.</summary>
  internal static bool Belongs(string code, string view)
    => ClassOfView().Match(File.ReadAllText(view)) is { Success: true } name
      && CSharpSyntaxTree.ParseText(File.ReadAllText(code)).GetCompilationUnitRoot().DescendantNodes().OfType<ClassDeclarationSyntax>().Any(t => FullName(t) == name.Groups[1].Value);

  [GeneratedRegex("""\bx:Class\s*=\s*["']\s*([^"'\s]+)""", RegexOptions.CultureInvariant)]
  private static partial Regex ClassOfView();

  /// <summary>Takes the types beside the classes of the views, once every view is read.</summary>
  internal void AddNeighbours() {
    foreach (var (file, taken) in _taken) {
      var text = File.ReadAllText(Path.Combine(root, file));
      var unit = CSharpSyntaxTree.ParseText(text).GetCompilationUnitRoot();
      if (taken.Count > 0 && TypesOf(unit).Any(t => !taken.Contains(t.Span)))
        this.Neighbours.Add(file, Blank(text, TypesOf(unit).Where(t => taken.Contains(t.Span))));
    }
  }

  /// <summary>
  /// Takes out what does not compile: the usings of namespaces that are not there first, then the types, each with a report
  /// entry. The lines stay where they are in the original.
  /// </summary>
  private void DropNeighbours(SyntaxTree tree, Diagnostic[] errors) {
    var unit = tree.GetCompilationUnitRoot();
    var nodes = errors.Select(e => (Error: e, Node: unit.FindNode(e.Location.SourceSpan))).ToArray();
    SyntaxNode[] lost = [.. nodes.Select(static n => n.Node.FirstAncestorOrSelf<UsingDirectiveSyntax>()).OfType<UsingDirectiveSyntax>().Distinct()];
    if (lost.Length == 0) {
      var types = TypesOf(unit).ToArray();
      lost = [.. types.Where(t => nodes.Any(n => t.FullSpan.Contains(n.Error.Location.SourceSpan)))];
      // An error outside every type is one of the file.
      if (lost.Length == 0)
        lost = types;
      foreach (var type in lost)
        this.Attention(tree.FilePath, type.GetLocation().GetLineSpan().StartLinePosition.Line + 1, type is BaseTypeDeclarationSyntax named ? named.Identifier.ValueText : ((DelegateDeclarationSyntax)type).Identifier.ValueText,
          (nodes.FirstOrDefault(n => type.FullSpan.Contains(n.Error.Location.SourceSpan)).Error ?? errors[0]).GetMessage());
      if (lost.Length == types.Length) {
        this.Neighbours.Remove(tree.FilePath);
        return;
      }
    }

    this.Neighbours[tree.FilePath] = Blank(tree.ToString(), lost);
  }

  /// <summary>The <see cref="Neighbours"/> as the project gets them: without the lines of what is gone.</summary>
  internal IEnumerable<(string File, string Source)> NeighbourSources() {
    foreach (var (file, text) in this.Neighbours) {
      var before = File.ReadAllText(Path.Combine(root, file)).Split('\n');
      var kept = new List<string>();
      var isGone = false;
      foreach (var (line, old) in text.Split('\n').Zip(before)) {
        isGone = string.IsNullOrWhiteSpace(line) && (isGone || !string.IsNullOrWhiteSpace(old));
        if (!isGone)
          kept.Add(line);
      }

      yield return (file, string.Join('\n', kept));
    }
  }

  /// <summary>The types of a file that are in no other type.</summary>
  private static IEnumerable<MemberDeclarationSyntax> TypesOf(CompilationUnitSyntax unit)
    => unit.DescendantNodes(static n => n is CompilationUnitSyntax or BaseNamespaceDeclarationSyntax).OfType<MemberDeclarationSyntax>().Where(static m => m is BaseTypeDeclarationSyntax or DelegateDeclarationSyntax);

  /// <summary>The text with spaces for the nodes and their documentation; its lines stay.</summary>
  private static string Blank(string text, IEnumerable<SyntaxNode> nodes) {
    var characters = text.ToCharArray();
    foreach (var node in nodes) {
      var start = node.GetLeadingTrivia().Where(static t => t.HasStructure && t.GetStructure() is DocumentationCommentTriviaSyntax).Select(static t => t.FullSpan.Start).DefaultIfEmpty(node.SpanStart).First();
      foreach (ref var c in characters.AsSpan(start..node.Span.End))
        if (c is not ('\r' or '\n'))
          c = ' ';
    }
    return new(characters);
  }
}
