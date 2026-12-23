using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// The panel a <see cref="DesignScene"/> shows the form's client area in. Besides being a plain panel it
/// can draw the layout grid as dots under the controls, which the surface view turns on.
/// </summary>
internal sealed class DesignRootPanel : Panel {
  /// <summary>The form's <c>RightToLeftLayout</c>: with a right-to-left direction the preview mirrors where the controls sit, as the form will.</summary>
  public bool RightToLeftLayout {
    get => this.RightToLeftLayoutValue;
    set => this.SetRightToLeftLayout(value);
  }

  private protected override bool SupportsRightToLeftLayout => true;

  // The panel stands in for the form's client area, which places its children mirrored but is not
  // itself drawn mirrored.
  private protected override bool MirrorsOwnSurface => false;

  /// <summary>The grid pitch the dots are drawn at; empty (the default) draws none.</summary>
  public Size GridDots {
    get;
    set {
      if (field == value)
        return;

      field = value;
      this.Invalidate();
    }
  }

  protected override void OnPaint(PaintEventArgs e) {
    base.OnPaint(e);
    DrawGrid(e.Graphics, this.GridDots, this.Size, 1, Point.Empty, GridColor(this.BackColor));
  }

  /// <summary>A dot colour that shows on the given background: darker on a light one, lighter on a dark one.</summary>
  public static Color GridColor(Color back) {
    var light = (back.R * 299 + back.G * 587 + back.B * 114) / 1000 >= 128;
    return light ? Color.FromArgb(back.R * 3 / 5, back.G * 3 / 5, back.B * 3 / 5) : Color.FromArgb(back.R + (255 - back.R) * 2 / 5, back.G + (255 - back.G) * 2 / 5, back.B + (255 - back.B) * 2 / 5);
  }

  /// <summary>One-pixel dots at every grid crossing of an area, zoomed but always a single pixel in size.</summary>
  /// <param name="g">Where to draw.</param>
  /// <param name="pitch">The grid pitch in design pixels; empty draws nothing.</param>
  /// <param name="size">The area in design pixels.</param>
  /// <param name="scale">The zoom.</param>
  /// <param name="origin">Where design (0, 0) lands in <paramref name="g"/>.</param>
  /// <param name="color">The dot colour.</param>
  public static void DrawGrid(IGraphics g, Size pitch, Size size, double scale, Point origin, Color color) {
    if (pitch.Width <= 0 || pitch.Height <= 0)
      return;

    for (var y = pitch.Height; y < size.Height; y += pitch.Height)
      for (var x = pitch.Width; x < size.Width; x += pitch.Width)
        g.FillRectangle(color, new(origin.X + (int)Math.Round(x * scale), origin.Y + (int)Math.Round(y * scale), 1, 1));
  }
}
