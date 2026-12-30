namespace Hawkynt.NativeForms;

/// <summary>When an <see cref="ErrorProvider"/> icon blinks to draw the eye to a new error.</summary>
public enum ErrorBlinkStyle {
  /// <summary>Blinks when an error appears or its message changes, then stays lit.</summary>
  BlinkIfDifferentError,

  /// <summary>Blinks for as long as the error is shown, and again whenever it is set, changed or not.</summary>
  AlwaysBlink,

  /// <summary>Never blinks.</summary>
  NeverBlink,
}
