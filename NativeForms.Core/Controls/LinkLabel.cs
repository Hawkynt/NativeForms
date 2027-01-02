using System.Drawing;
using System.Globalization;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>
/// A <see cref="Label"/> whose text holds one or more hyperlinks. Each <see cref="Link"/> covers a range
/// of the text, carries its own <see cref="Link.LinkData"/>, enabled and visited state, and is painted in
/// <see cref="LinkColor"/>, <see cref="ActiveLinkColor"/> (while pressed), <see cref="VisitedLinkColor"/>
/// or <see cref="DisabledLinkColor"/> — each defaulting to the theme. Clicking a link, or pressing Enter
/// or Space while it has the focus, raises <see cref="LinkClicked"/> with that link; Tab and the arrow
/// keys move the focus from link to link before leaving the label. A new label is one link over its
/// whole text, as in Windows Forms.
/// </summary>
/// <remarks>
/// The plain case — one enabled link over the whole text in the default colours and underline, no
/// image, border, padding, ellipsis or mnemonic — is a real platform hyperlink where the backend offers
/// one (Win32 SysLink, GTK <c>GtkLinkButton</c>, Cocoa). Everything else is painted from the theme,
/// through a run layout worked out once per change, so a repaint allocates nothing.
/// </remarks>
[DesignerCategory("Common controls")]
public partial class LinkLabel : Label {
  private const string OverlapMessage = "Links of a LinkLabel cannot overlap.";

  private ILinkLabelPeer? _native;
  private bool? _nativeOffered;
  private LinkParts? _parts;

  /// <summary>The link state, created on first need so an untouched label carries none of it.</summary>
  private sealed class LinkParts {
    public readonly List<Link> Links = [];
    public LinkCollection? Collection;
    public Color LinkColor;
    public Color ActiveLinkColor;
    public Color VisitedLinkColor;
    public Color DisabledLinkColor;
    public LinkBehavior Behavior;
    public Link? FocusLink;
    public Link? HoverLink;
    public Link? ActiveLink;
    public bool Focused;
    public Cursor? OverrideCursor;
    public int Version;
    public LinkLayout? Layout;

    public LinkParts(LinkLabel owner) => this.Links.Add(new Link(0, -1) { Owner = owner });
  }

  private LinkParts Parts => _parts ??= new LinkParts(this);

  /// <inheritdoc/>
  private protected override AccessibleRole DefaultAccessibleRole => AccessibleRole.Link;

  internal override bool HasAccessiblePress => true;

  internal override void PressAccessible() => this.ActivateFocusedLink();

  /// <summary>Link labels take the keyboard focus and join the tab order.</summary>
  protected override bool Focusable => true;

  /// <summary>It is not typed into: a plain letter goes to the mnemonics.</summary>
  protected override bool IsInputChar(char charCode) => false;

  /// <summary>
  /// The links of the label, in text order. A new label holds one link over its whole text; the first
  /// <see cref="LinkCollection.Add(int, int)"/> replaces it.
  /// </summary>
  public LinkCollection Links => this.Parts.Collection ??= new LinkCollection(this);

  /// <summary>
  /// The range of the first link: the whole text by default (length -1 runs to the end). Setting it
  /// replaces every link with one over the given range; <c>new LinkArea(0, 0)</c> removes them all.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">The start is negative or the length less than -1.</exception>
  public LinkArea LinkArea {
    get {
      var links = _parts?.Links;
      if (links is null)
        return new(0, this.Text.Length == 0 ? 0 : new StringInfo(this.Text).LengthInTextElements);

      return links.Count == 0 ? default : new(links[0].Start, links[0].Length);
    }
    set {
      ArgumentOutOfRangeException.ThrowIfNegative(value.Start, nameof(value));
      ArgumentOutOfRangeException.ThrowIfLessThan(value.Length, -1, nameof(value));
      var links = this.Parts.Links;
      foreach (var link in links)
        link.Owner = null;

      links.Clear();
      if (!value.IsEmpty)
        links.Add(new Link(value.Start, value.Length) { Owner = this });

      this.OnLinksChanged();
    }
  }

  /// <summary>When links are underlined. Defaults to <see cref="LinkBehavior.SystemDefault"/>, which
  /// underlines them always.</summary>
  public LinkBehavior LinkBehavior {
    get => _parts?.Behavior ?? LinkBehavior.SystemDefault;
    set {
      if (value is < LinkBehavior.SystemDefault or > LinkBehavior.NeverUnderline)
        throw new ArgumentOutOfRangeException(nameof(value));

      if (this.LinkBehavior == value)
        return;

      this.Parts.Behavior = value;
      this.UpdateNativeness();
      this.Invalidate();
    }
  }

  /// <summary>The colour of a link at rest; <see cref="Color.Empty"/> (the default) takes the theme's
  /// accent.</summary>
  public Color LinkColor {
    get => _parts?.LinkColor ?? Color.Empty;
    set => this.SetColor(ref this.Parts.LinkColor, value);
  }

  /// <summary>The colour of a link while it is pressed; <see cref="Color.Empty"/> (the default) shades
  /// the accent toward the text colour.</summary>
  public Color ActiveLinkColor {
    get => _parts?.ActiveLinkColor ?? Color.Empty;
    set => this.SetColor(ref this.Parts.ActiveLinkColor, value);
  }

  /// <summary>The colour of a link that has been followed; <see cref="Color.Empty"/> (the default)
  /// shades the accent toward grey.</summary>
  public Color VisitedLinkColor {
    get => _parts?.VisitedLinkColor ?? Color.Empty;
    set => this.SetColor(ref this.Parts.VisitedLinkColor, value);
  }

  /// <summary>The colour of a disabled link, or of every link of a disabled label;
  /// <see cref="Color.Empty"/> (the default) takes the theme's disabled text colour.</summary>
  public Color DisabledLinkColor {
    get => _parts?.DisabledLinkColor ?? Color.Empty;
    set => this.SetColor(ref this.Parts.DisabledLinkColor, value);
  }

  private void SetColor(ref Color field, Color value) {
    if (field == value)
      return;

    field = value;
    this.UpdateNativeness();
    this.Invalidate();
  }

  /// <summary>Whether the first link has been followed — the one-link shorthand for
  /// <c>Links[0].Visited</c>.</summary>
  public bool LinkVisited {
    get => _parts?.Links is [var first, ..] && first.Visited;
    set {
      if (this.LinkVisited == value)
        return;

      var links = this.Parts.Links;
      if (links.Count == 0) {
        links.Add(new Link(0, -1) { Owner = this });
        this.OnLinksChanged();
      }

      links[0].Visited = value;
    }
  }

  /// <summary>The pre-rename spelling of <see cref="LinkVisited"/>, kept until every caller has
  /// moved to the Windows Forms name.</summary>
  public bool Visited {
    get => this.LinkVisited;
    set => this.LinkVisited = value;
  }

  /// <summary>Raised when a link is activated: clicked, or Enter or Space pressed while it has the
  /// focus. The arguments carry the link and the mouse button.</summary>
  public event EventHandler<LinkLabelLinkClickedEventArgs>? LinkClicked;

  /// <summary>Raises <see cref="LinkClicked"/>.</summary>
  protected virtual void OnLinkClicked(LinkLabelLinkClickedEventArgs e) => this.LinkClicked?.Invoke(this, e);

  // --- Link collection callbacks ----------------------------------------------------------------

  /// <summary>Sorts the links by start and reports whether they are free of overlaps.</summary>
  private bool SortAndValidate() {
    var links = this.Parts.Links;

    // Insertion sort: stable, allocation-free, and the list is nearly always sorted already.
    for (var i = 1; i < links.Count; ++i) {
      var link = links[i];
      var j = i - 1;
      while (j >= 0 && links[j].Start > link.Start) {
        links[j + 1] = links[j];
        --j;
      }

      links[j + 1] = link;
    }

    for (var i = 0; i < links.Count; ++i) {
      var left = links[i];
      if (left.Start < 0 || left.Length < 0)
        return false;

      for (var j = i + 1; j < links.Count; ++j) {
        var right = links[j];
        if (Math.Max(left.Start, right.Start) < Math.Min(left.Start + left.Length, right.Start + right.Length))
          return false;
      }
    }

    return true;
  }

  /// <summary>A link was added or removed: forget the states of links that are gone and relayout.</summary>
  private void OnLinksChanged() {
    var parts = this.Parts;
    if (parts.FocusLink is { } focus && !parts.Links.Contains(focus))
      parts.FocusLink = null;

    if (parts.HoverLink is { } hover && !parts.Links.Contains(hover))
      parts.HoverLink = null;

    if (parts.ActiveLink is { } active && !parts.Links.Contains(active))
      parts.ActiveLink = null;

    ++parts.Version;
    _native?.SetVisited(this.LinkVisited);
    this.UpdateNativeness();
    this.Invalidate();
  }

  /// <summary>A link moved or changed its length.</summary>
  private void OnLinkRangeChanged() {
    this.SortAndValidate();
    ++this.Parts.Version;
    this.UpdateNativeness();
    this.Invalidate();
  }

  /// <summary>A link was enabled, disabled, visited or unvisited.</summary>
  private void OnLinkStateChanged(Link link) {
    var parts = this.Parts;
    if (parts.Links.Count > 0 && ReferenceEquals(parts.Links[0], link))
      _native?.SetVisited(link.Visited);

    if (!link.Enabled && ReferenceEquals(parts.FocusLink, link))
      parts.FocusLink = null;

    this.UpdateNativeness();
    this.Invalidate();
  }

  // --- Native widget ----------------------------------------------------------------------------

  /// <summary>Whether this link is currently rendered by a real platform widget.</summary>
  public override bool IsNativeWidget => _native is not null;

  /// <summary>
  /// Whether a platform hyperlink can show the label as it is: one enabled link over the whole text,
  /// default colours and underline, and nothing a plain widget cannot draw — an image, a border,
  /// padding, an ellipsis or a mnemonic.
  /// </summary>
  private bool IsPlainLink {
    get {
      if (this.Image is not null || this.ListImageIndex >= 0 || this.Padding != default
          || this.BorderStyle != BorderStyle.None || this.AutoEllipsis
          || (this.UseMnemonic && this.Text.Contains('&')))
        return false;

      if (_parts is not { } parts)
        return true;

      return parts.Links is [{ Start: 0, RawLength: -1, Enabled: true }]
          && parts.Behavior == LinkBehavior.SystemDefault
          && parts.LinkColor.IsEmpty && parts.ActiveLinkColor.IsEmpty
          && parts.VisitedLinkColor.IsEmpty && parts.DisabledLinkColor.IsEmpty;
    }
  }

  /// <inheritdoc/>
  private protected override bool WouldBeNative
      => (this.UseNativeWidget ?? Application.PreferNativeWidgets) && this.IsPlainLink && (_nativeOffered ?? true);

  /// <inheritdoc/>
  private protected override IControlPeer? CreateNativePeer(IPlatformBackend backend) {
    var offered = backend.CreateLinkLabel();
    _nativeOffered = offered is not null;
    if (offered is not { } peer)
      return null;

    _native = peer;
    peer.SetVisited(this.LinkVisited);
    peer.LinkActivated += this.OnNativeLinkActivated;
    return peer;
  }

  /// <inheritdoc/>
  private protected override void OnUnrealized() {
    if (_native is { } peer) {
      peer.LinkActivated -= this.OnNativeLinkActivated;
      _native = null;
    }

    if (_parts is { } parts) {
      parts.HoverLink = null;
      parts.ActiveLink = null;
      parts.Focused = false;
    }

    base.OnUnrealized();
  }

  /// <summary>
  /// The widget reported an activation. Raises the same pair the painted mouse path does — the generic
  /// <see cref="Control.Click"/> and then <see cref="LinkClicked"/> for the one link — because no
  /// platform tells a clicked link from one opened with Enter. As in Windows Forms, a click validation refused
  /// the focus raises no Click and still follows the link.
  /// </summary>
  private void OnNativeLinkActivated(object? sender, EventArgs e) {
    this.OnUserClick();
    if (this.Parts.Links is [var link])
      this.OnLinkClicked(new(link));
  }

  /// <inheritdoc/>
  protected override void OnTextChanged(EventArgs e) {
    base.OnTextChanged(e);
    this.UpdateNativeness();
  }

  // --- Layout -----------------------------------------------------------------------------------

  /// <summary>One piece of a line drawn in one colour: plain text, or part of one link.</summary>
  private struct Run {
    public string Text;
    public Rectangle Bounds;
    public int Link;
  }

  /// <summary>
  /// The caption cut into runs at every link boundary and line break, with the image and mnemonic
  /// placed. Kept until something that moves a glyph changes, so painting and hit testing reuse it.
  /// </summary>
  private sealed class LinkLayout {
    public string? Text;
    public Rectangle Client;
    public Font Font;
    public ContentAlignment Alignment;
    public bool UseMnemonic;
    public bool Wrap;
    public bool Ellipsis;
    public int Version;
    public Size ImageSize;
    public TextImageRelation Relation;
    public ContentAlignment ImageAlign;

    public readonly List<Run> Runs = [];
    public Rectangle ImageRect;
    public int MnemonicRun = -1;
    public int MnemonicX;
    public int MnemonicWidth;
  }

  /// <summary>Whether the caption word-wraps, by the rule the painted <see cref="Label"/> follows.</summary>
  private bool WrapsCaption => !this.HasAnyImage && (!this.AutoSize || this.WrapsWhenAutoSized);

  /// <summary>The current layout, rebuilt when anything it depends on has changed since the last one.</summary>
  private LinkLayout? CurrentLayout() {
    if (this.Backend is not { } backend)
      return null;

    var parts = this.Parts;
    var layout = parts.Layout ??= new LinkLayout();
    var client = this.DisplayRectangle;
    var font = this.Font;
    var alignment = this.IsRightToLeft ? RtlLayout.Mirror(this.TextAlign) : this.TextAlign;
    var relation = this.IsRightToLeft ? RtlLayout.Mirror(this.TextImageRelation) : this.TextImageRelation;
    var imageSize = this.HasAnyImage ? this.AnyImageSize(backend) : Size.Empty;
    var text = this.Text;
    if (ReferenceEquals(layout.Text, text) && layout.Client == client && layout.Font.Equals(font)
        && layout.Alignment == alignment && layout.UseMnemonic == this.UseMnemonic
        && layout.Wrap == this.WrapsCaption && layout.Ellipsis == this.AutoEllipsis
        && layout.Version == parts.Version && layout.ImageSize == imageSize
        && layout.Relation == relation && layout.ImageAlign == this.ImageAlign)
      return layout;

    layout.Text = text;
    layout.Client = client;
    layout.Font = font;
    layout.Alignment = alignment;
    layout.UseMnemonic = this.UseMnemonic;
    layout.Wrap = this.WrapsCaption;
    layout.Ellipsis = this.AutoEllipsis;
    layout.Version = parts.Version;
    layout.ImageSize = imageSize;
    layout.Relation = relation;
    layout.ImageAlign = this.ImageAlign;
    this.Build(layout, backend);
    return layout;
  }

  /// <summary>Cuts the caption into runs. Allocates, so it runs only when <see cref="CurrentLayout"/>
  /// finds the last layout stale.</summary>
  private void Build(LinkLayout layout, IPlatformBackend backend) {
    var runs = layout.Runs;
    runs.Clear();
    layout.MnemonicRun = -1;
    layout.ImageRect = Rectangle.Empty;

    var text = layout.Text ?? string.Empty;
    var font = layout.Font;
    int Width(string s) => s.Length == 0 ? 0 : backend.MeasureText(s, font).Width;

    // Map every raw character onto the stripped caption, so link ranges — counted in the raw text, as
    // in Windows Forms — land on the characters that are drawn.
    var captionOf = new int[text.Length + 1];
    var builder = new System.Text.StringBuilder(text.Length);
    var mnemonic = -1;
    var at = 0;
    for (; at < text.Length; ++at) {
      captionOf[at] = builder.Length;
      if (!layout.UseMnemonic || text[at] != '&') {
        builder.Append(text[at]);
        continue;
      }

      // A trailing '&' marks nothing and is dropped, as Mnemonics.Strip drops it.
      if (at + 1 >= text.Length)
        continue;

      if (text[at + 1] == '&') {
        captionOf[at + 1] = builder.Length;
        builder.Append('&');
        ++at;
        continue;
      }

      if (mnemonic < 0)
        mnemonic = builder.Length;
    }

    captionOf[text.Length] = builder.Length;

    var caption = builder.ToString();
    if (caption.Length == 0 && layout.ImageSize.IsEmpty)
      return;

    // Which link owns each caption character; link starts and lengths count text elements.
    var linkOf = new int[caption.Length];
    Array.Fill(linkOf, -1);
    var elements = StringInfo.ParseCombiningCharacters(text);
    var links = this.Parts.Links;
    for (var k = 0; k < links.Count; ++k) {
      var link = links[k];
      var length = link.Length;
      if (length <= 0 || link.Start >= elements.Length)
        continue;

      var from = captionOf[elements[link.Start]];
      var end = link.Start + length;
      var to = end >= elements.Length ? caption.Length : captionOf[elements[end]];
      for (var c = from; c < to; ++c)
        linkOf[c] = k;
    }

    var client = layout.Client;
    var area = client;
    var alignment = layout.Alignment;
    var lineHeight = backend.MeasureText("Ag", font).Height;
    if (!layout.ImageSize.IsEmpty) {
      ContentLayout.Arrange(
          client,
          layout.ImageSize,
          caption.Length == 0 ? Size.Empty : backend.MeasureText(caption, font),
          layout.Relation,
          caption.Length == 0 ? layout.ImageAlign : alignment,
          out var imageRect,
          out var textRect);
      layout.ImageRect = imageRect;
      area = textRect;
      alignment = ContentAlignment.MiddleCenter;
    }

    if (caption.Length == 0)
      return;

    // The lines: wrapped like a painted Label, or one line. Under AutoEllipsis the last line that fits
    // carries the rest of the caption, cut with an ellipsis that takes the colour of what it stands in
    // for — the first character cut off.
    List<string> lines;
    int[] starts;
    var cut = int.MaxValue;
    if (layout.Wrap && area.Width > 0 && (caption.Contains('\n') || Width(caption) > area.Width)) {
      lines = WrapCaption(caption, area.Width, Width);
      starts = new int[lines.Count];
      var cursor = 0;
      for (var i = 0; i < lines.Count; ++i) {
        var start = caption.IndexOf(lines[i], cursor, StringComparison.Ordinal);
        starts[i] = start < 0 ? cursor : start;
        cursor = starts[i] + lines[i].Length;
      }

      if (layout.Ellipsis && lineHeight > 0 && lines.Count * lineHeight > area.Height) {
        var shown = Math.Max(1, area.Height / lineHeight);
        var last = shown - 1;
        lines.RemoveRange(shown, lines.Count - shown);
        var tail = caption[starts[last]..].Replace('\r', ' ').Replace('\n', ' ');
        lines[last] = Cut(tail, area.Width, out var kept);
        cut = starts[last] + kept;
      }
    } else {
      var line = caption;
      if (layout.Ellipsis && Width(line) > area.Width) {
        line = Cut(line, area.Width, out var kept);
        cut = kept;
      }

      lines = [line];
      starts = [0];
    }

    if (mnemonic >= cut)
      mnemonic = -1;

    var blockHeight = lines.Count * lineHeight;
    var top = ((int)alignment / 3) switch {
      0 => area.Y,
      1 => area.Y + ((area.Height - blockHeight) / 2),
      _ => area.Bottom - blockHeight,
    };
    var column = (int)alignment % 3;
    for (var i = 0; i < lines.Count; ++i) {
      var line = lines[i];
      var lineWidth = Width(line);
      var x = column switch {
        0 => area.X,
        1 => area.X + ((area.Width - lineWidth) / 2),
        _ => area.Right - lineWidth,
      };
      var y = top + (i * lineHeight);
      var segment = 0;
      while (segment < line.Length) {
        var owner = linkOf[Math.Min(starts[i] + segment, linkOf.Length - 1)];
        var end = segment + 1;
        while (end < line.Length && linkOf[Math.Min(starts[i] + end, linkOf.Length - 1)] == owner)
          ++end;

        var piece = line[segment..end];
        var offset = Width(line[..segment]);
        var bounds = new Rectangle(x + offset, y, Width(piece), lineHeight);
        if (mnemonic >= starts[i] + segment && mnemonic < starts[i] + end) {
          var marked = mnemonic - starts[i] - segment;
          layout.MnemonicRun = runs.Count;
          layout.MnemonicX = bounds.X + Width(piece[..marked]);
          layout.MnemonicWidth = Width(piece.Substring(marked, 1));
        }

        runs.Add(new Run { Text = piece, Bounds = bounds, Link = owner });
        segment = end;
      }
    }

    return;

    // The longest prefix of whole text elements that fits with a trailing ellipsis.
    string Cut(string line, int width, out int kept) {
      kept = line.Length;
      if (Width(line) <= width)
        return line;

      var elements = StringInfo.ParseCombiningCharacters(line);
      for (var count = elements.Length - 1; count > 0; --count) {
        kept = elements[count];
        var candidate = string.Concat(line.AsSpan(0, kept), "…");
        if (Width(candidate) <= width)
          return candidate;
      }

      kept = 0;
      return "…";
    }
  }

  /// <summary>The link at <paramref name="x"/>, <paramref name="y"/> in client coordinates, or <see langword="null"/> where the text holds none.</summary>
  protected Link? PointInLink(int x, int y) => this.LinkAt(new(x, y));

  /// <summary>
  /// The cursor shown over the label in place of <see cref="Control.Cursor"/>'s own: the hand while the pointer
  /// rests on an enabled link, <see langword="null"/> elsewhere. Setting it shows that cursor; <see langword="null"/>
  /// gives the label its ambient one back.
  /// </summary>
  protected Cursor? OverrideCursor {
    get => _parts?.OverrideCursor;
    set {
      if (_parts is null && value is null)
        return;

      var parts = this.Parts;
      if (ReferenceEquals(parts.OverrideCursor, value))
        return;

      parts.OverrideCursor = value;
      if (value is not null)
        this.Cursor = value;
      else
        this.ResetCursor();
    }
  }

  /// <summary>The link under <paramref name="point"/>, or <see langword="null"/>.</summary>
  private Link? LinkAt(Point point) {
    if (_parts is null || this.CurrentLayout() is not { } layout)
      return null;

    var links = _parts.Links;
    foreach (var run in layout.Runs)
      if (run.Link >= 0 && run.Link < links.Count && run.Bounds.Contains(point))
        return links[run.Link];

    return null;
  }

  // --- Painting ---------------------------------------------------------------------------------

  /// <inheritdoc/>
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics;
    var theme = this.Theme;
    this.OnPaintBackground(e);
    if (this.BorderStyle == BorderStyle.FixedSingle)
      g.DrawRectangle(theme.Border, new Rectangle(0, 0, this.Width, this.Height));

    if (this.CurrentLayout() is not { } layout)
      return;

    if (!layout.ImageRect.IsEmpty) {
      if (this.Image is { } image)
        IconPlacement.Draw(g, this.CurrentFrameOf(image)!, layout.ImageRect);
      else if (this.ListImageIndex is var index and >= 0 && this.Backend is { } backend)
        this.ImageList!.Draw(g, backend, theme, index, layout.ImageRect, this.Enabled ? ImageDrawState.Normal : ImageDrawState.Disabled);
    }

    var parts = this.Parts;
    var links = parts.Links;
    var font = this.Font;
    var textColor = this.Enabled ? this.ForeColor : theme.DisabledText;
    var right = layout.Client.Right;
    var runs = layout.Runs;
    for (var i = 0; i < runs.Count; ++i) {
      var run = runs[i];
      var link = run.Link >= 0 && run.Link < links.Count ? links[run.Link] : null;
      var color = link is null ? textColor : this.ColorOf(link, theme);

      // Drawn into a box that runs to the edge, so a sub-pixel difference in measuring never trims it.
      var bounds = run.Bounds;
      g.DrawText(run.Text, font, color, new Rectangle(bounds.X, bounds.Y, Math.Max(bounds.Width, right - bounds.X), bounds.Height), ContentAlignment.TopLeft);
      if (link is not null && this.IsUnderlined(link))
        g.DrawLine(color, bounds.X, bounds.Bottom - 1, bounds.Right, bounds.Bottom - 1);

      if (i == layout.MnemonicRun)
        g.DrawLine(color, layout.MnemonicX, bounds.Bottom - 1, layout.MnemonicX + layout.MnemonicWidth - 1, bounds.Bottom - 1);
    }

    if (!parts.Focused || parts.FocusLink is not { } focus)
      return;

    for (var i = 0; i < runs.Count; ++i)
      if (runs[i].Link >= 0 && runs[i].Link < links.Count && ReferenceEquals(links[runs[i].Link], focus))
        GlyphRenderer.DrawFocusRing(g, theme, runs[i].Bounds);
  }

  /// <summary>Whether <paramref name="link"/> is underlined under the current <see cref="LinkBehavior"/>.</summary>
  private bool IsUnderlined(Link link) => this.LinkBehavior switch {
    LinkBehavior.NeverUnderline => false,
    LinkBehavior.HoverUnderline => ReferenceEquals(_parts?.HoverLink, link),
    _ => true,
  };

  /// <summary>The colour <paramref name="link"/> is drawn in: disabled, pressed, visited or at rest,
  /// each from its property or, while that is empty, the theme.</summary>
  private Color ColorOf(Link link, ITheme theme) {
    var parts = this.Parts;
    if (!this.Enabled || !link.Enabled)
      return parts.DisabledLinkColor.IsEmpty ? theme.DisabledText : parts.DisabledLinkColor;

    if (ReferenceEquals(parts.ActiveLink, link))
      return parts.ActiveLinkColor.IsEmpty ? Blend(theme.Accent, theme.ControlText, 30) : parts.ActiveLinkColor;

    if (link.Visited)
      return parts.VisitedLinkColor.IsEmpty ? Blend(theme.Accent, theme.DisabledText, 50) : parts.VisitedLinkColor;

    return parts.LinkColor.IsEmpty ? theme.Accent : parts.LinkColor;
  }

  /// <summary>Linearly blends <paramref name="from"/> toward <paramref name="to"/> by <paramref name="percent"/>.</summary>
  private static Color Blend(Color from, Color to, int percent)
      => Color.FromArgb(
          0xFF,
          from.R + (to.R - from.R) * percent / 100,
          from.G + (to.G - from.G) * percent / 100,
          from.B + (to.B - from.B) * percent / 100);

  // --- Mouse ------------------------------------------------------------------------------------

  /// <inheritdoc/>
  protected override void OnMouseMove(MouseEventArgs e) {
    base.OnMouseMove(e);
    this.SetHoverLink(this.LinkAt(e.Location));
  }

  /// <inheritdoc/>
  protected override void OnMouseLeave(EventArgs e) {
    base.OnMouseLeave(e);
    this.SetHoverLink(null);
  }

  /// <summary>Tracks the link under the pointer: the hand cursor over an enabled one, the ambient
  /// cursor elsewhere, and a repaint for a hover underline.</summary>
  private void SetHoverLink(Link? link) {
    if (_parts is null && link is null)
      return;

    var parts = this.Parts;
    if (ReferenceEquals(parts.HoverLink, link))
      return;

    parts.HoverLink = link;
    this.OverrideCursor = link is { Enabled: true } && this.Enabled ? Cursors.Hand : null;

    this.Invalidate();
  }

  /// <inheritdoc/>
  protected override void OnMouseDown(MouseEventArgs e) {
    base.OnMouseDown(e);
    if (this.LinkAt(e.Location) is not { Enabled: true } link)
      return;

    var parts = this.Parts;
    parts.ActiveLink = link;
    parts.FocusLink = link;
    if (!this.Focused)
      this.Focus();

    this.Invalidate();
  }

  /// <inheritdoc/>
  protected override void OnMouseUp(MouseEventArgs e) {
    var active = _parts?.ActiveLink;
    if (active is not null) {
      _parts!.ActiveLink = null;
      this.Invalidate();
    }

    // Windows Forms raises the generic Click first, then LinkClicked for a link pressed and released; validation
    // that refused the press the focus drops only the former.
    base.OnMouseUp(e);
    if (active is { Enabled: true } && ReferenceEquals(this.LinkAt(e.Location), active))
      this.OnLinkClicked(new(active, e.Button));
  }

  // --- Keyboard and focus -----------------------------------------------------------------------

  /// <summary>
  /// Enter activates the focused link, so it stays out of the form's AcceptButton routing; Tab and
  /// Shift+Tab stay in the label while another link lies in that direction.
  /// </summary>
  protected override bool IsInputKey(Keys keyData) => keyData switch {
    Keys.Enter => true,
    Keys.Tab or (Keys.Tab | Keys.Shift) when this.IsNativeWidget => false, // its one link has the focus already
    Keys.Tab => this.NextLink(forward: true) is not null,
    Keys.Tab | Keys.Shift => this.NextLink(forward: false) is not null,
    _ => base.IsInputKey(keyData),
  };

  /// <summary>The next enabled link after (or before) the focused one, or <see langword="null"/>.</summary>
  private Link? NextLink(bool forward) {
    if (_parts is null)
      return null;

    var links = _parts.Links;
    var current = _parts.FocusLink is { } focus ? links.IndexOf(focus) : -1;
    if (current < 0)
      current = forward ? -1 : links.Count;

    for (var i = current + (forward ? 1 : -1); i >= 0 && i < links.Count; i += forward ? 1 : -1)
      if (links[i].Enabled && links[i].Length > 0)
        return links[i];

    return null;
  }

  /// <inheritdoc/>
  protected override void OnKeyDown(KeyEventArgs e) {
    base.OnKeyDown(e);
    if (e.Handled || e.IsWidgetKey)
      return; // the platform widget opens its own link

    switch (e.KeyData) {
      case Keys.Tab or Keys.Right or Keys.Down or (Keys.Tab | Keys.Shift) or Keys.Left or Keys.Up:
        if (this.NextLink(forward: e.KeyData is Keys.Tab or Keys.Right or Keys.Down) is { } next) {
          this.Parts.FocusLink = next;
          this.Invalidate();
          e.Handled = true;
        }

        break;

      case Keys.Enter or Keys.Space:
        if (this.ActivateFocusedLink())
          e.Handled = true;

        break;
    }
  }

  /// <summary>Raises the click of the focused link, else of the first enabled one; false when there is none.</summary>
  private bool ActivateFocusedLink() {
    var parts = this.Parts;
    parts.FocusLink ??= this.NextLink(forward: true);
    if (parts.FocusLink is not { Enabled: true } link)
      return false;

    this.OnLinkClicked(new(link));
    return true;
  }

  /// <inheritdoc/>
  protected override void OnGotFocus(EventArgs e) {
    base.OnGotFocus(e);
    var parts = this.Parts;
    parts.Focused = true;
    if (parts.FocusLink is not { Enabled: true })
      parts.FocusLink = this.NextLink(forward: true);

    this.Invalidate();
  }

  /// <inheritdoc/>
  protected override void OnLostFocus(EventArgs e) {
    base.OnLostFocus(e);
    if (_parts is null)
      return;

    _parts.Focused = false;
    this.Invalidate();
  }
}
