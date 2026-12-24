namespace Hawkynt.NativeForms.Designer;

internal sealed partial class DesignerWindow {
  private void ImportProject() => this.ImportProject("");

  private bool ImportProject(string source) {
    var wizard = new ImportWizard(this) { SourcePath = source };
    if (wizard.ShowDialog(this) != DialogResult.OK || wizard.Result is not { } result)
      return false;
    this.OpenMigration(result).Show();
    return true;
  }

  internal MigrationReportWindow OpenMigration(MigrationResult result) {
    var project = result.Project;
    if (project.Forms.FirstOrDefault() is { } first)
      this.Open(first);
    var report = new MigrationReportWindow(new MigrationReportDialogs(this, project.Forms), project.Report, Path.GetDirectoryName(project.EntryPoint)!);
    report.Text += result.Built switch {
      true => " — Build succeeded",
      false => " — Build failed",
      null when project.AlreadyImported => " — Already imported",
      _ => " — Build skipped",
    };
    return report;
  }
}

/// <summary>File &gt; Import project. The default destination is a separate, editable copy.</summary>
internal sealed class ImportWizard : Form {
  internal static bool Accepts(string file)
    => Path.GetExtension(file).ToLowerInvariant() is ".csproj" or ".vbproj" or ".sln" or ".slnx" or ".xaml" or ".aspx" or ".ascx";

  private readonly TextBox _source = new() { Bounds = new(18, 42, 480, 28) };
  private readonly TextBox _output = new() { Bounds = new(18, 111, 480, 28) };
  private readonly Button _browse = new() { Bounds = new(508, 42, 114, 28), Text = "Browse…" };
  private readonly Button _choose = new() { Bounds = new(508, 111, 114, 28), Text = "Browse…" };
  private readonly CheckBox _inPlace = new() { Bounds = new(18, 156, 604, 26), Text = "Update the original folder in place after making a backup" };
  private readonly CheckBox _build = new() { Bounds = new(18, 189, 604, 26), Text = "Build after import (runs project build steps, trusted projects only)", Checked = true };
  private readonly ProgressBar _progress = new() { Bounds = new(18, 230, 604, 8) };
  private readonly Label _status = new() { Bounds = new(18, 248, 604, 50), Text = "The original files will stay in their current folder." };
  private readonly Button _start = new() { Bounds = new(404, 310, 106, 32), Text = "Import" };
  private readonly Button _cancel = new() { Bounds = new(518, 310, 104, 32), Text = "Cancel" };
  private CancellationTokenSource? _stop;

  internal ImportWizard(DesignerWindow owner) {
    this.Text = "Import project";
    this.ClientSize = new(640, 360);
    this.FormBorderStyle = FormBorderStyle.FixedDialog;
    this.StartPosition = FormStartPosition.CenterParent;
    this.Controls.AddRange(
      new Label { Bounds = new(18, 16, 604, 22), Text = "WinForms, WebForms, WPF, WinUI or MAUI project, solution or view" }, _source, _browse,
      new Label { Bounds = new(18, 85, 604, 22), Text = "New or empty folder (leave blank to create a .NativeForms copy)" },
      _output, _choose, _inPlace, _build, _progress, _status, _start, _cancel);
    this.AcceptButton = _start;
    this.CancelButton = _cancel;
    _browse.Click += (_, _) => {
      var dialog = new OpenFileDialog {
        Title = "Import project or solution",
        Filter = "Projects, solutions and views|*.csproj;*.vbproj;*.sln;*.slnx;*.xaml;*.aspx;*.ascx|All files|*.*",
        InitialDirectory = Path.GetDirectoryName(owner.Session?.Paths.DesignerFile) ?? "",
      };
      if (dialog.ShowDialog() == DialogResult.OK)
        this.SourcePath = dialog.FileName;
    };
    _choose.Click += (_, _) => {
      var dialog = new FolderBrowserDialog { Title = "Select an empty folder", SelectedPath = _output.Text };
      if (dialog.ShowDialog() == DialogResult.OK)
        this.OutputDirectory = dialog.SelectedPath;
    };
    _inPlace.CheckedChanged += (_, _) => {
      this.UpdateButtons();
      _status.Text = _inPlace.Checked ? "The backup will be next to the original folder." : "Import will create a separate copy.";
    };
    _start.Click += async (_, _) => {
      if (!this.Busy && await this.ImportAsync() is not null)
        this.DialogResult = DialogResult.OK;
    };
    _cancel.Click += (_, _) => {
      if (_stop is null)
        this.DialogResult = DialogResult.Cancel;
      else
        this.CancelImport();
    };
    this.FormClosing += (_, e) => {
      if (this.Busy) {
        e.Cancel = true;
        this.CancelImport();
      }
    };
  }

  internal string SourcePath { get => _source.Text.Trim(); set => _source.Text = value; }
  internal string OutputDirectory { get => _output.Text.Trim(); set => _output.Text = value; }
  internal bool Build { get => _build.Checked; set => _build.Checked = value; }
  internal bool Busy => _stop is not null;
  internal string StatusText => _status.Text;
  internal MigrationResult? Result { get; private set; }

  private void UpdateButtons() {
    _start.Enabled = _browse.Enabled = _source.Enabled = _inPlace.Enabled = _build.Enabled = !this.Busy;
    _output.Enabled = _choose.Enabled = !this.Busy && !_inPlace.Checked;
    _progress.Style = this.Busy ? ProgressBarStyle.Marquee : ProgressBarStyle.Blocks;
  }

  internal void CancelImport() {
    if (_stop is null)
      return;
    _status.Text = "Cancelling…";
    _stop.Cancel();
  }

  internal async Task<MigrationResult?> ImportAsync() {
    if (this.Busy)
      return null;
    this.Result = null;
    if (this.SourcePath.Length == 0) {
      _status.Text = "Choose a project or solution to import.";
      _source.Focus();
      return null;
    }

    var request = new ImportRequest(this.SourcePath, _inPlace.Checked || this.OutputDirectory.Length == 0 ? null : this.OutputDirectory,
      _inPlace.Checked, Build: this.Build);
    using var stop = new CancellationTokenSource();
    _stop = stop;
    this.UpdateButtons();
    _progress.Value = 0;
    _status.Text = "Preparing the conversion…";
    var progress = new Progress<string>(message => {
      if (_stop == stop && !stop.IsCancellationRequested)
        _status.Text = message;
    });
    try {
      this.Result = await ProjectMigration.RunAsync(request, progress, stop.Token);
      _status.Text = this.Result.ReportPath;
      _progress.Value = 100;
      return this.Result;
    } catch (OperationCanceledException) when (stop.IsCancellationRequested) {
      _status.Text = "Import cancelled.";
    } catch (Exception e) {
      _status.Text = e.Message;
    } finally {
      _stop = null;
      this.UpdateButtons();
    }
    return null;
  }
}
