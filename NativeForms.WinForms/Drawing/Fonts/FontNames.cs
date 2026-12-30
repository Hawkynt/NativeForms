using System.Buffers.Binary;
using System.Text;

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>The family names in a font file, in every language it has them in.</summary>
/// <remarks>Written after the OpenType specification 1.9.1: the table directory, the collection header and the <c>name</c> table.</remarks>
internal static class FontNames {
  private const int FamilyName = 1;
  private const int Windows = 3;
  private const int English = 0x409;

  /// <summary>The names of every face in <paramref name="file"/>, a font or a collection; none when it is neither.</summary>
  internal static List<string> Families(byte[] file) {
    var families = new List<string>();
    try {
      if (Tag(file, 0) != "ttcf")
        Add(0);
      else
        for (var (i, count) = (0, (int)Math.Min(U32(file, 8), 256)); i < count; ++i)
          Add((int)U32(file, 12 + i * 4));
    } catch (Exception e) when (e is ArgumentException or OverflowException) {
      // Cut short: what came before counts.
    }

    return families;

    void Add(int directory) {
      if (U32(file, directory) != 0x00010000 && Tag(file, directory) is not ("OTTO" or "true"))
        return;

      for (var (i, count) = (0, (int)U16(file, directory + 4)); i < count; ++i) {
        var record = directory + 12 + i * 16;
        if (Tag(file, record) != "name")
          continue;
        if (Family(file.AsSpan((int)U32(file, record + 8), (int)U32(file, record + 12)), 0) is { } name && !families.Contains(name))
          families.Add(name);
        return;
      }
    }
  }

  /// <summary>
  /// The family name of a <c>name</c> table in a Windows <paramref name="language"/>, else in English, else in the
  /// first language there is; <see langword="null"/> without any.
  /// </summary>
  internal static string? Family(ReadOnlySpan<byte> table, int language) {
    string? first = null, english = null;
    if (table.Length < 6)
      return null;

    var text = U16(table, 4);
    for (var i = 0; i < U16(table, 2) && 6 + (i + 1) * 12 <= table.Length; ++i) {
      var record = table.Slice(6 + i * 12, 12);
      if (U16(record, 6) != FamilyName || U16(record, 0) != Windows)
        continue;

      var (at, length) = (text + U16(record, 10), U16(record, 8));
      if (length == 0 || at + length > table.Length)
        continue;

      var name = Encoding.BigEndianUnicode.GetString(table.Slice(at, length));
      var spoken = U16(record, 4);
      if (spoken == language)
        return name;
      if (spoken == English)
        english = name;
      first ??= name;
    }

    return english ?? first;
  }

  /// <summary>Whether a <c>name</c> table names its family so in one of its languages.</summary>
  internal static bool Has(ReadOnlySpan<byte> table, string family) {
    for (var i = 0; table.Length >= 6 && i < U16(table, 2) && 6 + (i + 1) * 12 <= table.Length; ++i)
      if (string.Equals(Family(table, U16(table, 6 + i * 12 + 4)), family, StringComparison.OrdinalIgnoreCase))
        return true;
    return false;
  }

  private static string Tag(ReadOnlySpan<byte> data, int at) => at + 4 <= data.Length ? Encoding.Latin1.GetString(data.Slice(at, 4)) : "";

  private static ushort U16(ReadOnlySpan<byte> data, int at) => BinaryPrimitives.ReadUInt16BigEndian(data[at..]);

  private static uint U32(ReadOnlySpan<byte> data, int at) => BinaryPrimitives.ReadUInt32BigEndian(data[at..]);
}
