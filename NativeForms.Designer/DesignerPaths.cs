namespace Hawkynt.NativeForms.Designer;

/// <summary>The two halves of a designed type, and the project they belong to.</summary>
/// <param name="DesignerFile">The full path of <c>MyForm.Designer.cs</c>.</param>
/// <param name="CodeFile">The full path of <c>MyForm.cs</c>; it need not exist yet.</param>
/// <param name="Project">The full path of the project, or <see langword="null"/> when none was found.</param>
internal sealed record DesignerPaths(string DesignerFile, string CodeFile, string? Project) {
  private const string DesignerSuffix = ".Designer.cs";

  /// <summary>
  /// Finds the partner of either half: <c>MyForm.cs</c> for <c>MyForm.Designer.cs</c> and the other way
  /// round, both in the same folder. The project is <paramref name="project"/> when given, else the
  /// nearest folder upwards with one <c>.csproj</c> (or, with several, the one named like its folder).
  /// </summary>
  /// <param name="file">Either half, relative to the current directory or absolute.</param>
  /// <param name="project">The project given on the command line, or <see langword="null"/> to look for one.</param>
  /// <exception cref="DesignerException">Not a C# file, the designer half does not exist, or the given project does not.</exception>
  public static DesignerPaths Resolve(string file, string? project = null) {
    ArgumentException.ThrowIfNullOrEmpty(file);
    var full = Path.GetFullPath(file);
    var folder = Path.GetDirectoryName(full)!;
    var name = Path.GetFileName(full);
    if (!name.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
      throw new DesignerException($"'{name}' is not a C# file. Open MyForm.cs or MyForm.Designer.cs.");

    string designer, code;
    if (name.EndsWith(DesignerSuffix, StringComparison.OrdinalIgnoreCase) && name.Length > DesignerSuffix.Length) {
      designer = full;
      code = Find(folder, name[..^DesignerSuffix.Length] + ".cs");
    } else {
      code = full;
      designer = Find(folder, name[..^3] + DesignerSuffix);
    }

    if (!File.Exists(designer))
      throw new DesignerException($"'{Path.GetFileName(designer)}' does not exist next to '{name}'. Create the form with 'dotnet new nativeforms-form'.");

    string? projectFile;
    if (project is not null) {
      projectFile = Path.GetFullPath(project);
      if (!File.Exists(projectFile))
        throw new DesignerException($"The project '{project}' does not exist.");
    } else
      projectFile = FindProject(folder);

    return new(designer, code, projectFile);
  }

  /// <summary>The nearest project upwards from a folder, or <see langword="null"/>.</summary>
  public static string? FindProject(string folder) {
    for (var current = new DirectoryInfo(folder); current is not null; current = current.Parent) {
      string[] projects;
      try {
        projects = Directory.GetFiles(current.FullName, "*.csproj");
      } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
        continue;
      }

      if (projects.Length == 1)
        return projects[0];

      if (projects.Length > 1)
        return projects.FirstOrDefault(p => string.Equals(Path.GetFileNameWithoutExtension(p), current.Name, StringComparison.OrdinalIgnoreCase));
    }

    return null;
  }

  /// <summary>The file of that name in the folder, in whatever case it is written there; the name itself when there is none.</summary>
  private static string Find(string folder, string name) {
    var exact = Path.Combine(folder, name);
    if (File.Exists(exact) || !Directory.Exists(folder))
      return exact;

    foreach (var candidate in Directory.EnumerateFiles(folder, "*.cs"))
      if (string.Equals(Path.GetFileName(candidate), name, StringComparison.OrdinalIgnoreCase))
        return candidate;

    return exact;
  }
}

/// <summary>A file the designer cannot open or save, with a message for the user.</summary>
internal sealed class DesignerException(string message, Exception? inner = null) : Exception(message, inner);
