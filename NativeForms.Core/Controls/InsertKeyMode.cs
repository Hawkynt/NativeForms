namespace Hawkynt.NativeForms;

/// <summary>Whether typing into a <see cref="MaskedTextBox"/> inserts characters or overwrites them.</summary>
public enum InsertKeyMode {
  /// <summary>Inserts, and the Insert key switches to overwriting and back (the default).</summary>
  Default,

  /// <summary>Always inserts: the characters after the caret move right.</summary>
  Insert,

  /// <summary>Always overwrites the character at the caret.</summary>
  Overwrite,
}
