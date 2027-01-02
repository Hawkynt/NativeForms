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
/// <remarks>
/// The keyboard treats the radio buttons sharing a parent as one group, the Windows Forms way: the
/// arrow keys move to the previous or next one, wrapping, and select it; only the checked button is a
/// tab stop (<see cref="Control.TabStop"/> starts <see langword="false"/> and follows
/// <see cref="Checked"/>), and a group with nothing checked is entered on its first button.
/// </remarks>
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
      if (this.AutoCheck) {
        if (value)
          this.UncheckSiblings();

        // The group's tab stop follows the selection, as Windows Forms' PerformAutoUpdates has it.
        this.TabStop = value;
      }

      this.Invalidate();
      this.OnCheckedChanged(EventArgs.Empty);
    }
  }

  /// <summary>Raised when <see cref="Checked"/> changes.</summary>
  public event EventHandler? CheckedChanged;

  /// <inheritdoc/>
  protected override bool Focusable => true;

  /// <summary>Out of the tab order until checked — the Windows Forms default; see <see cref="IsImplicitTabStop"/>
  /// for the group nothing is checked in.</summary>
  private protected override bool DefaultTabStop => false;

  /// <summary>
  /// The first focusable radio button of a group in which none is a tab stop stands in for the group,
  /// so a group nothing is checked in can still be reached by Tab. Windows Forms leaves such a group
  /// out of the order entirely; its designer works round that by writing <c>TabStop = true</c> out.
  /// </summary>
  private protected override bool IsImplicitTabStop {
    get {
      if (this.TabStop || this.Parent?.ChildrenOrNull is not { } siblings)
        return false;

      RadioButton? first = null;
      for (var i = 0; i < siblings.Count; ++i) {
        if (siblings[i] is not RadioButton { CanFocus: true } radio)
          continue;

        if (radio.TabStop)
          return false;

        if (first is null || radio.TabIndex < first.TabIndex)
          first = radio;
      }

      return ReferenceEquals(first, this);
    }
  }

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
    set {
      if (value == this.CheckAutomatically)
        return;

      this.CheckAutomatically = value;
      if (value)
        this.TabStop = this.Checked;
    }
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
  /// which checks it, unchecks the siblings and raises <see cref="Control.Click"/>. A platform whose widget checks
  /// itself all the same, or clears its neighbours, is put right afterwards: validation may have refused the click, and
  /// one without <see cref="AutoCheck"/> checks nothing.
  /// </summary>
  private void OnNativeCheckedChanged(object? sender, EventArgs e) {
    this.OnUserClick();
    this.SyncWidget();
    if (this.Parent?.ChildrenOrNull is { } siblings)
      for (var i = 0; i < siblings.Count; ++i)
        (siblings[i] as RadioButton)?.SyncWidget();
  }

  /// <summary>Has the widget show <see cref="Checked"/>.</summary>
  private void SyncWidget() {
    if (_native is { } peer && peer.GetChecked() != this.Checked)
      peer.SetChecked(this.Checked);
  }

  /// <summary>
  /// The arrow keys inside the group (Windows Forms' <c>ProcessArrowKey</c>): moves the focus to the
  /// next or previous focusable radio button of the same parent in tab order, wrapping, and clicks it —
  /// which selects it unless <see cref="AutoCheck"/> is off. Returns whether the focus moved; a button
  /// alone in its group leaves the key alone.
  /// </summary>
  internal bool ProcessArrowKey(bool forward) {
    if (this.Parent?.ChildrenOrNull is not { } siblings)
      return false;

    // The neighbour in (TabIndex, position) order, wrapping: the nearest key on the wanted side, else
    // the farthest on the other one. Sibling lists are small, and this allocates nothing.
    var self = 0;
    while (self < siblings.Count && !ReferenceEquals(siblings[self], this))
      ++self;

    RadioButton? next = null, wrapped = null;
    int nextIndex = -1, wrappedIndex = -1;
    for (var i = 0; i < siblings.Count; ++i) {
      if (i == self || siblings[i] is not RadioButton { CanFocus: true } radio)
        continue;

      var after = Compare(radio.TabIndex, i, this.TabIndex, self) > 0;
      if (after == forward) {
        if (next is null || Compare(radio.TabIndex, i, next.TabIndex, nextIndex) * (forward ? 1 : -1) < 0)
          (next, nextIndex) = (radio, i);
      } else if (wrapped is null || Compare(radio.TabIndex, i, wrapped.TabIndex, wrappedIndex) * (forward ? 1 : -1) < 0)
        (wrapped, wrappedIndex) = (radio, i);
    }

    if ((next ?? wrapped) is not { } target)
      return false;

    target.Focus();
    if (target.Focused)
      target.OnUserClick();

    return true;

    static int Compare(int tabIndex, int position, int otherTabIndex, int otherPosition)
        => tabIndex != otherTabIndex ? tabIndex.CompareTo(otherTabIndex) : position.CompareTo(otherPosition);
  }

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
  /// Focus arriving while no mouse press is in flight checks the button, as a Windows Forms radio
  /// entered by an arrow key, a mnemonic or code selects itself. The pipeline records the press before
  /// click-to-focus runs, so <see cref="OwnerDrawnControl.IsMousePressInFlight"/> is the honest keyboard
  /// gate — a click defers selection to the click path and selects exactly once.
  /// </summary>
  /// <remarks>
  /// <para>
  /// Focus brought by the Tab key selects nothing, also as in Windows Forms: Tab enters a group on its
  /// checked button, or on its first when nothing is checked, and must be able to leave it that way.
  /// </para>
  /// <para>
  /// Focus handed back by a peer swap is not the user arriving, so it selects nothing: crossing the
  /// promotion gate (PRD §12) must leave the group's selection exactly where it was, which matters
  /// most in a group whose members do not all take the same rendering path.
  /// </para>
  /// </remarks>
  protected override void OnGotFocus(EventArgs e) {
    base.OnGotFocus(e);
    if (!IsRestoringFocus && !this.IsPressedByMouse && !this.Checked && this.AutoCheck && this.FindForm()?.IsTabArrival(this) != true)
      this.Checked = true;
  }

  /// <summary>Whether a mouse press is bringing the focus: the painted button knows it from its own pipeline, a widget
  /// that consumes its presses only from the state of the mouse buttons, which Windows Forms reads too.</summary>
  private bool IsPressedByMouse => this.IsMousePressInFlight || (_native is not null && MouseButtons != MouseButtons.None);

  /// <summary>Space selects on the key <em>release</em>, like the Windows Forms button base — a
  /// held key must not auto-repeat the click.</summary>
  protected override void OnKeyUp(KeyEventArgs e) {
    if (e.KeyCode is not Keys.Space || e.IsWidgetKey) // the platform widget clicks itself
      return;

    this.OnClick(EventArgs.Empty);
    e.Handled = true;
  }

  /// <inheritdoc/>
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics;
    if (this.Appearance == Appearance.Button) {
      this.PaintContent(g, this.DisplayRectangle, this.PaintButtonFace(g, this.Checked));
      return;
    }

    this.OnPaintBackground(e);
    this.PaintFace(e, focused: false);
  }

  /// <inheritdoc/>
  private protected override void PaintFace(PaintEventArgs e, bool focused) {
    var g = e.Graphics;
    var theme = this.Theme;
    var textColor = this.Enabled ? this.ForeColor : theme.DisabledText;
    var state = _native?.GetChecked() ?? this.Checked; // a widget toggles and repaints itself before it tells
    var content = this.LayOutGlyph(this.DisplayRectangle, theme.CheckBoxSize, out var circle);
    if (this.FlatStyle == FlatStyle.Flat || (this.FlatStyle == FlatStyle.Popup && !this.IsHovered && !this.IsPressed))
      GlyphRenderer.DrawFlatRadioButton(g, theme, circle, state, this.Enabled, this.FlatGlyphFill, this.FlatGlyphBorder, this.FlatBorderSize);
    else
      GlyphRenderer.DrawRadioButton(g, theme, circle, state, this.Enabled);

    this.PaintContent(g, content, textColor);
    if (focused)
      this.PaintCaptionFocus(g, content);
  }
}
