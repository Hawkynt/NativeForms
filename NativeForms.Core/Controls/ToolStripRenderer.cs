using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// Paints the parts of a strip — its background, border and grip, each item's background, image and caption,
/// separators, drop-down arrows and the overflow button — in the colours of the strip's <see cref="ITheme"/>.
/// Derive from <see cref="ToolStripProfessionalRenderer"/> or <see cref="ToolStripSystemRenderer"/> and
/// override the <c>OnRender…</c> methods to restyle strips, then assign the renderer to
/// <see cref="ToolStripBase.Renderer"/> or <see cref="ToolStripManager.Renderer"/>.
/// </summary>
/// <remarks>
/// The shape is Windows Forms': a public <c>Draw…</c> method per part calls the protected virtual
/// <c>OnRender…</c> that paints it. The arguments are reused by the strip for every part of a paint pass,
/// so a renderer allocates nothing per frame unless it chooses to; coordinates are the strip's.
/// </remarks>
public abstract partial class ToolStripRenderer {
  /// <summary>Creates a renderer.</summary>
  protected ToolStripRenderer() { }

  /// <summary>
  /// The greyed copy of <paramref name="normalImage"/> a disabled item shows: the image's own
  /// <see cref="IImage.DisabledImage"/>, which the backend realises from its pixels, or <paramref name="normalImage"/>
  /// itself when the image has none (an image without pixels to grey).
  /// </summary>
  /// <exception cref="ArgumentNullException"><paramref name="normalImage"/> is <see langword="null"/>.</exception>
  public static IImage CreateDisabledImage(IImage normalImage) {
    ArgumentNullException.ThrowIfNull(normalImage);
    return normalImage.DisabledImage ?? normalImage;
  }

  /// <summary>Paints the strip's background.</summary>
  public void DrawToolStripBackground(ToolStripRenderEventArgs e) {
    this.OnRenderToolStripBackground(e);
    this.Raise(_renderToolStripBackgroundEvent, e);
  }

  /// <summary>Paints the strip's border, after the items.</summary>
  public void DrawToolStripBorder(ToolStripRenderEventArgs e) {
    this.OnRenderToolStripBorder(e);
    this.Raise(_renderToolStripBorderEvent, e);
  }

  /// <summary>Paints the strip's grip.</summary>
  public void DrawGrip(ToolStripGripRenderEventArgs e) {
    this.OnRenderGrip(e);
    this.Raise(_renderGripEvent, e);
  }

  /// <summary>Paints the background of a button (also a label or a host slot that has a <see cref="ToolStripItem.BackColor"/>).</summary>
  public void DrawButtonBackground(ToolStripItemRenderEventArgs e) {
    this.OnRenderButtonBackground(e);
    this.Raise(_renderButtonBackgroundEvent, e);
  }

  /// <summary>Paints the background of a drop-down button.</summary>
  public void DrawDropDownButtonBackground(ToolStripItemRenderEventArgs e) {
    this.OnRenderDropDownButtonBackground(e);
    this.Raise(_renderDropDownButtonBackgroundEvent, e);
  }

  /// <summary>Paints the background of a split button, its divider included.</summary>
  public void DrawSplitButton(ToolStripItemRenderEventArgs e) {
    this.OnRenderSplitButtonBackground(e);
    this.Raise(_renderSplitButtonBackgroundEvent, e);
  }

  /// <summary>Paints the background and the chevron of the overflow button.</summary>
  public void DrawOverflowButtonBackground(ToolStripItemRenderEventArgs e) {
    this.OnRenderOverflowButtonBackground(e);
    this.Raise(_renderOverflowButtonBackgroundEvent, e);
  }

  /// <summary>Paints the fill of an item's own <see cref="ToolStripItem.BackColor"/>.</summary>
  public void DrawItemBackground(ToolStripItemRenderEventArgs e) {
    this.OnRenderItemBackground(e);
    this.Raise(_renderItemBackgroundEvent, e);
  }

  /// <summary>Paints an item's image.</summary>
  public void DrawItemImage(ToolStripItemImageRenderEventArgs e) {
    this.OnRenderItemImage(e);
    this.Raise(_renderItemImageEvent, e);
  }

  /// <summary>Paints an item's caption.</summary>
  public void DrawItemText(ToolStripItemTextRenderEventArgs e) {
    this.OnRenderItemText(e);
    this.Raise(_renderItemTextEvent, e);
  }

  /// <summary>Paints a separator.</summary>
  public void DrawSeparator(ToolStripSeparatorRenderEventArgs e) {
    this.OnRenderSeparator(e);
    this.Raise(_renderSeparatorEvent, e);
  }

  /// <summary>Paints a drop-down arrow.</summary>
  public void DrawArrow(ToolStripArrowRenderEventArgs e) {
    this.OnRenderArrow(e);
    this.Raise(_renderArrowEvent, e);
  }

  /// <summary>Fills the strip with its background colour.</summary>
  protected virtual void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
      => e.Graphics.FillRectangle(e.BackColor, e.AffectedBounds);

  /// <summary>Paints no border; the stock renderers do not frame a strip.</summary>
  protected virtual void OnRenderToolStripBorder(ToolStripRenderEventArgs e) { }

  /// <summary>Paints the grip as a column (or row) of dots in the border colour, each with a light shadow.</summary>
  protected virtual void OnRenderGrip(ToolStripGripRenderEventArgs e) {
    if (e.GripStyle != ToolStripGripStyle.Visible)
      return;

    var g = e.Graphics;
    var b = e.GripBounds;
    var vertical = e.GripDisplayStyle == ToolStripGripDisplayStyle.Vertical;
    var length = vertical ? b.Height : b.Width;
    var across = vertical ? b.X + ((b.Width - 3) / 2) : b.Y + ((b.Height - 3) / 2);
    for (var along = 2; along + 2 <= length - 2; along += 4) {
      var (x, y) = vertical ? (across, b.Y + along) : (b.X + along, across);
      g.FillRectangle(e.Theme.FieldBackground, new(x + 1, y + 1, 2, 2));
      g.FillRectangle(e.Theme.Border, new(x, y, 2, 2));
    }
  }

  /// <summary>Paints a button's hot, pressed and checked states.</summary>
  protected virtual void OnRenderButtonBackground(ToolStripItemRenderEventArgs e) { }

  /// <summary>Paints a drop-down button like a button.</summary>
  protected virtual void OnRenderDropDownButtonBackground(ToolStripItemRenderEventArgs e) => this.OnRenderButtonBackground(e);

  /// <summary>Paints a split button like a button, with the divider in front of its arrow zone.</summary>
  protected virtual void OnRenderSplitButtonBackground(ToolStripItemRenderEventArgs e) {
    this.OnRenderButtonBackground(e);
    if (e.Item is not ToolStripSplitButton split)
      return;

    var b = e.ItemBounds;
    var left = b.Right - split.DropDownButtonWidth;
    e.Graphics.DrawLine(e.Theme.Border, left, b.Y + 3, left, b.Bottom - 4);
  }

  /// <summary>Paints the overflow button like a button, and its chevron: a bar over a down-pointing triangle.</summary>
  protected virtual void OnRenderOverflowButtonBackground(ToolStripItemRenderEventArgs e) {
    this.OnRenderButtonBackground(e);
    var b = e.ItemBounds;
    var color = e.Pressed && this.FillsPressed ? e.Theme.SelectionText : e.Theme.ControlText;
    var midY = b.Y + (b.Height / 2);
    if (e.ToolStrip is not ToolStrip { IsVertical: true }) {
      e.Graphics.DrawLine(color, b.X + 4, midY - 6, b.X + 11, midY - 6);
      Glyphs.PaintTriangle(e.Graphics, color, new(b.X + 4, midY - 3, 8, 5), GlyphDirection.Down);
    } else {
      var midX = b.X + (b.Width / 2);
      e.Graphics.DrawLine(color, midX - 6, b.Y + 4, midX - 6, b.Y + 11);
      Glyphs.PaintTriangle(e.Graphics, color, new(midX - 3, b.Y + 4, 5, 8), GlyphDirection.Right);
    }
  }

  /// <summary>Fills the item's slot with its <see cref="ToolStripItem.BackColor"/>, when it has one.</summary>
  protected virtual void OnRenderItemBackground(ToolStripItemRenderEventArgs e) {
    if (e.Item is { BackColor: { IsEmpty: false } color })
      e.Graphics.FillRectangle(color, e.ItemBounds);
  }

  /// <summary>Draws the item's image in its box.</summary>
  protected virtual void OnRenderItemImage(ToolStripItemImageRenderEventArgs e) {
    IconPlacement.Draw(e.Graphics, e.Image, e.ImageRectangle, e.Item?.IconScaling ?? Drawing.ImageScaling.Crisp,
        e.Item is { RightToLeftAutoMirrorImage: true } && e.ToolStrip is { IsRightToLeft: true });
  }

  /// <summary>Draws the caption, its mnemonic underlined; a vertical caption is turned a quarter.</summary>
  protected virtual void OnRenderItemText(ToolStripItemTextRenderEventArgs e) {
    if (e.TextDirection is ToolStripTextDirection.Vertical90 or ToolStripTextDirection.Vertical270) {
      e.Graphics.DrawTextRotated(e.Text, e.TextFont, e.TextColor, e.TextRectangle, e.TextDirection == ToolStripTextDirection.Vertical90);
      return;
    }

    if (e.Item is { } item && ReferenceEquals(item.DisplayText, e.Text))
      PaintMnemonicText(e.Graphics, e.TextFont, e.TextColor, item, e.TextRectangle);
    else
      e.Graphics.DrawText(e.Text, e.TextFont, e.TextColor, e.TextRectangle, ToolStripItemTextRenderEventArgs.ToAlignment(e.TextFormat),
          (e.TextFormat & (TextFormatFlags.EndEllipsis | TextFormatFlags.WordEllipsis | TextFormatFlags.PathEllipsis)) != 0 ? TextTrimming.Ellipsis : TextTrimming.None);
  }

  /// <summary>Draws a separator as a line in the border colour across the middle of its slot.</summary>
  protected virtual void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e) {
    var b = e.ItemBounds;
    if (e.Vertical) {
      var mid = b.X + (b.Width / 2);
      e.Graphics.DrawLine(e.Theme.Border, mid, b.Y + 3, mid, b.Bottom - 4);
    } else {
      var mid = b.Y + (b.Height / 2);
      e.Graphics.DrawLine(e.Theme.Border, b.X + 3, mid, b.Right - 4, mid);
    }
  }

  /// <summary>Draws a small solid triangle pointing the arrow's way, centred in its box.</summary>
  protected virtual void OnRenderArrow(ToolStripArrowRenderEventArgs e) {
    var b = e.ArrowRectangle;
    var horizontal = e.Direction is ArrowDirection.Left or ArrowDirection.Right;
    var box = horizontal
        ? new Rectangle(b.X + ((b.Width - 4) / 2), b.Y + ((b.Height - 6) / 2), 4, 6)
        : new Rectangle(b.X + ((b.Width - 6) / 2), b.Y + (b.Height / 2) - 1, 6, 4);
    var direction = e.Direction switch {
      ArrowDirection.Left => GlyphDirection.Left,
      ArrowDirection.Right => GlyphDirection.Right,
      ArrowDirection.Up => GlyphDirection.Up,
      _ => GlyphDirection.Down,
    };

    Glyphs.PaintTriangle(e.Graphics, e.ArrowColor, box, direction);
  }

  /// <summary>Whether this look fills a pressed item with the selection colour, which turns its caption to the selection text colour.</summary>
  private protected virtual bool FillsPressed => false;

  /// <summary>The colour of an item's caption in its current state.</summary>
  internal Color TextColorFor(ITheme theme, ToolStripItem item, bool pressed)
      => !item.Enabled ? theme.DisabledText
          : pressed && this.FillsPressed ? theme.SelectionText
          : item.ForeColor is { IsEmpty: false } fore ? fore
          : theme.ControlText;

  // --- The helpers every strip surface shares --------------------------------------------------

  /// <summary>
  /// Draws an item's caption middle-left in <paramref name="bounds"/> and underlines its mnemonic
  /// character. The item caches its parsed mnemonic strings, so this measures but never allocates.
  /// </summary>
  /// <param name="g">The surface.</param>
  /// <param name="font">The caption's font.</param>
  /// <param name="color">The caption's colour.</param>
  /// <param name="item">The item whose caption is drawn.</param>
  /// <param name="bounds">Where it goes.</param>
  /// <param name="rightToLeft">Whether the caption is aligned to the right edge instead, as in a right-to-left menu.</param>
  internal static void PaintMnemonicText(IGraphics g, Font font, Color color, ToolStripItem item, Rectangle bounds, bool rightToLeft = false) {
    var text = item.DisplayText;
    g.DrawText(text, font, color, bounds, rightToLeft ? ContentAlignment.MiddleRight : ContentAlignment.MiddleLeft);
    if (item.MnemonicIndex < 0)
      return;

    var textSize = g.MeasureText(text, font);
    var prefixWidth = item.MnemonicPrefix.Length > 0 ? g.MeasureText(item.MnemonicPrefix, font).Width : 0;
    var charWidth = g.MeasureText(item.MnemonicCharText, font).Width;
    var x = !rightToLeft ? bounds.X + prefixWidth
      : text[item.MnemonicIndex] is >= '\u0590' and <= '\u08FF' ? bounds.Right - prefixWidth - charWidth // Hebrew and Arabic run leftwards
      : bounds.Right - textSize.Width + prefixWidth;
    var y = bounds.Y + ((bounds.Height + textSize.Height) / 2) - 1;
    g.DrawLine(color, x, y, x + charWidth - 1, y);
  }

  /// <summary>Draws the two-stroke check mark of a checked menu item, centered in the leading column.</summary>
  internal static void PaintCheckMark(IGraphics g, Color color, int x, int y, int columnWidth, int rowHeight) {
    var cx = x + (columnWidth / 2);
    var cy = y + (rowHeight / 2);
    g.DrawLine(color, cx - 4, cy, cx - 1, cy + 3, 2);
    g.DrawLine(color, cx - 1, cy + 3, cx + 4, cy - 4, 2);
  }

  /// <summary>Draws the mixed mark of an <see cref="CheckState.Indeterminate"/> menu item — a short
  /// bar, the menu sibling of a mixed check box — centered in the leading column.</summary>
  internal static void PaintMixedMark(IGraphics g, Color color, int x, int y, int columnWidth, int rowHeight)
      => g.FillRectangle(color, new(x + (columnWidth / 2) - 4, y + (rowHeight / 2) - 1, 8, 2));

  /// <summary>Draws the filled radio bullet of a group-checked menu item, centered in the leading column.</summary>
  internal static void PaintRadioMark(IGraphics g, Color color, int x, int y, int columnWidth, int rowHeight)
      => g.FillEllipse(color, new(x + ((columnWidth - 6) / 2), y + ((rowHeight - 6) / 2), 6, 6));

  /// <summary>
  /// Draws the edges of <paramref name="bounds"/> named by <paramref name="sides"/> in
  /// <paramref name="style"/>: one line in the border colour when flat, otherwise a bevel of the
  /// border colour as shade and the field background as light, one line wide for the
  /// <c>…Inner</c>/<c>…Outer</c> styles and two lines for the others.
  /// </summary>
  internal static void PaintBorder(IGraphics g, ITheme theme, Rectangle bounds, ToolStripStatusLabelBorderSides sides, Border3DStyle style) {
    if (sides == ToolStripStatusLabelBorderSides.None || bounds.Width <= 0 || bounds.Height <= 0)
      return;

    var shade = theme.Border;
    var light = theme.FieldBackground;
    switch (style) {
      case Border3DStyle.Raised:
        PaintEdges(g, bounds, sides, light, shade);
        PaintEdges(g, Inset(bounds), sides, light, shade);
        return;

      case Border3DStyle.RaisedInner or Border3DStyle.RaisedOuter:
        PaintEdges(g, bounds, sides, light, shade);
        return;

      case Border3DStyle.Sunken:
        PaintEdges(g, bounds, sides, shade, light);
        PaintEdges(g, Inset(bounds), sides, shade, light);
        return;

      case Border3DStyle.SunkenInner or Border3DStyle.SunkenOuter:
        PaintEdges(g, bounds, sides, shade, light);
        return;

      case Border3DStyle.Etched:
        PaintEdges(g, bounds, sides, shade, light);
        PaintEdges(g, Inset(bounds), sides, light, shade);
        return;

      case Border3DStyle.Bump:
        PaintEdges(g, bounds, sides, light, shade);
        PaintEdges(g, Inset(bounds), sides, shade, light);
        return;

      default:
        PaintEdges(g, bounds, sides, shade, shade);
        return;
    }
  }

  private static Rectangle Inset(Rectangle bounds) => new(bounds.X + 1, bounds.Y + 1, Math.Max(0, bounds.Width - 2), Math.Max(0, bounds.Height - 2));

  /// <summary>One line along each named edge: <paramref name="topLeft"/> on the top and left ones,
  /// <paramref name="bottomRight"/> on the bottom and right ones.</summary>
  private static void PaintEdges(IGraphics g, Rectangle b, ToolStripStatusLabelBorderSides sides, Color topLeft, Color bottomRight) {
    if (b.Width <= 0 || b.Height <= 0)
      return;

    var right = b.Right - 1;
    var bottom = b.Bottom - 1;
    if ((sides & ToolStripStatusLabelBorderSides.Top) != 0)
      g.DrawLine(topLeft, b.X, b.Y, right, b.Y);
    if ((sides & ToolStripStatusLabelBorderSides.Left) != 0)
      g.DrawLine(topLeft, b.X, b.Y, b.X, bottom);
    if ((sides & ToolStripStatusLabelBorderSides.Bottom) != 0)
      g.DrawLine(bottomRight, b.X, bottom, right, bottom);
    if ((sides & ToolStripStatusLabelBorderSides.Right) != 0)
      g.DrawLine(bottomRight, right, b.Y, right, bottom);
  }
}
