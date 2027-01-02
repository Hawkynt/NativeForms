using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Diagrams;

public partial class DiagramControl {
  /// <inheritdoc/>
  protected override void OnPaint(PaintEventArgs e) {
    ArgumentNullException.ThrowIfNull(e);
    var g = e.Graphics;
    this.EnsureLayout(g);
    this.PaintBackground(e, new(0, 0, this.Width, this.Height));

    var layout = _layout!;
    var theme = this.Theme;
    if (!layout.Title.IsEmpty)
      g.DrawText(this.Title, this.EffectiveTitleFont, Or(this.TitleColor, theme.ControlText), layout.Title, ContentAlignment.MiddleCenter, TextTrimming.Ellipsis);
    if (!layout.Subtitle.IsEmpty)
      g.DrawText(this.Subtitle, this.SubtitleFont ?? this.Font, Or(this.SubtitleColor, theme.DisabledText), layout.Subtitle, ContentAlignment.MiddleCenter, TextTrimming.Ellipsis);

    var plot = layout.Plot;
    if (plot.IsEmpty)
      return;

    if (!this.PlotAreaBackground.IsEmpty)
      g.FillRectangle(this.PlotAreaBackground, plot);

    this.BeginAnimation();
    var view = this.CurrentView(layout);
    this.MoveIntoView(ref view, plot);
    g.PushClip(plot);
    if (layout.Renderer is { UsesSurface: true } renderer)
      this.PaintBy(renderer, g, view, layout);
    else
      layout.Scene.Paint(g, view, theme.Accent, _hovered, _selected);
    g.PopClip();

    if (this.PlotAreaBorderWidth > 0)
      g.DrawRectangle(Or(this.PlotAreaBorderColor, theme.Border), plot, this.Scale(this.PlotAreaBorderWidth));
    this.PaintLegend(g, theme, layout);
    if (this.ShowZoomIndicator)
      this.PaintZoomIndicator(g, theme, plot);
    if (this.Focused && this.ShowFocusCues)
      g.DrawRectangle(theme.Accent, plot, this.Scale(1));
  }

  private static Color Or(Color own, Color standard) => own.IsEmpty ? standard : own;

  private void PaintBy(DiagramRenderer renderer, IGraphics graphics, in DiagramScene.View view, LayoutState layout) {
    var hits = layout.Hits ??= [];
    hits.Clear();
    renderer.Paint(new() {
      Diagram = this,
      Graphics = graphics,
      Scene = layout.Scene,
      Plot = layout.Plot,
      View = view,
      FittedView = this.CurrentView(layout, 1, PointF.Empty),
      Progress = _animation?.Progress ?? 1,
      Selected = _selected,
      Hits = hits,
    });
  }

  private DiagramScene.View CurrentView(LayoutState layout) => this.CurrentView(layout, this.ZoomLevel, _pan);

  private DiagramScene.View CurrentView(LayoutState layout, float zoom, PointF pan) => new() {
    Scale = layout.FitScale * zoom,
    Dpi = this.DpiScale,
    Origin = new(
        layout.Plot.X + pan.X + layout.FitOrigin.X * zoom,
        layout.Plot.Y + pan.Y + layout.FitOrigin.Y * zoom),
    Clip = layout.Plot,
    Shapes = 1,
    Texts = 1,
  };

  private void PaintLegend(IGraphics g, ITheme theme, LayoutState layout) {
    var box = layout.LegendBounds;
    if (box.IsEmpty)
      return;

    if (this.LegendPosition == DiagramLegendPosition.Floating) {
      g.FillRectangle(this.BackColor, box);
      g.DrawRectangle(theme.Border, box);
    }

    var inset = this.Scale(4);
    var swatch = this.Scale(12);
    var x = box.X + inset;
    var y = box.Y + inset;
    g.PushClip(box);
    foreach (var item in layout.Legend) {
      g.FillRoundedRectangle(item.Color, new(x, y + (layout.LegendRow - swatch) / 2, swatch, swatch), this.Scale(2));
      var text = new Rectangle(x + swatch + this.Scale(6), y, Math.Max(0, box.Right - x - swatch - this.Scale(6)), layout.LegendRow);
      g.DrawText(item.Text, this.Font, theme.ControlText, text, ContentAlignment.MiddleLeft, TextTrimming.Ellipsis);
      if (layout.LegendInColumns)
        x += g.MeasureText(item.Text, this.Font).Width + this.Scale(26);
      else
        y += layout.LegendRow;
    }

    g.PopClip();
  }
}
