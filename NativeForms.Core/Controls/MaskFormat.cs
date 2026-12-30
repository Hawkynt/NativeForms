namespace Hawkynt.NativeForms;

/// <summary>
/// What a <see cref="MaskedTextBox"/> puts into its <see cref="MaskedTextBox.Text"/> and onto the clipboard:
/// the characters the user entered, with or without the mask's literals and with or without the prompt
/// characters of the slots still empty.
/// </summary>
public enum MaskFormat {
  /// <summary>Only what the user entered.</summary>
  ExcludePromptAndLiterals = 0,

  /// <summary>What the user entered, with a prompt character for each empty slot.</summary>
  IncludePrompt = 1,

  /// <summary>What the user entered and the literals; empty slots read as spaces, trailing ones are left out (the default).</summary>
  IncludeLiterals = 2,

  /// <summary>Everything the box shows.</summary>
  IncludePromptAndLiterals = 3,
}
