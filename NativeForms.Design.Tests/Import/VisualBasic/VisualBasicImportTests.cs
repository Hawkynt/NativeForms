using System.Reflection;
using Hawkynt.NativeForms.Backends;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using System.Xml.Linq;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>Importing <c>.vbproj</c> projects and solutions: the VB sources become C# before the WinForms import runs.</summary>
[TestFixture]
internal sealed class VisualBasicImportTests : ImportFixture {
  private const string FormDesigner = """
    <Global.Microsoft.VisualBasic.CompilerServices.DesignerGenerated()>
    Partial Class Form1
        Inherits System.Windows.Forms.Form

        Private components As System.ComponentModel.IContainer

        Private Sub InitializeComponent()
            btnAdd = New Button()
            txtName = New TextBox()
            SuspendLayout()
            btnAdd.Location = New Point(12, 41)
            btnAdd.Name = "btnAdd"
            btnAdd.Size = New Size(75, 23)
            btnAdd.Text = "Add"
            txtName.Location = New Point(12, 12)
            txtName.Name = "txtName"
            ClientSize = New Size(200, 80)
            Controls.Add(btnAdd)
            Controls.Add(txtName)
            Name = "Form1"
            Text = "Names"
            ResumeLayout(False)
            PerformLayout()
        End Sub

        Friend WithEvents btnAdd As Button
        Friend WithEvents txtName As TextBox
    End Class
    """;

  private const string FormCode = """
    Public Class Form1
        ' Adds the typed name.
        Private Sub btnAdd_Click(sender As Object, e As EventArgs) Handles btnAdd.Click
            If Not String.IsNullOrWhiteSpace(txtName.Text) Then
                Text = txtName.Text & " added"
            End If
        End Sub
    End Class
    """;

  private const string MyApp = """
    <?xml version="1.0" encoding="utf-8"?>
    <MyApplicationData xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" xmlns:xsd="http://www.w3.org/2001/XMLSchema">
      <MySubMain>true</MySubMain>
      <MainForm>Form1</MainForm>
      <SingleInstance>false</SingleInstance>
      <ShutdownMode>0</ShutdownMode>
      <EnableVisualStyles>true</EnableVisualStyles>
      <SaveMySettingsOnExit>true</SaveMySettingsOnExit>
    </MyApplicationData>
    """;

  // A legacy project whose root namespace holds a namespace of its own name, with a MainForm in both, as TesterVB has.
  [TestCase("App.MainForm", null, null, "App.App.MainForm", TestName = "The_start_form_of_Application_myapp_is_named_below_the_root_namespace")]
  [TestCase("MainForm", null, null, "App.MainForm", TestName = "The_start_form_without_a_namespace_is_the_one_of_the_root_namespace")]
  [TestCase("App.Other", null, null, "App.Other", TestName = "The_start_form_named_with_the_root_namespace_is_found_too")]
  [TestCase("MainForm", "Global.App.App.MainForm", null, "App.App.MainForm", TestName = "The_start_form_is_the_one_Application_Designer_vb_assigns")]
  [TestCase("MainForm", "Other", null, "App.Other", TestName = "The_start_form_of_the_designer_file_may_have_a_simple_name")]
  [TestCase("MainForm", "My.Forms.Other", null, "App.Other", TestName = "The_start_form_of_the_designer_file_may_be_a_default_instance")]
  [TestCase("MainForm", "New Other()", null, "App.Other", TestName = "The_start_form_of_the_designer_file_may_be_a_new_one")]
  [TestCase(null, null, "App.MainForm", "App.MainForm", TestName = "A_form_as_StartupObject_has_its_full_name")]
  [TestCase(null, null, "App.App.MainForm", "App.App.MainForm", TestName = "A_form_as_StartupObject_in_a_namespace_has_its_full_name")]
  public async Task The_program_starts_the_form_the_original_starts(string? setting, string? compiled, string? startupObject, string expected) {
    this.Write("App.vbproj", $"""
      <Project ToolsVersion="15.0" xmlns="http://schemas.microsoft.com/developer/msbuild/2003">
        <PropertyGroup>
          <OutputType>WinExe</OutputType>
          <RootNamespace>App</RootNamespace>
          <TargetFrameworkVersion>v4.8</TargetFrameworkVersion>
          <StartupObject>{startupObject ?? "App.My.MyApplication"}</StartupObject>
          <MyType>WindowsForms</MyType>
        </PropertyGroup>
        <ItemGroup>
          <Reference Include="System.Windows.Forms" />
          <Import Include="System.Windows.Forms" />
        </ItemGroup>
        <ItemGroup>
          <Compile Include="Forms.vb" />
          <Compile Include="My Project\Application.Designer.vb" />
        </ItemGroup>
      </Project>
      """);
    this.Write("Forms.vb", """
      Public Class MainForm
          Inherits Form
      End Class
      Public Class Other
          Inherits Form
      End Class
      Namespace App
          Public Class MainForm
              Inherits Form
          End Class
      End Namespace
      """);
    if (setting is not null)
      this.Write("My Project/Application.myapp", MyApp.Replace("Form1", setting, StringComparison.Ordinal));
    this.Write("My Project/Application.Designer.vb", $"""
      Namespace My
        Partial Friend Class MyApplication
          Protected Overrides Sub OnCreateMainForm()
            {(compiled is null ? "" : "Me.MainForm = " + compiled)}
          End Sub
        End Class
      End Namespace
      """);

    await this.Import("App.vbproj");

    Assert.That(this.Read("Program.cs"), Does.Contain($"Application.Run(new global::{expected}());"));
  }

  [Test]
  public async Task Sdk_project_with_the_application_framework_gets_a_program_and_imports_its_form() {
    this.Write("Names.vbproj", """
      <Project Sdk="Microsoft.NET.Sdk">
        <PropertyGroup>
          <OutputType>WinExe</OutputType>
          <TargetFramework>net8.0-windows</TargetFramework>
          <StartupObject>Sub Main</StartupObject>
          <UseWindowsForms>true</UseWindowsForms>
          <MyType>WindowsForms</MyType>
          <OptionStrict>Off</OptionStrict>
        </PropertyGroup>
        <ItemGroup>
          <Import Include="System.Drawing" />
          <Import Include="System.Windows.Forms" />
        </ItemGroup>
        <ItemGroup>
          <Compile Update="My Project\Application.Designer.vb">
            <AutoGen>True</AutoGen>
            <DependentUpon>Application.myapp</DependentUpon>
          </Compile>
        </ItemGroup>
        <ItemGroup>
          <None Update="My Project\Application.myapp">
            <Generator>MyApplicationCodeGenerator</Generator>
            <LastGenOutput>Application.Designer.vb</LastGenOutput>
          </None>
        </ItemGroup>
      </Project>
      """);
    this.Write("Form1.vb", FormCode);
    this.Write("Form1.Designer.vb", FormDesigner);
    this.Write("Form1.resx", "<root/>");
    this.Write("My Project/Application.myapp", MyApp);
    this.Write("My Project/Application.Designer.vb", "Namespace My\nPartial Friend Class MyApplication\nEnd Class\nEnd Namespace");

    var result = await this.Import("Names.vbproj");

    var project = XElement.Load(result.EntryPoint);
    var program = this.Read("Program.cs");
    var code = this.Read("Form1.cs");
    Assert.Multiple(() => {
      Assert.That(result.EntryPoint, Is.EqualTo(Path.Combine(this.Output, "Names.csproj")));
      Assert.That(File.Exists(Path.Combine(this.Input, "Names.vbproj")), Is.True, "the original stays untouched");
      Assert.That(Directory.GetFiles(this.Output, "*.vb*", SearchOption.AllDirectories), Is.Empty);
      Assert.That(File.Exists(Path.Combine(this.Output, "My Project", "Application.myapp")), Is.False);
      Assert.That(project.Descendants().Any(e => e.Name.LocalName is "MyType" or "OptionStrict" or "StartupObject" or "Import"), Is.False);
      Assert.That(project.ToString(), Does.Not.Contain("Application.Designer"));
      Assert.That(program, Does.Contain("static void Main()"));
      Assert.That(program, Does.Contain("Application.Run(new global::Names.Form1());"));
      Assert.That(code, Does.Contain("// Adds the typed name."));
      Assert.That(code, Does.Contain("Text = txtName.Text + \" added\";"));
      Assert.That(this.Read("Form1.Designer.cs"), Does.Contain("this.btnAdd.Click += this.btnAdd_Click;"));
      Assert.That(result.Forms.Select(Path.GetFileName), Is.EqualTo(new[] { "Form1.Designer.cs" }));
      Assert.That(result.Report.Items.Any(i => i.Item == "Application framework"), Is.True);
    });
  }

  [Test]
  public async Task Application_framework_events_are_raised_by_the_program_and_compile() {
    this.Write("Names.vbproj", """
      <Project Sdk="Microsoft.NET.Sdk">
        <PropertyGroup>
          <OutputType>WinExe</OutputType>
          <TargetFramework>net8.0-windows</TargetFramework>
          <StartupObject>Sub Main</StartupObject>
          <UseWindowsForms>true</UseWindowsForms>
          <MyType>WindowsForms</MyType>
        </PropertyGroup>
        <ItemGroup>
          <Import Include="System.Drawing" />
          <Import Include="System.Windows.Forms" />
        </ItemGroup>
      </Project>
      """);
    this.Write("Form1.vb", FormCode);
    this.Write("Form1.Designer.vb", FormDesigner);
    this.Write("Form1.resx", "<root/>");
    this.Write("My Project/Application.myapp", MyApp.Replace("<SingleInstance>false</SingleInstance>", "<SingleInstance>true</SingleInstance>"));
    this.Write("My Project/Application.Designer.vb", "Namespace My\nPartial Friend Class MyApplication\nEnd Class\nEnd Namespace");
    this.Write("ApplicationEvents.vb", """
      Imports Microsoft.VisualBasic.ApplicationServices

      Namespace My
          Partial Friend Class MyApplication
              Private Sub OnStart(sender As Object, e As StartupEventArgs) Handles Me.Startup
                  If e.CommandLine.Contains("/quit") Then e.Cancel = True
              End Sub

              Private Sub OnEnd(sender As Object, e As EventArgs) Handles Me.Shutdown
                  Console.WriteLine("ended")
              End Sub

              Private Sub OnFailure(sender As Object, e As Microsoft.VisualBasic.ApplicationServices.UnhandledExceptionEventArgs) Handles Me.UnhandledException
                  Console.WriteLine(e.Exception.Message)
                  e.ExitApplication = False
              End Sub

              Private Sub OnNext(sender As Object, e As ApplicationServices.StartupNextInstanceEventArgs) Handles Me.StartupNextInstance
                  e.BringToForeground = e.CommandLine.Count > 0
              End Sub

              Private Sub OnNetwork(sender As Object, e As Microsoft.VisualBasic.Devices.NetworkAvailableEventArgs) Handles Me.NetworkAvailabilityChanged
                  Console.WriteLine(e.IsNetworkAvailable)
              End Sub
          End Class
      End Namespace
      """);

    var result = await this.Import("Names.vbproj");

    var program = this.Read("Program.cs");
    var events = this.Read("ApplicationEvents.cs");
    Assert.Multiple(() => {
      Assert.That(program, Does.Contain("static void Main(string[] args)"));
      Assert.That(program, Does.Contain("if (!application.OnStartup(args))"));
      Assert.That(program, Does.Contain("Application.Run(main);"));
      Assert.That(program, Does.Contain("application.OnShutdown();"));
      Assert.That(program, Does.Contain("NamedPipeServerStream"), "a second start hands its command line to the first");
      Assert.That(events, Does.Contain("global::Names.My.StartupEventArgs e"));
      Assert.That(events, Does.Contain("global::Names.My.UnhandledExceptionEventArgs e"));
      Assert.That(events, Does.Contain("global::Names.My.StartupNextInstanceEventArgs e"));
      Assert.That(events, Does.Contain("global::Names.My.NetworkAvailableEventArgs e"));
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention).Select(i => i.File + ": " + i.Item + " " + i.Detail), Is.Empty);
      Assert.That(result.Report.Items.Single(i => i.Item == "Application framework events").Detail,
        Does.Contain("Startup").And.Contain("Shutdown").And.Contain("UnhandledException").And.Contain("StartupNextInstance").And.Contain("NetworkAvailabilityChanged"));
    });
  }

  [TestCase(false)]
  [TestCase(true)]
  public async Task Given_ShutdownMode_AfterAllFormsClose_Then_the_program_runs_a_context_that_ends_with_the_last_form(bool singleInstance) {
    this.WriteFrameworkProject(shutdownMode: 1, singleInstance: singleInstance);

    var result = await this.Import("Names.vbproj");

    var program = this.Read("Program.cs");
    Assert.Multiple(() => {
      Assert.That(program, Does.Contain("Application.Run(new AllFormsContext(" + (singleInstance ? "main" : "new global::Names.Form1()") + "));"), program);
      Assert.That(program, Does.Contain("class AllFormsContext : ApplicationContext").And.Contain("protected override void OnMainFormClosed(object sender, EventArgs e)"));
      Assert.That(result.Report.Items.Single(i => i.Item == "ShutdownMode").Outcome, Is.EqualTo(MigrationOutcome.Adjusted));
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention).Select(i => i.File + ": " + i.Item + " " + i.Detail), Is.Empty);
    });
    this.CompileProgram();
  }

  [TestCase(false)]
  [TestCase(true)]
  public async Task Given_ShutdownMode_AfterAllFormsClose_When_the_main_form_closes_Then_the_loop_ends_with_the_last_open_form(bool anotherOpen) {
    this.WriteFrameworkProject(shutdownMode: 1);
    await this.Import("Names.vbproj");
    var main = this.CompileProgram().GetType("Names.Program")!.GetMethod("Main", BindingFlags.Static | BindingFlags.NonPublic)!;

    var events = new List<string>();
    var backend = new LoopBackend();
    backend.RunAction = () => {
      var form = Application.OpenForms.Cast<Form>().Single(f => f.Name == "Form1");
      var other = new Form { Name = "Other" };
      if (anotherOpen)
        other.Show();
      form.Close();
      events.Add(backend.DidQuit ? "ended with the main form" : "running after the main form");
      if (!anotherOpen)
        return;
      other.Close();
      events.Add(backend.DidQuit ? "ended with the last form" : "running after the last form");
    };
    BackendRegistry.Clear();
    BackendRegistry.Register(backend);
    try {
      main.Invoke(null, main.GetParameters().Length == 0 ? null : [Array.Empty<string>()]);
    } finally {
      BackendRegistry.Clear();
    }

    Assert.That(events, Is.EqualTo(anotherOpen
      ? (string[])["running after the main form", "ended with the last form"]
      : (string[])["ended with the main form"]));
  }

  /// <summary>A WinForms Visual Basic project with the application framework, Form1 as its main form.</summary>
  private void WriteFrameworkProject(int shutdownMode = 0, bool singleInstance = false) {
    this.Write("Names.vbproj", """
      <Project Sdk="Microsoft.NET.Sdk">
        <PropertyGroup>
          <OutputType>WinExe</OutputType>
          <TargetFramework>net8.0-windows</TargetFramework>
          <StartupObject>Sub Main</StartupObject>
          <UseWindowsForms>true</UseWindowsForms>
          <MyType>WindowsForms</MyType>
        </PropertyGroup>
        <ItemGroup>
          <Import Include="System.Drawing" />
          <Import Include="System.Windows.Forms" />
        </ItemGroup>
      </Project>
      """);
    this.Write("Form1.vb", FormCode);
    this.Write("Form1.Designer.vb", FormDesigner);
    this.Write("Form1.resx", "<root/>");
    this.Write("My Project/Application.myapp", MyApp.Replace("<ShutdownMode>0</ShutdownMode>", $"<ShutdownMode>{shutdownMode}</ShutdownMode>")
      .Replace("<SingleInstance>false</SingleInstance>", $"<SingleInstance>{(singleInstance ? "true" : "false")}</SingleInstance>"));
    this.Write("My Project/Application.Designer.vb", "Namespace My\nPartial Friend Class MyApplication\nEnd Class\nEnd Namespace");
  }

  /// <summary>
  /// Compiles the converted C# against the toolkit and loads it. The program's registrations of the platform
  /// backends are left out: the test registers the backend the program runs on.
  /// </summary>
  private Assembly CompileProgram() {
    var sources = Directory.GetFiles(this.Output, "*.cs", SearchOption.AllDirectories)
      .Where(f => !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar))
      .Select(f => CSharpSyntaxTree.ParseText(string.Join("\n", File.ReadAllLines(f).Where(l => !l.Contains("BackendRegistry.Register("))), path: f));
    var compilation = WinFormsReference.Instance.Toolkit.AddSyntaxTrees(sources)
      .WithAssemblyName("Converted" + Guid.NewGuid().ToString("N"))
      .WithOptions(new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
    using var image = new MemoryStream();
    var emitted = compilation.Emit(image);
    Assert.That(emitted.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error), Is.Empty, () => this.Read("Program.cs"));
    return Assembly.Load(image.ToArray());
  }

  [Test]
  public async Task Report_entries_name_the_visual_basic_line_and_the_converted_csharp_line() {
    this.Write("Names.vbproj", """
      <Project Sdk="Microsoft.NET.Sdk">
        <PropertyGroup>
          <OutputType>WinExe</OutputType>
          <TargetFramework>net8.0-windows</TargetFramework>
          <StartupObject>Names.Form1</StartupObject>
          <UseWindowsForms>true</UseWindowsForms>
        </PropertyGroup>
        <ItemGroup>
          <Import Include="System.Drawing" />
          <Import Include="System.Windows.Forms" />
        </ItemGroup>
      </Project>
      """);
    this.Write("Form1.vb", """
      Public Class Form1
          ' Adds the typed name.
          Private Sub btnAdd_Click(sender As Object, e As EventArgs) Handles btnAdd.Click
              Dim target As Object = txtName
              target.Refocus()
              MsgBox("Added.", &H100)
          End Sub
      End Class
      """);
    this.Write("Form1.Designer.vb", FormDesigner);

    var result = await this.Import("Names.vbproj");

    static (string File, int Line) Place(string location) => (location[..location.LastIndexOf(':')], int.Parse(location[(location.LastIndexOf(':') + 1)..], System.Globalization.CultureInfo.InvariantCulture));
    var code = File.ReadAllLines(Path.Combine(this.Output, "Form1.cs"));
    var vb = File.ReadAllLines(Path.Combine(this.Input, "Form1.vb"));
    // An entry of the Visual Basic conversion names the .vb line, and the line of the converted .cs file.
    var msgBox = result.Report.Items.Single(i => i.Item == "MsgBox");
    // An entry the C# check reports in a converted file names the .vb line it came from.
    var lateBound = result.Report.Items.Single(i => i.Item.StartsWith("Late binding", StringComparison.Ordinal));
    Assert.Multiple(() => {
      Assert.That((msgBox.File, msgBox.Line), Is.EqualTo(("Form1.vb", 6)));
      Assert.That(msgBox.ConvertedTo, Is.Not.Null);
      var (file, line) = Place(msgBox.ConvertedTo!);
      Assert.That(file, Is.EqualTo("Form1.cs"));
      Assert.That(code[line - 1], Does.Contain("\"Added.\""));
      Assert.That(lateBound.File, Is.EqualTo("Form1.cs"));
      Assert.That(code[lateBound.Line - 1], Does.Contain("Refocus"));
      Assert.That(lateBound.ConvertedFrom, Is.EqualTo("Form1.vb:5"));
      Assert.That(vb[4], Does.Contain("target.Refocus()"));
    });
  }

  [Test]
  public async Task Declare_becomes_a_library_import_the_project_compiles_with_unsafe_blocks() {
    this.Write("Names.vbproj", """
      <Project Sdk="Microsoft.NET.Sdk">
        <PropertyGroup>
          <OutputType>WinExe</OutputType>
          <TargetFramework>net8.0-windows</TargetFramework>
          <StartupObject>Names.Form1</StartupObject>
          <UseWindowsForms>true</UseWindowsForms>
        </PropertyGroup>
        <ItemGroup>
          <Import Include="System.Drawing" />
          <Import Include="System.Windows.Forms" />
        </ItemGroup>
      </Project>
      """);
    this.Write("Form1.vb", FormCode);
    this.Write("Form1.Designer.vb", FormDesigner);
    this.Write("Native.vb", """
      Module Native
          Declare Auto Function MessageBeep Lib "user32" (ByVal type As UInteger) As Boolean
      End Module
      """);

    var result = await this.Import("Names.vbproj");

    var project = XElement.Load(result.EntryPoint);
    var native = this.Read("Native.cs");
    Assert.Multiple(() => {
      Assert.That(native, Does.Contain("[LibraryImport(\"user32\", SetLastError = true)]"));
      Assert.That(native, Does.Contain("public static partial bool MessageBeep(uint type);"));
      Assert.That(native, Does.Not.Contain("#if"));
      // The generated marshalling code is unsafe code.
      Assert.That(project.Descendants().Where(e => e.Name.LocalName == "AllowUnsafeBlocks").Select(e => e.Value), Is.EqualTo(new[] { "true" }));
      // The generator implements the partial method in the real build; the preview check must not count it missing.
      Assert.That(result.Report.Items.Where(i => i.File.EndsWith("Native.cs", StringComparison.Ordinal) && i.Outcome == MigrationOutcome.NeedsAttention).Select(i => i.Detail), Is.Empty);
    });
  }

  // Visual Basic checks integer arithmetic unless told not to, C# only when told to; each build keeps what it had.
  [TestCase("", "", true, true, TestName = "Integer_checks_are_on_without_a_setting")]
  [TestCase("<RemoveIntegerChecks>false</RemoveIntegerChecks>", "", true, true, TestName = "Integer_checks_are_on_when_they_are_not_removed")]
  [TestCase("<RemoveIntegerChecks>True</RemoveIntegerChecks>", "", false, false, TestName = "Integer_checks_stay_off_where_they_are_removed")]
  [TestCase("", "<RemoveIntegerChecks>true</RemoveIntegerChecks>", true, false, TestName = "Integer_checks_removed_for_Release_stay_on_for_Debug")]
  [TestCase("<RemoveIntegerChecks>true</RemoveIntegerChecks>", "<RemoveIntegerChecks>false</RemoveIntegerChecks>", false, true, TestName = "Integer_checks_a_configuration_turns_on_again_are_on_there")]
  [TestCase("<Fast>true</Fast><RemoveIntegerChecks>$(Fast)</RemoveIntegerChecks>", "", false, false, TestName = "Integer_checks_set_from_another_property_follow_it")]
  public async Task Integer_checks_carry_over_per_configuration(string common, string release, bool debugChecks, bool releaseChecks) {
    this.Write("Names.vbproj", $$"""
      <Project Sdk="Microsoft.NET.Sdk">
        <PropertyGroup Condition="'$(Configuration)' == 'Debug'">
          <Optimize>false</Optimize>
        </PropertyGroup>
        <PropertyGroup>
          <OutputType>WinExe</OutputType>
          <TargetFramework>net8.0-windows</TargetFramework>
          <StartupObject>Names.Form1</StartupObject>
          <UseWindowsForms>true</UseWindowsForms>
          {{common}}
        </PropertyGroup>
        <PropertyGroup Condition="'$(Configuration)' == 'Release'">
          <Optimize>true</Optimize>
          {{release}}
        </PropertyGroup>
        <ItemGroup>
          <Import Include="System.Drawing" />
          <Import Include="System.Windows.Forms" />
        </ItemGroup>
      </Project>
      """);
    this.Write("Form1.vb", FormCode);
    this.Write("Form1.Designer.vb", FormDesigner);

    var result = await this.Import("Names.vbproj");

    var project = XElement.Load(result.EntryPoint);
    Assert.Multiple(() => {
      Assert.That(project.Descendants().Where(e => e.Name.LocalName == "RemoveIntegerChecks"), Is.Empty);
      Assert.That(Checks(project, "Debug"), Is.EqualTo(debugChecks), project.ToString());
      Assert.That(Checks(project, "Release"), Is.EqualTo(releaseChecks), project.ToString());
      Assert.That(result.Report.Items.Any(i => i.Item == "CheckForOverflowUnderflow" && i.Outcome == MigrationOutcome.Adjusted), Is.EqualTo(debugChecks || releaseChecks || common.Contains("Fast", StringComparison.Ordinal)));
    });
  }

  [Test]
  public async Task Integer_checks_removed_in_Directory_Build_props_stay_off() {
    this.Write("Directory.Build.props", "<Project><PropertyGroup><RemoveIntegerChecks>true</RemoveIntegerChecks></PropertyGroup></Project>");
    this.Write("Names.vbproj", """
      <Project Sdk="Microsoft.NET.Sdk">
        <PropertyGroup>
          <TargetFramework>net8.0</TargetFramework>
        </PropertyGroup>
      </Project>
      """);
    this.Write("Code.vb", "Module Code\n    Function Add(a As Integer) As Integer\n        Return a + 1\n    End Function\nEnd Module\n");

    var result = await this.Import("Names.vbproj");

    var setting = XElement.Load(result.EntryPoint).Descendants("CheckForOverflowUnderflow").Single();
    Assert.That((setting.Value, (string?)setting.Attribute("Condition")), Is.EqualTo(("true", "'$(RemoveIntegerChecks)' != 'true'")));
  }

  /// <summary>What <c>CheckForOverflowUnderflow</c> is in a configuration, read in the order MSBuild does; off without a setting.</summary>
  private static bool Checks(XElement project, string configuration) {
    var properties = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["Configuration"] = configuration };
    foreach (var setting in project.Elements("PropertyGroup").Where(Holds).Elements().Where(Holds))
      properties[setting.Name.LocalName] = Expand(setting.Value);
    return properties.GetValueOrDefault("CheckForOverflowUnderflow") == "true";

    string Expand(string text) => System.Text.RegularExpressions.Regex.Replace(text, @"\$\((\w+)\)", m => properties.GetValueOrDefault(m.Groups[1].Value, ""));
    bool Holds(XElement element) => (string?)element.Attribute("Condition") is not { } condition || Expand(condition).Split("==") is [var left, var right] && left.Trim() == right.Trim();
  }

  [Test]
  public async Task Comparisons_of_an_object_use_the_compatibility_package() {
    this.Write("Names.vbproj", """
      <Project Sdk="Microsoft.NET.Sdk">
        <PropertyGroup>
          <OutputType>WinExe</OutputType>
          <TargetFramework>net8.0-windows</TargetFramework>
          <StartupObject>Names.Form1</StartupObject>
          <UseWindowsForms>true</UseWindowsForms>
        </PropertyGroup>
        <ItemGroup>
          <Import Include="System.Drawing" />
          <Import Include="System.Windows.Forms" />
        </ItemGroup>
      </Project>
      """);
    this.Write("Form1.vb", """
      Public Class Form1
          Private Sub btnAdd_Click(sender As Object, e As EventArgs) Handles btnAdd.Click
              If btnAdd.Tag = 1 AndAlso sender Is btnAdd Then txtName.Text = "one"
          End Sub
      End Class
      """);
    this.Write("Form1.Designer.vb", FormDesigner);

    var result = await this.Import("Names.vbproj");

    var code = this.Read("Form1.cs");
    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("LateBound.Equal(btnAdd.Tag, 1) && ReferenceEquals(sender, btnAdd)"));
      Assert.That(Packages(result.EntryPoint), Does.Contain("Hawkynt.NativeForms.WinForms"));
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention).Select(i => i.Detail), Is.Empty);
    });
  }

  [Test]
  public async Task A_class_library_that_compares_an_object_gets_only_the_compatibility_package() {
    this.Write("Rules.vbproj", """
      <Project Sdk="Microsoft.NET.Sdk">
        <PropertyGroup>
          <TargetFramework>net8.0</TargetFramework>
        </PropertyGroup>
      </Project>
      """);
    this.Write("Rules.vb", """
      Public Module Rules
          Public Function IsOne(value As Object) As Boolean
              Return value = 1
          End Function
      End Module
      """);

    var result = await this.Import("Rules.vbproj");

    Assert.Multiple(() => {
      Assert.That(this.Read("Rules.cs"), Does.Contain("return LateBound.Equal(value, 1);"));
      Assert.That(Packages(result.EntryPoint), Is.EqualTo(new[] { "Hawkynt.NativeForms.WinForms" }));
    });
  }

  private static string[] Packages(string project)
    => [.. XElement.Load(project).Descendants().Where(e => e.Name.LocalName == "PackageReference").Select(e => (string)e.Attribute("Include")!)];

  [Test]
  public async Task Legacy_projects_in_a_solution_are_renamed_with_their_references() {
    this.Write("Games.sln", """

      Microsoft Visual Studio Solution File, Format Version 12.00
      Project("{F184B08F-C81C-45F6-A57F-5ABD9991F28F}") = "Board", "Board\Board.vbproj", "{11111111-1111-1111-1111-111111111111}"
      EndProject
      Project("{F184B08F-C81C-45F6-A57F-5ABD9991F28F}") = "Rules", "Rules\Rules.vbproj", "{22222222-2222-2222-2222-222222222222}"
      EndProject
      Global
      EndGlobal
      """);
    this.Write("Board/Board.vbproj", """
      <Project ToolsVersion="15.0" xmlns="http://schemas.microsoft.com/developer/msbuild/2003">
        <PropertyGroup>
          <OutputType>WinExe</OutputType>
          <StartupObject>Board.Form1</StartupObject>
          <RootNamespace>Board</RootNamespace>
          <AssemblyName>Board</AssemblyName>
          <MyType>WindowsForms</MyType>
          <TargetFrameworkVersion>v4.8</TargetFrameworkVersion>
          <ApplicationIcon>Board.ICO</ApplicationIcon>
          <OptionStrict>On</OptionStrict>
        </PropertyGroup>
        <ItemGroup>
          <Reference Include="System" />
          <Reference Include="System.Drawing" />
          <Reference Include="System.Windows.Forms" />
        </ItemGroup>
        <ItemGroup>
          <Import Include="Microsoft.VisualBasic" />
          <Import Include="System" />
          <Import Include="System.Drawing" />
          <Import Include="System.Windows.Forms" />
        </ItemGroup>
        <ItemGroup>
          <Compile Include="Form1.vb"><SubType>Form</SubType></Compile>
          <Compile Include="Form1.Designer.vb"><DependentUpon>Form1.vb</DependentUpon></Compile>
          <Compile Include="My Project\AssemblyInfo.vb" />
        </ItemGroup>
        <ItemGroup>
          <ProjectReference Include="..\Rules\Rules.vbproj">
            <Project>{22222222-2222-2222-2222-222222222222}</Project>
            <Name>Rules</Name>
          </ProjectReference>
        </ItemGroup>
        <Import Project="$(MSBuildToolsPath)\Microsoft.VisualBasic.targets" />
      </Project>
      """);
    this.Write("Board/Form1.vb", """
      Public Class Form1
          Private Sub btnAdd_Click(sender As Object, e As EventArgs) Handles btnAdd.Click
              Text = Rules.Score.Twice(CInt(txtName.Text.Length)).ToString()
          End Sub
      End Class
      """);
    this.Write("Board/Form1.Designer.vb", FormDesigner);
    this.Write("Board/board.ico", "");
    this.Write("Board/My Project/AssemblyInfo.vb", "Imports System.Reflection\n<Assembly: AssemblyTitle(\"Board\")>");
    this.Write("Rules/Rules.vbproj", """
      <Project ToolsVersion="15.0" xmlns="http://schemas.microsoft.com/developer/msbuild/2003">
        <PropertyGroup>
          <OutputType>Library</OutputType>
          <RootNamespace>Rules</RootNamespace>
          <TargetFrameworkVersion>v4.8</TargetFrameworkVersion>
        </PropertyGroup>
        <ItemGroup>
          <Import Include="System" />
        </ItemGroup>
        <ItemGroup>
          <Compile Include="Score.vb" />
        </ItemGroup>
        <Import Project="$(MSBuildToolsPath)\Microsoft.VisualBasic.targets" />
      </Project>
      """);
    this.Write("Rules/Score.vb", """
      Public Module Score
          Public Function Twice(value As Integer) As Integer
              Return value * 2
          End Function
      End Module
      """);

    var result = await this.Import("Games.sln");

    var solution = this.Read("Games.sln");
    var board = this.Read(Path.Combine("Board", "Board.csproj"));
    Assert.Multiple(() => {
      Assert.That(solution, Does.Contain(@"Board\Board.csproj").And.Contain(@"Rules\Rules.csproj"));
      Assert.That(solution, Does.Not.Contain(".vbproj").And.Not.Contain("F184B08F"));
      Assert.That(board, Does.Contain(@"..\Rules\Rules.csproj"));
      Assert.That(board, Does.Not.Contain("VisualBasic.targets"));
      Assert.That(board, Does.Contain("board.ico"), "the icon is named as it is on disk");
      Assert.That(board, Does.Contain("Program.cs"));
      Assert.That(this.Read(Path.Combine("Board", "Program.cs")), Does.Contain("Application.Run(new global::Board.Form1());"));
      Assert.That(this.Read(Path.Combine("Board", "Form1.cs")), Does.Contain("Text = Rules.Score.Twice(txtName.Text.Length).ToString();"));
      Assert.That(this.Read(Path.Combine("Rules", "Score.cs")), Does.Contain("public static class Score"));
      Assert.That(this.Read(Path.Combine("Board", "My Project", "AssemblyInfo.cs")), Does.Contain("[assembly: AssemblyTitle(\"Board\")]"));
      Assert.That(result.Projects.Select(Path.GetFileName), Is.EquivalentTo(new[] { "Board.csproj", "Rules.csproj" }));
    });
  }

  [Test]
  public async Task Given_AMemberNamedLikeItsType_When_AnotherProjectCallsIt_Then_ItCallsTheNewName() {
    static string Project(string name, string file, string references) => $"""
      <Project ToolsVersion="15.0" xmlns="http://schemas.microsoft.com/developer/msbuild/2003">
        <PropertyGroup>
          <OutputType>Library</OutputType>
          <RootNamespace>{name}</RootNamespace>
          <TargetFrameworkVersion>v4.8</TargetFrameworkVersion>
        </PropertyGroup>
        <ItemGroup><Compile Include="{file}" />{references}</ItemGroup>
        <Import Project="$(MSBuildToolsPath)\Microsoft.VisualBasic.targets" />
      </Project>
      """;
    this.Write("App/App.vbproj", Project("App", "Caller.vb", """<ProjectReference Include="..\Packer\Packer.vbproj"><Name>Packer</Name></ProjectReference>"""));
    this.Write("App/Caller.vb", """
      Public Class Caller
          Private Class BigPack
              Inherits Packer.Pack
          End Class
          Public Function Total() As Integer
              Dim p As New Packer.Pack, big As New BigPack
              Return p.Pack(1) + big.pack(2)
          End Function
      End Class
      """);
    this.Write("Packer/Packer.vbproj", Project("Packer", "Pack.vb", ""));
    this.Write("Packer/Pack.vb", """
      Public Class Pack
          Public Function Pack(n As Integer) As Integer
              Return n
          End Function
      End Class
      """);

    await this.Import(Path.Combine("App", "App.vbproj"));

    Assert.That(this.Read(Path.Combine("Packer", "Pack.cs")), Does.Contain("int PackMember(int n)"));
    Assert.That(this.Read(Path.Combine("App", "Caller.cs")), Does.Contain("return p.PackMember(1) + big.PackMember(2);"));
  }

  [Test]
  public async Task Given_ProjectsThatReferenceEachOther_When_MembersAreCalledOnAnObject_Then_TheTypesOfTheReferencedProjectAreToldApart() {
    static string Project(string name, string files, string references) => $"""
      <Project ToolsVersion="15.0" xmlns="http://schemas.microsoft.com/developer/msbuild/2003">
        <PropertyGroup>
          <OutputType>Library</OutputType>
          <RootNamespace>{name}</RootNamespace>
          <TargetFrameworkVersion>v4.8</TargetFrameworkVersion>
        </PropertyGroup>
        <ItemGroup><Compile Include="{files}" />{references}</ItemGroup>
        <Import Project="$(MSBuildToolsPath)\Microsoft.VisualBasic.targets" />
      </Project>
      """;
    this.Write("App/App.vbproj", Project("App", "Report.vb", """<ProjectReference Include="..\Shapes\Shapes.vbproj"><Name>Shapes</Name></ProjectReference>"""));
    this.Write("App/Report.vb", """
      Public Class Report
          Private ReadOnly _first As Object = New Shapes.Circle(1)
          Public Function Total() As String
              Dim second = Shapes.Factory.Make(2)
              Dim sum As String = _first.Size & "/" & second.Size & "/"
              For Each shape In Shapes.Factory.All
                  shape.Grow(1)
                  sum &= shape.Size
              Next
              Return sum
          End Function
          Public Function Hidden() As Object
              Return Shapes.Factory.Secret().Code
          End Function
      End Class
      """);
    this.Write("Shapes/Shapes.vbproj", Project("Shapes", "Shapes.vb", ""));
    this.Write("Shapes/Shapes.vb", """
      Public Class Circle
          Public Size As Integer
          Public Sub New(size As Integer)
              Me.Size = size
          End Sub
          Public Sub Grow(by As Integer)
              Size += by
          End Sub
      End Class
      Public Class Square
          Public Property Size As Integer = 10
          Public Sub Grow(by As Integer)
              Size += by * 2
          End Sub
      End Class
      Friend Class Inner
          Public Code As Integer = 3
      End Class
      Public Module Factory
          Public ReadOnly All As New System.Collections.ArrayList
          Public Function Make(kind As Integer) As Object
              If kind = 1 Then Return New Circle(kind)
              Return New Square
          End Function
          Public Function Secret() As Object
              Return New Inner
          End Function
      End Module
      """);

    var result = await this.Import(Path.Combine("App", "App.vbproj"));

    var shapes = this.Read(Path.Combine("Shapes", "Shapes.cs"));
    var report = this.Read(Path.Combine("App", "Report.cs"));
    var tests = report.Split("static class LateMembers", 2);
    Assert.Multiple(() => {
      Assert.That(tests[0], Does.Contain("Shapes.Circle _first"));
      Assert.That(tests[0], Does.Contain("LateMembers.Size(second)").And.Contain("LateMembers.Grow(shape, 1)"));
      Assert.That(tests[^1], Does.Contain("Circle").And.Contain("Square").And.Not.Contain("Inner"));
      Assert.That(result.Report.Items.Where(i => i.Item.StartsWith("Late binding", StringComparison.Ordinal) && i.Outcome == MigrationOutcome.NeedsAttention).Select(i => i.Item),
        Is.EqualTo(new[] { "Late binding: Shapes.Factory.Secret().Code" }), "the application cannot name the library's internal class");
    });

    // Each project is an assembly of its own, as when the solution is built.
    var options = new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary);
    var references = WinFormsConverter.DesktopReferences().Append(ImportDiagnostics.Compat).ToList();
    var library = CSharpCompilation.Create("Shapes", [CSharpSyntaxTree.ParseText(shapes)], references, options);
    var application = CSharpCompilation.Create("App", [CSharpSyntaxTree.ParseText(report.Replace("Shapes.Factory.Secret().Code", "null", StringComparison.Ordinal))], references.Append(library.ToMetadataReference()), options);
    Assert.That(library.GetDiagnostics().Concat(application.GetDiagnostics()).Where(d => d.Severity == DiagnosticSeverity.Error).Select(d => d.ToString()), Is.Empty, report);
  }

  [Test]
  public async Task A_late_call_of_a_library_is_reported_for_the_types_of_a_project_that_references_it() {
    static string Project(string references) => $"""
      <Project Sdk="Microsoft.NET.Sdk">
        <PropertyGroup>
          <TargetFramework>net8.0-windows</TargetFramework>
          <UseWindowsForms>true</UseWindowsForms>
        </PropertyGroup>
        <ItemGroup>{references}</ItemGroup>
      </Project>
      """;
    this.Write("App/App.vbproj", Project("""<ProjectReference Include="..\Shelf\Shelf.vbproj" />"""));
    this.Write("App/Code.vb", """
      Public Class Customer
          Public Property Title As String = "c"
      End Class
      Public Class Special
          Inherits Shelf.Book
      End Class
      Public Class Unused
          Public Property Title As String
      End Class
      Public Module Code
          Public Function Run() As String
              Return Shelf.Printer.Print(New Customer) & Shelf.Printer.Print(New Special) & Shelf.Printer.Print(New Shelf.Book)
          End Function
      End Module
      """);
    this.Write("Shelf/Shelf.vbproj", Project(""));
    this.Write("Shelf/Printer.vb", """
      Public Class Book
          Public Property Title As String = "b"
      End Class
      Public Module Printer
          Public Function Print(item As Object) As String
              Return item.Title
          End Function
      End Module
      """);

    var result = await this.Import(Path.Combine("App", "App.vbproj"));

    var entry = result.Report.Items.Single(i => i.Item == "Late binding: item.Title" && i.Outcome == MigrationOutcome.NeedsAttention);
    Assert.Multiple(() => {
      Assert.That(entry.File, Does.EndWith("Printer.cs").Or.EndsWith("Printer.vb"));
      Assert.That(entry.Line, Is.GreaterThan(0));
      Assert.That(entry.Detail, Does.Contain("Customer in App").And.Not.Contain("Special").And.Not.Contain("Unused"));
    });
  }

  [Test]
  public async Task My_settings_become_the_imported_settings_class() {
    this.Write("Notes.vbproj", """
      <Project Sdk="Microsoft.NET.Sdk">
        <PropertyGroup>
          <OutputType>Library</OutputType>
          <TargetFramework>net8.0-windows</TargetFramework>
          <UseWindowsForms>true</UseWindowsForms>
          <RootNamespace>Notes</RootNamespace>
        </PropertyGroup>
      </Project>
      """);
    this.Write("Store.vb", """
      Public Module Store
          Public Function Last() As String
              Return My.Settings.LastPath
          End Function
      End Module
      """);
    this.Write("My Project/Settings.settings", """
      <SettingsFile xmlns="http://schemas.microsoft.com/VisualStudio/2004/01/settings" CurrentProfile="(Default)">
        <Settings>
          <Setting Name="LastPath" Type="System.String" Scope="User"><Value Profile="(Default)">First</Value></Setting>
        </Settings>
      </SettingsFile>
      """);
    this.Write("My Project/Settings.Designer.vb", "Namespace My\nPartial Friend NotInheritable Class MySettings\nEnd Class\nEnd Namespace");

    var result = await this.Import("Notes.vbproj");

    Assert.Multiple(() => {
      Assert.That(this.Read("Store.cs"), Does.Contain("return global::Notes.My.MySettings.Default.LastPath;"));
      Assert.That(this.Read(Path.Combine("My Project", "Settings.NativeForms.cs")), Does.Contain("LastPath"));
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention && i.File.EndsWith(".cs", StringComparison.Ordinal)).Select(i => i.Detail), Is.Empty);
    });
  }

  [Test]
  public async Task Only_csharp_and_visual_basic_projects_are_converted() {
    // Another project language is reported and left unchanged rather than refused (#585).
    this.Write("Tool.fsproj", WinFormsProject);
    var result = await this.Import("Tool.fsproj");
    Assert.Multiple(() => {
      Assert.That(result.Projects, Is.Empty);
      Assert.That(result.Report.Items.Single().Detail, Does.Contain("C# and Visual Basic"));
    });
  }
}
