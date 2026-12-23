using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>
/// A caption backed by the platform's native label widget. Supports
/// WinForms-style <see cref="AutoSize"/>, <see cref="TextAlign"/>, <see cref="BorderStyle"/>,
/// mnemonic rendering (<see cref="UseMnemonic"/>) and an <see cref="Image"/> beside the caption.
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
public class Label : OwnerDrawnControl {
  private ILabelPeer? _labelPeer;
  private WrapCache? _wrap;
  private bool _pressed;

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
  public bool AutoSize {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.ApplyAutoSize();
      this.UpdateWrapping();
      this.Invalidate();
    }
  }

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
  /// The one wrapping rule for the caption, shared by painting and measuring so the height an
  /// auto-sized label takes is exactly the height its painted lines need.
  /// </summary>
  private static List<string> WrapCaption(string caption, int width, Func<string, int> measureWidth)
      => TextWrapper.Wrap(caption, width, measureWidth, breakLongWords: true);

  /// <summary>Whether the label's width is given to it: docked Top, Bottom or Fill, or anchored to
  /// both the left and the right edge.</summary>
  private bool IsWidthBound => this.Dock switch {
    DockStyle.Top or DockStyle.Bottom or DockStyle.Fill => true,
    DockStyle.None => (this.Anchor & (AnchorStyles.Left | AnchorStyles.Right)) == (AnchorStyles.Left | AnchorStyles.Right),
    _ => false,
  };

  /// <summary>Whether an auto-sized caption word-wraps: it has a width constraint to wrap at.</summary>
  private bool WrapsWhenAutoSized => this.Image is null && (this.IsWidthBound || this.MaximumSize.Width > 0);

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
  public override Size GetPreferredSize(Size proposedSize)
      => this.Backend is { } backend
          ? this.ClampToMaximumSize(this.Measure(backend, this.IsWidthBound ? proposedSize.Width : 0))
          : this.Size;

  /// <summary>
  /// The content size, uncapped. <paramref name="boundWidth"/> is the width the label is given (0 for
  /// none): a wrapped label takes it whole, while one wrapped only by <see cref="Control.MaximumSize"/>
  /// keeps the narrower width its caption needs.
  /// </summary>
  private Size Measure(IPlatformBackend backend, int boundWidth) {
    var font = this.Font;
    var caption = this.UseMnemonic ? Mnemonics.Strip(this.Text) : this.Text;
    var textSize = backend.MeasureText(caption, font);
    if (this.Image is { } image) {
      var imageSize = new Size(image.Width, image.Height);
      if (caption.Length == 0)
        return imageSize;

      return this.TextImageRelation is TextImageRelation.ImageBeforeText or TextImageRelation.TextBeforeImage
          ? new(imageSize.Width + ContentLayout.Gap + textSize.Width, Math.Max(imageSize.Height, textSize.Height))
          : new(Math.Max(imageSize.Width, textSize.Width), imageSize.Height + ContentLayout.Gap + textSize.Height);
    }

    var limit = boundWidth > 0 ? boundWidth : int.MaxValue;
    if (this.MaximumSize.Width > 0)
      limit = Math.Min(limit, this.MaximumSize.Width);

    if (limit == int.MaxValue)
      return textSize;

    var padding = this.Padding;
    var lines = WrapCaption(caption, Math.Max(1, limit - padding.Horizontal), s => backend.MeasureText(s, font).Width);
    var height = (lines.Count * backend.MeasureText("Ag", font).Height) + padding.Vertical;
    var width = boundWidth > 0 ? limit : Math.Min(textSize.Width + padding.Horizontal, limit);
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
    }
  }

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
      this.Invalidate();
    }
  } = BorderStyle.None;

  /// <summary>
  /// Whether <c>&amp;</c> in <see cref="Control.Text"/> marks the following character as a mnemonic
  /// and renders it underlined (<c>&amp;&amp;</c> escapes a literal ampersand). Alt+mnemonic
  /// focuses the next tab stop after the label through the owning form's dialog-key chain — fed by
  /// owner-drawn surfaces; keys held inside native widgets cannot trigger it yet. Defaults to
  /// <see langword="true"/>.
  /// </summary>
  public bool UseMnemonic {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      _labelPeer?.SetUseMnemonic(value);
      this.ApplyAutoSize();
      this.UpdateWrapping();
      this.Invalidate();
    }
  } = true;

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
      if (this.IsRealized && this.IsNativeWidget != this.WouldBeNative)
        this.RerealizePeer();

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
  private protected override void OnClickInterestChanged() {
    if (this.IsRealized && this.IsNativeWidget != this.WouldBeNative)
      this.RerealizePeer();
  }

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
    if (pressed && e.Button == MouseButtons.Left && new Rectangle(Point.Empty, this.Size).Contains(e.Location))
      this.PerformClick();
  }

  /// <summary>Setting or clearing <see cref="Control.Padding"/> can move the label between the
  /// platform static and the painter, the same swap an <see cref="Image"/> makes.</summary>
  private protected override void OnAppearanceChanged() {
    if (this.IsRealized && this.IsNativeWidget != this.WouldBeNative)
      this.RerealizePeer();

    base.OnAppearanceChanged();
    this.UpdateWrapping();
  }

  /// <summary>What <see cref="IsNativeWidget"/> would be if the peer were built right now.</summary>
  private bool WouldBeNative => (this.UseNativeWidget ?? Application.PreferNativeWidgets) && this.IsNativeEligible;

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
  private protected override IControlPeer CreatePeer(IPlatformBackend backend) {
    if (this.WouldBeNative) {
      var peer = backend.CreateLabel();
      _labelPeer = peer;
      return peer;
    }

    return base.CreatePeer(backend);
  }

  /// <inheritdoc/>
  private protected override void OnRealized(IControlPeer peer) {
    base.OnRealized(peer);

    if (peer is ILabelPeer label) {
      label.SetTextAlign(this.TextAlign);
      label.SetBorderStyle(this.BorderStyle);
      label.SetUseMnemonic(this.UseMnemonic);
      this.UpdateWrapping();
    }

    this.PushImage();

    // After the base, which unsubscribes on the way in: a backend now exists, so an animated image
    // assigned before realization can finally subscribe — to whichever half is going to draw it.
    this.TrackImageAnimation(this.Image, this.OnImageFrame);
    this.ApplyAutoSize();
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
    base.OnUnrealized();
  }

  /// <inheritdoc/>
  protected override void OnTextChanged(EventArgs e) {
    base.OnTextChanged(e);
    this.ApplyAutoSize();
    this.UpdateWrapping();
    this.NotifyLiveRegion(this.UseMnemonic ? Mnemonics.Strip(this.Text) : this.Text, this.LiveSetting);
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
    this.PaintBackground(e, new Rectangle(0, 0, this.Width, this.Height));

    if (this.BorderStyle == BorderStyle.FixedSingle)
      g.DrawRectangle(theme.Border, new Rectangle(0, 0, this.Width - 1, this.Height - 1));

    var text = this.Text;
    var caption = this.UseMnemonic ? Mnemonics.Strip(text) : text;
    var color = this.Enabled ? this.ForeColor : theme.DisabledText;
    var alignment = this.IsRightToLeft ? RtlLayout.Mirror(this.TextAlign) : this.TextAlign;
    if (this.Image is not { } image) {
      if ((!this.AutoSize || this.WrapsWhenAutoSized) && this.PaintWrapped(g, font, color, text, caption, client, alignment))
        return;

      this.PaintCaption(g, font, color, text, caption, client, alignment);
      return;
    }

    // Right-to-left mirrors which side the icon leads on, exactly like the CheckBox face.
    var relation = this.IsRightToLeft ? RtlLayout.Mirror(this.TextImageRelation) : this.TextImageRelation;
    ContentLayout.Arrange(
        client,
        new Size(image.Width, image.Height),
        caption.Length == 0 ? Size.Empty : g.MeasureText(caption, font),
        relation,
        caption.Length == 0 ? this.ImageAlign : alignment,
        out var imageRect,
        out var textRect);

    IconPlacement.Draw(g, this.CurrentFrameOf(image)!, imageRect);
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
    var blockHeight = lines.Count * lineHeight;
    // ContentAlignment runs row by row: TopLeft, TopCenter, TopRight, MiddleLeft, … BottomRight.
    var top = ((int)alignment / 3) switch {
      0 => client.Y,
      1 => client.Y + ((client.Height - blockHeight) / 2),
      _ => client.Bottom - blockHeight,
    };
    var row = (ContentAlignment)((int)alignment % 3); // the same column on the top row
    var mnemonic = this.UseMnemonic ? Mnemonics.IndexOf(text) : -1;
    for (var i = 0; i < lines.Count; ++i) {
      var bounds = new Rectangle(client.X, top + (i * lineHeight), client.Width, lineHeight);
      g.DrawText(lines[i], font, color, bounds, row);
      var start = wrap.Starts[i];
      if (mnemonic >= start && mnemonic < start + lines[i].Length)
        Mnemonics.UnderlineAt(g, lines[i], mnemonic - start, font, color, bounds, row);
    }

    return true;
  }

  /// <summary>The wrapped lines of the last painted caption, kept until the text, width or font changes.</summary>
  private sealed class WrapCache {
    public string? Text;
    public int Width;
    public Font Font;
    public List<string> Lines = [];
    public int[] Starts = [];

    public void Fill(string caption, int width, Font font, IGraphics g) {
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
    g.DrawText(caption, font, color, bounds, alignment);
    if (this.UseMnemonic)
      Mnemonics.Underline(g, text, caption, font, color, bounds, alignment);
  }

  /// <summary>Resizes the label to its measured content when <see cref="AutoSize"/> is on and a
  /// backend exists — word-wrapped at the width it is given, if any, and capped by
  /// <see cref="Control.MaximumSize"/>.</summary>
  private void ApplyAutoSize() {
    if (!this.AutoSize || this.Backend is not { } backend)
      return;

    this.Size = this.ClampToMaximumSize(this.Measure(backend, this.IsWidthBound ? this.Width : 0));
  }

  /// <inheritdoc/>
  private protected override void OnMaximumSizeChanged() {
    this.ApplyAutoSize();
    this.UpdateWrapping();
    this.Invalidate();
  }
}
