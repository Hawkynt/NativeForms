namespace Hawkynt.NativeForms.Designer.Tests;

/// <summary>#114: either half of a form finds the other one, and the nearest project.</summary>
[TestFixture]
internal sealed class DesignerPathsTests {
  [Test]
  public void Given_TheDesignerHalf_When_Resolved_Then_TheCodeHalfIsBesideIt() {
    using var scratch = new ScratchFolder();
    var designer = scratch.MainForm();
    var paths = DesignerPaths.Resolve(designer);
    Assert.Multiple(() => {
      Assert.That(paths.DesignerFile, Is.EqualTo(designer));
      Assert.That(paths.CodeFile, Is.EqualTo(scratch.File("MainForm.cs")));
    });
  }

  [Test]
  public void Given_TheCodeHalf_When_Resolved_Then_TheDesignerHalfIsBesideIt() {
    using var scratch = new ScratchFolder();
    var designer = scratch.MainForm();
    var paths = DesignerPaths.Resolve(scratch.File("MainForm.cs"));
    Assert.Multiple(() => {
      Assert.That(paths.DesignerFile, Is.EqualTo(designer));
      Assert.That(paths.CodeFile, Is.EqualTo(scratch.File("MainForm.cs")));
    });
  }

  [Test]
  public void Given_ARelativePath_When_Resolved_Then_ThePathsAreFull() {
    using var scratch = new ScratchFolder();
    scratch.MainForm();
    var relative = Path.GetRelativePath(Environment.CurrentDirectory, scratch.File("MainForm.cs"));
    Assert.That(Path.IsPathFullyQualified(DesignerPaths.Resolve(relative).DesignerFile), Is.True);
  }

  [Test]
  public void Given_ADesignerFileInAnotherCase_When_ResolvedFromTheCode_Then_ItIsFound() {
    using var scratch = new ScratchFolder();
    DesignerSamples.Write(scratch.File("MainForm.designer.cs"), DesignerSamples.Designer, DesignerSamples.Utf8);
    var found = DesignerPaths.Resolve(scratch.File("MainForm.cs")).DesignerFile;
    Assert.Multiple(() => {
      Assert.That(File.Exists(found), Is.True, "on a case-sensitive file system too");
      Assert.That(Path.GetFileName(found), Is.EqualTo("MainForm.designer.cs").IgnoreCase);
    });
  }

  [Test]
  public void Given_NoCodeHalfYet_When_Resolved_Then_ItsPathIsStillNamed() {
    using var scratch = new ScratchFolder();
    var designer = scratch.MainForm(withCode: false);
    Assert.That(DesignerPaths.Resolve(designer).CodeFile, Is.EqualTo(scratch.File("MainForm.cs")));
  }

  [TestCase("MainForm.txt", "not a C# file")]
  [TestCase("MainForm", "not a C# file")]
  [TestCase("Other.cs", "'Other.Designer.cs' does not exist")]
  [TestCase("Other.Designer.cs", "'Other.Designer.cs' does not exist")]
  public void Given_NoDesignerHalf_When_Resolved_Then_ItIsRefusedWithAReason(string file, string reason) {
    using var scratch = new ScratchFolder();
    scratch.MainForm();
    Assert.That(() => DesignerPaths.Resolve(scratch.File(file)), Throws.TypeOf<DesignerException>().With.Message.Contains(reason));
  }

  [Test]
  public void Given_AFileNamedJustDotDesignerDotCs_When_Resolved_Then_ItIsACodeFileWithoutAPartner() {
    using var scratch = new ScratchFolder();
    DesignerSamples.Write(scratch.File(".Designer.cs"), DesignerSamples.Designer, DesignerSamples.Utf8);
    Assert.That(() => DesignerPaths.Resolve(scratch.File(".Designer.cs")), Throws.TypeOf<DesignerException>());
  }

  [Test]
  public void Given_AProjectFolderAbove_When_Resolved_Then_TheNearestProjectIsFound() {
    using var scratch = new ScratchFolder();
    File.WriteAllText(scratch.File("App.csproj"), "<Project />");
    var designer = scratch.File(Path.Combine("Forms", "MainForm.Designer.cs"));
    DesignerSamples.Write(designer, DesignerSamples.Designer, DesignerSamples.Utf8);
    Assert.That(DesignerPaths.Resolve(designer).Project, Is.EqualTo(scratch.File("App.csproj")));
  }

  [Test]
  public void Given_SeveralProjectsInOneFolder_When_Resolved_Then_TheOneNamedLikeTheFolderWins() {
    using var scratch = new ScratchFolder();
    var folder = Path.GetFileName(scratch.Path);
    File.WriteAllText(scratch.File("Other.csproj"), "<Project />");
    File.WriteAllText(scratch.File(folder + ".csproj"), "<Project />");
    Assert.That(DesignerPaths.FindProject(scratch.Path), Is.EqualTo(scratch.File(folder + ".csproj")));
  }

  [Test]
  public void Given_SeveralProjectsNoneNamedLikeTheFolder_When_Resolved_Then_NoneIsGuessed() {
    using var scratch = new ScratchFolder();
    File.WriteAllText(scratch.File("A.csproj"), "<Project />");
    File.WriteAllText(scratch.File("B.csproj"), "<Project />");
    Assert.That(DesignerPaths.FindProject(scratch.Path), Is.Null);
  }

  [Test]
  public void Given_AProjectOnTheCommandLine_When_Resolved_Then_ItIsUsed() {
    using var scratch = new ScratchFolder();
    var designer = scratch.MainForm();
    File.WriteAllText(scratch.File("Given.csproj"), "<Project />");
    Assert.That(DesignerPaths.Resolve(designer, scratch.File("Given.csproj")).Project, Is.EqualTo(scratch.File("Given.csproj")));
  }

  [Test]
  public void Given_AMissingProjectOnTheCommandLine_When_Resolved_Then_ItIsRefused() {
    using var scratch = new ScratchFolder();
    var designer = scratch.MainForm();
    Assert.That(() => DesignerPaths.Resolve(designer, scratch.File("Missing.csproj")), Throws.TypeOf<DesignerException>().With.Message.Contains("Missing.csproj"));
  }

  [TestCase(null)]
  [TestCase("")]
  public void Given_NoFile_When_Resolved_Then_Throws(string? file)
    => Assert.That(() => DesignerPaths.Resolve(file!), Throws.InstanceOf<ArgumentException>());
}
