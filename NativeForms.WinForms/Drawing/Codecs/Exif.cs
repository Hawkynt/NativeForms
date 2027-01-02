using System.Buffers.Binary;

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>
/// TIFF directories as GDI+'s property items, written anew from the TIFF 6.0 and Exif 2.32 specifications: read in both
/// byte orders into the items' little-endian values, and written back.
/// </summary>
internal static class Exif {
  /// <summary>The fields that point to the Exif, GPS and interoperability directories.</summary>
  public const int ExifPointer = 0x8769, GpsPointer = 0x8825, InteropPointer = 0xA005;

  /// <summary>The bytes of one value of the type, or 0 for a type that is not defined.</summary>
  public static int Size(int type) => type switch {
    1 or 2 or 6 or 7 => 1,
    3 or 8 => 2,
    4 or 9 or 11 or 13 => 4,
    5 or 10 or 12 => 8,
    _ => 0,
  };

  /// <summary>The bytes of what a value of the type is made of: a rational number is two of four.</summary>
  private static int Unit(int type) => type is 5 or 10 ? 4 : Size(type);

  /// <summary>The fields of the directory at <paramref name="directory"/>, offsets counted from <paramref name="start"/>; damaged ones are left out.</summary>
  public static List<PropertyItem> Read(ReadOnlySpan<byte> data, int start, int directory, bool big) {
    var items = new List<PropertyItem>();
    if (directory < 0 || directory + 2 > data.Length)
      return items;
    var count = big ? BinaryPrimitives.ReadUInt16BigEndian(data[directory..]) : BinaryPrimitives.ReadUInt16LittleEndian(data[directory..]);
    for (var (i, at) = (0, directory + 2); i < count && at + 12 <= data.Length; ++i, at += 12) {
      var (id, type) = big
        ? (BinaryPrimitives.ReadUInt16BigEndian(data[at..]), BinaryPrimitives.ReadUInt16BigEndian(data[(at + 2)..]))
        : (BinaryPrimitives.ReadUInt16LittleEndian(data[at..]), BinaryPrimitives.ReadUInt16LittleEndian(data[(at + 2)..]));
      var length = (long)Size(type) * Word(data, at + 4, big);
      var from = length <= 4 ? at + 8 : start + (long)Word(data, at + 8, big);
      if (length <= 0 || from + length > data.Length)
        continue;
      var value = data.Slice((int)from, (int)length).ToArray();
      if (big)
        Swap(value, Unit(type));
      items.Add(new() { Id = id, Type = (short)type, Len = value.Length, Value = value });
    }

    return items;
  }

  private static uint Word(ReadOnlySpan<byte> data, int at, bool big) => big ? BinaryPrimitives.ReadUInt32BigEndian(data[at..]) : BinaryPrimitives.ReadUInt32LittleEndian(data[at..]);

  public static void Swap(Span<byte> value, int unit) {
    if (unit > 1)
      for (var at = 0; at + unit <= value.Length; at += unit)
        value.Slice(at, unit).Reverse();
  }

  /// <summary>The integers an item holds; none where it holds other values.</summary>
  public static int[] Integers(PropertyItem item) {
    var value = item.Value.AsSpan();
    var size = item.Type switch { 1 or 7 => 1, 3 => 2, 4 => 4, _ => 0 };
    if (size == 0)
      return [];
    var result = new int[value.Length / size];
    for (var i = 0; i < result.Length; ++i)
      result[i] = size == 1 ? value[i] : size == 2 ? BinaryPrimitives.ReadUInt16LittleEndian(value[(i * 2)..]) : (int)BinaryPrimitives.ReadUInt32LittleEndian(value[(i * 4)..]);
    return result;
  }

  /// <summary>
  /// A directory of the items in order, to lie at <paramref name="at"/> from the start the offsets count from: the
  /// fields, the offset of the next directory, then the values longer than four bytes, each from an even byte.
  /// </summary>
  public static byte[] Write(IReadOnlyList<PropertyItem> items, int at, int next, bool big) {
    var head = 2 + (items.Count * 12) + 4;
    var data = new List<byte>(head * 2);
    var tail = new List<byte>();
    Short(items.Count);
    foreach (var item in items) {
      var value = Value(item);
      Short(item.Id);
      Short(item.Type);
      Long(value.Length / Math.Max(1, Size(item.Type)));
      if (big)
        Swap(value, Unit(item.Type));
      if (value.Length <= 4) {
        data.AddRange(value);
        data.AddRange(new byte[4 - value.Length]);
        continue;
      }

      if ((tail.Count & 1) != 0)
        tail.Add(0);
      Long(at + head + tail.Count);
      tail.AddRange(value);
    }

    Long(next);
    data.AddRange(tail);
    return [.. data];

    void Short(int value) {
      if (big)
        data.AddRange([(byte)(value >> 8), (byte)value]);
      else
        data.AddRange([(byte)value, (byte)(value >> 8)]);
    }

    void Long(int value) {
      if (big)
        data.AddRange([(byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value]);
      else
        data.AddRange([(byte)value, (byte)(value >> 8), (byte)(value >> 16), (byte)(value >> 24)]);
    }
  }

  /// <summary>A copy of the bytes of the item that count.</summary>
  public static byte[] Value(PropertyItem item) => item.Value.AsSpan(0, Math.Clamp(item.Len, 0, item.Value?.Length ?? 0)).ToArray();

  public static PropertyItem Short(int id, params ReadOnlySpan<int> values) {
    var bytes = new byte[values.Length * 2];
    for (var i = 0; i < values.Length; ++i)
      BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(i * 2), (ushort)values[i]);
    return new() { Id = id, Type = 3, Len = bytes.Length, Value = bytes };
  }

  public static PropertyItem Long(int id, params ReadOnlySpan<int> values) {
    var bytes = new byte[values.Length * 4];
    for (var i = 0; i < values.Length; ++i)
      BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(i * 4), values[i]);
    return new() { Id = id, Type = 4, Len = bytes.Length, Value = bytes };
  }

  public static PropertyItem Rational(int id, params ReadOnlySpan<int> parts) {
    var item = Long(id, parts);
    item.Type = 5;
    return item;
  }
}
