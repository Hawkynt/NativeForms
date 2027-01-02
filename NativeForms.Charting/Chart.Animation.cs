using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Charting;

public partial class Chart {
  /// <summary>What a chart that animates carries; one that does not has none of it.</summary>
  private sealed class Animation {
    public bool Enabled, Pending;
    public ChartAnimationStyle Style = ChartAnimationStyle.Grow;
    public int Duration = 500;
    public long Started;
    public double Progress = 1;
    public Timer? Timer;
    public AnimatedGraphics? Surface;
  }

  private Animation? _animation;

  /// <summary>The milliseconds an animation counts by; tests set their own.</summary>
  internal Func<long> Clock { get; set; } = static () => Environment.TickCount64;

  /// <summary>
  /// Whether the data appears in motion when it is first shown and on <see cref="Animate"/>. Axes, legend and titles
  /// stand still. Nothing moves where the desktop asks for reduced motion or the application paints in lite mode.
  /// </summary>
  public bool EnableAnimation {
    get => _animation is { Enabled: true };
    set {
      if (value == this.EnableAnimation)
        return;

      var animation = _animation ??= new();
      animation.Enabled = value;
      animation.Pending = value;
      if (value)
        this.Invalidate();
      else
        this.EndAnimation();
    }
  }

  /// <summary>How the data appears.</summary>
  public ChartAnimationStyle AnimationStyle {
    get => _animation?.Style ?? ChartAnimationStyle.Grow;
    set {
      if (value != this.AnimationStyle)
        (_animation ??= new()).Style = value;
    }
  }

  /// <summary>How long the data takes to appear, in milliseconds; 0 shows it at once.</summary>
  public int AnimationDuration {
    get => _animation?.Duration ?? 500;
    set {
      value = Math.Max(0, value);
      if (value != this.AnimationDuration)
        (_animation ??= new()).Duration = value;
    }
  }

  /// <summary>Shows the data in motion again, as after new data; does nothing while <see cref="EnableAnimation"/> is off.</summary>
  public void Animate() {
    if (_animation is not { Enabled: true } animation)
      return;

    animation.Pending = true;
    this.Invalidate();
  }

  /// <summary>Whether the data is still on its way.</summary>
  public bool IsAnimating => _animation is { Progress: < 1 };

  /// <summary>How far the data is on its way, 0 to 1, as time runs.</summary>
  internal double AnimationProgress => _animation?.Progress ?? 1;

  /// <summary>Starts a waiting animation with the first paint that has something to show.</summary>
  private void BeginAnimation() {
    if (_animation is not { Pending: true } animation || this.IsStill || !this.HasData())
      return;

    animation.Pending = false;
    if (animation.Duration == 0 || animation.Style == ChartAnimationStyle.None || this.Backend is not { } backend || !Application.AnimationsAllowed(backend)) {
      this.EndAnimation();
      return;
    }

    animation.Progress = 0;
    animation.Started = this.Clock();
    if (animation.Timer is null) {
      animation.Timer = new(backend) { Interval = 16 };
      animation.Timer.Tick += this.OnAnimationTick;
    }

    animation.Timer.Enabled = true;
  }

  private bool HasData() {
    if (_drawn is null)
      return false;

    foreach (var series in _drawn.Items)
      if (series.Visible && series.Points.Count > 0)
        return true;
    return false;
  }

  private void OnAnimationTick(object? sender, EventArgs e) {
    if (_animation is not { } animation)
      return;

    animation.Progress = Math.Clamp((this.Clock() - animation.Started) / (double)Math.Max(1, animation.Duration), 0, 1);
    if (animation.Progress >= 1)
      this.EndAnimation();
    else
      this.Invalidate();
  }

  private void EndAnimation() {
    if (_animation is not { } animation)
      return;

    animation.Progress = 1;
    if (animation.Timer is { } timer)
      timer.Enabled = false;
    this.Invalidate();
  }

  private void DropAnimationTimer() {
    if (_animation is not { } animation)
      return;

    animation.Progress = 1;
    animation.Timer?.Dispose();
    animation.Timer = null;
  }

  /// <summary>The surface the data of an area is drawn on: <paramref name="graphics"/> itself unless the data is on its way.</summary>
  private IGraphics Animated(IGraphics graphics, ChartRenderContext context) {
    if (_animation is not { Progress: < 1 } animation || this.IsStill)
      return graphics;

    var plot = context.PlotArea;
    var progress = animation.Progress;
    var eased = 1 - Math.Pow(1 - progress, 3);
    var middle = new Point(plot.X + plot.Width / 2, plot.Y + plot.Height / 2);
    var surface = animation.Surface ??= new();
    switch (animation.Style) {
      case ChartAnimationStyle.Fade:
        return surface.Over(graphics, middle, 1, 1, 0, eased, eased);
      case ChartAnimationStyle.Slide:
        return surface.Over(graphics, middle, 1, 1, (int)((eased - 1) * (plot.Right - context.Bounds.X)), 1, 1);
      default: {
        var size = animation.Style == ChartAnimationStyle.Bounce ? Bounce(progress) : eased;
        // A value stands where its shape ends up, so it shows when the shape is almost there.
        var text = Math.Max(0, progress - 0.6) / 0.4;
        if (!context.UsesAxes)
          return surface.Over(graphics, middle, size, size, 0, eased, text);

        // Values grow out of the zero line, along the value axis only.
        return context.IsHorizontal
          ? surface.Over(graphics, new(context.Baseline(), middle.Y), size, 1, 0, 1, text)
          : surface.Over(graphics, new(middle.X, context.Baseline()), 1, size, 0, 1, text);
      }
    }
  }

  /// <summary>Whether data moves in from the side, where the axes must not be drawn over.</summary>
  private bool IsSliding => _animation is { Progress: < 1, Style: ChartAnimationStyle.Slide };

  /// <summary>Reaches 1 and falls back three times, each less: a ball that comes to rest.</summary>
  private static double Bounce(double t) {
    const double stretch = 7.5625, part = 2.75;
    switch (t) {
      case < 1 / part:
        return stretch * t * t;
      case < 2 / part:
        t -= 1.5 / part;
        return stretch * t * t + 0.75;
      case < 2.5 / part:
        t -= 2.25 / part;
        return stretch * t * t + 0.9375;
      default:
        t -= 2.625 / part;
        return stretch * t * t + 0.984375;
    }
  }
}
