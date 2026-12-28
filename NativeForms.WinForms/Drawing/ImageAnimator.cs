using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>
/// GDI+'s <c>System.Drawing.ImageAnimator</c>: tells code when an animated image's frame changes, so it repaints.
/// </summary>
/// <remarks>
/// A NativeForms <see cref="AnimatedImage"/> shows the frame its elapsed time selects whenever it is drawn, so there
/// is no active frame to advance: <see cref="UpdateFrames()"/> has nothing to do. One UI-thread timer, ticking at
/// GDI+'s 50 ms, compares each animated image's <see cref="AnimatedImage.FrameIndex"/> with the last one seen and
/// raises the image's handlers, with the image as the sender, when it moved on; it stops once no image is left.
/// </remarks>
public static class ImageAnimator {
  /// <summary>GDI+'s animation thread wakes every 50 ms.</summary>
  private const int Interval = 50;

  private static readonly List<Entry> _entries = [];
  private static Timer? _timer;

  private sealed class Entry(AnimatedImage image) {
    public AnimatedImage Image { get; } = image;
    public EventHandler? Handlers { get; set; }
    public int LastFrame { get; set; } = image.FrameIndex;
  }

  /// <summary>Whether <paramref name="image"/> has more than one frame.</summary>
  public static bool CanAnimate(IImage? image) => image is AnimatedImage { IsAnimated: true };

  /// <summary>Raises <paramref name="onFrameChangedHandler"/> each time the frame of <paramref name="image"/> changes; a still image never does.</summary>
  public static void Animate(IImage image, EventHandler onFrameChangedHandler) {
    if (image is not AnimatedImage { IsAnimated: true } animated)
      return;

    // From here on the time selects the frame again.
    if (ImageFile.Of(image) is { } file)
      file.Selected = -1;
    var entry = Find(animated);
    if (entry is null)
      _entries.Add(entry = new(animated));

    entry.Handlers += onFrameChangedHandler;
    if (_timer is not null)
      return;

    _timer = new() { Interval = Interval };
    _timer.Tick += OnTick;
    _timer.Start();
  }

  /// <summary>Stops raising <paramref name="onFrameChangedHandler"/> for <paramref name="image"/>.</summary>
  public static void StopAnimate(IImage image, EventHandler onFrameChangedHandler) {
    if (image is not AnimatedImage animated || Find(animated) is not { } entry)
      return;

    entry.Handlers -= onFrameChangedHandler;
    if (entry.Handlers is not null)
      return;

    _entries.Remove(entry);
    if (_entries.Count > 0 || _timer is null)
      return;

    _timer.Dispose();
    _timer = null;
  }

  /// <summary>Nothing to do: an animated image draws the frame its time selects.</summary>
  public static void UpdateFrames() { }

  /// <summary>Nothing to do: an animated image draws the frame its time selects.</summary>
  public static void UpdateFrames(IImage? image) { }

  private static Entry? Find(AnimatedImage image) {
    foreach (var entry in _entries)
      if (ReferenceEquals(entry.Image, image))
        return entry;

    return null;
  }

  private static void OnTick(object? sender, EventArgs e) {
    // By index, as a handler may stop an animation while the tick runs.
    for (var i = 0; i < _entries.Count; ++i) {
      var entry = _entries[i];
      var frame = entry.Image.FrameIndex;
      if (frame == entry.LastFrame)
        continue;

      entry.LastFrame = frame;
      entry.Handlers?.Invoke(entry.Image, EventArgs.Empty);
    }
  }
}
