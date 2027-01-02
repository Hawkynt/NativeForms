using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>
/// A recurring timer whose <see cref="Tick"/> fires on the UI thread, driven by the platform message
/// loop — the moral equivalent of <c>System.Windows.Forms.Timer</c>. Marquee progress, caret blink,
/// tooltip delays and key autorepeat are all built on it.
/// </summary>
/// <remarks>
/// The native timer source comes from the backend the application is running on, so a timer enabled
/// before <see cref="Application.Run(Form)"/> has started cannot tick yet: the wish joins a pending
/// registry and the source is armed the moment the loop starts — designer-style code that enables a
/// timer during construction just works, exactly like Windows Forms.
/// </remarks>
public class Timer : Component {
  /// <summary>Timers enabled before any loop ran, armed by <see cref="ArmPendingTimers"/> once one
  /// does. UI-thread state, like the timers themselves.</summary>
  private static readonly List<Timer> _pendingTimers = [];

  private readonly IPlatformBackend? _backend;
  private ITimerPeer? _peer;
  private int _interval = 100;
  private bool _enabled;
  private bool _running;
  private bool _pending;

  /// <summary>Creates a timer bound to whatever backend the application runs on.</summary>
  public Timer() { }

  /// <summary>Creates a stopped timer that <paramref name="container"/> disposes along with itself.</summary>
  /// <param name="container">The owner, such as a form's <c>components</c>.</param>
  public Timer(IContainer container) : this() {
    ArgumentNullException.ThrowIfNull(container);
    container.Add(this);
  }

  /// <summary>Creates a timer against an explicit backend. Intended for tests.</summary>
  internal Timer(IPlatformBackend backend) {
    ArgumentNullException.ThrowIfNull(backend);
    _backend = backend;
  }

  /// <summary>Raised on the UI thread every <see cref="Interval"/> milliseconds while <see cref="Enabled"/>.</summary>
  public event EventHandler? Tick;

  /// <summary>The tick period in milliseconds. Setting it while the timer runs restarts the period.</summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is less than 1.</exception>
  public int Interval {
    get => _interval;
    set {
      ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
      _interval = value;
      if (_enabled)
        this.Arm();
    }
  }

  /// <summary>Whether the timer is ticking. Setting the same value again is a no-op.</summary>
  public virtual bool Enabled {
    get => _enabled;
    set {
      var wasRunning = _running;
      _enabled = value;
      if (!value) {
        if (_pending) {
          _pending = false;
          _pendingTimers.Remove(this);
        }

        if (wasRunning) {
          _peer!.Stop();
          _running = false;
        }

        return;
      }

      if (!wasRunning)
        this.Arm();
    }
  }

  /// <summary>Starts the timer; identical to setting <see cref="Enabled"/> to <see langword="true"/>.</summary>
  public void Start() => this.Enabled = true;

  /// <summary>Stops the timer; identical to setting <see cref="Enabled"/> to <see langword="false"/>.</summary>
  public void Stop() => this.Enabled = false;

  /// <summary>Stops the timer and releases the native timer source.</summary>
  protected override void Dispose(bool disposing) {
    _enabled = false;
    _running = false;
    if (_pending) {
      _pending = false;
      _pendingTimers.Remove(this);
    }

    var peer = _peer;
    if (peer is null)
      return;

    _peer = null;
    peer.Tick -= this.OnPeerTick;
    peer.Dispose();
  }

  /// <summary>
  /// (Re)starts the native timer source at the current interval, creating the peer on first use.
  /// Without a backend — the application loop has not started yet — the timer registers as pending
  /// and is armed by <see cref="ArmPendingTimers"/> when a loop starts.
  /// </summary>
  private void Arm() {
    var peer = _peer;
    if (peer is null) {
      var backend = _backend ?? Application.Current;
      if (backend is null) {
        if (!_pending) {
          _pending = true;
          _pendingTimers.Add(this);
        }

        return;
      }

      _peer = peer = backend.CreateTimer();
      peer.Tick += this.OnPeerTick;
    }

    peer.Start(_interval);
    _running = true;
  }

  /// <summary>
  /// Arms every timer that was enabled before a message loop existed. Called by
  /// <see cref="Application.Run(Form, IPlatformBackend)"/> right before the loop starts pumping,
  /// so pre-enabled timers begin ticking without being touched again.
  /// </summary>
  internal static void ArmPendingTimers() {
    while (_pendingTimers.Count > 0) {
      var timer = _pendingTimers[^1];
      _pendingTimers.RemoveAt(_pendingTimers.Count - 1);
      timer._pending = false;
      if (timer._enabled && !timer._running)
        timer.Arm();
    }
  }

  /// <summary>Raises <see cref="Tick"/>. An override that leaves out the base call keeps its handlers from being called.</summary>
  /// <param name="e">No data.</param>
  protected virtual void OnTick(EventArgs e) => this.Tick?.Invoke(this, e);

  /// <summary>Forwards a native tick to <see cref="OnTick"/>; allocation-free. An exception goes to <see cref="Application.ThreadException"/> when somebody handles it there.</summary>
  private void OnPeerTick(object? sender, EventArgs e) {
    try {
      this.OnTick(EventArgs.Empty);
    } catch (Exception exception) when (Application.CatchesThreadExceptions) {
      Application.OnThreadException(exception);
    }
  }
}
