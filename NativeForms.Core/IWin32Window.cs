namespace Hawkynt.NativeForms;

/// <summary>
/// A window by its native handle, as Windows Forms defines it: what the owner parameters of
/// <see cref="Form.ShowDialog(IWin32Window?)"/>, <see cref="Form.Show(IWin32Window?)"/>,
/// <see cref="CommonDialog.ShowDialog(IWin32Window?)"/> and <see cref="MessageBox"/> take. Every
/// <see cref="Control"/> is one; any other implementation names a window by <see cref="Handle"/>.
/// </summary>
public interface IWin32Window {
  /// <summary>The native handle of the window (an HWND, a GtkWidget*, an NSView*); 0 while it has none.</summary>
  nint Handle { get; }
}

/// <summary>Turns an owner given as an <see cref="IWin32Window"/> into the form that owns.</summary>
internal static class Win32WindowOwner {
  /// <summary>
  /// The top-level form of <paramref name="window"/>, as Windows Forms resolves an owner: a control
  /// stands for the form at the top of its parent chain (an MDI child for its frame); any other window
  /// for the open form with its <see cref="IWin32Window.Handle"/>; <see langword="null"/> when there is none.
  /// </summary>
  internal static Form? OwnerForm(this IWin32Window? window) {
    switch (window) {
      case null:
        return null;
      case Control control: {
        var root = control;
        while (root.Parent is { } parent)
          root = parent;
        var form = root as Form ?? control.FindForm();
        while (form?.MdiParent is { } frame)
          form = frame;
        return form;
      }
    }

    var handle = window.Handle;
    if (handle == 0)
      return null;
    foreach (Form form in Application.OpenForms)
      if (form.Handle == handle)
        return form;
    return null;
  }
}
