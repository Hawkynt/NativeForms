using System.Buffers.Binary;
using System.Drawing;
using System.Globalization;
using System.Text;

namespace Hawkynt.NativeForms.Design;

/// <summary>What a resource value is to the person editing it (#229).</summary>
public enum ResourceValueType {
  /// <summary>A string.</summary>
  Text,

  /// <summary>A number (<c>System.Int32</c>, <c>System.Double</c>, …).</summary>
  Number,

  /// <summary>A <c>System.Boolean</c>.</summary>
  Boolean,

  /// <summary>A <c>System.Drawing.Color</c>.</summary>
  Color,

  /// <summary>An image, embedded or linked.</summary>
  Image,

  /// <summary>An icon, embedded or linked.</summary>
  Icon,

  /// <summary>A linked text file.</summary>
  TextFile,

  /// <summary>Any other file or byte array.</summary>
  File,

  /// <summary>Another type's converter text (<c>System.Drawing.Size</c>, a date): edited as text.</summary>
  Other,

  /// <summary>A serialized object: kept byte for byte, never edited.</summary>
  Opaque,
}

/// <summary>The format and size of an image, read from its header.</summary>
/// <param name="Format"><c>PNG</c>, <c>JPEG</c>, <c>GIF</c>, <c>BMP</c> or <c>ICO</c>.</param>
/// <param name="Width">The width in pixels.</param>
/// <param name="Height">The height in pixels.</param>
public sealed record ResourceImageInfo(string Format, int Width, int Height) {
  /// <inheritdoc/>
  public override string ToString() => $"{this.Format}, {this.Width} × {this.Height}";
}

/// <summary>One image of an icon file.</summary>
/// <param name="Width">The width in pixels.</param>
/// <param name="Height">The height in pixels.</param>
/// <param name="BitsPerPixel">The colour depth (0 when the directory does not say).</param>
/// <param name="IsPng">Whether the image is stored as PNG.</param>
public sealed record ResourceIconImage(int Width, int Height, int BitsPerPixel, bool IsPng) {
  /// <inheritdoc/>
  public override string ToString() => $"{this.Width} × {this.Height}{(this.BitsPerPixel > 0 ? $", {this.BitsPerPixel} bpp" : "")}{(this.IsPng ? ", PNG" : "")}";
}

/// <summary>Everything the editor shows about one value.</summary>
/// <param name="Type">What the value is.</param>
/// <param name="TypeName">The .NET type it is read as (<c>System.Drawing.Bitmap</c>), or <see langword="null"/> for a string.</param>
/// <param name="ReadOnlyReason">Why it cannot be edited, or <see langword="null"/>.</param>
/// <param name="FilePath">The full path of a linked file, or <see langword="null"/> when the value is embedded.</param>
/// <param name="IsMissing">Whether a linked file does not exist.</param>
/// <param name="Length">The size of the bytes in bytes, or <see langword="null"/> when they cannot be read.</param>
/// <param name="Image">An image's format and size, or <see langword="null"/>.</param>
/// <param name="IconImages">An icon's images, largest first; empty for anything else.</param>
public sealed record ResourceValueInfo(
  ResourceValueType Type,
  string? TypeName,
  string? ReadOnlyReason,
  string? FilePath,
  bool IsMissing,
  long? Length,
  ResourceImageInfo? Image,
  IReadOnlyList<ResourceIconImage> IconImages) {
  /// <summary>Whether the value lives in a file next to the <c>.resx</c>.</summary>
  public bool IsLinked => this.FilePath is not null;

  /// <summary>A one-line description for the type column and tooltips.</summary>
  public string Summary {
    get {
      var parts = new List<string> { this.Type == ResourceValueType.Other && this.TypeName is { } t ? t : TypeLabel(this.Type) };
      if (this.Image is { } image)
        parts.Add($"{image.Width} × {image.Height} {image.Format}");
      if (this.IconImages.Count > 0)
        parts.Add(this.IconImages.Count == 1 ? "1 size" : $"{this.IconImages.Count} sizes");
      if (this.IsMissing)
        parts.Add("file missing");
      else if (this.IsLinked)
        parts.Add("linked");

      return string.Join(", ", parts);
    }
  }

  /// <summary>The label of a type (<c>Image</c>, <c>Text file</c>).</summary>
  public static string TypeLabel(ResourceValueType type) => type switch {
    ResourceValueType.TextFile => "Text file",
    ResourceValueType.Opaque => "Serialized object",
    _ => type.ToString(),
  };
}

/// <summary>
/// Reads and makes typed resource values (#229): what an entry is, an image's size, an icon's sizes, the
/// bytes of an embedded or linked file, entries made from files, and typed text checked and normalised.
/// Headers are read directly; nothing is decoded, and no type is ever loaded.
/// </summary>
public static class ResourceValues {
  /// <summary>The type name of an image (<c>ResXFileRef</c> and embedded).</summary>
  public const string BitmapTypeName = "System.Drawing.Bitmap, System.Drawing";

  /// <summary>The type name of an icon.</summary>
  public const string IconTypeName = "System.Drawing.Icon, System.Drawing";

  /// <summary>The type name of a linked text file.</summary>
  public const string StringTypeName = "System.String, mscorlib";

  /// <summary>The type name of a colour.</summary>
  public const string ColorTypeName = "System.Drawing.Color, System.Drawing";

  private static readonly HashSet<string> _numbers = new(StringComparer.Ordinal) {
    "System.Byte", "System.SByte", "System.Int16", "System.UInt16", "System.Int32", "System.UInt32",
    "System.Int64", "System.UInt64", "System.Single", "System.Double", "System.Decimal",
  };

  private static readonly HashSet<string> _imageExtensions = new(StringComparer.OrdinalIgnoreCase) { ".png", ".jpg", ".jpeg", ".gif", ".bmp", ".tif", ".tiff" };
  private static readonly HashSet<string> _textExtensions = new(StringComparer.OrdinalIgnoreCase) { ".txt", ".csv", ".xml", ".json", ".html", ".htm", ".md", ".sql", ".css", ".js" };

  /// <summary>What an entry is, with the details of its bytes.</summary>
  /// <param name="entry">The entry.</param>
  /// <param name="directory">The folder of the <c>.resx</c>, which linked files are relative to.</param>
  public static ResourceValueInfo Describe(ResxEntry entry, string directory) {
    ArgumentNullException.ThrowIfNull(entry);
    ArgumentNullException.ThrowIfNull(directory);
    var none = (IReadOnlyList<ResourceIconImage>)[];
    switch (entry.Kind) {
      case ResxValueKind.String:
        return new(ResourceValueType.Text, null, null, null, false, null, null, none);
      case ResxValueKind.Serialized:
        return new(ResourceValueType.Opaque, entry.TypeFullName, entry.ReadOnlyReason, null, false, entry.Value?.Length, null, none);
      case ResxValueKind.Primitive:
      case ResxValueKind.Typed:
        var typeName = entry.TypeFullName!;
        var type = typeName == "System.Boolean" ? ResourceValueType.Boolean
          : _numbers.Contains(typeName) ? ResourceValueType.Number
          : typeName == "System.Drawing.Color" ? ResourceValueType.Color
          : ResourceValueType.Other;
        return new(type, typeName, null, null, false, null, null, none);
    }

    // Bytes: embedded, or in a linked file.
    string? path = null;
    var declared = entry.TypeFullName;
    if (entry.FileReference is { } reference) {
      path = Path.GetFullPath(Path.Combine(directory, reference.Path.Replace('\\', Path.DirectorySeparatorChar)));
      declared = TypeOnly(reference.TypeName);
    }

    var bytes = ReadBytes(entry, directory);
    var missing = path is not null && bytes is null;
    var image = bytes is null ? null : ImageInfo(bytes);
    var icons = bytes is not null && image?.Format == "ICO" ? IconImages(bytes) : none;
    var kind = declared switch {
      "System.Drawing.Icon" => ResourceValueType.Icon,
      "System.Drawing.Bitmap" or "System.Drawing.Image" => ResourceValueType.Image,
      "System.String" when path is not null => ResourceValueType.TextFile,
      _ when image?.Format == "ICO" => ResourceValueType.Icon,
      _ when image is not null => ResourceValueType.Image,
      _ => ResourceValueType.File,
    };
    return new(kind, declared, null, path, missing, bytes?.LongLength, image, icons);
  }

  /// <summary>
  /// The bytes of an embedded byte array or a linked file, or <see langword="null"/> when there are none
  /// (another kind of value, a missing file, a malformed value).
  /// </summary>
  public static byte[]? ReadBytes(ResxEntry entry, string directory) {
    ArgumentNullException.ThrowIfNull(entry);
    if (entry.FileReference is not { } reference)
      return entry.GetBytes();

    var path = Path.Combine(directory, reference.Path.Replace('\\', Path.DirectorySeparatorChar));
    try {
      return File.Exists(path) ? File.ReadAllBytes(path) : null;
    } catch (IOException) {
      return null;
    } catch (UnauthorizedAccessException) {
      return null;
    }
  }

  /// <summary>The format and size of a PNG, JPEG, GIF, BMP or ICO, read from its header; <see langword="null"/> for anything else.</summary>
  public static ResourceImageInfo? ImageInfo(ReadOnlySpan<byte> data) {
    if (data.Length >= 24 && data[..8].SequenceEqual(ImageDecoderSignatures.Png))
      return new("PNG", BinaryPrimitives.ReadInt32BigEndian(data[16..]), BinaryPrimitives.ReadInt32BigEndian(data[20..]));

    if (data.Length >= 10 && (data[..6].SequenceEqual("GIF87a"u8) || data[..6].SequenceEqual("GIF89a"u8)))
      return new("GIF", BinaryPrimitives.ReadUInt16LittleEndian(data[6..]), BinaryPrimitives.ReadUInt16LittleEndian(data[8..]));

    if (data.Length >= 26 && data[0] == 'B' && data[1] == 'M') {
      var header = BinaryPrimitives.ReadInt32LittleEndian(data[14..]);
      return header == 12
        ? new("BMP", BinaryPrimitives.ReadUInt16LittleEndian(data[18..]), BinaryPrimitives.ReadUInt16LittleEndian(data[20..]))
        : new("BMP", BinaryPrimitives.ReadInt32LittleEndian(data[18..]), Math.Abs(BinaryPrimitives.ReadInt32LittleEndian(data[22..])));
    }

    if (data.Length >= 4 && data[0] == 0xFF && data[1] == 0xD8)
      return JpegInfo(data);

    if (IconImages(data) is { Count: > 0 } icons)
      return new("ICO", icons[0].Width, icons[0].Height);

    return null;
  }

  /// <summary>The images of an ICO file, largest first; empty when the bytes are not an icon.</summary>
  public static IReadOnlyList<ResourceIconImage> IconImages(ReadOnlySpan<byte> data) {
    // ICONDIR: reserved 0, type 1 (icon), count; then 16-byte entries: width, height (0 means 256),
    // colours, reserved, planes, bits per pixel, size, offset.
    if (data.Length < 6 || BinaryPrimitives.ReadUInt16LittleEndian(data) != 0 || BinaryPrimitives.ReadUInt16LittleEndian(data[2..]) != 1)
      return [];

    var count = BinaryPrimitives.ReadUInt16LittleEndian(data[4..]);
    if (count == 0 || data.Length < 6 + count * 16)
      return [];

    var images = new List<ResourceIconImage>(count);
    for (var i = 0; i < count; ++i) {
      var entry = data.Slice(6 + i * 16, 16);
      var width = entry[0] == 0 ? 256 : entry[0];
      var height = entry[1] == 0 ? 256 : entry[1];
      var bits = BinaryPrimitives.ReadUInt16LittleEndian(entry[6..]);
      var size = BinaryPrimitives.ReadUInt32LittleEndian(entry[8..]);
      var offset = BinaryPrimitives.ReadUInt32LittleEndian(entry[12..]);
      if (offset >= data.Length || size > data.Length - offset)
        return [];

      var image = data.Slice((int)offset, (int)size);
      var isPng = image.Length >= 24 && image[..8].SequenceEqual(ImageDecoderSignatures.Png);
      if (isPng) {
        // The directory's byte cannot say more than 256; the PNG header can.
        width = BinaryPrimitives.ReadInt32BigEndian(image[16..]);
        height = BinaryPrimitives.ReadInt32BigEndian(image[20..]);
        if (image.Length > 25 && bits == 0)
          bits = (ushort)(image[24] * (image[25] switch { 6 => 4, 2 => 3, 4 => 2, _ => 1 }));
      }

      images.Add(new(width, height, bits, isPng));
    }

    return [.. images.OrderByDescending(i => i.Width * i.Height).ThenByDescending(i => i.BitsPerPixel)];
  }

  /// <summary>
  /// An entry made from a file: linked (a <c>ResXFileRef</c> relative to the <c>.resx</c> folder, the way
  /// Visual Studio adds files) or embedded (the bytes, base64). Images are read as <c>Bitmap</c>, icons as
  /// <c>Icon</c>; a linked text file as a string (UTF-8), an embedded one becomes a string entry.
  /// </summary>
  public static ResxEntry FromFile(string name, string file, string directory, bool embed, string? comment = null) {
    ArgumentException.ThrowIfNullOrEmpty(name);
    ArgumentException.ThrowIfNullOrEmpty(file);
    ArgumentNullException.ThrowIfNull(directory);
    var extension = Path.GetExtension(file);
    var typeName = TypeNameFor(extension);
    if (!embed)
      return ResxEntry.File(name, new(Relative(directory, file), typeName, typeName == StringTypeName ? "utf-8" : null), comment);

    var bytes = File.ReadAllBytes(file);
    return typeName == StringTypeName
      ? ResxEntry.String(name, new UTF8Encoding(false).GetString(bytes).TrimStart('﻿'), comment)
      : ResxEntry.Bytes(name, bytes, typeName == ResxEntry.ByteArrayTypeName ? null : typeName, comment);
  }

  /// <summary>The type a file is read as, by its extension.</summary>
  public static string TypeNameFor(string extension) {
    ArgumentNullException.ThrowIfNull(extension);
    return extension.ToLowerInvariant() switch {
      ".ico" => IconTypeName,
      var e when _imageExtensions.Contains(e) => BitmapTypeName,
      var e when _textExtensions.Contains(e) => StringTypeName,
      _ => ResxEntry.ByteArrayTypeName,
    };
  }

  /// <summary>A linked entry pointing at another file; the type and encoding stay.</summary>
  /// <exception cref="InvalidOperationException">The entry is not a file link.</exception>
  public static ResxEntry Relink(ResxEntry entry, string file, string directory) {
    ArgumentNullException.ThrowIfNull(entry);
    var reference = entry.FileReference ?? throw new InvalidOperationException($"'{entry.Name}' is not a linked file.");
    return entry with { Value = (reference with { Path = Relative(directory, file) }).ToString() };
  }

  /// <summary>A key for a file: its name without extension, made a valid identifier (<c>logo-dark.png</c> → <c>logo_dark</c>).</summary>
  public static string KeyFor(string file) {
    var name = Path.GetFileNameWithoutExtension(file);
    var key = new StringBuilder(name.Length + 1);
    foreach (var c in name)
      key.Append(char.IsLetterOrDigit(c) || c == '_' ? c : '_');
    if (key.Length == 0 || char.IsDigit(key[0]))
      key.Insert(0, '_');

    return key.ToString();
  }

  /// <summary>
  /// Checks typed text and writes it the way the resource reader expects: invariant numbers, <c>True</c> or
  /// <c>False</c>, a colour as a known name or <c>r, g, b</c> (<c>a, r, g, b</c> when not opaque).
  /// </summary>
  /// <returns>The text to store, or <see langword="null"/> with <paramref name="error"/> set.</returns>
  public static string? Normalize(ResourceValueType type, string? typeName, string text, out string? error) {
    ArgumentNullException.ThrowIfNull(text);
    error = null;
    var trimmed = text.Trim();
    switch (type) {
      case ResourceValueType.Boolean:
        if (bool.TryParse(trimmed, out var flag))
          return flag ? "True" : "False";

        error = $"'{text}' is not True or False.";
        return null;
      case ResourceValueType.Number:
        if (ParseNumber(typeName ?? "System.Double", trimmed) is { } number)
          return number;

        error = $"'{text}' is not a {Short(typeName)}.";
        return null;
      case ResourceValueType.Color:
        if (ParseColor(trimmed) is { } color)
          return FormatColor(color);

        error = $"'{text}' is not a colour (a name like Red, r, g, b, or #RRGGBB).";
        return null;
      default:
        return text;
    }
  }

  /// <summary>A colour value as <c>#RRGGBB</c> (or <c>#AARRGGBB</c>) for a colour editor, or <see langword="null"/> when it is not a colour.</summary>
  public static string? ColorToHex(string? text)
    => text is not null && ParseColor(text.Trim()) is { } c ? (c.A == 255 ? $"#{c.R:X2}{c.G:X2}{c.B:X2}" : $"#{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}") : null;

  private static string? ParseNumber(string typeName, string text) {
    const NumberStyles integer = NumberStyles.Integer;
    const NumberStyles real = NumberStyles.Float | NumberStyles.AllowThousands;
    var invariant = CultureInfo.InvariantCulture;
    return typeName switch {
      "System.Byte" => byte.TryParse(text, integer, invariant, out var v) ? v.ToString(invariant) : null,
      "System.SByte" => sbyte.TryParse(text, integer, invariant, out var v) ? v.ToString(invariant) : null,
      "System.Int16" => short.TryParse(text, integer, invariant, out var v) ? v.ToString(invariant) : null,
      "System.UInt16" => ushort.TryParse(text, integer, invariant, out var v) ? v.ToString(invariant) : null,
      "System.Int32" => int.TryParse(text, integer, invariant, out var v) ? v.ToString(invariant) : null,
      "System.UInt32" => uint.TryParse(text, integer, invariant, out var v) ? v.ToString(invariant) : null,
      "System.Int64" => long.TryParse(text, integer, invariant, out var v) ? v.ToString(invariant) : null,
      "System.UInt64" => ulong.TryParse(text, integer, invariant, out var v) ? v.ToString(invariant) : null,
      "System.Single" => float.TryParse(text, real, invariant, out var v) ? v.ToString("R", invariant) : null,
      "System.Decimal" => decimal.TryParse(text, real, invariant, out var v) ? v.ToString(invariant) : null,
      _ => double.TryParse(text, real, invariant, out var v) ? v.ToString("R", invariant) : null,
    };
  }

  private static Color? ParseColor(string text) {
    if (text.StartsWith('#') && (text.Length == 7 || text.Length == 9)
        && uint.TryParse(text.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var hex))
      return Color.FromArgb(text.Length == 7 ? (int)(0xFF000000 | hex) : (int)hex);

    var parts = text.Split(',', StringSplitOptions.TrimEntries);
    if (parts.Length is 3 or 4) {
      var values = new int[parts.Length];
      for (var i = 0; i < parts.Length; ++i)
        if (!int.TryParse(parts[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out values[i]) || values[i] is < 0 or > 255)
          return null;

      return parts.Length == 3 ? Color.FromArgb(values[0], values[1], values[2]) : Color.FromArgb(values[0], values[1], values[2], values[3]);
    }

    var named = Color.FromName(text);
    return named.IsKnownColor ? named : null;
  }

  private static string FormatColor(Color color) {
    if (color.IsKnownColor)
      return color.Name;

    // A colour that equals a named one by value is written by name, as WinForms' ColorConverter does.
    foreach (var known in Enum.GetValues<KnownColor>()) {
      var candidate = Color.FromKnownColor(known);
      if (!candidate.IsSystemColor && candidate.ToArgb() == color.ToArgb())
        return candidate.Name;
    }

    return color.A == 255 ? $"{color.R}, {color.G}, {color.B}" : $"{color.A}, {color.R}, {color.G}, {color.B}";
  }

  private static ResourceImageInfo? JpegInfo(ReadOnlySpan<byte> data) {
    // Walk the segments to the first start-of-frame (SOF0..SOF15 except DHT C4, JPG C8 and DAC CC).
    var i = 2;
    while (i + 9 < data.Length) {
      if (data[i] != 0xFF) {
        ++i;
        continue;
      }

      var marker = data[i + 1];
      if (marker is 0xD8 or 0x01 or (>= 0xD0 and <= 0xD7) or 0xFF) {
        ++i;
        continue;
      }

      var length = BinaryPrimitives.ReadUInt16BigEndian(data[(i + 2)..]);
      if (marker is >= 0xC0 and <= 0xCF and not 0xC4 and not 0xC8 and not 0xCC)
        return new("JPEG", BinaryPrimitives.ReadUInt16BigEndian(data[(i + 7)..]), BinaryPrimitives.ReadUInt16BigEndian(data[(i + 5)..]));

      i += 2 + length;
    }

    return null;
  }

  private static string Relative(string directory, string file) {
    var relative = Path.GetRelativePath(directory, Path.GetFullPath(file));
    // Visual Studio writes the link with backslashes; ResXFileRef accepts either.
    return relative.Replace(Path.DirectorySeparatorChar, '\\');
  }

  private static string TypeOnly(string typeName) {
    var comma = ResxEntry.TopLevelComma(typeName);
    return (comma < 0 ? typeName : typeName[..comma]).Trim();
  }

  private static string Short(string? typeName) => typeName is null ? "number" : typeName[(typeName.LastIndexOf('.') + 1)..];
}

/// <summary>File signatures the readers above check.</summary>
internal static class ImageDecoderSignatures {
  /// <summary>The eight-byte PNG signature.</summary>
  public static ReadOnlySpan<byte> Png => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
}
