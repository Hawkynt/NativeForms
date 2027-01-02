using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>
/// A caption backed by the platform's native label widget. Supports
/// WinForms-style <see cref="AutoSize"/>, <see cref="AutoEllipsis"/>, <see cref="TextAlign"/>,
/// <see cref="BorderStyle"/>, mnemonic rendering (<see cref="UseMnemonic"/>) and an <see cref="Image"/>
/// (or an <see cref="ImageList"/> entry) beside the caption.
/// </summary>
/// <remarks>
/// The widget is used for static text without padding. A click handler, padding or an image
/// uses the painted control (PRD §12). No platform static renders a bitmap and a caption together — Win32's
/// <c>SS_BITMAP</c> is image-only, GTK swaps the whole widget for a <c>GtkImage</c>, Cocoa for an
/// <c>NSImageView</c> — so a label carrying an image gives up the widget and is drawn instead, through
/// the same <see cref="Drawing.ContentLayout"/> geometry <see cref="Button"/>, <see cref="CheckBox"/>
/// and <see cref="GroupBox"/> use. The gate is the image alone, not the image-with-a-caption case: an
/// image-only label would otherwise be a native widget on one backend and a painted surface on the
/// next, and the same control has to look the same everywhere.
/// </remarks>
[DesignerCategory("Common controls")]
public partial class Label : OwnerDrawnControl, IAutomationLiveRegion {
  /// <inheritdoc/>
  private protected override Padding WindowsFormsMargin => new(3, 0, 3, 0);

  private ILabelPeer? _labelPeer;
  private WrapCache? _wrap;
  private bool _pressed;

  /// <summary>The rarely set image-list reference and the ellipsis tip, kept off the label's own fields.</summary>
  private sealed partial class LabelExtras {
    public ImageList? ImageList;
    public int ImageIndex = -1;
    public string ImageKey = string.Empty;
    public ToolTip? EllipsisTip;
    public FlatStyle FlatStyle;
    public Control? MnemonicTarget;
  }

  private static readonly AttachedProperty<LabelExtras?> _extrasProperty = new();
  private static readonly object _textAlignChangedEvent = new();

  private LabelExtras? Extras => _extrasProperty.Get(this);

  private LabelExtras EnsureExtras() {
    if (_extrasProperty.Get(this) is { } extras)
      return extras;

    extras = new();
    _extrasProperty.Set(this, extras);
    return extras;
  }

  /// <summary>Static text never takes keyboard focus (and so never joins the tab order).</summary>
  protected override bool Focusable => false;

  /// <summary>The Windows Forms default of 100×23.</summary>
  protected override Size DefaultSize => new(100, 23);

  /// <inheritdoc/>
  /// <remarks>An auto-sized label moves with the scale but keeps the size its content measures.</remarks>
  protected override void ScaleControl(SizeF factor) {
    var size = this.Size;
    base.ScaleControl(factor);
    if (this.AutoSize)
      this.Size = size;
  }

  /// <summary>
  /// When <see langword="true"/>, the label sizes itself to fit its content in the theme's default
  /// font. The size is computed through the backend's text measurement on realization and again on
  /// every <see cref="Control.Text"/> change; before realization the wish is simply buffered.
  /// Without a width constraint the caption stays on one line and the width grows with it. Under one —
  /// docked Top, Bottom or Fill, anchored Left and Right, or a <see cref="Control.MaximumSize"/> width —
  /// the caption word-wraps at that width the way it is painted, and the height is the wrapped line
  /// count times the line height; <see cref="Control.MaximumSize"/> caps the result.
  /// Defaults to <see langword="false"/>, matching Windows Forms.
  /// </summary>
  [DesignerBrowsable(true)]
  public override bool AutoSize {
    get => base.AutoSize;
    set => base.AutoSize = value;
  }

  /// <inheritdoc cref="Control.AutoSizeChanged"/>
  public new event EventHandler? AutoSizeChanged {
    add => base.AutoSizeChanged += value;
    remove => base.AutoSizeChanged -= value;
  }

  /// <summary>The label measures and resizes itself on every content change, so a container's
  /// auto-size pass leaves it alone (Windows Forms' labels size themselves the same way).</summary>
  internal override bool SizesItself => true;

  /// <inheritdoc/>
  private protected override void OnAutoSizeSwitched() {
    this.ApplyAutoSize();
    this.UpdateWrapping();
    this.UpdateEllipsisTip();
    this.Invalidate();
  }

  /// <summary>
  /// Whether a caption that does not fit ends in an ellipsis ("…"), and hovering the label then shows
  /// the whole text in a tip, as in Windows Forms. The platform static ellipsizes it itself (Win32
  /// <c>SS_ENDELLIPSIS</c>, GTK <c>PANGO_ELLIPSIZE_END</c>, Cocoa tail truncation); a painted label cuts
  /// the last line that fits. Defaults to <see langword="false"/>.
  /// </summary>
  public bool AutoEllipsis {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      _labelPeer?.SetAutoEllipsis(value);
      this.UpdateNativeness();
      this.UpdateEllipsisTip();
      this.Invalidate();
    }
  }

  /// <summary>
  /// The flat style the label is drawn in. Kept for Windows Forms parity and round-tripped by the
  /// designer; a label has no frame or face to flatten, so every style looks the same, as it does in
  /// Windows Forms. Defaults to <see cref="NativeForms.FlatStyle.Standard"/>.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is not a <see cref="NativeForms.FlatStyle"/>.</exception>
  public FlatStyle FlatStyle {
    get => this.Extras?.FlatStyle ?? FlatStyle.Standard;
    set {
      if (value is < FlatStyle.Standard or > FlatStyle.Popup)
        throw new ArgumentOutOfRangeException(nameof(value));

      if (this.FlatStyle != value)
        this.EnsureExtras().FlatStyle = value;
    }
  }

  /// <summary>
  /// The image list <see cref="ImageIndex"/> and <see cref="ImageKey"/> pick the label's image from, or
  /// <see langword="null"/>. An <see cref="Image"/> of its own wins over the list. A label showing a list
  /// image is painted, like one with an <see cref="Image"/>.
  /// </summary>
  public ImageList? ImageList {
    get => this.Extras?.ImageList;
    set {
      var extras = this.Extras;
      if (ReferenceEquals(extras?.ImageList, value))
        return;

      extras ??= this.EnsureExtras();
      this.BindImageListAnimation(extras.ImageList, value);
      extras.ImageList = value;
      this.OnListImageChanged();
    }
  }

  /// <summary>
  /// The index of the <see cref="ImageList"/> entry shown, or -1 for none (the default). Setting it
  /// clears <see cref="ImageKey"/>, as in Windows Forms.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is less than -1.</exception>
  public int ImageIndex {
    get => this.Extras?.ImageIndex ?? -1;
    set {
      ArgumentOutOfRangeException.ThrowIfLessThan(value, -1);
      if (this.ImageIndex == value && this.ImageKey.Length == 0)
        return;

      var extras = this.EnsureExtras();
      extras.ImageIndex = value;
      extras.ImageKey = string.Empty;
      this.OnListImageChanged();
    }
  }

  /// <summary>
  /// The key of the <see cref="ImageList"/> entry shown, or empty for none (the default). Setting it
  /// clears <see cref="ImageIndex"/>, as in Windows Forms.
  /// </summary>
  public string ImageKey {
    get => this.Extras?.ImageKey ?? string.Empty;
    set {
      value ??= string.Empty;
      if (this.ImageKey == value && this.ImageIndex == -1)
        return;

      var extras = this.EnsureExtras();
      extras.ImageKey = value;
      extras.ImageIndex = -1;
      this.OnListImageChanged();
    }
  }

  /// <summary>The <see cref="ImageList"/> entry the label shows, or -1 when it shows none of them —
  /// always -1 while an <see cref="Image"/> of its own is set.</summary>
  private protected int ListImageIndex {
    get {
      if (this.Image is not null || this.Extras is not { ImageList: { } images } extras)
        return -1;

      var index = ImageList.ResolveIndex(images, extras.ImageIndex, extras.ImageKey);
      return index < images.Count ? index : -1;
    }
  }

  /// <summary>Whether a picture shows beside the caption: an <see cref="Image"/> or a list entry.</summary>
  private protected bool HasAnyImage => this.Image is not null || this.ListImageIndex >= 0;

  /// <summary>The size the shown picture is drawn at: the <see cref="Image"/>'s, or the list's at the
  /// current display scale.</summary>
  private protected Size AnyImageSize(IPlatformBackend backend)
      => this.Image is { } image ? new(image.Width, image.Height) : this.ImageList!.SizeAt(backend.GetDpiScale());

  /// <summary>A list, index or key change can move the label between the widget and the painter.</summary>
  private void OnListImageChanged() {
    this.UpdateNativeness();
    this.ApplyAutoSize();
    this.Invalidate();
  }

  /// <summary>Moves the label between the platform widget and the painter when what it shows needs it.</summary>
  private protected void UpdateNativeness() {
    if (this.IsRealized && this.IsNativeWidget != this.WouldBeNative)
      this.RerealizePeer();
  }

  /// <summary>
  /// Whether the caption is cut: wider than the label on one line, or — where the label wraps — more
  /// lines than its height holds.
  /// </summary>
  private bool IsCaptionTruncated(IPlatformBackend backend) {
    var caption = this.UseMnemonic ? Mnemonics.Strip(this.Text) : this.Text;
    if (caption.Length == 0)
      return false;

    var client = this.DisplayRectangle;
    var font = this.Font;
    var width = client.Width;
    if (this.HasAnyImage && this.TextImageRelation is TextImageRelation.ImageBeforeText or TextImageRelation.TextBeforeImage)
      width -= this.AnyImageSize(backend).Width + ContentLayout.Gap;

    var size = backend.MeasureText(caption, font);
    if (size.Width <= width && !caption.Contains('\n'))
      return false;

    if (this.AutoSize && !this.WrapsWhenAutoSized || this.HasAnyImage)
      return size.Width > width;

    var lines = WrapCaption(caption, Math.Max(1, width), s => backend.MeasureText(s, font).Width);
    return lines.Count * backend.MeasureText("Ag", font).Height > client.Height;
  }

  /// <summary>
  /// Keeps the ellipsis tip in step: the whole caption while <see cref="AutoEllipsis"/> cuts it, nothing
  /// otherwise. The tip is created on first need, so a label that never truncates never owns one.
  /// </summary>
  private void UpdateEllipsisTip() {
    var truncated = this.AutoEllipsis && this.Backend is { } backend && this.IsCaptionTruncated(backend);
    if (!truncated) {
      this.Extras?.EllipsisTip?.SetToolTip(this, null);
      return;
    }

    var tip = this.EnsureExtras().EllipsisTip ??= new ToolTip();
    tip.SetToolTip(this, this.UseMnemonic ? Mnemonics.Strip(this.Text) : this.Text);
  }

  /// <summary>The text the ellipsis tip shows right now, or <see langword="null"/> when there is none.</summary>
  internal string? EllipsisToolTipText => this.Extras?.EllipsisTip is { } tip && tip.GetToolTip(this) is { Length: > 0 } text ? text : null;

  /// <summary>Measured height of the current caption at the available width after realization.</summary>
  public int PreferredHeight {
    get {
      if (this.Backend is not { } backend || this.AutoSize || this.Image is not null)
        return this.Height;
      var font = this.Font;
      var caption = this.UseMnemonic ? Mnemonics.Strip(this.Text) : this.Text;
      var lines = WrapCaption(caption, Math.Max(1, this.DisplayRectangle.Width), s => backend.MeasureText(s, font).Width);
      return lines.Count * backend.MeasureText("Ag", font).Height + this.Padding.Vertical;
    }
  }

  /// <summary>
  /// The width the caption takes on one line, with its image and the label's margins, as Windows Forms'
  /// <c>PreferredWidth</c>; before realization there is nothing to measure with and the current width is the answer.
  /// </summary>
  public int PreferredWidth => this.Backend is { } backend ? this.Measure(backend, 0).Width : this.Width;

  /// <summary>
  /// Whether the container's background shows through the label: its <see cref="Control.BackColor"/> is not
  /// opaque. As in Windows Forms the setter changes nothing; set a transparent back colour instead.
  /// </summary>
  protected virtual bool RenderTransparent {
    get => this.BackColor.A < 255;
    set { }
  }

  /// <summary>
  /// Where <paramref name="image"/> lands in <paramref name="r"/> under <paramref name="align"/>, at the image's own
  /// size, as Windows Forms places a label's image: two pixels in from a left or top edge, four from a right or
  /// bottom one, centred otherwise.
  /// </summary>
  /// <exception cref="ArgumentNullException"><paramref name="image"/> is <see langword="null"/>.</exception>
  protected Rectangle CalcImageRenderBounds(IImage image, Rectangle r, ContentAlignment align) {
    ArgumentNullException.ThrowIfNull(image);
    var width = image.Width;
    var height = image.Height;
    var x = ((int)align % 3) switch {
      0 => r.X + 2,
      1 => r.X + ((r.Width - width) / 2),
      _ => r.Right - 4 - width,
    };
    var y = ((int)align / 3) switch {
      0 => r.Y + 2,
      1 => r.Y + ((r.Height - height) / 2),
      _ => r.Bottom - 4 - height,
    };
    return new(x, y, width, height);
  }

  /// <summary>
  /// Draws <paramref name="image"/> into <paramref name="r"/> where <see cref="CalcImageRenderBounds"/> places it.
  /// The label paints its <see cref="Image"/> through this, centred in the slot its layout gave the image, so a
  /// derived label overrides it to draw the picture its own way.
  /// </summary>
  /// <exception cref="ArgumentNullException"><paramref name="g"/> or <paramref name="image"/> is <see langword="null"/>.</exception>
  protected virtual void DrawImage(IGraphics g, IImage image, Rectangle r, ContentAlignment align) {
    ArgumentNullException.ThrowIfNull(g);
    IconPlacement.Draw(g, image, this.CalcImageRenderBounds(image, r, align));
  }

  /// <summary>
  /// The one wrapping rule for the caption, shared by painting and measuring so the height an
  /// auto-sized label takes is exactly the height its painted lines need.
  /// </summary>
  private protected static List<string> WrapCaption(string caption, int width, Func<string, int> measureWidth)
      => TextWrapper.Wrap(caption, width, measureWidth, breakLongWords: true);

  /// <summary>Whether the label's width is given to it: docked Top, Bottom or Fill, or anchored to
  /// both the left and the right edge.</summary>
  private bool IsWidthBound => this.Dock switch {
    DockStyle.Top or DockStyle.Bottom or DockStyle.Fill => true,
    DockStyle.None => (this.Anchor & (AnchorStyles.Left | AnchorStyles.Right)) == (AnchorStyles.Left | AnchorStyles.Right),
    _ => false,
  };

  /// <summary>Whether an auto-sized caption word-wraps: it has a width constraint to wrap at.</summary>
  private protected bool WrapsWhenAutoSized => !this.HasAnyImage && (this.IsWidthBound || this.MaximumSize.Width > 0);

  /// <inheritdoc/>
  internal override bool HeightFollowsWidth => this.AutoSize && this.WrapsWhenAutoSized;

  /// <inheritdoc/>
  /// <remarks>
  /// Measures the content through the backend; before realization there is nothing to measure with
  /// and the current size is the answer. <paramref name="proposedSize"/>'s width constrains the
  /// caption only while the label is docked Top, Bottom or Fill or anchored Left and Right;
  /// <see cref="Control.MaximumSize"/> always does. Under a constraint the caption word-wraps and the
  /// height is the wrapped line count times the line height, plus the vertical padding.
  /// </remarks>
  private protected override Size GetPreferredSizeCore(Size proposedSize)
      => this.Backend is { } backend
          ? this.Measure(backend, this.IsWidthBound ? proposedSize.Width : 0)
          : this.Size;

  /// <summary>
  /// The content size, uncapped. <paramref name="boundWidth"/> is the width the label is given (0 for
  /// none): a wrapped label takes it whole, while one wrapped only by <see cref="Control.MaximumSize"/>
  /// keeps the narrower width its caption needs.
  /// </summary>
  private Size Measure(IPlatformBackend backend, int boundWidth) {
    var font = this.Font;
    var caption = this.UseMnemonic ? Mnemonics.Strip(this.Text) : this.Text;
    if (this.HasAnyImage) {
      var textSize = backend.MeasureText(caption, font);
      var imageSize = this.AnyImageSize(backend);
      if (caption.Length == 0)
        return imageSize;

      return this.TextImageRelation is TextImageRelation.ImageBeforeText or TextImageRelation.TextBeforeImage
          ? new(imageSize.Width + ContentLayout.Gap + textSize.Width, Math.Max(imageSize.Height, textSize.Height))
          : new(Math.Max(imageSize.Width, textSize.Width), imageSize.Height + ContentLayout.Gap + textSize.Height);
    }

    // A caption alone asks for what the platform's label measure gives, margins included (#653).
    var captionSize = backend.MeasureLabelText(caption, font);
    var limit = boundWidth > 0 ? boundWidth : int.MaxValue;
    if (this.MaximumSize.Width > 0)
      limit = Math.Min(limit, this.MaximumSize.Width);

    if (limit == int.MaxValue)
      return captionSize;

    var padding = this.Padding;
    var lines = WrapCaption(caption, Math.Max(1, limit - padding.Horizontal), s => backend.MeasureText(s, font).Width);
    var height = (lines.Count * backend.MeasureText("Ag", font).Height) + padding.Vertical;
    var width = boundWidth > 0 ? limit : Math.Min(captionSize.Width + padding.Horizontal, limit);
    return new(width, height);
  }

  private void UpdateWrapping() {
    if (_labelPeer is not { } label || this.Backend is not { } backend)
      return;
    // Win32's SS_CENTERIMAGE forces one line. Keep it only when the caption fits.
    var middle = this.TextAlign is ContentAlignment.MiddleCenter or ContentAlignment.MiddleLeft or ContentAlignment.MiddleRight;
    label.SetWordWrap((!this.AutoSize || this.WrapsWhenAutoSized) && (!middle || this.Text.Contains('\n')
        || backend.MeasureText(this.UseMnemonic ? Mnemonics.Strip(this.Text) : this.Text, this.Font).Width > this.Width));
  }

  /// <inheritdoc/>
  protected override void OnSizeChanged(EventArgs e) {
    base.OnSizeChanged(e);
    this.UpdateWrapping();
    this.UpdateEllipsisTip();
  }

  /// <summary>
  /// Where the text sits within the label's bounds. Win32 static controls honor the horizontal
  /// component plus a coarse vertical centering only; GTK honors all nine anchors. A label carrying
  /// an image is painted, and honors all nine everywhere.
  /// </summary>
  public ContentAlignment TextAlign {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      _labelPeer?.SetTextAlign(value);
      this.UpdateWrapping();
      this.Invalidate();
      this.OnTextAlignChanged(EventArgs.Empty);
    }
  }

  /// <summary>Raised after <see cref="TextAlign"/> changed.</summary>
  public event EventHandler? TextAlignChanged {
    add => this.AddHandler(_textAlignChangedEvent, value);
    remove => this.RemoveHandler(_textAlignChangedEvent, value);
  }

  /// <summary>Raises <see cref="TextAlignChanged"/>.</summary>
  protected virtual void OnTextAlignChanged(EventArgs e) => this.RaiseEvent(_textAlignChangedEvent, e);

  /// <summary>
  /// The border drawn around the label — <see cref="BorderStyle.None"/> or
  /// <see cref="BorderStyle.FixedSingle"/>. Rendered natively on Win32 (<c>WS_BORDER</c>); GTK has
  /// no native label frame, so the value is not rendered there. A painted label draws it from the
  /// theme on every backend.
  /// </summary>
  public BorderStyle BorderStyle {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      _labelPeer?.SetBorderStyle(value);
      this.UpdateNativeness();
      this.Invalidate();
    }
  } = BorderStyle.None;

  /// <summary>
  /// Whether <c>&amp;</c> in <see cref="Control.Text"/> marks the following character as a mnemonic
  /// and renders it underlined (<c>&amp;&amp;</c> escapes a literal ampersand). Alt+mnemonic
  /// focuses the next tab stop after the label through the owning form's dialog-key chain, whatever
  /// control has the focus, or the <see cref="MnemonicTarget"/>. Defaults to
  /// <see langword="true"/>.
  /// </summary>
  public bool UseMnemonic {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      _labelPeer?.SetUseMnemonic(value);
      this.PushAccessibility();
      this.UpdateNativeness();
      this.ApplyAutoSize();
      this.UpdateWrapping();
      this.UpdateEllipsisTip();
      this.Invalidate();
    }
  } = true;

  /// <summary>
  /// The control the label's mnemonic focuses, wherever it is in the tab order (WPF's <c>Label.Target</c>);
  /// <see langword="null"/>, the default, for the next tab stop after the label, as in Windows Forms. While it cannot
  /// take the focus the key does nothing.
  /// </summary>
  public Control? MnemonicTarget {
    get => this.Extras?.MnemonicTarget;
    set {
      if (!ReferenceEquals(this.MnemonicTarget, value))
        this.EnsureExtras().MnemonicTarget = value;
    }
  }

  /// <inheritdoc/>
  internal override bool TextHasMnemonic => this.UseMnemonic;

  /// <summary>
  /// The image shown beside the caption, or <see langword="null"/>. Assigning one moves the label off
  /// the platform's static widget and onto the painter, because no platform static renders a bitmap
  /// and a caption together; clearing it moves the label back. The swap is invisible to the
  /// application — every property keeps its value across it.
  /// </summary>
  public IImage? Image {
    get => field;
    set {
      if (field == value)
        return;

      field = value;

      // The image is what the gate is on, so assigning or clearing one is exactly the change that
      // can move this control between a widget and the painter.
      this.UpdateNativeness();

      this.TrackImageAnimation(value, this.OnImageFrame);
      this.PushImage();
      this.ApplyAutoSize();
      this.Invalidate();
    }
  }

  /// <summary>
  /// Where the image anchors within the label's bounds when it is the only content — a caption-less
  /// label places its image by this rather than by <see cref="TextAlign"/>, matching Windows Forms.
  /// Defaults to <see cref="ContentAlignment.MiddleCenter"/>.
  /// </summary>
  public ContentAlignment ImageAlign {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.PushImage();
      this.Invalidate();
    }
  } = ContentAlignment.MiddleCenter;

  /// <summary>
  /// How the image sits relative to the caption. Defaults to
  /// <see cref="TextImageRelation.ImageBeforeText"/> — the icon leads, the caption follows.
  /// </summary>
  public TextImageRelation TextImageRelation {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.ApplyAutoSize();
      this.Invalidate();
    }
  } = TextImageRelation.ImageBeforeText;

  /// <summary>Whether this label is currently rendered by a real platform widget.</summary>
  public override bool IsNativeWidget => _labelPeer is not null;

  /// <summary>
  /// Whether the static widget can express the current content and input behavior.
  /// </summary>
  private bool IsNativeEligible => this.Image is null && this.BackgroundImage is null && this.Padding == default && !this.HandlesClick;

  // Static widgets do not offer a portable press/release pair. Keep the painter only
  // for the lifetime of the subscription, including one made via a Control reference.
  private protected override void OnClickInterestChanged() => this.UpdateNativeness();

  /// <inheritdoc/>
  protected override void OnMouseDown(MouseEventArgs e) {
    base.OnMouseDown(e);
    _pressed = e.Button == MouseButtons.Left && new Rectangle(Point.Empty, this.Size).Contains(e.Location);
  }

  /// <inheritdoc/>
  protected override void OnMouseUp(MouseEventArgs e) {
    var pressed = _pressed;
    _pressed = false;
    base.OnMouseUp(e);
    if (pressed && e.Button == MouseButtons.Left && new Rectangle(Point.Empty, this.Size).Contains(e.Location) && !this.SuppressesUserClick())
      this.PerformClick();
  }

  /// <summary>Setting or clearing <see cref="Control.Padding"/> can move the label between the
  /// platform static and the painter, the same swap an <see cref="Image"/> makes.</summary>
  private protected override void OnAppearanceChanged() {
    this.UpdateNativeness();
    base.OnAppearanceChanged();
    this.UpdateWrapping();
    this.UpdateEllipsisTip();
  }

  /// <summary>What <see cref="IsNativeWidget"/> would be if the peer were built right now. A list image
  /// needs the painter as an <see cref="Image"/> does.</summary>
  private protected virtual bool WouldBeNative
      => (this.UseNativeWidget ?? Application.PreferNativeWidgets) && this.IsNativeEligible && this.ListImageIndex < 0;

  /// <inheritdoc/>
  /// <remarks>A platform label cannot paint a background image, so gaining or losing one moves the
  /// control between the widget and the canvas.</remarks>
  private protected override void OnBackgroundImageSettingsChanged() {
    if (this.IsRealized && this.IsNativeWidget != this.WouldBeNative)
      this.RerealizePeer();

    base.OnBackgroundImageSettingsChanged();
  }

  /// <summary>
  /// The label's uppercased mnemonic character — the one after a single <c>&amp;</c> in
  /// <see cref="Control.Text"/> (<c>&amp;&amp;</c> escapes) — or <c>'\0'</c> when there is none or
  /// <see cref="UseMnemonic"/> is off.
  /// </summary>
  internal char Mnemonic => this.UseMnemonic ? Mnemonics.CharOf(this.Text) : '\0';

  /// <inheritdoc/>
  private protected override IControlPeer CreatePeer(IPlatformBackend backend)
      => this.WouldBeNative && this.CreateNativePeer(backend) is { } peer ? peer : base.CreatePeer(backend);

  /// <summary>Builds the platform widget <see cref="WouldBeNative"/> asked for, or returns
  /// <see langword="null"/> when the backend offers none and the label is painted instead.</summary>
  private protected virtual IControlPeer? CreateNativePeer(IPlatformBackend backend) {
    var peer = backend.CreateLabel();
    _labelPeer = peer;
    return peer;
  }

  /// <inheritdoc/>
  private protected override void OnRealized(IControlPeer peer) {
    base.OnRealized(peer);

    if (peer is ILabelPeer label) {
      label.SetTextAlign(this.TextAlign);
      label.SetBorderStyle(this.BorderStyle);
      label.SetUseMnemonic(this.UseMnemonic);
      label.SetAutoEllipsis(this.AutoEllipsis);
      this.UpdateWrapping();
    }

    this.PushImage();

    // After the base, which unsubscribes on the way in: a backend now exists, so an animated image
    // assigned before realization can finally subscribe — to whichever half is going to draw it.
    this.TrackImageAnimation(this.Image, this.OnImageFrame);
    this.ApplyAutoSize();
    this.UpdateEllipsisTip();
  }

  /// <summary>Pushes the image to the peer, resolving an animated image to its current frame — the
  /// shared clock calls this again as the frame advances.</summary>
  private void PushImage() => _labelPeer?.SetImage(this.CurrentFrameOf(this.Image), this.ImageAlign);

  /// <summary>One frame of an animated image has come round: the widget half is re-pushed, the
  /// painted half is repainted, and the label is only ever one of the two.</summary>
  private void OnImageFrame() {
    if (_labelPeer is not null)
      this.PushImage();
    else
      this.Invalidate();
  }

  /// <inheritdoc/>
  private protected override void OnUnrealized() {
    _pressed = false;
    _labelPeer = null;
    if (this.Extras is { EllipsisTip: { } tip } extras) {
      extras.EllipsisTip = null;
      tip.Dispose();
    }

    base.OnUnrealized();
  }

  /// <inheritdoc/>
  protected override void OnTextChanged(EventArgs e) {
    base.OnTextChanged(e);
    this.ApplyAutoSize();
    this.UpdateWrapping();
    this.NotifyLiveRegion(this.UseMnemonic ? Mnemonics.Strip(this.Text) : this.Text, this.LiveSetting);
    this.UpdateEllipsisTip();
  }

  /// <summary>Where a label (and a <see cref="LinkLabel"/>) keeps its <see cref="LiveSetting"/>.</summary>
  internal static readonly AttachedProperty<AutomationLiveSetting> LiveSettingProperty = new(AutomationLiveSetting.Off);

  /// <summary>
  /// Whether a screen reader announces the label's new text when it changes, and how urgently — a live
  /// region, for a status line or a validation message the user should hear without moving to it.
  /// <see cref="AutomationLiveSetting.Off"/> by default. Kept off the label's own fields: a label that
  /// never sets it pays nothing.
  /// </summary>
  public AutomationLiveSetting LiveSetting {
    get => LiveSettingProperty.Get(this);
    set => SetLiveSetting(this, value);
  }

  /// <summary>Stores a live setting, keeping none for <see cref="AutomationLiveSetting.Off"/>.</summary>
  internal static void SetLiveSetting(Control control, AutomationLiveSetting value) {
    if (value == AutomationLiveSetting.Off)
      LiveSettingProperty.Clear(control);
    else
      LiveSettingProperty.Set(control, value);
  }

  /// <inheritdoc/>
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics;
    var theme = this.Theme;
    var font = this.Font;
    var client = this.DisplayRectangle;
    this.OnPaintBackground(e);

    if (this.BorderStyle == BorderStyle.FixedSingle)
      g.DrawRectangle(theme.Border, new Rectangle(0, 0, this.Width, this.Height));

    var text = this.Text;
    var caption = this.UseMnemonic ? Mnemonics.Strip(text) : text;
    var color = this.Enabled ? this.ForeColor : theme.DisabledText;
    var alignment = this.IsRightToLeft ? RtlLayout.Mirror(this.TextAlign) : this.TextAlign;
    var listIndex = this.ListImageIndex;
    var image = this.Image;
    if (image is null && listIndex < 0) {
      if ((!this.AutoSize || this.WrapsWhenAutoSized) && this.PaintWrapped(g, font, color, text, caption, client, alignment))
        return;

      this.PaintCaption(g, font, color, text, caption, client, alignment);
      return;
    }

    var backend = this.Backend;
    var imageSize = image is not null ? new Size(image.Width, image.Height) : backend is null ? Size.Empty : this.ImageList!.SizeAt(backend.GetDpiScale());

    // Right-to-left mirrors which side the icon leads on, exactly like the CheckBox face.
    var relation = this.IsRightToLeft ? RtlLayout.Mirror(this.TextImageRelation) : this.TextImageRelation;
    ContentLayout.Arrange(
        client,
        imageSize,
        caption.Length == 0 ? Size.Empty : g.MeasureText(caption, font),
        relation,
        caption.Length == 0 ? this.ImageAlign : alignment,
        out var imageRect,
        out var textRect);

    if (image is not null)
      this.DrawImage(g, this.CurrentFrameOf(image)!, imageRect, ContentAlignment.MiddleCenter);
    else if (backend is not null)
      this.ImageList!.Draw(g, backend, theme, listIndex, imageRect, this.Enabled ? ImageDrawState.Normal : ImageDrawState.Disabled);

    if (caption.Length > 0)
      this.PaintCaption(g, font, color, text, caption, textRect, ContentAlignment.MiddleCenter);
  }

  /// <summary>
  /// Draws the caption with its mnemonic underlined, in the box the layout gave it. The ampersand is
  /// a mark-up character, so it is removed before measuring as well as before drawing — measuring the
  /// raw string would reserve room for a glyph nobody ever sees.
  /// </summary>
  /// <summary>
  /// Paints a caption that needs more than one line — it holds line breaks or is wider than the box —
  /// word-wrapped into <paramref name="client"/>, the way a Windows Forms label with
  /// <see cref="AutoSize"/> off (and a native static) does. The block is aligned as a whole; each line
  /// is aligned horizontally inside it. Returns <see langword="false"/> for a caption that fits on one
  /// line, which keeps the single-call path.
  /// </summary>
  private bool PaintWrapped(IGraphics g, Font font, Color color, string text, string caption, Rectangle client, ContentAlignment alignment) {
    if (client.Width <= 0 || caption.Length == 0)
      return false;

    var wrap = _wrap ??= new WrapCache();
    if (!string.Equals(wrap.Text, caption, StringComparison.Ordinal) || wrap.Width != client.Width || !wrap.Font.Equals(font))
      wrap.Fill(caption, client.Width, font, g);

    var lines = wrap.Lines;
    if (lines.Count <= 1)
      return false;

    var lineHeight = g.MeasureText("Ag", font).Height;
    var shown = lines.Count;
    if (this.AutoEllipsis && lineHeight > 0 && shown * lineHeight > client.Height)
      shown = Math.Max(1, client.Height / lineHeight);

    var blockHeight = shown * lineHeight;
    // ContentAlignment runs row by row: TopLeft, TopCenter, TopRight, MiddleLeft, … BottomRight.
    var top = ((int)alignment / 3) switch {
      0 => client.Y,
      1 => client.Y + ((client.Height - blockHeight) / 2),
      _ => client.Bottom - blockHeight,
    };
    var row = (ContentAlignment)((int)alignment % 3); // the same column on the top row
    var mnemonic = this.UseMnemonic ? Mnemonics.IndexOf(text) : -1;
    for (var i = 0; i < shown; ++i) {
      var bounds = new Rectangle(client.X, top + (i * lineHeight), client.Width, lineHeight);
      if (shown < lines.Count && i == shown - 1) {
        // The last line that fits carries the rest of the caption, cut with an ellipsis.
        g.DrawText(wrap.EllipsizedTail(shown - 1, g), font, color, bounds, row);
        break;
      }

      g.DrawText(lines[i], font, color, bounds, row);
      var start = wrap.Starts[i];
      if (mnemonic >= start && mnemonic < start + lines[i].Length)
        Mnemonics.UnderlineAt(g, lines[i], mnemonic - start, font, color, bounds, row);
    }

    return true;
  }

  /// <summary>The wrapped lines of the last painted caption, kept until the text, width or font changes.</summary>
  private sealed partial class WrapCache {
    public string? Text;
    public int Width;
    public Font Font;
    public List<string> Lines = [];
    public int[] Starts = [];
    private int _tailLine = -1;
    private string _tail = string.Empty;

    /// <summary>The caption from line <paramref name="line"/> on, on one line and ellipsized to the wrap
    /// width; worked out once per wrap, so a repaint allocates nothing.</summary>
    public string EllipsizedTail(int line, IGraphics g) {
      if (_tailLine != line) {
        _tailLine = line;
        _tail = g.Ellipsize(this.Text![this.Starts[line]..].ReplaceLineEndings(" "), this.Font, this.Width);
      }

      return _tail;
    }

    public void Fill(string caption, int width, Font font, IGraphics g) {
      _tailLine = -1;
      this.Text = caption;
      this.Width = width;
      this.Font = font;
      this.Lines = WrapCaption(caption, width, line => g.MeasureText(line, font).Width);

      // Every line is a contiguous run of the caption; its start maps the mnemonic onto its line.
      this.Starts = new int[this.Lines.Count];
      var cursor = 0;
      for (var i = 0; i < this.Lines.Count; ++i) {
        var start = caption.IndexOf(this.Lines[i], cursor, StringComparison.Ordinal);
        this.Starts[i] = start < 0 ? cursor : start;
        cursor = this.Starts[i] + this.Lines[i].Length;
      }
    }
  }

  private void PaintCaption(IGraphics g, Font font, Color color, string text, string caption, Rectangle bounds, ContentAlignment alignment) {
    // An ellipsized caption is the memoized cut, so a repaint allocates nothing; its mnemonic may be
    // gone with the cut, so only a whole caption is underlined.
    var shown = this.AutoEllipsis ? g.Ellipsize(caption, font, bounds.Width) : caption;
    g.DrawText(shown, font, color, bounds, alignment);
    if (this.UseMnemonic && ReferenceEquals(shown, caption))
      Mnemonics.Underline(g, text, caption, font, color, bounds, alignment);
  }

  /// <summary>Resizes the label to its measured content when <see cref="AutoSize"/> is on and a
  /// backend exists — word-wrapped at the width it is given, if any, and capped by
  /// <see cref="Control.MaximumSize"/>.</summary>
  private void ApplyAutoSize() {
    if (!this.AutoSize || this.Backend is not { } backend)
      return;

    this.Size = this.ApplySizeConstraints(this.Measure(backend, this.IsWidthBound ? this.Width : 0));
  }

  /// <inheritdoc/>
  private protected override void OnMaximumSizeChanged() {
    this.ApplyAutoSize();
    this.UpdateWrapping();
    this.Invalidate();
  }
}
