using Hawkynt.NativeForms.Backends;

namespace Hawkynt.NativeForms.Backends.MacOS;

/// <summary>
/// A recurring timer whose tick is marshalled onto the UI thread through the backend's queue of due timers.
/// </summary>
/// <remarks>
/// The tick fires on a thread-pool thread and is immediately handed to <see cref="CocoaBackend.PostTick"/>
/// rather than run there: everything a tick touches is UI state, and the toolkit's contract is that
/// <c>Tick</c> arrives on the UI thread. Doing the work on the pool thread would be a race that looks
/// fine until a repaint happens to overlap it. While one tick waits for a busy UI thread the next ones are dropped.
/// </remarks>
internal sealed partial class CocoaTimerPeer(CocoaBackend backend) : ITimerPeer {
  private System.Threading.Timer? _timer;

  /// <summary>
  /// Whether ticks are wanted. A tick is queued onto the UI thread rather than run where it fires,
  /// so one can already be in the queue when Stop is called — and a timer that ticks after being
  /// stopped is not a timer, it is a race. The flag is read when the queued work finally runs.
  /// </summary>
  private volatile bool _running;

  /// <summary>1 while a tick waits for the UI thread.</summary>
  private int _waiting;

  /// <inheritdoc/>
  public event EventHandler? Tick;

  /// <inheritdoc/>
  public void Start(int intervalMs) {
    var period = Math.Max(1, intervalMs);
    _running = true;
    _timer ??= new(_ => {
      if (Interlocked.Exchange(ref _waiting, 1) == 0)
        backend.PostTick(this);
    });

    _timer.Change(period, period);
  }

  /// <summary>Raises the tick that waited, on the UI thread.</summary>
  internal void RunTick() {
    Volatile.Write(ref _waiting, 0); // before the handler, which may take longer than the interval
    if (_running)
      this.Tick?.Invoke(this, EventArgs.Empty);
  }

  /// <inheritdoc/>
  public void Stop() {
    _running = false;
    _timer?.Change(System.Threading.Timeout.Infinite, System.Threading.Timeout.Infinite);
  }

  /// <inheritdoc/>
  public void Dispose() {
    _running = false;
    _timer?.Dispose();
    _timer = null;
  }
}
