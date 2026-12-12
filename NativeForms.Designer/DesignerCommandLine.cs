namespace Hawkynt.NativeForms.Designer;

/// <summary>
/// The designer's command line: <c>nativeforms-designer [&lt;MyForm.cs|MyForm.Designer.cs&gt;] [--project &lt;path.csproj&gt;]</c>,
/// <c>nativeforms-designer resx &lt;Strings.resx&gt;</c> for the resource editor, or
/// <c>nativeforms-designer report &lt;migration.json&gt;</c> for a WinForms migration report.
/// </summary>
/// <param name="File">The form to open, or <see langword="null"/> for an empty window.</param>
/// <param name="Project">The project given with <c>--project</c>, or <see langword="null"/> to look for one.</param>
/// <param name="ShowHelp">Whether <c>--help</c> was asked for.</param>
/// <param name="Error">Why the arguments were refused, or <see langword="null"/>.</param>
/// <param name="Smoke">Whether <c>--smoke</c> asked for an unattended check of the app (<see cref="DesignerSmoke"/>).</param>
/// <param name="Resources">Whether <see cref="File"/> opens in the resource editor (<c>resx &lt;file&gt;</c>, or any <c>.resx</c> file).</param>
/// <param name="Report">Whether <see cref="File"/> is a migration report to show (<c>report &lt;file&gt;</c>).</param>
/// <example>
/// <code>
/// var line = DesignerCommandLine.Parse(["MainForm.cs", "--project", "App.csproj"]);
/// // line.File == "MainForm.cs", line.Project == "App.csproj", line.Error == null
/// </code>
/// </example>
public sealed record DesignerCommandLine(string? File, string? Project, bool ShowHelp, string? Error, bool Smoke = false, bool Resources = false, bool Report = false) {
  /// <summary>The usage text.</summary>
  public const string Usage = """
    Usage: nativeforms-designer [<MyForm.cs|MyForm.Designer.cs>] [--project <path.csproj>] [--smoke]
           nativeforms-designer resx <Strings.resx>
           nativeforms-designer report <migration.json>

    Opens a NativeForms form or user control in the designer. Either half of the
    partial type can be given; the designer finds the other one next to it.
    A .resx file (or "resx <file>") opens the resource editor: every language of
    the file side by side. "report <file>" shows a WinForms migration report as a
    grid; double-click an entry to open its file.

    Options:
      --project <path>  The project the form belongs to (default: the nearest .csproj).
      --smoke           Opens a copy of the form (or a new one) in a temporary folder,
                        renders it, adds a button, saves and exits: 0 when all of it
                        worked. The given files are not changed.
      -h, --help        Shows this text.
    """;

  /// <summary>Reads the arguments. Never throws: a refusal is reported in <see cref="Error"/>.</summary>
  public static DesignerCommandLine Parse(IReadOnlyList<string> args) {
    ArgumentNullException.ThrowIfNull(args);
    string? file = null, project = null;
    var help = false;
    var smoke = false;
    var resources = false;
    var report = false;
    for (var i = 0; i < args.Count; ++i) {
      var arg = args[i];
      if (arg == "resx" && i == 0) {
        resources = true;
        continue;
      }

      if (arg == "report" && i == 0) {
        report = true;
        continue;
      }

      switch (arg) {
        case "-h" or "-?" or "--help" or "/?":
          help = true;
          break;
        case "--smoke":
          smoke = true;
          break;
        case "--project" or "-p":
          if (i + 1 >= args.Count || args[i + 1].Length == 0)
            return Refuse($"{arg} needs a path to a .csproj.");
          if (project is not null)
            return Refuse("--project is given twice.");

          project = args[++i];
          break;
        default:
          if (arg.StartsWith("--project=", StringComparison.Ordinal)) {
            if (project is not null)
              return Refuse("--project is given twice.");

            project = arg["--project=".Length..];
            if (project.Length == 0)
              return Refuse("--project needs a path to a .csproj.");

            break;
          }

          if (arg.Length == 0)
            break;

          if (arg[0] == '-')
            return Refuse($"Unknown option '{arg}'.");
          if (file is not null)
            return Refuse($"Only one file can be opened; '{file}' and '{arg}' were given.");

          file = arg;
          break;
      }
    }

    if (resources && file is null && !help)
      return Refuse("resx needs a .resx file.");

    if (report && file is null && !help)
      return Refuse("report needs a migration report (.json).");

    resources |= !report && file is not null && file.EndsWith(".resx", StringComparison.OrdinalIgnoreCase);
    return new(file, project, help, null, smoke, resources, report);
  }

  private static DesignerCommandLine Refuse(string error) => new(null, null, false, error);
}
