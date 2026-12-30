using System.Drawing;
using System.Globalization;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Design;

/// <summary>Exact entry and a draggable box diagram for the current selection.</summary>
internal sealed class SpacingPanel : Panel {
  private readonly DesignSpacing _spacing;
  private readonly SpacingDiagram _diagram;
  private readonly ComboBox _property = new() { AccessibleName = "Spacing property", DropDownStyle = ComboBoxStyle.DropDownList };
  private readonly ComboBox _side = new() { AccessibleName = "Side", DropDownStyle = ComboBoxStyle.DropDownList };
  private readonly TextBox _number = new() { AccessibleName = "Spacing in pixels" };
  private readonly Button _apply = new() { Text = "Apply" };
  private readonly CheckBox _link = new() { Text = "Link sides" };
  private readonly Label _message = new();
  private readonly List<Button> _presets = [];
  private bool _updating;

  public SpacingPanel(DesignSpacing spacing) {
    _spacing = spacing;
    _diagram = new(spacing);
    this.AutoScroll = true;
    _property.Items.Add("Margin");
    _property.Items.Add("Padding");
    foreach (var side in DesignSpacing.Sides)
      _side.Items.Add(side.ToString());
    this.Controls.AddRange(_diagram, _property, _side, _number, _apply, _link, _message);
    foreach (var value in (ReadOnlySpan<int>)[0, 4, 8, 16, 32]) {
      var preset = new Button { Text = value.ToString(CultureInfo.InvariantCulture), AccessibleName = $"Set all sides to {value} pixels" };
      preset.Click += (_, _) => spacing.Set(value, all: true);
      this.Controls.Add(preset);
      _presets.Add(preset);
    }
    _property.SelectedIndexChanged += (_, _) => this.SelectSide();
    _side.SelectedIndexChanged += (_, _) => this.SelectSide();
    _link.CheckedChanged += (_, _) => spacing.Linked = _link.Checked;
    _number.KeyDown += (_, e) => {
      if (e.KeyCode == Keys.Enter) {
        this.Apply();
        e.Handled = true;
      }
    };
    _apply.Click += (_, _) => this.Apply();
    spacing.ExactValueRequested += (_, _) => {
      _number.Focus();
      _number.SelectAll();
    };
    spacing.Changed += (_, _) => this.ShowValue();
    this.Resize += (_, _) => this.Arrange();
    this.Arrange();
    this.ShowValue();
  }

  private void Arrange() {
    var width = Math.Max(228, this.Width - 24);
    _diagram.Bounds = new(8, 8, width, 188);
    _property.Bounds = new(8, 204, width / 2 - 3, 29);
    _side.Bounds = new(11 + width / 2, 204, width / 2 - 3, 29);
    _number.Bounds = new(8, 240, width - 165, 29);
    _apply.Bounds = new(width - 152, 240, 60, 29);
    _link.Bounds = new(width - 87, 240, 95, 29);
    var pitch = (width + 4) / 5;
    for (var i = 0; i < _presets.Count; ++i)
      _presets[i].Bounds = new(8 + i * pitch, 276, pitch - 4, 28);
    _message.Bounds = new(8, 308, width, 38);
  }

  private void SelectSide() {
    if (!_updating && _property.SelectedItem is string property && _side.SelectedIndex >= 0)
      _spacing.Select(property, DesignSpacing.Sides[_side.SelectedIndex]);
  }

  private void Apply() {
    if (int.TryParse(_number.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) && value >= 0)
      _spacing.Set(value);
    else
      _message.Text = "Enter a nonnegative pixel count.";
  }

  private void ShowValue() {
    _updating = true;
    try {
      _property.SelectedIndex = _spacing.Property == "Margin" ? 0 : 1;
      _side.SelectedIndex = Array.IndexOf(DesignSpacing.Sides, _spacing.Side);
      _number.Text = DesignSpacing.At(_spacing.Value, _spacing.Side).ToString(CultureInfo.InvariantCulture);
      var editable = _spacing.CanEdit;
      _number.Enabled = _apply.Enabled = _link.Enabled = _side.Enabled = editable;
      foreach (var preset in _presets)
        preset.Enabled = editable;
      _message.Text = _spacing.Error ?? (_spacing.Target is null ? "Select one control." : !editable ? "Read-only property." : "Presets set all four sides.");
      _diagram.Invalidate();
    } finally {
      _updating = false;
    }
  }
}

internal sealed class SpacingDiagram : OwnerDrawnControl {
  internal static readonly Color MarginColor = Color.FromArgb(251, 199, 144);
  internal static readonly Color PaddingColor = Color.FromArgb(177, 219, 154);
  internal static readonly Color BorderColor = Color.FromArgb(253, 221, 155);
  private static readonly Color _Ink = Color.FromArgb(29, 46, 61);
  private const int _Band = 34;
  private readonly DesignSpacing _spacing;

  internal SpacingDiagram(DesignSpacing spacing) {
    _spacing = spacing;
    this.AccessibleName = "Drag a margin or padding value, or double-click for exact entry";
    this.DoubleClick += (_, _) => {
      spacing.Cancel();
      spacing.RequestExactValue();
    };
  }

  protected override bool Focusable => true;

  private Rectangle Region(string property, DockStyle side) {
    var inset = property == "Padding" ? _Band + 3 : 0;
    var box = Rectangle.FromLTRB(inset, inset, this.Width - inset, this.Height - inset);
    return side switch {
      DockStyle.Left => new(box.Left, box.Top + _Band, _Band, box.Height - 2 * _Band),
      DockStyle.Right => new(box.Right - _Band, box.Top + _Band, _Band, box.Height - 2 * _Band),
      DockStyle.Top => new(box.Left, box.Top, box.Width, _Band),
      _ => new(box.Left, box.Bottom - _Band, box.Width, _Band),
    };
  }

  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics;
    var font = new Font(this.Theme.DefaultFont.Family, 9);
    var box = new Rectangle(0, 0, this.Width, this.Height);
    g.FillRectangle(MarginColor, box);
    box.Inflate(-_Band, -_Band);
    g.FillRectangle(Color.FromArgb(246, 219, 125), box);
    box.Inflate(-3, -3);
    g.FillRectangle(PaddingColor, box);
    box.Inflate(-_Band, -_Band);
    g.FillRectangle(Color.FromArgb(167, 208, 245), box);
    if (_spacing.Target is not { } target) {
      g.DrawText("Select one", font, _Ink, box, ContentAlignment.MiddleCenter);
      return;
    }
    var padding = _spacing.Read("Padding");
    var content = $"{Math.Max(0, target.Width - padding.Horizontal)} × {Math.Max(0, target.Height - padding.Vertical)}";
    g.DrawText(content, font, _Ink, box, ContentAlignment.MiddleCenter);
    foreach (var property in (ReadOnlySpan<string>)["Margin", "Padding"])
      foreach (var side in DesignSpacing.Sides) {
        var region = this.Region(property, side);
        if (_spacing.Property == property && _spacing.Side == side) {
          region.Inflate(-2, -2);
          g.DrawRectangle(_Ink, region);
        }
        var value = DesignSpacing.At(_spacing.Read(property), side).ToString(CultureInfo.InvariantCulture);
        g.DrawText(side == DockStyle.Top ? $"{property}   {value}" : value, font, _Ink, region, ContentAlignment.MiddleCenter);
      }
  }

  protected override void OnMouseDown(MouseEventArgs e) {
    if (e.Button != MouseButtons.Left)
      return;
    foreach (var property in (ReadOnlySpan<string>)["Margin", "Padding"])
      foreach (var side in DesignSpacing.Sides)
        if (this.Region(property, side).Contains(e.Location)) {
          _spacing.Begin(property, side, e.Location);
          return;
        }
  }

  protected override void OnMouseMove(MouseEventArgs e) => _spacing.Move(e.Location);

  protected override void OnMouseUp(MouseEventArgs e) {
    if (e.Button == MouseButtons.Left && _spacing.IsDragging) {
      _spacing.Move(e.Location);
      _spacing.End();
    }
  }

  protected override void OnKeyDown(KeyEventArgs e) {
    if (e.KeyCode == Keys.Escape) {
      _spacing.Cancel();
      e.Handled = true;
    }
  }
}
