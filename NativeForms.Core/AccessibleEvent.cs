namespace Hawkynt.NativeForms;

/// <summary>What changed about an <see cref="AccessibleObject"/>, as raised to the platform.</summary>
public enum AccessibleEvent {
  /// <summary>The element received the keyboard focus (within its control, when it is a child).</summary>
  Focus,

  /// <summary>The element became the selected one.</summary>
  Selection,

  /// <summary>One of the element's <see cref="AccessibleStates"/> changed.</summary>
  StateChange,

  /// <summary>The element's name changed.</summary>
  NameChange,

  /// <summary>The element's value changed.</summary>
  ValueChange,

  /// <summary>The element's children were added, removed or reordered; cached children are stale.</summary>
  Reorder,
}
