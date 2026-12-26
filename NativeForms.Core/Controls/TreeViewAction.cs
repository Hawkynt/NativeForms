namespace Hawkynt.NativeForms;

/// <summary>What caused a <see cref="TreeView"/> or <see cref="TreeListView"/> event, as WinForms' <c>TreeViewAction</c>.</summary>
public enum TreeViewAction {
  /// <summary>Code, or nothing the tree can tell.</summary>
  Unknown = 0,

  /// <summary>A key the user pressed.</summary>
  ByKeyboard = 1,

  /// <summary>A mouse press or drop.</summary>
  ByMouse = 2,

  /// <summary>A node collapsing.</summary>
  Collapse = 3,

  /// <summary>A node expanding.</summary>
  Expand = 4,
}

/// <summary>
/// The user gesture a tree is handling on this thread, so the events it raises meanwhile carry its
/// <see cref="TreeViewAction"/>. A scope is a struct restoring the previous gesture: nothing is allocated.
/// </summary>
internal static class TreeGesture {
  [ThreadStatic]
  private static TreeViewAction t_current;

  /// <summary>The gesture being handled, <see cref="TreeViewAction.Unknown"/> outside any.</summary>
  public static TreeViewAction Current => t_current;

  /// <summary>Marks the events raised until the scope is disposed as caused by <paramref name="action"/>.</summary>
  public static Scope Begin(TreeViewAction action) {
    var scope = new Scope(t_current);
    t_current = action;
    return scope;
  }

  /// <summary>Restores the gesture that was current when it began.</summary>
  public readonly struct Scope(TreeViewAction previous) : IDisposable {
    public void Dispose() => t_current = previous;
  }
}
