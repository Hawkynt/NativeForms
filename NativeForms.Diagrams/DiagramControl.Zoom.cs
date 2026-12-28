using System.Drawing;
using System.Globalization;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Diagrams;

public partial class DiagramControl {
  /// <summary>The parts of the zoom indicator.</summary>
  private struct ZoomParts {
    public Rectangle Frame, Minus, Track, Thumb, Plus, Text;
  }

  private PointF _pan;
  private string? _zoomText;
  private float _zoomTextOf;
  private TextBox? _zoomEditor;

  /// <summary>Whether the wheel, the keys and the indicator zoom. Setting <see cref="ZoomLevel"/> works either way.</summary>
  public bool EnableZoom { get; set; } = true;

  /// <summary>How large the picture is drawn; 1 fits it into the plot.</summary>
  public float ZoomLevel {
    get;
    set {
      value = this.Allowed(value);
      if (Math.Abs(field - value) < 0.0001f)
        return;

      field = value;
      this.Invalidate();
      this.OnZoomChanged(EventArgs.Empty);
    }
  } = 1;

  /// <summary>The smallest <see cref="ZoomLevel"/>.</summary>
  public float MinZoom {
    get;
    set {
      field = Math.Max(0.01f, value);
      this.ZoomLevel = this.ZoomLevel;
    }
  } = 0.1f;

  /// <summary>The largest <see cref="ZoomLevel"/>.</summary>
  public float MaxZoom {
    get;
    set {
      field = Math.Max(this.MinZoom, value);
      this.ZoomLevel = this.ZoomLevel;
    }
  } = 10;

  /// <summary>The part of the zoom one step of the wheel adds or takes.</summary>
  public float ZoomStep { get; set => field = Math.Max(0.01f, value); } = 0.1f;

  /// <summary>How far the picture was dragged, in pixels.</summary>
  [ComponentModel.DesignerBrowsable(false)]
  public PointF PanOffset {
    get => _pan;
    set {
      if (_pan == value || !float.IsFinite(value.X) || !float.IsFinite(value.Y))
        return;

      _pan = value;
      this.Invalidate();
    }
  }

  /// <summary>Whether the picture is zoomed or dragged away from where it fits.</summary>
  [ComponentModel.DesignerBrowsable(false)]
  public bool IsUserZoomed => Math.Abs(this.ZoomLevel - 1) > 0.0001f || _pan != PointF.Empty;

  /// <summary>Whether a corner of the plot shows the zoom.</summary>
  public bool ShowZoomIndicator {
    get;
    set {
      if (field == value)
        return;

      field = value;
      this.Invalidate();
    }
  }

  /// <summary>Whether the zoom indicator has a slider and buttons besides the number.</summary>
  public bool ShowZoomSlider {
    get;
    set {
      if (field == value)
        return;

      field = value;
      this.Invalidate();
    }
  } = true;

  /// <summary>The corner the zoom indicator stands in.</summary>
  public DiagramCornerPosition ZoomIndicatorPosition {
    get;
    set {
      if (field == value)
        return;

      field = value;
      this.Invalidate();
    }
  } = DiagramCornerPosition.BottomRight;

  /// <summary>Raised when <see cref="ZoomLevel"/> changed.</summary>
  public event EventHandler? ZoomChanged;

  /// <summary>Raises <see cref="ZoomChanged"/>.</summary>
  protected virtual void OnZoomChanged(EventArgs e) => this.ZoomChanged?.Invoke(this, e);

  /// <summary>Fits the whole picture into the plot again.</summary>
  public void ResetZoom() {
    this.PanOffset = PointF.Empty;
    this.ZoomLevel = 1;
  }

  /// <summary>Fits the whole picture into the plot; the same as <see cref="ResetZoom"/>.</summary>
  public void ZoomToFit() => this.ResetZoom();

  /// <summary>Zooms so that what is at <paramref name="center"/> stays there.</summary>
  /// <param name="zoom">The new <see cref="ZoomLevel"/>.</param>
  /// <param name="center">A point in the control's client area.</param>
  public void ZoomAt(float zoom, PointF center) {
    var plot = this.PlotArea;
    zoom = this.Allowed(zoom);
    var factor = zoom / this.ZoomLevel;
    float x = center.X - plot.X, y = center.Y - plot.Y;
    this.PanOffset = new(x - (x - _pan.X) * factor, y - (y - _pan.Y) * factor);
    this.ZoomLevel = zoom;
  }

  private float Allowed(float zoom) => float.IsFinite(zoom) ? Math.Clamp(zoom, this.MinZoom, Math.Max(this.MinZoom, this.MaxZoom)) : this.ZoomLevel;

  private void ZoomAboutMiddle(float factor) {
    var plot = this.PlotArea;
    this.ZoomAt(this.ZoomLevel * factor, new(plot.X + plot.Width / 2f, plot.Y + plot.Height / 2f));
  }

  #region Indicator

  /// <summary>The number of the indicator, kept until the zoom changes so a repaint builds no string.</summary>
  private string ZoomText {
    get {
      if (_zoomText is null || _zoomTextOf != this.ZoomLevel) {
        _zoomTextOf = this.ZoomLevel;
        _zoomText = Math.Round(this.ZoomLevel * 100).ToString(CultureInfo.CurrentCulture) + "%";
      }

      return _zoomText;
    }
  }

  private ZoomParts LayoutZoomIndicator(Rectangle plot, Size text) {
    int gap = this.Scale(5), button = this.Scale(18), slider = this.Scale(100);
    var height = Math.Max(text.Height, button) + 2 * gap;
    var textWidth = Math.Max(text.Width, this.Scale(38)) + 2 * gap;
    var width = textWidth + 2 * gap + (this.ShowZoomSlider ? slider + 2 * button + 3 * gap : 0);
    var left = this.ZoomIndicatorPosition is DiagramCornerPosition.TopLeft or DiagramCornerPosition.BottomLeft;
    var top = this.ZoomIndicatorPosition is DiagramCornerPosition.TopLeft or DiagramCornerPosition.TopRight;
    var frame = new Rectangle(left ? plot.X + gap : plot.Right - gap - width, top ? plot.Y + gap : plot.Bottom - gap - height, width, height);
    var parts = new ZoomParts { Frame = frame };
    var x = frame.X + gap;
    var middle = frame.Y + height / 2;
    if (this.ShowZoomSlider) {
      parts.Minus = new(x, middle - button / 2, button, button);
      x += button + gap;
      parts.Track = new(x, middle - button / 2, slider, button);
      x += slider + gap;
      parts.Plus = new(x, middle - button / 2, button, button);
      x += button + gap;
      var thumb = this.Scale(8);
      parts.Thumb = new(parts.Track.X + (int)(this.SliderPosition(this.ZoomLevel) * (slider - thumb)), parts.Track.Y, thumb, button);
    }

    parts.Text = new(x, frame.Y + gap, textWidth, height - 2 * gap);
    return parts;
  }

  /// <summary>Where a zoom stands on the slider, 0 to 1; equal steps multiply.</summary>
  private float SliderPosition(float zoom) {
    var span = Math.Log(this.MaxZoom) - Math.Log(this.MinZoom);
    return span <= 0 ? 0 : (float)Math.Clamp((Math.Log(zoom) - Math.Log(this.MinZoom)) / span, 0, 1);
  }

  private void DragSlider(int x) {
    var plot = this.PlotArea;
    var track = this.LayoutZoomIndicator(plot, this.Measure(this.ZoomText, this.Font)).Track;
    var part = Math.Clamp((x - track.X) / (double)Math.Max(1, track.Width), 0, 1);
    var zoom = (float)Math.Exp(Math.Log(this.MinZoom) + part * (Math.Log(this.MaxZoom) - Math.Log(this.MinZoom)));
    this.ZoomAboutMiddle(zoom / this.ZoomLevel);
  }

  private void PaintZoomIndicator(IGraphics g, ITheme theme, Rectangle plot) {
    var parts = this.LayoutZoomIndicator(plot, g.MeasureText(this.ZoomText, this.Font));
    var radius = this.Scale(4);
    g.FillRoundedRectangle(theme.ControlBackground, parts.Frame, radius);
    g.DrawRoundedRectangle(theme.Border, parts.Frame, radius);
    if (this.ShowZoomSlider) {
      this.PaintZoomButton(g, theme, parts.Minus, plus: false);
      this.PaintZoomButton(g, theme, parts.Plus, plus: true);
      var line = this.Scale(4);
      var middle = parts.Track.Y + parts.Track.Height / 2;
      g.FillRoundedRectangle(theme.Border, new(parts.Track.X, middle - line / 2, parts.Track.Width, line), line / 2);
      var one = parts.Track.X + (int)(this.SliderPosition(1) * (parts.Track.Width - parts.Thumb.Width)) + parts.Thumb.Width / 2;
      g.DrawLine(theme.DisabledText, one, middle - line * 2, one, middle + line * 2);
      g.FillRoundedRectangle(theme.Accent, parts.Thumb, this.Scale(3));
    }

    g.DrawText(this.ZoomText, this.Font, theme.ControlText, parts.Text, ContentAlignment.MiddleCenter);
  }

  private void PaintZoomButton(IGraphics g, ITheme theme, Rectangle box, bool plus) {
    g.DrawRoundedRectangle(theme.Border, box, this.Scale(3));
    var arm = this.Scale(4);
    var center = new Point(box.X + box.Width / 2, box.Y + box.Height / 2);
    var width = this.Scale(2);
    g.DrawLine(theme.ControlText, center.X - arm, center.Y, center.X + arm, center.Y, width);
    if (plus)
      g.DrawLine(theme.ControlText, center.X, center.Y - arm, center.X, center.Y + arm, width);
  }

  /// <summary>Handles a press on the indicator; returns whether it was one.</summary>
  private bool PressZoomIndicator(Point at) {
    if (!this.ShowZoomIndicator || !this.EnableZoom)
      return false;

    var parts = this.LayoutZoomIndicator(this.PlotArea, this.Measure(this.ZoomText, this.Font));
    if (!parts.Frame.Contains(at))
      return false;

    if (parts.Minus.Contains(at))
      this.ZoomAboutMiddle(1 / 1.2f);
    else if (parts.Plus.Contains(at))
      this.ZoomAboutMiddle(1.2f);
    else if (parts.Track.Contains(at)) {
      _drag = Drag.Slider;
      this.DragSlider(at.X);
    } else if (parts.Text.Contains(at))
      this.BeginZoomEdit(parts.Text);

    return true;
  }

  private void BeginZoomEdit(Rectangle box) {
    var editor = _zoomEditor;
    if (editor is null) {
      _zoomEditor = editor = new() { Visible = false, TabStop = false };
      editor.KeyDown += this.OnZoomEditorKeyDown;
      editor.LostFocus += this.OnZoomEditorLostFocus;
      this.Controls.Add(editor);
    }

    var height = Math.Max(box.Height, this.Scale(24));
    editor.Bounds = new(box.X, box.Y + (box.Height - height) / 2, box.Width, height);
    editor.Text = this.ZoomText;
    editor.SelectionStart = 0;
    editor.SelectionLength = editor.Text.Length;
    editor.Visible = true;
    editor.Focus();
  }

  private void OnZoomEditorKeyDown(object? sender, KeyEventArgs e) {
    if (e.KeyCode is not (Keys.Enter or Keys.Escape))
      return;

    this.EndZoomEdit(e.KeyCode == Keys.Enter);
    e.Handled = true;
    this.Focus();
  }

  private void OnZoomEditorLostFocus(object? sender, EventArgs e) => this.EndZoomEdit(apply: true);

  private void EndZoomEdit(bool apply) {
    if (_zoomEditor is not { Visible: true } editor)
      return;

    editor.Visible = false;
    var text = editor.Text.AsSpan().Trim().TrimEnd('%').TrimEnd();
    if (apply && float.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out var percent) && percent > 0)
      this.ZoomAboutMiddle(percent / 100 / this.ZoomLevel);
    this.Invalidate();
  }

  #endregion
}
