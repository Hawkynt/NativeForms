using System.Drawing;

namespace Hawkynt.NativeForms.Backends.Gtk;

/// <summary>
/// Recognises the user's move or resize of a top-level window from what GTK reports (#162). A window
/// manager moves a window on its own, behind a pointer grab, and tells the application nothing but the
/// resulting <c>configure-event</c>s; unlike Win32 there is no <c>WM_ENTERSIZEMOVE</c>/<c>WM_EXITSIZEMOVE</c>
/// around the gesture. So a gesture is inferred: it starts with the first geometry change reported while
/// the primary pointer button is held, and it ends at the first poll that finds the button released.
/// </summary>
/// <remarks>
/// <para>
/// A geometry change the application asked for itself — <see cref="RequestedBounds"/>, from the peer's
/// <c>SetBounds</c> — is not the user's, even with the button held (a borderless window moved from its
/// own <c>MouseMove</c>, say). The window manager answers such a request asynchronously, possibly in
/// several <c>configure-event</c>s, and it may place a decorated window at an offset from the requested
/// point, so the answer is recognised by time: changes reported within <see cref="ProgrammaticGraceMs"/>
/// of the last request never start a gesture.
/// </para>
/// <para>
/// The first <c>configure-event</c> only records where the window is. Pure state and arithmetic — the
/// caller supplies the button state and the clock — so it runs headless on every runner.
/// </para>
/// </remarks>
internal struct GtkMoveSizeGesture {
  /// <summary>How long after a programmatic move or resize the reported changes are attributed to it.</summary>
  internal const long ProgrammaticGraceMs = 250;

  /// <summary>How often the peer polls the pointer button while a gesture runs.</summary>
  internal const uint PollIntervalMs = 25;

  private Rectangle _last;
  private bool _known;
  private long _requestedAt;
  private bool _requested;

  /// <summary>Whether a user gesture is running — between a started <see cref="OnConfigure"/> and an ended <see cref="OnPoll"/>.</summary>
  public bool IsActive { get; private set; }

  /// <summary>The application moved or resized the window at <paramref name="now"/> (milliseconds).</summary>
  public void RequestedBounds(long now) {
    _requested = true;
    _requestedAt = now;
  }

  /// <summary>
  /// The window reports <paramref name="bounds"/> at <paramref name="now"/> (milliseconds) while the
  /// primary button is <paramref name="buttonHeld"/>. Returns whether this starts a user gesture.
  /// </summary>
  public bool OnConfigure(Rectangle bounds, bool buttonHeld, long now) {
    var changed = _known && bounds != _last;
    _last = bounds;
    _known = true;
    if (!changed || this.IsActive || !buttonHeld)
      return false;

    if (_requested && now - _requestedAt < ProgrammaticGraceMs)
      return false;

    _requested = false;
    this.IsActive = true;
    return true;
  }

  /// <summary>A poll during a gesture finds the button <paramref name="buttonHeld"/>. Returns whether this ends the gesture.</summary>
  public bool OnPoll(bool buttonHeld) {
    if (!this.IsActive || buttonHeld)
      return false;

    this.IsActive = false;
    return true;
  }

  /// <summary>The window goes away mid-gesture: drops it without reporting an end. Returns whether one was running.</summary>
  public bool Abandon() {
    var wasActive = this.IsActive;
    this.IsActive = false;
    return wasActive;
  }
}
