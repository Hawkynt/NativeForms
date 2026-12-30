namespace Hawkynt.NativeForms;

/// <summary>
/// A progress gauge embedded in a <see cref="StatusStrip"/> or a <see cref="ToolStrip"/>. It paints
/// through the same renderer as the standalone <see cref="ProgressBar"/> control, so the fill math and
/// theming are identical — only the hosting differs. With <see cref="Style"/> set to
/// <see cref="ProgressBarStyle.Marquee"/> it sweeps a segment along the track instead, driven by the
/// hosting strip every <see cref="MarqueeAnimationSpeed"/> milliseconds.
/// </summary>
public partial class ToolStripProgressBarItem : ToolStripItem {
  /// <inheritdoc/>
  private protected override Padding WindowsFormsMargin(bool status) => status ? new(1, 3, 1, 3) : new(1, 2, 1, 1);

  private int _minimum;
  private int _maximum = 100;
  private int _value;

  /// <summary>How many sweep steps the marquee has taken, and the milliseconds toward the next one.</summary>
  private int _marqueeSteps;
  private int _marqueeElapsed;

  /// <summary>Creates an empty gauge.</summary>
  public ToolStripProgressBarItem() { }

  /// <summary>Creates the gauge with a <see cref="ToolStripItem.Name"/>, as Windows Forms' <c>ToolStripProgressBar(string)</c> does.</summary>
  /// <param name="name">The item's name; <see langword="null"/> for none.</param>
  public ToolStripProgressBarItem(string? name) => this.Name = name!;

  /// <summary>The fixed pixel width the gauge occupies in the strip. Defaults to 100.</summary>
  public new int Width {
    get => field;
    set {
      var clamped = Math.Max(1, value);
      if (field == clamped)
        return;

      field = clamped;
      this.NotifyOwner();
    }
  } = 100;

  /// <summary>The lowest value the gauge can represent.</summary>
  public int Minimum {
    get => _minimum;
    set {
      if (_minimum == value)
        return;

      _minimum = value;
      if (_maximum < _minimum)
        _maximum = _minimum;

      this.Value = _value;
      this.NotifyOwner();
    }
  }

  /// <summary>The highest value the gauge can represent.</summary>
  public int Maximum {
    get => _maximum;
    set {
      if (_maximum == value)
        return;

      _maximum = value;
      if (_minimum > _maximum)
        _minimum = _maximum;

      this.Value = _value;
      this.NotifyOwner();
    }
  }

  /// <summary>The current progress, clamped to [<see cref="Minimum"/>, <see cref="Maximum"/>].</summary>
  public int Value {
    get => _value;
    set {
      var clamped = Math.Clamp(value, _minimum, _maximum);
      if (_value == clamped)
        return;

      _value = clamped;
      this.NotifyOwner();
    }
  }

  /// <summary>How the gauge presents progress: a fill proportional to <see cref="Value"/>
  /// (<see cref="ProgressBarStyle.Blocks"/>) or a sweeping segment for work of unknown length
  /// (<see cref="ProgressBarStyle.Marquee"/>).</summary>
  public ProgressBarStyle Style {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.NotifyOwner();
    }
  }

  /// <summary>
  /// Whether the gauge mirrors in a right-to-left strip, filling from the right. Off by default, as in
  /// Windows Forms; the item takes its direction from the strip that hosts it.
  /// </summary>
  public bool RightToLeftLayout {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.NotifyOwner();
      this.OnRightToLeftLayoutChanged(EventArgs.Empty);
    }
  }

  /// <summary>Raised after <see cref="RightToLeftLayout"/> changed.</summary>
  public event EventHandler? RightToLeftLayoutChanged;

  /// <summary>Raises <see cref="RightToLeftLayoutChanged"/>.</summary>
  protected virtual void OnRightToLeftLayoutChanged(EventArgs e) => this.RightToLeftLayoutChanged?.Invoke(this, e);

  /// <summary>The milliseconds between two marquee steps; 0 or less holds the sweep still. Defaults
  /// to 100, as on <see cref="ProgressBar"/>.</summary>
  public int MarqueeAnimationSpeed {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.NotifyOwner();
    }
  } = 100;

  /// <summary>The amount <see cref="PerformStep"/> advances <see cref="Value"/> by. Defaults to 10.</summary>
  public int Step { get; set; } = 10;

  /// <summary>Advances <see cref="Value"/> by <see cref="Step"/>, clamped at the range.</summary>
  public void PerformStep() => this.Increment(this.Step);

  /// <summary>Advances <see cref="Value"/> by <paramref name="value"/>, clamped at the range.</summary>
  public void Increment(int value) => this.Value = (int)Math.Clamp((long)_value + value, int.MinValue, int.MaxValue);

  /// <summary>Whether the gauge is sweeping right now: a visible marquee with a positive speed.</summary>
  internal bool Animates => this.Style == ProgressBarStyle.Marquee && this.Visible && this.MarqueeAnimationSpeed > 0;

  /// <summary>Lets <paramref name="elapsed"/> milliseconds pass on the marquee clock; returns
  /// whether the sweep moved, so the strip repaints only then.</summary>
  internal bool AdvanceMarquee(int elapsed) {
    var speed = this.MarqueeAnimationSpeed;
    if (speed <= 0)
      return false;

    _marqueeElapsed += elapsed;
    if (_marqueeElapsed < speed)
      return false;

    _marqueeSteps = (_marqueeSteps + (_marqueeElapsed / speed)) & 0x3FFFFFFF;
    _marqueeElapsed %= speed;
    return true;
  }

  /// <summary>
  /// Paints the gauge into <paramref name="bounds"/> via the shared progress renderer, mirrored across
  /// them when the hosting strip is right to left and <see cref="RightToLeftLayout"/> is on.
  /// </summary>
  internal void PaintGauge(Drawing.IGraphics g, Drawing.ITheme theme, System.Drawing.Rectangle bounds, bool rightToLeft = false) {
    if (!(rightToLeft && this.RightToLeftLayout)) {
      this.DrawGauge(g, theme, bounds);
      return;
    }

    var mirror = Drawing.MirroredGraphics.Shared;
    var (outer, axis) = (mirror.Inner, mirror.Axis);
    try {
      this.DrawGauge(mirror.Bind(g, bounds.X, bounds.Width), theme, bounds);
    } finally {
      mirror.Restore(outer, axis);
    }
  }

  private void DrawGauge(Drawing.IGraphics g, Drawing.ITheme theme, System.Drawing.Rectangle bounds) {
    if (this.Style != ProgressBarStyle.Marquee) {
      Drawing.GlyphRenderer.DrawProgressBar(g, theme, bounds, _value, _minimum, _maximum);
      return;
    }

    // The sweep of the standalone bar: a quarter-track segment slides in before the track and out
    // past its end, a fiftieth of the cycle per step.
    var track = Math.Max(0, bounds.Width - 2);
    var segment = Math.Max(1, track / 4);
    var period = track + segment;
    var step = Math.Max(1, period / 50);
    var offset = (int)((long)_marqueeSteps * step % period) - segment;
    Drawing.GlyphRenderer.DrawMarqueeProgressBar(g, theme, bounds, offset, segment);
  }
}
