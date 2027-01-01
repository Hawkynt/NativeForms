using System.Buffers;
using System.Drawing;

namespace Hawkynt.NativeForms.Backends.Windows;

/// <summary>
/// Stacks the child windows of a container as its <see cref="Control.Controls"/> say: the last one on top, or the first one
/// with <see cref="ContainerChildOrder.WindowsForms"/> (#1165, #1174).
/// </summary>
/// <remarks>
/// Windows has one order for two things: the topmost sibling covers the others, and a screen reader reads the siblings from
/// the top one down. Where the last one is on top the two contradict each other, so only a child that overlaps an earlier one
/// goes above it. The others keep the order they are read in, as nobody can see how siblings apart from each other are stacked.
/// For those that overlap, <see cref="Win32UiaProvider"/> tells UI Automation the order of <see cref="Control.Controls"/>.
/// </remarks>
internal static class Win32SiblingOrder {
  /// <summary>The message a container sends itself to have its children stacked.</summary>
  internal const uint Message = NativeMethods.WM_APP + 3;

  /// <summary>
  /// Stacks the children of <paramref name="owner"/>, below <paramref name="above"/> if there is one; returns whether they are
  /// stacked in another order than they are to be read in.
  /// </summary>
  internal static bool Arrange(nint host, Control owner, nint above) {
    var children = owner.Controls;
    var count = children.Count;
    var bounds = ArrayPool<Rectangle>.Shared.Rent(count);
    var order = ArrayPool<int>.Shared.Rent(count);
    try {
      for (var i = 0; i < count; ++i)
        bounds[i] = !owner.FirstChildOnTop && children[i].Peer is Win32ChildPeer peer ? peer.CoveredBounds : default;

      var reordered = Stack(bounds.AsSpan(0, count), order);
      if (IsStacked(host, children, order))
        return reordered;

      for (var i = 0; i < count; ++i)
        if (children[order[i]].Peer is Win32ChildPeer { Handle: not 0 } peer) {
          peer.PlaceBelow(above);
          above = peer.Handle;
        }

      return reordered;
    } finally {
      ArrayPool<Rectangle>.Shared.Return(bounds);
      ArrayPool<int>.Shared.Return(order);
    }
  }

  /// <summary>
  /// Fills <paramref name="order"/> with the indices of the children from the top one down: each one above all earlier ones it
  /// overlaps, else in the order given; returns whether any is out of that order.
  /// </summary>
  internal static bool Stack(ReadOnlySpan<Rectangle> bounds, Span<int> order) {
    var reordered = false;
    for (var i = 0; i < bounds.Length; ++i) {
      var at = 0;
      while (at < i && !bounds[order[at]].IntersectsWith(bounds[i]))
        ++at;

      order[at..i].CopyTo(order[(at + 1)..]);
      order[at] = i;
      reordered |= at < i;
    }

    return reordered;
  }

  /// <summary>Whether the windows have the order already, other children of the host left out.</summary>
  private static bool IsStacked(nint host, ControlCollection children, int[] order) {
    var window = NativeMethods.GetWindow(host, NativeMethods.GW_CHILD);
    for (var i = 0; i < children.Count; ++i)
      if (children[order[i]].Peer is Win32ChildPeer { Handle: not 0 } peer) {
        while (window != 0 && window != peer.Handle)
          window = NativeMethods.GetWindow(window, NativeMethods.GW_HWNDNEXT);
        if (window == 0)
          return false;
      }

    return true;
  }
}
