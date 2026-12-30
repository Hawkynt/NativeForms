using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>Which way a <see cref="ToolStripRenderer"/> arrow points.</summary>
public enum ArrowDirection {
  /// <summary>Left.</summary>
  Left = 0,

  /// <summary>Up.</summary>
  Up = 1,

  /// <summary>Right.</summary>
  Right = 16,

  /// <summary>Down.</summary>
  Down = 17,
}

/// <summary>Which way a strip's grip runs.</summary>
public enum ToolStripGripDisplayStyle {
  /// <summary>Across a vertical strip.</summary>
  Horizontal = 0,

  /// <summary>Down a horizontal strip.</summary>
  Vertical = 1,
}

/// <summary>
/// What a <see cref="ToolStripRenderer"/> paints a strip-wide part with. A strip hands the same instance to
/// every call of a paint pass and refills it in between, so painting allocates nothing; a renderer reads
/// it during the call and keeps no reference to it.
/// </summary>
public partial class ToolStripRenderEventArgs : EventArgs {
  internal ToolStripRenderEventArgs() { }

  /// <summary>Arguments for painting all of <paramref name="toolStrip"/> in its own background colour,
  /// as converted code builds them to call a renderer itself.</summary>
  public ToolStripRenderEventArgs(IGraphics g, ToolStripBase toolStrip)
      : this(g, toolStrip, new(Point.Empty, (toolStrip ?? throw new ArgumentNullException(nameof(toolStrip))).Size),
          toolStrip.BackColor.IsEmpty ? ThemeOf(toolStrip).ControlBackground : toolStrip.BackColor) { }

  /// <summary>Arguments for painting <paramref name="affectedBounds"/> of <paramref name="toolStrip"/> in <paramref name="backColor"/>.</summary>
  public ToolStripRenderEventArgs(IGraphics g, ToolStripBase toolStrip, Rectangle affectedBounds, Color backColor) {
    ArgumentNullException.ThrowIfNull(g);
    ArgumentNullException.ThrowIfNull(toolStrip);
    this.Graphics = g;
    this.ToolStrip = toolStrip;
    this.Theme = ThemeOf(toolStrip);
    this.AffectedBounds = affectedBounds;
    this.BackColor = backColor;
  }

  /// <summary>The part of a drop-down's edge its owner item covers, which WinForms leaves unpainted;
  /// always empty here, as drop-downs are painted by the menu engine rather than through the renderer.</summary>
  public Rectangle ConnectedArea => Rectangle.Empty;

  /// <summary>The theme <paramref name="owner"/> paints in, or the application's while it has none.</summary>
  internal static ITheme ThemeOf(object? owner) => owner is OwnerDrawnControl drawn ? drawn.Theme : Application.Theme ?? Application.SystemTheme;

  /// <summary>Where to paint, in the strip's coordinates.</summary>
  public IGraphics Graphics { get; internal set; } = null!;

  /// <summary>The theme the strip paints in; renderers take their colours from it.</summary>
  public ITheme Theme { get; internal set; } = null!;

  /// <summary>The strip being painted.</summary>
  public ToolStripBase ToolStrip { get; internal set; } = null!;

  /// <summary>The area to paint.</summary>
  public Rectangle AffectedBounds { get; internal set; }

  /// <summary>The strip's background colour.</summary>
  public Color BackColor { get; internal set; }
}

/// <summary>What a <see cref="ToolStripRenderer"/> paints a strip's grip with.</summary>
public sealed partial class ToolStripGripRenderEventArgs : ToolStripRenderEventArgs {
  internal ToolStripGripRenderEventArgs() { }

  /// <summary>Arguments for painting the grip of <paramref name="toolStrip"/>.</summary>
  public ToolStripGripRenderEventArgs(IGraphics g, ToolStrip toolStrip) : base(g, toolStrip) {
    this.GripBounds = toolStrip.GripRectangle;
    this.GripStyle = toolStrip.GripStyle;
    this.GripDisplayStyle = toolStrip.IsVertical ? ToolStripGripDisplayStyle.Horizontal : ToolStripGripDisplayStyle.Vertical;
  }

  /// <summary>The grip's box.</summary>
  public Rectangle GripBounds { get; internal set; }

  /// <summary>Which way the grip runs.</summary>
  public ToolStripGripDisplayStyle GripDisplayStyle { get; internal set; }

  /// <summary>Whether the strip shows its grip.</summary>
  public ToolStripGripStyle GripStyle { get; internal set; }
}

/// <summary>What a <see cref="ToolStripRenderer"/> paints one item's part with.</summary>
public partial class ToolStripItemRenderEventArgs : EventArgs {
  internal ToolStripItemRenderEventArgs() { }

  /// <summary>Arguments for painting <paramref name="item"/> in its slot on its strip, in its current state,
  /// as converted code builds them to call a renderer itself.</summary>
  public ToolStripItemRenderEventArgs(IGraphics g, ToolStripItem item) {
    ArgumentNullException.ThrowIfNull(g);
    ArgumentNullException.ThrowIfNull(item);
    var strip = item.Owner as ToolStripBase;
    this.Graphics = g;
    this.Item = item;
    this.ToolStrip = strip!;
    this.Theme = ToolStripRenderEventArgs.ThemeOf(strip);
    this.ItemBounds = item.Bounds;
    this.Selected = item.Selected;
    this.Pressed = item.Pressed;
    this.Checked = item is ToolStripButton { Checked: true } or ToolStripMenuItem { Checked: true };
    this.Enabled = item.Enabled;
  }

  /// <summary>Where to paint, in the strip's coordinates.</summary>
  public IGraphics Graphics { get; internal set; } = null!;

  /// <summary>The theme the strip paints in.</summary>
  public ITheme Theme { get; internal set; } = null!;

  /// <summary>The item being painted; <see langword="null"/> for the overflow button, which is not an item here.</summary>
  public ToolStripItem? Item { get; internal set; }

  /// <summary>The strip the item is on.</summary>
  public ToolStripBase ToolStrip { get; internal set; } = null!;

  /// <summary>The item's slot, in the strip's coordinates.</summary>
  public Rectangle ItemBounds { get; internal set; }

  /// <summary>Whether the item is the highlighted one (under the pointer).</summary>
  public bool Selected { get; internal set; }

  /// <summary>Whether the item is being pressed.</summary>
  public bool Pressed { get; internal set; }

  /// <summary>Whether the item shows as checked (a toggled button).</summary>
  public bool Checked { get; internal set; }

  /// <summary>Whether the item reacts to the user.</summary>
  public bool Enabled { get; internal set; }
}

/// <summary>What a <see cref="ToolStripRenderer"/> paints an item's caption with.</summary>
public sealed partial class ToolStripItemTextRenderEventArgs : ToolStripItemRenderEventArgs {
  internal ToolStripItemTextRenderEventArgs() { }

  /// <summary>Arguments for painting <paramref name="text"/> of <paramref name="item"/> in
  /// <paramref name="textRectangle"/>, placed as <paramref name="textAlign"/> says (it becomes <see cref="TextFormat"/>).</summary>
  public ToolStripItemTextRenderEventArgs(IGraphics g, ToolStripItem item, string text, Rectangle textRectangle, Color textColor, Font? textFont, ContentAlignment textAlign)
      : this(g, item, text, textRectangle, textColor, textFont, ToTextFormat(textAlign, item)) { }

  /// <summary>Arguments for painting <paramref name="text"/> of <paramref name="item"/> in
  /// <paramref name="textRectangle"/>, placed, wrapped and trimmed as <paramref name="format"/> says.</summary>
  public ToolStripItemTextRenderEventArgs(IGraphics g, ToolStripItem item, string text, Rectangle textRectangle, Color textColor, Font? textFont, TextFormatFlags format)
      : base(g, item) {
    this.Text = text ?? string.Empty;
    this.TextRectangle = textRectangle;
    this.TextColor = textColor;
    this.TextFont = textFont ?? item.Font ?? this.Theme.DefaultFont;
    this.TextDirection = item.EffectiveTextDirection;
    this.TextFormat = format;
  }

  /// <summary>WinForms' text flags for an alignment: the vertical and the horizontal part, and right to left
  /// for an item set to it.</summary>
  internal static TextFormatFlags ToTextFormat(ContentAlignment alignment, ToolStripItem? item) {
    var vertical = alignment switch {
      ContentAlignment.MiddleLeft or ContentAlignment.MiddleCenter or ContentAlignment.MiddleRight => TextFormatFlags.VerticalCenter,
      ContentAlignment.BottomLeft or ContentAlignment.BottomCenter or ContentAlignment.BottomRight => TextFormatFlags.Bottom,
      _ => TextFormatFlags.Top,
    };
    var horizontal = alignment switch {
      ContentAlignment.TopCenter or ContentAlignment.MiddleCenter or ContentAlignment.BottomCenter => TextFormatFlags.HorizontalCenter,
      ContentAlignment.TopRight or ContentAlignment.MiddleRight or ContentAlignment.BottomRight => TextFormatFlags.Right,
      _ => TextFormatFlags.Left,
    };
    return vertical | horizontal | (item?.RightToLeft == RightToLeft.Yes ? TextFormatFlags.RightToLeft : TextFormatFlags.Default);
  }

  /// <summary>The alignment <paramref name="format"/> asks for.</summary>
  internal static ContentAlignment ToAlignment(TextFormatFlags format) {
    var bottom = (format & TextFormatFlags.Bottom) != 0;
    var middle = !bottom && (format & TextFormatFlags.VerticalCenter) != 0;
    if ((format & TextFormatFlags.Right) != 0)
      return bottom ? ContentAlignment.BottomRight : middle ? ContentAlignment.MiddleRight : ContentAlignment.TopRight;
    if ((format & TextFormatFlags.HorizontalCenter) != 0)
      return bottom ? ContentAlignment.BottomCenter : middle ? ContentAlignment.MiddleCenter : ContentAlignment.TopCenter;
    return bottom ? ContentAlignment.BottomLeft : middle ? ContentAlignment.MiddleLeft : ContentAlignment.TopLeft;
  }

  /// <summary>The caption, without its mnemonic marker.</summary>
  public string Text { get; set; } = string.Empty;

  /// <summary>The caption's colour.</summary>
  public Color TextColor { get; set; }

  /// <summary>The caption's font.</summary>
  public Font TextFont { get; set; }

  /// <summary>The caption's box.</summary>
  public Rectangle TextRectangle { get; set; }

  /// <summary>Which way the caption runs.</summary>
  public ToolStripTextDirection TextDirection { get; set; } = ToolStripTextDirection.Horizontal;

  /// <summary>How the caption sits in <see cref="TextRectangle"/>: the stock renderers place a caption other than
  /// the item's own by its alignment and end it in an ellipsis for any of the ellipsis flags; the strip fills it from
  /// the item's <see cref="ToolStripItem.TextAlign"/>.</summary>
  public TextFormatFlags TextFormat { get; set; }
}

/// <summary>What a <see cref="ToolStripRenderer"/> paints an item's image with.</summary>
public sealed partial class ToolStripItemImageRenderEventArgs : ToolStripItemRenderEventArgs {
  internal ToolStripItemImageRenderEventArgs() { }

  /// <summary>Arguments for painting <paramref name="item"/>'s own <see cref="ToolStripItem.Image"/> in <paramref name="imageRectangle"/>.</summary>
  public ToolStripItemImageRenderEventArgs(IGraphics g, ToolStripItem item, Rectangle imageRectangle)
      : this(g, item, item?.Image!, imageRectangle) { }

  /// <summary>Arguments for painting <paramref name="image"/> for <paramref name="item"/> in <paramref name="imageRectangle"/>.</summary>
  public ToolStripItemImageRenderEventArgs(IGraphics g, ToolStripItem item, IImage image, Rectangle imageRectangle)
      : base(g, item) {
    this.Image = image;
    this.ImageRectangle = imageRectangle;
  }

  /// <summary>The image, already resolved for the item's state.</summary>
  public IImage Image { get; internal set; } = null!;

  /// <summary>The image's box.</summary>
  public Rectangle ImageRectangle { get; internal set; }
}

/// <summary>What a <see cref="ToolStripRenderer"/> paints a separator with.</summary>
public sealed partial class ToolStripSeparatorRenderEventArgs : ToolStripItemRenderEventArgs {
  internal ToolStripSeparatorRenderEventArgs() { }

  /// <summary>Arguments for painting <paramref name="separator"/>, its line running vertically when <paramref name="vertical"/>.</summary>
  public ToolStripSeparatorRenderEventArgs(IGraphics g, ToolStripSeparator separator, bool vertical) : base(g, separator) => this.Vertical = vertical;

  /// <summary>Whether the separator line runs vertically (between items of a horizontal strip).</summary>
  public bool Vertical { get; internal set; }
}

/// <summary>What a <see cref="ToolStripRenderer"/> paints a drop-down arrow with.</summary>
public sealed partial class ToolStripArrowRenderEventArgs : ToolStripItemRenderEventArgs {
  internal ToolStripArrowRenderEventArgs() { }

  /// <summary>Arguments for painting an arrow for <paramref name="toolStripItem"/> in <paramref name="arrowRectangle"/>.</summary>
  public ToolStripArrowRenderEventArgs(IGraphics g, ToolStripItem toolStripItem, Rectangle arrowRectangle, Color arrowColor, ArrowDirection arrowDirection)
      : base(g, toolStripItem) {
    this.ArrowRectangle = arrowRectangle;
    this.ArrowColor = arrowColor;
    this.Direction = arrowDirection;
  }

  /// <summary>The arrow's box.</summary>
  public Rectangle ArrowRectangle { get; set; }

  /// <summary>The arrow's colour.</summary>
  public Color ArrowColor { get; set; }

  /// <summary>Which way the arrow points.</summary>
  public ArrowDirection Direction { get; set; }
}
