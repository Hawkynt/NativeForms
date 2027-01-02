using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>
/// The property items GDI+ reads from a file and writes into one (#768), in its order: a JPEG's Exif fields and
/// quantization tables, a PNG's gamma, texts and resolution, a GIF's delays, loops and palette. Those of a TIFF are the
/// fields of its directory (<see cref="TiffReader"/>).
/// </summary>
internal static class Metadata {
  private const int Description = 0x10E, Software = 0x131, DateTime = 0x132, Artist = 0x13B, Gamma = 0x301, RenderingIntent = 0x303,
    PixelUnit = 0x5110, PixelsPerUnitX = 0x5111, PixelsPerUnitY = 0x5112,
    Copyright = 0x8298, DateTimeOriginal = 0x9003, UserComment = 0x9286;

  /// <summary>A JPEG's quantization tables, in natural order.</summary>
  public const int LuminanceTable = 0x5090, ChrominanceTable = 0x5091;

  /// <summary>A GIF's items: the delays in hundredths of a second, how often it plays, its palette, its background and its transparent index.</summary>
  public const int FrameDelay = 0x5100, LoopCount = 0x5101, GlobalPalette = 0x5102, IndexBackground = 0x5103, IndexTransparent = 0x5104;

  /// <summary>The numbers a thumbnail's fields have as items, whose own are the picture's (gdiplusimaging.h).</summary>
  private static readonly (int Field, int Item)[] _thumbnail = [(0x103, 0x5023), (0x10F, 0x5026), (0x110, 0x5027), (0x112, 0x5029), (0x11A, 0x502D), (0x11B, 0x502E), (0x128, 0x5030)];

  private const int ThumbnailData = 0x501B;

  /// <summary>The items of the file.</summary>
  public static List<PropertyItem> Read(ReadOnlySpan<byte> data, ImageFormat format)
    => format.Equals(ImageFormat.Jpeg) ? Jpeg(data) : format.Equals(ImageFormat.Png) ? Png(data) : format.Equals(ImageFormat.Gif) ? Gif(data) : [];

  // ---- JPEG ---------------------------------------------------------------------------------------

  private static List<PropertyItem> Jpeg(ReadOnlySpan<byte> data) {
    var items = new List<PropertyItem>();
    var tables = new PropertyItem?[2];
    for (var at = 2; at + 4 <= data.Length && data[at] == 0xFF;) {
      if (data[at + 1] == 0xFF) {
        ++at;
        continue;
      }

      var length = BinaryPrimitives.ReadUInt16BigEndian(data[(at + 2)..]);
      if (data[at + 1] == 0xDA || length < 2 || at + 2 + length > data.Length)
        break;
      var body = data.Slice(at + 4, length - 2);
      if (data[at + 1] == 0xE1 && body.StartsWith("Exif\0\0"u8) && items.Count == 0)
        items = ExifItems(body[6..]);
      else if (data[at + 1] == 0xDB)
        Tables(body, tables);
      at += 2 + length;
    }

    if (tables[1] is { } chrominance)
      items.Add(chrominance);
    if (tables[0] is { } luminance)
      items.Add(luminance);
    return items;
  }

  private static void Tables(ReadOnlySpan<byte> body, PropertyItem?[] tables) {
    while (body.Length > 0) {
      var (wide, index) = (body[0] >> 4, body[0] & 15);
      var size = wide == 0 ? 64 : 128;
      if (body.Length <= size)
        return;
      var values = new int[64];
      for (var k = 0; k < 64; ++k)
        values[ImageEncoder.ZigZagOrder[k]] = wide == 0 ? body[1 + k] : BinaryPrimitives.ReadUInt16BigEndian(body[(1 + (2 * k))..]);
      if (index < 2)
        tables[index] = Exif.Short(index == 0 ? LuminanceTable : ChrominanceTable, values);
      body = body[(1 + size)..];
    }
  }

  /// <summary>The fields of an Exif block, those of its directories in the place of the field that points to them, then the thumbnail's.</summary>
  private static List<PropertyItem> ExifItems(ReadOnlySpan<byte> tiff) {
    var result = new List<PropertyItem>();
    if (tiff.Length < 8 || !tiff.StartsWith("II*\0"u8) && !tiff.StartsWith("MM\0*"u8))
      return result;
    var big = tiff[0] == 'M';
    var directory = Long(tiff[4..], big);
    Add(tiff, directory, big, result, 0);
    if (directory < 0 || directory + 2 > tiff.Length)
      return result;

    var next = directory + 2 + ((big ? BinaryPrimitives.ReadUInt16BigEndian(tiff[directory..]) : BinaryPrimitives.ReadUInt16LittleEndian(tiff[directory..])) * 12);
    if (next + 4 > tiff.Length || Long(tiff[next..], big) is not (> 0 and var second))
      return result;
    var fields = Exif.Read(tiff, 0, second, big);
    foreach (var (field, item) in _thumbnail)
      if (fields.Find(i => i.Id == field) is { } found)
        result.Add(PropertyItem.Of(item, found.Type, found.Value));
    if (fields.Find(static i => i.Id == 0x201) is { } start && fields.Find(static i => i.Id == 0x202) is { } count
        && Exif.Integers(start) is [> 0 and var from] && Exif.Integers(count) is [> 0 and var length] && from <= tiff.Length - length)
      result.Add(PropertyItem.Of(ThumbnailData, 1, tiff.Slice(from, length)));
    return result;
  }

  private static int Long(ReadOnlySpan<byte> at, bool big) => big ? BinaryPrimitives.ReadInt32BigEndian(at) : BinaryPrimitives.ReadInt32LittleEndian(at);

  private static void Add(ReadOnlySpan<byte> tiff, int directory, bool big, List<PropertyItem> result, int depth) {
    foreach (var item in Exif.Read(tiff, 0, directory, big))
      if (item.Id is Exif.ExifPointer or Exif.GpsPointer or Exif.InteropPointer) {
        if (depth < 3 && Exif.Integers(item) is [var inner])
          Add(tiff, inner, big, result, depth + 1);
      } else
        result.Add(Comment(item));
  }

  /// <summary>A comment that names its characters reads as UTF-16, as GDI+ gives it; any other item stays.</summary>
  public static PropertyItem Comment(PropertyItem item)
    => item.Id == UserComment && item.Value.AsSpan().StartsWith("ASCII\0\0\0"u8)
      ? PropertyItem.Of(UserComment, item.Type, Encoding.Unicode.GetBytes(Encoding.Latin1.GetString(item.Value!, 8, item.Value!.Length - 8) + '\0'))
      : item;

  /// <summary>The Exif segment of a JPEG for the items, or nothing where there are none to write.</summary>
  public static byte[] ExifSegment(IEnumerable<PropertyItem> items) {
    var (main, exif, gps) = (new SortedDictionary<int, PropertyItem>(), new SortedDictionary<int, PropertyItem>(), new SortedDictionary<int, PropertyItem>());
    foreach (var item in items)
      if (item.Id is not (>= 0x5000 and <= 0x50FF or Exif.ExifPointer or Exif.GpsPointer or Exif.InteropPointer) && Exif.Size(item.Type) > 0 && item.Value is { Length: > 0 })
        (item.Id < 0x20 ? gps : item.Id is >= 0x829A and <= 0x829D or >= 0x8822 and <= 0x8830 or >= 0x9000 and <= 0x92FF or >= 0xA000 and <= 0xA4FF ? exif : main)[item.Id] = item;
    if (main.Count + exif.Count + gps.Count == 0)
      return [];

    // The directories lie behind each other, each with its values; their sizes do not depend on where.
    if (exif.Count > 0)
      main[Exif.ExifPointer] = Exif.Long(Exif.ExifPointer, 0);
    if (gps.Count > 0)
      main[Exif.GpsPointer] = Exif.Long(Exif.GpsPointer, 0);
    var at = 8 + Exif.Write([.. main.Values], 8, 0, big: true).Length;
    var parts = new List<byte>();
    foreach (var (pointer, fields) in (ReadOnlySpan<(int, SortedDictionary<int, PropertyItem>)>)[(Exif.ExifPointer, exif), (Exif.GpsPointer, gps)]) {
      if (fields.Count == 0)
        continue;
      if (((at + parts.Count) & 1) != 0)
        parts.Add(0);
      main[pointer] = Exif.Long(pointer, at + parts.Count);
      parts.AddRange(Exif.Write([.. fields.Values], at + parts.Count, 0, big: true));
    }

    byte[] content = [.. "Exif\0\0"u8, .. "MM\0*"u8, 0, 0, 0, 8, .. Exif.Write([.. main.Values], 8, 0, big: true), .. parts];
    // A segment holds 64 KB; GDI+ refuses more, a picture without its metadata is better than none.
    return content.Length + 2 > ushort.MaxValue ? [] : [0xFF, 0xE1, (byte)((content.Length + 2) >> 8), (byte)(content.Length + 2), .. content];
  }

  // ---- PNG ----------------------------------------------------------------------------------------

  /// <summary>The texts of a PNG that are items.</summary>
  private static string? Keyword(int id) => id switch {
    Description => "Description",
    Artist => "Author",
    Copyright => "Copyright",
    Software => "Software",
    DateTimeOriginal => "CreationTime",
    _ => null,
  };

  private static List<PropertyItem> Png(ReadOnlySpan<byte> data) {
    var items = new List<PropertyItem>();
    List<PropertyItem> resolution = [PropertyItem.Of(PixelUnit, 1, [1]), Exif.Long(PixelsPerUnitX, 0), Exif.Long(PixelsPerUnitY, 0)];
    for (var at = 8; at + 12 <= data.Length;) {
      var length = BinaryPrimitives.ReadInt32BigEndian(data[at..]);
      if (length < 0 || at + 12 + (long)length > data.Length)
        break;
      var type = data.Slice(at + 4, 4);
      var body = data.Slice(at + 8, length);
      at += 12 + length;
      if (type.SequenceEqual("sRGB"u8) && length == 1)
        items.Add(PropertyItem.Of(RenderingIntent, 1, body));
      else if (type.SequenceEqual("gAMA"u8) && length == 4)
        items.Add(Exif.Rational(Gamma, 100000, BinaryPrimitives.ReadInt32BigEndian(body)));
      else if (type.SequenceEqual("pHYs"u8) && length == 9)
        resolution = [PropertyItem.Of(PixelUnit, 1, body[8..]), Exif.Long(PixelsPerUnitX, BinaryPrimitives.ReadInt32BigEndian(body)), Exif.Long(PixelsPerUnitY, BinaryPrimitives.ReadInt32BigEndian(body[4..]))];
      else if (type.SequenceEqual("tIME"u8) && length == 7)
        items.Add(PropertyItem.Of(DateTime, 2, Encoding.ASCII.GetBytes(Culture.Format(CultureInfo.InvariantCulture,
          $"{BinaryPrimitives.ReadUInt16BigEndian(body):0000}:{body[2]:00}:{body[3]:00} {body[4]:00}:{body[5]:00}:{body[6]:00}\0"))));
      else if (type.SequenceEqual("tEXt"u8) && body.IndexOf((byte)0) is > 0 and var end)
        foreach (var id in (ReadOnlySpan<int>)[Description, Artist, Copyright, Software, DateTimeOriginal])
          if (Encoding.Latin1.GetString(body[..end]).Replace(" ", null) == Keyword(id))
            items.Add(PropertyItem.Of(id, 2, [.. body[(end + 1)..], 0]));
    }

    items.AddRange(resolution);
    return items;
  }

  /// <summary>The chunks of a PNG for the items that have one, in their order.</summary>
  public static IEnumerable<(string Type, byte[] Body)> PngChunks(IEnumerable<PropertyItem> items) {
    foreach (var item in items) {
      if (item.Type != 2)
        continue;
      var text = Encoding.Latin1.GetString(Exif.Value(item)).TrimEnd('\0');
      if (item.Id == DateTime && System.DateTime.TryParseExact(text, "yyyy:MM:dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
        yield return ("tIME", [(byte)(time.Year >> 8), (byte)time.Year, (byte)time.Month, (byte)time.Day, (byte)time.Hour, (byte)time.Minute, (byte)time.Second]);
      else if (Keyword(item.Id) is { } keyword)
        yield return ("tEXt", Encoding.Latin1.GetBytes(keyword + '\0' + text));
    }
  }

  // ---- GIF ----------------------------------------------------------------------------------------

  private static List<PropertyItem> Gif(ReadOnlySpan<byte> data) {
    if (data.Length < 13)
      return [];
    var delays = new List<int>();
    var (delay, transparent, loops) = (0, -1, 1);
    var table = (data[10] & 0x80) != 0 ? 3 << ((data[10] & 7) + 1) : 0;
    var at = 13 + table;
    if (at > data.Length)
      return [];
    while (at + 2 < data.Length && data[at] is 0x21 or 0x2C) {
      if (data[at] == 0x2C) {
        if (at + 10 >= data.Length)
          break;
        delays.Add(delay);
        delay = 0;
        // The descriptor, the frame's own palette and the size of its codes.
        at += 11 + ((data[at + 9] & 0x80) != 0 ? 3 << ((data[at + 9] & 7) + 1) : 0);
      } else {
        var (label, size) = (data[at + 1], data[at + 2]);
        at += 2;
        if (label == 0xF9 && size == 4 && at + 5 < data.Length) {
          delay = data[at + 2] | (data[at + 3] << 8);
          if ((data[at + 1] & 1) != 0 && transparent < 0)
            transparent = data[at + 4];
        } else if (label == 0xFF && size == 11 && at + 16 < data.Length && data.Slice(at + 1, 11).SequenceEqual("NETSCAPE2.0"u8) && data[at + 13] == 1)
          loops = data[at + 14] | (data[at + 15] << 8);
      }

      while (at < data.Length && data[at] != 0)
        at += 1 + data[at];
      ++at;
    }

    List<PropertyItem> items = [Exif.Long(FrameDelay, [.. delays]), Exif.Short(LoopCount, loops)];
    if (table > 0) {
      items.Add(PropertyItem.Of(GlobalPalette, 1, data.Slice(13, table)));
      items.Add(PropertyItem.Of(IndexBackground, 1, data.Slice(11, 1)));
    }

    if (transparent >= 0)
      items.Add(PropertyItem.Of(IndexTransparent, 1, [(byte)transparent]));
    return items;
  }
}
