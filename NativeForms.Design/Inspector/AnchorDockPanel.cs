using System.Drawing;
using System.Globalization;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Design;

/// <summary>Anchor toggles with a parent-resize preview, and a visual dock picker, for the current selection.</summary>
internal sealed class AnchorDockPanel : Panel {
  private readonly DesignAnchorDock _model;
  private readonly AnchorDiagram _diagram;
  private readonly CheckBox[] _edges = new CheckBox[4];
  private readonly Label _behavior = new();
  private readonly Label _widthLabel = new();
  private readonly Label _heightLabel = new();
  private readonly TrackBar _width = new() { AccessibleName = "Preview parent width" };
  private readonly TrackBar _height = new() { AccessibleName = "Preview parent height" };
  private readonly DockPicker _picker;
  private readonly Label _message = new();
  private bool _updating;

  public AnchorDockPanel(DesignAnchorDock model) {
    _model = model;
    _diagram = new(model);
    _picker = new(model);
    this.AutoScroll = true;
    this.Controls.AddRange(_diagram, _behavior, _widthLabel, _width, _heightLabel, _height, _picker, _message);
    for (var i = 0; i < _edges.Length; ++i) {
      var edge = DesignAnchorDock.Edges[i];
      var box = _edges[i] = new() { Text = edge.ToString(), AccessibleName = $"Anchor {edge}" };
      box.CheckedChanged += (_, _) => {
        if (!_updating && box.Checked != ((model.Anchor & edge) != 0))
          model.Toggle(edge);
      };
      this.Controls.Add(box);
    }
    _width.ValueChanged += (_, _) => this.PreviewSize();
    _height.ValueChanged += (_, _) => this.PreviewSize();
    model.Changed += (_, _) => this.ShowState();
    this.Resize += (_, _) => this.Arrange();
    this.Arrange();
    this.ShowState();
  }

  private void Arrange() {
    var width = Math.Max(228, this.Width - 24);
    _diagram.Bounds = new(8, 8, width, 150);
    var pitch = (width + 4) / 4;
    for (var i = 0; i < _edges.Length; ++i)
      _edges[i].Bounds = new(8 + i * pitch, 164, pitch - 4, 24);
    _behavior.Bounds = new(8, 192, width, 36);
    _widthLabel.Bounds = new(8, 232, width, 20);
    _width.Bounds = new(8, 252, width, 32);
    _heightLabel.Bounds = new(8, 288, width, 20);
    _height.Bounds = new(8, 308, width, 32);
    _picker.Bounds = new(8, 348, width, 162);
    _message.Bounds = new(8, 516, width, 38);
  }

  private void PreviewSize() {
    if (!_updating)
      _model.ParentSize = new Size(_width.Value, _height.Value);
  }

  private void ShowState() {
    _updating = true;
    try {
      var target = _model.Target;
      var anchor = _model.Anchor;
      for (var i = 0; i < _edges.Length; ++i) {
        _edges[i].Checked = (anchor & DesignAnchorDock.Edges[i]) != 0;
        _edges[i].Enabled = _model.CanAnchor;
      }
      if (target?.Parent is { } parent) {
        var display = parent.DisplayRectangle.Size;
        var size = _model.ParentSize ?? display;
        SetRange(_width, display.Width, size.Width);
        SetRange(_height, display.Height, size.Height);
        _widthLabel.Text = string.Create(CultureInfo.InvariantCulture, $"Parent width {size.Width}");
        _heightLabel.Text = string.Create(CultureInfo.InvariantCulture, $"Parent height {size.Height}");
        _behavior.Text = _model.Dock != DockStyle.None
          ? $"Docked {_model.Dock}: anchors do not apply."
          : $"Horizontal: {DesignLayoutPreview.Describe(anchor, true)}\nVertical: {DesignLayoutPreview.Describe(anchor, false)}";
      } else {
        _widthLabel.Text = _heightLabel.Text = _behavior.Text = string.Empty;
      }
      _width.Enabled = _height.Enabled = target is not null;
      _message.Text = _model.Error ?? (target is null ? "Select one control in a container that docks and anchors."
        : !_model.CanDock ? "Read-only property." : "Drag the sliders to preview a resized parent.");
      _diagram.Invalidate();
      _picker.Invalidate();
    } finally {
      _updating = false;
    }
  }

  private static void SetRange(TrackBar bar, int actual, int value) {
    bar.Minimum = Math.Max(1, actual / 2);
    bar.Maximum = Math.Max(bar.Minimum + 1, actual * 2);
    bar.Value = Math.Clamp(value, bar.Minimum, bar.Maximum);
  }
}

/// <summary>The parent with every child, the selected control's anchor lines and the previewed layout.</summary>
internal sealed class AnchorDiagram : OwnerDrawnControl {
  internal static readonly Color AnchorColor = Color.FromArgb(139, 114, 219);
  internal static readonly Color DockColor = Color.FromArgb(37, 169, 160);
  private static readonly Color _Parent = Color.FromArgb(135, 153, 176);
  private readonly DesignAnchorDock _model;

  internal AnchorDiagram(DesignAnchorDock model) {
    _model = model;
    this.AccessibleName = "Anchor preview; click an edge to toggle its anchor";
  }

  /// <summary>The scale and origin that fit the largest previewed parent into the control.</summary>
  private (float Scale, Point Origin) Fit(Rectangle display) {
    // Room for a quarter more than the real size, so a growing preview visibly grows before it rescales.
    var size = _model.Target?.Parent?.DisplayRectangle.Size ?? display.Size;
    var w = Math.Max(display.Width, size.Width * 5 / 4);
    var h = Math.Max(display.Height, size.Height * 5 / 4);
    var scale = Math.Min((this.Width - 8f) / Math.Max(1, w), (this.Height - 8f) / Math.Max(1, h));
    return (scale, new(Math.Max(4, (this.Width - (int)(w * scale)) / 2), 4));
  }

  private static Rectangle Map(Rectangle r, Rectangle display, float scale, Point origin)
    => Rectangle.FromLTRB(origin.X + (int)((r.Left - display.Left) * scale), origin.Y + (int)((r.Top - display.Top) * scale),
      origin.X + (int)((r.Right - display.Left) * scale), origin.Y + (int)((r.Bottom - display.Top) * scale));

  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics;
    var (display, children, index) = _model.Preview();
    var font = new Font(this.Theme.DefaultFont.Family, 8);
    if (children is null) {
      g.DrawText("Select one control", font, this.Theme.ControlText, new(0, 0, this.Width, this.Height), ContentAlignment.MiddleCenter);
      return;
    }
    var (scale, origin) = this.Fit(display);
    var parent = Map(display, display, scale, origin);
    g.FillRectangle(Color.FromArgb(240, 243, 247), parent);
    g.DrawRectangle(_Parent, parent);
    for (var i = 0; i < children.Length; ++i)
      if (i != index && children[i].Visible)
        g.DrawRectangle(_Parent, Map(children[i].Bounds, display, scale, origin));

    var target = children[index];
    var box = Map(target.Bounds, display, scale, origin);
    var color = _model.Hover is not null || target.Dock != DockStyle.None ? DockColor : AnchorColor;
    g.FillRectangle(Color.FromArgb(70, color), box);
    g.DrawRectangle(color, box);
    if (target.Dock == DockStyle.None) {
      var cx = box.Left + box.Width / 2;
      var cy = box.Top + box.Height / 2;
      if ((target.Anchor & AnchorStyles.Top) != 0)
        g.DrawLine(AnchorColor, cx, parent.Top, cx, box.Top, 2);
      if ((target.Anchor & AnchorStyles.Bottom) != 0)
        g.DrawLine(AnchorColor, cx, box.Bottom, cx, parent.Bottom, 2);
      if ((target.Anchor & AnchorStyles.Left) != 0)
        g.DrawLine(AnchorColor, parent.Left, cy, box.Left, cy, 2);
      if ((target.Anchor & AnchorStyles.Right) != 0)
        g.DrawLine(AnchorColor, box.Right, cy, parent.Right, cy, 2);
    }
    g.DrawText(string.Create(CultureInfo.InvariantCulture, $"{target.Bounds.Width} × {target.Bounds.Height}"), font, this.Theme.ControlText, box, ContentAlignment.MiddleCenter);
  }

  /// <summary>The edge whose anchor line region contains a point, between the control and the parent.</summary>
  internal AnchorStyles EdgeAt(Point point) {
    var (display, children, index) = _model.Preview();
    if (children is null)
      return AnchorStyles.None;
    var (scale, origin) = this.Fit(display);
    var parent = Map(display, display, scale, origin);
    var box = Map(children[index].Bounds, display, scale, origin);
    if (box.Contains(point) || !parent.Contains(point))
      return AnchorStyles.None;
    return point.X < box.Left && point.Y >= box.Top && point.Y < box.Bottom ? AnchorStyles.Left
      : point.X >= box.Right && point.Y >= box.Top && point.Y < box.Bottom ? AnchorStyles.Right
      : point.Y < box.Top && point.X >= box.Left && point.X < box.Right ? AnchorStyles.Top
      : point.Y >= box.Bottom && point.X >= box.Left && point.X < box.Right ? AnchorStyles.Bottom
      : AnchorStyles.None;
  }

  protected override void OnMouseDown(MouseEventArgs e) {
    if (e.Button == MouseButtons.Left && this.EdgeAt(e.Location) is var edge and not AnchorStyles.None)
      _model.Toggle(edge);
  }
}

/// <summary>Nine cells, each a miniature of where the control goes; hovering previews, clicking applies.</summary>
internal sealed class DockPicker : OwnerDrawnControl {
  private static readonly string[] _Labels = ["None", "Top", "Center", "Left", "Fill", "Right", "Fill width", "Bottom", "Fill height"];
  private readonly DesignAnchorDock _model;
  private int _focus = (int)DockPreset.Fill;

  internal DockPicker(DesignAnchorDock model) {
    _model = model;
    this.AccessibleName = "Dock: arrow keys choose, Enter applies";
  }

  protected override bool Focusable => true;

  internal Rectangle CellBounds(DockPreset preset) {
    var i = (int)preset;
    var w = this.Width / 3;
    var h = this.Height / 3;
    return new(i % 3 * w, i / 3 * h, w - 4, h - 4);
  }

  internal DockPreset? PresetAt(Point point) {
    for (var i = 0; i < _Labels.Length; ++i)
      if (this.CellBounds((DockPreset)i).Contains(point))
        return (DockPreset)i;
    return null;
  }

  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics;
    var font = new Font(this.Theme.DefaultFont.Family, 8);
    var current = _model.Current;
    for (var i = 0; i < _Labels.Length; ++i) {
      var preset = (DockPreset)i;
      var cell = this.CellBounds(preset);
      var active = preset == current;
      var enabled = _model.CanApply(preset);
      if (active)
        g.FillRectangle(Color.FromArgb(40, AnchorDiagram.DockColor), cell);
      g.DrawRectangle(active || i == _focus && this.Focused ? AnchorDiagram.DockColor : this.Theme.Border, cell);
      var mini = new Rectangle(cell.X + cell.Width / 2 - 20, cell.Y + 6, 40, 24);
      g.DrawRectangle(this.Theme.Border, mini);
      g.FillRectangle(enabled ? AnchorDiagram.DockColor : this.Theme.Border, Glyph(preset, mini));
      g.DrawText(_Labels[i], font, enabled ? this.Theme.ControlText : this.Theme.DisabledText, new(cell.X, mini.Bottom + 2, cell.Width, cell.Bottom - mini.Bottom - 2), ContentAlignment.MiddleCenter);
    }
  }

  private static Rectangle Glyph(DockPreset preset, Rectangle m) => preset switch {
    DockPreset.Top => new(m.X, m.Y, m.Width, 7),
    DockPreset.Bottom => new(m.X, m.Bottom - 7, m.Width, 7),
    DockPreset.Left => new(m.X, m.Y, 10, m.Height),
    DockPreset.Right => new(m.Right - 10, m.Y, 10, m.Height),
    DockPreset.Fill => m,
    DockPreset.Center => new(m.X + 12, m.Y + 7, 16, 10),
    DockPreset.FillWidth => new(m.X, m.Y + 8, m.Width, 8),
    DockPreset.FillHeight => new(m.X + 15, m.Y, 10, m.Height),
    _ => new(m.X + 4, m.Y + 4, 14, 9),
  };

  protected override void OnMouseMove(MouseEventArgs e) => _model.Hover = this.PresetAt(e.Location);

  protected override void OnMouseLeave(EventArgs e) => _model.Hover = null;

  protected override void OnMouseDown(MouseEventArgs e) {
    if (e.Button == MouseButtons.Left && this.PresetAt(e.Location) is { } preset) {
      _focus = (int)preset;
      _model.Hover = null;
      _model.Apply(preset);
    }
  }

  protected override void OnKeyDown(KeyEventArgs e) {
    var next = e.KeyCode switch {
      Keys.Left when _focus % 3 > 0 => _focus - 1,
      Keys.Right when _focus % 3 < 2 => _focus + 1,
      Keys.Up when _focus >= 3 => _focus - 3,
      Keys.Down when _focus < 6 => _focus + 3,
      _ => _focus,
    };
    if (next != _focus) {
      _focus = next;
      _model.Hover = (DockPreset)next;
      e.Handled = true;
    } else if (e.KeyCode is Keys.Enter or Keys.Space) {
      _model.Hover = null;
      _model.Apply((DockPreset)_focus);
      e.Handled = true;
    } else if (e.KeyCode == Keys.Escape) {
      _model.Hover = null;
      e.Handled = true;
    }
  }
}
