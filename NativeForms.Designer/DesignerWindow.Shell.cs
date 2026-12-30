using System.Drawing;
using Hawkynt.NativeForms.ComponentModel;
using Hawkynt.NativeForms.Design;

namespace Hawkynt.NativeForms.Designer;

/// <summary>
/// The window's shell: every command once (<see cref="ShellCommand"/>), shown by the ribbon, its backstage
/// and the hamburger menu; the dock panes and their saved layout; the recent forms; and the status bar.
/// </summary>
internal sealed partial class DesignerWindow {
  /// <summary>Below this client width the ribbon minimizes and the hamburger menu appears on the Quick Access Toolbar.</summary>
  public const int MinimumRibbonWidth = 640;

  /// <summary>How many recent forms the backstage keeps, pinned ones aside.</summary>
  public const int RecentCount = 12;

  private readonly ImageList _images = DesignerIcons.CreateImageList(16);
  private readonly DockPanel _dock = new() { Dock = DockStyle.Fill };
  private readonly DockContent _documentPane = new("Design") { PersistId = "design", AllowClose = false, ImageKey = "Design" };
  private readonly DockContent _toolboxPane = new("Toolbox") { PersistId = "toolbox", ImageKey = "Toolbox" };
  private readonly DockContent _outlinePane = new("Outline") { PersistId = "outline", ImageKey = "Outline" };
  private readonly DockContent _propertiesPane = new("Properties") { PersistId = "properties", ImageKey = "Properties" };
  private readonly DockContent _errorsPane = new("Errors") { PersistId = "errors", ImageKey = "Error" };
  private readonly DataGridView _errorList = new() {
    Dock = DockStyle.Fill,
    ReadOnly = true,
    ShowRowHeaders = false,
    AllowUserToAddRows = false,
    SelectionMode = DataGridViewSelectionMode.FullRowSelect,
    RowHeight = 24,
  };
  private readonly Ribbon _ribbon = new() { Dock = DockStyle.Top };
  private readonly RibbonTab _insertTab = new("Insert");
  private readonly RibbonTab _controlTab = new("Control");
  private readonly RibbonContextualTabGroup _controlTools = new("Selection", Color.FromArgb(0xFF, 0x00, 0x67, 0xC0));
  private readonly ContextMenuStrip _hamburgerMenu = new();
  private readonly RibbonButton _hamburger = new("Menu") { ToolTipText = "Every command" };
  private readonly ToolStripMenuItem _insertMenu = new("&Insert");
  private readonly ToolStripMenuItem _recentMenu = new("&Recent");
  private readonly Backstage _backstage = new();
  private readonly ListView _recentList = new() { Dock = DockStyle.Fill, View = ListViewView.Details, FullRowSelect = true, MultiSelect = false };
  private readonly List<(BackstageCommand Item, ShellCommand Command)> _backstageCommands = [];
  private readonly List<ComboBox> _settingsBoxes = [];
  private readonly RecentItems _recent = new() { MaxCount = RecentCount };
  private readonly Dictionary<string, ShellCommand> _commands = new(StringComparer.Ordinal);
  private DesignLayoutMode _layoutMode = DesignLayoutMode.SnapLines;
  private AlignmentTarget _alignmentTarget = AlignmentTarget.Primary;
  private readonly ToolStripDropDownButton _zoomButton = new("100%") { ToolTipText = "Zoom (Ctrl+wheel)" };
  private readonly ToolStripStatusLabel _pointerInfo = new();
  private bool _snapBaselines = true;
  private bool _snapSpacing = true;
  private SnapFeatures _snapFeatures = SnapFeatures.All;
  private int _snapThreshold = SnapEngine.DefaultThreshold;
  private string _defaultLayout = "";
  private bool _minimizedBeforeNarrow;
  private bool _syncingSettings;

  /// <summary>The ribbon across the top.</summary>
  public Ribbon Ribbon => _ribbon;

  /// <summary>The ribbon's Insert tab: a group per toolbox category, a button per control.</summary>
  public RibbonTab InsertTab => _insertTab;

  /// <summary>The contextual tab for the selected control: its type as the caption, dock, events and delete.</summary>
  public RibbonTab ControlTab => _controlTab;

  /// <summary>The Quick Access Toolbar's hamburger button; on the toolbar only while the window is narrow.</summary>
  public RibbonButton HamburgerButton => _hamburger;

  /// <summary>The hamburger menu: every command of the ribbon and the backstage, by tab.</summary>
  public ContextMenuStrip HamburgerMenu => _hamburgerMenu;

  /// <summary>Whether the window is narrower than <see cref="MinimumRibbonWidth"/>: the ribbon is minimized and the hamburger shows.</summary>
  public bool IsNarrow { get; private set; }

  /// <summary>The ribbon's backstage (File): New, Open, Save, Save As, Recent, Settings, About, Exit.</summary>
  public Backstage Backstage => _backstage;

  /// <summary>The commands by id (<c>file.save</c>, <c>edit.undo</c>, <c>insert.Button</c>, …).</summary>
  public IReadOnlyDictionary<string, ShellCommand> Commands => _commands;

  /// <summary>The panes: the design surface in the document well, the tool panes around it.</summary>
  public DockPanel Panes => _dock;

  /// <summary>The design surface's pane, in the document well.</summary>
  public DockContent DocumentPane => _documentPane;

  /// <summary>The toolbox pane.</summary>
  public DockContent ToolboxPane => _toolboxPane;

  /// <summary>The outline pane.</summary>
  public DockContent OutlinePane => _outlinePane;

  /// <summary>The property and events grid's pane.</summary>
  public DockContent PropertiesPane => _propertiesPane;

  /// <summary>The rule findings' pane.</summary>
  public DockContent ErrorsPane => _errorsPane;

  /// <summary>Designer rules and code diagnostics with navigation to components and source.</summary>
  public DataGridView ErrorList => _errorList;

  /// <summary>The recently opened forms, pinned ones first.</summary>
  public RecentItems Recent => _recent;

  private void BuildShell() {
    this.BuildCommands();
    this.BuildPanes();
    this.BuildRibbon();
    this.BuildHamburgerMenu();
    this.BuildBackstage();
    _recent.Changed += (_, _) => {
      this.ShowRecent();
      this.SaveRecent();
    };
    this.ShowRecent();
  }

  private ShellCommand Command(string id) => _commands[id];

  private ShellCommand Add(string id, ShellCommand command) {
    _commands[id] = command;
    return command;
  }

  #region Commands

  private void BuildCommands() {
    var hasDocument = () => this.Session is not null;
    var hasControls = () => this.Surface is { } s && s.Selection.Names.Any(n => n != DesignDocument.RootName);
    var hasSeveral = () => this.Surface?.CanAlign(AlignmentTarget.Primary) == true;

    this.Add("file.new", new("&New", "New", () => this.NewForm()) { ShortcutKeys = Keys.Control | Keys.N, Description = "New form" });
    this.Add("file.open", new("&Open", "Open", () => this.OpenWithPrompt()) { ShortcutKeys = Keys.Control | Keys.O, Description = "Open a form" });
    this.Add("file.import", new("Import project", "Open", this.ImportProject) { Description = "Convert an existing project or solution to NativeForms" });
    this.Add("file.save", new("&Save", "Save", () => this.Save()) { ShortcutKeys = Keys.Control | Keys.S, CanExecute = () => this.Session is { IsDirty: true } || this.BrokenDesignerDocument is not null });
    this.Add("file.saveAs", new("Save &As", "SaveAs", () => this.SaveAs()) { ShortcutKeys = Keys.Control | Keys.Shift | Keys.S, CanExecute = hasDocument });
    this.Add("file.exit", new("E&xit", "Exit", this.Close));

    // Undo, redo and delete are the surface's own keys while it has the focus; as ribbon shortcuts they
    // would also fire inside the property grid's editors.
    this.Add("edit.undo", new("&Undo", "Undo", () => this.Surface?.Undo()) {
      ShortcutText = "Ctrl+Z",
      CanExecute = () => this.Surface is { History.CanUndo: true },
      Remark = () => this.Surface?.History.UndoDescription,
    });
    this.Add("edit.redo", new("&Redo", "Redo", () => this.Surface?.Redo()) {
      ShortcutText = "Ctrl+Y",
      CanExecute = () => this.Surface is { History.CanRedo: true },
      Remark = () => this.Surface?.History.RedoDescription,
    });
    this.Add("edit.delete", new("&Delete", "Delete", () => this.Surface?.DeleteSelection()) { ShortcutText = "Del", CanExecute = hasDocument });

    foreach (var target in (ReadOnlySpan<AlignmentTarget>)[AlignmentTarget.Primary, AlignmentTarget.Selection, AlignmentTarget.Parent, AlignmentTarget.Form])
      this.Add("target." + target.ToString().ToLowerInvariant(), new(target.ToString(), target == AlignmentTarget.Parent ? "Panel" : "Layout", () => {
        _alignmentTarget = target;
        this.UpdateState();
      }) { IsChecked = () => _alignmentTarget == target, Description = $"Align relative to the {target.ToString().ToLowerInvariant()}" });

    foreach (var (id, text, icon, alignment) in (ReadOnlySpan<(string, string, string, DesignAlignment)>)[
        ("align.lefts", "&Lefts", "AlignLeft", DesignAlignment.Lefts),
        ("align.centers", "&Centers", "AlignCenter", DesignAlignment.Centers),
        ("align.rights", "&Rights", "AlignRight", DesignAlignment.Rights),
        ("align.tops", "&Tops", "AlignTop", DesignAlignment.Tops),
        ("align.middles", "&Middles", "AlignMiddle", DesignAlignment.Middles),
        ("align.bottoms", "&Bottoms", "AlignBottom", DesignAlignment.Bottoms)])
      this.Add(id, new(text, icon, () => this.Arrange(s => s.Align(alignment, _alignmentTarget))) {
        CanExecute = () => this.Surface?.CanAlign(_alignmentTarget) == true,
        Description = $"Align {ShellCommand.StripMnemonic(text).ToLowerInvariant()} to the chosen reference",
      });

    foreach (var horizontal in (ReadOnlySpan<bool>)[true, false]) {
      var axis = horizontal ? "horizontal" : "vertical";
      var icon = horizontal ? "AlignCenter" : "AlignMiddle";
      this.Add("pack." + axis, new(horizontal ? "Pack row" : "Pack column", icon, () => this.Arrange(s => s.Pack(horizontal))) {
        CanExecute = () => this.Surface?.ArrangementCount >= 2, Description = $"Close {axis} gaps, keeping the controls' margins",
      });
      this.Add("distribute." + axis, new(horizontal ? "Horizontal" : "Vertical", icon, () => this.Arrange(s => s.Distribute(horizontal, false))) {
        CanExecute = () => this.Surface?.ArrangementCount >= 3, Description = $"Distribute centers along the {axis} axis",
      });
      this.Add("gaps." + axis, new(horizontal ? "Horizontal gaps" : "Vertical gaps", "Measure", () => this.Arrange(s => s.Distribute(horizontal, true))) {
        CanExecute = () => this.Surface?.ArrangementCount >= 3, Description = $"Make {axis} gaps equal",
      });
    }

    this.Add("position.swap", new("Swap positions", "Layout", () => this.Arrange(s => s.SwapPositions())) {
      CanExecute = () => this.Surface is { Selection.Count: 2, ArrangementCount: 2 }, Description = "Exchange two controls' positions without resizing them",
    });
    this.Add("flow.reverse", new("Reverse flow", "Layout", () => this.Arrange(s => s.ReverseFlow())) {
      CanExecute = () => this.Surface is { Selection.Count: 1, Selection.Primary: { } name } s && s.Scene.Find(name) is FlowLayoutPanel,
      Description = "Reverse the selected flow panel's direction, keeping its tab order",
    });
    this.Add("flip.horizontal", new("Mirror left/right", "AlignCenter", () => this.Arrange(s => s.Transform(LayoutTransform.FlipHorizontal))) { CanExecute = () => this.Surface?.ArrangementCount >= 2 });
    this.Add("flip.vertical", new("Mirror top/bottom", "AlignMiddle", () => this.Arrange(s => s.Transform(LayoutTransform.FlipVertical))) { CanExecute = () => this.Surface?.ArrangementCount >= 2 });
    this.Add("rotate.clockwise", new("Rotate 90°", "Redo", () => this.Arrange(s => s.Transform(LayoutTransform.RotateClockwise))) {
      CanExecute = () => this.Surface?.ArrangementCount >= 1, Description = "Rotate layout clockwise and swap widths and heights. Text stays upright.",
    });

    this.Add("size.width", new("Same &width", "SameSize", () => this.Arrange(s => s.MakeSameSize(true, false))) { CanExecute = hasSeveral });
    this.Add("size.height", new("Same &height", "SameSize", () => this.Arrange(s => s.MakeSameSize(false, true))) { CanExecute = hasSeveral });
    this.Add("size.both", new("Same &size", "SameSize", () => this.Arrange(s => s.MakeSameSize(true, true))) { CanExecute = hasSeveral });

    foreach (var (id, text, icon, mode) in (ReadOnlySpan<(string, string, string, DesignLayoutMode)>)[
        ("snap.lines", "Snap &lines", "Measure", DesignLayoutMode.SnapLines),
        ("snap.grid", "Snap to &grid", "Grid", DesignLayoutMode.SnapToGrid),
        ("snap.none", "&No snapping", "Layout", DesignLayoutMode.None)])
      this.Add(id, new(text, icon, () => this.SetLayoutMode(mode)) { IsChecked = () => _layoutMode == mode });

    foreach (var (id, label, icon, feature) in (ReadOnlySpan<(string, string, string, SnapFeatures)>)[
        ("containerEdges", "Parent edges", "Panel", SnapFeatures.ContainerEdges),
        ("controlEdges", "Control edges", "AlignLeft", SnapFeatures.ControlEdges),
        ("centers", "Centers", "AlignCenter", SnapFeatures.Centers),
        ("guides", "Ruler guides", "Measure", SnapFeatures.Guides),
        ("dimensions", "Equal sizes", "SameSize", SnapFeatures.Dimensions),
        ("gaps", "Equal gaps", "Layout", SnapFeatures.EqualGaps)])
      this.Add("snap." + id, new(label, icon, () => {
        _snapFeatures ^= feature;
        if (this.Surface is { } surface)
          surface.SnapFeatures = _snapFeatures;
        this.UpdateState();
      }) { IsChecked = () => (_snapFeatures & feature) != 0, Description = "Snap to " + label.ToLowerInvariant() });
    this.Add("snap.tolerance", new("Tolerance", "Measure", this.FillToleranceChoices) { Description = "How close to get before a guide attracts a control" });
    this.Add("snap.baselines", new("&Baselines", "Font", () => this.SetSnapOption(baselines: !_snapBaselines, spacing: _snapSpacing)) {
      IsChecked = () => _snapBaselines,
      Description = "Snap text baselines to the siblings' baselines",
    });
    this.Add("snap.spacing", new("&Spacing", "Layout", () => this.SetSnapOption(baselines: _snapBaselines, spacing: !_snapSpacing)) {
      IsChecked = () => _snapSpacing,
      Description = "Snap to the margins and the container's padding, with the distance shown",
    });
    this.Add("taborder.auto", new("&Automatic", "TabOrder", () => this.Arrange(s => s.AutoTabOrder())) {
      CanExecute = hasDocument,
      Description = "Number the tab order row by row, left to right (right to left on a right-to-left form), containers as units",
    });
    this.Add("taborder.after", new("After &selection", "TabOrder", () => this.Arrange(s => s.Selection.Primary is { } p && s.AutoTabOrderAfter(p))) {
      CanExecute = () => this.Surface is { } s && s.Selection.Primary is { } p && DesignTabOrder.TakesPart(s.Scene, p),
      Description = "Keep the order up to the selected control and number the rest in reading order",
    });
    this.Add("taborder.manual", new("Set by &clicking", "TabOrder", this.ToggleTabOrderMode) {
      CanExecute = hasDocument,
      IsChecked = () => this.Surface?.TabOrderMode == true,
      Description = "Show the tab order on the form; click the controls in order, Esc ends",
    });
    this.Add("layout.gridSize", new("Grid si&ze", "Grid", this.FillGridChoices) { Description = "The grid's pitch, for the dots and for snapping to the grid" });

    foreach (var dock in (ReadOnlySpan<DockStyle>)[DockStyle.None, DockStyle.Top, DockStyle.Bottom, DockStyle.Left, DockStyle.Right, DockStyle.Fill]) {
      var value = dock.ToString();
      this.Add("dock." + value, new(dock == DockStyle.None ? "No dock" : value, "Dock", () => this.Arrange(s => s.SetSelectionProperty("Dock", value))) {
        CanExecute = hasControls,
        Description = dock == DockStyle.None ? "Undock the selection" : $"Dock the selection: {value}",
      });
    }

    this.Add("code.handler", new("Default &handler", "Event", this.CreateDefaultHandler) {
      CanExecute = () => this.Surface?.Selection.Primary is not null,
      Description = "Create or show the selected component's default event handler",
    });

    this.Add("view.code", new("&Code", "Code", () => this.ViewCode()) {
      ShortcutKeys = Keys.F7,
      CanExecute = hasDocument,
      Description = "Show the form's code-behind",
    });
    this.Add("view.designer", new("&Design", "Design", this.ViewDesigner) {
      ShortcutKeys = Keys.Shift | Keys.F7,
      CanExecute = hasDocument,
      Description = "Show the design surface",
    });
    this.Add("view.designerFile", new("Designer &file", "CodeFile", () => this.ViewDesignerFile()) {
      CanExecute = hasDocument,
      Description = "Show the code the designer writes, read-only until you choose to edit it",
    });
    this.Add("file.reopenClosed", new("Reopen &closed", "Recent", () => this.ReopenClosedDocument()) {
      ShortcutKeys = Keys.Control | Keys.Shift | Keys.T,
      CanExecute = () => this.Session is not null && _closedDocuments.Count > 0,
      Description = "Open the code document closed last again",
    });

    this.Add("view.toolbox", new("&Toolbox", "Toolbox", () => this.ShowPane(_toolboxPane)) { ShortcutKeys = Keys.Control | Keys.Alt | Keys.X });
    this.Add("view.outline", new("&Outline", "Outline", () => this.ShowPane(_outlinePane)));
    this.Add("view.properties", new("&Properties", "Properties", () => this.ShowPane(_propertiesPane)) { ShortcutKeys = Keys.F4 });
    this.Add("view.errors", new("&Errors", "Error", () => this.ShowPane(_errorsPane)));
    this.Add("view.resetLayout", new("&Reset layout", "ResetLayout", this.ResetLayout) { Description = "Put the panes back where they started" });
    var hasView = () => this.SurfaceView is not null;
    this.Add("view.zoomIn", new("Zoom &in", "ZoomIn", () => this.SurfaceView?.ZoomIn()) {
      ShortcutKeys = Keys.Control | Keys.Oemplus,
      CanExecute = () => this.SurfaceView is { } view && view.Zoom < DesignSurfaceView.MaxZoom,
    });
    this.Add("view.zoomOut", new("Zoom &out", "ZoomOut", () => this.SurfaceView?.ZoomOut()) {
      ShortcutKeys = Keys.Control | Keys.OemMinus,
      CanExecute = () => this.SurfaceView is { } view && view.Zoom > DesignSurfaceView.MinZoom,
    });
    this.Add("view.zoom100", new("&100%", "ZoomFit", () => this.SetZoom(1)) { ShortcutKeys = Keys.Control | Keys.D0, CanExecute = hasView, Description = "Show the form at its real size" });
    this.Add("view.culture", new("&Culture", "World", items => _cultureLists.Add(items)) {
      CanExecute = () => _cultureMenu.Visible, Description = "Edit the form in a specific language",
    });
    this.Add("view.zoom", new("&Zoom", "ZoomIn", this.FillZoomChoices) { CanExecute = hasView, Description = "Zoom from 25% to 400%" });
    this.Add("view.rulers", new("R&ulers", "Rulers", () => this.SetShowRulers(!this.Appearance.Settings.ShowRulers)) {
      IsChecked = () => this.Appearance.Settings.ShowRulers,
      Description = "Rulers around the form: drag out of one to add a guide",
    });
    this.Add("view.grid", new("&Grid", "Grid", () => this.SetShowGrid(!this.Appearance.Settings.ShowGrid)) {
      IsChecked = () => this.Appearance.Settings.ShowGrid,
      Description = "Grid dots on the form; hidden while zoomed out too far to tell them apart",
    });
    this.Add("view.boxModel", new("&Box model", "Layout", () => this.SetShowBoxModel(!this.Appearance.Settings.ShowBoxModel)) {
      IsChecked = () => this.Appearance.Settings.ShowBoxModel,
      Description = "The selected control's margin, border and padding, and the anchor lines or docked edges that tie it to its container",
    });
    this.Add("view.clearGuides", new("&Clear guides", "Delete", this.ClearGuides) {
      CanExecute = () => this.Surface is { } surface && surface.VerticalGuides.Count + surface.HorizontalGuides.Count > 0,
      Description = "Remove every guide pulled out of the rulers",
    });

    this.Add("tools.serveMcp", new("Serve over &MCP", "Launch", () => _ = this.ToggleMcpAsync()) {
      IsChecked = () => this.Mcp.IsServing,
      Description = "Serve the open form to assistant tools over MCP",
    });
    this.Add("tools.copyMcpToken", new("Copy MCP &token", "Copy", this.CopyMcpToken) { CanExecute = () => this.Mcp.IsServing });

    var highContrast = () => this.Appearance.IsHighContrast ? "High contrast is on: the designer uses the desktop's theme." : null;
    this.Add("view.theme", new("&Theme", "Theme", this.FillThemeChoices) { CanExecute = () => !this.Appearance.IsHighContrast, Remark = highContrast, Description = "The designer's theme" });
    this.Add("view.accent", new("&Accent", "Palette", this.FillAccentChoices) { CanExecute = () => !this.Appearance.IsHighContrast, Remark = highContrast, Description = "The accent colour" });
    this.Add("theme.new", new("&New theme", "New", () => { this.NewTheme(); }) {
      Description = "Start a theme from the one the form is previewed in, and edit it beside the form",
    });
    this.Add("theme.edit", new("&Edit theme", "Palette", this.EditPreviewTheme) {
      CanExecute = () => _preview?.FilePath is not null,
      Description = "Edit the project theme the form is previewed in",
    });
    this.Add("view.preview", new("Form &preview", "Preview", this.FillPreviewChoices) { Description = "The theme the form is shown in" });
    this.Add("view.vision", new("&Vision simulation", "Preview", () => { this.ShowVisionPreview(); }) {
      CanExecute = () => this.Surface is not null,
      Description = "See the form with a colour-vision deficiency, blurred vision or reduced contrast, beside the normal rendering",
    });
  }

  private void Arrange(Func<DesignSurface, bool> change) {
    if (this.Surface is not { } surface)
      return;

    change(surface);
    this.ShowError(surface.LastError);
  }

  /// <summary>Turns the tab-order overlay on or off.</summary>
  private void ToggleTabOrderMode() {
    if (this.Surface is not { } surface)
      return;

    surface.TabOrderMode = !surface.TabOrderMode;
    _status.Text = surface.TabOrderMode ? "Click the controls in tab order; Esc ends." : "Tab order set.";
    this.UpdateState();
  }

  private void SetLayoutMode(DesignLayoutMode mode) {
    _layoutMode = mode;
    if (this.Surface is { } surface)
      surface.LayoutMode = mode;

    this.UpdateState();
  }

  private void SetSnapOption(bool baselines, bool spacing) {
    _snapBaselines = baselines;
    _snapSpacing = spacing;
    if (this.Surface is { } surface) {
      surface.SnapBaselines = baselines;
      surface.SnapSpacing = spacing;
    }

    this.UpdateState();
  }

  private void SetZoom(double zoom) {
    if (this.SurfaceView is { } view)
      view.Zoom = zoom;
  }

  private void SetShowRulers(bool show) {
    this.Appearance.Settings.ShowRulers = show;
    if (this.SurfaceFrame is { } frame)
      frame.ShowRulers = show;
    this.SaveSettings();
    this.UpdateState();
  }

  private void SetShowGrid(bool show) {
    this.Appearance.Settings.ShowGrid = show;
    if (this.SurfaceView is { } view)
      view.ShowGrid = show;
    this.SaveSettings();
    this.UpdateState();
  }

  private void SetShowBoxModel(bool show) {
    this.Appearance.Settings.ShowBoxModel = show;
    if (this.Surface is { } surface)
      surface.ShowBoxModel = show;
    this.SaveSettings();
    this.UpdateState();
  }

  private void SetGridSize(int pitch) {
    this.Appearance.Settings.GridSize = pitch;
    if (this.Surface is { } surface)
      surface.GridSize = new(pitch, pitch);
    if (this.SurfaceView is { } view) {
      view.ShowGrid = !view.ShowGrid;
      view.ShowGrid = this.Appearance.Settings.ShowGrid;
    }

    this.SaveSettings();
    this.UpdateState();
  }

  private void ClearGuides() {
    if (this.Surface is not { } surface)
      return;

    surface.VerticalGuides.Clear();
    surface.HorizontalGuides.Clear();
    this.UpdateState();
  }

  private void FillZoomChoices(ToolStripItemCollection items) {
    foreach (var level in DesignSurfaceView.ZoomLevels.Reverse()) {
      var item = new ToolStripMenuItem(ZoomText(level)) { Tag = level };
      item.Click += (_, _) => this.SetZoom(level);
      items.Add(item);
    }
  }

  private void FillToleranceChoices(ToolStripItemCollection items) {
    foreach (var distance in (ReadOnlySpan<int>)[0, 2, 4, 6, 8, 10, 12]) {
      var item = new ToolStripMenuItem($"{distance} px") { Tag = distance };
      item.Click += (_, _) => {
        _snapThreshold = distance;
        if (this.Surface is { } surface)
          surface.SnapThreshold = distance;
        this.UpdateState();
      };
      items.Add(item);
    }
  }

  private void FillGridChoices(ToolStripItemCollection items) {
    foreach (var pitch in (ReadOnlySpan<int>)[4, 5, 8, 10, 16, 20, 24]) {
      var item = new ToolStripMenuItem($"{pitch} px") { Tag = pitch };
      item.Click += (_, _) => this.SetGridSize(pitch);
      items.Add(item);
    }
  }

  private static string ZoomText(double zoom) => $"{Math.Round(zoom * 100)}%";

  private void CreateDefaultHandler() {
    if (_inspector is { } inspector)
      this.ShowHandler(inspector.CreateDefaultHandler(), inspector.LastError);
  }

  private void FillThemeChoices(ToolStripItemCollection items) {
    foreach (var (text, choice) in (ReadOnlySpan<(string, DesignerThemeChoice)>)[("&System", DesignerThemeChoice.System), ("&Light", DesignerThemeChoice.Light), ("&Dark", DesignerThemeChoice.Dark)]) {
      var item = new ToolStripMenuItem(text) { Tag = choice };
      item.Click += (_, _) => this.SetTheme(choice);
      items.Add(item);
    }
  }

  private void FillPreviewChoices(ToolStripItemCollection items) {
    foreach (var (text, choice) in (ReadOnlySpan<(string, DesignerThemeChoice)>)[("&System", DesignerThemeChoice.System), ("&Light", DesignerThemeChoice.Light), ("&Dark", DesignerThemeChoice.Dark)]) {
      var item = new ToolStripMenuItem(text) { Tag = choice };
      item.Click += (_, _) => this.SetFormPreview(choice);
      items.Add(item);
    }
  }

  private void FillAccentChoices(ToolStripItemCollection items) {
    var system = new ToolStripMenuItem("&System") { Tag = null };
    system.Click += (_, _) => this.SetAccent(null);
    items.Add(system);
    items.Add(new ToolStripSeparator());
    foreach (var (name, color) in DesignerAppearance.Accents) {
      var accent = new ToolStripMenuItem(name) { Tag = color };
      accent.Click += (_, _) => this.SetAccent(color);
      items.Add(accent);
    }
  }

  /// <summary>Checks the current theme, accent and preview in every menu and settings box that offers them, and enables them.</summary>
  private void ApplyMenuChecks() {
    var settings = this.Appearance.Settings;
    foreach (var item in ChoicesOf(this.Command("view.theme")))
      item.Checked = item.Tag is DesignerThemeChoice choice && choice == settings.Theme;
    foreach (var item in ChoicesOf(this.Command("view.accent")))
      item.Checked = Equals(item.Tag as Color?, settings.Accent);
    foreach (var item in ChoicesOf(this.Command("view.preview")))
      item.Checked = item.Tag is DesignerThemeChoice choice && choice == settings.FormPreview;

    this.Command("view.theme").Refresh();
    this.Command("view.accent").Refresh();

    _syncingSettings = true;
    try {
      if (_settingsBoxes.Count == 3) {
        _settingsBoxes[0].SelectedIndex = (int)settings.Theme;
        _settingsBoxes[1].SelectedIndex = settings.Accent is { } accent ? 1 + DesignerAppearance.Accents.ToList().FindIndex(a => a.Color.ToArgb() == accent.ToArgb()) : 0;
        _settingsBoxes[2].SelectedIndex = (int)settings.FormPreview;
        _settingsBoxes[0].Enabled = _settingsBoxes[1].Enabled = !this.Appearance.IsHighContrast;
      }
    } finally {
      _syncingSettings = false;
    }
  }

  /// <summary>The choice items of a command with <see cref="ShellCommand.Choices"/>, in every view of it.</summary>
  private static IEnumerable<ToolStripMenuItem> ChoicesOf(ShellCommand command)
    => command.Views.SelectMany(view => view switch {
      ToolStripMenuItem menu => menu.DropDownItems.OfType<ToolStripMenuItem>(),
      RibbonButton { DropDownMenu: { } drop } => drop.Items.OfType<ToolStripMenuItem>(),
      _ => [],
    });

  #endregion

  #region Ribbon and hamburger menu

  private void BuildRibbon() {
    _ribbon.ImageList = _images;
    var home = new RibbonTab("Home");
    home.Groups.AddRange(
        this.Group("Edit", RibbonItemSize.Large, "edit.undo", "edit.redo", "edit.delete"),
        this.Group("Align to", RibbonItemSize.Small, "target.primary", "target.selection", "target.parent", "target.form"),
        this.Group("Align", RibbonItemSize.Small, "align.lefts", "align.centers", "align.rights", "align.tops", "align.middles", "align.bottoms"),
        this.Group("Size", RibbonItemSize.Small, "size.width", "size.height", "size.both"),
        this.Group("Distribute", RibbonItemSize.Small, "distribute.horizontal", "distribute.vertical", "gaps.horizontal", "gaps.vertical"),
        this.Group("Position", RibbonItemSize.Small, "position.swap", "pack.horizontal", "pack.vertical"),
        this.Group("Transform", RibbonItemSize.Small, "flip.horizontal", "flip.vertical", "rotate.clockwise", "flow.reverse"));

    var layout = new RibbonTab("Layout");
    layout.Groups.AddRange(
        this.Group("Snap", RibbonItemSize.Small, "snap.lines", "snap.grid", "snap.none"),
        this.Group("Snap to", RibbonItemSize.Small, "snap.baselines", "snap.spacing", "layout.gridSize"),
        this.Group("Alignment", RibbonItemSize.Small, "snap.containerEdges", "snap.controlEdges", "snap.centers"),
        this.Group("Smart guides", RibbonItemSize.Small, "snap.guides", "snap.dimensions", "snap.gaps", "snap.tolerance"),
        this.Group("Tab order", RibbonItemSize.Small, "taborder.auto", "taborder.after", "taborder.manual"),
        this.Group("Dock", RibbonItemSize.Small, "dock.None", "dock.Top", "dock.Bottom", "dock.Left", "dock.Right", "dock.Fill"));

    var code = new RibbonTab("Code");
    code.Groups.AddRange(
        this.Group("View", RibbonItemSize.Large, "view.code", "view.designer"),
        this.Group("Files", RibbonItemSize.Small, "view.designerFile", "file.reopenClosed"),
        this.Group("Events", RibbonItemSize.Large, "code.handler"));

    var view = new RibbonTab("View");
    view.Groups.AddRange(
        this.Group("Language", RibbonItemSize.Large, "view.culture"),
        this.Group("Panes", RibbonItemSize.Small, "view.toolbox", "view.outline", "view.properties", "view.errors"),
        this.Group("Zoom", RibbonItemSize.Small, "view.zoomIn", "view.zoomOut", "view.zoom100", "view.zoom"),
        this.Group("Show", RibbonItemSize.Small, "view.rulers", "view.grid", "view.boxModel", "view.clearGuides"),
        this.Group("Layout", RibbonItemSize.Large, "view.resetLayout"),
        this.Group("Appearance", RibbonItemSize.Large, "view.theme", "view.accent", "view.preview"),
        this.Group("Form theme", RibbonItemSize.Large, "theme.new", "theme.edit"),
        this.Group("Accessibility", RibbonItemSize.Large, "view.vision"));

    _controlTab.Groups.AddRange(
        this.Group("Dock", RibbonItemSize.Small, "dock.None", "dock.Top", "dock.Bottom", "dock.Left", "dock.Right", "dock.Fill"),
        this.Group("Events", RibbonItemSize.Large, "code.handler"),
        this.Group("Edit", RibbonItemSize.Large, "edit.delete"));

    var tools = new RibbonTab("Tools");
    tools.Groups.Add(this.Group("Migration", RibbonItemSize.Large, "file.import"));
    tools.Groups.Add(this.Group("MCP", RibbonItemSize.Large, "tools.serveMcp", "tools.copyMcpToken"));

    _ribbon.Tabs.AddRange(home, _insertTab, layout, code, view, tools, _controlTab);
    _ribbon.ContextualTabGroups.Add(_controlTools);
    _controlTools.Add(_controlTab);
    this.FillInsertTab();

    _ribbon.QuickAccessItems.AddRange(
        (RibbonButton)this.Command("file.save").CreateButton(_images, RibbonItemSize.Small),
        (RibbonButton)this.Command("edit.undo").CreateButton(_images, RibbonItemSize.Small),
        (RibbonButton)this.Command("edit.redo").CreateButton(_images, RibbonItemSize.Small));
    _hamburger.DropDownMenu = _hamburgerMenu;

    _ribbon.Height = _ribbon.NaturalHeight;
    _ribbon.PreferredHeightChanged += (_, _) => {
      if (!_ribbon.Minimized && _ribbon.Height != _ribbon.NaturalHeight)
        _ribbon.Height = _ribbon.NaturalHeight;
    };
  }

  private RibbonGroup Group(string text, RibbonItemSize size, params string[] commands) {
    var group = new RibbonGroup(text) { ImageKey = this.Command(commands[0]).Icon };
    foreach (var id in commands) {
      var item = this.Command(id).CreateButton(_images, size);
      item.Tag = id;
      group.Items.Add(item);
    }

    return group;
  }

  /// <summary>The most buttons an Insert group holds: five columns of three, so a collapsed group's flyout stays narrow.</summary>
  public const int InsertGroupSize = 15;

  /// <summary>
  /// Fills the Insert tab and the hamburger menu's Insert menu from the toolbox: a group per category, a
  /// button per control. A category with more than <see cref="InsertGroupSize"/> controls is split into
  /// alphabetical groups (<c>Controls A–D</c>), so each fits the ribbon or collapses into a short flyout.
  /// </summary>
  private void FillInsertTab() {
    foreach (var id in _commands.Keys.Where(k => k.StartsWith("insert.", StringComparison.Ordinal)).ToList())
      _commands.Remove(id);

    _insertTab.Groups.Clear();
    _insertMenu.DropDownItems.Clear();
    foreach (var (category, types) in ToolboxView.Groups(this.Catalog))
      foreach (var chunk in types.Chunk(InsertGroupSize)) {
        var text = types.Count <= InsertGroupSize
          ? category
          : $"{category} {char.ToUpperInvariant(chunk[0].Name[0])}\u2013{char.ToUpperInvariant(chunk[^1].Name[0])}";
        var group = new RibbonGroup(text) { ImageKey = DesignerIcons.ToolboxKey(chunk[0]) };
        var menu = new ToolStripMenuItem(text);
        foreach (var type in chunk) {
          var typeName = ReferenceEquals(this.Catalog.Find(type.Name), type) ? type.Name : type.FullName;
          var command = this.Add("insert." + typeName, new(type.Name, DesignerIcons.ToolboxKey(type), () => this.AddFromToolbox(typeName)) {
            CanExecute = () => this.Session is not null,
            Description = $"Add a {type.Name} to the selected container",
          });
          var button = command.CreateButton(_images, RibbonItemSize.Small);
          button.Tag = "insert." + typeName;
          group.Items.Add(button);
          menu.DropDownItems.Add(command.CreateMenuItem(_images));
        }

        _insertTab.Groups.Add(group);
        _insertMenu.DropDownItems.Add(menu);
      }
  }

  private void BuildHamburgerMenu() {
    var file = new ToolStripMenuItem("&File");
    foreach (var id in (ReadOnlySpan<string>)["file.new", "file.open", "file.import"])
      file.DropDownItems.Add(this.Command(id).CreateMenuItem(_images));
    file.DropDownItems.Add(_recentMenu);
    foreach (var id in (ReadOnlySpan<string>)["file.save", "file.saveAs"])
      file.DropDownItems.Add(this.Command(id).CreateMenuItem(_images));
    file.DropDownItems.Add(new ToolStripSeparator());
    file.DropDownItems.Add(this.Command("file.exit").CreateMenuItem(_images));
    _hamburgerMenu.Items.Add(file);

    foreach (var tab in _ribbon.Tabs) {
      if (ReferenceEquals(tab, _controlTab))
        continue;

      if (ReferenceEquals(tab, _insertTab)) {
        _hamburgerMenu.Items.Add(_insertMenu);
        continue;
      }

      var menu = new ToolStripMenuItem("&" + tab.Text);
      foreach (var group in tab.Groups) {
        if (menu.DropDownItems.Count > 0)
          menu.DropDownItems.Add(new ToolStripSeparator());

        foreach (var item in group.Items)
          if (item.Tag is string id)
            menu.DropDownItems.Add(this.Command(id).CreateMenuItem(_images));
      }

      _hamburgerMenu.Items.Add(menu);
    }

    _hamburgerMenu.Items.Add(_rules);
    this.ThemeMenu = (ToolStripMenuItem)this.Command("view.theme").Views.Last();
    this.AccentMenu = (ToolStripMenuItem)this.Command("view.accent").Views.Last();
    this.PreviewMenu = (ToolStripMenuItem)this.Command("view.preview").Views.Last();
    this.ApplyMenuChecks();
  }

  /// <summary>
  /// Minimizes the ribbon and puts the hamburger menu on the Quick Access Toolbar while the window is
  /// narrower than <see cref="MinimumRibbonWidth"/>; a wide window gets the ribbon back as it was.
  /// </summary>
  private void FitRibbonToWidth() {
    var narrow = this.ClientSize.Width < MinimumRibbonWidth;
    if (narrow == this.IsNarrow)
      return;

    this.IsNarrow = narrow;
    if (narrow) {
      _minimizedBeforeNarrow = _ribbon.Minimized;
      _ribbon.Minimized = true;
      _ribbon.QuickAccessItems.Add(_hamburger);
    } else {
      _ribbon.QuickAccessItems.Remove(_hamburger);
      _ribbon.Minimized = _minimizedBeforeNarrow;
    }
  }

  #endregion

  #region Backstage

  private void BuildBackstage() {
    foreach (var id in (ReadOnlySpan<string>)["file.new", "file.open", "file.import", "file.save", "file.saveAs"])
      this.AddBackstageCommand(id);

    var recentButtons = new Panel { Dock = DockStyle.Top, Height = 36 };
    var open = new Button { Text = "Open", Bounds = new(0, 4, 120, 28) };
    open.Click += (_, _) => this.OpenRecent();
    var pin = new Button { Text = "Pin / unpin", Bounds = new(128, 4, 120, 28) };
    pin.Click += (_, _) => {
      if (_recentList.SelectedItem?.Tag is RecentItem item)
        _recent.SetPinned(item.Path, !item.Pinned);
    };
    var remove = new Button { Text = "Remove", Bounds = new(256, 4, 120, 28) };
    remove.Click += (_, _) => {
      if (_recentList.SelectedItem?.Tag is RecentItem item)
        _recent.Remove(item.Path);
    };
    recentButtons.Controls.AddRange(open, pin, remove);
    _recentList.Columns.AddRange([new ColumnHeader("Form", 220), new ColumnHeader("Folder", 420), new ColumnHeader("Pinned", 70)]);
    _recentList.ItemActivate += (_, _) => this.OpenRecent();
    var recentPage = new Panel();
    recentPage.Controls.Add(_recentList);
    recentPage.Controls.Add(recentButtons);
    _backstage.Items.Add(new BackstagePage("Recent", recentPage));

    _backstage.Items.Add(new BackstagePage("Settings", this.BuildSettingsPage()));
    _backstage.Items.Add(new BackstagePage("About", new Label {
      Text = $"{AppName}{Environment.NewLine}{Environment.NewLine}"
        + $"A form designer for NativeForms, built from NativeForms controls.{Environment.NewLine}"
        + "Icons: Fluent UI System Icons and Fluent Emoji (MIT licence).",
    }));
    this.AddBackstageCommand("file.exit");

    _ribbon.ApplicationButton = new RibbonApplicationButton("File") { Backstage = _backstage, ShortcutKeys = Keys.Alt | Keys.F };
  }

  private void AddBackstageCommand(string id) {
    var command = this.Command(id);
    var item = new BackstageCommand(ShellCommand.StripMnemonic(command.Text)) { Enabled = command.Enabled };
    item.Click += (_, _) => command.Execute();
    _backstage.Items.Add(item);
    _backstageCommands.Add((item, command));
  }

  private Panel BuildSettingsPage() {
    var page = new Panel();
    string[][] choices = [
      ["System", "Light", "Dark"],
      ["System", .. DesignerAppearance.Accents.Select(a => a.Name)],
      ["System", "Light", "Dark"],
    ];
    string[] captions = ["Designer theme", "Accent colour", "Form preview"];
    for (var i = 0; i < captions.Length; ++i) {
      page.Controls.Add(new Label { Text = captions[i], Bounds = new(0, 8 + (i * 36), 140, 24) });
      var box = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Bounds = new(150, 4 + (i * 36), 180, 28) };
      box.Items.AddRange(choices[i]);
      var which = i;
      box.SelectedIndexChanged += (_, _) => {
        if (_syncingSettings || box.SelectedIndex < 0)
          return;

        switch (which) {
          case 0:
            this.SetTheme((DesignerThemeChoice)box.SelectedIndex);
            break;
          case 1:
            this.SetAccent(box.SelectedIndex == 0 ? null : DesignerAppearance.Accents[box.SelectedIndex - 1].Color);
            break;
          default:
            this.SetFormPreview((DesignerThemeChoice)box.SelectedIndex);
            break;
        }
      };
      _settingsBoxes.Add(box);
      page.Controls.Add(box);
    }

    return page;
  }

  private void OpenRecent() {
    if (_recentList.SelectedItem?.Tag is not RecentItem item)
      return;

    _backstage.Close();
    this.Open(item.Path);
  }

  /// <summary>Records an opened form in the recent list and the settings.</summary>
  private void Remember(string path) => _recent.Add(Path.GetFullPath(path));

  private void SaveRecent() {
    var text = new StringWriter();
    _recent.Save(text);
    this.Appearance.Settings.Recent = text.ToString();
    this.SaveSettings();
  }

  /// <summary>Shows the recent forms in the backstage and the hamburger menu.</summary>
  private void ShowRecent() {
    _recentList.Items.Clear();
    _recentMenu.DropDownItems.Clear();
    foreach (var item in _recent) {
      _recentList.Items.Add(new ListViewItem(item.DisplayName, Path.GetDirectoryName(item.Path) ?? "", item.Pinned ? "Pinned" : "") { Tag = item });
      var path = item.Path;
      var menuItem = new ToolStripMenuItem(item.DisplayName) { ToolTipText = path, ImageList = item.Pinned ? _images : null, ImageKey = item.Pinned ? "Pin" : null };
      menuItem.Click += (_, _) => this.Open(path);
      _recentMenu.DropDownItems.Add(menuItem);
    }

    if (_recent.Count == 0)
      _recentMenu.DropDownItems.Add(new ToolStripMenuItem("No recent forms") { Enabled = false });

  }

  #endregion

  #region Panes and layout

  private void BuildPanes() {
    _dock.ImageList = _images;
    _surfaceHost.Controls.Add(new Label {
      Text = "Open a form (Ctrl+O) or create one (Ctrl+N).",
      Bounds = new(24, 24, 480, 24),
    });
    _documentPane.Controls.Add(_surfaceHost);
    var designHeader = new Panel { Dock = DockStyle.Top, Height = CodeDocument.HeaderHeight };
    _designSwitch.Location = new(6, 4);
    _designSwitch.SelectedIndexChanged += (_, _) => this.OnSwitch(_designSwitch);
    designHeader.Controls.Add(_designSwitch);
    _previewBox.SelectedIndexChanged += (_, _) => this.OnPreviewBoxChanged();
    designHeader.Controls.Add(_previewBox);
    _documentPane.Controls.Add(designHeader);
    _documentPane.Controls.Add(this.CultureBanner);
    _toolboxPane.Controls.Add(_toolboxHost);
    _outlinePane.Controls.Add(_outlineHost);
    _propertiesPane.Controls.Add(_inspectorHost);
    this.BuildErrorsPane();

    // A closed tool pane only hides, so the View tab can bring it back to where it was; a code document closes.
    _dock.ContentClosing += (_, e) => {
      if (ReferenceEquals(e.Content, _closingPane) || this.CloseCodeDocument(e.Content))
        return;

      if (this.CloseThemeEditor(e.Content, out var keep)) {
        e.Cancel = keep;
        return;
      }

      e.Cancel = true;
      if (!ReferenceEquals(e.Content, _documentPane))
        e.Content.DockState = DockState.Hidden;
    };
    _dock.ActiveContentChanged += (_, _) => {
      if (this.Culture.Length != 0 && _codeDocuments.Any(d => d.Pane == _dock.ActiveContent))
        this.SelectCulture("", activateSurface: false);
      this.ShowDocumentInfo();
      this.UpdateErrorScope();
    };
  }

  /// <summary>The default arrangement: the toolbox left, the outline over the (taller) properties right, the errors along the bottom.</summary>
  private void ArrangeDefault() {
    _dock.AddDocument(_documentPane);
    _dock.Add(_toolboxPane, DockState.Docked, DockEdge.Left);
    _dock.Add(_propertiesPane, DockState.Docked, DockEdge.Right);
    _dock.DockBeside(_outlinePane, _propertiesPane, DockEdge.Top);
    _dock.Add(_errorsPane, DockState.Docked, DockEdge.Bottom);
    _documentPane.Activate();
  }

  private DockContent? PaneOf(string id) => id switch {
    "design" => _documentPane,
    "toolbox" => _toolboxPane,
    "outline" => _outlinePane,
    "properties" => _propertiesPane,
    "errors" => _errorsPane,
    _ => null,
  };

  /// <summary>Arranges the panes as the settings remember them, or the default way.</summary>
  private void RestoreLayout() {
    this.ArrangeDefault();
    _defaultLayout = _dock.SaveLayout();
    if (this.Appearance.Settings.Layout is not { } layout)
      return;

    try {
      _dock.LoadLayout(layout, this.PaneOf);
    } catch (Exception e) when (e is FormatException or ArgumentException or InvalidOperationException or IndexOutOfRangeException) {
      _dock.LoadLayout(_defaultLayout, this.PaneOf);
      return;
    }

    // A layout that lost a pane (an older version, a hand-edited file) is no layout to keep.
    if (!_dock.Contents.Contains(_documentPane) || _documentPane.DockState != DockState.Document)
      _dock.LoadLayout(_defaultLayout, this.PaneOf);
  }

  /// <summary>Remembers the panes' arrangement in the settings; the window does this when it closes.</summary>
  public void SaveLayout() {
    this.Appearance.Settings.Layout = _dock.SaveLayout();
    this.SaveSettings();
  }

  /// <summary>Puts the panes back into the default arrangement, and forgets the saved one.</summary>
  public void ResetLayout() {
    _dock.LoadLayout(_defaultLayout, this.PaneOf);
    this.Appearance.Settings.Layout = null;
    this.SaveSettings();
  }

  /// <summary>Shows a pane where it was last docked and brings it to the front.</summary>
  public void ShowPane(DockContent pane) {
    ArgumentNullException.ThrowIfNull(pane);
    if (pane.DockState == DockState.Hidden)
      pane.Show();

    pane.Activate();
  }

  #endregion

  /// <summary>Puts the document's state into the title, the commands, the contextual tab and the status bar.</summary>
  private void UpdateState() {
    var session = this.Session;
    this.Text = TitleOf(session);
    foreach (var command in _commands.Values)
      command.Refresh();
    var zoom = this.SurfaceView?.Zoom ?? 1;
    _zoomButton.Text = ZoomText(zoom);
    _zoomButton.Enabled = this.SurfaceView is not null;
    foreach (var item in ChoicesOf(this.Command("view.zoom")).Concat(_zoomButton.DropDownItems.OfType<ToolStripMenuItem>()))
      item.Checked = item.Tag is double level && Math.Abs(level - zoom) < 1e-9;
    foreach (var item in ChoicesOf(this.Command("layout.gridSize")))
      item.Checked = item.Tag is int pitch && pitch == this.Appearance.Settings.GridSize;
    foreach (var item in ChoicesOf(this.Command("snap.tolerance")))
      item.Checked = item.Tag is int distance && distance == _snapThreshold;
    foreach (var (item, command) in _backstageCommands)
      item.Enabled = command.Enabled;

    if (session is null)
      _documentPane.Title = "Design";

    this.ShowDocumentTitles();
    this.ShowDocumentInfo();

    var surface = this.Surface;
    var primary = surface?.Selection.Primary;
    var control = primary is null || primary == DesignDocument.RootName ? null : surface!.Scene.Find(primary);
    _controlTools.Visible = control is not null;
    if (control is not null && surface!.History.Document.FindComponent(primary!) is { } component)
      _controlTab.Text = component.TypeName[(component.TypeName.LastIndexOf('.') + 1)..];

    _selectionInfo.Text = surface is null || primary is null || surface.Scene.Find(primary) is not { } selected
      ? ""
      : primary == DesignDocument.RootName
        ? $"Form  {selected.Width} × {selected.Height}"
        : $"{primary}  {selected.Left}, {selected.Top}  {selected.Width} × {selected.Height}"
          + (surface.Selection.Count > 1 ? $"  (+{surface.Selection.Count - 1})" : "");
  }
}
