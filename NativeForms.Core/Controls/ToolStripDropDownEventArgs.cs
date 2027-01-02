using CancelEventArgs = System.ComponentModel.CancelEventArgs;

namespace Hawkynt.NativeForms;

/// <summary>The arguments of <see cref="ToolStripDropDown.Closing"/>: why the drop-down is about to
/// close, and a way to keep it open.</summary>
public class ToolStripDropDownClosingEventArgs(ToolStripDropDownCloseReason reason) : CancelEventArgs {
  /// <summary>Why the drop-down is closing.</summary>
  public ToolStripDropDownCloseReason CloseReason { get; } = reason;
}

/// <summary>The arguments of <see cref="ToolStripDropDown.Closed"/>: why the drop-down closed.</summary>
public class ToolStripDropDownClosedEventArgs(ToolStripDropDownCloseReason reason) : EventArgs {
  /// <summary>Why the drop-down closed.</summary>
  public ToolStripDropDownCloseReason CloseReason { get; } = reason;
}

/// <summary>The arguments of <see cref="ToolStripDropDown.ItemClicked"/> and
/// <see cref="ToolStripDropDownItem.DropDownItemClicked"/>: the item that was clicked.</summary>
public class ToolStripItemClickedEventArgs(ToolStripItem clickedItem) : EventArgs {
  /// <summary>The item that was clicked.</summary>
  public ToolStripItem ClickedItem { get; } = clickedItem;
}
