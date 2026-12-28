using System.Drawing;
using System.Globalization;

namespace Hawkynt.NativeForms.Diagrams;

/// <summary>A set of a <see cref="DiagramType.VennDiagram"/>.</summary>
public sealed class DiagramSet : DiagramElement {
  /// <summary>Creates a set without a name.</summary>
  public DiagramSet() { }

  /// <summary>Creates a set.</summary>
  public DiagramSet(string id, string? label = null, double size = 1) {
    this.Id = id;
    this.Label = label;
    this.Size = size;
  }

  /// <summary>What intersections refer to it by.</summary>
  public string Id { get; set => this.Set(ref field, value ?? string.Empty); } = string.Empty;

  /// <summary>The text; <see langword="null"/> shows <see cref="Id"/>.</summary>
  public string? Label { get; set => this.Set(ref field, value); }

  /// <summary>How much is in it.</summary>
  public double Size { get; set => this.Set(ref field, value); } = 1;

  /// <summary>A colour of its own; <see langword="null"/> takes the next of the palette.</summary>
  public Color? Color { get; set => this.Set(ref field, value); }


  internal string Text => this.Label ?? this.Id;

  internal override string? Describe() => this.Size == 1 ? this.Text : $"{this.Text}\n{DiagramNode.Number(this.Size)}";

  /// <inheritdoc/>
  public override string ToString() => this.Text;
}

/// <summary>What several sets have in common.</summary>
public sealed class DiagramSetIntersection : DiagramElement {
  /// <summary>Creates an intersection of no sets yet.</summary>
  public DiagramSetIntersection() { }

  /// <summary>Creates an intersection of the sets of some ids.</summary>
  public DiagramSetIntersection(IEnumerable<string> setIds, double value, string? label = null) {
    ArgumentNullException.ThrowIfNull(setIds);
    this.SetIds.AddRange(setIds);
    this.Value = value;
    this.Label = label;
  }

  private DiagramCollection<string>? _setIds;

  /// <summary>The <see cref="DiagramSet.Id"/>s of the sets.</summary>
  public DiagramCollection<string> SetIds => _setIds ??= new(this.Owner);

  /// <summary>How much they share; once any intersection has a value, circles and overlaps are drawn as large as they are.</summary>
  public double Value { get; set => this.Set(ref field, value); }

  /// <summary>The text in the overlap; <see langword="null"/> shows <see cref="Value"/>, if there is one.</summary>
  public string? Label { get; set => this.Set(ref field, value); }


  internal string? Text => this.Label ?? (this.Value > 0 ? DiagramNode.Number(this.Value) : null);

  internal override void Attach(DiagramControl? owner) {
    base.Attach(owner);
    _setIds?.Attach(owner);
  }

  internal override string? Describe() {
    var sets = string.Join(" ∩ ", this.SetIds);
    return this.Text is { } text ? $"{text}\n{sets}" : sets;
  }

  /// <inheritdoc/>
  public override string ToString() => string.Join(" ∩ ", this.SetIds);
}

/// <summary>The headings and axes of a <see cref="DiagramType.Matrix"/> or <see cref="DiagramType.SWOT"/>; the first one in <see cref="DiagramControl.Quadrants"/> counts.</summary>
public sealed class DiagramQuadrant : DiagramElement {
  /// <summary>The heading of the upper left quarter.</summary>
  public string? TopLeftLabel { get; set => this.Set(ref field, value); }

  /// <summary>The heading of the upper right quarter.</summary>
  public string? TopRightLabel { get; set => this.Set(ref field, value); }

  /// <summary>The heading of the lower left quarter.</summary>
  public string? BottomLeftLabel { get; set => this.Set(ref field, value); }

  /// <summary>The heading of the lower right quarter.</summary>
  public string? BottomRightLabel { get; set => this.Set(ref field, value); }

  /// <summary>What grows from left to right.</summary>
  public string? XAxisLabel { get; set => this.Set(ref field, value); }

  /// <summary>What grows from the bottom to the top.</summary>
  public string? YAxisLabel { get; set => this.Set(ref field, value); }

  /// <summary>The colour of the upper left quarter.</summary>
  public Color? TopLeftColor { get; set => this.Set(ref field, value); }

  /// <summary>The colour of the upper right quarter.</summary>
  public Color? TopRightColor { get; set => this.Set(ref field, value); }

  /// <summary>The colour of the lower left quarter.</summary>
  public Color? BottomLeftColor { get; set => this.Set(ref field, value); }

  /// <summary>The colour of the lower right quarter.</summary>
  public Color? BottomRightColor { get; set => this.Set(ref field, value); }

}

/// <summary>An item of a <see cref="DiagramType.Matrix"/> or <see cref="DiagramType.SWOT"/>.</summary>
public sealed class DiagramMatrixItem : DiagramElement {
  /// <summary>Creates an item without a name.</summary>
  public DiagramMatrixItem() { }

  /// <summary>Creates an item at a place in percent: 0, 0 is the lower left corner.</summary>
  public DiagramMatrixItem(string id, string? label, double x, double y) {
    this.Id = id;
    this.Label = label;
    this.X = x;
    this.Y = y;
  }

  /// <summary>What it is named by.</summary>
  public string Id { get; set => this.Set(ref field, value ?? string.Empty); } = string.Empty;

  /// <summary>The text; <see langword="null"/> shows <see cref="Id"/>.</summary>
  public string? Label { get; set => this.Set(ref field, value); }

  /// <summary>Its place from left to right, 0 to 100.</summary>
  public double X { get; set => this.Set(ref field, value); }

  /// <summary>Its place from the bottom to the top, 0 to 100.</summary>
  public double Y { get; set => this.Set(ref field, value); }

  /// <summary>How large its circle is.</summary>
  public double Size { get; set => this.Set(ref field, value); } = 1;

  /// <summary>A colour of its own; <see langword="null"/> takes the palette's.</summary>
  public Color? Color { get; set => this.Set(ref field, value); }


  internal string Text => this.Label ?? this.Id;

  internal override string? Describe() => this.Text;

  /// <inheritdoc/>
  public override string ToString() => this.Text;
}

/// <summary>A stage of a <see cref="DiagramType.JourneyMap"/>.</summary>
public sealed class DiagramJourneyStage : DiagramElement {
  /// <summary>Creates a stage without a name.</summary>
  public DiagramJourneyStage() { }

  /// <summary>Creates a stage.</summary>
  public DiagramJourneyStage(string id, string? label = null, int order = 0) {
    this.Id = id;
    this.Label = label;
    this.Order = order;
  }

  private DiagramCollection<DiagramJourneyAction>? _actions;

  /// <summary>What it is named by.</summary>
  public string Id { get; set => this.Set(ref field, value ?? string.Empty); } = string.Empty;

  /// <summary>The text; <see langword="null"/> shows <see cref="Id"/>.</summary>
  public string? Label { get; set => this.Set(ref field, value); }

  /// <summary>Its place; equal ones stand in the order they were added.</summary>
  public int Order { get; set => this.Set(ref field, value); }

  /// <summary>What happens in it.</summary>
  public DiagramCollection<DiagramJourneyAction> Actions => _actions ??= new(this.Owner);


  internal string Text => this.Label ?? this.Id;

  internal override void Attach(DiagramControl? owner) {
    base.Attach(owner);
    _actions?.Attach(owner);
  }

  internal override string? Describe() => this.Text;

  /// <inheritdoc/>
  public override string ToString() => this.Text;
}

/// <summary>Something someone does in a <see cref="DiagramJourneyStage"/>.</summary>
public sealed class DiagramJourneyAction : DiagramElement {
  /// <summary>Creates an action without a name.</summary>
  public DiagramJourneyAction() { }

  /// <summary>Creates an action.</summary>
  public DiagramJourneyAction(string? actor, string? action, int score = 0) {
    this.Actor = actor;
    this.Action = action;
    this.Score = score;
  }

  /// <summary>Who does it.</summary>
  public string? Actor { get; set => this.Set(ref field, value); }

  /// <summary>What is done.</summary>
  public string? Action { get; set => this.Set(ref field, value); }

  /// <summary>How it feels, from -2 for bad to 2 for good.</summary>
  public int Score { get; set => this.Set(ref field, value); }


  internal string Text => string.IsNullOrEmpty(this.Actor) ? this.Action ?? string.Empty : $"{this.Actor}: {this.Action}";

  internal string Rating => this.Score.ToString("+0;-0;0", CultureInfo.CurrentCulture);

  internal override string? Describe() => $"{this.Text}\n{this.Rating}";

  /// <inheritdoc/>
  public override string ToString() => this.Text;
}

/// <summary>A part of a <see cref="DiagramType.BPMN"/> process; the flows between them are <see cref="DiagramControl.Edges"/>.</summary>
public sealed class DiagramBPMNElement : DiagramElement {
  /// <summary>Creates a task without a name.</summary>
  public DiagramBPMNElement() { }

  /// <summary>Creates an element.</summary>
  public DiagramBPMNElement(string id, string? name = null, DiagramBPMNType elementType = DiagramBPMNType.Task, string? laneId = null) {
    this.Id = id;
    this.Name = name;
    this.ElementType = elementType;
    this.LaneId = laneId;
  }

  /// <summary>What edges and other elements refer to it by.</summary>
  public string Id { get; set => this.Set(ref field, value ?? string.Empty); } = string.Empty;

  /// <summary>The text; an event or gateway without one shows none.</summary>
  public string? Name { get; set => this.Set(ref field, value); }

  /// <summary>What it is, and so how it is drawn.</summary>
  public DiagramBPMNType ElementType { get; set => this.Set(ref field, value); }

  /// <summary>The lane or pool it is in; for a lane its pool.</summary>
  public string? LaneId { get; set => this.Set(ref field, value); }

  /// <summary>How a gateway decides; <see langword="null"/> is <see cref="DiagramGatewayType.Exclusive"/>.</summary>
  public DiagramGatewayType? GatewayType { get; set => this.Set(ref field, value); }

  /// <summary>Where it stands, in percent of the plot (0 to 100 along both axes), where there are no lanes; the height orders lanes.</summary>
  public PointF Position { get; set => this.Set(ref field, value); }

  /// <summary>A colour of its own; <see langword="null"/> takes the palette's.</summary>
  public Color? Color { get; set => this.Set(ref field, value); }


  internal string Text => this.Name ?? this.Id;

  internal override string? Describe() => this.Text;

  /// <inheritdoc/>
  public override string ToString() => this.Text;
}

/// <summary>A column of a <see cref="DiagramType.Kanban"/> board.</summary>
public sealed class DiagramKanbanColumn : DiagramElement {
  /// <summary>Creates a column without a name.</summary>
  public DiagramKanbanColumn() { }

  /// <summary>Creates a column.</summary>
  public DiagramKanbanColumn(string id, string? name = null, int order = 0, int wipLimit = 0) {
    this.Id = id;
    this.Name = name;
    this.Order = order;
    this.WipLimit = wipLimit;
  }

  /// <summary>What cards refer to it by.</summary>
  public string Id { get; set => this.Set(ref field, value ?? string.Empty); } = string.Empty;

  /// <summary>The text; <see langword="null"/> shows <see cref="Id"/>.</summary>
  public string? Name { get; set => this.Set(ref field, value); }

  /// <summary>How many cards may be in it; 0 sets no limit.</summary>
  public int WipLimit { get; set => this.Set(ref field, value); }

  /// <summary>Its place; equal ones stand in the order they were added.</summary>
  public int Order { get; set => this.Set(ref field, value); }

  /// <summary>A colour of its own; <see langword="null"/> takes the palette's.</summary>
  public Color? Color { get; set => this.Set(ref field, value); }


  internal string Text => this.Name ?? this.Id;

  internal override string? Describe() => this.Text;

  /// <inheritdoc/>
  public override string ToString() => this.Text;
}

/// <summary>A card on a <see cref="DiagramType.Kanban"/> board.</summary>
public sealed class DiagramKanbanCard : DiagramElement {
  /// <summary>Creates a card without a title.</summary>
  public DiagramKanbanCard() { }

  /// <summary>Creates a card in a column.</summary>
  public DiagramKanbanCard(string id, string? title, string columnId, string? assignee = null) {
    this.Id = id;
    this.Title = title;
    this.ColumnId = columnId;
    this.Assignee = assignee;
  }

  /// <summary>What it is named by.</summary>
  public string Id { get; set => this.Set(ref field, value ?? string.Empty); } = string.Empty;

  /// <summary>The text; <see langword="null"/> shows <see cref="Id"/>.</summary>
  public string? Title { get; set => this.Set(ref field, value); }

  /// <summary>The column it is in.</summary>
  public string ColumnId { get; set => this.Set(ref field, value ?? string.Empty); } = string.Empty;

  /// <summary>Who works on it.</summary>
  public string? Assignee { get; set => this.Set(ref field, value); }

  /// <summary>The colour of its edge.</summary>
  public Color? Color { get; set => this.Set(ref field, value); }

  /// <summary>Its place from the top; equal ones stand in the order they were added.</summary>
  public int Order { get; set => this.Set(ref field, value); }


  internal string Text => this.Title ?? this.Id;

  internal override string? Describe() => string.IsNullOrEmpty(this.Assignee) ? this.Text : $"{this.Text}\n{this.Assignee}";

  /// <inheritdoc/>
  public override string ToString() => this.Text;
}
