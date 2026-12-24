using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>
/// An owner-drawn radio button painted in the native theme (themed ring, accent dot, themed text).
/// Selecting it — by click or Space — checks it, unchecks its sibling radio buttons in the same parent
/// and raises <see cref="Control.Click"/>. Clearing <see cref="Checked"/> directly is permitted.
/// </summary>
[DesignerCategory("Common controls")]
public class RadioButton : ButtonBase {
  /// <summary>The Windows Forms default of 104×24.</summary>
  protected override Size DefaultSize => new(104, 24);

  /// <summary>Starts as <see cref="AutoSizeMode.GrowAndShrink"/>, as Windows Forms does for check
  /// boxes and radio buttons: an auto-sized one always fits its caption exactly.</summary>
  public RadioButton() => this.SetAutoSizeMode(AutoSizeMode.GrowAndShrink);

  /// <inheritdoc cref="Control.AutoSize"/>
  /// <remarks>The radio button fits its glyph, the gap, its image and its caption plus its padding, growing and shrinking with them; the container applies it in its layout pass.</remarks>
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

  /// <inheritdoc/>
  /// <remarks>The theme's glyph square, the gap, then image and caption side by side, as tall as the
  /// taller of the two, plus <see cref="Control.Padding"/>. Before realization: the current size.</remarks>
  private protected override Size GetPreferredSizeCore(Size proposedSize) {
    if (this.Backend is not { } backend)
      return this.Size;

    var caption = this.UseMnemonic ? Mnemonics.Strip(this.Text) : this.Text;
    return ContentLayout.MeasureGlyphFace(
        this.Theme.CheckBoxSize,
        _GlyphGap,
        this.ContentImageSize,
        caption.Length == 0 ? Size.Empty : backend.MeasureText(caption, this.Font),
        this.Padding);
  }

  /// <inheritdoc/>
  private protected override bool ValidatesBeforeClick => true;

  /// <inheritdoc/>
  private protected override AccessibleRole DefaultAccessibleRole => AccessibleRole.RadioButton;

  internal override AccessibleStates AccessibleStateFlags => this.Checked ? AccessibleStates.Checked : AccessibleStates.None;

  /// <summary>Whether this button is the selected one in its group.</summary>
  public bool Checked {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      _native?.SetChecked(value);
      if (value && this.AutoCheck)
        this.UncheckSiblings();

      this.Invalidate();
      this.OnCheckedChanged(EventArgs.Empty);
    }
  }

  /// <summary>Raised when <see cref="Checked"/> changes.</summary>
  public event EventHandler? CheckedChanged;

  /// <inheritdoc/>
  protected override bool Focusable => true;

  private IRadioButtonPeer? _native;
  private bool? _nativeOffered;


  /// <summary>Whether this button is currently rendered by a real platform widget.</summary>
  public override bool IsNativeWidget => _native is not null;

  /// <summary>
  /// Whether the current property values are all expressible by a platform radio button. An image is
  /// not: neither platform's radio draws one beside the caption. Nor is a toggle-button
  /// <see cref="Appearance"/>, a ring anywhere but left of the caption, a flat face or a caption placed by
  /// <see cref="ButtonBase.TextAlign"/>. <see cref="AutoCheck"/> needs no gate: the widgets do not check
  /// themselves, the click comes back through <see cref="OnClick"/>.
  /// </summary>
  private bool IsNativeEligible
      => !this.HasImage && !this.HasPaintedFace && this.Appearance == Appearance.Normal && this.CheckAlign == ContentAlignment.MiddleLeft;

  /// <inheritdoc/>
  private protected override bool WouldBeNative(IPlatformBackend? backend)
      => (this.UseNativeWidget ?? Application.PreferNativeWidgets) && this.IsNativeEligible && (_nativeOffered ?? true);

  /// <inheritdoc/>
  private protected override ContentAlignment DefaultTextAlign => ContentAlignment.MiddleLeft;

  /// <summary>
  /// Whether the button shows as a ring beside the caption (<see cref="Appearance.Normal"/>) or as a
  /// toggle button in the platform's button style, pressed while checked (<see cref="Appearance.Button"/>).
  /// The toggle look is painted (PRD §12).
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is not an <see cref="NativeForms.Appearance"/>.</exception>
  public Appearance Appearance {
    get => this.CheckAppearance;
    set => this.CheckAppearance = value;
  }

  /// <summary>Raised when <see cref="Appearance"/> changes.</summary>
  public event EventHandler? AppearanceChanged {
    add => this.AddAppearanceChanged(value);
    remove => this.RemoveAppearanceChanged(value);
  }

  /// <summary>Raises <see cref="AppearanceChanged"/>.</summary>
  protected virtual void OnAppearanceChanged(EventArgs e) => base.OnCheckAppearanceChanged(e);

  private protected sealed override void OnCheckAppearanceChanged(EventArgs e) => this.OnAppearanceChanged(e);

  /// <summary>
  /// Whether a click, or arriving by keyboard focus, checks the button and unchecks its automatic
  /// siblings. Off, a click only raises <see cref="Control.Click"/> and runs
  /// <see cref="ButtonBase.Command"/>, and the button is left out of the group's automatic unchecking.
  /// Defaults to <see langword="true"/>.
  /// </summary>
  public bool AutoCheck {
    get => this.CheckAutomatically;
    set => this.CheckAutomatically = value;
  }

  /// <summary>Where the ring sits; the caption takes the rest of the face. Defaults to
  /// <see cref="ContentAlignment.MiddleLeft"/>, the platform's place for it.</summary>
  public ContentAlignment CheckAlign {
    get => this.CheckGlyphAlign;
    set => this.CheckGlyphAlign = value;
  }

  /// <inheritdoc/>
  private protected override bool FaceTracksPointer => this.Appearance == Appearance.Button || this.FlatStyle is FlatStyle.Flat or FlatStyle.Popup;

  /// <inheritdoc/>
  private protected override bool ClickNeedsPress => false;

  /// <inheritdoc/>
  private protected override IControlPeer CreatePeer(IPlatformBackend backend) {
    if ((this.UseNativeWidget ?? Application.PreferNativeWidgets) && this.IsNativeEligible) {
      var offered = backend.CreateRadioButton();
      _nativeOffered = offered is not null;
      if (offered is { } peer) {
        _native = peer;
        peer.SetChecked(this.Checked);
        peer.CheckedChanged += this.OnNativeCheckedChanged;
        return peer;
      }
    }

    return base.CreatePeer(backend);
  }

  /// <summary>
  /// Adopts a click the widget reported. The peers are non-automatic, so the widget has not changed
  /// its own state yet and this runs the same <see cref="OnClick"/> path as the owner-drawn button —
  /// which checks it, unchecks the siblings and raises <see cref="Control.Click"/>.
  /// </summary>
  private void OnNativeCheckedChanged(object? sender, EventArgs e) => this.OnUserClick();

  /// <inheritdoc/>
  private protected override void OnUnrealized() {
    if (_native is { } peer) {
      peer.CheckedChanged -= this.OnNativeCheckedChanged;
      _native = null;
    }

    base.OnUnrealized();
  }

  /// <summary>Raises <see cref="CheckedChanged"/>.</summary>
  protected virtual void OnCheckedChanged(EventArgs e) {
    this.NotifyAccessible(AccessibleEvent.StateChange);
    this.CheckedChanged?.Invoke(this, e);
  }

  /// <summary>Selects this button (checking it) and raises <see cref="Control.Click"/>.</summary>
  protected new void Select() => this.OnClick(EventArgs.Empty);

  /// <summary>Checks the button, then raises <see cref="Control.Click"/> — the Windows Forms
  /// order (<see cref="CheckedChanged"/> first), shared by mouse, Space and
  /// <see cref="Control.PerformClick"/>.</summary>
  protected override void OnClick(EventArgs e) {
    if (this.AutoCheck)
      this.Checked = true;
    base.OnClick(e);
  }

  /// <summary>Clears the checked state of the sibling radio buttons in the same parent.</summary>
  private void UncheckSiblings() {
    var parent = this.Parent;
    if (parent is null)
      return;

    var siblings = parent.Controls;
    for (var i = 0; i < siblings.Count; ++i)
      if (siblings[i] is RadioButton { AutoCheck: true } sibling && !ReferenceEquals(sibling, this))
        sibling.Checked = false;
  }

  /// <summary>
  /// Focus arriving while no mouse press is in flight checks the button, like tabbing onto a
  /// Windows Forms radio selects it. The pipeline records the press before click-to-focus runs,
  /// so <see cref="OwnerDrawnControl.IsMousePressInFlight"/> is the honest keyboard gate — a
  /// click defers selection to the click path and selects exactly once.
  /// </summary>
  /// <remarks>
  /// Focus handed back by a peer swap is not the user arriving, so it selects nothing: crossing the
  /// promotion gate (PRD §12) must leave the group's selection exactly where it was, which matters
  /// most in a group whose members do not all take the same rendering path.
  /// </remarks>
  protected override void OnGotFocus(EventArgs e) {
    base.OnGotFocus(e);
    if (!IsRestoringFocus && !this.IsMousePressInFlight && !this.Checked && this.AutoCheck)
      this.Checked = true;
  }

  /// <summary>Space selects on the key <em>release</em>, like the Windows Forms button base — a
  /// held key must not auto-repeat the click.</summary>
  protected override void OnKeyUp(KeyEventArgs e) {
    if (e.KeyCode is not Keys.Space)
      return;

    this.OnClick(EventArgs.Empty);
    e.Handled = true;
  }

  /// <inheritdoc/>
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics;
    var theme = this.Theme;
    if (this.Appearance == Appearance.Button) {
      this.PaintContent(g, this.DisplayRectangle, this.PaintButtonFace(g, this.Checked));
      return;
    }

    var textColor = this.Enabled ? this.ForeColor : theme.DisabledText;

    this.PaintBackground(e, new Rectangle(0, 0, this.Width, this.Height));
    var content = this.LayOutGlyph(this.DisplayRectangle, theme.CheckBoxSize, out var circle);
    if (this.FlatStyle == FlatStyle.Flat || (this.FlatStyle == FlatStyle.Popup && !this.IsHovered && !this.IsPressed))
      GlyphRenderer.DrawFlatRadioButton(g, theme, circle, this.Checked, this.Enabled, this.FlatGlyphFill, this.FlatGlyphBorder, this.FlatBorderSize);
    else
      GlyphRenderer.DrawRadioButton(g, theme, circle, this.Checked, this.Enabled);

    this.PaintContent(g, content, textColor);
  }
}
