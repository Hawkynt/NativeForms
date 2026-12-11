using System.Drawing;
using Hawkynt.NativeForms.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Classification;
using Microsoft.CodeAnalysis.FindSymbols;
using Microsoft.CodeAnalysis.QuickInfo;

namespace Hawkynt.NativeForms.Design;

// Hover content from Roslyn's QuickInfoService: the classified signature in the highlighting's colours, then the
// documentation, the returns, exceptions, type parameters and nullability it adds, each a paragraph.
public sealed partial class DesignCodeServices {
  private void AttachQuickInfo()
    => this.Editor.QuickInfoSource = (request, token) => new(Task.Run(() => this.QuickInfoAsync(request.Snapshot, request.Offset, token), token));

  private void DetachQuickInfo() => this.Editor.QuickInfoSource = null;

  /// <summary>The quick info for the symbol at an offset, or <see langword="null"/> where there is none.</summary>
  internal async Task<IReadOnlyList<QuickInfoBlock>?> QuickInfoAsync(TextSnapshot snapshot, int offset, CancellationToken cancellationToken) {
    if (this.DocumentAt(snapshot) is not { } document || QuickInfoService.GetService(document) is not { } service)
      return null;

    // The offset is the character under the pointer; Roslyn also answers for the position just after a word.
    var item = await service.GetQuickInfoAsync(document, offset, cancellationToken);
    if (item is null || item.Sections.IsDefaultOrEmpty)
      return null;

    // The signature, a rule, then the documentation and what follows it.
    List<QuickInfoBlock> blocks = [];
    var separated = false;
    foreach (var section in item.Sections) {
      if (section.TaggedParts.IsDefaultOrEmpty || string.IsNullOrWhiteSpace(section.Text))
        continue;

      var description = section.Kind == QuickInfoSectionKinds.Description;
      if (!description && !separated && blocks.Count > 0) {
        blocks.Add(QuickInfoBlock.Separator);
        separated = true;
      }

      var parts = section.TaggedParts;
      if (description && blocks.Count == 0 && await IsEventAsync(document, offset, cancellationToken) && parts[0].Text != "event")
        parts = parts.Insert(0, new TaggedText(TextTags.Space, " ")).Insert(0, new TaggedText(TextTags.Keyword, "event"));

      blocks.AddRange(Paragraphs(parts, description ? this.Scheme : null));
    }

    return blocks.Count == 0 ? null : blocks;
  }

  // Roslyn describes an event like a property (EventHandler? Control.Click); the designer says what it is, as
  // the declaration does.
  private static async Task<bool> IsEventAsync(Document document, int offset, CancellationToken cancellationToken)
    => await SymbolFinder.FindSymbolAtPositionAsync(document, offset, cancellationToken) is IEventSymbol;

  /// <summary>A section's parts as paragraphs, split at its line breaks; coloured by their tags for a signature.</summary>
  private static IEnumerable<QuickInfoBlock> Paragraphs(IEnumerable<TaggedText> parts, CSharpColorScheme? scheme) {
    List<QuickInfoRun> runs = [];
    foreach (var part in parts) {
      if (part.Tag == TextTags.LineBreak) {
        if (runs.Count > 0)
          yield return new QuickInfoBlock(QuickInfoBlockKind.Paragraph, runs);
        runs = [];
        continue;
      }

      if (part.Text.Length == 0)
        continue;

      var color = scheme is not null && ClassificationOf(part.Tag) is { } classification ? scheme.Resolve(classification) ?? Color.Empty : Color.Empty;
      runs.Add(new QuickInfoRun(part.Text, color));
    }

    if (runs.Count > 0)
      yield return new QuickInfoBlock(QuickInfoBlockKind.Paragraph, runs);
  }

  /// <summary>The classification whose colour a tagged part of a signature takes.</summary>
  internal static string? ClassificationOf(string tag) => tag switch {
    TextTags.Keyword => ClassificationTypeNames.Keyword,
    TextTags.Class => ClassificationTypeNames.ClassName,
    TextTags.Record => ClassificationTypeNames.RecordClassName,
    TextTags.Struct => ClassificationTypeNames.StructName,
    TextTags.RecordStruct => ClassificationTypeNames.RecordStructName,
    TextTags.Interface => ClassificationTypeNames.InterfaceName,
    TextTags.Enum => ClassificationTypeNames.EnumName,
    TextTags.Delegate => ClassificationTypeNames.DelegateName,
    TextTags.TypeParameter => ClassificationTypeNames.TypeParameterName,
    TextTags.Module => ClassificationTypeNames.ModuleName,
    TextTags.Method => ClassificationTypeNames.MethodName,
    TextTags.ExtensionMethod => ClassificationTypeNames.ExtensionMethodName,
    TextTags.Property => ClassificationTypeNames.PropertyName,
    TextTags.Field => ClassificationTypeNames.FieldName,
    TextTags.Event => ClassificationTypeNames.EventName,
    TextTags.Constant => ClassificationTypeNames.ConstantName,
    TextTags.EnumMember => ClassificationTypeNames.EnumMemberName,
    TextTags.Local or TextTags.RangeVariable => ClassificationTypeNames.LocalName,
    TextTags.Parameter => ClassificationTypeNames.ParameterName,
    TextTags.Label => ClassificationTypeNames.LabelName,
    TextTags.Namespace => ClassificationTypeNames.NamespaceName,
    TextTags.StringLiteral => ClassificationTypeNames.StringLiteral,
    TextTags.NumericLiteral => ClassificationTypeNames.NumericLiteral,
    TextTags.Operator => ClassificationTypeNames.Operator,
    _ => null,
  };
}
