namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#208: parameter info from Roslyn in the code view.</summary>
[TestFixture]
[NonParallelizable]
internal sealed class CSharpSignatureHelpTests {
  private string _folder = null!;

  [SetUp]
  public void CreateFolder() {
    _folder = Path.Combine(Path.GetTempPath(), "nf-signature-" + Guid.NewGuid().ToString("N")[..12]);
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

  // The toolkit as a package brings it: the assembly with its XML documentation, from the Core project's output.
  private static string CopyToolkitWithDocumentation(string folder) {
    var bin = new DirectoryInfo(AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar));
    var root = bin;
    while (root is not null && !File.Exists(Path.Combine(root.FullName, "NativeForms.sln")))
      root = root.Parent;

    var built = Path.Combine(root!.FullName, "NativeForms.Core", "bin", bin.Parent!.Name, bin.Name);
    Directory.CreateDirectory(folder);
    foreach (var extension in new[] { ".dll", ".xml" })
      File.Copy(Path.Combine(built, "Hawkynt.NativeForms" + extension), Path.Combine(folder, "Hawkynt.NativeForms" + extension));

    return Path.Combine(folder, "Hawkynt.NativeForms.dll");
  }

  // The body goes into a method of a form; the caret is where the "|" is.
  private async Task<SignatureHelp?> Help(string body, string members = "") {
    var code = $$"""
      using System.Drawing;
      using Hawkynt.NativeForms;

      namespace App;

      public partial class MyForm : Form {
      {{members}}
        public void Run() {
          {{body}}
        }
      }
      """.ReplaceLineEndings("\n");
    var caret = code.IndexOf('|', StringComparison.Ordinal);
    code = code.Remove(caret, 1);

    var file = Path.Combine(_folder, "MyForm.cs");
    File.WriteAllText(file, code);
    var toolkit = CopyToolkitWithDocumentation(Path.Combine(_folder, "lib"));
    using var workspace = await DesignWorkspace.LoadAsync(_folder, new() { AdditionalReferences = [toolkit] });
    var editor = new CodeTextBox { Text = code };
    using var services = DesignCodeServices.Attach(editor, workspace, file);
    return await services.SignatureHelpAsync(editor.CurrentSnapshot, caret, CancellationToken.None);
  }

  [Test]
  public async Task Given_ASecondArgumentToMessageBoxShow_Then_OverloadsWithTwoOrMoreParametersAreListedAndTheSecondIsCurrent() {
    var help = await this.Help("""MessageBox.Show("a", |""");

    Assert.That(help, Is.Not.Null);
    var labels = help!.Signatures.Select(s => s.Label).ToList();
    Assert.Multiple(() => {
      Assert.That(labels, Has.Member("DialogResult MessageBox.Show(string text, string caption)"));
      Assert.That(labels, Has.Member("DialogResult MessageBox.Show(IWin32Window owner, string text)"));
      Assert.That(labels, Has.None.EqualTo("DialogResult MessageBox.Show(string text)"));
      Assert.That(help.Signatures.All(s => s.Parameters.Count >= 2), Is.True);
      Assert.That(help.Signatures[help.ActiveSignature].Label, Is.EqualTo("DialogResult MessageBox.Show(string text, string caption)"), "a string first: not the owner overloads");
      Assert.That(help.ActiveParameter, Is.EqualTo(1));
      Assert.That(help.Signatures[help.ActiveSignature].Documentation, Does.StartWith("Shows text under caption"));
    });
  }

  [Test]
  public async Task Given_NamedArgumentsOutOfOrder_Then_TheNamedParameterIsCurrent() {
    var help = await this.Help("Place(top: 1, left: |", """
        /// <summary>Puts the form somewhere.</summary>
        /// <param name="left">From the left edge.</param>
        /// <param name="top">From the top edge.</param>
        private void Place(int left, int top) { }
      """);

    Assert.That(help, Is.Not.Null);
    var signature = help!.Signatures[help.ActiveSignature];
    Assert.Multiple(() => {
      Assert.That(signature.Label, Is.EqualTo("void MyForm.Place(int left, int top)"));
      Assert.That(help.ActiveParameter, Is.EqualTo(0), "left");
      Assert.That(signature.Parameters[0].Documentation, Is.EqualTo("From the left edge."));
      Assert.That(signature.Documentation, Is.EqualTo("Puts the form somewhere."));
    });
  }

  [Test]
  public async Task Given_ANewPoint_Then_ItsConstructorsAreShown() {
    var help = await this.Help("var p = new Point(|");

    Assert.That(help, Is.Not.Null);
    Assert.Multiple(() => {
      Assert.That(help!.Signatures.Select(s => s.Label), Has.Member("Point(int x, int y)").And.Member("Point(Size sz)"));
      Assert.That(help.ActiveParameter, Is.EqualTo(0));
    });
  }

  [Test]
  public async Task Given_ATargetTypedNew_Then_TheTargetsConstructorsAreShown() {
    var help = await this.Help("Point p = new(3, |");

    Assert.Multiple(() => {
      Assert.That(help?.Signatures[help.ActiveSignature].Label, Is.EqualTo("Point(int x, int y)"));
      Assert.That(help?.ActiveParameter, Is.EqualTo(1));
    });
  }

  [Test]
  public async Task Given_AnIndexer_Then_ItIsShownWithBrackets() {
    var help = await this.Help("var list = new List<int>(); var x = list[|");

    Assert.That(help?.Signatures.Select(s => s.Label), Has.Member("int List<int>.this[int index]"));
  }

  [Test]
  public async Task Given_AnAttribute_Then_ItsConstructorsAreShown() {
    var help = await this.Help("", "  [Obsolete(\"old\", |)] private void Old() { }\n");

    Assert.Multiple(() => {
      Assert.That(help?.Signatures[help.ActiveSignature].Label, Is.EqualTo("ObsoleteAttribute(string? message, bool error)"));
      Assert.That(help?.ActiveParameter, Is.EqualTo(1));
    });
  }

  [Test]
  public async Task Given_AGenericType_Then_ItsTypeParametersAreShown() {
    var help = await this.Help("var d = new Dictionary<string, |>();");

    Assert.Multiple(() => {
      Assert.That(help?.Signatures.Select(s => s.Label), Has.Member("Dictionary<TKey, TValue>"));
      Assert.That(help?.ActiveParameter, Is.EqualTo(1));
    });
  }

  [Test]
  public async Task Given_ANestedCall_Then_TheInnermostListWins() {
    var help = await this.Help("MessageBox.Show(Text.Substring(|");

    Assert.That(help?.Signatures.Select(s => s.Label), Has.Member("string string.Substring(int startIndex)"));
  }

  [Test]
  public async Task Given_TheCaretAfterTheClosingParenthesis_Then_ThereIsNoHelp() {
    var help = await this.Help("MessageBox.Show(\"a\")|;");

    Assert.That(help, Is.Null);
  }

  [Test]
  public async Task Given_AttachedServices_Then_TheEditorAsksForParameterInfo() {
    var file = Path.Combine(_folder, "MyForm.cs");
    File.WriteAllText(file, "class C { }");
    using var workspace = await DesignWorkspace.LoadAsync(_folder);
    var editor = new CodeTextBox { Text = "class C { }" };
    var services = DesignCodeServices.Attach(editor, workspace, file);
    var attached = editor.SignatureHelpSource is not null;
    services.Dispose();

    Assert.Multiple(() => {
      Assert.That(attached, Is.True);
      Assert.That(editor.SignatureHelpSource, Is.Null);
    });
  }

  [TestCase("<summary>Shows <paramref name=\"text\"/> with <see cref=\"T:A.B.C`1\"/> or <see langword=\"null\"/>.</summary>", "Shows text with C or null.")]
  [TestCase("<summary>\n  A <c>code</c>\n  <para>split</para>\n</summary>", "A code split")]
  [TestCase("<summary>See <see cref=\"M:A.B.#ctor(System.Int32)\"/>.</summary>", "See B.")]
  [TestCase("<summary>Broken", null)]
  public void Given_DocumentationXml_When_Summarised_Then_ReferencesAreNamesAndWhitespaceCollapses(string xml, string? expected)
    => Assert.That(DocumentationText.Summary(xml), Is.EqualTo(expected));
}
