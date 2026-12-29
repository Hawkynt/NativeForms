using System.Drawing;
using System.Globalization;

namespace Hawkynt.NativeForms.Diagrams;

/// <summary>A commit of a <see cref="DiagramType.Gitgraph"/>; commits stand in the order they were added.</summary>
public sealed class DiagramGitCommit : DiagramElement {
  /// <summary>Creates a commit without an id.</summary>
  public DiagramGitCommit() { }

  /// <summary>Creates a commit on a branch.</summary>
  public DiagramGitCommit(string id, string? message = null, string? branch = null, params ReadOnlySpan<string> parents) {
    this.Id = id;
    this.Message = message;
    this.Branch = branch;
    foreach (var parent in parents)
      this.ParentIds.Add(parent);
  }

  private DiagramCollection<string>? _parentIds;

  /// <summary>What it is named by; it stands below the commit.</summary>
  public string Id { get; set => this.Set(ref field, value ?? string.Empty); } = string.Empty;

  /// <summary>What it did; the tip shows it.</summary>
  public string? Message { get; set => this.Set(ref field, value); }

  /// <summary>The branch it is on; <see langword="null"/> is the first one.</summary>
  public string? Branch { get; set => this.Set(ref field, value); }

  /// <summary>The commits it follows, two for a merge.</summary>
  public DiagramCollection<string> ParentIds => _parentIds ??= new(this.Owner);

  /// <summary>What it is, and so how it is drawn.</summary>
  public DiagramGitCommitType Type { get; set => this.Set(ref field, value); }

  /// <summary>A tag above it.</summary>
  public string? TagName { get; set => this.Set(ref field, value); }


  internal override void Attach(DiagramControl? owner) {
    base.Attach(owner);
    _parentIds?.Attach(owner);
  }

  internal override string? Describe() => string.IsNullOrEmpty(this.Message) ? this.Id : $"{this.Id}\n{this.Message}";

  /// <inheritdoc/>
  public override string ToString() => this.Id;
}

/// <summary>A branch of a <see cref="DiagramType.Gitgraph"/>. One that only commits name gets a row after these.</summary>
public sealed class DiagramGitBranch : DiagramElement {
  /// <summary>Creates a branch without a name.</summary>
  public DiagramGitBranch() { }

  /// <summary>Creates a branch.</summary>
  public DiagramGitBranch(string name, Color? color = null) {
    this.Name = name;
    this.Color = color;
  }

  /// <summary>Creates a branch in a row.</summary>
  public DiagramGitBranch(string name, int order, Color? color = null) {
    this.Name = name;
    this.Order = order;
    this.Color = color;
  }

  /// <summary>What commits refer to it by.</summary>
  public string Name { get; set => this.Set(ref field, value ?? string.Empty); } = string.Empty;

  /// <summary>A colour of its own; <see langword="null"/> takes the next of the palette.</summary>
  public Color? Color { get; set => this.Set(ref field, value); }

  /// <summary>Its row; equal ones stand in the order they were added.</summary>
  public int Order { get; set => this.Set(ref field, value); }


  internal override string? Describe() => this.Name;

  /// <inheritdoc/>
  public override string ToString() => this.Name;
}

/// <summary>A requirement of a <see cref="DiagramType.Requirement"/> diagram.</summary>
public sealed class DiagramRequirement : DiagramElement {
  /// <summary>Creates a requirement without a name.</summary>
  public DiagramRequirement() { }

  /// <summary>Creates a requirement.</summary>
  public DiagramRequirement(string id, string? name = null, string? text = null) {
    this.Id = id;
    this.Name = name;
    this.Text = text;
  }

  /// <summary>What the rest of the diagram refers to it by.</summary>
  public string Id { get; set => this.Set(ref field, value ?? string.Empty); } = string.Empty;

  /// <summary>The heading; <see langword="null"/> shows <see cref="Id"/>.</summary>
  public string? Name { get; set => this.Set(ref field, value); }

  /// <summary>What is required.</summary>
  public string? Text { get; set => this.Set(ref field, value); }

  /// <summary>The kind of requirement, written above the name.</summary>
  public DiagramRequirementType Type { get; set => this.Set(ref field, value); }

  /// <summary>How risky it is, in words.</summary>
  public string? Risk { get; set => this.Set(ref field, value); }

  /// <summary>How it is verified, in words.</summary>
  public string? VerifyMethod { get; set => this.Set(ref field, value); }

  /// <summary>Where it stands, in percent of the plot (0 to 100 along both axes); empty lets the diagram place it.</summary>
  public PointF Position { get; set => this.Set(ref field, value); }

  /// <summary>A colour of its own; <see langword="null"/> takes the palette's.</summary>
  public Color? Color { get; set => this.Set(ref field, value); }


  internal string Heading => this.Name ?? this.Id;

  internal override string? Describe() => string.IsNullOrEmpty(this.Text) ? this.Heading : $"{this.Heading}\n{this.Text}";

  /// <inheritdoc/>
  public override string ToString() => this.Heading;
}

/// <summary>What a requirement, or a node that names something else, has to do with a requirement.</summary>
public sealed class DiagramRequirementRelation : DiagramElement {
  /// <summary>Creates a relation that connects nothing yet.</summary>
  public DiagramRequirementRelation() { }

  /// <summary>Creates a relation.</summary>
  public DiagramRequirementRelation(string from, string to, DiagramRequirementRelationType type = DiagramRequirementRelationType.Contains) {
    this.From = from;
    this.To = to;
    this.Type = type;
  }

  /// <summary>What the relation starts at.</summary>
  public string From { get; set => this.Set(ref field, value ?? string.Empty); } = string.Empty;

  /// <summary>What the relation points to.</summary>
  public string To { get; set => this.Set(ref field, value ?? string.Empty); } = string.Empty;

  /// <summary>What the relation says.</summary>
  public DiagramRequirementRelationType Type { get; set => this.Set(ref field, value); }


  internal override DiagramHitTestElement Kind => DiagramHitTestElement.Edge;

  internal override string? Describe() => $"{this.Type}\n{this}";

  /// <inheritdoc/>
  public override string ToString() => $"{this.From} → {this.To}";
}

/// <summary>A rack of a <see cref="DiagramType.RackDiagram"/>.</summary>
public sealed class DiagramRack : DiagramElement {
  /// <summary>Creates a rack without a name.</summary>
  public DiagramRack() { }

  /// <summary>Creates a rack.</summary>
  public DiagramRack(string id, string? name = null, int totalUnits = 42) {
    this.Id = id;
    this.Name = name;
    this.TotalUnits = totalUnits;
  }

  /// <summary>What devices refer to it by.</summary>
  public string Id { get; set => this.Set(ref field, value ?? string.Empty); } = string.Empty;

  /// <summary>The text above it; <see langword="null"/> shows <see cref="Id"/>.</summary>
  public string? Name { get; set => this.Set(ref field, value); }

  /// <summary>How many units it has; up to 200 are drawn.</summary>
  public int TotalUnits { get; set => this.Set(ref field, value); } = 42;

  /// <summary>The colour of its frame.</summary>
  public Color? Color { get; set => this.Set(ref field, value); }


  internal string Text => this.Name ?? this.Id;

  internal override string? Describe() => $"{this.Text}\n{this.TotalUnits} U";

  /// <inheritdoc/>
  public override string ToString() => this.Text;
}

/// <summary>A device in a <see cref="DiagramRack"/>.</summary>
public sealed class DiagramRackDevice : DiagramElement {
  /// <summary>Creates a device without a name.</summary>
  public DiagramRackDevice() { }

  /// <summary>Creates a device from its lowest unit upwards.</summary>
  public DiagramRackDevice(string id, string? name, string rackId, int startUnit, int unitHeight = 1, string? deviceType = null) {
    this.Id = id;
    this.Name = name;
    this.RackId = rackId;
    this.StartUnit = startUnit;
    this.UnitHeight = unitHeight;
    this.DeviceType = deviceType;
  }

  /// <summary>What it is named by.</summary>
  public string Id { get; set => this.Set(ref field, value ?? string.Empty); } = string.Empty;

  /// <summary>The text on it; <see langword="null"/> shows <see cref="Id"/>.</summary>
  public string? Name { get; set => this.Set(ref field, value); }

  /// <summary>The rack it is in.</summary>
  public string RackId { get; set => this.Set(ref field, value ?? string.Empty); } = string.Empty;

  /// <summary>What it is, for instance a server: devices of one type share a colour, which the legend names.</summary>
  public string? DeviceType { get; set => this.Set(ref field, value); }

  /// <summary>Its lowest unit; 1 is at the bottom.</summary>
  public int StartUnit { get; set => this.Set(ref field, value); } = 1;

  /// <summary>How many units it takes.</summary>
  public int UnitHeight { get; set => this.Set(ref field, value); } = 1;

  /// <summary>A colour of its own; <see langword="null"/> takes that of its <see cref="DeviceType"/>.</summary>
  public Color? Color { get; set => this.Set(ref field, value); }


  internal string Text => this.Name ?? this.Id;

  internal override string? Describe() {
    var units = this.UnitHeight > 1 ? $"U{this.StartUnit}–U{this.StartUnit + this.UnitHeight - 1}" : $"U{this.StartUnit}";
    return string.IsNullOrEmpty(this.DeviceType) ? $"{this.Text}\n{units}" : $"{this.Text}\n{this.DeviceType}, {units}";
  }

  /// <inheritdoc/>
  public override string ToString() => this.Text;
}

/// <summary>A field of a <see cref="DiagramType.PacketDiagram"/>; each begins where the one before it ends.</summary>
public sealed class DiagramPacketField : DiagramElement {
  /// <summary>Creates a field without a name.</summary>
  public DiagramPacketField() { }

  /// <summary>Creates a field.</summary>
  public DiagramPacketField(string name, int bits, string? value = null, Color? color = null) {
    this.Name = name;
    this.Bits = bits;
    this.Value = value;
    this.Color = color;
  }

  /// <summary>The name.</summary>
  public string Name { get; set => this.Set(ref field, value ?? string.Empty); } = string.Empty;

  /// <summary>How many bits it has.</summary>
  public int Bits { get; set => this.Set(ref field, value); } = 8;

  /// <summary>What it holds.</summary>
  public string? Value { get; set => this.Set(ref field, value); }

  /// <summary>A colour of its own; <see langword="null"/> takes the palette's.</summary>
  public Color? Color { get; set => this.Set(ref field, value); }


  internal override string? Describe() {
    var size = $"{this.Name}\n{this.Bits.ToString(CultureInfo.CurrentCulture)} bit";
    return string.IsNullOrEmpty(this.Value) ? size : $"{size}\n{this.Value}";
  }

  /// <inheritdoc/>
  public override string ToString() => this.Name;
}

/// <summary>A field of a <see cref="DiagramType.ByteField"/> that names its first and last bit.</summary>
public sealed class DiagramByteField : DiagramElement {
  /// <summary>Creates a field without a name.</summary>
  public DiagramByteField() { }

  /// <summary>Creates a field.</summary>
  public DiagramByteField(string name, int startBit, int endBit, string? value = null, Color? color = null) {
    this.Name = name;
    this.StartBit = startBit;
    this.EndBit = endBit;
    this.Value = value;
    this.Color = color;
  }

  /// <summary>The name.</summary>
  public string Name { get; set => this.Set(ref field, value ?? string.Empty); } = string.Empty;

  /// <summary>The first bit.</summary>
  public int StartBit { get; set => this.Set(ref field, value); }

  /// <summary>The last bit.</summary>
  public int EndBit { get; set => this.Set(ref field, value); } = 7;

  /// <summary>What it holds.</summary>
  public string? Value { get; set => this.Set(ref field, value); }

  /// <summary>A colour of its own; <see langword="null"/> takes the palette's.</summary>
  public Color? Color { get; set => this.Set(ref field, value); }


  /// <summary>The bits as data sheets write them.</summary>
  internal string Range => this.StartBit == this.EndBit ? $"[{this.StartBit}]" : $"[{this.StartBit}:{this.EndBit}]";

  internal override string? Describe() => string.IsNullOrEmpty(this.Value) ? $"{this.Name}\n{this.Range}" : $"{this.Name}\n{this.Range}\n{this.Value}";

  /// <inheritdoc/>
  public override string ToString() => this.Name;
}
