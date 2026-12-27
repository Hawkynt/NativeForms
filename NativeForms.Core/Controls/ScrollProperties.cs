using System.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// One scroll bar of a scrolling container — <see cref="Panel.HorizontalScroll"/>,
/// <see cref="Form.VerticalScroll"/> — as Windows Forms' <c>ScrollProperties</c> describes it.
/// </summary>
/// <remarks>
/// While the container's <c>AutoScroll</c> is on, the container owns the bar: <see cref="Visible"/>,
/// <see cref="Minimum"/>, <see cref="Maximum"/> and <see cref="Enabled"/> report what it computed and
/// ignore assignments; <see cref="Maximum"/> is the content size less one and <see cref="LargeChange"/>
/// the viewport, unless set. With <c>AutoScroll</c> off, making the bar <see cref="Visible"/> shows a
/// bar whose <see cref="Maximum"/> is the content size the application manages, and <see cref="Value"/>
/// scrolls it.
/// </remarks>
public abstract class ScrollProperties {
  private int _minimum;
  private int _maximum = 100;
  private int _smallChange = 1;
  private int _largeChange = 10;
  private int _value;
  private bool _visible;
  private bool _enabled = true;
  private bool _smallChangeSet;
  private bool _largeChangeSet;

  private protected ScrollProperties(Control? container) => this.ParentControl = container;

  /// <summary>The container's scrolling engine, read each time: one made after these settings still counts.</summary>
  private ScrollState? State => this.ParentControl?.Scroller;

  /// <summary>The container the bar belongs to.</summary>
  protected Control? ParentControl { get; }

  /// <summary>Whether this is the horizontal bar.</summary>
  private protected abstract bool IsHorizontal { get; }

  private bool IsAuto => this.State is { AutoScroll: true };

  /// <summary>Whether the bar's offset and range come from the container (auto-scroll on, or a bar the application showed).</summary>
  private bool IsLive => this.IsAuto || _visible;

  /// <summary>Whether the bar takes input. Ignored while the container auto-scrolls.</summary>
  public bool Enabled {
    get => _enabled;
    set {
      if (this.IsAuto || _enabled == value)
        return;

      _enabled = value;
      this.State?.Refresh(force: true);
    }
  }

  /// <summary>The page a click in the track scrolls by; the viewport while auto-scrolling, unless set.</summary>
  public int LargeChange {
    get {
      var large = !_largeChangeSet && this.IsAuto && this.Visible ? this.ViewportLength : _largeChange;
      return (int)Math.Min(large, (long)this.Maximum - this.Minimum + 1);
    }
    set {
      ArgumentOutOfRangeException.ThrowIfNegative(value);
      _largeChange = value;
      _largeChangeSet = true;
    }
  }

  /// <summary>The highest value: the content size less one while auto-scrolling. Ignored while the container auto-scrolls.</summary>
  public int Maximum {
    get => this.IsAuto && this.Visible ? this.ExtentLength - 1 : _maximum;
    set {
      if (this.IsAuto || _maximum == value)
        return;

      this.CaptureValue();

      if (_minimum > value)
        _minimum = value;
      if (value < _value)
        _value = value;

      _maximum = value;
      this.Rescroll();
    }
  }

  /// <summary>The lowest value; 0 while auto-scrolling. Ignored while the container auto-scrolls.</summary>
  public int Minimum {
    get => this.IsAuto ? 0 : _minimum;
    set {
      if (this.IsAuto || _minimum == value)
        return;

      this.CaptureValue();

      ArgumentOutOfRangeException.ThrowIfNegative(value);
      if (_maximum < value)
        _maximum = value;
      if (value > _value)
        _value = value;

      _minimum = value;
      this.Rescroll();
    }
  }

  /// <summary>The step an arrow scrolls by: 5 while auto-scrolling, unless set; never more than <see cref="LargeChange"/>.</summary>
  public int SmallChange {
    get => Math.Min(!_smallChangeSet && this.IsAuto ? ScrollState.DefaultSmallChange : _smallChange, this.LargeChange);
    set {
      ArgumentOutOfRangeException.ThrowIfNegative(value);
      _smallChange = value;
      _smallChangeSet = true;
    }
  }

  /// <summary>The scroll position: how far the content has moved, in pixels. Assigning scrolls.</summary>
  /// <exception cref="ArgumentOutOfRangeException">The value lies outside <see cref="Minimum"/>..<see cref="Maximum"/>.</exception>
  public int Value {
    get => this.IsLive && this.State is { } state ? this.Axis(state.Offset) : _value;
    set {
      if (value < this.Minimum || value > this.Maximum)
        throw new ArgumentOutOfRangeException(nameof(value), value, $"Value must lie between Minimum ({this.Minimum}) and Maximum ({this.Maximum}).");

      _value = value;
      if (this.State is not { } state || !this.IsLive)
        return;

      var offset = state.Offset;
      if (this.IsHorizontal)
        state.ScrollTo(value, offset.Y);
      else
        state.ScrollTo(offset.X, value);
    }
  }

  /// <summary>Whether the bar shows. Ignored while the container auto-scrolls, which shows it when the content overflows.</summary>
  public bool Visible {
    get => this.IsAuto && this.State is { } state
        ? (this.IsHorizontal ? state.HorizontalVisible : state.VerticalVisible)
        : _visible;
    set {
      if (this.IsAuto || _visible == value)
        return;

      this.CaptureValue();

      _visible = value;
      this.Rescroll();
    }
  }

  /// <summary>The visibility the application set, which a container without auto-scroll obeys.</summary>
  internal bool StoredVisible => _visible;

  /// <summary>The maximum the application set: the content size a manual bar scrolls.</summary>
  internal int StoredMaximum => _maximum;

  /// <summary>The value the application set.</summary>
  internal int StoredValue => _value;

  private int Axis(Point point) => this.IsHorizontal ? point.X : point.Y;

  private int ViewportLength {
    get {
      var viewport = this.State?.Viewport ?? Size.Empty;
      return this.IsHorizontal ? viewport.Width : viewport.Height;
    }
  }

  private int ExtentLength {
    get {
      if (this.State is not { } state)
        return 0;

      state.Measure(out var extent, out _, out _, out _);
      return this.IsHorizontal ? extent.Width : extent.Height;
    }
  }

  /// <summary>Keeps the position the bar has scrolled to before its range or visibility changes.</summary>
  private void CaptureValue() {
    if (this.IsLive && this.State is { } state)
      _value = this.Axis(state.Offset);
  }

  /// <summary>A manual bar changed: the container shows or hides it and moves to the stored value.</summary>
  private void Rescroll() {
    if (this.State is not { } state || this.IsAuto)
      return;

    var offset = state.Offset;
    var value = _visible ? Math.Clamp(_value, _minimum, _maximum) : 0;
    state.Offset = this.IsHorizontal ? new(value, offset.Y) : new(offset.X, value);
    state.Refresh(force: true);
  }
}

/// <summary>The horizontal bar of a scrolling container (<see cref="Panel.HorizontalScroll"/>, <see cref="Form.HorizontalScroll"/>).</summary>
public class HScrollProperties : ScrollProperties {
  /// <summary>
  /// Bar settings over the horizontal scrolling of <paramref name="container"/> (a <see cref="Panel"/> or a <see cref="Form"/>;
  /// detached for any other control), as Windows Forms' constructor: while the container auto-scrolls it reads the live
  /// bar, otherwise it keeps its own settings. The container's bar itself is its <c>HorizontalScroll</c>.
  /// </summary>
  public HScrollProperties(Control? container) : base(container) { }

  /// <inheritdoc/>
  private protected override bool IsHorizontal => true;
}

/// <summary>The vertical bar of a scrolling container (<see cref="Panel.VerticalScroll"/>, <see cref="Form.VerticalScroll"/>).</summary>
public class VScrollProperties : ScrollProperties {
  /// <summary>
  /// Bar settings over the vertical scrolling of <paramref name="container"/> (a <see cref="Panel"/> or a <see cref="Form"/>;
  /// detached for any other control), as Windows Forms' constructor: while the container auto-scrolls it reads the live
  /// bar, otherwise it keeps its own settings. The container's bar itself is its <c>VerticalScroll</c>.
  /// </summary>
  public VScrollProperties(Control? container) : base(container) { }

  /// <inheritdoc/>
  private protected override bool IsHorizontal => false;
}

/// <summary>
/// The <see cref="Control.Padding"/> of a scrolling container edge by edge, as Windows Forms'
/// <c>ScrollableControl.DockPaddingEdges</c>: <c>panel.DockPadding.All = 4</c> sets the padding of
/// every side. A view over <see cref="Control.Padding"/>; it holds nothing of its own.
/// </summary>
public sealed class DockPaddingEdges {
  private readonly Control _owner;

  internal DockPaddingEdges(Control owner) => _owner = owner;

  /// <summary>The padding of every edge, or 0 when they differ (Windows Forms reads it the same way).</summary>
  public int All {
    get => Math.Max(0, _owner.Padding.All);
    set => _owner.Padding = new(value);
  }

  /// <summary>The left padding.</summary>
  public int Left {
    get => _owner.Padding.Left;
    set => _owner.Padding = _owner.Padding with { Left = value };
  }

  /// <summary>The top padding.</summary>
  public int Top {
    get => _owner.Padding.Top;
    set => _owner.Padding = _owner.Padding with { Top = value };
  }

  /// <summary>The right padding.</summary>
  public int Right {
    get => _owner.Padding.Right;
    set => _owner.Padding = _owner.Padding with { Right = value };
  }

  /// <summary>The bottom padding.</summary>
  public int Bottom {
    get => _owner.Padding.Bottom;
    set => _owner.Padding = _owner.Padding with { Bottom = value };
  }

  /// <inheritdoc/>
  public override string ToString() => $"All = {this.All}, Left = {this.Left}, Top = {this.Top}, Right = {this.Right}, Bottom = {this.Bottom}";
}
