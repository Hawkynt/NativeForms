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

  /// <summary>
  /// Asks whether to reload a document another program changed, losing the designer's unsaved changes,
  /// because the changes could not be merged.
  /// </summary>
  /// <param name="documentName">The document.</param>
  /// <param name="conflicts">Where both changed the same lines (<c>MyForm.Designer.cs: line 12 here, line 12 on disk</c>).</param>
  /// <returns><see langword="true"/> to reload; <see langword="false"/> to keep the designer's version.</returns>
  bool AskReloadChangedFile(string documentName, IReadOnlyList<string> conflicts);

  /// <summary>Asks for a form to open.</summary>
  /// <returns>The chosen file, or <see langword="null"/> when cancelled.</returns>
  string? AskOpenFile();

  /// <summary>Asks for the name, namespace, base type and folder of a new form.</summary>
  /// <param name="folder">The folder to suggest.</param>
  /// <param name="namespaceName">The namespace to suggest.</param>
  /// <returns>The answers, or <see langword="null"/> when cancelled.</returns>
  NewFormRequest? AskNewForm(string folder, string namespaceName);

  /// <summary>Asks for the new name of the open form (either half's file name).</summary>
  /// <param name="current">The current <c>.Designer.cs</c>.</param>
  /// <returns>The chosen file, or <see langword="null"/> when cancelled.</returns>
  string? AskSaveAsFile(string current);

  /// <summary>Asks where to save a new theme resource.</summary>
  /// <param name="folder">The folder to start in: the project's.</param>
  /// <param name="fileName">The suggested file name.</param>
  /// <returns>The path, or <see langword="null"/> when cancelled.</returns>
  string? AskSaveThemeFile(string folder, string fileName) => null;

  /// <summary>Asks where to save a picture (the vision simulation's export).</summary>
  /// <param name="folder">The folder to start in: the form's.</param>
  /// <param name="fileName">The suggested file name.</param>
  /// <returns>The path, or <see langword="null"/> when cancelled.</returns>
  string? AskSaveImageFile(string folder, string fileName) => null;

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
  public bool AskReloadChangedFile(string documentName, IReadOnlyList<string> conflicts) {
    var nl = Environment.NewLine;
    var where = conflicts.Count == 0 ? "" : $"{nl}{nl}Both changed:{nl}{string.Join(nl, conflicts.Take(8).Select(c => "  " + c))}{(conflicts.Count > 8 ? nl + "  ..." : "")}";
    return MessageBox.Show($"{documentName} was changed by another program, and the changes conflict with the ones made here.{where}{nl}{nl}Reload it and lose the changes made here? Choose No to keep them; the next save overwrites the file.",
      Caption, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;
  }

  /// <inheritdoc/>
  public NewFormRequest? AskNewForm(string folder, string namespaceName) {
    var dialog = new NewFormDialog(folder, namespaceName);
    return dialog.ShowDialog() == DialogResult.OK ? dialog.Request : null;
  }

  /// <inheritdoc/>
  public string? AskSaveAsFile(string current) {
    var dialog = new SaveFileDialog {
      Title = "Save the form as",
      Filter = "C# forms (*.cs)|*.cs|All files (*.*)|*.*",
      FileName = Path.GetFileName(current),
      InitialDirectory = Path.GetDirectoryName(current) ?? "",
    };
    return dialog.ShowDialog() == DialogResult.OK ? dialog.FileName : null;
  }

  /// <inheritdoc/>
  public string? AskSaveThemeFile(string folder, string fileName) {
    var dialog = new SaveFileDialog {
      Title = "Save the theme as",
      Filter = "NativeForms themes (*.nftheme)|*.nftheme|All files (*.*)|*.*",
      FileName = fileName,
      InitialDirectory = folder,
    };
    return dialog.ShowDialog() == DialogResult.OK ? dialog.FileName : null;
  }

  /// <inheritdoc/>
  public string? AskSaveImageFile(string folder, string fileName) {
    var dialog = new SaveFileDialog {
      Title = "Export the picture as",
      Filter = "PNG images (*.png)|*.png|All files (*.*)|*.*",
      FileName = fileName,
      InitialDirectory = folder,
    };
    return dialog.ShowDialog() == DialogResult.OK ? dialog.FileName : null;
  }

  /// <inheritdoc/>
  public string? AskOpenFile() {
    var dialog = new OpenFileDialog {
      Title = "Open a form, project, view, resource file or theme",
      Filter = "Forms, projects and views|*.cs;*.csproj;*.vbproj;*.sln;*.slnx;*.xaml;*.aspx;*.ascx|Resource files (*.resx)|*.resx|Themes (*.nftheme)|*.nftheme|All files (*.*)|*.*",
    };
    return dialog.ShowDialog() == DialogResult.OK ? dialog.FileName : null;
  }

  /// <inheritdoc/>
  public void ShowError(string message) => MessageBox.Show(message, Caption, MessageBoxButtons.OK, MessageBoxIcon.Error);
}
