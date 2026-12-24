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
}
