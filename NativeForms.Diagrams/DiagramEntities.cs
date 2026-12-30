using System.Drawing;

namespace Hawkynt.NativeForms.Diagrams;

/// <summary>A table of an entity relationship diagram.</summary>
public sealed class DiagramEntity : DiagramElement {
  /// <summary>Creates an entity without a name.</summary>
  public DiagramEntity() { }

  /// <summary>Creates an entity.</summary>
  public DiagramEntity(string id, string? name = null) {
    this.Id = id;
    this.Name = name;
  }

  private DiagramCollection<DiagramEntityAttribute>? _attributes;

  /// <summary>What the rest of the diagram refers to it by.</summary>
  public string Id { get; set => this.Set(ref field, value ?? string.Empty); } = string.Empty;

  /// <summary>The text; <see langword="null"/> shows <see cref="Id"/>.</summary>
  public string? Name { get; set => this.Set(ref field, value); }

  /// <summary>A colour of its own; <see langword="null"/> takes the palette's.</summary>
  public Color? Color { get; set => this.Set(ref field, value); }

  /// <summary>Where it stands, in percent of the plot (0 to 100 along both axes); empty lets the diagram place it.</summary>
  public PointF Position { get; set => this.Set(ref field, value); }

  /// <summary>The columns.</summary>
  public DiagramCollection<DiagramEntityAttribute> Attributes => _attributes ??= new(this.Owner);

  internal string Text => this.Name ?? this.Id;

  internal override void Attach(DiagramControl? owner) {
    base.Attach(owner);
    _attributes?.Attach(owner);
  }

  internal override string? Describe() => this.Text;

  /// <inheritdoc/>
  public override string ToString() => this.Text;
}

/// <summary>A column of a <see cref="DiagramEntity"/>.</summary>
public sealed class DiagramEntityAttribute : DiagramElement {
  /// <summary>Creates a column without a name.</summary>
  public DiagramEntityAttribute() { }

  /// <summary>Creates a column.</summary>
  public DiagramEntityAttribute(string name, string? dataType = null, bool isPrimaryKey = false) {
    this.Name = name;
    this.DataType = dataType;
    this.IsPrimaryKey = isPrimaryKey;
    this.IsNullable = !isPrimaryKey;
  }

  /// <summary>The name.</summary>
  public string Name { get; set => this.Set(ref field, value ?? string.Empty); } = string.Empty;

  /// <summary>The type.</summary>
  public string? DataType { get; set => this.Set(ref field, value); }

  /// <summary>Whether it is part of the primary key.</summary>
  public bool IsPrimaryKey { get; set => this.Set(ref field, value); }

  /// <summary>Whether it refers to another entity.</summary>
  public bool IsForeignKey { get; set => this.Set(ref field, value); }

  /// <summary>Whether it may stay empty; one that may not is marked with an asterisk.</summary>
  public bool IsNullable { get; set => this.Set(ref field, value); } = true;

  /// <summary>Whether no two rows may share a value.</summary>
  public bool IsUnique { get; set => this.Set(ref field, value); }

  /// <inheritdoc/>
  public override string ToString() => this.Name;
}

/// <summary>A relationship between two entities.</summary>
public sealed class DiagramRelationship : DiagramElement {
  /// <summary>Creates a relationship that connects nothing yet.</summary>
  public DiagramRelationship() { }

  /// <summary>Creates a relationship.</summary>
  public DiagramRelationship(string from, string to, DiagramCardinality fromCardinality = DiagramCardinality.One, DiagramCardinality toCardinality = DiagramCardinality.Many) {
    this.From = from;
    this.To = to;
    this.FromCardinality = fromCardinality;
    this.ToCardinality = toCardinality;
  }

  /// <summary>The entity it starts at.</summary>
  public string From { get; set => this.Set(ref field, value ?? string.Empty); } = string.Empty;

  /// <summary>The entity it ends at.</summary>
  public string To { get; set => this.Set(ref field, value ?? string.Empty); } = string.Empty;

  /// <summary>The text on the line.</summary>
  public string? Label { get; set => this.Set(ref field, value); }

  /// <summary>How many of <see cref="From"/> belong to one of <see cref="To"/>.</summary>
  public DiagramCardinality FromCardinality { get; set => this.Set(ref field, value); }

  /// <summary>How many of <see cref="To"/> belong to one of <see cref="From"/>.</summary>
  public DiagramCardinality ToCardinality { get; set => this.Set(ref field, value); } = DiagramCardinality.Many;

  internal override DiagramHitTestElement Kind => DiagramHitTestElement.Edge;

  internal override string? Describe() => string.IsNullOrEmpty(this.Label) ? $"{this}" : $"{this.Label}\n{this}";

  /// <inheritdoc/>
  public override string ToString() => $"{this.From} → {this.To}";
}

/// <summary>A part of a data flow diagram; the flows between them are <see cref="DiagramControl.Edges"/>.</summary>
public sealed class DiagramDataFlowElement : DiagramElement {
  /// <summary>Creates a process without a name.</summary>
  public DiagramDataFlowElement() { }

  /// <summary>Creates an element.</summary>
  public DiagramDataFlowElement(string id, string? name = null, DiagramDFDType elementType = DiagramDFDType.Process) {
    this.Id = id;
    this.Name = name;
    this.ElementType = elementType;
  }

  /// <summary>What the rest of the diagram refers to it by.</summary>
  public string Id { get; set => this.Set(ref field, value ?? string.Empty); } = string.Empty;

  /// <summary>The text; <see langword="null"/> shows <see cref="Id"/>.</summary>
  public string? Name { get; set => this.Set(ref field, value); }

  /// <summary>What it is, and so how it is drawn.</summary>
  public DiagramDFDType ElementType { get; set => this.Set(ref field, value); }

  /// <summary>The number of a process or data store; 0 shows none.</summary>
  public int ProcessNumber { get; set => this.Set(ref field, value); }

  /// <summary>A colour of its own; <see langword="null"/> takes the palette's.</summary>
  public Color? Color { get; set => this.Set(ref field, value); }

  /// <summary>Where it stands, in percent of the plot (0 to 100 along both axes); empty lets the diagram place it.</summary>
  public PointF Position { get; set => this.Set(ref field, value); }

  internal string Text => this.Name ?? this.Id;

  internal override string? Describe() => this.Text;

  /// <inheritdoc/>
  public override string ToString() => this.Text;
}
