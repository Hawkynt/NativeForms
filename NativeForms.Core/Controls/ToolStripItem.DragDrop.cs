using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

// Drag and drop on strip items (#761): an item is a drop target of its own when AllowDrop is set, and a drag source
// through DoDragDrop; the strip under it carries the drag, as the toolkit's drag engine works on controls.
public abstract partial class ToolStripItem {
  private static readonly object _dragEnterEvent = new();
  private static readonly object _dragOverEvent = new();
  private static readonly object _dragLeaveEvent = new();
  private static readonly object _dragDropEvent = new();
  private static readonly object _giveFeedbackEvent = new();
  private static readonly object _queryContinueDragEvent = new();

  /// <summary>
  /// Whether a drag over the item is offered to the item itself: it then raises <see cref="DragEnter"/>,
  /// <see cref="DragOver"/>, <see cref="DragLeave"/> and <see cref="DragDrop"/> instead of its strip. Works on tool,
  /// menu and status strips; the items of an open drop-down take no drops.
  /// </summary>
  public bool AllowDrop {
    get => _settings?.AllowDrop ?? false;
    set {
      if (this.AllowDrop != value)
        this.Settings.AllowDrop = value;
    }
  }

  /// <summary>Raised when a drag first moves over the item (see <see cref="AllowDrop"/>).</summary>
  public event EventHandler<DragEventArgs>? DragEnter {
    add => (_events ??= new()).Add(_dragEnterEvent, value);
    remove => _events?.Remove(_dragEnterEvent, value);
  }

  /// <summary>Raised as a drag moves on over the item.</summary>
  public event EventHandler<DragEventArgs>? DragOver {
    add => (_events ??= new()).Add(_dragOverEvent, value);
    remove => _events?.Remove(_dragOverEvent, value);
  }

  /// <summary>Raised when a drag leaves the item, or ends elsewhere.</summary>
  public event EventHandler? DragLeave {
    add => (_events ??= new()).Add(_dragLeaveEvent, value);
    remove => _events?.Remove(_dragLeaveEvent, value);
  }

  /// <summary>Raised when a drag is dropped on the item with an effect it accepted.</summary>
  public event EventHandler<DragEventArgs>? DragDrop {
    add => (_events ??= new()).Add(_dragDropEvent, value);
    remove => _events?.Remove(_dragDropEvent, value);
  }

  /// <summary>Raised on the item a drag started from each time the effect under the pointer may have changed.</summary>
  public event EventHandler<GiveFeedbackEventArgs>? GiveFeedback {
    add => (_events ??= new()).Add(_giveFeedbackEvent, value);
    remove => _events?.Remove(_giveFeedbackEvent, value);
  }

  /// <summary>Raised on the item a drag started from whenever the keyboard or mouse state changes while it is in flight.</summary>
  public event EventHandler<QueryContinueDragEventArgs>? QueryContinueDrag {
    add => (_events ??= new()).Add(_queryContinueDragEvent, value);
    remove => _events?.Remove(_queryContinueDragEvent, value);
  }

  /// <summary>Raises <see cref="DragEnter"/>.</summary>
  protected virtual void OnDragEnter(DragEventArgs e) => (_events?[_dragEnterEvent] as EventHandler<DragEventArgs>)?.Invoke(this, e);

  /// <summary>Raises <see cref="DragOver"/>.</summary>
  protected virtual void OnDragOver(DragEventArgs e) => (_events?[_dragOverEvent] as EventHandler<DragEventArgs>)?.Invoke(this, e);

  /// <summary>Raises <see cref="DragLeave"/>.</summary>
  protected virtual void OnDragLeave(EventArgs e) => (_events?[_dragLeaveEvent] as EventHandler)?.Invoke(this, e);

  /// <summary>Raises <see cref="DragDrop"/>.</summary>
  protected virtual void OnDragDrop(DragEventArgs e) => (_events?[_dragDropEvent] as EventHandler<DragEventArgs>)?.Invoke(this, e);

  /// <summary>Raises <see cref="GiveFeedback"/>.</summary>
  protected virtual void OnGiveFeedback(GiveFeedbackEventArgs e) => (_events?[_giveFeedbackEvent] as EventHandler<GiveFeedbackEventArgs>)?.Invoke(this, e);

  /// <summary>Raises <see cref="QueryContinueDrag"/>.</summary>
  protected virtual void OnQueryContinueDrag(QueryContinueDragEventArgs e) => (_events?[_queryContinueDragEvent] as EventHandler<QueryContinueDragEventArgs>)?.Invoke(this, e);

  internal void RaiseDragEnter(DragEventArgs e) => this.OnDragEnter(e);

  internal void RaiseDragOver(DragEventArgs e) => this.OnDragOver(e);

  internal void RaiseDragLeave() => this.OnDragLeave(EventArgs.Empty);

  internal void RaiseDragDrop(DragEventArgs e) => this.OnDragDrop(e);

  internal void RaiseGiveFeedback(GiveFeedbackEventArgs e) => this.OnGiveFeedback(e);

  internal void RaiseQueryContinueDrag(QueryContinueDragEventArgs e) => this.OnQueryContinueDrag(e);

  /// <summary>
  /// Starts a drag with this item as the source, carried by the strip it is on: the toolkit's
  /// <see cref="Control.DoDragDrop(object, DragDropEffects)"/>, with the item hearing <see cref="GiveFeedback"/> and
  /// <see cref="QueryContinueDrag"/>. The call returns at once; an item not on a realized strip starts nothing.
  /// </summary>
  /// <param name="data">The payload.</param>
  /// <param name="allowedEffects">The effects the source permits.</param>
  public void DoDragDrop(object data, DragDropEffects allowedEffects) => this.DoDragDrop(data, allowedEffects, null);

  /// <summary>
  /// Starts a drag with this item as the source, as <see cref="DoDragDrop(object, DragDropEffects)"/> does, and reports how
  /// it ended to <paramref name="completed"/> (where Windows Forms' <c>DoDragDrop</c> returns the effect).
  /// </summary>
  /// <param name="data">The payload.</param>
  /// <param name="allowedEffects">The effects the source permits.</param>
  /// <param name="completed">Receives the final effect, or <see langword="null"/> to ignore it.</param>
  public void DoDragDrop(object data, DragDropEffects allowedEffects, Action<DragDropEffects>? completed) {
    ArgumentNullException.ThrowIfNull(data);
    if (this.Owner is ToolStripBase { Peer: not null } strip)
      strip.BeginItemDrag(this, data, allowedEffects, completed, DragImage.None);
  }

  /// <summary>
  /// Starts a drag with this item as the source, as <see cref="DoDragDrop(object, DragDropEffects)"/> does, with
  /// <paramref name="dragImage"/> following the pointer: the item's <see cref="GiveFeedback"/> carries the image and a
  /// handler may change it, as for <see cref="Control.DoDragDrop(object, DragDropEffects, IImage, Point, bool)"/>.
  /// </summary>
  /// <param name="data">The payload.</param>
  /// <param name="allowedEffects">The effects the source permits.</param>
  /// <param name="dragImage">The image next to the pointer, or <see langword="null"/> for the platform's own.</param>
  /// <param name="cursorOffset">Where the pointer sits in <paramref name="dragImage"/>, from its top-left corner.</param>
  /// <param name="useDefaultDragImage">Whether Windows frames the image as its default drag image; other platforms ignore it.</param>
  public void DoDragDrop(object data, DragDropEffects allowedEffects, IImage? dragImage, Point cursorOffset, bool useDefaultDragImage) {
    ArgumentNullException.ThrowIfNull(data);
    if (this.Owner is ToolStripBase { Peer: not null } strip)
      strip.BeginItemDrag(this, data, allowedEffects, null, new(dragImage, cursorOffset, useDefaultDragImage));
  }
}
