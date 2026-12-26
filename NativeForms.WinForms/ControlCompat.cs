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
  }
}
