using System.Collections;
using System.Drawing;

namespace Hawkynt.NativeForms;

// The WinForms members of a list box that code reaches for beyond its everyday ones: the preferred height, a hit
// test by point, the overridable sort and the custom tab stops.
public partial class ListBox {
  /// <summary>The item height of an owner-drawn list box, as WinForms' <c>DefaultItemHeight</c>: 13 pixels.</summary>
  public const int DefaultItemHeight = 13;

  /// <summary>The border a framed list adds to <see cref="PreferredHeight"/>, as WinForms (four border widths and three pixels).</summary>
  private const int _PreferredBorder = (1 * 4) + 3;

  /// <summary>
  /// The height that shows every item, as WinForms' <c>PreferredHeight</c>: the measured heights in
  /// <see cref="DrawMode.OwnerDrawVariable"/>, else one row's height times the number of items (one row for none),
  /// plus the frame unless <see cref="BorderStyle"/> is <see cref="NativeForms.BorderStyle.None"/>.
  /// </summary>
  public int PreferredHeight {
    get {
      var count = this.Items.Count;
      int height;
      if (this.DrawMode == DrawMode.OwnerDrawVariable) {
        height = 0;
        for (var i = 0; i < count; ++i)
          height += this.GetItemHeight(i);
      } else
        height = (count > 0 ? this.GetItemHeight(0) : this.ItemHeight) * Math.Max(1, count);

      return this.BorderStyle == BorderStyle.None ? height : height + _PreferredBorder;
    }
  }

  /// <summary>The index of the row at <paramref name="point"/>, in client coordinates, or -1 for none.</summary>
  public int IndexFromPoint(Point point) => this.IndexFromPoint(point.X, point.Y);

  /// <summary>
  /// Sorts the items while <see cref="Sorted"/> is on, as WinForms' <c>Sort</c>; turning <see cref="Sorted"/> on calls
  /// it, so a list box that orders its items its own way overrides it.
  /// </summary>
  protected virtual void Sort() {
    if (this.Sorted)
      this.SortItems();
  }

  /// <summary>The tab layout for a row's text: the custom stops while <see cref="UseCustomTabOffsets"/> is on.</summary>
  private TabbedText TabsForRow() {
    var extras = this.Ensure();
    var tabs = extras.Tabs ??= new();
    tabs.Custom = extras.UseCustomTabOffsets ? extras.CustomTabOffsets : null;
    return tabs;
  }

  /// <summary>
  /// A list box's <see cref="CustomTabOffsets"/>, as WinForms' <c>ListBox.IntegerCollection</c>: <see cref="Add"/> keeps
  /// the values ascending and each once; a change repaints the list.
  /// </summary>
  public sealed partial class IntegerCollection : IReadOnlyList<int>, ICollection {
    private readonly ListBox _owner;
    private readonly List<int> _items = [];

    /// <summary>A collection for <paramref name="owner"/>; its own is <see cref="CustomTabOffsets"/>.</summary>
    public IntegerCollection(ListBox owner) => _owner = owner ?? throw new ArgumentNullException(nameof(owner));

    /// <inheritdoc/>
    public int Count => _items.Count;

    /// <summary>The value at <paramref name="index"/>; setting it replaces the value in place, without sorting, as in WinForms.</summary>
    public int this[int index] {
      get => _items[index];
      set {
        _items[index] = value;
        this.Changed();
      }
    }

    /// <summary>Adds <paramref name="item"/> at its ascending place unless it is there already, and returns its index.</summary>
    public int Add(int item) {
      var index = this.AddCore(item);
      this.Changed();
      return index;
    }

    /// <summary>Adds every value, as <see cref="Add"/>.</summary>
    public void AddRange(params int[] items) {
      ArgumentNullException.ThrowIfNull(items);
      foreach (var item in items)
        this.AddCore(item);
      this.Changed();
    }

    /// <summary>Adds every value of <paramref name="value"/>, as <see cref="Add"/>.</summary>
    public void AddRange(IntegerCollection value) {
      ArgumentNullException.ThrowIfNull(value);
      for (var i = 0; i < value.Count; ++i)
        this.AddCore(value[i]);
      this.Changed();
    }

    /// <summary>Removes every value.</summary>
    public void Clear() {
      _items.Clear();
      this.Changed();
    }

    /// <summary>Whether <paramref name="item"/> is one of the values.</summary>
    public bool Contains(int item) => _items.Contains(item);

    /// <summary>The index of <paramref name="item"/>, or -1.</summary>
    public int IndexOf(int item) => _items.IndexOf(item);

    /// <summary>Removes <paramref name="item"/>, if it is there.</summary>
    public void Remove(int item) {
      if (_items.Remove(item))
        this.Changed();
    }

    /// <summary>Removes the value at <paramref name="index"/>.</summary>
    public void RemoveAt(int index) {
      _items.RemoveAt(index);
      this.Changed();
    }

    /// <summary>Copies the values into <paramref name="destination"/> from <paramref name="index"/> on.</summary>
    public void CopyTo(Array destination, int index) {
      ArgumentNullException.ThrowIfNull(destination);
      for (var i = 0; i < _items.Count; ++i)
        destination.SetValue(_items[i], index + i);
    }

    /// <inheritdoc/>
    public IEnumerator<int> GetEnumerator() => _items.GetEnumerator();

    private int AddCore(int item) {
      var index = _items.BinarySearch(item);
      if (index >= 0)
        return index;

      _items.Insert(~index, item);
      return ~index;
    }

    private void Changed() => _owner.Invalidate();

    IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();
    bool ICollection.IsSynchronized => false;
    object ICollection.SyncRoot => this;
  }
}
