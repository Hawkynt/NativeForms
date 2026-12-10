using System.Drawing;

namespace Hawkynt.NativeForms.Designer;

/// <summary>File &gt; New: asks for the name, namespace, base type and folder of a new form.</summary>
internal sealed class NewFormDialog : Form {
  private readonly TextBox _name = new() { Text = "MainForm" };
  private readonly TextBox _namespace = new();
  private readonly ComboBox _base = new() { DropDownStyle = ComboBoxStyle.DropDownList };
  private readonly TextBox _folder = new();
  private readonly Label _error = new() { ForeColor = Color.Firebrick };

  public NewFormDialog(string folder, string namespaceName) {
    this.Text = "New form";
    this.ClientSize = new(440, 230);
    this.FormBorderStyle = FormBorderStyle.FixedDialog;
    this.StartPosition = FormStartPosition.CenterParent;
    _namespace.Text = namespaceName;
    _folder.Text = folder;
    foreach (var type in FormFiles.BaseTypes)
      _base.Items.Add(type);
    _base.SelectedItem = FormFiles.BaseTypes[0];

    var y = 12;
    foreach (var (caption, field) in new (string, Control)[] { ("&Name:", _name), ("Name&space:", _namespace), ("&Base type:", _base), ("&Folder:", _folder) }) {
      this.Controls.Add(new Label { Text = caption, Location = new(12, y + 3), Size = new(90, 20) });
      field.Location = new(110, y);
      field.Size = new(318, 24);
      this.Controls.Add(field);
      y += 34;
    }

    _error.Location = new(12, y);
    _error.Size = new(416, 20);
    this.Controls.Add(_error);

    var ok = new Button { Text = "OK", Location = new(262, 190), Size = new(80, 28) };
    var cancel = new Button { Text = "Cancel", Location = new(348, 190), Size = new(80, 28), DialogResult = DialogResult.Cancel };
    ok.Click += (_, _) => this.Accept();
    this.Controls.Add(ok);
    this.Controls.Add(cancel);
    this.AcceptButton = ok;
    this.CancelButton = cancel;
  }

  /// <summary>The answers, once OK closed the dialog.</summary>
  public NewFormRequest? Request { get; private set; }

  private void Accept() {
    var name = _name.Text.Trim();
    var ns = _namespace.Text.Trim();
    if (!FormFiles.IsTypeName(name)) {
      _error.Text = $"'{name}' is not a valid type name.";
      return;
    }

    if (!FormFiles.IsNamespace(ns)) {
      _error.Text = $"'{ns}' is not a valid namespace.";
      return;
    }

    this.Request = new(_folder.Text.Trim(), name, ns, _base.SelectedItem as string ?? "Form");
    this.DialogResult = DialogResult.OK;
  }
}
