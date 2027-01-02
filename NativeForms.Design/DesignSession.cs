using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// A designer without a window: the document, its history, the surface (selection, hit-testing, scene),
/// the inspector, the outline and the command layer, wired together exactly as the designer app wires
/// them, but with nothing shown. Tool servers, scripts and tests drive it through <see cref="Commands"/>;
/// <c>form.render</c> falls back to a managed bitmap when no backend runs.
/// </summary>
/// <example>
/// <code>
/// var session = DesignSession.Open(File.ReadAllText("MyForm.Designer.cs"), File.ReadAllText("MyForm.cs"), designerFileName: "MyForm.Designer.cs");
/// session.Commands.Execute("property.set", """{ "component": "button1", "property": "Text", "value": "OK" }""");
/// session.Commands.Execute("form.render", """{ "file": "MyForm.png" }""");
/// File.WriteAllText("MyForm.Designer.cs", session.History.Text);
/// </code>
/// </example>
public sealed class DesignSession {
  private DesignRuleEngine? _rules;

  private DesignSession(DesignHistory history, DesignerCatalog catalog, string designerFileName, string codeFileName) {
    this.History = history;
    this.Surface = new DesignSurface(history, catalog);
    this.Inspector = new DesignInspector(this.Surface);
    this.Outline = new DesignOutline(this.Surface);
    this.Commands.DesignerFileName = designerFileName;
    this.Commands.CodeFileName = codeFileName;
  }

  /// <summary>The document and its undo stack.</summary>
  public DesignHistory History { get; }

  /// <summary>The surface: selection, scene, hit-testing and pointer/keyboard editing.</summary>
  public DesignSurface Surface { get; }

  /// <summary>The property grid and events tab without their display.</summary>
  public DesignInspector Inspector { get; }

  /// <summary>The component tree.</summary>
  public DesignOutline Outline { get; }

  /// <summary>The command layer over the document (the surface's).</summary>
  public DesignerCommands Commands => this.Surface.Commands;

  /// <summary>
  /// The designer rules over the document, started on first use with the built-in rules and default
  /// severities; their findings show as badges on the surface. Set <see cref="DesignRuleEngine.Settings"/>
  /// from <see cref="DesignRuleSettings.Load"/> to apply a project's <c>.editorconfig</c>.
  /// </summary>
  public DesignRuleEngine Rules {
    get {
      if (_rules is null) {
        _rules = new(this.Commands);
        _rules.FindingsChanged += (_, _) => this.Surface.ShowFindings(_rules.Findings);
        this.Surface.ShowFindings(_rules.Findings);
      }

      return _rules;
    }
  }

  /// <summary>Opens a session over the text of a <c>.Designer.cs</c> and its code-behind.</summary>
  /// <param name="designerText">The <c>.Designer.cs</c> text.</param>
  /// <param name="codeBehind">The code-behind text, or <see langword="null"/> while it does not exist.</param>
  /// <param name="catalog">The design-time catalog; the toolkit's by default.</param>
  /// <param name="designerFileName">The designer file's name in previews.</param>
  /// <param name="codeFileName">The code-behind's name in previews; derived from <paramref name="designerFileName"/> by default.</param>
  /// <param name="constants">The project's named constants the designer text refers to; <see langword="null"/> for none.</param>
  /// <exception cref="ArgumentException">The designer text has errors; the message lists the first one.</exception>
  public static DesignSession Open(string designerText, string? codeBehind = null, DesignerCatalog? catalog = null, string designerFileName = "Form.Designer.cs", string? codeFileName = null, DesignConstants? constants = null) {
    ArgumentNullException.ThrowIfNull(designerText);
    ArgumentNullException.ThrowIfNull(designerFileName);
    catalog ??= ToolkitCatalog.Catalog;
    var document = DesignDocument.Parse(designerText, constants: constants);
    if (!document.HasErrors && CodeBehind.RootType(codeBehind, document.Header) is { } rootType && rootType != document.RootType)
      document = DesignDocument.Parse(designerText, rootType: rootType, constants: constants);

    codeFileName ??= designerFileName.EndsWith(".Designer.cs", StringComparison.OrdinalIgnoreCase) ? designerFileName[..^".Designer.cs".Length] + ".cs" : "Form.cs";
    return new(new DesignHistory(document, codeBehind: codeBehind), catalog, designerFileName, codeFileName);
  }
}
