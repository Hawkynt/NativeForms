namespace Hawkynt.NativeForms;

/// <summary>Whether a <see cref="Form"/> shows a size grip in its lower-right corner (<see cref="Form.SizeGripStyle"/>).</summary>
public enum SizeGripStyle {
  /// <summary>Shown on a resizable form while it is shown modally, as Windows Forms does. The default.</summary>
  Auto,

  /// <summary>Shown whenever the form can be resized.</summary>
  Show,

  /// <summary>Never shown.</summary>
  Hide,
}
