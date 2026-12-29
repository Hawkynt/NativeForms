using System.Text;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// The code the constants of a build switch off (#1145): <c>#if DEBUG</c>, the other side of an <c>#if … #else</c>.
/// A conversion sees one build. The others it takes to reach every branch are converted too, and
/// <see cref="Merge"/> puts their branches into the first one's text.
/// </summary>
internal static partial class ConditionalCode {
  /// <summary>The most further builds converted for one project; each costs a whole conversion.</summary>
  private const int MostBuilds = 6;

  /// <summary>The most constants of one branch's conditions tried in every combination.</summary>
  private const int MostNames = 8;

  /// <summary>One build: the constants it differs in from the project's own, and all it is compiled with.</summary>
  /// <param name="Symbols">Every constant defined.</param>
  /// <param name="Changed">The differing constants, whether each is defined, in name order.</param>
  internal sealed record Build(IReadOnlyCollection<string> Symbols, IReadOnlyList<(string Name, bool Defined)> Changed) {
    /// <summary>The condition that holds in this build and not in the project's own.</summary>
    public string Condition => string.Join(" && ", this.Changed.Select(c => c.Defined ? c.Name : "!" + c.Name));
  }

  /// <summary>Constants no build of the converted project chooses: those of its framework, and those the import keeps original code under.</summary>
  [GeneratedRegex("^(NET|NETFRAMEWORK|NETSTANDARD|NETCOREAPP|WINDOWS|NETFX_CORE|WINDOWS_UWP|NET[0-9].*|NETSTANDARD[0-9].*|NETCOREAPP[0-9].*|WINDOWS[0-9].*|WINFORMS_ORIGINAL|VISUALBASIC_ORIGINAL)$")]
  private static partial Regex GivenNames();

  /// <summary>One stretch of a file between two directives of its conditions.</summary>
  /// <param name="Opening">The directive line that opens it; empty for the first.</param>
  /// <param name="Text">The text after that line.</param>
  /// <param name="Active">Whether the build compiles it.</param>
  /// <param name="Conditions">What must hold for it, from the outside in.</param>
  private sealed record Stretch(string Opening, string Text, bool Active, IReadOnlyList<(ExpressionSyntax Condition, bool Holds)> Conditions);

  /// <summary>The further builds that compile the branches <paramref name="symbols"/> switch off, the fewest changes first.</summary>
  internal static IReadOnlyList<Build> Builds(IReadOnlyDictionary<string, string> sources, IReadOnlyCollection<string> symbols, MigrationReport report, string project, CancellationToken token) {
    var own = symbols.ToHashSet(StringComparer.Ordinal);
    var builds = new List<Build>();
    foreach (var (file, text) in sources.Where(s => IsConditional(s.Key, s.Value)).OrderBy(s => s.Key, StringComparer.Ordinal)) {
      token.ThrowIfCancellationRequested();
      // A constant the file defines itself is no choice of the build.
      var tree = CSharpSyntaxTree.ParseText(text, Options(own), cancellationToken: token);
      var local = tree.GetRoot(token).DescendantTrivia(descendIntoTrivia: true).Select(t => t.GetStructure()).Select(d => d switch {
        DefineDirectiveTriviaSyntax define => define.Name.ValueText,
        UndefDirectiveTriviaSyntax undefine => undefine.Name.ValueText,
        _ => null,
      }).OfType<string>().ToHashSet(StringComparer.Ordinal);
      foreach (var stretch in Stretches(tree, token).Where(s => !s.Active && s.Text.AsSpan().ContainsAnyExcept(" \t\r\n"))) {
        var names = stretch.Conditions.SelectMany(c => c.Condition.DescendantNodesAndSelf().OfType<IdentifierNameSyntax>()).Select(i => i.Identifier.ValueText)
          .Distinct(StringComparer.Ordinal).Where(n => !GivenNames().IsMatch(n) && !local.Contains(n)).Order(StringComparer.Ordinal).ToArray();
        if (names.Length is 0 or > MostNames || builds.Any(b => Reaches(stretch, b.Symbols)))
          continue;
        if (builds.Count == MostBuilds) {
          report.Add(new(project, 0, "#if", MigrationOutcome.NeedsAttention,
            $"Only the code of {MostBuilds + 1} combinations of the project's constants was converted; code under {string.Join(", ", names)} in {file} and after it keeps its Windows Forms names."));
          return builds;
        }
        for (var changes = 1; changes <= names.Length; ++changes) {
          var found = Enumerable.Range(1, (1 << names.Length) - 1).Where(m => System.Numerics.BitOperations.PopCount((uint)m) == changes)
            .Select(m => names.Where((_, i) => (m & 1 << i) != 0).Select(n => (Name: n, Defined: !own.Contains(n))).ToArray())
            .Select(changed => new Build([.. own.Except(changed.Select(c => c.Name)).Concat(changed.Where(c => c.Defined).Select(c => c.Name))], changed))
            .FirstOrDefault(b => Reaches(stretch, b.Symbols));
          if (found is null)
            continue;
          builds.Add(found);
          break;
        }
      }
    }

    return builds;
  }

  /// <summary>
  /// The text of <paramref name="own"/> with the branches it does not compile taken from the first of
  /// <paramref name="others"/> that does. Where a build's conversion also changed code every build shares (a member
  /// added for the branch), its lines go under the build's condition. Shared code that only fails in another build, for
  /// a constant nobody leaves out, stays as it is.
  /// </summary>
  /// <returns>The merged text, or <see langword="null"/> when the texts have no common structure to merge by.</returns>
  internal static string? Merge(string own, IReadOnlyCollection<string> symbols, IReadOnlyList<(Build Build, string Text)> others, CancellationToken token) {
    var stretches = Stretches(own, symbols, token);
    var further = others.Select(o => (o.Build, Stretches: Stretches(o.Text, o.Build.Symbols, token))).ToArray();
    if (further.Any(f => f.Stretches.Count != stretches.Count))
      return null;

    var newLine = own.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
    var result = new StringBuilder(own.Length * 2);
    var expected = further.Select(_ => new StringBuilder(own.Length)).ToArray();
    for (var i = 0; i < stretches.Count; ++i) {
      var from = stretches[i].Active ? -1 : Array.FindIndex(further, f => f.Stretches[i].Active);
      var basis = from < 0 ? stretches[i].Text : further[from].Stretches[i].Text;
      var different = new List<(string Condition, string Text)>();
      for (var at = 0; at < further.Length; ++at) {
        var (build, other) = (further[at].Build, further[at].Stretches[i]);
        var differs = other.Active && other.Text != basis && Guards(other.Text) <= Guards(basis);
        if (differs)
          different.Add((build.Condition, other.Text));
        expected[at].Append(stretches[i].Opening).Append(differs ? other.Text : basis);
      }
      result.Append(stretches[i].Opening).Append(different.Count == 0 ? basis : Conditional(basis, different, newLine));
    }

    var merged = result.ToString();
    // The proof: each build reads the merged text as it reads its own conversion.
    return Reads(merged, own, symbols, token) && further.Zip(expected).All(f => Reads(merged, f.Second.ToString(), f.First.Build.Symbols, token)) ? merged : null;
  }

  /// <summary>
  /// The report entries of <paramref name="other"/> about branches only that build compiles. An entry names a line of the
  /// source or of the converted file; one <paramref name="own"/> has as well is about code both compile.
  /// </summary>
  internal static IEnumerable<MigrationItem> Entries(MigrationReport other, IReadOnlySet<MigrationItem> own, Build build, IReadOnlyCollection<string> symbols, IReadOnlyDictionary<string, string> before, IReadOnlyDictionary<string, string> after, CancellationToken token) {
    foreach (var file in other.Items.GroupBy(i => i.File, ProjectImporter.Paths)) {
      if (!after.TryGetValue(file.Key, out var converted))
        continue;
      var lines = Added(converted);
      if (before.TryGetValue(file.Key, out var original))
        lines.UnionWith(Added(original));
      foreach (var item in file.Where(i => lines.Contains(i.Line) && !own.Contains(i)))
        yield return item with { Detail = $"With {build.Condition}: {item.Detail}" };
    }

    HashSet<int> Added(string text) {
      var lines = new HashSet<int>();
      var line = 1;
      foreach (var (ours, theirs) in Stretches(text, symbols, token).Zip(Stretches(text, build.Symbols, token))) {
        var start = line;
        line += ours.Opening.Count(c => c == '\n') + ours.Text.Count(c => c == '\n');
        if (!ours.Active && theirs.Active)
          lines.UnionWith(Enumerable.Range(start, line - start));
      }
      return lines;
    }
  }

  /// <summary>
  /// <paramref name="text"/> cut at the directives of its conditions, except the guards the conversion writes
  /// (<see cref="WinFormsFallbacks.OriginalSymbol"/>): those differ from build to build.
  /// </summary>
  private static List<Stretch> Stretches(string text, IEnumerable<string> symbols, CancellationToken token)
    => Stretches(CSharpSyntaxTree.ParseText(text, Options(symbols), cancellationToken: token), token);

  private static List<Stretch> Stretches(SyntaxTree tree, CancellationToken token) {
    var text = tree.GetText(token);
    var result = new List<Stretch>();
    var open = new Stack<(bool Guard, List<(ExpressionSyntax Condition, bool Holds)> Conditions)>();
    var active = new Stack<bool>([true]);
    var start = 0;
    var (opening, isActive) = ("", true);
    IReadOnlyList<(ExpressionSyntax, bool)> conditions = [];
    foreach (var directive in tree.GetRoot(token).DescendantTrivia(descendIntoTrivia: true).Select(t => t.GetStructure()).OfType<DirectiveTriviaSyntax>()) {
      switch (directive) {
        case IfDirectiveTriviaSyntax condition:
          open.Push((condition.Condition is IdentifierNameSyntax { Identifier.ValueText: WinFormsFallbacks.OriginalSymbol }, [(condition.Condition, true)]));
          active.Push(condition.BranchTaken);
          break;
        case ElifDirectiveTriviaSyntax or ElseDirectiveTriviaSyntax when open.Count > 0:
          var chain = open.Peek().Conditions;
          chain[^1] = (chain[^1].Condition, false);
          if (directive is ElifDirectiveTriviaSyntax next)
            chain.Add((next.Condition, true));
          active.Pop();
          active.Push(((BranchingDirectiveTriviaSyntax)directive).BranchTaken);
          break;
        case EndIfDirectiveTriviaSyntax when open.Count > 0:
          active.Pop();
          break;
        default:
          continue;
      }

      var guard = open.Peek().Guard;
      if (directive is EndIfDirectiveTriviaSyntax)
        open.Pop();
      if (guard)
        continue;

      var line = text.Lines.GetLineFromPosition(directive.SpanStart);
      result.Add(new(opening, text.ToString(Microsoft.CodeAnalysis.Text.TextSpan.FromBounds(start, line.Start)), isActive, conditions));
      opening = text.ToString(line.SpanIncludingLineBreak);
      start = line.EndIncludingLineBreak;
      isActive = active.All(static a => a);
      conditions = [.. open.Reverse().SelectMany(static o => o.Conditions)];
    }
    result.Add(new(opening, text.ToString(Microsoft.CodeAnalysis.Text.TextSpan.FromBounds(start, text.Length)), isActive, conditions));
    return result;
  }

  private static bool Reaches(Stretch stretch, IReadOnlyCollection<string> symbols) => stretch.Conditions.All(c => Holds(c.Condition, symbols) == c.Holds);

  private static bool Holds(ExpressionSyntax condition, IReadOnlyCollection<string> symbols) => condition switch {
    IdentifierNameSyntax name => symbols.Contains(name.Identifier.ValueText),
    LiteralExpressionSyntax literal => literal.IsKind(SyntaxKind.TrueLiteralExpression),
    ParenthesizedExpressionSyntax inner => Holds(inner.Expression, symbols),
    PrefixUnaryExpressionSyntax not => !Holds(not.Operand, symbols),
    BinaryExpressionSyntax both => (both.Kind(), Holds(both.Left, symbols), Holds(both.Right, symbols)) switch {
      (SyntaxKind.LogicalAndExpression, var left, var right) => left && right,
      (SyntaxKind.LogicalOrExpression, var left, var right) => left || right,
      (SyntaxKind.EqualsExpression, var left, var right) => left == right,
      (_, var left, var right) => left != right,
    },
    _ => false,
  };

  /// <summary>How many statements the conversion kept as the original in <paramref name="text"/>.</summary>
  private static int Guards(string text) => Lines(text).Count(static l => l.TrimStart().StartsWith("#if " + WinFormsFallbacks.OriginalSymbol, StringComparison.Ordinal));

  /// <summary>The lines with their ends.</summary>
  private static List<string> Lines(string text) {
    var lines = new List<string>();
    for (var start = 0; start < text.Length;) {
      var end = text.IndexOf('\n', start) is var at && at < 0 ? text.Length : at + 1;
      lines.Add(text[start..end]);
      start = end;
    }
    return lines;
  }

  /// <summary>Whether every condition and region <paramref name="text"/> opens closes in it.</summary>
  private static bool IsBalanced(string text) {
    var depth = 0;
    foreach (var line in Lines(text)) {
      var directive = line.TrimStart();
      if (directive.StartsWith("#if", StringComparison.Ordinal) || directive.StartsWith("#region", StringComparison.Ordinal))
        ++depth;
      else if (directive.StartsWith("#end", StringComparison.Ordinal))
        --depth;
      if (depth < 0 || depth == 0 && directive.StartsWith("#el", StringComparison.Ordinal))
        return false;
    }
    return depth == 0;
  }

  /// <summary><paramref name="basis"/> with the lines the others lack or add under their conditions.</summary>
  private static string Conditional(string basis, List<(string Condition, string Text)> others, string newLine) {
    var lines = Lines(basis);
    var removed = new List<string>[lines.Count];
    var added = new SortedDictionary<int, List<(string Text, List<string> Conditions)>>();
    foreach (var (condition, text) in others) {
      var other = Lines(text);
      var (toBasis, toOther) = LineMatch.Map(lines, other);
      for (var i = 0; i < lines.Count; ++i)
        if (!Kept(i, toOther[i]))
          (removed[i] ??= []).Add(condition);

      var at = 0;
      var block = new StringBuilder();
      for (var i = 0; i <= other.Count; ++i) {
        if (i < other.Count && !Kept(toBasis[i], i)) {
          block.Append(other[i]);
          continue;
        }
        if (block.Length > 0) {
          var blocks = added.TryGetValue(at, out var known) ? known : added[at] = [];
          if (blocks.Find(b => b.Text == block.ToString()) is { Conditions: { } conditions })
            conditions.Add(condition);
          else
            blocks.Add((block.ToString(), [condition]));
          block.Clear();
        }
        if (i < other.Count)
          at = toBasis[i] + 1;
      }

      bool Kept(int line, int otherLine) => line >= 0 && otherLine >= 0 && line < lines.Count && otherLine < other.Count
        && toOther[line] == otherLine && toBasis[otherLine] == line && lines[line] == other[otherLine];
    }

    var result = new StringBuilder();
    var balanced = true;
    for (var i = 0; i <= lines.Count; ++i) {
      foreach (var (text, conditions) in added.GetValueOrDefault(i, []))
        Guard(string.Join(" || ", conditions.Select(c => conditions.Count > 1 && c.Contains("&&", StringComparison.Ordinal) ? $"({c})" : c)), text);
      if (i == lines.Count)
        break;
      if (removed[i] is not { } without) {
        result.Append(lines[i]);
        continue;
      }
      var run = new StringBuilder(lines[i]);
      while (i + 1 < lines.Count && removed[i + 1] is { } next && next.SequenceEqual(without) && !added.ContainsKey(i + 1))
        run.Append(lines[++i]);
      Guard(string.Join(" && ", without.Select(c => c.StartsWith('!') && !c.Contains(' ', StringComparison.Ordinal) ? c[1..] : c.Contains(' ', StringComparison.Ordinal) ? $"!({c})" : "!" + c)), run.ToString());
    }
    return balanced ? result.ToString() : Whole();

    // A change that cuts through a guard: the whole stretch, once for each build.
    string Whole() {
      result.Clear();
      for (var i = 0; i < others.Count; ++i)
        Line((i == 0 ? "#if " : "#elif ") + others[i].Condition, others[i].Text);
      Line("#else", basis);
      return result.Append("#endif").Append(newLine).ToString();
    }

    void Line(string directive, string text) {
      result.Append(directive).Append(newLine).Append(text);
      if (!text.EndsWith('\n'))
        result.Append(newLine);
    }

    void Guard(string condition, string text) {
      balanced &= IsBalanced(text);
      if (result.Length > 0 && result[^1] != '\n')
        result.Append(newLine);
      Line("#if " + condition, text);
      result.Append("#endif").Append(newLine);
    }
  }

  /// <summary>Whether a build compiles the same tokens from both texts.</summary>
  private static bool Reads(string merged, string text, IReadOnlyCollection<string> symbols, CancellationToken token) {
    return Tokens(merged).SequenceEqual(Tokens(text), StringComparer.Ordinal);

    IEnumerable<string> Tokens(string code) => CSharpSyntaxTree.ParseText(code, Options(symbols), cancellationToken: token).GetRoot(token).DescendantTokens().Select(static t => t.Text);
  }

  private static bool IsConditional(string file, string text) => file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) && text.Contains("#if", StringComparison.Ordinal);

  private static CSharpParseOptions Options(IEnumerable<string> symbols) => CSharpParseOptions.Default.WithPreprocessorSymbols(symbols);
}
