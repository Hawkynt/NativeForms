namespace Hawkynt.NativeForms;

/// <summary>
/// A desktop metric or setting a backend can report through <see cref="Backends.IPlatformBackend.GetSystemMetric"/>;
/// <see cref="SystemInformation"/> reads them. Lengths are device pixels.
/// </summary>
public enum SystemMetric {
  /// <summary>Whether the primary and secondary mouse buttons are swapped: 1 or 0.</summary>
  MouseButtonsSwapped,

  /// <summary>The number of mouse buttons.</summary>
  MouseButtons,

  /// <summary>The lines one wheel notch scrolls.</summary>
  MouseWheelScrollLines,

  /// <summary>The longest time between the clicks of a double click, in milliseconds.</summary>
  DoubleClickTime,

  /// <summary>The width of the area the second click of a double click must land in, in pixels.</summary>
  DoubleClickWidth,

  /// <summary>The height of that area.</summary>
  DoubleClickHeight,

  /// <summary>The width of the area the pointer may move in before a drag starts, in pixels.</summary>
  DragWidth,

  /// <summary>The height of that area.</summary>
  DragHeight,

  /// <summary>How long the pointer rests before a hover, in milliseconds.</summary>
  MouseHoverTime,

  /// <summary>The width of the area the pointer may move in and still hover, in pixels.</summary>
  MouseHoverWidth,

  /// <summary>The height of that area.</summary>
  MouseHoverHeight,

  /// <summary>How long a submenu waits before it opens, in milliseconds.</summary>
  MenuShowDelay,

  /// <summary>The caret's blink half-period, in milliseconds.</summary>
  CaretBlinkTime,

  /// <summary>The keyboard repeat delay, 0 (shortest) to 3.</summary>
  KeyboardDelay,

  /// <summary>The keyboard repeat speed, 0 (slowest) to 31.</summary>
  KeyboardSpeed,

  /// <summary>The width of a thin window border, in pixels.</summary>
  BorderWidth,

  /// <summary>The height of a thin window border.</summary>
  BorderHeight,

  /// <summary>The width of a three-dimensional border, in pixels.</summary>
  Border3DWidth,

  /// <summary>The height of a three-dimensional border.</summary>
  Border3DHeight,

  /// <summary>The width of a fixed (not sizable) window frame, in pixels.</summary>
  FixedFrameBorderWidth,

  /// <summary>The height of a fixed window frame.</summary>
  FixedFrameBorderHeight,

  /// <summary>The width of a sizable window frame, in pixels.</summary>
  FrameBorderWidth,

  /// <summary>The height of a sizable window frame.</summary>
  FrameBorderHeight,

  /// <summary>The height of a window caption, in pixels.</summary>
  CaptionHeight,

  /// <summary>The height of a tool window's caption, in pixels.</summary>
  ToolWindowCaptionHeight,

  /// <summary>The height of one menu bar line, in pixels.</summary>
  MenuHeight,

  /// <summary>The width of a vertical scroll bar, in pixels.</summary>
  VerticalScrollBarWidth,

  /// <summary>The height of a horizontal scroll bar, in pixels.</summary>
  HorizontalScrollBarHeight,

  /// <summary>The height of a vertical scroll bar's arrow, in pixels.</summary>
  VerticalScrollBarArrowHeight,

  /// <summary>The width of a horizontal scroll bar's arrow, in pixels.</summary>
  HorizontalScrollBarArrowWidth,

  /// <summary>The width of a large icon, in pixels.</summary>
  IconWidth,

  /// <summary>The height of a large icon.</summary>
  IconHeight,

  /// <summary>The width of a small icon, in pixels.</summary>
  SmallIconWidth,

  /// <summary>The height of a small icon.</summary>
  SmallIconHeight,

  /// <summary>The width of a cursor, in pixels.</summary>
  CursorWidth,

  /// <summary>The height of a cursor.</summary>
  CursorHeight,
}
