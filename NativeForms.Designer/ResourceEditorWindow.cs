using System.Drawing;
using System.Globalization;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Design;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Flags;

namespace Hawkynt.NativeForms.Designer;

/// <summary>A row of the resource grid: a key, or a group header when grouping by prefix.</summary>
/// <param name="Key">The key, or the group's prefix for a header.</param>
/// <param name="Header">The header text, or <see langword="null"/> for a key row.</param>
internal sealed record ResourceRow(string Key, string? Header = null);

/// <summary>
/// The resource editor (#228): one base name with all its cultures as a table. A key column frozen on
/// the left, the comment, the neutral value and one column per culture; missing and untranslated cells
/// stand out by colour and icon; filters, search, grouping by prefix, statistics per culture, undo and
/// redo over every edit, and a save that writes only the files that changed. It is built from the
/// toolkit's own controls: <see cref="DataGridView"/>, <see cref="ToolStrip"/>, <see cref="SearchBox"/>,
/// <see cref="CulturePicker"/> and <see cref="StatusStrip"/>.
/// </summary>
internal sealed class ResourceEditorWindow : Form {
  /// <summary>The window's name, as the title shows it.</summary>
  public const string AppName = "NativeForms Resource Editor";

  private const int _KeyColumn = 0;
  private const int _TypeColumn = 1;
  private const int _CommentColumn = 2;
  private const int _NeutralColumn = 3;
  private const int _FirstCultureColumn = 4;
  private const int _GalleryEdge = 64;
  private const int _PreviewHeight = 180;

  // Severity colours with a dark text colour of their own, so they read the same in a dark theme.
  private static readonly Color _MissingBack = Color.FromArgb(0xFD, 0xE2, 0xE1);
  private static readonly Color _UntranslatedBack = Color.FromArgb(0xFF, 0xF1, 0xC6);
  private static readonly Color _ChangedBack = Color.FromArgb(0xDE, 0xEC, 0xF9);
  private static readonly Color _SeverityText = Color.FromArgb(0x24, 0x24, 0x24);
  private static readonly Color _MissingIcon = Color.FromArgb(0xC4, 0x2B, 0x1C);
  private static readonly Color _UntranslatedIcon = Color.FromArgb(0xB2, 0x6B, 0x00);

  private static readonly Lazy<ImageList> _Flags = new(FlagImages.CreateImageList);

  private readonly IResourceEditorPrompts _prompts;
  private readonly ToolStripMenuItem _undo = new("&Undo") { ShortcutKeys = Keys.Control | Keys.Z };
  private readonly ToolStripMenuItem _redo = new("&Redo") { ShortcutKeys = Keys.Control | Keys.Y };
  private readonly ToolStripMenuItem _save = new("&Save") { ShortcutKeys = Keys.Control | Keys.S };
  private readonly ToolStripMenuItem _group = new("&Group by prefix") { CheckOnClick = true };
  private readonly ToolStripMenuItem _wrap = new("&Wrap long values") { CheckOnClick = true };
  private readonly ToolStripButton _undoButton = new() { ToolTipText = "Undo (Ctrl+Z)" };
  private readonly ToolStripButton _redoButton = new() { ToolTipText = "Redo (Ctrl+Y)" };
  private readonly ToolStripButton _saveButton = new() { ToolTipText = "Save (Ctrl+S)" };
  private readonly ToolStripButton _regexButton = new(".*") { CheckOnClick = true, ToolTipText = "Search with a regular expression" };
  private readonly ComboBox _show = new() { DropDownStyle = ComboBoxStyle.DropDownList, Size = new(200, 24) };
  private readonly ComboBox _kind = new() { DropDownStyle = ComboBoxStyle.DropDownList, Size = new(120, 24) };
  private readonly SearchBox _search = new() { PlaceholderText = "Search keys, values, comments", Size = new(240, 24) };
  private readonly CulturePicker _addCulture = new() { PlaceholderText = "Add a language", Size = new(200, 24) };
  private readonly StatusStrip _statusStrip = new() { Dock = DockStyle.Bottom };
  private readonly ToolStripStatusLabel _status = new() { Spring = true };
  private readonly ImageList _icons = DesignerIcons.CreateImageList(16, ["Save", "Undo", "Redo", "New", "Copy", "Delete", "Property", "Search", "ResourceFile", "World"]);
  private readonly Dictionary<string, ToolStripProgressBarItem> _statBars = new(StringComparer.OrdinalIgnoreCase);
  private readonly Dictionary<string, ToolStripStatusLabel> _statLabels = new(StringComparer.OrdinalIgnoreCase);
  private readonly List<string> _columnCultures = [];
  private (IImage? Missing, IImage? Untranslated)? _stateIcons;
  private readonly List<ToolStripMenuItem> _suggestItems = [];
  private static readonly Color _ReviewBack = Color.FromArgb(0xEC, 0xE3, 0xF7);
  private Action? _pendingEdit;
  private bool _syncingFilter;
  private readonly ToolStripMenuItem _gallery = new("&Gallery") { CheckOnClick = true, ShortcutKeys = Keys.Control | Keys.G };
  private readonly ToolStripMenuItem _embed = new("&Embed added files") { CheckOnClick = true };
  private readonly ListView _galleryView = new() { Dock = DockStyle.Fill, View = ListViewView.LargeIcon, Visible = false, AllowDrop = true };
  private readonly PictureBox _preview = new() { Dock = DockStyle.Top, Size = new(240, 0), SizeMode = PictureBoxSizeMode.Zoom, Visible = false };
  private readonly Dictionary<string, IImage?> _thumbnails = new(StringComparer.Ordinal);
  private ImageList? _galleryImages;
  private string? _detailsKey;
  private readonly IResourceCodeScope? _code;
  private readonly List<(int Depth, ResourceKeyRename Rename)> _codeUndo = [];
  private readonly List<(int Depth, ResourceKeyRename Rename)> _codeRedo = [];
  private IReadOnlyDictionary<string, IReadOnlyList<ResourceKeyUsage>>? _usages;
  private bool _replaying;

  /// <summary>Builds the editor over a table.</summary>
  /// <param name="prompts">How the window asks the user.</param>
  /// <param name="table">The resources.</param>
  /// <param name="suggestions">The translation-suggestion provider the settings chose; <see langword="null"/> hides the Suggest commands.</param>
  /// <param name="code">The project's code, so a rename follows into it and uses can be found; <see langword="null"/> renames in the <c>.resx</c> files only.</param>
  public ResourceEditorWindow(IResourceEditorPrompts prompts, ResourceTable table, ITranslationSuggestionProvider? suggestions = null, IResourceCodeScope? code = null) {
    ArgumentNullException.ThrowIfNull(prompts);
    ArgumentNullException.ThrowIfNull(table);
    _prompts = prompts;
    _code = code;
    this.Table = table;
    this.SuggestionProvider = suggestions;
    this.ClientSize = new(1240, 700);
    this.StartPosition = FormStartPosition.CenterScreen;

    this.Grid = new() {
      Dock = DockStyle.Fill,
      RowHeight = 24,
      ShowRowHeaders = false,
      AllowUserToResizeColumns = true,
      FullRowTextSelector = static o => ((ResourceRow)o!).Header,
    };
    this.Grid.RowHeightSelector = this.RowHeightOf;
    this.Grid.AllowDrop = true;
    this.Grid.DragEnter += (_, e) => e.Effect = FilesIn(e.Data) is null ? DragDropEffects.None : DragDropEffects.Copy;
    this.Grid.DragOver += (_, e) => e.Effect = FilesIn(e.Data) is null ? DragDropEffects.None : DragDropEffects.Copy;
    this.Grid.DragDrop += (_, e) => this.DropFiles(e.Data);
    this.Grid.SelectionChanged += (_, _) => this.UpdateDetails();
    _galleryView.DragEnter += (_, e) => e.Effect = FilesIn(e.Data) is null ? DragDropEffects.None : DragDropEffects.Copy;
    _galleryView.DragOver += (_, e) => e.Effect = FilesIn(e.Data) is null ? DragDropEffects.None : DragDropEffects.Copy;
    _galleryView.DragDrop += (_, e) => this.DropFiles(e.Data);
    _galleryView.SelectedIndexChanged += (_, _) => {
      if (_galleryView.SelectedItem?.Tag is string key)
        this.SelectCell(key, null);
    };
    this.Details = new() { Dock = DockStyle.Fill };
    this.Grid.CellEndEdit += (_, _) => this.ApplyPendingEdit();
    this.Grid.CellBeginEdit += this.OnCellBeginEdit;
    this.Grid.CellDoubleClick += (_, e) => {
      // A value with line breaks does not fit the one-line cell editor; it opens the edit window.
      if (e.ColumnIndex >= _NeutralColumn && this.Grid.SelectedItem is ResourceRow { Header: null } row && this.ValueOf(row.Key, e.ColumnIndex)?.Contains('\n') == true)
        this.EditInWindow();
    };

    _statusStrip.Items.Add(_status);
    var split = new SplitContainer { Dock = DockStyle.Fill, FixedPanel = FixedPanel.Panel2, SplitterDistance = 800 };
    split.Panel1.Controls.Add(this.Grid);
    split.Panel1.Controls.Add(_galleryView);
    split.Panel2.Controls.Add(this.Details);
    split.Panel2.Controls.Add(_preview);
    this.Controls.Add(split);
    this.Controls.Add(this.BuildToolStrip());
    this.Controls.Add(_statusStrip);
    this.Controls.Add(this.BuildMenu());

    this.Table.Changed += (_, _) => {
      // A new edit drops the undone steps, and with them the code they would have redone.
      if (!_replaying && !this.Table.CanRedo)
        _codeRedo.Clear();
      _thumbnails.Clear();
      this.RefreshView();
    };
    this.FormClosing += (_, e) => {
      if (!this.ConfirmDiscard())
        e.Cancel = true;
    };
    this.FormClosed += (_, _) => (_code as IDisposable)?.Dispose();
    this.RebuildColumns();
    this.RefreshView();
  }

  /// <summary>Opens the set a file belongs to.</summary>
  /// <exception cref="FormatException">A file is not a resource file.</exception>
  /// <exception cref="IOException">A file cannot be read.</exception>
  public static ResourceEditorWindow Open(IResourceEditorPrompts prompts, string path, ITranslationSuggestionProvider? suggestions = null, IResourceCodeScope? code = null) {
    var window = new ResourceEditorWindow(prompts, ResourceTable.Load(path), suggestions, code);
    if (code is not null)
      _ = window.RefreshUsagesAsync();
    return window;
  }

  /// <summary>Whether the editor knows the project's code (renames follow into it; the Uses column and Find usages show).</summary>
  public bool HasCode => _code is not null;

  /// <summary>How many uses a key has in code, or <see langword="null"/> while they are not known (no project, or not searched yet).</summary>
  public int? UsageCount(string key) => _usages?.GetValueOrDefault(key)?.Count ?? (_usages is null ? null : 0);

  /// <summary>The details of the selected resource: its type, a typed editor per language, and the file or image facts.</summary>
  public PropertyGrid Details { get; }

  /// <summary>The gallery: image and icon resources as large thumbnails.</summary>
  public ListView GalleryView => _galleryView;

  /// <summary>Whether the gallery shows instead of the grid (View &gt; Gallery).</summary>
  public bool Gallery {
    get => _gallery.Checked;
    set => _gallery.Checked = value;
  }

  /// <summary>Whether added and replaced files are embedded (their bytes in the .resx) instead of linked (View &gt; Embed added files).</summary>
  public bool EmbedFiles {
    get => _embed.Checked;
    set => _embed.Checked = value;
  }

  /// <summary>What the selected resource is in the current language, or <see langword="null"/>.</summary>
  public ResourceValueInfo? SelectedInfo
    => this.SelectedKey is { } key ? this.Table.Describe(key, this.CurrentCulture) : null;

  /// <summary>The translation-suggestion providers the designer offers: the pseudo-localizer, and nothing that calls a network.</summary>
  public static TranslationSuggestionProviders Providers { get; } = CreateProviders();

  private static TranslationSuggestionProviders CreateProviders() {
    var providers = new TranslationSuggestionProviders();
    providers.Register(PseudoLocalizationProvider.ProviderName, static () => new PseudoLocalizationProvider());
    return providers;
  }

  /// <summary>The provider behind Suggest, or <see langword="null"/> when the settings name none (the commands are hidden).</summary>
  public ITranslationSuggestionProvider? SuggestionProvider { get; }

  /// <summary>The Suggest menu items; empty without a provider.</summary>
  public IReadOnlyList<ToolStripMenuItem> SuggestMenuItems => _suggestItems;

  /// <summary>The files and their edits.</summary>
  public ResourceTable Table { get; }

  /// <summary>The grid.</summary>
  public DataGridView Grid { get; }

  /// <summary>The status line: how many keys are shown out of how many.</summary>
  public string StatusText => _status.Text;

  /// <summary>The cultures, as their columns show them, left to right.</summary>
  public IReadOnlyList<string> ColumnCultures => _columnCultures;

  /// <summary>The keys the grid shows, top to bottom (group headers left out).</summary>
  public IReadOnlyList<string> VisibleKeys => [.. this.Grid.Items.Cast<ResourceRow>().Where(r => r.Header is null).Select(r => r.Key)];

  /// <summary>The rows the grid shows, group headers included.</summary>
  public IReadOnlyList<ResourceRow> Rows => [.. this.Grid.Items.Cast<ResourceRow>()];

  /// <summary>The filter in effect; setting it refreshes the grid.</summary>
  public ResourceFilter Filter {
    get;
    set {
      ArgumentNullException.ThrowIfNull(value);
      field = value;
      this.SyncFilterControls();
      this.RefreshView();
    }
  } = ResourceFilter.None;

  /// <summary>Whether keys are grouped by their prefix (<c>Menu.File.Open</c> under <c>Menu.File</c>).</summary>
  public bool GroupByPrefix {
    get => _group.Checked;
    set {
      _group.Checked = value;
      this.RefreshView();
    }
  }

  /// <summary>Whether long values wrap over several lines in taller rows.</summary>
  public bool WrapValues {
    get => _wrap.Checked;
    set {
      _wrap.Checked = value;
      this.ApplyWrap();
    }
  }

  /// <summary>The selected key, or <see langword="null"/>.</summary>
  public string? SelectedKey => this.Grid.SelectedItem is ResourceRow { Header: null } row ? row.Key : null;

  /// <summary>The culture of the current column: empty for the neutral and other columns, <see langword="null"/> when none is current.</summary>
  public string? CurrentCulture
    => this.Grid.CurrentColumnIndex switch {
      < 0 => null,
      >= _FirstCultureColumn and var c when c - _FirstCultureColumn < _columnCultures.Count => _columnCultures[c - _FirstCultureColumn],
      _ => "",
    };

  /// <summary>The grid column of a culture (empty: neutral), or -1.</summary>
  public int ColumnOf(string? culture) {
    if (string.IsNullOrEmpty(culture))
      return _NeutralColumn;

    var index = _columnCultures.FindIndex(c => string.Equals(c, culture, StringComparison.OrdinalIgnoreCase));
    return index < 0 ? -1 : _FirstCultureColumn + index;
  }

  /// <summary>The statistics strip's text for a culture (<c>de 40 % (2/5)</c>), or <see langword="null"/>.</summary>
  public string? StatisticsOf(string culture) => _statLabels.GetValueOrDefault(culture)?.Text;

  /// <summary>The background a cell paints with (empty culture: the neutral column): severity first (missing value or linked file, untranslated), then changed since save.</summary>
  public Color? CellBackColor(string key, string culture) {
    var style = culture.Length == 0 ? this.NeutralCellStyle(key) : this.CultureCellStyle(key, culture);
    return style.BackColor;
  }

  /// <summary>
  /// Searches keys, values of every culture and comments; the first match's row is selected and, for a
  /// value match, the cell of that culture made current. Rows that do not match are hidden.
  /// </summary>
  /// <returns>Whether anything matched.</returns>
  public bool Search(string text, bool useRegex = false) {
    _regexButton.Checked = useRegex;
    this.Filter = this.Filter with { Search = text ?? "", UseRegex = useRegex };
    return this.SelectFirstMatch();
  }

  #region Edits

  /// <summary>Sets a value as the grid's editor does (culture empty: neutral); a failure is shown to the user.</summary>
  /// <returns>Whether the edit was applied.</returns>
  public bool SetCell(string key, string? culture, string? value) => this.Try(() => this.Table.SetValue(key, culture, value));

  /// <summary>Asks for a name and adds a key (Add key).</summary>
  public bool AddKey() {
    var suggestion = this.SelectedKey is { } key && ResourceTable.GroupOf(key) is { Length: > 0 } group ? group + "." : "";
    return _prompts.AskKeyName("Add a resource", suggestion) is { Length: > 0 } name && this.Try(() => this.Table.AddKey(name)) && this.SelectCell(name, "");
  }

  /// <summary>Asks for a name and copies the selected key with all its values.</summary>
  public bool DuplicateKey()
    => this.SelectedKey is { } key && _prompts.AskKeyName("Duplicate " + key, key + "Copy") is { Length: > 0 } name && this.Try(() => this.Table.DuplicateKey(key, name)) && this.SelectCell(name, "");

  /// <summary>Asks for a new name for the selected key and renames it (<see cref="RenameKeyTo"/>).</summary>
  public Task<bool> RenameKey()
    => this.SelectedKey is { } key && _prompts.AskKeyName("Rename " + key, key) is { Length: > 0 } name && name != key
      ? this.RenameKeyTo(key, name)
      : Task.FromResult(false);

  /// <summary>
  /// Renames a key (#230) in every culture file and, with the project's code known, in every use of its
  /// accessor and every lookup by its name; one undo step takes both back. A rename to a key that exists,
  /// one whose accessor would clash, or one that would leave the project with new compile errors is
  /// refused with the reason.
  /// </summary>
  /// <returns>Whether the key was renamed.</returns>
  public async Task<bool> RenameKeyTo(string key, string newKey) {
    ArgumentNullException.ThrowIfNull(key);
    ArgumentNullException.ThrowIfNull(newKey);
    newKey = newKey.Trim();
    if (newKey == key)
      return false;

    if (_code is null)
      return this.Try(() => this.Table.RenameKey(key, newKey)) && this.SelectCell(newKey, "");

    ResourceKeyRename plan;
    _status.Text = $"Finding the uses of {key}...";
    try {
      this.PushResources();
      var solution = await _code.GetSolutionAsync(CancellationToken.None).ConfigureAwait(true);
      if (solution is null)
        return this.Try(() => this.Table.RenameKey(key, newKey)) && this.SelectCell(newKey, "");

      plan = await Task.Run(() => ResourceKeyRefactoring.PlanRenameAsync(solution, this.Table, key, newKey)).ConfigureAwait(true);
    } catch (Exception e) when (e is IOException or InvalidOperationException or UnauthorizedAccessException) {
      _prompts.ShowError($"The uses of '{key}' could not be found: {e.Message}");
      return false;
    } finally {
      this.UpdateState(this.VisibleKeys.Count);
    }

    if (!plan.Succeeded) {
      _prompts.ShowError($"'{key}' cannot be renamed to '{newKey}': {string.Join(" ", plan.Conflicts)}");
      return false;
    }

    // The table may have changed while the code was searched.
    if (!this.Table.Keys.Contains(key) || this.Table.Keys.Contains(newKey)) {
      _prompts.ShowError($"'{key}' changed while its uses were searched; rename it again.");
      return false;
    }

    if (plan.Originals.Where(p => _code.ReadFile(p.Key) != p.Value).Select(p => Path.GetFileName(p.Key)).ToList() is { Count: > 0 } stale) {
      _prompts.ShowError($"{string.Join(", ", stale)} changed on disk while the uses were searched; rename it again.");
      return false;
    }

    if (!this.WriteCode(plan.Files, plan.Originals, out var written)) {
      this.WriteCode(written.ToDictionary(f => f, f => plan.Originals[f]), plan.Files, out _);
      return false;
    }

    if (!this.Try(() => this.Table.RenameKey(key, newKey))) {
      this.WriteCode(plan.Originals, plan.Files, out _);
      return false;
    }

    _codeUndo.Add((this.Table.UndoDepth, plan));
    this.PushResources();
    _ = this.RefreshUsagesAsync();
    return this.SelectCell(newKey, "");
  }

  /// <summary>
  /// Lists the uses of the selected key in code (Edit &gt; Find usages) and opens the one picked.
  /// </summary>
  /// <returns>The uses found; empty without the project's code.</returns>
  public async Task<IReadOnlyList<ResourceKeyUsage>> FindUsagesAsync() {
    if (this.SelectedKey is not { } key)
      return [];

    if (_code is null) {
      _prompts.ShowError("Uses can only be found when the .resx file belongs to a project.");
      return [];
    }

    IReadOnlyList<ResourceKeyUsage> usages;
    _status.Text = $"Finding the uses of {key}...";
    try {
      this.PushResources();
      if (await _code.GetSolutionAsync(CancellationToken.None).ConfigureAwait(true) is not { } solution) {
        _prompts.ShowError("The project could not be loaded, so its code cannot be searched.");
        return [];
      }

      usages = await Task.Run(() => ResourceKeyRefactoring.FindUsagesAsync(solution, this.Table, key)).ConfigureAwait(true);
    } catch (Exception e) when (e is IOException or InvalidOperationException or UnauthorizedAccessException) {
      _prompts.ShowError($"The uses of '{key}' could not be found: {e.Message}");
      return [];
    } finally {
      this.UpdateState(this.VisibleKeys.Count);
    }

    if (_prompts.ShowUsages(key, usages) is { } usage)
      _prompts.OpenCode(usage.File, usage.Line);
    return usages;
  }

  /// <summary>Counts the uses of every key in code for the Uses column; nothing without the project's code.</summary>
  public async Task RefreshUsagesAsync() {
    if (_code is null)
      return;

    try {
      this.PushResources();
      if (await _code.GetSolutionAsync(CancellationToken.None).ConfigureAwait(true) is not { } solution)
        return;

      var keys = this.Table.Keys.ToList();
      _usages = await Task.Run(() => ResourceKeyRefactoring.FindAllUsagesAsync(solution, this.Table, keys)).ConfigureAwait(true);
    } catch (Exception e) when (e is IOException or InvalidOperationException or UnauthorizedAccessException) {
      return;
    }

    this.RefreshView();
  }

  /// <summary>Hands the code scope the <c>.resx</c> texts as they are now.</summary>
  private void PushResources() {
    if (_code is null)
      return;

    var texts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { [Path.GetFullPath(this.Table.Set.PathOf(null))] = this.Table.Neutral.ToText() };
    foreach (var culture in this.Table.Cultures)
      if (this.Table.Document(culture) is { } document)
        texts[Path.GetFullPath(this.Table.Set.PathOf(culture))] = document.ToText();
    _code.UpdateResources(texts);
  }

  /// <summary>
  /// Writes code files a rename changes, each only while it still has the text the rename expects; a file
  /// edited elsewhere since is left alone and named.
  /// </summary>
  /// <returns>Whether every file was written or left alone on purpose; <see langword="false"/> after a write failed.</returns>
  private bool WriteCode(IReadOnlyDictionary<string, string> texts, IReadOnlyDictionary<string, string> expected, out List<string> written) {
    written = [];
    List<string> skipped = [];
    foreach (var (file, text) in texts) {
      if (_code!.ReadFile(file) is not { } current || current != expected[file]) {
        skipped.Add(Path.GetFileName(file));
        continue;
      }

      try {
        _code.WriteFile(file, text);
        written.Add(file);
      } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
        _prompts.ShowError($"{Path.GetFileName(file)} could not be written: {e.Message}");
        return false;
      }
    }

    if (skipped.Count > 0)
      _prompts.ShowError($"Changed since the rename, so left as they are: {string.Join(", ", skipped)}.");
    return true;
  }

  /// <summary>Removes the selected key from every culture.</summary>
  public bool RemoveKey() => this.SelectedKey is { } key && this.Try(() => this.Table.RemoveKey(key));

  /// <summary>Adds a culture column (the language picker does this when a language is chosen).</summary>
  public bool AddCulture(string culture) {
    if (!this.Try(() => this.Table.AddCulture(culture)))
      return false;

    this.SelectCell(this.SelectedKey, culture);
    return true;
  }

  /// <summary>Removes the current column's culture; the save deletes its file.</summary>
  public bool RemoveCulture(string? culture = null) {
    culture ??= this.CurrentCulture;
    return !string.IsNullOrEmpty(culture) && this.Try(() => this.Table.RemoveCulture(culture));
  }

  /// <summary>Opens the multi-line edit window on the current cell.</summary>
  public bool EditInWindow() {
    if (this.SelectedKey is not { } key || this.CurrentCulture is not { } culture)
      return false;

    if (this.Grid.CurrentColumnIndex is _KeyColumn or _CommentColumn) {
      var comment = _prompts.EditValue(key + " comment", "", null, this.Table.GetComment(key) ?? "");
      return comment is not null && this.Try(() => this.Table.SetComment(key, comment));
    }

    var entry = this.Table.GetEntry(key, culture);
    if (entry is { IsEditable: false } || this.Table.KindOf(key) is not ResxValueKind.String and not ResxValueKind.Primitive) {
      _prompts.ShowError($"'{key}' is not text: {entry?.ReadOnlyReason ?? "edit it in the neutral file's type editor."}");
      return false;
    }

    var value = _prompts.EditValue(key, culture, culture.Length == 0 ? null : this.Table.GetValue(key), entry?.Value ?? "");
    return value is not null && (value == (entry?.Value ?? "") || this.SetCell(key, culture, value));
  }

  /// <summary>
  /// Imports a CSV or XLIFF file: shows the diff preview (added, changed, unknown keys) and applies it as
  /// one undo step; unknown keys are added only when the user chooses so.
  /// </summary>
  /// <param name="path">The file; <see langword="null"/> asks for one.</param>
  /// <returns>Whether anything changed.</returns>
  public bool Import(string? path = null) {
    path ??= _prompts.AskImportFile();
    if (path is null)
      return false;

    ResourceImportPlan plan;
    try {
      plan = ResourceExchange.Plan(this.Table, ResourceExchange.Read(path, File.ReadAllText(path)));
    } catch (Exception e) when (e is IOException or UnauthorizedAccessException or FormatException) {
      _prompts.ShowError($"{Path.GetFileName(path)} could not be imported: {e.Message}");
      return false;
    }

    var decision = _prompts.AskApplyImport(path, plan);
    if (decision == ImportDecision.Cancel)
      return false;

    var applied = 0;
    return this.Try(() => applied = ResourceExchange.Apply(this.Table, plan, decision == ImportDecision.ApplyWithUnknownKeys, "Import " + Path.GetFileName(path))) && applied > 0;
  }

  /// <summary>
  /// Exports for translators: CSV with every language, or XLIFF for one language (the current column's,
  /// else the first).
  /// </summary>
  /// <param name="format">The format.</param>
  /// <param name="path">The file; <see langword="null"/> asks for one.</param>
  /// <returns>Whether a file was written.</returns>
  public bool Export(ResourceExchangeFormat format, string? path = null) {
    var culture = this.CurrentCulture is { Length: > 0 } current ? current : _columnCultures.FirstOrDefault();
    if (format != ResourceExchangeFormat.Csv && culture is null) {
      _prompts.ShowError("Add a language first: XLIFF is exported for one target language.");
      return false;
    }

    var folder = this.Table.Set.Directory;
    var suggested = Path.Combine(folder, format == ResourceExchangeFormat.Csv ? this.Table.Set.BaseName + ".csv" : $"{this.Table.Set.BaseName}.{culture}.xlf");
    path ??= _prompts.AskExportFile(format, suggested);
    if (path is null)
      return false;

    try {
      if (format == ResourceExchangeFormat.Csv)
        File.WriteAllBytes(path, ResourceExchange.ExportCsvBytes(this.Table));
      else
        File.WriteAllText(path, format == ResourceExchangeFormat.Xliff12 ? ResourceExchange.ExportXliff12(this.Table, culture!) : ResourceExchange.ExportXliff20(this.Table, culture!));

      return true;
    } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
      _prompts.ShowError($"The export failed: {e.Message}");
      return false;
    }
  }

  /// <summary>
  /// Asks the provider for the selected keys (all missing and untranslated keys when none is selected) in
  /// the current language; the suggestions are one undo step and stay marked for review until accepted.
  /// </summary>
  /// <returns>How many values were suggested.</returns>
  public async Task<int> SuggestAsync() {
    if (this.SuggestionProvider is not { } provider)
      return 0;

    if (this.CurrentCulture is not { Length: > 0 } culture) {
      _prompts.ShowError("Choose a cell in a language column first.");
      return 0;
    }

    var selected = this.Grid.SelectedItems.OfType<ResourceRow>().Where(r => r.Header is null).Select(r => r.Key).ToList();
    var keys = selected.Count > 0
      ? selected
      : this.VisibleKeys.Where(k => this.Table.GetState(k, culture) is ResourceCellState.Missing or ResourceCellState.Untranslated).ToList();
    try {
      return await TranslationSuggestions.SuggestAsync(this.Table, provider, culture, keys).ConfigureAwait(true);
    } catch (Exception e) when (e is InvalidOperationException or HttpRequestException or TaskCanceledException or IOException) {
      _prompts.ShowError($"{provider.Name} could not suggest translations: {e.Message}");
      return 0;
    }
  }

  /// <summary>Accepts the suggestion in the current cell: the value stays, the review mark goes.</summary>
  public bool AcceptSuggestion()
    => this.SelectedKey is { } key && this.CurrentCulture is { Length: > 0 } culture && TranslationSuggestions.Accept(this.Table, key, culture);

  /// <summary>Adds files as new resources (one undo step), linked or embedded per <see cref="EmbedFiles"/>.</summary>
  /// <param name="files">The files; <see langword="null"/> asks for them.</param>
  /// <returns>Whether any was added.</returns>
  public bool AddFiles(IReadOnlyList<string>? files = null) {
    files ??= _prompts.AskFiles("Add files as resources", multiple: true);
    if (files is not { Count: > 0 })
      return false;

    IReadOnlyList<string> keys = [];
    if (!this.TryIo(() => keys = this.Table.AddFiles(files, this.EmbedFiles)))
      return false;

    this.SelectCell(keys[^1], "");
    return true;
  }

  /// <summary>Adds dropped files; anything that is not a list of files is ignored.</summary>
  /// <returns>Whether files were added.</returns>
  public bool DropFiles(object? data) => FilesIn(data) is { } files && this.AddFiles(files);

  /// <summary>Replaces the current cell's value with a file: an image per language works like a translated string.</summary>
  /// <param name="file">The file; <see langword="null"/> asks for one.</param>
  public bool ReplaceFromFile(string? file = null) {
    if (this.SelectedKey is not { } key)
      return false;

    file ??= _prompts.AskFiles($"Replace {key}", multiple: false)?.FirstOrDefault();
    var culture = this.CurrentCulture;
    return file is not null && this.TryIo(() => this.Table.ReplaceFromFile(key, culture, file, this.EmbedFiles || this.Table.GetEntry(key, culture)?.Kind == ResxValueKind.ByteArray));
  }

  /// <summary>Saves the current cell's image, file or text to a file.</summary>
  /// <param name="file">The target; <see langword="null"/> asks for one.</param>
  public bool ExportValue(string? file = null) {
    if (this.SelectedKey is not { } key || this.SelectedInfo is not { } info)
      return false;

    var extension = info.Image?.Format switch {
      "PNG" => ".png",
      "JPEG" => ".jpg",
      "GIF" => ".gif",
      "BMP" => ".bmp",
      "ICO" => ".ico",
      _ => info.FilePath is { } path ? Path.GetExtension(path) : info.Type is ResourceValueType.Text or ResourceValueType.TextFile ? ".txt" : ".bin",
    };
    file ??= _prompts.AskSaveFile($"Export {key}", Path.Combine(this.Table.Set.Directory, key + extension));
    var culture = this.CurrentCulture;
    return file is not null && this.TryIo(() => this.Table.ExportValue(key, culture, file));
  }

  /// <summary>Points the current cell's linked file at another file (a moved or renamed one).</summary>
  /// <param name="file">The file; <see langword="null"/> asks for one.</param>
  public bool Relink(string? file = null) {
    if (this.SelectedKey is not { } key || this.SelectedInfo is not { IsLinked: true })
      return false;

    file ??= _prompts.AskFiles($"Relink {key}", multiple: false)?.FirstOrDefault();
    var culture = this.Table.GetEntry(key, this.CurrentCulture) is null ? null : this.CurrentCulture;
    return file is not null && this.Try(() => this.Table.Relink(key, culture, file));
  }

  /// <summary>Opens the folder of the current cell's linked file (or of the .resx) in the file manager.</summary>
  public bool OpenContainingFolder() {
    var folder = this.SelectedInfo is { FilePath: { } path } ? Path.GetDirectoryName(path) : this.Table.Set.Directory;
    if (folder is null || !Directory.Exists(folder)) {
      _prompts.ShowError($"The folder {folder} does not exist.");
      return false;
    }

    _prompts.OpenFolder(folder);
    return true;
  }

  /// <summary>Reverts the last edit; a key rename also takes its code changes back.</summary>
  public void Undo() {
    var depth = this.Table.UndoDepth;
    var linked = _codeUndo.Count > 0 && _codeUndo[^1].Depth == depth ? _codeUndo[^1] : default;
    this.Replay(this.Table.Undo);
    if (linked.Rename is null || this.Table.UndoDepth == depth)
      return;

    _codeUndo.RemoveAt(_codeUndo.Count - 1);
    _codeRedo.Add(linked);
    this.WriteCode(linked.Rename.Originals, linked.Rename.Files, out _);
    this.PushResources();
    _ = this.RefreshUsagesAsync();
  }

  /// <summary>Repeats the last undone edit; a key rename also puts its code changes back.</summary>
  public void Redo() {
    var linked = _codeRedo.Count > 0 ? _codeRedo[^1] : default;
    this.Replay(this.Table.Redo);
    if (linked.Rename is null || this.Table.UndoDepth != linked.Depth)
      return;

    _codeRedo.RemoveAt(_codeRedo.Count - 1);
    _codeUndo.Add(linked);
    this.WriteCode(linked.Rename.Files, linked.Rename.Originals, out _);
    this.PushResources();
    _ = this.RefreshUsagesAsync();
  }

  private void Replay(Action step) {
    _replaying = true;
    try {
      step();
    } finally {
      _replaying = false;
    }
  }

  /// <summary>Saves the changed files; a failure is shown to the user.</summary>
  /// <returns>Whether everything was saved.</returns>
  public bool Save() {
    if (this.Grid.IsEditing && !this.Grid.CommitEdit())
      return false;

    try {
      this.Table.Save();
      this.PushResources();
      return true;
    } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
      _prompts.ShowError($"The resources could not be saved: {e.Message}");
      return false;
    }
  }

  /// <summary>Asks to save unsaved changes.</summary>
  /// <returns>Whether it is fine to go on (saved, discarded, or nothing to save).</returns>
  public bool ConfirmDiscard()
    => !this.Table.IsDirty || _prompts.AskSaveChanges(this.Table.Set.BaseName + ".resx") switch {
      SaveChoice.Save => this.Save(),
      SaveChoice.Discard => true,
      _ => false,
    };

  private bool Try(Action edit) {
    try {
      edit();
      return true;
    } catch (Exception e) when (e is ArgumentException or InvalidOperationException or KeyNotFoundException) {
      _prompts.ShowError(e.Message);
      return false;
    }
  }

  private bool TryIo(Action edit) {
    try {
      edit();
      return true;
    } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
      _prompts.ShowError(e.Message);
      return false;
    } catch (Exception e) when (e is ArgumentException or InvalidOperationException or KeyNotFoundException) {
      _prompts.ShowError(e.Message);
      return false;
    }
  }

  /// <summary>The files a drop carries (a list of existing files), or <see langword="null"/>.</summary>
  private static IReadOnlyList<string>? FilesIn(object? data)
    => data is string[] { Length: > 0 } paths && paths.All(File.Exists) ? paths : null;

  /// <summary>Checks typed text (a number, a Boolean, a colour) before it is stored, the way the resource reader will read it.</summary>
  private void SetTyped(string key, string? culture, string text) {
    var info = this.Table.Describe(key, culture);
    if (info is { Type: ResourceValueType.Number or ResourceValueType.Boolean or ResourceValueType.Color }) {
      var normalized = ResourceValues.Normalize(info.Type, info.TypeName, text, out var error);
      if (normalized is null)
        throw new ArgumentException(error);

      text = normalized;
    }

    this.Table.SetValue(key, culture, text);
  }

  private void ApplyPendingEdit() {
    var edit = _pendingEdit;
    _pendingEdit = null;
    if (edit is not null)
      this.Try(edit);
  }

  private void OnCellBeginEdit(object? sender, DataGridViewCellCancelEventArgs e) {
    if (this.Grid.Items.Count <= e.RowIndex || this.Grid.Items[e.RowIndex] is not ResourceRow { Header: null } row)
      return;

    // Multi-line text goes to the edit window instead of the one-line editor.
    if (e.ColumnIndex >= _NeutralColumn && this.ValueOf(row.Key, e.ColumnIndex)?.Contains('\n') == true)
      e.Cancel = true;
  }

  // The grid calls the setters while it commits; the table changes once the editor is gone.
  private void Defer(Action edit) => _pendingEdit = edit;

  #endregion

  #region View

  private string? ValueOf(string key, int column) => column switch {
    _NeutralColumn => this.Table.GetValue(key),
    >= _FirstCultureColumn when column - _FirstCultureColumn < _columnCultures.Count => this.Table.GetValue(key, _columnCultures[column - _FirstCultureColumn]),
    _ => null,
  };

  private static string DisplayOf(ResxEntry? entry) => entry switch {
    null => "",
    { Kind: ResxValueKind.ByteArray } => $"[{entry.TypeFullName ?? "bytes"}, {entry.GetBytes()?.Length ?? 0} bytes]",
    { Kind: ResxValueKind.FileReference } => "[file] " + entry.FileReference?.Path,
    { Kind: ResxValueKind.Serialized } => "[serialized " + (entry.TypeFullName ?? "object") + "]",
    { Kind: ResxValueKind.Typed } => entry.Value + "  (" + entry.TypeFullName + ")",
    _ => entry.Value ?? "",
  };

  private void RebuildColumns() {
    var cultures = this.Table.Cultures;
    if (this.Grid.Columns.Count > 0 && cultures.SequenceEqual(_columnCultures, StringComparer.OrdinalIgnoreCase))
      return;

    var current = (this.SelectedKey, this.CurrentCulture);
    _columnCultures.Clear();
    _columnCultures.AddRange(cultures);
    this.Grid.Columns.Clear();

    this.Grid.Columns.Add(new DataGridViewColumn("Key", static o => ((ResourceRow)o!).Key) {
      Width = 220,
      Frozen = true,
      SortMode = DataGridViewColumnSortMode.Automatic,
      TextSetter = (o, v) => {
        var key = ((ResourceRow)o!).Key;
        var name = v.Trim();
        if (name.Length > 0 && name != key)
          this.Defer(() => _ = this.RenameKeyTo(key, name));
      },
      TooltipSelector = o => this.KeyTooltip(((ResourceRow)o!).Key),
    });
    this.Grid.Columns.Add(new DataGridViewColumn("Type", o => this.Table.Describe(((ResourceRow)o!).Key)?.Summary) {
      Width = 190,
      ReadOnly = true,
      SortMode = DataGridViewColumnSortMode.Automatic,
      TooltipSelector = o => this.TypeTooltip(((ResourceRow)o!).Key),
      CellStyleSelector = static _ => new(SystemColors.GrayText, null),
    });
    this.Grid.Columns.Add(new DataGridViewColumn("Comment", o => this.Table.GetComment(((ResourceRow)o!).Key)) {
      Width = 180,
      SortMode = DataGridViewColumnSortMode.Automatic,
      ReadOnlyCellSelector = o => this.Table.Neutral.Find(((ResourceRow)o!).Key) is null,
      TextSetter = (o, v) => {
        var key = ((ResourceRow)o!).Key;
        if (v != (this.Table.GetComment(key) ?? ""))
          this.Defer(() => this.Table.SetComment(key, v));
      },
      CellStyleSelector = static _ => new(SystemColors.GrayText, null),
    });
    this.Grid.Columns.Add(new DataGridViewColumn("Neutral", o => this.Table.GetValue(((ResourceRow)o!).Key)) {
      Width = 240,
      SortMode = DataGridViewColumnSortMode.Automatic,
      DisplayTextSelector = o => DisplayOf(this.Table.GetEntry(((ResourceRow)o!).Key)),
      ReadOnlyCellSelector = o => this.Table.GetEntry(((ResourceRow)o!).Key) is { } e ? !e.IsEditable || e.Kind is ResxValueKind.ByteArray or ResxValueKind.FileReference : false,
      TextSetter = (o, v) => {
        var key = ((ResourceRow)o!).Key;
        if (v != (this.Table.GetValue(key) ?? ""))
          this.Defer(() => this.SetTyped(key, null, v));
      },
      CellStyleSelector = o => this.NeutralCellStyle(((ResourceRow)o!).Key),
      ImageSelector = o => this.ValueIcon(((ResourceRow)o!).Key, ""),
      TooltipSelector = o => this.FileTooltip(((ResourceRow)o!).Key, ""),
    });

    foreach (var culture in cultures) {
      var name = culture;
      this.Grid.Columns.Add(new DataGridViewColumn(HeaderOf(name), o => this.Table.GetValue(((ResourceRow)o!).Key, name)) {
        Width = 220,
        SortMode = DataGridViewColumnSortMode.Automatic,
        DisplayTextSelector = o => this.CultureText(((ResourceRow)o!).Key, name),
        ReadOnlyCellSelector = o => this.Table.KindOf(((ResourceRow)o!).Key) is ResxValueKind.ByteArray or ResxValueKind.FileReference or ResxValueKind.Serialized,
        TextSetter = (o, v) => {
          var key = ((ResourceRow)o!).Key;
          var before = this.Table.GetValue(key, name);
          // An untouched empty editor on a missing cell is not a translation.
          if (v != (before ?? "") || (before is null && v.Length > 0))
            this.Defer(() => this.SetTyped(key, name, v));
        },
        CellStyleSelector = o => this.CultureCellStyle(((ResourceRow)o!).Key, name),
        ImageSelector = o => this.StateIcon(((ResourceRow)o!).Key, name) ?? this.ValueIcon(((ResourceRow)o!).Key, name),
        TooltipSelector = o => this.CultureTooltip(((ResourceRow)o!).Key, name),
      });
    }

    if (_code is not null) {
      this.Grid.Columns.Add(new DataGridViewColumn("Uses", o => this.UsesText(((ResourceRow)o!).Key)) {
        Width = 64,
        ReadOnly = true,
        SortMode = DataGridViewColumnSortMode.Automatic,
        TooltipSelector = o => this.UsesTooltip(((ResourceRow)o!).Key),
        CellStyleSelector = o => this.UsageCount(((ResourceRow)o!).Key) == 0 ? new(SystemColors.GrayText, null) : default,
      });
    }

    this.ApplyWrap();
    this.RebuildStatistics();
    if (current.SelectedKey is not null)
      this.SelectCell(current.SelectedKey, current.CurrentCulture);
  }

  private string UsesText(string key) => this.UsageCount(key) switch {
    null => "",
    0 => "unused",
    var n => n.Value.ToString(CultureInfo.InvariantCulture),
  };

  private string? UsesTooltip(string key) {
    if (_usages?.GetValueOrDefault(key) is not { Count: > 0 } usages)
      return _usages is null ? null : "No code uses this resource. Find usages: Shift+F12";

    var lines = usages.Take(8).Select(u => $"{Path.GetFileName(u.File)}({u.Line}): {u.LineText}");
    return string.Join("\n", lines) + (usages.Count > 8 ? $"\n... and {usages.Count - 8} more" : "") + "\nFind usages: Shift+F12";
  }

  private static string HeaderOf(string culture) {
    try {
      var info = CultureInfo.GetCultureInfo(culture, predefinedOnly: true);
      return info.NativeName.Length > 0 && !string.Equals(info.NativeName, culture, StringComparison.OrdinalIgnoreCase) ? $"{culture} – {info.NativeName}" : culture;
    } catch (CultureNotFoundException) {
      return culture;
    }
  }

  private string CultureText(string key, string culture) {
    var entry = this.Table.GetEntry(key, culture);
    if (entry is not null)
      return DisplayOf(entry);

    // A missing cell shows what the user sees at run time: the neutral value.
    return this.Table.GetEntry(key) is { } neutral ? DisplayOf(neutral) : "";
  }

  private DataGridViewCellStyle NeutralCellStyle(string key)
    => this.Table.Describe(key) is { IsMissing: true } ? new(_SeverityText, _MissingBack)
      : this.Table.IsChanged(key) ? new(_SeverityText, _ChangedBack)
      : default;

  private DataGridViewCellStyle CultureCellStyle(string key, string culture)
    => this.Table.GetEntry(key, culture) is not null && this.Table.Describe(key, culture) is { IsMissing: true } ? new(_SeverityText, _MissingBack)
    : this.Table.GetState(key, culture) switch {
      ResourceCellState.Missing => new(SystemColors.GrayText, _MissingBack),
      ResourceCellState.Untranslated => new(_SeverityText, _UntranslatedBack),
      _ when TranslationSuggestions.NeedsReview(this.Table, key, culture) => new(_SeverityText, _ReviewBack),
      _ when this.Table.IsChanged(key, culture) => new(_SeverityText, _ChangedBack),
      _ => default,
    };

  private string? CultureTooltip(string key, string culture)
    => this.FileTooltip(key, culture) ?? this.Table.GetState(key, culture) switch {
      ResourceCellState.Missing => $"Missing in {culture}: the neutral value shows.",
      ResourceCellState.Untranslated => $"Untranslated in {culture}: the value is the neutral one.",
      _ when TranslationSuggestions.NeedsReview(this.Table, key, culture) => "A suggestion that needs review: Edit > Accept suggestion keeps it.",
      ResourceCellState.NotApplicable when this.Table.GetEntry(key, culture) is not null => $"'{key}' is only in the {culture} file; the neutral file does not have it.",
      _ when this.Table.IsChanged(key, culture) => "Changed since the last save.",
      _ => null,
    };

  private string? TypeTooltip(string key) {
    if (this.Table.Describe(key) is not { } info)
      return null;

    var lines = new List<string> { info.TypeName ?? "System.String" };
    if (info.ReadOnlyReason is { } reason)
      lines.Add(reason);
    if (info.IconImages.Count > 0)
      lines.Add("Sizes: " + string.Join("; ", info.IconImages));
    if (info.FilePath is { } path)
      lines.Add((info.IsMissing ? "Missing: " : "File: ") + path);

    return string.Join("\n", lines);
  }

  /// <summary>The warning for a linked file that is gone, or <see langword="null"/>.</summary>
  private string? FileTooltip(string key, string culture)
    => this.Table.GetEntry(key, culture) is not null && this.Table.Describe(key, culture) is { IsMissing: true, FilePath: { } path }
      ? $"The linked file is missing: {path}. Edit > Relink file points it at the file's new place."
      : null;

  /// <summary>A small thumbnail of an image or icon value; <see langword="null"/> for other values or without a backend.</summary>
  private IImage? ValueIcon(string key, string culture) {
    if (culture.Length > 0 && this.Table.GetEntry(key, culture) is null)
      return null;

    var id = key + "\u0001" + culture;
    if (_thumbnails.TryGetValue(id, out var cached))
      return cached;

    var entry = this.Table.GetEntry(key, culture);
    var icon = entry is null ? null : ResourceThumbnails.Realize(ResourceThumbnails.Pixels(entry, this.Table.Set.Directory, 16), 16);
    _thumbnails[id] = icon;
    return icon;
  }

  private string? KeyTooltip(string key) {
    var group = ResourceTable.GroupOf(key);
    var kind = this.Table.KindOf(key);
    return kind == ResxValueKind.String ? (group.Length == 0 ? null : "Group: " + group) : $"{kind}: {this.Table.GetEntry(key)?.TypeFullName}";
  }

  private IImage? StateIcon(string key, string culture) {
    var state = this.Table.GetState(key, culture);
    if (state is not (ResourceCellState.Missing or ResourceCellState.Untranslated))
      return null;

    _stateIcons ??= (TintedIcon("Error", _MissingIcon), TintedIcon("Warning", _UntranslatedIcon));
    return state == ResourceCellState.Missing ? _stateIcons.Value.Missing : _stateIcons.Value.Untranslated;
  }

  /// <summary>A monochrome icon in a severity colour; <see langword="null"/> without a backend (headless).</summary>
  internal static IImage? TintedIcon(string key, Color color) {
    try {
      var backend = BackendRegistry.Resolve();
      var (width, height, argb) = ImageDecoder.DecodePng(DesignerIcons.Png(key, 16));
      var rgb = color.ToArgb() & 0x00FFFFFF;
      for (var i = 0; i < argb.Length; ++i)
        argb[i] = (argb[i] & unchecked((int)0xFF000000)) | rgb;

      return backend.CreateImage(width, height, argb);
    } catch (PlatformNotSupportedException) {
      return null;
    }
  }

  private int? RowHeightOf(object? item) {
    if (!this.WrapValues || item is not ResourceRow { Header: null } row)
      return null;

    // Taller rows for multi-line values: a line per explicit break and per ~40 characters, up to four.
    var longest = 1;
    foreach (var culture in _columnCultures.Prepend(""))
      if (this.Table.GetEntry(row.Key, culture) is { Kind: ResxValueKind.String or ResxValueKind.Primitive, Value: { } value })
        longest = Math.Max(longest, value.Split('\n').Sum(line => 1 + (line.Length / 40)));

    return longest == 1 ? null : 6 + (Math.Min(4, longest) * 18);
  }

  private void ApplyWrap() {
    for (var i = _NeutralColumn; i < this.Grid.Columns.Count; ++i)
      this.Grid.Columns[i].WrapText = this.WrapValues;

    if (this.Grid.Columns.Count > _CommentColumn)
      this.Grid.Columns[_CommentColumn].WrapText = this.WrapValues;
    this.Grid.Invalidate();
  }

  /// <summary>Rebuilds the rows from the table and the filter, keeping the selection.</summary>
  private void RefreshView() {
    if (this.Grid is null)
      return;

    this.RebuildColumns();
    var (selected, culture) = (this.SelectedKey, this.CurrentCulture);
    IReadOnlyList<string> keys;
    try {
      keys = this.Table.Filter(this.Filter);
    } catch (ArgumentException) {
      keys = []; // a regular expression still being typed
    }

    var rows = new List<ResourceRow>(keys.Count + 16);
    if (this.GroupByPrefix) {
      foreach (var group in keys.GroupBy(ResourceTable.GroupOf, StringComparer.Ordinal).OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase)) {
        var count = group.Count();
        rows.Add(new(group.Key, $"{(group.Key.Length == 0 ? "(no prefix)" : group.Key)}  ·  {count} {(count == 1 ? "key" : "keys")}"));
        rows.AddRange(group.OrderBy(k => k, StringComparer.OrdinalIgnoreCase).Select(k => new ResourceRow(k)));
      }
    } else
      rows.AddRange(keys.Select(k => new ResourceRow(k)));

    foreach (var column in this.Grid.Columns)
      column.SortMode = this.GroupByPrefix ? DataGridViewColumnSortMode.NotSortable : DataGridViewColumnSortMode.Automatic;

    if (this.GroupByPrefix && this.Grid.SortedColumn is not null)
      this.Grid.Sort(null, SortOrder.None);

    this.Grid.Items.Clear();
    this.Grid.Items.AddRange(rows);
    if (selected is not null)
      this.SelectCell(selected, culture);

    this.UpdateState(keys.Count);
    this.RefreshGallery(keys);
    this.UpdateDetails();
  }

  private void RefreshGallery(IReadOnlyList<string> keys) {
    if (!this.Gallery)
      return;

    _galleryImages = new ImageList(_GalleryEdge);
    _galleryView.Items.Clear();
    _galleryView.LargeImageList = _galleryImages;
    var directory = this.Table.Set.Directory;
    foreach (var key in keys) {
      if (this.Table.GetEntry(key) is not { } entry)
        continue;

      var info = ResourceValues.Describe(entry, directory);
      if (info.Type is not (ResourceValueType.Image or ResourceValueType.Icon))
        continue;

      var item = new ListViewItem(key) { Tag = key };
      if (ResourceThumbnails.Pixels(entry, directory, _GalleryEdge) is { } pixels) {
        _galleryImages.Add(key, pixels);
        item.ImageKey = key;
      }

      _galleryView.Items.Add(item);
    }
  }

  /// <summary>Fills the details pane for the selected resource: a typed editor per language, and file and image facts.</summary>
  private void UpdateDetails() {
    var key = this.SelectedKey;
    if (key == _detailsKey && key is not null && this.Details.Rows.Count > 0) {
      this.Details.Invalidate();
      return;
    }

    _detailsKey = key;
    this.Details.ClearRows();
    this.ShowPreview(null);
    if (key is null || this.Table.Describe(key) is not { } info)
      return;

    this.Details.AddRow(new PropertyGridRow("Key", () => key) { Category = "Resource" });
    this.Details.AddRow(new PropertyGridRow("Type", () => info.TypeName ?? "System.String") { Category = "Resource", Description = ResourceValueInfo.TypeLabel(info.Type) });
    if (info.ReadOnlyReason is { } reason)
      this.Details.AddRow(new PropertyGridRow("Read-only", () => reason) { Category = "Resource" });

    foreach (var culture in _columnCultures.Prepend("")) {
      var name = culture;
      if (name.Length > 0 && this.Table.GetEntry(key, name) is null && info.Type is not (ResourceValueType.Text or ResourceValueType.Number or ResourceValueType.Boolean or ResourceValueType.Color))
        continue;

      this.Details.AddRow(this.ValueRow(key, name, info));
    }

    if (info.FilePath is { } path)
      this.Details.AddRow(new PropertyGridRow("File", () => path, _ => { }) {
        Category = "File",
        Editor = PropertyGridEditor.Custom,
        EditValue = _ => this.Relink() ? this.Table.Describe(key)?.FilePath : null,
        ErrorText = info.IsMissing ? "The file is missing; … relinks it." : null,
        Description = "The linked file; … points the resource at another file.",
      });
    if (info.Length is { } length)
      this.Details.AddRow(new PropertyGridRow("Size", () => length.ToString("N0", CultureInfo.InvariantCulture) + " bytes") { Category = "File" });
    if (info.Image is { } image)
      this.Details.AddRow(new PropertyGridRow("Image", () => image.ToString()) { Category = "File" });
    for (var i = 0; i < info.IconImages.Count; ++i) {
      var icon = info.IconImages[i];
      this.Details.AddRow(new PropertyGridRow($"Icon {i + 1}", () => icon.ToString()) { Category = "Icon sizes" });
    }

    if (this.Table.GetEntry(key) is { } neutral && info.Type is ResourceValueType.Image or ResourceValueType.Icon
        && ResourceThumbnails.Preview(neutral, this.Table.Set.Directory) is { } preview) {
      this.ShowPreview(preview);
    }
  }

  // The dock layout gives a hidden control its height too, so the preview collapses as well as hides.
  private void ShowPreview(IImage? image) {
    _preview.Image = image;
    _preview.Height = image is null ? 0 : _PreviewHeight;
    _preview.Visible = image is not null;
  }

  /// <summary>One language's value as a row with the editor its type needs.</summary>
  private PropertyGridRow ValueRow(string key, string culture, ResourceValueInfo info) {
    var label = culture.Length == 0 ? "Neutral" : culture;
    var editable = info.Type is ResourceValueType.Text or ResourceValueType.Number or ResourceValueType.Boolean or ResourceValueType.Color or ResourceValueType.Other;
    var row = new PropertyGridRow(label, () => this.DetailsText(key, culture, info), editable ? v => this.Try(() => this.SetTyped(key, culture, info.Type == ResourceValueType.Color ? ResourceValues.ColorToHex(v) ?? v : v)) : null) {
      Category = "Values",
      Editor = info.Type switch {
        ResourceValueType.Number => PropertyGridEditor.Number,
        ResourceValueType.Boolean => PropertyGridEditor.Boolean,
        ResourceValueType.Color => PropertyGridEditor.Color,
        _ => PropertyGridEditor.Text,
      },
      Description = culture.Length == 0 ? "The neutral value." : $"The value in {culture}; empty when the neutral value shows.",
    };
    if (info.Type is ResourceValueType.Number or ResourceValueType.Boolean or ResourceValueType.Color)
      row.Validate = v => ResourceValues.Normalize(info.Type, info.TypeName, info.Type == ResourceValueType.Color ? ResourceValues.ColorToHex(v) ?? v : v, out var error) is null ? error : null;

    return row;
  }

  private string DetailsText(string key, string culture, ResourceValueInfo info) {
    var entry = this.Table.GetEntry(key, culture);
    if (entry is null)
      return "";

    return info.Type switch {
      ResourceValueType.Color => ResourceValues.ColorToHex(entry.Value) ?? entry.Value ?? "",
      ResourceValueType.Image or ResourceValueType.Icon or ResourceValueType.File or ResourceValueType.TextFile or ResourceValueType.Opaque => DisplayOf(entry),
      _ => entry.Value ?? "",
    };
  }

  /// <summary>Selects a key's row and makes a culture's column current (empty: neutral; <see langword="null"/>: keep the column).</summary>
  /// <returns>Whether the key is shown.</returns>
  public bool SelectCell(string? key, string? culture) {
    if (key is null)
      return false;

    for (var i = 0; i < this.Grid.Items.Count; ++i)
      if (this.Grid.Items[i] is ResourceRow { Header: null } row && row.Key == key) {
        this.Grid.SelectedRowIndex = i;
        if (this.ColumnOf(culture) is >= 0 and var column && culture is not null)
          this.Grid.CurrentColumnIndex = column;

        this.Grid.EnsureVisible(i);
        return true;
      }

    return false;
  }

  private bool SelectFirstMatch() {
    if (string.IsNullOrEmpty(this.Filter.Search))
      return false;

    IReadOnlyList<ResourceMatch> matches;
    try {
      matches = this.Table.Search(this.Filter.Search, this.Filter.UseRegex);
    } catch (ArgumentException) {
      return false;
    }

    var visible = this.VisibleKeys.ToHashSet(StringComparer.Ordinal);
    var match = this.VisibleKeys.Select(k => matches.FirstOrDefault(m => m.Key == k)).FirstOrDefault(m => m is not null && visible.Contains(m.Key));
    if (match is null)
      return false;

    this.SelectCell(match.Key, match.Culture ?? (match.InComment ? null : ""));
    if (match.Culture is null)
      this.Grid.CurrentColumnIndex = match.InKey ? _KeyColumn : _CommentColumn;

    return true;
  }

  private void RebuildStatistics() {
    foreach (var item in _statLabels.Values.Cast<ToolStripItem>().Concat(_statBars.Values))
      _statusStrip.Items.Remove(item);

    _statLabels.Clear();
    _statBars.Clear();
    foreach (var culture in _columnCultures) {
      var bar = new ToolStripProgressBarItem { Width = 60, Minimum = 0, Maximum = 100 };
      var label = new ToolStripStatusLabel();
      _statBars[culture] = bar;
      _statLabels[culture] = label;
      _statusStrip.Items.Add(label);
      _statusStrip.Items.Add(bar);
    }
  }

  private void UpdateState(int shown) {
    var total = this.Table.Keys.Count;
    _status.Text = shown == total ? $"{total} {(total == 1 ? "key" : "keys")}" : $"{shown} of {total} keys shown";
    foreach (var culture in _columnCultures) {
      var ratio = this.Table.TranslatedRatio(culture);
      var strings = this.Table.Neutral.Entries.Count(e => e.Kind == ResxValueKind.String);
      var percent = (int)Math.Round(ratio * 100);
      _statLabels[culture].Text = $"{culture} {percent} % ({(int)Math.Round(ratio * strings)}/{strings})";
      _statBars[culture].Value = percent;
    }

    _undo.Enabled = _undoButton.Enabled = this.Table.CanUndo;
    _redo.Enabled = _redoButton.Enabled = this.Table.CanRedo;
    _undo.Text = this.Table.UndoDescription is { } u ? $"&Undo {u}" : "&Undo";
    _redo.Text = this.Table.RedoDescription is { } r ? $"&Redo {r}" : "&Redo";
    _undoButton.ToolTipText = this.Table.UndoDescription is { } ut ? $"Undo {ut} (Ctrl+Z)" : "Undo (Ctrl+Z)";
    _redoButton.ToolTipText = this.Table.RedoDescription is { } rt ? $"Redo {rt} (Ctrl+Y)" : "Redo (Ctrl+Y)";
    _save.Enabled = _saveButton.Enabled = this.Table.IsDirty;
    this.Text = $"{this.Table.Set.BaseName}.resx{(this.Table.IsDirty ? " *" : "")} - {AppName}";
    this.SyncShowChoices();
  }

  #endregion

  #region Chrome

  private const string _ShowAll = "All keys";
  private const string _ShowMissingAny = "Missing in any language";
  private const string _ShowChanged = "Changed since save";
  private const string _ShowMissingIn = "Missing in ";
  private static readonly (string Caption, ResxValueKind? Kind)[] _Kinds = [
    ("All types", null), ("Text", ResxValueKind.String), ("Typed values", ResxValueKind.Primitive), ("Images and bytes", ResxValueKind.ByteArray), ("Linked files", ResxValueKind.FileReference),
  ];

  private void SyncShowChoices() {
    var choices = new List<string> { _ShowAll, _ShowMissingAny };
    choices.AddRange(_columnCultures.Select(c => _ShowMissingIn + c));
    choices.Add(_ShowChanged);
    if (_show.Items.Count == choices.Count && _show.Items.Cast<string>().SequenceEqual(choices))
      return;

    _syncingFilter = true;
    _show.Items.Clear();
    foreach (var choice in choices)
      _show.Items.Add(choice);

    _syncingFilter = false;
    this.SyncFilterControls();
  }

  private void SyncFilterControls() {
    _syncingFilter = true;
    try {
      var filter = this.Filter;
      var show = filter switch {
        { ChangedOnly: true } => _ShowChanged,
        { Missing: ResourceMissingFilter.AnyCulture } => _ShowMissingAny,
        { Missing: ResourceMissingFilter.SelectedCulture, Culture: { } c } => _ShowMissingIn + c,
        _ => _ShowAll,
      };
      if (_show.Items.Contains(show))
        _show.SelectedItem = show;

      var kind = Array.FindIndex(_Kinds, k => k.Kind == filter.Kind);
      if (kind >= 0 && _kind.Items.Count > kind)
        _kind.SelectedIndex = kind;

      if (_search.Text != filter.Search)
        _search.Text = filter.Search;

      _regexButton.Checked = filter.UseRegex;
    } finally {
      _syncingFilter = false;
    }
  }

  private void OnFilterControlsChanged() {
    if (_syncingFilter)
      return;

    var show = _show.SelectedItem as string ?? _ShowAll;
    var filter = new ResourceFilter(
      show == _ShowMissingAny ? ResourceMissingFilter.AnyCulture : show.StartsWith(_ShowMissingIn, StringComparison.Ordinal) ? ResourceMissingFilter.SelectedCulture : ResourceMissingFilter.All,
      show.StartsWith(_ShowMissingIn, StringComparison.Ordinal) ? show[_ShowMissingIn.Length..] : null,
      show == _ShowChanged,
      _search.Text,
      _regexButton.Checked,
      _kind.SelectedIndex > 0 ? _Kinds[_kind.SelectedIndex].Kind : null);
    if (filter == this.Filter)
      return;

    var searchChanged = filter.Search != this.Filter.Search || filter.UseRegex != this.Filter.UseRegex;
    this.Filter = filter;
    if (searchChanged)
      this.SelectFirstMatch();
  }

  private ToolStrip BuildToolStrip() {
    _saveButton.ImageList = _undoButton.ImageList = _redoButton.ImageList = _icons;
    _saveButton.ImageKey = "Save";
    _undoButton.ImageKey = "Undo";
    _redoButton.ImageKey = "Redo";
    _saveButton.Click += (_, _) => this.Save();
    _undoButton.Click += (_, _) => this.Undo();
    _redoButton.Click += (_, _) => this.Redo();

    ToolStripButton Button(string text, string icon, string tip, Action click) {
      var button = new ToolStripButton(text) { ImageList = _icons, ImageKey = icon, ToolTipText = tip };
      button.Click += (_, _) => click();
      return button;
    }

    foreach (var (caption, _) in _Kinds)
      _kind.Items.Add(caption);
    _kind.SelectedIndex = 0;
    _show.SelectedIndexChanged += (_, _) => this.OnFilterControlsChanged();
    _kind.SelectedIndexChanged += (_, _) => this.OnFilterControlsChanged();
    _search.TextChanged += (_, _) => this.OnFilterControlsChanged();
    _search.SearchCommitted += (_, _) => this.SelectFirstMatch();
    _regexButton.CheckedChanged += (_, _) => this.OnFilterControlsChanged();

    _addCulture.SelectedCultureChanged += (_, _) => {
      if (_addCulture.SelectedCulture is { } entry && !_columnCultures.Contains(entry.Name, StringComparer.OrdinalIgnoreCase))
        this.AddCulture(entry.Name);
    };
    // The flags load once per process, when a window is shown.
    this.Load += (_, _) => _addCulture.Flags = _Flags.Value;

    var strip = new ToolStrip { Dock = DockStyle.Top };
    strip.Items.Add(_saveButton);
    strip.Items.Add(_undoButton);
    strip.Items.Add(_redoButton);
    strip.Items.Add(new ToolStripSeparator());
    strip.Items.Add(Button("Add", "New", "Add a resource", () => this.AddKey()));
    strip.Items.Add(Button("Duplicate", "Copy", "Copy the selected resource with all its translations", () => this.DuplicateKey()));
    strip.Items.Add(Button("Remove", "Delete", "Remove the selected resource from every language", () => this.RemoveKey()));
    strip.Items.Add(new ToolStripSeparator());
    strip.Items.Add(new ToolStripControlHost(_addCulture) { ToolTipText = "Add a language column", HostWidth = 190 });
    strip.Items.Add(Button("", "Delete", "Remove the current language column", () => this.RemoveCulture()));
    strip.Items.Add(new ToolStripSeparator());
    strip.Items.Add(new ToolStripControlHost(_show) { ToolTipText = "Which keys to show", HostWidth = 190 });
    strip.Items.Add(new ToolStripControlHost(_kind) { ToolTipText = "Which kind of value to show", HostWidth = 130 });
    strip.Items.Add(new ToolStripControlHost(_search) { HostWidth = 260 });
    strip.Items.Add(_regexButton);
    return strip;
  }

  private MenuStrip BuildMenu() {
    _save.Click += (_, _) => this.Save();
    var close = new ToolStripMenuItem("&Close");
    close.Click += (_, _) => this.Close();
    var import = new ToolStripMenuItem("&Import translations...");
    import.Click += (_, _) => this.Import();
    var export = new ToolStripMenuItem("&Export translations");
    foreach (var (caption, format) in new[] { ("&CSV (all languages)...", ResourceExchangeFormat.Csv), ("XLIFF &1.2 (current language)...", ResourceExchangeFormat.Xliff12), ("XLIFF &2.0 (current language)...", ResourceExchangeFormat.Xliff20) }) {
      var item = new ToolStripMenuItem(caption);
      item.Click += (_, _) => this.Export(format);
      export.DropDownItems.Add(item);
    }

    var file = new ToolStripMenuItem("&File");
    file.DropDownItems.Add(_save);
    file.DropDownItems.Add(new ToolStripSeparator());
    file.DropDownItems.Add(import);
    file.DropDownItems.Add(export);
    file.DropDownItems.Add(new ToolStripSeparator());
    file.DropDownItems.Add(close);

    _undo.Click += (_, _) => {
      if (!this.Grid.IsEditing)
        this.Undo();
    };
    _redo.Click += (_, _) => {
      if (!this.Grid.IsEditing)
        this.Redo();
    };

    ToolStripMenuItem Item(string text, Action click, Keys keys = Keys.None) {
      var item = new ToolStripMenuItem(text) { ShortcutKeys = keys };
      item.Click += (_, _) => click();
      return item;
    }

    var edit = new ToolStripMenuItem("&Edit");
    edit.DropDownItems.Add(_undo);
    edit.DropDownItems.Add(_redo);
    edit.DropDownItems.Add(new ToolStripSeparator());
    edit.DropDownItems.Add(Item("&Edit value in a window...", () => this.EditInWindow(), Keys.Control | Keys.Enter));
    edit.DropDownItems.Add(new ToolStripSeparator());
    edit.DropDownItems.Add(Item("&Add resource...", () => this.AddKey(), Keys.Control | Keys.N));
    edit.DropDownItems.Add(Item("D&uplicate resource...", () => this.DuplicateKey(), Keys.Control | Keys.D));
    edit.DropDownItems.Add(Item("Re&name resource...", () => _ = this.RenameKey()));
    if (_code is not null)
      edit.DropDownItems.Add(Item("Find &usages", () => _ = this.FindUsagesAsync(), Keys.Shift | Keys.F12));
    edit.DropDownItems.Add(Item("Re&move resource", () => this.RemoveKey()));
    edit.DropDownItems.Add(new ToolStripSeparator());
    edit.DropDownItems.Add(Item("&Find", () => _search.Focus(), Keys.Control | Keys.F));
    edit.DropDownItems.Add(new ToolStripSeparator());
    edit.DropDownItems.Add(Item("Add &files...", () => this.AddFiles()));
    edit.DropDownItems.Add(Item("Re&place from file...", () => this.ReplaceFromFile()));
    edit.DropDownItems.Add(Item("E&xport to file...", () => this.ExportValue()));
    edit.DropDownItems.Add(Item("Re&link file...", () => this.Relink()));
    edit.DropDownItems.Add(Item("Open containing fol&der", () => this.OpenContainingFolder()));
    if (this.SuggestionProvider is { } provider) {
      _suggestItems.Add(Item($"&Suggest translations ({provider.Name})", () => _ = this.SuggestAsync(), Keys.Control | Keys.T));
      _suggestItems.Add(Item("Acce&pt suggestion", () => this.AcceptSuggestion()));
      edit.DropDownItems.Add(new ToolStripSeparator());
      foreach (var item in _suggestItems)
        edit.DropDownItems.Add(item);
    }

    var language = new ToolStripMenuItem("&Language");
    language.DropDownItems.Add(Item("&Add language...", () => _addCulture.ShowDropDown()));
    language.DropDownItems.Add(Item("&Remove current language", () => this.RemoveCulture()));

    _group.CheckedChanged += (_, _) => this.RefreshView();
    _wrap.CheckedChanged += (_, _) => this.ApplyWrap();
    var view = new ToolStripMenuItem("&View");
    view.DropDownItems.Add(_group);
    view.DropDownItems.Add(_wrap);
    view.DropDownItems.Add(_gallery);
    view.DropDownItems.Add(new ToolStripSeparator());
    view.DropDownItems.Add(_embed);
    _gallery.CheckedChanged += (_, _) => {
      _galleryView.Visible = this.Gallery;
      this.Grid.Visible = !this.Gallery;
      this.RefreshView();
    };

    var menu = new MenuStrip { Dock = DockStyle.Top };
    menu.Items.Add(file);
    menu.Items.Add(edit);
    menu.Items.Add(language);
    menu.Items.Add(view);
    return menu;
  }

  #endregion
}
