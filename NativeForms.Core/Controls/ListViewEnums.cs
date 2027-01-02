namespace Hawkynt.NativeForms;

/// <summary>How a <see cref="ListView"/> shows its Details column headers; see <see cref="ListView.HeaderStyle"/>.</summary>
public enum ColumnHeaderStyle {
  /// <summary>No header row.</summary>
  None = 0,

  /// <summary>A header row that does not react to clicks: no <see cref="ListView.ColumnClick"/>, no sorting.</summary>
  Nonclickable = 1,

  /// <summary>A header row whose clicks raise <see cref="ListView.ColumnClick"/> and sort (the default).</summary>
  Clickable = 2,
}

/// <summary>Which gesture activates a <see cref="ListView"/> item; see <see cref="ListView.Activation"/>.</summary>
public enum ItemActivation {
  /// <summary>A double-click or Enter (the default).</summary>
  Standard = 0,

  /// <summary>A single click; the item under the pointer is underlined.</summary>
  OneClick = 1,

  /// <summary>A click on an item that is already selected, or a double-click; the item under the pointer is underlined.</summary>
  TwoClick = 2,
}

/// <summary>How the icon views of a <see cref="ListView"/> flow their cells; see <see cref="ListView.Alignment"/>.</summary>
public enum ListViewAlignment {
  /// <summary>The platform's default: the same as <see cref="Top"/>.</summary>
  Default = 0,

  /// <summary>Cells fill each column top to bottom before starting the next one.</summary>
  Left = 1,

  /// <summary>Cells fill each row left to right before starting the next one (the default).</summary>
  Top = 2,

  /// <summary>Cells snap to the grid; the grid views always do, so this flows like <see cref="Top"/>.</summary>
  SnapToGrid = 5,
}

/// <summary>The state an owner-drawn <see cref="ListView"/> part is in; see <see cref="ListView.OwnerDraw"/>.</summary>
[Flags]
public enum ListViewItemStates {
  /// <summary>The item is selected (and its selection is shown).</summary>
  Selected = 1,

  /// <summary>The control is disabled.</summary>
  Grayed = 2,

  /// <summary>The item's check box is checked.</summary>
  Checked = 8,

  /// <summary>The item holds the keyboard caret while the list has focus.</summary>
  Focused = 16,

  /// <summary>The item is in its default state.</summary>
  Default = 32,

  /// <summary>The pointer is over the item (or the header, for a column header).</summary>
  Hot = 64,

  /// <summary>The item is marked.</summary>
  Marked = 128,

  /// <summary>The item's check box is indeterminate.</summary>
  Indeterminate = 256,

  /// <summary>Keyboard cues should be shown.</summary>
  ShowKeyboardCues = 512,
}

/// <summary>Whether a <see cref="ListViewGroup"/> can collapse, and whether it is; see <see cref="ListViewGroup.CollapsedState"/>.</summary>
public enum ListViewGroupCollapsedState {
  /// <summary>The group cannot collapse (the default).</summary>
  Default = 0,

  /// <summary>The group can collapse and shows its items.</summary>
  Expanded = 1,

  /// <summary>The group can collapse and hides its items.</summary>
  Collapsed = 2,
}

/// <summary>The direction a virtual-list search was asked to look in; see <see cref="SearchForVirtualItemEventArgs.Direction"/>.</summary>
public enum SearchDirectionHint {
  /// <summary>Toward the left.</summary>
  Left = 37,

  /// <summary>Upward.</summary>
  Up = 38,

  /// <summary>Toward the right.</summary>
  Right = 39,

  /// <summary>Downward.</summary>
  Down = 40,
}
