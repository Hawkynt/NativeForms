using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>
/// A push button. Backed by the platform's native button widget, so it looks and behaves exactly
/// like every other button on the user's desktop — and owner-drawn in that platform's own theme for
/// the one face no platform button can express, an image beside a caption (PRD §12).
/// </summary>
[DesignerCategory("Common controls")]
public partial class Button : ButtonBase, IButtonControl {
  /// <inheritdoc cref="Control.AutoSize"/>
  /// <remarks>The button fits its caption (and image) plus its padding and the face's own margins, scaled for the DPI; the container applies it in its layout pass.</remarks>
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
  /// How the auto-sized button follows its content: <see cref="AutoSizeMode.GrowOnly"/> (the default,
  /// as in Windows Forms) grows to fit and never shrinks, <see cref="AutoSizeMode.GrowAndShrink"/> fits
  /// exactly. Has no effect while <see cref="AutoSize"/> is off.
  /// </summary>
  public AutoSizeMode AutoSizeMode {
    get => this.GetAutoSizeMode();
    set => this.SetAutoSizeModeAndRelayout(value);
  }

  /// <summary>The margins the face keeps around its content, in logical pixels — the Windows Forms
  /// system-button allowance (<c>Button.GetPreferredSizeCore</c>), scaled for the DPI.</summary>
  private static readonly Size _FaceMargins = new(14, 9);

  /// <inheritdoc/>
  /// <remarks>
  /// The caption measured in the button's font, beside, above or over the image per
  /// <see cref="TextImageRelation"/>, plus <see cref="Control.Padding"/> and the face margins scaled
  /// for the DPI. Under <see cref="AutoSizeMode.GrowOnly"/> never less than the current size, as in
  /// Windows Forms. Before realization there is nothing to measure with: the current size.
  /// </remarks>
  private protected override Size GetPreferredSizeCore(Size proposedSize) {
    if (this.Backend is not { } backend)
      return this.Size;

    var caption = this.UseMnemonic ? Mnemonics.Strip(this.Text) : this.Text;
    var content = ContentLayout.Measure(
        this.ContentImageSize,
        caption.Length == 0 ? Size.Empty : backend.MeasureText(caption, this.Font),
        this.TextImageRelation);
    var margins = this.LogicalToDevice(_FaceMargins);
    var padding = this.Padding;
    var preferred = new Size(content.Width + margins.Width + padding.Horizontal, content.Height + margins.Height + padding.Vertical);
    return this.GetAutoSizeMode() == AutoSizeMode.GrowAndShrink
        ? preferred
        : new(Math.Max(preferred.Width, this.Width), Math.Max(preferred.Height, this.Height));
  }

  /// <inheritdoc/>
  private protected override AccessibleRole DefaultAccessibleRole => AccessibleRole.PushButton;

  private IButtonPeer? _buttonPeer;

  /// <summary>
  /// The verdict a click reports to the owning <see cref="Form"/>. Anything other than
  /// <see cref="DialogResult.None"/> makes a click set <see cref="Form.DialogResult"/>, which in
  /// turn closes the form when it is shown modally — exactly the WinForms dialog contract.
  /// </summary>
  public DialogResult DialogResult { get; set; }

  /// <inheritdoc/>
  public override bool IsNativeWidget => _buttonPeer is not null;

  /// <summary>
  /// Whether the configured properties stay inside what <em>this desktop's</em> button can express.
  /// </summary>
  /// <remarks>
  /// The image-with-a-caption question is put to the backend rather than answered here, because the
  /// answer is not the same on all three and the widget is the faster path wherever it can say yes
  /// (see <see cref="IPlatformBackend.ButtonRendersImageWithText"/>). Two native buttons already
  /// look different on two desktops — that is what native means — so making one of them give up a
  /// rendering it has, to match one that does not, buys a uniformity this toolkit never promised
  /// and costs the platform behaviour it does.
  /// </remarks>
  /// <param name="backend">
  /// Taken as an argument rather than read from <see cref="Control.Backend"/>, which is still null
  /// while the peer is being created — the one moment this question is actually asked.
  /// </param>
  private bool IsNativeEligible(IPlatformBackend? backend)
      => (!this.HasImage || this.Text.Length == 0 || (backend?.ButtonRendersImageWithText ?? false)) && !this.HasPaintedFace && this.OwnFaceColor.IsEmpty && this.RepeatInterval == 0;

  /// <inheritdoc/>
  private protected override bool WouldBeNative(IPlatformBackend? backend)
      => (this.UseNativeWidget ?? Application.PreferNativeWidgets) && this.IsNativeEligible(backend);

  /// <inheritdoc/>
  private protected override IControlPeer CreatePeer(IPlatformBackend backend)
      => this.WouldBeNative(backend) ? backend.CreateButton() : base.CreatePeer(backend);

  /// <inheritdoc/>
  private protected override void OnRealized(IControlPeer peer) {
    base.OnRealized(peer);

    if (peer is IButtonPeer button) {
      _buttonPeer = button;
      button.Clicked += (_, _) => this.OnUserClick();
      this.PushImage();
      if (this.IsDefault)
        button.SetDefault(true);
    }

    // After the base, which unsubscribes on the way in: a backend now exists, so an animated image
    // assigned before realization can finally subscribe — to whichever half is going to draw it.
    this.UpdateImageAnimation();
  }

  /// <inheritdoc/>
  private protected override void OnUnrealized() {
    _buttonPeer = null;
    this.EndRepeat(release: true);
    base.OnUnrealized();
  }

  /// <inheritdoc/>
  protected override void OnTextChanged(EventArgs e) {
    base.OnTextChanged(e);
    this.ReconsiderPromotion(); // a caption arriving beside an image crosses the gate
  }

  /// <summary>Forwards the buffered image triple to the realized peer, resolving an animated image to
  /// its current frame — the shared clock calls this again as the frame advances.</summary>
  private protected override void PushImage() {
    _buttonPeer?.SetImage(this.ResolveImage(this.Backend), this.ImageAlign, this.TextImageRelation);
  }

  // --- The painted half --------------------------------------------------------------------------

  /// <summary>A button takes the keyboard on either path.</summary>
  protected override bool Focusable => true;

  /// <summary>Space works the button. Enter is a dialog key: the form clicks its default button, which is this one
  /// while it has the focus.</summary>
  protected override bool IsInputKey(Keys keyData) => keyData is Keys.Space;

  /// <inheritdoc/>
  protected override void OnPaint(PaintEventArgs e) => this.PaintFace(e, this.Focused);

  /// <inheritdoc/>
  private protected override void PaintFace(PaintEventArgs e, bool focused) {
    var g = e.Graphics;
    var theme = this.Theme;
    var textColor = this.PaintButtonFace(g, @checked: false);

    // The default button carries the accent border the platform would give it; that emphasis is
    // what tells the user which button Enter works, so the painted half cannot drop it.
    if (this.IsDefault && theme.ButtonCornerRadius > 0)
      g.DrawRoundedRectangle(theme.Accent, new Rectangle(0, 0, this.Width, this.Height), theme.ButtonCornerRadius);
    else if (this.IsDefault)
      g.DrawRectangle(theme.Accent, new Rectangle(0, 0, this.Width, this.Height));

    this.PaintContent(g, this.DisplayRectangle, textColor);

    if (focused)
      GlyphRenderer.DrawFocusRing(
          g,
          theme,
          new(2, 2, Math.Max(0, this.Width - 4), Math.Max(0, this.Height - 4)),
          Math.Max(0, theme.ButtonCornerRadius - 2)); // inset by the same amount as the ring
  }

  /// <inheritdoc/>
  private protected override bool ValidatesBeforeClick => true;

  /// <summary>Space activates on the key <em>release</em>, like the Windows Forms button base — a held key must
  /// not auto-repeat the click. Enter clicks when it goes down, through the form's dialog keys.</summary>
  protected override void OnKeyUp(KeyEventArgs e) {
    if (e.KeyCode is not Keys.Space || e.IsWidgetKey) // the platform widget clicks itself
      return;

    if (this.ClicksOnPress)
      this.EndRepeat();
    else
      this.OnClick(EventArgs.Empty);

    e.Handled = true;
  }

  /// <summary>
  /// Tells the button whether it is its form's default button, the one Enter works, which the platform paints with
  /// its default emphasis: the <see cref="Form"/> calls it for the <see cref="Form.AcceptButton"/> and for a focused
  /// button, as Windows Forms' <c>Button.NotifyDefault</c>. Override it to show the default another way, or not at all.
  /// </summary>
  /// <param name="value"><see langword="true"/> while it is the default button.</param>
  public virtual void NotifyDefault(bool value) {
    if (this.IsDefault != value)
      this.IsDefault = value;
  }

  /// <inheritdoc/>
  private protected override void OnIsDefaultChanged() {
    _buttonPeer?.SetDefault(this.IsDefault);
    base.OnIsDefaultChanged();
  }

  /// <summary>Raises <see cref="Control.Click"/>, executes <see cref="ButtonBase.Command"/> when its
  /// guard agrees, then reports <see cref="DialogResult"/> to the owning form.</summary>
  protected override void OnClick(EventArgs e) {
    base.OnClick(e);

    if (this.DialogResult == DialogResult.None)
      return;

    for (var parent = this.Parent; parent is not null; parent = parent.Parent)
      if (parent is Form form) {
        form.DialogResult = this.DialogResult;
        return;
      }
  }
}
