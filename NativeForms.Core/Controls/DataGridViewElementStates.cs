namespace Hawkynt.NativeForms;

/// <summary>The states of a grid cell or row, as WinForms' <c>DataGridViewElementStates</c> names them.</summary>
[Flags]
public enum DataGridViewElementStates {
  /// <summary>No state.</summary>
  None = 0,

  /// <summary>On screen.</summary>
  Displayed = 1,

  /// <summary>Frozen: it does not scroll.</summary>
  Frozen = 2,

  /// <summary>It refuses edits.</summary>
  ReadOnly = 4,

  /// <summary>The user may resize it.</summary>
  Resizable = 8,

  /// <summary>Its resizability is its own rather than inherited.</summary>
  ResizableSet = 16,

  /// <summary>Selected.</summary>
  Selected = 32,

  /// <summary>Shown rather than hidden.</summary>
  Visible = 64,
}
