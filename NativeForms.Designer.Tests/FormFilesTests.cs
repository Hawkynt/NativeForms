namespace Hawkynt.NativeForms.Designer.Tests;

/// <summary>#114: File &gt; New writes the two files of a form in the item template's shape.</summary>
[TestFixture]
internal sealed class FormFilesTests {
  [Test]
  public void Given_AForm_When_Created_Then_BothFilesExistAndOpenInTheDesigner() {
    using var scratch = new ScratchFolder();

    var paths = FormFiles.Create(new(scratch.Path, "MainForm", "Acme", "Form"));

    var session = DesignerSession.Open(paths);
    Assert.Multiple(() => {
      Assert.That(paths.DesignerFile, Is.EqualTo(scratch.File("MainForm.Designer.cs")));
      Assert.That(paths.CodeFile, Is.EqualTo(scratch.File("MainForm.cs")));
      Assert.That(session.History.Document.RootType, Is.EqualTo("Form"));
      Assert.That(session.History.Document.RootComponent.Properties.Select(p => p.Name), Is.EqualTo(new[] { "ClientSize", "Text" }));
    });
    FormTemplateTests.AssertCompiles(scratch.Path);
  }

  [Test]
  public void Given_AUserControlWithoutNamespace_When_Created_Then_ItIsAUserControlInTheGlobalNamespace() {
    var (designer, code) = FormFiles.Texts("Pane", "", "UserControl");

    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("public partial class Pane : UserControl").And.Not.Contain("namespace"));
      Assert.That(designer, Does.Not.Contain("this.Text").And.Contain("this.ClientSize = new Size(320, 240);"));
    });
  }

  [Test]
  public void Given_CrLf_When_Texts_Then_EveryLineEndsInCrLf() {
    var (designer, code) = FormFiles.Texts("F", "N", "Form", "\r\n");
    Assert.That((designer + code).Replace("\r\n", ""), Does.Not.Contain('\n'));
  }

  [TestCase("1Form", "N", "Form")]
  [TestCase("class", "N", "Form")]
  [TestCase("F", "N..M", "Form")]
  [TestCase("F", "N", "Panel")]
  public void Given_BadInput_When_Texts_Then_ItIsRefused(string name, string ns, string baseType)
    => Assert.Throws<ArgumentException>(() => FormFiles.Texts(name, ns, baseType));

  [Test]
  public void Given_AnExistingFile_When_Created_Then_ItIsRefusedAndNothingIsWritten() {
    using var scratch = new ScratchFolder();
    File.WriteAllText(scratch.File("MainForm.cs"), "// mine");

    Assert.Throws<DesignerException>(() => FormFiles.Create(new(scratch.Path, "MainForm", "N", "Form")));
    Assert.Multiple(() => {
      Assert.That(File.ReadAllText(scratch.File("MainForm.cs")), Is.EqualTo("// mine"));
      Assert.That(File.Exists(scratch.File("MainForm.Designer.cs")), Is.False);
    });
  }

  [Test]
  public void Given_AProject_When_TheDefaultNamespaceIsAsked_Then_ItIsItsRootNamespaceElseItsName() {
    using var scratch = new ScratchFolder();
    File.WriteAllText(scratch.File("My-App.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk\" />");
    File.WriteAllText(scratch.File("Other.csproj"), "<Project><PropertyGroup><RootNamespace>Acme.Ui</RootNamespace></PropertyGroup></Project>");
    File.WriteAllText(scratch.File("Broken.csproj"), "<Project>");

    Assert.Multiple(() => {
      Assert.That(FormFiles.DefaultNamespace(scratch.File("My-App.csproj")), Is.EqualTo("My_App"));
      Assert.That(FormFiles.DefaultNamespace(scratch.File("Other.csproj")), Is.EqualTo("Acme.Ui"));
      Assert.That(FormFiles.DefaultNamespace(scratch.File("Broken.csproj")), Is.EqualTo("Broken"));
      Assert.That(FormFiles.DefaultNamespace(null), Is.EqualTo("MyApp"));
    });
  }
}
