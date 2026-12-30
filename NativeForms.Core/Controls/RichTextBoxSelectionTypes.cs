namespace Hawkynt.NativeForms;

/// <summary>What <see cref="RichTextBox.SelectionType"/> reports the selection holds; the values are the WinForms ones.</summary>
[Flags]
public enum RichTextBoxSelectionTypes {
  /// <summary>Nothing is selected.</summary>
  Empty = 0,

  /// <summary>Text is selected.</summary>
  Text = 1,

  /// <summary>An embedded object is selected; NativeForms embeds none, so this is never reported.</summary>
  Object = 2,

  /// <summary>More than one character is selected.</summary>
  MultiChar = 4,

  /// <summary>More than one embedded object is selected; never reported.</summary>
  MultiObject = 8,
}
