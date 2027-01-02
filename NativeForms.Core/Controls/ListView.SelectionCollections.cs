using System.Collections;

namespace Hawkynt.NativeForms;

// The selected and checked rows as WinForms hands them out: live views with its lookups, and on the selected
// indices the Add/Remove/Clear that select and deselect rows.
public partial class ListView {
  /// <summary>Selects or deselects one row by index, as a <see cref="ListViewItem.Selected"/> write does (also in <see cref="VirtualMode"/>).</summary>
  private void SetIndexSelected(int index, bool value) {
    if (value) {
      _focusedIndex = index;
      _anchorIndex = index;
      if (!this.MultiSelect)
        this.FinishSelectionGesture(this.SelectOnlyCore(index));
      else if (!this.IsSelected(index))
        this.FinishSelectionGesture(this.ToggleCore(index));
    } else if (this.IsSelected(index))
      this.FinishSelectionGesture(this.ToggleCore(index));
  }

  /// <summary>The first of <paramref name="items"/> whose <see cref="ListViewItem.Name"/> is <paramref name="key"/>, ignoring case, or -1 for none or an empty key.</summary>
  private static int KeyIndex(IReadOnlyList<ListViewItem> items, string? key) {
    if (string.IsNullOrEmpty(key))
      return -1;

    for (var i = 0; i < items.Count; ++i)
      if (string.Equals(items[i].Name, key, StringComparison.OrdinalIgnoreCase))
        return i;
    return -1;
  }

  private static void CopyInto<T>(IReadOnlyList<T> items, Array array, int index) {
    ArgumentNullException.ThrowIfNull(array);
    for (var i = 0; i < items.Count; ++i)
      array.SetValue(items[i], index + i);
  }

  /// <summary>The selected row indices, sorted ascending, as WinForms' <c>ListView.SelectedIndexCollection</c>.</summary>
  public sealed partial class SelectedIndexCollection : IReadOnlyList<int>, ICollection {
    private readonly ListView _owner;

    /// <summary>The selected indices of <paramref name="owner"/>; the same as its <see cref="SelectedIndices"/>.</summary>
    public SelectedIndexCollection(ListView owner) => _owner = owner ?? throw new ArgumentNullException(nameof(owner));

    /// <summary>The number of selected rows.</summary>
    public int Count => _owner._selectedIndices.Count;

    /// <summary>The <paramref name="index"/>th selected row.</summary>
    public int this[int index] => _owner._selectedIndices[index];

    /// <summary>Always <see langword="false"/>: <see cref="Add"/>, <see cref="Remove"/> and <see cref="Clear"/> change the selection, as in WinForms.</summary>
    public bool IsReadOnly => false;

    /// <summary>Whether row <paramref name="selectedIndex"/> is selected.</summary>
    public bool Contains(int selectedIndex) => _owner.IsSelected(selectedIndex);

    /// <summary>The position of row <paramref name="selectedIndex"/> among the selected ones, or -1.</summary>
    public int IndexOf(int selectedIndex) => _owner._selectedIndices.BinarySearch(selectedIndex) is >= 0 and var position ? position : -1;

    /// <summary>Selects row <paramref name="itemIndex"/> (alone, without <see cref="MultiSelect"/>) and returns the number of selected rows.</summary>
    /// <exception cref="ArgumentOutOfRangeException">No such row.</exception>
    public int Add(int itemIndex) {
      this.CheckRow(itemIndex);
      _owner.SetIndexSelected(itemIndex, true);
      return this.Count;
    }

    /// <summary>Deselects row <paramref name="itemIndex"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">No such row.</exception>
    public void Remove(int itemIndex) {
      this.CheckRow(itemIndex);
      _owner.SetIndexSelected(itemIndex, false);
    }

    /// <summary>Deselects every row.</summary>
    public void Clear() => _owner.FinishSelectionGesture(_owner.ClearSelectionCore());

    /// <summary>Copies the selected indices into <paramref name="array"/> from <paramref name="index"/> on.</summary>
    public void CopyTo(Array array, int index) => CopyInto(this, array, index);

    /// <inheritdoc/>
    public IEnumerator<int> GetEnumerator() {
      for (var i = 0; i < this.Count; ++i)
        yield return this[i];
    }

    private void CheckRow(int itemIndex) {
      ArgumentOutOfRangeException.ThrowIfNegative(itemIndex);
      ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(itemIndex, _owner.RowSourceCount);
    }

    IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();
    bool ICollection.IsSynchronized => false;
    object ICollection.SyncRoot => this;
  }

  /// <summary>The selected items, in index order, as WinForms' <c>ListView.SelectedListViewItemCollection</c>.</summary>
  public sealed partial class SelectedListViewItemCollection : IReadOnlyList<ListViewItem>, ICollection {
    private readonly ListView _owner;

    /// <summary>The selected items of <paramref name="owner"/>; the same as its <see cref="SelectedItems"/>.</summary>
    public SelectedListViewItemCollection(ListView owner) => _owner = owner ?? throw new ArgumentNullException(nameof(owner));

    /// <summary>The selected indices, made with the first ask; <see cref="SelectedIndices"/> hands them out.</summary>
    internal SelectedIndexCollection Indices => field ??= new(_owner);

    /// <summary>The number of selected items.</summary>
    public int Count => _owner._selectedIndices.Count;

    /// <summary>The <paramref name="index"/>th selected item.</summary>
    public ListViewItem this[int index] => _owner.Items[_owner._selectedIndices[index]];

    /// <summary>The first selected item whose <see cref="ListViewItem.Name"/> is <paramref name="key"/> (ignoring case), or <see langword="null"/>.</summary>
    public ListViewItem? this[string? key] => KeyIndex(this, key) is >= 0 and var index ? this[index] : null;

    /// <summary>Always <see langword="true"/>, as in WinForms; select through the items or <see cref="SelectedIndices"/>.</summary>
    public bool IsReadOnly => true;

    /// <summary>Whether <paramref name="item"/> is selected.</summary>
    public bool Contains(ListViewItem? item) => this.IndexOf(item) >= 0;

    /// <summary>The position of <paramref name="item"/> among the selected items, or -1.</summary>
    public int IndexOf(ListViewItem? item) {
      if (item is null || !ReferenceEquals(item.Owner, _owner))
        return -1;

      return _owner.Items.IndexOf(item) is >= 0 and var row ? this.Indices.IndexOf(row) : -1;
    }

    /// <summary>The position of the first selected item keyed <paramref name="key"/> (ignoring case), or -1.</summary>
    public int IndexOfKey(string? key) => KeyIndex(this, key);

    /// <summary>Whether a selected item is keyed <paramref name="key"/> (ignoring case).</summary>
    public bool ContainsKey(string? key) => this.IndexOfKey(key) >= 0;

    /// <summary>Deselects every item.</summary>
    public void Clear() => this.Indices.Clear();

    /// <summary>Copies the selected items into <paramref name="array"/> from <paramref name="index"/> on.</summary>
    public void CopyTo(Array array, int index) => CopyInto(this, array, index);

    /// <inheritdoc/>
    public IEnumerator<ListViewItem> GetEnumerator() {
      for (var i = 0; i < this.Count; ++i)
        yield return this[i];
    }

    IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();
    bool ICollection.IsSynchronized => false;
    object ICollection.SyncRoot => this;
  }

  /// <summary>The checked item indices, sorted ascending, as WinForms' <c>ListView.CheckedIndexCollection</c>.</summary>
  public sealed partial class CheckedIndexCollection : IReadOnlyList<int>, ICollection {
    private readonly ListView _owner;

    /// <summary>The checked indices of <paramref name="owner"/>; the same as its <see cref="CheckedIndices"/>.</summary>
    public CheckedIndexCollection(ListView owner) => _owner = owner ?? throw new ArgumentNullException(nameof(owner));

    /// <summary>The number of checked items.</summary>
    public int Count {
      get {
        var count = 0;
        var items = _owner.Items;
        for (var i = 0; i < items.Count; ++i)
          if (items[i].Checked)
            ++count;

        return count;
      }
    }

    /// <summary>The index of the <paramref name="index"/>th checked item.</summary>
    public int this[int index] {
      get {
        var items = _owner.Items;
        for (var i = 0; i < items.Count; ++i)
          if (items[i].Checked && index-- == 0)
            return i;

        throw new ArgumentOutOfRangeException(nameof(index));
      }
    }

    /// <summary>Always <see langword="true"/>, as in WinForms; check through the items.</summary>
    public bool IsReadOnly => true;

    /// <summary>Whether the item at <paramref name="checkedIndex"/> is checked.</summary>
    public bool Contains(int checkedIndex) => checkedIndex >= 0 && checkedIndex < _owner.Items.Count && _owner.Items[checkedIndex].Checked;

    /// <summary>The position of item <paramref name="checkedIndex"/> among the checked ones, or -1.</summary>
    public int IndexOf(int checkedIndex) {
      if (!this.Contains(checkedIndex))
        return -1;

      var position = 0;
      for (var i = 0; i < checkedIndex; ++i)
        if (_owner.Items[i].Checked)
          ++position;
      return position;
    }

    /// <summary>Copies the checked indices into <paramref name="array"/> from <paramref name="index"/> on.</summary>
    public void CopyTo(Array array, int index) => CopyInto(this, array, index);

    /// <inheritdoc/>
    public IEnumerator<int> GetEnumerator() {
      for (var i = 0; i < _owner.Items.Count; ++i)
        if (_owner.Items[i].Checked)
          yield return i;
    }

    IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();
    bool ICollection.IsSynchronized => false;
    object ICollection.SyncRoot => this;
  }

  /// <summary>The checked items, in index order, as WinForms' <c>ListView.CheckedListViewItemCollection</c>.</summary>
  public sealed partial class CheckedListViewItemCollection : IReadOnlyList<ListViewItem>, ICollection {
    private readonly ListView _owner;

    /// <summary>The checked items of <paramref name="owner"/>; the same as its <see cref="CheckedItems"/>.</summary>
    public CheckedListViewItemCollection(ListView owner) => _owner = owner ?? throw new ArgumentNullException(nameof(owner));

    /// <summary>The number of checked items.</summary>
    public int Count => _owner.CheckedIndices.Count;

    /// <summary>The <paramref name="index"/>th checked item.</summary>
    public ListViewItem this[int index] => _owner.Items[_owner.CheckedIndices[index]];

    /// <summary>The first checked item whose <see cref="ListViewItem.Name"/> is <paramref name="key"/> (ignoring case), or <see langword="null"/>.</summary>
    public ListViewItem? this[string? key] => KeyIndex(this, key) is >= 0 and var index ? this[index] : null;

    /// <summary>Always <see langword="true"/>, as in WinForms; check through the items.</summary>
    public bool IsReadOnly => true;

    /// <summary>Whether <paramref name="item"/> is a checked item of this list.</summary>
    public bool Contains(ListViewItem? item) => item is not null && item.Checked && ReferenceEquals(item.Owner, _owner);

    /// <summary>The position of <paramref name="item"/> among the checked items, or -1.</summary>
    public int IndexOf(ListViewItem? item)
        => this.Contains(item) && _owner.Items.IndexOf(item!) is >= 0 and var row ? _owner.CheckedIndices.IndexOf(row) : -1;

    /// <summary>The position of the first checked item keyed <paramref name="key"/> (ignoring case), or -1.</summary>
    public int IndexOfKey(string? key) => KeyIndex(this, key);

    /// <summary>Whether a checked item is keyed <paramref name="key"/> (ignoring case).</summary>
    public bool ContainsKey(string? key) => this.IndexOfKey(key) >= 0;

    /// <summary>Copies the checked items into <paramref name="array"/> from <paramref name="index"/> on.</summary>
    public void CopyTo(Array array, int index) => CopyInto(this, array, index);

    /// <inheritdoc/>
    public IEnumerator<ListViewItem> GetEnumerator() {
      for (var i = 0; i < _owner.Items.Count; ++i)
        if (_owner.Items[i].Checked)
          yield return _owner.Items[i];
    }

    IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();
    bool ICollection.IsSynchronized => false;
    object ICollection.SyncRoot => this;
  }
}
