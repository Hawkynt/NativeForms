using System.Drawing;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#1192: values a designer file takes from named constants of the project, read from the source.</summary>
[TestFixture]
internal sealed class DesignConstantsTests {
  private string _folder = null!;

  private const string Look = """
    using System.Drawing;
    namespace Store;
    internal static class Look {
      internal static readonly Color Deep = Color.FromArgb(16, 32, 48);
      internal static readonly Color Face = Deep;
      internal const int Side = 60;
      internal const float Body = 12F;
      internal const string Ok = "Accept";
      internal static readonly Padding Gap = new Padding(1, 2, 3, 4);
      internal static readonly Size Size = new Size(Side, 20);
      internal static readonly Color Loaded = Load();
      internal static readonly Color Ring = Loop;
      internal static readonly Color Loop = Ring;
      internal static Color Changing = Color.Red;
    }
    """;

  [SetUp]
  public void CreateFolder() => _folder = Directory.CreateTempSubdirectory("nf-constants-").FullName;

  [TearDown]
  public void RemoveFolder() => Directory.Delete(_folder, true);

  private DesignSurface Open(string statements, string look = Look) {
    File.WriteAllText(Path.Combine(_folder, "Look.cs"), look);
    return new(new(this.Parse(statements)), ToolkitCatalog.Catalog);
  }

  private DesignDocument Parse(string statements) => DesignDocument.Parse($$"""
    namespace Store;
    partial class MainForm {
      private Hawkynt.NativeForms.Button ok;
      private void InitializeComponent() {
        this.ok = new Hawkynt.NativeForms.Button();
        {{statements}}
        this.Controls.Add(this.ok);
      }
    }
    """, constants: DesignConstants.Of(Path.Combine(_folder, "MainForm.Designer.cs")));

  [Test]
  public void Given_ConstantsOfAProject_Then_TheDesignViewHasTheirValues() {
    var surface = this.Open("""
      this.ok.BackColor = Look.Face;
      this.ok.ForeColor = global::Store.Look.Deep;
      this.ok.Text = Store.Look.Ok;
      this.ok.Margin = Look.Gap;
      this.ok.Font = new Hawkynt.NativeForms.Drawing.Font("Segoe UI", Look.Body, Hawkynt.NativeForms.Drawing.FontStyle.Bold);
      this.ok.Size = new Size(Look.Side, 25);
      this.ok.MinimumSize = Look.Size;
      """);
    var ok = (Button)surface.Scene.Find("ok")!;
    var deep = Color.FromArgb(16, 32, 48);
    Assert.That((ok.BackColor, ok.ForeColor, ok.Text, ok.Margin, ok.Font.SizeInPoints, ok.Size, ok.MinimumSize),
      Is.EqualTo((deep, deep, "Accept", new Padding(1, 2, 3, 4), 12f, new Size(60, 25), new Size(60, 20))));
  }

  [TestCase("Look.Loaded", TestName = "A method sets it")]
  [TestCase("Look.Ring", TestName = "It refers to itself")]
  [TestCase("Look.Changing", TestName = "Code can change it")]
  [TestCase("Look.Missing", TestName = "It is not there")]
  public void Given_NoConstantExpression_Then_TheDefaultStaysWithoutAnError(string name) {
    var surface = this.Open($"this.ok.BackColor = {name};");
    Assert.That(surface.Scene.Find("ok")!.BackColor, Is.EqualTo(new Button().BackColor));
    Assert.That(surface.History.Document.Diagnostics, Is.Empty);
    Assert.That(surface.History.Text, Does.Contain($"this.ok.BackColor = {name};"));
  }

  [Test]
  public void Given_AStaticConstructorOrTwoClassesOfTheName_Then_TheValueIsNotGuessed() {
    File.WriteAllText(Path.Combine(_folder, "Other.cs"), """
      namespace A { static class Twice { internal const int Side = 1; } }
      namespace B { static class Twice { internal const int Side = 2; } }
      static class Late { internal static readonly int Side = 3; internal const int Top = 4; static Late() => Side = 5; }
      """);
    var surface = this.Open("this.ok.TabIndex = Twice.Side;");
    Assert.That(surface.Scene.Find("ok")!.TabIndex, Is.Zero);
    Assert.That(new[] { "B.Twice.Side", "Late.Side", "Late.Top" }.Select(n => new DesignSurface(new(this.Parse($"this.ok.TabIndex = {n};")), ToolkitCatalog.Catalog).Scene.Find("ok")!.TabIndex),
      Is.EqualTo(new[] { 2, 0, 4 }));
  }

  [Test]
  public void Given_AnElementWithAConstant_Then_TheGridShowsItsValueAndItsName() {
    var surface = this.Open("this.ok.Text = Look.Ok; this.ok.BackColor = Look.Face;");
    var inspector = new DesignInspector(surface);
    surface.Selection.Set("ok");
    var text = inspector.PropertyRows.Single(static r => r.Name == "Text");
    Assert.That((text.Get(), text.Set is null), Is.EqualTo(("Accept", false)));
    Assert.That(text.Description, Does.StartWith("From Look.Ok."));
    Assert.That(inspector.PropertyRows.Single(static r => r.Name == "BackColor").Description, Does.StartWith("From Look.Face."));
    Assert.That(inspector.PropertyRows.Single(static r => r.Name == "ForeColor").Description, Does.Not.Contain("From"));
  }

  [Test]
  public void Given_AnElementWithAConstant_When_ItsValueIsTyped_Then_TheSameOneKeepsTheConstantAndAnotherReplacesIt() {
    var surface = this.Open("this.ok.Text = Look.Ok;");
    var inspector = new DesignInspector(surface);
    surface.Selection.Set("ok");
    Assert.That(inspector.SetValue("Text", "Accept"), Is.False);
    Assert.That(surface.History.Text, Does.Contain("this.ok.Text = Look.Ok;"));
    Assert.That(inspector.SetValue("Text", "Go"), Is.True);
    Assert.That(surface.History.Text, Does.Contain("this.ok.Text = \"Go\";"));
    surface.Undo();
    Assert.That((surface.Scene.Find("ok")!.Text, surface.History.Text.Contains("Look.Ok", StringComparison.Ordinal)), Is.EqualTo(("Accept", true)));
  }

  [Test]
  public void Given_AConstantThatChangesOnDisk_When_TheViewIsRefreshed_Then_ItHasTheNewValue() {
    var surface = this.Open("this.ok.Text = Look.Ok;");
    var inspector = new DesignInspector(surface);
    surface.Selection.Set("ok");
    Assert.That(surface.RefreshUserControls(), Is.False);

    var file = Path.Combine(_folder, "Look.cs");
    File.WriteAllText(file, Look.Replace("\"Accept\"", "\"Take it\"", StringComparison.Ordinal));
    Assert.That(surface.RefreshUserControls(), Is.True);
    Assert.That((surface.Scene.Find("ok")!.Text, inspector.PropertyRows.Single(static r => r.Name == "Text").Get(), surface.History.CanUndo), Is.EqualTo(("Take it", "Take it", false)));
    Assert.That(surface.RefreshUserControls(), Is.False);
  }

  [Test]
  public void Given_AUserControlWithConstants_When_OneChanges_Then_TheFormShowsIt() {
    this.Open("");
    var box = Path.Combine(_folder, "Box.Designer.cs");
    File.WriteAllText(box, "namespace Store; partial class Box { private Hawkynt.NativeForms.Label l; private void InitializeComponent() { this.l = new Hawkynt.NativeForms.Label(); this.l.Text = Look.Ok; this.Controls.Add(this.l); } }");
    var designs = new DesignUserControls(new Dictionary<string, string> { ["Store.Box"] = box });
    var surface = new DesignSurface(new(this.Parse("this.ok.Text = Look.Ok;")), ToolkitCatalog.Catalog) { UserControls = designs };
    string Shown() => designs.Find("Store.Box")!.FindComponent("l")!.Properties.Single().Value.Meaning!.Code;
    Assert.That(Shown(), Is.EqualTo("\"Accept\""));
    File.WriteAllText(Path.Combine(_folder, "Look.cs"), Look.Replace("\"Accept\"", "\"Take it\"", StringComparison.Ordinal));
    Assert.That(surface.RefreshUserControls(), Is.True);
    Assert.That(Shown(), Is.EqualTo("\"Take it\""));
  }

  [Test]
  public void Given_AFileThatChangesWithoutItsConstants_When_TheViewIsRefreshed_Then_NothingIsBuiltAgain() {
    var surface = this.Open("this.ok.Text = Look.Ok;");
    var changes = 0;
    surface.SceneChanged += (_, _) => ++changes;
    // As a save of the form's own code does.
    File.WriteAllText(Path.Combine(_folder, "Look.cs"), Look + "class Other { internal const int A = 1; void Go() { } }");
    Assert.That((surface.RefreshUserControls(), changes), Is.EqualTo((false, 0)));

    File.WriteAllText(Path.Combine(_folder, "Look.cs"), Look.Replace("\"Accept\"", "\"Take it\"", StringComparison.Ordinal));
    Assert.That((surface.RefreshUserControls(), changes), Is.EqualTo((true, 1)));
    Assert.That(surface.Scene.Find("ok")!.Text, Is.EqualTo("Take it"));
  }
}
