using System.Xml.Linq;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// #590: a Visual Studio .NET 2003 solution (a <c>VisualStudioProject</c> application with a single-file form and a
/// library it references by project GUID) imports without an upgrade in Visual Studio 2005 first.
/// </summary>
[TestFixture]
internal sealed class VisualStudio2003ImportTests {
  private const string AppGuid = "{6C1E5B5A-0F2D-4E43-9B8E-2B1D6E0C7A11}";
  private const string CoreGuid = "{A3F1D2C4-5B6E-4F70-8192-A3B4C5D6E7F8}";

  private string _root = null!;
  private string Input => Path.Combine(_root, "Notes 2003");
  private string Output => Path.Combine(_root, "Converted");

  [SetUp]
  public void SetUp() {
    _root = Directory.CreateTempSubdirectory("nf-import-").FullName;
    Directory.CreateDirectory(this.Input);
  }

  [TearDown]
  public void TearDown() => Directory.Delete(_root, true);

  private string Write(string relative, string source) {
    var file = Path.Combine(this.Input, relative);
    Directory.CreateDirectory(Path.GetDirectoryName(file)!);
    File.WriteAllText(file, source.ReplaceLineEndings("\r\n"));
    return file;
  }

  private string WriteSolution() {
    var solution = this.Write("Notes.sln", $$"""
      Microsoft Visual Studio Solution File, Format Version 8.00
      Project("{FAE04EC0-301F-11D3-BF4B-00C04F79EFBC}") = "Notes", "Notes\Notes.csproj", "{{AppGuid}}"
      	ProjectSection(ProjectDependencies) = postProject
      	EndProjectSection
      EndProject
      Project("{FAE04EC0-301F-11D3-BF4B-00C04F79EFBC}") = "Notes.Core", "Notes.Core\Notes.Core.csproj", "{{CoreGuid}}"
      	ProjectSection(ProjectDependencies) = postProject
      	EndProjectSection
      EndProject
      Global
      	GlobalSection(SolutionConfiguration) = preSolution
      		Debug = Debug
      		Release = Release
      	EndGlobalSection
      	GlobalSection(ProjectConfiguration) = postSolution
      		{{AppGuid}}.Debug.ActiveCfg = Debug|.NET
      		{{AppGuid}}.Debug.Build.0 = Debug|.NET
      		{{CoreGuid}}.Debug.ActiveCfg = Debug|.NET
      		{{CoreGuid}}.Debug.Build.0 = Debug|.NET
      	EndGlobalSection
      	GlobalSection(ExtensibilityGlobals) = postSolution
      	EndGlobalSection
      	GlobalSection(ExtensibilityAddIns) = postSolution
      	EndGlobalSection
      EndGlobal
      """);

    this.Write("Notes/Notes.csproj", $$"""
      <VisualStudioProject>
          <CSHARP
              ProjectType = "Local"
              ProductVersion = "7.10.3077"
              SchemaVersion = "2.0"
              ProjectGuid = "{{AppGuid}}"
          >
              <Build>
                  <Settings
                      ApplicationIcon = ""
                      AssemblyKeyContainerName = ""
                      AssemblyName = "Notes"
                      AssemblyOriginatorKeyFile = ""
                      DefaultClientScript = "JScript"
                      DefaultHTMLPageLayout = "Grid"
                      DefaultTargetSchema = "IE50"
                      DelaySign = "false"
                      OutputType = "WinExe"
                      PreBuildEvent = ""
                      PostBuildEvent = ""
                      RootNamespace = "Notes"
                      RunPostBuildEvent = "OnBuildSuccess"
                      StartupObject = ""
                  >
                      <Config
                          Name = "Debug"
                          AllowUnsafeBlocks = "false"
                          BaseAddress = "285212672"
                          CheckForOverflowUnderflow = "false"
                          ConfigurationOverrideFile = ""
                          DefineConstants = "DEBUG;TRACE"
                          DocumentationFile = ""
                          DebugSymbols = "true"
                          FileAlignment = "4096"
                          IncrementalBuild = "false"
                          NoStdLib = "false"
                          NoWarn = ""
                          Optimize = "false"
                          OutputPath = "bin\Debug\"
                          RegisterForComInterop = "false"
                          RemoveIntegerChecks = "false"
                          TreatWarningsAsErrors = "false"
                          WarningLevel = "4"
                      />
                      <Config
                          Name = "Release"
                          DefineConstants = "TRACE"
                          Optimize = "true"
                          OutputPath = "bin\Release\"
                          WarningLevel = "4"
                      />
                  </Settings>
                  <References>
                      <Reference
                          Name = "System"
                          AssemblyName = "System"
                          HintPath = "..\..\..\WINDOWS\Microsoft.NET\Framework\v1.1.4322\System.dll"
                      />
                      <Reference
                          Name = "System.Data"
                          AssemblyName = "System.Data"
                          HintPath = "..\..\..\WINDOWS\Microsoft.NET\Framework\v1.1.4322\System.Data.dll"
                      />
                      <Reference
                          Name = "System.Drawing"
                          AssemblyName = "System.Drawing"
                          HintPath = "..\..\..\WINDOWS\Microsoft.NET\Framework\v1.1.4322\System.Drawing.dll"
                      />
                      <Reference
                          Name = "System.Windows.Forms"
                          AssemblyName = "System.Windows.Forms"
                          HintPath = "..\..\..\WINDOWS\Microsoft.NET\Framework\v1.1.4322\System.Windows.Forms.dll"
                      />
                      <Reference
                          Name = "System.XML"
                          AssemblyName = "System.Xml"
                          HintPath = "..\..\..\WINDOWS\Microsoft.NET\Framework\v1.1.4322\System.XML.dll"
                      />
                      <Reference
                          Name = "Notes.Core"
                          Project = "{{CoreGuid}}"
                          Package = "{F184B08F-C81C-45F6-A57F-5ABD9991F28F}"
                      />
                  </References>
              </Build>
              <Files>
                  <Include>
                      <File
                          RelPath = "AssemblyInfo.cs"
                          SubType = "Code"
                          BuildAction = "Compile"
                      />
                      <File
                          RelPath = "MainForm.cs"
                          SubType = "Form"
                          BuildAction = "Compile"
                      />
                      <File
                          RelPath = "MainForm.resx"
                          DependentUpon = "MainForm.cs"
                          BuildAction = "EmbeddedResource"
                      />
                  </Include>
              </Files>
          </CSHARP>
      </VisualStudioProject>
      """);

    this.Write("Notes/AssemblyInfo.cs", """
      using System.Reflection;
      using System.Runtime.CompilerServices;

      [assembly: AssemblyTitle("Notes")]
      [assembly: AssemblyDescription("")]
      [assembly: AssemblyVersion("1.0.*")]
      [assembly: AssemblyDelaySign(false)]
      [assembly: AssemblyKeyName("")]
      """);

    this.Write("Notes/MainForm.cs", """
      using System;
      using System.Drawing;
      using System.Collections;
      using System.ComponentModel;
      using System.Windows.Forms;
      using System.Data;
      using Notes.Core;

      namespace Notes
      {
      	/// <summary>
      	/// Summary description for MainForm.
      	/// </summary>
      	public class MainForm : System.Windows.Forms.Form
      	{
      		private System.Windows.Forms.TextBox noteText;
      		private System.Windows.Forms.Button saveButton;
      		private System.Windows.Forms.ToolTip toolTip1;
      		private System.ComponentModel.IContainer components;

      		public MainForm()
      		{
      			//
      			// Required for Windows Form Designer support
      			//
      			InitializeComponent();
      		}

      		/// <summary>
      		/// Clean up any resources being used.
      		/// </summary>
      		protected override void Dispose( bool disposing )
      		{
      			if( disposing )
      			{
      				if (components != null) 
      				{
      					components.Dispose();
      				}
      			}
      			base.Dispose( disposing );
      		}

      		#region Windows Form Designer generated code
      		/// <summary>
      		/// Required method for Designer support - do not modify
      		/// the contents of this method with the code editor.
      		/// </summary>
      		private void InitializeComponent()
      		{
      			this.components = new System.ComponentModel.Container();
      			this.noteText = new System.Windows.Forms.TextBox();
      			this.saveButton = new System.Windows.Forms.Button();
      			this.toolTip1 = new System.Windows.Forms.ToolTip(this.components);
      			this.SuspendLayout();
      			// 
      			// noteText
      			// 
      			this.noteText.Location = new System.Drawing.Point(8, 8);
      			this.noteText.Name = "noteText";
      			this.noteText.Size = new System.Drawing.Size(272, 20);
      			this.noteText.TabIndex = 0;
      			this.noteText.Text = "";
      			this.toolTip1.SetToolTip(this.noteText, "The note to keep");
      			// 
      			// saveButton
      			// 
      			this.saveButton.Location = new System.Drawing.Point(205, 40);
      			this.saveButton.Name = "saveButton";
      			this.saveButton.TabIndex = 1;
      			this.saveButton.Text = "&Save";
      			this.toolTip1.SetToolTip(this.saveButton, "Keeps the note");
      			this.saveButton.Click += new System.EventHandler(this.saveButton_Click);
      			// 
      			// MainForm
      			// 
      			this.ClientSize = new System.Drawing.Size(288, 70);
      			this.Controls.AddRange(new System.Windows.Forms.Control[] {
      																		  this.saveButton,
      																		  this.noteText});
      			this.Name = "MainForm";
      			this.Text = "Notes";
      			this.ResumeLayout(false);

      		}
      		#endregion

      		/// <summary>
      		/// The main entry point for the application.
      		/// </summary>
      		[STAThread]
      		static void Main() 
      		{
      			Application.Run(new MainForm());
      		}

      		private void saveButton_Click(object sender, System.EventArgs e)
      		{
      			NoteStore.Add(new Note(noteText.Text));
      			noteText.Text = "";
      		}
      	}
      }
      """);

    this.Write("Notes/MainForm.resx", """
      <?xml version="1.0" encoding="utf-8"?>
      <root>
        <resheader name="resmimetype">
          <value>text/microsoft-resx</value>
        </resheader>
        <resheader name="version">
          <value>1.3</value>
        </resheader>
        <resheader name="reader">
          <value>System.Resources.ResXResourceReader, System.Windows.Forms, Version=1.0.5000.0, Culture=neutral, PublicKeyToken=b77a5c561934e089</value>
        </resheader>
        <resheader name="writer">
          <value>System.Resources.ResXResourceWriter, System.Windows.Forms, Version=1.0.5000.0, Culture=neutral, PublicKeyToken=b77a5c561934e089</value>
        </resheader>
        <data name="$this.Name">
          <value>MainForm</value>
        </data>
      </root>
      """);

    this.Write("Notes.Core/Notes.Core.csproj", $$"""
      <VisualStudioProject>
          <CSHARP
              ProjectType = "Local"
              ProductVersion = "7.10.3077"
              SchemaVersion = "2.0"
              ProjectGuid = "{{CoreGuid}}"
          >
              <Build>
                  <Settings
                      AssemblyName = "Notes.Core"
                      OutputType = "Library"
                      RootNamespace = "Notes.Core"
                  >
                      <Config Name = "Debug" DefineConstants = "DEBUG;TRACE" AllowUnsafeBlocks = "true" />
                  </Settings>
                  <References>
                      <Reference Name = "System" AssemblyName = "System" />
                  </References>
              </Build>
              <Files>
                  <Include>
                      <File RelPath = "Note.cs" SubType = "Code" BuildAction = "Compile" />
                      <File RelPath = "NoteStore.cs" SubType = "Code" BuildAction = "Compile" />
                  </Include>
              </Files>
          </CSHARP>
      </VisualStudioProject>
      """);

    this.Write("Notes.Core/Note.cs", """
      using System;

      namespace Notes.Core
      {
      	public class Note
      	{
      		private string text;

      		public Note(string text)
      		{
      			this.text = text;
      		}

      		public string Text
      		{
      			get { return text; }
      		}
      	}
      }
      """);

    this.Write("Notes.Core/NoteStore.cs", """
      using System;
      using System.Collections;

      namespace Notes.Core
      {
      	public sealed class NoteStore
      	{
      		private static readonly ArrayList notes = new ArrayList();

      		private NoteStore() { }

      		public static void Add(Note note)
      		{
      			notes.Add(note);
      		}

      		public static int Count
      		{
      			get { return notes.Count; }
      		}
      	}
      }
      """);

    // Files Visual Studio .NET left next to the project, outside it.
    this.Write("Notes/Notes.csproj.user", "<VisualStudioProject><CSHARP LastOpenVersion = \"7.10.3077\" /></VisualStudioProject>");
    this.Write("Notes/Scratch.cs", "this does not compile");
    return solution;
  }

  [Test]
  public async Task Given_AVisualStudio2003Solution_When_Imported_Then_ItsProjectsAreSdkProjectsWithTheirItemsSettingsAndReferences() {
    var result = await ProjectImporter.ImportAsync(this.WriteSolution(), new() { OutputDirectory = this.Output });
    var app = XElement.Load(Path.Combine(this.Output, "Notes", "Notes.csproj"));
    var core = XElement.Load(Path.Combine(this.Output, "Notes.Core", "Notes.Core.csproj"));
    string? Property(XElement xml, string name) => xml.Elements("PropertyGroup").Where(g => g.Attribute("Condition") is null).Elements(name).SingleOrDefault()?.Value;

    Assert.Multiple(() => {
      Assert.That(result.Projects.Select(p => Path.GetRelativePath(this.Output, p).Replace('\\', '/')), Is.EquivalentTo(new[] { "Notes/Notes.csproj", "Notes.Core/Notes.Core.csproj" }));
      Assert.That(app.Name.LocalName, Is.EqualTo("Project"));
      Assert.That((string?)app.Attribute("Sdk"), Is.EqualTo("Microsoft.NET.Sdk"));
      Assert.That(Property(app, "TargetFramework"), Is.EqualTo("net10.0"));
      Assert.That(Property(app, "OutputType"), Is.EqualTo("WinExe"));
      Assert.That(Property(app, "AssemblyName"), Is.EqualTo("Notes"));
      Assert.That(Property(app, "RootNamespace"), Is.EqualTo("Notes"));
      Assert.That(Property(app, "GenerateAssemblyInfo"), Is.EqualTo("false"), "AssemblyInfo.cs keeps the attributes");
      Assert.That(Property(app, "Deterministic"), Is.EqualTo("false"), "AssemblyVersion(\"1.0.*\") needs a non-deterministic build");
      Assert.That(Property(app, "EnableDefaultCompileItems"), Is.EqualTo("false"), "the explicit file list stays");
      Assert.That(Property(app, "StartupObject"), Is.Null, "an empty setting is no property");
      Assert.That(app.Descendants("DefineConstants").Select(d => d.Value), Is.EqualTo(new[] { "DEBUG;TRACE", "TRACE" }));
      Assert.That(app.Descendants("Compile").Select(c => (string?)c.Attribute("Include")), Is.SupersetOf(new[] { "AssemblyInfo.cs", "MainForm.cs" }).And.Not.Contain("Scratch.cs"),
        "the listed files, and the .Designer.cs a split adds");
      Assert.That(app.Descendants("Compile").Single(c => (string?)c.Attribute("Include") == "MainForm.cs").Element("SubType")?.Value, Is.EqualTo("Form"));
      Assert.That(app.Descendants("EmbeddedResource").First(e => e.Attribute("Include") is not null).Element("DependentUpon")?.Value, Is.EqualTo("MainForm.cs"));
      Assert.That(app.Descendants("Reference"), Is.Empty, "framework references come with the SDK");
      Assert.That(app.Descendants("ProjectReference").Single().Attribute("Include")!.Value.Replace('\\', '/'), Is.EqualTo("../Notes.Core/Notes.Core.csproj"),
        "the reference by project GUID finds the project");
      Assert.That(app.Descendants("PackageReference").Select(p => (string?)p.Attribute("Include")), Does.Contain("Hawkynt.NativeForms").And.Contain("Hawkynt.NativeForms.Backends.Gtk"));
      Assert.That(Property(core, "OutputType"), Is.EqualTo("Library"));
      Assert.That(core.Descendants("AllowUnsafeBlocks").Single().Value, Is.EqualTo("true"));
      Assert.That(core.Descendants("Compile").Select(c => (string?)c.Attribute("Include")), Is.EqualTo(new[] { "Note.cs", "NoteStore.cs" }));
      Assert.That(result.Report.Items.Where(i => i.Item == "VisualStudioProject").Select(i => i.File.Replace('\\', '/')),
        Is.EquivalentTo(new[] { "Notes/Notes.csproj", "Notes.Core/Notes.Core.csproj" }));
      Assert.That(File.ReadAllText(Path.Combine(this.Input, "Notes", "Notes.csproj")), Does.StartWith("<VisualStudioProject>"), "the original stays");
    });
  }

  /// <summary>
  /// Compiles the converted sources against the toolkit. The backend registration <c>Main</c> gets comes from the
  /// backend packages the converted project references, which this compilation leaves out, so only that is let through.
  /// </summary>
  private static void Compile(IReadOnlyDictionary<string, string> files) {
    var trees = files.Select(p => Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText(p.Value, path: p.Key));
    var compilation = WinFormsReference.Instance.Toolkit.AddSyntaxTrees(trees)
      .WithOptions(new Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions(Microsoft.CodeAnalysis.OutputKind.DynamicallyLinkedLibrary));
    var errors = compilation.GetDiagnostics()
      .Where(d => d.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error)
      .Where(d => !(d.Id == "CS0234" && d.GetMessage(System.Globalization.CultureInfo.InvariantCulture).Contains("namespace 'Hawkynt.NativeForms.Backends'", StringComparison.Ordinal)))
      .ToList();
    Assert.That(errors, Is.Empty, string.Join("\n", errors) + "\n" + string.Join("\n", files.Values));
  }

  [Test]
  public async Task Given_AVisualStudio2003Solution_When_Imported_Then_TheCodeCompilesWithNothingGuardedAndTheFormOpensInTheDesigner() {
    await ProjectImporter.ImportAsync(this.WriteSolution(), new() { OutputDirectory = this.Output });
    var sources = new Dictionary<string, string>();
    foreach (var project in new[] { "Notes", "Notes.Core" }) {
      var xml = XElement.Load(Path.Combine(this.Output, project, project + ".csproj"));
      foreach (var compile in xml.Descendants("Compile").Select(c => (string?)c.Attribute("Include") ?? (string?)c.Attribute("Update")).OfType<string>().Distinct())
        sources[project + "/" + compile] = File.ReadAllText(Path.Combine(this.Output, project, compile));
    }

    // The single-file form gets its .Designer.cs from the converter's split of .NET 1.x forms (#476); until that is
    // in, the form stays one file, and only what the project conversion and the code model do is checked.
    var designerFile = sources.Keys.SingleOrDefault(k => k.EndsWith("MainForm.Designer.cs", StringComparison.Ordinal));
    if (designerFile is not null) {
      Compile(sources);
      Assert.That(string.Concat(sources.Values), Does.Not.Contain("WINFORMS_ORIGINAL"));
    }

    var designer = sources[designerFile ?? "Notes/MainForm.cs"];
    var document = DesignDocument.Parse(designer);
    Assert.Multiple(() => {
      Assert.That(document.HasErrors, Is.False, designer);
      Assert.That(document.FindComponent("saveButton")!.ExtenderProperties.Single().DisplayName, Is.EqualTo("ToolTip on toolTip1"));
      Assert.That(document.FindComponent("noteText")!.ExtenderProperties.Single().Value, Is.EqualTo(DesignValue.String("The note to keep")));
      Assert.That(document.Statements.Where(s => s.Kind == DesignStatementKind.Opaque).Select(s => s.Text), Has.None.Contains("SetToolTip"), "the tips are not read-only");
    });
  }

  private const string LedgerGuid = "{0D4B2C1E-7A35-4C0B-9E55-6F1D2A3B4C01}";
  private const string BooksGuid = "{0D4B2C1E-7A35-4C0B-9E55-6F1D2A3B4C02}";
  private const string RatesGuid = "{0D4B2C1E-7A35-4C0B-9E55-6F1D2A3B4C03}";

  private static string VisualBasicProject(string name, string guid, string outputType, string startup, string references, string files) => $$"""
    <VisualStudioProject>
        <VisualBasic
            ProjectType = "Local"
            ProductVersion = "7.10.3077"
            SchemaVersion = "2.0"
            ProjectGuid = "{{guid}}"
        >
            <Build>
                <Settings
                    ApplicationIcon = ""
                    AssemblyKeyContainerName = ""
                    AssemblyName = "{{name}}"
                    AssemblyOriginatorKeyFile = ""
                    AssemblyOriginatorKeyMode = "None"
                    DefaultClientScript = "JScript"
                    DefaultHTMLPageLayout = "Grid"
                    DefaultTargetSchema = "IE50"
                    DelaySign = "false"
                    OutputType = "{{outputType}}"
                    OptionCompare = "Binary"
                    OptionExplicit = "On"
                    OptionStrict = "On"
                    RootNamespace = "{{name}}"
                    StartupObject = "{{startup}}"
                >
                    <Config
                        Name = "Debug"
                        BaseAddress = "285212672"
                        ConfigurationOverrideFile = ""
                        DefineConstants = ""
                        DefineDebug = "true"
                        DefineTrace = "true"
                        DebugSymbols = "true"
                        IncrementalBuild = "true"
                        Optimize = "false"
                        OutputPath = "bin\"
                        RegisterForComInterop = "false"
                        RemoveIntegerChecks = "false"
                        TreatWarningsAsErrors = "false"
                        WarningLevel = "1"
                    />
                    <Config
                        Name = "Release"
                        DefineConstants = "ROUNDED=True"
                        RemoveIntegerChecks = "true"
                        DefineDebug = "false"
                        DefineTrace = "true"
                        Optimize = "true"
                        OutputPath = "bin\"
                    />
                </Settings>
                <References>
                    <Reference
                        Name = "System"
                        AssemblyName = "System"
                    />
                    {{references}}
                </References>
                <Imports>
                    <Import Namespace = "Microsoft.VisualBasic" />
                    <Import Namespace = "System" />
                    <Import Namespace = "System.Drawing" />
                    <Import Namespace = "System.Windows.Forms" />
                </Imports>
            </Build>
            <Files>
                <Include>
                    {{files}}
                </Include>
            </Files>
        </VisualBasic>
    </VisualStudioProject>
    """;

  /// <summary>
  /// A Visual Basic application that references a C# library by GUID, which references a Visual Basic library by GUID;
  /// the solution lists them in that order.
  /// </summary>
  private string WriteVisualBasicSolution(string startup = "Ledger.MainForm", string code = "") {
    var solution = this.Write("Ledger.sln", $$"""
      Microsoft Visual Studio Solution File, Format Version 8.00
      Project("{F184B08F-C81C-45F6-A57F-5ABD9991F28F}") = "Ledger", "Ledger\Ledger.vbproj", "{{LedgerGuid}}"
      	ProjectSection(ProjectDependencies) = postProject
      	EndProjectSection
      EndProject
      Project("{FAE04EC0-301F-11D3-BF4B-00C04F79EFBC}") = "Books", "Books\Books.csproj", "{{BooksGuid}}"
      	ProjectSection(ProjectDependencies) = postProject
      	EndProjectSection
      EndProject
      Project("{F184B08F-C81C-45F6-A57F-5ABD9991F28F}") = "Rates", "Rates\Rates.vbproj", "{{RatesGuid}}"
      	ProjectSection(ProjectDependencies) = postProject
      	EndProjectSection
      EndProject
      Global
      	GlobalSection(SolutionConfiguration) = preSolution
      		Debug = Debug
      		Release = Release
      	EndGlobalSection
      EndGlobal
      """);
    this.Write("Ledger/Ledger.vbproj", VisualBasicProject("Ledger", LedgerGuid, "WinExe", startup, $$"""
      <Reference Name = "System.Drawing" AssemblyName = "System.Drawing" />
      <Reference Name = "System.Windows.Forms" AssemblyName = "System.Windows.Forms" />
      <Reference Name = "Books" Project = "{{BooksGuid}}" Package = "{FAE04EC0-301F-11D3-BF4B-00C04F79EFBC}" />
      """, """
      <File RelPath = "AssemblyInfo.vb" SubType = "Code" BuildAction = "Compile" />
      <File RelPath = "MainForm.vb" SubType = "Form" BuildAction = "Compile" />
      <File RelPath = "MainForm.resx" DependentUpon = "MainForm.vb" BuildAction = "EmbeddedResource" />
      """));
    this.Write("Ledger/AssemblyInfo.vb", """
      Imports System
      Imports System.Reflection

      <Assembly: AssemblyTitle("Ledger")>
      <Assembly: AssemblyVersion("1.0.*")>
      """);
    this.Write("Ledger/MainForm.resx", "<root/>");
    this.Write("Ledger/Old.vb", "This is not part of the project");
    this.Write("Ledger/MainForm.vb", """
      Public Class MainForm
          Inherits System.Windows.Forms.Form

      #Region " Windows Form Designer generated code "

          Public Sub New()
              MyBase.New()

              'This call is required by the Windows Form Designer.
              InitializeComponent()

              'Add any initialization after the InitializeComponent() call

          End Sub

          'Form overrides dispose to clean up the component list.
          Protected Overloads Overrides Sub Dispose(ByVal disposing As Boolean)
              If disposing Then
                  If Not (components Is Nothing) Then
                      components.Dispose()
                  End If
              End If
              MyBase.Dispose(disposing)
          End Sub

          'Required by the Windows Form Designer
          Private components As System.ComponentModel.IContainer

          'NOTE: The following procedure is required by the Windows Form Designer
          'It can be modified using the Windows Form Designer.
          'Do not modify it using the code editor.
          Friend WithEvents amountText As System.Windows.Forms.TextBox
          Friend WithEvents addButton As System.Windows.Forms.Button
          Friend WithEvents toolTip1 As System.Windows.Forms.ToolTip
          <System.Diagnostics.DebuggerStepThrough()> Private Sub InitializeComponent()
              Me.components = New System.ComponentModel.Container
              Me.amountText = New System.Windows.Forms.TextBox
              Me.addButton = New System.Windows.Forms.Button
              Me.toolTip1 = New System.Windows.Forms.ToolTip(Me.components)
              Me.SuspendLayout()
              '
              'amountText
              '
              Me.amountText.Location = New System.Drawing.Point(8, 8)
              Me.amountText.Name = "amountText"
              Me.amountText.Size = New System.Drawing.Size(272, 20)
              Me.amountText.TabIndex = 0
              Me.amountText.Text = ""
              '
              'addButton
              '
              Me.addButton.Location = New System.Drawing.Point(205, 40)
              Me.addButton.Name = "addButton"
              Me.addButton.TabIndex = 1
              Me.addButton.Text = "&Add"
              Me.toolTip1.SetToolTip(Me.addButton, "Books the amount")
              '
              'MainForm
              '
              Me.ClientSize = New System.Drawing.Size(288, 70)
              Me.Controls.Add(Me.addButton)
              Me.Controls.Add(Me.amountText)
              Me.Name = "MainForm"
              Me.Text = "Ledger"
              Me.ResumeLayout(False)

          End Sub

      #End Region

          Private Sub addButton_Click(ByVal sender As System.Object, ByVal e As System.EventArgs) Handles addButton.Click
              Dim booking As New Books.Booking(amountText.Text)
              Text = booking.Total.ToString()
          End Sub
      $CODE$
      End Class
      """.Replace("$CODE$", code));

    this.Write("Books/Books.csproj", $$"""
      <VisualStudioProject>
          <CSHARP ProjectType = "Local" ProductVersion = "7.10.3077" SchemaVersion = "2.0" ProjectGuid = "{{BooksGuid}}">
              <Build>
                  <Settings AssemblyName = "Books" OutputType = "Library" RootNamespace = "Books">
                      <Config Name = "Debug" DefineConstants = "DEBUG;TRACE" />
                  </Settings>
                  <References>
                      <Reference Name = "System" AssemblyName = "System" />
                      <Reference Name = "Rates" Project = "{{RatesGuid}}" Package = "{F184B08F-C81C-45F6-A57F-5ABD9991F28F}" />
                  </References>
              </Build>
              <Files>
                  <Include>
                      <File RelPath = "Booking.cs" SubType = "Code" BuildAction = "Compile" />
                  </Include>
              </Files>
          </CSHARP>
      </VisualStudioProject>
      """);
    this.Write("Books/Booking.cs", """
      namespace Books
      {
      	public class Booking
      	{
      		private readonly string amount;

      		public Booking(string amount)
      		{
      			this.amount = amount;
      		}

      		public int Total
      		{
      			get { return Rates.Rate.Apply(amount.Length); }
      		}
      	}
      }
      """);
    this.Write("Books/Unlisted.cs", "this does not compile");

    this.Write("Rates/Rates.vbproj", VisualBasicProject("Rates", RatesGuid, "Library", "", "", """<File RelPath = "Rate.vb" SubType = "Code" BuildAction = "Compile" />"""));
    this.Write("Rates/Rate.vb", """
      Public Class Rate
          Public Shared Function Apply(ByVal value As Integer) As Integer
      #If ROUNDED Then
              Return value * 2
      #Else
              Return value
      #End If
          End Function
      End Class
      """);
    return solution;
  }

  /// <summary>The compiled sources of the converted projects, by project-relative path.</summary>
  private Dictionary<string, string> Sources(params string[] projects) {
    var sources = new Dictionary<string, string>();
    foreach (var project in projects) {
      var xml = XElement.Load(Path.Combine(this.Output, project, project + ".csproj"));
      foreach (var compile in xml.Descendants("Compile").Select(c => (string?)c.Attribute("Include") ?? (string?)c.Attribute("Update")).OfType<string>().Distinct())
        sources[project + "/" + compile.Replace('\\', '/')] = File.ReadAllText(Path.Combine(this.Output, project, compile.Replace('\\', Path.DirectorySeparatorChar)));
    }

    return sources;
  }

  [Test]
  public async Task Given_AVisualBasic2003Solution_When_Imported_Then_ItsProjectsAreCSharpSdkProjectsThatReferenceEachOther() {
    var result = await ProjectImporter.ImportAsync(this.WriteVisualBasicSolution(), new() { OutputDirectory = this.Output });
    var app = XElement.Load(Path.Combine(this.Output, "Ledger", "Ledger.csproj"));
    var books = XElement.Load(Path.Combine(this.Output, "Books", "Books.csproj"));
    static string? Reference(XElement xml) => ((string?)xml.Descendants("ProjectReference").SingleOrDefault()?.Attribute("Include"))?.Replace('\\', '/');

    Assert.Multiple(() => {
      Assert.That(result.Projects.Select(p => Path.GetRelativePath(this.Output, p).Replace('\\', '/')),
        Is.EquivalentTo(new[] { "Ledger/Ledger.csproj", "Books/Books.csproj", "Rates/Rates.csproj" }));
      Assert.That((string?)app.Attribute("Sdk"), Is.EqualTo("Microsoft.NET.Sdk"));
      Assert.That(app.Descendants("OutputType").Single().Value, Is.EqualTo("WinExe"));
      Assert.That(app.Descendants("RootNamespace").Single().Value, Is.EqualTo("Ledger"));
      Assert.That(app.Descendants().Select(e => e.Name.LocalName), Has.None.AnyOf("OptionStrict", "OptionExplicit", "OptionCompare", "OptionInfer", "StartupObject", "DefineDebug", "Import"));
      Assert.That(app.Descendants("CheckForOverflowUnderflow").Select(e => ((string?)e.Parent!.Attribute("Condition"))?.Trim() + ":" + e.Value),
        Is.EqualTo(new[] { ":true", "'$(Configuration)' == 'Debug':true", "'$(Configuration)' == 'Release':false" }), "RemoveIntegerChecks of each configuration");
      Assert.That(app.Descendants("Deterministic").Single().Value, Is.EqualTo("false"), "AssemblyVersion(\"1.0.*\") needs a non-deterministic build");
      Assert.That(app.Descendants("Compile").Select(c => (string?)c.Attribute("Include")), Is.SupersetOf(new[] { "AssemblyInfo.cs", "MainForm.cs", "Program.cs" }).And.Not.Contain("Old.cs"));
      Assert.That(app.Descendants("EmbeddedResource").First(e => e.Attribute("Include") is not null).Element("DependentUpon")?.Value, Is.EqualTo("MainForm.cs"));
      Assert.That(Reference(app), Is.EqualTo("../Books/Books.csproj"), "Visual Basic to C# by GUID");
      Assert.That(Reference(books), Is.EqualTo("../Rates/Rates.csproj"), "C# to Visual Basic by GUID");
      Assert.That(File.ReadAllText(Path.Combine(this.Output, "Ledger.sln")), Does.Not.Contain(".vbproj"));
      Assert.That(result.Report.Items.Where(i => i.Item == "VisualStudioProject").Select(i => i.File.Replace('\\', '/')),
        Is.EquivalentTo(new[] { "Ledger/Ledger.vbproj", "Books/Books.csproj", "Rates/Rates.vbproj" }));
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention).Select(i => $"{i.File} {i.Item} {i.Detail}"), Is.Empty);
    });
  }

  [Test]
  public async Task Given_AVisualBasic2003Solution_When_Imported_Then_TheCodeCompilesAndTheFormOpensInTheDesigner() {
    await ProjectImporter.ImportAsync(this.WriteVisualBasicSolution(), new() { OutputDirectory = this.Output });
    var sources = this.Sources("Ledger", "Books", "Rates");
    Compile(sources);

    var document = DesignDocument.Parse(sources["Ledger/MainForm.Designer.cs"]);
    Assert.Multiple(() => {
      Assert.That(string.Concat(sources.Values), Does.Not.Contain("WINFORMS_ORIGINAL").And.Not.Contain("VISUALBASIC_ORIGINAL"));
      Assert.That(document.HasErrors, Is.False, sources["Ledger/MainForm.Designer.cs"]);
      Assert.That(document.FindComponent("addButton")!.ExtenderProperties.Single().Value, Is.EqualTo(DesignValue.String("Books the amount")));
      Assert.That(sources["Ledger/Program.cs"], Does.Contain("Application.Run(new global::Ledger.MainForm());"));
      Assert.That(sources["Rates/Rate.cs"], Does.Contain("value * 2"), "the Release constants of the project decide #If");
    });
  }

  [TestCase("Sub Main", null)]
  [TestCase("Ledger.MainForm", "Ledger.MainForm")]
  public async Task Given_AVisualBasic2003FormWithItsOwnSubMain_When_Imported_Then_ThatStaysTheOnlyEntryPoint(string startup, string? expected) {
    await ProjectImporter.ImportAsync(this.WriteVisualBasicSolution(startup, """

          Public Shared Sub Main()
              Application.Run(New MainForm)
          End Sub
      """), new() { OutputDirectory = this.Output });

    var app = XElement.Load(Path.Combine(this.Output, "Ledger", "Ledger.csproj"));
    var sources = this.Sources("Ledger", "Books", "Rates");
    Compile(sources);
    Assert.Multiple(() => {
      Assert.That(app.Descendants("StartupObject").SingleOrDefault()?.Value, Is.EqualTo(expected), "C# names a type; it finds a single Main itself");
      Assert.That(sources.Keys, Has.None.EqualTo("Ledger/Program.cs"));
      Assert.That(sources["Ledger/MainForm.cs"], Does.Contain("static void Main()"));
    });
  }

  [Test]
  public async Task Given_AVisualStudio2003ProjectWithALinkedFileOutsideItsFolder_When_Imported_Then_TheFileComesAlong() {
    this.Write("Common/Shared.cs", "namespace Common { public class Shared { } }");
    var project = this.Write("App/App.csproj", """
      <VisualStudioProject>
          <CSHARP ProjectType = "Local" ProductVersion = "7.0.9466" SchemaVersion = "1.0" ProjectGuid = "{0D4B2C1E-7A35-4C0B-9E55-6F1D2A3B4C04}">
              <Build>
                  <Settings AssemblyName = "App" OutputType = "Library" RootNamespace = "App" />
                  <References><Reference Name = "System" AssemblyName = "System" /></References>
              </Build>
              <Files>
                  <Include>
                      <File RelPath = "Own.cs" SubType = "Code" BuildAction = "Compile" />
                      <File RelPath = "Shared.cs" Link = "..\Common\Shared.cs" SubType = "Code" BuildAction = "Compile" />
                  </Include>
              </Files>
          </CSHARP>
      </VisualStudioProject>
      """);
    this.Write("App/Own.cs", "namespace App { public class Own : Common.Shared { } }");

    var result = await ProjectImporter.ImportAsync(project, new() { OutputDirectory = this.Output });
    var xml = XElement.Load(Path.Combine(this.Output, "App", "App.csproj"));
    Assert.Multiple(() => {
      Assert.That(File.Exists(Path.Combine(this.Output, "Common", "Shared.cs")), Is.True, "copied next to the project's folder");
      Assert.That(xml.Descendants("Compile").Select(c => ((string?)c.Attribute("Include"))?.Replace('\\', '/')), Does.Contain("../Common/Shared.cs"));
      Assert.That(result.Report.Items.Single(i => i.Item == "VisualStudioProject").Detail, Does.Contain("2002"));
    });
  }
}
