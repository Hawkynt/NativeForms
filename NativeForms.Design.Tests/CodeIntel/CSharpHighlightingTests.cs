using System.Diagnostics;
using System.Drawing;
using Microsoft.CodeAnalysis.Classification;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#206: the code view's C# highlighting, lexical (immediate, per line) and semantic (Roslyn's classifier).</summary>
[TestFixture]
[NonParallelizable]
internal sealed class CSharpHighlightingTests {
  private static readonly CSharpColorScheme _Light = CSharpColorScheme.CreateLight();

  private string _folder = null!;

  [SetUp]
  public void CreateFolder() {
    _folder = Path.Combine(Path.GetTempPath(), "nf-highlight-" + Guid.NewGuid().ToString("N")[..12]);
    Directory.CreateDirectory(_folder);
  }

  [TearDown]
  public void DeleteFolder() {
    try {
      Directory.Delete(_folder, recursive: true);
    } catch (IOException) {
    } catch (UnauthorizedAccessException) {
    }
  }

  // Colours every line as the editor does: each line fed the state the previous one left.
  private static List<IReadOnlyList<CodeToken>> TokenizeAll(CSharpLexicalTokenizer lexer, IReadOnlyList<string> lines) {
    List<IReadOnlyList<CodeToken>> result = [];
    var state = CSharpLexicalTokenizer.Normal;
    foreach (var line in lines) {
      var (tokens, end) = lexer.Tokenize(line, state);
      result.Add(tokens);
      state = end;
    }

    return result;
  }

  private static CodeToken? At(IReadOnlyList<CodeToken> tokens, int column) {
    foreach (var token in tokens)
      if (column >= token.Start && column < token.Start + token.Length)
        return token;

    return null;
  }

  private static Color ColorAt(IReadOnlyList<CodeToken> tokens, int offset) => At(tokens, offset)?.Color ?? Color.Empty;

  private async Task<(DesignWorkspace Workspace, DesignCodeServices Services, CodeTextBox Editor, string File)> Open(string code) {
    var file = Path.Combine(_folder, "MyForm.cs");
    File.WriteAllText(file, code);
    var workspace = await DesignWorkspace.LoadAsync(_folder);
    var editor = new CodeTextBox { Text = code };
    return (workspace, DesignCodeServices.Attach(editor, workspace, file, CSharpColorScheme.CreateLight()), editor, file);
  }

  [Test]
  public void Given_AStatement_When_Lexed_Then_KeywordsLiteralsAndCommentsAreColouredAtOnce() {
    var lexer = new CSharpLexicalTokenizer(_Light);
    const string line = "if (count > 1) return \"many\"; // done";

    var (tokens, end) = lexer.Tokenize(line, CSharpLexicalTokenizer.Normal);

    Assert.Multiple(() => {
      Assert.That(ColorAt(tokens, 0), Is.EqualTo(_Light[ClassificationTypeNames.ControlKeyword]), "if");
      Assert.That(At(tokens, 4), Is.Null, "an identifier waits for the semantic pass");
      Assert.That(ColorAt(tokens, line.IndexOf('1')), Is.EqualTo(_Light[ClassificationTypeNames.NumericLiteral]));
      Assert.That(ColorAt(tokens, line.IndexOf("return", StringComparison.Ordinal)), Is.EqualTo(_Light[ClassificationTypeNames.ControlKeyword]));
      Assert.That(At(tokens, line.IndexOf('"'))?.Kind, Is.EqualTo(CodeTokenKind.String), "strings stay strings for bracket matching");
      Assert.That(ColorAt(tokens, line.IndexOf('"')), Is.EqualTo(_Light[ClassificationTypeNames.StringLiteral]));
      Assert.That(At(tokens, line.IndexOf("//", StringComparison.Ordinal))?.Kind, Is.EqualTo(CodeTokenKind.Comment));
      Assert.That(end, Is.EqualTo(CSharpLexicalTokenizer.Normal));
    });
  }

  [Test]
  public void Given_VarAndNew_When_Lexed_Then_BothAreKeywords() {
    var (tokens, _) = new CSharpLexicalTokenizer(_Light).Tokenize("var x = new Button();", CSharpLexicalTokenizer.Normal);

    Assert.Multiple(() => {
      Assert.That(ColorAt(tokens, 0), Is.EqualTo(_Light[ClassificationTypeNames.Keyword]));
      Assert.That(ColorAt(tokens, 8), Is.EqualTo(_Light[ClassificationTypeNames.Keyword]));
    });
  }

  [Test]
  public async Task Given_VarXNewButton_When_Classified_Then_ButtonIsAClassAndXALocal() {
    const string code = """
      using Hawkynt.NativeForms;

      namespace App;

      public partial class MyForm : Form {
        public MyForm() {
          var x = new Button();
          this.Controls.Add(x);
        }
      }
      """;
    var (workspace, services, editor, _) = await this.Open(code);
    using (workspace)
    using (services) {
      // Offsets are the editor's: it joins lines with \n, while a checkout may give this file \r\n.
      var text = editor.Text;
      var line = text.IndexOf("var x", StringComparison.Ordinal);
      var ranges = await services.ClassifyAsync(editor.CurrentSnapshot, 0, text.Length, CancellationToken.None);

      Assert.Multiple(() => {
        Assert.That(ColorAt(ranges, line + "var x = new ".Length), Is.EqualTo(_Light[ClassificationTypeNames.ClassName]), "Button");
        Assert.That(ColorAt(ranges, line + "var ".Length), Is.EqualTo(_Light[ClassificationTypeNames.LocalName]), "x");
        Assert.That(ColorAt(ranges, text.IndexOf("Controls", StringComparison.Ordinal)), Is.EqualTo(_Light[ClassificationTypeNames.PropertyName]));
        Assert.That(ColorAt(ranges, text.IndexOf("Add(", StringComparison.Ordinal)), Is.EqualTo(_Light[ClassificationTypeNames.MethodName]));
        Assert.That(ColorAt(ranges, text.IndexOf("MyForm :", StringComparison.Ordinal)), Is.EqualTo(_Light[ClassificationTypeNames.ClassName]));
        Assert.That(ColorAt(ranges, text.IndexOf("Form {", StringComparison.Ordinal)), Is.EqualTo(_Light[ClassificationTypeNames.ClassName]));
        Assert.That(ranges.Any(r => At([r], text.IndexOf("\"", StringComparison.Ordinal)) is not null), Is.False, "literals stay the lexer's");
      });
    }
  }

  [Test]
  public async Task Given_AnEdit_When_Classified_Then_TheEditorsTextIsPushedAndClassified() {
    var (workspace, services, editor, file) = await this.Open("namespace App; public class A { void M() { } }");
    using (workspace)
    using (services) {
      editor.Text = "namespace App; public class A { void M() { int value = 1; value++; } }";
      var text = editor.Text;
      var ranges = await services.ClassifyAsync(editor.CurrentSnapshot, 0, text.Length, CancellationToken.None);
      var pushed = (await workspace.FindDocument(file)!.GetTextAsync()).ToString();

      Assert.Multiple(() => {
        Assert.That(pushed, Is.EqualTo(text));
        Assert.That(ColorAt(ranges, text.IndexOf("value", StringComparison.Ordinal)), Is.EqualTo(_Light[ClassificationTypeNames.LocalName]),
          "a contextual keyword the lexer coloured is an identifier here");
        Assert.That(File.ReadAllText(file), Does.Not.Contain("value"), "nothing is saved");
      });
    }
  }

  [Test]
  public void Given_AMultiLineRawString_When_AMiddleLineIsEdited_Then_AllItsLinesAreStillStringColoured() {
    var lexer = new CSharpLexicalTokenizer(_Light);
    List<string> lines = [
      "var json = \"\"\"",
      "  {",
      "    \"name\": \"value\",",
      "    \"if\": 1",
      "  }",
      "  \"\"\";",
      "var after = 1;",
    ];

    lines[3] = "    \"if\": 1, \"class\": new";
    var tokens = TokenizeAll(lexer, lines);

    Assert.Multiple(() => {
      for (var i = 1; i <= 4; ++i) {
        Assert.That(tokens[i], Has.Count.EqualTo(1), $"line {i}");
        Assert.That(tokens[i][0].Kind, Is.EqualTo(CodeTokenKind.String), $"line {i}");
        Assert.That(tokens[i][0].Length, Is.EqualTo(lines[i].Length), $"line {i}");
      }

      Assert.That(At(tokens[5], 2)?.Kind, Is.EqualTo(CodeTokenKind.String), "the closing quotes");
      Assert.That(At(tokens[5], lines[5].Length - 1), Is.Null, "the semicolon after them is code");
      Assert.That(ColorAt(tokens[6], 0), Is.EqualTo(_Light[ClassificationTypeNames.Keyword]), "var after the string");
    });
  }

  [Test]
  public void Given_InterpolatedRawAndVerbatimStringsAndBlockComments_When_Lexed_Then_TheStateCarriesAcrossLines() {
    var lexer = new CSharpLexicalTokenizer(_Light);
    string[] lines = [
      "var a = $$\"\"\"\"",
      "  {{x}} \"\"\" still",
      "  \"\"\"\"; var b = @\"one",
      "two \"\" three",
      "four\"; /* open",
      "  middle",
      "end */ int c;",
    ];

    var tokens = TokenizeAll(lexer, lines);

    Assert.Multiple(() => {
      Assert.That(tokens[1].Single().Kind, Is.EqualTo(CodeTokenKind.String), "three quotes do not close a four-quote raw string");
      Assert.That(At(tokens[2], lines[2].IndexOf("var", StringComparison.Ordinal))?.Kind, Is.EqualTo(CodeTokenKind.Keyword));
      Assert.That(tokens[3].Single().Kind, Is.EqualTo(CodeTokenKind.String), "an escaped quote stays inside the verbatim string");
      Assert.That(At(tokens[4], 0)?.Kind, Is.EqualTo(CodeTokenKind.String));
      Assert.That(At(tokens[4], lines[4].IndexOf("/*", StringComparison.Ordinal))?.Kind, Is.EqualTo(CodeTokenKind.Comment));
      Assert.That(tokens[5].Single().Kind, Is.EqualTo(CodeTokenKind.Comment));
      Assert.That(At(tokens[6], 0)?.Kind, Is.EqualTo(CodeTokenKind.Comment));
      Assert.That(At(tokens[6], lines[6].IndexOf("int", StringComparison.Ordinal))?.Kind, Is.EqualTo(CodeTokenKind.Keyword));
    });
  }

  [Test]
  public void Given_DocumentationCommentsAndDirectives_When_Lexed_Then_TheyHaveTheirOwnColours() {
    var lexer = new CSharpLexicalTokenizer(_Light);

    var doc = lexer.Tokenize("  /// <summary>Hi</summary>", 0).Tokens;
    var directive = lexer.Tokenize("#if DEBUG", 0).Tokens;

    Assert.Multiple(() => {
      Assert.That(ColorAt(doc, 2), Is.EqualTo(_Light[ClassificationTypeNames.XmlDocCommentText]));
      Assert.That(ColorAt(directive, 0), Is.EqualTo(_Light[ClassificationTypeNames.PreprocessorKeyword]));
    });
  }

  // The gate holds the recolour against a baseline measured on the same runner in the same run: the
  // whole file tokenized once. A hosted runner can be several times slower than a workstation, but both
  // sides slow down together. The two are timed in alternation, so JIT tiering and a busy neighbour
  // affect them alike, and the best of seven of each is compared.
  [Test]
  public void Given_A5000LineFile_When_ALineIsEdited_Then_RecolouringCostsAFractionOfTokenizingTheFile() {
    var (lexer, lines, states) = FiveThousandLines();

    var edit = TimeSpan.MaxValue;
    var whole = TimeSpan.MaxValue;
    for (var run = -1; run < 7; ++run) {
      var recolour = Time(() => RecolourAfterAnEdit(lexer, lines, states, run));
      var all = Time(() => TokenizeFile(lexer, lines));
      if (run < 0)
        continue; // warm-up

      edit = recolour < edit ? recolour : edit;
      whole = all < whole ? all : whole;
    }

    // 90 tokenized lines against 5000: about a 55th, if a line costs the same wherever it is and whatever
    // came before. A tenth leaves a wide margin for noise; a recolour whose cost grows with the file, or
    // a lexer state that makes later lines expensive, does not fit under it.
    TestContext.Out.WriteLine($"recolour: {edit.TotalMilliseconds:0.000} ms, whole file: {whole.TotalMilliseconds:0.000} ms");
    Assert.That(edit.Ticks, Is.LessThan(whole.Ticks / 10));
  }

  // Wall-clock against a fixed number, so advisory: run with --filter TestCategory=Performance.
  [Test]
  [Category("Performance")]
  [Explicit("Wall-clock budget; run with --filter TestCategory=Performance.")]
  public void Given_A5000LineFile_When_ALineIsEdited_Then_RecolouringTheVisibleLinesTakesLessThanAFrame() {
    var (lexer, lines, states) = FiveThousandLines();

    var best = BestOf(5, run => RecolourAfterAnEdit(lexer, lines, states, run));

    Assert.That(best, Is.LessThan(TimeSpan.FromMilliseconds(16)));
  }

  private static (CSharpLexicalTokenizer Lexer, List<string> Lines, int[] States) FiveThousandLines() {
    var lexer = new CSharpLexicalTokenizer(_Light);
    var lines = new List<string>();
    for (var i = 0; i < 5000; ++i)
      lines.Add(i % 10 == 0 ? $"  /// <summary>Member {i}.</summary>" : $"  private int _field{i} = {i} + \"text\".Length; // note {i}");

    var states = new int[lines.Count + 1];
    for (var i = 0; i < lines.Count; ++i)
      states[i + 1] = lexer.Tokenize(lines[i], states[i]).EndState;

    return (lexer, lines, states);
  }

  /// <summary>One keystroke in the middle, then the paint of the 60 visible lines around it: the editor
  /// re-derives the states from the edited line down and tokenizes what is visible.</summary>
  private static void RecolourAfterAnEdit(CSharpLexicalTokenizer lexer, List<string> lines, int[] states, int run) {
    lines[2500] = lines[2500] + (run % 2 == 0 ? "x" : "");
    var state = states[2500];
    for (var i = 2500; i < 2530; ++i)
      state = lexer.Tokenize(lines[i], state).EndState;
    for (var i = 2470; i < 2530; ++i)
      _ = lexer.Tokenize(lines[i], states[i]);
  }

  private static void TokenizeFile(CSharpLexicalTokenizer lexer, List<string> lines) {
    var state = 0;
    foreach (var line in lines)
      state = lexer.Tokenize(line, state).EndState;
  }

  private static TimeSpan Time(Action work) {
    var watch = Stopwatch.StartNew();
    work();
    return watch.Elapsed;
  }

  /// <summary>The fastest of <paramref name="runs"/> timed runs after one untimed warm-up: the least disturbed by scheduling.</summary>
  private static TimeSpan BestOf(int runs, Action<int> work) {
    work(-1);
    var best = TimeSpan.MaxValue;
    for (var run = 0; run < runs; ++run) {
      var elapsed = Time(() => work(run));
      if (elapsed < best)
        best = elapsed;
    }

    return best;
  }

  [Test]
  public void Given_ABackground_When_ASchemeIsPicked_Then_DarkBackgroundsGetTheDarkPalette() {
    Assert.Multiple(() => {
      Assert.That(CSharpColorScheme.For(Color.FromArgb(0x1E, 0x1E, 0x1E)).IsDark, Is.True);
      Assert.That(CSharpColorScheme.For(Color.White).IsDark, Is.False);
      Assert.That(CSharpColorScheme.For(Color.Empty).IsDark, Is.False, "an unset background");
      Assert.That(CSharpColorScheme.CreateDark()[ClassificationTypeNames.ClassName], Is.Not.EqualTo(_Light[ClassificationTypeNames.ClassName]));
    });
  }

  [Test]
  public void Given_AScheme_When_AColourIsOverridden_Then_OnlyThatClassificationAndOnlyThatSchemeChange() {
    var scheme = CSharpColorScheme.CreateLight();
    var copy = scheme.Clone();

    scheme[ClassificationTypeNames.LocalName] = Color.Orange;

    Assert.Multiple(() => {
      Assert.That(scheme[ClassificationTypeNames.LocalName], Is.EqualTo(Color.Orange));
      Assert.That(copy[ClassificationTypeNames.LocalName], Is.EqualTo(_Light[ClassificationTypeNames.LocalName]));
      Assert.That(scheme[ClassificationTypeNames.ParameterName], Is.EqualTo(_Light[ClassificationTypeNames.ParameterName]));
      Assert.That(scheme[ClassificationTypeNames.XmlDocCommentName], Is.EqualTo(scheme[ClassificationTypeNames.XmlDocCommentText]), "a family colour");
      Assert.That(scheme[ClassificationTypeNames.RecordClassName], Is.EqualTo(scheme[ClassificationTypeNames.ClassName]));
      Assert.That(scheme[ClassificationTypeNames.Punctuation], Is.EqualTo(scheme.Text));
    });
  }

  [Test]
  public async Task Given_ANewScheme_When_Set_Then_TheLexerRecolours() {
    var (workspace, services, editor, _) = await this.Open("namespace App;");
    using (workspace)
    using (services) {
      var dark = CSharpColorScheme.CreateDark();
      services.Scheme = dark;
      var tokens = editor.StatefulTokenizer!("namespace App;", 0).Tokens;

      Assert.That(tokens[0].Color, Is.EqualTo(dark[ClassificationTypeNames.Keyword]));
    }
  }

  [Test]
  public async Task Given_AttachedServices_When_Disposed_Then_TheEditorsProvidersAreUnhooked() {
    var (workspace, services, editor, _) = await this.Open("namespace App;");
    using (workspace) {
      var attached = editor.StatefulTokenizer is not null && editor.SemanticRangesSource is not null;
      services.Dispose();

      Assert.Multiple(() => {
        Assert.That(attached, Is.True);
        Assert.That(editor.StatefulTokenizer, Is.Null);
        Assert.That(editor.SemanticRangesSource, Is.Null);
      });
    }
  }
}
