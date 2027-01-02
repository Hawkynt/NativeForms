using System.Drawing;
using Hawkynt.NativeForms.ComponentModel;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

// The property-changed, lifecycle and input events of System.Windows.Forms.Control (#436). Their
// handlers live in one SparseEventList per control, created on the first subscription and hung off
// the lazily allocated pointer relay — so a control nobody listens to pays nothing for any of them,
// and a subscribed event costs one key/handler slot instead of a field on every control (PRD §4).
public abstract partial class Control {
  private static readonly object _backColorChangedEvent = new();
  private static readonly object _foreColorChangedEvent = new();
  private static readonly object _fontChangedEvent = new();
  private static readonly object _cursorChangedEvent = new();
  private static readonly object _enabledChangedEvent = new();
  private static readonly object _visibleChangedEvent = new();
  private static readonly object _rightToLeftChangedEvent = new();
  private static readonly object _dockChangedEvent = new();
  private static readonly object _marginChangedEvent = new();
  private static readonly object _paddingChangedEvent = new();
  private static readonly object _tabIndexChangedEvent = new();
  private static readonly object _tabStopChangedEvent = new();
  private static readonly object _contextMenuStripChangedEvent = new();
  private static readonly object _clientSizeChangedEvent = new();
  private static readonly object _controlAddedEvent = new();
  private static readonly object _controlRemovedEvent = new();
  private static readonly object _mouseClickEvent = new();
  private static readonly object _mouseHoverEvent = new();
  private static readonly object _layoutEvent = new();
  private static readonly object _paintEvent = new();
  private static readonly object _systemColorsChangedEvent = new();
  private static readonly object _dpiChangedBeforeParentEvent = new();
  private static readonly object _dpiChangedAfterParentEvent = new();
  private static readonly object _dataContextChangedEvent = new();
  private static readonly object _backgroundImageChangedEvent = new();
  private static readonly object _backgroundImageLayoutChangedEvent = new();
  private static readonly object _autoSizeChangedEvent = new();
  private static readonly object _invalidatedEvent = new();

  /// <summary>The arguments <see cref="NotifyInvalidated"/> reuses, so an invalidation allocates nothing; painting
  /// runs on the UI thread, and a nested invalidation (a handler invalidating another control) gets its own.</summary>
  private static InvalidateEventArgs? _invalidateArgs;

  /// <summary>How long the pointer rests before <see cref="MouseHover"/>: the Windows default
  /// (<c>SPI_GETMOUSEHOVERTIME</c>), used on every platform.</summary>
  internal const int MouseHoverTime = 400;

  /// <summary>Subscribes <paramref name="handler"/> to the event <paramref name="key"/> stands for, creating the list on the first subscription.</summary>
  private protected void AddHandler(object key, Delegate? handler) {
    if (handler is not null)
      ((_pointer ??= new()).Events ??= new()).Add(key, handler);
  }

  /// <summary>Unsubscribes <paramref name="handler"/> from the event <paramref name="key"/> stands for.</summary>
  private protected void RemoveHandler(object key, Delegate? handler) => _pointer?.Events?.Remove(key, handler);

  /// <summary>The handlers of the event <paramref name="key"/> stands for, or <see langword="null"/>.</summary>
  private protected Delegate? GetHandler(object key) => _pointer?.Events?[key];

  /// <summary>Raises the plain <see cref="EventHandler"/> event <paramref name="key"/> stands for.</summary>
  private protected void RaiseEvent(object key, EventArgs e) => (this.GetHandler(key) as EventHandler)?.Invoke(this, e);

  /// <summary>
  /// Raised after <see cref="Invalidate()"/> asked for a repaint of part of the control, as
  /// <c>System.Windows.Forms.Control.Invalidated</c>; <see cref="InvalidateEventArgs.InvalidRect"/> is the part,
  /// in client coordinates (the client rectangle for a whole-control invalidation). The arguments are valid
  /// only while the handler runs.
  /// </summary>
  public event EventHandler<InvalidateEventArgs>? Invalidated {
    add => this.AddHandler(_invalidatedEvent, value);
    remove => this.RemoveHandler(_invalidatedEvent, value);
  }

  /// <summary>Raises <see cref="Invalidated"/>.</summary>
  protected virtual void OnInvalidated(InvalidateEventArgs e) => (this.GetHandler(_invalidatedEvent) as EventHandler<InvalidateEventArgs>)?.Invoke(this, e);

  /// <summary>Runs <see cref="OnInvalidated"/> for <paramref name="region"/> on the shared arguments.</summary>
  private protected void NotifyInvalidated(Rectangle region) {
    var e = Interlocked.Exchange(ref _invalidateArgs, null) ?? new InvalidateEventArgs(region);
    e.Reset(region);
    try {
      this.OnInvalidated(e);
    } finally {
      _invalidateArgs = e;
    }
  }

  /// <summary>
  /// Raised after the effective <see cref="BackColor"/> changed: set or reset here, or inherited from an
  /// ancestor whose colour changed or that the control was added to. Not raised when the value stays.
  /// </summary>
  public event EventHandler? BackColorChanged {
    add => this.AddHandler(_backColorChangedEvent, value);
    remove => this.RemoveHandler(_backColorChangedEvent, value);
  }

  /// <summary>Raised after <see cref="BackgroundImage"/> changed. Not raised when the same image is assigned again.</summary>
  public event EventHandler? BackgroundImageChanged {
    add => this.AddHandler(_backgroundImageChangedEvent, value);
    remove => this.RemoveHandler(_backgroundImageChangedEvent, value);
  }

  /// <summary>Raised after <see cref="BackgroundImageLayout"/> changed. Not raised when the value stays.</summary>
  public event EventHandler? BackgroundImageLayoutChanged {
    add => this.AddHandler(_backgroundImageLayoutChangedEvent, value);
    remove => this.RemoveHandler(_backgroundImageLayoutChangedEvent, value);
  }

  /// <summary>Raised after the effective <see cref="ForeColor"/> changed, as <see cref="BackColorChanged"/>.</summary>
  public event EventHandler? ForeColorChanged {
    add => this.AddHandler(_foreColorChangedEvent, value);
    remove => this.RemoveHandler(_foreColorChangedEvent, value);
  }

  /// <summary>Raised after the effective <see cref="Font"/> changed, as <see cref="BackColorChanged"/>.</summary>
  public event EventHandler? FontChanged {
    add => this.AddHandler(_fontChangedEvent, value);
    remove => this.RemoveHandler(_fontChangedEvent, value);
  }

  /// <summary>Raised after the effective <see cref="Cursor"/> changed — set or reset here, or inherited from an ancestor.</summary>
  public event EventHandler? CursorChanged {
    add => this.AddHandler(_cursorChangedEvent, value);
    remove => this.RemoveHandler(_cursorChangedEvent, value);
  }

  /// <summary>
  /// Raised after the effective <see cref="Enabled"/> changed: on the control itself, and on every
  /// descendant that is enabled on its own when an ancestor is enabled or disabled. Setting the value
  /// it already has, or flipping the own flag under a disabled ancestor, raises nothing.
  /// </summary>
  public event EventHandler? EnabledChanged {
    add => this.AddHandler(_enabledChangedEvent, value);
    remove => this.RemoveHandler(_enabledChangedEvent, value);
  }

  /// <summary>
  /// Raised after the effective <see cref="Visible"/> changed. As in Windows Forms, showing a container
  /// raises it on the descendants that come into view with it, while hiding one raises it on the
  /// container only. A container hiding its content wholesale (a collapsed <see cref="Expander"/>)
  /// raises nothing on the children it hides.
  /// </summary>
  public event EventHandler? VisibleChanged {
    add => this.AddHandler(_visibleChangedEvent, value);
    remove => this.RemoveHandler(_visibleChangedEvent, value);
  }

  /// <summary>
  /// Raised after the effective text direction changed: <see cref="RightToLeft"/> set here, or inherited
  /// from an ancestor. Changing <see cref="RightToLeft"/> without changing the resolved direction (from
  /// <see cref="NativeForms.RightToLeft.Inherit"/> to the value inherited anyway) raises nothing.
  /// </summary>
  public event EventHandler? RightToLeftChanged {
    add => this.AddHandler(_rightToLeftChangedEvent, value);
    remove => this.RemoveHandler(_rightToLeftChangedEvent, value);
  }

  /// <summary>Raised after <see cref="Dock"/> changed, once the parent has laid out the new placement.</summary>
  public event EventHandler? DockChanged {
    add => this.AddHandler(_dockChangedEvent, value);
    remove => this.RemoveHandler(_dockChangedEvent, value);
  }

  /// <summary>Raised after <see cref="Margin"/> changed.</summary>
  public event EventHandler? MarginChanged {
    add => this.AddHandler(_marginChangedEvent, value);
    remove => this.RemoveHandler(_marginChangedEvent, value);
  }

  /// <summary>Raised after <see cref="Padding"/> changed, once the children are laid out in the new display rectangle.</summary>
  public event EventHandler? PaddingChanged {
    add => this.AddHandler(_paddingChangedEvent, value);
    remove => this.RemoveHandler(_paddingChangedEvent, value);
  }

  /// <summary>Raised after <see cref="TabIndex"/> changed.</summary>
  public event EventHandler? TabIndexChanged {
    add => this.AddHandler(_tabIndexChangedEvent, value);
    remove => this.RemoveHandler(_tabIndexChangedEvent, value);
  }

  /// <summary>Raised after the effective <see cref="TabStop"/> changed; assigning the per-kind default explicitly raises nothing.</summary>
  public event EventHandler? TabStopChanged {
    add => this.AddHandler(_tabStopChangedEvent, value);
    remove => this.RemoveHandler(_tabStopChangedEvent, value);
  }

  /// <summary>Raised after <see cref="ContextMenuStrip"/> was assigned another menu (or none).</summary>
  public event EventHandler? ContextMenuStripChanged {
    add => this.AddHandler(_contextMenuStripChangedEvent, value);
    remove => this.RemoveHandler(_contextMenuStripChangedEvent, value);
  }

  /// <summary>
  /// Raised after the client area changed size, following <see cref="Control.SizeChanged"/>. The client
  /// area is the whole control on every backend — a <see cref="Form"/>'s frame belongs to its window —
  /// so it fires whenever the size does.
  /// </summary>
  public event EventHandler? ClientSizeChanged {
    add => this.AddHandler(_clientSizeChangedEvent, value);
    remove => this.RemoveHandler(_clientSizeChangedEvent, value);
  }

  /// <summary>
  /// Raised on the container after a child joined <see cref="Controls"/> — once the child is parented,
  /// realized when the container is, laid out, and has heard its own <see cref="ParentChanged"/> and
  /// ambient-property changes.
  /// </summary>
  public event EventHandler<ControlEventArgs>? ControlAdded {
    add => this.AddHandler(_controlAddedEvent, value);
    remove => this.RemoveHandler(_controlAddedEvent, value);
  }

  /// <summary>Raised on the container after a child left <see cref="Controls"/>, once its peer is gone and its parent cleared.</summary>
  public event EventHandler<ControlEventArgs>? ControlRemoved {
    add => this.AddHandler(_controlRemovedEvent, value);
    remove => this.RemoveHandler(_controlRemovedEvent, value);
  }

  /// <summary>
  /// Raised when a mouse button pressed on this control is released over it, with the pointer location
  /// and the button — any button, unlike <see cref="Click"/>. The Windows Forms order:
  /// <see cref="Click"/>, then <see cref="MouseClick"/>, then <see cref="MouseUp"/>; the release that
  /// completes a double-click raises neither. Owner-drawn controls raise it; native widgets consume their
  /// presses, so it does not surface for them on any backend (see <see cref="MouseDown"/>).
  /// </summary>
  public event EventHandler<MouseEventArgs>? MouseClick {
    add => this.AddHandler(_mouseClickEvent, value);
    remove => this.RemoveHandler(_mouseClickEvent, value);
  }

  /// <summary>
  /// Raised once the pointer has rested over the control for the hover time (400 ms), at most once
  /// between entering and leaving. Rides the pointer channel <see cref="MouseMove"/> uses, so native
  /// widgets and owner-drawn surfaces raise it alike.
  /// </summary>
  public event EventHandler? MouseHover {
    add {
      this.AddHandler(_mouseHoverEvent, value);
      this.HookPeerPointer();
    }
    remove => this.RemoveHandler(_mouseHoverEvent, value);
  }

  /// <summary>
  /// Raised when the control lays out its children, ahead of the layout engine (so a handler may still
  /// move children the pass then arranges), with the control and property that asked for the pass.
  /// Raised for every pass <see cref="PerformLayout()"/> runs, unrealized or not; a pass deferred by
  /// <see cref="SuspendLayout"/> raises it once, on the resume.
  /// </summary>
  public event EventHandler<LayoutEventArgs>? Layout {
    add => this.AddHandler(_layoutEvent, value);
    remove => this.RemoveHandler(_layoutEvent, value);
  }

  /// <summary>
  /// Raised after an owner-drawn control painted itself (<see cref="OwnerDrawnControl"/>'s
  /// <c>OnPaint</c>), on the same graphics and clip, so a handler draws on top — and by
  /// <see cref="OwnerDrawnControl.DrawTo"/>. A control rendered by a native widget is painted by the
  /// platform, which offers no seam to draw over it: Win32, GTK 3 and Cocoa raise no <see cref="Paint"/>
  /// for <see cref="Button"/>, <see cref="Label"/>, <see cref="TextBox"/> or <see cref="Form"/> (draw on an
  /// owner-drawn child, such as a <see cref="Panel"/>, instead).
  /// </summary>
  public event EventHandler<PaintEventArgs>? Paint {
    add => this.AddHandler(_paintEvent, value);
    remove => this.RemoveHandler(_paintEvent, value);
  }

  /// <summary>
  /// Raised on every control of a shown form after the desktop's colours or theme changed (light/dark,
  /// accent, high contrast), or the application theme was replaced — by then the theme serves the new
  /// values. A change of display scale raises <see cref="DpiChangedBeforeParent"/> and
  /// <see cref="DpiChangedAfterParent"/> instead.
  /// </summary>
  public event EventHandler? SystemColorsChanged {
    add => this.AddHandler(_systemColorsChangedEvent, value);
    remove => this.RemoveHandler(_systemColorsChangedEvent, value);
  }

  /// <summary>
  /// Raised on every control of a shown form (not the form itself) when the window's display scale
  /// changed — Win32 per-monitor <c>WM_DPICHANGED</c>, a GTK scale-factor or text-scale change — before
  /// <see cref="DpiChangedAfterParent"/> is raised on any of them. Cocoa scales in points and never
  /// changes the scale, so it does not raise it.
  /// </summary>
  public event EventHandler? DpiChangedBeforeParent {
    add => this.AddHandler(_dpiChangedBeforeParentEvent, value);
    remove => this.RemoveHandler(_dpiChangedBeforeParentEvent, value);
  }

  /// <summary>Raised on every control of a shown form after <see cref="DpiChangedBeforeParent"/>, once the theme serves the new scale's metrics.</summary>
  public event EventHandler? DpiChangedAfterParent {
    add => this.AddHandler(_dpiChangedAfterParentEvent, value);
    remove => this.RemoveHandler(_dpiChangedAfterParentEvent, value);
  }

  /// <summary>
  /// Raised after the effective <see cref="DataContext"/> changed: set or cleared here, inherited from an
  /// ancestor whose context changed, or inherited from the container the control was added to.
  /// </summary>
  public event EventHandler? DataContextChanged {
    add => this.AddHandler(_dataContextChangedEvent, value);
    remove => this.RemoveHandler(_dataContextChangedEvent, value);
  }

  /// <summary>
  /// The object this control and its descendants bind against, as in Windows Forms (.NET 7+): ambient,
  /// so a control without one of its own returns its parent's, and <see langword="null"/> clears the
  /// own value so it inherits again. <see cref="BindingExtensions.BindDataContext{TControl, TSource}(TControl, Func{TControl, TSource, IDisposable})"/>
  /// binds against it and follows every change.
  /// </summary>
  [DesignerBrowsable(false)]
  public object? DataContext {
    get {
      for (var control = this; control is not null; control = control.Parent)
        if (control._appearance?.DataContext is { } context)
          return context;

      return null;
    }
    set {
      if (Equals(_appearance?.DataContext, value))
        return;

      var was = this.DataContext;
      (_appearance ??= new()).DataContext = value;
      if (!Equals(this.DataContext, was))
        this.RaiseDataContextChanged();
    }
  }

  /// <summary>Raises <see cref="BackColorChanged"/>; owner-drawn controls have repainted by then.</summary>
  protected virtual void OnBackColorChanged(EventArgs e) => this.RaiseEvent(_backColorChangedEvent, e);

  /// <summary>Raises <see cref="BackgroundImageChanged"/>; owner-drawn controls have repainted by then.</summary>
  protected virtual void OnBackgroundImageChanged(EventArgs e) => this.RaiseEvent(_backgroundImageChangedEvent, e);

  /// <summary>Raises <see cref="BackgroundImageLayoutChanged"/>; owner-drawn controls have repainted by then.</summary>
  protected virtual void OnBackgroundImageLayoutChanged(EventArgs e) => this.RaiseEvent(_backgroundImageLayoutChangedEvent, e);

  /// <summary>Raises <see cref="ForeColorChanged"/>.</summary>
  protected virtual void OnForeColorChanged(EventArgs e) => this.RaiseEvent(_foreColorChangedEvent, e);

  /// <summary>Raises <see cref="FontChanged"/>.</summary>
  protected virtual void OnFontChanged(EventArgs e) => this.RaiseEvent(_fontChangedEvent, e);

  /// <summary>Raises <see cref="CursorChanged"/>.</summary>
  protected virtual void OnCursorChanged(EventArgs e) => this.RaiseEvent(_cursorChangedEvent, e);

  /// <summary>Raises <see cref="EnabledChanged"/>.</summary>
  protected virtual void OnEnabledChanged(EventArgs e) => this.RaiseEvent(_enabledChangedEvent, e);

  /// <summary>Raises <see cref="VisibleChanged"/>.</summary>
  protected virtual void OnVisibleChanged(EventArgs e) => this.RaiseEvent(_visibleChangedEvent, e);

  /// <summary>Raises <see cref="DockChanged"/>.</summary>
  protected virtual void OnDockChanged(EventArgs e) => this.RaiseEvent(_dockChangedEvent, e);

  /// <summary>Raises <see cref="MarginChanged"/>.</summary>
  protected virtual void OnMarginChanged(EventArgs e) => this.RaiseEvent(_marginChangedEvent, e);

  /// <summary>Raises <see cref="PaddingChanged"/>.</summary>
  protected virtual void OnPaddingChanged(EventArgs e) => this.RaiseEvent(_paddingChangedEvent, e);

  /// <summary>Raises <see cref="TabIndexChanged"/>.</summary>
  protected virtual void OnTabIndexChanged(EventArgs e) => this.RaiseEvent(_tabIndexChangedEvent, e);

  /// <summary>Raises <see cref="TabStopChanged"/>.</summary>
  protected virtual void OnTabStopChanged(EventArgs e) => this.RaiseEvent(_tabStopChangedEvent, e);

  /// <summary>Raises <see cref="ContextMenuStripChanged"/>.</summary>
  protected virtual void OnContextMenuStripChanged(EventArgs e) => this.RaiseEvent(_contextMenuStripChangedEvent, e);

  /// <summary>Raises <see cref="ClientSizeChanged"/>.</summary>
  protected virtual void OnClientSizeChanged(EventArgs e) => this.RaiseEvent(_clientSizeChangedEvent, e);

  /// <summary>Raises <see cref="ControlAdded"/>.</summary>
  protected virtual void OnControlAdded(ControlEventArgs e) => (this.GetHandler(_controlAddedEvent) as EventHandler<ControlEventArgs>)?.Invoke(this, e);

  /// <summary>Raises <see cref="ControlRemoved"/>.</summary>
  protected virtual void OnControlRemoved(ControlEventArgs e) => (this.GetHandler(_controlRemovedEvent) as EventHandler<ControlEventArgs>)?.Invoke(this, e);

  /// <summary>Raises <see cref="MouseClick"/>.</summary>
  protected virtual void OnMouseClick(MouseEventArgs e) => (this.GetHandler(_mouseClickEvent) as EventHandler<MouseEventArgs>)?.Invoke(this, e);

  /// <summary>Raises <see cref="MouseHover"/>.</summary>
  protected virtual void OnMouseHover(EventArgs e) => this.RaiseEvent(_mouseHoverEvent, e);

  /// <summary>Raises <see cref="SystemColorsChanged"/>.</summary>
  protected virtual void OnSystemColorsChanged(EventArgs e) => this.RaiseEvent(_systemColorsChangedEvent, e);

  /// <summary>Raises <see cref="DpiChangedBeforeParent"/>.</summary>
  protected virtual void OnDpiChangedBeforeParent(EventArgs e) => this.RaiseEvent(_dpiChangedBeforeParentEvent, e);

  /// <summary>Raises <see cref="DpiChangedAfterParent"/>.</summary>
  protected virtual void OnDpiChangedAfterParent(EventArgs e) => this.RaiseEvent(_dpiChangedAfterParentEvent, e);

  /// <summary>Raises <see cref="DataContextChanged"/>.</summary>
  protected virtual void OnDataContextChanged(EventArgs e) => this.RaiseEvent(_dataContextChangedEvent, e);

  /// <summary>The effective background changed here: tell this control, then every child that inherits it.</summary>
  private void RaiseBackColorChanged() {
    this.OnBackColorChanged(EventArgs.Empty);
    if (_controls is not { } children)
      return;

    for (var i = 0; i < children.Count; ++i)
      children[i].OnParentBackColorChanged(EventArgs.Empty);
  }

  /// <summary>The parent's effective <see cref="BackColor"/> changed: a control that inherits it raises <see cref="BackColorChanged"/>, and tells its own children.</summary>
  protected virtual void OnParentBackColorChanged(EventArgs e) {
    if (_appearance is not { } state || state.BackColor.IsEmpty)
      this.RaiseBackColorChanged();
  }

  /// <summary>The background image changed here: tell this control, then every child, which shows through to it, as Windows Forms does.</summary>
  private void RaiseBackgroundImageChanged() {
    this.OnBackgroundImageChanged(EventArgs.Empty);
    if (_controls is not { } children)
      return;

    for (var i = 0; i < children.Count; ++i)
      children[i].OnParentBackgroundImageChanged(EventArgs.Empty);
  }

  /// <summary>The parent's <see cref="BackgroundImage"/> changed: raises <see cref="BackgroundImageChanged"/> here and tells the children, as Windows Forms does.</summary>
  protected virtual void OnParentBackgroundImageChanged(EventArgs e) => this.RaiseBackgroundImageChanged();

  /// <summary>The effective text colour changed here: tell this control, then every child that inherits it.</summary>
  private void RaiseForeColorChanged() {
    this.OnForeColorChanged(EventArgs.Empty);
    if (_controls is not { } children)
      return;

    for (var i = 0; i < children.Count; ++i)
      children[i].OnParentForeColorChanged(EventArgs.Empty);
  }

  /// <summary>The parent's effective <see cref="ForeColor"/> changed: a control that inherits it raises <see cref="ForeColorChanged"/>, and tells its own children.</summary>
  protected virtual void OnParentForeColorChanged(EventArgs e) {
    if (_appearance is not { } state || state.ForeColor.IsEmpty)
      this.RaiseForeColorChanged();
  }

  /// <summary>The effective font changed here: tell this control, then every child that inherits it.</summary>
  private void RaiseFontChanged() {
    this.ForgetFontHeight();
    this.OnFontChanged(EventArgs.Empty);
    this.RequestAutoSize(nameof(this.Font));
    if (_controls is not { } children)
      return;

    for (var i = 0; i < children.Count; ++i)
      children[i].OnParentFontChanged(EventArgs.Empty);
  }

  /// <summary>The parent's effective <see cref="Font"/> changed: a control that inherits it raises <see cref="FontChanged"/>, and tells its own children.</summary>
  protected virtual void OnParentFontChanged(EventArgs e) {
    if (_appearance?.Font is null)
      this.RaiseFontChanged();
  }

  /// <summary>The effective cursor changed here: tell this control, then every child that inherits it.</summary>
  private void RaiseCursorChanged() {
    this.OnCursorChanged(EventArgs.Empty);
    if (_controls is not { } children)
      return;

    for (var i = 0; i < children.Count; ++i)
      children[i].OnParentCursorChanged(EventArgs.Empty);
  }

  /// <summary>The parent's effective <see cref="Cursor"/> changed: a control that inherits it raises <see cref="CursorChanged"/>, and tells its own children.</summary>
  protected virtual void OnParentCursorChanged(EventArgs e) {
    if (_appearance?.Cursor is null)
      this.RaiseCursorChanged();
  }

  /// <summary>The effective enabled state changed here: tell this control, then every child enabled on its own.</summary>
  private void RaiseEnabledChanged() {
    this.OnEnabledChanged(EventArgs.Empty);
    if (_controls is not { } children)
      return;

    for (var i = 0; i < children.Count; ++i)
      children[i].OnParentEnabledChanged(EventArgs.Empty);
  }

  /// <summary>The parent's effective <see cref="Enabled"/> changed: a control enabled on its own raises <see cref="EnabledChanged"/>, and tells its own children.</summary>
  protected virtual void OnParentEnabledChanged(EventArgs e) {
    if (_enabled)
      this.RaiseEnabledChanged();
  }

  /// <summary>
  /// The effective visibility changed here: tell this control and — only when it came into view, the
  /// Windows Forms rule — every child that comes into view with it.
  /// </summary>
  private void RaiseVisibleChanged() {
    this.OnVisibleChanged(EventArgs.Empty);
    if (_controls is not { } children || !this.Visible)
      return;

    for (var i = 0; i < children.Count; ++i)
      children[i].OnParentVisibleChanged(EventArgs.Empty);
  }

  /// <summary>The parent came into view: a control shown in it raises <see cref="VisibleChanged"/>, and tells its own children.</summary>
  protected virtual void OnParentVisibleChanged(EventArgs e) {
    if (this.IsVisibleInParent)
      this.RaiseVisibleChanged();
  }

  /// <summary>The effective data context changed here: tell this control, then every child that inherits it.</summary>
  private void RaiseDataContextChanged() {
    this.OnDataContextChanged(EventArgs.Empty);
    if (_controls is not { } children)
      return;

    for (var i = 0; i < children.Count; ++i)
      children[i].OnParentDataContextChanged(EventArgs.Empty);
  }

  /// <summary>The parent's effective <see cref="DataContext"/> changed: a control that inherits it raises <see cref="DataContextChanged"/>, and tells its own children.</summary>
  protected virtual void OnParentDataContextChanged(EventArgs e) {
    if (_appearance?.DataContext is null)
      this.RaiseDataContextChanged();
  }

  /// <summary>Raises <see cref="SystemColorsChanged"/> on this control and its whole subtree.</summary>
  internal void RaiseSystemColorsChanged() {
    this.OnSystemColorsChanged(EventArgs.Empty);
    if (_controls is not { } children)
      return;

    for (var i = 0; i < children.Count; ++i)
      children[i].RaiseSystemColorsChanged();
  }

  /// <summary>Raises <see cref="DpiChangedBeforeParent"/> (or, with <paramref name="after"/>,
  /// <see cref="DpiChangedAfterParent"/>) on every descendant, parents before their children.</summary>
  /// <remarks>Before the <see cref="DpiChangedBeforeParent"/> pass each descendant also gets
  /// <see cref="RescaleConstantsForDpi"/> with <paramref name="oldDpi"/> and <paramref name="newDpi"/>.</remarks>
  internal void RaiseDpiChangedOnDescendants(bool after, int oldDpi = 96, int newDpi = 96) {
    if (_controls is not { } children)
      return;

    for (var i = 0; i < children.Count; ++i) {
      var child = children[i];
      if (after)
        child.OnDpiChangedAfterParent(EventArgs.Empty);
      else {
        child.RescaleConstantsForDpi(oldDpi, newDpi);
        child.OnDpiChangedBeforeParent(EventArgs.Empty);
      }

      child.RaiseDpiChangedOnDescendants(after, oldDpi, newDpi);
    }
  }

  /// <summary>
  /// The display scale changed from <paramref name="deviceDpiOld"/> to <paramref name="deviceDpiNew"/>:
  /// override to rescale DPI-dependent constants of your own (an icon size, a fixed gap). Called on the
  /// form and then on every descendant, parents first, before <see cref="DpiChangedBeforeParent"/>.
  /// Does nothing by default.
  /// </summary>
  protected virtual void RescaleConstantsForDpi(int deviceDpiOld, int deviceDpiNew) { }

  /// <summary>The arguments the next <see cref="ControlAdded"/>/<see cref="ControlRemoved"/> reuses; taken
  /// while in use, so an add inside a handler gets fresh ones instead of clobbering the outer handler's.</summary>
  [ThreadStatic]
  private static ControlEventArgs? _spareControlArgs;

  /// <summary>Raises <see cref="ControlAdded"/> for a child <see cref="ControlCollection"/> just took in.</summary>
  internal void RaiseControlAdded(Control child) => this.RaiseControlEvent(child, added: true);

  /// <summary>Raises <see cref="ControlRemoved"/> for a child <see cref="ControlCollection"/> just let go.</summary>
  internal void RaiseControlRemoved(Control child) => this.RaiseControlEvent(child, added: false);

  /// <summary>
  /// Calls <see cref="OnControlAdded"/> or <see cref="OnControlRemoved"/> — always, so an override runs
  /// whether or not anybody subscribed — on reused arguments, so building a form allocates nothing for it.
  /// </summary>
  private void RaiseControlEvent(Control child, bool added) {
    var e = _spareControlArgs ?? new ControlEventArgs(null);
    _spareControlArgs = null;
    e.Reset(child);
    try {
      if (added)
        this.OnControlAdded(e);
      else
        this.OnControlRemoved(e);
    } finally {
      e.Reset(null);
      _spareControlArgs = e;
    }
  }

  /// <summary>
  /// Raises <see cref="Paint"/> after the owner-drawn paint, on the same arguments; reading the handler
  /// allocates nothing, so a control nobody draws over keeps the paint path allocation-free.
  /// </summary>
  internal void RaisePaintEvent(PaintEventArgs e) => (this.GetHandler(_paintEvent) as EventHandler<PaintEventArgs>)?.Invoke(this, e);

  /// <summary>
  /// A button pressed on this control came up (owner-drawn input path, after the control handled the
  /// release): raises <see cref="MouseClick"/> when the release is over the control and does not complete
  /// a double-click. A <paramref name="refused"/> press, one validation kept the focus from, raises nothing.
  /// </summary>
  internal void RaiseMouseClick(MouseEventArgs e, bool refused) {
    if (_pointer is not { } relay)
      return;

    if (relay.DoubleClicked) {
      relay.DoubleClicked = false;
      return;
    }

    if (!refused && e.X >= 0 && e.Y >= 0 && e.X < this.Width && e.Y < this.Height)
      this.OnMouseClick(e);
  }

  /// <summary>
  /// The ambient values a reparent can change, read from the explicitly set values up the parent chain
  /// rather than from the theme — so realizing on the way in, or unrealizing on the way out, does not read
  /// as a change of colour or font.
  /// </summary>
  internal readonly record struct AmbientState(Font? Font, Color ForeColor, Color BackColor, bool RightToLeft, bool Mirrored, bool Enabled, bool Visible, object? DataContext);

  /// <summary>Reads the <see cref="AmbientState"/> before a reparent.</summary>
  internal AmbientState CaptureAmbient()
      => new(this.GetAmbientFont(), this.GetAmbientForeColor(), this.GetAmbientBackColor(), this.IsRightToLeft, this.IsMirrored, this.Enabled, this.Visible, this.DataContext);

  /// <summary>
  /// Raises the changed events of every ambient value that differs between <paramref name="before"/> and
  /// <paramref name="after"/>, in the Windows Forms order (enabled, visible, font, colours, direction,
  /// then the data context). Visibility that only reappears because the control left a hidden parent is
  /// not reported, as in Windows Forms.
  /// </summary>
  internal void RaiseAmbientChanges(in AmbientState before, in AmbientState after) {
    if (before.Enabled != after.Enabled)
      this.RaiseEnabledChanged();

    if (before.Visible != after.Visible && !(after.Visible && this.Parent is null && this is not Form))
      this.RaiseVisibleChanged();

    if (before.Font != after.Font)
      this.RaiseFontChanged();

    if (before.ForeColor != after.ForeColor)
      this.RaiseForeColorChanged();

    if (before.BackColor != after.BackColor)
      this.RaiseBackColorChanged();

    if (before.RightToLeft != after.RightToLeft)
      this.NotifyRightToLeftChanged();
    else if (before.Mirrored != after.Mirrored)
      this.ReapplyMirroring();

    if (!Equals(before.DataContext, after.DataContext))
      this.RaiseDataContextChanged();
  }

  /// <summary>The pointer moved over the control: arm the hover timer unless the hover was reported since it entered.</summary>
  private void TrackHover() {
    if (_pointer is { Hovered: false } relay && relay.Events?.Contains(_mouseHoverEvent) == true)
      HoverTracker.Arm(this);
  }

  /// <summary>The pointer left: the next entry may hover again.</summary>
  private void EndHover() {
    if (_pointer is { } relay)
      relay.Hovered = false;

    HoverTracker.Cancel(this);
  }

  /// <summary>The hover time elapsed with the pointer still inside: report it, once per entry.</summary>
  private void CompleteHover() {
    if (_pointer is not { Inside: true, Hovered: false } relay)
      return;

    relay.Hovered = true;
    this.OnMouseHover(EventArgs.Empty);
  }

  /// <summary>
  /// The one hover timer every control shares — only one control can be under the pointer at a time, so a
  /// timer per control would be waste. Re-armed by every move, as the platform's hover tracking is.
  /// </summary>
  private static class HoverTracker {
    private static Timer? _timer;
    private static Backends.IPlatformBackend? _timerBackend;
    private static Control? _control;

    public static void Arm(Control control) {
      if (control._backend is not { } backend)
        return;

      if (!ReferenceEquals(_timerBackend, backend)) {
        _timer?.Dispose();
        _timer = new(backend) { Interval = MouseHoverTime };
        _timer.Tick += OnTick;
        _timerBackend = backend;
      }

      _control = control;
      _timer!.Stop();
      _timer.Start();
    }

    public static void Cancel(Control control) {
      if (!ReferenceEquals(_control, control))
        return;

      _control = null;
      _timer?.Stop();
    }

    private static void OnTick(object? sender, EventArgs e) {
      _timer?.Stop();
      var control = _control;
      _control = null;
      control?.CompleteHover();
    }
  }
}
