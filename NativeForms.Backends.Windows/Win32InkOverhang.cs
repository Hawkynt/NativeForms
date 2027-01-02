namespace Hawkynt.NativeForms.Backends.Windows;

/// <summary>
/// How far a glyph's painted ink reaches past its advance, read once per (font, character) by
/// painting the glyph alone and cached for the process — the part of a line's last character that
/// <c>GetTextExtentPoint32</c> leaves out (#427). UI-thread only, like all GDI access in this backend.
/// </summary>
/// <remarks>
/// <para>
/// A text extent is the sum of the advances: where the next character would start. The ink of a
/// <c>v</c>, an <c>r</c> or any italic ends at that point or past it, and ClearType's filter tints a
/// further column, so a 139 px measurement painted 140 px at 150 %. The glyph's ABC widths do not
/// settle it: they describe the outline's black box, which ClearType sometimes paints a column past
/// (<c>v</c>) and sometimes leaves a column of unpainted (the thin tip of a <c>/</c>), so any
/// formula over them is a pixel short or a pixel too wide somewhere.
/// </para>
/// <para>
/// The painted ink is exact, and it is what a line ends in: GDI puts every glyph on a whole-pixel
/// pen position and does not kern, so the last glyph of a line paints the same pixels as the glyph
/// alone, shifted. One small DIB per new (font, character) pair, read once; text measured again and
/// again (layout, trimming searches) ends in a handful of distinct characters, so the cache stays
/// small, and it is dropped whole past <see cref="_Limit"/> entries rather than grown.
/// </para>
/// </remarks>
internal static unsafe class Win32InkOverhang {
  private const int _Limit = 1024;
  private const uint _White = 0x00FFFFFF;

  private static readonly Dictionary<(nint Font, int CodePoint), byte> _overhangs = new();

  /// <summary>
  /// The columns of ink the line's last character, ending <paramref name="text"/> at
  /// <paramref name="end"/>, paints past its advance in <paramref name="hFont"/>; 0 for none.
  /// </summary>
  internal static int Of(nint hFont, string text, int end) {
    if (end <= 0)
      return 0;

    var length = end >= 2 && char.IsLowSurrogate(text[end - 1]) && char.IsHighSurrogate(text[end - 2]) ? 2 : 1;
    var start = end - length;
    var codePoint = length == 2 ? char.ConvertToUtf32(text[start], text[start + 1]) : text[start];
    if (char.IsWhiteSpace(text, start))
      return 0;

    if (_overhangs.TryGetValue((hFont, codePoint), out var known))
      return known;

    int overhang;
    fixed (char* glyph = text)
      overhang = Paint(hFont, glyph + start, length);

    if (_overhangs.Count >= _Limit)
      _overhangs.Clear();

    _overhangs[(hFont, codePoint)] = (byte)overhang;
    return overhang;
  }

  /// <summary>Paints the glyph black on white and returns how many columns of ink lie past its advance.</summary>
  private static int Paint(nint hFont, char* glyph, int length) {
    var dc = NativeMethods.CreateCompatibleDC(0);
    if (dc == 0)
      return 0;

    var oldFont = NativeMethods.SelectObject(dc, hFont);
    nint bitmap = 0, oldBitmap = 0;
    try {
      if (!NativeMethods.GetTextExtentPoint32W(dc, glyph, length, out var size) || size.cy <= 0)
        return 0;

      // A margin of a full line height either side holds any italic's slant.
      var pad = size.cy;
      var width = size.cx + (2 * pad);
      var height = size.cy;
      var info = new NativeMethods.BITMAPINFO {
        bmiHeader = new NativeMethods.BITMAPINFOHEADER {
          biSize = 40,
          biWidth = width,
          biHeight = -height,
          biPlanes = 1,
          biBitCount = 32,
          biCompression = NativeMethods.BI_RGB,
        },
      };
      bitmap = NativeMethods.CreateDIBSection(dc, in info, NativeMethods.DIB_RGB_COLORS, out var bits, 0, 0);
      if (bitmap == 0 || bits == 0)
        return 0;

      oldBitmap = NativeMethods.SelectObject(dc, bitmap);
      var pixels = (uint*)bits;
      new Span<uint>(pixels, width * height).Fill(_White);

      NativeMethods.SetBkMode(dc, NativeMethods.TRANSPARENT);
      NativeMethods.SetTextColor(dc, 0);
      NativeMethods.ExtTextOutW(dc, pad, 0, 0, 0, glyph, (uint)length, 0);
      NativeMethods.GdiFlush();

      // The rightmost column holding any ink, scanning only the columns past the advance.
      var advance = pad + size.cx;
      for (var x = width - 1; x >= advance; --x)
        for (var y = 0; y < height; ++y)
          if ((pixels[(y * width) + x] & _White) != _White)
            return x + 1 - advance;

      return 0;
    } finally {
      if (oldBitmap != 0)
        NativeMethods.SelectObject(dc, oldBitmap);
      if (bitmap != 0)
        NativeMethods.DeleteObject(bitmap);

      NativeMethods.SelectObject(dc, oldFont);
      NativeMethods.DeleteDC(dc);
    }
  }
}
