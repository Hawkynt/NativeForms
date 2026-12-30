namespace Hawkynt.NativeForms;

/// <summary>Carries the index of a clicked <see cref="ListView"/> column header.</summary>
public sealed class ColumnClickEventArgs(int column) : EventArgs {
  /// <summary>The index of the clicked column in <see cref="ListView.Columns"/>.</summary>
  public int Column { get; } = column;
}

/// <summary>Requests the row at <see cref="ItemIndex"/> while a <see cref="ListView"/> is in
/// <see cref="ListView.VirtualMode"/>; the handler assigns <see cref="Item"/>. The list reuses the instance for the
/// next row, so a handler must not keep it.</summary>
public sealed class RetrieveVirtualItemEventArgs(int itemIndex) : EventArgs {
  /// <summary>The zero-based index of the row being fetched.</summary>
  public int ItemIndex { get; internal set; } = itemIndex;

  /// <summary>Set by the handler to the item that represents the row.</summary>
  public ListViewItem? Item { get; set; }

  /// <summary>Set by the handler (in the unknown-size virtual mode, <see cref="ListView.VirtualListSize"/>
  /// = -1) when <see cref="ItemIndex"/> is past the end, so the list stops probing and fixes its extent.
  /// Leaving <see cref="Item"/> null has the same effect.</summary>
  public bool EndOfList { get; set; }
}

/// <summary>Carries the item whose check state just flipped; see <see cref="ListView.ItemChecked"/>.</summary>
public sealed class ItemCheckedEventArgs(ListViewItem item) : EventArgs {
  /// <summary>The item that changed.</summary>
  public ListViewItem Item { get; } = item;
}

/// <summary>
/// Describes a label edit at both ends of its life. For <see cref="ListView.BeforeLabelEdit"/> it
/// carries the item's current text and <see cref="CancelEdit"/> vetoes the edit before it starts;
/// for <see cref="ListView.AfterLabelEdit"/> it carries the entered text and <see cref="CancelEdit"/>
/// discards it, leaving the item's original text in place.
/// </summary>
public sealed class LabelEditEventArgs(int item, string? label) : EventArgs {
  /// <summary>Describes an edit of item <paramref name="item"/> without a label, as WinForms' <c>LabelEditEventArgs(int)</c>.</summary>
  public LabelEditEventArgs(int item) : this(item, null) { }

  /// <summary>The index of the edited item.</summary>
  public int Item { get; } = item;

  /// <summary>The label text: the current text before an edit, the text the user entered after
  /// one — or <see langword="null"/> when the edit was cancelled.</summary>
  public string? Label { get; } = label;

  /// <summary>Set by a handler to veto the pending edit (before) or discard the entered text (after).</summary>
  public bool CancelEdit { get; set; }
}

/// <summary>
/// Announces that the user started dragging an item: the pointer was pressed on it and travelled past
/// the drag threshold. The usual handler calls <see cref="Control.DoDragDrop(object, DragDropEffects)"/> with
/// <see cref="Item"/>; see <see cref="ListView.ItemDrag"/>.
/// </summary>
public sealed class ItemDragEventArgs(MouseButtons button, object? item) : EventArgs {
  /// <summary>Describes a drag of no particular item with <paramref name="button"/> held, as WinForms' one-argument constructor.</summary>
  public ItemDragEventArgs(MouseButtons button) : this(button, null) { }

  /// <summary>The mouse button held down during the drag.</summary>
  public MouseButtons Button { get; } = button;

  /// <summary>The item being dragged — a <see cref="ListViewItem"/> when raised by <see cref="ListView"/>.</summary>
  public object? Item { get; } = item;
}

/// <summary>Names the rows a <see cref="ListView"/> in <see cref="ListView.VirtualMode"/> is about to show,
/// so the handler can fetch them in one go; see <see cref="ListView.CacheVirtualItems"/>. The list reuses the instance,
/// so a handler must not keep it.</summary>
public sealed class CacheVirtualItemsEventArgs(int startIndex, int endIndex) : EventArgs {
  /// <summary>The first row that will be asked for.</summary>
  public int StartIndex { get; internal set; } = startIndex;

  /// <summary>The last row that will be asked for (inclusive).</summary>
  public int EndIndex { get; internal set; } = endIndex;
}

/// <summary>A column header dropped at a new display position; setting <see cref="System.ComponentModel.CancelEventArgs.Cancel"/>
/// keeps the old order. See <see cref="ListView.ColumnReordered"/>.</summary>
public sealed class ColumnReorderedEventArgs(int oldDisplayIndex, int newDisplayIndex, ColumnHeader header) : System.ComponentModel.CancelEventArgs {
  /// <summary>Where the column was shown before the drag.</summary>
  public int OldDisplayIndex { get; } = oldDisplayIndex;

  /// <summary>Where the column would be shown after it.</summary>
  public int NewDisplayIndex { get; } = newDisplayIndex;

  /// <summary>The dragged column.</summary>
  public ColumnHeader Header { get; } = header;
}

/// <summary>A column's width changed; see <see cref="ListView.ColumnWidthChanged"/>.</summary>
public sealed class ColumnWidthChangedEventArgs(int columnIndex) : EventArgs {
  /// <summary>The index of the column in <see cref="ListView.Columns"/>.</summary>
  public int ColumnIndex { get; } = columnIndex;
}

/// <summary>A column is being resized by its header divider: <see cref="NewWidth"/> can be changed, and
/// <see cref="System.ComponentModel.CancelEventArgs.Cancel"/> keeps the old width. See <see cref="ListView.ColumnWidthChanging"/>.</summary>
public sealed class ColumnWidthChangingEventArgs(int columnIndex, int newWidth) : System.ComponentModel.CancelEventArgs {
  /// <summary>Describes a resize of column <paramref name="columnIndex"/> to <paramref name="newWidth"/>, already cancelled if <paramref name="cancel"/>.</summary>
  public ColumnWidthChangingEventArgs(int columnIndex, int newWidth, bool cancel) : this(columnIndex, newWidth) => this.Cancel = cancel;

  /// <summary>The index of the column in <see cref="ListView.Columns"/>.</summary>
  public int ColumnIndex { get; } = columnIndex;

  /// <summary>The width the drag asks for; a handler may replace it.</summary>
  public int NewWidth { get; set; } = newWidth;
}

/// <summary>Names a group of a <see cref="ListView"/>; see <see cref="ListView.GroupCollapsedStateChanged"/>
/// and <see cref="ListView.GroupTaskLinkClick"/>.</summary>
public sealed class ListViewGroupEventArgs(int groupIndex) : EventArgs {
  /// <summary>The index of the group in <see cref="ListView.Groups"/>.</summary>
  public int GroupIndex { get; } = groupIndex;
}

/// <summary>The pointer rested on an item; see <see cref="ListView.ItemMouseHover"/>.</summary>
public sealed class ListViewItemMouseHoverEventArgs(ListViewItem item) : EventArgs {
  /// <summary>The item under the pointer.</summary>
  public ListViewItem Item { get; } = item;
}

/// <summary>One item was selected or deselected; see <see cref="ListView.ItemSelectionChanged"/>.</summary>
public sealed class ListViewItemSelectionChangedEventArgs(ListViewItem item, int itemIndex, bool isSelected) : EventArgs {
  /// <summary>The item whose selection changed.</summary>
  public ListViewItem Item { get; } = item;

  /// <summary>Its index.</summary>
  public int ItemIndex { get; } = itemIndex;

  /// <summary>Whether it is selected now.</summary>
  public bool IsSelected { get; } = isSelected;
}

/// <summary>A run of rows of a <see cref="ListView"/> in <see cref="ListView.VirtualMode"/> was selected or
/// deselected at once; see <see cref="ListView.VirtualItemsSelectionRangeChanged"/>.</summary>
public sealed class ListViewVirtualItemsSelectionRangeChangedEventArgs(int startIndex, int endIndex, bool isSelected) : EventArgs {
  /// <summary>The first row of the run.</summary>
  public int StartIndex { get; } = startIndex;

  /// <summary>The last row of the run (inclusive).</summary>
  public int EndIndex { get; } = endIndex;

  /// <summary>Whether the run is selected now.</summary>
  public bool IsSelected { get; } = isSelected;
}

/// <summary>
/// Asks the handler of a <see cref="ListView"/> in <see cref="ListView.VirtualMode"/> to find a row, which
/// the list cannot do over rows it does not hold; the handler sets <see cref="Index"/>. See
/// <see cref="ListView.SearchForVirtualItem"/> and <see cref="ListView.FindItemWithText(string, bool, int, bool)"/>.
/// </summary>
public sealed class SearchForVirtualItemEventArgs(bool isTextSearch, bool isPrefixSearch, bool includeSubItemsInSearch, string? text, System.Drawing.Point startingPoint, SearchDirectionHint direction, int startIndex) : EventArgs {
  /// <summary>Whether the search is for text (<see langword="true"/>) or for a location.</summary>
  public bool IsTextSearch { get; } = isTextSearch;

  /// <summary>Whether a row matches when its text starts with <see cref="Text"/> rather than equals it.</summary>
  public bool IsPrefixSearch { get; } = isPrefixSearch;

  /// <summary>Whether the sub-items count as well as the label.</summary>
  public bool IncludeSubItemsInSearch { get; } = includeSubItemsInSearch;

  /// <summary>The text to find.</summary>
  public string? Text { get; } = text;

  /// <summary>Where a location search starts.</summary>
  public System.Drawing.Point StartingPoint { get; } = startingPoint;

  /// <summary>Which way a location search looks.</summary>
  public SearchDirectionHint Direction { get; } = direction;

  /// <summary>The row the search starts at.</summary>
  public int StartIndex { get; } = startIndex;

  /// <summary>Set by the handler to the row found; -1 (the default) for none.</summary>
  public int Index { get; set; } = -1;
}
