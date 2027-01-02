using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Design;

/// <summary>A rendered design scene: its size, its pixels and the PNG of them.</summary>
/// <param name="Width">Width in pixels.</param>
/// <param name="Height">Height in pixels.</param>
/// <param name="Argb">Row-major 0xAARRGGBB pixels.</param>
/// <param name="Png">The pixels as a PNG file.</param>
public sealed record DesignRendering(int Width, int Height, int[] Argb, byte[] Png);

/// <summary>
/// Draws a <see cref="DesignScene"/> (the form's client area and every control in it) onto an off-screen
/// bitmap, without a window: each owner-drawn control paints itself through
/// <see cref="OwnerDrawnControl.DrawTo"/>, offset and zoomed to its place; native text boxes are drawn as a
/// themed field. Children are clipped to their containers, in <c>Controls</c> order.
/// </summary>
public static class DesignRenderer {
  /// <summary>Renders a scene.</summary>
  /// <param name="scene">The scene to draw.</param>
  /// <param name="scale">The zoom factor (1 = the form's real size).</param>
  /// <param name="createSurface">Creates the bitmap (a backend's <c>CreateBitmapSurface</c>, or <see cref="SoftwareBitmapSurface"/>).</param>
  /// <returns>The picture.</returns>
  public static DesignRendering Render(DesignScene scene, double scale, Func<int, int, Color, IBitmapSurface> createSurface) {
    ArgumentNullException.ThrowIfNull(scene);
    ArgumentNullException.ThrowIfNull(createSurface);
    ArgumentOutOfRangeException.ThrowIfNegativeOrZero(scale);

    var root = scene.Root;
    var width = Math.Max(1, (int)Math.Round(root.Width * scale));
    var height = Math.Max(1, (int)Math.Round(root.Height * scale));
    using var surface = createSurface(width, height, root.BackColor);
    var graphics = surface.Graphics;
    var grid = root is DesignRootPanel panel ? panel.GridDots : Size.Empty;
    if (root is DesignRootPanel hidden)
      hidden.GridDots = Size.Empty;

    try {
      Draw(graphics, root, Point.Empty, scale);
    } finally {
      if (root is DesignRootPanel shown)
        shown.GridDots = grid;
    }

    var argb = new int[width * height];
    surface.CopyPixels(argb);
    return new(width, height, argb, PngWriter.Encode(width, height, argb));
  }

  /// <summary>
  /// Paints a scene straight onto a graphics, zoomed, with design (0, 0) at <paramref name="at"/>: the
  /// zoomed surface view draws the form this way. Grid dots, when asked for, go between the form's
  /// background and its controls, one pixel each at any zoom.
  /// </summary>
  internal static void Paint(IGraphics graphics, Control root, Point at, double scale, Size gridDots) {
    var local = new TransformedGraphics(graphics, at, scale);
    local.PushClip(new(0, 0, root.Width, root.Height));
    try {
      if (root is OwnerDrawnControl drawn)
        drawn.DrawTo(local);
      else
        local.FillRectangle(root.BackColor, new(0, 0, root.Width, root.Height));

      DesignRootPanel.DrawGrid(graphics, gridDots, root.Size, scale, at, DesignRootPanel.GridColor(root.BackColor));
      foreach (var child in root.Controls)
        if (child.IsVisibleInParent)
          Draw(graphics, child, DesignScene.VisualBounds(child).Location, scale, at);
    } finally {
      local.PopClip();
    }
  }

  private static void Draw(IGraphics graphics, Control control, Point origin, double scale, Point at = default) {
    var local = new TransformedGraphics(graphics, new(at.X + (int)Math.Round(origin.X * scale), at.Y + (int)Math.Round(origin.Y * scale)), scale);
    local.PushClip(new(0, 0, control.Width, control.Height));
    try {
      switch (control) {
        case OwnerDrawnControl drawn:
          drawn.DrawTo(local);
          break;
        case TextBox box:
          DrawTextBox(local, box);
          break;
        default:
          local.FillRectangle(control.BackColor, new(0, 0, control.Width, control.Height));
          break;
      }

      // Viewbox.DrawTo already painted its scaled owner-drawn subtree; only non-owner-drawn
      // descendants (such as TextBox) need drawing at their scaled bounds.
      if (control is Viewbox viewbox) {
        if (viewbox.ContentChild is { } content)
          DrawViewboxNativeDescendants(local, viewbox, content);
        return;
      }

      // Recursion already tested every ancestor inside the scene. The host's
      // selected document must have no bearing on the off-screen picture.
      foreach (var child in control.Controls)
        if (child.IsVisibleInParent) {
          var bounds = DesignScene.VisualBounds(child);
          Draw(graphics, child, new(origin.X + bounds.X, origin.Y + bounds.Y), scale, at);
        }
    } finally {
      local.PopClip();
    }
  }

  private static void DrawViewboxNativeDescendants(IGraphics viewboxGraphics, Viewbox viewbox, Control control) {
    if (!control.IsVisibleInParent)
      return;

    if (control is TextBox box) {
      var mapped = viewbox.MapDescendantPeerBounds(box);
      if (mapped.Width <= 0 || mapped.Height <= 0)
        return;

      var display = viewbox.DisplayRectangle;
      viewboxGraphics.PushClip(display);
      try {
        var boxGraphics = new TransformedGraphics(viewboxGraphics, mapped.Location, 1.0);
        var scaledFont = viewbox.ScaleFont(box.Font);
        var theme = DefaultTheme.Instance;
        var rect = new Rectangle(0, 0, mapped.Width, mapped.Height);
        boxGraphics.FillRectangle(box.BackColor, rect);
        if (box.BorderStyle != BorderStyle.None)
          boxGraphics.DrawRectangle(theme.Border, rect);

        var text = box.UseSystemPasswordChar ? new string('●', box.Text.Length)
          : box.PasswordChar != '\0' ? new string(box.PasswordChar, box.Text.Length)
          : box.Text;
        var inner = Rectangle.Inflate(rect, -3, -2);
        boxGraphics.DrawText(text, scaledFont, box.Enabled ? box.ForeColor : theme.DisabledText, inner, box.Multiline ? ContentAlignment.TopLeft : ContentAlignment.MiddleLeft);
      } finally {
        viewboxGraphics.PopClip();
      }
      return;
    }

    if (control is Viewbox)
      return;

    foreach (var child in control.Controls)
      DrawViewboxNativeDescendants(viewboxGraphics, viewbox, child);
  }

  private static void DrawTextBox(IGraphics g, TextBox box) {
    var theme = DefaultTheme.Instance;
    var bounds = new Rectangle(0, 0, box.Width, box.Height);
    g.FillRectangle(box.BackColor, bounds);
    if (box.BorderStyle != BorderStyle.None)
      g.DrawRectangle(theme.Border, bounds);

    var text = box.UseSystemPasswordChar ? new string('●', box.Text.Length)
      : box.PasswordChar != '\0' ? new string(box.PasswordChar, box.Text.Length)
      : box.Text;
    var inner = Rectangle.Inflate(bounds, -3, -2);
    g.DrawText(text, box.Font, box.Enabled ? box.ForeColor : theme.DisabledText, inner, box.Multiline ? ContentAlignment.TopLeft : ContentAlignment.MiddleLeft);
  }
}
