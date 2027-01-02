using System.Drawing;
using System.Globalization;
using System.Text.Json.Nodes;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms.Design;

/// <summary>Which edge or centre line <see cref="DesignSurface.Align(DesignAlignment)"/> lines the selection up on.</summary>
public enum DesignAlignment {
  /// <summary>The left edges.</summary>
  Lefts,

  /// <summary>The vertical centre lines.</summary>
  Centers,

  /// <summary>The right edges.</summary>
  Rights,

  /// <summary>The top edges.</summary>
  Tops,

  /// <summary>The horizontal centre lines.</summary>
  Middles,

  /// <summary>The bottom edges.</summary>
  Bottoms,
}

/// <summary>How moving and resizing align a component.</summary>
public enum DesignLayoutMode {
  /// <summary>Edges snap to sibling and container edges within <see cref="DesignSurface.SnapThreshold"/> pixels, and snap lines show.</summary>
  SnapLines,

  /// <summary>Locations and sizes snap to <see cref="DesignSurface.GridSize"/>.</summary>
  SnapToGrid,

  /// <summary>No snapping.</summary>
  None,
}

/// <summary>
/// The design surface without its display: selection, hit-testing, moving and resizing by mouse and
/// keyboard, snap lines, rubber-band selection and toolbox drops, over the live <see cref="Scene"/>.
/// Every change runs through the command layer (<see cref="Commands"/>) as one step on the
/// <see cref="DesignHistory"/>, so the file stays the single source of truth and undo and redo cover
/// everything. A host feeds it pointer and key input in surface
/// coordinates and draws <see cref="GripsOf"/>, <see cref="SnapLines"/> and <see cref="RubberBand"/>.
/// </summary>
/// <example>
/// <code>
/// var surface = new DesignSurface(new DesignHistory(DesignDocument.Parse(text)), ToolkitCatalog.Catalog);
/// surface.MouseDown(new(20, 20), MouseButtons.Left, KeyModifiers.None);   // on button1
/// surface.MouseMove(new(30, 20));
/// surface.MouseUp(new(30, 20));                                           // button1.Location.X + 10
/// surface.Undo();                                                         // and back
/// </code>
/// </example>
public sealed partial class DesignSurface {
  /// <summary>How far, in pixels, the pointer must travel with the button down before a press becomes a drag.</summary>
  public const int DragThreshold = 3;

  /// <summary>The size a dropped control gets when its type starts with no size of its own (the Windows Forms button size).</summary>
  public static readonly Size DropSize = new(75, 23);

  private Mode _mode;
  private Point _start;
  private KeyModifiers _modifiers;
  private string? _toggleOnClick;
  private GripKind _grip;
  private readonly List<(string Name, Rectangle Start)> _dragged = [];
  private Rectangle _preview;
  private Point _delta;
  private IReadOnlyList<SnapLine> _snapLines = [];
  private SnapResult? _previousSnap;
  private Dictionary<string, DesignFinding> _badges = new(StringComparer.Ordinal);
  private string? _sceneText;
  private readonly System.Collections.ObjectModel.ObservableCollection<int> _verticalGuides = [];
  private readonly System.Collections.ObjectModel.ObservableCollection<int> _horizontalGuides = [];

  /// <summary>Opens a surface on a history's document.</summary>
  /// <param name="history">The document and its undo stack.</param>
  /// <param name="catalog">The design-time catalog that creates the controls and resolves toolbox items.</param>
  public DesignSurface(DesignHistory history, DesignerCatalog catalog) {
    ArgumentNullException.ThrowIfNull(history);
    ArgumentNullException.ThrowIfNull(catalog);
    this.History = history;
    this.Catalog = catalog;
    this.Scene = DesignScene.Build(history.Document, catalog);
    _sceneText = history.Text;
    this.Commands = new DesignerCommands(history, catalog) { Selection = this.Selection, SceneSource = () => this.Scene };
    this.Selection.Set(DesignDocument.RootName);
    this.Selection.Changed += (_, _) => {
      this.Remeasure();
      this.AdornersChanged?.Invoke(this, EventArgs.Empty);
    };
    history.Changed += (_, _) => this.Rebuild(force: false);
    _verticalGuides.CollectionChanged += (_, _) => this.OnGuidesChanged();
    _horizontalGuides.CollectionChanged += (_, _) => this.OnGuidesChanged();
  }

  private enum Mode { Idle, PendingMove, Moving, Resizing, PendingBand, Band }

  /// <summary>The document and its undo stack.</summary>
  public DesignHistory History { get; }

  /// <summary>The design-time catalog.</summary>
  public DesignerCatalog Catalog { get; }

  /// <summary>The command layer over this surface's document: every edit the surface makes goes through it.</summary>
  public DesignerCommands Commands { get; }

  /// <summary>The live controls of the current document; replaced after every change.</summary>
  public DesignScene Scene { get; private set; }

  /// <summary>The selected components.</summary>
  public DesignSelection Selection { get; } = new();

  /// <summary>How moving and resizing align; snap lines by default.</summary>
  public DesignLayoutMode LayoutMode { get; set; } = DesignLayoutMode.SnapLines;

  /// <summary>The grid cell size for <see cref="DesignLayoutMode.SnapToGrid"/> and Ctrl+arrow steps; 8×8 by default.</summary>
  public Size GridSize { get; set; } = new(8, 8);

  /// <summary>The snap-line pull distance in pixels.</summary>
  public int SnapThreshold { get; set; } = SnapEngine.DefaultThreshold;

  /// <summary>Which edges, guides and geometric relationships attract the active control.</summary>
  public SnapFeatures SnapFeatures { get; set; } = SnapFeatures.Basic;

  /// <summary>
  /// The zoom of the view showing the surface (1 = real size). Grips and the container glyph shrink by it
  /// in surface coordinates, so they keep their size on screen and stay as easy to hit at any zoom.
  /// </summary>
  public double Zoom {
    get;
    set {
      ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
      if (field == value)
        return;

      field = value;
      this.AdornersChanged?.Invoke(this, EventArgs.Empty);
    }
  } = 1;

  /// <summary>The x of the vertical guides pulled out of the ruler, in surface coordinates; edges snap to them in <see cref="DesignLayoutMode.SnapLines"/>.</summary>
  public IList<int> VerticalGuides => _verticalGuides;

  /// <summary>The y of the horizontal guides, in surface coordinates.</summary>
  public IList<int> HorizontalGuides => _horizontalGuides;

  /// <summary>Whether a move snaps text baselines to the siblings' baselines; on by default.</summary>
  public bool SnapBaselines { get; set; } = true;

  /// <summary>Whether edges snap to the recommended spacing (the margins and the container's padding); on by default.</summary>
  public bool SnapSpacing { get; set; } = true;

  /// <summary>The snap lines of the drag in progress, in surface coordinates; empty otherwise.</summary>
  public IReadOnlyList<SnapLine> SnapLines => _snapLines;

  /// <summary>The rubber band being dragged out, normalized, in surface coordinates; empty when there is none.</summary>
  public Rectangle RubberBand { get; private set; }

  /// <summary>Whether a move, resize or rubber band is in progress.</summary>
  public bool IsDragging => _mode is Mode.Moving or Mode.Resizing or Mode.Band;

  /// <summary>Why the last command was refused (a property the code model cannot write), or <see langword="null"/>.</summary>
  public string? LastError { get; private set; }

  /// <summary>The rule badges: the most severe finding per component (<see cref="ShowFindings"/>).</summary>
  public IReadOnlyDictionary<string, DesignFinding> Badges => _badges;

  /// <summary>Shows rule findings as badges on their components, the most severe one per component.</summary>
  public void ShowFindings(IEnumerable<DesignFinding> findings) {
    ArgumentNullException.ThrowIfNull(findings);
    Dictionary<string, DesignFinding> badges = new(StringComparer.Ordinal);
    foreach (var finding in findings)
      if (finding.Severity != DesignRuleSeverity.None && (!badges.TryGetValue(finding.Component, out var shown) || finding.Severity > shown.Severity))
        badges[finding.Component] = finding;

    if (badges.Count == _badges.Count && badges.All(b => _badges.TryGetValue(b.Key, out var old) && old == b.Value))
      return;

    _badges = badges;
    this.AdornersChanged?.Invoke(this, EventArgs.Empty);
  }

  /// <summary>Raised when a guide was added, moved or removed (<see cref="VerticalGuides"/>, <see cref="HorizontalGuides"/>).</summary>
  public event EventHandler? GuidesChanged;

  private void OnGuidesChanged() {
    this.GuidesChanged?.Invoke(this, EventArgs.Empty);
    this.AdornersChanged?.Invoke(this, EventArgs.Empty);
  }

  /// <summary>Raised after <see cref="Scene"/> was rebuilt from the document.</summary>
  public event EventHandler? SceneChanged;

  /// <summary>Raised when what the adorner layer draws changed: selection, drag preview, snap lines, rubber band or badges.</summary>
  public event EventHandler? AdornersChanged;

  internal DesignSpacing? Spacing {
    get;
    set {
      if (field is not null)
        field.Changed -= this.SpacingChanged;
      field = value;
      if (field is not null)
        field.Changed += this.SpacingChanged;
      this.AdornersChanged?.Invoke(this, EventArgs.Empty);
    }
  }

  private void SpacingChanged(object? sender, EventArgs e) => this.AdornersChanged?.Invoke(this, EventArgs.Empty);

  /// <summary>The grips of a shown component (none for a tray component), disabled where they would fight its dock.</summary>
  public Grip[] GripsOf(string name) {
    ArgumentNullException.ThrowIfNull(name);
    if (this.Scene.Find(name) is not { } control)
      return [];

    return DesignGeometry.Grips(this.Scene.BoundsOf(name), control.Dock, name == DesignDocument.RootName, this.OnScreen(DesignGeometry.GripSize));
  }

  /// <summary>The move glyph of the primary selection when it is a movable container, else empty.</summary>
  public Rectangle ContainerGlyph
    => this.Selection.Primary is { } primary && primary != DesignDocument.RootName && this.Scene.IsContainer(primary) && this.IsMovable(primary)
      ? this.ScaledGlyph(this.Scene.BoundsOf(primary))
      : Rectangle.Empty;

  /// <summary>A length in screen pixels as surface pixels at the current <see cref="Zoom"/>.</summary>
  private int OnScreen(int pixels) => Math.Max(1, (int)Math.Round(pixels / this.Zoom));

  private Rectangle ScaledGlyph(Rectangle bounds) {
    var glyph = DesignGeometry.ContainerGlyph(bounds);
    if (this.Zoom == 1)
      return glyph;

    var size = this.OnScreen(DesignGeometry.ContainerGlyphSize);
    return new(bounds.X + this.OnScreen(DesignGeometry.GripSize + 3), bounds.Y - size - this.OnScreen(2), size, size);
  }

  /// <summary>Whether a component can be moved: shown, not the form, not docked, and not inherited from a private field of the base form.</summary>
  public bool IsMovable(string name)
    => name != DesignDocument.RootName && !this.Scene.IsLocked(name) && this.Scene.Find(name) is { Dock: DockStyle.None };

  #region Pointer

  /// <summary>
  /// A button went down at a surface point. A grip starts a resize, the container glyph or a component
  /// starts a move, the form's empty area starts a rubber band. Ctrl toggles, Shift adds to the selection.
  /// </summary>
  /// <returns>Whether the press was on the surface.</returns>
  public bool MouseDown(Point point, MouseButtons button, KeyModifiers modifiers) {
    if (this.TabOrderMode) {
      if (button == MouseButtons.Left && this.TabOrderTarget(point) is { } clicked)
        this.ClickTabOrder(clicked);

      return true;
    }

    this.Cancel();
    this.HideMeasurements();
    _start = point;
    _modifiers = modifiers;
    if (button != MouseButtons.Left) {
      if (this.Scene.HitTest(point) is not { } target)
        return false;

      if (!this.Selection.Contains(target))
        this.Selection.Set(target);

      return true;
    }

    foreach (var name in this.Selection.Names)
      if (DesignGeometry.GripAt(this.GripsOf(name), point) is var grip and not GripKind.None) {
        this.Selection.MakePrimary(name);
        _grip = grip;
        _dragged.Add((name, DesignScene.VisualBounds(this.Scene.Find(name)!)));
        _preview = _dragged[0].Start;
        _mode = Mode.Resizing;
        return true;
      }

    if (this.ContainerGlyph.Contains(point)) {
      this.BeginMove();
      return true;
    }

    if (this.Scene.HitTest(point) is not { } hit)
      return false;

    if (hit == DesignDocument.RootName) {
      if ((modifiers & (KeyModifiers.Control | KeyModifiers.Shift)) == 0)
        this.Selection.Set(hit);

      _mode = Mode.PendingBand;
      return true;
    }

    // Defer additive clicks until release. A modified drag of a new control must not
    // accidentally pull the previous selection along with it.
    if ((modifiers & KeyModifiers.Control) != 0 || ((modifiers & KeyModifiers.Shift) != 0 && !this.Selection.Contains(hit))) {
      _toggleOnClick = hit;
      _mode = Mode.PendingMove;
      return true;
    }

    this.Selection.MakePrimary(hit);
    this.BeginMove();
    return true;
  }

  /// <summary>The pointer moved to a surface point; drives the drag in progress, if any.</summary>
  public void MouseMove(Point point) => this.MouseMove(point, _modifiers);

  /// <summary>Updates the live preview from the original bounds and current modifier keys; while idle, Alt shows <see cref="Measurements"/>.</summary>
  public void MouseMove(Point point, KeyModifiers modifiers) {
    _modifiers = modifiers;
    if (_mode == Mode.Idle) {
      this.Hover(point, modifiers);
      return;
    }

    var dx = point.X - _start.X;
    var dy = point.Y - _start.Y;
    var beyond = Math.Max(Math.Abs(dx), Math.Abs(dy)) >= DragThreshold;
    switch (_mode) {
      case Mode.PendingMove when beyond:
        if (_toggleOnClick is { } hit) {
          _toggleOnClick = null;
          this.Selection.MakePrimary(hit);
          this.BeginMove();
          if (_mode == Mode.Idle)
            break;
        }
        _mode = Mode.Moving;
        this.UpdateMove(dx, dy);
        break;
      case Mode.Moving:
        this.UpdateMove(dx, dy);
        break;
      case Mode.Resizing:
        this.UpdateResize(dx, dy);
        break;
      case Mode.PendingBand when beyond:
      case Mode.Band:
        _mode = Mode.Band;
        this.RubberBand = Rectangle.FromLTRB(Math.Min(_start.X, point.X), Math.Min(_start.Y, point.Y), Math.Max(_start.X, point.X), Math.Max(_start.Y, point.Y));
        this.AdornersChanged?.Invoke(this, EventArgs.Empty);
        break;
    }
  }

  /// <summary>The button came up at a surface point: commits a move or resize as one command, or ends a rubber band.</summary>
  public void MouseUp(Point point) => this.MouseUp(point, _modifiers);

  /// <summary>Commits the preview using the modifier keys held at release.</summary>
  public void MouseUp(Point point, KeyModifiers modifiers) {
    this.MouseMove(point, modifiers);
    if (_toggleOnClick is { } toggle)
      this.Selection.Toggle(toggle);
    var mode = _mode;
    var band = this.RubberBand;
    _mode = Mode.Idle;
    switch (mode) {
      case Mode.Moving when this.DockTarget is { } dock:
        this.CommitDock(dock);
        break;
      case Mode.Moving when _delta != Point.Empty:
        this.CommitMove();
        break;
      case Mode.Resizing when _preview != _dragged[0].Start:
        this.CommitResize();
        break;
      case Mode.Band:
        var hits = this.Scene.ChildrenOf(DesignDocument.RootName).Where(n => this.Scene.BoundsOf(n).IntersectsWith(band)).ToList();
        if (hits.Count > 0)
          this.Selection.Set(hits);
        break;
    }

    this.EndDrag();
  }

  /// <summary>Abandons the drag in progress and puts the live controls back as the document has them.</summary>
  public void Cancel() {
    if (_mode is Mode.Moving or Mode.Resizing)
      this.Rebuild();

    _mode = Mode.Idle;
    this.EndDrag();
  }

  private void BeginMove() {
    foreach (var name in this.Selection.Names)
      if (this.IsMovable(name) && !this.HasSelectedAncestor(name))
        _dragged.Add((name, DesignScene.VisualBounds(this.Scene.Find(name)!)));

    _mode = _dragged.Count > 0 ? Mode.PendingMove : Mode.Idle;
  }

  private bool HasSelectedAncestor(string name) {
    for (var parent = this.Scene.ParentOf(name); parent is not null; parent = this.Scene.ParentOf(parent))
      if (this.Selection.Contains(parent))
        return true;

    return false;
  }

  private void UpdateMove(int dx, int dy) {
    var primary = _dragged.FindIndex(d => d.Name == this.Selection.Primary) is var i and >= 0 ? _dragged[i] : _dragged[0];
    var origin = this.ParentOrigin(primary.Name);
    var start = primary.Start;
    var moved = new Rectangle(start.X + dx, start.Y + dy, start.Width, start.Height);
    var restrict = (_modifiers & KeyModifiers.Shift) != 0;
    var horizontal = Math.Abs(dx) >= Math.Abs(dy);
    if (restrict) {
      if (horizontal)
        moved.Y = start.Y;
      else
        moved.X = start.X;
    }

    var previous = _previousSnap;
    _previousSnap = null;
    _snapLines = [];
    switch ((_modifiers & KeyModifiers.Control) != 0 ? DesignLayoutMode.None : this.LayoutMode) {
      case DesignLayoutMode.SnapLines:
        var snap = SnapEngine.SnapTo(Offset(moved, origin), this.SnapTargets(primary.Name), SnapEdges.All, this.SnapThreshold,
          this.BaselineOf(primary.Name), this.MarginOf(primary.Name), this.SnapFeatures, previous);
        moved = Offset(snap.Bounds, new(-origin.X, -origin.Y));
        _snapLines = restrict ? [.. snap.Lines.Where(line => line.MatchesAxis(horizontal))] : snap.Lines;
        _previousSnap = new(snap.Bounds, _snapLines);
        break;
      case DesignLayoutMode.SnapToGrid:
        moved.Location = new(DesignGeometry.ToGrid(moved.X, this.GridSize.Width), DesignGeometry.ToGrid(moved.Y, this.GridSize.Height));
        break;
    }

    if (restrict) {
      if (horizontal)
        moved.Y = start.Y;
      else
        moved.X = start.X;
    }

    _delta = new(moved.X - start.X, moved.Y - start.Y);
    foreach (var (name, bounds) in _dragged) {
      var control = this.Scene.Find(name)!;
      control.Bounds = DesignScene.Reflect(control, Offset(bounds, _delta));
    }

    this.UpdateDockTargets(new(_start.X + dx, _start.Y + dy));

    this.AdornersChanged?.Invoke(this, EventArgs.Empty);
  }

  private void UpdateResize(int dx, int dy) {
    var (name, start) = _dragged[0];
    var control = this.Scene.Find(name)!;
    var resized = DesignGeometry.Resize(start, _grip, dx, dy, new(1, 1));
    var edges = DesignGeometry.EdgesOf(_grip);
    var previous = _previousSnap;
    _previousSnap = null;
    _snapLines = [];
    var constrained = _modifiers & (KeyModifiers.Control | KeyModifiers.Shift);
    if (constrained != 0 && name != DesignDocument.RootName && control.Dock == DockStyle.None)
      resized = DesignGeometry.ConstrainedResize(start, edges, dx, dy, constrained);

    switch (constrained == 0 ? this.LayoutMode : DesignLayoutMode.None) {
      case DesignLayoutMode.SnapLines when name != DesignDocument.RootName:
        var origin = this.ParentOrigin(name);
        var snap = SnapEngine.SnapTo(Offset(resized, origin), this.SnapTargets(name), edges, this.SnapThreshold,
          null, this.MarginOf(name), this.SnapFeatures, previous);
        _previousSnap = snap;
        resized = Offset(snap.Bounds, new(-origin.X, -origin.Y));
        _snapLines = snap.Lines;
        break;
      case DesignLayoutMode.SnapToGrid:
        resized = Rectangle.FromLTRB(
          (edges & SnapEdges.Left) != 0 ? DesignGeometry.ToGrid(resized.Left, this.GridSize.Width) : resized.Left,
          (edges & SnapEdges.Top) != 0 ? DesignGeometry.ToGrid(resized.Top, this.GridSize.Height) : resized.Top,
          (edges & SnapEdges.Right) != 0 ? DesignGeometry.ToGrid(resized.Right, this.GridSize.Width) : resized.Right,
          (edges & SnapEdges.Bottom) != 0 ? DesignGeometry.ToGrid(resized.Bottom, this.GridSize.Height) : resized.Bottom);
        break;
    }

    if (resized.Width < 1 || resized.Height < 1)
      return;

    _preview = resized;
    if (name == DesignDocument.RootName)
      control.Size = resized.Size;
    else
      control.Bounds = DesignScene.Reflect(control, resized);

    this.AdornersChanged?.Invoke(this, EventArgs.Empty);
  }

  private void CommitMove() {
    this.Run("component.move", Moves(_dragged.Select(d => (d.Name, DesignScene.Reflect(this.Scene.Find(d.Name)!, Offset(d.Start, _delta)).Location))));
  }

  private void CommitResize() {
    var (name, start) = _dragged[0];
    var control = this.Scene.Find(name)!;
    var bounds = DesignScene.Reflect(control, _preview);
    start = DesignScene.Reflect(control, start);
    var change = new JsonObject { ["component"] = name };
    if (name != DesignDocument.RootName && bounds.Location != start.Location) {
      change["x"] = bounds.X;
      change["y"] = bounds.Y;
    }

    if (name == DesignDocument.RootName || bounds.Size != start.Size) {
      change["width"] = bounds.Width;
      change["height"] = bounds.Height;
    }

    this.Run("component.resize", new() { ["changes"] = new JsonArray(change) });
  }

  private void EndDrag() {
    _previousSnap = null;
    _toggleOnClick = null;
    _modifiers = KeyModifiers.None;
    _dragged.Clear();
    _delta = Point.Empty;
    _grip = GripKind.None;
    var changed = this.ClearDockTargets() | _snapLines.Count > 0 || !this.RubberBand.IsEmpty;
    _snapLines = [];
    this.RubberBand = Rectangle.Empty;
    if (changed)
      this.AdornersChanged?.Invoke(this, EventArgs.Empty);
  }

  /// <summary>
  /// What a component may align with, in surface coordinates: its container's client area, its siblings
  /// (with their baselines and margins) and the ruler guides.
  /// </summary>
  private List<SnapTarget> SnapTargets(string name) {
    var parent = this.Scene.ParentOf(name) ?? DesignDocument.RootName;
    var container = this.Scene.Find(name)?.Parent;
    var spacing = this.SnapSpacing;
    List<SnapTarget> targets = [new(this.Scene.BoundsOf(parent), SnapTargetRole.Container) {
      Spacing = spacing ? this.Scene.Find(parent)!.Padding : default,
      IgnoreEdges = (this.SnapFeatures & SnapFeatures.ContainerEdges) == 0,
    }];
    foreach (var sibling in this.Scene.ChildrenOf(parent))
      if (!this.Selection.Contains(sibling) && this.Scene.Find(sibling) is { IsVisibleInParent: true } control && control.Parent == container) {
        var bounds = this.Scene.BoundsOf(sibling);
        targets.Add(new(bounds) {
          IgnoreEdges = (this.SnapFeatures & SnapFeatures.ControlEdges) == 0,
          Baseline = this.SnapBaselines && DesignBaseline.Of(control) is { } offset ? bounds.Top + offset : null,
          Spacing = spacing ? control.Margin : default,
        });
      }

    if ((this.SnapFeatures & SnapFeatures.Guides) == 0)
      return targets;

    var root = this.Scene.Root.Size;
    foreach (var x in _verticalGuides)
      targets.Add(SnapTarget.VerticalGuide(x, 0, root.Height));
    foreach (var y in _horizontalGuides)
      targets.Add(SnapTarget.HorizontalGuide(y, 0, root.Width));

    return targets;
  }

  private int? BaselineOf(string name)
    => this.SnapBaselines && this.Scene.Find(name) is { } control ? DesignBaseline.Of(control) : null;

  private Padding MarginOf(string name)
    => this.SnapSpacing && this.Scene.Find(name) is { } control ? control.Margin : default;

  private Point ParentOrigin(string name)
    => this.Scene.ParentOf(name) is { } parent ? this.Scene.ClientOriginOf(parent) : Point.Empty;

  private static Rectangle Offset(Rectangle r, Point by) => new(r.X + by.X, r.Y + by.Y, r.Width, r.Height);

  #endregion

  #region Keyboard

  /// <summary>
  /// Arrows move by 1 px, Shift by a grid cell, Ctrl to the next grid line. Alt resizes; Alt alone shows <see cref="Measurements"/>.
  /// Delete removes the selection, Escape selects the container (or cancels a drag), Ctrl+Z undoes and Ctrl+Y or
  /// Ctrl+Shift+Z redoes.
  /// </summary>
  /// <returns>Whether the key was handled.</returns>
  public bool KeyDown(Keys key, KeyModifiers modifiers) {
    var ctrl = (modifiers & KeyModifiers.Control) != 0;
    var shift = (modifiers & KeyModifiers.Shift) != 0;
    switch (key & Keys.KeyCode) {
      case Keys.Menu when _mode == Mode.Idle:
        _measuring = true;
        this.Remeasure();
        return false;
      case Keys.Z when ctrl && !shift:
        return this.Undo();
      case Keys.Y when ctrl:
      case Keys.Z when ctrl:
        return this.Redo();
      case Keys.Delete:
        return this.DeleteSelection();
      case Keys.Escape when this.Spacing is { IsDragging: true } spacing:
        spacing.Cancel();
        return true;
      case Keys.Escape when this.TabOrderMode:
        this.TabOrderMode = false;
        return true;
      case Keys.Escape:
        if (_mode != Mode.Idle) {
          this.Cancel();
          return true;
        }

        if (this.Selection.Primary is { } primary && primary != DesignDocument.RootName) {
          this.Selection.Set(this.Scene.ParentOf(primary) ?? DesignDocument.RootName);
          return true;
        }

        return false;
      case Keys.Tab when !ctrl && (modifiers & KeyModifiers.Alt) == 0:
        return this.CycleSelection(shift);
      case Keys.Left or Keys.Right or Keys.Up or Keys.Down:
        var direction = key & Keys.KeyCode;
        var dx = direction == Keys.Left ? -1 : direction == Keys.Right ? 1 : 0;
        var dy = direction == Keys.Up ? -1 : direction == Keys.Down ? 1 : 0;
        if ((modifiers & KeyModifiers.Alt) != 0 || (shift && (ctrl || !this.Selection.Names.Any(this.IsMovable))))
          return this.ResizeBy(dx, dy, ctrl);

        return shift ? this.MoveBy(dx * Math.Max(1, this.GridSize.Width), dy * Math.Max(1, this.GridSize.Height), false) : this.MoveBy(dx, dy, ctrl);
      default:
        return false;
    }
  }

  private bool CycleSelection(bool reverse) {
    List<string> order = [];
    Visit(DesignDocument.RootName);
    if (order.Count == 0)
      return false;

    var index = this.Selection.Primary is { } current ? order.IndexOf(current) : -1;
    if (reverse && index == -1)
      index = 0;
    this.Selection.Set(order[(index + (reverse ? -1 : 1) + order.Count) % order.Count]);
    return true;

    void Visit(string parent) {
      foreach (var child in this.Scene.ChildrenOf(parent).Where(n => this.Scene.Find(n)!.IsVisibleInParent).OrderBy(n => this.Scene.Find(n)!.TabIndex)) {
        order.Add(child);
        Visit(child);
      }
    }
  }

  /// <summary>Moves the movable selected components one step; a run of steps is one undo step.</summary>
  /// <param name="dx">Horizontal distance in pixels or grid direction.</param>
  /// <param name="dy">Vertical distance in pixels or grid direction.</param>
  /// <param name="toGrid">Step to the next grid line instead of one pixel.</param>
  /// <returns>Whether anything could move.</returns>
  public bool MoveBy(int dx, int dy, bool toGrid) {
    var names = this.Selection.Names.Where(n => this.IsMovable(n) && !this.HasSelectedAncestor(n)).ToList();
    if (names.Count == 0)
      return false;

    var moves = names.Select(n => {
      var control = this.Scene.Find(n)!;
      var bounds = DesignScene.VisualBounds(control);
      bounds.Location = Step(bounds.Location, dx, dy, toGrid ? this.GridSize : Size.Empty);
      return (n, DesignScene.Reflect(control, bounds).Location);
    });
    this.Run("component.move", Moves(moves), "move|" + string.Join(",", names));
    return true;
  }

  /// <summary>Grows or shrinks the selected components by one step at their right or bottom edge, where the dock allows it.</summary>
  /// <param name="dx">-1, 0 or +1: the width step.</param>
  /// <param name="dy">-1, 0 or +1: the height step.</param>
  /// <param name="toGrid">Step the edge to the next grid line instead of one pixel.</param>
  /// <returns>Whether anything could be resized.</returns>
  public bool ResizeBy(int dx, int dy, bool toGrid) {
    List<(string Name, Size Size)> sizes = [];
    foreach (var name in this.Selection.Names) {
      if (this.Scene.Find(name) is not { } control)
        continue;

      var isRoot = name == DesignDocument.RootName;
      if ((dx != 0 && !DesignGeometry.IsGripEnabled(GripKind.Right, control.Dock, isRoot)) || (dy != 0 && !DesignGeometry.IsGripEnabled(GripKind.Bottom, control.Dock, isRoot)))
        continue;

      var origin = isRoot ? Point.Empty : control.Location;
      var corner = Step(new(origin.X + control.Width, origin.Y + control.Height), dx, dy, toGrid ? this.GridSize : Size.Empty);
      var size = new Size(Math.Max(1, corner.X - origin.X), Math.Max(1, corner.Y - origin.Y));
      if (size != control.Size)
        sizes.Add((name, size));
    }

    if (sizes.Count == 0)
      return false;

    var changes = new JsonArray([.. sizes.Select(s => (JsonNode)new JsonObject { ["component"] = s.Name, ["width"] = s.Size.Width, ["height"] = s.Size.Height })]);
    this.Run("component.resize", new() { ["changes"] = changes }, "size|" + string.Join(",", sizes.Select(s => s.Name)));
    return true;
  }

  private static Point Step(Point p, int dx, int dy, Size grid) => grid.IsEmpty
    ? new(p.X + dx, p.Y + dy)
    : new(dx == 0 ? p.X : DesignGeometry.NextGridLine(p.X, dx, grid.Width), dy == 0 ? p.Y : DesignGeometry.NextGridLine(p.Y, dy, grid.Height));

  #endregion

  #region Commands

  /// <summary>
  /// Drops a toolbox item at a surface point: creates the component under a unique name (<c>button1</c>,
  /// <c>button2</c>, …) in the deepest container there, at that point, with its default size (or
  /// <see cref="DropSize"/> when the type has none). A
  /// non-visual component goes to the tray. One undo step; the new component is selected.
  /// </summary>
  /// <param name="typeName">The catalogued type (simple or full name).</param>
  /// <param name="point">Where it was dropped, in surface coordinates.</param>
  /// <returns>The new component's name, or <see langword="null"/> when the type is unknown or the point is off the form.</returns>
  public string? Drop(string typeName, Point point) {
    ArgumentNullException.ThrowIfNull(typeName);
    if (DesignScene.Resolve(this.Catalog, typeName) is not { } type)
      return null;

    JsonObject args = new() { ["type"] = typeName };
    if (type.CreateInstance() is Control) {
      if (this.Scene.ContainerAt(point) is not { } container)
        return null;

      var origin = this.Scene.ClientOriginOf(container);
      var location = new Point(point.X - origin.X, point.Y - origin.Y);
      if (this.LayoutMode == DesignLayoutMode.SnapToGrid)
        location = new(DesignGeometry.ToGrid(location.X, this.GridSize.Width), DesignGeometry.ToGrid(location.Y, this.GridSize.Height));

      args["parent"] = container;
      args["x"] = location.X;
      args["y"] = location.Y;
      // A user control comes at the size it is designed at.
      if (this.UserControls?.SizeOf(type.FullName) is { } size) {
        args["width"] = size.Width;
        args["height"] = size.Height;
      }
    }

    if (this.Run("component.add", args) is not { Changed: true } result)
      return null;

    var name = result.Result["name"]!.GetValue<string>();
    this.Selection.Set(name);
    return name;
  }

  /// <summary>
  /// Lines the selected controls up on the primary one's edge or centre line, as one undo step; only the
  /// movable ones in the primary's container move, as in Windows Forms.
  /// </summary>
  /// <returns>Whether anything moved.</returns>
  public bool Align(DesignAlignment alignment) => this.Align(alignment, AlignmentTarget.Primary);

  /// <summary>Gives the selected controls in the primary one's container its width, height or both, as one undo step.</summary>
  /// <returns>Whether anything was resized.</returns>
  public bool MakeSameSize(bool width, bool height) {
    if ((!width && !height) || this.PrimaryControl is not { } primary)
      return false;

    var changes = new JsonArray();
    foreach (var (name, b) in this.ArrangeTargets(includePrimary: false)) {
      var size = new Size(width ? primary.Width : b.Width, height ? primary.Height : b.Height);
      if (size != b.Size)
        changes.Add(new JsonObject { ["component"] = name, ["width"] = size.Width, ["height"] = size.Height });
    }

    return changes.Count > 0 && this.Run("component.resize", new() { ["changes"] = changes }) is { Changed: true };
  }

  /// <summary>
  /// Sets a property of every selected component except the form, from its text as the property grid
  /// takes it (<c>Fill</c>, <c>True</c>, <c>10</c>), as one undo step; a refusal is in <see cref="LastError"/>.
  /// </summary>
  /// <returns>Whether the document changed.</returns>
  public bool SetSelectionProperty(string property, string value) {
    ArgumentNullException.ThrowIfNull(property);
    ArgumentNullException.ThrowIfNull(value);
    var names = this.Selection.Names.Where(n => n != DesignDocument.RootName).ToList();
    if (names.Count == 0)
      return false;

    return this.Run("property.set", new() {
      ["components"] = new JsonArray([.. names.Select(n => (JsonNode)n)]),
      ["property"] = property,
      ["value"] = value,
    }) is { Changed: true };
  }

  /// <summary>Removes the selected components (never the form) with their children, as one undo step.</summary>
  /// <returns>Whether anything was removed.</returns>
  public bool DeleteSelection() {
    var names = this.Selection.Names.Where(n => n != DesignDocument.RootName).ToList();
    if (names.Count == 0)
      return false;

    return this.Run("component.remove", new() { ["components"] = new JsonArray([.. names.Select(n => (JsonNode)n)]) }) is { Changed: true };
  }

  #region Tab order

  private readonly List<string> _tabOrderClicks = [];
  private int _tabOrderSession;

  /// <summary>
  /// Whether the manual tab-order overlay is on: every component that takes part shows its nested
  /// number, a click gives the clicked component the next number in its container (all clicks of one
  /// overlay are one undo step), and Escape ends it.
  /// </summary>
  public bool TabOrderMode {
    get;
    set {
      if (field == value)
        return;

      field = value;
      this.Cancel();
      _tabOrderClicks.Clear();
      ++_tabOrderSession;
      this.AdornersChanged?.Invoke(this, EventArgs.Empty);
    }
  }

  /// <summary>The components clicked since the overlay opened, oldest first.</summary>
  public IReadOnlyList<string> TabOrderClicks => _tabOrderClicks;

  /// <summary>Numbers every component of the form in reading order (<see cref="DesignTabOrder.Automatic"/>): one undo step.</summary>
  /// <returns>Whether any TabIndex changed.</returns>
  public bool AutoTabOrder() => this.ApplyTabOrder("Tab order", DesignTabOrder.Automatic(this.Scene));

  /// <summary>Keeps the order up to a component and numbers what follows it in reading order (<see cref="DesignTabOrder.AutomaticAfter"/>): one undo step.</summary>
  /// <returns>Whether any TabIndex changed.</returns>
  public bool AutoTabOrderAfter(string name) {
    ArgumentNullException.ThrowIfNull(name);
    return this.ApplyTabOrder("Tab order after " + name, DesignTabOrder.AutomaticAfter(this.Scene, name));
  }

  /// <summary>A click in the tab-order overlay: the component gets the next number in its container.</summary>
  /// <returns>Whether it takes part in the tab order.</returns>
  public bool ClickTabOrder(string name) {
    ArgumentNullException.ThrowIfNull(name);
    if (!DesignTabOrder.TakesPart(this.Scene, name))
      return false;

    _tabOrderClicks.Remove(name);
    _tabOrderClicks.Add(name);
    var container = this.Scene.ParentOf(name) ?? DesignDocument.RootName;
    this.ApplyTabOrder("Tab order", DesignTabOrder.Clicked(this.Scene, _tabOrderClicks, container), "taborder:" + _tabOrderSession.ToString(CultureInfo.InvariantCulture));
    this.AdornersChanged?.Invoke(this, EventArgs.Empty);
    return true;
  }

  private bool ApplyTabOrder(string description, IReadOnlyDictionary<string, int> plan) => this.ApplyTabOrder(description, plan, null);

  private bool ApplyTabOrder(string description, IReadOnlyDictionary<string, int> plan, string? mergeKey) {
    if (this.History.ValidateCultureEdit is not null) {
      this.LastError = "Switch to Default to change tab order.";
      return false;
    }

    var changes = plan.Where(p => this.Scene.Find(p.Key) is { } control && control.TabIndex != p.Value).ToList();
    if (changes.Count == 0)
      return false;

    var done = this.History.Execute(description, d => {
      foreach (var (name, index) in changes)
        d.SetProperty(name, "TabIndex", DesignValue.Int(index));
    }, mergeKey);
    this.LastError = null;
    return done;
  }

  /// <summary>The innermost component at a point that takes part in the tab order.</summary>
  private string? TabOrderTarget(Point point) {
    for (var name = this.Scene.HitTest(point); name is not null && name != DesignDocument.RootName; name = this.Scene.ParentOf(name))
      if (DesignTabOrder.TakesPart(this.Scene, name))
        return name;

    return null;
  }

  #endregion

  /// <summary>Reverts the last command.</summary>
  /// <returns>Whether there was one.</returns>
  public bool Undo() {
    this.Cancel();
    return this.Commands.Execute("history.undo").Changed;
  }

  /// <summary>Repeats the last undone command.</summary>
  /// <returns>Whether there was one.</returns>
  public bool Redo() {
    this.Cancel();
    return this.Commands.Execute("history.redo").Changed;
  }

  /// <summary>
  /// Executes a command; a refused one (a property written by code the designer cannot model) is reported
  /// in <see cref="LastError"/> and the live controls go back to what the document says.
  /// </summary>
  /// <returns>The result when the document changed, else <see langword="null"/>.</returns>
  private DesignerCommandResult? Run(string command, JsonObject arguments, string? mergeKey = null) {
    this.LastError = null;
    DesignerCommandResult result;
    try {
      result = this.Commands.Execute(command, arguments, mergeKey);
    } catch (DesignerCommandException e) {
      this.LastError = e.Message;
      this.Rebuild();
      return null;
    }

    if (result.Changed)
      return result;

    this.LastError = result.Error;
    this.Rebuild();
    return null;
  }

  private static JsonObject Moves(IEnumerable<(string Name, Point Location)> moves)
    => new() { ["moves"] = new JsonArray([.. moves.Select(m => (JsonNode)new JsonObject { ["component"] = m.Name, ["x"] = m.Location.X, ["y"] = m.Location.Y })]) };

  /// <summary>The root's size property: <c>ClientSize</c>, unless the file sizes the form by <c>Size</c> alone.</summary>
  internal static string RootSizeProperty(DesignDocument document)
    => document.RootComponent.Properties.Any(p => p.Name == "Size") && !document.RootComponent.Properties.Any(p => p.Name == "ClientSize") ? "Size" : "ClientSize";

  /// <summary>
  /// The designs of the project's user controls, which the scene shows inside them; <see langword="null"/>
  /// (the default) shows them empty. Setting it builds the scene again.
  /// </summary>
  public DesignUserControls? UserControls {
    get;
    set {
      if (ReferenceEquals(field, value))
        return;

      field = value;
      if (value is not null && this.History.Document.Constants is { } constants)
        value.Constants = constants;
      this.Rebuild();
    }
  }

  /// <summary>
  /// Builds the scene again when a user control it shows (<see cref="DesignUserControls.HasChanges"/>) or a constant of the
  /// project (<see cref="DesignConstants.Reload"/>) changed on disk.
  /// </summary>
  /// <returns>Whether it was built again.</returns>
  public bool RefreshUserControls() {
    var hasNewValues = this.History.Document.Constants?.Reload() == true;
    if (!hasNewValues && this.UserControls?.HasChanges() != true)
      return false;

    if (hasNewValues)
      this.History.ReadAgain();

    this.Rebuild();
    return true;
  }

  /// <summary>Builds the scene again from the document; a history step that changed only the code-behind (<paramref name="force"/> off) keeps it.</summary>
  private void Rebuild(bool force = true) {
    if (!force && string.Equals(_sceneText, this.History.Text, StringComparison.Ordinal))
      return;

    _sceneText = this.History.Text;
    this.Scene = DesignScene.Build(this.History.Document, this.Catalog, this.UserControls);
    var document = this.History.Document;
    this.Selection.Retain(n => document.FindComponent(n) is not null);
    if (this.Selection.Count == 0)
      this.Selection.Set(DesignDocument.RootName);

    this.SceneChanged?.Invoke(this, EventArgs.Empty);
    this.Remeasure();
    this.AdornersChanged?.Invoke(this, EventArgs.Empty);
  }

  #endregion
}
