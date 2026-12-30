using System.Collections;

namespace Hawkynt.NativeForms;

/// <summary>
/// The rows below a grid item, as WinForms' <c>GridItemCollection</c>: a read-only list, looked up by position or by
/// label. A row that is one value has <see cref="Empty"/> as its <see cref="PropertyGridRow.GridItems"/>.
/// </summary>
public sealed partial class GridItemCollection : IEnumerable<PropertyGridRow> {
  private readonly IReadOnlyList<PropertyGridRow> _items;

  internal GridItemCollection(IReadOnlyList<PropertyGridRow> items) => _items = items;

  /// <summary>The collection without items.</summary>
  public static GridItemCollection Empty { get; } = new([]);

  /// <summary>The number of items.</summary>
  public int Count => _items.Count;

  /// <summary>The item at <paramref name="index"/>.</summary>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> is outside the collection.</exception>
  public PropertyGridRow this[int index] => _items[index];

  /// <summary>The item whose <see cref="PropertyGridRow.Label"/> is <paramref name="label"/>, or <see langword="null"/>.</summary>
  public PropertyGridRow? this[string label] {
    get {
      foreach (var item in _items)
        if (string.Equals(item.Label, label, StringComparison.Ordinal))
          return item;

      return null;
    }
  }

  /// <inheritdoc/>
  public IEnumerator<PropertyGridRow> GetEnumerator() => _items.GetEnumerator();

  IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();
}

/// <summary>What a grid item stands for, as WinForms' <c>GridItemType</c>, with its values.</summary>
public enum GridItemType {
  /// <summary>A property: every <see cref="PropertyGridRow"/>.</summary>
  Property = 0,

  /// <summary>A category header.</summary>
  Category = 1,

  /// <summary>An element of an array property.</summary>
  ArrayValue = 2,

  /// <summary>The root of the hierarchy.</summary>
  Root = 3,
}
