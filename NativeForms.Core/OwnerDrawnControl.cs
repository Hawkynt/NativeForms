using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// Base class for controls the toolkit paints itself (everything the platform has no native widget
/// for, plus anything we want pixel-identical across platforms). It realizes onto a single
/// <see cref="ICanvasPeer"/> and turns that surface's paint and input events into the familiar
/// <see cref="OnPaint"/>/<see cref="OnMouseDown"/>/… overrides. A subclass draws through
/// <see cref="PaintEventArgs.Graphics"/> using <see cref="Theme"/> so it matches the host desktop.
/// </summary>
public abstract partial class OwnerDrawnControl : Control {
  /// <inheritdoc/>
  /// <remarks>Owner-drawn by definition, unless a subclass overrides this to report a promotion.</remarks>
  public override bool IsNativeWidget => false;

  private ICanvasPeer? _canvas;
  private IPlatformBackend? _themeSource;
  private Keys _handledChord;   // a handled Ctrl/Alt chord, whose character the next KeyPress drops

  /// <summary>The theme to paint with — the nearest <see cref="Control.ThemeOverride"/>, else
  /// <see cref="Application.Theme"/> when the application supplies one, else the backend's native theme;
  /// the fallback until the control is realized.</summary>
  protected internal ITheme Theme { get; private set; } = DefaultTheme.Instance;

  /// <summary>
  /// Has <see cref="Theme"/> name the theme in force while a face is painted onto a platform widget, and returns the one to
  /// put back: only a painted control follows the theme all the time, and what a widget measures must not change with a paint.
  /// </summary>
  private protected ITheme SwapTheme(ITheme? back = null) {
    var previous = this.Theme;
    if ((back ?? (this.Backend is { } backend ? this.ThemeFor(backend) : null)) is { } theme)
      this.Theme = theme;
    return previous;
  }

  /// <summary>Owner-drawn surfaces take no focus by default; interactive controls override.</summary>
  protected override bool Focusable => false;

  /// <summary>Whether a mouse-button press on this control is in flight. Set by the input pipeline
  /// before click-to-focus transfers focus and cleared on release, so focus-arrival handlers can
  /// distinguish a click from keyboard navigation.</summary>
  private protected bool IsMousePressInFlight { get; private set; }

  /// <summary>Ends the press an operating-system drag took over: the platform consumed its button
  /// release, so the canvas never reports one.</summary>
  internal void ForgetMousePress() => this.EndMousePress();

  /// <inheritdoc/>
  /// <remarks>An owner-drawn control holds the mouse from a button press on it until the release.</remarks>
  private protected override bool HasMouseCapture => this.IsMousePressInFlight;

  /// <inheritdoc/>
  /// <remarks>Ends the press in flight, which raises <see cref="Control.MouseCaptureChanged"/>, and lets the canvas
  /// give up the platform capture; the release that follows is no click.</remarks>
  private protected override void ReleaseMouseCapture() {
    if (!this.IsMousePressInFlight)
      return;

    this.EndMousePress();
    _canvas?.ReleaseCapture();
  }

  /// <summary>
  /// Ends the press in flight, if any, and raises <see cref="Control.MouseCaptureChanged"/>: the mouse the
  /// press captured is the control's no longer — released, taken by an operating-system drag, or taken
  /// away by the platform.
  /// </summary>
  private void EndMousePress() {
    if (!this.IsMousePressInFlight)
      return;

    this.IsMousePressInFlight = false;
    this.OnMouseCaptureChanged(EventArgs.Empty);
  }

  /// <summary>Requests a full repaint of the canvas surface, which erases what <see cref="Control.CreateGraphics"/> drew on it.</summary>
  public override void Invalidate() {
    ControlGraphics.Erase(this);
    if (_canvas is not null)
      _canvas.InvalidateAll();
    else
      this.FindScaledHost()?.Invalidate();
    this.NotifyInvalidated(this.ClientRectangle);
  }

  /// <summary>Requests a repaint of a sub-region of the canvas surface, in client coordinates (mirrored
  /// ones while the control <see cref="Control.IsMirroredSurface">mirrors its surface</see>); it erases
  /// everything <see cref="Control.CreateGraphics"/> drew on it.</summary>
  public override void Invalidate(Rectangle region) {
    ControlGraphics.Erase(this);
    if (_canvas is not null)
      _canvas.Invalidate(this.IsMirroredSurface ? RtlLayout.Mirror(region, this.Width) : region);
    else
      this.FindScaledHost()?.Invalidate();
    this.NotifyInvalidated(region);
  }

  private protected override IControlPeer CreatePeer(IPlatformBackend backend) {
    this.Theme = this.ThemeFor(backend);
    var canvas = backend.CreateCanvas();
    _canvas = canvas;
    _themeSource = backend;
    backend.ThemeChanged += this.OnBackendThemeChanged;
    Application.ThemeChanged += this.OnBackendThemeChanged;
    Application.RenderingModeChanged += this.OnRenderingModeChanged;
    return canvas;
  }

  /// <summary>
  /// The Lite-mode wrapper around the paint surface, shared by every control (painting runs on the UI
  /// thread) so Lite mode adds nothing to a control's footprint; created on the first Lite paint.
  /// </summary>
  private static LiteGraphics? _lite;

  /// <summary>Repaints in the new <see cref="Application.RenderingMode"/>.</summary>
  private void OnRenderingModeChanged(object? sender, EventArgs e) => this.Invalidate();

  /// <inheritdoc/>
  private protected override void OnVirtualBackendAttached(IPlatformBackend backend) {
    this.Theme = this.ThemeFor(backend);
    _themeSource = backend;
    backend.ThemeChanged += this.OnBackendThemeChanged;
    Application.ThemeChanged += this.OnBackendThemeChanged;
    Application.RenderingModeChanged += this.OnRenderingModeChanged;
    this.GrowToContentHeight();
    this.UpdateImageAnimation();
  }

  /// <inheritdoc/>
  private protected override void OnVirtualBackendDetached() {
    if (_themeSource is { } backend) {
      backend.ThemeChanged -= this.OnBackendThemeChanged;
      Application.ThemeChanged -= this.OnBackendThemeChanged;
      Application.RenderingModeChanged -= this.OnRenderingModeChanged;
      _themeSource = null;
    }
  }

  /// <summary>Routes a pointer press forwarded from an enclosing <see cref="Viewbox"/>.</summary>
  internal void DispatchScaledMouseDown(MouseEventArgs e) {
    if (!this.Enabled)
      return;

    this.Route(InputKind.MouseDown, this.MirrorInput(e), e);
  }

  /// <summary>Routes a pointer release forwarded from an enclosing <see cref="Viewbox"/>.</summary>
  internal void DispatchScaledMouseUp(MouseEventArgs e) {
    var pressed = this.IsMousePressInFlight;
    this.IsMousePressInFlight = false;
    try {
      if (!this.Enabled)
        return;

      this.Route(pressed ? InputKind.PressedMouseUp : InputKind.MouseUp, this.MirrorInput(e), e);
    } finally {
      if (pressed)
        this.OnMouseCaptureChanged(EventArgs.Empty);
    }
  }

  /// <summary>Routes pointer movement forwarded from an enclosing <see cref="Viewbox"/>.</summary>
  internal void DispatchScaledMouseMove(MouseEventArgs e) {
    if (this.Enabled)
      this.Route(InputKind.MouseMove, this.MirrorInput(e), e);
  }

  /// <summary>Routes pointer leave forwarded from an enclosing <see cref="Viewbox"/>.</summary>
  internal void DispatchScaledMouseLeave() {
    this.OnMouseLeave(EventArgs.Empty);
    this.CanvasMouseLeave?.Invoke(this, EventArgs.Empty);
  }

  /// <summary>Routes mouse wheel input forwarded from an enclosing <see cref="Viewbox"/>.</summary>
  internal void DispatchScaledMouseWheel(MouseEventArgs e) => this.ReceiveWheel(e);

  /// <summary>Paints this control into <paramref name="e"/> without allocating fresh event arguments.</summary>
  internal void PaintInto(PaintEventArgs e) {
    this.PaintFrame(e);
    this.OnPaint(e);
    this.PaintScrollBars(e);
    this.RaisePaintEvent(e);
  }

  /// <inheritdoc/>
  private protected override void OnUnrealized() {
    if (_themeSource is { } backend) {
      backend.ThemeChanged -= this.OnBackendThemeChanged;
      Application.ThemeChanged -= this.OnBackendThemeChanged;
      Application.RenderingModeChanged -= this.OnRenderingModeChanged;
      _themeSource = null;
    }

    _canvas = null;
  }

  /// <summary>
  /// The single image a subclass wants animated, or <see langword="null"/>. A control that carries one
  /// image property overrides this so the base keeps the shared <see cref="AnimationClock"/>
  /// subscription in step with both the image and the control's realized lifetime — the wiring that
  /// lets an <see cref="AnimatedImage"/> assigned to a plain <see cref="IImage"/> property animate.
  /// </summary>
  private protected virtual IImage? AnimatedImageSlot => null;

  /// <summary>
  /// (Re)subscribes <see cref="AnimatedImageSlot"/> to the shared animation clock when it is an
  /// animated image and the control is realized, and unsubscribes otherwise. Call it from the image
  /// property's setter; the base also calls it on realization so a subscription survives an image set
  /// before the control had a backend.
  /// </summary>
  private protected void UpdateImageAnimation() => this.TrackImageAnimation(this.AnimatedImageSlot, this.Invalidate);

  /// <summary>
  /// Repaints the control as any animated entry in an image list advances a frame. Call from an
  /// <see cref="ImageList"/> property's setter with the previous and next lists so the
  /// <see cref="ImageList.FrameChanged"/> subscription follows reassignment; a still-only list never
  /// raises the event, so this costs an idle control nothing.
  /// </summary>
  private protected void BindImageListAnimation(ImageList? previous, ImageList? current) {
    if (ReferenceEquals(previous, current))
      return;

    if (previous is not null)
      previous.FrameChanged -= this.OnImageListFrameChanged;

    if (current is not null)
      current.FrameChanged += this.OnImageListFrameChanged;
  }

  private void OnImageListFrameChanged(object? sender, EventArgs e) => this.Invalidate();

  /// <summary>The desktop or the application theme changed: adopt the fresh snapshot and repaint.</summary>
  private void OnBackendThemeChanged(object? sender, EventArgs e) {
    if (_themeSource is not { } backend)
      return;

    this.Theme = this.ThemeFor(backend);
    this.OnThemeChanged();
    this.GrowToContentHeight();
    this.Invalidate();
  }

  /// <inheritdoc/>
  private protected override void OnInheritedThemeChanged() => this.OnBackendThemeChanged(this, EventArgs.Empty);

  /// <summary>
  /// The control has adopted a fresh theme snapshot — new colours, and possibly a new font or row
  /// height after a DPI change. A control whose size follows those metrics re-measures here.
  /// </summary>
  private protected virtual void OnThemeChanged() { }

  /// <summary>Repaints when the effective font, colors or padding change — set directly or inherited.</summary>
  private protected override void OnAppearanceChanged() {
    this.GrowToContentHeight();
    this.Invalidate();
  }

  /// <summary>
  /// The height this control needs to show its content in the current font and theme — a strip's
  /// row of items, a combo's text line — or 0 for a control that takes whatever height it is given.
  /// Only asked while realized, when text can be measured.
  /// </summary>
  private protected virtual int MinimumContentHeight => 0;

  /// <summary>
  /// A realized control shorter than its <see cref="MinimumContentHeight"/> — never sized, or docked with a
  /// zero height — grows to it, as Windows Forms' fixed-height and auto-sized controls do; a taller
  /// height is the caller's choice and stays. Runs on realization, theme and font changes.
  /// </summary>
  private protected void GrowToContentHeight() {
    if (this.Backend is null)
      return;

    var height = this.MinimumContentHeight;
    if (this.Height < height)
      this.Height = height;
  }

  /// <summary>Mirrors the canvas's pointer moves for components (tool tips) that observe a control
  /// without subclassing it. Raised after the control's own <see cref="OnMouseMove"/>.</summary>
  internal event EventHandler<MouseEventArgs>? CanvasMouseMove;

  /// <summary>Mirrors the canvas's mouse-leave for observing components.</summary>
  internal event EventHandler? CanvasMouseLeave;

  /// <summary>Mirrors the canvas's button presses for observing components.</summary>
  internal event EventHandler<MouseEventArgs>? CanvasMouseDown;

  private protected override void OnRealized(IControlPeer peer) {
    this.GrowToContentHeight();
    if (peer is not ICanvasPeer canvas) {
      if (peer is IRightToLeftLayoutPeer native && this.IsMirroredSurface)
        native.SetRightToLeftLayout(true);

      return;
    }

    // Input is gated once, here, on the effective Enabled — a disabled control (or one inside a
    // disabled ancestor) receives no mouse or key input at all, the Windows Forms contract, so
    // no subclass needs its own Enabled guard.
    canvas.SetFocusable(this.Focusable);

    // Painting is clipped to the client rectangle before the subclass gets a say, so no
    // OnPaint can bleed past Width/Height onto a sibling — the Windows Forms contract, and the
    // one guarantee that holds on every backend rather than depending on whether the native
    // surface happens to clip. Pushing the clip here rather than in each OnPaint keeps it
    // impossible to forget, and costs no per-frame allocation (both rectangles are structs).
    canvas.Paint += (_, e) => {
      var graphics = e.Graphics;
      graphics.PushClip(new Rectangle(0, 0, this.Width, this.Height));

      // Lite mode paints through a wrapper that flattens gradients and drops shadows, for every
      // owner-drawn control and every OnPaint an application writes. Rebinding one cached wrapper
      // keeps the paint allocation-free; the backend's own surface is restored for the next frame.
      var lite = Application.IsLite ? _lite ??= new() : null;
      var outer = lite?.Inner;
      var surface = lite is not null ? lite.Bind(graphics) : graphics;

      // A control with RightToLeftLayout paints mirrored through one more shared wrapper, and gets the
      // invalidated area in its own (mirrored) coordinates.
      var mirror = this.IsMirroredSurface ? MirroredGraphics.Shared : null;
      var (mirrorOuter, mirrorAxis) = mirror is not null ? (mirror.Inner, mirror.Axis) : (null, 0);
      var clip = e.ClipRectangle;
      if (mirror is not null)
        surface = mirror.Bind(surface, this.Width);

      if (!ReferenceEquals(surface, graphics))
        e.Reset(surface, mirror is not null ? RtlLayout.Mirror(clip, this.Width) : clip);

      try {
        this.PaintFrame(e);
        this.OnPaint(e);
        this.PaintScrollBars(e);
        this.RaisePaintEvent(e);
        ControlGraphics.Replay(this, surface);
      } finally {
        // A paint nested in another control's paint hands the wrappers back.
        if (mirror is not null)
          mirror.Restore(mirrorOuter!, mirrorAxis);

        if (lite is not null)
          lite.Bind(outer!);

        if (!ReferenceEquals(surface, graphics))
          e.Reset(graphics, clip);

        graphics.PopClip();
      }
    };
    // Each input arrives as a window message at WndProc first, after the gates Windows applies ahead of it
    // (a disabled window gets no input, a drag in flight owns the mouse and keys, the dialog keys are
    // pre-processed); base.WndProc runs the Default… handling below.
    canvas.MouseDown += (_, e) => {
      if (!this.Enabled)
        return;

      var mirrored = this.MirrorInput(e);
      this.Route(InputKind.MouseDown, mirrored, e);
    };
    canvas.MouseUp += (_, e) => {
      // The physical press ended no matter how the event routes below.
      var pressed = this.IsMousePressInFlight;
      this.IsMousePressInFlight = false;
      try {
        // A drag in flight consumes the source's mouse stream — matching how an OS drag steals
        // the pointer from the source window.
        if (DragDropSession.RouteMouseUp(this, e))
          return;

        if (!this.Enabled)
          return;

        this.Route(pressed ? InputKind.PressedMouseUp : InputKind.MouseUp, this.MirrorInput(e), e);
      } finally {
        // The release gave the captured mouse back: last, as the platform's capture change follows the release.
        if (pressed)
          this.OnMouseCaptureChanged(EventArgs.Empty);
      }
    };
    canvas.CaptureLost += (_, _) => this.EndMousePress();
    canvas.MouseMove += (_, e) => {
      if (DragDropSession.RouteMouseMove(this, e))
        return;

      if (this.Enabled)
        this.Route(InputKind.MouseMove, this.MirrorInput(e), e);
    };
    canvas.MouseWheel += (_, e) => this.ReceiveWheel(e);
    canvas.MouseLeave += (_, _) => {
      // Deliberately not gated: a control disabled mid-hover must still clear its hot state.
      this.OnMouseLeave(EventArgs.Empty);
      this.CanvasMouseLeave?.Invoke(this, EventArgs.Empty);
    };
    canvas.KeyDown += (_, e) => {
      // A drag in flight takes the keyboard too: Escape cancels it, a modifier may change its effect.
      if (DragDropSession.RouteKey(this, e, down: true)) {
        _handledChord = e.KeyCode;
        return;
      }

      if (!this.Enabled)
        return;

      _handledChord = Keys.None;
      NoteModifiers(e);

      // The form's dialog-key chain previews every key ahead of the control — Tab navigation,
      // Enter/Escape routing, menu shortcuts and Alt+mnemonics — unless IsInputKey claims it.
      if (DropDownSurface.OfferDialogKey(this, e))
        e.Handled = true;
      else
        this.Route(InputKind.KeyDown, e, e);

      // A Ctrl or Alt chord that was handled (a menu shortcut, a KeyDown handler) is a command; GTK
      // still reports its character (Ctrl+S also types 's'), which must not reach the control as text.
      // Ctrl+Alt is AltGr, whose character is text.
      if (e.Handled && e.Control != e.Alt)
        _handledChord = e.KeyCode;

      // SuppressKeyPress drops whatever character the key types.
      if (e.SuppressKeyPress)
        _handledChord = SuppressedPress;
    };
    canvas.KeyUp += (_, e) => {
      if (DragDropSession.RouteKey(this, e, down: false))
        return;

      if (this.Enabled)
        this.Route(InputKind.KeyUp, e, e);
    };
    canvas.KeyPress += (_, e) => {
      var chord = _handledChord;
      _handledChord = Keys.None;
      if (ReferenceEquals(DragDropSession.Source, this))
        return;

      if (this.Enabled && !IsCharacterOf(chord, e.KeyChar) && !this.OfferDialogCharacter(e.KeyChar))
        this.Route(InputKind.KeyPress, e, e);
    };

    // A backend now exists, so an animated image assigned before realization can finally subscribe.
    this.UpdateImageAnimation();
  }

  /// <summary>The <see cref="_handledChord"/> of a key whose <see cref="KeyEventArgs.SuppressKeyPress"/> was set: no key code is this.</summary>
  private const Keys SuppressedPress = Keys.KeyCode;

  /// <summary>Whether a typed character is the one a handled chord's key produces: its letter or digit, a control character, or the punctuation of a non-letter key.</summary>
  private static bool IsCharacterOf(Keys chord, char c) {
    if (chord == Keys.None)
      return false;
    if (chord == SuppressedPress)
      return true;

    if (char.IsControl(c))
      return true;

    return chord is >= Keys.A and <= Keys.Z or >= Keys.D0 and <= Keys.D9
      ? char.ToUpperInvariant(c) == (char)chord
      : !char.IsLetterOrDigit(c) && !char.IsWhiteSpace(c);
  }

  /// <inheritdoc/>
  protected override void OnTextChanged(EventArgs e) {
    base.OnTextChanged(e);
    this.Invalidate();
  }

  /// <summary>
  /// The pointer position in the control's own coordinates: reflected across its width while it
  /// mirrors its surface (pixel column <c>x</c> becomes <c>Width - 1 - x</c>), unchanged otherwise.
  /// </summary>
  private MouseEventArgs MirrorInput(MouseEventArgs e)
      => this.IsMirroredSurface ? new(e.Button, this.Width - 1 - e.X, e.Y, e.Delta, e.Modifiers, e.Clicks) : e;

  /// <inheritdoc/>
  internal override void ReceiveWheel(MouseEventArgs e) {
    if (this.Enabled) {
      var args = this.WheelInput(e);
      args.PassedOn = false;
      this.Route(InputKind.MouseWheel, args, e);
      if (args.Handled || !args.PassedOn)
        return;
    }

    this.PassWheelOn(e);
  }

  /// <summary>
  /// A wheel event as the handlers see it: <see cref="HandledMouseEventArgs"/>, as WinForms raises <c>MouseWheel</c>, so a
  /// handler can cast to it and set <c>Handled</c>; mirrored like <see cref="MirrorInput"/>.
  /// </summary>
  private HandledMouseEventArgs WheelInput(MouseEventArgs e)
      => e is HandledMouseEventArgs handled && !this.IsMirroredSurface ? handled : new(e, this.IsMirroredSurface ? this.Width - 1 - e.X : e.X);

  /// <inheritdoc/>
  /// <remarks>A promoted native widget is told to mirror itself (<see cref="IRightToLeftLayoutPeer"/>);
  /// a drawn one repaints.</remarks>
  private protected override void OnMirroringChanged() {
    base.OnMirroringChanged();
    if (this.Peer is IRightToLeftLayoutPeer native and not ICanvasPeer)
      native.SetRightToLeftLayout(this.IsMirroredSurface);

    this.Invalidate();
  }

  /// <inheritdoc/>
  protected override void OnRightToLeftChanged(EventArgs e) {
    base.OnRightToLeftChanged(e);
    this.Invalidate();
  }

  /// <summary>
  /// Paints the control into any <see cref="IGraphics"/> with its top-left corner at the origin, as it
  /// paints on screen and clipped to its size: an export to an off-screen <c>IBitmapSurface</c>, a print
  /// preview or a designer thumbnail (the counterpart of Windows Forms' <c>DrawToBitmap</c>). Children
  /// are not painted; draw each at its own location. It works on an unrealized control, which paints in
  /// the default theme until it is realized.
  /// </summary>
  /// <param name="graphics">Where to paint.</param>
  public void DrawTo(IGraphics graphics) {
    ArgumentNullException.ThrowIfNull(graphics);
    var bounds = new Rectangle(0, 0, this.Width, this.Height);
    graphics.PushClip(bounds);
    try {
      var e = new PaintEventArgs(graphics, bounds);
      this.PaintFrame(e);
      this.OnPaint(e);
      this.PaintScrollBars(e);
      this.RaisePaintEvent(e);
    } finally {
      graphics.PopClip();
    }
  }

  /// <inheritdoc/>
  private protected override void OnBackgroundImageSettingsChanged() => this.Invalidate();

  /// <summary>
  /// Paints the control's background into <paramref name="bounds"/>: <see cref="Control.BackColor"/>,
  /// then <see cref="Control.BackgroundImage"/> laid out by <see cref="Control.BackgroundImageLayout"/>
  /// and clipped to the bounds — what Windows Forms' <c>OnPaintBackground</c> paints. An
  /// <see cref="OnPaint"/> override calls it first, in place of filling the background colour itself.
  /// Allocation-free, a tiled image included.
  /// </summary>
  /// <param name="e">The paint in progress.</param>
  /// <param name="bounds">The area to fill, normally the client rectangle.</param>
  protected void PaintBackground(PaintEventArgs e, Rectangle bounds) {
    ArgumentNullException.ThrowIfNull(e);
    e.Graphics.FillRectangle(this.BackColor, bounds);
    this.PaintBackgroundImage(e.Graphics, bounds, e.ClipRectangle);
  }

  /// <summary>
  /// Paints only <see cref="Control.BackgroundImage"/> over <paramref name="bounds"/>, for a control whose
  /// background is not a plain <see cref="Control.BackColor"/> fill; nothing when it has none.
  /// </summary>
  private protected void PaintBackgroundImage(IGraphics graphics, Rectangle bounds, Rectangle clip) {
    var image = this.BackgroundImage;
    if (image is AnimatedImage animated) {
      // A background shows the frame that is current when it paints; it does not run the clock.
      if (this.Backend is not { } backend)
        return;

      image = animated.FrameImage(backend, animated.CurrentFrameIndex(Environment.TickCount64));
    }

    if (image is null)
      return;

    // The image of a scrolled container lies under its content and moves with it.
    if (this.Scroller?.BackgroundArea is not { IsEmpty: false } content || bounds != this.ClientRectangle) {
      BackgroundImageRenderer.Paint(graphics, image, this.BackgroundImageLayout, bounds, clip, this.IsRightToLeft);
      return;
    }

    graphics.PushClip(bounds);
    try {
      BackgroundImageRenderer.Paint(graphics, image, this.BackgroundImageLayout, content, Rectangle.Intersect(bounds, clip), this.IsRightToLeft);
    } finally {
      graphics.PopClip();
    }
  }

  /// <summary>
  /// Paints the control's background, as Windows Forms' <c>Control.OnPaintBackground</c>: the base paints
  /// <see cref="Control.BackColor"/> and <see cref="Control.BackgroundImage"/> over the client rectangle
  /// (<see cref="PaintBackground"/>). A <see cref="Panel"/> calls it before <see cref="OnPaint"/>. <see cref="Label"/>, <see cref="LinkLabel"/>, <see cref="CheckBox"/>,
  /// <see cref="RadioButton"/>, <see cref="GroupBox"/> and <see cref="ListView"/> call it at the start of their
  /// <see cref="OnPaint"/>, so a subclass of one of them overrides it to paint a background of its own, or to
  /// paint none. Other controls paint their whole face in <see cref="OnPaint"/>; a control deriving from
  /// <see cref="OwnerDrawnControl"/> itself calls it first in its own <see cref="OnPaint"/> when it wants it.
  /// </summary>
  /// <param name="e">The paint in progress.</param>
  protected virtual void OnPaintBackground(PaintEventArgs e) => this.PaintBackground(e, this.ClientRectangle);

  /// <summary>
  /// What is under everything <see cref="OnPaint"/> draws, whether and wherever it calls its base: nothing here,
  /// a <see cref="Panel"/>'s background and border, which Windows Forms paints ahead of <c>OnPaint</c>.
  /// </summary>
  private protected virtual void PaintFrame(PaintEventArgs e) { }

  /// <summary>What is over everything <see cref="OnPaint"/> draws: nothing here, a <see cref="Panel"/>'s scroll bars.</summary>
  private protected virtual void PaintScrollBars(PaintEventArgs e) { }

  /// <summary>Paints the control. Override to draw through <see cref="PaintEventArgs.Graphics"/>;
  /// <see cref="Control.Paint"/> handlers draw on top once it returns, whether or not an override calls the base.</summary>
  protected virtual void OnPaint(PaintEventArgs e) { }

  /// <summary>Runs <see cref="OnPaint"/> for <see cref="Control"/>'s <c>InvokePaint</c>.</summary>
  internal void InvokeOnPaint(PaintEventArgs e) => this.OnPaint(e);

  /// <summary>Runs <see cref="OnPaintBackground"/> for <see cref="Control"/>'s <c>InvokePaintBackground</c>.</summary>
  internal void InvokeOnPaintBackground(PaintEventArgs e) => this.OnPaintBackground(e);

  /// <summary>Handles a mouse-button press.</summary>
  protected virtual void OnMouseDown(MouseEventArgs e) { }

  /// <summary>Handles a mouse-button release.</summary>
  protected virtual void OnMouseUp(MouseEventArgs e) { }

  /// <summary>Handles pointer movement.</summary>
  protected virtual void OnMouseMove(MouseEventArgs e) { }

  /// <summary>
  /// Handles a mouse-wheel turn. The base has no use for it and leaves it to the container around the control, so a
  /// scrolling panel or form scrolls whatever the pointer is over; an override that acts on the turn does not call
  /// it. <see cref="HandledMouseEventArgs.Handled"/> set by a <see cref="Control.MouseWheel"/> handler keeps the turn too.
  /// </summary>
  protected virtual void OnMouseWheel(MouseEventArgs e) {
    if (e is HandledMouseEventArgs args)
      args.PassedOn = true;
  }

  /// <summary>Handles the pointer leaving the control.</summary>
  protected virtual void OnMouseLeave(EventArgs e) { }
}
