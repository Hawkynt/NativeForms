namespace Hawkynt.NativeForms;

/// <summary>
/// How an auto-sized control follows its content, as in Windows Forms (same values): the
/// <see cref="Control.AutoSize"/> mode of a <see cref="Button"/>, <see cref="Panel"/>,
/// <see cref="GroupBox"/>, <see cref="Form"/> or <see cref="UserControl"/>.
/// </summary>
public enum AutoSizeMode {
  /// <summary>The control grows and shrinks to fit its content exactly.</summary>
  GrowAndShrink = 0,

  /// <summary>The control grows to fit its content but never shrinks below its current size.</summary>
  GrowOnly = 1,
}
