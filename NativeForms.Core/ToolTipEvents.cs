using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>Data for <see cref="ToolTip.Popup"/>: the tip about to show, its size, and a veto.</summary>
public sealed class PopupEventArgs : EventArgs {
  /// <summary>Arguments for the tip of <paramref name="associatedControl"/> about to show at <paramref name="size"/>.</summary>
  public PopupEventArgs(IWin32Window? associatedWindow, Control associatedControl, bool isBalloon, Size size) {
    this.AssociatedWindow = associatedWindow;
    this.AssociatedControl = associatedControl;
    this.IsBalloon = isBalloon;
    this.ToolTipSize = size;
  }

  /// <summary>The window the tip shows for: the control it belongs to.</summary>
  public IWin32Window? AssociatedWindow { get; }

  /// <summary>The control the tip belongs to.</summary>
  public Control AssociatedControl { get; }

  /// <summary>Whether the tip is a balloon (<see cref="ToolTip.IsBalloon"/>).</summary>
  public bool IsBalloon { get; }

  /// <summary>
  /// The tip's size in device pixels — the measured text plus padding until a handler changes it.
  /// An owner-drawn tip sets the size its <see cref="ToolTip.Draw"/> handler needs. Ignored for a
  /// platform tip, which sizes itself.
  /// </summary>
  public Size ToolTipSize { get; set; }

  /// <summary>Set to keep the tip from showing this time.</summary>
  public bool Cancel { get; set; }
}

/// <summary>Data for <see cref="ToolTip.Draw"/>: the surface of an owner-drawn tip and its content.</summary>
public sealed class DrawToolTipEventArgs : EventArgs {
  internal DrawToolTipEventArgs(IGraphics graphics, Control associatedControl, Rectangle bounds, string toolTipText, ITheme theme) {
    this.Graphics = graphics;
    this.AssociatedWindow = associatedControl;
    this.AssociatedControl = associatedControl;
    this.Bounds = bounds;
    this.ToolTipText = toolTipText;
    this.Theme = theme;
    this.Font = theme.DefaultFont;
  }

  /// <summary>
  /// Arguments for drawing the tip of <paramref name="associatedControl"/> onto <paramref name="graphics"/> in the
  /// given colours and font; the border comes from the application's theme.
  /// </summary>
  /// <exception cref="ArgumentNullException"><paramref name="graphics"/> is <see langword="null"/>.</exception>
  public DrawToolTipEventArgs(IGraphics graphics, IWin32Window? associatedWindow, Control associatedControl, Rectangle bounds, string? toolTipText,
      Color backColor, Color foreColor, Font font)
      : this(graphics ?? throw new ArgumentNullException(nameof(graphics)), associatedControl, bounds, toolTipText ?? string.Empty, Application.Theme ?? Application.SystemTheme) {
    this.AssociatedWindow = associatedWindow;
    this.BackColor = backColor;
    this.ForeColor = foreColor;
    this.Font = font;
  }

  /// <summary>The tip's drawing surface.</summary>
  public IGraphics Graphics { get; }

  /// <summary>The window the tip shows for: the control it belongs to.</summary>
  public IWin32Window? AssociatedWindow { get; }

  /// <summary>The control the tip belongs to.</summary>
  public Control AssociatedControl { get; }

  /// <summary>The font the tip's text is drawn in: the theme's tip font.</summary>
  public Font Font { get; }

  /// <summary>The whole tip, at the origin, in the size <see cref="ToolTip.Popup"/> settled on.</summary>
  public Rectangle Bounds { get; }

  /// <summary>The text registered for <see cref="AssociatedControl"/>.</summary>
  public string ToolTipText { get; }

  /// <summary>The theme the standard tip paints with, for matching colours and font.</summary>
  public ITheme Theme { get; }

  /// <summary>The tip's background: <see cref="ToolTip.BackColor"/>, or the theme's when that is not set.</summary>
  public Color BackColor { get; init; }

  /// <summary>The tip's text colour: <see cref="ToolTip.ForeColor"/>, or the theme's when that is not set.</summary>
  public Color ForeColor { get; init; }

  /// <summary>Fills <see cref="Bounds"/> with the tip background, <see cref="BackColor"/>.</summary>
  public void DrawBackground() => this.Graphics.FillRectangle(this.BackColor.IsEmpty ? this.Theme.FieldBackground : this.BackColor, this.Bounds);

  /// <summary>Draws the standard one-pixel tip border along the edge of <see cref="Bounds"/>.</summary>
  public void DrawBorder()
      => this.Graphics.DrawRectangle(this.Theme.Border, new(this.Bounds.X, this.Bounds.Y, this.Bounds.Width - 1, this.Bounds.Height - 1));

  /// <summary>Draws <see cref="ToolTipText"/> where the standard tip puts it.</summary>
  public void DrawText() => this.Graphics.DrawText(this.ToolTipText, this.Font, this.TextColor, this.TextBounds);

  /// <summary>
  /// Draws <see cref="ToolTipText"/> in the standard tip's text box, aligned, wrapped and trimmed as
  /// <paramref name="flags"/> asks.
  /// </summary>
  public void DrawText(TextFormatFlags flags)
      => this.Graphics.DrawText(this.ToolTipText, this.Font, this.TextColor, this.TextBounds, ToolStripItemTextRenderEventArgs.ToAlignment(flags),
          (flags & (TextFormatFlags.EndEllipsis | TextFormatFlags.WordEllipsis | TextFormatFlags.PathEllipsis)) != 0 ? TextTrimming.Ellipsis : TextTrimming.None);

  private Color TextColor => this.ForeColor.IsEmpty ? this.Theme.ControlText : this.ForeColor;

  private Rectangle TextBounds {
    get {
      const int Padding = ToolTip.TextPadding;
      return new(this.Bounds.X + Padding, this.Bounds.Y + Padding, this.Bounds.Width - (2 * Padding), this.Bounds.Height - (2 * Padding));
    }
  }
}

/// <summary>The icon in a tip's or a tray balloon's title row, as in WinForms.</summary>
public enum ToolTipIcon {
  /// <summary>No icon.</summary>
  None,

  /// <summary>An information icon.</summary>
  Info,

  /// <summary>A warning icon.</summary>
  Warning,

  /// <summary>An error icon.</summary>
  Error,
}
