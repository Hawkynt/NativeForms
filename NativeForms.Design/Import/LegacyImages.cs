using System.Buffers.Binary;
using System.Formats.Nrbf;
using System.Runtime.Serialization;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// Read image bytes, never deserialize an object graph. The formats follow ImageListStreamer and
/// RunLengthEncoder in dotnet/winforms and ImageList_Read in Wine. See the import and Wine notices.
/// </summary>
internal static class LegacyImages {
  private const int MaxBytes = 64 * 1024 * 1024;
  private const int MaxPixels = MaxBytes / 4;

  /// <summary>What a payload holds. <paramref name="ColorDepth"/> is the bits per pixel of an image list's
  /// colour strip, which WinForms reports as the list's ColorDepth once the stream is set; 0 otherwise.</summary>
  internal sealed record Result(string Kind, int Width, int Height, IReadOnlyList<byte[]> Images, int ColorDepth = 0);

  /// <summary>The serialized types whose bytes are an image, and the member that holds them.</summary>
  internal static string? DataMember(string type) => type switch {
    "System.Windows.Forms.ImageListStreamer" or "System.Drawing.Bitmap" or "System.Drawing.Image" or "System.Drawing.Imaging.Metafile" => "Data",
    "System.Drawing.Icon" => "IconData",
    // .NET Framework's Cursor.GetObjectData; ResX normally stores a cursor as a byte array instead.
    "System.Windows.Forms.Cursor" => "CursorData",
    _ => null,
  };

  internal static Result Decode(byte[] payload) {
    if (payload.Length > MaxBytes)
      throw new FormatException("Image exceeds the import limit.");
    try {
      if (NrbfDecoder.StartsWithPayloadHeader(payload)) {
        using var input = new MemoryStream(payload, writable: false);
        if (NrbfDecoder.Decode(input) is not ClassRecord record)
          throw new FormatException("Expected a recognized image record.");
        var type = record.TypeName.FullName;
        var field = DataMember(type) ?? throw new FormatException($"Unsupported serialized resource type '{type}' ({payload.Length} bytes).");
        if (!record.MemberNames.Contains(field) || record.GetArrayRecord(field) is not SZArrayRecord<byte> bytes || bytes.Length > MaxBytes)
          throw new FormatException("Missing or invalid image data.");
        payload = bytes.GetArray();
      }
      if (payload.AsSpan().StartsWith((ReadOnlySpan<byte>)[1, 0, 0, 0]) && payload.Length >= 44 && payload.AsSpan(40, 4).SequenceEqual(" EMF"u8)
          || payload.AsSpan().StartsWith((ReadOnlySpan<byte>)[0xD7, 0xCD, 0xC6, 0x9A]))
        throw new FormatException($"A metafile ({payload.Length} bytes) has no NativeForms decoder; export it as PNG.");
      if (payload.AsSpan().StartsWith("MSFt"u8))
        return ReadList(Expand(payload.AsSpan(4)));
      if (payload.AsSpan().StartsWith("IL"u8))
        return ReadList(payload);

      var decoded = ImageDecoder.Decode(payload);
      if (payload.AsSpan().StartsWith((ReadOnlySpan<byte>)[0, 0, 1, 0]))
        return new("Icon", decoded.Width, decoded.Height, [payload]);
      if (payload.AsSpan().StartsWith((ReadOnlySpan<byte>)[0, 0, 2, 0]))
        return new("Cursor", decoded.Width, decoded.Height, [payload]);
      if (decoded.IsAnimated)
        return new("Animation", decoded.Width, decoded.Height, [payload]);
      var png = PngWriter.EncodeRgba(decoded.Width, decoded.Height, decoded.Frames[0].Argb);
      return new("Bitmap", decoded.Width, decoded.Height, [png]);
    } catch (Exception e) when (e is SerializationException or IOException or NotSupportedException or InvalidCastException or ArgumentException or OverflowException) {
      throw new FormatException("Invalid legacy image data.", e);
    }
  }

  private static byte[] Expand(ReadOnlySpan<byte> encoded) {
    if ((encoded.Length & 1) != 0)
      throw new FormatException("Truncated image list run.");
    var length = 0;
    for (var i = 0; i < encoded.Length; i += 2)
      if ((length += encoded[i]) > MaxBytes)
        throw new FormatException("Expanded image list exceeds the import limit.");
    var data = new byte[length];
    var start = 0;
    for (var i = 0; i < encoded.Length; i += 2) {
      data.AsSpan(start, encoded[i]).Fill(encoded[i + 1]);
      start += encoded[i];
    }
    return data;
  }

  private static Result ReadList(ReadOnlySpan<byte> data) {
    // ILHEAD, two-byte packing, followed by the colour tiles and an optional 1-bit AND mask.
    if (data.Length < 28 || !data.StartsWith("IL"u8) || Word(data, 2) != 0x101)
      throw new FormatException("Unsupported image list header.");
    int count = Word(data, 4), width = Word(data, 10), height = Word(data, 12);
    var hasMask = (Word(data, 18) & 1) != 0;
    if (width == 0 || height == 0 || count > 16384 || (long)width * height * count > MaxPixels)
      throw new FormatException("Invalid image list dimensions.");
    data = data[28..];
    var strip = ReadBitmap(ref data, mask: false, out var depth);
    var mask = hasMask ? ReadBitmap(ref data, mask: true, out _) : default;
    if (strip.Width % width != 0 || strip.Height % height != 0 || strip.Width / width * (strip.Height / height) < count
        || hasMask && (mask.Width != strip.Width || mask.Height != strip.Height))
      throw new FormatException("Image list tiles and mask do not match the header.");

    var perRow = strip.Width / width;
    var images = new List<byte[]>(count);
    var argb = new int[width * height];
    for (var i = 0; i < count; ++i) {
      var origin = i / perRow * height * strip.Width + i % perRow * width;
      for (var y = 0; y < height; ++y)
        for (var x = 0; x < width; ++x) {
          var source = origin + y * strip.Width + x;
          argb[y * width + x] = hasMask && (mask.Argb[source] & 0x00ffffff) != 0 ? 0 : strip.Argb[source];
        }
      images.Add(PngWriter.EncodeRgba(width, height, argb));
    }
    return new("ImageList", width, height, images, depth);
  }

  private static (int Width, int Height, int[] Argb) ReadBitmap(ref ReadOnlySpan<byte> data, bool mask, out int depth) {
    // The stream's bfSize can end at the palette. Find the next bitmap via the DWORD-padded rows.
    if (data.Length < 54 || !data.StartsWith("BM"u8) || Dword(data, 14) != 40 || Word(data, 26) != 1 || Dword(data, 30) != 0)
      throw new FormatException("Unsupported bitmap in image list.");
    var offset = Dword(data, 10);
    var width = Dword(data, 18);
    var signedHeight = Dword(data, 22);
    var height = Math.Abs(signedHeight);
    depth = Word(data, 28);
    if (offset < 54 || width <= 0 || height == 0 || (long)width * height > MaxPixels
        || depth is not (1 or 4 or 8 or 16 or 24 or 32) || mask && depth != 1)
      throw new FormatException("Invalid image list bitmap geometry.");
    var stride = (width * depth + 31) / 32 * 4;
    var length = checked(offset + height * stride);
    if (length > data.Length)
      throw new FormatException("Truncated image list bitmap.");

    var tile = ImageDecoder.DecodeBmp(data[..length]);
    if (depth == 32) {
      // A regular BI_RGB bitmap treats the high byte as padding. Image lists can use it for alpha.
      for (var y = 0; y < height; ++y) {
        var row = offset + (signedHeight > 0 ? height - 1 - y : y) * stride;
        for (var x = 0; x < width; ++x) {
          var alpha = data[row + x * 4 + 3];
          tile.Argb[y * width + x] = (tile.Argb[y * width + x] & 0xffffff) | alpha << 24;
        }
      }
      if (!tile.Argb.Any(p => (p >>> 24) != 0))
        for (var i = 0; i < tile.Argb.Length; ++i)
          tile.Argb[i] |= unchecked((int)0xff000000);
    }
    data = data[length..];
    return tile;
  }

  private static ushort Word(ReadOnlySpan<byte> data, int offset) => BinaryPrimitives.ReadUInt16LittleEndian(data[offset..]);
  private static int Dword(ReadOnlySpan<byte> data, int offset) => BinaryPrimitives.ReadInt32LittleEndian(data[offset..]);
}
