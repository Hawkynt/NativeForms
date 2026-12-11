namespace Hawkynt.NativeForms;

/// <summary>
/// The states an <see cref="AccessibleObject"/> reports to assistive technology, combined as flags.
/// </summary>
/// <remarks>
/// Named and numbered as Windows Forms (and MSAA) number them, so a port reads the same; each backend maps
/// them onto its own vocabulary (ATK states on GTK, UI Automation properties and patterns on Windows,
/// <c>AX…</c> attributes on macOS).
/// </remarks>
[Flags]
public enum AccessibleStates {
  /// <summary>Nothing worth announcing.</summary>
  None = 0,

  /// <summary>Disabled: present, but not available to act on.</summary>
  Unavailable = 0x1,

  /// <summary>Selected, in a container that tracks a selection.</summary>
  Selected = 0x2,

  /// <summary>Has the keyboard focus.</summary>
  Focused = 0x4,

  /// <summary>Pressed, as a toggle button held down.</summary>
  Pressed = 0x8,

  /// <summary>Checked.</summary>
  Checked = 0x10,

  /// <summary>Neither checked nor unchecked: the third state of a three-state check box.</summary>
  Mixed = 0x20,

  /// <summary>Its value cannot be edited.</summary>
  ReadOnly = 0x40,

  /// <summary>An expanded node: its children are shown.</summary>
  Expanded = 0x200,

  /// <summary>A collapsed node that has children to show.</summary>
  Collapsed = 0x400,

  /// <summary>Hidden.</summary>
  Invisible = 0x8000,

  /// <summary>Scrolled out of view, though it exists.</summary>
  Offscreen = 0x10000,

  /// <summary>Can take the keyboard focus.</summary>
  Focusable = 0x100000,

  /// <summary>Can be selected.</summary>
  Selectable = 0x200000,

  /// <summary>A container that allows more than one selected child.</summary>
  MultiSelectable = 0x1000000,
}
