using System.Drawing;

namespace Hawkynt.NativeForms.Designer;

/// <summary>
/// The questions the resource editor asks. The window asks through this, so its logic runs in tests with
/// scripted answers; <see cref="ResourceEditorDialogs"/> asks with the toolkit's dialogs.
/// </summary>
internal interface IResourceEditorPrompts {
  /// <summary>Asks whether to save the changes to the resource files before the editor closes.</summary>
  SaveChoice AskSaveChanges(string documentName);

  /// <summary>Asks for a key name (Add, Duplicate, Rename).</summary>
  /// <param name="title">What the name is for (<c>Add a resource</c>).</param>
  /// <param name="initial">The suggested name.</param>
  /// <returns>The name, or <see langword="null"/> when cancelled.</returns>
  string? AskKeyName(string title, string initial);

  /// <summary>Edits a value in a window with room for several lines.</summary>
  /// <param name="key">The resource.</param>
  /// <param name="culture">The culture, empty for the neutral value.</param>
  /// <param name="neutral">The neutral value, shown for reference.</param>
  /// <param name="value">The current value.</param>
  /// <returns>The new value, or <see langword="null"/> when cancelled.</returns>
  string? EditValue(string key, string culture, string? neutral, string value);

  /// <summary>Tells the user something went wrong.</summary>
  void ShowError(string message);
}

/// <summary>The resource editor's prompts as the toolkit's dialogs.</summary>
internal sealed class ResourceEditorDialogs : IResourceEditorPrompts {
  private const string Caption = "NativeForms Resource Editor";

  /// <inheritdoc/>
  public SaveChoice AskSaveChanges(string documentName)
    => MessageBox.Show($"Save the changes to {documentName}?", Caption, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Warning) switch {
      DialogResult.Yes => SaveChoice.Save,
      DialogResult.No => SaveChoice.Discard,
      _ => SaveChoice.Cancel,
    };

  /// <inheritdoc/>
  public string? AskKeyName(string title, string initial) {
    var dialog = new ResourceKeyDialog(title, initial);
    return dialog.ShowDialog() == DialogResult.OK ? dialog.KeyName : null;
  }

  /// <inheritdoc/>
  public string? EditValue(string key, string culture, string? neutral, string value) {
    var dialog = new ResourceValueDialog(key, culture, neutral, value);
    return dialog.ShowDialog() == DialogResult.OK ? dialog.Value : null;
  }

  /// <inheritdoc/>
  public void ShowError(string message) => MessageBox.Show(message, Caption, MessageBoxButtons.OK, MessageBoxIcon.Error);
}

/// <summary>Asks for a resource key: one text field, OK and Cancel.</summary>
internal sealed class ResourceKeyDialog : Form {
  private readonly TextBox _name;

  public ResourceKeyDialog(string title, string initial) {
    this.Text = title;
    this.ClientSize = new(380, 110);
    this.FormBorderStyle = FormBorderStyle.FixedDialog;
    this.StartPosition = FormStartPosition.CenterParent;
    _name = new() { Text = initial, Location = new(70, 16), Size = new(298, 24) };
    this.Controls.Add(new Label { Text = "&Name:", Location = new(12, 19), Size = new(56, 20) });
    this.Controls.Add(_name);

    var ok = new Button { Text = "OK", Location = new(202, 70), Size = new(80, 28), DialogResult = DialogResult.OK };
    var cancel = new Button { Text = "Cancel", Location = new(288, 70), Size = new(80, 28), DialogResult = DialogResult.Cancel };
    this.Controls.Add(ok);
    this.Controls.Add(cancel);
    this.AcceptButton = ok;
    this.CancelButton = cancel;
  }

  /// <summary>The name entered, trimmed.</summary>
  public string KeyName => _name.Text.Trim();
}

/// <summary>
/// The multi-line edit popup: the neutral value for reference on top, the value below with room for
/// line breaks (Enter is a new line; Ctrl+Enter or OK accepts).
/// </summary>
internal sealed class ResourceValueDialog : Form {
  private readonly TextBox _value;

  public ResourceValueDialog(string key, string culture, string? neutral, string value) {
    this.Text = culture.Length == 0 ? $"{key} (neutral)" : $"{key} ({culture})";
    this.ClientSize = new(520, 330);
    this.StartPosition = FormStartPosition.CenterParent;
    this.MinimumSize = new(360, 260);

    var top = 12;
    if (culture.Length > 0) {
      this.Controls.Add(new Label { Text = "Neutral:", Location = new(12, top), Size = new(496, 18), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right });
      this.Controls.Add(new TextBox {
        Text = neutral ?? "",
        Multiline = true,
        ReadOnly = true,
        Location = new(12, top + 20),
        Size = new(496, 70),
        Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
        ForeColor = SystemColors.GrayText,
      });
      top += 100;
    }

    this.Controls.Add(new Label { Text = culture.Length == 0 ? "&Value:" : $"&Value ({culture}):", Location = new(12, top), Size = new(496, 18) });
    _value = new() {
      Text = value,
      Multiline = true,
      AcceptsReturn = true,
      Location = new(12, top + 20),
      Size = new(496, 330 - top - 20 - 52),
      Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
    };
    this.Controls.Add(_value);

    var ok = new Button { Text = "OK", Location = new(342, 292), Size = new(80, 28), DialogResult = DialogResult.OK, Anchor = AnchorStyles.Bottom | AnchorStyles.Right };
    var cancel = new Button { Text = "Cancel", Location = new(428, 292), Size = new(80, 28), DialogResult = DialogResult.Cancel, Anchor = AnchorStyles.Bottom | AnchorStyles.Right };
    this.Controls.Add(ok);
    this.Controls.Add(cancel);
    this.CancelButton = cancel;
  }

  /// <summary>The edited value.</summary>
  public string Value => _value.Text;
}
