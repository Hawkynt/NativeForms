namespace Hawkynt.NativeForms;

/// <summary>
/// The clock behind the marquee gauges of one strip. An item owns no peer and so no timer; the strip
/// that shows it runs one <see cref="Timer"/> for all its sweeping <see cref="ToolStripProgressBarItem"/>s,
/// at the shortest <see cref="ToolStripProgressBarItem.MarqueeAnimationSpeed"/> among them, and only
/// while it is realized and one of them sweeps — a strip without a marquee never creates it.
/// </summary>
internal sealed partial class StripMarquee : IDisposable {
  private readonly Control _host;
  private readonly ToolStripItemCollection _items;
  private Timer? _timer;

  public StripMarquee(Control host, ToolStripItemCollection items) {
    _host = host;
    _items = items;
  }

  /// <summary>Whether any item in <paramref name="items"/> sweeps — the test a strip makes before it
  /// creates a clock at all.</summary>
  public static bool Needed(ToolStripItemCollection items) => Interval(items) > 0;

  /// <summary>Starts, retunes or stops the clock to match the items and the host's realization.</summary>
  public void Update() {
    var interval = Interval(_items);
    var backend = _host.Backend;
    if (interval <= 0 || backend is null) {
      _timer?.Stop();
      return;
    }

    var timer = _timer;
    if (timer is null) {
      _timer = timer = new Timer(backend);
      timer.Tick += this.OnTick;
    }

    if (timer.Interval != interval)
      timer.Interval = interval;

    timer.Start();
  }

  /// <summary>Stops and drops the clock.</summary>
  public void Dispose() {
    _timer?.Dispose();
    _timer = null;
  }

  /// <summary>The shortest speed among the sweeping items, or 0 when none sweeps.</summary>
  private static int Interval(ToolStripItemCollection items) {
    var interval = 0;
    for (var i = 0; i < items.Count; ++i)
      if (items[i] is ToolStripProgressBarItem { Animates: true } gauge && (interval == 0 || gauge.MarqueeAnimationSpeed < interval))
        interval = gauge.MarqueeAnimationSpeed;

    return interval;
  }

  /// <summary>Moves every sweep on by one interval and repaints when one moved; allocation-free.</summary>
  private void OnTick(object? sender, EventArgs e) {
    var elapsed = _timer?.Interval ?? 0;
    var moved = false;
    for (var i = 0; i < _items.Count; ++i)
      if (_items[i] is ToolStripProgressBarItem { Animates: true } gauge)
        moved |= gauge.AdvanceMarquee(elapsed);

    if (moved)
      _host.Invalidate();
  }
}
