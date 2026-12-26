using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>
/// The Windows Forms shapes of <c>ListViewGroupCollection</c> on <see cref="ListView.Groups"/>: a group made from its
/// key and caption.
/// </summary>
public static class ListViewGroupCollectionExtensions {
  extension(ObservableList<ListViewGroup> groups) {
    /// <summary>Appends a group with the key and header caption and returns it, as WinForms' <c>Add(string, string)</c>.</summary>
    public ListViewGroup Add(string? key, string? headerText) {
      var group = new ListViewGroup(key, headerText);
      groups.Add(group);
      return group;
    }
  }
}
