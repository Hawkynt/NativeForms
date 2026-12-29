using System.Drawing;
using System.Numerics;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Charting;

/// <summary>How an image fills the surface of a chart element.</summary>
public enum ChartImageWrapMode {
  /// <summary>Repeated in its own size.</summary>
  Tile = 0,

  /// <summary>Repeated, every other column mirrored.</summary>
  TileFlipX = 1,

  /// <summary>Repeated, every other row mirrored.</summary>
  TileFlipY = 2,

  /// <summary>Repeated, every other column and row mirrored.</summary>
  TileFlipXY = 3,

  /// <summary>Stretched over the whole surface.</summary>
  Scaled = 4,

  /// <summary>Once, in its own size, cut off at the edges.</summary>
  Unscaled = 100,
}

/// <summary>Where an unscaled image lies in its surface.</summary>
public enum ChartImageAlignmentStyle {
  /// <summary>In the upper left corner.</summary>
  TopLeft,

  /// <summary>In the middle of the upper edge.</summary>
  Top,

  /// <summary>In the upper right corner.</summary>
  TopRight,

  /// <summary>In the middle of the right edge.</summary>
  Right,

  /// <summary>In the lower right corner.</summary>
  BottomRight,

  /// <summary>In the middle of the lower edge.</summary>
  Bottom,

  /// <summary>In the lower left corner.</summary>
  BottomLeft,

  /// <summary>In the middle of the left edge.</summary>
  Left,

  /// <summary>In the middle.</summary>
  Center,
}

/// <summary>An image the elements of a chart show by its name (<see cref="Chart.Images"/>). The chart does not dispose it.</summary>
public class NamedImage : ChartNamedElement {
  /// <summary>An unnamed entry without an image.</summary>
  public NamedImage() { }

  /// <summary>An image under a name.</summary>
  public NamedImage(string name, IImage image) {
    this.Name = name;
    this.Image = image;
  }

  /// <summary>The image.</summary>
  public IImage? Image {
    get => field;
    set {
      if (ReferenceEquals(field, value))
        return;

      field = value;
      this.Changed();
    }
  }
}

/// <summary>The images of a chart, by name.</summary>
public sealed class NamedImageCollection : ChartNamedElementCollection<NamedImage> {
  internal NamedImageCollection(Chart owner) : base(owner, static () => new NamedImage()) { }
}

/// <summary>What an element sets of an image behind its surface; <see langword="null"/> is what a point takes from its series.</summary>
internal sealed class ChartBackImage {
  public string? Name;
  public Color? Transparent;
  public ChartImageWrapMode? Wrap;
  public ChartImageAlignmentStyle? Alignment;
}

/// <summary>An image ready to be drawn, and its pixels to repeat it.</summary>
internal sealed class ChartPicture(IImage image, IImage? source, bool isOwned) {
  private int[]? _pixels;

  public IImage Image => image;

  /// <summary>The image of the application this one shows, or <see langword="null"/> for one read from a file.</summary>
  public IImage? Source => source;

  public int Width => image.Width;
  public int Height => image.Height;

  /// <summary>The pixels, to repeat the image; <see langword="null"/> when it gives none.</summary>
  public int[]? Pixels {
    get {
      if (_pixels is not null)
        return _pixels;

      var pixels = new int[this.Width * this.Height];
      return image.TryCopyPixels(pixels) ? _pixels = pixels : null;
    }
  }

  public void Drop() {
    if (isOwned)
      image.Dispose();
  }
}

/// <summary>The images a chart has read or prepared so far.</summary>
internal sealed class ChartPictures {
  private readonly Dictionary<(string Name, int Transparent, bool Shadow), ChartPicture?> _pictures = [];

  /// <summary>The image of a name, or the one in the file of that name; <see langword="null"/> when there is neither. Only the first call for a name allocates.</summary>
  /// <param name="chart">The chart whose <see cref="Chart.Images"/> come first.</param>
  /// <param name="name">The name or path.</param>
  /// <param name="transparent">The colour to leave out, or none.</param>
  /// <param name="shadow">Whether the shadow of the image is wanted: darker and half as opaque, as DataVisualization draws it.</param>
  public ChartPicture? Find(Chart chart, string? name, Color transparent, bool shadow) {
    if (string.IsNullOrEmpty(name))
      return null;

    var source = chart.OwnImages?.FindByName(name)?.Image;
    var key = (name, transparent.IsEmpty ? 0 : transparent.ToArgb(), shadow);
    if (_pictures.TryGetValue(key, out var known)) {
      if (ReferenceEquals(known?.Source, source))
        return known;

      known?.Drop();
    }

    return chart.ImageBackend is { } backend ? _pictures[key] = Prepare(backend, source, name, key.Item2, shadow) : null;
  }

  private static ChartPicture? Prepare(IPlatformBackend backend, IImage? source, string path, int transparent, bool shadow) {
    int width, height;
    int[] pixels;
    if (source is not null) {
      if (transparent == 0 && !shadow)
        return new(source, source, false);

      (width, height) = (source.Width, source.Height);
      pixels = new int[width * height];
      if (!source.TryCopyPixels(pixels))
        return shadow ? null : new(source, source, false);
    } else if (Read(path) is { } frame)
      (width, height, pixels) = (frame.Width, frame.Height, frame.Argb);
    else
      return null;

    if (transparent != 0 || shadow) {
      pixels = [.. pixels];
      for (var i = 0; i < pixels.Length; ++i)
        pixels[i] = transparent != 0 && pixels[i] == transparent ? 0
          : shadow ? (pixels[i] >>> 25 << 24) | (pixels[i] >> 2 & 0x3F3F3F)
          : pixels[i];
    }

    return new(backend.CreateImage(width, height, pixels), source, true);
  }

  private static ImageFrame? Read(string path) {
    // Paths in converted code often are Windows ones.
    if (!File.Exists(path) && Path.DirectorySeparatorChar == '/')
      path = path.Replace('\\', '/');
    try {
      return ImageDecoder.Decode(File.ReadAllBytes(path)).Frames[0];
    } catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException or FormatException or ArgumentException) {
      return null; // a missing picture must not take the chart with it
    }
  }

  public void Clear() {
    foreach (var picture in _pictures.Values)
      picture?.Drop();
    _pictures.Clear();
  }
}

/// <summary>Paints images into surfaces. Nothing here allocates once an image is known.</summary>
internal static class ImagePainter {
  /// <summary>Fills a rectangle with the image; the colour behind it is already there.</summary>
  public static void Fill(IGraphics g, Chart? chart, Rectangle bounds, string? name, Color transparent, ChartImageWrapMode wrap, ChartImageAlignmentStyle alignment) {
    if (bounds.Width <= 0 || bounds.Height <= 0 || chart?.Picture(name, transparent) is not { } picture)
      return;

    if (wrap is ChartImageWrapMode.Unscaled) {
      int width = chart.Scaled(picture.Width), height = chart.Scaled(picture.Height);
      int freeX = Math.Max(0, bounds.Width - width), freeY = Math.Max(0, bounds.Height - height);
      var x = alignment switch {
        ChartImageAlignmentStyle.TopRight or ChartImageAlignmentStyle.Right or ChartImageAlignmentStyle.BottomRight => freeX,
        ChartImageAlignmentStyle.Top or ChartImageAlignmentStyle.Center or ChartImageAlignmentStyle.Bottom => freeX / 2,
        _ => 0,
      };
      var y = alignment switch {
        ChartImageAlignmentStyle.BottomLeft or ChartImageAlignmentStyle.Bottom or ChartImageAlignmentStyle.BottomRight => freeY,
        ChartImageAlignmentStyle.Left or ChartImageAlignmentStyle.Center or ChartImageAlignmentStyle.Right => freeY / 2,
        _ => 0,
      };
      g.PushClip(bounds);
      g.DrawImage(picture.Image, new(bounds.X + x, bounds.Y + y, width, height));
      g.PopClip();
      return;
    }

    if (wrap != ChartImageWrapMode.Scaled && picture.Pixels is { } pixels) {
      ReadOnlySpan<Point> corners = [bounds.Location, new(bounds.Right, bounds.Top), new(bounds.Right, bounds.Bottom), new(bounds.Left, bounds.Bottom)];
      g.FillPath(new PixelPattern(pixels, picture.Width, picture.Height, Matrix3x2.CreateTranslation(bounds.X, bounds.Y), (PatternWrap)(int)wrap), corners, [4]);
      return;
    }

    g.PushClip(bounds); // a smoothed enlargement would run over the edges
    g.DrawImage(picture.Image, bounds);
    g.PopClip();
  }

  /// <summary>As above, with the settings of an element.</summary>
  public static void Fill(IGraphics g, Chart? chart, Rectangle bounds, ChartBackImage image)
    => Fill(g, chart, bounds, image.Name, image.Transparent ?? default, image.Wrap ?? default, image.Alignment ?? default);

  /// <summary>An image standing at a point in its own size, or in <paramref name="box"/>.</summary>
  public static bool Marker(IGraphics g, Chart chart, Point center, string name, Color transparent, Rectangle box = default, int shadow = 0) {
    if (chart.Picture(name, transparent) is not { } picture)
      return false;

    if (box.IsEmpty)
      box = new(center.X - chart.Scaled(picture.Width) / 2, center.Y - chart.Scaled(picture.Height) / 2, chart.Scaled(picture.Width), chart.Scaled(picture.Height));
    if (shadow != 0 && chart.Picture(name, transparent, true) is { } dark)
      g.DrawImage(dark.Image, box with { X = box.X + shadow, Y = box.Y + shadow });
    g.DrawImage(picture.Image, box);
    return true;
  }

  /// <summary>As <see cref="Fill(IGraphics, Chart, Rectangle, ChartBackImage)"/> for any polygon: the image lies in the box around it.</summary>
  public static void FillPolygon(IGraphics g, Chart? chart, ReadOnlySpan<Point> corners, string? name, Color transparent, ChartImageWrapMode wrap, ChartImageAlignmentStyle alignment) {
    if (corners.Length < 3 || chart?.Picture(name, transparent) is null)
      return;

    g.PushClip(corners, [corners.Length]);
    Fill(g, chart, SurfacePainter.BoxOf(corners), name, transparent, wrap, alignment);
    g.PopClip();
  }
}
