namespace Hawkynt.NativeForms;

/// <summary>
/// The edge a <see cref="DataGridView"/> draws around its header cells while
/// <see cref="DataGridView.EnableHeadersVisualStyles"/> is off; the platform's header part draws its own.
/// </summary>
public enum DataGridViewHeaderBorderStyle {
  /// <summary>Drawn as <see cref="Single"/>.</summary>
  Custom,

  /// <summary>One line in the theme's border colour.</summary>
  Single,

  /// <summary>A raised edge: light above and to the left, dark below and to the right. The default.</summary>
  Raised,

  /// <summary>A sunken edge: dark above and to the left, light below and to the right.</summary>
  Sunken,

  /// <summary>No edge.</summary>
  None,
}
