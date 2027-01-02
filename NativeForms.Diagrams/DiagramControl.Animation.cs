using System.Drawing;

namespace Hawkynt.NativeForms.Diagrams;

public partial class DiagramControl {
  /// <summary>What a diagram that animates carries; one that does not has none of it.</summary>
  private sealed class Animation {
    public bool Enabled, Pending;
    public DiagramAnimationStyle Style = DiagramAnimationStyle.Grow;
    public int Duration = 500;
    public long Started;
    public double Progress = 1;
    public Timer? Timer;
  }

  private Animation? _animation;

  /// <summary>The milliseconds an animation counts by; tests set their own.</summary>
  internal static Func<long> Clock { get; set; } = static () => Environment.TickCount64;

  /// <summary>
  /// Whether the picture appears in motion when it is first shown, when <see cref="DiagramType"/> changes and on
  /// <see cref="Animate"/>. Nothing moves where the desktop asks for reduced motion or the application paints in lite mode.
  /// </summary>
  public bool EnableAnimation {
    get => _animation is { Enabled: true };
    set {
      if (value == this.EnableAnimation)
        return;

      var animation = _animation ??= new();
      animation.Enabled = animation.Pending = value;
      if (value)
        this.Invalidate();
      else
        this.EndAnimation();
    }
  }

  /// <summary>How the picture appears.</summary>
  public DiagramAnimationStyle AnimationStyle {
    get => _animation?.Style ?? DiagramAnimationStyle.Grow;
    set {
      if (value != this.AnimationStyle)
        (_animation ??= new()).Style = value;
    }
  }

  /// <summary>How long the picture takes to appear, in milliseconds; 0 shows it at once.</summary>
  public int AnimationDuration {
    get => _animation?.Duration ?? 500;
    set {
      value = Math.Max(0, value);
      if (value != this.AnimationDuration)
        (_animation ??= new()).Duration = value;
    }
  }

  /// <summary>Whether the picture is still on its way.</summary>
  [ComponentModel.DesignerBrowsable(false)]
  public bool IsAnimating => _animation is { Progress: < 1 };

  /// <summary>Shows the picture in motion again, as after new data; does nothing while <see cref="EnableAnimation"/> is off.</summary>
  public void Animate() {
    if (_animation is not { Enabled: true } animation)
      return;

    animation.Pending = true;
    this.Invalidate();
  }

  /// <summary>Starts a waiting animation with the first paint that has something to show.</summary>
  private void BeginAnimation() {
    if (_animation is not { Pending: true } animation || _layout is not { } layout || layout.Scene.Count == 0 && layout.Renderer is not { IgnoresScene: true })
      return;

    animation.Pending = false;
    if (animation.Duration == 0 || animation.Style == DiagramAnimationStyle.None || this.Backend is not { } backend || !Application.AnimationsAllowed(backend)) {
      this.EndAnimation();
      return;
    }

    animation.Progress = 0;
    animation.Started = Clock();
    if (animation.Timer is null) {
      animation.Timer = new(backend) { Interval = 16 };
      animation.Timer.Tick += this.OnAnimationTick;
    }

    animation.Timer.Enabled = true;
  }

  private void OnAnimationTick(object? sender, EventArgs e) {
    if (_animation is not { } animation)
      return;

    animation.Progress = Math.Clamp((Clock() - animation.Started) / (double)Math.Max(1, animation.Duration), 0, 1);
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

  /// <summary>Moves, shrinks or fades the picture while it is on its way.</summary>
  private void MoveIntoView(ref DiagramScene.View view, Rectangle plot) {
    if (_animation is not { Progress: < 1 } animation)
      return;

    var eased = (float)(1 - Math.Pow(1 - animation.Progress, 3));
    switch (animation.Style) {
      case DiagramAnimationStyle.Fade:
        view.Shapes = view.Texts = eased;
        return;
      case DiagramAnimationStyle.Slide:
        view.Origin = new(view.Origin.X - (1 - eased) * plot.Width, view.Origin.Y);
        return;
      default: {
        var middle = new PointF(plot.X + plot.Width / 2f, plot.Y + plot.Height / 2f);
        view.Origin = new(middle.X + (view.Origin.X - middle.X) * eased, middle.Y + (view.Origin.Y - middle.Y) * eased);
        view.Scale = Math.Max(0.0001f, view.Scale * eased);
        view.Shapes = eased;
        // A name stands where its node ends up, so it shows when the node is almost there.
        view.Texts = Math.Max(0, animation.Progress - 0.6) / 0.4;
        return;
      }
    }
  }
}
