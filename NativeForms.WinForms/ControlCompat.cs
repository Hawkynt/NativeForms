using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.WinForms.Drawing;

namespace Hawkynt.NativeForms.WinForms;

/// <summary>WinForms members of <c>System.Windows.Forms.Control</c> that NativeForms controls do not carry themselves.</summary>
public static class ControlCompat {
  private static readonly AttachedProperty<bool> _useWaitCursor = new();
  private static readonly AttachedProperty<Cursor?> _cursorBeforeWait = new();
  private static readonly AttachedProperty<Region?> _region = new();

  extension(Control control) {
    /// <summary>A logical (96-DPI) length in device pixels, as WinForms' <c>LogicalToDeviceUnits</c>: <see cref="Control.LogicalToDevice(int)"/>.</summary>
    public int LogicalToDeviceUnits(int value) => control.LogicalToDevice(value);

    /// <summary>A logical (96-DPI) size in device pixels, as WinForms' <c>LogicalToDeviceUnits</c>: <see cref="Control.LogicalToDevice(System.Drawing.Size)"/>.</summary>
    public System.Drawing.Size LogicalToDeviceUnits(System.Drawing.Size value) => control.LogicalToDevice(value);

    /// <summary>
    /// The control's window shape, as WinForms' <c>Control.Region</c>, or <see langword="null"/> for its rectangle.
    /// The control keeps it and reads it back, and repaints when it changes.
    /// </summary>
    /// <remarks>
    /// No backend applies it as a shape yet: the control stays rectangular on Win32, GTK and Cocoa, owner-drawn or
    /// native, and paints and takes input over its whole bounds. The region lives in the control's sparse slots, so a
    /// control without one pays nothing.
    /// </remarks>
    public Region? Region {
      get => _region.Get(control);
      set {
        ArgumentNullException.ThrowIfNull(control);
        if (ReferenceEquals(_region.Get(control), value))
          return;

        if (value is null)
          _region.Clear(control);
        else
          _region.Set(control, value);
        control.Invalidate();
      }
    }

    /// <summary>
    /// Whether the control and its children show the wait cursor, as WinForms' <c>Control.UseWaitCursor</c>:
    /// setting it sets it on every child too, and <see cref="Control.Cursor"/> reads <see cref="Cursors.Wait"/>
    /// while it is on. Turning it off gives each control its cursor back; one that inherited its cursor
    /// inherits again.
    /// </summary>
    /// <remarks>
    /// A cursor counts as inherited when it equals the parent's at the moment the wait cursor goes on. A
    /// <see cref="Control.Cursor"/> set while the wait cursor is on replaces it, and is replaced again when it
    /// goes off.
    /// </remarks>
    /// <example>
    /// <code>
    /// form.UseWaitCursor = true;
    /// await LoadAsync();
    /// form.UseWaitCursor = false;
    /// </code>
    /// </example>
    public bool UseWaitCursor {
      get => _useWaitCursor.Get(control);
      set {
        ArgumentNullException.ThrowIfNull(control);
        if (_useWaitCursor.Get(control) == value)
          return;

        // Children first: each compares its cursor with its parent's before the parent changes.
        if (control.HasChildren)
          foreach (var child in control.Controls)
            child.UseWaitCursor = value;

        if (value) {
          var inherited = control.Parent is { } parent ? parent.Cursor : Cursors.Arrow;
          if (!ReferenceEquals(control.Cursor, inherited))
            _cursorBeforeWait.Set(control, control.Cursor);
          _useWaitCursor.Set(control, true);
          control.Cursor = Cursors.Wait;
          return;
        }

        var before = _cursorBeforeWait.Get(control);
        _cursorBeforeWait.Clear(control);
        _useWaitCursor.Clear(control);
        if (before is null)
          control.ResetCursor();
        else
          control.Cursor = before;
      }
    }

    /// <summary>
    /// Paints the control and its visible children into <paramref name="bitmap"/> at <paramref name="targetBounds"/>,
    /// as WinForms' <c>Control.DrawToBitmap</c>: each owner-drawn control as it paints on screen
    /// (<see cref="OwnerDrawnControl.DrawTo"/>), children over their parent in z-order, everything clipped to the target.
    /// </summary>
    /// <remarks>
    /// A control drawn by a native widget (a native button, text box or list) has no off-screen rendering on any
    /// backend, so it is left out and what lies under it shows. The bitmap must be an off-screen one
    /// (<c>Bitmaps.Create</c>, an imported <c>new Bitmap(width, height)</c>).
    /// </remarks>
    /// <exception cref="ArgumentException"><paramref name="targetBounds"/> is empty or starts left of or above the bitmap.</exception>
    /// <exception cref="InvalidOperationException"><paramref name="bitmap"/> is a loaded image, which never changes.</exception>
    /// <exception cref="PlatformNotSupportedException">No backend is registered.</exception>
    public void DrawToBitmap(IImage bitmap, Rectangle targetBounds) {
      ArgumentNullException.ThrowIfNull(control);
      ArgumentNullException.ThrowIfNull(bitmap);
      if (targetBounds.Width <= 0 || targetBounds.Height <= 0 || targetBounds.X < 0 || targetBounds.Y < 0)
        throw new ArgumentException("The target must be a non-empty rectangle inside the bitmap.", nameof(targetBounds));
      if (bitmap is not IBitmapSurface surface)
        throw new InvalidOperationException("A loaded image never changes; draw on a bitmap made by Bitmaps.Create, for example Bitmaps.Create(width, height).");

      var graphics = surface.Graphics;
      graphics.PushClip(targetBounds);
      try {
        PaintTree(control, graphics, targetBounds.Location, BackendRegistry.Resolve());
      } finally {
        graphics.PopClip();
      }
    }
  }

  /// <summary>Paints <paramref name="control"/> with its top-left corner at <paramref name="at"/>, then its visible children over it.</summary>
  private static void PaintTree(Control control, IGraphics target, Point at, IPlatformBackend backend) {
    if (control.Width <= 0 || control.Height <= 0)
      return;

    var bounds = new Rectangle(at, control.Size);
    if (control is OwnerDrawnControl drawn) {
      var back = control.BackColor;
      using var layer = backend.CreateBitmapSurface(control.Width, control.Height, back.A == 255 ? back : Color.White);
      drawn.DrawTo(layer.Graphics);
      target.DrawImage(layer, bounds);
    }

    var children = control.Controls;
    if (children.Count == 0)
      return;

    var order = control switch { Panel panel => panel.ChildOrder, GroupBox group => group.ChildOrder, Form form => form.ChildOrder, _ => ContainerChildOrder.LastOnTop };
    // The top of the z-order paints last: the end of Controls, or its start.
    target.PushClip(bounds);
    try {
      for (var i = 0; i < children.Count; ++i) {
        var child = children[order == ContainerChildOrder.WindowsForms ? children.Count - 1 - i : i];
        if (child.Visible)
          PaintTree(child, target, new(at.X + child.Left, at.Y + child.Top), backend);
      }
    } finally {
      target.PopClip();
    }
  }
}
