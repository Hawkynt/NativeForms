using System.Drawing;

namespace Hawkynt.NativeForms.Diagrams;

/// <summary>A class in a class diagram, an object in an object diagram.</summary>
public sealed class DiagramClassNode : DiagramElement {
  /// <summary>Creates a class without a name.</summary>
  public DiagramClassNode() { }

  /// <summary>Creates a class.</summary>
  public DiagramClassNode(string id, string? className = null, string? stereotype = null) {
    this.Id = id;
    this.ClassName = className;
    this.Stereotype = stereotype;
  }

  private DiagramCollection<DiagramClassMember>? _fields;
  private DiagramCollection<DiagramClassMember>? _methods;

  /// <summary>What the rest of the diagram refers to it by.</summary>
  public string Id { get; set => this.Set(ref field, value ?? string.Empty); } = string.Empty;

  /// <summary>The name of the class; <see langword="null"/> shows <see cref="Id"/>.</summary>
  public string? ClassName { get; set => this.Set(ref field, value); }

  /// <summary>What kind of class it is, without the guillemets: interface, abstract, enumeration.</summary>
  public string? Stereotype { get; set => this.Set(ref field, value); }

  /// <summary>A colour of its own; <see langword="null"/> takes the palette's.</summary>
  public Color? Color { get; set => this.Set(ref field, value); }

  /// <summary>Where it stands, in percent of the plot (0 to 100 along both axes); empty lets the diagram place it.</summary>
  public PointF Position { get; set => this.Set(ref field, value); }

  /// <summary>The fields; those of an object show their <see cref="DiagramClassMember.Type"/> as their value.</summary>
  public DiagramCollection<DiagramClassMember> Fields => _fields ??= new(this.Owner);

  /// <summary>The methods.</summary>
  public DiagramCollection<DiagramClassMember> Methods => _methods ??= new(this.Owner);

  internal string Text => this.ClassName ?? this.Id;

  internal override void Attach(DiagramControl? owner) {
    base.Attach(owner);
    _fields?.Attach(owner);
    _methods?.Attach(owner);
  }

  internal override string? Describe() => this.Text;

  /// <inheritdoc/>
  public override string ToString() => this.Text;
}

/// <summary>A field or method of a <see cref="DiagramClassNode"/>.</summary>
public sealed class DiagramClassMember : DiagramElement {
  /// <summary>Creates a member without a name.</summary>
  public DiagramClassMember() { }

  /// <summary>Creates a member.</summary>
  public DiagramClassMember(string name, string? type = null, DiagramVisibility visibility = DiagramVisibility.Public) {
    this.Name = name;
    this.Type = type;
    this.Visibility = visibility;
  }

  /// <summary>The name.</summary>
  public string Name { get; set => this.Set(ref field, value ?? string.Empty); } = string.Empty;

  /// <summary>The type, or what a method returns; the value of an object's field.</summary>
  public string? Type { get; set => this.Set(ref field, value); }

  /// <summary>Who may use it: the sign before the name.</summary>
  public DiagramVisibility Visibility { get; set => this.Set(ref field, value); }

  /// <summary>Whether it belongs to the class instead of its objects; the name is underlined.</summary>
  public bool IsStatic { get; set => this.Set(ref field, value); }

  /// <summary>Whether subclasses have to fill it in; the name is slanted.</summary>
  public bool IsAbstract { get; set => this.Set(ref field, value); }

  /// <summary>What stands between the parentheses of a method.</summary>
  public string? Parameters { get; set => this.Set(ref field, value); }

  /// <inheritdoc/>
  public override string ToString() => this.Name;
}

/// <summary>A relation between two classes or objects. A derived class points at its base, a part at its whole.</summary>
public sealed class DiagramClassRelation : DiagramElement {
  /// <summary>Creates a relation that connects nothing yet.</summary>
  public DiagramClassRelation() { }

  /// <summary>Creates a relation.</summary>
  public DiagramClassRelation(string from, string to, DiagramRelationType relationType = DiagramRelationType.Association) {
    this.From = from;
    this.To = to;
    this.RelationType = relationType;
  }

  /// <summary>The class the relation starts at: the derived one, the part, the user.</summary>
  public string From { get; set => this.Set(ref field, value ?? string.Empty); } = string.Empty;

  /// <summary>The class it leads to: the base, the whole, what is used.</summary>
  public string To { get; set => this.Set(ref field, value ?? string.Empty); } = string.Empty;

  /// <summary>What the relation means, and so how it is drawn.</summary>
  public DiagramRelationType RelationType { get; set => this.Set(ref field, value); }

  /// <summary>The text on the line.</summary>
  public string? Label { get; set => this.Set(ref field, value); }

  /// <summary>How many of <see cref="From"/> take part, written at that end.</summary>
  public string? FromMultiplicity { get; set => this.Set(ref field, value); }

  /// <summary>How many of <see cref="To"/> take part, written at that end.</summary>
  public string? ToMultiplicity { get; set => this.Set(ref field, value); }

  internal override DiagramHitTestElement Kind => DiagramHitTestElement.Edge;

  internal override string? Describe() => string.IsNullOrEmpty(this.Label) ? $"{this}\n{this.RelationType}" : $"{this.Label}\n{this}\n{this.RelationType}";

  /// <inheritdoc/>
  public override string ToString() => $"{this.From} → {this.To}";
}

/// <summary>One that takes part in a sequence diagram, or a row of a timing diagram.</summary>
public sealed class DiagramLifeline : DiagramElement {
  /// <summary>Creates a lifeline without a name.</summary>
  public DiagramLifeline() { }

  /// <summary>Creates a lifeline.</summary>
  public DiagramLifeline(string id, string? name = null, string? stereotype = null) {
    this.Id = id;
    this.Name = name;
    this.Stereotype = stereotype;
  }

  /// <summary>What the rest of the diagram refers to it by.</summary>
  public string Id { get; set => this.Set(ref field, value ?? string.Empty); } = string.Empty;

  /// <summary>The text; <see langword="null"/> shows <see cref="Id"/>.</summary>
  public string? Name { get; set => this.Set(ref field, value); }

  /// <summary>What kind it is, without the guillemets; <c>actor</c> draws a person.</summary>
  public string? Stereotype { get; set => this.Set(ref field, value); }

  /// <summary>A colour of its own; <see langword="null"/> takes the palette's.</summary>
  public Color? Color { get; set => this.Set(ref field, value); }

  /// <summary>Its place among the others; equal ones stand as they were added.</summary>
  public int Order { get; set => this.Set(ref field, value); }

  internal string Text => this.Name ?? this.Id;

  internal override string? Describe() => this.Text;

  /// <inheritdoc/>
  public override string ToString() => this.Text;
}

/// <summary>A message between two lifelines of a sequence diagram.</summary>
public sealed class DiagramMessage : DiagramElement {
  /// <summary>Creates a message without ends.</summary>
  public DiagramMessage() { }

  /// <summary>Creates a message.</summary>
  public DiagramMessage(string from, string to, string? label = null, DiagramMessageType messageType = DiagramMessageType.Sync, int sequenceNumber = 0) {
    this.From = from;
    this.To = to;
    this.Label = label;
    this.MessageType = messageType;
    this.SequenceNumber = sequenceNumber;
  }

  /// <summary>The lifeline that sends it; not needed for a found one.</summary>
  public string From { get; set => this.Set(ref field, value ?? string.Empty); } = string.Empty;

  /// <summary>The lifeline that receives it; not needed for a lost one.</summary>
  public string To { get; set => this.Set(ref field, value ?? string.Empty); } = string.Empty;

  /// <summary>The text above the arrow.</summary>
  public string? Label { get; set => this.Set(ref field, value); }

  /// <summary>The kind of message, and so how it is drawn.</summary>
  public DiagramMessageType MessageType { get; set => this.Set(ref field, value); }

  /// <summary>Its place in time; equal ones follow each other as they were added.</summary>
  public int SequenceNumber { get; set => this.Set(ref field, value); }

  internal override DiagramHitTestElement Kind => DiagramHitTestElement.Edge;

  internal override string? Describe() => string.IsNullOrEmpty(this.Label) ? $"{this}" : $"{this.Label}\n{this}";

  /// <inheritdoc/>
  public override string ToString() => $"{this.From} → {this.To}";
}

/// <summary>A time in which a lifeline is busy: a bar on it in a sequence diagram, a raised line in a timing diagram.</summary>
public sealed class DiagramActivation : DiagramElement {
  /// <summary>Creates an activation of nothing yet.</summary>
  public DiagramActivation() { }

  /// <summary>Creates an activation from one message to another.</summary>
  public DiagramActivation(string lifelineId, int startMessage, int endMessage) {
    this.LifelineId = lifelineId;
    this.StartMessage = startMessage;
    this.EndMessage = endMessage;
  }

  /// <summary>The <see cref="DiagramLifeline.Id"/> of the lifeline.</summary>
  public string LifelineId { get; set => this.Set(ref field, value ?? string.Empty); } = string.Empty;

  /// <summary>The <see cref="DiagramMessage.SequenceNumber"/> it starts at; messages without numbers count from 1. In a timing diagram a time.</summary>
  public int StartMessage { get; set => this.Set(ref field, value); }

  /// <summary>The number it ends at.</summary>
  public int EndMessage { get; set => this.Set(ref field, value); }

  internal override string? Describe() => this.LifelineId;

  /// <inheritdoc/>
  public override string ToString() => $"{this.LifelineId}: {this.StartMessage} – {this.EndMessage}";
}

/// <summary>A person or another system that uses a <see cref="DiagramUseCase"/>.</summary>
public sealed class DiagramActor : DiagramElement {
  /// <summary>Creates an actor without a name.</summary>
  public DiagramActor() { }

  /// <summary>Creates an actor.</summary>
  public DiagramActor(string id, string? name = null, bool isSystem = false) {
    this.Id = id;
    this.Name = name;
    this.IsSystem = isSystem;
  }

  /// <summary>What the rest of the diagram refers to it by.</summary>
  public string Id { get; set => this.Set(ref field, value ?? string.Empty); } = string.Empty;

  /// <summary>The text; <see langword="null"/> shows <see cref="Id"/>.</summary>
  public string? Name { get; set => this.Set(ref field, value); }

  /// <summary>Whether it is another system: drawn as a box, on the far side.</summary>
  public bool IsSystem { get; set => this.Set(ref field, value); }

  /// <summary>Where it stands, in percent of the plot (0 to 100 along both axes); empty lets the diagram place it.</summary>
  public PointF Position { get; set => this.Set(ref field, value); }

  internal string Text => this.Name ?? this.Id;

  internal override string? Describe() => this.Text;

  /// <inheritdoc/>
  public override string ToString() => this.Text;
}

/// <summary>Something a system does for an actor.</summary>
public sealed class DiagramUseCase : DiagramElement {
  /// <summary>Creates a use case without a name.</summary>
  public DiagramUseCase() { }

  /// <summary>Creates a use case.</summary>
  public DiagramUseCase(string id, string? name = null, string? systemBoundary = null) {
    this.Id = id;
    this.Name = name;
    this.SystemBoundary = systemBoundary;
  }

  private DiagramCollection<string>? _extensionPoints;

  /// <summary>What the rest of the diagram refers to it by.</summary>
  public string Id { get; set => this.Set(ref field, value ?? string.Empty); } = string.Empty;

  /// <summary>The text; <see langword="null"/> shows <see cref="Id"/>.</summary>
  public string? Name { get; set => this.Set(ref field, value); }

  /// <summary>The name of the system it belongs to; those of one system stand in one frame.</summary>
  public string? SystemBoundary { get; set => this.Set(ref field, value); }

  /// <summary>Where it stands, in percent of the plot (0 to 100 along both axes); empty lets the diagram place it.</summary>
  public PointF Position { get; set => this.Set(ref field, value); }

  /// <summary>Where other use cases can extend it.</summary>
  public DiagramCollection<string> ExtensionPoints => _extensionPoints ??= new(this.Owner);

  internal string Text => this.Name ?? this.Id;

  internal override void Attach(DiagramControl? owner) {
    base.Attach(owner);
    _extensionPoints?.Attach(owner);
  }

  internal override string? Describe() => this.Text;

  /// <inheritdoc/>
  public override string ToString() => this.Text;
}

/// <summary>A lane of an activity diagram. An activity stands in it when its <see cref="DiagramNode.Group"/> is the lane's id or name.</summary>
public sealed class DiagramSwimlane : DiagramElement {
  /// <summary>Creates a lane without a name.</summary>
  public DiagramSwimlane() { }

  /// <summary>Creates a lane.</summary>
  public DiagramSwimlane(string id, string? name = null) {
    this.Id = id;
    this.Name = name;
  }

  /// <summary>What the rest of the diagram refers to it by.</summary>
  public string Id { get; set => this.Set(ref field, value ?? string.Empty); } = string.Empty;

  /// <summary>The text; <see langword="null"/> shows <see cref="Id"/>.</summary>
  public string? Name { get; set => this.Set(ref field, value); }

  /// <summary>A colour of its own; <see langword="null"/> takes the palette's.</summary>
  public Color? Color { get; set => this.Set(ref field, value); }

  /// <summary>Its place among the others; equal ones stand as they were added.</summary>
  public int Order { get; set => this.Set(ref field, value); }

  internal string Text => this.Name ?? this.Id;

  internal override string? Describe() => this.Text;

  /// <inheritdoc/>
  public override string ToString() => this.Text;
}

/// <summary>A part of a system with the interfaces it offers and needs.</summary>
public sealed class DiagramComponent : DiagramElement {
  /// <summary>Creates a component without a name.</summary>
  public DiagramComponent() { }

  /// <summary>Creates a component.</summary>
  public DiagramComponent(string id, string? name = null) {
    this.Id = id;
    this.Name = name;
  }

  private DiagramCollection<string>? _providedInterfaces;
  private DiagramCollection<string>? _requiredInterfaces;

  /// <summary>What the rest of the diagram refers to it by.</summary>
  public string Id { get; set => this.Set(ref field, value ?? string.Empty); } = string.Empty;

  /// <summary>The text; <see langword="null"/> shows <see cref="Id"/>.</summary>
  public string? Name { get; set => this.Set(ref field, value); }

  /// <summary>What kind it is, without the guillemets.</summary>
  public string? Stereotype { get; set => this.Set(ref field, value); }

  /// <summary>A colour of its own; <see langword="null"/> takes the palette's.</summary>
  public Color? Color { get; set => this.Set(ref field, value); }

  /// <summary>Where it stands, in percent of the plot (0 to 100 along both axes); empty lets the diagram place it.</summary>
  public PointF Position { get; set => this.Set(ref field, value); }

  /// <summary>The interfaces others can use, drawn as balls.</summary>
  public DiagramCollection<string> ProvidedInterfaces => _providedInterfaces ??= new(this.Owner);

  /// <summary>The interfaces it needs, drawn as sockets.</summary>
  public DiagramCollection<string> RequiredInterfaces => _requiredInterfaces ??= new(this.Owner);

  internal string Text => this.Name ?? this.Id;

  internal override void Attach(DiagramControl? owner) {
    base.Attach(owner);
    _providedInterfaces?.Attach(owner);
    _requiredInterfaces?.Attach(owner);
  }

  internal override string? Describe() => this.Text;

  /// <inheritdoc/>
  public override string ToString() => this.Text;
}

/// <summary>A machine or a runtime that artifacts are deployed to; it may stand inside another.</summary>
public sealed class DiagramDeploymentNode : DiagramElement {
  /// <summary>Creates a node without a name.</summary>
  public DiagramDeploymentNode() { }

  /// <summary>Creates a node.</summary>
  public DiagramDeploymentNode(string id, string? name = null, string? stereotype = "device") {
    this.Id = id;
    this.Name = name;
    this.Stereotype = stereotype;
  }

  private DiagramCollection<string>? _artifactIds;

  /// <summary>What the rest of the diagram refers to it by.</summary>
  public string Id { get; set => this.Set(ref field, value ?? string.Empty); } = string.Empty;

  /// <summary>The text; <see langword="null"/> shows <see cref="Id"/>.</summary>
  public string? Name { get; set => this.Set(ref field, value); }

  /// <summary>What kind it is, without the guillemets.</summary>
  public string? Stereotype { get; set => this.Set(ref field, value); }

  /// <summary>The <see cref="Id"/> of the node around it.</summary>
  public string? ParentId { get; set => this.Set(ref field, value); }

  /// <summary>A colour of its own; <see langword="null"/> takes the palette's.</summary>
  public Color? Color { get; set => this.Set(ref field, value); }

  /// <summary>Where it stands, in percent of the plot (0 to 100 along both axes); empty lets the diagram place it.</summary>
  public PointF Position { get; set => this.Set(ref field, value); }

  /// <summary>What is deployed on it: ids of <see cref="DiagramControl.Components"/>, or names.</summary>
  public DiagramCollection<string> ArtifactIds => _artifactIds ??= new(this.Owner);

  internal string Text => this.Name ?? this.Id;

  internal override void Attach(DiagramControl? owner) {
    base.Attach(owner);
    _artifactIds?.Attach(owner);
  }

  internal override string? Describe() => this.Text;

  /// <inheritdoc/>
  public override string ToString() => this.Text;
}

/// <summary>A package of a model; it may stand inside another.</summary>
public sealed class DiagramPackage : DiagramElement {
  /// <summary>Creates a package without a name.</summary>
  public DiagramPackage() { }

  /// <summary>Creates a package.</summary>
  public DiagramPackage(string id, string? name = null) {
    this.Id = id;
    this.Name = name;
  }

  private DiagramCollection<string>? _containedElements;

  /// <summary>What the rest of the diagram refers to it by.</summary>
  public string Id { get; set => this.Set(ref field, value ?? string.Empty); } = string.Empty;

  /// <summary>The text; <see langword="null"/> shows <see cref="Id"/>.</summary>
  public string? Name { get; set => this.Set(ref field, value); }

  /// <summary>What kind it is, without the guillemets.</summary>
  public string? Stereotype { get; set => this.Set(ref field, value); }

  /// <summary>The <see cref="Id"/> of the package around it.</summary>
  public string? ParentId { get; set => this.Set(ref field, value); }

  /// <summary>A colour of its own; <see langword="null"/> takes the palette's.</summary>
  public Color? Color { get; set => this.Set(ref field, value); }

  /// <summary>Where it stands, in percent of the plot (0 to 100 along both axes); empty lets the diagram place it.</summary>
  public PointF Position { get; set => this.Set(ref field, value); }

  /// <summary>The names of what is in it; the id of another package puts that one inside.</summary>
  public DiagramCollection<string> ContainedElements => _containedElements ??= new(this.Owner);

  internal string Text => this.Name ?? this.Id;

  internal override void Attach(DiagramControl? owner) {
    base.Attach(owner);
    _containedElements?.Attach(owner);
  }

  internal override string? Describe() => this.Text;

  /// <inheritdoc/>
  public override string ToString() => this.Text;
}

/// <summary>A signal over time, in timing diagrams and waveforms.</summary>
public sealed class DiagramSignal : DiagramElement {
  /// <summary>Creates a signal without a name.</summary>
  public DiagramSignal() { }

  /// <summary>Creates a signal.</summary>
  public DiagramSignal(string id, string? name = null, DiagramSignalType signalType = DiagramSignalType.Digital) {
    this.Id = id;
    this.Name = name;
    this.SignalType = signalType;
  }

  private DiagramCollection<DiagramSignalTransition>? _transitions;

  /// <summary>What the rest of the diagram refers to it by.</summary>
  public string Id { get; set => this.Set(ref field, value ?? string.Empty); } = string.Empty;

  /// <summary>The text; <see langword="null"/> shows <see cref="Id"/>.</summary>
  public string? Name { get; set => this.Set(ref field, value); }

  /// <summary>How the signal is drawn.</summary>
  public DiagramSignalType SignalType { get; set => this.Set(ref field, value); }

  /// <summary>A colour of its own; <see langword="null"/> takes the palette's.</summary>
  public Color? Color { get; set => this.Set(ref field, value); }

  /// <summary>Its place among the others; equal ones stand as they were added.</summary>
  public int Order { get; set => this.Set(ref field, value); }

  /// <summary>When it changes, in any order.</summary>
  public DiagramCollection<DiagramSignalTransition> Transitions => _transitions ??= new(this.Owner);

  internal string Text => this.Name ?? this.Id;

  internal override void Attach(DiagramControl? owner) {
    base.Attach(owner);
    _transitions?.Attach(owner);
  }

  internal override string? Describe() => this.Text;

  /// <inheritdoc/>
  public override string ToString() => this.Text;
}

/// <summary>A change of a <see cref="DiagramSignal"/>.</summary>
public sealed class DiagramSignalTransition : DiagramElement {
  /// <summary>Creates a change to low at the start.</summary>
  public DiagramSignalTransition() { }

  /// <summary>Creates a change.</summary>
  public DiagramSignalTransition(double time, DiagramSignalLevel level, string? data = null) {
    this.Time = time;
    this.Level = level;
    this.Data = data;
  }

  /// <summary>When it happens.</summary>
  public double Time { get; set => this.Set(ref field, value); }

  /// <summary>The level from then on.</summary>
  public DiagramSignalLevel Level { get; set => this.Set(ref field, value); }

  /// <summary>What a bus carries from then on.</summary>
  public string? Data { get; set => this.Set(ref field, value); }

  /// <inheritdoc/>
  public override string ToString() => $"{DiagramNode.Number(this.Time)}: {this.Data ?? this.Level.ToString()}";
}
