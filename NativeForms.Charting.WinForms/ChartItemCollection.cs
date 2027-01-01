namespace Hawkynt.NativeForms.Charting.WinForms;

/// <summary>What the chart reads from an item of a control-level collection.</summary>
internal interface IChartItem {
  /// <summary>Mixes everything that shows into <paramref name="hash"/>.</summary>
  void AddTo(ref HashCode hash);

  /// <summary>The point that shows the item.</summary>
  ChartPoint ToPoint();
}

/// <summary>
/// The items of one kind a chart keeps besides its series. They are plain objects: a change to one shows with the
/// next paint, whatever caused that paint, as in the original.
/// </summary>
/// <typeparam name="T">The item type.</typeparam>
public abstract class ChartItemCollection<T>(Chart? owner) : List<T> where T : class {
  /// <summary>Adds an item and repaints the chart.</summary>
  public new void Add(T item) {
    base.Add(item);
    owner?.Invalidate();
  }

  /// <summary>Removes every item and repaints the chart.</summary>
  public new void Clear() {
    base.Clear();
    owner?.Invalidate();
  }
}
