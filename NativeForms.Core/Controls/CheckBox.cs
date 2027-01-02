using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>
/// An owner-drawn check box painted in the native theme (themed box, accent checkmark, themed text).
/// Toggles on click or Space and raises <see cref="CheckedChanged"/>.
/// </summary>
[DesignerCategory("Common controls")]
public class CheckBox : ButtonBase {
  /// <summary>The Windows Forms default of 104×24.</summary>
  protected override Size DefaultSize => new(104, 24);

  /// <summary>Starts as <see cref="AutoSizeMode.GrowAndShrink"/>, as Windows Forms does for check
  /// boxes and radio buttons: an auto-sized one always fits its caption exactly.</summary>
  public CheckBox() => this.SetAutoSizeMode(AutoSizeMode.GrowAndShrink);

  /// <inheritdoc cref="Control.AutoSize"/>
  /// <remarks>The check box fits its glyph, the gap, its image and its caption plus its padding, growing and shrinking with them; the container applies it in its layout pass.</remarks>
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
  private protected override AccessibleRole DefaultAccessibleRole => AccessibleRole.CheckButton;

  internal override AccessibleStates AccessibleStateFlags
      => this.CheckState switch {
        CheckState.Checked => AccessibleStates.Checked,
        CheckState.Indeterminate => AccessibleStates.Mixed,
        _ => AccessibleStates.None,
      };

  private ICheckBoxPeer? _native;

  /// <summary>Whether the backend offered a widget the last time we asked; <see langword="null"/> until
  /// we have. Cached so a property change can tell whether it would actually flip the rendering path,
  /// instead of rebuilding a canvas peer that was never going to be promoted anyway.</summary>
  private bool? _nativeOffered;


  /// <summary>Whether the control is currently backed by a real platform check box.</summary>
  public override bool IsNativeWidget => _native is not null;

  /// <summary>
  /// Whether the configured properties stay inside what a platform check box can express. An image is
  /// not: neither Win32's <c>BS_AUTOCHECKBOX</c> nor <c>GtkCheckButton</c> renders one beside the caption
  /// the way this control does. Nor is a toggle-button <see cref="Appearance"/>, a glyph anywhere but
  /// left of the caption, a flat face or a caption placed by <see cref="ButtonBase.TextAlign"/>, and the
  /// widgets check themselves on a click, which <see cref="AutoCheck"/> turned off forbids.
  /// </summary>
  private bool IsNativeEligible
      => !this.HasImage && !this.HasPaintedFace && this.Appearance == Appearance.Normal
      && this.CheckAlign == ContentAlignment.MiddleLeft && this.AutoCheck;

  /// <summary>Which path this control would take if it were realized right now — the gate, the
  /// preference, and whether the backend has ever offered us a widget (optimistic until it is asked).</summary>
  private protected override bool WouldBeNative(IPlatformBackend? backend)
      => (this.UseNativeWidget ?? Application.PreferNativeWidgets) && this.IsNativeEligible && (_nativeOffered ?? true);

  /// <inheritdoc/>
  private protected override ContentAlignment DefaultTextAlign => ContentAlignment.MiddleLeft;

  /// <summary>
  /// Whether the box shows as a check glyph beside the caption (<see cref="Appearance.Normal"/>) or as a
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
  /// Whether a click advances <see cref="CheckState"/>. Off, a click only raises
  /// <see cref="Control.Click"/> and runs <see cref="ButtonBase.Command"/>, and the application decides.
  /// Defaults to <see langword="true"/>.
  /// </summary>
  public bool AutoCheck {
    get => this.CheckAutomatically;
    set => this.CheckAutomatically = value;
  }

  /// <summary>Where the check glyph sits; the caption takes the rest of the face. Defaults to
  /// <see cref="ContentAlignment.MiddleLeft"/>, the platform's place for it.</summary>
  public ContentAlignment CheckAlign {
    get => this.CheckGlyphAlign;
    set => this.CheckGlyphAlign = value;
  }

  /// <inheritdoc/>
  private protected override bool FaceTracksPointer => this.Appearance == Appearance.Button || this.FlatStyle is FlatStyle.Flat or FlatStyle.Popup;

  /// <inheritdoc/>
  private protected override bool ClickNeedsPress => false;

  /// <summary>
  /// Whether the box is checked. <see cref="CheckState.Indeterminate"/> reads as
  /// <see langword="true"/> — the Windows Forms rule — so an application that only asks the boolean
  /// question never mistakes "mixed" for "off". Assigning projects back onto the two plain states; with
  /// <see cref="ControlBehavior.WindowsForms"/> the value it already reads as changes nothing, so an indeterminate box stays one.
  /// </summary>
  public bool Checked {
    get => this.CheckState is not CheckState.Unchecked;
    set {
      if (this.Checked != value || !Application.FollowsWindowsForms)
        this.CheckState = value ? CheckState.Checked : CheckState.Unchecked;
    }
  }

  /// <summary>
  /// The three-valued state. Setting it raises <see cref="CheckStateChanged"/>, and before it
  /// <see cref="CheckedChanged"/> whenever the change moved <see cref="Checked"/> — a box
  /// going from checked to indeterminate has changed state without changing that answer.
  /// </summary>
  public CheckState CheckState {
    get => field;
    set {
      if (field == value)
        return;

      var wasChecked = this.Checked;
      field = value;
      _native?.SetCheckState(value); // silent: the peer must not re-raise what we are about to raise
      this.Invalidate();
      if (this.Checked != wasChecked)
        this.OnCheckedChanged(EventArgs.Empty);
      this.OnCheckStateChanged(EventArgs.Empty);
    }
  }

  /// <summary>
  /// Whether clicking cycles through <see cref="CheckState.Indeterminate"/> as well. Off by default,
  /// so a plain box keeps toggling between two states; the third can still be assigned directly, which
  /// is how a box that summarises a set shows the set disagreeing without inviting the user to pick
  /// "mixed" by hand.
  /// </summary>
  public bool ThreeState {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      _native?.SetThreeState(value);
    }
  }

  /// <inheritdoc/>
  /// <remarks>
  /// The promotion point (PRD §12): when the app prefers native widgets, the gate passes and the backend
  /// offers one, the box becomes a real platform check box; otherwise it falls back to the owner-drawn
  /// canvas. The public surface is identical either way — the only observable difference is
  /// <see cref="IsNativeWidget"/>.
  /// </remarks>
  private protected override IControlPeer CreatePeer(IPlatformBackend backend) {
    if ((this.UseNativeWidget ?? Application.PreferNativeWidgets) && this.IsNativeEligible) {
      var offered = backend.CreateCheckBox();
      _nativeOffered = offered is not null;
      if (offered is { } peer) {
        _native = peer;
        peer.SetThreeState(this.ThreeState); // before the state: the widget must be able to hold it
        peer.SetCheckState(this.CheckState);
        peer.CheckedChanged += this.OnNativeCheckedChanged;
        return peer;
      }
    }

    return base.CreatePeer(backend);
  }

  /// <inheritdoc/>
  private protected override void OnUnrealized() {
    if (_native is { } peer) {
      peer.CheckedChanged -= this.OnNativeCheckedChanged;
      _native = null;
    }

    base.OnUnrealized();
  }

  /// <summary>
  /// The user clicked the widget, which toggled itself: runs the click the painted box runs, so a handler cannot tell
  /// which path it is on, and then has the widget show what came of it. The two differ when validation refused the
  /// click or a handler set another state.
  /// </summary>
  private void OnNativeCheckedChanged(object? sender, EventArgs e) {
    this.OnUserClick();
    if (_native is { } peer && peer.GetCheckState() != this.CheckState)
      peer.SetCheckState(this.CheckState);
  }

  /// <summary>Raised when <see cref="Checked"/> changes.</summary>
  public event EventHandler? CheckedChanged;

  /// <summary>Raised when <see cref="CheckState"/> changes, including the moves between checked and
  /// indeterminate that leave <see cref="Checked"/> alone.</summary>
  public event EventHandler? CheckStateChanged;

  /// <inheritdoc/>
  protected override bool Focusable => true;

  /// <summary>Raises <see cref="CheckedChanged"/>.</summary>
  protected virtual void OnCheckedChanged(EventArgs e) => this.CheckedChanged?.Invoke(this, e);

  /// <summary>Raises <see cref="CheckStateChanged"/>.</summary>
  protected virtual void OnCheckStateChanged(EventArgs e) {
    this.NotifyAccessible(AccessibleEvent.StateChange);
    this.CheckStateChanged?.Invoke(this, e);
  }

  /// <summary>Toggles the checked state and raises <see cref="Control.Click"/>.</summary>
  protected void Toggle() => this.OnClick(EventArgs.Empty);

  /// <summary>Advances <see cref="CheckState"/>, then raises <see cref="Control.Click"/> — the
  /// Windows Forms order (<see cref="CheckedChanged"/> first), shared by mouse, Space and
  /// <see cref="Control.PerformClick"/>.</summary>
  /// <remarks>
  /// A two-state box flips; a <see cref="ThreeState"/> one walks unchecked → checked → indeterminate
  /// → unchecked. A box left indeterminate without <see cref="ThreeState"/> clears on the next click
  /// rather than sticking, which is the only way out an application that assigned the state directly
  /// leaves the user.
  /// </remarks>
  protected override void OnClick(EventArgs e) {
    if (this.AutoCheck)
      this.CheckState = this.CheckState switch {
        CheckState.Unchecked => CheckState.Checked,
        CheckState.Checked when this.ThreeState => CheckState.Indeterminate,
        _ => CheckState.Unchecked,
      };

    base.OnClick(e);
  }

  /// <summary>Space toggles on the key <em>release</em>, like the Windows Forms button base — a
  /// held key must not auto-repeat the toggle.</summary>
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
    var state = _native?.GetCheckState() ?? this.CheckState; // a widget toggles and repaints itself before it tells
    var content = this.LayOutGlyph(this.DisplayRectangle, theme.CheckBoxSize, out var box);
    if (this.FlatStyle == FlatStyle.Flat || (this.FlatStyle == FlatStyle.Popup && !this.IsHovered && !this.IsPressed))
      GlyphRenderer.DrawFlatCheckBox(g, theme, box, state, this.Enabled, this.FlatGlyphFill, this.FlatGlyphBorder, this.FlatBorderSize);
    else
      GlyphRenderer.DrawCheckBox(g, theme, box, state, this.Enabled);

    this.PaintContent(g, content, textColor);
    if (focused)
      this.PaintCaptionFocus(g, content);
  }
}
