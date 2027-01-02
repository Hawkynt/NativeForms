namespace Hawkynt.NativeForms.Backends.MacOS;

/// <summary>
/// Recognises the user's move or resize of a top-level window from what AppKit reports (#162). AppKit
/// tells a window's delegate when a move is about to start (<c>windowWillMove:</c>) and brackets a
/// resize (<c>windowWillStartLiveResize:</c>/<c>windowDidEndLiveResize:</c>), but nothing says when a
/// move ends: the caption drag runs in the window server, and the release that ends it may never reach
/// the application as an event. So a move ends at the first left mouse-up the event loop sees, or at
/// the first poll that finds the primary button released, whichever comes first.
/// </summary>
/// <remarks>
/// <para>
/// A start needs the primary button held. <c>windowWillMove:</c> is the user's by contract, and a live
/// resize is usually the user's too, but AppKit also runs one for a programmatic <c>zoom:</c>, which is
/// not a gesture any more than a <c>SetWindowState</c> is on Win32.
/// </para>
/// <para>
/// A resize ends at <c>windowDidEndLiveResize:</c>, which AppKit sends after the last size change, so
/// the end follows the final <c>Resize</c> as <c>WM_EXITSIZEMOVE</c> follows the last <c>WM_SIZE</c>. A
/// released button ends it too, for a live resize whose end never arrives. Pure state — the caller
/// supplies the button — so it runs headless on every runner.
/// </para>
/// </remarks>
internal struct CocoaMoveSizeGesture {
  private enum Kind : byte {
    None,
    Move,
    Resize,
  }

  private Kind _kind;

  /// <summary>Whether a user gesture is running, between a start and its end.</summary>
  public readonly bool IsActive => _kind != Kind.None;

  /// <summary>Whether the running gesture is a resize rather than a move.</summary>
  public readonly bool IsResize => _kind == Kind.Resize;

  /// <summary>
  /// <c>windowWillMove:</c> arrives while the primary button is <paramref name="buttonHeld"/>.
  /// Returns whether this starts a user gesture.
  /// </summary>
  public bool OnWillMove(bool buttonHeld) => this.Start(Kind.Move, buttonHeld);

  /// <summary>
  /// <c>windowWillStartLiveResize:</c> arrives while the primary button is
  /// <paramref name="buttonHeld"/>. Returns whether this starts a user gesture.
  /// </summary>
  public bool OnWillStartLiveResize(bool buttonHeld) => this.Start(Kind.Resize, buttonHeld);

  /// <summary><c>windowDidEndLiveResize:</c> arrives. Returns whether this ends the gesture.</summary>
  public bool OnDidEndLiveResize() => _kind == Kind.Resize && this.End();

  /// <summary>The event loop sees a left mouse-up. Returns whether this ends the gesture.</summary>
  public bool OnLeftMouseUp() => this.IsActive && this.End();

  /// <summary>A poll during a gesture finds the button <paramref name="buttonHeld"/>. Returns whether this ends the gesture.</summary>
  public bool OnPoll(bool buttonHeld) => this.IsActive && !buttonHeld && this.End();

  /// <summary>The window goes away mid-gesture: drops it without reporting an end. Returns whether one was running.</summary>
  public bool Abandon() {
    var wasActive = this.IsActive;
    _kind = Kind.None;
    return wasActive;
  }

  private bool Start(Kind kind, bool buttonHeld) {
    if (this.IsActive || !buttonHeld)
      return false;

    _kind = kind;
    return true;
  }

  private bool End() {
    _kind = Kind.None;
    return true;
  }
}
