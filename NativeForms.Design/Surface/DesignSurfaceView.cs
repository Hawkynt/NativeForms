using System.Drawing;
using System.Globalization;
using Hawkynt.NativeForms.ComponentModel;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// The thin control that shows a <see cref="DesignSurface"/>: the live form at <see cref="FormOffset"/>,
/// the adorners (grips, selection frames, the container glyph, snap lines, ruler guides, the rubber band)
/// as small controls over it, and the component tray below it. Pointer and key input on any of them is
/// translated to surface coordinates and handed to the surface; nothing else reacts to it.
/// </summary>
/// <remarks>
/// <para>
/// The adorners are separate, opaque controls rather than a translucent layer, so they draw over native
/// widgets on every backend. A toolbox drags a <see cref="DesignerTypeInfo"/> or a type name onto the
/// view; <see cref="DropToolboxItem"/> does the same from code.
/// </para>
/// <para>
/// At a <see cref="Zoom"/> other than 100% the form is shown as a picture painted through the
/// off-screen rendering path, every control at its real size times the zoom; pointer input on it maps
/// back through the zoom, so hit-testing, grips and nudging keep working in design pixels. The view
/// scrolls itself (<see cref="ScrollOffset"/>): the wheel scrolls, Ctrl+wheel zooms around the pointer.
/// </para>
/// </remarks>
public sealed class DesignSurfaceView : Panel {
  /// <summary>Keeps keyboard focus on the stable host when an edit replaces the preview controls.</summary>
  protected override bool Focusable => true;

  /// <summary>The margin around the form, room for the grips and the container glyph.</summary>
  public static readonly Point FormOffset = new(24, 24);

  /// <summary>The gap between the form and the component tray.</summary>
  public const int TrayGap = 12;

  /// <summary>The edge of a rule badge, centred on its component's top-right corner.</summary>
  public const int BadgeSize = 10;

  /// <summary>The smallest zoom, 25%.</summary>
  public const double MinZoom = 0.25;

  /// <summary>The largest zoom, 400%.</summary>
  public const double MaxZoom = 4;

  /// <summary>The smallest on-screen grid pitch, in pixels, at which grid dots are still drawn; below it they would merge into a tint.</summary>
  public const int MinGridPitch = 4;

  /// <summary>The zoom steps Ctrl+wheel, <see cref="ZoomIn"/> and <see cref="ZoomOut"/> walk through.</summary>
  public static IReadOnlyList<double> ZoomLevels { get; } = [0.25, 0.33, 0.5, 0.67, 0.75, 1, 1.25, 1.5, 2, 3, 4];

  private const int _WheelStep = 48;

  private readonly List<AdornerGlyph> _glyphs = [];
  private readonly List<Label> _tray = [];
  private readonly ScenePicture _picture;
  private readonly System.Runtime.CompilerServices.ConditionalWeakTable<Control, object?> _hooked = [];
  private Control? _root;
  private (bool Vertical, int Position)? _guidePreview;
  private DesignMeasurement _edited;

  /// <summary>Shows a surface.</summary>
  public DesignSurfaceView(DesignSurface surface) {
    ArgumentNullException.ThrowIfNull(surface);
    this.Surface = surface;
    _picture = new(this);
    this.Hook(_picture);
    this.AllowDrop = true;
    this.Hook(this);
    this.DragOver += (_, e) => e.Effect = this.ToolboxType(e.Data) is not null ? DragDropEffects.Copy : DragDropEffects.None;
    this.DragDrop += (_, e) => {
      if (this.ToolboxType(e.Data) is { } type)
        this.DropToolboxItem(type, this.PointToClient(new(e.X, e.Y)));
    };

    surface.SceneChanged += (_, _) => {
      this.CloseMeasurementEditor();
      this.ShowScene();
    };
    surface.AdornersChanged += (_, _) => {
      this.Arrange();
      if (_picture.Parent is not null)
        _picture.Invalidate();
    };
    this.Resize += (_, _) => this.ScrollOffset = this.ScrollOffset;
    this.ShowScene();
  }

  /// <summary>The surface shown.</summary>
  public DesignSurface Surface { get; }

  /// <summary>
  /// The theme the form is previewed in, set as the form's <see cref="Control.ThemeOverride"/> so it is
  /// independent of the theme of the window around it; <see langword="null"/> to inherit that theme.
  /// </summary>
  public ITheme? FormTheme {
    get;
    set {
      field = value;
      if (_root is not null)
        _root.ThemeOverride = this.RootTheme;
      _picture.Invalidate();
    }
  }

  /// <summary>
  /// The zoom, from <see cref="MinZoom"/> to <see cref="MaxZoom"/> (1 = the form's real size); values
  /// outside are clamped. Changing it keeps the form's top-left corner where it is on screen.
  /// </summary>
  public double Zoom {
    get => this.Surface.Zoom;
    set => this.ZoomAt(value, this.SurfaceToView(Point.Empty));
  }

  /// <summary>Whether the layout grid shows as dots on the form; the pitch is <see cref="DesignSurface.GridSize"/>.</summary>
  /// <remarks>Dots are left out while the zoomed pitch is under <see cref="MinGridPitch"/> pixels.</remarks>
  public bool ShowGrid {
    get;
    set {
      if (field == value)
        return;

      field = value;
      this.ApplyGrid();
    }
  }

  /// <summary>Whether grid dots are drawn right now: <see cref="ShowGrid"/> on and the zoomed pitch big enough.</summary>
  public bool IsGridDrawn {
    get {
      var grid = this.Surface.GridSize;
      return this.ShowGrid && grid.Width > 0 && grid.Height > 0 && Math.Min(grid.Width, grid.Height) * this.Zoom >= MinGridPitch;
    }
  }

  /// <summary>How far the content is scrolled, in view pixels; clamped to the content.</summary>
  public Point ScrollOffset {
    get;
    set {
      var size = this.ContentSize;
      var clamped = new Point(Math.Clamp(value.X, 0, Math.Max(0, size.Width - this.Width)), Math.Clamp(value.Y, 0, Math.Max(0, size.Height - this.Height)));
      if (field == clamped)
        return;

      field = clamped;
      this.Relayout();
    }
  }

  /// <summary>The size of everything the view shows, in view pixels: the zoomed form with its margins and the tray.</summary>
  public Size ContentSize {
    get {
      var root = this.Surface.Scene.Root.Size;
      var width = FormOffset.X * 2 + (int)Math.Round(root.Width * this.Zoom);
      var height = FormOffset.Y * 2 + (int)Math.Round(root.Height * this.Zoom);
      if (_tray.Count > 0) {
        height += _tray.Max(l => l.Height) + TrayGap;
        width = Math.Max(width, _tray[^1].Left + _tray[^1].Width + this.ScrollOffset.X + FormOffset.X);
      }

      return new(width, height);
    }
  }

  /// <summary>Where surface (0, 0), the form's top-left corner, is in view coordinates.</summary>
  public Point Origin => new(FormOffset.X - this.ScrollOffset.X, FormOffset.Y - this.ScrollOffset.Y);

  /// <summary>The control that shows the form: the live form at 100%, its zoomed picture otherwise.</summary>
  public Control FormControl => this.Zoom == 1 && _root is not null ? _root : _picture;

  /// <summary>The adorners currently shown, topmost last: what they are and where, in view coordinates.</summary>
  public IEnumerable<(AdornerKind Kind, Rectangle Bounds)> Adorners
    => _glyphs.Where(g => g.Visible).Select(g => (g.Kind, g.Bounds));

  /// <summary>The distance labels currently shown beside spacing snap lines and measurements, with where they are.</summary>
  public IEnumerable<(string Text, Rectangle Bounds)> DistanceLabels
    => _glyphs.Where(g => g.Visible && g.Kind == AdornerKind.Distance).Select(g => (g.Label ?? string.Empty, g.Bounds));

  /// <summary>The inline box a double-clicked measurement label opened for an exact distance, or <see langword="null"/>.</summary>
  public TextBox? MeasurementEditor { get; private set; }

  /// <summary>
  /// Opens <see cref="MeasurementEditor"/> over the label of one of the surface's
  /// <see cref="DesignSurface.Measurements"/>, as double-clicking the label does. Enter moves the
  /// selection to the typed distance in one undo step; Escape closes the box without a change.
  /// </summary>
  /// <param name="index">The measurement's index.</param>
  /// <returns>Whether there was such a measurement.</returns>
  public bool EditMeasurement(int index) {
    var measurements = this.Surface.Measurements;
    if ((uint)index >= (uint)measurements.Count)
      return false;

    this.CloseMeasurementEditor();
    _edited = measurements[index];
    var text = _edited.Distance.ToString(CultureInfo.InvariantCulture);
    var label = DistanceBounds(text, this.LineBounds(_edited.Line), _edited.Line.Vertical);
    var editor = new TextBox { Text = text, Bounds = new(label.X, label.Y, Math.Max(48, label.Width), 22) };
    editor.KeyDown += (_, e) => e.Handled = this.MeasurementEditKey(e.KeyCode);
    this.MeasurementEditor = editor;
    this.Controls.Add(editor);
    editor.Focus();
    editor.SelectAll();
    return true;
  }

  /// <summary>A key in the measurement editor: Enter applies a whole non-negative number, Escape cancels.</summary>
  /// <returns>Whether the key was used.</returns>
  internal bool MeasurementEditKey(Keys key) {
    switch (key & Keys.KeyCode) {
      case Keys.Escape:
        this.CloseMeasurementEditor();
        this.Focus();
        return true;
      case Keys.Enter:
        if (this.MeasurementEditor is not { } editor
            || !int.TryParse(editor.Text, NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite, CultureInfo.InvariantCulture, out var distance))
          return true;

        this.CloseMeasurementEditor();
        this.Focus();
        this.Surface.SetMeasurement(_edited, distance);
        return true;
      default:
        return false;
    }
  }

  private void CloseMeasurementEditor() {
    if (this.MeasurementEditor is not { } editor)
      return;

    this.MeasurementEditor = null;
    this.Controls.Remove(editor);
  }

  /// <summary>The tray entries shown under the form, one per non-visual component.</summary>
  public IReadOnlyList<Label> TrayItems => _tray;

  /// <summary>Raised when the pointer moves over the view, with its position in surface coordinates (for rulers and a status bar).</summary>
  public event EventHandler<Point>? PointerMoved;

  /// <summary>Raised when <see cref="Zoom"/>, <see cref="ScrollOffset"/> or the content's size changed.</summary>
  public event EventHandler? ViewportChanged;

  /// <summary>Drops a toolbox item at a point in view coordinates.</summary>
  /// <returns>The new component's name, or <see langword="null"/> when refused.</returns>
  public string? DropToolboxItem(string typeName, Point viewPoint)
    => this.Surface.Drop(typeName, this.ViewToSurface(viewPoint));

  /// <summary>A view point in surface coordinates at 100% and no scrolling.</summary>
  public static Point ToSurface(Point viewPoint) => new(viewPoint.X - FormOffset.X, viewPoint.Y - FormOffset.Y);

  /// <summary>A view point in surface coordinates, through the current scroll offset and zoom.</summary>
  public Point ViewToSurface(Point viewPoint) {
    var origin = this.Origin;
    var zoom = this.Zoom;
    return new((int)Math.Floor((viewPoint.X - origin.X) / zoom), (int)Math.Floor((viewPoint.Y - origin.Y) / zoom));
  }

  /// <summary>A surface point in view coordinates.</summary>
  public Point SurfaceToView(Point surfacePoint) {
    var origin = this.Origin;
    return new(origin.X + (int)Math.Round(surfacePoint.X * this.Zoom), origin.Y + (int)Math.Round(surfacePoint.Y * this.Zoom));
  }

  /// <summary>A surface rectangle in view coordinates.</summary>
  public Rectangle SurfaceToView(Rectangle surface) {
    var a = this.SurfaceToView(surface.Location);
    var b = this.SurfaceToView(new Point(surface.Right, surface.Bottom));
    return Rectangle.FromLTRB(a.X, a.Y, b.X, b.Y);
  }

  /// <summary>Zooms in to the next of the <see cref="ZoomLevels"/>.</summary>
  public void ZoomIn() => this.Zoom = ZoomLevels.FirstOrDefault(z => z > this.Zoom + 1e-9, MaxZoom);

  /// <summary>Zooms out to the previous of the <see cref="ZoomLevels"/>.</summary>
  public void ZoomOut() => this.Zoom = ZoomLevels.LastOrDefault(z => z < this.Zoom - 1e-9, MinZoom);

  /// <summary>Changes the zoom keeping the surface point under a view point where it is (Ctrl+wheel zooms around the pointer).</summary>
  /// <param name="zoom">The new zoom, clamped to <see cref="MinZoom"/>..<see cref="MaxZoom"/>.</param>
  /// <param name="viewPoint">The view point that stays put.</param>
  public void ZoomAt(double zoom, Point viewPoint) {
    zoom = Math.Clamp(Math.Round(zoom, 4), MinZoom, MaxZoom);
    if (zoom == this.Zoom)
      return;

    var origin = this.Origin;
    var anchor = new PointF((float)((viewPoint.X - origin.X) / this.Zoom), (float)((viewPoint.Y - origin.Y) / this.Zoom));
    this.Surface.Zoom = zoom;
    var scroll = new Point(
      FormOffset.X + (int)Math.Round(anchor.X * zoom) - viewPoint.X,
      FormOffset.Y + (int)Math.Round(anchor.Y * zoom) - viewPoint.Y);
    this.ShowScene();
    this.ScrollOffset = scroll;
    this.ViewportChanged?.Invoke(this, EventArgs.Empty);
  }

  /// <summary>Shows where a guide being pulled out of a ruler would land, or hides it with <see langword="null"/>.</summary>
  /// <param name="vertical">Whether the guide is vertical (from the horizontal ruler).</param>
  /// <param name="position">Its surface coordinate, or <see langword="null"/> to hide the preview.</param>
  public void ShowGuidePreview(bool vertical, int? position) {
    _guidePreview = position is { } p ? (vertical, p) : null;
    this.Arrange();
  }

  private ITheme? RootTheme => this.Zoom == 1 ? this.FormTheme : this.FormTheme ?? this.Theme;

  private string? ToolboxType(object data) => data switch {
    DesignerTypeInfo type => type.Name,
    string name when DesignScene.Resolve(this.Surface.Catalog, name) is not null => name,
    _ => null,
  };

  private void ShowScene() {
    if (_root is not null && ReferenceEquals(_root.Parent, this))
      this.Controls.Remove(_root);
    if (_picture.Parent is not null)
      this.Controls.Remove(_picture);

    var scene = this.Surface.Scene;
    _root = scene.Root;
    _root.ThemeOverride = this.RootTheme;
    if (this.Zoom == 1) {
      this.HookTree(_root);
      this.Controls.Add(_root);
    } else
      this.Controls.Add(_picture);

    foreach (var label in _tray)
      this.Controls.Remove(label);
    _tray.Clear();

    foreach (var component in scene.Tray) {
      var name = component.Name;
      var label = new Label { Text = name, AutoSize = true };
      label.MouseDown += (_, _) => this.Surface.Selection.Set(name);
      this.Controls.Add(label);
      _tray.Add(label);
    }

    // The live form replaced the adorners at the top of the z-order; put them back over it.
    foreach (var glyph in _glyphs) {
      this.Controls.Remove(glyph);
      this.Controls.Add(glyph);
    }

    this.ApplyGrid();
    this.Relayout();
  }

  /// <summary>Puts the form, its picture and the tray where the scroll offset and zoom say, then the adorners.</summary>
  private void Relayout() {
    var origin = this.Origin;
    var root = this.Surface.Scene.Root;
    if (this.Zoom == 1)
      root.Location = origin;
    else
      _picture.Bounds = new(origin, new((int)Math.Round(root.Width * this.Zoom), (int)Math.Round(root.Height * this.Zoom)));

    var x = origin.X;
    var y = origin.Y + (int)Math.Round(root.Height * this.Zoom) + TrayGap;
    foreach (var label in _tray) {
      label.Location = new(x, y);
      x += label.Width + TrayGap;
    }

    this.Arrange();
    this.ViewportChanged?.Invoke(this, EventArgs.Empty);
  }

  private void ApplyGrid() {
    var dots = this.IsGridDrawn ? this.Surface.GridSize : Size.Empty;
    if (this.Surface.Scene.Root is DesignRootPanel panel)
      panel.GridDots = this.Zoom == 1 ? dots : Size.Empty;
    _picture.GridDots = dots;
    _picture.Invalidate();
  }

  /// <summary>Lays the adorner controls out for the current selection and drag.</summary>
  private void Arrange() {
    var surface = this.Surface;
    var scene = surface.Scene;
    var used = 0;
    if (surface.BoxModel is { } model)
      this.PlaceBoxModel(ref used, model, anchors: surface.Measurements.Count == 0);

    foreach (var name in surface.Selection.Names) {
      if (!scene.Contains(name))
        continue;

      var bounds = scene.BoundsOf(name);
      var primary = name == surface.Selection.Primary;
      this.Frame(ref used, AdornerKind.Frame, bounds, primary && surface.Selection.Count > 1 ? 2 : 1);
      if (primary && surface.Spacing is { CanEdit: true } spacing && !surface.TabOrderMode) {
        this.PlaceSpacing(ref used, spacing, this.SurfaceToView(bounds));
        continue;
      }

      foreach (var grip in surface.GripsOf(name))
        this.Place(ref used, !grip.Enabled ? AdornerKind.DisabledGrip : primary ? AdornerKind.PrimaryGrip : AdornerKind.SecondaryGrip, grip.Bounds);
    }

    if (surface.ContainerGlyph is { IsEmpty: false } glyph)
      this.Place(ref used, AdornerKind.ContainerGlyph, glyph);

    foreach (var x in surface.VerticalGuides)
      this.PlaceGuide(ref used, true, x, AdornerKind.Guide);
    foreach (var y in surface.HorizontalGuides)
      this.PlaceGuide(ref used, false, y, AdornerKind.Guide);
    if (_guidePreview is var (vertical, position))
      this.PlaceGuide(ref used, vertical, position, AdornerKind.GuidePreview);

    foreach (var line in surface.SnapLines) {
      var kind = line.Kind switch {
        SnapLineKind.Baseline => AdornerKind.BaselineSnapLine,
        SnapLineKind.Margin => AdornerKind.SpacingSnapLine,
        SnapLineKind.Guide => AdornerKind.GuideSnapLine,
        _ => AdornerKind.SnapLine,
      };
      var bounds = this.LineBounds(line);
      this.PlaceView(ref used, kind, bounds);
      if (line.Label is { } label)
        this.PlaceView(ref used, AdornerKind.Distance, DistanceBounds(label, bounds, line.Vertical), label);
    }

    var measurements = surface.Measurements;
    for (var i = 0; i < measurements.Count; ++i) {
      var line = measurements[i].Line;
      var bounds = this.LineBounds(line);
      this.PlaceView(ref used, AdornerKind.Measurement, bounds);
      this.PlaceView(ref used, AdornerKind.Distance, DistanceBounds(line.Label ?? string.Empty, bounds, line.Vertical), line.Label, measurement: i);
    }

    if (!surface.RubberBand.IsEmpty)
      this.Frame(ref used, AdornerKind.RubberBand, surface.RubberBand);

    if (!surface.DockPreview.IsEmpty)
      this.Frame(ref used, AdornerKind.DockPreview, surface.DockPreview, 3);
    foreach (var (dock, bounds) in surface.DockTargets) {
      this.Place(ref used, AdornerKind.DockTarget, bounds);
      var target = _glyphs[used - 1];
      target.SpacingSide = dock;
      target.Highlight = dock == surface.DockTarget;
    }

    foreach (var (name, finding) in surface.Badges)
      if (scene.Contains(name) || name == DesignDocument.RootName) {
        var bounds = name == DesignDocument.RootName ? new Rectangle(Point.Empty, scene.Root.Size) : scene.BoundsOf(name);
        var kind = finding.Severity switch {
          DesignRuleSeverity.Error => AdornerKind.ErrorBadge,
          DesignRuleSeverity.Warning => AdornerKind.WarningBadge,
          _ => AdornerKind.SuggestionBadge,
        };
        var corner = this.SurfaceToView(new Point(bounds.Right, bounds.Top));
        this.PlaceView(ref used, kind, new(corner.X - BadgeSize / 2, corner.Y - BadgeSize / 2, BadgeSize, BadgeSize), description: finding.Message);
      }

    if (surface.TabOrderMode)
      foreach (var name in DesignTabOrder.All(scene)) {
        var number = DesignTabOrder.Number(scene, name);
        var corner = this.SurfaceToView(scene.BoundsOf(name).Location);
        var kind = surface.TabOrderClicks.Contains(name) ? AdornerKind.TabOrderSet : AdornerKind.TabOrder;
        this.PlaceView(ref used, kind, new(corner.X, corner.Y, TabOrderBadgeWidth(number), TabOrderBadgeHeight), number, $"{name}: tab index {number}");
      }

    for (var i = used; i < _glyphs.Count; ++i)
      _glyphs[i].Visible = false;
  }

  /// <summary>The height of a tab-order number badge.</summary>
  public const int TabOrderBadgeHeight = 15;

  /// <summary>The width of a tab-order number badge: room for its digits and dots.</summary>
  public static int TabOrderBadgeWidth(string number) => 8 + (6 * number.Length);

  /// <summary>A snap or measurement line in view coordinates, at least one pixel across.</summary>
  private Rectangle LineBounds(SnapLine line) {
    var a = this.SurfaceToView(line.Vertical ? new Point(line.Position, line.Start) : new Point(line.Start, line.Position));
    var b = this.SurfaceToView(line.Vertical ? new Point(line.Position, line.End) : new Point(line.End, line.Position));
    return line.Vertical ? new(a.X, a.Y, 1, Math.Max(1, b.Y - a.Y)) : new(a.X, a.Y, Math.Max(1, b.X - a.X), 1);
  }

  /// <summary>A small box for a distance label, beside the middle of its line.</summary>
  private static Rectangle DistanceBounds(string text, Rectangle line, bool vertical) {
    var width = 6 + 6 * text.Length;
    const int height = 13;
    return vertical
      ? new(line.X + 3, line.Y + (line.Height - height) / 2, width, height)
      : new(line.X + (line.Width - width) / 2, line.Y + 3, width, height);
  }

  /// <summary>A guide across the whole view at a surface coordinate.</summary>
  private void PlaceGuide(ref int used, bool vertical, int position, AdornerKind kind) {
    var at = this.SurfaceToView(vertical ? new Point(position, 0) : new Point(0, position));
    this.PlaceView(ref used, kind, vertical ? new(at.X, 0, 1, Math.Max(1, this.Height)) : new(0, at.Y, Math.Max(1, this.Width), 1));
  }

  /// <summary>Four strips outside the rectangle, with a heavier primary frame in a group.</summary>
  private void Frame(ref int used, AdornerKind kind, Rectangle surface, int thickness = 1) {
    var r = this.SurfaceToView(surface);
    this.PlaceView(ref used, kind, new(r.Left - thickness, r.Top - thickness, r.Width + 2 * thickness, thickness));
    this.PlaceView(ref used, kind, new(r.Left - thickness, r.Bottom, r.Width + 2 * thickness, thickness));
    this.PlaceView(ref used, kind, new(r.Left - thickness, r.Top, thickness, r.Height));
    this.PlaceView(ref used, kind, new(r.Right, r.Top, thickness, r.Height));
  }

  /// <summary>
  /// The selected control's box model: margin bands outside, border and padding bands inside, the
  /// edges it is docked to, or the anchor lines to its container with their lengths.
  /// </summary>
  private void PlaceBoxModel(ref int used, DesignBoxModel model, bool anchors) {
    var bounds = model.Bounds;
    Bands(ref used, AdornerKind.MarginBand, model.MarginBounds, model.Margin, "Margin");
    var border = new Padding(model.Border);
    Bands(ref used, AdornerKind.BorderBand, bounds, border, "Border");
    var inside = Rectangle.FromLTRB(bounds.Left + model.Border, bounds.Top + model.Border, Math.Max(bounds.Left + model.Border, bounds.Right - model.Border), Math.Max(bounds.Top + model.Border, bounds.Bottom - model.Border));
    Bands(ref used, AdornerKind.PaddingBand, inside, model.Padding, "Padding");

    if (model.Dock != DockStyle.None) {
      var view = this.SurfaceToView(bounds);
      const int edge = 3;
      if (model.Dock is DockStyle.Top or DockStyle.Fill)
        this.PlaceView(ref used, AdornerKind.DockEdge, new(view.Left, view.Top, view.Width, edge), description: $"Docked {model.Dock}");
      if (model.Dock is DockStyle.Bottom or DockStyle.Fill)
        this.PlaceView(ref used, AdornerKind.DockEdge, new(view.Left, view.Bottom - edge, view.Width, edge), description: $"Docked {model.Dock}");
      if (model.Dock is DockStyle.Left or DockStyle.Fill)
        this.PlaceView(ref used, AdornerKind.DockEdge, new(view.Left, view.Top, edge, view.Height), description: $"Docked {model.Dock}");
      if (model.Dock is DockStyle.Right or DockStyle.Fill)
        this.PlaceView(ref used, AdornerKind.DockEdge, new(view.Right - edge, view.Top, edge, view.Height), description: $"Docked {model.Dock}");
    }

    if (!anchors)
      return;

    foreach (var line in model.AnchorLines) {
      var view = this.LineBounds(line);
      this.PlaceView(ref used, AdornerKind.AnchorLine, view, description: $"Anchored, {line.Label} px to the container");
      const int pin = 5;
      var end = line.Vertical
        ? new Rectangle(view.X - pin / 2, line.Start < bounds.Top ? view.Top : view.Bottom - pin, pin, pin)
        : new Rectangle(line.Start < bounds.Left ? view.Left : view.Right - pin, view.Y - pin / 2, pin, pin);
      this.PlaceView(ref used, AdornerKind.AnchorLine, end);
      this.PlaceView(ref used, AdornerKind.AnchorDistance, DistanceBounds(line.Label ?? string.Empty, view, line.Vertical), line.Label);
    }

    // Four strips: the full width above and below, the height between them at the sides.
    void Bands(ref int used, AdornerKind kind, Rectangle outer, Padding sides, string what) {
      var left = Math.Min(sides.Left, outer.Width);
      var right = Math.Min(sides.Right, Math.Max(0, outer.Width - left));
      var top = Math.Min(sides.Top, outer.Height);
      var bottom = Math.Min(sides.Bottom, Math.Max(0, outer.Height - top));
      if (top > 0)
        this.Place(ref used, kind, new(outer.Left, outer.Top, outer.Width, top), $"{what} top {sides.Top}");
      if (bottom > 0)
        this.Place(ref used, kind, new(outer.Left, outer.Bottom - bottom, outer.Width, bottom), $"{what} bottom {sides.Bottom}");
      if (left > 0)
        this.Place(ref used, kind, new(outer.Left, outer.Top + top, left, outer.Height - top - bottom), $"{what} left {sides.Left}");
      if (right > 0)
        this.Place(ref used, kind, new(outer.Right - right, outer.Top + top, right, outer.Height - top - bottom), $"{what} right {sides.Right}");
    }
  }

  private void PlaceSpacing(ref int used, DesignSpacing spacing, Rectangle bounds) {
    var padding = spacing.Property == "Padding";
    foreach (var side in DesignSpacing.Sides) {
      var value = DesignSpacing.At(spacing.Value, side);
      var text = value.ToString(System.Globalization.CultureInfo.InvariantCulture);
      var width = Math.Max(20, 8 + text.Length * 7);
      var horizontal = side is DockStyle.Left or DockStyle.Right;
      var half = horizontal ? width / 2 : 10;
      var distance = (int)Math.Round(value * this.Zoom);
      var offset = padding ? Math.Min(Math.Max(half, distance), Math.Max(0, (horizontal ? bounds.Width : bounds.Height) / 2 - half))
        : -Math.Max(half + 1, distance);
      var x = side == DockStyle.Left ? bounds.Left + offset : side == DockStyle.Right ? bounds.Right - offset : bounds.Left + bounds.Width / 2;
      var y = side == DockStyle.Top ? bounds.Top + offset : side == DockStyle.Bottom ? bounds.Bottom - offset : bounds.Top + bounds.Height / 2;
      this.PlaceView(ref used, AdornerKind.SpacingHandle, new(x - width / 2, y - 10, width, 20), text, $"{spacing.Property} {side} {text}");
      var glyph = _glyphs[used - 1];
      glyph.SpacingSide = side;
      glyph.SpacingColor = padding ? SpacingDiagram.PaddingColor : SpacingDiagram.MarginColor;
      glyph.Highlight = side == spacing.Side;
    }
  }

  private void Place(ref int used, AdornerKind kind, Rectangle surfaceBounds, string? description = null) {
    var r = this.SurfaceToView(surfaceBounds);
    this.PlaceView(ref used, kind, new(r.X, r.Y, Math.Max(1, r.Width), Math.Max(1, r.Height)), description: description);
  }

  private void PlaceView(ref int used, AdornerKind kind, Rectangle viewBounds, string? label = null, string? description = null, int measurement = -1) {
    if (used == _glyphs.Count) {
      var created = new AdornerGlyph();
      this.Hook(created);
      _glyphs.Add(created);
      this.Controls.Add(created);
    }

    var glyph = _glyphs[used++];
    glyph.Kind = kind;
    glyph.Label = label;
    glyph.Measurement = measurement;
    glyph.AccessibleName = description ?? label;
    glyph.Bounds = viewBounds;
    glyph.Visible = true;
    glyph.Invalidate();
  }

  private void HookTree(Control control) {
    if (!_hooked.TryAdd(control, null))
      return;

    // Widget activation alone has no press/drag/release sequence. Use the toolkit's themed
    // input path for these design-time controls before the view creates their peers.
    if (control is Button or Label or CheckBox or RadioButton)
      control.UseNativeWidget = false;

    this.Hook(control);
    foreach (var child in control.Controls)
      this.HookTree(child);
  }

  /// <summary>Routes a control's pointer and key input to the surface, in surface coordinates.</summary>
  private void Hook(Control control) {
    control.MouseDown += (_, e) => {
      // A measurement label takes its own double-click instead of selecting what lies under it.
      if (control is AdornerGlyph { Measurement: >= 0 })
        return;

      if (control is AdornerGlyph { Kind: AdornerKind.SpacingHandle } glyph && this.Surface.Spacing is { } spacing) {
        if (e.Button == MouseButtons.Left) {
          this.Focus();
          spacing.Begin(spacing.Property, glyph.SpacingSide, this.ToSurface(control, e));
        }
        return;
      }
      if (this.Surface.MouseDown(this.ToSurface(control, e), e.Button, e.Modifiers))
        this.Focus();
    };
    control.MouseMove += (_, e) => {
      var point = this.ToSurface(control, e);
      if (this.Surface.Spacing is { IsDragging: true } spacing)
        spacing.Move(point);
      // Over a measurement label with Alt held, keep measuring what the label belongs to.
      else if (control is not AdornerGlyph { Measurement: >= 0 } || (e.Modifiers & KeyModifiers.Alt) == 0)
        this.Surface.MouseMove(point, e.Modifiers);
      this.PointerMoved?.Invoke(this, point);
    };
    control.MouseUp += (_, e) => {
      var point = this.ToSurface(control, e);
      if (this.Surface.Spacing is { IsDragging: true } spacing) {
        spacing.Move(point);
        spacing.End();
      } else
        this.Surface.MouseUp(point, e.Modifiers);
    };
    control.PreviewKeyDown += (_, e) => {
      if (e.KeyCode == Keys.Tab && (e.Modifiers & (Keys.Control | Keys.Alt)) == 0 && this.Surface.Scene.Root.Controls.Count > 0)
        e.IsInputKey = true;
    };
    control.MouseWheel += (_, e) => this.Wheel(this.ToView(control, e), e.Delta, e.Modifiers);
    control.KeyDown += (_, e) => e.Handled = this.Surface.KeyDown(e.KeyCode, e.Modifiers);
    control.KeyUp += (_, e) => this.Surface.KeyUp(e.KeyCode, e.Modifiers);
    control.DoubleClick += (_, _) => {
      if (control is AdornerGlyph { Measurement: >= 0 and var index })
        this.EditMeasurement(index);
      else if (control is AdornerGlyph { Kind: AdornerKind.SpacingHandle } && this.Surface.Spacing is { } spacing) {
        spacing.Cancel();
        spacing.RequestExactValue();
      } else
        this.PerformComponentDoubleClick();
    };
  }

  /// <summary>The wheel turned at a view point: Ctrl zooms around it, Shift scrolls sideways, otherwise it scrolls down or up.</summary>
  /// <param name="viewPoint">Where the pointer is, in view coordinates.</param>
  /// <param name="delta">The wheel delta; positive turns away from the user (zoom in, scroll up).</param>
  /// <param name="modifiers">The keys held.</param>
  public void Wheel(Point viewPoint, int delta, KeyModifiers modifiers) {
    if (delta == 0)
      return;

    if ((modifiers & KeyModifiers.Control) != 0) {
      var next = delta > 0
        ? ZoomLevels.FirstOrDefault(z => z > this.Zoom + 1e-9, MaxZoom)
        : ZoomLevels.LastOrDefault(z => z < this.Zoom - 1e-9, MinZoom);
      this.ZoomAt(next, viewPoint);
      return;
    }

    var step = -Math.Sign(delta) * _WheelStep;
    this.ScrollOffset = (modifiers & KeyModifiers.Shift) != 0
      ? new(this.ScrollOffset.X + step, this.ScrollOffset.Y)
      : new(this.ScrollOffset.X, this.ScrollOffset.Y + step);
  }

  /// <summary>
  /// Raised when a component is double-clicked (after the first click selected it), so the host can open
  /// its default event's handler (<see cref="DesignInspector.CreateDefaultHandler"/>).
  /// </summary>
  public event EventHandler? ComponentDoubleClick;

  /// <summary>Raises <see cref="ComponentDoubleClick"/> for the primary selection, as a double-click on a component does.</summary>
  public void PerformComponentDoubleClick() {
    if (this.Surface.Selection.Primary is not null)
      this.ComponentDoubleClick?.Invoke(this, EventArgs.Empty);
  }

  private Point ToView(Control control, MouseEventArgs e) {
    var p = new Point(e.X, e.Y);
    for (var c = control; c is not null && !ReferenceEquals(c, this); c = c.Parent)
      p.Offset(DesignScene.VisualBounds(c).Location);

    return p;
  }

  private Point ToSurface(Control control, MouseEventArgs e) => this.ViewToSurface(this.ToView(control, e));

  /// <summary>The zoomed form: the scene painted through the off-screen rendering path at the view's zoom.</summary>
  private sealed class ScenePicture(DesignSurfaceView owner) : OwnerDrawnControl {
    public Size GridDots { get; set; }

    protected override void OnPaint(PaintEventArgs e)
      => DesignRenderer.Paint(e.Graphics, owner.Surface.Scene.Root, Point.Empty, owner.Zoom, this.GridDots);
  }
}

/// <summary>What an adorner control of a <see cref="DesignSurfaceView"/> shows.</summary>
public enum AdornerKind {
  /// <summary>A grip of the primary selection.</summary>
  PrimaryGrip,

  /// <summary>A grip of a secondary selection.</summary>
  SecondaryGrip,

  /// <summary>A grip that would fight the dock, shown but inert.</summary>
  DisabledGrip,

  /// <summary>One edge of a selection frame.</summary>
  Frame,

  /// <summary>The move glyph of a selected container.</summary>
  ContainerGlyph,

  /// <summary>A snap line.</summary>
  SnapLine,

  /// <summary>One edge of the rubber band.</summary>
  RubberBand,

  /// <summary>A snap line between two text baselines.</summary>
  BaselineSnapLine,

  /// <summary>A snap line across a gap of the recommended spacing; a <see cref="Distance"/> label goes with it.</summary>
  SpacingSnapLine,

  /// <summary>A snap line along a ruler guide an edge is on.</summary>
  GuideSnapLine,

  /// <summary>The distance a spacing snap line spans, as a small label.</summary>
  Distance,

  /// <summary>A ruler guide (<see cref="DesignSurface.VerticalGuides"/>, <see cref="DesignSurface.HorizontalGuides"/>).</summary>
  Guide,

  /// <summary>A guide being pulled out of a ruler, not dropped yet.</summary>
  GuidePreview,

  /// <summary>A rule finding of error severity on a component (<see cref="DesignSurface.Badges"/>).</summary>
  ErrorBadge,

  /// <summary>A rule finding of warning severity on a component.</summary>
  WarningBadge,

  /// <summary>A rule finding of suggestion severity on a component.</summary>
  SuggestionBadge,

  /// <summary>A component's nested tab-order number in the manual overlay (<see cref="DesignSurface.TabOrderMode"/>).</summary>
  TabOrder,

  /// <summary>The tab-order number of a component clicked since the overlay opened.</summary>
  TabOrderSet,

  /// <summary>A distance shown while Alt is held (<see cref="DesignSurface.Measurements"/>); a <see cref="Distance"/> label goes with it.</summary>
  Measurement,

  /// <summary>A draggable side of the current selection's margin or padding.</summary>
  SpacingHandle,

  /// <summary>A dock target shown while one control is moved; its side is in the glyph.</summary>
  DockTarget,

  /// <summary>The frame of where the moved control would dock.</summary>
  DockPreview,

  /// <summary>One side of the selected control's margin (<see cref="DesignSurface.BoxModel"/>).</summary>
  MarginBand,

  /// <summary>One side of the selected control's border.</summary>
  BorderBand,

  /// <summary>One side of the selected control's padding.</summary>
  PaddingBand,

  /// <summary>An edge the selected control is docked to.</summary>
  DockEdge,

  /// <summary>An anchor line from the selected control to its container, or the pin at its end.</summary>
  AnchorLine,

  /// <summary>The length an anchor line keeps, as a small label.</summary>
  AnchorDistance,
}

/// <summary>One adorner: a small opaque control that paints a grip, a frame edge, a snap line or the container glyph.</summary>
internal sealed class AdornerGlyph : OwnerDrawnControl {
  private static readonly Color _SnapLineColor = Color.FromArgb(0, 0, 255);
  private static readonly Color _BaselineColor = Color.FromArgb(0xD0, 0x00, 0xD0);
  private static readonly Color _GuideColor = Color.FromArgb(0x00, 0xA0, 0xC8);
  private static readonly Color _ErrorColor = Color.FromArgb(0xD1, 0x34, 0x38);
  private static readonly Color _WarningColor = Color.FromArgb(0xF7, 0xB5, 0x00);
  private static readonly Color _TabOrderColor = Color.FromArgb(0x40, 0x40, 0x48);

  public AdornerKind Kind { get; set; }
  public DockStyle SpacingSide { get; set; }
  public Color SpacingColor { get; set; }
  public bool Highlight { get; set; }

  /// <summary>The text a <see cref="AdornerKind.Distance"/> label shows.</summary>
  public string? Label { get; set; }

  /// <summary>The index of the measurement a distance label shows, or -1.</summary>
  public int Measurement { get; set; } = -1;

  private static Rectangle DockGlyph(DockStyle side, Rectangle r) => side switch {
    DockStyle.Top => new(r.X, r.Y, r.Width, Math.Max(2, r.Height / 3)),
    DockStyle.Bottom => new(r.X, r.Bottom - Math.Max(2, r.Height / 3), r.Width, Math.Max(2, r.Height / 3)),
    DockStyle.Left => new(r.X, r.Y, Math.Max(2, r.Width / 3), r.Height),
    DockStyle.Right => new(r.Right - Math.Max(2, r.Width / 3), r.Y, Math.Max(2, r.Width / 3), r.Height),
    _ => r,
  };

  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics;
    var theme = this.Theme;
    var all = new Rectangle(0, 0, this.Width, this.Height);
    var edge = new Rectangle(0, 0, Math.Max(0, this.Width - 1), Math.Max(0, this.Height - 1));
    switch (this.Kind) {
      case AdornerKind.SpacingHandle:
        g.FillRectangle(this.SpacingColor, all);
        g.DrawRectangle(this.Highlight ? Color.Black : Color.Gray, edge);
        g.DrawText(this.Label ?? string.Empty, new(theme.DefaultFont.Family, 8, FontStyle.Bold), Color.Black, all, ContentAlignment.MiddleCenter);
        break;
      case AdornerKind.DockTarget:
        g.FillRectangle(this.Highlight ? Color.FromArgb(190, 234, 231) : theme.WindowBackground, all);
        g.DrawRectangle(AnchorDiagram.DockColor, edge);
        g.FillRectangle(AnchorDiagram.DockColor, DockGlyph(this.SpacingSide, Rectangle.Inflate(all, -4, -4)));
        break;
      case AdornerKind.DockPreview:
      case AdornerKind.DockEdge:
        g.FillRectangle(AnchorDiagram.DockColor, all);
        break;
      case AdornerKind.MarginBand:
        g.FillRectangle(SpacingDiagram.MarginColor, all);
        break;
      case AdornerKind.BorderBand:
        g.FillRectangle(SpacingDiagram.BorderColor, all);
        break;
      case AdornerKind.PaddingBand:
        g.FillRectangle(SpacingDiagram.PaddingColor, all);
        break;
      case AdornerKind.AnchorLine:
        g.FillRectangle(AnchorDiagram.AnchorColor, all);
        break;
      case AdornerKind.AnchorDistance:
        g.FillRectangle(AnchorDiagram.AnchorColor, all);
        g.DrawText(this.Label ?? string.Empty, new(theme.DefaultFont.Family, 7), Color.White, all, ContentAlignment.MiddleCenter);
        break;
      case AdornerKind.PrimaryGrip:
        g.FillRectangle(theme.WindowBackground, all);
        g.DrawRectangle(theme.ControlText, edge);
        break;
      case AdornerKind.SecondaryGrip:
        g.FillRectangle(theme.ControlText, all);
        g.DrawRectangle(theme.WindowBackground, edge);
        break;
      case AdornerKind.DisabledGrip:
        g.FillRectangle(theme.ControlBackground, all);
        g.DrawRectangle(theme.DisabledText, edge);
        break;
      case AdornerKind.Frame:
      case AdornerKind.RubberBand:
        g.FillRectangle(theme.ControlText, all);
        break;
      case AdornerKind.SnapLine:
      case AdornerKind.SpacingSnapLine:
      case AdornerKind.Measurement:
        g.FillRectangle(_SnapLineColor, all);
        break;
      case AdornerKind.BaselineSnapLine:
        g.FillRectangle(_BaselineColor, all);
        break;
      case AdornerKind.Guide:
      case AdornerKind.GuideSnapLine:
        g.FillRectangle(_GuideColor, all);
        break;
      case AdornerKind.GuidePreview:
        g.FillRectangle(theme.ControlText, all);
        break;
      case AdornerKind.TabOrder:
      case AdornerKind.TabOrderSet:
        g.FillRectangle(this.Kind == AdornerKind.TabOrderSet ? theme.Accent : _TabOrderColor, all);
        g.DrawText(this.Label ?? string.Empty, new(theme.DefaultFont.Family, 7.5f, FontStyle.Bold), Color.White, all, ContentAlignment.MiddleCenter);
        break;
      case AdornerKind.Distance:
        g.FillRectangle(_SnapLineColor, all);
        g.DrawText(this.Label ?? string.Empty, new(theme.DefaultFont.Family, 7), Color.White, all, ContentAlignment.MiddleCenter);
        break;
      case AdornerKind.ErrorBadge:
      case AdornerKind.WarningBadge:
      case AdornerKind.SuggestionBadge:
        g.FillRectangle(theme.WindowBackground, all);
        g.FillEllipse(this.Kind switch {
          AdornerKind.ErrorBadge => _ErrorColor,
          AdornerKind.WarningBadge => _WarningColor,
          _ => theme.SelectionBackground,
        }, edge);
        g.DrawEllipse(theme.ControlText, edge);
        break;
      case AdornerKind.ContainerGlyph:
        g.FillRectangle(theme.WindowBackground, all);
        g.DrawRectangle(theme.ControlText, edge);
        g.DrawLine(theme.ControlText, this.Width / 2, 2, this.Width / 2, this.Height - 3);
        g.DrawLine(theme.ControlText, 2, this.Height / 2, this.Width - 3, this.Height / 2);
        break;
    }
  }
}
