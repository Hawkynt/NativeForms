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

  /// <summary>Neither checked nor unchecked; the same flag as <see cref="Mixed"/>.</summary>
  Indeterminate = 0x20,

  /// <summary>Its value cannot be edited.</summary>
  ReadOnly = 0x40,

  /// <summary>Under the mouse pointer, and highlighted for it.</summary>
  HotTracked = 0x80,

  /// <summary>The default button or menu item: Enter presses it.</summary>
  Default = 0x100,

  /// <summary>An expanded node: its children are shown.</summary>
  Expanded = 0x200,

  /// <summary>A collapsed node that has children to show.</summary>
  Collapsed = 0x400,

  /// <summary>Busy and not responding to the user for now.</summary>
  Busy = 0x800,

  /// <summary>Not fixed to its parent's edges: a floating tool window.</summary>
  Floating = 0x1000,

  /// <summary>Scrolling or moving its content on its own, as a marquee.</summary>
  Marqueed = 0x2000,

  /// <summary>Changing its look on its own, as an animation.</summary>
  Animated = 0x4000,

  /// <summary>Hidden.</summary>
  Invisible = 0x8000,

  /// <summary>Scrolled out of view, though it exists.</summary>
  Offscreen = 0x10000,

  /// <summary>Its size can be changed.</summary>
  Sizeable = 0x20000,

  /// <summary>It can be moved.</summary>
  Moveable = 0x40000,

  /// <summary>Speaks for itself, so a screen reader should not read it.</summary>
  SelfVoicing = 0x80000,

  /// <summary>Can take the keyboard focus.</summary>
  Focusable = 0x100000,

  /// <summary>Can be selected.</summary>
  Selectable = 0x200000,

  /// <summary>A link.</summary>
  Linked = 0x400000,

  /// <summary>A link that was followed before.</summary>
  Traversed = 0x800000,

  /// <summary>A container that allows more than one selected child.</summary>
  MultiSelectable = 0x1000000,

  /// <summary>A container whose selection can be extended (Shift-click) as well as added to.</summary>
  ExtSelectable = 0x2000000,

  /// <summary>Low-priority information the user should be told about.</summary>
  AlertLow = 0x4000000,

  /// <summary>Information of medium priority the user should be told about.</summary>
  AlertMedium = 0x8000000,

  /// <summary>Important information the user must be told about at once.</summary>
  AlertHigh = 0x10000000,

  /// <summary>A password field or other protected content, which is not read out.</summary>
  Protected = 0x20000000,

  /// <summary>Opens a menu or another pop-up.</summary>
  HasPopup = 0x40000000,

  /// <summary>Every valid state flag together.</summary>
  Valid = 0x3fffffff,
}
