using System.Drawing;
using Hawkynt.NativeForms.ComponentModel;
using Hawkynt.NativeForms.Design;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Designer;

/// <summary>
/// The designer's main window, built from the toolkit's own shell controls: a <see cref="Ribbon"/> with a
/// backstage, and a hamburger menu for narrow windows; a <see cref="DockPanel"/> holding the toolbox, the
/// outline, the property and events grid and the rule findings around the design surface; and a status
/// bar. It edits one <see cref="DesignerSession"/> at a time and asks through
/// <see cref="IDesignerPrompts"/> before it loses unsaved changes.
/// </summary>
internal sealed partial class DesignerWindow : Form {
  /// <summary>The application name, as the title shows it.</summary>
  public const string AppName = "NativeForms Designer";

  /// <summary>How often the open files are checked for changes made by another program, in milliseconds.</summary>
  public const int WatchInterval = 1000;

  private static readonly Point _ToolboxDropOffset = new(8, 8);

  private readonly IDesignerPrompts _prompts;
  private readonly Panel _surfaceHost = new() { Dock = DockStyle.Fill };
  private readonly Panel _outlineHost = new() { Dock = DockStyle.Fill };
  private readonly Panel _inspectorHost = new() { Dock = DockStyle.Fill };
  private readonly Panel _toolboxHost = new() { Dock = DockStyle.Fill };
  private readonly DesignerCatalog _baseCatalog;
  private readonly bool _loadProjectCatalogs;
  private readonly Dictionary<string, (DesignerCatalog Catalog, DesignUserControls? UserControls)> _projectCatalogs = new(StringComparer.Ordinal);
  private DesignUserControls? _userControls;
  private readonly ToolStripStatusLabel _status = new() { Spring = true };
  private readonly ToolStripStatusLabel _selectionInfo = new();
  private readonly ToolStripStatusLabel _findings = new();
  private readonly ToolStripMenuItem _rules = new("&Rules");
  private readonly Timer _watch = new() { Interval = WatchInterval };
  private readonly string? _settingsPath;
  private DesignInspector? _inspector;
  private bool _checking;

  /// <summary>Builds the window with an empty workspace.</summary>
  /// <param name="prompts">How the window asks the user.</param>
  /// <param name="catalog">The toolkit's catalog (plus any fixed third-party ones).</param>
  /// <param name="loadProjectCatalogs">Whether opening a form also loads the controls of its project and the libraries it references into the toolbox (<see cref="ProjectCatalog"/>).</param>
  /// <param name="settings">The user's settings (theme, accent, form preview, layout, recent forms); the defaults when <see langword="null"/>.</param>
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
    if (this.Appearance.Settings.Recent is { } recent)
      _recent.Load(new StringReader(recent));

    this.Toolbox = this.NewToolbox(catalog);
    _toolboxHost.Controls.Add(this.Toolbox);
    this.Mcp = new(this);
    this.BuildShell();

    var status = new StatusStrip { Dock = DockStyle.Bottom };
    status.Items.Add(_status);
    status.Items.Add(_pointerInfo);
    status.Items.Add(_selectionInfo);
    status.Items.Add(_findings);
    status.Items.Add(_documentInfo);
    status.Items.Add(_cultureMenu);
    status.Items.Add(_zoomButton);
    this.FillZoomChoices(_zoomButton.DropDownItems);

    this.Controls.Add(_dock);
    this.Controls.Add(status);
    this.Controls.Add(_ribbon);
    this.RestoreLayout();
    this.Resize += (_, _) => this.FitRibbonToWidth();

    _watch.Tick += (_, _) => {
      this.CheckExternalChanges();
      this.CheckUserControlChanges();
    };
    this.Load += (_, _) => {
      _watch.Start();
      this.EnableCodeDiagnostics();
      this.ApplyAppearance();
      this.FitRibbonToWidth();
      Application.SystemThemeChanged += this.OnSystemThemeChanged;
    };
    this.FormClosing += (_, e) => {
      if (!this.ConfirmDiscard() || !this.ConfirmThemes())
        e.Cancel = true;
    };
    this.FormClosed += (_, _) => {
      foreach (var document in _codeDocuments)
        document.EndRename();
      _ = this.Mcp.StopAsync();
      _watch.Stop();
      this.StopCodeDiagnostics();
      Application.SystemThemeChanged -= this.OnSystemThemeChanged;
      this.SaveLayout();
    };
    this.ShowFindings();
    this.RefreshPreviewChoices();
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

  /// <summary>The rulers and scroll bars around <see cref="SurfaceView"/>, or <see langword="null"/> before a form is open.</summary>
  public DesignRulerFrame? SurfaceFrame { get; private set; }

  /// <summary>The status bar's zoom button: the current zoom, and the zoom levels as its drop-down.</summary>
  public ToolStripDropDownButton ZoomButton => _zoomButton;

  /// <summary>The property and events grid, or <see langword="null"/>.</summary>
  public DesignInspectorView? InspectorView { get; private set; }

  /// <summary>The outline, or <see langword="null"/>.</summary>
  public DesignOutlineView? OutlineView { get; private set; }

  /// <summary>The status line.</summary>
  public string StatusText => _status.Text;

  /// <summary>The in-app MCP server (the Tools tab's Serve over MCP).</summary>
  public DesignerMcpService Mcp { get; }

  /// <summary>The hamburger menu's Tools &gt; Serve over MCP: checked while the open form is served.</summary>
  public ToolStripMenuItem ServeMcpMenu => (ToolStripMenuItem)this.Command("tools.serveMcp").Views.Last();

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

    this.UpdateState();
  }

  private void CopyMcpToken() {
    if (this.Mcp.Http is { } http && TryCopy(http.Token))
      _status.Text = "The MCP token is on the clipboard.";
  }

  private static bool TryCopy(string text) {
    try {
      Clipboard.SetText(text);
      return true;
    } catch (Exception e) when (e is InvalidOperationException or NotSupportedException or PlatformNotSupportedException) {
      return false;
    }
  }

  /// <summary>The selection's name and bounds in the status bar (<c>okButton  12, 8  75 × 23</c>), empty without one.</summary>
  public string SelectionText => _selectionInfo.Text;

  /// <summary>The rule findings' summary in the status bar (<c>1 warning, 2 suggestions</c>), empty when there are none.</summary>
  public string FindingsText => _findings.Text;

  /// <summary>The hamburger menu's <c>Rules</c> menu: one item per finding (selecting it selects the component), with its fixes as sub-items.</summary>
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

  /// <summary>The hamburger menu's View &gt; Theme: System, Light, Dark; disabled on a high-contrast desktop.</summary>
  public ToolStripMenuItem ThemeMenu { get; private set; } = null!;

  /// <summary>The hamburger menu's View &gt; Accent: the desktop's, or one of <see cref="DesignerAppearance.Accents"/>.</summary>
  public ToolStripMenuItem AccentMenu { get; private set; } = null!;

  /// <summary>The hamburger menu's View &gt; Form preview: the theme the surface shows the form in.</summary>
  public ToolStripMenuItem PreviewMenu { get; private set; } = null!;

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
    _preview = null;
    this.Appearance.Settings.FormPreview = preview;
    this.SettingsChanged(chrome: false);
  }

  private void SettingsChanged(bool chrome = true) {
    if (chrome)
      this.ApplyAppearance();
    else {
      if (this.SurfaceView is { } view)
        view.FormTheme = this.PreviewTheme;

      this.ApplyMenuChecks();
      this.ShowPreviewChoice();
    }

    this.SaveSettings();
  }

  private void SaveSettings() {
    if (_settingsPath is { } path)
      this.Appearance.Settings.Save(path);
  }

  private void OnSystemThemeChanged(object? sender, EventArgs e) => this.ApplyAppearance();

  /// <summary>Puts the settings into effect and updates the theme menus' checks and states.</summary>
  private void ApplyAppearance() {
    this.Appearance.Apply();
    if (this.SurfaceView is { } view)
      view.FormTheme = this.PreviewTheme;

    this.ApplyMenuChecks();
  }

  /// <summary>The title the window shows: the document, a <c>*</c> while it has unsaved changes, and the app.</summary>
  public static string TitleOf(DesignerSession? session)
    => session is null ? AppName : $"{session.DisplayName}{(session.IsDirty ? "*" : "")} - {AppName}";

  /// <summary>Opens a form from either of its files, after offering to save the open one.</summary>
  /// <returns>Whether it opened; a failure is shown to the user.</returns>
  public bool Open(string file, string? project = null) {
    ArgumentNullException.ThrowIfNull(file);
    if (ImportWizard.Accepts(file))
      return this.ImportProject(file);
    if (file.EndsWith(".resx", StringComparison.OrdinalIgnoreCase))
      return this.OpenResources(file);

    if (file.EndsWith(ThemeResource.FileExtension, StringComparison.OrdinalIgnoreCase))
      return this.OpenTheme(file) is not null;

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

    // A new user control joins the project's toolbox: read the project again.
    if (paths.Project is { } created)
      _projectCatalogs.Remove(created);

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

    if (this.BrokenDesignerDocument is { Error: { } error } broken) {
      _prompts.ShowError($"{Path.GetFileName(broken.FilePath)} does not parse, so the form cannot be saved: {error.Message}");
      return false;
    }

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
    if (this.Session is not { } session || (!session.IsDirty && this.BrokenDesignerDocument is null))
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

  /// <summary>Shows the form again when the designer file of a user control on it, or a constant of the project it uses, changed on disk.</summary>
  /// <returns>Whether the form was shown again.</returns>
  public bool CheckUserControlChanges() {
    if (this.Surface?.RefreshUserControls() != true)
      return false;

    _status.Text = "A user control or a constant of the project changed; the form shows it as it is now";
    return true;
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

    this.InitializeCultures(session);
    _defaultViews = this.CreateViews(session, session.History);
    session.Commands = _defaultViews.SurfaceView.Surface.Commands;
    this.BindViews(session, _defaultViews);
    _documentPane.Title = session.DisplayName;
    this.Remember(session.Paths.DesignerFile);
    this.RebindCodeDocuments(session);
    this.RefreshPreviewChoices();
    this.RefreshVision();

    _status.Text = (session.Paths.Project is { } project ? "Project: " + project : "No project found") + catalogNote;
    this.ShowFindings();
    this.UpdateState();
  }

  private sealed record FormViews(DesignSurfaceView SurfaceView, DesignRulerFrame Frame, DesignInspectorView Inspector, DesignOutlineView Outline);

  private FormViews CreateViews(DesignerSession session, DesignHistory history) {
    var settings = this.Appearance.Settings;
    var surface = new DesignSurface(history, this.Catalog) {
      UserControls = _userControls,
      LayoutMode = _layoutMode,
      GridSize = new(settings.GridSize, settings.GridSize),
      SnapBaselines = _snapBaselines,
      SnapFeatures = _snapFeatures,
      SnapThreshold = _snapThreshold,
      SnapSpacing = _snapSpacing,
      ShowBoxModel = settings.ShowBoxModel,
    };
    surface.Commands.CodeStyle = CodeStyle.ForFile(session.Paths.CodeFile);
    var inspector = new DesignInspector(surface);
    surface.Selection.Changed += (_, _) => this.UpdateState();
    var tabOrderMode = false;
    surface.AdornersChanged += (_, _) => {
      // Escape on the surface ends the tab-order overlay: the ribbon's check follows.
      if (surface.TabOrderMode != tabOrderMode) {
        tabOrderMode = surface.TabOrderMode;
        this.UpdateState();
      }
    };
    surface.SceneChanged += (_, _) => {
      this.UpdateState();
      this.RefreshVision();
    };
    surface.GuidesChanged += (_, _) => this.UpdateState();
    var surfaceView = new DesignSurfaceView(surface) { FormTheme = this.PreviewTheme, ShowGrid = settings.ShowGrid };
    var surfaceFrame = new DesignRulerFrame(surfaceView) { Dock = DockStyle.Fill, ShowRulers = settings.ShowRulers };
    surfaceView.ViewportChanged += (_, _) => this.UpdateState();
    surfaceView.PointerMoved += (_, p) => _pointerInfo.Text = $"{p.X}, {p.Y}";
    var inspectorView = new DesignInspectorView(inspector) { Dock = DockStyle.Fill };
    var outlineView = new DesignOutlineView(new DesignOutline(surface)) { Dock = DockStyle.Fill };
    surfaceView.ComponentDoubleClick += (_, _) => this.ShowHandler(inspector.CreateDefaultHandler(), inspector.LastError);
    inspectorView.HandlerActivated += (_, handler) => this.ShowHandler(handler, null);

    return new(surfaceView, surfaceFrame, inspectorView, outlineView);
  }

  private void BindViews(DesignerSession session, FormViews views) {
    var (surfaceView, surfaceFrame, inspectorView, outlineView) = views;
    var surface = surfaceView.Surface;
    var inspector = inspectorView.Inspector;
    Replace(_surfaceHost, surfaceFrame);
    Replace(_inspectorHost, inspectorView);
    Replace(_outlineHost, outlineView);
    this.Rules?.Dispose();
    var rules = new DesignRuleEngine(surface.Commands, this.Culture.Length == 0 ? null : [.. DesignRuleEngine.Builtin, new TranslationOverflowRule(this.Culture)], settings: DesignRuleSettings.Load(session.Paths.DesignerFile));
    rules.FindingsChanged += (_, _) => this.ShowFindings();
    this.Rules = rules;
    this.Surface = surface;
    this.SurfaceView = surfaceView;
    this.SurfaceFrame = surfaceFrame;
    this.InspectorView = inspectorView;
    this.OutlineView = outlineView;
    _inspector = inspector;
  }

  /// <summary>Shows the rule findings: badges on the surface, the Errors pane, the count in the status bar and the Rules menu.</summary>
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
    this.RefreshErrorList();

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
    _userControls = null;
    if (_loadProjectCatalogs && project is not null) {
      if (!_projectCatalogs.TryGetValue(project, out var combined)) {
        try {
          var own = ProjectCatalog.Read(project, _baseCatalog);
          combined = (own.Catalog.Types.Count == 0 ? _baseCatalog : DesignerCatalog.Combine(_baseCatalog, own.Catalog),
            own.UserControlFiles.Count == 0 ? null : new DesignUserControls(own.UserControlFiles));
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException) {
          combined = (_baseCatalog, null);
          note = "; its controls could not be loaded: " + e.Message;
        }

        _projectCatalogs[project] = combined;
      }

      (catalog, _userControls) = combined;
      var extra = catalog.Types.Count - _baseCatalog.Types.Count;
      if (extra > 0)
        note = $"; {extra} control{(extra == 1 ? "" : "s")} of the project in the toolbox";
    }

    if (!ReferenceEquals(catalog, this.Catalog)) {
      this.Catalog = catalog;
      this.Toolbox = this.NewToolbox(catalog);
      Replace(_toolboxHost, this.Toolbox);
      this.FillInsertTab();
    }

    return note;
  }

  private static void Replace(Panel host, Control view) {
    host.Controls.Clear();
    host.Controls.Add(view);
  }

  /// <summary>Shows a created or chosen handler in the code view, with the caret inside its body.</summary>
  private void ShowHandler(string? handler, string? error) {
    if (handler is not null && this.Session is { } session) {
      this.ShowHandlerCode(handler);
      _status.Text = $"Handler {handler} is in {Path.GetFileName(session.Paths.CodeFile)}; it is written on save";
    } else
      this.ShowError(error);
  }

  private void ShowError(string? error) {
    if (!string.IsNullOrEmpty(error))
      _status.Text = error;
  }

  private void OnSessionStateChanged(object? sender, EventArgs e) => this.UpdateState();
}
