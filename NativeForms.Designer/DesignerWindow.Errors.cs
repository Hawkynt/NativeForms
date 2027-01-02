using System.Drawing;
using Hawkynt.NativeForms.Design;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Designer;

/// <summary>A rule, a designer parse failure or a diagnostic in an open editor.</summary>
internal sealed record ErrorRow(string Severity, string Code, string File, int? Line, string Message, object Tag, string Component = "");

internal sealed partial class DesignerWindow {
  private readonly Dictionary<string, IImage?> _severityIcons = [];
  private CodeDocument? _currentCode;

  public CheckBox CurrentErrorsOnly { get; } = new() { Text = "Current document", Size = new(165, 24) };
  public ComboBox ErrorSeverity { get; } = new() { DropDownStyle = ComboBoxStyle.DropDownList, Size = new(145, 24) };

  private void BuildErrorsPane() {
    this.ErrorSeverity.Items.AddRange(["All severities", "Errors", "Warnings", "Suggestions"]);
    this.ErrorSeverity.SelectedIndex = 0;
    this.ErrorSeverity.SelectedIndexChanged += (_, _) => this.RefreshErrorList();
    this.CurrentErrorsOnly.CheckedChanged += (_, _) => this.RefreshErrorList();
    var strip = new ToolStrip { Dock = DockStyle.Top };
    strip.Items.Add(new ToolStripControlHost(this.ErrorSeverity) { HostWidth = 150 });
    strip.Items.Add(new ToolStripControlHost(this.CurrentErrorsOnly) { HostWidth = 170 });
    _errorList.Columns.Add(new DataGridViewColumn("Severity", static o => ((ErrorRow)o!).Severity) {
      Width = 112, ImageSelector = o => this.SeverityIcon(((ErrorRow)o!).Severity),
    });
    _errorList.Columns.Add(new DataGridViewColumn("Code", static o => ((ErrorRow)o!).Code) { Width = 90 });
    _errorList.Columns.Add(new DataGridViewColumn("File", static o => ((ErrorRow)o!).File) { Width = 165 });
    _errorList.Columns.Add(new DataGridViewColumn("Line", static o => ((ErrorRow)o!).Line) { Width = 55 });
    _errorList.Columns.Add(new DataGridViewColumn("Message", static o => ((ErrorRow)o!).Message) {
      Width = 480, TooltipSelector = static o => ((ErrorRow)o!).Message,
    });
    _errorList.Columns.Add(new DataGridViewColumn("Component", static o => ((ErrorRow)o!).Component) { Width = 140 });
    _errorList.CellDoubleClick += (_, _) => {
      // GTK can deliver another button press to the grid before the double-click finishes.
      if (_errorList.IsHandleCreated)
        _errorList.BeginInvoke(() => this.OpenSelectedError());
      else
        this.OpenSelectedError();
    };
    _errorList.KeyDown += (_, e) => {
      if (e.KeyCode == Keys.Enter && this.OpenSelectedError())
        e.Handled = true;
    };
    _errorsPane.Controls.Add(_errorList);
    _errorsPane.Controls.Add(strip);
  }

  private IImage? SeverityIcon(string severity) {
    if (!_severityIcons.TryGetValue(severity, out var icon))
      _severityIcons[severity] = icon = severity switch {
        "Error" => ResourceEditorWindow.TintedIcon("Error", Color.Crimson),
        "Warning" => ResourceEditorWindow.TintedIcon("Warning", Color.DarkOrange),
        _ => ResourceEditorWindow.TintedIcon("Info", Color.DodgerBlue),
      };
    return icon;
  }

  private void UpdateErrorScope() {
    // Activating a tool pane keeps the last document as the filter target.
    var code = _codeDocuments.FirstOrDefault(d => d.Pane == _dock.ActiveContent);
    if (code is null && _dock.ActiveContent != _documentPane && _currentCode is not null && _codeDocuments.Contains(_currentCode))
      return;
    if (_currentCode == code)
      return;
    _currentCode = code;
    if (this.CurrentErrorsOnly.Checked)
      this.RefreshErrorList();
  }

  private IEnumerable<ErrorRow> Errors() {
    var codeOnly = this.CurrentErrorsOnly.Checked && _currentCode?.Kind == CodeDocumentKind.CodeBehind;
    if (!codeOnly && this.BrokenDesignerDocument is { Error: { } error } broken) {
      var offset = CodeDocument.ToEditorOffset(broken.FileText, error.Start);
      if (!_diagnostics.Any(d => d.Document == broken && d.Start == offset && d.Severity == "Error"))
        yield return new("Error", "CS", Path.GetFileName(broken.FilePath), broken.Editor.GetLineFromCharIndex(offset) + 1, error.Message, broken);
    }
    foreach (var item in _diagnostics) {
      if (this.CurrentErrorsOnly.Checked && item.Document.Kind != (_currentCode?.Kind ?? CodeDocumentKind.Designer))
        continue;
      yield return new(item.Severity, item.Code, Path.GetFileName(item.Document.FilePath), item.Line, item.Message, item);
    }
    if (!codeOnly && this.Rules is { } rules)
      foreach (var finding in rules.Findings)
        yield return new(finding.Severity.ToString(), finding.RuleId, Path.GetFileName(this.Session!.Paths.DesignerFile), null, finding.Message, finding, finding.Component);
  }

  private void RefreshErrorList() {
    var severity = this.ErrorSeverity.SelectedIndex switch { 1 => "Error", 2 => "Warning", 3 => "Suggestion", _ => null };
    var rows = this.Errors().Where(r => severity is null || r.Severity == severity).ToArray();
    _errorList.Items.Clear();
    _errorList.Items.AddRange(rows);
    _errorsPane.Title = rows.Length == 0 ? "Errors" : $"Errors ({rows.Length})";
  }

  public bool OpenSelectedError() {
    switch ((_errorList.SelectedItem as ErrorRow)?.Tag) {
      case DesignFinding finding:
        this.ViewDesigner();
        this.Surface?.Selection.Set(finding.Component);
        return true;
      case CodeDocument { Error: { } error } document:
        return this.ShowCode(document.FilePath, error.Start, error.Length) is not null;
      case CodeDiagnostic item when _codeDocuments.Contains(item.Document):
        // The compiler saw the LF editor buffer, not the on-disk CRLF offsets used by ShowCode.
        var editor = this.ShowDocument(item.Document.Kind)!.Editor;
        editor.Select(item.Start, item.Length);
        editor.ScrollToCaret();
        return true;
      default:
        return false;
    }
  }
}
