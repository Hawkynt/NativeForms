namespace Hawkynt.NativeForms;

// The rows below a row: how they are laid out under it, opened and closed.
public partial class PropertyGrid {
  /// <summary>Lays out <paramref name="row"/> and, while it is open, the rows below it in their own order.</summary>
  private void AddLines(PropertyGridRow row) {
    var items = row.Expanded ? row.GridItems : GridItemCollection.Empty; // read first: it tells whether there are any
    _visual.Add((row, row.Category, row.Expandable));
    foreach (var item in items)
      this.AddLines(item);
  }

  /// <summary>How far in the glyph of <paramref name="row"/> stands: one indent per row above it.</summary>
  private static int IndentOf(PropertyGridRow row) {
    var indent = 0;
    for (var parent = row.Parent; parent is not null; parent = parent.Parent)
      indent += _Indent;

    return indent;
  }

  /// <summary>Where the name of <paramref name="row"/> starts. An open or closed row in error has its marker behind the glyph.</summary>
  private static int NameLeft(PropertyGridRow row, bool expandable)
    => IndentOf(row) + _Indent + _CellPad + (expandable && !string.IsNullOrEmpty(row.ErrorText) ? _Indent : 0);

  /// <summary>A row of the grid opened, closed or got other rows below it: the lines are laid out anew.</summary>
  internal void RowItemsChanged() {
    this.CloseEditor();
    this.EndPickerEdit();
    this.HideNameTip();
    _visualDirty = true;
    this.DeselectIfHidden();
    this.Invalidate();
  }

  /// <summary>
  /// After a value was written: lays the lines out anew when a row leads to another object now, or to none. The rows of
  /// a value type stay, as they read whatever the value is.
  /// </summary>
  private void RefreshItems() {
    foreach (var (row, _, expandable) in _visual) {
      if (row?.Items is not { } items || (row.Expandable == expandable && !items.IsStale(row)))
        continue;

      _flagsPopup?.Hide(); // both hold on to a line
      _flagsVisual = -1;
      this.EndPickerEdit();
      _visualDirty = true;
      this.DeselectIfHidden();
      return;
    }
  }

  /// <summary>Right opens a closed row, and goes to the first row below an open one; the plus key only opens.</summary>
  private bool OpenOrEnter(PropertyGridRow row, bool enter) {
    if (!row.Expandable)
      return false;

    if (!row.Expanded)
      row.Expanded = true;
    else if (enter)
      this.MoveSelection(1);

    return true;
  }

  /// <summary>Left closes an open row, and goes to the row above in the hierarchy from any other; the minus key only closes.</summary>
  private bool CloseOrLeave(PropertyGridRow row, bool leave) {
    if (row.Expanded) {
      row.Expanded = false;
      return true;
    }

    if (!leave || row.Parent is not { } parent)
      return false;

    this.SelectedRow = parent;
    return true;
  }
}
