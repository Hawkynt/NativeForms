namespace Hawkynt.NativeForms.WinForms.Collections;

/// <summary>
/// The methods of <see cref="List{T}"/> code calls on a collection that is a <see cref="List{T}"/> in the original and an
/// <see cref="IList{T}"/> of its own in the toolkit, such as the points of a chart. A namespace of its own keeps them apart
/// from the extension methods an application has for its lists.
/// </summary>
public static class ListCompat {
  extension<T>(IList<T> list) {
    /// <summary>The first item that matches, or the default value.</summary>
    public T? Find(Predicate<T> match) => list.FindIndex(match) is >= 0 and var index ? list[index] : default;

    /// <summary>The last item that matches, or the default value.</summary>
    public T? FindLast(Predicate<T> match) {
      ArgumentNullException.ThrowIfNull(match);
      for (var i = list.Count - 1; i >= 0; --i)
        if (match(list[i]))
          return list[i];
      return default;
    }

    /// <summary>The items that match.</summary>
    public List<T> FindAll(Predicate<T> match) => new List<T>(list).FindAll(match);

    /// <summary>The index of the first item that matches, or -1.</summary>
    public int FindIndex(Predicate<T> match) {
      ArgumentNullException.ThrowIfNull(match);
      for (var i = 0; i < list.Count; ++i)
        if (match(list[i]))
          return i;
      return -1;
    }

    /// <summary>Whether an item matches.</summary>
    public bool Exists(Predicate<T> match) => list.FindIndex(match) >= 0;

    /// <summary>Whether every item matches.</summary>
    public bool TrueForAll(Predicate<T> match) => new List<T>(list).TrueForAll(match);

    /// <summary>Calls <paramref name="action"/> with every item.</summary>
    public void ForEach(Action<T> action) => new List<T>(list).ForEach(action);

    /// <summary>What <paramref name="converter"/> makes of every item.</summary>
    public List<TOutput> ConvertAll<TOutput>(Converter<T, TOutput> converter) => new List<T>(list).ConvertAll(converter);

    /// <summary>A copy of <paramref name="count"/> items from <paramref name="index"/> on.</summary>
    public List<T> GetRange(int index, int count) => new List<T>(list).GetRange(index, count);

    /// <summary>Removes every item that matches; returns how many there were.</summary>
    public int RemoveAll(Predicate<T> match) {
      ArgumentNullException.ThrowIfNull(match);
      var removed = 0;
      for (var i = list.Count - 1; i >= 0; --i)
        if (match(list[i])) {
          list.RemoveAt(i);
          ++removed;
        }

      return removed;
    }

    /// <summary>Removes <paramref name="count"/> items from <paramref name="index"/> on.</summary>
    public void RemoveRange(int index, int count) {
      ArgumentOutOfRangeException.ThrowIfNegative(index);
      ArgumentOutOfRangeException.ThrowIfNegative(count);
      ArgumentOutOfRangeException.ThrowIfGreaterThan(index + count, list.Count, nameof(count));
      while (count-- > 0)
        list.RemoveAt(index);
    }

    /// <summary>Adds several items at the end.</summary>
    public void AddRange(IEnumerable<T> items) => list.InsertRange(list.Count, items);

    /// <summary>Inserts several items at <paramref name="index"/>.</summary>
    public void InsertRange(int index, IEnumerable<T> items) {
      ArgumentNullException.ThrowIfNull(items);
      foreach (var item in new List<T>(items))
        list.Insert(index++, item);
    }

    /// <summary>Puts the items into order.</summary>
    public void Sort() => list.Sort((IComparer<T>?)null);

    /// <summary>Puts the items into order.</summary>
    public void Sort(IComparer<T>? comparer) => Reorder(list, items => items.Sort(comparer));

    /// <summary>Puts the items into order.</summary>
    public void Sort(Comparison<T> comparison) => Reorder(list, items => items.Sort(comparison));

    /// <summary>Turns the order of the items round: the original's <c>Reverse</c>, which LINQ has another meaning for.</summary>
    public void ReverseItems() => Reorder(list, static items => items.Reverse());
  }

  // An item belongs to one collection at a time, so none may be in it twice while they move.
  private static void Reorder<T>(IList<T> list, Action<List<T>> change) {
    var items = new List<T>(list);
    change(items);
    list.Clear();
    foreach (var item in items)
      list.Add(item);
  }
}
