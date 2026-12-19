namespace Hawkynt.NativeForms;

/// <summary>Where an <see cref="ErrorProvider"/> puts its icon relative to the control it marks.</summary>
public enum ErrorIconAlignment {
  /// <summary>Left of the control, level with its top edge.</summary>
  TopLeft,

  /// <summary>Right of the control, level with its top edge.</summary>
  TopRight,

  /// <summary>Left of the control, centred vertically on it.</summary>
  MiddleLeft,

  /// <summary>Right of the control, centred vertically on it.</summary>
  MiddleRight,

  /// <summary>Left of the control, level with its bottom edge.</summary>
  BottomLeft,

  /// <summary>Right of the control, level with its bottom edge.</summary>
  BottomRight,
}
