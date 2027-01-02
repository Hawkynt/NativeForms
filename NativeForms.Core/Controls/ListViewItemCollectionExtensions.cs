using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>
/// The Windows Forms shapes of <c>ListView.ListViewItemCollection</c> on <see cref="ListView.Items"/>: items created from
/// a label, a key and an icon, and found or removed by their <see cref="ListViewItem.Name"/>, ignoring case.
/// <see cref="ItemByKey"/> is WinForms' <c>Items[key]</c>; the importer rewrites that indexer to it.
/// </summary>
public static class ListViewItemCollectionExtensions {
  extension(ObservableList<ListViewItem> items) {
    /// <summary>Appends an item with the label and returns it.</summary>
    public ListViewItem Add(string? text) => Append(items, Make(null, text));

    /// <summary>Appends an item with the label and icon index and returns it.</summary>
    public ListViewItem Add(string? text, int imageIndex) => Append(items, Make(null, text, imageIndex));

    /// <summary>Appends an item with the label and icon key and returns it.</summary>
    public ListViewItem Add(string? text, string? imageKey) => Append(items, Make(null, text, imageKey: imageKey));

    /// <summary>Appends an item with the key, label and icon index and returns it.</summary>
    public ListViewItem Add(string? key, string? text, int imageIndex) => Append(items, Make(key, text, imageIndex));

    /// <summary>Appends an item with the key, label and icon key and returns it.</summary>
    public ListViewItem Add(string? key, string? text, string? imageKey) => Append(items, Make(key, text, imageKey: imageKey));

    /// <summary>Inserts an item with the label at <paramref name="index"/> and returns it.</summary>
    public ListViewItem Insert(int index, string? text) => Put(items, index, Make(null, text));

    /// <summary>Inserts an item with the label and icon index at <paramref name="index"/> and returns it.</summary>
    public ListViewItem Insert(int index, string? text, int imageIndex) => Put(items, index, Make(null, text, imageIndex));

    /// <summary>Inserts an item with the label and icon key at <paramref name="index"/> and returns it.</summary>
    public ListViewItem Insert(int index, string? text, string? imageKey) => Put(items, index, Make(null, text, imageKey: imageKey));

    /// <summary>Inserts an item with the key, label and icon index at <paramref name="index"/> and returns it.</summary>
    public ListViewItem Insert(int index, string? key, string? text, int imageIndex) => Put(items, index, Make(key, text, imageIndex));

    /// <summary>Inserts an item with the key, label and icon key at <paramref name="index"/> and returns it.</summary>
    public ListViewItem Insert(int index, string? key, string? text, string? imageKey) => Put(items, index, Make(key, text, imageKey: imageKey));

    /// <summary>The first item whose <see cref="ListViewItem.Name"/> is <paramref name="key"/>, ignoring case, or <see langword="null"/> (WinForms' <c>Items[key]</c>).</summary>
    public ListViewItem? ItemByKey(string? key) => items.IndexOfKey(key) is var index and >= 0 ? items[index] : null;

    /// <summary>The index of the first item whose <see cref="ListViewItem.Name"/> is <paramref name="key"/>, ignoring case, or -1.</summary>
    public int IndexOfKey(string? key) {
      if (string.IsNullOrEmpty(key))
        return -1;

      for (var i = 0; i < items.Count; ++i)
        if (string.Equals(items[i].Name, key, StringComparison.OrdinalIgnoreCase))
          return i;

      return -1;
    }

    /// <summary>Whether an item has the key <paramref name="key"/>, ignoring case.</summary>
    public bool ContainsKey(string? key) => items.IndexOfKey(key) >= 0;

    /// <summary>Removes the first item with the key <paramref name="key"/>; an unknown key does nothing.</summary>
    public void RemoveByKey(string? key) {
      var index = items.IndexOfKey(key);
      if (index >= 0)
        items.RemoveAt(index);
    }

    /// <summary>
    /// The items keyed <paramref name="key"/> (ignoring case), in order; with <paramref name="searchAllSubItems"/> also
    /// those with a cell after the first keyed so. Throws when the key is <see langword="null"/> or empty.
    /// </summary>
    public ListViewItem[] Find(string key, bool searchAllSubItems) {
      ArgumentException.ThrowIfNullOrEmpty(key);
      List<ListViewItem>? found = null;
      foreach (var item in items)
        if (string.Equals(item.Name, key, StringComparison.OrdinalIgnoreCase) || (searchAllSubItems && item.HasSubItemKeyed(key)))
          (found ??= []).Add(item);

      return found is null ? [] : [.. found];
    }
  }

  private static ListViewItem Append(ObservableList<ListViewItem> items, ListViewItem item) {
    items.Add(item);
    return item;
  }

  private static ListViewItem Put(ObservableList<ListViewItem> items, int index, ListViewItem item) {
    items.Insert(index, item);
    return item;
  }

  private static ListViewItem Make(string? key, string? text, int imageIndex = -1, string? imageKey = null)
    => new(text ?? string.Empty) { Name = key ?? string.Empty, ImageIndex = imageIndex, ImageKey = imageKey };
}
