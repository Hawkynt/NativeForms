using System.Drawing;
using Hawkynt.NativeForms.ComponentModel;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// The thin control that shows a <see cref="DesignSurface"/>: the live form at <see cref="FormOffset"/>,
/// the adorners (grips, selection frames, the container glyph, snap lines, the rubber band) as small
/// controls over it, and the component tray below it. Pointer and key input on any of them is
/// translated to surface coordinates and handed to the surface; nothing else reacts to it.
/// </summary>
/// <remarks>
/// The adorners are separate, opaque controls rather than a translucent layer, so they draw over native
/// widgets on every backend. A toolbox drags a <see cref="DesignerTypeInfo"/> or a type name onto the
/// view; <see cref="DropToolboxItem"/> does the same from code.
/// </remarks>
public sealed class DesignSurfaceView : Panel {
  /// <summary>The margin around the form, room for the grips and the container glyph.</summary>
  public static readonly Point FormOffset = new(24, 24);

  /// <summary>The gap between the form and the component tray.</summary>
  public const int TrayGap = 12;

  /// <summary>The edge of a rule badge, centred on its component's top-right corner.</summary>
  public const int BadgeSize = 10;

  private readonly List<AdornerGlyph> _glyphs = [];
  private readonly List<Label> _tray = [];
  private Control? _root;

  /// <summary>Shows a surface.</summary>
  public DesignSurfaceView(DesignSurface surface) {
    ArgumentNullException.ThrowIfNull(surface);
    this.Surface = surface;
    this.AllowDrop = true;
    this.Hook(this);
    this.DragOver += (_, e) => e.Effect = this.ToolboxType(e.Data) is not null ? DragDropEffects.Copy : DragDropEffects.None;
    this.DragDrop += (_, e) => {
      if (this.ToolboxType(e.Data) is { } type)
        this.DropToolboxItem(type, this.PointToClient(new(e.X, e.Y)));
    };

    surface.SceneChanged += (_, _) => this.ShowScene();
    surface.AdornersChanged += (_, _) => this.Arrange();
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
        _root.ThemeOverride = value;
    }
  }

  /// <summary>The adorners currently shown, topmost last: what they are and where, in view coordinates.</summary>
  public IEnumerable<(AdornerKind Kind, Rectangle Bounds)> Adorners
    => _glyphs.Where(g => g.Visible).Select(g => (g.Kind, g.Bounds));

  /// <summary>The tray entries shown under the form, one per non-visual component.</summary>
  public IReadOnlyList<Label> TrayItems => _tray;

  /// <summary>Drops a toolbox item at a point in view coordinates.</summary>
  /// <returns>The new component's name, or <see langword="null"/> when refused.</returns>
  public string? DropToolboxItem(string typeName, Point viewPoint)
    => this.Surface.Drop(typeName, ToSurface(viewPoint));

  /// <summary>A view point in surface coordinates.</summary>
  public static Point ToSurface(Point viewPoint) => new(viewPoint.X - FormOffset.X, viewPoint.Y - FormOffset.Y);

  private string? ToolboxType(object data) => data switch {
    DesignerTypeInfo type => type.Name,
    string name when DesignScene.Resolve(this.Surface.Catalog, name) is not null => name,
    _ => null,
  };

  private void ShowScene() {
    if (_root is not null)
      this.Controls.Remove(_root);

    var scene = this.Surface.Scene;
    _root = scene.Root;
    _root.ThemeOverride = this.FormTheme;
    _root.Location = FormOffset;
    this.Controls.Add(_root);
    this.HookTree(_root);

    foreach (var label in _tray)
      this.Controls.Remove(label);
    _tray.Clear();

    var x = FormOffset.X;
    var y = FormOffset.Y + _root.Height + TrayGap;
    foreach (var component in scene.Tray) {
      var name = component.Name;
      var label = new Label { Text = name, Location = new(x, y), AutoSize = true };
      label.MouseDown += (_, _) => this.Surface.Selection.Set(name);
      this.Controls.Add(label);
      _tray.Add(label);
      x += label.Width + TrayGap;
    }

    // The live form replaced the adorners at the top of the z-order; put them back over it.
    foreach (var glyph in _glyphs) {
      this.Controls.Remove(glyph);
      this.Controls.Add(glyph);
    }

    this.Arrange();
  }

  /// <summary>Lays the adorner controls out for the current selection and drag.</summary>
  private void Arrange() {
    var surface = this.Surface;
    var scene = surface.Scene;
    var used = 0;
    foreach (var name in surface.Selection.Names) {
      if (!scene.Contains(name))
        continue;

      var bounds = scene.BoundsOf(name);
      this.Frame(ref used, AdornerKind.Frame, bounds);
      var primary = name == surface.Selection.Primary;
      foreach (var grip in surface.GripsOf(name))
        this.Place(ref used, !grip.Enabled ? AdornerKind.DisabledGrip : primary ? AdornerKind.PrimaryGrip : AdornerKind.SecondaryGrip, grip.Bounds);
    }

    if (surface.ContainerGlyph is { IsEmpty: false } glyph)
      this.Place(ref used, AdornerKind.ContainerGlyph, glyph);

    foreach (var line in surface.SnapLines)
      this.Place(ref used, AdornerKind.SnapLine, line.Vertical
        ? new(line.Position, line.Start, 1, Math.Max(1, line.End - line.Start))
        : new(line.Start, line.Position, Math.Max(1, line.End - line.Start), 1));

    if (!surface.RubberBand.IsEmpty)
      this.Frame(ref used, AdornerKind.RubberBand, surface.RubberBand);

    foreach (var (name, finding) in surface.Badges)
      if (scene.Contains(name) || name == DesignDocument.RootName) {
        var bounds = name == DesignDocument.RootName ? new Rectangle(Point.Empty, scene.Root.Size) : scene.BoundsOf(name);
        var kind = finding.Severity switch {
          DesignRuleSeverity.Error => AdornerKind.ErrorBadge,
          DesignRuleSeverity.Warning => AdornerKind.WarningBadge,
          _ => AdornerKind.SuggestionBadge,
        };
        this.Place(ref used, kind, new(bounds.Right - BadgeSize / 2, bounds.Top - BadgeSize / 2, BadgeSize, BadgeSize), finding.Message);
      }

    for (var i = used; i < _glyphs.Count; ++i)
      _glyphs[i].Visible = false;
  }

  /// <summary>A rectangle outline as four one-pixel strips just outside it.</summary>
  private void Frame(ref int used, AdornerKind kind, Rectangle r) {
    this.Place(ref used, kind, new(r.Left - 1, r.Top - 1, r.Width + 2, 1));
    this.Place(ref used, kind, new(r.Left - 1, r.Bottom, r.Width + 2, 1));
    this.Place(ref used, kind, new(r.Left - 1, r.Top, 1, r.Height));
    this.Place(ref used, kind, new(r.Right, r.Top, 1, r.Height));
  }

  private void Place(ref int used, AdornerKind kind, Rectangle surfaceBounds, string? description = null) {
    if (used == _glyphs.Count) {
      var created = new AdornerGlyph();
      this.Hook(created);
      _glyphs.Add(created);
      this.Controls.Add(created);
    }

    var glyph = _glyphs[used++];
    glyph.Kind = kind;
    glyph.AccessibleName = description;
    glyph.Bounds = new(surfaceBounds.X + FormOffset.X, surfaceBounds.Y + FormOffset.Y, surfaceBounds.Width, surfaceBounds.Height);
    glyph.Visible = true;
    glyph.Invalidate();
  }

  private void HookTree(Control control) {
    this.Hook(control);
    foreach (var child in control.Controls)
      this.HookTree(child);
  }

  /// <summary>Routes a control's pointer and key input to the surface, in surface coordinates.</summary>
  private void Hook(Control control) {
    control.MouseDown += (_, e) => {
      if (this.Surface.MouseDown(this.ToSurface(control, e), e.Button, e.Modifiers))
        this.Focus();
    };
    control.MouseMove += (_, e) => this.Surface.MouseMove(this.ToSurface(control, e));
    control.MouseUp += (_, e) => this.Surface.MouseUp(this.ToSurface(control, e));
    control.KeyDown += (_, e) => e.Handled = this.Surface.KeyDown(e.KeyCode, e.Modifiers);
    control.DoubleClick += (_, _) => this.PerformComponentDoubleClick();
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

  private Point ToSurface(Control control, MouseEventArgs e) {
    var p = new Point(e.X, e.Y);
    for (var c = control; c is not null && !ReferenceEquals(c, this); c = c.Parent)
      p.Offset(c.Location);

    return ToSurface(p);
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

  /// <summary>A rule finding of error severity on a component (<see cref="DesignSurface.Badges"/>).</summary>
  ErrorBadge,

  /// <summary>A rule finding of warning severity on a component.</summary>
  WarningBadge,

  /// <summary>A rule finding of suggestion severity on a component.</summary>
  SuggestionBadge,
}

/// <summary>One adorner: a small opaque control that paints a grip, a frame edge, a snap line or the container glyph.</summary>
internal sealed class AdornerGlyph : OwnerDrawnControl {
  private static readonly Color _SnapLineColor = Color.FromArgb(0, 0, 255);
  private static readonly Color _ErrorColor = Color.FromArgb(0xD1, 0x34, 0x38);
  private static readonly Color _WarningColor = Color.FromArgb(0xF7, 0xB5, 0x00);

  public AdornerKind Kind { get; set; }

  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics;
    var theme = this.Theme;
    var all = new Rectangle(0, 0, this.Width, this.Height);
    var edge = new Rectangle(0, 0, Math.Max(0, this.Width - 1), Math.Max(0, this.Height - 1));
    switch (this.Kind) {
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
        g.FillRectangle(_SnapLineColor, all);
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
