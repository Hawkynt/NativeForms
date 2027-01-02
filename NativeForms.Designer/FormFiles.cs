using System.Xml.Linq;
using Microsoft.CodeAnalysis.CSharp;

namespace Hawkynt.NativeForms.Designer;

/// <summary>What File &gt; New asks for.</summary>
/// <param name="Folder">The folder the two files go to.</param>
/// <param name="Name">The type's name, also the file names (<c>MainForm</c>).</param>
/// <param name="Namespace">The namespace; empty for none.</param>
/// <param name="BaseType"><c>Form</c> or <c>UserControl</c>.</param>
internal sealed record NewFormRequest(string Folder, string Name, string Namespace, string BaseType);

/// <summary>
/// Creates the two files of a new form or user control, in the shape the <c>nativeforms-form</c> item
/// template gives them: <c>MyForm.cs</c> with a public constructor that calls <c>InitializeComponent</c>,
/// and <c>MyForm.Designer.cs</c> with the size and caption.
/// </summary>
internal static class FormFiles {
  /// <summary>The base types File &gt; New offers.</summary>
  public static readonly IReadOnlyList<string> BaseTypes = ["Form", "UserControl"];

  /// <summary>The namespace a new form gets in a project: its <c>RootNamespace</c>, else its file name, else <c>MyApp</c>.</summary>
  public static string DefaultNamespace(string? project) {
    if (project is null || !File.Exists(project))
      return "MyApp";

    try {
      var root = XDocument.Load(project).Root;
      var declared = root?.Descendants().FirstOrDefault(e => e.Name.LocalName == "RootNamespace")?.Value.Trim();
      if (!string.IsNullOrEmpty(declared) && IsNamespace(declared))
        return declared;
    } catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Xml.XmlException) {
    }

    var name = Path.GetFileNameWithoutExtension(project).Replace('-', '_').Replace(' ', '_');
    return IsNamespace(name) ? name : "MyApp";
  }

  /// <summary>Whether a text is a dotted namespace name (or empty, for none).</summary>
  public static bool IsNamespace(string name) => name.Length == 0 || name.Split('.').All(SyntaxFacts.IsValidIdentifier);

  /// <summary>Whether a text is a type name the files can be named after.</summary>
  public static bool IsTypeName(string name) => SyntaxFacts.IsValidIdentifier(name) && SyntaxFacts.GetKeywordKind(name) == SyntaxKind.None;

  /// <summary>The texts of the two files.</summary>
  /// <exception cref="ArgumentException">An invalid name, namespace or base type.</exception>
  public static (string Designer, string Code) Texts(string name, string ns, string baseType, string newLine = "\n") {
    if (!IsTypeName(name))
      throw new ArgumentException($"'{name}' is not a valid type name.", nameof(name));
    if (!IsNamespace(ns))
      throw new ArgumentException($"'{ns}' is not a valid namespace.", nameof(ns));
    if (!BaseTypes.Contains(baseType))
      throw new ArgumentException($"The base type must be one of {string.Join(", ", BaseTypes)}.", nameof(baseType));

    var namespaceLine = ns.Length == 0 ? "" : $"namespace {ns};\n\n";
    var isForm = baseType == "Form";
    var designer = $$"""
      using System.Drawing;
      using Hawkynt.NativeForms;

      {{namespaceLine}}partial class {{name}}
      {
          private void InitializeComponent()
          {
              this.SuspendLayout();
              // {{name}}
              this.ClientSize = new Size({{(isForm ? "640, 400" : "320, 240")}});
      {{(isForm ? $"        this.Text = \"{name}\";\n" : "")}}        this.ResumeLayout(false);
          }
      }

      """;
    var code = $$"""
      using Hawkynt.NativeForms;

      {{namespaceLine}}public partial class {{name}} : {{baseType}}
      {
          public {{name}}()
          {
              InitializeComponent();
          }
      }

      """;
    return (designer.ReplaceLineEndings(newLine), code.ReplaceLineEndings(newLine));
  }

  /// <summary>Writes the two files of a new form and returns their paths.</summary>
  /// <exception cref="DesignerException">Invalid input, a file that already exists, or a failed write.</exception>
  public static DesignerPaths Create(NewFormRequest request) {
    ArgumentNullException.ThrowIfNull(request);
    (string Designer, string Code) texts;
    try {
      texts = Texts(request.Name, request.Namespace, request.BaseType);
    } catch (ArgumentException e) {
      throw new DesignerException(e.Message, e);
    }

    var folder = Path.GetFullPath(request.Folder);
    var designer = Path.Combine(folder, request.Name + ".Designer.cs");
    var code = Path.Combine(folder, request.Name + ".cs");
    foreach (var path in new[] { designer, code })
      if (File.Exists(path))
        throw new DesignerException($"'{path}' already exists.");

    try {
      Directory.CreateDirectory(folder);
    } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
      throw new DesignerException($"'{folder}' cannot be created: {e.Message}", e);
    }

    TextFile.Write(code, texts.Code, TextFileEncoding.Utf8);
    TextFile.Write(designer, texts.Designer, TextFileEncoding.Utf8);
    return new(designer, code, DesignerPaths.FindProject(folder));
  }
}
