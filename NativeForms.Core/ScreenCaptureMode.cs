namespace Hawkynt.NativeForms;

/// <summary>What screen captures and recordings see of a <see cref="Form"/> (<see cref="Form.FormScreenCaptureMode"/>).</summary>
public enum ScreenCaptureMode {
  /// <summary>The window is captured like any other. The default.</summary>
  Allow,

  /// <summary>The window's place is captured, its content is not: it shows as a black rectangle.</summary>
  HideContent,

  /// <summary>The window is left out of captures altogether; what is behind it shows instead.</summary>
  HideWindow,
}
