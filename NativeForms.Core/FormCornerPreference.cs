namespace Hawkynt.NativeForms;

/// <summary>How the corners of a <see cref="Form"/>'s frame are drawn (<see cref="Form.FormCornerPreference"/>).</summary>
public enum FormCornerPreference {
  /// <summary>The platform decides. The default.</summary>
  Default,

  /// <summary>Square corners.</summary>
  DoNotRound,

  /// <summary>Rounded corners.</summary>
  Round,

  /// <summary>Rounded corners with a small radius.</summary>
  RoundSmall,
}
