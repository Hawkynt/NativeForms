using System.Diagnostics;
using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Backends.Gtk;
using Hawkynt.NativeForms.Backends.MacOS;
using Hawkynt.NativeForms.Backends.Windows;
using Hawkynt.NativeForms.StartupProbe;

// Started first, so the report's main-to-paint figure covers backend registration, construction,
// realization and the first paint; the process-start figure adds the runtime's own start.
var startup = Stopwatch.StartNew();

var index = Array.IndexOf(args, "--scenario");
var scenario = index >= 0 && index + 1 < args.Length ? args[index + 1] : "fixture-100";
if (scenario == "reference") {
  StartupReport.Reference();
  return 0;
}

if (scenario == "held") {
  HeldObjects.Report();
  return 0;
}

BackendRegistry.Register(new Win32Backend());
BackendRegistry.Register(new GtkBackend());
BackendRegistry.Register(new CocoaBackend());

Form? form = scenario switch {
  "fixture-100" => new FixtureForm100(),
  "fixture-1000" => new FixtureForm1000(),
  "minimal" => new Form { Text = "NativeForms", ClientSize = new(320, 160), Controls = { new Label { Bounds = new(20, 20, 260, 24), Text = "Hello, NativeForms." } } },
  _ => null,
};

if (form is null) {
  Console.Error.WriteLine($"unknown scenario '{scenario}'; use fixture-100, fixture-1000, minimal, held or reference");
  return 2;
}

StartupReport.Attach(form, startup, scenario);
Application.Run(form);
return StartupReport.ExitCode;
