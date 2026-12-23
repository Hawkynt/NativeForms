using System.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>
/// Data for a splitter move (<see cref="SplitContainer.SplitterMoved"/>, <see cref="Splitter.SplitterMoving"/>,
/// <see cref="Splitter.SplitterMoved"/>): where the pointer is, and where the bar's upper-left corner goes.
/// </summary>
/// <param name="x">The pointer's x-coordinate, in the raising control's client coordinates.</param>
/// <param name="y">The pointer's y-coordinate, in the raising control's client coordinates.</param>
/// <param name="splitX">The x-coordinate of the bar's upper-left corner.</param>
/// <param name="splitY">The y-coordinate of the bar's upper-left corner.</param>
public class SplitterEventArgs(int x, int y, int splitX, int splitY) : EventArgs {
  /// <summary>The pointer's x-coordinate, in the raising control's client coordinates.</summary>
  public int X { get; } = x;

  /// <summary>The pointer's y-coordinate, in the raising control's client coordinates.</summary>
  public int Y { get; } = y;

  /// <summary>
  /// The x-coordinate of the bar's upper-left corner: in the <see cref="SplitContainer"/>'s client area for a
  /// split container, in the parent's client area for a <see cref="Splitter"/>. A
  /// <see cref="Splitter.SplitterMoving"/> handler may change it to move the bar elsewhere.
  /// </summary>
  public int SplitX { get; set; } = splitX;

  /// <summary>The y-coordinate of the bar's upper-left corner; see <see cref="SplitX"/>.</summary>
  public int SplitY { get; set; } = splitY;
}

/// <summary>
/// Data for <see cref="SplitContainer.SplitterMoving"/>: the move about to happen. Set
/// <see cref="CancelEventArgs.Cancel"/> to keep the bar where it is for this step.
/// </summary>
/// <param name="mouseCursorX">The pointer's x-coordinate, in the split container's client coordinates.</param>
/// <param name="mouseCursorY">The pointer's y-coordinate, in the split container's client coordinates.</param>
/// <param name="splitX">The x-coordinate the bar's upper-left corner moves to.</param>
/// <param name="splitY">The y-coordinate the bar's upper-left corner moves to.</param>
public class SplitterCancelEventArgs(int mouseCursorX, int mouseCursorY, int splitX, int splitY) : CancelEventArgs {
  /// <summary>The pointer's x-coordinate, in the split container's client coordinates.</summary>
  public int MouseCursorX { get; } = mouseCursorX;

  /// <summary>The pointer's y-coordinate, in the split container's client coordinates.</summary>
  public int MouseCursorY { get; } = mouseCursorY;

  /// <summary>The x-coordinate the bar's upper-left corner moves to.</summary>
  public int SplitX { get; set; } = splitX;

  /// <summary>The y-coordinate the bar's upper-left corner moves to.</summary>
  public int SplitY { get; set; } = splitY;
}
