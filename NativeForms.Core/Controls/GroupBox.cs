using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>
/// An owner-drawn container that frames its children with a themed border and paints its
/// <see cref="Control.Text"/> as a caption over the top-left of that frame, optionally preceded by a
/// small <see cref="Image"/>. It takes no focus itself: the letter its caption marks with <c>&amp;</c> focuses the
/// first tab stop inside it. Children are added to <see cref="Control.Controls"/> as usual.
/// </summary>
[DesignerCategory("Containers and layout")]
public class GroupBox : OwnerDrawnControl {
  /// <summary>Creates a group box.</summary>
  public GroupBox() => this.ChildSpacingCore = this.DefaultChildSpacing;

  /// <summary>
  /// The <see cref="Control.Margin"/> of children none was assigned: zero (<see cref="ContainerSpacing.None"/>, the
  /// default) or the one Windows Forms starts them with (<see cref="ContainerSpacing.WindowsForms"/>), which converted
  /// group boxes use. It counts where the group box sizes itself to its children; the frame line then lies within
  /// <see cref="Control.Padding"/> too, where it otherwise adds a pixel, the auto-size leaves the caption's height free
  /// below the children, and a group box without a <see cref="Control.Text"/> keeps the height of a text line on top.
  /// </summary>
  public ContainerSpacing ChildSpacing {
    get => this.ChildSpacingCore;
    set {
      this.ChildSpacingCore = value;
      this.PushFrameTop();
    }
  }

  /// <summary>The <see cref="ChildSpacing"/> a new group box of this class starts with. Read by the constructor.</summary>
  protected virtual ContainerSpacing DefaultChildSpacing => ContainerSpacing.None;

  /// <summary>
  /// The order children stack and dock in: the last one is on top, and a filling child
  /// takes what the others leave (<see cref="ContainerChildOrder.LastOnTop"/>, the default), or both as in Windows Forms
  /// (<see cref="ContainerChildOrder.WindowsForms"/>), which converted containers use where it shows.
  /// </summary>
  public ContainerChildOrder ChildOrder {
    get => this.ChildOrderCore;
    set => this.ChildOrderCore = value;
  }

  /// <summary>The Windows Forms default of 200×100.</summary>
  protected override Size DefaultSize => new(200, 100);

  /// <inheritdoc/>
  private protected override AccessibleRole DefaultAccessibleRole => AccessibleRole.Grouping;

  /// <inheritdoc/>
  internal override bool TextHasMnemonic => true;

  /// <inheritdoc cref="Control.AutoSize"/>
  /// <remarks>The group box fits its children plus its frame, caption and padding.</remarks>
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

  /// <summary>
  /// How the auto-sized group box follows its content: <see cref="AutoSizeMode.GrowOnly"/> (the default,
  /// as in Windows Forms) grows to fit and never shrinks, <see cref="AutoSizeMode.GrowAndShrink"/> fits
  /// exactly. Has no effect while <see cref="AutoSize"/> is off.
  /// </summary>
  public AutoSizeMode AutoSizeMode {
    get => this.GetAutoSizeMode();
    set => this.SetAutoSizeModeAndRelayout(value);
  }

  /// <inheritdoc/>
  /// <remarks>The children's extent plus the frame, the caption strip and the padding.</remarks>
  private protected override Size GetPreferredSizeCore(Size proposedSize) => this.MeasureChildren();

  private const int _CaptionInset = 8;
  private const int _CaptionPadding = 4;

  /// <summary>
  /// An optional icon rendered with the caption in the frame gap through the shared content layout;
  /// <see cref="TextImageRelation"/> places it before or after the text.
  /// </summary>
  public IImage? Image {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.UpdateImageAnimation();
      if (this.IsNativeWidget != this.WouldBeNative)
        this.RerealizePeer();

      this.Invalidate();
    }
  }

  /// <inheritdoc/>
  private protected override IImage? AnimatedImageSlot => this.Image;

  private IGroupBoxPeer? _native;
  private bool? _nativeOffered;


  /// <summary>Whether this frame is currently rendered by a real platform widget.</summary>
  public override bool IsNativeWidget => _native is not null;

  /// <summary>
  /// How the frame is drawn. <see cref="FlatStyle.Standard"/> (the default) and <see cref="FlatStyle.System"/>
  /// take the platform's frame where the backend offers one, as a <see cref="Button"/> does;
  /// <see cref="FlatStyle.Flat"/> and <see cref="FlatStyle.Popup"/> always paint the toolkit's single-line
  /// frame in the theme's colours. Changing it on a live control swaps the peer, keeping the children.
  /// </summary>
  public FlatStyle FlatStyle {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      if (this.IsNativeWidget != this.WouldBeNative)
        this.RerealizePeer();

      this.Invalidate();
    }
  } = FlatStyle.Standard;

  /// <summary>
  /// Whether the current property values are all expressible by a platform frame. A stock frame's
  /// caption is text, so an <see cref="Image"/> beside it keeps the painter, and a flat look is the
  /// painter's by definition.
  /// </summary>
  private bool IsNativeEligible => this.Image is null && this.BackgroundImage is null && this.FlatStyle is FlatStyle.Standard or FlatStyle.System;

  /// <summary>What <see cref="IsNativeWidget"/> would be if the peer were built right now.</summary>
  private bool WouldBeNative
      => (this.UseNativeWidget ?? Application.PreferNativeWidgets) && this.IsNativeEligible && (_nativeOffered ?? true);

  /// <inheritdoc/>
  /// <remarks>A platform frame cannot paint a background image, so gaining or losing one moves the
  /// control between the widget and the canvas.</remarks>
  private protected override void OnBackgroundImageSettingsChanged() {
    if (this.IsRealized && this.IsNativeWidget != this.WouldBeNative)
      this.RerealizePeer();

    base.OnBackgroundImageSettingsChanged();
  }

  /// <inheritdoc/>
  private protected override IControlPeer CreatePeer(IPlatformBackend backend) {
    if ((this.UseNativeWidget ?? Application.PreferNativeWidgets) && this.IsNativeEligible) {
      var offered = backend.CreateGroupBox();
      _nativeOffered = offered is not null;
      if (offered is { } peer) {
        _native = peer;
        return peer;
      }
    }

    return base.CreatePeer(backend);
  }

  /// <inheritdoc/>
  private protected override void OnUnrealized() {
    _native = null;
    base.OnUnrealized();
  }

  /// <summary>
  /// Where the <see cref="Image"/> sits relative to the caption. Defaults to
  /// <see cref="TextImageRelation.ImageBeforeText"/>; set <see cref="TextImageRelation.TextBeforeImage"/>
  /// to put the icon after the text. The header is a single horizontal strip, so the before/after
  /// values are the meaningful ones.
  /// </summary>
  public TextImageRelation TextImageRelation {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Invalidate();
    }
  } = TextImageRelation.ImageBeforeText;

  /// <summary>
  /// The area available to children: the client area inside the frame line and the caption
  /// strip, deflated by <see cref="Control.Padding"/> — the owner-drawn counterpart of the
  /// WinForms group-box display rectangle. With <see cref="ContainerSpacing.WindowsForms"/> the frame
  /// line lies within the padding, as there.
  /// </summary>
  public override Rectangle DisplayRectangle {
    get {
      var padding = this.Padding;
      var frame = this.FrameInset;
      var top = this.CaptionBandHeight + padding.Top;
      return new(
          frame + padding.Left,
          top,
          Math.Max(0, this.Width - 2 * frame - padding.Horizontal),
          Math.Max(0, this.Height - top - frame - padding.Bottom));
    }
  }

  /// <inheritdoc/>
  /// <remarks>Windows Forms counts the caption a second time, below the children.</remarks>
  private protected override int MeasuredFrom(Rectangle display)
      => this.ChildSpacing == ContainerSpacing.WindowsForms ? display.Y - this.CaptionBandHeight : display.Y;

  /// <summary>Whether the room of a caption stays free without one, as in Windows Forms.</summary>
  private bool KeepsCaptionLine => this.ChildSpacing == ContainerSpacing.WindowsForms;

  /// <summary>Tells the platform's frame where its top line is: a widget without a caption draws it at the very top, and
  /// through the middle of the room kept for one with the spacing of Windows Forms.</summary>
  private void PushFrameTop() => _native?.SetFrameTop(this.KeepsCaptionLine && this.Text.Length == 0 ? this.CaptionBandHeight / 2 : 0);

  /// <inheritdoc/>
  private protected override void OnRealized(IControlPeer peer) {
    base.OnRealized(peer);
    this.PushFrameTop();
  }

  /// <inheritdoc/>
  /// <remarks>The caption can be measured only now: docked children move below it.</remarks>
  private protected override void OnChildrenRealized(IContainerPeer container, IPlatformBackend backend) {
    base.OnChildrenRealized(container, backend);
    this.PerformLayout();
  }

  /// <inheritdoc/>
  protected override void OnTextChanged(EventArgs e) {
    this.PushFrameTop();
    base.OnTextChanged(e);
  }

  /// <inheritdoc/>
  private protected override void OnAppearanceChanged() {
    base.OnAppearanceChanged();
    this.PushFrameTop();
  }

  /// <summary>What the frame line takes beside the padding: one pixel, or none where it lies within the padding.</summary>
  private int FrameInset => this.ChildSpacing == ContainerSpacing.WindowsForms ? 0 : 1;

  /// <summary>The height of the top frame band: the caption (text or image, whichever is taller), or
  /// the one-pixel frame line without one (a text line with the spacing of Windows Forms).</summary>
  private int CaptionBandHeight {
    get {
      var captionHeight = 0;
      if ((this.Text.Length > 0 || this.KeepsCaptionLine) && this.Backend is { } backend)
        captionHeight = backend.MeasureText(this.Text.Length > 0 ? Mnemonics.Strip(this.Text) : "Ag", this.Font).Height;

      if (this.Image is { } image)
        captionHeight = Math.Max(captionHeight, image.Height);

      return Math.Max(1, captionHeight);
    }
  }

  /// <inheritdoc/>
  /// <remarks>The frame lines on three sides and the caption band on top, plus the padding.</remarks>
  private protected override Size ChromeSize => new(2 * this.FrameInset + this.Padding.Horizontal, this.CaptionBandHeight + this.FrameInset + this.Padding.Vertical);

  /// <inheritdoc/>
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics;
    var theme = this.IsNativeWidget && this.Backend is { } native ? this.ThemeFor(native) : this.Theme; // a widget does not follow it
    var font = this.Font;
    var backColor = this.BackColor;
    var full = new Rectangle(0, 0, this.Width, this.Height);
    this.OnPaintBackground(e);

    // A promoted frame's border and caption are the stock widget's own — painting them here as well
    // would show a second copy wherever this surface gets printed behind a child or into a capture.
    if (_native is { DrawsFrame: true })
      return;

    var caption = Mnemonics.Strip(this.Text);
    var image = this.Image;
    var captionSize = string.IsNullOrEmpty(caption) ? Size.Empty : g.MeasureText(caption, font);
    var imageSize = image is null ? Size.Empty : new Size(image.Width, image.Height);
    var contentWidth = captionSize.Width + imageSize.Width + (captionSize.Width > 0 && imageSize.Width > 0 ? ContentLayout.Gap : 0);
    var contentHeight = Math.Max(captionSize.Height, imageSize.Height);

    // Drop the frame so its top edge runs through the caption strip's vertical middle.
    var frameTop = (contentHeight == 0 && this.KeepsCaptionLine ? this.CaptionBandHeight : contentHeight) / 2;
    g.DrawRectangle(theme.Border, new Rectangle(0, frameTop, this.Width, this.Height - frameTop));

    if (contentWidth <= 0)
      return;

    // Punch a gap in the top border for icon + caption, then paint them over it.
    var gap = new Rectangle(_CaptionInset, 0, contentWidth + 2 * _CaptionPadding, contentHeight);
    g.FillRectangle(backColor, gap);
    if (this.BackgroundImage is not null) {
      // The gap shows the background again, image included, rather than a plain patch of colour.
      g.PushClip(gap);
      this.PaintBackgroundImage(g, full, gap);
      g.PopClip();
    }

    ContentLayout.Arrange(
        new Rectangle(_CaptionInset + _CaptionPadding, 0, contentWidth, contentHeight),
        imageSize,
        captionSize,
        this.TextImageRelation,
        ContentAlignment.MiddleLeft,
        out var imageRect,
        out var textRect);

    if (image is not null)
      IconPlacement.Draw(g, this.CurrentFrameOf(image)!, imageRect);

    if (string.IsNullOrEmpty(caption))
      return;

    var color = this.Enabled ? this.ForeColor : theme.DisabledText;
    g.DrawText(caption, font, color, textRect, ContentAlignment.TopLeft);
    Mnemonics.Underline(g, this.Text, caption, font, color, textRect, ContentAlignment.TopLeft);
  }
}
