using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.WinForms.Drawing;

namespace Hawkynt.NativeForms.WinForms;

/// <summary>
/// The picture exports <c>SimpleChart</c>, <c>AdvancedChart</c> and <c>DiagramControl</c> of
/// <c>FrameworkExtensions.System.Windows.Forms</c> have, for any control that paints itself.
/// </summary>
public static class ImageExportCompat {
  extension(OwnerDrawnControl control) {
    /// <summary>
    /// The control as it paints on screen, on a new bitmap of <paramref name="width"/> by <paramref name="height"/>; 0
    /// takes the control's. Another size lays the control out anew, it does not stretch the picture.
    /// </summary>
    /// <remarks>
    /// For another size the control has that size while it paints, so its <see cref="Control.SizeChanged"/> is raised
    /// twice; its parent does not lay out meanwhile.
    /// </remarks>
    /// <exception cref="PlatformNotSupportedException">No backend is registered.</exception>
    public IImage ToImage(int width = 0, int height = 0) {
      ArgumentNullException.ThrowIfNull(control);
      var size = new Size(width > 0 ? width : control.Width, height > 0 ? height : control.Height);
      var bitmap = Bitmaps.Create(size.Width, size.Height);
      var graphics = bitmap.Graphics;
      graphics.FillRectangle(control.BackColor, new(Point.Empty, size));
      var before = control.Bounds;
      if (size == before.Size) {
        control.DrawTo(graphics);
        return bitmap;
      }

      var parent = control.Parent;
      parent?.SuspendLayout();
      try {
        control.Size = size;
        control.DrawTo(graphics);
      } finally {
        control.Bounds = before;
        parent?.ResumeLayout(false);
      }

      return bitmap;
    }

    /// <summary>Writes the control as it paints on screen into a picture file, as PNG unless <paramref name="format"/> says otherwise.</summary>
    /// <exception cref="PlatformNotSupportedException">No backend is registered.</exception>
    public void SaveAsImage(string path, ImageFormat? format = null) {
      using var image = control.ToImage();
      image.Save(path, format ?? ImageFormat.Png);
    }
  }
}
