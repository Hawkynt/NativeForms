namespace Hawkynt.NativeForms;

/// <summary>Names the item a <see cref="ToolStripBase.ItemAdded"/> or <see cref="ToolStripBase.ItemRemoved"/> event is about.</summary>
public class ToolStripItemEventArgs(ToolStripItem item) : EventArgs {
  /// <summary>The item added or removed.</summary>
  public ToolStripItem Item { get; } = item;
}
