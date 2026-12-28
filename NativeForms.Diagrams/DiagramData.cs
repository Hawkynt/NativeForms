namespace Hawkynt.NativeForms.Diagrams;

/// <summary>The collections of a diagram, each created when it is first asked for.</summary>
internal sealed class DiagramData(DiagramControl owner) {
  private DiagramCollection<DiagramNode>? _nodes;
  private DiagramCollection<DiagramEdge>? _edges;
  private DiagramCollection<DiagramSankeyLink>? _sankeyLinks;
  private DiagramCollection<DiagramHierarchyNode>? _hierarchyNodes;
  private DiagramCollection<DiagramClassNode>? _classNodes;
  private DiagramCollection<DiagramClassRelation>? _classRelations;
  private DiagramCollection<DiagramLifeline>? _lifelines;
  private DiagramCollection<DiagramMessage>? _messages;
  private DiagramCollection<DiagramActivation>? _activations;
  private DiagramCollection<DiagramActor>? _actors;
  private DiagramCollection<DiagramUseCase>? _useCases;
  private DiagramCollection<DiagramSwimlane>? _swimlanes;
  private DiagramCollection<DiagramComponent>? _components;
  private DiagramCollection<DiagramDeploymentNode>? _deploymentNodes;
  private DiagramCollection<DiagramPackage>? _packages;
  private DiagramCollection<DiagramSignal>? _signals;
  private DiagramCollection<DiagramEntity>? _entities;
  private DiagramCollection<DiagramRelationship>? _relationships;
  private DiagramCollection<DiagramDataFlowElement>? _dataFlowElements;
  private DiagramCollection<DiagramGitCommit>? _gitCommits;
  private DiagramCollection<DiagramGitBranch>? _gitBranches;
  private DiagramCollection<DiagramRequirement>? _requirements;
  private DiagramCollection<DiagramRequirementRelation>? _requirementRelations;
  private DiagramCollection<DiagramRack>? _racks;
  private DiagramCollection<DiagramRackDevice>? _rackDevices;
  private DiagramCollection<DiagramPacketField>? _packetFields;
  private DiagramCollection<DiagramByteField>? _byteFields;

  internal DiagramCollection<DiagramNode> Nodes => _nodes ??= new(owner);
  internal DiagramCollection<DiagramEdge> Edges => _edges ??= new(owner);
  internal DiagramCollection<DiagramSankeyLink> SankeyLinks => _sankeyLinks ??= new(owner);
  internal DiagramCollection<DiagramHierarchyNode> HierarchyNodes => _hierarchyNodes ??= new(owner);
  internal DiagramCollection<DiagramClassNode> ClassNodes => _classNodes ??= new(owner);
  internal DiagramCollection<DiagramClassRelation> ClassRelations => _classRelations ??= new(owner);
  internal DiagramCollection<DiagramLifeline> Lifelines => _lifelines ??= new(owner);
  internal DiagramCollection<DiagramMessage> Messages => _messages ??= new(owner);
  internal DiagramCollection<DiagramActivation> Activations => _activations ??= new(owner);
  internal DiagramCollection<DiagramActor> Actors => _actors ??= new(owner);
  internal DiagramCollection<DiagramUseCase> UseCases => _useCases ??= new(owner);
  internal DiagramCollection<DiagramSwimlane> Swimlanes => _swimlanes ??= new(owner);
  internal DiagramCollection<DiagramComponent> Components => _components ??= new(owner);
  internal DiagramCollection<DiagramDeploymentNode> DeploymentNodes => _deploymentNodes ??= new(owner);
  internal DiagramCollection<DiagramPackage> Packages => _packages ??= new(owner);
  internal DiagramCollection<DiagramSignal> Signals => _signals ??= new(owner);
  internal DiagramCollection<DiagramEntity> Entities => _entities ??= new(owner);
  internal DiagramCollection<DiagramRelationship> Relationships => _relationships ??= new(owner);
  internal DiagramCollection<DiagramDataFlowElement> DataFlowElements => _dataFlowElements ??= new(owner);
  internal DiagramCollection<DiagramGitCommit> GitCommits => _gitCommits ??= new(owner);
  internal DiagramCollection<DiagramGitBranch> GitBranches => _gitBranches ??= new(owner);
  internal DiagramCollection<DiagramRequirement> Requirements => _requirements ??= new(owner);
  internal DiagramCollection<DiagramRequirementRelation> RequirementRelations => _requirementRelations ??= new(owner);
  internal DiagramCollection<DiagramRack> Racks => _racks ??= new(owner);
  internal DiagramCollection<DiagramRackDevice> RackDevices => _rackDevices ??= new(owner);
  internal DiagramCollection<DiagramPacketField> PacketFields => _packetFields ??= new(owner);
  internal DiagramCollection<DiagramByteField> ByteFields => _byteFields ??= new(owner);

  /// <summary>Nodes that stand for ids only edges or links name.</summary>
  internal Dictionary<string, DiagramNode> Implied => field ??= new(StringComparer.Ordinal);

  internal void Clear() {
    _nodes?.Clear();
    _edges?.Clear();
    _sankeyLinks?.Clear();
    _hierarchyNodes?.Clear();
    _classNodes?.Clear();
    _classRelations?.Clear();
    _lifelines?.Clear();
    _messages?.Clear();
    _activations?.Clear();
    _actors?.Clear();
    _useCases?.Clear();
    _swimlanes?.Clear();
    _components?.Clear();
    _deploymentNodes?.Clear();
    _packages?.Clear();
    _signals?.Clear();
    _entities?.Clear();
    _relationships?.Clear();
    _dataFlowElements?.Clear();
    _gitCommits?.Clear();
    _gitBranches?.Clear();
    _requirements?.Clear();
    _requirementRelations?.Clear();
    _racks?.Clear();
    _rackDevices?.Clear();
    _packetFields?.Clear();
    _byteFields?.Clear();
    this.Implied.Clear();
  }
}
