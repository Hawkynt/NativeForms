using Microsoft.CodeAnalysis;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// The layout the designer writes its own code in (handler stubs, new code-behind files), as a project's
/// <c>.editorconfig</c> sets it. A setting the configuration leaves out is <see langword="null"/>: the designer
/// then follows the file it writes into.
/// </summary>
/// <example>
/// <code>
/// var style = CodeStyle.ForFile("App/MyForm.cs");   // csharp_new_line_before_open_brace = none
/// surface.Commands.CodeStyle = style;               // stubs get their braces K&amp;R style
/// </code>
/// </example>
public sealed record CodeStyle {
  /// <summary>Whether a method's opening brace goes on a line of its own (<c>csharp_new_line_before_open_brace</c> with <c>methods</c>).</summary>
  public bool? MethodBraceOnNewLine { get; init; }

  /// <summary>Whether a type's opening brace goes on a line of its own (<c>csharp_new_line_before_open_brace</c> with <c>types</c>).</summary>
  public bool? TypeBraceOnNewLine { get; init; }

  /// <summary>One level of indentation (<c>indent_style</c>, <c>indent_size</c>, <c>tab_width</c>).</summary>
  public string? IndentUnit { get; init; }

  /// <summary>The line ending of a new file (<c>end_of_line</c>).</summary>
  public string? NewLine { get; init; }

  /// <summary>
  /// Reads the settings for a C# file from the <c>.editorconfig</c> files from its folder up to the root (or to one
  /// marked <c>root = true</c>), with the nearer file and the later section winning, as the compiler does.
  /// </summary>
  /// <param name="filePath">The file; it need not exist yet.</param>
  /// <returns>The settings; all <see langword="null"/> without a configuration.</returns>
  public static CodeStyle ForFile(string filePath) {
    ArgumentException.ThrowIfNullOrEmpty(filePath);
    var full = Path.GetFullPath(filePath);
    List<AnalyzerConfig> configs = [];
    for (var folder = new DirectoryInfo(Path.GetDirectoryName(full)!); folder is not null; folder = folder.Parent) {
      var file = Path.Combine(folder.FullName, ".editorconfig");
      string text;
      try {
        if (!File.Exists(file))
          continue;
        text = File.ReadAllText(file);
      } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
        continue;
      }

      configs.Add(AnalyzerConfig.Parse(text, file));
      if (DesignWorkspace.IsRootConfig(text))
        break;
    }

    return configs.Count == 0 ? new() : FromOptions(AnalyzerConfigSet.Create(configs).GetOptionsForSourcePath(full).AnalyzerOptions);
  }

  /// <summary>The settings from the options an <c>.editorconfig</c> gives a file (keys in lower case).</summary>
  internal static CodeStyle FromOptions(IReadOnlyDictionary<string, string> options) {
    string? Get(string key) => options.TryGetValue(key, out var value) ? value.Trim().ToLowerInvariant() : null;

    bool? methods = null, types = null;
    if (Get("csharp_new_line_before_open_brace") is { } braces) {
      var kinds = braces.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
      var all = kinds.Contains("all");
      var none = kinds.Contains("none");
      methods = all || !none && kinds.Contains("methods");
      types = all || !none && kinds.Contains("types");
    }

    string? unit = null;
    var size = Get("indent_size");
    if (Get("indent_style") == "tab")
      unit = "\t";
    else if (size is not null && int.TryParse(size, out var spaces) && spaces is > 0 and <= 16)
      unit = new string(' ', spaces);
    else if (size == "tab")
      unit = "\t";

    var newLine = Get("end_of_line") switch {
      "lf" => "\n",
      "crlf" => "\r\n",
      "cr" => "\r",
      _ => null,
    };

    return new() { MethodBraceOnNewLine = methods, TypeBraceOnNewLine = types, IndentUnit = unit, NewLine = newLine };
  }
}
