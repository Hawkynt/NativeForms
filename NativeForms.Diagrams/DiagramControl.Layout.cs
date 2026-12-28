using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Diagrams;

public partial class DiagramControl {
  /// <summary>What a layout pass leaves behind; an unshown diagram has none.</summary>
  private sealed class LayoutState {
    public readonly DiagramScene Scene = new();
    public readonly List<DiagramLegendItem> Legend = [];
    public Rectangle Title, Subtitle, LegendBounds, Plot;
    public int LegendRow;
    public bool LegendInColumns;
    public Size Size;
    public ITheme? Theme;
    public bool UsesViewport;
    public DiagramRenderer? Renderer;

    /// <summary>What a renderer that draws by itself said about where its elements are; none without one.</summary>
    public List<(DiagramElement Element, RectangleF Box)>? Hits;

    /// <summary>Scene units to device pixels before zoom, and where the scene's origin stands then, from the plot's corner.</summary>
    public float FitScale = 1;
    public PointF FitOrigin;
  }

  /// <summary>The room kept between the plot's frame and the picture, in units.</summary>
  private const float _PlotPadding = 8;

  private LayoutState? _layout;
  private IGraphics? _measuring;
  private bool _layoutValid;
  private bool _inLayout;

  /// <summary>Lays the diagram out now if the data, size or theme changed since the last pass.</summary>
  public void UpdateLayout() => this.EnsureLayout(null);

  internal DiagramScene Scene {
    get {
      this.EnsureLayout(null);
      return _layout!.Scene;
    }
  }

  /// <summary>The part of the control the picture is drawn in.</summary>
  [ComponentModel.DesignerBrowsable(false)]
  public Rectangle PlotArea {
    get {
      this.EnsureLayout(null);
      return _layout!.Plot;
    }
  }

  private void EnsureLayout(IGraphics? graphics) {
    var layout = _layout ??= new();
    var size = new Size(this.Width, this.Height);
    if (_layoutValid && size == layout.Size && ReferenceEquals(layout.Theme, this.Theme))
      return;

    if (_inLayout)
      return;

    _inLayout = true;
    _measuring = graphics;
    try {
      this.ComputeLayout(layout, size, !_layoutValid || !ReferenceEquals(layout.Theme, this.Theme));
    } finally {
      _measuring = null;
      _inLayout = false;
    }

    _layoutValid = true;
    layout.Size = size;
    layout.Theme = this.Theme;
  }

  /// <summary>Measures text with the surface at hand: the paint's graphics, the backend, or an estimate while unrealized.</summary>
  internal Size Measure(string text, Font font) {
    if (text.Length == 0)
      return Size.Empty;

    if (_measuring is { } graphics)
      return graphics.MeasureText(text, font);

    if (this.Backend is { } backend)
      return backend.MeasureText(text, font);

    var em = (int)Math.Ceiling(font.SizeInPoints * 96 / 72);
    return new(text.Length * Math.Max(1, em * 3 / 5), em + 4);
  }

  private float DpiScale => (float)(this.Backend?.GetDpiScale() ?? 1);

  private int Scale(int logical) => logical <= 0 ? logical : Math.Max(1, (int)Math.Round(logical * this.DpiScale));

  private Font EffectiveTitleFont => this.TitleFont ?? new(this.Font.Family, this.Font.SizeInPoints * 1.4f, FontStyle.Bold);

  private void ComputeLayout(LayoutState layout, Size size, bool changed) {
    var bounds = Rectangle.Inflate(new(Point.Empty, size), -this.Scale(this.DiagramPadding), -this.Scale(this.DiagramPadding));
    layout.Title = this.Heading(this.Title, this.EffectiveTitleFont, ref bounds);
    layout.Subtitle = this.Heading(this.Subtitle, this.SubtitleFont ?? this.Font, ref bounds);

    var renderer = this.CustomRenderer ?? DiagramRenderers.Get(this.DiagramType);
    layout.Renderer = renderer;
    if (!renderer.UsesSurface)
      layout.Hits = null;
    if (changed) {
      layout.Legend.Clear();
      if (this.ShowLegend && this.LegendPosition != DiagramLegendPosition.None)
        renderer.GetLegendItems(new(this, layout.Scene, SizeF.Empty, this.DpiScale), layout.Legend);
    }

    this.LayoutLegend(layout, ref bounds);
    var resized = bounds.Size != layout.Plot.Size;
    layout.Plot = bounds.Width > 0 && bounds.Height > 0 ? bounds : Rectangle.Empty;
    if (layout.Plot.IsEmpty) {
      layout.Scene.Reset();
      layout.UsesViewport = true;
      return;
    }

    var dpi = this.DpiScale;
    var viewport = new SizeF(Math.Max(1, bounds.Width / dpi - 2 * _PlotPadding), Math.Max(1, bounds.Height / dpi - 2 * _PlotPadding));
    if (changed || resized && layout.UsesViewport) {
      layout.Scene.Reset();
      var context = new DiagramLayoutContext(this, layout.Scene, viewport, dpi);
      renderer.Layout(context);
      layout.UsesViewport = context.UsesViewport;
    }

    Fit(layout, viewport, dpi);
  }

  /// <summary>
  /// Places the scene in the plot: one that was laid out into the viewport stays where it is, one of natural size is
  /// centred, and either is made smaller when it needs more room than there is.
  /// </summary>
  private static void Fit(LayoutState layout, SizeF viewport, float dpi) {
    var content = layout.Scene.Bounds;
    var inside = content.X > -1 && content.Y > -1 && content.Right < viewport.Width + 1 && content.Bottom < viewport.Height + 1;
    if (content.IsEmpty || layout.UsesViewport && inside) {
      layout.FitScale = dpi;
      layout.FitOrigin = new(_PlotPadding * dpi, _PlotPadding * dpi);
      return;
    }

    var fit = Math.Min(1, Math.Min(viewport.Width / Math.Max(1, content.Width), viewport.Height / Math.Max(1, content.Height)));
    layout.FitScale = fit * dpi;
    layout.FitOrigin = new(
        (_PlotPadding + (viewport.Width - content.Width * fit) / 2 - content.X * fit) * dpi,
        (_PlotPadding + (viewport.Height - content.Height * fit) / 2 - content.Y * fit) * dpi);
  }

  private Rectangle Heading(string text, Font font, ref Rectangle bounds) {
    if (text.Length == 0)
      return Rectangle.Empty;

    var height = this.Measure(text, font).Height;
    var heading = new Rectangle(bounds.X, bounds.Y, bounds.Width, height);
    var used = Math.Min(bounds.Height, height + this.Scale(4));
    bounds = new(bounds.X, bounds.Y + used, bounds.Width, bounds.Height - used);
    return heading;
  }

  private void LayoutLegend(LayoutState layout, ref Rectangle bounds) {
    layout.LegendBounds = Rectangle.Empty;
    if (layout.Legend.Count == 0)
      return;

    var width = 0;
    var row = 0;
    var total = 0;
    foreach (var item in layout.Legend) {
      var measured = this.Measure(item.Text, this.Font);
      var needed = measured.Width + this.Scale(26);
      width = Math.Max(width, needed);
      total += needed;
      row = Math.Max(row, measured.Height + this.Scale(4));
    }

    layout.LegendRow = row;
    var position = this.LegendPosition;
    layout.LegendInColumns = position is DiagramLegendPosition.Top or DiagramLegendPosition.Bottom;
    var gap = this.Scale(8);
    if (layout.LegendInColumns) {
      var line = new Size(Math.Min(bounds.Width, total + gap), row + gap);
      layout.LegendBounds = new(new(bounds.X + (bounds.Width - line.Width) / 2, position == DiagramLegendPosition.Top ? bounds.Y : bounds.Bottom - line.Height), line);
      bounds = new(bounds.X, position == DiagramLegendPosition.Top ? bounds.Y + line.Height + gap : bounds.Y, bounds.Width, bounds.Height - line.Height - gap);
      return;
    }

    var box = new Size(Math.Min(width + gap, bounds.Width / 2), Math.Min(bounds.Height, row * layout.Legend.Count + gap));
    var left = position is DiagramLegendPosition.Left or DiagramLegendPosition.TopLeft or DiagramLegendPosition.BottomLeft;
    var below = position is DiagramLegendPosition.BottomLeft or DiagramLegendPosition.BottomRight;
    if (position == DiagramLegendPosition.Floating) {
      layout.LegendBounds = new(new(bounds.Right - box.Width - gap, bounds.Y + gap), box);
      return;
    }

    layout.LegendBounds = new(new(left ? bounds.X : bounds.Right - box.Width, below ? bounds.Bottom - box.Height : bounds.Y), box);
    bounds = new(left ? bounds.X + box.Width + gap : bounds.X, bounds.Y, bounds.Width - box.Width - gap, bounds.Height);
  }
}
