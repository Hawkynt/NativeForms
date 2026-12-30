namespace Hawkynt.NativeForms;

/// <summary>The direction minimized windows are arranged in (<see cref="SystemInformation.ArrangeDirection"/>); the values are WinForms' and the Win32 <c>ARW_*</c> bits.</summary>
[Flags]
public enum ArrangeDirection {
  /// <summary>Left to right, along a row.</summary>
  Left = 0,

  /// <summary>Left to right, along a row (the same bits as <see cref="Left"/>).</summary>
  Right = 0,

  /// <summary>Bottom to top, along a column.</summary>
  Up = 4,

  /// <summary>Top to bottom, along a column (the same bits as <see cref="Up"/>).</summary>
  Down = 4,
}

/// <summary>The corner minimized windows are arranged from (<see cref="SystemInformation.ArrangeStartingPosition"/>); the values are WinForms' and the Win32 <c>ARW_*</c> bits.</summary>
[Flags]
public enum ArrangeStartingPosition {
  /// <summary>The bottom-left corner of the screen.</summary>
  BottomLeft = 0,

  /// <summary>The bottom-right corner.</summary>
  BottomRight = 1,

  /// <summary>The top-left corner.</summary>
  TopLeft = 2,

  /// <summary>The top-right corner.</summary>
  TopRight = 3,

  /// <summary>Minimized windows are hidden off the screen.</summary>
  Hide = 8,
}

/// <summary>How the system was started (<see cref="SystemInformation.BootMode"/>).</summary>
public enum BootMode {
  /// <summary>The normal start.</summary>
  Normal = 0,

  /// <summary>Safe mode, without the network.</summary>
  FailSafe = 1,

  /// <summary>Safe mode with the network.</summary>
  FailSafeWithNetwork = 2,
}

/// <summary>How far the primary display is rotated (<see cref="SystemInformation.ScreenOrientation"/>).</summary>
public enum ScreenOrientation {
  /// <summary>Not rotated.</summary>
  Angle0 = 0,

  /// <summary>Rotated by 90 degrees.</summary>
  Angle90 = 1,

  /// <summary>Rotated by 180 degrees.</summary>
  Angle180 = 2,

  /// <summary>Rotated by 270 degrees.</summary>
  Angle270 = 3,
}

/// <summary>Whether the system runs on mains power (<see cref="PowerStatus.PowerLineStatus"/>).</summary>
public enum PowerLineStatus {
  /// <summary>On battery.</summary>
  Offline = 0,

  /// <summary>On mains power.</summary>
  Online = 1,

  /// <summary>The platform does not tell.</summary>
  Unknown = 255,
}

/// <summary>The battery's charge (<see cref="PowerStatus.BatteryChargeStatus"/>); the values are WinForms' and the Win32 <c>BatteryFlag</c> bits.</summary>
[Flags]
public enum BatteryChargeStatus {
  /// <summary>More than 66 percent.</summary>
  High = 1,

  /// <summary>Less than 33 percent.</summary>
  Low = 2,

  /// <summary>Less than 5 percent.</summary>
  Critical = 4,

  /// <summary>Charging.</summary>
  Charging = 8,

  /// <summary>The system has no battery.</summary>
  NoSystemBattery = 128,

  /// <summary>The platform does not tell.</summary>
  Unknown = 255,
}

/// <summary>A system setting <see cref="OSFeature.IsPresent(SystemParameter)"/> asks about.</summary>
public enum SystemParameter {
  /// <summary><see cref="SystemInformation.IsDropShadowEnabled"/>.</summary>
  DropShadow = 0,

  /// <summary><see cref="SystemInformation.IsFlatMenuEnabled"/>.</summary>
  FlatMenu = 1,

  /// <summary><see cref="SystemInformation.FontSmoothingContrast"/>.</summary>
  FontSmoothingContrastMetric = 2,

  /// <summary><see cref="SystemInformation.FontSmoothingType"/>.</summary>
  FontSmoothingTypeMetric = 3,

  /// <summary><see cref="SystemInformation.IsMenuFadeEnabled"/>.</summary>
  MenuFadeEnabled = 4,

  /// <summary><see cref="SystemInformation.IsSelectionFadeEnabled"/>.</summary>
  SelectionFade = 5,

  /// <summary><see cref="SystemInformation.IsToolTipAnimationEnabled"/>.</summary>
  ToolTipAnimationMetric = 6,

  /// <summary><see cref="SystemInformation.UIEffectsEnabled"/>.</summary>
  UIEffects = 7,

  /// <summary><see cref="SystemInformation.CaretWidth"/>.</summary>
  CaretWidthMetric = 8,

  /// <summary><see cref="SystemInformation.VerticalFocusThickness"/>.</summary>
  VerticalFocusThicknessMetric = 9,

  /// <summary><see cref="SystemInformation.HorizontalFocusThickness"/>.</summary>
  HorizontalFocusThicknessMetric = 10,
}

/// <summary>The kind of a Windows security identifier (the Win32 <c>SID_NAME_USE</c> values), as WinForms declares it.</summary>
public enum SecurityIDType {
  /// <summary>A user.</summary>
  User = 1,

  /// <summary>A group.</summary>
  Group = 2,

  /// <summary>A domain.</summary>
  Domain = 3,

  /// <summary>An alias.</summary>
  Alias = 4,

  /// <summary>A well-known group.</summary>
  WellKnownGroup = 5,

  /// <summary>A deleted account.</summary>
  DeletedAccount = 6,

  /// <summary>An invalid identifier.</summary>
  Invalid = 7,

  /// <summary>An identifier of an unknown kind.</summary>
  Unknown = 8,

  /// <summary>A computer.</summary>
  Computer = 9,
}
