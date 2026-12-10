namespace Hawkynt.NativeForms.Designer;

/// <summary>
/// The designer's command line: <c>nativeforms-designer [&lt;MyForm.cs|MyForm.Designer.cs&gt;] [--project &lt;path.csproj&gt;]</c>.
/// </summary>
/// <param name="File">The form to open, or <see langword="null"/> for an empty window.</param>
/// <param name="Project">The project given with <c>--project</c>, or <see langword="null"/> to look for one.</param>
/// <param name="ShowHelp">Whether <c>--help</c> was asked for.</param>
/// <param name="Error">Why the arguments were refused, or <see langword="null"/>.</param>
/// <param name="Smoke">Whether <c>--smoke</c> asked for an unattended check of the app (<see cref="DesignerSmoke"/>).</param>
/// <example>
/// <code>
/// var line = DesignerCommandLine.Parse(["MainForm.cs", "--project", "App.csproj"]);
/// // line.File == "MainForm.cs", line.Project == "App.csproj", line.Error == null
/// </code>
/// </example>
public sealed record DesignerCommandLine(string? File, string? Project, bool ShowHelp, string? Error, bool Smoke = false) {
  /// <summary>The usage text.</summary>
  public const string Usage = """
    Usage: nativeforms-designer [<MyForm.cs|MyForm.Designer.cs>] [--project <path.csproj>] [--smoke]

    Opens a NativeForms form or user control in the designer. Either half of the
    partial type can be given; the designer finds the other one next to it.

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
    for (var i = 0; i < args.Count; ++i) {
      var arg = args[i];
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

    return new(file, project, help, null, smoke);
  }

  private static DesignerCommandLine Refuse(string error) => new(null, null, false, error);
}
