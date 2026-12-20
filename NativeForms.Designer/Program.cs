using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Backends.Gtk;
using Hawkynt.NativeForms.Backends.MacOS;
using Hawkynt.NativeForms.Backends.Windows;
using Hawkynt.NativeForms.Design;
using Hawkynt.NativeForms.Designer;

// The documentation's pictures (DesignerShoot): one scene per process, photographed and closed.
if (args is ["--shoot", var scene, var picture]) {
  BackendRegistry.Register(new GtkBackend());
  return DesignerShoot.Run(scene, picture, Console.Out);
}

var commandLine = DesignerCommandLine.Parse(args);
// The HTTP MCP server prints its endpoint and token, so it needs the console before the writers are wrapped.
if (commandLine.ShowHelp || commandLine.Error is not null || commandLine.Import is not null || commandLine.Smoke || commandLine.Mcp == DesignerMcpMode.Http)
  ConsoleOutput.AttachToParent();

// Everything the designer prints passes the secret redactor, so an API key never reaches a console or a log.
Console.SetOut(new RedactingTextWriter(Console.Out, SecretRedactor.Shared));
Console.SetError(new RedactingTextWriter(Console.Error, SecretRedactor.Shared));
AppDomain.CurrentDomain.ProcessExit += (_, _) => {
  Console.Out.Flush();
  Console.Error.Flush();
};

if (commandLine.ShowHelp) {
  Console.WriteLine(DesignerCommandLine.Usage);
  return 0;
}

if (args is ["import", ..] && commandLine.Error is { } problem) {
  Console.Error.WriteLine(problem);
  Console.Error.WriteLine(DesignerCommandLine.Usage);
  return 2;
}

// Neither the importer nor the MCP server needs a display.
if (commandLine.Import is not null || commandLine.Mcp != DesignerMcpMode.None && commandLine.Error is null) {
  using var stop = new CancellationTokenSource();
  Console.CancelKeyPress += (_, e) => {
    e.Cancel = true;
    stop.Cancel();
  };
  if (commandLine.Import is { } import)
    return ImportCommand.RunAsync(import, Console.Out, Console.Error, stop.Token).GetAwaiter().GetResult();
  return DesignerMcpHost.RunAsync(commandLine, Console.OpenStandardInput(), Console.OpenStandardOutput(), Console.Error, stop.Token).GetAwaiter().GetResult();
}

BackendRegistry.Register(new Win32Backend());
BackendRegistry.Register(new GtkBackend());
BackendRegistry.Register(new CocoaBackend());

if (commandLine.Smoke && commandLine.Error is null) {
  var smokePrompts = new SmokePrompts();
  var smokeWindow = new DesignerWindow(smokePrompts, ToolkitCatalog.Catalog);
  var smoke = DesignerSmoke.Attach(smokeWindow, smokePrompts, commandLine.File, commandLine.Project, Console.Out);
  Application.Run(smokeWindow);
  return smoke.ExitCode;
}

if (commandLine.Resources && commandLine.Error is null && !commandLine.Smoke) {
  ResourceEditorWindow editor;
  try {
    editor = ResourceEditorWindow.Open(new ResourceEditorDialogs(), commandLine.File!, ResourceEditorWindow.Providers.Create(DesignerSettings.Load(DesignerSettings.DefaultPath).TranslationProvider), WorkspaceCodeScope.For(commandLine.File!));
  } catch (Exception e) when (e is IOException or UnauthorizedAccessException or FormatException) {
    ConsoleOutput.AttachToParent();
    Console.Error.WriteLine(e.Message);
    return 1;
  }

  Application.Run(editor);
  return 0;
}

if (commandLine.Report && commandLine.Error is null && !commandLine.Smoke) {
  MigrationReportWindow report;
  try {
    report = MigrationReportWindow.Open(new MigrationReportDialogs(), commandLine.File!);
  } catch (Exception e) when (e is IOException or UnauthorizedAccessException or FormatException) {
    ConsoleOutput.AttachToParent();
    Console.Error.WriteLine(e.Message);
    return 1;
  }

  Application.Run(report);
  return 0;
}

var prompts = new DialogPrompts();
var settingsPath = DesignerSettings.DefaultPath;
var window = new DesignerWindow(prompts, ToolkitCatalog.Catalog, settings: DesignerSettings.Load(settingsPath), settingsPath: settingsPath);

// Message boxes need the running loop, so a bad command line and the first file wait for the window.
window.Load += (_, _) => {
  if (commandLine.Error is { } error) {
    Console.Error.WriteLine(error);
    prompts.ShowError(error + Environment.NewLine + Environment.NewLine + DesignerCommandLine.Usage);
  } else if (commandLine.File is { } file)
    window.Open(file, commandLine.Project);
};

Application.Run(window);
return commandLine.Error is null ? 0 : 1;
