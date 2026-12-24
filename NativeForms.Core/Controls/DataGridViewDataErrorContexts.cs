namespace Hawkynt.NativeForms;

/// <summary>Where a <see cref="DataGridView.DataError"/> happened; the values are those of WinForms.</summary>
[Flags]
public enum DataGridViewDataErrorContexts {
  /// <summary>While formatting a value for display.</summary>
  Formatting = 0x0001,

  /// <summary>While showing a cell.</summary>
  Display = 0x0002,

  /// <summary>While measuring a cell's preferred size.</summary>
  PreferredSize = 0x0004,

  /// <summary>While deleting a row.</summary>
  RowDeletion = 0x0008,

  /// <summary>While converting an edited value.</summary>
  Parsing = 0x0100,

  /// <summary>While storing an edited value.</summary>
  Commit = 0x0200,

  /// <summary>While restoring a cell's value after a cancelled edit.</summary>
  InitialValueRestoration = 0x0400,

  /// <summary>While the grid lost the focus.</summary>
  LeaveControl = 0x0800,

  /// <summary>While the current cell moved.</summary>
  CurrentCellChange = 0x1000,

  /// <summary>While scrolling.</summary>
  Scroll = 0x2000,

  /// <summary>While copying to the clipboard.</summary>
  ClipboardContent = 0x4000,
}
