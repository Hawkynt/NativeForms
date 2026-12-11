using Hawkynt.NativeForms.Text;
using System.Drawing;
using Microsoft.CodeAnalysis.Classification;
using Microsoft.CodeAnalysis.Text;

namespace Hawkynt.NativeForms.Design;

public sealed partial class DesignCodeServices {
  private readonly CSharpLexicalTokenizer _lexer;
  private CSharpColorScheme _scheme;

  /// <summary>
  /// The highlighting colours. Setting them (again, after changing a colour of the scheme) recolours the editor:
  /// the lexical pass at once, the semantic pass with its next answer.
  /// </summary>
  public CSharpColorScheme Scheme {
    get => _scheme;
    set {
      ArgumentNullException.ThrowIfNull(value);
      _scheme = value;
      _lexer.Scheme = value;
      this.AttachHighlighting();
    }
  }

  // The lexical pass colours each line as it is painted; the semantic pass (Roslyn's classifier, with the
  // semantic model) paints what identifiers name over it, asked for the visible region after each edit.
  private void AttachHighlighting() {
    this.Editor.StatefulTokenizer = _lexer.Tokenize;
    this.Editor.SemanticRangesSource = (request, token) =>
      new(Task.Run(() => this.ClassifyAsync(request.Snapshot, request.StartOffset, request.Length, token), token));
  }

  private void DetachHighlighting() {
    if (this.Editor.SemanticRangesSource is not null)
      this.Editor.SemanticRangesSource = null;
    this.Editor.StatefulTokenizer = null;
  }

  /// <summary>
  /// The semantic colours of a range: Roslyn's classification of the document at the snapshot's version, keeping
  /// the classes the lexer cannot know (what an identifier names, contextual keywords, excluded code).
  /// </summary>
  /// <param name="snapshot">The editor's text.</param>
  /// <param name="start">The range's start offset.</param>
  /// <param name="length">The range's length.</param>
  /// <param name="cancellationToken">Cancels the classification.</param>
  /// <returns>Spans with document offsets and explicit colours.</returns>
  internal async Task<IReadOnlyList<CodeToken>> ClassifyAsync(TextSnapshot snapshot, int start, int length, CancellationToken cancellationToken) {
    if (this.DocumentAt(snapshot) is not { } document)
      return [];

    var text = await document.GetTextAsync(cancellationToken).ConfigureAwait(false);
    start = Math.Clamp(start, 0, text.Length);
    length = Math.Clamp(length, 0, text.Length - start);
    var spans = await Classifier.GetClassifiedSpansAsync(document, new TextSpan(start, length), cancellationToken).ConfigureAwait(false);

    var scheme = _scheme;
    List<CodeToken> result = [];
    foreach (var span in spans) {
      if (!IsSemantic(span.ClassificationType))
        continue;

      var color = span.ClassificationType == ClassificationTypeNames.Identifier ? scheme.Text : scheme.Resolve(span.ClassificationType) ?? scheme.Text;
      result.Add(new CodeToken(span.TextSpan.Start, span.TextSpan.Length, color.IsEmpty ? scheme.Text : color));
    }

    return result;
  }

  // What only the semantic model knows; literals, comments, punctuation and reserved keywords are the lexer's,
  // so ranges held across an edit never repaint them with stale offsets.
  private static bool IsSemantic(string classification) => classification switch {
    ClassificationTypeNames.ClassName or ClassificationTypeNames.RecordClassName or ClassificationTypeNames.StructName
      or ClassificationTypeNames.RecordStructName or ClassificationTypeNames.InterfaceName or ClassificationTypeNames.EnumName
      or ClassificationTypeNames.DelegateName or ClassificationTypeNames.TypeParameterName or ClassificationTypeNames.ModuleName
      or ClassificationTypeNames.NamespaceName or ClassificationTypeNames.MethodName or ClassificationTypeNames.ExtensionMethodName
      or ClassificationTypeNames.PropertyName or ClassificationTypeNames.EventName or ClassificationTypeNames.FieldName
      or ClassificationTypeNames.ConstantName or ClassificationTypeNames.EnumMemberName or ClassificationTypeNames.LocalName
      or ClassificationTypeNames.ParameterName or ClassificationTypeNames.LabelName or ClassificationTypeNames.Keyword
      or ClassificationTypeNames.ControlKeyword or ClassificationTypeNames.Identifier or ClassificationTypeNames.ExcludedCode
      or ClassificationTypeNames.OperatorOverloaded => true,
    _ => false,
  };

  /// <summary>The colour the semantic pass gives a classification, for tests and the quick-info view.</summary>
  internal Color ColorOf(string classification) => _scheme[classification];
}
