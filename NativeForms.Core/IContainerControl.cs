namespace Hawkynt.NativeForms;

/// <summary>
/// A control that keeps track of the active control among its descendants, as Windows Forms'
/// <c>System.Windows.Forms.IContainerControl</c>: <see cref="Form"/>, <see cref="UserControl"/> and
/// <see cref="SplitContainer"/>. <see cref="Control.GetContainerControl"/> finds the nearest one.
/// </summary>
public interface IContainerControl {
  /// <summary>The control inside the container that has the focus, or had it last.</summary>
  Control? ActiveControl { get; set; }

  /// <summary>Makes <paramref name="active"/> the <see cref="ActiveControl"/>; whether it now is.</summary>
  /// <param name="active">A control inside the container.</param>
  bool ActivateControl(Control active);
}
