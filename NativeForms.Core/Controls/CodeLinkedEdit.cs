namespace Hawkynt.NativeForms;

/// <summary>A range of a <see cref="CodeTextBox"/> linked edit: <paramref name="Length"/> characters at <paramref name="Offset"/>.</summary>
/// <param name="Offset">Where the range starts.</param>
/// <param name="Length">How many characters it spans; 0 for an empty one.</param>
public readonly record struct LinkedRange(int Offset, int Length);

/// <summary>A linked edit's text changed: lets the host mark ranges whose new text conflicts (outlined red).</summary>
public sealed class LinkedEditChangedEventArgs : EventArgs {
  private readonly bool[] _invalid;

  internal LinkedEditChangedEventArgs(string text, IReadOnlyList<LinkedRange> ranges) {
    this.Text = text;
    this.Ranges = ranges;
    _invalid = new bool[ranges.Count];
  }

  /// <summary>The text every range now holds.</summary>
  public string Text { get; }

  /// <summary>The ranges, in the order they were given.</summary>
  public IReadOnlyList<LinkedRange> Ranges { get; }

  /// <summary>Marks the range at <paramref name="index"/> as conflicting, such as a rename that would
  /// clash with an existing name there; it is outlined red until a later change clears it.</summary>
  public void MarkInvalid(int index) {
    if (index >= 0 && index < _invalid.Length)
      _invalid[index] = true;
  }

  /// <summary>Whether any range was marked invalid.</summary>
  public bool HasConflicts => Array.IndexOf(_invalid, true) >= 0;

  internal bool IsInvalid(int index) => _invalid[index];
}

/// <summary>A linked edit ended with Enter: the text the ranges hold and where they are now.</summary>
public sealed class LinkedEditCommittedEventArgs : EventArgs {
  internal LinkedEditCommittedEventArgs(string originalText, string text, IReadOnlyList<LinkedRange> ranges, bool hasConflicts) {
    this.OriginalText = originalText;
    this.Text = text;
    this.Ranges = ranges;
    this.HasConflicts = hasConflicts;
  }

  /// <summary>The primary range's text when the edit began.</summary>
  public string OriginalText { get; }

  /// <summary>The text every range holds now.</summary>
  public string Text { get; }

  /// <summary>The ranges, in the order they were given, at their new offsets.</summary>
  public IReadOnlyList<LinkedRange> Ranges { get; }

  /// <summary>Whether the last <see cref="CodeTextBox.LinkedEditChanged"/> marked any range invalid.</summary>
  public bool HasConflicts { get; }
}
