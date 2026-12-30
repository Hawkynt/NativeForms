using System.Collections.ObjectModel;
using System.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>Where an editable <see cref="ComboBox"/> or a <see cref="TextBox"/> takes the candidates of its completion from.</summary>
public enum AutoCompleteSource {
  /// <summary>Nowhere: nothing completes, whatever <see cref="ComboBox.AutoCompleteMode"/> or <see cref="TextBox.AutoCompleteMode"/> says (a text box's default).</summary>
  None,

  /// <summary>A list control's own items (a combo's default); committing a suggestion selects that item. A text box has none, so it completes nothing.</summary>
  ListItems,

  /// <summary>The strings of <see cref="ComboBox.AutoCompleteCustomSource"/> or <see cref="TextBox.AutoCompleteCustomSource"/>.</summary>
  CustomSource,

  /// <summary>The files and folders of the folder the typed path names.</summary>
  FileSystem,

  /// <summary>The folders of the folder the typed path names.</summary>
  FileSystemDirectories,
}

/// <summary>
/// The strings a <see cref="ComboBox"/> or <see cref="TextBox"/> with <see cref="AutoCompleteSource.CustomSource"/> completes
/// against. <see cref="CollectionChanged"/> reports each change as WinForms does: the string added or removed, a replaced
/// one as a removal and an addition, and <see cref="AddRange"/> or <see cref="Collection{T}.Clear"/> as one refresh.
/// </summary>
public class AutoCompleteStringCollection : Collection<string> {
  private CollectionChangeEventHandler? _collectionChanged;

  /// <summary>Whether a bulk change is under way, which reports one refresh instead of each string.</summary>
  private bool _bulk;

  /// <summary>Raised after the strings changed.</summary>
  public event CollectionChangeEventHandler? CollectionChanged {
    add => _collectionChanged += value;
    remove => _collectionChanged -= value;
  }

  /// <summary>Adds several strings at once, reported as one refresh.</summary>
  /// <exception cref="ArgumentNullException"><paramref name="items"/> is <see langword="null"/>.</exception>
  public void AddRange(params string[] items) {
    ArgumentNullException.ThrowIfNull(items);
    _bulk = true;
    try {
      foreach (var item in items)
        this.Add(item);
    } finally {
      _bulk = false;
    }

    this.OnCollectionChanged(new(CollectionChangeAction.Refresh, null));
  }

  /// <summary>Raises <see cref="CollectionChanged"/>.</summary>
  protected void OnCollectionChanged(CollectionChangeEventArgs e) => _collectionChanged?.Invoke(this, e);

  /// <inheritdoc />
  protected override void InsertItem(int index, string item) {
    base.InsertItem(index, item);
    if (!_bulk)
      this.OnCollectionChanged(new(CollectionChangeAction.Add, item));
  }

  /// <inheritdoc />
  protected override void RemoveItem(int index) {
    var item = this[index];
    base.RemoveItem(index);
    this.OnCollectionChanged(new(CollectionChangeAction.Remove, item));
  }

  /// <inheritdoc />
  protected override void SetItem(int index, string item) {
    var old = this[index];
    base.SetItem(index, item);
    this.OnCollectionChanged(new(CollectionChangeAction.Remove, old));
    this.OnCollectionChanged(new(CollectionChangeAction.Add, item));
  }

  /// <inheritdoc />
  protected override void ClearItems() {
    base.ClearItems();
    this.OnCollectionChanged(new(CollectionChangeAction.Refresh, null));
  }
}
