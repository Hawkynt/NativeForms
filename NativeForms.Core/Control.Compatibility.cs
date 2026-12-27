using System.Drawing;
using Hawkynt.NativeForms.ComponentModel;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

// The smaller Control members WinForms code-behind and derived controls reach for (#770): the default colours
// and the mnemonic test, the version strings, the right-to-left translations, raising another control's
// handlers, the font height and the hover reset. None of them adds a field: what they keep lives in the
// sparse slots.
public abstract partial class Control {
  private static readonly object _fontHeightKey = new();

  /// <summary>The background colour a control has before anything sets one: the theme's control colour, as WinForms' <c>Control.DefaultBackColor</c>.</summary>
  public static Color DefaultBackColor => (Application.Theme ?? Application.SystemTheme).ControlBackground;

  /// <summary>The text colour a control has before anything sets one: the theme's control text colour, as WinForms' <c>Control.DefaultForeColor</c>.</summary>
  public static Color DefaultForeColor => (Application.Theme ?? Application.SystemTheme).ControlText;

  /// <summary>
  /// Whether <paramref name="text"/> marks <paramref name="charCode"/> as its mnemonic: an <c>&amp;</c> before it,
  /// letters compared without case, a doubled <c>&amp;&amp;</c> standing for a literal ampersand, as WinForms'
  /// <c>Control.IsMnemonic</c>.
  /// </summary>
  public static bool IsMnemonic(char charCode, string? text) {
    if (charCode == '&' || string.IsNullOrEmpty(text))
      return false;

    for (var i = 0; i < text.Length - 1; ++i) {
      if (text[i] != '&')
        continue;

      if (text[i + 1] == '&') {
        ++i;
        continue;
      }

      return char.ToUpperInvariant(text[i + 1]) == char.ToUpperInvariant(charCode);
    }

    return false;
  }

  /// <summary>The application's company name, as WinForms' <c>Control.CompanyName</c>: <see cref="Application.CompanyName"/>.</summary>
  [DesignerBrowsable(false)]
  public string CompanyName => Application.CompanyName;

  /// <summary>The application's product name, as WinForms' <c>Control.ProductName</c>: <see cref="Application.ProductName"/>.</summary>
  [DesignerBrowsable(false)]
  public string ProductName => Application.ProductName;

  /// <summary>The application's product version, as WinForms' <c>Control.ProductVersion</c>: <see cref="Application.ProductVersion"/>.</summary>
  [DesignerBrowsable(false)]
  public string ProductVersion => Application.ProductVersion;

  /// <summary>
  /// Whether the control can be selected: its kind takes focus, and it and every ancestor are visible and
  /// enabled. Unlike <see cref="CanFocus"/> it does not need the native peer yet.
  /// </summary>
  [DesignerBrowsable(false)]
  public bool CanSelect => this.Focusable && this.Visible && this.Enabled;

  /// <summary>Removes every data binding of the control, as WinForms' <c>Control.ResetBindings</c>.</summary>
  public void ResetBindings() {
    if (this.TryGetAttached(_dataBindingsKey, out var bindings))
      ((ControlBindingsCollection)bindings!).Clear();
  }

  /// <summary>Lets the control inherit its parent's <see cref="RightToLeft"/> again.</summary>
  public void ResetRightToLeft() => this.RightToLeft = RightToLeft.Inherit;

  /// <summary>Repaints the part <paramref name="rc"/> of the control; with <paramref name="invalidateChildren"/>, the children's parts under it too.</summary>
  public void Invalidate(Rectangle rc, bool invalidateChildren) {
    this.Invalidate(rc);
    if (!invalidateChildren || _controls is not { } children)
      return;

    for (var i = 0; i < children.Count; ++i) {
      var child = children[i];
      var part = Rectangle.Intersect(rc, child.Bounds);
      if (part.IsEmpty)
        continue;

      part.Offset(-child.Left, -child.Top);
      child.Invalidate(part, true);
    }
  }

  /// <summary>Scales the control and its children by <paramref name="dx"/> horizontally and <paramref name="dy"/> vertically; see <see cref="Scale(SizeF)"/>.</summary>
  /// <exception cref="ArgumentOutOfRangeException">A factor is not a positive finite number.</exception>
  public void Scale(float dx, float dy) => this.Scale(new SizeF(dx, dy));

  /// <summary>
  /// The height of a line of <see cref="Font"/> in pixels, as WinForms' protected <c>FontHeight</c>: what a
  /// derived control assigned, until the font changes, else what the platform measures for the font.
  /// </summary>
  protected int FontHeight {
    get {
      if (this.TryGetAttached(_fontHeightKey, out var assigned))
        return (int)assigned!;

      var font = this.Font;
      if ((_backend ?? Backends.BackendRegistry.TryResolve()) is { } backend)
        return (int)Math.Ceiling(backend.MeasureText("Ag", font).Height / backend.GetDpiScale());

      return (int)Math.Ceiling(font.SizeInPoints * 96f / 72f * 1.15f);
    }
    set => this.SetAttached(_fontHeightKey, value);
  }

  /// <summary>Forgets an assigned <see cref="FontHeight"/>: a new font has its own.</summary>
  private void ForgetFontHeight() {
    if (this.TryGetAttached(_fontHeightKey, out _))
      this.ClearAttached(_fontHeightKey);
  }

  /// <summary>Lets <see cref="MouseHover"/> be raised again while the pointer stays over the control, as WinForms' <c>ResetMouseEventArgs</c>.</summary>
  protected void ResetMouseEventArgs() {
    if (_pointer is not { } relay)
      return;

    relay.Hovered = false;
    if (relay.Inside)
      this.TrackHover();
  }

  /// <summary>Raises <see cref="Invalidated"/> for <paramref name="invalidatedArea"/> without repainting, as WinForms' <c>NotifyInvalidate</c>.</summary>
  protected virtual void NotifyInvalidate(Rectangle invalidatedArea) => this.NotifyInvalidated(invalidatedArea);

  /// <summary>Runs <paramref name="toInvoke"/>'s <c>OnGotFocus</c>, as WinForms' <c>InvokeGotFocus</c>.</summary>
  protected void InvokeGotFocus(Control? toInvoke, EventArgs e) => toInvoke?.OnGotFocus(e);

  /// <summary>Runs <paramref name="toInvoke"/>'s <c>OnLostFocus</c>, as WinForms' <c>InvokeLostFocus</c>.</summary>
  protected void InvokeLostFocus(Control? toInvoke, EventArgs e) => toInvoke?.OnLostFocus(e);

  /// <summary>Runs <paramref name="toInvoke"/>'s <c>OnClick</c>, as WinForms' <c>InvokeOnClick</c>.</summary>
  protected void InvokeOnClick(Control? toInvoke, EventArgs e) => toInvoke?.OnClick(e);

  /// <summary>Paints <paramref name="c"/> on <paramref name="e"/>: an owner-drawn control's <c>OnPaint</c>, then its <see cref="Paint"/> handlers, as WinForms' <c>InvokePaint</c>.</summary>
  protected void InvokePaint(Control c, PaintEventArgs e) {
    ArgumentNullException.ThrowIfNull(c);
    ArgumentNullException.ThrowIfNull(e);
    if (c is OwnerDrawnControl drawn)
      drawn.InvokeOnPaint(e);
    c.RaisePaintEvent(e);
  }

  /// <summary>Paints <paramref name="c"/>'s background on <paramref name="e"/>: an owner-drawn control's <c>OnPaintBackground</c>, as WinForms' <c>InvokePaintBackground</c>.</summary>
  protected void InvokePaintBackground(Control c, PaintEventArgs e) {
    ArgumentNullException.ThrowIfNull(c);
    ArgumentNullException.ThrowIfNull(e);
    if (c is OwnerDrawnControl drawn)
      drawn.InvokeOnPaintBackground(e);
  }

  /// <summary>The pointer shape a control of this kind shows before anything sets <see cref="Cursor"/>; it goes before the parent's, as in WinForms.</summary>
  protected virtual Cursor DefaultCursor => Cursors.Default;

  /// <summary>The <see cref="Margin"/> a control of this kind starts with; read once, from the constructor, like <see cref="DefaultSize"/>.</summary>
  protected virtual Padding DefaultMargin => default;

  /// <summary>The <see cref="Padding"/> a control of this kind starts with; read once, from the constructor, like <see cref="DefaultSize"/>.</summary>
  protected virtual Padding DefaultPadding => default;

  /// <summary>The <see cref="MinimumSize"/> a control of this kind starts with; read once, from the constructor, like <see cref="DefaultSize"/>.</summary>
  protected virtual Size DefaultMinimumSize => Size.Empty;

  /// <summary>The <see cref="MaximumSize"/> a control of this kind starts with; read once, from the constructor, like <see cref="DefaultSize"/>.</summary>
  protected virtual Size DefaultMaximumSize => Size.Empty;

  /// <summary>
  /// Starts the control at its default margin, padding and size limits when its kind has any. Written to the
  /// stores, not through the setters: no layout runs and no change is raised on a control still being built.
  /// </summary>
  private void ApplyDefaultSpacing() {
    if (this.DefaultMargin is var margin && margin != default)
      this.Margin = margin;

    Padding padding = this.DefaultPadding;
    Size minimum = this.DefaultMinimumSize, maximum = this.DefaultMaximumSize;
    if (padding == default && minimum.IsEmpty && maximum.IsEmpty)
      return;

    var state = _appearance ??= new();
    state.Padding = padding;
    state.MinimumSize = minimum;
    state.MaximumSize = maximum;
    _bounds.Size = this.ApplySizeConstraints(_bounds.Size);
  }

  /// <summary>Whether <see cref="Scale(SizeF)"/> scales the children too; a container that lays out its children itself answers <see langword="false"/>.</summary>
  protected virtual bool ScaleChildren => true;

  /// <summary>Whether the control lays out right to left: <see cref="RightToLeft"/>, inherited, is <see cref="RightToLeft.Yes"/>.</summary>
  private protected bool RtlTranslates => this.IsRightToLeft;

  /// <summary><paramref name="align"/> mirrored left to right while the control is right to left, as WinForms' <c>RtlTranslateAlignment</c>.</summary>
  protected ContentAlignment RtlTranslateAlignment(ContentAlignment align) => this.RtlTranslateContent(align);

  /// <summary><paramref name="align"/> mirrored while the control is right to left, as WinForms' <c>RtlTranslateAlignment</c>.</summary>
  protected LeftRightAlignment RtlTranslateAlignment(LeftRightAlignment align) => this.RtlTranslateLeftRight(align);

  /// <summary>A left or right column of <paramref name="align"/> swapped while the control is right to left, as WinForms' <c>RtlTranslateContent</c>.</summary>
  protected internal ContentAlignment RtlTranslateContent(ContentAlignment align) {
    if (!this.RtlTranslates)
      return align;

    return align switch {
      ContentAlignment.TopLeft => ContentAlignment.TopRight,
      ContentAlignment.TopRight => ContentAlignment.TopLeft,
      ContentAlignment.MiddleLeft => ContentAlignment.MiddleRight,
      ContentAlignment.MiddleRight => ContentAlignment.MiddleLeft,
      ContentAlignment.BottomLeft => ContentAlignment.BottomRight,
      ContentAlignment.BottomRight => ContentAlignment.BottomLeft,
      _ => align,
    };
  }

  /// <summary>
  /// A horizontal alignment (WinForms' <c>HorizontalAlignment</c>, a left, centre or right column here) swapped
  /// while the control is right to left, as WinForms' <c>RtlTranslateHorizontal</c>.
  /// </summary>
  protected ContentAlignment RtlTranslateHorizontal(ContentAlignment align) => this.RtlTranslateContent(align);

  /// <summary><paramref name="align"/> swapped while the control is right to left, as WinForms' <c>RtlTranslateLeftRight</c>.</summary>
  protected LeftRightAlignment RtlTranslateLeftRight(LeftRightAlignment align)
    => !this.RtlTranslates ? align : align == LeftRightAlignment.Left ? LeftRightAlignment.Right : LeftRightAlignment.Left;
}
