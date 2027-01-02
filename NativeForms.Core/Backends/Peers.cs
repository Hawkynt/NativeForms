using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Backends;

/// <summary>
/// The native side of a single <see cref="Control"/>. A peer owns one platform widget (an HWND, a
/// GtkWidget*, an NSView …) and exposes only the operations the core needs to keep that widget in
/// sync with the managed control. All coordinates are in the parent's client space, top-left origin,
/// pixels — exactly like Windows Forms.
/// </summary>
/// <summary>
/// Carries a context-menu request from a peer to its <see cref="Control"/>: where the menu should
/// open, in the requesting widget's client space, and a <see cref="Handled"/> flag the core sets once
/// it has shown the control's <see cref="Control.ContextMenuStrip"/> — which the peer reads to
/// suppress the widget's own default menu.
/// </summary>
public sealed class ContextMenuRequestedEventArgs(Point location) : EventArgs {
  /// <summary>Where the menu should open, in the requesting widget's client space.</summary>
  public Point Location { get; } = location;

  /// <summary>Set by the core when it opened a menu, so the peer suppresses the native default one.</summary>
  public bool Handled { get; set; }
}

public interface IControlPeer : IDisposable {
  /// <summary>Positions and sizes the widget within its parent.</summary>
  void SetBounds(Rectangle bounds);

  /// <summary>Sets the caption/label text of the widget.</summary>
  void SetText(string text);

  /// <summary>Shows or hides the widget without removing it from the tree.</summary>
  void SetVisible(bool visible);

  /// <summary>Enables or greys out the widget for user interaction.</summary>
  void SetEnabled(bool enabled);

  /// <summary>
  /// Applies a font to the widget's text. Win32 sends <c>WM_SETFONT</c> with a cached
  /// <c>HFONT</c>; GTK overrides the widget's Pango font description. The core only calls this
  /// when a font was explicitly set on the control or inherited from an ancestor, so untouched
  /// controls keep the platform's own default.
  /// </summary>
  void SetFont(Font font);

  /// <summary>
  /// Applies the text and background colors; <see cref="Color.Empty"/> for either component means
  /// "platform default". Win32 answers the parent-routed <c>WM_CTLCOLOR*</c> messages with the
  /// values (classic push buttons ignore them — a documented USER32 limit); GTK overrides the
  /// widget's style colors.
  /// </summary>
  void SetColors(Color foreColor, Color backColor);

  /// <summary>
  /// Dresses the widget in a theme the application set, or gives it the desktop's look back for <see langword="null"/>.
  /// </summary>
  /// <returns>Whether the widget wears it: then <see cref="SetColors"/> gets only the colours the application gave the
  /// control. A backend that answers <see langword="false"/> (the default) gets the theme's colours there instead.</returns>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  bool SetTheme(Drawing.ITheme? theme) => false;
#else
  bool SetTheme(Drawing.ITheme? theme);
#endif

  /// <summary>
  /// Sets the pointer shape shown over the widget. Win32 resolves it in the <c>WM_SETCURSOR</c>
  /// handler; GTK sets the GDK window's cursor once that window exists.
  /// </summary>
  void SetCursor(Cursor cursor);

  /// <summary>Maps a point in this widget's client space to screen coordinates.</summary>
  Point PointToScreen(Point clientPoint);

  /// <summary>
  /// Moves keyboard focus to the widget (<c>SetFocus</c> on Win32, <c>gtk_widget_grab_focus</c> on
  /// GTK). A no-op before the native widget exists — the core guards with
  /// <see cref="Control.CanFocus"/>, so peers never buffer a focus wish.
  /// </summary>
  void Focus();

  /// <summary>
  /// Raised when the widget gains keyboard focus — <c>WM_SETFOCUS</c> (or the <c>BN_</c>/<c>EN_</c>
  /// notification pair for native children) on Win32, the <c>focus-in-event</c> signal on GTK.
  /// </summary>
  event EventHandler? GotFocus;

  /// <summary>Raised when the widget loses keyboard focus — the counterpart of <see cref="GotFocus"/>.</summary>
  event EventHandler? LostFocus;

  /// <summary>
  /// Raised while the pointer moves over the widget, with the location in the widget's own client
  /// space — the <c>motion-notify-event</c> signal on GTK, the subclassed <c>WM_MOUSEMOVE</c> on
  /// Win32. Every peer delivers this, native children included, so hover-driven features
  /// (<see cref="ToolTip"/>) work uniformly rather than only on owner-drawn surfaces.
  /// </summary>
  event EventHandler<MouseEventArgs>? PointerMove;

  /// <summary>Raised when the pointer leaves the widget — the counterpart of <see cref="PointerMove"/>.</summary>
  event EventHandler? PointerLeave;

  /// <summary>
  /// Raised when the user asks for a context menu on the widget — a right mouse click
  /// (<c>WM_CONTEXTMENU</c> on Win32, a button-3 press on GTK) or the Menu / Shift+F10 keyboard
  /// request. The core opens the control's <see cref="Control.ContextMenuStrip"/> at
  /// <see cref="ContextMenuRequestedEventArgs.Location"/> and sets
  /// <see cref="ContextMenuRequestedEventArgs.Handled"/>, which the peer reads to suppress the
  /// widget's own default menu (an edit control's cut/copy/paste, say). Owner-drawn controls open
  /// their menu from the canvas mouse pipeline instead, so their peer never raises this.
  /// </summary>
  event EventHandler<ContextMenuRequestedEventArgs>? ContextMenuRequested;

  /// <summary>
  /// Shows the platform's own tooltip on the widget, or hides it when <paramref name="text"/> is
  /// <see langword="null"/> or empty.
  ///
  /// Native widgets use the platform tooltip rather than the toolkit's popup surface on purpose: a
  /// popup arms light dismiss and takes a pointer grab, which is right for a menu and quietly
  /// destructive for a tip, because the grab swallows the very clicks the user is aiming at the
  /// control underneath. The platform tip never takes input, and it is themed by the OS for free.
  /// </summary>
  void ShowToolTip(string? text);

  /// <summary>
  /// The native object behind this peer, for application interop the toolkit does not cover: the
  /// HWND on Windows, the <c>GtkWidget*</c> on GTK (the <c>GtkWindow*</c> for a window), the
  /// <c>NSView*</c> on macOS (the <c>NSWindow*</c> for a window). 0 when the peer has none.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  nint NativeHandle => 0;
#else
  nint NativeHandle { get; }
#endif

  /// <summary>
  /// Publishes what this control is called and what it is, so assistive technology can announce it.
  /// </summary>
  /// <remarks>
  /// A real platform widget already answers for itself — a native check box tells the screen reader it
  /// is a check box, with its caption, without being asked. This is for the surfaces that do not: an
  /// owner-drawn control is a blank canvas to an accessibility client, however carefully we paint it, so
  /// the toolkit has to say out loud what the pixels mean. Backends that cannot express this ignore it.
  /// </remarks>
  /// <param name="name">The control's name, or <see langword="null"/> to leave the platform's own.</param>
  /// <param name="description">A longer description, or <see langword="null"/> for none.</param>
  /// <param name="role">What the control is; <see cref="AccessibleRole.Default"/> leaves the platform's own.</param>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void SetAccessibleInfo(string? name, string? description, AccessibleRole role) { }
#else
  void SetAccessibleInfo(string? name, string? description, AccessibleRole role);
#endif

  /// <summary>
  /// Tells the peer which control it stands for, so it can answer the platform's accessibility queries
  /// from <see cref="Control.AccessibilityObject"/> and its children when they arrive. Keeping the
  /// reference costs nothing; the object itself is made only when something asks.
  /// </summary>
  /// <param name="owner">The control this peer realizes.</param>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void AttachAccessible(Control owner) { }
#else
  void AttachAccessible(Control owner);
#endif

  /// <summary>Raises a change of an element of this control's accessibility tree to the platform.</summary>
  /// <param name="kind">What changed.</param>
  /// <param name="element">The element that changed: the control's own, or one of its children.</param>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void NotifyAccessible(AccessibleEvent kind, AccessibleObject element) { }
#else
  void NotifyAccessible(AccessibleEvent kind, AccessibleObject element);
#endif

  /// <summary>
  /// Announces that the text of a live region on this peer changed to <paramref name="text"/>: a UI
  /// Automation live region on Windows, an ATK notification on GTK, an <c>NSAccessibility</c>
  /// announcement on macOS. Backends that cannot express it ignore it.
  /// </summary>
  /// <param name="text">What the region says now.</param>
  /// <param name="setting">How urgently; never <see cref="AutomationLiveSetting.Off"/>.</param>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void NotifyLiveRegion(string text, AutomationLiveSetting setting) { }
#else
  void NotifyLiveRegion(string text, AutomationLiveSetting setting);
#endif

  /// <summary>
  /// Has a screen reader announce <paramref name="text"/> for <paramref name="element"/>
  /// (<see cref="AccessibleObject.RaiseAutomationNotification"/>): a UI Automation notification on Windows.
  /// By default it is a live-region announcement, assertive for the <c>Important…</c> processings and polite
  /// otherwise, which is what ATK and NSAccessibility can say.
  /// </summary>
  /// <returns>Whether the platform was told.</returns>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  bool NotifyAutomation(AccessibleObject element, AutomationNotificationKind kind, AutomationNotificationProcessing processing, string text) {
    this.NotifyLiveRegion(text, processing is AutomationNotificationProcessing.ImportantAll or AutomationNotificationProcessing.ImportantMostRecent
        ? AutomationLiveSetting.Assertive
        : AutomationLiveSetting.Polite);
    return true;
  }
#else
  bool NotifyAutomation(AccessibleObject element, AutomationNotificationKind kind, AutomationNotificationProcessing processing, string text);
#endif
}

/// <summary>
/// The native side of a control that hosts other controls: a window's client area or an owner-drawn
/// surface. Mirrors Windows Forms, where any control is a potential parent — realizing a control
/// tree walks it depth-first, handing each child peer to its container.
/// </summary>
public interface IContainerPeer : IControlPeer {
  /// <summary>Re-parents a child peer into this container's client area, creating its native widget.</summary>
  void AddChild(IControlPeer child);

  /// <summary>
  /// Drops the container's bookkeeping entry for a child that is about to be disposed, so a native
  /// container never re-realizes, routes input to, or otherwise touches a peer that is gone. Called
  /// before the child's own peer tree is disposed; implementations must not destroy the child widget
  /// themselves — that is the child peer's own <see cref="System.IDisposable.Dispose"/>.
  /// </summary>
  void RemoveChild(IControlPeer child);

  /// <summary>
  /// Raises a child above its siblings, so it paints over them and takes the pointer where they
  /// overlap — what an MDI client does to the child form it activates. Siblings otherwise stack in
  /// the order they were added. The default does nothing, for a container whose children never overlap.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void BringChildToFront(IControlPeer child) { }
#else
  void BringChildToFront(IControlPeer child);
#endif
}

/// <summary>A top-level window peer — the native side of a <see cref="Form"/>.</summary>
public interface IWindowPeer : IContainerPeer {
  /// <summary>Makes the window visible and ready to receive input.</summary>
  void Show();

  /// <summary>
  /// Shows the window modally: input to <paramref name="owner"/> (when given) is blocked and a
  /// nested native message loop runs until the window closes. On close the window is hidden — not
  /// destroyed — so the caller still owns the peer and disposes it normally. Blocks until closed.
  /// </summary>
  void RunModal(IWindowPeer? owner);

  /// <summary>Shows the window as <see cref="Show"/> does, but leaves the keyboard focus with the window that has
  /// it (<see cref="Form"/>'s <c>ShowWithoutActivation</c>).</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void ShowWithoutActivation() => this.Show();
#else
  void ShowWithoutActivation();
#endif

  /// <summary>
  /// Closes the window as the native close button would: <see cref="Closed"/> is raised, and a
  /// modal loop started by <see cref="RunModal"/> ends.
  /// </summary>
  void Close();

  /// <summary>
  /// Applies the window frame. Win32 toggles the style bits (<c>WS_THICKFRAME</c>,
  /// <c>WS_CAPTION</c>, <c>WS_EX_TOOLWINDOW</c> …) on the live HWND and refreshes the frame; GTK
  /// maps to <c>gtk_window_set_resizable</c>/<c>set_decorated</c>/<c>set_type_hint</c>, where the
  /// window manager decides the final look.
  /// </summary>
  void SetBorderStyle(FormBorderStyle borderStyle);

  /// <summary>
  /// Minimizes, maximizes or restores the window. Before <see cref="Show"/> the wish is buffered
  /// and honored by the initial show; the resulting native state change is reported back through
  /// <see cref="WindowStateChanged"/>.
  /// </summary>
  void SetWindowState(FormWindowState state);

  /// <summary>
  /// Whether the caption shows a minimize button. Win32 toggles <c>WS_MINIMIZEBOX</c>; GTK cannot
  /// toggle individual caption buttons, so the value is advisory there — the peer folds it into the
  /// window's type hint (both boxes off reads as a dialog) and the window manager decides.
  /// </summary>
  void SetMinimizeBox(bool visible);

  /// <summary>
  /// Whether the caption shows a maximize button. Win32 toggles <c>WS_MAXIMIZEBOX</c>; GTK treats
  /// it as advisory exactly like <see cref="SetMinimizeBox"/>.
  /// </summary>
  void SetMaximizeBox(bool visible);

  /// <summary>
  /// Clamps user resizing to the given limits; an empty size (or a zero component) means
  /// unconstrained on that axis. Win32 answers <c>WM_GETMINMAXINFO</c> with the values; GTK
  /// forwards them as geometry hints.
  /// </summary>
  void SetSizeLimits(Size minimum, Size maximum);

  /// <summary>
  /// Replaces the window's caption/taskbar icon from 32-bit ARGB pixels (row-major, length =
  /// width * height) — the same decoder-free pipeline as <see cref="INotifyIconPeer.SetIcon"/>.
  /// </summary>
  void SetIcon(int width, int height, ReadOnlySpan<int> argb);

  /// <summary>Keeps the window above all normal windows.</summary>
  void SetTopMost(bool topMost);

  /// <summary>
  /// Brings the window to the front and gives it the keyboard focus, as far as the platform lets an application
  /// take the focus — the seam behind <see cref="Form.Activate"/>. The default does nothing.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void Activate() { }
#else
  void Activate();
#endif

  /// <summary>
  /// Makes this window owned by <paramref name="owner"/> (or by nothing): an owned window stays above
  /// its owner and is minimized with it. A no-op on a backend without window ownership.
  /// </summary>
  /// <param name="owner">The owning window, or <see langword="null"/> to clear the ownership.</param>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void SetOwner(IWindowPeer? owner) { }
#else
  void SetOwner(IWindowPeer? owner);
#endif

  /// <summary>
  /// Whether closing this window should quit the application's message loop. The main window (and a
  /// modal dialog's nested loop) leaves this <see langword="true"/>; a secondary top-level such as a
  /// floating docking pane sets it <see langword="false"/> so the user can close it without ending
  /// the program. Defaults to <see langword="true"/> so existing single-window apps are unaffected.
  /// </summary>
  void SetQuitsOnClose(bool quits);

  /// <summary>
  /// Sets the window's overall opacity, 0 (invisible) … 1 (opaque). Win32 uses a layered window
  /// (<c>WS_EX_LAYERED</c> + <c>SetLayeredWindowAttributes</c>); GTK uses
  /// <c>gtk_widget_set_opacity</c>, which needs a compositing window manager to show through.
  /// </summary>
  void SetOpacity(double opacity);

  /// <summary>
  /// Paints <paramref name="image"/> over the window's background colour behind every child, laid out by
  /// <paramref name="layout"/> through the core's shared layout (so a form places it exactly as a panel
  /// does); <see langword="null"/> removes it. Win32 paints it in <c>WM_ERASEBKGND</c>, GTK in the
  /// client layout's <c>draw</c> handler before the children, Cocoa in the content view's
  /// <c>drawRect:</c>. The image is one this backend created.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void SetBackgroundImage(IImage? image, ImageLayout layout) { }
#else
  void SetBackgroundImage(IImage? image, ImageLayout layout);
#endif

  /// <summary>
  /// The client-area rectangle the background image is laid out over: the content of a form that scrolls, whose
  /// corner is negative once it has. An empty one, the initial state, is the client area itself, whatever its size.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void SetBackgroundImageArea(Rectangle area) { }
#else
  void SetBackgroundImageArea(Rectangle area);
#endif

  /// <summary>
  /// Raised before the window commits to closing — from <c>WM_CLOSE</c> on Win32, the
  /// <c>delete-event</c> signal on GTK, or a <see cref="Close"/> call. Setting
  /// <see cref="System.ComponentModel.CancelEventArgs.Cancel"/> vetoes the close and the window
  /// stays open; otherwise the close proceeds and <see cref="Closed"/> follows. The seam behind
  /// <see cref="Form.FormClosing"/>. A backend that knows who asked passes a
  /// <see cref="WindowCloseRequestedEventArgs"/>; plain arguments mean the user.
  /// </summary>
  event EventHandler<System.ComponentModel.CancelEventArgs>? CloseRequested;

  /// <summary>Raised when the user closes the window (native close button, Alt+F4, ⌘Q …).</summary>
  event EventHandler? Closed;

  /// <summary>
  /// Raised when the native window is moved or resized (by the user or the window manager),
  /// carrying the new bounds in this platform's window coordinates. The core adopts them without
  /// echoing a <see cref="IControlPeer.SetBounds"/> back.
  /// </summary>
  event EventHandler<Rectangle>? BoundsChangedByUser;

  /// <summary>
  /// Raised when the native window is minimized, maximized or restored — from <c>WM_SIZE</c>'s
  /// state word on Win32, from the <c>window-state-event</c> signal on GTK.
  /// </summary>
  event EventHandler<FormWindowState>? WindowStateChanged;

  /// <summary>
  /// Raised when the user starts moving or resizing the window by its frame — <c>WM_ENTERSIZEMOVE</c>
  /// on Win32, the first <c>configure-event</c> change with the pointer button held on GTK, <c>windowWillMove:</c>
  /// or <c>windowWillStartLiveResize:</c> with the button held on macOS. The seam behind <see cref="Form.ResizeBegin"/>. A backend whose window manager does not
  /// report the start of the gesture keeps the default, which never raises it.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  event EventHandler? MoveSizeStarted { add { } remove { } }
#else
  event EventHandler? MoveSizeStarted;
#endif

  /// <summary>
  /// Raised when the user releases the window after moving or resizing it — <c>WM_EXITSIZEMOVE</c> on
  /// Win32, the pointer button found released on GTK, the left mouse-up or <c>windowDidEndLiveResize:</c> on
  /// macOS. The seam behind <see cref="Form.ResizeEnd"/>.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  event EventHandler? MoveSizeEnded { add { } remove { } }
#else
  event EventHandler? MoveSizeEnded;
#endif

  /// <summary>
  /// Raised for a turn of the wheel over the window that no child took: over its own client area or over a platform
  /// widget that leaves the wheel to its parent. In client coordinates, 120 a notch, positive away from the user.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  event EventHandler<MouseEventArgs>? MouseWheel { add { } remove { } }
#else
  event EventHandler<MouseEventArgs>? MouseWheel;
#endif

  /// <summary>
  /// Whether the caption carries the window menu and its buttons (<see cref="Form.ControlBox"/>). Win32 toggles
  /// <c>WS_SYSMENU</c>, which takes the close, minimize, maximize and help buttons with it; GTK sets
  /// <c>gtk_window_set_deletable</c>, and macOS drops the closable, miniaturizable and resizable caption buttons.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void SetControlBox(bool visible) { }
#else
  void SetControlBox(bool visible);
#endif

  /// <summary>
  /// Whether the caption shows a help button (<see cref="Form.HelpButton"/>); the core only asks for it when the
  /// minimize and maximize boxes are both off, as Windows shows it only then. Win32 sets <c>WS_EX_CONTEXTHELP</c>
  /// and reports a click through <see cref="HelpButtonClicked"/>; a backend without the button keeps the default.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void SetHelpButton(bool visible) { }
#else
  void SetHelpButton(bool visible);
#endif

  /// <summary>
  /// Raised when the user clicks the caption's help button. Setting
  /// <see cref="System.ComponentModel.CancelEventArgs.Cancel"/> keeps the platform from entering its
  /// context-help mode. The seam behind <see cref="Form.HelpButtonClicked"/>.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  event EventHandler<System.ComponentModel.CancelEventArgs>? HelpButtonClicked { add { } remove { } }
#else
  event EventHandler<System.ComponentModel.CancelEventArgs>? HelpButtonClicked;
#endif

  /// <summary>Whether the caption shows the window's icon (<see cref="Form.ShowIcon"/>). The taskbar keeps it.</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void SetShowIcon(bool visible) { }
#else
  void SetShowIcon(bool visible);
#endif

  /// <summary>
  /// Whether the window has an entry of its own in the taskbar (<see cref="Form.ShowInTaskbar"/>): Win32 takes an
  /// unowned window's away through a hidden owner, GTK sets the skip-taskbar hint.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void SetShowInTaskbar(bool visible) { }
#else
  void SetShowInTaskbar(bool visible);
#endif

  /// <summary>Whether a size grip sits in the client area's lower-right corner (<see cref="Form.SizeGripStyle"/>, resolved by the core).</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void SetSizeGrip(bool visible) { }
#else
  void SetSizeGrip(bool visible);
#endif

  /// <summary>
  /// The colour that is drawn transparent, click-through included (<see cref="Form.TransparencyKey"/>), or
  /// <see cref="Color.Empty"/> for none. Win32 uses a layered window's colour key.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void SetTransparencyKey(Color key) { }
#else
  void SetTransparencyKey(Color key);
#endif

  /// <summary>What screen captures see of the window (<see cref="Form.FormScreenCaptureMode"/>).</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void SetScreenCaptureMode(ScreenCaptureMode mode) { }
#else
  void SetScreenCaptureMode(ScreenCaptureMode mode);
#endif

  /// <summary>The bounds a maximized window takes, in screen coordinates; empty for the working area (<see cref="Form.MaximizedBounds"/>).</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void SetMaximizedBounds(Rectangle bounds) { }
#else
  void SetMaximizedBounds(Rectangle bounds);
#endif

  /// <summary>
  /// The colours of the window frame and caption (<see cref="Form.FormBorderColor"/>,
  /// <see cref="Form.FormCaptionBackColor"/>, <see cref="Form.FormCaptionTextColor"/>);
  /// <see cref="Color.Empty"/> leaves a part to the platform. Win32 sets the DWM border, caption and text colour attributes.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void SetChromeColors(Color border, Color captionBack, Color captionText) { }
#else
  void SetChromeColors(Color border, Color captionBack, Color captionText);
#endif

  /// <summary>How the frame's corners are drawn (<see cref="Form.FormCornerPreference"/>). Win32 sets <c>DWMWA_WINDOW_CORNER_PREFERENCE</c>.</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void SetCornerPreference(FormCornerPreference preference) { }
#else
  void SetCornerPreference(FormCornerPreference preference);
#endif

  /// <summary>Raised when the window becomes the active (foreground, key) window. The seam behind <see cref="Form.Activated"/>.</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  event EventHandler? Activated { add { } remove { } }
#else
  event EventHandler? Activated;
#endif

  /// <summary>Raised when the window stops being the active window. The seam behind <see cref="Form.Deactivate"/>.</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  event EventHandler? Deactivated { add { } remove { } }
#else
  event EventHandler? Deactivated;
#endif

  /// <summary>
  /// Raised when the window moves to a display of another DPI, before the backend moves it to the suggested
  /// rectangle; cancelling keeps the window where it is. The seam behind <see cref="Form.DpiChanged"/>.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  event EventHandler<DpiChangedEventArgs>? DpiChanged { add { } remove { } }
#else
  event EventHandler<DpiChangedEventArgs>? DpiChanged;
#endif

  /// <summary>Raised when the user asks to switch the keyboard language while the window is active; cancelling refuses it.</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  event EventHandler<InputLanguageChangingEventArgs>? InputLanguageChanging { add { } remove { } }
#else
  event EventHandler<InputLanguageChangingEventArgs>? InputLanguageChanging;
#endif

  /// <summary>Raised after the window's keyboard language changed.</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  event EventHandler<InputLanguageChangedEventArgs>? InputLanguageChanged { add { } remove { } }
#else
  event EventHandler<InputLanguageChangedEventArgs>? InputLanguageChanged;
#endif

  /// <summary>
  /// Runs <paramref name="action"/> once, when the window has painted for the first time after <see cref="Show"/>
  /// (at once when it already has): Win32 paints synchronously as it shows, GTK after its first <c>draw</c>. The
  /// default runs it at once, for a backend that cannot tell. The seam behind <see cref="Form.Shown"/>.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void InvokeWhenPainted(Action action) => action();
#else
  void InvokeWhenPainted(Action action);
#endif

  /// <summary>
  /// The cues the window shows now: <see cref="UICues.ShowFocus"/> and <see cref="UICues.ShowKeyboard"/> —
  /// <c>WM_QUERYUISTATE</c> on Win32, <c>focus-visible</c> and <c>mnemonics-visible</c> on GTK. A platform
  /// that always shows both (macOS) keeps the default.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  UICues UICues => UICues.Shown;
#else
  UICues UICues { get; }
#endif

  /// <summary>
  /// Raised when the window starts or stops showing a cue (the first Alt or Tab shows them on Windows and
  /// GTK), with the cues shown now and the ones that changed — <c>WM_UPDATEUISTATE</c> on Win32, the
  /// property notifications on GTK. The seam behind <see cref="Control.ChangeUICues"/>.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  event EventHandler<UICuesEventArgs>? UICuesChanged { add { } remove { } }
#else
  event EventHandler<UICuesEventArgs>? UICuesChanged;
#endif
}

/// <summary>A push-button peer — the native side of a <see cref="Button"/>.</summary>
public interface IButtonPeer : IControlPeer {
  /// <summary>Raised when the button is activated (click, Space, Enter).</summary>
  event EventHandler? Clicked;

  /// <summary>Marks the button as its window's default so the platform paints the default emphasis
  /// (Win32 <c>BS_DEFPUSHBUTTON</c>, GTK <c>gtk_widget_grab_default</c>). Clearing it drops the mark.</summary>
  void SetDefault(bool isDefault);

  /// <summary>
  /// Shows <paramref name="image"/> on the button face, or clears it for <see langword="null"/>.
  /// Each backend maps the triple as honestly as its toolkit allows: GTK renders image and text side
  /// by side and honors <paramref name="relation"/> through the button's image position; Win32
  /// attaches the bitmap via <c>BM_SETIMAGE</c> and renders it alone (<c>BS_BITMAP</c>) while the
  /// caption is empty — image and text together need themed common controls, and neither backend
  /// renders <paramref name="imageAlign"/>, which is forwarded as advisory state.
  /// </summary>
  void SetImage(IImage? image, ContentAlignment imageAlign, TextImageRelation relation);
}

/// <summary>A static text peer — the native side of a <see cref="Label"/>.</summary>
public interface ILabelPeer : IControlPeer {
  /// <summary>Wrap a fixed-width caption at word boundaries when it exceeds its allocation.</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void SetWordWrap(bool wrap) { }
#else
  void SetWordWrap(bool wrap);
#endif

  /// <summary>
  /// Aligns the text within the label's bounds. Win32 static controls honor the horizontal component
  /// plus a coarse vertical centering only (<c>SS_CENTERIMAGE</c>); GTK maps to the label's
  /// x/y-alignment and honors all nine anchors.
  /// </summary>
  void SetTextAlign(ContentAlignment alignment);

  /// <summary>
  /// Draws (or removes) a single flat border around the label. Win32 applies the <c>WS_BORDER</c>
  /// style bit; GTK has no native frame on a label, so the value is not rendered there.
  /// </summary>
  void SetBorderStyle(BorderStyle borderStyle);

  /// <summary>
  /// Whether <c>&amp;</c> in the text marks the following character as a mnemonic and renders it
  /// underlined (<c>&amp;&amp;</c> escapes a literal ampersand).
  /// </summary>
  void SetUseMnemonic(bool useMnemonic);

  /// <summary>
  /// Whether a caption that does not fit ends in an ellipsis instead of being clipped: Win32
  /// <c>SS_ENDELLIPSIS</c>, GTK <c>PANGO_ELLIPSIZE_END</c>, Cocoa tail truncation. The default does
  /// nothing, for a platform whose label cannot.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void SetAutoEllipsis(bool autoEllipsis) { }
#else
  void SetAutoEllipsis(bool autoEllipsis);
#endif

  /// <summary>
  /// Shows <paramref name="image"/> in the label, or clears it for <see langword="null"/>. No
  /// toolkit renders image and text in one static widget, so backends render the image natively only
  /// while the caption is empty (Win32 <c>SS_BITMAP</c> static, GTK swaps in a <c>GtkImage</c>); a
  /// captioned label keeps its text and the image stays pending. <paramref name="imageAlign"/> is
  /// forwarded as advisory state — the native image-only renderings ignore it.
  /// </summary>
  void SetImage(IImage? image, ContentAlignment imageAlign);
}

/// <summary>
/// A text-input peer — the native side of a <see cref="TextBox"/>. Beyond the base state it carries
/// the edit-specific settings (multiline, placeholder, password masking, read-only, max length,
/// selection) and reports the live text and selection back from the widget.
/// </summary>
/// <remarks>
/// <see cref="SetMultiline"/> may recreate the native widget — some toolkits use different widgets
/// (or creation-time style bits) for single-line and multiline editing. So may
/// <see cref="SetPasswordChar"/>, for the same reason: AppKit masks with a different class rather than
/// with a property. Peers buffer their state, so tearing the widget down and re-flushing the buffer
/// into a fresh one is legal and invisible to the core.
/// </remarks>
public interface ITextBoxPeer : IControlPeer {
  /// <summary>Switches between a single-line entry and a multiline editor (may recreate the widget).</summary>
  void SetMultiline(bool multiline);

  /// <summary>Sets the greyed hint shown while the box is empty (single-line only on most platforms).</summary>
  void SetPlaceholder(string placeholder);

  /// <summary>Masks the displayed text with the given character; <c>'\0'</c> turns masking off.</summary>
  void SetPasswordChar(char passwordChar);

  /// <summary>Makes the text selectable and copyable but not editable.</summary>
  void SetReadOnly(bool readOnly);

  /// <summary>Caps the number of characters the user can type; 0 means unlimited.</summary>
  void SetMaxLength(int maxLength);

  /// <summary>Shows or hides the widget's own border/frame. A composite that frames a hosted editor
  /// itself (a search field, a spinner) turns it off so the editor blends into the drawn shell instead
  /// of nesting a second border inside it.</summary>
  void SetHasFrame(bool hasFrame);

  /// <summary>Aligns the text within the box. Only the column of <paramref name="alignment"/> counts —
  /// left, centre or right; the core never sends a left alignment to a fresh widget, which starts
  /// that way.</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void SetTextAlign(ContentAlignment alignment) { }
#else
  void SetTextAlign(ContentAlignment alignment);
#endif

  /// <summary>Wraps a multiline box's long lines at its right edge, or lets them scroll sideways. The core
  /// only sends <see langword="false"/> to a fresh widget, which starts wrapping.</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void SetWordWrap(bool wordWrap) { }
#else
  void SetWordWrap(bool wordWrap);
#endif

  /// <summary>
  /// Shows a multiline box's scroll bars: <paramref name="forced"/> keeps a bar on screen at all times (a
  /// <see cref="TextBox"/>'s, as the Win32 <c>EDIT</c> draws them), otherwise a bar appears only while the text
  /// overflows that way (a <see cref="RichTextBox"/>'s). A box without a bar still scrolls with the caret.
  /// Sent once on realization and on every change.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void SetScrollBars(ScrollBars scrollBars, bool forced) { }
#else
  void SetScrollBars(ScrollBars scrollBars, bool forced);
#endif

  /// <summary>Whether the selection disappears while the widget does not have the focus. The core only sends
  /// <see langword="false"/> to a fresh widget, which starts hiding it.</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void SetHideSelection(bool hideSelection) { }
#else
  void SetHideSelection(bool hideSelection);
#endif

  /// <summary>Whether the editor's own context menu (cut, copy, paste …) opens. The core swallows the editing
  /// shortcuts itself; it only sends <see langword="false"/> to a fresh widget.</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void SetShortcutsEnabled(bool enabled) { }
#else
  void SetShortcutsEnabled(bool enabled);
#endif

  /// <summary>Selects <paramref name="length"/> characters starting at <paramref name="start"/> (length 0 places the caret).</summary>
  void SetSelection(int start, int length);

  /// <summary>
  /// Replaces the selection with <paramref name="text"/> (an empty string deletes it) through the widget's own
  /// editing, so its undo buffer records the change and a rich editor keeps the formatting around it — the Win32
  /// <c>EM_REPLACESEL</c>. The widget reports the result through <see cref="TextChangedByUser"/> once. The core has
  /// already applied casing, length limit and line breaks to <paramref name="text"/>. Returns <see langword="false"/>
  /// when the widget has no such edit; the core then replaces the whole text itself.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  bool ReplaceSelection(string text) => false;
#else
  bool ReplaceSelection(string text);
#endif

  /// <summary>Whether the widget keeps an undo buffer of its own (a Win32 <c>EDIT</c> or rich edit). Without one
  /// the core keeps a single-level buffer, and <see cref="CanUndo"/>, <see cref="Undo"/> and
  /// <see cref="ClearUndo"/> are never called.</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  bool HasUndo => false;
#else
  bool HasUndo { get; }
#endif

  /// <summary>Whether the widget's undo buffer holds an edit to take back — <c>EM_CANUNDO</c>.</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  bool CanUndo => false;
#else
  bool CanUndo { get; }
#endif

  /// <summary>Takes back the last edit in the widget's undo buffer — <c>EM_UNDO</c>; the widget reports the
  /// restored text through <see cref="TextChangedByUser"/>.</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void Undo() { }
#else
  void Undo();
#endif

  /// <summary>Empties the widget's undo buffer — <c>EM_EMPTYUNDOBUFFER</c>.</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void ClearUndo() { }
#else
  void ClearUndo();
#endif

  /// <summary>Scrolls the caret into view — <c>EM_SCROLLCARET</c>. A single-line widget that always keeps the
  /// caret visible needs no implementation.</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void ScrollToCaret() { }
#else
  void ScrollToCaret();
#endif

  /// <summary>
  /// The line the character at <paramref name="index"/> (clamped to the text) is on, counting from 0. A platform that
  /// wraps lines counts the lines as displayed (Win32 <c>EM_LINEFROMCHAR</c>); the default counts the line breaks
  /// of <see cref="GetText"/>.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  int GetLineFromCharIndex(int index) => Text.TextLines.LineOf(this.GetText(), index);
#else
  int GetLineFromCharIndex(int index);
#endif

  /// <summary>
  /// The index of the first character of line <paramref name="line"/> (not negative), counted as
  /// <see cref="GetLineFromCharIndex"/> counts, or -1 past the last line (Win32 <c>EM_LINEINDEX</c>).
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  int GetFirstCharIndexFromLine(int line) => Text.TextLines.FirstCharOf(this.GetText(), line);
#else
  int GetFirstCharIndexFromLine(int line);
#endif

  /// <summary>
  /// Where the character at <paramref name="index"/> is drawn: the top-left of its cell in pixels from the widget's
  /// top-left, or <see langword="null"/> when the peer cannot say and the core measures the text itself.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  System.Drawing.Point? GetPositionFromCharIndex(int index) => null;
#else
  System.Drawing.Point? GetPositionFromCharIndex(int index);
#endif

  /// <summary>
  /// The index of the character nearest <paramref name="point"/> (pixels from the widget's top-left), counting a point
  /// past a character's middle as the next index, as a caret would land; from 0 to the text length, or -1 when the
  /// peer cannot say and the core measures the text itself.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  int GetCharIndexFromPosition(System.Drawing.Point point) => -1;
#else
  int GetCharIndexFromPosition(System.Drawing.Point point);
#endif

  /// <summary>
  /// Returns the current selection as a start/length pair (length 0 = a bare caret).
  /// </summary>
  /// <remarks>
  /// While <see cref="TextChangedByUser"/> is being raised the start reports where the reported
  /// edit <em>began</em> — the caret as it stood before the widget applied the change. That is the
  /// only reading that identifies the edit: the text alone is ambiguous whenever the typed
  /// character matches the ones around it. Platforms whose change notification arrives after the
  /// widget has already advanced its caret compensate in the peer, so the core sees one convention.
  /// </remarks>
  (int Start, int Length) GetSelection();

  /// <summary>Returns the live text held by the widget, including edits the user has made.</summary>
  string GetText();

  /// <summary>Raised whenever the widget's text changes, including edits typed by the user.</summary>
  event EventHandler? TextChangedByUser;

  /// <summary>
  /// Raised for a key pressed inside the widget, <em>before</em> the native editor acts on it. A
  /// handler that sets <see cref="KeyEventArgs.Handled"/> consumes the key, so the editor never
  /// sees it; anything left unhandled runs the platform's own editing behavior unchanged.
  /// </summary>
  /// <remarks>
  /// This is the seam every composite that hosts a native editor needs: the editor keeps owning
  /// caret, selection, clipboard and IME, while the owning control still gets first refusal on the
  /// keys that belong to it — Enter to commit a search or a grid cell, Escape to revert an edit,
  /// the arrows to step a spinner. Without it those keys vanish into the widget, because focus
  /// lives in the editor and never reaches the composite's own surface.
  /// </remarks>
  event EventHandler<KeyEventArgs>? KeyDown;

  /// <summary>
  /// Raised for every character the user types into the widget, <em>before</em> the widget inserts
  /// it: once per character of an input method's committed text, and for the control characters a
  /// Windows edit receives as <c>WM_CHAR</c> (Enter <c>'\r'</c>, Backspace <c>'\b'</c>, Escape,
  /// Ctrl+letter). A handler that sets <see cref="KeyPressEventArgs.Handled"/> keeps the character
  /// out of the widget; one that assigns <see cref="KeyPressEventArgs.KeyChar"/> has the new character
  /// inserted in its place. A paste, a drop and the core's own writes raise nothing, as in WinForms.
  /// It follows <see cref="KeyDown"/> and precedes <see cref="KeyUp"/> of the key that typed it.
  /// A backend that cannot observe typing leaves this empty.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  event EventHandler<KeyPressEventArgs>? KeyPress {
    add { }
    remove { }
  }
#else
  event EventHandler<KeyPressEventArgs>? KeyPress;
#endif

  /// <summary>
  /// Drops the character of the key <see cref="KeyDown"/> just reported, which the core took for itself (the
  /// form's dialog keys, a shortcut it turned off, the completion list's keys): as in WinForms, a key the
  /// preprocessing consumed types nothing and raises no <see cref="KeyPress"/>. Only a platform that has queued
  /// the character before the key reached the core (Win32's <c>WM_CHAR</c>) has anything to drop; a handled key
  /// on the others never types.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void DiscardTypedCharacter() { }
#else
  void DiscardTypedCharacter();
#endif

  /// <summary>
  /// Raised for a key released inside the widget. A backend that cannot observe it leaves this empty.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  event EventHandler<KeyEventArgs>? KeyUp {
    add { }
    remove { }
  }
#else
  event EventHandler<KeyEventArgs>? KeyUp;
#endif
}

/// <summary>
/// A rich-text-editor peer — the native side of a <see cref="RichTextBox"/> (a Win32
/// <c>RICHEDIT50W</c>, a <c>GtkTextView</c> with text tags). On top of the plain text-box surface it
/// applies character and paragraph formatting to the widget's <em>current selection</em> and moves
/// whole documents in and out as RTF.
/// </summary>
/// <remarks>
/// The selection-formatting calls are commands, not state: they act on whatever the widget has
/// selected at the moment of the call and are not buffered — the owning control only issues them
/// once realized. RTF travels through the core's <see cref="Text.RtfSerializer"/> subset where the
/// platform has no native RTF engine.
/// </remarks>
public interface IRichTextBoxPeer : ITextBoxPeer {
  /// <summary>Turns the given style flags (bold/italic/underline/strikeout) on or off over the current selection.</summary>
  void SetSelectionStyle(FontStyle style, bool enabled);

  /// <summary>Sets the text color of the current selection; <see cref="Color.Empty"/> restores the default.</summary>
  void SetSelectionColor(Color color);

  /// <summary>Sets the font size, in points, of the current selection.</summary>
  void SetSelectionFontSize(float sizeInPoints);

  /// <summary>
  /// Aligns the paragraphs the current selection touches. Only the horizontal component
  /// (left/center/right) is meaningful; the vertical component is ignored.
  /// </summary>
  void SetSelectionAlignment(ContentAlignment alignment);

  /// <summary>Turns bullet-list rendering on or off for the paragraphs the current selection touches.</summary>
  void SetSelectionBullet(bool bullet);

  /// <summary>Whether URLs in the text are detected, rendered as links and reported via <see cref="LinkClicked"/>.</summary>
  void SetDetectUrls(bool detectUrls);

  /// <summary>Scales the rendered text by the given factor (1.0 = normal size) without touching the document.</summary>
  void SetZoom(float factor);

  /// <summary>Returns the whole document as RTF (the core subset, or the platform's native writer where one exists).</summary>
  string GetRtf();

  /// <summary>Replaces the whole document from RTF; the resulting plain text is reported through
  /// <see cref="ITextBoxPeer.TextChangedByUser"/> like any other widget-side change.</summary>
  void SetRtf(string rtf);

  /// <summary>Raised when the user activates a detected link, with the link's text (the URL) and where it is in the text.</summary>
  event EventHandler<LinkClickedEventArgs>? LinkClicked;

  /// <summary>
  /// Returns the current selection as an RTF document — an empty one when nothing is selected. The default slices the
  /// core subset out of <see cref="GetRtf"/>, for a peer whose offsets are those of its RTF document's plain text;
  /// a platform with a native RTF writer writes the selection itself (Win32 <c>SFF_SELECTION</c>).
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  string GetSelectedRtf() {
    var (start, length) = this.GetSelection();
    return Text.RtfSerializer.Slice(this.GetRtf(), start, length);
  }
#else
  string GetSelectedRtf();
#endif

  /// <summary>
  /// Replaces the current selection with <paramref name="rtf"/>, an RTF document or, where it does not open like one,
  /// plain text, and leaves the caret after what was inserted. The default splices the parsed fragment into
  /// <see cref="GetRtf"/> and sets the result through <see cref="SetRtf"/>; a platform with a native RTF reader pastes
  /// it over the selection itself. The core reads the resulting text back afterwards, so a peer need not report it.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void SetSelectedRtf(string rtf) {
    var (start, length) = this.GetSelection();
    this.SetRtf(Text.RtfSerializer.Splice(this.GetRtf(), start, length, rtf, out var inserted));
    this.SetSelection(start + inserted, 0);
  }
#else
  void SetSelectedRtf(string rtf);
#endif

  /// <summary>
  /// The indents, in pixels, of the paragraph the selection starts in: the first line's distance from the left edge,
  /// how much further the other lines start, and the distance from the right edge. The default reads them from
  /// <see cref="GetRtf"/>; a platform with paragraph formats of its own answers from those.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  (int Indent, int Hanging, int Right) GetSelectionIndents() => Text.RtfSerializer.IndentsAt(this.GetRtf(), this.GetSelection().Start);
#else
  (int Indent, int Hanging, int Right) GetSelectionIndents();
#endif

  /// <summary>
  /// Sets the indents, in pixels, of every paragraph the selection touches; a <see langword="null"/> one stays as each
  /// paragraph has it. The default rewrites the document through <see cref="GetRtf"/> and <see cref="SetRtf"/> and keeps
  /// the selection.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void SetSelectionIndents(int? indent, int? hanging, int? right) {
    var (start, length) = this.GetSelection();
    this.SetRtf(Text.RtfSerializer.WithIndents(this.GetRtf(), start, length, indent, hanging, right));
    this.SetSelection(start, length);
  }
#else
  void SetSelectionIndents(int? indent, int? hanging, int? right);
#endif

  /// <summary>
  /// The tab stops, in pixels, of the paragraph the selection starts in. The default reads them from
  /// <see cref="GetRtf"/>; a platform with paragraph formats of its own answers from those.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  int[] GetSelectionTabs() => Text.RtfSerializer.TabsAt(this.GetRtf(), this.GetSelection().Start);
#else
  int[] GetSelectionTabs();
#endif

  /// <summary>
  /// Sets the tab stops, in pixels and ascending, of every paragraph the selection touches; an empty array clears them.
  /// The default rewrites the document through <see cref="GetRtf"/> and <see cref="SetRtf"/> and keeps the selection.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void SetSelectionTabs(int[] tabs) {
    var (start, length) = this.GetSelection();
    this.SetRtf(Text.RtfSerializer.WithTabs(this.GetRtf(), start, length, tabs));
    this.SetSelection(start, length);
  }
#else
  void SetSelectionTabs(int[] tabs);
#endif

  /// <summary>
  /// The character format the selection shares (<see cref="Text.RichCharFormat.Of"/>): an empty selection reads the
  /// character before the caret. The default reads it from <see cref="GetRtf"/>; a platform with character formats of
  /// its own answers from those.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  Text.RichCharFormat GetSelectionCharFormat() {
    var (start, length) = this.GetSelection();
    return Text.RtfSerializer.CharFormatOf(this.GetRtf(), start, length);
  }
#else
  Text.RichCharFormat GetSelectionCharFormat();
#endif

  /// <summary>Sets the font family, size in points and style flags of the selection. The default rewrites the document
  /// through <see cref="GetRtf"/> and <see cref="SetRtf"/> and keeps the selection, so it formats nothing while the
  /// selection is empty.</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void SetSelectionFont(string family, float sizeInPoints, FontStyle style)
    => this.FormatSelection(run => new(run.Text, style, run.Color, sizeInPoints, family, run.BackColor, run.Offset));
#else
  void SetSelectionFont(string family, float sizeInPoints, FontStyle style);
#endif

  /// <summary>Highlights the selection in <paramref name="color"/>; <see cref="Color.Empty"/> removes the highlight. The
  /// default rewrites the document like <see cref="SetSelectionFont"/>.</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void SetSelectionBackColor(Color color)
    => this.FormatSelection(run => new(run.Text, run.Style, run.Color, run.FontSize, run.FontFamily, color, run.Offset));
#else
  void SetSelectionBackColor(Color color);
#endif

  /// <summary>Raises the selection <paramref name="pixels"/> above the baseline, or lowers it when negative. The default
  /// rewrites the document like <see cref="SetSelectionFont"/>.</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void SetSelectionCharOffset(int pixels)
    => this.FormatSelection(run => new(run.Text, run.Style, run.Color, run.FontSize, run.FontFamily, run.BackColor, pixels));
#else
  void SetSelectionCharOffset(int pixels);
#endif

#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  /// <summary>Reformats the runs of the selection through the core RTF subset, keeping the selection.</summary>
  private void FormatSelection(Func<Text.RichTextRun, Text.RichTextRun> format) {
    var (start, length) = this.GetSelection();
    if (length == 0)
      return;

    this.SetRtf(Text.RtfSerializer.WithCharFormat(this.GetRtf(), start, length, format));
    this.SetSelection(start, length);
  }
#endif

  /// <summary>Selects whole words while the user drags a selection, as the Win32 rich edit's
  /// <c>ECO_AUTOWORDSELECTION</c> does. The core only sends <see langword="true"/> to a fresh widget.</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void SetAutoWordSelection(bool enabled) { }
#else
  void SetAutoWordSelection(bool enabled);
#endif

  /// <summary>The gap, in pixels, between a bullet and the text of its paragraph; 0 is the platform's default.</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void SetBulletIndent(int pixels) { }
#else
  void SetBulletIndent(int pixels);
#endif

  /// <summary>Sets the Rich Edit language options (<c>IMF_*</c> flags); a widget without them ignores the call. The core
  /// sends them on realization.</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void SetLanguageOptions(int options) { }
#else
  void SetLanguageOptions(int options);
#endif

  /// <summary>The language options the widget holds, or <see langword="null"/> when it has none and the core's value stands.</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  int? GetLanguageOptions() => null;
#else
  int? GetLanguageOptions();
#endif

  /// <summary>Whether the widget's own history (see <see cref="ITextBoxPeer.HasUndo"/>) holds an undone edit to redo.</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  bool CanRedo => false;
#else
  bool CanRedo { get; }
#endif

  /// <summary>Redoes the last undone edit in the widget's own history.</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void Redo() { }
#else
  void Redo();
#endif

  /// <summary>What the edit the widget's undo would take back was, as a Rich Edit <c>UNDONAMEID</c> (0 unknown,
  /// 1 typing, 2 delete, 3 drag and drop, 4 cut, 5 paste).</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  int UndoActionId => 0;
#else
  int UndoActionId { get; }
#endif

  /// <summary>What the edit the widget's redo would repeat was, as a Rich Edit <c>UNDONAMEID</c>.</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  int RedoActionId => 0;
#else
  int RedoActionId { get; }
#endif

  /// <summary>Whether text (and, where the platform has them, objects) can be dragged within, into and out of
  /// the editor. The core always sends it on realization.</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void SetEnableAutoDragDrop(bool enabled) { }
#else
  void SetEnableAutoDragDrop(bool enabled);
#endif

  /// <summary>Wraps lines at <paramref name="pixels"/> from the left edge instead of at the right edge; 0 wraps at the edge.</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void SetRightMargin(int pixels) { }
#else
  void SetRightMargin(int pixels);
#endif

  /// <summary>Shows a strip along the left edge where a click selects the line, as the Win32 rich edit's
  /// <c>ES_SELECTIONBAR</c> does. The core only sends <see langword="true"/> to a fresh widget.</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void SetShowSelectionMargin(bool show) { }
#else
  void SetShowSelectionMargin(bool show);
#endif

  /// <summary>
  /// Marks the current selection as protected, or not: the widget refuses any edit that would change protected
  /// text and raises <see cref="Protected"/> instead. A command on the selection, like the other formatting calls.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void SetSelectionProtected(bool protect) { }
#else
  void SetSelectionProtected(bool protect);
#endif

  /// <summary>Raised when the user tried to change protected text; the edit did not happen.</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  event EventHandler? Protected { add { } remove { } }
#else
  event EventHandler? Protected;
#endif

  /// <summary>Raised when the selection or the caret moved, by the user or by the program.</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  event EventHandler? SelectionChanged { add { } remove { } }
#else
  event EventHandler? SelectionChanged;
#endif

  /// <summary>Raised when the user scrolled the view sideways.</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  event EventHandler? HScroll { add { } remove { } }
#else
  event EventHandler? HScroll;
#endif

  /// <summary>Raised when the user scrolled the view up or down.</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  event EventHandler? VScroll { add { } remove { } }
#else
  event EventHandler? VScroll;
#endif

  /// <summary>Raised when the size the document needs changed; the argument is that size as a rectangle at the
  /// view's origin, the width the box's own and the height what the text takes.</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  event EventHandler<Rectangle>? ContentsResized { add { } remove { } }
#else
  event EventHandler<Rectangle>? ContentsResized;
#endif
}

/// <summary>
/// A system tray/status-area icon — the native side of a <see cref="NotifyIcon"/>. The icon pixels
/// arrive as raw 32-bit ARGB so the peer can build whatever handle its shell wants (an
/// <c>HICON</c> on Windows); state setters are buffer-friendly and may arrive before the icon is
/// shown for the first time.
/// </summary>
public interface INotifyIconPeer : IDisposable {
  /// <summary>Replaces the icon from 32-bit ARGB pixels (row-major, length = width * height).</summary>
  void SetIcon(int width, int height, ReadOnlySpan<int> argb);

  /// <summary>Sets the hover text the shell shows next to the icon.</summary>
  void SetToolTip(string text);

  /// <summary>Adds the icon to or removes it from the tray.</summary>
  void SetVisible(bool visible);

  /// <summary>Raised when the user clicks the icon with the primary button.</summary>
  event EventHandler? Click;

  /// <summary>Raised when the user double-clicks the icon with the primary button.</summary>
  event EventHandler? DoubleClick;

  /// <summary>Raised when a mouse button goes down on the icon; the position is the pointer's, in screen
  /// coordinates. A shell that does not report presses raises nothing.</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  event EventHandler<MouseEventArgs>? MouseDown { add { } remove { } }
#else
  event EventHandler<MouseEventArgs>? MouseDown;
#endif

  /// <summary>Raised when the pointer moves over the icon; the position is in screen coordinates. A shell
  /// that does not report movement raises nothing.</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  event EventHandler<MouseEventArgs>? MouseMove { add { } remove { } }
#else
  event EventHandler<MouseEventArgs>? MouseMove;
#endif

  /// <summary>Raised when a mouse button is released over the icon; the position is in screen coordinates.</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  event EventHandler<MouseEventArgs>? MouseUp { add { } remove { } }
#else
  event EventHandler<MouseEventArgs>? MouseUp;
#endif

  /// <summary>
  /// Shows a notification for the icon: a tray balloon where the shell has them, a desktop notification
  /// otherwise. <paramref name="timeout"/> is a hint in milliseconds that shells may ignore. A shell that
  /// can show none ignores the call.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void ShowBalloonTip(string title, string text, ToolTipIcon icon, int timeout) { }
#else
  void ShowBalloonTip(string title, string text, ToolTipIcon icon, int timeout);
#endif

  /// <summary>Raised when the notification <see cref="ShowBalloonTip"/> asked for is on screen.</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  event EventHandler? BalloonTipShown { add { } remove { } }
#else
  event EventHandler? BalloonTipShown;
#endif

  /// <summary>Raised when the user clicks the notification.</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  event EventHandler? BalloonTipClicked { add { } remove { } }
#else
  event EventHandler? BalloonTipClicked;
#endif

  /// <summary>Raised when the notification goes away without a click: timed out, closed or replaced.</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  event EventHandler? BalloonTipClosed { add { } remove { } }
#else
  event EventHandler? BalloonTipClosed;
#endif
}

/// <summary>
/// A recurring UI-thread timer source — the native side of a <see cref="Timer"/>. Ticks are delivered
/// by the platform message loop, so they always arrive on the thread that pumps it. Starting a peer
/// that is already running restarts it with the new interval.
/// </summary>
public interface ITimerPeer : IDisposable {
  /// <summary>Begins (or restarts) periodic ticking every <paramref name="intervalMs"/> milliseconds.</summary>
  void Start(int intervalMs);

  /// <summary>Stops ticking. The peer stays usable and can be started again.</summary>
  void Stop();

  /// <summary>Raised on the UI thread once per elapsed interval.</summary>
  event EventHandler? Tick;
}

/// <summary>
/// A native two-state check box (Win32 <c>BUTTON</c> with <c>BS_AUTOCHECKBOX</c>, GTK
/// <c>GtkCheckButton</c>). Created only when a <see cref="CheckBox"/> is promoted to a real widget —
/// see PRD §12; a backend without one declines and the control stays owner-drawn.
/// </summary>
public interface ICheckBoxPeer : IControlPeer {
  /// <summary>Raised when the user toggles the box. Programmatic <see cref="SetChecked"/> must not
  /// raise it — the core owns that decision so both render paths behave identically.</summary>
  event EventHandler? CheckedChanged;

  /// <summary>Pushes the checked state into the widget without raising <see cref="CheckedChanged"/>.</summary>
  void SetChecked(bool value);

  /// <summary>The widget's current state, read when it reports a change so the core mirrors what the
  /// platform actually did rather than inferring a flip.</summary>
  bool GetChecked();

  /// <summary>
  /// Tells the widget whether it must offer the third (indeterminate) state — Win32's
  /// <c>BS_AUTO3STATE</c>, GTK's <c>inconsistent</c> flag, AppKit's <c>allowsMixedState</c>.
  /// </summary>
  /// <remarks>
  /// Default-implemented as a no-op so a backend that has not been taught the third state still
  /// satisfies the contract; such a peer simply never reports <see cref="CheckState.Indeterminate"/>,
  /// and <see cref="CheckBox"/> keeps its own state authoritative either way.
  /// </remarks>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void SetThreeState(bool value) { }
#else
  void SetThreeState(bool value);
#endif

  /// <summary>Pushes the three-valued state into the widget without raising
  /// <see cref="CheckedChanged"/>; the two-valued <see cref="SetChecked"/> is the fallback.</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void SetCheckState(CheckState value) => this.SetChecked(value is not CheckState.Unchecked);
#else
  void SetCheckState(CheckState value);
#endif

  /// <summary>The widget's current three-valued state, read when it reports a change.</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  CheckState GetCheckState() => this.GetChecked() ? CheckState.Checked : CheckState.Unchecked;
#else
  CheckState GetCheckState();
#endif
}


/// <summary>
/// A native radio button (Win32 <c>BUTTON</c> with <c>BS_RADIOBUTTON</c>, GTK <c>GtkRadioButton</c>).
/// Created only when a <see cref="RadioButton"/> is promoted to a real widget — see PRD §12.
/// </summary>
/// <remarks>
/// The contract is the check box's, because the difference between the two is entirely how the platform
/// paints them: grouping stays in the core, which already unchecks the siblings sharing a parent. Both
/// platforms are therefore asked for a <em>non-automatic</em> radio, one that reports the click and
/// leaves the state to us — an automatic one would define its own group and fight the core over who owns
/// the selection. The keyboard is the core's for the same reason: the arrow keys walk the core's group
/// and Tab the core's order, so the widget offers its keys to the core first, as every widget does.
/// </remarks>
public interface IRadioButtonPeer : ICheckBoxPeer;


/// <summary>
/// A native scroll bar (Win32 <c>SCROLLBAR</c>, GTK <c>GtkScrollbar</c>). Created only when an
/// <see cref="HScrollBar"/> or <see cref="VScrollBar"/> is promoted to a real widget — see PRD §12.
/// </summary>
public interface IScrollBarPeer : IControlPeer {
  /// <summary>
  /// Raised when the user scrolls, carrying the gesture that did it — both platforms report one, and
  /// <see cref="ScrollBar.Scroll"/> passes it on. Programmatic <see cref="SetValue"/> must not raise it.
  /// </summary>
  event EventHandler<ScrollEventType>? Scrolled;

  /// <summary>
  /// Sets the scrollable range and the size of the visible window within it, which is what gives the
  /// thumb its proportional length. The reachable maximum is <c>maximum - largeChange + 1</c>, the
  /// Windows Forms convention.
  /// </summary>
  void SetRange(int minimum, int maximum, int largeChange, int smallChange);

  /// <summary>Pushes the position into the widget without raising <see cref="Scrolled"/>.</summary>
  void SetValue(int value);

  /// <summary>The widget's current position, read when it reports a change.</summary>
  int GetValue();
}


/// <summary>
/// A native caption frame (Win32 <c>BUTTON</c> with <c>BS_GROUPBOX</c>, GTK <c>GtkFrame</c>). Created only
/// when a <see cref="GroupBox"/> is promoted to a real widget — see PRD §12.
/// </summary>
/// <remarks>
/// A group box owns children, so the peer is an <see cref="IContainerPeer"/>. Both platforms build it the
/// same way: a plain container carrying the control's own coordinate system, with the real frame widget
/// behind everything else, filling it. Parenting the children <em>into</em> the frame instead would shift
/// them by whatever inset the platform reserves, so the same bounds would land in a different place on
/// each rendering path — and on Windows it would also strand the children's <c>WM_COMMAND</c>
/// notifications at a stock control that discards them.
/// </remarks>
public interface IGroupBoxPeer : IContainerPeer {
  /// <summary>Draws the frame's top line <paramref name="pixels"/> below the top of the control, for a frame without a caption
  /// that keeps the room of one. A platform whose empty frame does so by itself (Win32) needs nothing here.</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void SetFrameTop(int pixels) { }
#else
  void SetFrameTop(int pixels);
#endif

  /// <summary>Whether the widget draws frame and caption. One that cannot draw them in the application's theme answers
  /// <see langword="false"/> while there is one, and the control paints them on the peer's surface.</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  bool DrawsFrame => true;
#else
  bool DrawsFrame { get; }
#endif
}


/// <summary>
/// A native drop-down list (Win32 <c>COMBOBOX</c> with <c>CBS_DROPDOWNLIST</c>, GTK
/// <c>GtkComboBoxText</c>). Created only when a <see cref="ComboBox"/> is promoted to a real widget —
/// see PRD §12.
/// </summary>
public interface IComboBoxPeer : IControlPeer {
  /// <summary>Raised when the user picks an item. Programmatic changes must not raise it.</summary>
  event EventHandler? SelectionChanged;

  /// <summary>Raised when the widget's own list opens.</summary>
  event EventHandler? DropDownOpened;

  /// <summary>Raised when the widget's own list closes.</summary>
  event EventHandler? DropDownClosed;

  /// <summary>Replaces the whole item list, then restores the selection the core asks for.</summary>
  void SetItems(ReadOnlySpan<string> items, int selectedIndex);

  /// <summary>Pushes the selected index (-1 for none) without raising <see cref="SelectionChanged"/>.</summary>
  void SetSelectedIndex(int index);

  /// <summary>The widget's current selection, read when it reports a change.</summary>
  int GetSelectedIndex();

  /// <summary>
  /// Opens or closes the widget's own list, so <see cref="ComboBox.OpenDropDown"/> still works when the
  /// control has no popup of its own to show.
  /// </summary>
  void SetDroppedDown(bool droppedDown);
}


/// <summary>
/// A native list of strings (Win32 <c>LISTBOX</c>, GTK <c>GtkTreeView</c> in a scrolled window). Created
/// only when a <see cref="ListBox"/> is promoted to a real widget — see PRD §12.
/// </summary>
public interface IListBoxPeer : IControlPeer {
  /// <summary>Raised when the user changes the selection. Programmatic changes must not raise it.</summary>
  event EventHandler? SelectionChanged;

  /// <summary>Raised when the user activates an item (double-click or Enter).</summary>
  event EventHandler? ItemActivated;

  /// <summary>Replaces the whole item list, then restores the selection the core asks for.</summary>
  void SetItems(ReadOnlySpan<string> items, int selectedIndex);

  /// <summary>Pushes the selected index (-1 for none) without raising <see cref="SelectionChanged"/>.</summary>
  void SetSelectedIndex(int index);

  /// <summary>The widget's current selection, read when it reports a change.</summary>
  int GetSelectedIndex();

  /// <summary>Scrolls the given index into view.</summary>
  void ScrollIntoView(int index);

  /// <summary>
  /// The index of the first visible row, so <see cref="ListBox.TopIndex"/> reports the widget's own
  /// scroll position rather than the arithmetic of a painter that is not running.
  /// </summary>
  int GetTopIndex();

  /// <summary>Scrolls so the given index is the first visible row, as far as the rows reach.</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void SetTopIndex(int index) => this.ScrollIntoView(index);
#else
  void SetTopIndex(int index);
#endif

  /// <summary>The index of the row at the given client coordinates, or -1 for none.</summary>
  int IndexFromPoint(int x, int y);
}


/// <summary>
/// A native hyperlink (Win32 <c>SysLink</c>, GTK <c>GtkLinkButton</c>). Created only when a
/// <see cref="LinkLabel"/> is promoted to a real widget — see PRD §12.
/// </summary>
/// <remarks>
/// Both platforms own the visited state and the hand cursor, and both suppress their built-in "open the
/// URI" behaviour when the host handles the activation — which the core always does, because
/// <see cref="LinkLabel.LinkClicked"/> is the application's hook.
/// </remarks>
public interface ILinkLabelPeer : IControlPeer {
  /// <summary>Raised when the user activates the link by click or Enter.</summary>
  event EventHandler? LinkActivated;

  /// <summary>Marks the link visited, so the platform paints it in its visited colour.</summary>
  void SetVisited(bool visited);
}


/// <summary>
/// The optional capability of a native widget to mirror its own layout — the platform's right-to-left
/// layout (<c>WS_EX_LAYOUTRTL</c> on Win32, <c>gtk_widget_set_direction</c> on GTK,
/// <c>userInterfaceLayoutDirection</c> on Cocoa). A promoted control with <c>RightToLeftLayout</c>
/// (a progress bar filling from the right, a slider whose minimum is on the right) sets it; drawn
/// controls mirror through their paint surface instead and never ask a canvas for it.
/// </summary>
public interface IRightToLeftLayoutPeer {
  /// <summary>Mirrors the widget's layout (<see langword="true"/>) or restores left to right.</summary>
  void SetRightToLeftLayout(bool mirrored);
}

/// <summary>
/// A native progress indicator (Win32 <c>msctls_progress32</c>, GTK <c>GtkProgressBar</c>). Created only
/// when a <see cref="ProgressBar"/> is promoted to a real widget — see PRD §12.
/// </summary>
public interface IProgressBarPeer : IControlPeer {
  /// <summary>Sets the filled fraction, clamped to 0..1 by the caller.</summary>
  void SetFraction(double fraction);

  /// <summary>Switches the indicator between a determinate fill and an indeterminate marquee.</summary>
  void SetMarquee(bool marquee);

  /// <summary>Advances an indeterminate indicator by one animation step.</summary>
  void Pulse();
}


/// <summary>
/// A native slider (Win32 <c>msctls_trackbar32</c>, GTK <c>GtkScale</c>). Created only when a
/// <see cref="TrackBar"/> is promoted to a real widget — see PRD §12.
/// </summary>
public interface ITrackBarPeer : IControlPeer {
  /// <summary>Raised when the user moves the slider. Programmatic <see cref="SetValue"/> must not
  /// raise it — the core owns that decision so both render paths behave identically.</summary>
  event EventHandler? ValueChanged;

  /// <summary>Sets the range the slider spans.</summary>
  void SetRange(int minimum, int maximum);

  /// <summary>Pushes the position into the widget without raising <see cref="ValueChanged"/>.</summary>
  void SetValue(int value);

  /// <summary>The widget's current position, read when it reports a change.</summary>
  int GetValue();

  /// <summary>Sets the arrow-key and page step sizes.</summary>
  void SetSteps(int smallChange, int largeChange);
}


/// <summary>
/// The native side of a <see cref="WebView"/>: a child widget hosting the platform's browser engine
/// (WebView2 on Windows, WebKitGTK on GTK, WKWebView on macOS). Created only by a backend that has an engine — see
/// <see cref="IPlatformBackend.CreateWebView"/>.
/// </summary>
/// <remarks>
/// <para>
/// Engines start asynchronously (WebView2 builds its controller on a callback), so a peer buffers the
/// navigation it was asked for and applies it once the engine is ready, like any other buffered peer state.
/// </para>
/// <para>
/// A peer raises <see cref="Navigating"/> before every top-level navigation, its own and the page's
/// (a clicked link), and reads <see cref="System.ComponentModel.CancelEventArgs.Cancel"/> back; a navigation
/// cancelled that way reports nothing further — neither <see cref="Navigated"/> nor
/// <see cref="NavigationFailed"/>. When the engine turns out to be unusable after the peer was created
/// (a runtime that fails to start), the peer raises <see cref="NavigationFailed"/> once with
/// <see cref="WebViewError.EngineUnavailable"/> and stays inert; the control then replaces it with its placeholder.
/// </para>
/// </remarks>
public interface IWebViewPeer : IControlPeer {
  /// <summary>Raised before a top-level navigation starts; the peer cancels it when the handler sets Cancel.</summary>
  event EventHandler<WebViewNavigatingEventArgs>? Navigating;

  /// <summary>Raised when a top-level navigation completed successfully, with the address loaded.</summary>
  event EventHandler<WebViewNavigatedEventArgs>? Navigated;

  /// <summary>Raised when a top-level navigation failed, or the engine could not start.</summary>
  event EventHandler<WebViewNavigationFailedEventArgs>? NavigationFailed;

  /// <summary>Raised when the loaded document's title changed; read it from <see cref="DocumentTitle"/>.</summary>
  event EventHandler? DocumentTitleChanged;

  /// <summary>
  /// Raised when the page asks for a new window. The peer never opens one itself, whatever the handler sets;
  /// the core decides what happens to the address.
  /// </summary>
  event EventHandler<WebViewNewWindowEventArgs>? NewWindowRequested;

  /// <summary>Raised as a top-level load progresses: 0 as it starts, the maximum as it ends, and in between where the engine says.</summary>
  event EventHandler<WebViewProgressChangedEventArgs>? ProgressChanged;

  /// <summary>Raised before the engine starts a download; the peer refuses it when the handler sets Cancel.</summary>
  event EventHandler<WebViewDownloadStartingEventArgs>? DownloadStarting;

  /// <summary>
  /// Raised, on the UI thread, with every string a page posted to the host's message channel once
  /// <see cref="EnableMessages"/> opened it. The default never raises it, for an engine without a channel.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  event EventHandler<WebViewMessageReceivedEventArgs>? MessageReceived {
    add { }
    remove { }
  }
#else
  event EventHandler<WebViewMessageReceivedEventArgs>? MessageReceived;
#endif

  /// <summary>
  /// Opens the host's message channel to every later document and the current one: WebView2's
  /// <c>window.chrome.webview.postMessage</c>, WebKit's <c>window.webkit.messageHandlers.nativeForms.postMessage</c>.
  /// Called at most once per peer. The default does nothing, for an engine without a channel.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void EnableMessages() { }
#else
  void EnableMessages();
#endif

  /// <summary>The current document's title, or an empty string.</summary>
  string DocumentTitle { get; }

  /// <summary>Whether the engine's history has an entry behind the current one.</summary>
  bool CanGoBack { get; }

  /// <summary>Whether the engine's history has an entry ahead of the current one.</summary>
  bool CanGoForward { get; }

  /// <summary>Loads an absolute http, https or file address (validated by the core).</summary>
  void Navigate(string url);

  /// <summary>Loads a document from an HTML string.</summary>
  void NavigateToString(string html);

  /// <summary>
  /// Loads an absolute http, https or file address (validated by the core) with a request of the caller's: a POST
  /// of <paramref name="postData"/> when it is not <see langword="null"/>, else a GET, carrying
  /// <paramref name="headers"/> — <c>Name: value</c> lines separated by CR LF — when it is not
  /// <see langword="null"/>. The default loads the address as <see cref="Navigate(string)"/> does, for an engine that
  /// cannot shape the request.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void Navigate(string url, byte[]? postData, string? headers) => this.Navigate(url);
#else
  void Navigate(string url, byte[]? postData, string? headers);
#endif

  /// <summary>Moves one entry back in the history.</summary>
  void GoBack();

  /// <summary>Moves one entry forward in the history.</summary>
  void GoForward();

  /// <summary>Reloads the current document.</summary>
  void Reload();

  /// <summary>Stops the load in progress. The default does nothing.</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void Stop() { }
#else
  void Stop();
#endif

  /// <summary>
  /// Makes <paramref name="script"/> run at the start of every later top-level document, before the page's own
  /// scripts, replacing the one set before; <see langword="null"/> removes it. The core runs it in the current
  /// document itself. The default does nothing, for an engine without user scripts.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void SetDocumentScript(string? script) { }
#else
  void SetDocumentScript(string? script);
#endif

  /// <summary>
  /// Opens the engine's own print UI for the current document. The default does nothing, for an engine
  /// without one. Called only once a document has loaded.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void Print() { }
#else
  void Print();
#endif

  /// <summary>
  /// Runs <paramref name="script"/> in the current document and reports its completion value as JSON —
  /// <c>null</c> for <c>undefined</c> — or the failure: a script exception or an engine error as a
  /// <see cref="WebViewScriptException"/>. <paramref name="completed"/> is called exactly once, on any thread,
  /// unless the peer is disposed first; after <see cref="IDisposable.Dispose"/> it is never called. The
  /// default reports <see cref="NotSupportedException"/>, for an engine that cannot run scripts.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void ExecuteScript(string script, Action<string?, Exception?> completed)
      => completed(null, new NotSupportedException("This browser engine cannot run scripts."));
#else
  void ExecuteScript(string script, Action<string?, Exception?> completed);
#endif

  /// <summary>
  /// Scales the page's content by <paramref name="factor"/> (1 is the engine's own size at the display's
  /// DPI, which every engine applies by itself). The default does nothing.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  void SetZoomFactor(double factor) { }
#else
  void SetZoomFactor(double factor);
#endif
}
