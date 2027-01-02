using System.Drawing;
using Hawkynt.NativeForms.WinForms.Drawing;

namespace Hawkynt.NativeForms.WinForms;

/// <summary>The members of WinForms' <c>System.Windows.Forms.Cursor</c> that draw it with GDI+ (#769).</summary>
public static class CursorCompat {
  extension(Cursor cursor) {
    /// <summary>
    /// Draws the cursor at its own size at <paramref name="targetRect"/>'s top-left corner, clipped to the rectangle, as
    /// WinForms' <c>Cursor.Draw</c>. A bitmap cursor draws its pixels; a stock cursor is the platform's own, which
    /// offers no image to draw, and draws nothing.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="g"/> is <see langword="null"/>.</exception>
    public void Draw(Graphics g, Rectangle targetRect) {
      ArgumentNullException.ThrowIfNull(g);
      if (cursor.ToImage() is not { } image)
        return;

      var size = new Size(Math.Min(image.Width, targetRect.Width), Math.Min(image.Height, targetRect.Height));
      if (size.Width > 0 && size.Height > 0)
        g.DrawImage(image, new Rectangle(targetRect.Location, size), new Rectangle(Point.Empty, size), GraphicsUnit.Pixel);
    }

    /// <summary>
    /// Draws the cursor stretched to fill <paramref name="targetRect"/>, as WinForms' <c>Cursor.DrawStretched</c>; a stock
    /// cursor draws nothing (see <c>Draw</c>).
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="g"/> is <see langword="null"/>.</exception>
    public void DrawStretched(Graphics g, Rectangle targetRect) {
      ArgumentNullException.ThrowIfNull(g);
      if (cursor.ToImage() is { } image)
        g.DrawImage(image, targetRect);
    }
  }
}
