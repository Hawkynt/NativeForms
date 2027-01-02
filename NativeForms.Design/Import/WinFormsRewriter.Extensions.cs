using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Hawkynt.NativeForms.Design;

internal sealed partial class WinFormsRewriter {
  public override SyntaxNode? VisitSimpleBaseType(SimpleBaseTypeSyntax node) {
    if (this.CustomBase(node) is { } custom)
      return custom;
    if (_metroForm && node.Type.ToString() is "MetroForm" or "MetroFramework.Forms.MetroForm") {
      this.Record(node, "MetroForm", "Use Form. The third-party Metro theme needs a NativeForms equivalent.", MigrationOutcome.Fallback);
      return node.WithType(ParseTypeName("global::" + Toolkit + ".Form").WithTriviaFrom(node.Type));
    }
    return base.VisitSimpleBaseType(node);
  }

  public override SyntaxNode? VisitClassDeclaration(ClassDeclarationSyntax node) {
    if (model.GetDeclaredSymbol(node) is { } type && (CustomKind(type) is not null
        || type.BaseType?.ToDisplayString() is Forms + ".DataGridViewTextBoxCell" or Forms + ".DataGridViewCell"
        || type.AllInterfaces.Any(i => i.ToDisplayString() == Forms + ".IDataGridViewEditingControl")))
      return this.KeepOriginal(node, type.Name, "NativeForms uses column kinds and typed selectors. Port custom cell behaviour to the column.");
    var enclosing = _clickableLabels;
    _clickableLabels = null;
    var rewritten = this.MarkScriptObject(node, this.MarkBindable(node, this.DescribeForPropertyGrid(node, this.DesignerAttributesOf(node, this.AddRelays(node, this.AddCloneInstance(node, this.ContainerDefaults(node, this.PaintBackgroundFirst(node, (ClassDeclarationSyntax)base.VisitClassDeclaration(node)!))))))));
    var needsClicks = _clickableLabels is not null;
    _clickableLabels = enclosing;
    if (!needsClicks)
      return rewritten;

    // The pinned release exposes pointer events on the painted label. On releases that
    // already raise Click before MouseUp the Click handler disarms the fallback.
    return rewritten.AddMembers(ParseMemberDeclaration("""

        private static void EnableImportedLabelClicks(global::Hawkynt.NativeForms.Label label) {
          label.UseNativeWidget = false;
          var pressed = false;
          label.MouseDown += (_, e) => pressed = e.Button == global::Hawkynt.NativeForms.MouseButtons.Left;
          label.Click += (_, _) => pressed = false;
          label.MouseUp += (_, e) => {
            var activate = pressed && e.Button == global::Hawkynt.NativeForms.MouseButtons.Left
              && e.X >= 0 && e.Y >= 0 && e.X < label.Width && e.Y < label.Height;
            pressed = false;
            if (activate)
              label.PerformClick();
          };
        }

      """)!);
  }

  private T KeepOriginal<T>(T node, string item, string reason) where T : MemberDeclarationSyntax {
    this.Record(node, item, $"{reason} Original declaration kept under #if {WinFormsFallbacks.OriginalSymbol}.", MigrationOutcome.NeedsAttention);
    return node.WithLeadingTrivia(node.GetLeadingTrivia().AddRange(ParseLeadingTrivia($"\n#if {WinFormsFallbacks.OriginalSymbol}\n")))
      .WithTrailingTrivia(node.GetTrailingTrivia().AddRange(ParseLeadingTrivia("\n#endif\n")));
  }

  private string? GridKind(TypeSyntax type)
    => this.SourceType(type) is { } source && source.StartsWith(Forms + ".", StringComparison.Ordinal)
      ? ColumnKind(Simple(source)) : this.CustomColumn(type);

  private string? CustomColumn(TypeSyntax node)
    => model.GetSymbolInfo(node).Symbol is INamedTypeSymbol { TypeKind: TypeKind.Class } symbol && symbol.Locations.Any(l => l.IsInSource)
      ? CustomKind(symbol) : null;

  private static string? CustomKind(INamedTypeSymbol type) {
    if (type.BaseType is not { } parent || parent.ContainingNamespace.ToDisplayString() != Forms || ColumnKind(parent.Name) is not { } kind)
      return null;
    return type.GetMembers("Mask").OfType<IPropertySymbol>().Any(p => p.Type.SpecialType == SpecialType.System_String) ? "MaskedText" : kind;
  }
}
