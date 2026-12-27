namespace Hawkynt.NativeForms;

/// <summary>How <see cref="RichTextBox.Find(string, RichTextBoxFinds)"/> searches; the values are the WinForms ones.</summary>
[Flags]
public enum RichTextBoxFinds {
  /// <summary>Any match, ignoring case, searching forward; the match is selected.</summary>
  None = 0x00,

  /// <summary>Only matches that are whole words.</summary>
  WholeWord = 0x02,

  /// <summary>Only matches with the same case.</summary>
  MatchCase = 0x04,

  /// <summary>The match is not selected.</summary>
  NoHighlight = 0x08,

  /// <summary>Searches from the end of the range towards its start.</summary>
  Reverse = 0x10,
}
