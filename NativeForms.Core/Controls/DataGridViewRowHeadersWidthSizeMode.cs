namespace Hawkynt.NativeForms;

/// <summary>How the width of a <see cref="DataGridView"/>'s row-header column is decided.</summary>
/// <remarks>
/// Row headers carry only the current-row marker, so every automatic mode sizes the column to the
/// marker and the row-header style's padding.
/// </remarks>
public enum DataGridViewRowHeadersWidthSizeMode {
  /// <summary><see cref="DataGridView.RowHeaderWidth"/>, which the user can change by dragging the
  /// column's right edge. The default.</summary>
  EnableResizing,

  /// <summary><see cref="DataGridView.RowHeaderWidth"/>, fixed.</summary>
  DisableResizing,

  /// <summary>Fitted to the content of every row header.</summary>
  AutoSizeToAllHeaders,

  /// <summary>Fitted to the content of the row headers on screen.</summary>
  AutoSizeToDisplayedHeaders,

  /// <summary>Fitted to the content of the first row header.</summary>
  AutoSizeToFirstHeader,
}
