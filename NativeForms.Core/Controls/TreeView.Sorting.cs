using System.Collections;
using System.Globalization;

namespace Hawkynt.NativeForms;

// Sorted trees, as WinForms keeps them: Sort() and Sorted order every level by the nodes' text in the current
// culture, or by TreeViewNodeSorter; while Sorted is on, a node added or inserted goes to its sorted place.
public partial class TreeView {
  /// <summary>
  /// Whether the tree keeps its nodes sorted, as WinForms' <c>Sorted</c>: turning it on sorts every level (by text, or
  /// by <see cref="TreeViewNodeSorter"/>), and while it is on, an added or inserted node goes to its sorted place
  /// among its siblings, its own children sorted with it. A changed label stays where it is until <see cref="Sort"/>.
  /// </summary>
  public bool Sorted {
    get => _options?.Sorted ?? false;
    set {
      if (this.Sorted == value)
        return;

      this.Opt.Sorted = value;
      if (value && this.TreeViewNodeSorter is null && this.Nodes.Count >= 1)
        this.SortAll();
    }
  }

  /// <summary>
  /// The order of a sorted tree, as WinForms' <c>TreeViewNodeSorter</c>: <see cref="IComparer.Compare"/> is given two
  /// <see cref="TreeNode"/>s. Setting one sorts the tree (<see cref="Sort"/>); setting <see langword="null"/> turns
  /// <see cref="Sorted"/> off and leaves the nodes where they are.
  /// </summary>
  public IComparer? TreeViewNodeSorter {
    get => _options?.NodeSorter;
    set {
      if (ReferenceEquals(this.TreeViewNodeSorter, value))
        return;

      this.Opt.NodeSorter = value;
      if (value is not null)
        this.Sort();
      else
        this.Sorted = false;
    }
  }

  /// <summary>Sorts every level of the tree and turns <see cref="Sorted"/> on, as WinForms' <c>Sort</c>.</summary>
  public void Sort() {
    this.Opt.Sorted = true;
    this.SortAll();
  }

  private void SortAll() {
    this.Nodes.SortDeep(this.CompareNodes);
    this.OnStructureChanged();
  }

  /// <summary>
  /// The order of two siblings: <see cref="TreeViewNodeSorter"/>, or the labels compared in the current culture, as
  /// WinForms' <c>Application.CurrentCulture.CompareInfo</c>.
  /// </summary>
  internal int CompareNodes(TreeNode x, TreeNode y)
      => _options?.NodeSorter is { } sorter ? sorter.Compare(x, y) : CultureInfo.CurrentCulture.CompareInfo.Compare(x.Text, y.Text);
}
