using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>
/// The measured row heights of a <see cref="DrawMode.OwnerDrawVariable"/> list, index-aligned with its
/// items: a height of 0 marks an item that has not been measured yet. Kept aligned through the list's
/// change notifications, so an item is measured once — when it arrives — and never again unless it is
/// replaced.
/// </summary>
internal sealed class ItemHeightCache {
  private readonly List<int> _heights;
  private int _unmeasured;

  /// <summary>Creates a cache for <paramref name="count"/> items, none measured.</summary>
  public ItemHeightCache(int count) {
    _heights = new(count);
    this.Reset(count);
  }

  /// <summary>Whether any item still waits for its measurement.</summary>
  public bool HasUnmeasured => _unmeasured > 0;

  /// <summary>Whether the item at <paramref name="index"/> has been measured.</summary>
  public bool IsMeasured(int index) => (uint)index < (uint)_heights.Count && _heights[index] > 0;

  /// <summary>The measured height of an item, or <paramref name="fallback"/> while it has none.</summary>
  public int Get(int index, int fallback)
      => (uint)index < (uint)_heights.Count && _heights[index] is var height and > 0 ? height : fallback;

  /// <summary>Records an item's measurement; anything below one pixel counts as one.</summary>
  public void Set(int index, int height) {
    if (_heights[index] <= 0)
      --_unmeasured;

    _heights[index] = Math.Max(1, height);
  }

  /// <summary>Forgets every measurement, for a list of <paramref name="count"/> items.</summary>
  public void Reset(int count) {
    _heights.Clear();
    for (var i = 0; i < count; ++i)
      _heights.Add(0);

    _unmeasured = count;
  }

  /// <summary>Follows one change of the items, so the heights stay with the items they belong to.</summary>
  public void Apply(ListChangedEventArgs e, int count) {
    switch (e.ChangeType) {
      case ListChangeType.Added:
        _heights.Insert(e.Index, 0);
        ++_unmeasured;
        break;

      case ListChangeType.Removed:
        if (_heights[e.Index] <= 0)
          --_unmeasured;

        _heights.RemoveAt(e.Index);
        break;

      case ListChangeType.Replaced:
        if (_heights[e.Index] > 0)
          ++_unmeasured;

        _heights[e.Index] = 0;
        break;

      case ListChangeType.Moved: {
          var height = _heights[e.OldIndex];
          _heights.RemoveAt(e.OldIndex);
          _heights.Insert(e.Index, height);
          break;
        }

      default:
        this.Reset(count);
        break;
    }
  }
}

/// <summary>
/// Keeps an item list in culture order by its display text — the <c>Sorted</c> property of the list
/// controls. Items are placed with <see cref="ObservableList{T}.Move"/>, one notification per item that
/// actually moves, so selection, check states and measured heights follow their items through the
/// controls' ordinary change handling rather than being rebuilt.
/// </summary>
internal static class ItemSorting {
  /// <summary>The order Windows Forms sorts list items in: the current culture, case-sensitive.</summary>
  public static int Compare(string left, string right) => string.Compare(left, right, StringComparison.CurrentCulture);

  /// <summary>
  /// Moves the item at <paramref name="index"/> to its place among the others, which are already in
  /// order; it goes after any equal ones, so items added in sequence keep that sequence among equals.
  /// </summary>
  public static void Place<T>(ObservableList<T> items, int index, Func<T, string> text) {
    var key = text(items[index]) ?? string.Empty;
    var low = 0;
    var high = items.Count - 1; // the positions of the others, with the item itself left out
    while (low < high) {
      var middle = (low + high) >>> 1;
      var other = middle < index ? middle : middle + 1;
      if (Compare(text(items[other]) ?? string.Empty, key) > 0)
        high = middle;
      else
        low = middle + 1;
    }

    if (low != index)
      items.Move(index, low);
  }

  /// <summary>Sorts the whole list in place, stably, by insertion through <see cref="ObservableList{T}.Move"/>.</summary>
  public static void SortAll<T>(ObservableList<T> items, Func<T, string> text) {
    for (var i = 1; i < items.Count; ++i) {
      var key = text(items[i]) ?? string.Empty;
      if (Compare(text(items[i - 1]) ?? string.Empty, key) <= 0)
        continue; // already after its predecessor: the common case of an almost-sorted list

      var low = 0;
      var high = i;
      while (low < high) {
        var middle = (low + high) >>> 1;
        if (Compare(text(items[middle]) ?? string.Empty, key) > 0)
          high = middle;
        else
          low = middle + 1;
      }

      items.Move(i, low);
    }
  }
}
