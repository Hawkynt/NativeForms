using Microsoft.CodeAnalysis.Classification;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#209: quick info on hover from Roslyn in the code view.</summary>
[TestFixture]
[NonParallelizable]
internal sealed class CSharpQuickInfoTests {
  private static readonly CSharpColorScheme _Light = CSharpColorScheme.CreateLight();
  private string _folder = null!;

  [SetUp]
  public void CreateFolder() {
    _folder = Path.Combine(Path.GetTempPath(), "nf-quickinfo-" + Guid.NewGuid().ToString("N")[..12]);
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

  private const string Form = """
    using Hawkynt.NativeForms;

    namespace App;

    public partial class MyForm : Form {
      private readonly Button button1 = new();

      public MyForm() {
        var counter = 41;
        button1.Click += (_, _) => ++counter;
      }
    }
    """;

  // The quick info for the first character of the marker's occurrence.
  private async Task<IReadOnlyList<QuickInfoBlock>?> Hover(string marker) {
    var code = Form.ReplaceLineEndings("\n");
    var file = Path.Combine(_folder, "MyForm.cs");
    File.WriteAllText(file, code);
    var toolkit = CopyToolkitWithDocumentation(Path.Combine(_folder, "lib"));
    using var workspace = await DesignWorkspace.LoadAsync(_folder, new() { AdditionalReferences = [toolkit] });
    var editor = new CodeTextBox { Text = code };
    using var services = DesignCodeServices.Attach(editor, workspace, file, _Light);
    return await services.QuickInfoAsync(editor.CurrentSnapshot, code.IndexOf(marker, StringComparison.Ordinal), CancellationToken.None);
  }

  private static string Text(QuickInfoBlock block) => string.Concat(block.Runs.Select(r => r.Text));

  [Test]
  public async Task Given_HoverOverClick_Then_TheEventsSignatureAndSummaryAreShown() {
    var blocks = await this.Hover("Click +=");

    Assert.That(blocks, Is.Not.Null);
    Assert.Multiple(() => {
      Assert.That(Text(blocks![0]), Is.EqualTo("event EventHandler? Control.Click"));
      Assert.That(blocks[0].Runs.First(r => r.Text == "event").Color, Is.EqualTo(_Light[ClassificationTypeNames.Keyword]));
      Assert.That(blocks[0].Runs.First(r => r.Text == "Click").Color, Is.EqualTo(_Light[ClassificationTypeNames.EventName]));
      Assert.That(blocks[0].Runs.First(r => r.Text == "Control").Color, Is.EqualTo(_Light[ClassificationTypeNames.ClassName]));
      Assert.That(blocks.Skip(1).First().Kind, Is.EqualTo(QuickInfoBlockKind.Separator));
      Assert.That(blocks.Skip(2).Select(Text), Has.Some.Not.Empty, "the summary from the toolkit's XML documentation");
      Assert.That(blocks.Skip(2).SelectMany(b => b.Runs).All(r => r.Color.IsEmpty), Is.True, "documentation in the text colour");
    });
  }

  [Test]
  public async Task Given_HoverOverALocal_Then_ItsTypeIsShown() {
    var blocks = await this.Hover("counter;");

    Assert.That(blocks is null ? null : Text(blocks[0]), Is.EqualTo("(local variable) int counter"));
  }

  [Test]
  public async Task Given_HoverOverAField_Then_ItsTypeAndContainerAreShown() {
    var blocks = await this.Hover("button1.Click");

    Assert.That(blocks is null ? null : Text(blocks[0]), Is.EqualTo("(field) readonly Button MyForm.button1"));
  }

  [Test]
  public async Task Given_HoverOverWhitespace_Then_ThereIsNothing() {
    var blocks = await this.Hover("\n\nnamespace");

    Assert.That(blocks, Is.Null);
  }

  [Test]
  public async Task Given_AttachedServices_Then_TheEditorAsksForQuickInfo() {
    var file = Path.Combine(_folder, "MyForm.cs");
    File.WriteAllText(file, "class C { }");
    using var workspace = await DesignWorkspace.LoadAsync(_folder);
    var editor = new CodeTextBox { Text = "class C { }" };
    var services = DesignCodeServices.Attach(editor, workspace, file);
    var attached = editor.QuickInfoSource is not null;
    services.Dispose();

    Assert.Multiple(() => {
      Assert.That(attached, Is.True);
      Assert.That(editor.QuickInfoSource, Is.Null);
    });
  }
}
