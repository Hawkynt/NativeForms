namespace Hawkynt.NativeForms.Design;

/// <summary>
/// Visual inheritance: finds the design of the form or user control a designed type derives from
/// (<c>EditForm : BaseForm</c>), so the derived one opens showing the base's controls. Nothing of the
/// user's code runs; the base's <c>.Designer.cs</c> is read as a <see cref="DesignDocument"/>, and so is its own
/// base, up to <see cref="MaxDepth"/> levels.
/// </summary>
/// <example>
/// <code>
/// var baseDesign = DesignInheritance.FindBase("EditForm.Designer.cs", File.ReadAllText("EditForm.cs"), "Editor.csproj");
/// var document = DesignDocument.Parse(File.ReadAllText("EditForm.Designer.cs"), baseDesign: baseDesign);
/// </code>
/// </example>
public static class DesignInheritance {
  /// <summary>How many bases are read before the chain stops.</summary>
  public const int MaxDepth = 8;

  /// <summary>The design of the type's base, with the bases of that one, or <see langword="null"/> when the base is not designed in the project.</summary>
  /// <param name="designerFile">The derived type's <c>.Designer.cs</c>.</param>
  /// <param name="codeBehind">The text of its code-behind, where the base list usually is; <see langword="null"/> when there is none.</param>
  /// <param name="project">The project; <see langword="null"/> searches the designer file's folder and those below it.</param>
  /// <param name="constants">The project's named constants the designs refer to; <see langword="null"/> for none.</param>
  public static DesignDocument? FindBase(string designerFile, string? codeBehind, string? project = null, DesignConstants? constants = null) {
    ArgumentNullException.ThrowIfNull(designerFile);
    var designer = DesignDocument.Parse(File.ReadAllText(designerFile));
    if (designer.HasErrors)
      return null;

    var candidates = Candidates(designerFile, project);
    return Find(designer, designerFile, codeBehind, candidates, [Path.GetFullPath(designerFile)], constants);
  }

  private static DesignDocument? Find(DesignDocument derived, string file, string? codeBehind, List<string> candidates, HashSet<string> seen, DesignConstants? constants) {
    var written = derived.Header.BaseType.Length > 0 ? derived.Header.BaseType : CodeBehind.BaseTypeText(codeBehind, derived.Header);
    if (written is null || seen.Count > MaxDepth)
      return null;

    written = written.Replace("global::", "", StringComparison.Ordinal);
    var simple = written[(written.LastIndexOf('.') + 1)..];
    if (simple is "Form" or "UserControl" && (simple == written || written.StartsWith("System.Windows.Forms.", StringComparison.Ordinal) || written.StartsWith("Hawkynt.NativeForms.", StringComparison.Ordinal)))
      return null;

    foreach (var candidate in candidates) {
      var full = Path.GetFullPath(candidate);
      if (seen.Contains(full))
        continue;

      string text;
      try {
        text = File.ReadAllText(candidate);
      } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
        continue;
      }

      if (!text.Contains(simple, StringComparison.Ordinal))
        continue;
      var design = DesignDocument.Parse(text);
      if (design.HasErrors || !design.HasInitializeComponent || design.Header.Name != simple
          || written.Contains('.') && DesignUserControls.FullName(design) != written && !written.EndsWith("." + DesignUserControls.FullName(design), StringComparison.Ordinal)
          || !written.Contains('.') && design.Header.Namespace != derived.Header.Namespace && !derived.Header.Namespace.StartsWith(design.Header.Namespace + ".", StringComparison.Ordinal) && design.Header.Namespace.Length > 0)
        continue;

      var code = candidate[..^".Designer.cs".Length] + ".cs";
      string? baseCode = null;
      try {
        baseCode = File.Exists(code) ? File.ReadAllText(code) : null;
      } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
      }

      seen.Add(full);
      var grandBase = Find(design, candidate, baseCode, candidates, seen, constants);
      var rootType = grandBase?.RootType ?? CodeBehind.RootType(baseCode, design.Header) ?? design.RootType;
      return DesignDocument.Parse(text, rootType: rootType, baseDesign: grandBase, constants: constants);
    }

    return null;
  }

  private static List<string> Candidates(string designerFile, string? project) {
    var sources = project is not null && File.Exists(project)
      ? ProjectCatalog.Sources(project)
      : [.. SafeFiles(Path.GetDirectoryName(Path.GetFullPath(designerFile))!)];
    return [.. sources.Where(f => f.EndsWith(".Designer.cs", StringComparison.OrdinalIgnoreCase))];
  }

  private static IEnumerable<string> SafeFiles(string folder) {
    try {
      return Directory.GetFiles(folder, "*.Designer.cs", SearchOption.AllDirectories);
    } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
      return [];
    }
  }
}
