using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>
/// What GDI+ knows of an image beside its pixels (#768): the file format it was loaded from, its property items, the
/// frame its code selected and the file it is adding frames to.
/// </summary>
internal sealed class ImageFile {
  /// <summary>Held as long as the image lives.</summary>
  private static readonly ConditionalWeakTable<IImage, ImageFile> _files = new();

  /// <summary>The file format; <see cref="ImageFormat.MemoryBmp"/> for an image that was not loaded.</summary>
  public ImageFormat Format { get; private init; } = ImageFormat.MemoryBmp;

  public bool IsLoaded => !this.Format.Equals(ImageFormat.MemoryBmp);

  /// <summary>What GDI+ says of a loaded image; <see cref="ImageFlags.None"/> for one made in memory.</summary>
  public ImageFlags Flags { get; private set; }

  private const ImageFlags File = ImageFlags.ReadOnly | ImageFlags.HasRealPixelSize | ImageFlags.HasRealDpi | ImageFlags.ColorSpaceRgb;

  private static ImageFlags WithAlpha(bool alpha) => alpha ? File | ImageFlags.HasAlpha : File;

  public List<PropertyItem> Items { get; private set; } = [];

  /// <summary>The frame of an animation the code selected, or -1 for none yet.</summary>
  public int Selected { get; set; } = -1;

  /// <summary>The bytes of an animated GIF or a JPEG, which GDI+ writes back without coding them again.</summary>
  public byte[]? Source { get; private init; }

  /// <summary>The file further frames are added to.</summary>
  public FrameSink? Sink { get; set; }

  /// <summary>The pages of a TIFF of more than one.</summary>
  private TiffPages? Pages { get; init; }

  public static ImageFile? Of(IImage image) {
    ArgumentNullException.ThrowIfNull(image);
    return _files.TryGetValue(image, out var file) ? file : null;
  }

  /// <summary>What is known of the image, to be changed.</summary>
  public static ImageFile For(IImage image) {
    ArgumentNullException.ThrowIfNull(image);
    return _files.GetValue(image, static _ => new());
  }

  /// <summary>Gives <paramref name="copy"/> the format and items of <paramref name="image"/>, as GDI+'s <c>Clone</c> does.</summary>
  public static T Carry<T>(IImage image, T copy) where T : IImage {
    if (!ReferenceEquals(image, copy) && Of(image) is { } file)
      _files.AddOrUpdate(copy, new() { Format = file.Format, Flags = file.Flags, Items = file.Items.ConvertAll(static i => i.Copy()), Source = copy is IBitmapSurface ? null : file.Source });
    return copy;
  }

  /// <summary>Gives <paramref name="copy"/> the items alone, as an image keeps them that GDI+ changed.</summary>
  public static T CarryItems<T>(IImage image, T copy) where T : IImage {
    if (!ReferenceEquals(image, copy) && Of(image) is { Items.Count: > 0 } file)
      _files.AddOrUpdate(copy, new() { Items = file.Items.ConvertAll(static i => i.Copy()) });
    return copy;
  }

  /// <summary>The image the bytes of a file hold.</summary>
  /// <exception cref="FormatException">The bytes are no image NativeForms reads.</exception>
  public static IImage Load(ReadOnlySpan<byte> data) {
    if (TiffReader.IsTiff(data))
      return LoadTiff(data.ToArray());

    var decoded = ImageDecoder.Decode(data);
    var format = FormatOf(data);
    IImage image = decoded.IsAnimated
      ? new AnimatedImage(decoded)
      : BackendRegistry.Resolve().CreateImage(decoded.Width, decoded.Height, decoded.Frames[0].Argb);
    if (format.Equals(ImageFormat.MemoryBmp))
      return image;

    var (store, flags) = decoded.IsAnimated ? (null, File) : Kept(data, format, decoded.Frames[0].Argb);
    _files.Add(image, new() {
      Format = format,
      Flags = flags,
      Items = Metadata.Read(data, format),
      Source = decoded.IsAnimated && format.Equals(ImageFormat.Gif) || format.Equals(ImageFormat.Jpeg) ? data.ToArray() : null,
    });
    return ImageStore.Keep(image, store);
  }

  /// <summary>The format GDI+ keeps the file's pixels in, with the file's palette, and its flags.</summary>
  private static (ImageStore? Store, ImageFlags Flags) Kept(ReadOnlySpan<byte> data, ImageFormat format, int[] pixels) {
    const int Opaque = unchecked((int)0xFF000000);
    if (format.Equals(ImageFormat.Jpeg))
      return (new(PixelFormat.Format24bppRgb), File);

    if (format.Equals(ImageFormat.Gif)) {
      // One frame over the whole picture in the file's palette; GDI+ makes that 256 colours.
      if ((data[10] & 0x80) == 0)
        return (null, File);
      var items = Metadata.Read(data, format);
      var clear = items.Find(static i => i.Id == Metadata.IndexTransparent)?.Value![0] ?? -1;
      var palette = new int[256];
      palette.AsSpan().Fill(Opaque);
      for (var i = 0; i < 2 << (data[10] & 7) && 15 + (i * 3) < data.Length; ++i)
        palette[i] = Opaque | (data[13 + (i * 3)] << 16) | (data[14 + (i * 3)] << 8) | data[15 + (i * 3)];
      if (clear >= 0)
        palette[clear] = 0;
      return (Indexed(PixelFormat.Format8bppIndexed, palette, pixels), WithAlpha(clear >= 0));
    }

    if (format.Equals(ImageFormat.Bmp) && data.Length >= 54 && BinaryPrimitives.ReadInt32LittleEndian(data[14..]) is >= 40 and var header) {
      var (bits, used) = (BinaryPrimitives.ReadUInt16LittleEndian(data[28..]), BinaryPrimitives.ReadInt32LittleEndian(data[46..]));
      if (bits is not (1 or 4 or 8))
        // Only the pixels tell whether the fourth byte is alpha: the plain header has no place to say it.
        return Array.Exists(pixels, static p => (uint)p < 0xFF000000) ? (null, WithAlpha(true)) : (new(bits == 24 ? PixelFormat.Format24bppRgb : PixelFormat.Format32bppRgb), File);
      var palette = new int[Math.Clamp(used <= 0 ? 1 << bits : used, 1, 1 << bits)];
      for (var i = 0; i < palette.Length && 18 + header + (i * 4) <= data.Length; ++i)
        palette[i] = Opaque | BinaryPrimitives.ReadInt32LittleEndian(data[(14 + header + (i * 4))..]);
      return (Indexed(Indices(bits), palette, pixels), File);
    }

    return format.Equals(ImageFormat.Png) ? Png(data, pixels) : (null, WithAlpha(true));
  }

  /// <summary>
  /// GDI+ keeps 1 and 8-bit palettes without transparency, and black and white, as they are, RGB in 24 bits and the rest
  /// in 32.
  /// </summary>
  private static (ImageStore? Store, ImageFlags Flags) Png(ReadOnlySpan<byte> data, int[] pixels) {
    const int Opaque = unchecked((int)0xFF000000);
    var (bits, colour) = (data[24], data[25]);
    var palette = Array.Empty<int>();
    var flags = ImageFlags.ReadOnly | ImageFlags.HasRealPixelSize;
    var transparency = false;
    for (var at = 8; at + 12 <= data.Length && !data.Slice(at + 4, 4).SequenceEqual("IDAT"u8);) {
      var length = BinaryPrimitives.ReadInt32BigEndian(data[at..]);
      if (length < 0 || at + 12 + (long)length > data.Length)
        break;
      var type = data.Slice(at + 4, 4);
      var body = data.Slice(at + 8, length);
      at += 12 + length;
      if (type.SequenceEqual("PLTE"u8)) {
        palette = new int[length / 3];
        for (var i = 0; i < palette.Length; ++i)
          palette[i] = Opaque | (body[i * 3] << 16) | (body[(i * 3) + 1] << 8) | body[(i * 3) + 2];
      } else if (type.SequenceEqual("tRNS"u8))
        transparency = true;
      else if (type.SequenceEqual("pHYs"u8))
        flags |= ImageFlags.HasRealDpi;
    }

    flags |= colour == 0 && bits > 1 && !transparency ? ImageFlags.ColorSpaceGray : ImageFlags.ColorSpaceRgb;
    if (colour == 0 && bits == 1)
      palette = [Opaque, -1];
    if (!transparency && palette.Length > 0 && (colour == 3 && bits != 2 || colour == 0) && Indexed(Indices(bits), palette, pixels) is { } store)
      return (store, flags);
    return colour == 2 && !transparency ? (new(PixelFormat.Format24bppRgb), flags) : (null, flags | ImageFlags.HasAlpha);
  }

  private static PixelFormat Indices(int bits) => bits switch { 1 => PixelFormat.Format1bppIndexed, 4 => PixelFormat.Format4bppIndexed, _ => PixelFormat.Format8bppIndexed };

  /// <summary>The palette and the pixels as its indices, the first of equal colours; <see langword="null"/> where a pixel is of no entry.</summary>
  private static ImageStore? Indexed(PixelFormat format, int[] palette, int[] pixels) {
    var places = new Dictionary<int, byte>(palette.Length);
    for (var i = 0; i < palette.Length; ++i)
      places.TryAdd(palette[i], (byte)i);
    var indices = new byte[pixels.Length];
    for (var i = 0; i < indices.Length; ++i)
      if (!places.TryGetValue(pixels[i], out indices[i]))
        return null;
    return new(format, new(0, palette), indices);
  }

  private static IImage LoadTiff(byte[] data) {
    var pages = new TiffPages(new(data));
    var (pixels, store) = pages.Decoded(0);
    var file = new ImageFile { Format = ImageFormat.Tiff, Flags = WithAlpha(TiffWriter.IsAlpha(store.Format)), Items = pages.Items(0), Pages = pages.Count > 1 ? pages : null };
    var image = pages.Count > 1 ? pages.Image() : BackendRegistry.Resolve().CreateImage(pages.Width(0), pages.Height(0), pixels);
    _files.Add(image, file);
    return store.Format == PixelFormat.Format32bppArgb ? image : ImageStore.Keep(image, store);
  }

  /// <summary>The dimension the image's frames lie in, and how many there are.</summary>
  public static (FrameDimension Dimension, int Count) Frames(IImage image) => image is AnimatedImage { FrameCount: > 1 and var count } && Of(image)?.Pages is null
    ? (FrameDimension.Time, count)
    : Of(image) is { } file
      ? file.Format.Equals(ImageFormat.Gif) ? (FrameDimension.Time, 1) : (FrameDimension.Page, file.Pages?.Count ?? 1)
      : (FrameDimension.Page, 1);

  /// <summary>Makes the frame the one that is drawn and read.</summary>
  /// <exception cref="ExternalException">There is no such frame, or its data is damaged.</exception>
  public static void Select(IImage image, FrameDimension dimension, int index) {
    ArgumentNullException.ThrowIfNull(image);
    ArgumentNullException.ThrowIfNull(dimension);
    var (own, count) = Frames(image);
    if (image is not AnimatedImage animated) {
      // GDI+ takes anything for a bitmap made in memory, which has the one frame.
      if (Of(image) is { IsLoaded: true } && (!own.Equals(dimension) || index != 0))
        throw Generic();
      return;
    }

    if (!own.Equals(dimension) || (uint)index >= (uint)count)
      throw Generic();
    var file = For(image);
    if (file.Pages is not { } pages) {
      file.Selected = index;
      return;
    }

    try {
      var (_, store) = pages.Decoded(index);
      (file.Items, file.Flags) = (pages.Items(index), WithAlpha(TiffWriter.IsAlpha(store.Format)));
      animated.HeldFrame = index;
      ImageStore.Keep(image, store.Format == PixelFormat.Format32bppArgb ? null : store);
    } catch (FormatException e) {
      throw Generic(e);
    }
  }

  /// <summary>The error GDI+ reports where nothing else fits.</summary>
  public static ExternalException Generic(Exception? inner = null) => new("A generic error occurred in GDI+.", inner);

  /// <summary>The format the file starts as; <see cref="ImageFormat.MemoryBmp"/> for one GDI+ has no name for.</summary>
  private static ImageFormat FormatOf(ReadOnlySpan<byte> data)
    => data.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47]) ? ImageFormat.Png
      : data.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8]) ? ImageFormat.Jpeg
      : data.StartsWith("GIF8"u8) ? ImageFormat.Gif
      : data.StartsWith("BM"u8) ? ImageFormat.Bmp
      : data.StartsWith((ReadOnlySpan<byte>)[0, 0, 1, 0]) ? ImageFormat.Icon
      : ImageFormat.MemoryBmp;

  /// <summary>The pages of a TIFF, of which only the one last asked for is kept decoded.</summary>
  private sealed class TiffPages {
    private readonly List<TiffReader.Page> _pages = [];
    private (int Index, int[] Pixels, ImageStore Store)? _last;

    public TiffPages(TiffReader reader) {
      for (var i = 0; i < reader.Count; ++i)
        try {
          _pages.Add(reader[i]);
        } catch (FormatException) when (i > 0) {
          break;
        }
    }

    public int Count => _pages.Count;
    public int Width(int index) => _pages[index].Width;
    public int Height(int index) => _pages[index].Height;
    public List<PropertyItem> Items(int index) => _pages[index].Items.ConvertAll(static i => Metadata.Comment(i.Copy()));

    public (int[] Pixels, ImageStore Store) Decoded(int index) {
      if (_last is not { } last || last.Index != index) {
        var (pixels, store) = _pages[index].Decode();
        _last = last = (index, pixels, store);
      }

      return (last.Pixels, last.Store.Copy());
    }

    public AnimatedImage Image() {
      var frames = new ImageFrame[_pages.Count];
      for (var i = 0; i < frames.Length; ++i) {
        var index = i;
        frames[i] = new(_pages[i].Width, _pages[i].Height, () => this.Decoded(index).Pixels);
      }

      return new(new DecodedImage(_pages[0].Width, _pages[0].Height, frames)) { HeldFrame = 0 };
    }
  }
}
