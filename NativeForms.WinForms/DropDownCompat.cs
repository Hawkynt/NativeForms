namespace Hawkynt.NativeForms.WinForms;

/// <summary>WinForms members around drop-downs and dragged data that have another shape in NativeForms.</summary>
public static class DropDownCompat {
  private static readonly AttachedProperty<ToolStripDropDown?> _dropDown = new();

  extension(Control control) {
    /// <summary>
    /// The drop-down a control sits in, where WinForms code sets and reads it as <c>Control.Parent</c>: a WinForms
    /// drop-down is a control, a NativeForms one a component. Setting it only keeps the link; a
    /// <see cref="ToolStripControlHost"/> is what puts the control on a strip. While none was set it is the drop-down
    /// that hosts the control, from its first opening on.
    /// </summary>
    public ToolStripDropDown? DropDownParent {
      get => _dropDown.Get(control) ?? (control.Parent as DropDownSurface)?.DropDown;
      set => _dropDown.Set(control, value);
    }
  }

  extension(DragEventArgs e) {
    /// <summary>
    /// The dragged data as an <see cref="IDataObject"/>, as WinForms' <c>DragEventArgs.Data</c>: the data object that
    /// was dragged, or a new one of the plain object given to <see cref="Control.DoDragDrop(object, DragDropEffects)"/>.
    /// </summary>
    public IDataObject DataObject => e.Data as IDataObject ?? new DataObject(e.Data);
  }
}
