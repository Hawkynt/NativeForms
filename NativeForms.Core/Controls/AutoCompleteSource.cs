using System.Collections.ObjectModel;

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

/// <summary>The strings a <see cref="ComboBox"/> or <see cref="TextBox"/> with <see cref="AutoCompleteSource.CustomSource"/> completes against.</summary>
public sealed class AutoCompleteStringCollection : Collection<string> {
  /// <summary>Adds several strings at once.</summary>
  /// <exception cref="ArgumentNullException"><paramref name="items"/> is <see langword="null"/>.</exception>
  public void AddRange(params string[] items) {
    ArgumentNullException.ThrowIfNull(items);
    foreach (var item in items)
      this.Add(item);
  }
}
