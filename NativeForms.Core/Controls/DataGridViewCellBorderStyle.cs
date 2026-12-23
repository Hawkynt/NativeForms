namespace Hawkynt.NativeForms;

/// <summary>Which lines a <see cref="DataGridView"/> draws between its cells, and how.</summary>
public enum DataGridViewCellBorderStyle {
  /// <summary>Drawn as <see cref="Single"/>; the grid has no per-cell borders of the caller's own.</summary>
  Custom,

  /// <summary>One line in <see cref="DataGridView.GridColor"/> below and to the right of every cell. The default.</summary>
  Single,

  /// <summary>A raised edge: light above and to the left, dark below and to the right.</summary>
  Raised,

  /// <summary>A sunken edge: dark above and to the left, light below and to the right.</summary>
  Sunken,

  /// <summary>No lines.</summary>
  None,

  /// <summary>Single lines between columns only.</summary>
  SingleVertical,

  /// <summary>Raised edges between columns only.</summary>
  RaisedVertical,

  /// <summary>Sunken edges between columns only.</summary>
  SunkenVertical,

  /// <summary>Single lines between rows only.</summary>
  SingleHorizontal,

  /// <summary>Raised edges between rows only.</summary>
  RaisedHorizontal,

  /// <summary>Sunken edges between rows only.</summary>
  SunkenHorizontal,
}
