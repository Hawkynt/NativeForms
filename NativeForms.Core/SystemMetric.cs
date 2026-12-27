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

  /// <summary>How long the pointer rests on a window before active window tracking activates it, in milliseconds.</summary>
  ActiveWindowTrackingDelay,

  /// <summary>How minimized windows are arranged: the Win32 <c>SM_ARRANGE</c> bits of <see cref="ArrangeStartingPosition"/> and <see cref="ArrangeDirection"/>.</summary>
  Arrange,

  /// <summary>How the system was started: a <see cref="NativeForms.BootMode"/> value.</summary>
  BootMode,

  /// <summary>The multiplier of a sizable window's border width.</summary>
  BorderMultiplierFactor,

  /// <summary>The width of a caption button, in pixels.</summary>
  CaptionButtonWidth,

  /// <summary>The height of a caption button.</summary>
  CaptionButtonHeight,

  /// <summary>The caret's width, in pixels.</summary>
  CaretWidth,

  /// <summary>Whether the system handles double-byte character sets: 1 or 0.</summary>
  DbcsEnabled,

  /// <summary>Whether the system is a debug build: 1 or 0.</summary>
  DebugOS,

  /// <summary>The ClearType contrast, 1000 to 2200.</summary>
  FontSmoothingContrast,

  /// <summary>The font smoothing kind: 1 standard, 2 ClearType.</summary>
  FontSmoothingType,

  /// <summary>The width of the left and right edges of the focus rectangle, in pixels.</summary>
  FocusBorderWidth,

  /// <summary>The height of the top and bottom edges of the focus rectangle.</summary>
  FocusBorderHeight,

  /// <summary>The width of a horizontal scroll bar's thumb, in pixels.</summary>
  HorizontalScrollBarThumbWidth,

  /// <summary>The height of a vertical scroll bar's thumb, in pixels.</summary>
  VerticalScrollBarThumbHeight,

  /// <summary>The width of an icon's cell in a large icon view, in pixels.</summary>
  IconHorizontalSpacing,

  /// <summary>The height of an icon's cell in a large icon view.</summary>
  IconVerticalSpacing,

  /// <summary>The width of the grid cell icons are arranged in, in pixels.</summary>
  IconSpacingWidth,

  /// <summary>The height of that cell.</summary>
  IconSpacingHeight,

  /// <summary>Whether a window activates when the pointer rests on it: 1 or 0.</summary>
  ActiveWindowTracking,

  /// <summary>Whether drop-down lists slide open: 1 or 0.</summary>
  ComboBoxAnimation,

  /// <summary>Whether menus and tool tips cast a shadow: 1 or 0.</summary>
  DropShadow,

  /// <summary>Whether menus are drawn flat: 1 or 0.</summary>
  FlatMenu,

  /// <summary>Whether fonts are smoothed: 1 or 0.</summary>
  FontSmoothing,

  /// <summary>Whether items under the pointer are highlighted: 1 or 0.</summary>
  HotTracking,

  /// <summary>Whether icon titles wrap: 1 or 0.</summary>
  IconTitleWrap,

  /// <summary>Whether the user relies on the keyboard: 1 or 0.</summary>
  KeyboardPreferred,

  /// <summary>Whether list boxes scroll smoothly: 1 or 0.</summary>
  ListBoxSmoothScrolling,

  /// <summary>Whether menus animate as they open: 1 or 0.</summary>
  MenuAnimation,

  /// <summary>Whether menus fade in (1) or slide (0).</summary>
  MenuFade,

  /// <summary>Whether windows animate as they minimize and restore: 1 or 0.</summary>
  MinimizeRestoreAnimation,

  /// <summary>Whether a chosen menu item fades out: 1 or 0.</summary>
  SelectionFade,

  /// <summary>Whether the pointer moves to a dialog's default button: 1 or 0.</summary>
  SnapToDefaultButton,

  /// <summary>Whether captions are drawn with a gradient: 1 or 0.</summary>
  GradientCaptions,

  /// <summary>Whether tool tips animate: 1 or 0.</summary>
  ToolTipAnimation,

  /// <summary>Whether access keys are always underlined (1) or only once Alt is pressed (0).</summary>
  KeyboardCues,

  /// <summary>Whether the user-interface effects are on: 1 or 0.</summary>
  UIEffects,

  /// <summary>The height of the Kanji window at the screen's bottom, in pixels.</summary>
  KanjiWindowHeight,

  /// <summary>The widest a window can be dragged, in pixels.</summary>
  MaxTrackWidth,

  /// <summary>The tallest a window can be dragged.</summary>
  MaxTrackHeight,

  /// <summary>The width of a menu bar button, in pixels.</summary>
  MenuButtonWidth,

  /// <summary>The height of a menu bar button.</summary>
  MenuButtonHeight,

  /// <summary>The width of a menu check mark, in pixels.</summary>
  MenuCheckWidth,

  /// <summary>The height of a menu check mark.</summary>
  MenuCheckHeight,

  /// <summary>Whether Hebrew and Arabic are enabled: 1 or 0.</summary>
  MidEastEnabled,

  /// <summary>The narrowest a window can be dragged, in pixels.</summary>
  MinTrackWidth,

  /// <summary>The shortest a window can be dragged.</summary>
  MinTrackHeight,

  /// <summary>The width of a minimized window, in pixels.</summary>
  MinimizedWidth,

  /// <summary>The height of a minimized window.</summary>
  MinimizedHeight,

  /// <summary>The width of the grid cell minimized windows are arranged in, in pixels.</summary>
  MinimizedSpacingWidth,

  /// <summary>The height of that cell.</summary>
  MinimizedSpacingHeight,

  /// <summary>The narrowest a window can be, in pixels.</summary>
  MinimumWindowWidth,

  /// <summary>The shortest a window can be.</summary>
  MinimumWindowHeight,

  /// <summary>The pointer speed, 1 (slowest) to 20.</summary>
  MouseSpeed,

  /// <summary>Whether a wheel mouse is installed: 1 or 0.</summary>
  NativeMouseWheel,

  /// <summary>Whether a network is present: 1 or 0.</summary>
  Network,

  /// <summary>Whether pen extensions are installed: 1 or 0.</summary>
  PenWindows,

  /// <summary>Whether pop-up menus open to the left of their item (1) or the right (0).</summary>
  MenuDropAlignment,

  /// <summary>The primary display's rotation: a <see cref="NativeForms.ScreenOrientation"/> value.</summary>
  ScreenOrientation,

  /// <summary>Whether a security manager is present: 1 or 0.</summary>
  Secure,

  /// <summary>Whether the user wants sounds shown visually: 1 or 0.</summary>
  ShowSounds,

  /// <summary>The width of a sizable window's border, in pixels.</summary>
  SizingBorderWidth,

  /// <summary>The width of a small (tool window) caption button, in pixels.</summary>
  SmallCaptionButtonWidth,

  /// <summary>The height of a small caption button.</summary>
  SmallCaptionButtonHeight,

  /// <summary>Whether the system runs on mains power: a <see cref="NativeForms.PowerLineStatus"/> value.</summary>
  PowerLineStatus,

  /// <summary>The battery's charge: a <see cref="NativeForms.BatteryChargeStatus"/> value.</summary>
  BatteryChargeStatus,

  /// <summary>The battery's charge in percent, 0 to 100, or 255 when unknown.</summary>
  BatteryLifePercent,

  /// <summary>The battery's remaining run time in seconds, or -1 when unknown.</summary>
  BatteryLifeRemaining,

  /// <summary>The battery's run time when full in seconds, or -1 when unknown.</summary>
  BatteryFullLifetime,
}
