using System.Drawing;
using Hawkynt.NativeForms.Diagrams.Renderers;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Diagrams;

/// <summary>
/// Draws one <see cref="DiagramType"/>: it reads the diagram's data and describes the picture in a
/// <see cref="DiagramScene"/>. Everything else — zoom, pan, hit testing, tips, selection, animation — works on the scene.
/// </summary>
/// <remarks>
/// A renderer that ignores <see cref="DiagramLayoutContext.Viewport"/> lays its nodes out at their natural size; the
/// control centres the picture and makes it smaller until it fits. One that reads it fills the room there is, and is
/// asked again when the control changes size.
/// </remarks>
public abstract class DiagramRenderer {
  /// <summary>The type this renderer draws.</summary>
  public abstract DiagramType DiagramType { get; }

  /// <summary>Describes the diagram in <see cref="DiagramLayoutContext.Scene"/>.</summary>
  public abstract void Layout(DiagramLayoutContext context);

  /// <summary>Adds what the legend explains; by default the groups of the nodes.</summary>
  public virtual void GetLegendItems(DiagramLayoutContext context, IList<DiagramLegendItem> items) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(items);
    context.AddGroups(items);
  }

  /// <summary>
  /// Whether <see cref="Paint"/> draws onto the surface rather than leaving that to the scene; for the package that
  /// carries GDI+ renderers over.
  /// </summary>
  internal virtual bool UsesSurface => false;

  /// <summary>Whether nothing of the picture is in the scene: the renderer moves it in by itself and says where its elements are.</summary>
  internal virtual bool IgnoresScene => false;

  /// <summary>Draws the picture where <see cref="UsesSurface"/> is on.</summary>
  internal virtual void Paint(DiagramPaint paint) { }
}

/// <summary>What a renderer that draws onto the surface itself works with; all places are those before zoom and pan.</summary>
internal sealed class DiagramPaint {
  internal required DiagramControl Diagram { get; init; }
  internal required IGraphics Graphics { get; init; }
  internal required DiagramScene Scene { get; init; }
  internal required Rectangle Plot { get; init; }

  /// <summary>The scene's place as it is now, and at a zoom of 1.</summary>
  internal required DiagramScene.View View { get; init; }
  internal required DiagramScene.View FittedView { get; init; }

  /// <summary>How far the picture is on its way, 0 to 1.</summary>
  internal required double Progress { get; init; }

  internal required HashSet<DiagramElement>? Selected { get; init; }

  /// <summary>Where the renderer drew elements, first come first hit.</summary>
  internal required List<(DiagramElement Element, RectangleF Box)> Hits { get; init; }

  internal void PaintScene() => this.Scene.Paint(this.Graphics, this.View, this.Diagram.Theme.Accent, this.Diagram.HoveredElement, this.Selected);

  /// <summary>The elements of the scene and where they are.</summary>
  internal IEnumerable<(DiagramElement Element, RectangleF Box)> SceneElements() {
    foreach (var element in this.Scene.Elements())
      if (this.Scene.BoundsOf(element) is { IsEmpty: false } box) {
        var corner = this.FittedView.ToDevice(box.Location);
        yield return (element, new(corner.X, corner.Y, box.Width * this.FittedView.Scale, box.Height * this.FittedView.Scale));
      }
  }
}

/// <summary>The renderer of each <see cref="DiagramType"/>.</summary>
public static class DiagramRenderers {
  private static readonly DiagramRenderer?[] _custom = new DiagramRenderer?[Enum.GetValues<DiagramType>().Length];

  /// <summary>Draws a type with a renderer of the caller's own in every diagram; <see langword="null"/> goes back to the built-in one.</summary>
  public static void Register(DiagramType type, DiagramRenderer? renderer) => _custom[(int)type] = renderer;

  /// <summary>The renderer that draws a type.</summary>
  public static DiagramRenderer Get(DiagramType type) => ((uint)type < (uint)_custom.Length ? _custom[(int)type] : null) ?? BuiltIn(type);

  internal static DiagramRenderer BuiltIn(DiagramType type) => type switch {
    DiagramType.Sankey => SankeyRenderer.Default,
    DiagramType.Chord => ChordRenderer.Default,
    DiagramType.Arc => ArcRenderer.Default,
    DiagramType.Network => NetworkRenderer.Default,
    DiagramType.Tree => TreeRenderer.Default,
    DiagramType.Dendrogram => DendrogramRenderer.Default,
    DiagramType.FlowChart => FlowChartRenderer.Default,
    DiagramType.ClassDiagram => ClassDiagramRenderer.Default,
    DiagramType.SequenceDiagram => SequenceDiagramRenderer.Default,
    DiagramType.StateDiagram => StateDiagramRenderer.Default,
    DiagramType.UseCaseDiagram => UseCaseDiagramRenderer.Default,
    DiagramType.ActivityDiagram => ActivityDiagramRenderer.Default,
    DiagramType.ComponentDiagram => ComponentDiagramRenderer.Default,
    DiagramType.DeploymentDiagram => DeploymentDiagramRenderer.Default,
    DiagramType.ObjectDiagram => ObjectDiagramRenderer.Default,
    DiagramType.PackageDiagram => PackageDiagramRenderer.Default,
    DiagramType.CommunicationDiagram => CommunicationDiagramRenderer.Default,
    DiagramType.TimingDiagram => TimingDiagramRenderer.Default,
    DiagramType.InteractionOverview => InteractionOverviewRenderer.Default,
    DiagramType.EntityRelationship => EntityRelationshipRenderer.Default,
    DiagramType.DataFlow => DataFlowRenderer.Default,
    DiagramType.C4Context => C4ContextRenderer.Default,
    DiagramType.C4Container => C4ContainerRenderer.Default,
    DiagramType.C4Component => C4ComponentRenderer.Default,
    DiagramType.C4Deployment => C4DeploymentRenderer.Default,
    DiagramType.Gitgraph => GitgraphRenderer.Default,
    DiagramType.Requirement => RequirementDiagramRenderer.Default,
    DiagramType.BlockDiagram => BlockDiagramRenderer.Default,
    DiagramType.RackDiagram => RackDiagramRenderer.Default,
    DiagramType.NetworkTopology => NetworkTopologyRenderer.Default,
    DiagramType.PacketDiagram => PacketDiagramRenderer.Default,
    DiagramType.ByteField => ByteFieldRenderer.Default,
    DiagramType.Waveform => WaveformRenderer.Default,
    DiagramType.CirclePacking => CirclePackingRenderer.Default,
    DiagramType.OrgChart => OrgChartRenderer.Default,
    DiagramType.MindMap => MindMapRenderer.Default,
    DiagramType.WBS => WBSRenderer.Default,
    DiagramType.VennDiagram => VennDiagramRenderer.Default,
    DiagramType.Fishbone => FishboneRenderer.Default,
    DiagramType.DecisionTree => DecisionTreeRenderer.Default,
    DiagramType.Matrix => MatrixRenderer.Default,
    DiagramType.SWOT => SWOTRenderer.Default,
    DiagramType.JourneyMap => JourneyMapRenderer.Default,
    DiagramType.BPMN => BPMNRenderer.Default,
    DiagramType.Kanban => KanbanRenderer.Default,
    _ => throw new ArgumentOutOfRangeException(nameof(type)),
  };
}

/// <summary>What a <see cref="DiagramRenderer"/> works with: the data, the scene to fill, fonts, measures and colours.</summary>
public sealed class DiagramLayoutContext {
  private readonly Dictionary<string, int> _groups = new(StringComparer.Ordinal);
  private readonly Dictionary<string, DiagramNode> _nodes = new(StringComparer.Ordinal);
  private readonly ITheme _theme;
  private readonly SizeF _viewport;
  private readonly float _dpi;

  internal DiagramLayoutContext(DiagramControl diagram, DiagramScene scene, SizeF viewport, float dpi) {
    this.Diagram = diagram;
    this.Scene = scene;
    _viewport = viewport;
    _dpi = dpi;
    _theme = diagram.Theme;
    this.Background = diagram.PlotAreaBackground.IsEmpty ? diagram.BackColor : diagram.PlotAreaBackground;
    this.Font = diagram.Font;
    this.BoldFont = this.Font.WithStyle(this.Font.Style | FontStyle.Bold);
    this.SmallFont = new(this.Font.Family, this.Font.SizeInPoints * 0.85f, this.Font.Style);
    foreach (var node in diagram.Nodes) {
      _nodes.TryAdd(node.Id, node);
      if (!string.IsNullOrEmpty(node.Group))
        _groups.TryAdd(node.Group, _groups.Count);
    }
  }

  /// <summary>The diagram.</summary>
  public DiagramControl Diagram { get; }

  /// <summary>What the renderer fills.</summary>
  public DiagramScene Scene { get; }

  /// <summary>The room there is for the picture, in scene units. Reading it ties the layout to the size of the control.</summary>
  public SizeF Viewport {
    get {
      this.UsesViewport = true;
      return _viewport;
    }
  }

  internal bool UsesViewport { get; private set; }

  /// <summary>The font of nodes.</summary>
  public Font Font { get; }

  /// <summary>The font of headings.</summary>
  public Font BoldFont { get; }

  /// <summary>The font of remarks and edge labels.</summary>
  public Font SmallFont { get; }

  /// <summary>What the diagram is drawn on.</summary>
  public Color Background { get; }

  /// <summary>The colour of text.</summary>
  public Color Ink => _theme.ControlText;

  /// <summary>The colour of text that matters less.</summary>
  public Color Muted => _theme.IsHighContrast ? _theme.ControlText : Blend(_theme.ControlText, this.Background, 0.35);

  /// <summary>The colour of edges and other lines.</summary>
  public Color LineColor => _theme.IsHighContrast ? _theme.ControlText : Blend(_theme.ControlText, this.Background, 0.45);

  /// <summary>The colour of frames and guides that stay in the background.</summary>
  public Color FaintColor => _theme.IsHighContrast ? _theme.ControlText : Blend(_theme.ControlText, this.Background, 0.8);

  /// <summary>The size of a text, in scene units.</summary>
  public SizeF Measure(string? text, Font? font = null) {
    if (string.IsNullOrEmpty(text))
      return SizeF.Empty;

    var size = this.Diagram.Measure(text, font ?? this.Font);
    return new(size.Width / _dpi, size.Height / _dpi);
  }

  /// <summary>The colour of the palette at an index; it starts over after the last.</summary>
  public Color Palette(int index) => this.Diagram.PaletteColor(index);

  /// <summary>A light tint of a colour, as the inside of a node with that outline; the background itself in high contrast.</summary>
  public Color Tint(Color color, double strength = 0.18) => _theme.IsHighContrast ? this.Background : Blend(this.Background, color, strength);

  /// <summary>A colour for thin lines: moved towards the text's until it stands out from the background at 3 to 1.</summary>
  public Color Visible(Color color) {
    var background = Luminance(this.Background);
    for (var i = 0; i < 10; ++i) {
      var own = Luminance(color);
      if ((Math.Max(own, background) + 0.05) / (Math.Min(own, background) + 0.05) >= 3)
        break;
      color = Blend(color, this.Ink, 0.15);
    }

    return color;

    static double Luminance(Color c) => 0.2126 * Linear(c.R) + 0.7152 * Linear(c.G) + 0.0722 * Linear(c.B);
    static double Linear(byte part) => Math.Pow(part / 255d, 2.2);
  }

  /// <summary>The outline of an area filled with a colour.</summary>
  public Color Outline(Color color) => this.Visible(Blend(color, this.Ink, 0.3));

  /// <summary>Black or white, whichever reads better on a colour.</summary>
  public static Color ContrastOn(Color color) => 0.299 * color.R + 0.587 * color.G + 0.114 * color.B > 140 ? Color.Black : Color.White;

  /// <summary>A colour between two.</summary>
  public static Color Blend(Color from, Color to, double part)
    => Color.FromArgb(
        (int)(from.A + (to.A - from.A) * part),
        (int)(from.R + (to.R - from.R) * part),
        (int)(from.G + (to.G - from.G) * part),
        (int)(from.B + (to.B - from.B) * part));

  /// <summary>The node of an id: the one in <see cref="DiagramControl.Nodes"/>, else one that stands for an id only edges or links name.</summary>
  public DiagramNode Node(string id) {
    if (_nodes.TryGetValue(id, out var node))
      return node;

    return _nodes[id] = this.Diagram.ImpliedNode(id);
  }

  /// <summary>The nodes of the diagram, then those only edges name, each once.</summary>
  public List<DiagramNode> NodesOf(IEnumerable<DiagramEdge> edges) {
    ArgumentNullException.ThrowIfNull(edges);
    var seen = new HashSet<DiagramNode>();
    var nodes = new List<DiagramNode>();
    foreach (var node in this.Diagram.Nodes)
      if (ReferenceEquals(_nodes[node.Id], node) && seen.Add(node))
        nodes.Add(node);

    foreach (var edge in edges)
      foreach (var id in (ReadOnlySpan<string>)[edge.Source, edge.Target])
        if (id.Length > 0 && seen.Add(this.Node(id)))
          nodes.Add(this.Node(id));

    return nodes;
  }

  /// <summary>The colour that says which group a node belongs to; the first of the palette without one.</summary>
  public Color ColorOf(DiagramNode node) {
    ArgumentNullException.ThrowIfNull(node);
    return node.Color ?? this.Palette(node.Group is { Length: > 0 } group ? _groups.GetValueOrDefault(group) : 0);
  }

  /// <summary>
  /// How a node is filled, outlined and written on: a colour of its own fills it, one that was handed out only
  /// tints it, so text stays in the theme's colour.
  /// </summary>
  public void Inks(Color? own, Color given, out Color fill, out Color stroke, out Color text) {
    if (own is { } color) {
      fill = color;
      stroke = this.Outline(color);
      text = ContrastOn(color);
      return;
    }

    fill = this.Tint(given);
    stroke = this.Visible(given);
    text = this.Ink;
  }

  /// <summary>
  /// How a band that crosses others is filled and outlined: translucent, so what lies below stays readable; in high
  /// contrast the outline alone carries it.
  /// </summary>
  public void Band(Color color, out Color fill, out Color stroke) {
    fill = Color.FromArgb(_theme.IsHighContrast ? 60 : 95, color);
    stroke = _theme.IsHighContrast ? this.Visible(color) : Color.FromArgb(120, color);
  }

  /// <summary>The lines a text takes in a width, broken between words and at its own line breaks.</summary>
  public List<string> Wrap(string text, Font font, float width)
    => TextWrapper.Wrap(text, Math.Max(1, (int)(width * _dpi)), line => this.Diagram.Measure(line, font).Width, breakLongWords: true);

  /// <summary>The size of several lines of text, in scene units.</summary>
  public SizeF Measure(List<string> lines, Font font) {
    ArgumentNullException.ThrowIfNull(lines);
    float width = 0, height = 0;
    foreach (var line in lines) {
      var size = this.Measure(line.Length == 0 ? " " : line, font);
      width = Math.Max(width, size.Width);
      height += size.Height;
    }

    return new(width, height);
  }

  /// <summary>Writes several lines of text, one below the other, in the middle of a box.</summary>
  public void Write(List<string> lines, Font font, Color color, RectangleF box, ContentAlignment alignment = ContentAlignment.MiddleCenter, bool underlined = false) {
    ArgumentNullException.ThrowIfNull(lines);
    if (lines.Count == 0)
      return;

    var height = this.Measure(lines, font).Height;
    var line = height / lines.Count;
    var top = box.Y + (box.Height - height) / 2;
    for (var i = 0; i < lines.Count; ++i) {
      var row = new RectangleF(box.X, top + i * line, box.Width, line);
      this.Scene.Text(lines[i], font, color, row, alignment);
      if (underlined)
        this.Underline(lines[i], font, color, row);
    }
  }

  /// <summary>Draws a line below a text in the middle of a box; not every backend does that by the font.</summary>
  internal void Underline(string text, Font font, Color color, RectangleF box, bool atLeft = false) {
    var size = this.Measure(text, font);
    var width = Math.Min(size.Width, box.Width);
    var left = atLeft ? box.X : box.X + (box.Width - width) / 2;
    var y = box.Y + (box.Height + size.Height) / 2 - 1.5f;
    this.Scene.Line(new(left, y), new(left + width, y), color);
  }

  /// <summary>
  /// The place of a node that asks for one: its position is a percentage of the plot, along which the box moves from
  /// one edge to the other, so it always stays inside.
  /// </summary>
  public PointF Place(PointF percent, SizeF box) {
    var plot = this.Viewport;
    return new(
        Math.Clamp(percent.X, 0, 100) / 100 * Math.Max(0, plot.Width - box.Width),
        Math.Clamp(percent.Y, 0, 100) / 100 * Math.Max(0, plot.Height - box.Height));
  }

  #region Edges

  private readonly List<RectangleF> _occupied = [];
  private readonly List<PointF[]> _crossings = [];
  private double _heaviest = double.NaN;

  /// <summary>The width an edge is drawn at: 1.5 where all weigh the same, else 1 to 5 by weight.</summary>
  public float WidthOf(DiagramEdge edge) {
    ArgumentNullException.ThrowIfNull(edge);
    if (double.IsNaN(_heaviest)) {
      double least = double.MaxValue, most = 0;
      foreach (var other in this.Diagram.Edges) {
        least = Math.Min(least, other.Weight);
        most = Math.Max(most, other.Weight);
      }

      _heaviest = most > least ? most : 0;
    }

    return _heaviest > 0 ? 1 + (float)(4 * Math.Clamp(edge.Weight / _heaviest, 0, 1)) : 1.5f;
  }

  /// <summary>
  /// Writes the name of a node that stands outside its shape, on a patch that lets edges behind it show only faintly.
  /// </summary>
  public void Name(string text, RectangleF box) {
    this.Scene.Rectangle(box, Color.FromArgb(205, this.Background));
    this.Scene.Text(text, this.Font, this.Ink, box);
  }

  /// <summary>Keeps the labels of edges off a box.</summary>
  public void Occupy(RectangleF box) => _occupied.Add(box);

  /// <summary>Keeps the labels of other edges off a route where there is room beside it.</summary>
  public void Cross(PointF[] route) {
    ArgumentNullException.ThrowIfNull(route);
    if (route.Length > 1)
      _crossings.Add(route);
  }

  /// <summary>
  /// Writes on an edge, at the first place along its route or beside it that no node and no other label takes, on a
  /// patch of the background. Call it after everything it must not cover was given to <see cref="Occupy"/>
  /// and <see cref="Cross"/>.
  /// </summary>
  public void LabelEdge(DiagramElement? edge, string? text, PointF[] route) {
    ArgumentNullException.ThrowIfNull(route);
    if (string.IsNullOrEmpty(text) || route.Length < 2)
      return;

    var size = this.Measure(text, this.SmallFont);
    size.Width += 6;
    var best = RectangleF.Empty;
    var bestCovered = float.MaxValue;
    // On the line first; where another text or line is in the way everywhere, beside it.
    foreach (var (aside, down) in (ReadOnlySpan<(float, float)>)[(0, 0), (1, 0), (-1, 0), (0, -1), (0, 1)]) {
      foreach (var part in (ReadOnlySpan<float>)[0.5f, 0.4f, 0.6f, 0.3f, 0.7f, 0.2f, 0.8f]) {
        var at = Along(route, part);
        var box = new RectangleF(at.X - size.Width / 2 + aside * (size.Width / 2 + 3), at.Y - size.Height / 2 + down * (size.Height / 2 + 3), size.Width, size.Height);
        var covered = this.Covered(box, route);
        if ((aside != 0 || down != 0) && Touches(route, box))
          covered += 60;
        if (covered >= bestCovered)
          continue;

        best = box;
        bestCovered = covered;
        if (covered <= 0)
          break;
      }

      if (bestCovered <= 0)
        break;
    }

    this.Occupy(best);
    this.Scene.Element = edge;
    this.Scene.Rectangle(best, this.Background);
    this.Scene.Text(text, this.SmallFont, this.Muted, best);
    this.Scene.Element = null;
  }

  /// <summary>
  /// Writes beside one end of a route, for instance how many take part there: on the side where less is in the way,
  /// clear of a head of <paramref name="head"/>.
  /// </summary>
  public void LabelEnd(DiagramElement? edge, string? text, PointF[] route, bool atStart, float head = 0) {
    ArgumentNullException.ThrowIfNull(route);
    if (string.IsNullOrEmpty(text) || route.Length < 2)
      return;

    var tip = atStart ? route[0] : route[^1];
    var next = atStart ? route[1] : route[^2];
    var size = this.Measure(text, this.SmallFont);
    float dx = next.X - tip.X, dy = next.Y - tip.Y;
    RectangleF one, other;
    if (Math.Abs(dy) >= Math.Abs(dx)) {
      var y = dy > 0 ? tip.Y + 3 : tip.Y - 3 - size.Height;
      var clear = 4 + head * 0.45f + Math.Abs(dx / Math.Max(1, Math.Abs(dy))) * size.Height;
      one = new(tip.X + clear, y, size.Width, size.Height);
      other = new(tip.X - clear - size.Width, y, size.Width, size.Height);
    } else {
      var x = dx > 0 ? tip.X + 4 : tip.X - 4 - size.Width;
      var clear = 2 + head * 0.45f + Math.Abs(dy / Math.Max(1, Math.Abs(dx))) * size.Width;
      one = new(x, tip.Y - clear - size.Height, size.Width, size.Height);
      other = new(x, tip.Y + clear, size.Width, size.Height);
    }

    var box = this.Covered(other, route) < this.Covered(one, route) ? other : one;
    this.Occupy(box);
    this.Scene.Element = edge;
    this.Scene.Text(text, this.SmallFont, this.Muted, box);
    this.Scene.Element = null;
  }

  /// <summary>
  /// Writes beside a mark, on the first side where no mark and no other text is in the way, inside an area. Give the
  /// marks to <see cref="Occupy"/> first.
  /// </summary>
  public void LabelBeside(string? text, Font font, Color color, RectangleF mark, RectangleF within) {
    if (string.IsNullOrEmpty(text))
      return;

    const float gap = 4;
    var size = this.Measure(text, font);
    float x = mark.X + (mark.Width - size.Width) / 2, y = mark.Y + (mark.Height - size.Height) / 2;
    var best = RectangleF.Empty;
    var bestCovered = float.MaxValue;
    foreach (var (left, top) in (ReadOnlySpan<(float, float)>)[
               (mark.Right + gap, y), (mark.X - gap - size.Width, y), (x, mark.Bottom + 1), (x, mark.Y - 1 - size.Height),
               (mark.Right, mark.Bottom), (mark.Right, mark.Y - size.Height), (mark.X - size.Width, mark.Bottom), (mark.X - size.Width, mark.Y - size.Height),
             ]) {
      var box = new RectangleF(left, top, size.Width, size.Height);
      var inside = RectangleF.Intersect(box, within);
      var covered = this.Covered(box, []) + size.Width * size.Height - Math.Max(0, inside.Width) * Math.Max(0, inside.Height);
      if (covered >= bestCovered - 0.01f)
        continue;

      best = box;
      bestCovered = covered;
      if (covered <= 0.01f)
        break;
    }

    this.Occupy(best);
    this.Scene.Text(text, font, color, best);
  }

  /// <summary>How much of a box is taken by what must stay readable.</summary>
  private float Covered(RectangleF box, PointF[] route) {
    var covered = 0f;
    foreach (var other in _occupied) {
      var common = RectangleF.Intersect(box, other);
      covered += Math.Max(0, common.Width) * Math.Max(0, common.Height);
    }

    foreach (var other in _crossings)
      if (!ReferenceEquals(other, route) && Touches(other, box))
        covered += 60;
    return covered;
  }

  private static bool Touches(PointF[] route, RectangleF box) {
    for (var i = 1; i < route.Length; ++i) {
      PointF a = route[i - 1], b = route[i];
      // Clips the segment against the box, one pair of sides at a time.
      float from = 0, to = 1;
      if (Clip(a.X, b.X - a.X, box.Left, box.Right, ref from, ref to) && Clip(a.Y, b.Y - a.Y, box.Top, box.Bottom, ref from, ref to))
        return true;
    }

    return false;

    static bool Clip(float start, float way, float low, float high, ref float from, ref float to) {
      if (Math.Abs(way) < 1e-6f)
        return start > low && start < high;

      float enter = (low - start) / way, leave = (high - start) / way;
      from = Math.Max(from, Math.Min(enter, leave));
      to = Math.Min(to, Math.Max(enter, leave));
      return from < to;
    }
  }

  /// <summary>The point at a part of a route's length, 0 to 1.</summary>
  public static PointF Along(ReadOnlySpan<PointF> route, float part) {
    if (route.IsEmpty)
      return PointF.Empty;

    var length = 0f;
    for (var i = 1; i < route.Length; ++i)
      length += DiagramScene.Distance(route[i - 1], route[i]);

    var left = length * part;
    for (var i = 1; i < route.Length; ++i) {
      var step = DiagramScene.Distance(route[i - 1], route[i]);
      if (left <= step && step > 0) {
        var t = left / step;
        return new(route[i - 1].X + (route[i].X - route[i - 1].X) * t, route[i - 1].Y + (route[i].Y - route[i - 1].Y) * t);
      }

      left -= step;
    }

    return route[^1];
  }

  #endregion

  internal void AddGroups(IList<DiagramLegendItem> items) {
    foreach (var (name, index) in _groups)
      items.Add(new(name, this.Palette(index)));
  }
}
