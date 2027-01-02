using System.Drawing;
using System.Globalization;
using Hawkynt.NativeForms.Design;

namespace Hawkynt.NativeForms.Designer;

/// <summary>What the migration report window asks of its host.</summary>
internal interface IMigrationReportPrompts {
  /// <summary>Opens a code file at a line.</summary>
  void OpenCode(string file, int line);

  /// <summary>Tells the user something went wrong.</summary>
  void ShowError(string message);
}

/// <summary>Navigate to the converted code. Never shell-execute a path supplied in a report.</summary>
internal sealed class MigrationReportDialogs(DesignerWindow? owner = null, IReadOnlyList<string>? forms = null) : IMigrationReportPrompts {
  /// <inheritdoc/>
  public void OpenCode(string file, int line) {
    try {
      var source = File.ReadAllText(file);
      var offset = 0;
      for (var n = 1; n < line && source.IndexOf('\n', offset) is >= 0 and var end; ++n)
        offset = end + 1;
      if (owner is not null) {
        if (owner.ShowCode(file, offset) is not null)
          return;
        var designer = forms?.FirstOrDefault(f => f == file || f[..^".Designer.cs".Length] + ".cs" == file);
        if (designer is not null) {
          if (owner.Open(designer))
            owner.ShowCode(file, offset);
          return;
        }
      }

      var editor = new CodeTextBox { ReadOnly = true, Dock = DockStyle.Fill, Text = CodeDocument.ToEditor(source) };
      var viewer = new Form { Text = file, ClientSize = new(960, 600), StartPosition = FormStartPosition.CenterScreen };
      viewer.Controls.Add(editor);
      viewer.Load += (_, _) => {
        editor.Select(CodeDocument.ToEditorOffset(source, offset), 0);
        editor.ScrollToCaret();
        editor.Focus();
      };
      viewer.Show();
    } catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException or PlatformNotSupportedException) {
      this.ShowError($"{Path.GetFileName(file)} could not be opened: {e.Message}");
    }
  }

  /// <inheritdoc/>
  public void ShowError(string message) => MessageBox.Show(message, MigrationReportWindow.AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
}

/// <summary>
/// A WinForms migration report (#236) as a grid: file, line, item, outcome and detail, the entries that need
/// attention first, filtered by outcome; double-click or Enter opens the file at the line
/// (<c>nativeforms-designer report &lt;report.json&gt;</c>).
/// </summary>
internal sealed class MigrationReportWindow : Form {
  /// <summary>The window's name.</summary>
  public const string AppName = "NativeForms Migration Report";

  private static readonly Color _AttentionBack = Color.FromArgb(0xFD, 0xE2, 0xE1);
  private static readonly Color _FallbackBack = Color.FromArgb(0xFF, 0xF1, 0xC6);
  private static readonly Color _AdjustedBack = Color.FromArgb(0xDE, 0xEC, 0xF9);
  private static readonly Color _SeverityText = Color.FromArgb(0x24, 0x24, 0x24);

  private readonly IMigrationReportPrompts _prompts;
  private readonly ComboBox _show = new() { DropDownStyle = ComboBoxStyle.DropDownList, Size = new(200, 24) };
  private readonly ToolStripStatusLabel _summary = new() { Spring = true };

  /// <summary>Shows a report whose file paths are relative to a folder.</summary>
  /// <param name="prompts">How the window opens code and reports errors.</param>
  /// <param name="report">The report.</param>
  /// <param name="folder">The folder the report's relative paths start from (the report file's folder).</param>
  public MigrationReportWindow(IMigrationReportPrompts prompts, MigrationReport report, string folder) {
    ArgumentNullException.ThrowIfNull(prompts);
    ArgumentNullException.ThrowIfNull(report);
    ArgumentNullException.ThrowIfNull(folder);
    _prompts = prompts;
    this.Report = report;
    this.Folder = folder;
    this.Text = AppName;
    this.ClientSize = new(1100, 640);
    this.StartPosition = FormStartPosition.CenterScreen;

    this.Grid = new() {
      Dock = DockStyle.Fill,
      ReadOnly = true,
      ShowRowHeaders = false,
      AllowUserToAddRows = false,
      SelectionMode = DataGridViewSelectionMode.FullRowSelect,
      RowHeight = 24,
      AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells,
      AllowUserToResizeColumns = true,
    };
    this.Grid.Columns.Add(new DataGridViewColumn("File", static o => ((MigrationItem)o!).File) { Width = 200, SortMode = DataGridViewColumnSortMode.Automatic });
    this.Grid.Columns.Add(new DataGridViewColumn("Line", static o => ((MigrationItem)o!).Line) {
      Width = 56,
      SortMode = DataGridViewColumnSortMode.Automatic,
      DisplayTextSelector = static o => ((MigrationItem)o!).Line is > 0 and var line ? line.ToString(CultureInfo.InvariantCulture) : "",
    });
    this.Grid.Columns.Add(new DataGridViewColumn("Item", static o => ((MigrationItem)o!).Item) {
      Width = 220,
      SortMode = DataGridViewColumnSortMode.Automatic,
      TooltipSelector = static o => ((MigrationItem)o!).Original,
    });
    this.Grid.Columns.Add(new DataGridViewColumn("Outcome", static o => ((MigrationItem)o!).Outcome) {
      Width = 120,
      SortMode = DataGridViewColumnSortMode.Automatic,
      DisplayTextSelector = static o => MigrationReport.Label(((MigrationItem)o!).Outcome),
      CellStyleSelector = static o => Style(((MigrationItem)o!).Outcome),
    });
    this.Grid.Columns.Add(new DataGridViewColumn("Detail", static o => Detail((MigrationItem)o!)) {
      Width = 500,
      WrapText = true,
      TooltipSelector = static o => Detail((MigrationItem)o!),
    });
    this.Grid.CellDoubleClick += (_, _) => this.OpenSelected();
    this.Grid.KeyDown += (_, e) => {
      if (e.KeyCode == Keys.Enter && this.OpenSelected())
        e.Handled = true;
    };

    _show.Items.AddRange(["Everything", "Needs attention", "Fallbacks", "Adjusted", "Mapped"]);
    _show.SelectedIndex = 0;
    _show.SelectedIndexChanged += (_, _) => this.Refill();

    var strip = new ToolStrip { Dock = DockStyle.Top };
    strip.Items.Add(new ToolStripControlHost(_show) { ToolTipText = "Which entries to show", HostWidth = 210 });
    var status = new StatusStrip { Dock = DockStyle.Bottom };
    status.Items.Add(_summary);

    this.Controls.Add(this.Grid);
    this.Controls.Add(strip);
    this.Controls.Add(status);
    this.Refill();
  }

  /// <summary>Opens a report file.</summary>
  /// <exception cref="FormatException">The file is not a migration report.</exception>
  /// <exception cref="IOException">The file cannot be read.</exception>
  public static MigrationReportWindow Open(IMigrationReportPrompts prompts, string path)
    => new(prompts, MigrationReport.FromJson(File.ReadAllText(path)), Path.GetDirectoryName(Path.GetFullPath(path))!);

  /// <summary>The report.</summary>
  public MigrationReport Report { get; }

  /// <summary>The folder relative paths start from.</summary>
  public string Folder { get; }

  /// <summary>The grid.</summary>
  public DataGridView Grid { get; }

  /// <summary>The status line: how many entries of each outcome.</summary>
  public string SummaryText => _summary.Text;

  /// <summary>The outcome shown, or <see langword="null"/> for everything.</summary>
  public MigrationOutcome? ShownOutcome {
    get => _show.SelectedIndex switch {
      1 => MigrationOutcome.NeedsAttention,
      2 => MigrationOutcome.Fallback,
      3 => MigrationOutcome.Adjusted,
      4 => MigrationOutcome.Mapped,
      _ => null,
    };
    set => _show.SelectedIndex = value switch {
      MigrationOutcome.NeedsAttention => 1,
      MigrationOutcome.Fallback => 2,
      MigrationOutcome.Adjusted => 3,
      MigrationOutcome.Mapped => 4,
      _ => 0,
    };
  }

  /// <summary>The entries the grid shows, top to bottom.</summary>
  public IReadOnlyList<MigrationItem> VisibleItems => [.. this.Grid.Items.Cast<MigrationItem>()];

  /// <summary>Opens the selected entry's file at its line.</summary>
  /// <returns>Whether a file was opened.</returns>
  public bool OpenSelected() {
    if (this.Grid.SelectedItem is not MigrationItem item || item.File.Length == 0)
      return false;

    var (file, line) = (item.File, item.Line);
    string path;
    try {
      path = Path.GetFullPath(file, Path.GetFullPath(this.Folder));
      // The import replaced a file in another language (a .vb file, #620): open where its code went.
      if (!File.Exists(path) && item.ConvertedTo is { } converted && converted.LastIndexOf(':') is var colon and > 0
          && int.TryParse(converted.AsSpan(colon + 1), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var convertedLine)) {
        (file, line) = (converted[..colon], convertedLine);
        path = Path.GetFullPath(file, Path.GetFullPath(this.Folder));
      }
    } catch (Exception e) when (e is ArgumentException or IOException or NotSupportedException) {
      _prompts.ShowError(e.Message);
      return false;
    }
    if (!File.Exists(path)) {
      _prompts.ShowError($"{file} is not in {this.Folder}.");
      return false;
    }

    _prompts.OpenCode(path, Math.Max(1, line));
    return true;
  }

  private void Refill() {
    var shown = this.ShownOutcome;
    var items = this.Report.Items.Where(i => shown is null || i.Outcome == shown)
      .OrderByDescending(i => i.Outcome).ThenBy(i => i.File, StringComparer.Ordinal).ThenBy(i => i.Line).ToList();
    this.Grid.Items.Clear();
    this.Grid.Items.AddRange(items);
    _summary.Text = string.Create(CultureInfo.InvariantCulture,
      $"{this.Report.Count(MigrationOutcome.NeedsAttention)} need attention, {this.Report.Count(MigrationOutcome.Fallback)} fallbacks, {this.Report.Count(MigrationOutcome.Adjusted)} adjusted, {this.Report.Count(MigrationOutcome.Mapped)} mapped");
  }

  private static string Detail(MigrationItem item) => item.FullDetail;

  private static DataGridViewCellStyle Style(MigrationOutcome outcome) => outcome switch {
    MigrationOutcome.NeedsAttention => new(_SeverityText, _AttentionBack),
    MigrationOutcome.Fallback => new(_SeverityText, _FallbackBack),
    MigrationOutcome.Adjusted => new(_SeverityText, _AdjustedBack),
    _ => default,
  };
}
