namespace Hawkynt.NativeForms;

/// <summary>
/// What <see cref="AccessibleObject.Select"/> does with an element, combined as flags; named and numbered as
/// Windows Forms' <c>AccessibleSelection</c>.
/// </summary>
[Flags]
public enum AccessibleSelection {
  /// <summary>Nothing changes.</summary>
  None = 0,

  /// <summary>The element takes the keyboard focus.</summary>
  TakeFocus = 1,

  /// <summary>The element becomes the only selected one.</summary>
  TakeSelection = 2,

  /// <summary>The selection extends from the anchor to the element, as Shift-click does.</summary>
  ExtendSelection = 4,

  /// <summary>The element is added to the selection.</summary>
  AddSelection = 8,

  /// <summary>The element is removed from the selection.</summary>
  RemoveSelection = 16,
}
