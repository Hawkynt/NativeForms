using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>
/// The Windows Forms shapes of <c>ListViewGroupCollection</c> on <see cref="ListView.Groups"/>: a group made from its
/// key and caption, and found by its key. <see cref="GroupByKey"/> is WinForms' <c>Groups[key]</c>; the importer
/// rewrites that indexer to it.
/// </summary>
public static class ListViewGroupCollectionExtensions {
  extension(ObservableList<ListViewGroup> groups) {
    /// <summary>Appends a group with the key and header caption and returns it, as WinForms' <c>Add(string, string)</c>.</summary>
    public ListViewGroup Add(string? key, string? headerText) {
      var group = new ListViewGroup(key, headerText);
      groups.Add(group);
      return group;
    }

    /// <summary>
    /// The first group whose <see cref="ListViewGroup.Name"/> is <paramref name="key"/>, compared as WinForms does (case
    /// and culture sensitive), or <see langword="null"/> (WinForms' <c>Groups[key]</c>).
    /// </summary>
    public ListViewGroup? GroupByKey(string? key) {
      for (var i = 0; i < groups.Count; ++i)
        if (string.Equals(key, groups[i].Name, StringComparison.CurrentCulture))
          return groups[i];

      return null;
    }
  }
}
