using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>The tone of an <see cref="InfoBar"/> — sets its accent stripe, icon and tint.</summary>
public enum InfoBarSeverity {
  /// <summary>Neutral information (accent).</summary>
  Info,

  /// <summary>A success confirmation (green).</summary>
  Success,

  /// <summary>A warning (amber).</summary>
  Warning,

  /// <summary>An error (red).</summary>
  Error,
}

/// <summary>
/// An inline, dismissible message strip: a severity stripe and icon, a bold title, a message,
/// optional action links and a close (×) button — the in-window banner WinForms never had (its only
/// notification surface is the OS tray <see cref="NotifyIcon"/>). Owner-drawn and native-themed;
/// <see cref="Closed"/> fires when the user dismisses it, <see cref="ActionClicked"/> when the
/// <see cref="ActionText"/> link is hit, and each of <see cref="Actions"/> raises its own
/// <see cref="InfoBarAction.Click"/>.
/// </summary>
[DesignerCategory("Common controls")]
public class InfoBar : OwnerDrawnControl {
  // 96-dpi design lengths, scaled through LogicalToDevice wherever they are used.
  private const int _Stripe = 4;
  private const int _IconZone = 30;
  private const int _CloseZone = 26;
  private const int _Pad = 8;
  private const int _Icon = 16;
  private const int _CloseGlyph = 8;

  /// <summary>The bar's tone. Setting it repaints.</summary>
  public InfoBarSeverity Severity {
    get => field;
    set { if (field != value) { field = value; this.Invalidate(); } }
  }

  /// <summary>The bold leading title.</summary>
  public string Title {
    get => field;
    set { value ??= string.Empty; if (field != value) { field = value; this.Invalidate(); } }
  } = string.Empty;

  /// <summary>The message text after the title.</summary>
  public string Message {
    get => field;
    set { value ??= string.Empty; if (field != value) { field = value; this.Invalidate(); } }
  } = string.Empty;

  /// <summary>An optional action link shown before the close button; empty hides it. It is the first
  /// link, ahead of <see cref="Actions"/>, and raises <see cref="ActionClicked"/>.</summary>
  public string ActionText {
    get => field;
    set { value ??= string.Empty; if (field != value) { field = value; this.OnActionsChanged(); } }
  } = string.Empty;

  /// <summary>Whether the close (×) button is shown. Defaults to <see langword="true"/>.</summary>
  public bool ShowCloseButton {
    get => field;
    set { if (field != value) { field = value; this.Invalidate(); } }
  } = true;

  private InfoBarActionCollection? _actions;
  private HoverTip? _tip;
  private int _hotPart = _NoPart;
  private int _focusedAction = -1;

  /// <summary>
  /// The action links, in order, laid out right-aligned before the close button at their full measured
  /// width. <see cref="ActionText"/>, when set, is an implicit first link ahead of these. Created on
  /// first use, so a bar without actions pays one null reference.
  /// </summary>
  public InfoBarActionCollection Actions => _actions ??= new(this);

  /// <summary>The tip shown while the pointer rests on the message area; <see langword="null"/> or empty
  /// shows none. An action shows its own <see cref="InfoBarAction.ToolTipText"/>.</summary>
  public string? ToolTipText { get; set; }

  /// <summary>The bar's opacity in [0, 1], used by the <see cref="Toast"/> fade animation. Every drawn
  /// colour is blended toward the parent background as this drops, so it fades regardless of whether the
  /// backend composites child alpha. Defaults to 1 (opaque).</summary>
  public double Opacity {
    get => field;
    set { value = Math.Clamp(value, 0, 1); if (field != value) { field = value; this.Invalidate(); } }
  } = 1.0;

  private Color Fade(Color c)
      => this.Opacity >= 1.0 ? c : Blend(c, this.Parent?.BackColor ?? this.Theme.WindowBackground, this.Opacity);

  /// <summary>Raised when the close button is clicked; the bar hides itself first.</summary>
  public event EventHandler? Closed;

  /// <summary>Raised when the <see cref="ActionText"/> link is clicked or activated from the keyboard.</summary>
  public event EventHandler? ActionClicked;

  /// <summary>Raises <see cref="Closed"/>.</summary>
  protected virtual void OnClosed(EventArgs e) => this.Closed?.Invoke(this, e);

  /// <summary>Raises <see cref="ActionClicked"/>.</summary>
  protected virtual void OnActionClicked(EventArgs e) => this.ActionClicked?.Invoke(this, e);

  private Color SeverityColor => this.Severity switch {
    InfoBarSeverity.Success => Color.FromArgb(0x2E, 0x7D, 0x32),
    InfoBarSeverity.Warning => Color.FromArgb(0xE8, 0x8A, 0x00),
    InfoBarSeverity.Error => GlyphRenderer.Warning,
    _ => this.Theme.Accent,
  };

  private Rectangle CloseRect {
    get {
      var zone = this.LogicalToDevice(_CloseZone);
      return new(this.Width - zone, 0, zone, this.Height);
    }
  }

  // --- Actions ---------------------------------------------------------------------------------

  /// <summary>The number of action links: the implicit <see cref="ActionText"/> one, when set, plus
  /// <see cref="Actions"/>.</summary>
  private int ActionCount => (this.ActionText.Length > 0 ? 1 : 0) + (_actions?.Count ?? 0);

  /// <summary>The link text of the <paramref name="index"/>th action, the implicit one first.</summary>
  private string ActionTextAt(int index)
      => this.ActionText.Length > 0 ? index == 0 ? this.ActionText : _actions![index - 1].Text : _actions![index].Text;

  /// <summary>The collection action behind the <paramref name="index"/>th link, or <see langword="null"/>
  /// for the implicit <see cref="ActionText"/> one.</summary>
  private InfoBarAction? ActionAt(int index)
      => this.ActionText.Length > 0 ? index == 0 ? null : _actions![index - 1] : _actions![index];

  /// <summary>Activates the <paramref name="index"/>th link: the implicit one raises
  /// <see cref="ActionClicked"/>, a collection action its own <see cref="InfoBarAction.Click"/>.</summary>
  private void ClickAction(int index) {
    if (this.ActionAt(index) is { } action)
      action.PerformClick();
    else
      this.OnActionClicked(EventArgs.Empty);
  }

  /// <summary>An action link's measured text width plus a scaled pad on either side. The backend
  /// measures in device pixels at its DPI scale, so this follows it; links never shrink.</summary>
  private int ActionWidth(string text) {
    var measured = this.Backend is { } backend ? backend.MeasureText(text, this.Theme.DefaultFont).Width : text.Length * 7;
    return measured + (2 * this.LogicalToDevice(_Pad));
  }

  /// <summary>Where the action links end: the close zone, or one scaled pad from the edge without it.</summary>
  private int ActionsRight => this.Width - this.LogicalToDevice(this.ShowCloseButton ? _CloseZone : _Pad);

  /// <summary>Where the leftmost action link starts: the links are right-aligned against
  /// <see cref="ActionsRight"/> at full width, so on a narrow bar this can be left of the text.</summary>
  private int ActionsLeft {
    get {
      var left = this.ActionsRight;
      for (var i = this.ActionCount - 1; i >= 0; --i)
        left -= this.ActionWidth(this.ActionTextAt(i));

      return left;
    }
  }

  /// <summary>The link under <paramref name="x"/>, or -1.</summary>
  private int ActionIndexAt(int x) {
    var count = this.ActionCount;
    if (count == 0 || x >= this.ActionsRight)
      return -1;

    var left = this.ActionsLeft;
    for (var i = 0; i < count; ++i) {
      var right = left + this.ActionWidth(this.ActionTextAt(i));
      if (x >= left && x < right)
        return i;

      left = right;
    }

    return -1;
  }

  /// <summary>The action set or a link's text changed: keeps the keyboard focus on a link that
  /// still exists, makes the bar a tab stop exactly while it has links, and repaints.</summary>
  internal void OnActionsChanged() {
    var count = this.ActionCount;
    if (_focusedAction >= count)
      _focusedAction = count - 1;

    (this.Peer as ICanvasPeer)?.SetFocusable(this.Focusable);
    this.Invalidate();
  }

  /// <inheritdoc/>
  protected override bool Focusable => this.ActionCount > 0;

  /// <inheritdoc/>
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics;
    var theme = this.Theme;
    var accent = this.SeverityColor;
    var stripe = this.LogicalToDevice(_Stripe);
    var pad = this.LogicalToDevice(_Pad);
    var iconSize = this.LogicalToDevice(_Icon);

    // A light tint of the severity colour over the control background, plus a full frame and stripe.
    var tint = Blend(accent, theme.ControlBackground, 0.14);
    g.FillRectangle(this.Fade(tint), new Rectangle(0, 0, this.Width, this.Height));
    g.FillRectangle(this.Fade(accent), new Rectangle(0, 0, stripe, this.Height));
    g.DrawRectangle(this.Fade(theme.Border), new Rectangle(0, 0, this.Width - 1, this.Height - 1));

    // The severity icon: a filled disc with a white glyph.
    var mid = this.Height / 2;
    var disc = new Rectangle(stripe + pad, mid - (iconSize / 2), iconSize, iconSize);
    g.FillEllipse(this.Fade(accent), disc);
    g.DrawText(this.Severity switch {
      InfoBarSeverity.Success => "✓",
      InfoBarSeverity.Warning => "!",
      InfoBarSeverity.Error => "×",
      _ => "i",
    }, theme.DefaultFont, this.Fade(Color.White), disc, ContentAlignment.MiddleCenter);

    // The text gets what the full-width action links leave; it ellipsizes rather than a link shrinking.
    var count = this.ActionCount;
    var actionsLeft = this.ActionsLeft;
    var textLeft = stripe + this.LogicalToDevice(_IconZone) + pad;
    var textRight = (count > 0 ? actionsLeft : this.ShowCloseButton ? this.CloseRect.X : this.Width) - pad;
    var textRect = new Rectangle(textLeft, 0, Math.Max(0, textRight - textLeft), this.Height);

    if (this.Title.Length > 0) {
      var titleWidth = Math.Min(g.MeasureText(this.Title, theme.DefaultFont).Width, textRect.Width);
      g.DrawText(this.Title, theme.DefaultFont, this.Fade(theme.ControlText), textRect, ContentAlignment.MiddleLeft, TextTrimming.Ellipsis);
      textRect = new Rectangle(textRect.X + titleWidth + pad, textRect.Y, Math.Max(0, textRect.Width - titleWidth - pad), textRect.Height);
    }

    if (this.Message.Length > 0)
      g.DrawText(this.Message, theme.DefaultFont, this.Fade(theme.ControlText), textRect, ContentAlignment.MiddleLeft, TextTrimming.Ellipsis);

    var linkLeft = actionsLeft;
    var showFocus = this.Focused;
    for (var i = 0; i < count; ++i) {
      var text = this.ActionTextAt(i);
      var link = new Rectangle(linkLeft, 0, this.ActionWidth(text), this.Height);
      g.DrawText(text, theme.DefaultFont, this.Fade(theme.Accent), link, ContentAlignment.MiddleCenter);
      if (showFocus && i == _focusedAction) {
        var inset = this.LogicalToDevice(2);
        GlyphRenderer.DrawFocusRing(g, theme, new Rectangle(link.X + inset, inset, link.Width - (2 * inset) - 1, link.Height - (2 * inset) - 1));
      }

      linkLeft = link.Right;
    }

    if (this.ShowCloseButton) {
      var c = this.CloseRect;
      var glyph = this.LogicalToDevice(_CloseGlyph);
      var box = new Rectangle(c.X + ((c.Width - glyph) / 2), mid - (glyph / 2), glyph, glyph);
      g.DrawLine(this.Fade(theme.ControlText), box.Left, box.Top, box.Right, box.Bottom);
      g.DrawLine(this.Fade(theme.ControlText), box.Left, box.Bottom, box.Right, box.Top);
    }
  }

  /// <inheritdoc/>
  protected override void OnMouseDown(MouseEventArgs e) {
    // A press means the user knows what the part does; the tip would otherwise hang over the result.
    _tip?.Hide();
    if (e.Button != MouseButtons.Left)
      return;

    if (this.ShowCloseButton && this.CloseRect.Contains(e.Location)) {
      this.Visible = false;
      this.OnClosed(EventArgs.Empty);
      return;
    }

    var index = this.ActionIndexAt(e.X);
    if (index < 0)
      return;

    if (_focusedAction != index) {
      _focusedAction = index;
      this.Invalidate();
    }

    this.ClickAction(index);
  }

  // --- Tooltips --------------------------------------------------------------------------------

  /// <summary>The hovered part: <see cref="_NoPart"/>, <see cref="_MessagePart"/> or a link index.</summary>
  private const int _NoPart = -2;
  private const int _MessagePart = -1;

  /// <summary>The part under the pointer: a link, the close button (no part) or the message area.</summary>
  private int PartAt(Point location) {
    if (this.ShowCloseButton && this.CloseRect.Contains(location))
      return _NoPart;

    var index = this.ActionIndexAt(location.X);
    return index >= 0 ? index : location.X < this.ActionsRight ? _MessagePart : _NoPart;
  }

  /// <inheritdoc/>
  protected override void OnMouseMove(MouseEventArgs e) {
    if (this.Backend is null)
      return;

    (_tip ??= new(this, this.HoveredTipText)).Location = e.Location;
    var part = this.PartAt(e.Location);
    if (part == _hotPart)
      return;

    _hotPart = part;
    _tip.Arm();
  }

  /// <inheritdoc/>
  protected override void OnMouseLeave(EventArgs e) {
    _hotPart = _NoPart;
    _tip?.Hide();
  }

  /// <summary>The hovered part's tip text, or <see langword="null"/> when there is nothing to show.</summary>
  private string? HoveredTipText() {
    var part = _hotPart;
    var tip = part == _MessagePart ? this.ToolTipText : part >= 0 && part < this.ActionCount ? this.ActionAt(part)?.ToolTipText : null;
    return tip is { Length: > 0 } ? tip : null;
  }

  private protected override void OnUnrealized() {
    base.OnUnrealized();
    _hotPart = _NoPart;
    _tip?.Dispose();
    _tip = null;
  }

  // --- Keyboard --------------------------------------------------------------------------------

  /// <summary>Tab and Shift+Tab stay inside while another link lies that way; Enter and Space belong to
  /// the focused link rather than the form's accept button.</summary>
  protected override bool IsInputKey(Keys keyData) => keyData switch {
    Keys.Tab => _focusedAction + 1 < this.ActionCount,
    Keys.Tab | Keys.Shift => _focusedAction > 0,
    Keys.Enter or Keys.Space => _focusedAction >= 0 && _focusedAction < this.ActionCount,
    _ => false,
  };

  /// <inheritdoc/>
  protected override void OnGotFocus(EventArgs e) {
    if (!this.IsMousePressInFlight || _focusedAction < 0)
      _focusedAction = this.ActionCount > 0 ? 0 : -1;

    this.Invalidate();
    base.OnGotFocus(e);
  }

  /// <inheritdoc/>
  protected override void OnLostFocus(EventArgs e) {
    this.Invalidate();
    base.OnLostFocus(e);
  }

  /// <inheritdoc/>
  protected override void OnKeyDown(KeyEventArgs e) {
    base.OnKeyDown(e);
    var count = this.ActionCount;
    switch (e.KeyData) {
      case Keys.Tab when _focusedAction + 1 < count:
        ++_focusedAction;
        this.Invalidate();
        e.Handled = true;
        break;

      case Keys.Tab | Keys.Shift when _focusedAction > 0:
        --_focusedAction;
        this.Invalidate();
        e.Handled = true;
        break;

      case Keys.Enter or Keys.Space when _focusedAction >= 0 && _focusedAction < count:
        this.ClickAction(_focusedAction);
        e.Handled = true;
        break;
    }
  }

  private static Color Blend(Color a, Color b, double t)
      => Color.FromArgb(
          255,
          (int)Math.Round((a.R * t) + (b.R * (1 - t))),
          (int)Math.Round((a.G * t) + (b.G * (1 - t))),
          (int)Math.Round((a.B * t) + (b.B * (1 - t))));
}
