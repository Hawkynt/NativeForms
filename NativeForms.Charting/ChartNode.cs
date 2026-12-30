namespace Hawkynt.NativeForms.Charting;

/// <summary>
/// A point of a hierarchy, for treemaps, sunbursts and icicles: it names its parent among the points of its
/// series. A node with children is as large as they are together; one without a (known) parent is on top.
/// </summary>
public class ChartNode : ChartPoint {
  /// <summary>An unnamed node.</summary>
  public ChartNode() { }

  /// <summary>A node named <paramref name="name"/>, below the node <paramref name="parentId"/>.</summary>
  public ChartNode(string id, string name, double value, string? parentId = null) : base(0, value) {
    this.Id = id;
    this.AxisLabel = name;
    this.ParentId = parentId;
  }

  /// <summary>What children refer to it by.</summary>
  public string Id {
    get => field;
    set {
      value ??= string.Empty;
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  } = string.Empty;

  /// <summary>The <see cref="Id"/> of the node it belongs to; <see langword="null"/> or empty is the top.</summary>
  public string? ParentId {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  }
}
