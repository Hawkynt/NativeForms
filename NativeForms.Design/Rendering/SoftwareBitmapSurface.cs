using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// A managed, opaque <see cref="IBitmapSurface"/> for hosts without a platform backend (a headless
/// tool server, CI, tests): shapes are rasterized exactly, with alpha blending and clipping, but there is
/// no font engine, so text is drawn as greeked bars (one bar per visible character, x-height tall, on
/// the baseline) at an approximate width. It is what <c>form.render</c> falls back to when no backend
/// runs; with a backend the platform's own surface renders real text.
/// </summary>
public sealed class SoftwareBitmapSurface : IBitmapSurface {
  private int[]? _pixels;
  private readonly SoftwareGraphics _graphics;

  /// <summary>Creates a surface filled with a colour.</summary>
  /// <param name="width">Width in pixels, at least 1.</param>
  /// <param name="height">Height in pixels, at least 1.</param>
  /// <param name="background">The fill; drawn opaque.</param>
  public SoftwareBitmapSurface(int width, int height, Color background) {
    ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
    ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
    this.Width = width;
    this.Height = height;
    _pixels = new int[checked(width * height)];
    Array.Fill(_pixels, unchecked((int)0xFF000000) | (background.ToArgb() & 0xFFFFFF));
    _graphics = new SoftwareGraphics(this);
  }

  /// <inheritdoc/>
  public int Width { get; }

  /// <inheritdoc/>
  public int Height { get; }

  /// <inheritdoc/>
  public IGraphics Graphics => _pixels is null ? throw new ObjectDisposedException(nameof(SoftwareBitmapSurface)) : _graphics;

  internal int[] Pixels => _pixels ?? throw new ObjectDisposedException(nameof(SoftwareBitmapSurface));

  /// <inheritdoc/>
  public void CopyPixels(Span<int> argb) {
    var pixels = this.Pixels;
    if (argb.Length < pixels.Length)
      throw new ArgumentException($"The destination needs {pixels.Length} pixels.", nameof(argb));

    pixels.CopyTo(argb);
  }

  /// <summary>The pixel at a point, as 0xAARRGGBB.</summary>
  public int GetPixel(int x, int y) => this.Pixels[y * this.Width + x];

  /// <inheritdoc/>
  public void Dispose() => _pixels = null;

  private sealed class SoftwareGraphics(SoftwareBitmapSurface surface) : IGraphics {
    private readonly Stack<Rectangle> _clips = new();

    private Rectangle Clip => _clips.Count > 0 ? _clips.Peek() : new(0, 0, surface.Width, surface.Height);

    public void PushClip(Rectangle bounds) {
      var clip = this.Clip;
      clip.Intersect(bounds);
      _clips.Push(clip);
    }

    public void PopClip() {
      if (_clips.Count > 0)
        _clips.Pop();
    }

    public void FillRectangle(Color color, Rectangle bounds) {
      var r = bounds;
      r.Intersect(this.Clip);
      for (var y = r.Top; y < r.Bottom; ++y)
        for (var x = r.Left; x < r.Right; ++x)
          this.Blend(x, y, color);
    }

    public void DrawRectangle(Color color, Rectangle bounds, int thickness = 1)
      => this.Shape(color, bounds, (x, y) => !Inside(bounds, thickness, x, y));

    public void FillEllipse(Color color, Rectangle bounds) => this.Shape(color, bounds, (x, y) => InEllipse(bounds, x, y));

    public void DrawEllipse(Color color, Rectangle bounds, int thickness = 1) {
      var inner = Rectangle.Inflate(bounds, -thickness, -thickness);
      this.Shape(color, bounds, (x, y) => InEllipse(bounds, x, y) && !InEllipse(inner, x, y));
    }

    public void FillRoundedRectangle(Color color, Rectangle bounds, int radius) => this.Shape(color, bounds, (x, y) => InRounded(bounds, radius, x, y));

    public void DrawRoundedRectangle(Color color, Rectangle bounds, int radius, int thickness = 1) {
      var inner = Rectangle.Inflate(bounds, -thickness, -thickness);
      var innerRadius = Math.Max(0, radius - thickness);
      this.Shape(color, bounds, (x, y) => InRounded(bounds, radius, x, y) && !InRounded(inner, innerRadius, x, y));
    }

    public void DrawLine(Color color, int x1, int y1, int x2, int y2, int thickness = 1) {
      // Bresenham, with a square pen stamped at every step for thick lines.
      int dx = Math.Abs(x2 - x1), dy = -Math.Abs(y2 - y1);
      int sx = x1 < x2 ? 1 : -1, sy = y1 < y2 ? 1 : -1;
      var error = dx + dy;
      var half = (thickness - 1) / 2;
      var clip = this.Clip;
      HashSet<long>? stamped = thickness > 1 ? [] : null;
      while (true) {
        for (var oy = -half; oy < thickness - half; ++oy)
          for (var ox = -half; ox < thickness - half; ++ox) {
            var px = x1 + ox;
            var py = y1 + oy;
            if (clip.Contains(px, py) && (stamped is null || stamped.Add(((long)py << 32) | (uint)px)))
              this.Blend(px, py, color);
          }

        if (x1 == x2 && y1 == y2)
          break;

        var e2 = 2 * error;
        if (e2 >= dy) {
          error += dy;
          x1 += sx;
        }

        if (e2 <= dx) {
          error += dx;
          y1 += sy;
        }
      }
    }

    public void DrawText(string text, Font font, Color color, Rectangle bounds, ContentAlignment alignment = ContentAlignment.TopLeft) {
      ArgumentNullException.ThrowIfNull(text);
      var (cell, line) = Metrics(font);
      var lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
      var height = lines.Length * line;
      var top = Vertical(alignment) switch {
        1 => bounds.Top + (bounds.Height - height) / 2,
        2 => bounds.Bottom - height,
        _ => bounds.Top,
      };

      this.PushClip(bounds);
      var xHeight = Math.Max(1, line / 2);
      for (var i = 0; i < lines.Length; ++i) {
        var width = lines[i].Length * cell;
        var left = Horizontal(alignment) switch {
          1 => bounds.Left + (bounds.Width - width) / 2,
          2 => bounds.Right - width,
          _ => bounds.Left,
        };
        var baseline = top + i * line + line * 4 / 5;
        for (var k = 0; k < lines[i].Length; ++k)
          if (!char.IsWhiteSpace(lines[i][k]))
            this.FillRectangle(color, new(left + k * cell, baseline - xHeight, Math.Max(1, cell - 1), xHeight));
      }

      this.PopClip();
    }

    public Size MeasureText(string text, Font font) {
      ArgumentNullException.ThrowIfNull(text);
      var (cell, line) = Metrics(font);
      var lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
      return new(lines.Max(l => l.Length) * cell, lines.Length * line);
    }

    public void DrawImage(IImage image, Rectangle bounds) {
      ArgumentNullException.ThrowIfNull(image);
      if (image is not SoftwareBitmapSurface source || bounds.Width <= 0 || bounds.Height <= 0)
        return;

      // Nearest neighbour; the only images in a headless host are surfaces drawn by this class.
      var pixels = source.Pixels;
      var r = bounds;
      r.Intersect(this.Clip);
      for (var y = r.Top; y < r.Bottom; ++y)
        for (var x = r.Left; x < r.Right; ++x) {
          var sx = (x - bounds.Left) * source.Width / bounds.Width;
          var sy = (y - bounds.Top) * source.Height / bounds.Height;
          this.Blend(x, y, Color.FromArgb(pixels[sy * source.Width + sx]));
        }
    }

    private static (int Cell, int Line) Metrics(Font font) {
      var pixels = font.SizeInPoints * 96f / 72f;
      return (Math.Max(1, (int)MathF.Round(pixels * 0.55f)), Math.Max(1, (int)MathF.Round(pixels * 1.25f)));
    }

    private static int Horizontal(ContentAlignment a) => a switch {
      ContentAlignment.TopCenter or ContentAlignment.MiddleCenter or ContentAlignment.BottomCenter => 1,
      ContentAlignment.TopRight or ContentAlignment.MiddleRight or ContentAlignment.BottomRight => 2,
      _ => 0,
    };

    private static int Vertical(ContentAlignment a) => a switch {
      ContentAlignment.MiddleLeft or ContentAlignment.MiddleCenter or ContentAlignment.MiddleRight => 1,
      ContentAlignment.BottomLeft or ContentAlignment.BottomCenter or ContentAlignment.BottomRight => 2,
      _ => 0,
    };

    private void Shape(Color color, Rectangle bounds, Func<int, int, bool> covers) {
      var r = bounds;
      r.Intersect(this.Clip);
      for (var y = r.Top; y < r.Bottom; ++y)
        for (var x = r.Left; x < r.Right; ++x)
          if (covers(x, y))
            this.Blend(x, y, color);
    }

    private static bool Inside(Rectangle bounds, int inset, int x, int y)
      => x >= bounds.Left + inset && x < bounds.Right - inset && y >= bounds.Top + inset && y < bounds.Bottom - inset;

    private static bool InEllipse(Rectangle bounds, int x, int y) {
      if (bounds.Width <= 0 || bounds.Height <= 0)
        return false;

      // Pixel centres against the ellipse inscribed in the rectangle.
      var rx = bounds.Width / 2.0;
      var ry = bounds.Height / 2.0;
      var nx = (x + 0.5 - bounds.Left - rx) / rx;
      var ny = (y + 0.5 - bounds.Top - ry) / ry;
      return nx * nx + ny * ny <= 1.0;
    }

    private static bool InRounded(Rectangle bounds, int radius, int x, int y) {
      if (!Inside(bounds, 0, x, y))
        return false;

      var r = Math.Min(radius, Math.Min(bounds.Width, bounds.Height) / 2);
      if (r <= 0)
        return true;

      var cx = x + 0.5 < bounds.Left + r ? bounds.Left + r : x + 0.5 > bounds.Right - r ? bounds.Right - r : x + 0.5;
      var cy = y + 0.5 < bounds.Top + r ? bounds.Top + r : y + 0.5 > bounds.Bottom - r ? bounds.Bottom - r : y + 0.5;
      var dx = x + 0.5 - cx;
      var dy = y + 0.5 - cy;
      return dx * dx + dy * dy <= (double)r * r;
    }

    private void Blend(int x, int y, Color color) {
      if (color.A == 0)
        return;

      var pixels = surface.Pixels;
      var i = y * surface.Width + x;
      if (color.A == 255) {
        pixels[i] = color.ToArgb();
        return;
      }

      var under = pixels[i];
      var a = color.A;
      int Mix(int over, int shift) => (over * a + ((under >> shift) & 0xFF) * (255 - a) + 127) / 255;
      pixels[i] = unchecked((int)0xFF000000) | (Mix(color.R, 16) << 16) | (Mix(color.G, 8) << 8) | Mix(color.B, 0);
    }
  }
}
