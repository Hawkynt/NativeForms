namespace Hawkynt.NativeForms.Backends.Windows;

/// <summary>
/// Stacks the child windows of a container with <see cref="ContainerChildOrder.WindowsForms"/> in the order of
/// <see cref="Control.Controls"/>, the first one on top (#1165).
/// </summary>
/// <remarks>
/// Windows has one order for two things: the topmost sibling covers the others, and a screen reader reads the siblings from
/// the top one down. Nothing lets a window with children tell UI Automation another order for them. So a container that does
/// not ask for an order keeps the one Windows gives its children, which is the one they were added in.
/// </remarks>
internal static class Win32SiblingOrder {
  /// <summary>The message a container sends itself to have its children stacked.</summary>
  internal const uint Message = NativeMethods.WM_APP + 3;

  /// <summary>Stacks <paramref name="children"/>, below <paramref name="above"/> if there is one.</summary>
  internal static void Arrange(nint host, ControlCollection children, nint above) {
    if (IsStacked(host, children))
      return;

    for (var i = 0; i < children.Count; ++i)
      if (children[i].Peer is Win32ChildPeer { Handle: not 0 } peer) {
        peer.PlaceBelow(above);
        above = peer.Handle;
      }
  }

  /// <summary>Whether the windows have the order already, other children of the host left out.</summary>
  private static bool IsStacked(nint host, ControlCollection children) {
    var window = NativeMethods.GetWindow(host, NativeMethods.GW_CHILD);
    for (var i = 0; i < children.Count; ++i)
      if (children[i].Peer is Win32ChildPeer { Handle: not 0 } peer) {
        while (window != 0 && window != peer.Handle)
          window = NativeMethods.GetWindow(window, NativeMethods.GW_HWNDNEXT);
        if (window == 0)
          return false;
      }

    return true;
  }
}
