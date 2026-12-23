using System.Collections.ObjectModel;

namespace Hawkynt.NativeForms;

/// <summary>Where an editable <see cref="ComboBox"/> takes the candidates of its completion from.</summary>
public enum AutoCompleteSource {
  /// <summary>Nowhere: nothing completes, whatever <see cref="ComboBox.AutoCompleteMode"/> says.</summary>
  None,

  /// <summary>The combo's own items (the default); committing a suggestion selects that item.</summary>
  ListItems,

  /// <summary>The strings of <see cref="ComboBox.AutoCompleteCustomSource"/>.</summary>
  CustomSource,

  /// <summary>The files and folders of the folder the typed path names.</summary>
  FileSystem,

  /// <summary>The folders of the folder the typed path names.</summary>
  FileSystemDirectories,
}

/// <summary>The strings a <see cref="ComboBox"/> with <see cref="AutoCompleteSource.CustomSource"/> completes against.</summary>
public sealed class AutoCompleteStringCollection : Collection<string> {
  /// <summary>Adds several strings at once.</summary>
  /// <exception cref="ArgumentNullException"><paramref name="items"/> is <see langword="null"/>.</exception>
  public void AddRange(params string[] items) {
    ArgumentNullException.ThrowIfNull(items);
    foreach (var item in items)
      this.Add(item);
  }
}
