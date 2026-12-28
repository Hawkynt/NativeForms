using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#755, docs/PRD.md §7.11 and §17.13: an application that uses FastColoredTextBox as a package keeps its code and gets the toolkit's port.</summary>
[TestFixture]
internal sealed class PortedSuiteImportTests : ImportFixture {
  private const string Port = "Hawkynt.NativeForms.FastColoredTextBox";

  private const string Designer = """
    namespace Notes {
      partial class Editor {
        private System.ComponentModel.IContainer components = null;
        private void InitializeComponent() {
          this.components = new System.ComponentModel.Container();
          this.fctb = new FastColoredTextBoxNS.FastColoredTextBox();
          this.map = new FastColoredTextBoxNS.DocumentMap();
          ((System.ComponentModel.ISupportInitialize)(this.fctb)).BeginInit();
          this.SuspendLayout();
          this.fctb.AutoCompleteBracketsList = new char[] { '(', ')', '{', '}' };
          this.fctb.AutoScrollMinSize = new System.Drawing.Size(27, 14);
          this.fctb.BackBrush = null;
          this.fctb.CharHeight = 14;
          this.fctb.CharWidth = 8;
          this.fctb.Cursor = System.Windows.Forms.Cursors.IBeam;
          this.fctb.DisabledColor = System.Drawing.Color.FromArgb(((int)(((byte)(100)))), ((int)(((byte)(180)))), ((int)(((byte)(180)))), ((int)(((byte)(180)))));
          this.fctb.Dock = System.Windows.Forms.DockStyle.Fill;
          this.fctb.Font = new System.Drawing.Font("Courier New", 9.75F);
          this.fctb.Hotkeys = "Tab=IndentIncrease, Escape=ClearHints, Ctrl+Z=Undo";
          this.fctb.ImeMode = System.Windows.Forms.ImeMode.On;
          this.fctb.Language = FastColoredTextBoxNS.Language.CSharp;
          this.fctb.Name = "fctb";
          this.fctb.Paddings = new System.Windows.Forms.Padding(0);
          this.fctb.Zoom = 100;
          this.fctb.TextChanged += new System.EventHandler<FastColoredTextBoxNS.TextChangedEventArgs>(this.OnTextChanged);
          this.fctb.KeyDown += new System.Windows.Forms.KeyEventHandler(this.OnKeyDown);
          this.map.Dock = System.Windows.Forms.DockStyle.Right;
          this.map.Target = this.fctb;
          this.ClientSize = new System.Drawing.Size(400, 300);
          this.Controls.Add(this.fctb);
          this.Controls.Add(this.map);
          this.Name = "Editor";
          ((System.ComponentModel.ISupportInitialize)(this.fctb)).EndInit();
          this.ResumeLayout(false);
        }

        private FastColoredTextBoxNS.FastColoredTextBox fctb;
        private FastColoredTextBoxNS.DocumentMap map;
      }
    }
    """;

  private const string Code = """
    using System;
    using System.Drawing;
    using System.Windows.Forms;
    using FastColoredTextBoxNS;
    namespace Notes {
      public partial class Editor : Form {
        private readonly TextStyle _blue = new TextStyle(Brushes.Blue, null, FontStyle.Bold);
        private readonly AutocompleteMenu _menu;
        public Editor() {
          InitializeComponent();
          _menu = new AutocompleteMenu(fctb);
          _menu.Items.SetAutocompleteItems(new[] { new MethodAutocompleteItem("Length") });
          _menu.Selected += (s, e) => Text = e.Item.Text;
        }

        private void OnTextChanged(object sender, TextChangedEventArgs e) {
          e.ChangedRange.ClearStyle(_blue);
          e.ChangedRange.SetStyle(_blue, @"\bclass\b");
          e.ChangedRange.SetFoldingMarkers("{", "}");
        }

        private void OnKeyDown(object sender, KeyEventArgs e) {
          if (e.KeyData == (Keys.Control | Keys.G)) {
            var place = new Place(0, fctb.LinesCount - 1);
            fctb.Selection = new Range(fctb, place, place);
            fctb.DoSelectionVisible();
          }
        }
      }

      class Marker : Style {
        public override void Draw(Graphics gr, Point position, Range range) {
          var size = GetSizeOfRange(range);
          gr.DrawRectangle(Pens.Red, new Rectangle(position, size));
        }
      }

      class Mine : FastColoredTextBox {
        protected override void OnMouseDown(MouseEventArgs e) {
          base.OnMouseDown(e);
          if (e.Button == MouseButtons.Right)
            BookmarkLine(PointToPlace(e.Location).iLine);
        }
      }
    }
    """;

  private static string Project(string items) => $"""
    <Project Sdk="Microsoft.NET.Sdk">
      <PropertyGroup><OutputType>WinExe</OutputType><TargetFramework>net48</TargetFramework><UseWindowsForms>true</UseWindowsForms></PropertyGroup>
      <ItemGroup>{items}</ItemGroup>
    </Project>
    """;

  private static readonly MetadataReference PortReference = MetadataReference.CreateFromFile(typeof(FastColoredTextBoxNS.FastColoredTextBox).Assembly.Location);

  private static void Compile(params string[] sources) {
    var errors = WinFormsReference.Instance.Toolkit.AddReferences(PortReference).AddSyntaxTrees(sources.Select(s => CSharpSyntaxTree.ParseText(s)))
      .WithOptions(new(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: true)).GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
    Assert.That(errors, Is.Empty, string.Join("\n", errors) + "\n" + string.Join("\n", sources));
  }

  private static IEnumerable<MigrationItem> Open(ProjectImportResult result) => result.Report.Items.Where(i => i.Outcome is MigrationOutcome.NeedsAttention or MigrationOutcome.Fallback);

  [TestCase("""<PackageReference Include="FCTB" Version="2.16.24" />""")]
  [TestCase("""<PackageReference Include="FastColoredTextBox.Net6" Version="2.16.28" />""")]
  [TestCase("""<Reference Include="FastColoredTextBox, Version=2.16.24.0"><HintPath>..\lib\FastColoredTextBox.dll</HintPath></Reference>""")]
  public async Task Given_AnApplicationWithThePackage_When_Imported_Then_ItKeepsItsCodeAndGetsThePort(string reference) {
    this.Write("Notes.csproj", Project(reference));
    this.Write("Editor.Designer.cs", Designer);
    this.Write("Editor.cs", Code);

    var result = await this.Import("Notes.csproj");

    var designer = this.Read("Editor.Designer.cs");
    var code = this.Read("Editor.cs");
    Assert.Multiple(() => {
      Assert.That(Open(result), Is.Empty, string.Join("\n", Open(result)));
      Assert.That(designer + code, Does.Not.Contain("WINFORMS_ORIGINAL").And.Not.Contain("CodeTextBox"));
      Assert.That(designer, Does.Contain("new FastColoredTextBoxNS.FastColoredTextBox()").And.Contain("this.fctb.Language = FastColoredTextBoxNS.Language.CSharp;").And.Match(@"this\.fctb\.ImeMode = [\w.:]*ImeMode\.On;"));
      Assert.That(this.Packages("Notes.csproj"), Does.ContainKey(Port).And.Not.ContainKey("FCTB").And.Not.ContainKey("FastColoredTextBox.Net6"));
      Assert.That(this.Read("Notes.csproj"), Does.Not.Contain("HintPath"));
      Assert.That(result.Report.Items.Where(i => i.Item == "FastColoredTextBox").Select(i => i.Outcome), Is.EqualTo(new[] { MigrationOutcome.Mapped }));
    });
    Compile(designer, code);
  }

  [Test]
  public async Task Given_AVisualBasicApplicationWithThePackage_When_Imported_Then_ItKeepsItsCodeAndGetsThePort() {
    this.Write("Notes.vbproj", """
      <Project Sdk="Microsoft.NET.Sdk">
        <PropertyGroup><OutputType>WinExe</OutputType><TargetFramework>net48</TargetFramework><UseWindowsForms>true</UseWindowsForms>
          <RootNamespace>Notes</RootNamespace><StartupObject>Notes.Editor</StartupObject></PropertyGroup>
        <ItemGroup><PackageReference Include="FCTB" Version="2.16.24" /></ItemGroup>
        <ItemGroup><Import Include="System.Drawing" /><Import Include="System.Windows.Forms" /><Import Include="FastColoredTextBoxNS" /></ItemGroup>
      </Project>
      """);
    this.Write("Editor.vb", """
      Public Class Editor
          Inherits Form
          Private WithEvents fctb As New FastColoredTextBox()
          Private ReadOnly blue As New TextStyle(Brushes.Blue, Nothing, FontStyle.Bold)

          Public Sub New()
              fctb.Dock = DockStyle.Fill
              Controls.Add(fctb)
          End Sub

          Private Sub fctb_TextChanged(sender As Object, e As TextChangedEventArgs) Handles fctb.TextChanged
              e.changedrange.clearstyle(blue)
              e.ChangedRange.SetStyle(blue, "\bClass\b")
              For Each found As Range In fctb.Range.GetRanges("x")
                  fctb.Text = fctb.Lines(found.Start.iLine)
              Next
          End Sub
      End Class
      """);

    var result = await this.Import("Notes.vbproj");

    var code = this.Read("Editor.cs");
    Assert.Multiple(() => {
      Assert.That(Open(result), Is.Empty, string.Join("\n", Open(result)));
      Assert.That(code, Does.Contain("e.ChangedRange.ClearStyle(blue)").And.Contain("fctb.Lines[found.Start.iLine]").And.Not.Contain("WINFORMS_ORIGINAL"), code);
      Assert.That(this.Packages("Notes.csproj"), Does.ContainKey(Port).And.Not.ContainKey("FCTB"));
    });
  }

  [Test]
  public async Task Given_AMemberThePortLacks_When_Imported_Then_ItIsReportedAndKeptAside() {
    this.Write("Notes.csproj", Project("""<PackageReference Include="FCTB" Version="2.16.24" />"""));
    this.Write("Input.cs", """
      using FastColoredTextBoxNS;
      namespace Notes {
        class Input {
          void Attach(FastColoredTextBox box) {
            FastColoredTextBox.ImmAssociateContext(box.Handle, FastColoredTextBox.ImmGetContext(box.Handle));
            box.Refresh();
          }
        }
      }
      """);

    var result = await this.Import("Notes.csproj");

    Assert.Multiple(() => {
      Assert.That(this.Read("Input.cs"), Does.Contain("#if WINFORMS_ORIGINAL").And.Contain("box.Refresh();"));
      Assert.That(Open(result).Where(i => i.Detail.Contains("ImmGetContext", StringComparison.Ordinal)).Select(i => i.Line), Is.EqualTo(new[] { 5 }), string.Join("\n", Open(result)));
    });
  }

  [Test]
  public async Task Given_ASolutionWithTheControlsSource_When_Imported_Then_OnlyThePackageUserGetsThePort() {
    this.Write("Suite.slnx", """<Solution><Project Path="ByPackage/ByPackage.csproj" /><Project Path="BySource/BySource.csproj" /><Project Path="Fctb/Fctb.csproj" /></Solution>""");
    this.Write("Fctb/Fctb.csproj", Project("").Replace("<OutputType>WinExe</OutputType>", "", StringComparison.Ordinal));
    this.Write("Fctb/FastColoredTextBox.cs", """
      using System.Windows.Forms;
      namespace FastColoredTextBoxNS { public class FastColoredTextBox : UserControl { public int Own { get; set; } public bool ReadOnly { get; set; } } }
      """);
    const string user = """
      using FastColoredTextBoxNS;
      namespace Client { class Tool { static void Lock(FastColoredTextBox box) { box.ReadOnly = true; } } }
      """;
    this.Write("BySource/BySource.csproj", Project("""<ProjectReference Include="../Fctb/Fctb.csproj" />"""));
    this.Write("BySource/Tool.cs", user);
    this.Write("ByPackage/ByPackage.csproj", Project("""<PackageReference Include="FCTB" Version="2.16.24" />"""));
    this.Write("ByPackage/Tool.cs", user);

    var result = await this.Import("Suite.slnx");

    Assert.Multiple(() => {
      Assert.That(this.Packages("ByPackage/ByPackage.csproj"), Does.ContainKey(Port));
      Assert.That(this.Packages("BySource/BySource.csproj"), Does.Not.ContainKey(Port));
      Assert.That(this.Packages("Fctb/Fctb.csproj"), Does.Not.ContainKey(Port));
      Assert.That(this.Read("BySource/Tool.cs"), Is.EqualTo(this.Read("ByPackage/Tool.cs")));
      Assert.That(Open(result), Is.Empty, string.Join("\n", Open(result)));
    });
  }

  [Test]
  public async Task Given_AProjectThatDropsTheControl_When_Imported_Then_ThePackageGoesWithoutAPort() {
    this.Write("Notes.csproj", Project("""<PackageReference Include="FCTB" Version="2.16.24" />"""));
    this.Write("Tool.cs", "namespace Client { class Tool { } }");

    await this.Import("Notes.csproj");

    Assert.That(this.Packages("Notes.csproj"), Does.Not.ContainKey(Port).And.Not.ContainKey("FCTB"));
  }

  [Test]
  public void Given_AMappingFileWithAnUnknownPort_Then_ItIsRefused()
    => Assert.That(() => WinFormsMappingFile.Parse("""{ "format": 1, "name": "X", "version": 1, "port": "Nobody.Knows" }""", "x.json"),
      Throws.TypeOf<WinFormsMappingException>().With.Message.Contains("'Nobody.Knows' is not a port the toolkit ships"));

  /// <summary>The declarations the import binds against compile over WinForms, and the port has each of their members.</summary>
  [Test]
  public void Given_ThePortsApi_Then_ThePortHasEveryMember() {
    var api = WinFormsPort.Find(Port)!.Api;
    var original = WinFormsReference.Instance.WinForms.AddSyntaxTrees(CSharpSyntaxTree.ParseText(api)).WithOptions(new(OutputKind.DynamicallyLinkedLibrary));
    var errors = original.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
    var toolkit = WinFormsReference.Instance.Toolkit.AddReferences(PortReference);
    var port = (IAssemblySymbol)toolkit.GetAssemblyOrModuleSymbol(PortReference)!;

    var missing = Members(original.Assembly.GlobalNamespace).Except(Members(port.GlobalNamespace)).Order(StringComparer.Ordinal);

    Assert.Multiple(() => {
      Assert.That(errors, Is.Empty, string.Join("\n", errors));
      Assert.That(missing, Is.EqualTo(new[] {
        "FastColoredTextBox.ImmAssociateContext(2)", // Windows' input method calls: the toolkit feeds composed text to every control
        "FastColoredTextBox.ImmGetContext(1)",
      }));
    });
  }

  /// <summary>Each public and protected member as type, name and parameter count, inherited ones left out.</summary>
  private static HashSet<string> Members(INamespaceSymbol space) {
    var found = new HashSet<string>(StringComparer.Ordinal);
    foreach (var type in space.GetNamespaceMembers().First(n => n.Name == "FastColoredTextBoxNS").GetTypeMembers())
      Add(type);
    return found;

    void Add(INamedTypeSymbol type) {
      if (!Visible(type))
        return;
      found.Add(type.Name);
      foreach (var member in type.GetMembers()) {
        if (member is INamedTypeSymbol nested)
          Add(nested);
        else if (Visible(member) && !member.IsOverride && !member.IsImplicitlyDeclared && member is not IMethodSymbol { AssociatedSymbol: not null })
          found.Add($"{type.Name}.{member.Name}" + (member is IMethodSymbol m ? $"({m.Parameters.Length})" : ""));
      }
    }

    static bool Visible(ISymbol s) => s.DeclaredAccessibility is Accessibility.Public or Accessibility.Protected or Accessibility.ProtectedOrInternal;
  }
}
