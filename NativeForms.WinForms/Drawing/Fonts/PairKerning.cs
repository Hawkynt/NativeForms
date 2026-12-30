namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>
/// The kerning of a font's <c>GPOS</c> table: the pair adjustments its <c>kern</c> feature lists for the Latin, Greek or
/// Cyrillic script in the default language.
/// </summary>
/// <remarks>Written after the OpenType specification 1.9.1.</remarks>
internal sealed class PairKerning {
  private const uint Latin = 0x6C61746E; // latn
  private const uint Greek = 0x6772656B; // grek
  private const uint Cyrillic = 0x6379726C; // cyrl
  private const uint Default = 0x44464C54; // DFLT
  private const uint Kern = 0x6B65726E; // kern

  private readonly byte[] _table;
  private readonly int[] _latin;
  private readonly int[] _greek;
  private readonly int[] _cyrillic;

  internal PairKerning(byte[] table) {
    _table = table;
    _latin = this.Lookups(Latin);
    _greek = this.Lookups(Greek);
    _cyrillic = this.Lookups(Cyrillic);
  }

  /// <summary>How much further the pen moves between two glyphs, the first of them for <paramref name="character"/>.</summary>
  internal int Between(int left, int right, int character) {
    var lookups = character switch {
      >= 0x0370 and <= 0x03FF or >= 0x1F00 and <= 0x1FFF => _greek,
      >= 0x0400 and <= 0x052F => _cyrillic,
      _ => _latin,
    };
    var value = 0;
    foreach (var lookup in lookups)
      value += this.Adjustment(lookup, left, right);
    return value;
  }

  private int U16(int at) => OpenTypeFace.U16(_table, at);

  private uint U32(int at) => OpenTypeFace.U32(_table, at);

  /// <summary>Where the lookups of the script's kerning begin; none when the table is damaged.</summary>
  private int[] Lookups(uint script) {
    try {
      var scripts = this.U16(4);
      int found = 0, fallback = 0;
      for (var i = 0; i < this.U16(scripts); ++i) {
        var tag = this.U32(scripts + 2 + i * 6);
        if (tag == script)
          found = scripts + this.U16(scripts + 6 + i * 6);
        else if (tag == Default)
          fallback = scripts + this.U16(scripts + 6 + i * 6);
      }

      var chosen = found != 0 ? found : fallback;
      if (chosen == 0 || this.U16(chosen) == 0)
        return [];

      var language = chosen + this.U16(chosen);
      var (features, lookups) = (this.U16(6), this.U16(8));
      var result = new List<int>();
      for (var i = 0; i < this.U16(language + 4); ++i) {
        var record = features + 2 + this.U16(language + 6 + i * 2) * 6;
        if (this.U32(record) != Kern)
          continue;

        var feature = features + this.U16(record + 4);
        for (var k = 0; k < this.U16(feature + 2); ++k)
          result.Add(lookups + this.U16(lookups + 2 + this.U16(feature + 4 + k * 2) * 2));
      }

      result.Sort();
      return [.. result];
    } catch (ArgumentException) {
      return [];
    }
  }

  /// <summary>What the first subtable that covers the pair says.</summary>
  private int Adjustment(int lookup, int left, int right) {
    for (var i = 0; i < this.U16(lookup + 4); ++i) {
      var (kind, at) = (this.U16(lookup), lookup + this.U16(lookup + 6 + i * 2));
      if (kind == 9) // the subtable lies further away
        (kind, at) = (this.U16(at + 2), at + (int)this.U32(at + 4));
      if (kind != 2 || this.Covered(at + this.U16(at + 2), left) is not (>= 0 and var index))
        continue;

      var (first, second) = (this.U16(at + 4), this.U16(at + 6));
      var record = 2 * (int.PopCount(first) + int.PopCount(second));
      if (this.U16(at) == 2) {
        var row = this.Class(at + this.U16(at + 8), left);
        var column = this.Class(at + this.U16(at + 10), right);
        return row < this.U16(at + 12) && column < this.U16(at + 14) ? this.Advance(at + 16 + (row * this.U16(at + 14) + column) * record, first) : 0;
      }

      var pairs = at + this.U16(at + 10 + index * 2);
      var (low, high) = (0, this.U16(pairs) - 1);
      while (low <= high) {
        var middle = (low + high) / 2;
        var entry = pairs + 2 + middle * (2 + record);
        var glyph = this.U16(entry);
        if (glyph == right)
          return this.Advance(entry + 2, first);
        if (glyph < right)
          low = middle + 1;
        else
          high = middle - 1;
      }
    }

    return 0;
  }

  /// <summary>The horizontal advance in a value record, which holds a number per bit of its format.</summary>
  private int Advance(int record, int format) => (format & 4) == 0 ? 0 : OpenTypeFace.I16(_table, record + 2 * int.PopCount(format & 3));

  /// <summary>The place of a glyph in a coverage table, or -1.</summary>
  private int Covered(int coverage, int glyph) {
    var ranges = this.U16(coverage) == 2;
    var (low, high) = (0, this.U16(coverage + 2) - 1);
    while (low <= high) {
      var middle = (low + high) / 2;
      var entry = coverage + 4 + middle * (ranges ? 6 : 2);
      var from = this.U16(entry);
      if (glyph < from)
        high = middle - 1;
      else if (glyph > (ranges ? this.U16(entry + 2) : from))
        low = middle + 1;
      else
        return ranges ? this.U16(entry + 4) + glyph - from : middle;
    }

    return -1;
  }

  /// <summary>The class of a glyph; 0 for one the table does not list.</summary>
  private int Class(int classes, int glyph) {
    if (this.U16(classes) == 1) {
      var index = glyph - this.U16(classes + 2);
      return index >= 0 && index < this.U16(classes + 4) ? this.U16(classes + 6 + index * 2) : 0;
    }

    var (low, high) = (0, this.U16(classes + 2) - 1);
    while (low <= high) {
      var middle = (low + high) / 2;
      var entry = classes + 4 + middle * 6;
      if (glyph < this.U16(entry))
        high = middle - 1;
      else if (glyph > this.U16(entry + 2))
        low = middle + 1;
      else
        return this.U16(entry + 4);
    }

    return 0;
  }
}
