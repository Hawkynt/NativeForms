using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// A caption on a strip: text and an optional icon that take no hover or pressed look, the toolbar's
/// "Find:" in front of a search box. With <see cref="IsLink"/> it is a hyperlink instead — drawn in the
/// link colours, underlined as <see cref="LinkBehavior"/> says, with the hand cursor over it — whose
/// <see cref="ToolStripItem.Click"/> follows the link. <see cref="ToolStripStatusLabel"/> builds on it.
/// </summary>
public partial class ToolStripLabel : ToolStripItem {
  /// <summary>Creates an empty label.</summary>
  public ToolStripLabel() { }

  /// <summary>Creates a label with the given caption.</summary>
  public ToolStripLabel(string text) => this.Text = text;

  /// <summary>Creates a label with a caption and an icon, as Windows Forms does.</summary>
  /// <param name="text">The caption; <see langword="null"/> for none.</param>
  /// <param name="image">The icon; <see langword="null"/> for none.</param>
  public ToolStripLabel(string? text, IImage? image) => this.InitializeFrom(text, image, null, null);

  /// <summary>Creates a label with a caption and an icon that is a hyperlink when <paramref name="isLink"/> says so.</summary>
  /// <param name="text">The caption; <see langword="null"/> for none.</param>
  /// <param name="image">The icon; <see langword="null"/> for none.</param>
  /// <param name="isLink">The label's <see cref="IsLink"/>.</param>
  public ToolStripLabel(string? text, IImage? image, bool isLink) : this(text, image, isLink, null, null) { }

  /// <summary>Creates a label with a caption, an icon, the link flag and a <see cref="ToolStripItem.Click"/> handler.</summary>
  /// <param name="text">The caption; <see langword="null"/> for none.</param>
  /// <param name="image">The icon; <see langword="null"/> for none.</param>
  /// <param name="isLink">The label's <see cref="IsLink"/>.</param>
  /// <param name="onClick">Subscribed to <see cref="ToolStripItem.Click"/>; <see langword="null"/> for none.</param>
  public ToolStripLabel(string? text, IImage? image, bool isLink, EventHandler? onClick) : this(text, image, isLink, onClick, null) { }

  /// <summary>Creates a label with a caption, an icon, the link flag, a <see cref="ToolStripItem.Click"/> handler and a <see cref="ToolStripItem.Name"/>.</summary>
  /// <param name="text">The caption; <see langword="null"/> for none.</param>
  /// <param name="image">The icon; <see langword="null"/> for none.</param>
  /// <param name="isLink">The label's <see cref="IsLink"/>.</param>
  /// <param name="onClick">Subscribed to <see cref="ToolStripItem.Click"/>; <see langword="null"/> for none.</param>
  /// <param name="name">The item's <see cref="ToolStripItem.Name"/>; <see langword="null"/> for none.</param>
  public ToolStripLabel(string? text, IImage? image, bool isLink, EventHandler? onClick, string? name) {
    this.InitializeFrom(text, image, onClick, name);
    this.IsLink = isLink;
  }

  /// <summary>Only a link label takes the highlight.</summary>
  public override bool CanSelect => this.IsLink;

  /// <summary>Whether the label is a hyperlink: link colours, underline and the hand cursor.</summary>
  public bool IsLink {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.NotifyOwner();
    }
  }

  /// <summary>When the link is underlined. <see cref="NativeForms.LinkBehavior.SystemDefault"/>
  /// underlines always, as every desktop does.</summary>
  public LinkBehavior LinkBehavior {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.NotifyOwner();
    }
  }

  /// <summary>The colour of a link not yet visited; <see cref="Color.Empty"/> takes the theme's accent.</summary>
  public Color LinkColor {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.NotifyOwner();
    }
  }

  /// <summary>The colour of the link while it is pressed; <see cref="Color.Empty"/> darkens the
  /// accent toward the text colour.</summary>
  public Color ActiveLinkColor {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.NotifyOwner();
    }
  }

  /// <summary>The colour of a visited link; <see cref="Color.Empty"/> greys the accent.</summary>
  public Color VisitedLinkColor {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.NotifyOwner();
    }
  }

  /// <summary>Whether the link has been followed, which draws it in <see cref="VisitedLinkColor"/>.
  /// Set by the application, typically in the <see cref="ToolStripItem.Click"/> handler.</summary>
  public bool LinkVisited {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.NotifyOwner();
    }
  }

  /// <summary>Whether the label acts as a link right now: a link that is enabled.</summary>
  internal bool ActsAsLink => this.IsLink && this.Enabled;

  /// <summary>The caption colour for the label's state.</summary>
  internal Color CaptionColor(ITheme theme, bool pressed) {
    if (!this.Enabled)
      return theme.DisabledText;

    if (!this.IsLink)
      return theme.ControlText;

    if (pressed)
      return this.ActiveLinkColor.IsEmpty ? Blend(theme.Accent, theme.ControlText, 30) : this.ActiveLinkColor;

    if (this.LinkVisited)
      return this.VisitedLinkColor.IsEmpty ? Blend(theme.Accent, theme.DisabledText, 50) : this.VisitedLinkColor;

    return this.LinkColor.IsEmpty ? theme.Accent : this.LinkColor;
  }

  /// <summary>Whether the caption is underlined, given whether the pointer rests on it.</summary>
  internal bool Underlined(bool hovered) => this.ActsAsLink && this.LinkBehavior switch {
    LinkBehavior.NeverUnderline => false,
    LinkBehavior.HoverUnderline => hovered,
    _ => true,
  };

  /// <summary>Draws the caption middle-left in <paramref name="bounds"/>, underlined when the link
  /// state asks for it. Measures but never allocates.</summary>
  internal void PaintCaption(IGraphics g, ITheme theme, Rectangle bounds, bool hovered, bool pressed) {
    var color = this.CaptionColor(theme, pressed);
    var font = theme.DefaultFont;
    ToolStripRenderer.PaintMnemonicText(g, font, color, this, bounds);
    if (!this.Underlined(hovered))
      return;

    var extent = g.MeasureText(this.DisplayText, font);
    var y = bounds.Y + ((bounds.Height + extent.Height) / 2) - 1;
    g.DrawLine(color, bounds.X, y, bounds.X + Math.Min(extent.Width, bounds.Width) - 1, y);
  }

  /// <summary>Linearly blends <paramref name="from"/> toward <paramref name="to"/> by <paramref name="percent"/>.</summary>
  private static Color Blend(Color from, Color to, int percent)
      => Color.FromArgb(
          0xFF,
          from.R + ((to.R - from.R) * percent / 100),
          from.G + ((to.G - from.G) * percent / 100),
          from.B + ((to.B - from.B) * percent / 100));
}
