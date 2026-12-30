using System.Collections;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// The ordered set of items a strip (or a drop-down) hosts. Mutations and item-state changes raise
/// <see cref="Changed"/>, which the hosting strip turns into a repaint — the collection itself never
/// touches a surface, so the same item tree serves menu bars, drop-downs, toolbars and status bars.
/// </summary>
/// <remarks>
/// Items are also found by their <see cref="ToolStripItem.Name"/>: <c>Items["saveButton"]</c>,
/// <see cref="ContainsKey"/>, <see cref="IndexOfKey"/> and <see cref="Find"/> compare names ignoring case,
/// as Windows Forms does.
/// </remarks>
public sealed partial class ToolStripItemCollection : IReadOnlyList<ToolStripItem> {
  private readonly List<ToolStripItem> _items = [];

  /// <summary>Whether the collection only lists its items, leaving them where they are (<see cref="ToolStripItemCollection(IToolStrip, ToolStripItem[])"/>).</summary>
  private readonly bool _listsOnly;

  /// <summary>Creates a collection that belongs to nothing — a strip or drop-down passes itself instead.</summary>
  public ToolStripItemCollection() { }

  /// <summary>
  /// Creates a list of <paramref name="value"/> for <paramref name="owner"/>, as Windows Forms'
  /// <c>ToolStripItemCollection(ToolStrip, ToolStripItem[])</c> does: the items stay on the strip they are on, and
  /// adding or removing items here does not move them; it is a strip's own <c>Items</c> that holds them.
  /// </summary>
  /// <param name="owner">The strip the list is about.</param>
  /// <param name="value">The items, in order.</param>
  /// <exception cref="ArgumentNullException"><paramref name="owner"/> or <paramref name="value"/> is null.</exception>
  public ToolStripItemCollection(IToolStrip owner, ToolStripItem[] value) {
    ArgumentNullException.ThrowIfNull(owner);
    ArgumentNullException.ThrowIfNull(value);
    _listsOnly = true;
    this.AddRange(value);
  }

  /// <summary>Creates the collection of <paramref name="host"/>.</summary>
  internal ToolStripItemCollection(IToolStrip host) => this.Host = host;

  /// <summary>Raised when items are added/removed or an item's visual state changes.</summary>
  internal event EventHandler? Changed;

  /// <summary>The hosting strip's <c>ImageList</c> (<see cref="ToolStrip.ImageList"/>, <see cref="MenuStrip.ImageList"/>,
  /// <see cref="StatusStrip.ImageList"/>), which items without their own list draw from; a change repaints the strip.</summary>
  internal ImageList? ImageList {
    get => field;
    set {
      if (ReferenceEquals(field, value))
        return;

      field = value;
      this.NotifyItemChanged();
    }
  }

  /// <summary>The strip or drop-down whose items these are, or <see langword="null"/> for a loose list.</summary>
  internal IToolStrip? Host { get; }

  /// <summary>The number of items, including invisible ones.</summary>
  public int Count => _items.Count;

  /// <summary>The item at <paramref name="index"/>.</summary>
  public ToolStripItem this[int index] => _items[index];

  /// <summary>The first item whose <see cref="ToolStripItem.Name"/> is <paramref name="key"/> (ignoring case),
  /// or <see langword="null"/> when there is none.</summary>
  public ToolStripItem? this[string key] => this.IndexOfKey(key) is var index and >= 0 ? _items[index] : null;

  /// <summary>Appends an item and returns its index.</summary>
  public int Add(ToolStripItem item) {
    ArgumentNullException.ThrowIfNull(item);
    if (!_listsOnly)
      item.Collection?.Remove(item);
    _items.Add(item);
    this.Adopt(item);
    this.NotifyItemChanged();
    return _items.Count - 1;
  }

  /// <summary>Appends the owning strip's default item with caption <paramref name="text"/> and returns it
  /// (see <see cref="Add(string?, IImage?, EventHandler?)"/>).</summary>
  public ToolStripItem Add(string? text) => this.Add(text, null, null);

  /// <summary>Appends the owning strip's default item showing <paramref name="image"/> and returns it
  /// (see <see cref="Add(string?, IImage?, EventHandler?)"/>).</summary>
  public ToolStripItem Add(IImage? image) => this.Add(null, image, null);

  /// <summary>Appends the owning strip's default item with a caption and an icon and returns it
  /// (see <see cref="Add(string?, IImage?, EventHandler?)"/>).</summary>
  public ToolStripItem Add(string? text, IImage? image) => this.Add(text, image, null);

  /// <summary>
  /// Appends the item the owning strip creates by default and returns it, as Windows Forms does: a
  /// <see cref="ToolStripButton"/> on a <see cref="ToolStrip"/> or a plain <see cref="ToolStripDropDown"/>,
  /// a <see cref="ToolStripMenuItem"/> on a <see cref="MenuStrip"/>, a <see cref="ContextMenuStrip"/> or a
  /// menu item's drop-down, a <see cref="ToolStripStatusLabel"/> on a <see cref="StatusStrip"/>; the text
  /// <c>"-"</c> makes a <see cref="ToolStripSeparator"/> everywhere. A collection that belongs to no strip
  /// creates a button.
  /// </summary>
  /// <param name="text">The caption; <see langword="null"/> for none.</param>
  /// <param name="image">The icon; <see langword="null"/> for none.</param>
  /// <param name="onClick">Subscribed to <see cref="ToolStripItem.Click"/>; <see langword="null"/> for none.</param>
  public ToolStripItem Add(string? text, IImage? image, EventHandler? onClick) {
    var item = this.Host is { } host ? host.CreateDefaultItem(text, image, onClick) : ToolStripItemFactory.CreateButtonItem(text, image, onClick);
    this.Add(item);
    return item;
  }

  /// <summary>Moves every item of <paramref name="items"/> here, in order, with a single change notification.</summary>
  public void AddRange(ToolStripItemCollection items) {
    ArgumentNullException.ThrowIfNull(items);
    this.AddRange(items._items.ToArray());
  }

  /// <summary>Appends several items with a single change notification.</summary>
  public void AddRange(params ToolStripItem[] items) {
    ArgumentNullException.ThrowIfNull(items);
    foreach (var item in items) {
      if (!_listsOnly)
        item.Collection?.Remove(item);
      _items.Add(item);
      this.Adopt(item);
    }

    this.NotifyItemChanged();
  }

  /// <summary>Inserts an item at <paramref name="index"/>.</summary>
  public void Insert(int index, ToolStripItem item) {
    ArgumentNullException.ThrowIfNull(item);
    if (!_listsOnly && item.Collection is { } previous) {
      if (ReferenceEquals(previous, this) && _items.IndexOf(item) is var at and >= 0 && at < index)
        --index;

      previous.Remove(item);
    }

    _items.Insert(index, item);
    this.Adopt(item);
    this.NotifyItemChanged();
  }

  /// <summary>Removes an item; a no-op when it is not present.</summary>
  public void Remove(ToolStripItem item) {
    if (!_items.Remove(item))
      return;

    this.Release(item);
    this.NotifyItemChanged();
  }

  /// <summary>Removes the item at <paramref name="index"/>.</summary>
  public void RemoveAt(int index) {
    var item = _items[index];
    _items.RemoveAt(index);
    this.Release(item);
    this.NotifyItemChanged();
  }

  /// <summary>Removes the first item named <paramref name="key"/>; a no-op when there is none.</summary>
  public void RemoveByKey(string key) {
    if (this.IndexOfKey(key) is var index and >= 0)
      this.RemoveAt(index);
  }

  /// <summary>Removes all items.</summary>
  public void Clear() {
    if (_items.Count == 0)
      return;

    var removed = _items.ToArray();
    _items.Clear();
    foreach (var item in removed)
      this.Release(item);

    this.NotifyItemChanged();
  }

  /// <summary>The index of <paramref name="item"/>, or -1 when it is not present.</summary>
  public int IndexOf(ToolStripItem item) => _items.IndexOf(item);

  /// <summary>Whether <paramref name="item"/> is in the collection.</summary>
  public bool Contains(ToolStripItem item) => _items.Contains(item);

  /// <summary>Whether an item is named <paramref name="key"/> (ignoring case).</summary>
  public bool ContainsKey(string? key) => this.IndexOfKey(key) >= 0;

  /// <summary>The index of the first item named <paramref name="key"/> (ignoring case), or -1.</summary>
  public int IndexOfKey(string? key) {
    if (string.IsNullOrEmpty(key))
      return -1;

    for (var i = 0; i < _items.Count; ++i)
      if (string.Equals(_items[i].Name, key, StringComparison.OrdinalIgnoreCase))
        return i;

    return -1;
  }

  /// <summary>
  /// Every item named <paramref name="key"/> (ignoring case), in order; with
  /// <paramref name="searchAllChildren"/> the drop-down items of each item are searched too, depth first.
  /// </summary>
  public ToolStripItem[] Find(string key, bool searchAllChildren) {
    ArgumentException.ThrowIfNullOrEmpty(key);
    var found = new List<ToolStripItem>();
    Collect(this, key, searchAllChildren, found);
    return [.. found];

    static void Collect(ToolStripItemCollection items, string key, bool deep, List<ToolStripItem> found) {
      foreach (var item in items._items) {
        if (string.Equals(item.Name, key, StringComparison.OrdinalIgnoreCase))
          found.Add(item);

        if (deep && item is ToolStripDropDownItem { HasDropDownItems: true } parent)
          Collect(parent.DropDownItems, key, deep, found);
      }
    }
  }

  /// <summary>Copies the items into <paramref name="array"/> starting at <paramref name="index"/>.</summary>
  public void CopyTo(ToolStripItem[] array, int index) => _items.CopyTo(array, index);

  /// <summary>Whether the collection refuses changes: never for a strip's items, as in Windows Forms' own collections.</summary>
  public bool IsReadOnly => false;

  /// <inheritdoc/>
  public IEnumerator<ToolStripItem> GetEnumerator() => _items.GetEnumerator();

  /// <inheritdoc/>
  IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();

  /// <summary>Bubbles a structural or item-state change to the hosting strip.</summary>
  internal void NotifyItemChanged() => this.Changed?.Invoke(this, EventArgs.Empty);

  /// <summary>Raised when the text of an item that is a live region changed (<see cref="ToolStripStatusLabel.LiveSetting"/>).</summary>
  internal event EventHandler<ToolStripStatusLabel>? LiveRegionChanged;

  /// <summary>Tells the hosting strip a live item's text changed, so it announces it.</summary>
  internal void NotifyLiveRegion(ToolStripStatusLabel item) => this.LiveRegionChanged?.Invoke(this, item);

  /// <summary>
  /// Moves <paramref name="item"/> from whatever collection holds it to <paramref name="index"/> here (the
  /// end for -1) — the move <see cref="ToolStripManager.Merge(IToolStrip, IToolStrip)"/> makes. Returns the
  /// index it landed on.
  /// </summary>
  internal int MoveIn(ToolStripItem item, int index = -1) {
    if (index < 0 || index > _items.Count)
      index = _items.Count;

    this.Insert(index, item);
    return _items.IndexOf(item);
  }

  /// <summary>Takes <paramref name="item"/> in: it now belongs here, and its strip hears of it.</summary>
  private void Adopt(ToolStripItem item) {
    if (_listsOnly)
      return;

    var before = item.Owner;
    item.Collection = this;
    this.Host?.OnItemAdded(item);
    if (!ReferenceEquals(before, item.Owner))
      item.RaiseOwnerChanged(before);
  }

  /// <summary>Lets <paramref name="item"/> go after it left the list.</summary>
  private void Release(ToolStripItem item) {
    if (_listsOnly || !ReferenceEquals(item.Collection, this))
      return;

    var before = item.Owner;
    item.Collection = null;
    this.Host?.OnItemRemoved(item);
    if (before is not null)
      item.RaiseOwnerChanged(before);
  }
}
