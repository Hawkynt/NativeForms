namespace Hawkynt.NativeForms;

/// <summary>The user gesture behind a <see cref="ScrollBar.Scroll"/> notification, matching
/// <c>System.Windows.Forms.ScrollEventType</c>.</summary>
public enum ScrollEventType {
  /// <summary>The value moved one <see cref="ScrollBar.SmallChange"/> toward the minimum.</summary>
  SmallDecrement,

  /// <summary>The value moved one <see cref="ScrollBar.SmallChange"/> toward the maximum.</summary>
  SmallIncrement,

  /// <summary>The value moved one <see cref="ScrollBar.LargeChange"/> toward the minimum.</summary>
  LargeDecrement,

  /// <summary>The value moved one <see cref="ScrollBar.LargeChange"/> toward the maximum.</summary>
  LargeIncrement,

  /// <summary>The thumb was dropped at a new position.</summary>
  ThumbPosition,

  /// <summary>The thumb is being dragged; one notification per position change.</summary>
  ThumbTrack,

  /// <summary>The value jumped to the minimum.</summary>
  First,

  /// <summary>The value jumped to the maximum.</summary>
  Last,

  /// <summary>The scroll gesture ended.</summary>
  EndScroll,
}

/// <summary>The axis a <see cref="ScrollEventArgs"/> scrolled, matching <c>System.Windows.Forms.ScrollOrientation</c>.</summary>
public enum ScrollOrientation {
  /// <summary>The horizontal axis.</summary>
  HorizontalScroll,

  /// <summary>The vertical axis.</summary>
  VerticalScroll,
}

/// <summary>Describes a scroll gesture on a <see cref="ScrollBar"/> or a scrolling container (<see cref="Panel.Scroll"/>,
/// <see cref="Form.Scroll"/>).</summary>
public sealed class ScrollEventArgs : EventArgs {
  /// <summary>A gesture on the horizontal axis whose previous value is unknown (<see cref="OldValue"/> is -1).</summary>
  public ScrollEventArgs(ScrollEventType type, int newValue)
      : this(type, -1, newValue, ScrollOrientation.HorizontalScroll) { }

  /// <summary>A gesture on <paramref name="scroll"/> whose previous value is unknown (<see cref="OldValue"/> is -1).</summary>
  public ScrollEventArgs(ScrollEventType type, int newValue, ScrollOrientation scroll)
      : this(type, -1, newValue, scroll) { }

  /// <summary>A gesture on the horizontal axis from <paramref name="oldValue"/> to <paramref name="newValue"/>.</summary>
  public ScrollEventArgs(ScrollEventType type, int oldValue, int newValue)
      : this(type, oldValue, newValue, ScrollOrientation.HorizontalScroll) { }

  /// <summary>A gesture on <paramref name="scroll"/> from <paramref name="oldValue"/> to <paramref name="newValue"/>.</summary>
  public ScrollEventArgs(ScrollEventType type, int oldValue, int newValue, ScrollOrientation scroll) {
    this.Type = type;
    this.OldValue = oldValue;
    this.NewValue = newValue;
    this.ScrollOrientation = scroll;
  }

  /// <summary>The gesture that produced the notification.</summary>
  public ScrollEventType Type { get; }

  /// <summary>The value before the gesture, or -1 when the sender did not say.</summary>
  public int OldValue { get; }

  /// <summary>The value the gesture scrolled to. A <see cref="ScrollBar.Scroll"/> handler may set it to move the
  /// bar elsewhere (snapping, vetoing with <see cref="OldValue"/>), as in Windows Forms; the scrolling containers
  /// (<see cref="Panel"/>, <see cref="Form"/>, <see cref="DataGridView"/>) report a scroll that already happened and
  /// ignore it, as there too.</summary>
  public int NewValue { get; set; }

  /// <summary>The axis that scrolled.</summary>
  public ScrollOrientation ScrollOrientation { get; }
}
