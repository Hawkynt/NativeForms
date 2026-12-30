using System.Runtime.InteropServices;

namespace Hawkynt.NativeForms.Backends.MacOS;

/// <summary>
/// The native objects waiting to be released: at once while no AppKit code is on the stack below the caller, else
/// when the outermost callback has returned (#1138).
/// </summary>
/// <remarks>
/// AppKit goes on working with a view after the view's event came back, so a control disposed in its own event has to
/// keep its native object for the rest of that event, also when the handler turned the loop again (<c>DoEvents</c>, a
/// dialog). Counting the callbacks says exactly when nothing of AppKit is left below.
/// Used on the UI thread only.
/// </remarks>
internal sealed partial class CocoaReleaseQueue(Action<nint> release) {
  private readonly List<nint> _waiting = [];
  private int _held;
  private bool _draining;

  /// <summary>One callback from AppKit, or one stretch of code that uses native pointers around an event handler.</summary>
  internal readonly ref struct Hold {
    private readonly CocoaReleaseQueue _queue;

    internal Hold(CocoaReleaseQueue queue) {
      _queue = queue;
      ++queue._held;
    }

    public void Dispose() => --_queue._held;
  }

  /// <summary>Keeps everything alive until the result is disposed and the next <see cref="Drain"/> comes.</summary>
  internal Hold Enter() => new(this);

  /// <summary>Gives one reference to <paramref name="instance"/> back as soon as that is safe.</summary>
  internal void Release(nint instance) {
    if (instance == 0)
      return;

    _waiting.Add(instance);
    this.Drain();
  }

  /// <summary>Releases what waits, in the order it came, unless a callback is running.</summary>
  internal void Drain() {
    if (_held != 0 || _draining || _waiting.Count == 0)
      return;

    _draining = true;
    try {
      // Freeing a view can call back and dispose more, which joins the end of the list.
      for (var i = 0; i < _waiting.Count; ++i)
        release(_waiting[i]);
    } finally {
      _waiting.Clear();
      _draining = false;
    }
  }
}

/// <summary>When the native objects of this backend are given back: the one queue of the process and the loop's autorelease pools.</summary>
internal static partial class CocoaLifetime {
  private static readonly CocoaReleaseQueue _queue = new(static instance => CocoaRuntime.SendVoid(instance, CocoaRuntime.sel_registerName("release")));

  /// <summary>
  /// The first line in the <c>try</c> of every callback that may run an application's handler, and in its <c>catch</c>,
  /// since the handler of an unhandled exception is one too (<c>CocoaLifetimeTests</c> checks that none is missing).
  /// </summary>
  internal static CocoaReleaseQueue.Hold Hold() => _queue.Enter();

  /// <inheritdoc cref="CocoaReleaseQueue.Release"/>
  internal static void Release(nint instance) => _queue.Release(instance);

  /// <summary>Gives back a reference whose object a container has just taken over: the container keeps it alive.</summary>
  internal static void HandOver(nint instance) {
    if (instance != 0)
      CocoaRuntime.SendVoid(instance, CocoaRuntime.sel_registerName("release"));
  }

  /// <summary>Takes a view its peer owns off the screen and releases it. The peer has forgotten it already.</summary>
  internal static void Discard(nint view) {
    if (view == 0)
      return;

    if (CocoaRuntime.Responds(view, "setTarget:"))
      CocoaRuntime.SendVoid(view, CocoaRuntime.sel_registerName("setTarget:"), 0);

    CocoaRuntime.SendVoid(view, CocoaRuntime.sel_registerName("removeFromSuperview"));
    Release(view);
  }

  /// <summary>Keeps <paramref name="instance"/> alive until the result is disposed, for a loop that outlasts its events.</summary>
  internal static Kept Keep(nint instance) => new(instance);

  internal readonly ref struct Kept {
    private readonly nint _instance;

    internal Kept(nint instance) {
      _instance = instance;
      if (instance != 0)
        CocoaRuntime.SendPointer(instance, CocoaRuntime.sel_registerName("retain"));
    }

    public void Dispose() => Release(_instance);
  }

  /// <summary>
  /// One turn of an event loop: what waits is released, and what AppKit autoreleases meanwhile goes with the end of the
  /// turn. This backend turns the loop itself, so nobody else has a pool.
  /// </summary>
  internal static Turned Turn() {
    _queue.Drain();
    return new(CocoaRuntime.Available ? objc_autoreleasePoolPush() : 0);
  }

  internal readonly ref struct Turned(nint pool) {
    private readonly nint _pool = pool;

    public void Dispose() {
      _queue.Drain();
      if (_pool != 0)
        objc_autoreleasePoolPop(_pool);
    }
  }

  [LibraryImport("/usr/lib/libobjc.A.dylib")]
  private static partial nint objc_autoreleasePoolPush();

  [LibraryImport("/usr/lib/libobjc.A.dylib")]
  private static partial void objc_autoreleasePoolPop(nint pool);
}
