namespace Hawkynt.NativeForms;

public partial class Control : IDropTarget {
  /// <inheritdoc/>
  void IDropTarget.OnDragEnter(DragEventArgs e) => this.OnDragEnter(e);

  /// <inheritdoc/>
  void IDropTarget.OnDragOver(DragEventArgs e) => this.OnDragOver(e);

  /// <inheritdoc/>
  void IDropTarget.OnDragLeave(EventArgs e) => this.OnDragLeave(e);

  /// <inheritdoc/>
  void IDropTarget.OnDragDrop(DragEventArgs e) => this.OnDragDrop(e);
}
