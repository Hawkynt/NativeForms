using System.Drawing;
using Hawkynt.NativeForms.Design;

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

  /// <summary>Asks for a CSV or XLIFF file to import.</summary>
  /// <returns>The file, or <see langword="null"/> when cancelled.</returns>
  string? AskImportFile();

  /// <summary>Asks where to export to.</summary>
  /// <param name="format">The format.</param>
  /// <param name="suggested">The suggested path.</param>
  /// <returns>The file, or <see langword="null"/> when cancelled.</returns>
  string? AskExportFile(ResourceExchangeFormat format, string suggested);

  /// <summary>Shows an import's diff preview and asks whether to apply it.</summary>
  ImportDecision AskApplyImport(string fileName, ResourceImportPlan plan);

  /// <summary>Asks for files to add or to replace a value with.</summary>
  /// <param name="title">What the files are for.</param>
  /// <param name="multiple">Whether several may be picked.</param>
  /// <returns>The files, or <see langword="null"/> when cancelled.</returns>
  IReadOnlyList<string>? AskFiles(string title, bool multiple);

  /// <summary>Asks where to save a value to.</summary>
  /// <param name="title">What is saved.</param>
  /// <param name="suggested">The suggested path.</param>
  /// <returns>The file, or <see langword="null"/> when cancelled.</returns>
  string? AskSaveFile(string title, string suggested);

  /// <summary>Shows a folder in the platform's file manager.</summary>
  void OpenFolder(string folder);

  /// <summary>Lists the uses of a key in code (Find usages) and lets the user pick one to open.</summary>
  /// <returns>The use to open, or <see langword="null"/> when none is picked.</returns>
  ResourceKeyUsage? ShowUsages(string key, IReadOnlyList<ResourceKeyUsage> usages);

  /// <summary>Opens a code file in the code editor the platform has for it.</summary>
  void OpenCode(string file, int line);

  /// <summary>Tells the user something went wrong.</summary>
  void ShowError(string message);
}

/// <summary>The answer to an import's diff preview.</summary>
internal enum ImportDecision {
  /// <summary>Change nothing.</summary>
  Cancel,

  /// <summary>Apply the added and changed values; leave unknown keys out.</summary>
  Apply,

  /// <summary>Apply, and add the unknown keys too.</summary>
  ApplyWithUnknownKeys,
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
  public string? AskImportFile() {
    var dialog = new OpenFileDialog {
      Title = "Import translations",
      Filter = "Translations (*.csv;*.xlf;*.xliff)|*.csv;*.xlf;*.xliff|All files (*.*)|*.*",
    };
    return dialog.ShowDialog() == DialogResult.OK ? dialog.FileName : null;
  }

  /// <inheritdoc/>
  public string? AskExportFile(ResourceExchangeFormat format, string suggested) {
    var dialog = new SaveFileDialog {
      Title = "Export translations",
      Filter = format == ResourceExchangeFormat.Csv ? "CSV (*.csv)|*.csv|All files (*.*)|*.*" : "XLIFF (*.xlf)|*.xlf|All files (*.*)|*.*",
      FileName = Path.GetFileName(suggested),
      InitialDirectory = Path.GetDirectoryName(suggested) ?? "",
    };
    return dialog.ShowDialog() == DialogResult.OK ? dialog.FileName : null;
  }

  /// <inheritdoc/>
  public ImportDecision AskApplyImport(string fileName, ResourceImportPlan plan) {
    var dialog = new ResourceImportDialog(fileName, plan);
    return dialog.ShowDialog() == DialogResult.OK ? dialog.Decision : ImportDecision.Cancel;
  }

  /// <inheritdoc/>
  public IReadOnlyList<string>? AskFiles(string title, bool multiple) {
    var dialog = new OpenFileDialog {
      Title = title,
      Multiselect = multiple,
      Filter = "Images and icons (*.png;*.jpg;*.jpeg;*.gif;*.bmp;*.ico)|*.png;*.jpg;*.jpeg;*.gif;*.bmp;*.ico|Text files (*.txt)|*.txt|All files (*.*)|*.*",
    };
    return dialog.ShowDialog() == DialogResult.OK ? (multiple ? dialog.FileNames : [dialog.FileName]) : null;
  }

  /// <inheritdoc/>
  public string? AskSaveFile(string title, string suggested) {
    var dialog = new SaveFileDialog {
      Title = title,
      FileName = Path.GetFileName(suggested),
      InitialDirectory = Path.GetDirectoryName(suggested) ?? "",
      Filter = "All files (*.*)|*.*",
    };
    return dialog.ShowDialog() == DialogResult.OK ? dialog.FileName : null;
  }

  /// <inheritdoc/>
  public void OpenFolder(string folder) {
    try {
      using var _ = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(folder) { UseShellExecute = true });
    } catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException or PlatformNotSupportedException) {
      this.ShowError($"The folder could not be opened: {e.Message}");
    }
  }

  /// <inheritdoc/>
  public ResourceKeyUsage? ShowUsages(string key, IReadOnlyList<ResourceKeyUsage> usages) {
    var dialog = new ResourceUsagesDialog(key, usages);
    return dialog.ShowDialog() == DialogResult.OK ? dialog.Selected : null;
  }

  /// <inheritdoc/>
  public void OpenCode(string file, int line) {
    try {
      using var _ = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(file) { UseShellExecute = true });
    } catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException or PlatformNotSupportedException) {
      this.ShowError($"{Path.GetFileName(file)} could not be opened: {e.Message}");
    }
  }

  /// <inheritdoc/>
  public void ShowError(string message) => MessageBox.Show(message, Caption, MessageBoxButtons.OK, MessageBoxIcon.Error);
}

/// <summary>
/// Find usages: every use of a key in the project's code, one row each (file, line, how it is used, the
/// line itself); double-click or Open opens the file.
/// </summary>
internal sealed class ResourceUsagesDialog : Form {
  private readonly DataGridView _grid;

  public ResourceUsagesDialog(string key, IReadOnlyList<ResourceKeyUsage> usages) {
    this.Text = usages.Count == 1 ? $"1 use of {key}" : $"{usages.Count} uses of {key}";
    this.ClientSize = new(760, 360);
    this.StartPosition = FormStartPosition.CenterParent;
    this.MinimumSize = new(420, 220);

    _grid = new() {
      Location = new(12, 12),
      Size = new(736, 296),
      Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
      ReadOnly = true,
      ShowRowHeaders = false,
      AllowUserToAddRows = false,
      SelectionMode = DataGridViewSelectionMode.FullRowSelect,
      RowHeight = 22,
    };
    _grid.Columns.Add(new DataGridViewColumn("File", static o => Path.GetFileName(((ResourceKeyUsage)o!).File)) {
      Width = 180,
      SortMode = DataGridViewColumnSortMode.Automatic,
      TooltipSelector = static o => ((ResourceKeyUsage)o!).File,
    });
    _grid.Columns.Add(new DataGridViewColumn("Line", static o => ((ResourceKeyUsage)o!).Line.ToString(System.Globalization.CultureInfo.InvariantCulture)) { Width = 56 });
    _grid.Columns.Add(new DataGridViewColumn("Use", static o => ((ResourceKeyUsage)o!).Kind switch {
      ResourceKeyUsageKind.Accessor => "accessor",
      ResourceKeyUsageKind.KeyConstant => "key constant",
      _ => "lookup",
    }) { Width = 100, CellStyleSelector = static _ => new(SystemColors.GrayText, null) });
    _grid.Columns.Add(new DataGridViewColumn("Code", static o => ((ResourceKeyUsage)o!).LineText) { Width = 396 });
    _grid.Items.AddRange(usages);
    _grid.CellDoubleClick += (_, _) => {
      if (this.Selected is not null)
        this.DialogResult = DialogResult.OK;
    };
    this.Controls.Add(_grid);

    var open = new Button { Text = "Open", Location = new(582, 320), Size = new(80, 28), DialogResult = DialogResult.OK, Anchor = AnchorStyles.Bottom | AnchorStyles.Right, Enabled = usages.Count > 0 };
    var close = new Button { Text = "Close", Location = new(668, 320), Size = new(80, 28), DialogResult = DialogResult.Cancel, Anchor = AnchorStyles.Bottom | AnchorStyles.Right };
    this.Controls.Add(open);
    this.Controls.Add(close);
    this.AcceptButton = open;
    this.CancelButton = close;
  }

  /// <summary>The use picked, or <see langword="null"/>.</summary>
  public ResourceKeyUsage? Selected => _grid.SelectedItem as ResourceKeyUsage;
}

/// <summary>
/// An import's diff preview: every added, changed and unknown value in a grid (what, key, language,
/// now, imported), the reader's warnings, and whether to add the unknown keys.
/// </summary>
internal sealed class ResourceImportDialog : Form {
  private readonly CheckBox _addUnknown;

  public ResourceImportDialog(string fileName, ResourceImportPlan plan) {
    this.Text = "Import " + Path.GetFileName(fileName);
    this.ClientSize = new(760, 460);
    this.StartPosition = FormStartPosition.CenterParent;
    this.MinimumSize = new(480, 300);

    var added = plan.Changes.Count(c => c.Kind == ResourceImportChangeKind.Added);
    var changed = plan.Changes.Count(c => c.Kind == ResourceImportChangeKind.Changed);
    var unknown = plan.UnknownKeys.Count;
    var summary = $"{added} added, {changed} changed, {unknown} unknown {(unknown == 1 ? "key" : "keys")}";
    if (plan.NewCultures.Count > 0)
      summary += "; new languages: " + string.Join(", ", plan.NewCultures);
    if (plan.Warnings.Count > 0)
      summary += "; " + string.Join(" ", plan.Warnings.Take(3));

    this.Controls.Add(new Label { Text = summary, Location = new(12, 12), Size = new(736, 36), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right });
    var grid = new DataGridView {
      Location = new(12, 52),
      Size = new(736, 340),
      Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
      ReadOnly = true,
      ShowRowHeaders = false,
      AllowUserToAddRows = false,
      SelectionMode = DataGridViewSelectionMode.FullRowSelect,
      RowHeight = 22,
    };
    grid.Columns.Add(new DataGridViewColumn("", static o => ((ResourceImportChange)o!).Kind switch {
      ResourceImportChangeKind.Added => "added",
      ResourceImportChangeKind.Changed => "changed",
      _ => "unknown key",
    }) {
      Width = 90,
      CellStyleSelector = static o => ((ResourceImportChange)o!).Kind == ResourceImportChangeKind.UnknownKey ? new(Color.FromArgb(0xB2, 0x6B, 0x00), null) : default,
    });
    grid.Columns.Add(new DataGridViewColumn("Key", static o => ((ResourceImportChange)o!).Key) { Width = 180, SortMode = DataGridViewColumnSortMode.Automatic });
    grid.Columns.Add(new DataGridViewColumn("Language", static o => ((ResourceImportChange)o!).Culture is { Length: > 0 } c ? c : "neutral") { Width = 80, SortMode = DataGridViewColumnSortMode.Automatic });
    grid.Columns.Add(new DataGridViewColumn("Now", static o => ((ResourceImportChange)o!).OldValue ?? "") { Width = 180, CellStyleSelector = static _ => new(SystemColors.GrayText, null) });
    grid.Columns.Add(new DataGridViewColumn("Imported", static o => ((ResourceImportChange)o!).NewValue) { Width = 200 });
    grid.Items.AddRange(plan.Changes);
    this.Controls.Add(grid);

    _addUnknown = new() {
      Text = unknown == 0 ? "No unknown keys" : $"&Add the {unknown} unknown {(unknown == 1 ? "key" : "keys")}",
      Enabled = unknown > 0,
      Location = new(12, 404),
      Size = new(400, 24),
      Anchor = AnchorStyles.Bottom | AnchorStyles.Left,
    };
    this.Controls.Add(_addUnknown);

    var ok = new Button { Text = "Apply", Location = new(582, 420), Size = new(80, 28), DialogResult = DialogResult.OK, Anchor = AnchorStyles.Bottom | AnchorStyles.Right, Enabled = !plan.IsEmpty || unknown > 0 };
    var cancel = new Button { Text = "Cancel", Location = new(668, 420), Size = new(80, 28), DialogResult = DialogResult.Cancel, Anchor = AnchorStyles.Bottom | AnchorStyles.Right };
    this.Controls.Add(ok);
    this.Controls.Add(cancel);
    this.AcceptButton = ok;
    this.CancelButton = cancel;
  }

  /// <summary>Apply, with or without the unknown keys.</summary>
  public ImportDecision Decision => _addUnknown.Checked ? ImportDecision.ApplyWithUnknownKeys : ImportDecision.Apply;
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
