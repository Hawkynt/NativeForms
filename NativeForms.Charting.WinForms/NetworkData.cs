namespace Hawkynt.NativeForms.Charting.WinForms;

/// <summary>The places and connections of a connection map.</summary>
public sealed class NetworkData {
  internal NetworkData(NetworkNodeCollection nodes, NetworkEdgeCollection edges) {
    this.Nodes = nodes;
    this.Edges = edges;
  }

  /// <summary>The places.</summary>
  public NetworkNodeCollection Nodes { get; }

  /// <summary>The connections.</summary>
  public NetworkEdgeCollection Edges { get; }
}
