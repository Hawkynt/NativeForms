namespace Hawkynt.NativeForms;

// The strip's side of item drag and drop (#761): it is a drop target while it or one of its items allows drops, offers a
// drag over an item with AllowDrop to that item instead of raising its own events, and forwards a drag an item started
// to that item's feedback events.
public abstract partial class ToolStripBase {
  /// <summary>The drag state of a strip a drag touched, made on the first.</summary>
  private sealed class StripDrag {
    public ToolStripItem? Target;
    public ToolStripItem? Source;
  }

  private StripDrag? _drag;

  /// <inheritdoc/>
  internal override bool AcceptsDrops {
    get {
      if (this.AllowDrop)
        return true;

      var items = this.Items;
      for (var i = 0; i < items.Count; ++i)
        if (items[i].AllowDrop)
          return true;

      return false;
    }
  }

  /// <summary>The item with <see cref="ToolStripItem.AllowDrop"/> under the drag's screen point, or <see langword="null"/>.</summary>
  private ToolStripItem? DropItemAt(DragEventArgs e) {
    var point = this.PointToClient(new(e.X, e.Y));
    return this.GetItemAt(point.X, point.Y) is { AllowDrop: true, Enabled: true } item ? item : null;
  }

  /// <summary>Moves the drag's item target to <paramref name="item"/>, leaving the old one; returns whether it changed.</summary>
  private bool MoveDropTarget(ToolStripItem? item) {
    var drag = _drag ??= new();
    if (ReferenceEquals(drag.Target, item))
      return false;

    drag.Target?.RaiseDragLeave();
    drag.Target = item;
    return true;
  }

  /// <inheritdoc/>
  protected override void OnDragEnter(DragEventArgs e) {
    var item = this.DropItemAt(e);
    this.MoveDropTarget(item);
    if (item is null)
      base.OnDragEnter(e);
    else
      item.RaiseDragEnter(e);
  }

  /// <inheritdoc/>
  protected override void OnDragOver(DragEventArgs e) {
    var item = this.DropItemAt(e);
    var wasStrip = _drag?.Target is null;
    if (this.MoveDropTarget(item)) {
      if (item is null) {
        base.OnDragEnter(e);
        return;
      }

      if (wasStrip)
        base.OnDragLeave(EventArgs.Empty);
      item.RaiseDragEnter(e);
      return;
    }

    if (item is null)
      base.OnDragOver(e);
    else
      item.RaiseDragOver(e);
  }

  /// <inheritdoc/>
  protected override void OnDragLeave(EventArgs e) {
    if (_drag?.Target is { } item) {
      _drag.Target = null;
      item.RaiseDragLeave();
    } else
      base.OnDragLeave(e);
  }

  /// <inheritdoc/>
  protected override void OnDragDrop(DragEventArgs e) {
    var item = _drag?.Target;
    if (_drag is { } drag)
      drag.Target = null;

    if (item is null)
      base.OnDragDrop(e);
    else
      item.RaiseDragDrop(e);
  }

  /// <inheritdoc/>
  protected override void OnGiveFeedback(GiveFeedbackEventArgs e) {
    base.OnGiveFeedback(e);
    _drag?.Source?.RaiseGiveFeedback(e);
  }

  /// <inheritdoc/>
  protected override void OnQueryContinueDrag(QueryContinueDragEventArgs e) {
    base.OnQueryContinueDrag(e);
    _drag?.Source?.RaiseQueryContinueDrag(e);
  }

  /// <summary>Starts a drag for <paramref name="item"/> with the strip as the carrying source.</summary>
  internal void BeginItemDrag(ToolStripItem item, object data, DragDropEffects allowedEffects, Action<DragDropEffects>? completed, DragImage image) {
    (_drag ??= new()).Source = item;
    DragDropSession.Begin(this, data, allowedEffects, effect => {
      if (_drag is { } drag && ReferenceEquals(drag.Source, item))
        drag.Source = null;
      completed?.Invoke(effect);
    }, image);
  }
}
