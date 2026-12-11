using System.Diagnostics;

namespace Hawkynt.NativeForms.Drawing;

/// <summary>
/// A per-frame tick for animating control state — a hover fade, a check-mark transition, a smooth
/// scroll. Subscribe to <see cref="Frame"/> when something starts moving, advance it by
/// <see cref="FrameEventArgs.Elapsed"/>, invalidate what moved, and unsubscribe once it has settled.
/// </summary>
/// <remarks>
/// <para>
/// One shared timer at <see cref="FrameIntervalMilliseconds"/> serves every subscriber, and it exists
/// only while somebody is subscribed: the first handler creates it, the last one to leave disposes
/// it. An application at rest therefore wakes up for nothing, which is the point of leaving as soon
/// as an animation settles. Handlers may unsubscribe from inside their own frame. The event is
/// static, so a subscribed control is kept alive by it: unsubscribe when the animation settles and
/// when the control is disposed.
/// </para>
/// <para>
/// Times come from a monotonic clock, and frames are not guaranteed to be evenly spaced — the
/// message loop may be busy — so animate by elapsed time, never by counting frames. Frames are
/// raised on the UI thread; a steady-state frame allocates nothing.
/// </para>
/// </remarks>
/// <example>
/// <code>
/// private float _hover;            // 0 → 1
/// private bool _hovered, _animating;
///
/// protected override void OnMouseEnter(EventArgs e) { _hovered = true; this.StartAnimating(); }
/// protected override void OnMouseLeave(EventArgs e) { _hovered = false; this.StartAnimating(); }
///
/// private void StartAnimating() {
///   if (_animating) return;          // subscribe once, however often the target changes
///   _animating = true;
///   FrameClock.Frame += this.Animate;
/// }
///
/// private void Animate(object? sender, FrameEventArgs e) {
///   var step = (float)(e.Elapsed.TotalMilliseconds / 150);
///   _hover = Math.Clamp(_hover + (_hovered ? step : -step), 0, 1);
///   this.Invalidate();
///   if (_hover is 0 or 1) {           // settled: let the clock stop
///     _animating = false;
///     FrameClock.Frame -= this.Animate;
///   }
/// }
/// </code>
/// </example>
public static class FrameClock {
  /// <summary>The timer interval between frames: about 60 per second.</summary>
  public const int FrameIntervalMilliseconds = 16;

  private static EventHandler<FrameEventArgs>? _frame;
  private static Timer? _timer;
  private static TimeSpan _start;
  private static TimeSpan _last;

  /// <summary>One instance, refilled every frame, so a frame allocates nothing.</summary>
  private static readonly FrameEventArgs _args = new();

  /// <summary>The monotonic time source; replaceable so tests can drive time.</summary>
  internal static Func<TimeSpan> Now { get; set; } = static () => Stopwatch.GetElapsedTime(0);

  /// <summary>Whether any handler is subscribed, and so whether the frame timer exists.</summary>
  public static bool IsRunning => _timer is not null;

  /// <summary>
  /// Raised once per frame while subscribed. Adding the first handler starts the clock; removing
  /// the last stops it and releases its timer.
  /// </summary>
  public static event EventHandler<FrameEventArgs>? Frame {
    add {
      if (value is null)
        return;

      _frame += value;
      if (_timer is not null)
        return;

      _start = _last = Now();
      var timer = new Timer { Interval = FrameIntervalMilliseconds };
      timer.Tick += OnTick;
      _timer = timer;
      timer.Start();
    }
    remove {
      _frame -= value;
      if (_frame is not null || _timer is not { } timer)
        return;

      _timer = null;
      timer.Tick -= OnTick;
      timer.Dispose();
    }
  }

  /// <summary>
  /// Drops every subscriber and the timer. The clock is static and its timer belongs to the backend
  /// the first subscriber ran on, so a test that drives frames starts from here rather than inherit a
  /// clock another fixture left running.
  /// </summary>
  internal static void Reset() {
    _frame = null;
    if (_timer is not { } timer)
      return;

    _timer = null;
    timer.Tick -= OnTick;
    timer.Dispose();
  }

  private static void OnTick(object? sender, EventArgs e) {
    if (_frame is not { } frame)
      return;

    var now = Now();
    _args.Elapsed = now - _last;
    _args.Total = now - _start;
    _last = now;
    frame(null, _args);
  }
}

/// <summary>The timing of one <see cref="FrameClock.Frame"/>.</summary>
public sealed class FrameEventArgs : EventArgs {
  internal FrameEventArgs() { }

  /// <summary>The time since the previous frame — or, for the first, since the clock started.</summary>
  public TimeSpan Elapsed { get; internal set; }

  /// <summary>The time since the clock started, i.e. since the first handler subscribed.</summary>
  public TimeSpan Total { get; internal set; }
}
