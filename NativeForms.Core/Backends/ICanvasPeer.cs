using System.Drawing;

namespace Hawkynt.NativeForms.Backends;

/// <summary>
/// The native side of an owner-drawn control: a single focusable, paintable surface. Every custom
/// control in the toolkit is realized onto one of these, so a backend implements drawing and input
/// exactly once (in its canvas peer) rather than once per control. The peer raises paint and input
/// events; the managed control responds by drawing through the supplied <see cref="Drawing.IGraphics"/>.
/// It is also a <see cref="IContainerPeer"/> — owner-drawn containers (panels, group boxes) host
/// native children on top of their painted surface, just like any Windows Forms control can.
/// </summary>
public interface ICanvasPeer : IContainerPeer {
  /// <summary>Raised when a region needs repainting.</summary>
  event EventHandler<PaintEventArgs>? Paint;

  /// <summary>Raised when a mouse button goes down over the surface.</summary>
  event EventHandler<MouseEventArgs>? MouseDown;

  /// <summary>Raised when a mouse button is released.</summary>
  event EventHandler<MouseEventArgs>? MouseUp;

  /// <summary>Raised when the pointer moves over the surface.</summary>
  event EventHandler<MouseEventArgs>? MouseMove;

  /// <summary>Raised when the mouse wheel turns over the surface.</summary>
  event EventHandler<MouseEventArgs>? MouseWheel;

  /// <summary>Raised when the pointer leaves the surface.</summary>
  event EventHandler? MouseLeave;

  /// <summary>Raised when a key goes down while focused.</summary>
  event EventHandler<KeyEventArgs>? KeyDown;

  /// <summary>Raised when a key is released while focused.</summary>
  event EventHandler<KeyEventArgs>? KeyUp;

  /// <summary>Raised when a character is typed while focused.</summary>
  event EventHandler<KeyPressEventArgs>? KeyPress;

  /// <summary>
  /// Raised when the platform takes the mouse away from the surface while a button is held on it —
  /// another window capturing it, a grab breaking — so the press will never see its release. Not raised
  /// for the surface's own release. A backend that cannot tell leaves it silent.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  event EventHandler? CaptureLost { add { } remove { } }
#else
  event EventHandler? CaptureLost;
#endif

  /// <summary>
  /// Gives up the mouse capture of the press in flight, for <see cref="Control.Capture"/> set to <see langword="false"/>:
  /// the platform stops sending the press's moves and release to the surface where it can. Win32 releases its
  /// capture; GTK and Cocoa keep the press's implicit grab until the button goes up, so they do nothing.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void ReleaseCapture() { }
#else
  void ReleaseCapture();
#endif

  /// <summary>Requests a repaint of the given client-space region.</summary>
  void Invalidate(Rectangle bounds);

  /// <summary>Requests a repaint of the whole surface.</summary>
  void InvalidateAll();

  /// <summary>Sets whether the surface can receive keyboard focus.</summary>
  void SetFocusable(bool focusable);
}
