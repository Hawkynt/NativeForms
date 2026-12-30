using System.Collections;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

// The WinForms members of a group beyond its header parts: its key, list, items and text alignments.
public sealed partial class ListViewGroup {
  /// <summary>The group's key, as WinForms' <c>Name</c>; empty (the default) is no key. It is never painted.</summary>
  public string Name {
    get => field;
    set => field = value ?? string.Empty;
  } = string.Empty;

  /// <summary>The list the group is one of the <see cref="ListView.Groups"/> of, or <see langword="null"/>.</summary>
  public ListView? ListView => this.AttachedOwner;

  /// <summary>
  /// Where the header caption (and its subtitle) sits across the row: <see cref="ContentAlignment.MiddleLeft"/> (the
  /// default), centred or right, as WinForms' <c>HeaderAlignment</c>; only the column of the value counts.
  /// </summary>
  public ContentAlignment HeaderAlignment {
    get => field;
    set => this.SetAlignment(ref field, value, layout: false);
  } = ContentAlignment.MiddleLeft;

  /// <summary>Where the <see cref="Footer"/> text sits across its row, as WinForms' <c>FooterAlignment</c>.</summary>
  public ContentAlignment FooterAlignment {
    get => field;
    set => this.SetAlignment(ref field, value, layout: false);
  } = ContentAlignment.MiddleLeft;

  /// <summary>
  /// The items of the group's list that are in the group, in list order, as WinForms' <c>Items</c>. Adding an item
  /// puts it in the group (<see cref="ListViewItem.Group"/>), removing one takes it out; the item still has to be in
  /// the list's <see cref="ListView.Items"/> to show, and a group in no list counts none.
  /// </summary>
  public GroupItemCollection Items => new(this);

  private void SetAlignment(ref ContentAlignment field, ContentAlignment value, bool layout) {
    // Only the column counts: a header or footer is one line.
    value = (ContentAlignment)((int)ContentAlignment.MiddleLeft + ((int)value % 3));
    if (field == value)
      return;

    field = value;
    this.AttachedOwner?.OnGroupChanged(this, layout, collapsedStateChanged: false);
  }

  /// <summary>A group's <see cref="Items"/>: a live view of its list's items whose <see cref="ListViewItem.Group"/> it is.</summary>
  public readonly struct GroupItemCollection : IReadOnlyList<ListViewItem> {
    private readonly ListViewGroup _group;

    internal GroupItemCollection(ListViewGroup group) => _group = group;

    private IReadOnlyList<ListViewItem> All => _group.AttachedOwner?.Items ?? (IReadOnlyList<ListViewItem>)[];

    /// <summary>The number of the list's items in the group.</summary>
    public int Count {
      get {
        var count = 0;
        var all = this.All;
        for (var i = 0; i < all.Count; ++i)
          if (ReferenceEquals(all[i].Group, _group))
            ++count;
        return count;
      }
    }

    /// <summary>The <paramref name="index"/>th of the list's items in the group.</summary>
    public ListViewItem this[int index] {
      get {
        var all = this.All;
        for (var i = 0; i < all.Count; ++i)
          if (ReferenceEquals(all[i].Group, _group) && index-- == 0)
            return all[i];
        throw new ArgumentOutOfRangeException(nameof(index));
      }
    }

    /// <summary>Puts <paramref name="item"/> in the group and returns it.</summary>
    public ListViewItem Add(ListViewItem item) {
      ArgumentNullException.ThrowIfNull(item);
      item.Group = _group;
      return item;
    }

    /// <summary>Puts every item in the group.</summary>
    public void AddRange(params ListViewItem[] items) {
      ArgumentNullException.ThrowIfNull(items);
      foreach (var item in items)
        this.Add(item);
    }

    /// <summary>Takes <paramref name="item"/> out of the group, if it is in it.</summary>
    public void Remove(ListViewItem item) {
      ArgumentNullException.ThrowIfNull(item);
      if (ReferenceEquals(item.Group, _group))
        item.Group = null;
    }

    /// <summary>Takes every item of the list out of the group.</summary>
    public void Clear() {
      var all = this.All;
      for (var i = 0; i < all.Count; ++i)
        if (ReferenceEquals(all[i].Group, _group))
          all[i].Group = null;
    }

    /// <summary>Whether <paramref name="item"/> is in the group.</summary>
    public bool Contains(ListViewItem? item) => item is not null && ReferenceEquals(item.Group, _group);

    /// <summary>The position of <paramref name="item"/> among the group's items, or -1.</summary>
    public int IndexOf(ListViewItem? item) {
      var all = this.All;
      var position = 0;
      for (var i = 0; i < all.Count; ++i)
        if (ReferenceEquals(all[i].Group, _group)) {
          if (ReferenceEquals(all[i], item))
            return position;
          ++position;
        }
      return -1;
    }

    /// <inheritdoc/>
    public IEnumerator<ListViewItem> GetEnumerator() {
      var all = this.All;
      for (var i = 0; i < all.Count; ++i)
        if (ReferenceEquals(all[i].Group, _group))
          yield return all[i];
    }

    IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();
  }
}
