namespace Hawkynt.NativeForms;

/// <summary>
/// Which controls <see cref="Form.ValidateChildren(ValidationConstraints)"/> validates — the Windows Forms
/// <c>ValidationConstraints</c>. The flags combine: each one skips the controls that fail it.
/// </summary>
[Flags]
public enum ValidationConstraints {
  /// <summary>Every descendant, whatever its state.</summary>
  None = 0,

  /// <summary>Only controls that can take the focus (no labels, panels or group boxes).</summary>
  Selectable = 1,

  /// <summary>Only enabled controls.</summary>
  Enabled = 2,

  /// <summary>Only visible controls.</summary>
  Visible = 4,

  /// <summary>Only tab stops.</summary>
  TabStop = 8,

  /// <summary>Only the container's own children, not their descendants.</summary>
  ImmediateChildren = 16,
}
