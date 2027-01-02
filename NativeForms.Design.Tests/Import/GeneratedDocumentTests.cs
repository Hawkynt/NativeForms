namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// The currency tests of the generated files (<c>.github/generated-files.txt</c>) regenerate by default, so a
/// local run is green while main's refresh is pending; <c>NATIVEFORMS_ASSERT_GENERATED=1</c> (ci.yml on main)
/// holds the committed file to the generated text; <c>NATIVEFORMS_REGENERATE_DOCS=1</c> rewrites it.
/// </summary>
[TestFixture]
internal sealed class GeneratedDocumentTests {
  private string _folder = null!;

  [SetUp]
  public void CreateFolder() {
    _folder = Path.Combine(TestContext.CurrentContext.WorkDirectory, "generated-document-tests", Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(Path.Combine(_folder, "docs"));
    File.WriteAllText(Path.Combine(_folder, "docs", "a.md"), "old\n");
  }

  [TearDown]
  public void RemoveFolder() => Directory.Delete(_folder, recursive: true);

  [Test]
  public void Given_NoSwitch_Then_TheTextGoesToTheOutputFolderAndTheCommittedFileStays() {
    var output = Path.Combine(_folder, "out");

    var problem = GeneratedDocument.Problem(_folder, "docs/a.md", "new\n", GeneratedDocument.Mode.Regenerate, output);

    Assert.Multiple(() => {
      Assert.That(problem, Is.Null);
      Assert.That(File.ReadAllText(Path.Combine(_folder, "docs", "a.md")), Is.EqualTo("old\n"), "the tree stays clean");
      Assert.That(File.ReadAllText(Path.Combine(output, "docs", "a.md")), Is.EqualTo("new\n"));
    });
  }

  [Test]
  public void Given_TheRewriteSwitch_Then_TheCommittedFileIsRewritten() {
    var problem = GeneratedDocument.Problem(_folder, "docs/a.md", "new\n", GeneratedDocument.Mode.Rewrite, Path.Combine(_folder, "out"));

    Assert.Multiple(() => {
      Assert.That(problem, Is.Null);
      Assert.That(File.ReadAllText(Path.Combine(_folder, "docs", "a.md")), Is.EqualTo("new\n"));
    });
  }

  [Test]
  public void Given_TheAssertSwitch_Then_AStaleFileFailsAndACurrentOnePasses() {
    Assert.Multiple(() => {
      Assert.That(GeneratedDocument.Problem(_folder, "docs/a.md", "new\n", GeneratedDocument.Mode.Assert, Path.Combine(_folder, "out")),
        Does.Contain("docs/a.md is stale"));
      Assert.That(GeneratedDocument.Problem(_folder, "docs/missing.md", "new\n", GeneratedDocument.Mode.Assert, Path.Combine(_folder, "out")),
        Does.Contain("is missing"));
      Assert.That(GeneratedDocument.Problem(_folder, "docs/a.md", "old\n", GeneratedDocument.Mode.Assert, Path.Combine(_folder, "out")), Is.Null);
      Assert.That(File.Exists(Path.Combine(_folder, "out", "docs", "a.md")), Is.False, "asserting writes nothing");
    });
  }

  [TestCase(null, null, GeneratedDocument.Mode.Regenerate)]
  [TestCase("1", null, GeneratedDocument.Mode.Assert)]
  [TestCase(null, "1", GeneratedDocument.Mode.Rewrite)]
  [TestCase("1", "1", GeneratedDocument.Mode.Rewrite)]
  public void Given_TheEnvironment_Then_TheModeFollowsIt(string? assert, string? rewrite, GeneratedDocument.Mode expected)
    => Assert.That(GeneratedDocument.ModeOf(assert, rewrite), Is.EqualTo(expected));
}
