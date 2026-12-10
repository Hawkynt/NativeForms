namespace Hawkynt.NativeForms.Designer.Tests;

/// <summary>#114: <c>nativeforms-designer [&lt;file&gt;] [--project &lt;path&gt;]</c>.</summary>
[TestFixture]
internal sealed class DesignerCommandLineTests {
  [Test]
  public void Given_NoArguments_When_Parsed_Then_AnEmptyWindowOpens()
    => Assert.That(DesignerCommandLine.Parse([]), Is.EqualTo(new DesignerCommandLine(null, null, false, null)));

  [TestCase("MyForm.cs")]
  [TestCase("MyForm.Designer.cs")]
  [TestCase("C:/src/App/MyForm.cs")]
  [TestCase("My Form.cs")]
  public void Given_AFile_When_Parsed_Then_ItIsTheFileToOpen(string file)
    => Assert.That(DesignerCommandLine.Parse([file]), Is.EqualTo(new DesignerCommandLine(file, null, false, null)));

  [TestCase("--project", "App.csproj", "MyForm.cs")]
  [TestCase("MyForm.cs", "--project", "App.csproj")]
  [TestCase("MyForm.cs", "-p", "App.csproj")]
  [TestCase("MyForm.cs", "--project=App.csproj")]
  public void Given_AProject_When_Parsed_Then_ItIsKeptBesideTheFile(params string[] args)
    => Assert.That(DesignerCommandLine.Parse(args), Is.EqualTo(new DesignerCommandLine("MyForm.cs", "App.csproj", false, null)));

  [TestCase("--help")]
  [TestCase("-h")]
  [TestCase("-?")]
  [TestCase("/?")]
  public void Given_AHelpSwitch_When_Parsed_Then_HelpIsAskedFor(string arg)
    => Assert.That(DesignerCommandLine.Parse([arg]).ShowHelp, Is.True);

  [Test]
  public void Given_AnEmptyArgument_When_Parsed_Then_ItIsIgnored()
    => Assert.That(DesignerCommandLine.Parse(["", "MyForm.cs"]), Is.EqualTo(new DesignerCommandLine("MyForm.cs", null, false, null)));

  [TestCase(new[] { "MyForm.cs", "--project" }, "--project needs")]
  [TestCase(new[] { "MyForm.cs", "-p" }, "-p needs")]
  [TestCase(new[] { "--project", "" }, "--project needs")]
  [TestCase(new[] { "--project=" }, "--project needs")]
  [TestCase(new[] { "--project", "A.csproj", "--project", "B.csproj" }, "twice")]
  [TestCase(new[] { "--project=A.csproj", "--project=B.csproj" }, "twice")]
  [TestCase(new[] { "A.cs", "B.cs" }, "Only one file")]
  [TestCase(new[] { "--verbose" }, "Unknown option '--verbose'")]
  [TestCase(new[] { "-x", "A.cs" }, "Unknown option '-x'")]
  public void Given_BadArguments_When_Parsed_Then_TheyAreRefusedWithAReason(string[] args, string reason) {
    var parsed = DesignerCommandLine.Parse(args);
    Assert.Multiple(() => {
      Assert.That(parsed.Error, Does.Contain(reason));
      Assert.That(parsed.File, Is.Null);
      Assert.That(parsed.ShowHelp, Is.False);
    });
  }

  [Test]
  public void Given_Null_When_Parsed_Then_Throws()
    => Assert.Throws<ArgumentNullException>(() => DesignerCommandLine.Parse(null!));

  [Test]
  public void Given_TheUsage_When_Read_Then_ItNamesTheCommandAndItsOptions()
    => Assert.That(DesignerCommandLine.Usage, Does.Contain("nativeforms-designer").And.Contain("--project").And.Contain("--help"));

  [Test]
  public void Given_Smoke_When_Parsed_Then_ItIsAskedForWithOrWithoutAFile() {
    Assert.Multiple(() => {
      Assert.That(DesignerCommandLine.Parse(["--smoke"]), Is.EqualTo(new DesignerCommandLine(null, null, false, null, true)));
      Assert.That(DesignerCommandLine.Parse(["MyForm.cs", "--smoke"]), Is.EqualTo(new DesignerCommandLine("MyForm.cs", null, false, null, true)));
      Assert.That(DesignerCommandLine.Usage, Does.Contain("--smoke"));
    });
  }
}
