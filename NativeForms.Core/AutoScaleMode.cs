namespace Hawkynt.NativeForms;

/// <summary>
/// What a <see cref="Form"/> scales its layout by when it opens on a display other than the one it
/// was designed for — the Windows Forms enumeration, value for value.
/// </summary>
public enum AutoScaleMode {
  /// <summary>No automatic scaling: every size is a device pixel.</summary>
  None = 0,

  /// <summary>Scale by the form font's average character size against the designed one.</summary>
  Font = 1,

  /// <summary>Scale by the display's DPI against the designed one.</summary>
  Dpi = 2,

  /// <summary>Use the parent's mode; a top-level form has none, so it does not scale.</summary>
  Inherit = 3,
}
