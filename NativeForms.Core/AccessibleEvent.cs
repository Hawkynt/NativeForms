namespace Hawkynt.NativeForms;

/// <summary>What changed about an <see cref="AccessibleObject"/>, as raised to the platform.</summary>
/// <remarks>
/// Named and numbered as Windows Forms' <c>AccessibleEvents</c> (the Win32 <c>EVENT_SYSTEM_*</c> and
/// <c>EVENT_OBJECT_*</c> WinEvent ids), so a port that raises its own through
/// <see cref="ControlAccessibleObject.NotifyClients(AccessibleEvent)"/> or
/// <c>Control.AccessibilityNotifyClients</c> reads the same. Each backend raises what its platform has a
/// word for; on Windows the rest go out as the WinEvent itself.
/// </remarks>
public enum AccessibleEvent {
  /// <summary>A system sound was played.</summary>
  SystemSound = 0x1,

  /// <summary>An alert was raised.</summary>
  SystemAlert = 0x2,

  /// <summary>The foreground window changed.</summary>
  SystemForeground = 0x3,

  /// <summary>A menu bar was entered.</summary>
  SystemMenuStart = 0x4,

  /// <summary>A menu bar was left.</summary>
  SystemMenuEnd = 0x5,

  /// <summary>A pop-up menu was shown.</summary>
  SystemMenuPopupStart = 0x6,

  /// <summary>A pop-up menu was closed.</summary>
  SystemMenuPopupEnd = 0x7,

  /// <summary>A window captured the mouse.</summary>
  SystemCaptureStart = 0x8,

  /// <summary>A window released the mouse.</summary>
  SystemCaptureEnd = 0x9,

  /// <summary>A window started being moved or resized.</summary>
  SystemMoveSizeStart = 0xa,

  /// <summary>A window finished being moved or resized.</summary>
  SystemMoveSizeEnd = 0xb,

  /// <summary>Context-help mode was entered.</summary>
  SystemContextHelpStart = 0xc,

  /// <summary>Context-help mode was left.</summary>
  SystemContextHelpEnd = 0xd,

  /// <summary>A drag started.</summary>
  SystemDragDropStart = 0xe,

  /// <summary>A drag ended.</summary>
  SystemDragDropEnd = 0xf,

  /// <summary>A dialog box was shown.</summary>
  SystemDialogStart = 0x10,

  /// <summary>A dialog box was closed.</summary>
  SystemDialogEnd = 0x11,

  /// <summary>Scrolling started.</summary>
  SystemScrollingStart = 0x12,

  /// <summary>Scrolling ended.</summary>
  SystemScrollingEnd = 0x13,

  /// <summary>The user started switching windows (Alt+Tab).</summary>
  SystemSwitchStart = 0x14,

  /// <summary>The user finished switching windows.</summary>
  SystemSwitchEnd = 0x15,

  /// <summary>A window is being minimized.</summary>
  SystemMinimizeStart = 0x16,

  /// <summary>A window was restored from minimized.</summary>
  SystemMinimizeEnd = 0x17,

  /// <summary>The element was created.</summary>
  Create = 0x8000,

  /// <summary>The element was destroyed.</summary>
  Destroy = 0x8001,

  /// <summary>The element was shown.</summary>
  Show = 0x8002,

  /// <summary>The element was hidden.</summary>
  Hide = 0x8003,

  /// <summary>The element's children were added, removed or reordered; cached children are stale.</summary>
  Reorder = 0x8004,

  /// <summary>The element received the keyboard focus (within its control, when it is a child).</summary>
  Focus = 0x8005,

  /// <summary>The element became the selected one.</summary>
  Selection = 0x8006,

  /// <summary>The element was added to the selection.</summary>
  SelectionAdd = 0x8007,

  /// <summary>The element was removed from the selection.</summary>
  SelectionRemove = 0x8008,

  /// <summary>Many items of the element's selection changed at once.</summary>
  SelectionWithin = 0x8009,

  /// <summary>One of the element's <see cref="AccessibleStates"/> changed.</summary>
  StateChange = 0x800a,

  /// <summary>The element moved or changed its size.</summary>
  LocationChange = 0x800b,

  /// <summary>The element's name changed.</summary>
  NameChange = 0x800c,

  /// <summary>The element's description changed.</summary>
  DescriptionChange = 0x800d,

  /// <summary>The element's value changed.</summary>
  ValueChange = 0x800e,

  /// <summary>The element moved to another parent.</summary>
  ParentChange = 0x800f,

  /// <summary>The element's help changed.</summary>
  HelpChange = 0x8010,

  /// <summary>The element's default action changed.</summary>
  DefaultActionChange = 0x8011,

  /// <summary>The element's keyboard shortcut changed.</summary>
  AcceleratorChange = 0x8012,
}
