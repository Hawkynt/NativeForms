using System.Drawing;
using Hawkynt.NativeForms.Charting;
using Hawkynt.NativeForms.ComponentModel;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Diagrams;

/// <summary>
/// An owner-drawn diagram: Sankey, chord, arc, network, tree, dendrogram and flow chart, the diagrams of UML, entity
/// relationship and data flow, laid out on its own from the data it is given and drawn in the colours of the theme. The reader zooms with the wheel, drags the picture around,
/// and points at what is in it.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="DiagramType"/> decides how the data is drawn and which collections it is read from. The
/// <see cref="DiagramRenderer"/> of the type describes the picture once per change of data, size or theme; zooming,
/// panning, hovering and a repaint only replay it and allocate nothing.
/// </para>
/// <para>
/// A diagram is a picture of its data. For a graph the user edits — moving nodes, drawing edges between ports — use
/// <see cref="GraphView"/>.
/// </para>
/// </remarks>
[DesignerCategory("Data and visualization")]
public partial class DiagramControl : OwnerDrawnControl {
  /// <summary>The settings few diagrams change, so that the others do not carry them.</summary>
  private sealed class Appearance {
    public Color TitleColor, SubtitleColor, PlotAreaBackground, PlotAreaBorderColor;
    public Font? TitleFont, SubtitleFont;
  }

  private static readonly Appearance _standard = new();
  private Appearance? _appearance;
  private DiagramData? _data;
  private Color[]? _themeColors;
  private ITheme? _themeColorsOf;

  /// <summary>Creates an empty diagram.</summary>
  public DiagramControl() => this.Size = new(500, 400);

  private DiagramData Data => _data ??= new(this);

  /// <summary>The nodes of network, arc, flow chart, state, activity, communication and interaction overview diagrams, and those of Sankey and chord diagrams that need more than an id.</summary>
  public DiagramCollection<DiagramNode> Nodes => this.Data.Nodes;

  /// <summary>The connections between <see cref="Nodes"/>. An id no node has stands for a node of that name.</summary>
  public DiagramCollection<DiagramEdge> Edges => this.Data.Edges;

  /// <summary>The quantities of Sankey and chord diagrams.</summary>
  public DiagramCollection<DiagramSankeyLink> SankeyLinks => this.Data.SankeyLinks;

  /// <summary>The nodes of trees and other hierarchies.</summary>
  public DiagramCollection<DiagramHierarchyNode> HierarchyNodes => this.Data.HierarchyNodes;

  /// <summary>The classes of a class diagram, or the objects of an object diagram.</summary>
  public DiagramCollection<DiagramClassNode> ClassNodes => this.Data.ClassNodes;

  /// <summary>What connects <see cref="ClassNodes"/>.</summary>
  public DiagramCollection<DiagramClassRelation> ClassRelations => this.Data.ClassRelations;

  /// <summary>Who takes part in a sequence diagram, and rows of a timing diagram.</summary>
  public DiagramCollection<DiagramLifeline> Lifelines => this.Data.Lifelines;

  /// <summary>What <see cref="Lifelines"/> send each other.</summary>
  public DiagramCollection<DiagramMessage> Messages => this.Data.Messages;

  /// <summary>When <see cref="Lifelines"/> are busy.</summary>
  public DiagramCollection<DiagramActivation> Activations => this.Data.Activations;

  /// <summary>Who uses the <see cref="UseCases"/>.</summary>
  public DiagramCollection<DiagramActor> Actors => this.Data.Actors;

  /// <summary>What a system does for its <see cref="Actors"/>.</summary>
  public DiagramCollection<DiagramUseCase> UseCases => this.Data.UseCases;

  /// <summary>The lanes of an activity diagram.</summary>
  public DiagramCollection<DiagramSwimlane> Swimlanes => this.Data.Swimlanes;

  /// <summary>The parts of a component diagram, and the artifacts of a deployment.</summary>
  public DiagramCollection<DiagramComponent> Components => this.Data.Components;

  /// <summary>The machines and runtimes of a deployment diagram.</summary>
  public DiagramCollection<DiagramDeploymentNode> DeploymentNodes => this.Data.DeploymentNodes;

  /// <summary>The packages of a package diagram.</summary>
  public DiagramCollection<DiagramPackage> Packages => this.Data.Packages;

  /// <summary>The signals of a timing diagram or waveform.</summary>
  public DiagramCollection<DiagramSignal> Signals => this.Data.Signals;

  /// <summary>The tables of an entity relationship diagram.</summary>
  public DiagramCollection<DiagramEntity> Entities => this.Data.Entities;

  /// <summary>What connects <see cref="Entities"/>.</summary>
  public DiagramCollection<DiagramRelationship> Relationships => this.Data.Relationships;

  /// <summary>The processes, stores and outsiders of a data flow diagram.</summary>
  public DiagramCollection<DiagramDataFlowElement> DataFlowElements => this.Data.DataFlowElements;

  /// <summary>The commits of a Git graph, oldest first.</summary>
  public DiagramCollection<DiagramGitCommit> GitCommits => this.Data.GitCommits;

  /// <summary>The branches of a Git graph, for their order and colours.</summary>
  public DiagramCollection<DiagramGitBranch> GitBranches => this.Data.GitBranches;

  /// <summary>What a requirement diagram asks for.</summary>
  public DiagramCollection<DiagramRequirement> Requirements => this.Data.Requirements;

  /// <summary>What connects <see cref="Requirements"/> with each other and with what meets them.</summary>
  public DiagramCollection<DiagramRequirementRelation> RequirementRelations => this.Data.RequirementRelations;

  /// <summary>The racks of a rack diagram.</summary>
  public DiagramCollection<DiagramRack> Racks => this.Data.Racks;

  /// <summary>What stands in the <see cref="Racks"/>.</summary>
  public DiagramCollection<DiagramRackDevice> RackDevices => this.Data.RackDevices;

  /// <summary>The fields of a packet, one after the other.</summary>
  public DiagramCollection<DiagramPacketField> PacketFields => this.Data.PacketFields;

  /// <summary>The fields of a register by their bits.</summary>
  public DiagramCollection<DiagramByteField> ByteFields => this.Data.ByteFields;

  /// <summary>The sets of a Venn diagram.</summary>
  public DiagramCollection<DiagramSet> Sets => this.Data.Sets;

  /// <summary>What the <see cref="Sets"/> have in common.</summary>
  public DiagramCollection<DiagramSetIntersection> SetIntersections => this.Data.SetIntersections;

  /// <summary>The headings and axes of a matrix or SWOT diagram; the first one counts.</summary>
  public DiagramCollection<DiagramQuadrant> Quadrants => this.Data.Quadrants;

  /// <summary>The items of a matrix or SWOT diagram.</summary>
  public DiagramCollection<DiagramMatrixItem> MatrixItems => this.Data.MatrixItems;

  /// <summary>The stages of a journey map.</summary>
  public DiagramCollection<DiagramJourneyStage> JourneyStages => this.Data.JourneyStages;

  /// <summary>The tasks, events, gateways, pools and lanes of a process.</summary>
  public DiagramCollection<DiagramBPMNElement> BPMNElements => this.Data.BPMNElements;

  /// <summary>The columns of a board.</summary>
  public DiagramCollection<DiagramKanbanColumn> KanbanColumns => this.Data.KanbanColumns;

  /// <summary>The cards on the <see cref="KanbanColumns"/>.</summary>
  public DiagramCollection<DiagramKanbanCard> KanbanCards => this.Data.KanbanCards;

  /// <summary>How the data is drawn.</summary>
  public DiagramType DiagramType {
    get;
    set {
      if (field == value)
        return;

      if (!Enum.IsDefined(value))
        throw new ArgumentOutOfRangeException(nameof(value));

      field = value;
      this.ModelChanged();
      this.Animate();
    }
  } = DiagramType.Network;

  /// <summary>Draws this diagram in place of the renderer of <see cref="DiagramType"/>.</summary>
  [DesignerBrowsable(false)]
  public DiagramRenderer? CustomRenderer {
    get;
    set {
      field = value;
      this.ModelChanged();
    }
  }

  /// <summary>A heading above the plot; empty shows none.</summary>
  public string Title {
    get;
    set {
      value ??= string.Empty;
      if (string.Equals(field, value, StringComparison.Ordinal))
        return;

      field = value;
      this.ModelChanged();
    }
  } = string.Empty;

  /// <summary>A second, smaller line under <see cref="Title"/>; empty shows none.</summary>
  public string Subtitle {
    get;
    set {
      value ??= string.Empty;
      if (string.Equals(field, value, StringComparison.Ordinal))
        return;

      field = value;
      this.ModelChanged();
    }
  } = string.Empty;

  /// <summary>The font of <see cref="Title"/>; <see langword="null"/> takes the control's, larger and bold.</summary>
  public Font? TitleFont {
    get => (_appearance ?? _standard).TitleFont;
    set {
      if (this.TitleFont == value)
        return;

      (_appearance ??= new()).TitleFont = value;
      this.ModelChanged();
    }
  }

  /// <summary>The font of <see cref="Subtitle"/>; <see langword="null"/> takes the control's.</summary>
  public Font? SubtitleFont {
    get => (_appearance ?? _standard).SubtitleFont;
    set {
      if (this.SubtitleFont == value)
        return;

      (_appearance ??= new()).SubtitleFont = value;
      this.ModelChanged();
    }
  }

  /// <summary>The colour of <see cref="Title"/>; <see cref="Color.Empty"/> takes the theme's.</summary>
  public Color TitleColor {
    get => (_appearance ?? _standard).TitleColor;
    set {
      if (this.TitleColor == value)
        return;

      (_appearance ??= new()).TitleColor = value;
      this.Invalidate();
    }
  }

  /// <summary>The colour of <see cref="Subtitle"/>; <see cref="Color.Empty"/> takes the theme's.</summary>
  public Color SubtitleColor {
    get => (_appearance ?? _standard).SubtitleColor;
    set {
      if (this.SubtitleColor == value)
        return;

      (_appearance ??= new()).SubtitleColor = value;
      this.Invalidate();
    }
  }

  /// <summary>The colour behind the picture; <see cref="Color.Empty"/> takes the control's.</summary>
  public Color PlotAreaBackground {
    get => (_appearance ?? _standard).PlotAreaBackground;
    set {
      if (this.PlotAreaBackground == value)
        return;

      (_appearance ??= new()).PlotAreaBackground = value;
      this.ModelChanged();
    }
  }

  /// <summary>The colour of the frame around the plot; <see cref="Color.Empty"/> takes the theme's border colour.</summary>
  public Color PlotAreaBorderColor {
    get => (_appearance ?? _standard).PlotAreaBorderColor;
    set {
      if (this.PlotAreaBorderColor == value)
        return;

      (_appearance ??= new()).PlotAreaBorderColor = value;
      this.Invalidate();
    }
  }

  /// <summary>The width of the frame around the plot in pixels at 96 dpi; 0 draws none.</summary>
  public int PlotAreaBorderWidth {
    get;
    set {
      value = Math.Max(0, value);
      if (field == value)
        return;

      field = value;
      this.ModelChanged();
    }
  } = 1;

  /// <summary>The room around the content, in pixels at 96 dpi.</summary>
  public int DiagramPadding {
    get;
    set {
      value = Math.Max(0, value);
      if (field == value)
        return;

      field = value;
      this.ModelChanged();
    }
  } = 10;

  /// <summary>The colours of groups, and of nodes that need one each.</summary>
  public DiagramColorPalette ColorPalette {
    get;
    set {
      if (field == value)
        return;

      field = value;
      this.ModelChanged();
    }
  }

  /// <summary>The colours of <see cref="DiagramColorPalette.Custom"/>.</summary>
  public Color[]? CustomColors {
    get;
    set {
      field = value;
      this.ModelChanged();
    }
  }

  /// <summary>Whether a legend explains the colours where there is something to explain.</summary>
  public bool ShowLegend {
    get;
    set {
      if (field == value)
        return;

      field = value;
      this.ModelChanged();
    }
  } = true;

  /// <summary>Where the legend stands.</summary>
  public DiagramLegendPosition LegendPosition {
    get;
    set {
      if (field == value)
        return;

      field = value;
      this.ModelChanged();
    }
  } = DiagramLegendPosition.Right;

  /// <inheritdoc/>
  protected override bool Focusable => true;

  /// <inheritdoc/>
  private protected override Color FallbackBackColor => this.Theme.WindowBackground;

  /// <summary>Removes all data of every type.</summary>
  public void Clear() {
    _data?.Clear();
    this.ClearSelection();
  }

  /// <summary>The <paramref name="index"/>th colour of the palette in effect; it starts over after the last.</summary>
  public Color PaletteColor(int index) {
    index = Math.Max(0, index);
    if (this.ColorPalette == DiagramColorPalette.Custom && this.CustomColors is { Length: > 0 } custom)
      return custom[index % custom.Length];

    if (Table(this.ColorPalette) is { } table)
      return table[index % table.Length];

    var colors = _themeColors ??= new Color[CommonPalettes.ThemeColors];
    if (!ReferenceEquals(_themeColorsOf, this.Theme)) {
      CommonPalettes.FillTheme(this.Theme, colors);
      _themeColorsOf = this.Theme;
    }

    return colors[index % colors.Length];
  }

  private static Color[]? Table(DiagramColorPalette palette) => palette switch {
    DiagramColorPalette.Pastel => CommonPalettes.Soft,
    DiagramColorPalette.Bright => CommonPalettes.Vivid,
    DiagramColorPalette.Dark => CommonPalettes.Dark,
    DiagramColorPalette.Monochrome => CommonPalettes.Monochrome,
    DiagramColorPalette.Category10 => CommonPalettes.Category10,
    DiagramColorPalette.Category20 => _category20,
    DiagramColorPalette.Tableau10 => CommonPalettes.Tableau10,
    DiagramColorPalette.Material => CommonPalettes.Material,
    _ => null,
  };

  // The table of D3's schemeCategory20.
  private static readonly Color[] _category20 = [
    Color.FromArgb(31, 119, 180), Color.FromArgb(174, 199, 232), Color.FromArgb(255, 127, 14), Color.FromArgb(255, 187, 120),
    Color.FromArgb(44, 160, 44), Color.FromArgb(152, 223, 138), Color.FromArgb(214, 39, 40), Color.FromArgb(255, 152, 150),
    Color.FromArgb(148, 103, 189), Color.FromArgb(197, 176, 213), Color.FromArgb(140, 86, 75), Color.FromArgb(196, 156, 148),
    Color.FromArgb(227, 119, 194), Color.FromArgb(247, 182, 210), Color.FromArgb(127, 127, 127), Color.FromArgb(199, 199, 199),
    Color.FromArgb(188, 189, 34), Color.FromArgb(219, 219, 141), Color.FromArgb(23, 190, 207), Color.FromArgb(158, 218, 229),
  ];

  /// <summary>The node that stands for an id only edges or links name; the same one after every layout, so it stays selected.</summary>
  internal DiagramNode ImpliedNode(string id) {
    var implied = this.Data.Implied;
    if (!implied.TryGetValue(id, out var node))
      implied.Add(id, node = new(id));
    return node;
  }

  /// <summary>The data changed: lay out again before the next paint.</summary>
  internal void ModelChanged() {
    _layoutValid = false;
    if (!_inLayout)
      this.Invalidate();
  }

  /// <inheritdoc/>
  protected override void OnResize(EventArgs e) {
    base.OnResize(e);
    this.Invalidate();
  }

  /// <inheritdoc/>
  private protected override void OnThemeChanged() {
    base.OnThemeChanged();
    _layoutValid = false;
  }

  /// <inheritdoc/>
  private protected override void OnAppearanceChanged() {
    _layoutValid = false;
    base.OnAppearanceChanged();
  }

  /// <inheritdoc/>
  private protected override void OnUnrealized() {
    base.OnUnrealized();
    _tip?.Dispose();
    _tip = null;
    this.DropAnimationTimer();
  }
}
