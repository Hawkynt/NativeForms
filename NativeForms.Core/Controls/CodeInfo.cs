using System.Drawing;
using Hawkynt.NativeForms.Text;

namespace Hawkynt.NativeForms;

/// <summary>What asked a <see cref="CodeTextBox.SignatureHelpSource"/> for parameter info.</summary>
public enum SignatureHelpTriggerKind {
  /// <summary>Ctrl+Shift+Space.</summary>
  Invoked,

  /// <summary>A typed <c>(</c> or <c>,</c>.</summary>
  TriggerCharacter,

  /// <summary>The caret moved or the text changed while the popup was open.</summary>
  Update,
}

/// <summary>What an asynchronous <see cref="CodeTextBox.SignatureHelpSource"/> is asked.</summary>
public sealed class SignatureHelpRequest {
  internal SignatureHelpRequest(TextSnapshot snapshot, int caretOffset, SignatureHelpTriggerKind triggerKind, char triggerCharacter) {
    this.Snapshot = snapshot;
    this.CaretOffset = caretOffset;
    this.TriggerKind = triggerKind;
    this.TriggerCharacter = triggerCharacter;
  }

  /// <summary>The text when the request was made; safe to read from any thread.</summary>
  public TextSnapshot Snapshot { get; }

  /// <summary>The caret's offset in <see cref="Snapshot"/>.</summary>
  public int CaretOffset { get; }

  /// <summary>Why the request was made.</summary>
  public SignatureHelpTriggerKind TriggerKind { get; }

  /// <summary>The typed character for <see cref="SignatureHelpTriggerKind.TriggerCharacter"/>, else <c>'\0'</c>.</summary>
  public char TriggerCharacter { get; }
}

/// <summary>One parameter of a <see cref="CodeSignature"/>.</summary>
/// <param name="Label">The parameter as it appears in the signature's label, such as <c>int count</c>;
/// the first occurrence after the previous parameter's is the one drawn bold.</param>
/// <param name="Documentation">What the parameter means, shown under the signature while it is current.</param>
public sealed record CodeSignatureParameter(string Label, string? Documentation = null);

/// <summary>One overload: its label, parameters and documentation.</summary>
/// <param name="Label">The whole signature, such as <c>Foo(int count, string name)</c>.</param>
/// <param name="Parameters">The parameters, in order.</param>
/// <param name="Documentation">What the overload does.</param>
public sealed record CodeSignature(string Label, IReadOnlyList<CodeSignatureParameter> Parameters, string? Documentation = null);

/// <summary>A <see cref="CodeTextBox.SignatureHelpSource"/>'s answer: the overloads, which one fits and
/// which parameter the caret is in.</summary>
/// <param name="Signatures">The overloads; empty closes the popup.</param>
/// <param name="ActiveSignature">The overload to show first.</param>
/// <param name="ActiveParameter">The parameter the caret is in, drawn bold.</param>
public sealed record SignatureHelp(IReadOnlyList<CodeSignature> Signatures, int ActiveSignature = 0, int ActiveParameter = 0);

/// <summary>What an asynchronous <see cref="CodeTextBox.QuickInfoSource"/> is asked: the content for an offset.</summary>
public sealed class QuickInfoRequest {
  internal QuickInfoRequest(TextSnapshot snapshot, int offset) {
    this.Snapshot = snapshot;
    this.Offset = offset;
  }

  /// <summary>The text when the request was made; safe to read from any thread.</summary>
  public TextSnapshot Snapshot { get; }

  /// <summary>The offset of the character under the pointer, or the caret's for Ctrl+K,I.</summary>
  public int Offset { get; }
}

/// <summary>A piece of styled text in quick info.</summary>
/// <param name="Text">The text; wrapped at spaces in a paragraph.</param>
/// <param name="Color">Its colour; <see cref="Color.Empty"/> = the theme's text colour.</param>
/// <param name="Bold">Whether it is bold.</param>
public readonly record struct QuickInfoRun(string Text, Color Color = default, bool Bold = false);

/// <summary>What a <see cref="QuickInfoBlock"/> is.</summary>
public enum QuickInfoBlockKind {
  /// <summary>Runs of text, word-wrapped to the popup's width.</summary>
  Paragraph,

  /// <summary>Code, one line per line break, not wrapped, on a tinted background.</summary>
  Code,

  /// <summary>A horizontal rule.</summary>
  Separator,
}

/// <summary>One block of quick-info content.</summary>
/// <param name="Kind">What the block is.</param>
/// <param name="Runs">Its runs (none for a separator).</param>
public sealed record QuickInfoBlock(QuickInfoBlockKind Kind, IReadOnlyList<QuickInfoRun> Runs) {
  /// <summary>A paragraph of runs.</summary>
  public static QuickInfoBlock Paragraph(params QuickInfoRun[] runs) => new(QuickInfoBlockKind.Paragraph, runs);

  /// <summary>A code block of plain text.</summary>
  public static QuickInfoBlock Code(string code) => new(QuickInfoBlockKind.Code, [new QuickInfoRun(code)]);

  /// <summary>A horizontal rule.</summary>
  public static QuickInfoBlock Separator { get; } = new(QuickInfoBlockKind.Separator, []);
}
