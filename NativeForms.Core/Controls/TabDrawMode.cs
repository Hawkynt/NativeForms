namespace Hawkynt.NativeForms;

/// <summary>Who paints the content of a <see cref="TabControl"/>'s tabs, matching <c>System.Windows.Forms.TabDrawMode</c>.</summary>
public enum TabDrawMode {
  /// <summary>The control paints icon and caption itself (the default).</summary>
  Normal,

  /// <summary>
  /// The control paints each tab's background and frame, then hands its content to a
  /// <see cref="TabControl.DrawItem"/> handler.
  /// </summary>
  OwnerDrawFixed,
}
