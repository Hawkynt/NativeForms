using Microsoft.CodeAnalysis.CSharp;

namespace Hawkynt.NativeForms.Design;

/// <summary>Identifier rules: names are kept unescaped in the model and escaped (<c>@class</c>) in code.</summary>
internal static class CodeNames {
  public static bool IsValid(string? name) => !string.IsNullOrEmpty(name) && SyntaxFacts.IsValidIdentifier(name);

  public static void ThrowIfInvalid(string? name, string parameter) {
    ArgumentNullException.ThrowIfNull(name, parameter);
    if (!IsValid(name))
      throw new ArgumentException($"'{name}' is not a valid C# identifier.", parameter);
  }

  /// <summary>Prefixes reserved keywords with <c>@</c> so they can be used as identifiers.</summary>
  public static string Escape(string name) => SyntaxFacts.GetKeywordKind(name) != SyntaxKind.None ? "@" + name : name;

  /// <summary>A dotted member path (<c>FlatAppearance.BorderSize</c>), each segment escaped.</summary>
  public static string EscapePath(string path) => string.Join('.', path.Split('.').Select(Escape));

  public static void ThrowIfInvalidPath(string? path, string parameter) {
    ArgumentNullException.ThrowIfNull(path, parameter);
    foreach (var segment in path.Split('.'))
      if (!IsValid(segment))
        throw new ArgumentException($"'{path}' is not a valid member path.", parameter);
  }

  /// <summary>Validates a type name: an identifier, optionally dotted (<c>System.Windows.Forms.Button</c>).</summary>
  public static void ThrowIfInvalidType(string? type, string parameter) {
    ArgumentNullException.ThrowIfNull(type, parameter);
    var parsed = SyntaxFactory.ParseTypeName(type);
    if (type.Length == 0 || parsed.ContainsDiagnostics || parsed.FullSpan.Length != type.Length)
      throw new ArgumentException($"'{type}' is not a valid C# type name.", parameter);
  }
}
