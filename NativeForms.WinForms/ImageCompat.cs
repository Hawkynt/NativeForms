using System.Drawing;
using System.Runtime.CompilerServices;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.WinForms;

/// <summary>
/// The members of GDI+'s <c>System.Drawing.Image</c> and <c>Bitmap</c> that the toolkit's <see cref="IImage"/> does not
/// carry (#768): loading from a file or stream, <c>Clone</c>, and <c>GetPixel</c>/<c>SetPixel</c>.
/// </summary>
/// <remarks>
/// A loaded image is the backend's immutable bitmap; one made by <c>Bitmaps.Create</c> (an imported
/// <c>new Bitmap(width, height)</c>) is an off-screen surface that can be drawn on and set pixel by pixel.
/// </remarks>
public static class ImageCompat {
  /// <summary>The pixels of each loaded image <see cref="GetPixel"/> has read, read once: such an image never changes.</summary>
  private static readonly ConditionalWeakTable<IImage, int[]> _pixels = new();

  /// <summary>The <c>Tag</c> of each image that was given one, held as long as the image lives.</summary>
  private static readonly ConditionalWeakTable<IImage, object> _tags = new();

  extension(IImage) {
    /// <summary>
    /// Loads the image in the file, as GDI+'s <c>Image.FromFile</c>: PNG, BMP, JPEG, GIF, TIFF, ICO, CUR, ANI or PCX,
    /// decoded in-house (<see cref="ImageDecoder"/>) into the running backend's bitmap; an animated GIF or ANI
    /// becomes an <see cref="AnimatedImage"/>, which the toolkit's controls animate, and a TIFF of several pages one
    /// that shows the page <c>SelectActiveFrame</c> chose.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="filename"/> is <see langword="null"/>.</exception>
    /// <exception cref="FileNotFoundException">There is no such file.</exception>
    /// <exception cref="OutOfMemoryException">The file is no image NativeForms reads, as GDI+ reports it.</exception>
    /// <exception cref="PlatformNotSupportedException">No backend is registered.</exception>
    public static IImage FromFile(string filename) => FromFile(filename, useEmbeddedColorManagement: false);

    /// <summary>Loads the image in the file, as <c>FromFile(string)</c>; colour profiles are not applied.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="filename"/> is <see langword="null"/>.</exception>
    /// <exception cref="FileNotFoundException">There is no such file.</exception>
    /// <exception cref="OutOfMemoryException">The file is no image NativeForms reads, as GDI+ reports it.</exception>
    /// <exception cref="PlatformNotSupportedException">No backend is registered.</exception>
    public static IImage FromFile(string filename, bool useEmbeddedColorManagement) {
      ArgumentNullException.ThrowIfNull(filename);
      var path = Path.GetFullPath(filename);
      if (!File.Exists(path))
        throw new FileNotFoundException(message: null, fileName: path);

      try {
        return Load(File.ReadAllBytes(path));
      } catch (FormatException e) {
        throw new OutOfMemoryException($"{path} is no image NativeForms reads: {e.Message}", e);
      }
    }

    /// <summary>Loads the image the stream holds from its current position, as GDI+'s <c>Image.FromStream</c>; see <c>FromFile</c>.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="stream"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">The stream holds no image NativeForms reads, as GDI+ reports it.</exception>
    /// <exception cref="PlatformNotSupportedException">No backend is registered.</exception>
    public static IImage FromStream(Stream stream) => FromStream(stream, useEmbeddedColorManagement: false, validateImageData: true);

    /// <summary>Loads the image the stream holds; colour profiles are not applied.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="stream"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">The stream holds no image NativeForms reads.</exception>
    /// <exception cref="PlatformNotSupportedException">No backend is registered.</exception>
    public static IImage FromStream(Stream stream, bool useEmbeddedColorManagement) => FromStream(stream, useEmbeddedColorManagement, validateImageData: true);

    /// <summary>Loads the image the stream holds; colour profiles are not applied, and the data is always checked.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="stream"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">The stream holds no image NativeForms reads.</exception>
    /// <exception cref="PlatformNotSupportedException">No backend is registered.</exception>
    public static IImage FromStream(Stream stream, bool useEmbeddedColorManagement, bool validateImageData) {
      ArgumentNullException.ThrowIfNull(stream);
      using var buffer = new MemoryStream();
      stream.CopyTo(buffer);
      try {
        return Load(buffer.GetBuffer().AsSpan(0, (int)buffer.Length));
      } catch (FormatException e) {
        throw new ArgumentException($"The stream holds no image NativeForms reads: {e.Message}", nameof(stream), e);
      }
    }
  }

  extension(IImage image) {
    /// <summary>The width and height in pixels, as GDI+'s <c>Image.Size</c>.</summary>
    public Size Size => new(image.Width, image.Height);

    /// <summary>The size as GDI+'s <c>Image.PhysicalDimension</c> gives it for a bitmap: in pixels.</summary>
    public SizeF PhysicalDimension => new(image.Width, image.Height);

    /// <summary>96 dots per inch, as GDI+ gives a bitmap made in memory: NativeForms draws images pixel for pixel.</summary>
    public float HorizontalResolution => 96f;

    /// <summary>96 dots per inch, as GDI+ gives a bitmap made in memory: NativeForms draws images pixel for pixel.</summary>
    public float VerticalResolution => 96f;

    /// <summary>Any object the code keeps with the image, as GDI+'s <c>Image.Tag</c>; it lives as long as the image.</summary>
    public object? Tag {
      get => _tags.TryGetValue(image, out var tag) ? tag : null;
      set {
        if (value is null)
          _tags.Remove(image);
        else
          _tags.AddOrUpdate(image, value);
      }
    }

    /// <summary>
    /// The icon as a bitmap, as GDI+'s <c>Icon.ToBitmap()</c>: a copy of its pixels that keeps the transparency (see
    /// <see cref="Clone"/>). Draw on a <c>Bitmaps.Create(icon)</c> copy instead where the bitmap is drawn on.
    /// </summary>
    /// <exception cref="PlatformNotSupportedException">No backend is registered.</exception>
    public IImage ToBitmap() => image.Clone();

    /// <summary>The format of the file the image was loaded from, as GDI+'s <c>Image.RawFormat</c>; <c>MemoryBmp</c> for a bitmap made in memory.</summary>
    public Drawing.ImageFormat RawFormat => Drawing.ImageFile.Of(image)?.Format ?? Drawing.ImageFormat.MemoryBmp;

    /// <summary>Writes the image to the file in the format it was loaded from, as GDI+'s <c>Image.Save(filename)</c>; as PNG where GDI+ has no encoder for that.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="filename"/> is <see langword="null"/>.</exception>
    public void Save(string filename) => image.Save(filename, image.RawFormat is var format && format.Equals(Drawing.ImageFormat.Icon) ? Drawing.ImageFormat.Png : format);

    /// <summary>Writes the image to the file in <paramref name="format"/>, as GDI+'s <c>Image.Save(filename, format)</c>; see <c>Save(Stream, ImageFormat)</c>.</summary>
    /// <remarks>A format without an encoder (a metafile) is written as PNG, as in GDI+.</remarks>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public void Save(string filename, Drawing.ImageFormat format) {
      ArgumentNullException.ThrowIfNull(filename);
      ArgumentNullException.ThrowIfNull(format);
      Drawing.ImageWriter.Save(image, filename, null, HasEncoder(format) ? format : Drawing.ImageFormat.Png, null);
    }

    /// <summary>Writes the icon to the stream as an icon file of one PNG entry, as GDI+'s <c>Icon.Save(stream)</c>.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="outputStream"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A side is over 256 pixels, the most an icon holds.</exception>
    public void Save(Stream outputStream) {
      ArgumentNullException.ThrowIfNull(outputStream);
      Drawing.ImageWriter.Save(image, null, outputStream, Drawing.ImageFormat.Icon, null);
    }

    /// <summary>
    /// Writes the image to the stream in <paramref name="format"/>, as GDI+'s <c>Image.Save(stream, format)</c>, encoded
    /// in-house: PNG (and <c>MemoryBmp</c> as PNG), a baseline JPEG at GDI+'s default quality, a GIF of 256 colours, a
    /// TIFF compressed with LZW, a BMP whose 32-bit pixels keep the alpha, or an icon of one PNG entry. PNG, BMP, GIF and
    /// TIFF keep an indexed image's palette; an animated GIF that was loaded is written back as it was.
    /// </summary>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>, or GDI+ has no encoder for the format (a metafile).</exception>
    public void Save(Stream stream, Drawing.ImageFormat format) {
      ArgumentNullException.ThrowIfNull(stream);
      ArgumentNullException.ThrowIfNull(format);
      Drawing.ImageWriter.Save(image, null, stream, HasEncoder(format) ? format : throw new ArgumentNullException("encoder"), null);
    }

    /// <summary>
    /// A copy, as GDI+'s <c>Image.Clone()</c>: of a loaded image a new bitmap of its pixels, of an off-screen
    /// surface a new surface with the same picture, which can be drawn on in its turn. Its file format and property
    /// items go with it. An animated image is its own copy, as it never changes.
    /// </summary>
    /// <exception cref="PlatformNotSupportedException">No backend is registered.</exception>
    public IImage Clone() {
      ArgumentNullException.ThrowIfNull(image);
      if (image is IBitmapSurface surface) {
        Drawing.BitmapMemory.Load(image);
        var copy = BackendRegistry.Resolve().CreateBitmapSurface(surface.Width, surface.Height, Color.White);
        copy.Graphics.DrawImage(surface, new Rectangle(0, 0, surface.Width, surface.Height));
        return Drawing.ImageFile.Carry(image, Drawing.ImageStore.Keep(copy, Drawing.ImageStore.Of(image)?.Copy()));
      }

      var pixels = new int[image.Width * image.Height];
      return image.TryCopyPixels(pixels)
        ? Drawing.ImageFile.Carry(image, Drawing.ImageStore.Keep(BackendRegistry.Resolve().CreateImage(image.Width, image.Height, pixels), Drawing.ImageStore.Of(image)?.Copy()))
        : image;
    }

    /// <summary>The colour of the pixel, as GDI+'s <c>Bitmap.GetPixel</c>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The pixel lies outside the image.</exception>
    /// <exception cref="InvalidOperationException">The image gives no pixels.</exception>
    /// <remarks>A loaded image is read once; an off-screen surface is read on every call, as it may have been drawn on, and so is an image of several frames.</remarks>
    public Color GetPixel(int x, int y) {
      ArgumentNullException.ThrowIfNull(image);
      Check(image, x, y);
      if (image is IBitmapSurface or AnimatedImage)
        return Color.FromArgb(ImageEditCompat.Pixels(image)[(y * image.Width) + x]);

      if (!_pixels.TryGetValue(image, out var pixels)) {
        pixels = new int[image.Width * image.Height];
        if (!image.TryCopyPixels(pixels))
          throw new InvalidOperationException("The image gives no pixels to read.");
        _pixels.AddOrUpdate(image, pixels);
      }

      return Color.FromArgb(pixels[(y * image.Width) + x]);
    }

    /// <summary>
    /// Sets the pixel's colour, as GDI+'s <c>Bitmap.SetPixel</c>, on an off-screen surface (<c>Bitmaps.Create</c>,
    /// an imported <c>new Bitmap(width, height)</c>). A surface is opaque: a translucent colour is blended over the
    /// pixel there.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The pixel lies outside the image.</exception>
    /// <exception cref="InvalidOperationException">The image is a loaded one, which never changes, or indexed, as in GDI+.</exception>
    public void SetPixel(int x, int y, Color color) {
      ArgumentNullException.ThrowIfNull(image);
      Check(image, x, y);
      if (image is not IBitmapSurface surface)
        throw new InvalidOperationException("A loaded image never changes; set pixels on a bitmap made by Bitmaps.Create, for example Bitmaps.Create(image).");

      if (Drawing.PixelCodec.IsIndexed(image.PixelFormat))
        throw new InvalidOperationException("SetPixel is not supported for images with indexed pixel formats.");
      Drawing.BitmapMemory.Load(image);
      surface.Graphics.FillRectangle(color, new Rectangle(x, y, 1, 1));
      Drawing.BitmapMemory.Save(image);
    }
  }

  private static bool HasEncoder(Drawing.ImageFormat format) => !format.Equals(Drawing.ImageFormat.Emf) && !format.Equals(Drawing.ImageFormat.Wmf)
    && !format.Equals(Drawing.ImageFormat.Exif) && !format.Equals(Drawing.ImageFormat.Heif) && !format.Equals(Drawing.ImageFormat.Webp);

  private static void Check(IImage image, int x, int y) {
    if ((uint)x >= (uint)image.Width)
      throw new ArgumentOutOfRangeException(nameof(x), x, "The pixel lies outside the image.");
    if ((uint)y >= (uint)image.Height)
      throw new ArgumentOutOfRangeException(nameof(y), y, "The pixel lies outside the image.");
  }

  /// <summary>The image the bytes hold; see <see cref="Drawing.ImageFile"/>.</summary>
  internal static IImage Load(ReadOnlySpan<byte> data) => Drawing.ImageFile.Load(data);
}
