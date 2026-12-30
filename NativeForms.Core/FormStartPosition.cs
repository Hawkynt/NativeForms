namespace Hawkynt.NativeForms;

/// <summary>
/// Where a <see cref="Form"/> is placed when it is first shown. Applied once, at
/// <see cref="Application.Run(Form)"/>/<see cref="Form.ShowDialog(IWin32Window?)"/> time, by computing the final
/// <see cref="Control.Bounds"/> in the core before the window is realized — the peers never see the
/// policy, only the resulting rectangle.
/// </summary>
public enum FormStartPosition {
  /// <summary>The form appears exactly at its <see cref="Control.Bounds"/>.</summary>
  Manual,

  /// <summary>The form is centered on the primary screen.</summary>
  CenterScreen,

  /// <summary>
  /// The form is centered within its owner's bounds; shown without an owner it falls back to
  /// <see cref="CenterScreen"/>.
  /// </summary>
  CenterParent,

  /// <summary>
  /// The desktop picks the location and the form keeps its size: successive forms cascade down from the top-left
  /// corner of the primary screen's working area, one caption and frame apart, and start over at the corner when
  /// the next one would leave the working area.
  /// </summary>
  WindowsDefaultLocation,

  /// <summary>
  /// The desktop picks location and size: the location as <see cref="WindowsDefaultLocation"/> does, the size
  /// three quarters of the working area — the rule Wine documents for an overlapped window created with
  /// <c>CW_USEDEFAULT</c>.
  /// </summary>
  WindowsDefaultBounds,
}
