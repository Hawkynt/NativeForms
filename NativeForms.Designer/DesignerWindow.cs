using System.Drawing;
using Hawkynt.NativeForms.ComponentModel;
using Hawkynt.NativeForms.Design;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Designer;

/// <summary>
/// The designer's main window: a menu, the toolbox on the left, the design surface (with its component
/// tray) in the middle, and the outline over the property and events grid on the right. It edits one
/// <see cref="DesignerSession"/> at a time and asks through <see cref="IDesignerPrompts"/> before it
/// loses unsaved changes.
/// </summary>
internal sealed class DesignerWindow : Form {
  /// <summary>The application name, as the title shows it.</summary>
  public const string AppName = "NativeForms Designer";

  /// <summary>How often the open files are checked for changes made by another program, in milliseconds.</summary>
  public const int WatchInterval = 1000;

  private static readonly Point _ToolboxDropOffset = new(8, 8);

  private readonly IDesignerPrompts _prompts;
  private readonly Panel _surfaceHost = new() { Dock = DockStyle.Fill, AutoScroll = true };
  private readonly Panel _outlineHost = new() { Dock = DockStyle.Fill };
  private readonly Panel _inspectorHost = new() { Dock = DockStyle.Fill };
  private readonly Panel _toolboxHost = new() { Dock = DockStyle.Fill };
  private readonly DesignerCatalog _baseCatalog;
  private readonly bool _loadProjectCatalogs;
  private readonly Dictionary<string, DesignerCatalog> _projectCatalogs = new(StringComparer.Ordinal);
  private readonly ToolStripStatusLabel _status = new() { Spring = true };
  private readonly ToolStripStatusLabel _findings = new();
  private readonly ToolStripMenuItem _rules = new("&Rules");
  private readonly ToolStripMenuItem _save = new("&Save") { ShortcutKeys = Keys.Control | Keys.S };
  private readonly ToolStripMenuItem _saveAs = new("Save &As...");
  // Undo, redo and delete are the surface's own keys while it has the focus; as menu shortcuts they would
  // also fire inside the property grid's editors.
  private readonly ToolStripMenuItem _undo = new("&Undo") { ShortcutKeyDisplayString = "Ctrl+Z" };
  private readonly ToolStripMenuItem _redo = new("&Redo") { ShortcutKeyDisplayString = "Ctrl+Y" };
  private readonly ToolStripMenuItem _delete = new("&Delete") { ShortcutKeyDisplayString = "Del" };
  private readonly Timer _watch = new() { Interval = WatchInterval };
  private readonly string? _settingsPath;
  private readonly ToolStripMenuItem _themeMenu = new("&Theme");
  private readonly ToolStripMenuItem _accentMenu = new("&Accent");
  private readonly ToolStripMenuItem _previewMenu = new("Form &preview");
  private readonly ToolStripMenuItem _serveMcp = new("Serve over &MCP") { CheckOnClick = false };
  private readonly ToolStripMenuItem _copyMcpToken = new("Copy MCP &token") { Enabled = false };
  private bool _checking;

  /// <summary>Builds the window with an empty workspace.</summary>
  /// <param name="prompts">How the window asks the user.</param>
  /// <param name="catalog">The toolkit's catalog (plus any fixed third-party ones).</param>
  /// <param name="loadProjectCatalogs">Whether opening a form also loads the controls of its project and the libraries it references into the toolbox (<see cref="ProjectCatalog"/>).</param>
  /// <param name="settings">The user's settings (theme, accent, form preview); the defaults when <see langword="null"/>.</param>
  /// <param name="settingsPath">Where a changed setting is saved; nowhere when <see langword="null"/>.</param>
  /// <param name="desktop">Reads the desktop's theme; <see cref="Application.SystemTheme"/> by default.</param>
  public DesignerWindow(IDesignerPrompts prompts, DesignerCatalog catalog, bool loadProjectCatalogs = true, DesignerSettings? settings = null, string? settingsPath = null, Func<ITheme>? desktop = null) {
    ArgumentNullException.ThrowIfNull(prompts);
    ArgumentNullException.ThrowIfNull(catalog);
    _prompts = prompts;
    this.Appearance = new(settings ?? new(), desktop);
    _settingsPath = settingsPath;
    this.Catalog = catalog;
    this.ClientSize = new(1200, 760);
    this.StartPosition = FormStartPosition.CenterScreen;

    _baseCatalog = catalog;
    _loadProjectCatalogs = loadProjectCatalogs;
    this.Toolbox = this.NewToolbox(catalog);
    _toolboxHost.Controls.Add(this.Toolbox);

    var side = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, SplitterDistance = 240 };
    side.Panel1.Controls.Add(_outlineHost);
    side.Panel2.Controls.Add(_inspectorHost);

    var right = new SplitContainer { Dock = DockStyle.Fill, FixedPanel = FixedPanel.Panel2, SplitterDistance = 640 };
    right.Panel1.Controls.Add(_surfaceHost);
    right.Panel2.Controls.Add(side);

    var main = new SplitContainer { Dock = DockStyle.Fill, FixedPanel = FixedPanel.Panel1, SplitterDistance = 200 };
    main.Panel1.Controls.Add(_toolboxHost);
    main.Panel2.Controls.Add(right);

    var status = new StatusStrip { Dock = DockStyle.Bottom };
    status.Items.Add(_status);
    status.Items.Add(_findings);

    this.Controls.Add(main);
    this.Controls.Add(status);
    this.Controls.Add(this.BuildMenu());

    _watch.Tick += (_, _) => this.CheckExternalChanges();
    this.Load += (_, _) => {
      _watch.Start();
      this.ApplyAppearance();
      Application.SystemThemeChanged += this.OnSystemThemeChanged;
    };
    this.FormClosing += (_, e) => {
      if (!this.ConfirmDiscard())
        e.Cancel = true;
    };
    this.Mcp = new(this);
    this.FormClosed += (_, _) => {
      _ = this.Mcp.StopAsync();
      _watch.Stop();
      Application.SystemThemeChanged -= this.OnSystemThemeChanged;
    };
    this.UpdateState();
  }

  /// <summary>The catalog the toolbox and the surface use: the one given, plus the open form's project catalog.</summary>
  public DesignerCatalog Catalog { get; private set; }

  /// <summary>The open document, or <see langword="null"/>.</summary>
  public DesignerSession? Session { get; private set; }

  /// <summary>The toolbox; it is rebuilt when a form of another project opens.</summary>
  public ToolboxView Toolbox { get; private set; }

  /// <summary>The surface of the open document, or <see langword="null"/>.</summary>
  public DesignSurface? Surface { get; private set; }

  /// <summary>The surface view, or <see langword="null"/>.</summary>
  public DesignSurfaceView? SurfaceView { get; private set; }

  /// <summary>The property and events grid, or <see langword="null"/>.</summary>
  public DesignInspectorView? InspectorView { get; private set; }

  /// <summary>The outline, or <see langword="null"/>.</summary>
  public DesignOutlineView? OutlineView { get; private set; }

  /// <summary>The status line.</summary>
  public string StatusText => _status.Text;

  /// <summary>The in-app MCP server (Tools &gt; Serve over MCP).</summary>
  public DesignerMcpService Mcp { get; }

  /// <summary>Tools &gt; Serve over MCP: checked while the open form is served.</summary>
  public ToolStripMenuItem ServeMcpMenu => _serveMcp;

  /// <summary>
  /// Starts or stops serving the open form to MCP clients. Starting copies the session token to the clipboard and
  /// shows the endpoint in the status line.
  /// </summary>
  public async Task ToggleMcpAsync() {
    if (this.Mcp.IsServing) {
      await this.Mcp.StopAsync();
      _status.Text = "Stopped serving over MCP.";
    } else if (this.Mcp.Start() is { } error)
      this.ShowError(error);
    else if (this.Mcp.Http is { } http) {
      var copied = TryCopy(http.Token);
      _status.Text = $"Serving over MCP at {http.Endpoint}" + (copied ? "; the token is on the clipboard." : ".");
    }

    _serveMcp.Checked = this.Mcp.IsServing;
    _copyMcpToken.Enabled = this.Mcp.IsServing;
  }

  private static bool TryCopy(string text) {
    try {
      Clipboard.SetText(text);
      return true;
    } catch (Exception e) when (e is InvalidOperationException or NotSupportedException or PlatformNotSupportedException) {
      return false;
    }
  }

  /// <summary>The rule findings' summary in the status bar (<c>1 warning, 2 suggestions</c>), empty when there are none.</summary>
  public string FindingsText => _findings.Text;

  /// <summary>The <c>Rules</c> menu: one item per finding (selecting it selects the component), with its fixes as sub-items.</summary>
  public ToolStripMenuItem RulesMenu => _rules;

  /// <summary>The designer rules over the open document, with the severities of its <c>.editorconfig</c>; <see langword="null"/> without a document.</summary>
  public DesignRuleEngine? Rules { get; private set; }

  /// <summary>Applies a rule finding's fix: one undo step.</summary>
  /// <returns>Whether the document changed.</returns>
  public bool ApplyFix(DesignFix fix) {
    ArgumentNullException.ThrowIfNull(fix);
    if (this.Rules is not { } rules)
      return false;

    var result = rules.ApplyFix(fix);
    this.ShowError(result.Error);
    return result.Changed;
  }

  /// <summary>The theme settings and their effect (<see cref="Application.Theme"/>, the form preview).</summary>
  public DesignerAppearance Appearance { get; }

  /// <summary>View &gt; Theme: System, Light, Dark; disabled on a high-contrast desktop.</summary>
  public ToolStripMenuItem ThemeMenu => _themeMenu;

  /// <summary>View &gt; Accent: the desktop's, or one of <see cref="DesignerAppearance.Accents"/>.</summary>
  public ToolStripMenuItem AccentMenu => _accentMenu;

  /// <summary>View &gt; Form preview: the theme the surface shows the form in.</summary>
  public ToolStripMenuItem PreviewMenu => _previewMenu;

  /// <summary>Switches the designer's theme at once and remembers it.</summary>
  public void SetTheme(DesignerThemeChoice theme) {
    this.Appearance.Settings.Theme = theme;
    this.SettingsChanged();
  }

  /// <summary>Switches the accent colour (<see langword="null"/>: the desktop's) and remembers it.</summary>
  public void SetAccent(Color? accent) {
    this.Appearance.Settings.Accent = accent;
    this.SettingsChanged();
  }

  /// <summary>Switches the theme the surface previews the form in; the rest of the window keeps its theme.</summary>
  public void SetFormPreview(DesignerThemeChoice preview) {
    this.Appearance.Settings.FormPreview = preview;
    this.SettingsChanged(chrome: false);
  }

  private void SettingsChanged(bool chrome = true) {
    if (chrome)
      this.ApplyAppearance();
    else {
      if (this.SurfaceView is { } view)
        view.FormTheme = this.Appearance.FormTheme;

      this.ApplyMenuChecks();
    }

    if (_settingsPath is { } path)
      this.Appearance.Settings.Save(path);
  }

  private void OnSystemThemeChanged(object? sender, EventArgs e) => this.ApplyAppearance();

  /// <summary>Puts the settings into effect and updates the View menu's checks.</summary>
  private void ApplyAppearance() {
    this.Appearance.Apply();
    if (this.SurfaceView is { } view)
      view.FormTheme = this.Appearance.FormTheme;

    var highContrast = this.Appearance.IsHighContrast;
    _themeMenu.Enabled = !highContrast;
    _accentMenu.Enabled = !highContrast;
    _themeMenu.ToolTipText = highContrast ? "High contrast is on: the designer uses the desktop's theme." : null;
    this.ApplyMenuChecks();
  }

  private ToolStripMenuItem BuildViewMenu() {
    foreach (var (text, choice) in (ReadOnlySpan<(string, DesignerThemeChoice)>)[("&System", DesignerThemeChoice.System), ("&Light", DesignerThemeChoice.Light), ("&Dark", DesignerThemeChoice.Dark)]) {
      var theme = new ToolStripMenuItem(text) { Tag = choice };
      theme.Click += (_, _) => this.SetTheme(choice);
      _themeMenu.DropDownItems.Add(theme);
      var preview = new ToolStripMenuItem(text) { Tag = choice };
      preview.Click += (_, _) => this.SetFormPreview(choice);
      _previewMenu.DropDownItems.Add(preview);
    }

    var system = new ToolStripMenuItem("&System") { Tag = null };
    system.Click += (_, _) => this.SetAccent(null);
    _accentMenu.DropDownItems.Add(system);
    _accentMenu.DropDownItems.Add(new ToolStripSeparator());
    foreach (var (name, color) in DesignerAppearance.Accents) {
      var accent = new ToolStripMenuItem(name) { Tag = color };
      accent.Click += (_, _) => this.SetAccent(color);
      _accentMenu.DropDownItems.Add(accent);
    }

    var view = new ToolStripMenuItem("&View");
    view.DropDownItems.Add(_themeMenu);
    view.DropDownItems.Add(_accentMenu);
    view.DropDownItems.Add(new ToolStripSeparator());
    view.DropDownItems.Add(_previewMenu);
    this.ApplyMenuChecks();
    return view;
  }

  /// <summary>Sets the View menu's checks without touching <see cref="Application.Theme"/> (the window applies the theme when it loads).</summary>
  private void ApplyMenuChecks() {
    var settings = this.Appearance.Settings;
    foreach (var item in _themeMenu.DropDownItems.OfType<ToolStripMenuItem>())
      item.Checked = item.Tag is DesignerThemeChoice choice && choice == settings.Theme;
    foreach (var item in _accentMenu.DropDownItems.OfType<ToolStripMenuItem>())
      item.Checked = Equals(item.Tag as Color?, settings.Accent);
    foreach (var item in _previewMenu.DropDownItems.OfType<ToolStripMenuItem>())
      item.Checked = item.Tag is DesignerThemeChoice choice && choice == settings.FormPreview;
  }

  /// <summary>The title the window shows: the document, a <c>*</c> while it has unsaved changes, and the app.</summary>
  public static string TitleOf(DesignerSession? session)
    => session is null ? AppName : $"{session.DisplayName}{(session.IsDirty ? "*" : "")} - {AppName}";

  /// <summary>Opens a form from either of its files, after offering to save the open one.</summary>
  /// <returns>Whether it opened; a failure is shown to the user.</returns>
  public bool Open(string file, string? project = null) {
    ArgumentNullException.ThrowIfNull(file);
    if (file.EndsWith(".resx", StringComparison.OrdinalIgnoreCase))
      return this.OpenResources(file);

    if (!this.ConfirmDiscard())
      return false;

    DesignerSession session;
    try {
      session = DesignerSession.Open(file, project);
    } catch (DesignerException e) {
      _prompts.ShowError(e.Message);
      return false;
    }

    this.Show(session);
    return true;
  }

  /// <summary>Opens a resource file with all its languages in a resource editor window beside this one.</summary>
  private bool OpenResources(string file) {
    try {
      ResourceEditorWindow.Open(new ResourceEditorDialogs(), file, ResourceEditorWindow.Providers.Create(this.Appearance.Settings.TranslationProvider), WorkspaceCodeScope.For(file)).Show();
      return true;
    } catch (Exception e) when (e is IOException or UnauthorizedAccessException or FormatException) {
      _prompts.ShowError($"{Path.GetFileName(file)} could not be opened: {e.Message}");
      return false;
    }
  }

  /// <summary>Asks for a form and opens it.</summary>
  public bool OpenWithPrompt() => _prompts.AskOpenFile() is { } file && this.Open(file);

  /// <summary>
  /// File &gt; New: after offering to save the open form, asks for the name, namespace, base type and folder,
  /// writes the two files as the item template does, and opens them.
  /// </summary>
  /// <returns>Whether a new form was created and opened; a failure is shown to the user.</returns>
  public bool NewForm() {
    if (!this.ConfirmDiscard())
      return false;

    var folder = this.Session is { } session ? Path.GetDirectoryName(session.Paths.DesignerFile)! : Environment.CurrentDirectory;
    var project = this.Session?.Paths.Project ?? DesignerPaths.FindProject(folder);
    if (_prompts.AskNewForm(folder, FormFiles.DefaultNamespace(project)) is not { } request)
      return false;

    DesignerPaths paths;
    try {
      paths = FormFiles.Create(request);
    } catch (DesignerException e) {
      _prompts.ShowError(e.Message);
      return false;
    }

    try {
      this.Show(DesignerSession.Open(paths));
    } catch (DesignerException e) {
      _prompts.ShowError(e.Message);
      return false;
    }

    _status.Text = $"Created {Path.GetFileName(paths.DesignerFile)} and {Path.GetFileName(paths.CodeFile)}";
    return true;
  }

  /// <summary>File &gt; Save As: writes both halves under a new name, renaming the type, and goes on editing the new files.</summary>
  /// <returns>Whether it was saved; a failure is shown to the user.</returns>
  public bool SaveAs() {
    if (this.Session is not { } session || _prompts.AskSaveAsFile(session.Paths.DesignerFile) is not { } file)
      return false;

    return this.SaveAs(file);
  }

  /// <summary>Writes both halves under the name of <paramref name="file"/> and goes on editing them.</summary>
  public bool SaveAs(string file) {
    ArgumentNullException.ThrowIfNull(file);
    if (this.Session is not { } session)
      return false;

    try {
      var saved = session.SaveAs(file);
      if (!ReferenceEquals(saved, session))
        this.Show(saved);
      _status.Text = "Saved as " + saved.DisplayName;
      return true;
    } catch (DesignerException e) {
      _prompts.ShowError(e.Message);
      return false;
    }
  }

  /// <summary>Saves the open document.</summary>
  /// <returns>Whether everything was saved; a failure is shown to the user.</returns>
  public bool Save() {
    if (this.Session is not { } session)
      return true;

    try {
      var relocation = session.Save();
      var report = relocation.Summary(Path.GetFileName(session.Paths.CodeFile));
      _status.Text = "Saved " + session.DisplayName + (report.Length > 0 ? ". " + report : "");
      return true;
    } catch (DesignerException e) {
      _prompts.ShowError(e.Message);
      return false;
    }
  }

  /// <summary>
  /// Asks whether to save unsaved changes before they would be lost (closing the window or opening
  /// another form), and saves when told to.
  /// </summary>
  /// <returns>Whether to go on: nothing unsaved, saved, or discarded; <see langword="false"/> when cancelled or the save failed.</returns>
  public bool ConfirmDiscard() {
    if (this.Session is not { IsDirty: true } session)
      return true;

    return _prompts.AskSaveChanges(session.DisplayName) switch {
      SaveChoice.Save => this.Save(),
      SaveChoice.Discard => true,
      _ => false,
    };
  }

  /// <summary>
  /// Looks for changes another program made to the open files: a clean document reloads; a dirty one
  /// merges them with its own (three-way), and only when both changed the same lines asks whether to
  /// reload or keep the designer's version.
  /// </summary>
  /// <returns>Whether the document was reloaded or the changes were merged.</returns>
  public bool CheckExternalChanges() {
    if (_checking || this.Session is not { } session || !session.HasExternalChanges())
      return false;

    _checking = true;
    try {
      if (session.IsDirty) {
        var conflicts = session.MergeExternalChanges();
        if (conflicts.Count == 0) {
          _status.Text = "Merged the changes another program made to " + session.DisplayName;
          return true;
        }

        if (!_prompts.AskReloadChangedFile(session.DisplayName, [.. conflicts.Select(c => $"{c.File}: {c.Conflict.Describe()}")])) {
          session.AcknowledgeExternalChanges();
          return false;
        }
      }

      DesignerSession reloaded;
      try {
        reloaded = session.Reload();
      } catch (DesignerException e) {
        session.AcknowledgeExternalChanges();
        _prompts.ShowError(e.Message);
        return false;
      }

      this.Show(reloaded);
      _status.Text = "Reloaded " + reloaded.DisplayName + ": it was changed by another program";
      return true;
    } finally {
      _checking = false;
    }
  }

  /// <summary>Adds a toolbox type to the selected container (or the form), near its top-left corner.</summary>
  /// <returns>The new component's name, or <see langword="null"/>.</returns>
  public string? AddFromToolbox(string typeName) {
    if (this.Surface is not { } surface)
      return null;

    var scene = surface.Scene;
    var container = surface.Selection.Primary is { } primary && primary != DesignDocument.RootName && scene.IsContainer(primary) ? primary : DesignDocument.RootName;
    var origin = scene.ClientOriginOf(container);
    var name = surface.Drop(typeName, new(origin.X + _ToolboxDropOffset.X, origin.Y + _ToolboxDropOffset.Y));
    this.ShowError(surface.LastError);
    return name;
  }

  private void Show(DesignerSession session) {
    if (this.Session is { } old)
      old.StateChanged -= this.OnSessionStateChanged;

    this.Session = session;
    session.StateChanged += this.OnSessionStateChanged;
    var catalogNote = this.UseCatalogOf(session.Paths.Project);

    var surface = new DesignSurface(session.History, this.Catalog);
    session.Commands = surface.Commands;
    surface.Commands.CodeStyle = CodeStyle.ForFile(session.Paths.CodeFile);
    var inspector = new DesignInspector(surface);
    var surfaceView = new DesignSurfaceView(surface) { Dock = DockStyle.Fill, FormTheme = this.Appearance.FormTheme };
    var inspectorView = new DesignInspectorView(inspector) { Dock = DockStyle.Fill };
    var outlineView = new DesignOutlineView(new DesignOutline(surface)) { Dock = DockStyle.Fill };
    surfaceView.ComponentDoubleClick += (_, _) => this.ShowHandler(inspector.CreateDefaultHandler(), inspector.LastError);
    inspectorView.HandlerActivated += (_, handler) => this.ShowHandler(handler, null);

    Replace(_surfaceHost, surfaceView);
    Replace(_inspectorHost, inspectorView);
    Replace(_outlineHost, outlineView);
    this.Rules?.Dispose();
    var rules = new DesignRuleEngine(surface.Commands, settings: DesignRuleSettings.Load(session.Paths.DesignerFile));
    rules.FindingsChanged += (_, _) => this.ShowFindings();
    this.Rules = rules;
    this.Surface = surface;
    this.SurfaceView = surfaceView;
    this.InspectorView = inspectorView;
    this.OutlineView = outlineView;

    _status.Text = (session.Paths.Project is { } project ? "Project: " + project : "No project found") + catalogNote;
    this.ShowFindings();
    this.UpdateState();
  }

  /// <summary>Shows the rule findings: badges on the surface, the count in the status bar and the Rules menu.</summary>
  private void ShowFindings() {
    var findings = this.Rules?.Findings ?? [];
    this.Surface?.ShowFindings(findings);
    _findings.Text = string.Join(", ", findings
      .GroupBy(f => f.Severity)
      .OrderByDescending(g => g.Key)
      .Select(g => Count(g.Count(), g.Key switch {
        DesignRuleSeverity.Error => "error",
        DesignRuleSeverity.Warning => "warning",
        _ => "suggestion",
      })));
    _findings.ToolTipText = string.Join(Environment.NewLine, findings.Select(f => f.ToString()));

    _rules.DropDownItems.Clear();
    foreach (var finding in findings) {
      var item = new ToolStripMenuItem($"{finding.RuleId} {finding.Component}: {finding.Message}");
      var component = finding.Component;
      var select = new ToolStripMenuItem("&Select " + component);
      select.Click += (_, _) => this.Surface?.Selection.Set(component);
      item.DropDownItems.Add(select);
      foreach (var fix in finding.Fixes) {
        var apply = new ToolStripMenuItem(fix.Title);
        apply.Click += (_, _) => this.ApplyFix(fix);
        item.DropDownItems.Add(apply);
      }

      _rules.DropDownItems.Add(item);
    }

    if (findings.Count == 0)
      _rules.DropDownItems.Add(new ToolStripMenuItem("No findings") { Enabled = false });

    static string Count(int n, string noun) => $"{n} {noun}{(n == 1 ? "" : "s")}";
  }

  private ToolboxView NewToolbox(DesignerCatalog catalog) {
    var toolbox = new ToolboxView(catalog) { Dock = DockStyle.Fill };
    toolbox.ItemActivated += (_, type) => this.AddFromToolbox(type);
    return toolbox;
  }

  /// <summary>
  /// Switches the catalog to the given one plus the project's own (read once per project), rebuilding the
  /// toolbox when it changes.
  /// </summary>
  /// <returns>A note for the status line: how many project types were loaded, or why none were.</returns>
  private string UseCatalogOf(string? project) {
    var catalog = _baseCatalog;
    var note = "";
    if (_loadProjectCatalogs && project is not null) {
      if (!_projectCatalogs.TryGetValue(project, out var combined)) {
        try {
          var own = ProjectCatalog.Load(project, _baseCatalog);
          combined = own.Types.Count == 0 ? _baseCatalog : DesignerCatalog.Combine(_baseCatalog, own);
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException) {
          combined = _baseCatalog;
          note = "; its controls could not be loaded: " + e.Message;
        }

        _projectCatalogs[project] = combined;
      }

      catalog = combined;
      var extra = catalog.Types.Count - _baseCatalog.Types.Count;
      if (extra > 0)
        note = $"; {extra} control{(extra == 1 ? "" : "s")} of the project in the toolbox";
    }

    if (!ReferenceEquals(catalog, this.Catalog)) {
      this.Catalog = catalog;
      this.Toolbox = this.NewToolbox(catalog);
      Replace(_toolboxHost, this.Toolbox);
    }

    return note;
  }

  private static void Replace(Panel host, Control view) {
    host.Controls.Clear();
    host.Controls.Add(view);
  }

  private void ShowHandler(string? handler, string? error) {
    if (handler is not null && this.Session is { } session)
      _status.Text = $"Handler {handler} is in {Path.GetFileName(session.Paths.CodeFile)}; it is written on save";
    else
      this.ShowError(error);
  }

  private void ShowError(string? error) {
    if (!string.IsNullOrEmpty(error))
      _status.Text = error;
  }

  private void OnSessionStateChanged(object? sender, EventArgs e) => this.UpdateState();

  private void UpdateState() {
    var session = this.Session;
    this.Text = TitleOf(session);
    _save.Enabled = session is { IsDirty: true };
    _undo.Enabled = session is { History.CanUndo: true };
    _redo.Enabled = session is { History.CanRedo: true };
    _undo.Text = session?.History.UndoDescription is { } undo ? "&Undo " + undo : "&Undo";
    _redo.Text = session?.History.RedoDescription is { } redo ? "&Redo " + redo : "&Redo";
    _delete.Enabled = session is not null;
    _saveAs.Enabled = session is not null;
  }

  private MenuStrip BuildMenu() {
    var create = new ToolStripMenuItem("&New...") { ShortcutKeys = Keys.Control | Keys.N };
    create.Click += (_, _) => this.NewForm();
    var open = new ToolStripMenuItem("&Open...") { ShortcutKeys = Keys.Control | Keys.O };
    open.Click += (_, _) => this.OpenWithPrompt();
    _save.Click += (_, _) => this.Save();
    _saveAs.Click += (_, _) => this.SaveAs();
    var exit = new ToolStripMenuItem("E&xit");
    exit.Click += (_, _) => this.Close();
    var file = new ToolStripMenuItem("&File");
    file.DropDownItems.Add(create);
    file.DropDownItems.Add(open);
    file.DropDownItems.Add(_save);
    file.DropDownItems.Add(_saveAs);
    file.DropDownItems.Add(new ToolStripSeparator());
    file.DropDownItems.Add(exit);

    _undo.Click += (_, _) => this.Surface?.Undo();
    _redo.Click += (_, _) => this.Surface?.Redo();
    _delete.Click += (_, _) => this.Surface?.DeleteSelection();
    var edit = new ToolStripMenuItem("&Edit");
    edit.DropDownItems.Add(_undo);
    edit.DropDownItems.Add(_redo);
    edit.DropDownItems.Add(new ToolStripSeparator());
    edit.DropDownItems.Add(_delete);

    _serveMcp.Click += async (_, _) => await this.ToggleMcpAsync();
    _copyMcpToken.Click += (_, _) => {
      if (this.Mcp.Http is { } http && TryCopy(http.Token))
        _status.Text = "The MCP token is on the clipboard.";
    };
    var tools = new ToolStripMenuItem("&Tools");
    tools.DropDownItems.Add(_serveMcp);
    tools.DropDownItems.Add(_copyMcpToken);

    var menu = new MenuStrip { Dock = DockStyle.Top };
    menu.Items.Add(file);
    menu.Items.Add(edit);
    menu.Items.Add(this.BuildViewMenu());
    menu.Items.Add(_rules);
    menu.Items.Add(tools);
    return menu;
  }
}
