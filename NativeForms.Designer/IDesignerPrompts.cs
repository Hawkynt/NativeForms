namespace Hawkynt.NativeForms.Designer;

/// <summary>The answer to "save the changes?".</summary>
internal enum SaveChoice {
  /// <summary>Save, then go on.</summary>
  Save,

  /// <summary>Go on without saving.</summary>
  Discard,

  /// <summary>Stay where you are.</summary>
  Cancel,
}

/// <summary>
/// The questions the designer asks the user. The window asks through this, so its logic runs in tests
/// with scripted answers; <see cref="DialogPrompts"/> asks with the toolkit's dialogs.
/// </summary>
internal interface IDesignerPrompts {
  /// <summary>Asks whether to save the changes to a document before it closes.</summary>
  SaveChoice AskSaveChanges(string documentName);

  /// <summary>Asks whether to reload a document another program changed, losing the designer's unsaved changes.</summary>
  /// <returns><see langword="true"/> to reload; <see langword="false"/> to keep the designer's version.</returns>
  bool AskReloadChangedFile(string documentName);

  /// <summary>Asks for a form to open.</summary>
  /// <returns>The chosen file, or <see langword="null"/> when cancelled.</returns>
  string? AskOpenFile();

  /// <summary>Tells the user something went wrong.</summary>
  void ShowError(string message);
}

/// <summary>The prompts as the toolkit's message boxes and file dialogs.</summary>
internal sealed class DialogPrompts : IDesignerPrompts {
  private const string Caption = "NativeForms Designer";

  /// <inheritdoc/>
  public SaveChoice AskSaveChanges(string documentName)
    => MessageBox.Show($"Save the changes to {documentName}?", Caption, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Warning) switch {
      DialogResult.Yes => SaveChoice.Save,
      DialogResult.No => SaveChoice.Discard,
      _ => SaveChoice.Cancel,
    };

  /// <inheritdoc/>
  public bool AskReloadChangedFile(string documentName)
    => MessageBox.Show($"{documentName} was changed by another program.{Environment.NewLine}{Environment.NewLine}Reload it and lose the changes made here? Choose No to keep them; the next save overwrites the file.",
      Caption, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;

  /// <inheritdoc/>
  public string? AskOpenFile() {
    var dialog = new OpenFileDialog {
      Title = "Open a form",
      Filter = "C# forms (*.cs)|*.cs|All files (*.*)|*.*",
    };
    return dialog.ShowDialog() == DialogResult.OK ? dialog.FileName : null;
  }

  /// <inheritdoc/>
  public void ShowError(string message) => MessageBox.Show(message, Caption, MessageBoxButtons.OK, MessageBoxIcon.Error);
}
