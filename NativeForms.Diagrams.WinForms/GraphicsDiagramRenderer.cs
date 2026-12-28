using System.Drawing;
using System.Runtime.CompilerServices;
using Graphics = Hawkynt.NativeForms.WinForms.Drawing.Graphics;

namespace Hawkynt.NativeForms.Diagrams.WinForms;

/// <summary>
/// The base of a diagram renderer that paints with GDI+ (<see cref="Graphics"/>): what
/// <c>System.Windows.Forms.Charting.Diagrams.DiagramRenderer</c> is to its <c>DiagramControl</c>. The control draws
/// titles, legend and zoom indicator; <see cref="Render"/> draws the picture into the plot, under the control's zoom and
/// pan. Set an instance as <see cref="DiagramControl.CustomRenderer"/>, or register it for a type with
/// <see cref="DiagramRenderers.Register"/>.
/// </summary>
/// <remarks>For a new renderer derive from <see cref="DiagramRenderer"/>: it lays out once and repaints without allocating.</remarks>
public abstract partial class GraphicsDiagramRenderer : DiagramRenderer {
  private DiagramRenderer? _inner;
  private WeakReference<DiagramControl>? _drawn;

  /// <summary>What stands for the application's own objects in the last paint of each diagram, so that the one under the pointer stays the same.</summary>
  private ConditionalWeakTable<DiagramControl, Dictionary<object, DiagramArea>>? _areas;

  /// <summary>A renderer that draws by itself.</summary>
  protected GraphicsDiagramRenderer() { }

  /// <summary>One of the original's, drawn by the toolkit's of the type.</summary>
  private protected GraphicsDiagramRenderer(DiagramType type) => _inner = DiagramRenderers.BuiltIn(type);

  /// <summary>The toolkit's renderer that draws, for one of the original's whose settings it knows.</summary>
  private protected DiagramRenderer Inner {
    get => _inner!;
    set {
      _inner = value;
      this.Changed();
    }
  }

  /// <summary>A setting changed: the diagram drawn last shows it.</summary>
  private protected void Changed() {
    if (_drawn?.TryGetTarget(out var diagram) == true)
      diagram.ModelChanged();
  }

  /// <summary>The renderer registered for a type, or one that stands for the toolkit's own: what the original's <c>GetRenderer</c> returns.</summary>
  public static GraphicsDiagramRenderer Registered(DiagramType type) => DiagramRenderers.Get(type) as GraphicsDiagramRenderer ?? new RegisteredRenderer(type);

  private sealed class RegisteredRenderer(DiagramType type) : BuiltInDiagramRenderer(type);

  /// <summary>Draws the picture.</summary>
  public abstract void Render(GraphicsDiagramRenderContext context);

  /// <summary>What the legend explains; nothing, unless overridden.</summary>
  public virtual IList<GraphicsDiagramLegendItem> GetLegendItems(DiagramControl diagram) => [];

  /// <summary>What lies at a point, for code that asks the renderer; the control goes by <see cref="GraphicsDiagramRenderContext.RegisterHitTestRect"/>.</summary>
  public virtual GraphicsDiagramHitTestResult? HitTest(GraphicsDiagramRenderContext context, PointF point) => null;

  internal sealed override bool UsesSurface => true;

  internal sealed override bool IgnoresScene => _inner is null;

  /// <inheritdoc/>
  public sealed override void Layout(DiagramLayoutContext context) {
    ArgumentNullException.ThrowIfNull(context);
    if (_inner is null)
      return;

    if (!(_drawn?.TryGetTarget(out var last) == true && ReferenceEquals(last, context.Diagram)))
      _drawn = new(context.Diagram);
    _inner.Layout(context);
  }

  /// <inheritdoc/>
  public sealed override void GetLegendItems(DiagramLayoutContext context, IList<DiagramLegendItem> items) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(items);
    var own = this.GetLegendItems(context.Diagram);
    foreach (var item in own)
      items.Add(new(item.Text ?? string.Empty, item.Color));
    if (own.Count == 0)
      _inner?.GetLegendItems(context, items);
  }

  /// <summary>Draws the toolkit's picture and says where its elements are.</summary>
  private protected static void PaintBuiltIn(GraphicsDiagramRenderContext context) {
    ArgumentNullException.ThrowIfNull(context);
    context.Paint.PaintScene();
    foreach (var (element, box) in context.Paint.SceneElements())
      context.HitTestRects[element] = box;
  }

  internal sealed override void Paint(DiagramPaint paint) {
    var diagram = paint.Diagram;
    var plot = paint.Plot;
    using var graphics = new Graphics(paint.Graphics);
    if (diagram.IsUserZoomed) {
      graphics.TranslateTransform(plot.X + diagram.PanOffset.X, plot.Y + diagram.PanOffset.Y);
      graphics.ScaleTransform(diagram.ZoomLevel, diagram.ZoomLevel);
      graphics.TranslateTransform(-plot.X, -plot.Y);
    }

    var context = new GraphicsDiagramRenderContext {
      Paint = paint,
      Graphics = graphics,
      Diagram = diagram,
      TotalBounds = new(0, 0, diagram.Width, diagram.Height),
      PlotArea = plot,
      HighlightedNodeId = (diagram.HoveredElement as DiagramNode)?.Id,
      HighlightedEdge = diagram.HoveredElement as DiagramEdge,
      AnimationProgress = 1 - Math.Pow(1 - paint.Progress, 3),
    };
    this.Render(context);

    // The scene knows the shape of its own elements better than their boxes do.
    var known = _inner is null ? null : new Dictionary<object, RectangleF>();
    if (known is not null)
      foreach (var (element, box) in paint.SceneElements())
        known[element] = box;
    Dictionary<object, DiagramArea>? last = null, areas = null;
    _areas?.TryGetValue(diagram, out last);
    foreach (var (key, box) in context.HitTestRects)
      if (key is not DiagramElement element) {
        var area = last?.GetValueOrDefault(key) ?? new DiagramArea { Tag = key };
        (areas ??= [])[key] = area;
        paint.Hits.Add((area, box));
      } else if (!(known?.TryGetValue(key, out var scene) == true && scene == box))
        paint.Hits.Add((element, box));

    if (areas is not null)
      (_areas ??= []).AddOrUpdate(diagram, areas);
    else if (last is not null)
      _areas!.Remove(diagram);
  }
}

/// <summary>
/// A renderer the original ships, drawn by the toolkit's renderer of the same type: so that code that makes one, or
/// derives from one to draw over it, keeps working. An override of <see cref="Render"/> calls the base first, then
/// draws on top.
/// </summary>
public abstract class BuiltInDiagramRenderer : GraphicsDiagramRenderer {
  private readonly DiagramType _type;

  private protected BuiltInDiagramRenderer(DiagramType type) : base(type) => _type = type;

  /// <inheritdoc/>
  public override DiagramType DiagramType => _type;

  /// <inheritdoc/>
  public override void Render(GraphicsDiagramRenderContext context) => PaintBuiltIn(context);
}
