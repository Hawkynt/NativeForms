using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// The converted charts and diagrams as declarations over WinForms types: the original's public API under the toolkit's
/// names. The WinForms conversion binds the converted code against it, so it still sees that a chart is a control and that
/// its title has a font.
/// </summary>
internal static class FrameworkControlsStub {
  private const string Chart = FrameworkControls.Charting + ".";
  private const string ChartCompat = "global::" + FrameworkControls.ChartingCompat + ".";
  private const string Diagram = FrameworkControls.Diagrams + ".";

  /// <summary>Members a conversion writes that the original has under no name.</summary>
  private static readonly Dictionary<string, string> Added = new(StringComparer.Ordinal) {
    [Chart + "Chart"] = $"public {ChartCompat}FrameworkChartEvents FrameworkEvents {{ get; }} public {ChartCompat}ChartGridLineStyle GridLineStyle {{ get; set; }} public bool DataLabelsShowNames {{ get; set; }}",
    [Diagram + "DiagramElementEventArgs"] = "public object Subject { get; }",
    [FrameworkControls.ChartingCompat + ".GraphicsChartRenderer"] = $"public static extern GraphicsChartRenderer Registered({Chart}ChartType type);",
    [FrameworkControls.DiagramsCompat + ".GraphicsDiagramRenderer"] = $"public static extern GraphicsDiagramRenderer Registered({Diagram}DiagramType type);",
  };

  internal static string Create(CSharpCompilation library, CancellationToken token) {
    var tree = library.SyntaxTrees[0];
    var model = library.GetSemanticModel(tree);
    var rewriter = new FrameworkControlsRewriter(model, new()) { FullNames = true };
    var types = new Dictionary<string, (string Header, Dictionary<string, string> Members)>(StringComparer.Ordinal);
    foreach (var declaration in tree.GetRoot(token).DescendantNodes().OfType<BaseTypeDeclarationSyntax>().Where(static d => d.Parent is BaseNamespaceDeclarationSyntax)) {
      var symbol = model.GetDeclaredSymbol(declaration, token)!;
      var target = FrameworkControlsTable.TypeName(symbol);
      // Its lists are one generic list here; what stands for a part of the control is the control.
      if (target.Contains('<', StringComparison.Ordinal) || symbol.Name == "DiagramNetworkData")
        continue;

      var visited = (BaseTypeDeclarationSyntax)rewriter.Visit(declaration)!;
      if (!types.TryGetValue(target, out var type)) {
        var keyword = declaration is ClassDeclarationSyntax c ? c.Keyword.ValueText : "enum";
        type = types[target] = ($"{string.Join(' ', declaration.Modifiers.Where(static m => !m.IsKind(SyntaxKind.PartialKeyword)))} {keyword} {{0}} {visited.BaseList}", new(StringComparer.Ordinal));
      }

      var simple = target[(target.LastIndexOf('.') + 1)..];
      if (declaration is EnumDeclarationSyntax values) {
        foreach (var value in values.Members) {
          var name = FrameworkControlsTable.Value((IFieldSymbol)model.GetDeclaredSymbol(value, token)!);
          type.Members.TryAdd(name, name + ",");
        }

        continue;
      }

      var originals = ((TypeDeclarationSyntax)declaration).Members;
      var members = ((TypeDeclarationSyntax)visited).Members;
      for (var i = 0; i < originals.Count; ++i) {
        var member = model.GetDeclaredSymbol(originals[i], token) ?? (originals[i] as EventFieldDeclarationSyntax is { } e ? model.GetDeclaredSymbol(e.Declaration.Variables[0], token) : null);
        var name = member is null or INamedTypeSymbol or IMethodSymbol { MethodKind: not MethodKind.Ordinary } || member.IsStatic ? null : FrameworkControlsTable.Find(member)?.Member.Path is { } path && !path.Contains('.', StringComparison.Ordinal) ? path : member.Name;
        Add(members[i], name);
        // Where an assignment keeps the member the toolkit has under the old name.
        if (name is not null && name != member!.Name && FrameworkControlsTable.Find(member)?.Member.Write is null)
          Add(members[i], member.Name);
        if (member is not null && FrameworkControlsTable.Find(member)?.Member.List is { } list)
          Add(members[i], list);

        void Add(MemberDeclarationSyntax original, string? name) {
          var parameters = original is BaseMethodDeclarationSyntax method ? "(" + string.Join(",", method.ParameterList.Parameters.Select(static p => p.Type!.ToString())) + ")" : "";
          type.Members.TryAdd($"{name ?? member?.Name}{parameters}", Renamed(original, name, simple).NormalizeWhitespace().ToFullString());
        }
      }
    }

    var code = new StringBuilder();
    foreach (var (name, (header, members)) in types) {
      var dot = name.LastIndexOf('.');
      code.Append("namespace ").Append(name, 0, dot).AppendLine(" {")
        .AppendLine("using System; using System.Collections.Generic; using System.Drawing; using System.Drawing.Drawing2D; using System.Drawing.Imaging; using System.Windows.Forms;")
        .Append(header.Replace("{0}", name[(dot + 1)..], StringComparison.Ordinal)).AppendLine(" {");
      if (Added.TryGetValue(name, out var added))
        code.AppendLine(added);
      if (name == Chart + "ChartLegend")
        members["Orientation"] = "public ChartOrientation? Orientation { get; set; }";
      foreach (var member in members.Values)
        code.AppendLine(member);
      code.AppendLine("} }");
    }

    code.AppendLine($$"""
      namespace {{FrameworkControls.Diagrams}} {
      public class DiagramCollection<T> : System.Collections.Generic.List<T> { public extern T BuildTree(); }
      }
      namespace {{FrameworkControls.DiagramsCompat}} {
      public class DiagramList<T> : {{FrameworkControls.Diagrams}}.DiagramCollection<T> { public DiagramList({{Diagram}}DiagramControl owner) { } }
      public static class FrameworkDiagramEvents { public static extern {{Diagram}}DiagramElementEventArgs ElementArgs(object element, System.Drawing.RectangleF bounds); }
      }
      namespace {{FrameworkControls.ChartingCompat}} {
      public class ChartSeriesList : {{Chart}}ChartSeriesCollection { public ChartSeriesList({{Chart}}Chart owner) : base(owner) { } }
      public class ChartPointList : {{Chart}}ChartPointCollection { public ChartPointList({{Chart}}Chart owner) : base(owner) { } }
      public class FrameworkChartEvents {
      public event System.EventHandler<{{ChartCompat}}ChartSelectionEventArgs> SelectionChanged;
      public event System.EventHandler<{{ChartCompat}}ChartZoomEventArgs> ZoomChanged;
      public static extern {{FrameworkControls.Charting}}.ChartPointEventArgs PointArgs({{FrameworkControls.Charting}}.ChartPoint point, {{FrameworkControls.Charting}}.ChartSeries series = null, System.Windows.Forms.MouseButtons button = System.Windows.Forms.MouseButtons.None);
      }
      }
      namespace {{FrameworkControls.Charting}} { public static class ChartRenderers { public static extern void Register(ChartType type, {{ChartCompat}}GraphicsChartRenderer renderer); } }
      namespace {{FrameworkControls.Diagrams}} { public static class DiagramRenderers { public static extern void Register(DiagramType type, global::{{FrameworkControls.DiagramsCompat}}.GraphicsDiagramRenderer renderer); } }
      """);
    return code.ToString();
  }

  private static MemberDeclarationSyntax Renamed(MemberDeclarationSyntax member, string? name, string type) => member switch {
    ConstructorDeclarationSyntax c => c.WithIdentifier(SyntaxFactory.Identifier(type)),
    PropertyDeclarationSyntax p when name is not null => p.WithIdentifier(SyntaxFactory.Identifier(name)),
    MethodDeclarationSyntax m when name is not null => m.WithIdentifier(SyntaxFactory.Identifier(name)),
    EventFieldDeclarationSyntax e when name is not null => e.WithDeclaration(e.Declaration.WithVariables(SyntaxFactory.SingletonSeparatedList(e.Declaration.Variables[0].WithIdentifier(SyntaxFactory.Identifier(name))))),
    _ => member,
  };
}
