namespace Hawkynt.NativeForms;

/// <summary>
/// Which element <see cref="AccessibleObject.Navigate"/> moves to, named and numbered as Windows Forms'
/// <c>AccessibleNavigation</c>: the spatial directions look at the siblings' <see cref="AccessibleObject.Bounds"/>,
/// the logical ones at the order of the parent's children.
/// </summary>
public enum AccessibleNavigation {
  /// <summary>The nearest sibling above.</summary>
  Up = 1,

  /// <summary>The nearest sibling below.</summary>
  Down = 2,

  /// <summary>The nearest sibling to the left.</summary>
  Left = 3,

  /// <summary>The nearest sibling to the right.</summary>
  Right = 4,

  /// <summary>The next sibling.</summary>
  Next = 5,

  /// <summary>The previous sibling.</summary>
  Previous = 6,

  /// <summary>The first child.</summary>
  FirstChild = 7,

  /// <summary>The last child.</summary>
  LastChild = 8,
}
