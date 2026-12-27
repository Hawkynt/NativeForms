using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

// The drag image a drag source gives (#764): Windows Forms' DoDragDrop(object, DragDropEffects, Bitmap, Point, bool).
public abstract partial class Control {
  /// <summary>
  /// Starts a drag as <see cref="DoDragDrop(object, DragDropEffects)"/> does, with <paramref name="dragImage"/> following
  /// the pointer. Every <see cref="GiveFeedback"/> of the drag carries the image, and a handler may change it.
  /// </summary>
  /// <remarks>
  /// The image shows once the drag is handed to the operating system — a file list or virtual files leaving the window:
  /// <c>IDragSourceHelper2::InitializeFromBitmap</c> on Win32, <c>gtk_drag_set_icon_pixbuf</c> on GTK (a change in
  /// <see cref="GiveFeedback"/> follows), the dragging item's contents on macOS. A drag inside the application shows the
  /// drag cursors only.
  /// </remarks>
  /// <param name="data">The payload, as for <see cref="DoDragDrop(object, DragDropEffects)"/>.</param>
  /// <param name="allowedEffects">The effects the source permits.</param>
  /// <param name="dragImage">The image next to the pointer, or <see langword="null"/> for the platform's own.</param>
  /// <param name="cursorOffset">Where the pointer sits in <paramref name="dragImage"/>, from its top-left corner.</param>
  /// <param name="useDefaultDragImage">Whether Windows frames the image as its default drag image; other platforms ignore it.</param>
  public void DoDragDrop(object data, DragDropEffects allowedEffects, IImage? dragImage, Point cursorOffset, bool useDefaultDragImage) {
    ArgumentNullException.ThrowIfNull(data);
    DragDropSession.Begin(this, data, allowedEffects, null, new(dragImage, cursorOffset, useDefaultDragImage));
  }

  /// <summary>
  /// Starts a drag of <paramref name="data"/> as Windows Forms' <c>DoDragDropAsJson</c> does: the payload travels in a
  /// <see cref="DataObject"/> under the full name of <typeparamref name="T"/> (<see cref="DataObject.SetDataAsJson{T}(T)"/>),
  /// and a drop target reads it with <see cref="DataObject.TryGetData{T}(out T)"/>. The object is handed over as it is,
  /// not serialized: an arbitrary <typeparamref name="T"/> needs reflection to become JSON, which NativeAOT does not allow.
  /// </summary>
  /// <param name="data">The payload.</param>
  /// <param name="allowedEffects">The effects the source permits.</param>
  /// <exception cref="ArgumentNullException"><paramref name="data"/> is <see langword="null"/>.</exception>
  public void DoDragDropAsJson<T>(T data, DragDropEffects allowedEffects) => this.DoDragDrop(TypedPayload(data), allowedEffects);

  /// <summary>
  /// Starts a drag of <paramref name="data"/> as <see cref="DoDragDropAsJson{T}(T, DragDropEffects)"/> does, with
  /// <paramref name="dragImage"/> following the pointer as for <see cref="DoDragDrop(object, DragDropEffects, IImage, Point, bool)"/>.
  /// </summary>
  /// <param name="data">The payload.</param>
  /// <param name="allowedEffects">The effects the source permits.</param>
  /// <param name="dragImage">The image next to the pointer, or <see langword="null"/> for the platform's own.</param>
  /// <param name="cursorOffset">Where the pointer sits in <paramref name="dragImage"/>, from its top-left corner.</param>
  /// <param name="useDefaultDragImage">Whether Windows frames the image as its default drag image; other platforms ignore it.</param>
  /// <exception cref="ArgumentNullException"><paramref name="data"/> is <see langword="null"/>.</exception>
  public void DoDragDropAsJson<T>(T data, DragDropEffects allowedEffects, IImage? dragImage, Point cursorOffset, bool useDefaultDragImage)
      => this.DoDragDrop(TypedPayload(data), allowedEffects, dragImage, cursorOffset, useDefaultDragImage);

  private static DataObject TypedPayload<T>(T data) {
    ArgumentNullException.ThrowIfNull(data);
    var payload = new DataObject();
    payload.SetDataAsJson(data);
    return payload;
  }
}
