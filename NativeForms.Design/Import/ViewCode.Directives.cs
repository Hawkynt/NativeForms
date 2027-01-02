using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// Members of a view's class among preprocessor directives (#1252). Directives before a member are none of its own. One that has
/// whole <c>#if</c> and <c>#region</c> blocks in it is taken with them. One that an <c>#if</c> is around exists in some builds only,
/// and is reported, also when it is in a branch that is off.
/// </summary>
internal sealed partial class ViewCode {
  /// <summary>The two builds a converted project has: its project file defines no constants but those of the SDK.</summary>
  private static readonly CSharpParseOptions[] _configurations = [.. new string[][] { [], ["DEBUG"] }
    .Select(static more => CSharpParseOptions.Default.WithPreprocessorSymbols((string[])[.. ProjectConversion.SdkSymbols, .. more]))];

  /// <summary>The methods of each view that were not taken: where they are, and why.</summary>
  private readonly Dictionary<(MarkupView View, string Name), string> _refused = [];

  /// <summary>Why an event has no handler.</summary>
  private string WhyMissing(MarkupView view, string handler) => _refused.GetValueOrDefault((view, handler)) ?? "Handler was not found.";

  /// <summary>
  /// The members of a class with the line of the <c>#if</c> around each, those of the branches that are off as well. The
  /// positions are those of the original text.
  /// </summary>
  private static IEnumerable<(MemberDeclarationSyntax Member, int? Condition)> MembersOf(ClassDeclarationSyntax type) {
    if (!type.ContainsDirectives)
      return type.Members.Select(static m => (m, (int?)null));

    var text = type.SyntaxTree.GetText();
    var around = new List<(TextSpan Span, int Line)>();
    var start = type.SpanStart;
    // A condition in another one shows once the directives of the outer one are out of the way.
    while (ConditionsAround(type).FirstOrDefault(c => !around.Exists(a => a.Span == c.Span)) is { Lines: { } lines } condition) {
      around.Add((condition.Span, text.Lines.GetLinePosition(condition.Span.Start).Line + 1));
      var characters = type.SyntaxTree.ToString().ToCharArray();
      foreach (var line in lines)
        characters.AsSpan(line.Start, line.Length).Fill(' ');
      var open = CSharpSyntaxTree.ParseText(new string(characters)).GetCompilationUnitRoot().DescendantNodes().OfType<ClassDeclarationSyntax>().FirstOrDefault(t => t.SpanStart == start);
      // Branches that are no whole members stay as they are.
      if (open is not null && open.Span == type.Span && Errors(open) <= Errors(type))
        type = open;
    }

    return type.Members.Select(m => (m, around.Where(a => a.Span.Contains(m.Span)).Select(static a => (int?)a.Line).FirstOrDefault()));

    static int Errors(SyntaxNode node) => node.GetDiagnostics().Count(static d => d.Severity == DiagnosticSeverity.Error);
  }

  /// <summary>The conditions of a class with every directive between its members: from <c>#if</c> to <c>#endif</c>, and the directives themselves.</summary>
  private static IEnumerable<(TextSpan Span, TextSpan[] Lines)> ConditionsAround(ClassDeclarationSyntax type)
    => DirectivesIn(type).OfType<IfDirectiveTriviaSyntax>().Select(static d => d.GetRelatedDirectives())
      .Where(related => related[^1] is EndIfDirectiveTriviaSyntax && related.All(d => type.OpenBraceToken.Span.End <= d.SpanStart && d.SpanStart < type.CloseBraceToken.SpanStart && !type.Members.Any(m => m.Span.Contains(d.SpanStart))))
      .Select(static related => (TextSpan.FromBounds(related[0].SpanStart, related[^1].Span.End), related.Select(static d => TextSpan.FromBounds(d.SpanStart, d.EndOfDirectiveToken.SpanStart)).ToArray()));

  private static IEnumerable<DirectiveTriviaSyntax> DirectivesIn(SyntaxNode node)
    => node.DescendantTrivia(descendIntoTrivia: true).Select(static t => t.GetStructure()).OfType<DirectiveTriviaSyntax>();

  /// <summary>What keeps a member from being taken because of directives, or <see langword="null"/>.</summary>
  private static string? Obstacle(MemberDeclarationSyntax member, int? condition) {
    if (condition is { } line)
      return string.Create(System.Globalization.CultureInfo.InvariantCulture, $"The #if in line {line} is around it, so only some builds have it.");

    var own = member.ContainsDirectives ? DirectivesIn(member).Where(d => member.Span.Contains(d.SpanStart)).ToArray() : [];
    if (own.Length == 0)
      return null;
    if (own.Any(d => d is BranchingDirectiveTriviaSyntax or EndIfDirectiveTriviaSyntax or RegionDirectiveTriviaSyntax or EndRegionDirectiveTriviaSyntax
        && (d.GetRelatedDirectives() is not { Count: > 1 } related || related.Any(r => !member.Span.Contains(r.SpanStart)))))
      return "An #if or #region begins in it and ends outside, or the other way round.";

    var text = member.ToString();
    return _configurations.Any(o => SyntaxFactory.ParseMemberDeclaration(text, options: o) is not { } whole || HasErrors(whole))
      ? "Not every branch of its #if is complete code." : null;
  }

  /// <summary>Whether the text of a member has errors; those of a directive before it do not count.</summary>
  private static bool HasErrors(MemberDeclarationSyntax member)
    => member.ContainsDiagnostics && member.GetDiagnostics().Any(d => d.Severity == DiagnosticSeverity.Error && d.Location.SourceSpan.IntersectsWith(member.Span));
}
