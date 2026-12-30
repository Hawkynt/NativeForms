namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>
/// The palette GDI+ makes of a bitmap's colours (<c>PaletteTypeOptimal</c>, #768): the colours themselves where they fit,
/// else a median cut that splits the box of the widest side times its pixels at its mean until there are enough.
/// </summary>
internal static class MedianCut {
  private const int Bits = 5;
  private const int Levels = 1 << Bits;

  /// <summary>The most pixels a cell of the histogram counts.</summary>
  private const int Limit = 0x1FFFFF;

  private struct Box {
    public byte R0, R1, G0, G1, B0, B1;
    public uint SumR, SumG, SumB, Count;
  }

  public static int[] Reduce(ReadOnlySpan<int> pixels, int colors, bool transparent) {
    var wanted = transparent ? colors - 1 : colors;
    var found = Unique(pixels, wanted) ?? Cut(pixels, wanted);
    if (transparent)
      found.Add(0);
    return [.. found];
  }

  /// <summary>The colours in the order they turn up, or <see langword="null"/> when there are more than <paramref name="most"/>.</summary>
  private static List<int>? Unique(ReadOnlySpan<int> pixels, int most) {
    var seen = new HashSet<int>();
    var result = new List<int>(most + 1);
    foreach (var pixel in pixels) {
      var color = pixel | unchecked((int)0xFF000000);
      if (!seen.Add(color))
        continue;
      if (result.Count == most)
        return null;
      result.Add(color);
    }

    return result;
  }

  private static List<int> Cut(ReadOnlySpan<int> pixels, int wanted) {
    // Every cell starts at one, so a colour the image lacks still weighs a little.
    var histogram = new int[Levels * Levels * Levels];
    Array.Fill(histogram, 1);
    foreach (var pixel in pixels) {
      ref var cell = ref histogram[Cell((pixel >> 19) & 31, (pixel >> 11) & 31, (pixel >> 3) & 31)];
      if (cell != Limit)
        ++cell;
    }

    var boxes = new Box[wanted];
    boxes[0] = new() { R1 = Levels - 1, G1 = Levels - 1, B1 = Levels - 1 };
    Shrink(histogram, ref boxes[0]);
    var count = 1;
    while (count < wanted && Split(histogram, boxes, count))
      ++count;

    // The boxes by their pixels, most first; equal ones keep their order.
    var order = new int[count];
    for (var i = 0; i < count; ++i) {
      var at = i;
      for (; at > 0 && boxes[i].Count > boxes[order[at - 1]].Count; --at)
        order[at] = order[at - 1];
      order[at] = i;
    }

    var result = new List<int>(count + 1);
    foreach (var index in order) {
      ref var box = ref boxes[index];
      result.Add(unchecked((int)0xFF000000) | (Widen(box.SumR / box.Count) << 16) | (Widen(box.SumG / box.Count) << 8) | Widen(box.SumB / box.Count));
    }

    return result;
  }

  private static int Widen(uint level) => (((int)level * 255) + ((Levels - 1) / 2)) / (Levels - 1);

  private static int Cell(int r, int g, int b) => (((b << Bits) | g) << Bits) | r;

  /// <summary>Splits the box with the widest side times pixels at the mean of that side; the upper part stays in its place.</summary>
  private static bool Split(int[] histogram, Box[] boxes, int count) {
    var best = -1;
    var side = 0;
    var most = 0u;
    for (var i = 0; i < count; ++i) {
      ref var box = ref boxes[i];
      if (box.Count == 1)
        continue;

      var r = (uint)(box.R1 - box.R0) * box.Count;
      var g = (uint)(box.G1 - box.G0) * box.Count;
      var b = (uint)(box.B1 - box.B0) * box.Count;
      var (size, which) = r >= g && r >= b ? (r, 0) : g < b ? (b, 2) : (g, 1);
      if (size <= most)
        continue;
      (most, side, best) = (size, which, i);
    }

    if (best < 0)
      return false;

    ref var upper = ref boxes[best];
    ref var lower = ref boxes[count];
    lower = upper;
    switch (side) {
      case 0:
        lower.R1 = (byte)(upper.SumR / upper.Count);
        upper.R0 = (byte)(lower.R1 + 1);
        break;
      case 1:
        lower.G1 = (byte)(upper.SumG / upper.Count);
        upper.G0 = (byte)(lower.G1 + 1);
        break;
      default:
        lower.B1 = (byte)(upper.SumB / upper.Count);
        upper.B0 = (byte)(lower.B1 + 1);
        break;
    }

    Shrink(histogram, ref upper);
    Shrink(histogram, ref lower);
    return true;
  }

  /// <summary>The box cut to the cells that count anything, with their sums.</summary>
  private static void Shrink(int[] histogram, ref Box box) {
    var result = new Box { R0 = box.R1, R1 = box.R0, G0 = box.G1, G1 = box.G0, B0 = box.B1, B1 = box.B0 };
    for (var b = box.B0; b <= box.B1; ++b)
      for (var g = box.G0; g <= box.G1; ++g)
        for (var r = box.R0; r <= box.R1; ++r) {
          var count = (uint)histogram[Cell(r, g, b)];
          if (count == 0)
            continue;

          result.Count += count;
          result.SumR += r * count;
          result.SumG += g * count;
          result.SumB += b * count;
          (result.R0, result.R1) = (Math.Min(result.R0, r), Math.Max(result.R1, r));
          (result.G0, result.G1) = (Math.Min(result.G0, g), Math.Max(result.G1, g));
          (result.B0, result.B1) = (Math.Min(result.B0, b), Math.Max(result.B1, b));
        }

    box = result;
  }
}
