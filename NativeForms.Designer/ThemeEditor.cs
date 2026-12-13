using System.Drawing;
using Hawkynt.NativeForms.ComponentModel;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Designer;

/// <summary>
/// A theme resource (<c>*.nftheme</c>) as a document tab: a <see cref="PropertyGrid"/> of its entries
/// grouped by area, with colour pickers and a contrast warning on every text/background pair below
/// 4.5:1, next to a sample board of every control of the catalog painted in the theme as it is edited.
/// An entry set back to its base theme's value is no override any more, so the file states only what
/// differs.
/// </summary>
internal sealed class ThemeEditor {
  /// <summary>The height of the header strip with the editor's buttons.</summary>
  public const int HeaderHeight = 36;

  /// <summary>The height of the contrast bar while it shows.</summary>
  public const int BarHeight = 52;

  /// <summary>The size of one cell of the sample board.</summary>
  public static readonly Size SampleCell = new(180, 96);

  private static readonly (string Name, string Category, Func<ThemeResource, Color?> Get, Action<ThemeResource, Color?> Set, Func<ITheme, Color> Effective)[] _Colors = [
    (nameof(ITheme.WindowBackground), "Surfaces", r => r.WindowBackground, (r, c) => r.WindowBackground = c, t => t.WindowBackground),
    (nameof(ITheme.ControlBackground), "Surfaces", r => r.ControlBackground, (r, c) => r.ControlBackground = c, t => t.ControlBackground),
    (nameof(ITheme.FieldBackground), "Surfaces", r => r.FieldBackground, (r, c) => r.FieldBackground = c, t => t.FieldBackground),
    (nameof(ITheme.HeaderBackground), "Surfaces", r => r.HeaderBackground, (r, c) => r.HeaderBackground = c, t => t.HeaderBackground),
    (nameof(ITheme.Border), "Lines", r => r.Border, (r, c) => r.Border = c, t => t.Border),
    (nameof(ITheme.GridLine), "Lines", r => r.GridLine, (r, c) => r.GridLine = c, t => t.GridLine),
    (nameof(ITheme.ControlText), "Text", r => r.ControlText, (r, c) => r.ControlText = c, t => t.ControlText),
    (nameof(ITheme.DisabledText), "Text", r => r.DisabledText, (r, c) => r.DisabledText = c, t => t.DisabledText),
    (nameof(ITheme.HeaderText), "Text", r => r.HeaderText, (r, c) => r.HeaderText = c, t => t.HeaderText),
    (nameof(ITheme.SelectionText), "Text", r => r.SelectionText, (r, c) => r.SelectionText = c, t => t.SelectionText),
    (nameof(ITheme.Accent), "Accent", r => r.Accent, (r, c) => r.Accent = c, t => t.Accent),
    (nameof(ITheme.SelectionBackground), "Accent", r => r.SelectionBackground, (r, c) => r.SelectionBackground = c, t => t.SelectionBackground),
  ];

  private static readonly (string Name, Func<ThemeResource, int?> Get, Action<ThemeResource, int?> Set, Func<ITheme, int> Effective, int Minimum, int Maximum)[] _Metrics = [
    (nameof(ITheme.RowHeight), r => r.RowHeight, (r, v) => r.RowHeight = v, t => t.RowHeight, 8, 96),
    (nameof(ITheme.ScrollBarSize), r => r.ScrollBarSize, (r, v) => r.ScrollBarSize = v, t => t.ScrollBarSize, 4, 48),
    (nameof(ITheme.ButtonCornerRadius), r => r.ButtonCornerRadius, (r, v) => r.ButtonCornerRadius = v, t => t.ButtonCornerRadius, 0, 24),
    (nameof(ITheme.CheckBoxSize), r => r.CheckBoxSize, (r, v) => r.CheckBoxSize = v, t => t.CheckBoxSize, 8, 48),
    (nameof(ITheme.DoubleClickTime), r => r.DoubleClickTime, (r, v) => r.DoubleClickTime = v, t => t.DoubleClickTime, 100, 2000),
  ];

  /// <summary>The everyday controls, which show the theme best, lead the sample board; the rest follow by name.</summary>
  private static readonly string[] _SampleFirst = [
    "Button", "CheckBox", "RadioButton", "TextBox", "ComboBox", "NumericUpDown", "DateTimePicker", "ProgressBar",
    "TrackBar", "ToggleSwitch", "ListBox", "CheckedListBox", "TreeView", "ListView", "DataGridView", "TabControl",
    "GroupBox", "LinkLabel", "Label",
  ];

  private readonly Func<ITheme> _system;
  private readonly Dictionary<string, PropertyGridRow> _rows = new(StringComparer.Ordinal);

  /// <summary>Opens a theme resource for editing.</summary>
  /// <param name="resource">The theme; the editor changes it in place.</param>
  /// <param name="filePath">Where it is saved, or <see langword="null"/> for a theme not saved yet.</param>
  /// <param name="catalog">The controls the sample board shows, one of each.</param>
  /// <param name="system">The desktop's theme, for a resource based on it and for Import.</param>
  public ThemeEditor(ThemeResource resource, string? filePath, DesignerCatalog catalog, Func<ITheme> system) {
    ArgumentNullException.ThrowIfNull(resource);
    ArgumentNullException.ThrowIfNull(catalog);
    ArgumentNullException.ThrowIfNull(system);
    this.Resource = resource;
    this.FilePath = filePath;
    _system = system;
    this.Theme = resource.CreateTheme(system());
    this.Pane = new(this.FileName) { AllowClose = true, ImageKey = "Theme" };

    this.Grid = new() { Dock = DockStyle.Fill, AccessibleName = "Theme entries" };
    this.Board = new() { Dock = DockStyle.Fill, AutoScroll = true, AccessibleName = "Sample board" };
    this.Bar = new() { Dock = DockStyle.Top, Height = BarHeight, ShowCloseButton = false };
    this.ImportButton = new() { Text = "Import from system", Bounds = new(6, 5, 190, 26) };
    this.ImportButton.Click += (_, _) => this.ImportSystemTheme();
    this.SaveButton = new() { Text = "Save", Bounds = new(202, 5, 90, 26) };
    this.SaveButton.Click += (_, _) => this.SaveRequested?.Invoke(this, EventArgs.Empty);

    var header = new Panel { Dock = DockStyle.Top, Height = HeaderHeight };
    header.Controls.Add(this.ImportButton);
    header.Controls.Add(this.SaveButton);
    this.Grid.Dock = DockStyle.Left;
    this.Grid.Width = 320;
    this.Pane.Controls.Add(this.Board);
    this.Pane.Controls.Add(this.Grid);
    this.Pane.Controls.Add(this.Bar);
    this.Pane.Controls.Add(header);

    this.FillGrid();
    this.FillBoard(catalog);
    this.Refresh();
  }

  /// <summary>The theme being edited.</summary>
  public ThemeResource Resource { get; private set; }

  /// <summary>Where the theme is saved, or <see langword="null"/> before its first save.</summary>
  public string? FilePath { get; private set; }

  /// <summary>The tab's file name: the file's, or the theme's name with the extension before the first save.</summary>
  public string FileName => this.FilePath is { } path ? Path.GetFileName(path) : (this.Resource.Name ?? "New theme") + ThemeResource.FileExtension;

  /// <summary>The theme as it is now, built over its base.</summary>
  public ITheme Theme { get; private set; }

  /// <summary>Whether it changed since it was opened or saved.</summary>
  public bool IsDirty { get; private set; }

  /// <summary>The text/background pairs below 4.5:1.</summary>
  public IReadOnlyList<ContrastIssue> ContrastIssues { get; private set; } = [];

  /// <summary>The tab in the document well.</summary>
  public DockContent Pane { get; }

  /// <summary>The entries.</summary>
  public PropertyGrid Grid { get; }

  /// <summary>One sample of every control of the catalog, painted in <see cref="Theme"/>.</summary>
  public FlowLayoutPanel Board { get; }

  /// <summary>The contrast warning over the editor.</summary>
  public InfoBar Bar { get; }

  /// <summary>Replaces the entries by the desktop's theme.</summary>
  public Button ImportButton { get; }

  /// <summary>Saves the theme (the window asks where before the first save).</summary>
  public Button SaveButton { get; }

  /// <summary>Raised after every change of the theme.</summary>
  public event EventHandler? Changed;

  /// <summary>Raised when the Save button is clicked.</summary>
  public event EventHandler? SaveRequested;

  /// <summary>A row of the grid by its entry name (<c>Accent</c>, <c>RowHeight</c>, <c>Name</c>…).</summary>
  public PropertyGridRow Row(string name) => _rows[name];

  /// <summary>Sets a colour entry, as its row does; the base theme's own colour clears the override.</summary>
  public void SetColor(string name, Color color) {
    var entry = Array.Find(_Colors, e => e.Name == name);
    if (entry.Name is null)
      throw new ArgumentException("No such colour entry: " + name, nameof(name));

    var basis = ThemeResource.BaseTheme(this.Resource.BasedOn, _system());
    entry.Set(this.Resource, entry.Effective(basis).ToArgb() == color.ToArgb() ? null : Color.FromArgb(255, color));
    this.OnChanged();
  }

  /// <summary>Replaces every entry by the desktop's current theme, keeping the name.</summary>
  public void ImportSystemTheme() {
    var name = this.Resource.Name;
    this.Resource = ThemeResource.FromTheme(_system(), this.Resource.BasedOn == ThemeBase.System ? ThemeBase.Light : this.Resource.BasedOn);
    this.Resource.Name = name;
    this.OnChanged();
  }

  /// <summary>Writes the theme to a file and edits that file from now on.</summary>
  public void Save(string path) {
    ArgumentNullException.ThrowIfNull(path);
    using (var stream = File.Create(path))
      this.Resource.Save(stream);

    this.FilePath = Path.GetFullPath(path);
    this.IsDirty = false;
    this.ShowTitle();
  }

  private void FillGrid() {
    var grid = this.Grid;
    _rows["Name"] = grid.AddRow("Name", () => this.Resource.Name ?? "", v => {
      this.Resource.Name = v.Length == 0 ? null : v;
      this.OnChanged();
    }, "Theme", "The theme's name, as a theme switcher shows it");
    _rows["BasedOn"] = grid.AddEnumRow("BasedOn", () => this.Resource.BasedOn, v => {
      this.Resource.BasedOn = v;
      this.OnChanged();
    }, "Theme", "The theme this one starts from; it states only what differs");

    foreach (var entry in _Colors) {
      var (name, category, get, _, effective) = entry;
      _rows[name] = grid.AddRow(name, () => effective(this.Theme), v => this.SetColor(name, v), category,
        $"{name}{(get(this.Resource) is null ? "" : " (set by this theme)")}");
    }

    _rows["FontFamily"] = grid.AddRow("FontFamily", () => this.Theme.DefaultFont.Family, v => this.SetFont(v, this.Theme.DefaultFont.SizeInPoints), "Font", "The default font's family");
    _rows["FontSize"] = grid.AddRow("FontSize", () => (double)this.Theme.DefaultFont.SizeInPoints, v => this.SetFont(this.Theme.DefaultFont.Family, (float)v), "Font", "The default font's size in points", 6, 36);

    foreach (var (name, _, set, effective, minimum, maximum) in _Metrics)
      _rows[name] = grid.AddRow(name, () => effective(this.Theme), v => {
        var basis = ThemeResource.BaseTheme(this.Resource.BasedOn, _system());
        set(this.Resource, effective(basis) == v ? null : v);
        this.OnChanged();
      }, "Metrics", null, minimum, maximum);
  }

  private void SetFont(string family, float size) {
    var basis = ThemeResource.BaseTheme(this.Resource.BasedOn, _system()).DefaultFont;
    var font = new Font(family, size);
    this.Resource.DefaultFont = font.Family == basis.Family && Math.Abs(font.SizeInPoints - basis.SizeInPoints) < 0.01 ? null : font;
    this.OnChanged();
  }

  /// <summary>One sample of every control of the catalog, captioned with its type, in a fixed-size cell.</summary>
  private void FillBoard(DesignerCatalog catalog) {
    var order = catalog.Toolbox.OrderBy(t => Array.IndexOf(_SampleFirst, t.Name) is var i and >= 0 ? i : _SampleFirst.Length).ThenBy(t => t.Name, StringComparer.Ordinal);
    foreach (var type in order) {
      if (!typeof(Control).IsAssignableFrom(type.Type) || typeof(Form).IsAssignableFrom(type.Type))
        continue;

      Control sample;
      try {
        if (type.CreateInstance() is not Control created)
          continue;
        sample = created;
      } catch (Exception e) when (e is InvalidOperationException or NotSupportedException or PlatformNotSupportedException or ArgumentException) {
        continue;
      }

      if (string.IsNullOrEmpty(sample.Text))
        sample.Text = type.Name;

      var cell = new Panel { Size = SampleCell, Margin = new(4), AccessibleName = type.Name };
      cell.Controls.Add(new Label { Text = type.Name, Bounds = new(4, 2, SampleCell.Width - 8, 18) });
      sample.Location = new(4, 22);
      // A control without a default size of its own gets the cell's width and a line's height.
      var width = sample.Width < 60 ? SampleCell.Width - 8 : Math.Min(sample.Width, SampleCell.Width - 8);
      var height = sample.Height < 20 ? 24 : Math.Min(sample.Height, SampleCell.Height - 26);
      sample.Size = new(width, height);
      cell.Controls.Add(sample);
      this.Board.Controls.Add(cell);
    }
  }

  private void OnChanged() {
    this.IsDirty = true;
    this.Refresh();
    this.Changed?.Invoke(this, EventArgs.Empty);
  }

  /// <summary>Builds the theme again and shows it: the board, the grid's values and the contrast warnings.</summary>
  private void Refresh() {
    this.Theme = this.Resource.CreateTheme(_system());
    this.Board.ThemeOverride = this.Theme;
    this.ContrastIssues = ThemeContrast.Check(this.Theme);

    foreach (var (name, _, get, _, _) in _Colors)
      _rows[name].Description = name + (get(this.Resource) is null ? $" (from {this.Resource.BasedOn})" : " (set by this theme)");
    foreach (var row in _rows.Values)
      row.ErrorText = null;
    foreach (var issue in this.ContrastIssues) {
      var text = issue.ToString();
      _rows[issue.Text].ErrorText = Join(_rows[issue.Text].ErrorText, text);
      _rows[issue.Background].ErrorText = Join(_rows[issue.Background].ErrorText, text);
    }

    var bar = this.Bar;
    if (this.ContrastIssues.Count > 0) {
      bar.Severity = InfoBarSeverity.Warning;
      bar.Title = this.ContrastIssues.Count == 1 ? "Low contrast" : $"Low contrast ({this.ContrastIssues.Count})";
      bar.Message = string.Join("; ", this.ContrastIssues);
      bar.Visible = true;
      bar.Height = BarHeight;
    } else {
      bar.Visible = false;
      bar.Height = 0;
    }

    this.Grid.Invalidate();
    this.ShowTitle();

    static string Join(string? a, string b) => string.IsNullOrEmpty(a) ? b : a + "; " + b;
  }

  private void ShowTitle() => this.Pane.Title = this.FileName + (this.IsDirty ? " *" : "");
}
