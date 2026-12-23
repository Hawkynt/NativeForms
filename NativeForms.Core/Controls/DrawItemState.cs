namespace Hawkynt.NativeForms;

/// <summary>
/// The state of a row handed to a <c>DrawItem</c> handler (<see cref="DrawItemEventArgs.State"/>),
/// matching <c>System.Windows.Forms.DrawItemState</c>. Flags combine.
/// </summary>
[Flags]
public enum DrawItemState {
  /// <summary>No particular state.</summary>
  None = 0,

  /// <summary>The row is selected (in a drop-down: the row under the pointer or the keyboard caret).</summary>
  Selected = 1,

  /// <summary>The row is greyed out.</summary>
  Grayed = 2,

  /// <summary>The row is unavailable because its control is disabled.</summary>
  Disabled = 4,

  /// <summary>The row is checked.</summary>
  Checked = 8,

  /// <summary>The row carries the keyboard focus.</summary>
  Focus = 16,

  /// <summary>The row is in its default visual state.</summary>
  Default = 32,

  /// <summary>The row is under the pointer.</summary>
  HotLight = 64,

  /// <summary>The row's control is not active.</summary>
  Inactive = 128,

  /// <summary>The row is drawn without keyboard accelerators.</summary>
  NoAccelerator = 256,

  /// <summary>The row is drawn without a focus rectangle.</summary>
  NoFocusRect = 512,

  /// <summary>The row being drawn is the closed field of a combo box, not a row of its drop-down.</summary>
  ComboBoxEdit = 4096,
}
