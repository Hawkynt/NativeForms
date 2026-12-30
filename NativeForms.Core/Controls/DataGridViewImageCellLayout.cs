namespace Hawkynt.NativeForms;

/// <summary>How an <see cref="DataGridViewColumnKind.Image"/> cell lays its image out, as WinForms names it.</summary>
public enum DataGridViewImageCellLayout {
  /// <summary>Not set: the cell lays the image out as <see cref="Normal"/> does.</summary>
  NotSet = 0,

  /// <summary>At its own size, centred in the cell and cut off at the cell's edges.</summary>
  Normal = 1,

  /// <summary>Stretched over the whole cell, whatever its proportions.</summary>
  Stretch = 2,

  /// <summary>As large as fits in the cell with its proportions kept, centred.</summary>
  Zoom = 3,
}
