namespace Hawkynt.NativeForms.Tests;

/// <summary>Finds the horizontal lines of a picture: an underline, a strikeout, a border.</summary>
internal static class TextLineInk {
  private static bool IsDark(int pixel) => ((pixel >> 16) & 0xFF) + ((pixel >> 8) & 0xFF) + (pixel & 0xFF) < 3 * 170;

  /// <summary>Whether the picture has more dark pixels than a caret or a stray corner makes.</summary>
  public static bool HasInk(ReadOnlySpan<int> pixels) {
    var dark = 0;
    foreach (var pixel in pixels)
      if (IsDark(pixel))
        ++dark;
    return dark > 60;
  }

  /// <summary>How many lines are in the picture: rows next to each other with a dark run of at least <paramref name="length"/> pixels are one.</summary>
  public static int Count(ReadOnlySpan<int> pixels, int width, int length) {
    var lines = 0;
    var inside = false;
    for (var row = 0; row < pixels.Length; row += width) {
      var run = 0;
      var longest = 0;
      foreach (var pixel in pixels.Slice(row, width)) {
        run = IsDark(pixel) ? run + 1 : 0;
        longest = Math.Max(longest, run);
      }

      var line = longest >= length;
      if (line && !inside)
        ++lines;
      inside = line;
    }

    return lines;
  }
}
