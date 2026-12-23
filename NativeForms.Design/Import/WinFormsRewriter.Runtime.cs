using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Hawkynt.NativeForms.Design;

// The code-behind runtime API (#471). Most of it carries over by name: Application, MessageBox, Clipboard, Cursor,
// Screen, SystemInformation, SendKeys and the Control members exist in the toolkit under WinForms' names. What
// differs in shape is rewritten here; the compatibility package serves what is too WinForms-specific for the toolkit.
internal sealed partial class WinFormsRewriter {
  /// <summary>Static members the compatibility package adds to a toolkit type, by WinForms type.</summary>
  private static readonly (string Type, string Member, string Note)[] CompatStatics = [
    (Forms + ".Application", "UseWaitCursor", "Sets UseWaitCursor on every open form."),
  ];

  /// <summary>A runtime member whose shape differs, rewritten; or <see langword="null"/> to go on as usual.</summary>
  private ExpressionSyntax? RuntimeMember(MemberAccessExpressionSyntax node, string? type, string name) {
    foreach (var (owner, member, note) in CompatStatics)
      if (type == owner && name == member) {
        _imports.Add(WinFormsMapping.CompatNamespace);
        this.UsesCompat = true;
        this.Record(node, Simple(owner) + "." + member, $"Served by {WinFormsMapping.CompatPackage}. {note}");
        return null;
      }

    // KeyEventArgs.Modifiers is Keys in WinForms and the modifier flags in the toolkit: read the modifier bits of KeyData.
    if (model.GetSymbolInfo(node).Symbol is IPropertySymbol { ContainingType: { } args } property
        && args.ToDisplayString() == Forms + ".KeyEventArgs" && !IsWritten(node)) {
      var receiver = this.Visit(node.Expression)!.ToString();
      switch (property.Name) {
        case "Modifiers":
          this.Record(node, "KeyEventArgs.Modifiers", "Read the modifier bits of KeyData.");
          return ParseExpression($"({receiver}.KeyData & global::{Toolkit}.Keys.Modifiers)").WithTriviaFrom(node);
        case "KeyValue":
          this.Record(node, "KeyEventArgs.KeyValue", "Read the key code as a number.");
          return ParseExpression($"(int){receiver}.KeyCode").WithTriviaFrom(node);
      }
    }

    return null;
  }
}
