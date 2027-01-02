namespace Hawkynt.NativeForms;

/// <summary>How a data grid determines the height of each row.</summary>
public enum DataGridViewAutoSizeRowsMode {
  /// <summary>Use the default row height unless a row selector supplies another height.</summary>
  None,

  /// <summary>Grow rows to fit all wrapped text cells, measuring on demand.</summary>
  AllCells,
}
