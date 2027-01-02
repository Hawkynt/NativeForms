using System.Drawing;
using System.Windows.Input;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// What <see cref="Button"/>, <see cref="CheckBox"/> and <see cref="RadioButton"/> share: the caption with its
/// mnemonic, the image (direct or from an <see cref="ImageList"/>) and how it sits beside the caption, the face
/// style with its flat colours, and the MVVM command a click executes.
/// </summary>
/// <remarks>
/// Every property here that no platform widget can express — a flat or popup face, a caption aligned anywhere
/// but where the widget puts it, an ellipsised caption — is part of the promotion gate (PRD §12): setting it
/// moves the control to its painted half, drawn in the platform's theme, and clearing it moves it back. The
/// rarely set members live in one lazily created part, so a button that never touches them pays a single
/// null reference.
/// </remarks>
public abstract class ButtonBase : OwnerDrawnControl {
  /// <summary>The Windows Forms default of 75×23 — the Windows Forms button size.</summary>
  protected override Size DefaultSize => new(75, 23);

  /// <summary>It is not typed into: a plain letter goes to the mnemonics.</summary>
  protected override bool IsInputChar(char charCode) => false;

  /// <inheritdoc/>
  private protected override bool ClicksOnRelease(Keys key) => key == Keys.Space;

  internal override bool HasAccessiblePress => true;

  private const byte _LiteralAmpersands = 1;
  private const byte _Pressed = 2;
  private const byte _Hovered = 4;
  private const byte _Default = 8;

  private byte _flags;
  private ButtonState? _state;

  /// <summary>The rarely set members, allocated on the first write that leaves a default.</summary>
  private protected sealed class ButtonState {
    public ContentAlignment ImageAlign = ContentAlignment.MiddleCenter;
    public TextImageRelation TextImageRelation = TextImageRelation.ImageBeforeText;
    public FlatStyle FlatStyle;
    public ContentAlignment? TextAlign;
    public bool AutoEllipsis;
    public ImageList? ImageList;
    public int ImageIndex = -1;
    public string? ImageKey;
    public ICommand? Command;
    public object? CommandParameter;
    public Control? CommandTarget;
    public EventHandler? CommandChanged;
    public EventHandler? CommandParameterChanged;
    public EventHandler? CommandCanExecuteChanged;
    public Color FlatBorderColor;
    public int FlatBorderSize = 1;
    public Color FlatMouseDownBackColor;
    public Color FlatMouseOverBackColor;
    public Color FlatCheckedBackColor;

    // Button only.
    public Button.Repeater? Repeater;

    // CheckBox and RadioButton only.
    public Appearance Appearance;
    public bool ManualCheck;
    public ContentAlignment? CheckAlign;
    public EventHandler? AppearanceChanged;
  }

  /// <summary>The lazily created part, made on first use.</summary>
  private protected ButtonState State => _state ??= new();

  /// <summary>The lazily created part, or <see langword="null"/> while every member is at its default.</summary>
  private protected ButtonState? StateOrNull => _state;

  /// <summary>Interpret a single ampersand as an Alt access key and two as one literal ampersand.</summary>
  public bool UseMnemonic {
    get => (_flags & _LiteralAmpersands) == 0;
    set {
      if (this.UseMnemonic == value)
        return;

      _flags = value ? (byte)(_flags & ~_LiteralAmpersands) : (byte)(_flags | _LiteralAmpersands);
      this.Peer?.SetText(this.PeerCaption);
      this.PushAccessibility();
      this.RequestAutoSize(nameof(this.UseMnemonic));
      this.Invalidate();
    }
  }

  /// <inheritdoc/>
  internal override bool TextHasMnemonic => this.UseMnemonic;

  /// <inheritdoc/>
  private protected override string PeerCaption => this.UseMnemonic ? this.Text : this.Text.Replace("&", "&&", StringComparison.Ordinal);

  // --- Image -------------------------------------------------------------------------------------

  /// <summary>
  /// The image shown with the caption, or <see langword="null"/> for none. Takes precedence over an
  /// <see cref="ImageList"/> entry.
  /// </summary>
  public IImage? Image {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.UpdateImageAnimation();
      this.OnImageChanged();
    }
  }

  /// <inheritdoc/>
  private protected override IImage? AnimatedImageSlot => this.Image;

  /// <summary>
  /// The list <see cref="ImageIndex"/> and <see cref="ImageKey"/> pick from when no <see cref="Image"/> is set.
  /// </summary>
  public ImageList? ImageList {
    get => _state?.ImageList;
    set {
      if (ReferenceEquals(_state?.ImageList, value))
        return;

      this.BindImageListAnimation(_state?.ImageList, value);
      this.State.ImageList = value;
      this.OnImageChanged();
    }
  }

  /// <summary>
  /// The index of the image in <see cref="ImageList"/>, or -1 for none. Setting it clears
  /// <see cref="ImageKey"/>, as in Windows Forms.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is below -1.</exception>
  public int ImageIndex {
    get => _state?.ImageIndex ?? -1;
    set {
      ArgumentOutOfRangeException.ThrowIfLessThan(value, -1);
      if (this.ImageIndex == value && this.ImageKey is null)
        return;

      var state = this.State;
      state.ImageIndex = value;
      state.ImageKey = null;
      this.OnImageChanged();
    }
  }

  /// <summary>
  /// The key of the image in <see cref="ImageList"/>, or <see langword="null"/> for none. Setting it resets
  /// <see cref="ImageIndex"/> to -1, as in Windows Forms.
  /// </summary>
  public string? ImageKey {
    get => _state?.ImageKey;
    set {
      if (string.IsNullOrEmpty(value))
        value = null;
      if (this.ImageKey == value && this.ImageIndex == -1)
        return;

      var state = this.State;
      state.ImageKey = value;
      state.ImageIndex = -1;
      this.OnImageChanged();
    }
  }

  /// <summary>
  /// Where the image anchors within the face when it has the face to itself or is laid over the caption
  /// (<see cref="TextImageRelation.Overlay"/>). Defaults to <see cref="ContentAlignment.MiddleCenter"/>.
  /// </summary>
  public ContentAlignment ImageAlign {
    get => _state?.ImageAlign ?? ContentAlignment.MiddleCenter;
    set {
      if (this.ImageAlign == value)
        return;

      this.State.ImageAlign = value;
      this.OnContentLayoutChanged();
    }
  }

  /// <summary>
  /// How image and caption share the face. With <see cref="TextImageRelation.Overlay"/> the image follows
  /// <see cref="ImageAlign"/> and the caption <see cref="TextAlign"/> independently; the other four stack the
  /// two into one block, anchored by <see cref="TextAlign"/>.
  /// </summary>
  public TextImageRelation TextImageRelation {
    get => _state?.TextImageRelation ?? TextImageRelation.ImageBeforeText;
    set {
      if (this.TextImageRelation == value)
        return;

      this.State.TextImageRelation = value;
      this.RequestAutoSize(nameof(this.TextImageRelation));
      this.OnContentLayoutChanged();
    }
  }

  // --- Caption -----------------------------------------------------------------------------------

  /// <summary>
  /// Where the caption sits. The default is where the platform's widget puts it (centred on a push button,
  /// left of centre beside a check glyph); any other value is outside what the widget can express, so the
  /// control is painted instead (PRD §12).
  /// </summary>
  public ContentAlignment TextAlign {
    get => _state?.TextAlign ?? this.DefaultTextAlign;
    set {
      if (this.TextAlign == value)
        return;

      this.State.TextAlign = value;
      this.ReconsiderPromotion();
      this.Invalidate();
    }
  }

  /// <summary>Where <see cref="TextAlign"/> puts the caption until it is set.</summary>
  private protected virtual ContentAlignment DefaultTextAlign => ContentAlignment.MiddleCenter;

  /// <summary>
  /// Whether a caption wider than the face ends in an ellipsis instead of being clipped. No platform button
  /// ellipsises its caption, so this paints the control (PRD §12).
  /// </summary>
  public bool AutoEllipsis {
    get => _state?.AutoEllipsis ?? false;
    set {
      if (this.AutoEllipsis == value)
        return;

      this.State.AutoEllipsis = value;
      this.ReconsiderPromotion();
      this.Invalidate();
    }
  }

  // --- Face --------------------------------------------------------------------------------------

  /// <summary>
  /// How the face is drawn. <see cref="FlatStyle.Standard"/> and <see cref="FlatStyle.System"/> are the
  /// platform's own control and keep the widget; <see cref="FlatStyle.Flat"/> and <see cref="FlatStyle.Popup"/>
  /// are faces no platform offers, so they are painted in the desktop's own colours (PRD §12), with the
  /// <c>Flat…</c> colours where they are set.
  /// </summary>
  public FlatStyle FlatStyle {
    get => _state?.FlatStyle ?? FlatStyle.Standard;
    set {
      if (this.FlatStyle == value)
        return;

      this.State.FlatStyle = value;
      this.ReconsiderPromotion();
      this.Invalidate();
    }
  }

  /// <summary>
  /// The frame a <see cref="FlatStyle.Flat"/> face carries at all times, or <see cref="Color.Empty"/> (the
  /// default) for none until the face is pressed. Windows Forms' <c>FlatAppearance.BorderColor</c>.
  /// </summary>
  public Color FlatBorderColor {
    get => _state?.FlatBorderColor ?? Color.Empty;
    set {
      if (this.FlatBorderColor == value)
        return;

      this.State.FlatBorderColor = value;
      this.Invalidate();
    }
  }

  /// <summary>The width in pixels of <see cref="FlatBorderColor"/>'s frame; 0 draws none. Defaults to 1.</summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
  public int FlatBorderSize {
    get => _state?.FlatBorderSize ?? 1;
    set {
      ArgumentOutOfRangeException.ThrowIfNegative(value);
      if (this.FlatBorderSize == value)
        return;

      this.State.FlatBorderSize = value;
      this.Invalidate();
    }
  }

  /// <summary>The fill of a flat or popup face while it is pressed, or <see cref="Color.Empty"/> for the theme's.</summary>
  public Color FlatMouseDownBackColor {
    get => _state?.FlatMouseDownBackColor ?? Color.Empty;
    set {
      if (this.FlatMouseDownBackColor == value)
        return;

      this.State.FlatMouseDownBackColor = value;
      this.Invalidate();
    }
  }

  /// <summary>The fill of a flat or popup face under the pointer, or <see cref="Color.Empty"/> for none.</summary>
  public Color FlatMouseOverBackColor {
    get => _state?.FlatMouseOverBackColor ?? Color.Empty;
    set {
      if (this.FlatMouseOverBackColor == value)
        return;

      this.State.FlatMouseOverBackColor = value;
      this.Invalidate();
    }
  }

  /// <summary>
  /// The fill of a flat or popup check box or radio button drawn as a button (<see cref="Appearance.Button"/>)
  /// while it is checked, or <see cref="Color.Empty"/> for the theme's.
  /// </summary>
  public Color FlatCheckedBackColor {
    get => _state?.FlatCheckedBackColor ?? Color.Empty;
    set {
      if (this.FlatCheckedBackColor == value)
        return;

      this.State.FlatCheckedBackColor = value;
      this.Invalidate();
    }
  }

  // --- Command -----------------------------------------------------------------------------------

  /// <summary>
  /// The MVVM command a click executes (with <see cref="CommandParameter"/>): any <see cref="ICommand"/>,
  /// the toolkit's <see cref="ComponentModel.RelayCommand"/> included. Attaching one puts
  /// <see cref="Control.Enabled"/> under its guard: <see cref="ICommand.CanExecute"/> is applied at once and
  /// again on every <see cref="ICommand.CanExecuteChanged"/>. Setting <see langword="null"/> detaches the
  /// subscription and leaves <see cref="Control.Enabled"/> at its last value.
  /// </summary>
  public ICommand? Command {
    get => _state?.Command;
    set {
      var previous = _state?.Command;
      if (ReferenceEquals(previous, value))
        return;

      if (previous is not null)
        previous.CanExecuteChanged -= this.OnCommandGuardChanged;

      this.State.Command = value;
      if (value is not null) {
        value.CanExecuteChanged += this.OnCommandGuardChanged;
        this.Enabled = this.CanRun(value);
      }

      this.OnCommandChanged(EventArgs.Empty);
    }
  }

  /// <summary>The argument handed to <see cref="Command"/>'s guard and execute delegates. Changing it re-queries the guard.</summary>
  public object? CommandParameter {
    get => _state?.CommandParameter;
    set {
      if (Equals(_state?.CommandParameter, value))
        return;

      this.State.CommandParameter = value;
      if (this.Command is { } command)
        this.Enabled = this.CanRun(command);

      this.OnCommandParameterChanged(EventArgs.Empty);
    }
  }

  /// <summary>
  /// The control a <see cref="ComponentModel.RoutedCommand"/> in <see cref="Command"/> starts at, such as the text box a button
  /// copies from; the button itself without one. Other commands do not use it. Changing it re-queries the guard.
  /// </summary>
  public Control? CommandTarget {
    get => _state?.CommandTarget;
    set {
      if (ReferenceEquals(this.CommandTarget, value))
        return;

      this.State.CommandTarget = value;
      if (this.Command is { } command)
        this.Enabled = this.CanRun(command);
    }
  }

  /// <summary>Raised when <see cref="Command"/> changes.</summary>
  public event EventHandler? CommandChanged {
    add => this.State.CommandChanged += value;
    remove {
      if (_state is { } state)
        state.CommandChanged -= value;
    }
  }

  /// <summary>Raised when <see cref="CommandParameter"/> changes.</summary>
  public event EventHandler? CommandParameterChanged {
    add => this.State.CommandParameterChanged += value;
    remove {
      if (_state is { } state)
        state.CommandParameterChanged -= value;
    }
  }

  /// <summary>Raised when <see cref="Command"/> reports that its guard may answer differently, after
  /// <see cref="Control.Enabled"/> has followed it.</summary>
  public event EventHandler? CommandCanExecuteChanged {
    add => this.State.CommandCanExecuteChanged += value;
    remove {
      if (_state is { } state)
        state.CommandCanExecuteChanged -= value;
    }
  }

  /// <summary>Raises <see cref="CommandChanged"/>.</summary>
  protected virtual void OnCommandChanged(EventArgs e) => _state?.CommandChanged?.Invoke(this, e);

  /// <summary>Raises <see cref="CommandParameterChanged"/>.</summary>
  protected virtual void OnCommandParameterChanged(EventArgs e) => _state?.CommandParameterChanged?.Invoke(this, e);

  /// <summary>Raises <see cref="CommandCanExecuteChanged"/>.</summary>
  protected virtual void OnCommandCanExecuteChanged(EventArgs e) => _state?.CommandCanExecuteChanged?.Invoke(this, e);

  /// <summary>The guard's answer may have changed; re-apply it to <see cref="Control.Enabled"/>.</summary>
  private void OnCommandGuardChanged(object? sender, EventArgs e) {
    if (this.Command is { } command)
      this.Enabled = this.CanRun(command);

    this.OnCommandCanExecuteChanged(EventArgs.Empty);
  }

  /// <summary>Raises <see cref="Control.Click"/>, then asks for <see cref="Command"/> through <see cref="OnRequestCommandExecute"/>.</summary>
  protected override void OnClick(EventArgs e) {
    base.OnClick(e);
    this.OnRequestCommandExecute(e);
  }

  /// <summary>
  /// Executes <see cref="Command"/> with <see cref="CommandParameter"/> when its guard agrees; a click calls it after
  /// <see cref="Control.Click"/>, as Windows Forms' <c>ButtonBase.OnRequestCommandExecute</c>. Override it to run the
  /// command another way, or not at all.
  /// </summary>
  /// <param name="e">The click's arguments.</param>
  protected virtual void OnRequestCommandExecute(EventArgs e) {
    var command = this.Command;
    if (command is not null && this.CanRun(command))
      ComponentModel.CommandRouting.Execute(command, this.CommandParameter, this.CommandTarget ?? this);
  }

  private bool CanRun(ICommand command) => ComponentModel.CommandRouting.CanExecute(command, this.CommandParameter, this.CommandTarget ?? this);

  // --- Check box and radio button members, stored here ---------------------------------------------

  private protected Appearance CheckAppearance {
    get => _state?.Appearance ?? Appearance.Normal;
    set {
      if (!System.Enum.IsDefined(value))
        throw new ArgumentOutOfRangeException(nameof(value), value, null);
      if (this.CheckAppearance == value)
        return;

      this.State.Appearance = value;
      this.ReconsiderPromotion();
      this.Invalidate();
      this.OnCheckAppearanceChanged(EventArgs.Empty);
    }
  }

  private protected bool CheckAutomatically {
    get => !(_state?.ManualCheck ?? false);
    set {
      if (this.CheckAutomatically == value)
        return;

      this.State.ManualCheck = !value;
      this.ReconsiderPromotion();
    }
  }

  private protected ContentAlignment CheckGlyphAlign {
    get => _state?.CheckAlign ?? ContentAlignment.MiddleLeft;
    set {
      if (this.CheckGlyphAlign == value)
        return;

      this.State.CheckAlign = value;
      this.ReconsiderPromotion();
      this.Invalidate();
    }
  }

  private protected void AddAppearanceChanged(EventHandler? handler) => this.State.AppearanceChanged += handler;

  private protected void RemoveAppearanceChanged(EventHandler? handler) {
    if (_state is { } state)
      state.AppearanceChanged -= handler;
  }

  /// <summary>Raises the subclass's <c>AppearanceChanged</c>.</summary>
  private protected virtual void OnCheckAppearanceChanged(EventArgs e) => _state?.AppearanceChanged?.Invoke(this, e);

  // --- Promotion ---------------------------------------------------------------------------------

  /// <summary>What <see cref="Control.IsNativeWidget"/> would be if the peer were built right now.</summary>
  private protected abstract bool WouldBeNative(IPlatformBackend? backend);

  /// <summary>Whether a member asks for a face no platform widget draws: a flat or popup style, an aligned or
  /// ellipsised caption, a background image.</summary>
  private protected bool HasPaintedFace
      => this.FlatStyle is FlatStyle.Flat or FlatStyle.Popup || this.AutoEllipsis || this.TextAlign != this.DefaultTextAlign
      || this.BackgroundImage is not null;

  /// <inheritdoc/>
  /// <remarks>A platform button cannot paint a background image, so gaining or losing one moves the
  /// control between the widget and the canvas.</remarks>
  private protected override void OnBackgroundImageSettingsChanged() {
    this.ReconsiderPromotion();
    base.OnBackgroundImageSettingsChanged();
  }

  /// <inheritdoc/>
  /// <remarks>No platform button shows a colour of its own on its face, so setting or clearing <see cref="Control.BackColor"/>
  /// moves the control too.</remarks>
  private protected override void OnAppearanceChanged() {
    this.ReconsiderPromotion();
    base.OnAppearanceChanged();
  }

  /// <summary>Moves the control between the widget and the canvas when a property change crossed the gate.
  /// The swap runs both ways and is invisible to the application.</summary>
  private protected void ReconsiderPromotion() {
    if (this.IsRealized && this.IsNativeWidget != this.WouldBeNative(this.Backend))
      this.RerealizePeer();
  }

  /// <summary>The image, its list entry or its placement changed: hand it to the widget if there is one.</summary>
  private protected virtual void PushImage() { }

  private void OnImageChanged() {
    this.ReconsiderPromotion();
    this.PushImage();
    this.RequestAutoSize(nameof(this.Image));
    this.Invalidate();
  }

  private void OnContentLayoutChanged() {
    this.PushImage();
    this.Invalidate();
  }

  /// <summary>Whether there is an image to show: <see cref="Image"/>, or an <see cref="ImageList"/> entry.</summary>
  private protected bool HasImage => this.Image is not null || this.ListImageIndex >= 0;

  /// <summary>The size of the image an auto-sized face measures: <see cref="Image"/>, else the
  /// <see cref="ImageList"/> entry's, else none.</summary>
  private protected Size ContentImageSize
      => this.Image is { } image ? new(image.Width, image.Height)
        : this.ListImageIndex >= 0 ? this.ImageList!.ImageSize
        : Size.Empty;

  /// <summary>The <see cref="ImageList"/> entry to show, or -1.</summary>
  private int ListImageIndex
      => _state is { ImageList: { } images } state && ImageList.ResolveIndex(images, state.ImageIndex, state.ImageKey) is var index && index < images.Count
          ? index
          : -1;

  /// <summary>The image a widget is handed: <see cref="Image"/>'s current frame, or the list entry at the backend's scale.</summary>
  private protected IImage? ResolveImage(IPlatformBackend? backend) {
    if (this.Image is { } image)
      return this.CurrentFrameOf(image);

    var index = this.ListImageIndex;
    if (index < 0 || backend is null)
      return null;

    var images = _state!.ImageList!;
    return images.GetImage(index, backend, images.SizeAt(backend.GetDpiScale()), this.Theme, ImageDrawState.Normal);
  }

  // --- A platform widget that cannot take the theme ------------------------------------------------

  /// <summary>
  /// Paints the control's face onto its platform widget, for a backend whose widget cannot wear the application's theme
  /// (#1208): the painted twin's, in the state the widget is in, over the background the widget has erased. It is not
  /// <see cref="OwnerDrawnControl.OnPaint"/>, which a native widget never runs.
  /// </summary>
  /// <param name="e">The widget's surface.</param>
  /// <param name="hovered">Whether the widget shows the pointer over it.</param>
  /// <param name="pressed">Whether the widget is held down.</param>
  /// <param name="focused">Whether the widget has the focus and shows it.</param>
  internal void PaintWidgetFace(PaintEventArgs e, bool hovered, bool pressed, bool focused) {
    var flags = _flags;
    var theme = this.SwapTheme();
    this.SetFlag(_Hovered, hovered);
    this.SetFlag(_Pressed, pressed);
    try {
      this.PaintFace(e, focused);
    } finally {
      _flags = flags;
      this.SwapTheme(theme);
    }
  }

  /// <summary>Paints what is over the background: glyph, face and content, and the focus ring when <paramref name="focused"/>.</summary>
  private protected virtual void PaintFace(PaintEventArgs e, bool focused) { }

  /// <summary>The focus ring of a check or radio glyph: around the caption, in the part of the face it has.</summary>
  private protected void PaintCaptionFocus(IGraphics g, Rectangle content) {
    var caption = this.UseMnemonic ? Mnemonics.Strip(this.Text) : this.Text;
    if (caption.Length == 0)
      return;

    var align = this.IsRightToLeft ? RtlLayout.Mirror(this.TextAlign) : this.TextAlign;
    var ring = Rectangle.Inflate(ContentLayout.Anchor(content, g.MeasureText(caption, this.Font), align), 1, 1);
    GlyphRenderer.DrawFocusRing(g, this.Theme, Rectangle.Intersect(ring, new(0, 0, this.Width, this.Height)));
  }

  // --- Pointer -----------------------------------------------------------------------------------

  /// <summary>Whether a press that started on the control is still down.</summary>
  private protected bool IsPressed => (_flags & _Pressed) != 0;

  /// <summary>Whether the pointer is over the control.</summary>
  private protected bool IsHovered => (_flags & _Hovered) != 0;

  /// <summary>Whether the face changes with the pointer, so a hover or press needs a repaint.</summary>
  private protected virtual bool FaceTracksPointer => true;

  /// <summary>Whether a release only clicks after a press on the control; a check glyph also takes a bare release.</summary>
  private protected virtual bool ClickNeedsPress => true;

  /// <summary>Whether a press on the control has clicked already, so its release does not.</summary>
  private protected virtual bool ClicksOnPress => false;

  /// <summary>Shows the face pressed or at rest.</summary>
  private protected void SetPressed(bool pressed) {
    if (this.IsPressed == pressed)
      return;

    this.SetFlag(_Pressed, pressed);
    this.Invalidate();
  }

  private void SetFlag(byte flag, bool on) => _flags = on ? (byte)(_flags | flag) : (byte)(_flags & ~flag);

  /// <summary>
  /// Whether the button shows as its form's default button, the one Enter works, as Windows Forms'
  /// <c>ButtonBase.IsDefault</c>. The form sets it through <see cref="Button.NotifyDefault"/>; setting it repaints the face.
  /// </summary>
  protected internal bool IsDefault {
    get => (_flags & _Default) != 0;
    set {
      if (this.IsDefault == value)
        return;

      this.SetFlag(_Default, value);
      this.OnIsDefaultChanged();
    }
  }

  /// <summary><see cref="IsDefault"/> changed: the painted face draws the emphasis itself.</summary>
  private protected virtual void OnIsDefaultChanged() => this.Invalidate();

  /// <summary>
  /// Forgets a press and the pointer over the face and repaints it at rest, as Windows Forms'
  /// <c>ButtonBase.ResetFlagsandPaint</c>: for a derived button that takes the pointer away itself, as a drop-down does.
  /// </summary>
  protected internal void ResetFlagsandPaint() {
    this.SetFlag(_Pressed | _Hovered, false);
    this.Invalidate();
  }

  /// <inheritdoc/>
  protected override void OnMouseDown(MouseEventArgs e) {
    if (e.Button != MouseButtons.Left)
      return;

    this.SetFlag(_Pressed, true);
    if (this.FaceTracksPointer)
      this.Invalidate();
  }

  /// <inheritdoc/>
  protected override void OnMouseUp(MouseEventArgs e) {
    if (e.Button != MouseButtons.Left)
      return;

    var pressed = this.IsPressed;
    if (!pressed && this.ClickNeedsPress)
      return;

    this.SetFlag(_Pressed, false);
    if (pressed && this.FaceTracksPointer)
      this.Invalidate();

    // A press that wandered off the face before it was released is a cancelled click, which is what every
    // platform button does and what a user expects to be able to do.
    if (!this.ClicksOnPress && HitTest.ClientContains(this, e.Location))
      this.OnUserClick();
  }

  /// <inheritdoc/>
  protected override void OnMouseMove(MouseEventArgs e) {
    if (this.IsHovered)
      return;

    this.SetFlag(_Hovered, true);
    if (this.FaceTracksPointer)
      this.Invalidate();
  }

  /// <inheritdoc/>
  protected override void OnMouseLeave(EventArgs e) {
    if (!this.IsPressed && !this.IsHovered)
      return;

    this.SetFlag(_Pressed | _Hovered, false);
    if (this.FaceTracksPointer)
      this.Invalidate();
  }

  // --- Painting ----------------------------------------------------------------------------------

  /// <summary>
  /// Paints a push-button face over the whole control: the platform's frame (none for a resting flat face,
  /// one under the pointer for popup), the <c>Flat…</c> colours where the style is flat or popup, and the
  /// pressed fill while it is held or <paramref name="checked"/>.
  /// </summary>
  /// <remarks>A <see cref="Control.BackColor"/> of its own is the face, as in Windows Forms, and moves toward the caption's
  /// colour under the pointer and while held or checked. One inherited from the parent leaves the theme's face.</remarks>
  /// <returns>The colour the caption takes on this face: the theme's selection text over its selection fill,
  /// else <see cref="Control.ForeColor"/>, and the disabled text colour while disabled.</returns>
  private protected Color PaintButtonFace(IGraphics g, bool @checked) {
    var theme = this.Theme;
    var face = new Rectangle(0, 0, this.Width, this.Height);
    g.FillRectangle(this.Parent?.BackColor ?? theme.ControlBackground, new Rectangle(0, 0, this.Width, this.Height));

    var style = this.FlatStyle;
    var flat = style is FlatStyle.Flat or FlatStyle.Popup;
    var pressed = this.IsPressed;
    var hovered = this.IsHovered;
    var state = _state;

    var own = pressed ? FlatColor(flat, state?.FlatMouseDownBackColor)
        : @checked ? FlatColor(flat, state?.FlatCheckedBackColor)
        : hovered ? FlatColor(flat, state?.FlatMouseOverBackColor)
        : null;
    if (own is null && this.OwnFaceColor is { IsEmpty: false } backColor)
      own = this.OwnFace(backColor, pressed || @checked ? 20 : hovered ? 10 : 0);
    var selected = own is null && (pressed || @checked);
    var fill = selected ? theme.SelectionBackground : own;

    // Flat carries no frame at all; Popup wears one only while the pointer is on it, which is the whole
    // difference between the two. A press draws the frame either way: without it a pressed flat button is
    // a rectangle that changed colour, and nothing says it is a button being held. A flat face with its own
    // border colour wears that instead, at all times.
    var border = style == FlatStyle.Flat && state is { FlatBorderColor.IsEmpty: false } ? state : null;
    var framed = border is null && style switch {
      FlatStyle.Flat => pressed,
      FlatStyle.Popup => pressed || hovered,
      _ => true,
    };

    if (framed)
      GlyphRenderer.DrawButtonFace(g, theme, face, this.Enabled, fill);
    else
      g.FillRectangle(fill ?? theme.ControlBackground, face);

    // On the face, inside the frame: Windows Forms paints a button's background image over its fill.
    if (this.BackgroundImage is not null) {
      var inner = Rectangle.Inflate(face, -1, -1);
      this.PaintBackgroundImage(g, inner, inner);
    }

    if (border is { FlatBorderSize: > 0 })
      g.DrawRectangle(border.FlatBorderColor, face, border.FlatBorderSize);

    return !this.Enabled ? theme.DisabledText : selected ? theme.SelectionText : this.ForeColor;
  }

  /// <summary>The gap between a check glyph and the caption.</summary>
  private protected const int _GlyphGap = 6;

  /// <summary>
  /// Places a check glyph of <paramref name="size"/> within <paramref name="client"/> per the check
  /// alignment, mirrored for right-to-left, and returns what is left for the caption: the side away from
  /// the glyph, the part above or below a glyph centred at the top or bottom, or the whole face for a glyph
  /// in the middle, which the caption is laid over.
  /// </summary>
  private protected Rectangle LayOutGlyph(Rectangle client, int size, out Rectangle glyph) {
    var align = this.IsRightToLeft ? RtlLayout.Mirror(this.CheckGlyphAlign) : this.CheckGlyphAlign;
    glyph = ContentLayout.Anchor(client, new Size(size, size), align);
    if (glyph.Y < client.Y)
      glyph.Y = client.Y; // a face shorter than the glyph keeps it at the top rather than above it

    return align switch {
      ContentAlignment.TopLeft or ContentAlignment.MiddleLeft or ContentAlignment.BottomLeft
          => new(glyph.Right + _GlyphGap, client.Y, Math.Max(0, client.Right - glyph.Right - _GlyphGap), client.Height),
      ContentAlignment.TopRight or ContentAlignment.MiddleRight or ContentAlignment.BottomRight
          => new(client.X, client.Y, Math.Max(0, glyph.X - _GlyphGap - client.X), client.Height),
      ContentAlignment.TopCenter => new(client.X, glyph.Bottom + _GlyphGap, client.Width, Math.Max(0, client.Bottom - glyph.Bottom - _GlyphGap)),
      ContentAlignment.BottomCenter => new(client.X, client.Y, client.Width, Math.Max(0, glyph.Y - _GlyphGap - client.Y)),
      _ => client,
    };
  }

  /// <summary>The fill of a flat check glyph: the pressed or hover colour where one is set, else the theme's.</summary>
  private protected Color? FlatGlyphFill
      => this.IsPressed ? FlatColor(true, _state?.FlatMouseDownBackColor)
      : this.IsHovered ? FlatColor(true, _state?.FlatMouseOverBackColor)
      : null;

  /// <summary>The frame of a flat check glyph: <see cref="FlatBorderColor"/> where it is set, else the theme's.</summary>
  private protected Color? FlatGlyphBorder => FlatColor(true, _state?.FlatBorderColor);

  /// <summary>The back colour set on the button itself, which its face shows; the platform draws one of <see cref="FlatStyle.System"/> without it.</summary>
  private protected Color OwnFaceColor => this.FlatStyle == FlatStyle.System ? Color.Empty : this.ExplicitBackColor;

  /// <summary>The own back colour <paramref name="percent"/> of the way to the caption's; a see-through one lies on the parent's.</summary>
  private Color OwnFace(Color face, int percent) {
    if (face.A < 255)
      face = Mix(this.Parent?.BackColor ?? this.Theme.ControlBackground, face, face.A * 100 / 255);
    return percent == 0 ? face : Mix(face, this.ForeColor, percent);

    static Color Mix(Color from, Color to, int percent) => Color.FromArgb(
        from.R + (((to.R - from.R) * percent) / 100),
        from.G + (((to.G - from.G) * percent) / 100),
        from.B + (((to.B - from.B) * percent) / 100));
  }

  private static Color? FlatColor(bool flat, Color? color) => flat && color is { IsEmpty: false } c ? c : null;

  /// <summary>
  /// Paints the image and caption into <paramref name="bounds"/> per <see cref="TextAlign"/>,
  /// <see cref="ImageAlign"/> and <see cref="TextImageRelation"/>, mirrored for right-to-left, with the
  /// mnemonic underlined and the caption ellipsised when <see cref="AutoEllipsis"/> asks.
  /// </summary>
  /// <returns>The box the caption was drawn in.</returns>
  private protected Rectangle PaintContent(IGraphics g, Rectangle bounds, Color color) {
    var font = this.Font;
    var caption = this.UseMnemonic ? Mnemonics.Strip(this.Text) : this.Text;
    var rtl = this.IsRightToLeft;
    var textAlign = rtl ? RtlLayout.Mirror(this.TextAlign) : this.TextAlign;
    var imageAlign = rtl ? RtlLayout.Mirror(this.ImageAlign) : this.ImageAlign;
    var relation = rtl ? RtlLayout.Mirror(this.TextImageRelation) : this.TextImageRelation;

    var listIndex = this.Image is null ? this.ListImageIndex : -1;
    var imageSize = this.Image is { } direct ? new Size(direct.Width, direct.Height)
        : listIndex >= 0 && this.Backend is { } backend ? _state!.ImageList!.SizeAt(backend.GetDpiScale())
        : Size.Empty;

    var textRect = bounds;
    var imageRect = Rectangle.Empty;
    if (!imageSize.IsEmpty) {
      if (caption.Length == 0 || relation == TextImageRelation.Overlay)
        imageRect = Rectangle.Intersect(ContentLayout.Anchor(bounds, imageSize, imageAlign), bounds);
      else
        ContentLayout.Arrange(bounds, imageSize, g.MeasureText(caption, font), relation, textAlign, out imageRect, out textRect);

      if (this.Image is { } image)
        IconPlacement.Draw(g, this.CurrentFrameOf(image)!, imageRect);
      else
        _state!.ImageList!.Draw(g, this.Backend!, this.Theme, listIndex, imageRect, this.Enabled ? ImageDrawState.Normal : ImageDrawState.Disabled);
    }

    if (caption.Length == 0)
      return textRect;

    if (this.AutoEllipsis) {
      g.DrawText(caption, font, color, textRect, textAlign, TextTrimming.Ellipsis);
      return textRect;
    }

    g.DrawText(caption, font, color, textRect, textAlign);
    if (this.UseMnemonic)
      Mnemonics.Underline(g, this.Text, caption, font, color, textRect, textAlign);
    return textRect;
  }
}
