namespace Hawkynt.NativeForms;

/// <summary>How the height of a <see cref="DataGridView"/>'s column-header row is decided.</summary>
public enum DataGridViewColumnHeadersHeightSizeMode {
  /// <summary><see cref="DataGridView.ColumnHeaderHeight"/>, which the user can change by dragging the
  /// header row's bottom edge. The default.</summary>
  EnableResizing,

  /// <summary><see cref="DataGridView.ColumnHeaderHeight"/>, fixed.</summary>
  DisableResizing,

  /// <summary>Tall enough for the tallest header caption, wrapped when the header style wraps.</summary>
  AutoSize,
}
