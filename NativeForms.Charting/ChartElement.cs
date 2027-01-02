using System.Collections;

namespace Hawkynt.NativeForms.Charting;

/// <summary>
/// Something a <see cref="Chart"/> is made of: a series, a point, an area, an axis, a legend or a title.
/// A change to one marks the chart's cached geometry stale and repaints it, so the paint path itself
/// never measures or lays anything out.
/// </summary>
public abstract class ChartElement {
  private object? _parent;

  /// <summary>Any value the application wants to keep with the element.</summary>
  public object? Tag { get; set; }

  /// <summary>The chart the element belongs to, or <see langword="null"/> while it is not in one.</summary>
  public Chart? Chart {
    get {
      for (var at = _parent; at is not null;)
        switch (at) {
          case Chart chart:
            return chart;
          case ChartElement element:
            at = element._parent;
            break;
          default:
            return null;
        }

      return null;
    }
  }

  /// <summary>The chart or element that holds this one.</summary>
  internal object? Parent {
    get => _parent;
    set => _parent = value;
  }

  /// <summary>The element changed in a way that moves geometry: the chart lays itself out again.</summary>
  private protected virtual void Changed() => this.Chart?.ModelChanged();

  /// <summary>The element changed only in how it is painted: the chart repaints from its cached geometry.</summary>
  private protected void Repaint() => this.Chart?.Invalidate();
}

/// <summary>An element a series or a point refers to by name: an area, a legend, a title, a series.</summary>
public abstract class ChartNamedElement : ChartElement {
  /// <summary>The name other elements refer to it by (<see cref="ChartSeries.ChartArea"/>, <see cref="ChartSeries.Legend"/>).</summary>
  public string Name {
    get => field;
    set {
      value ??= string.Empty;
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  } = string.Empty;

  /// <inheritdoc/>
  public override string ToString() => this.Name;
}

/// <summary>
/// The ordered elements of one kind a chart or a series holds. Adding an element adopts it (its changes
/// reach the chart), removing it lets it go; every change lays the chart out again.
/// </summary>
/// <typeparam name="T">The element type.</typeparam>
public class ChartElementCollection<T> : IList<T>, IReadOnlyList<T> where T : ChartElement {
  private readonly List<T> _items = [];
  private readonly object _owner;

  internal ChartElementCollection(object owner) => _owner = owner;

  /// <summary>How many elements there are.</summary>
  public int Count => _items.Count;

  /// <inheritdoc/>
  public bool IsReadOnly => false;

  /// <summary>The element at <paramref name="index"/>.</summary>
  public T this[int index] {
    get => _items[index];
    set {
      ArgumentNullException.ThrowIfNull(value);
      var old = _items[index];
      if (ReferenceEquals(old, value))
        return;

      this.Release(old);
      this.Adopt(value);
      _items[index] = value;
      this.OnChanged();
    }
  }

  /// <summary>The elements as a span-friendly list, for loops that must not allocate an enumerator.</summary>
  internal List<T> Items => _items;

  /// <summary>Adds an element at the end.</summary>
  public void Add(T item) {
    ArgumentNullException.ThrowIfNull(item);
    this.Adopt(item);
    _items.Add(item);
    this.OnChanged();
  }

  /// <summary>Adds an element at the end and returns it.</summary>
  public T Append(T item) {
    this.Add(item);
    return item;
  }

  /// <summary>Adds several elements at the end.</summary>
  public void AddRange(IEnumerable<T> items) {
    ArgumentNullException.ThrowIfNull(items);
    foreach (var item in items) {
      ArgumentNullException.ThrowIfNull(item);
      this.Adopt(item);
      _items.Add(item);
    }

    this.OnChanged();
  }

  /// <summary>Inserts an element at <paramref name="index"/>.</summary>
  public void Insert(int index, T item) {
    ArgumentNullException.ThrowIfNull(item);
    this.Adopt(item);
    _items.Insert(index, item);
    this.OnChanged();
  }

  /// <summary>Removes an element; <see langword="false"/> when it was not here.</summary>
  public bool Remove(T item) {
    if (!_items.Remove(item))
      return false;

    this.Release(item);
    this.OnChanged();
    return true;
  }

  /// <summary>Removes the element at <paramref name="index"/>.</summary>
  public void RemoveAt(int index) {
    var item = _items[index];
    _items.RemoveAt(index);
    this.Release(item);
    this.OnChanged();
  }

  /// <summary>Removes every element.</summary>
  public void Clear() {
    if (_items.Count == 0)
      return;

    foreach (var item in _items)
      this.Release(item);
    _items.Clear();
    this.OnChanged();
  }

  /// <summary>The index of an element, or -1.</summary>
  public int IndexOf(T item) => _items.IndexOf(item);

  /// <summary>Whether the element is here.</summary>
  public bool Contains(T item) => _items.Contains(item);

  /// <inheritdoc/>
  public void CopyTo(T[] array, int arrayIndex) => _items.CopyTo(array, arrayIndex);

  /// <summary>Enumerates the elements without allocating.</summary>
  public List<T>.Enumerator GetEnumerator() => _items.GetEnumerator();

  IEnumerator<T> IEnumerable<T>.GetEnumerator() => _items.GetEnumerator();

  IEnumerator IEnumerable.GetEnumerator() => _items.GetEnumerator();

  /// <summary>Makes the element the owner's. A list that owns nothing overrides these three.</summary>
  private protected virtual void Adopt(T item) {
    if (item.Parent is not null && !ReferenceEquals(item.Parent, _owner))
      throw new ArgumentException("The element already belongs to another chart or series.", nameof(item));

    item.Parent = _owner;
  }

  private protected virtual void Release(T item) {
    if (ReferenceEquals(item.Parent, _owner))
      item.Parent = null;
  }

  private protected virtual void OnChanged() {
    switch (_owner) {
      case Chart chart:
        chart.ModelChanged();
        break;
      case ChartElement element:
        element.Chart?.ModelChanged();
        break;
    }
  }
}

/// <summary>Chart elements that can also be found by <see cref="ChartNamedElement.Name"/>.</summary>
/// <typeparam name="T">The element type.</typeparam>
public class ChartNamedElementCollection<T> : ChartElementCollection<T> where T : ChartNamedElement {
  private readonly Func<T> _create;

  internal ChartNamedElementCollection(object owner, Func<T> create) : base(owner) => _create = create;

  /// <summary>The element named <paramref name="name"/>.</summary>
  /// <exception cref="ArgumentException">None has that name.</exception>
  public T this[string name] => this.FindByName(name) ?? throw new ArgumentException($"No element is named '{name}'.", nameof(name));

  /// <summary>Adds a new element named <paramref name="name"/> and returns it.</summary>
  public T Add(string name) {
    var item = _create();
    item.Name = name;
    this.Add(item);
    return item;
  }

  /// <summary>The element named <paramref name="name"/>, or <see langword="null"/>.</summary>
  public T? FindByName(string? name) {
    if (string.IsNullOrEmpty(name))
      return null;

    foreach (var item in this.Items)
      if (string.Equals(item.Name, name, StringComparison.Ordinal))
        return item;

    return null;
  }

  /// <summary>The index of the element named <paramref name="name"/>, or -1.</summary>
  public int IndexOf(string name) {
    for (var i = 0; i < this.Items.Count; ++i)
      if (string.Equals(this.Items[i].Name, name, StringComparison.Ordinal))
        return i;

    return -1;
  }
}
