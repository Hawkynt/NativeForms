using System.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>The syntactic class of a <see cref="CodeToken"/>, mapped to a colour by <see cref="CodeTextBox"/>.</summary>
public enum CodeTokenKind {
  /// <summary>Ordinary text, drawn in the control's foreground colour.</summary>
  Plain,

  /// <summary>A language keyword.</summary>
  Keyword,

  /// <summary>A string or character literal.</summary>
  String,

  /// <summary>A comment span.</summary>
  Comment,

  /// <summary>A numeric literal.</summary>
  Number,

  /// <summary>A type name.</summary>
  Type,
}

/// <summary>A coloured span within a single line, produced by a <see cref="CodeTextBox.Tokenizer"/>:
/// characters <c>[Start, Start+Length)</c> are drawn in <see cref="Color"/>, or — when that is empty —
/// in the colour <see cref="Kind"/> maps to.</summary>
public readonly struct CodeToken {
  /// <summary>A span coloured by its syntactic class.</summary>
  public CodeToken(int start, int length, CodeTokenKind kind) {
    this.Start = start;
    this.Length = length;
    this.Kind = kind;
  }

  /// <summary>A span in an explicit colour — for token classes beyond <see cref="CodeTokenKind"/>
  /// (operators, parameters, functions, …). <see cref="System.Drawing.Color.Empty"/> draws it as plain text.</summary>
  public CodeToken(int start, int length, Color color) {
    this.Start = start;
    this.Length = length;
    this.Color = color;
  }

  /// <summary>The zero-based character offset of the span within its line.</summary>
  public int Start { get; }

  /// <summary>The span length in characters.</summary>
  public int Length { get; }

  /// <summary>The span's syntactic class; <see cref="CodeTokenKind.Plain"/> for an explicitly coloured span.</summary>
  public CodeTokenKind Kind { get; }

  /// <summary>The explicit colour, or <see cref="System.Drawing.Color.Empty"/> to use <see cref="Kind"/>'s.</summary>
  public Color Color { get; }
}
