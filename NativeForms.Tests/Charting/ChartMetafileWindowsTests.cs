using System.Drawing;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Charting;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Tests.Charting;

/// <summary>Windows itself reads the metafiles of charts: GDI plays their records, and GDI+ draws them as a picture (#1098).</summary>
[TestFixture]
[Platform("Win")]
internal sealed partial class ChartMetafileWindowsTests {
  internal const int Width = 200, Height = 100;

  /// <summary>What <see cref="Picture"/> draws, as places and the colours there.</summary>
  internal static readonly (string What, Point At, Color Expected)[] Places = [
    ("background", new(2, 2), Color.White),
    ("rectangle", new(20, 20), Color.FromArgb(10, 120, 220)),
    ("last pixel of the rectangle", new(39, 39), Color.FromArgb(10, 120, 220)),
    ("beside the rectangle", new(41, 41), Color.White),
    ("translucent ellipse", new(70, 30), Color.FromArgb(255, 127, 127)),
    ("corner beside the ellipse", new(51, 11), Color.White),
    ("hole of a path", new(110, 30), Color.White),
    ("frame of a path", new(93, 30), Color.FromArgb(0, 128, 0)),
    ("within the clip", new(135, 30), Color.Black),
    ("outside the clip", new(145, 30), Color.White),
    ("thick line", new(60, 70), Color.FromArgb(255, 0, 255)),
    ("beside the line", new(60, 78), Color.White),
    ("left half of the image", new(125, 75), Color.FromArgb(255, 0, 0)),
    ("clear half of the image", new(145, 75), Color.White),
    ("translucent rectangle", new(175, 75), Color.FromArgb(127, 127, 255)),
    ("translucent line over black", new(180, 50), Color.FromArgb(128, 128, 128)),
    ("beside the translucent line", new(180, 44), Color.Black),
  ];

  internal static byte[] Picture() {
    var g = new MetafileGraphics(new(Width, Height), Color.White, static (text, _) => new(text.Length * 7, 16));
    g.FillRectangle(Color.White, new(0, 0, Width, Height));
    g.FillRectangle(Color.FromArgb(10, 120, 220), new(10, 10, 30, 30));
    g.FillEllipse(Color.FromArgb(128, 255, 0, 0), new(50, 10, 40, 40));
    g.DrawRectangle(Color.FromArgb(0, 128, 0), new(90, 10, 40, 40), 6);
    g.PushClip([new(130, 10), new(140, 10), new(140, 50), new(130, 50)], [4]);
    g.FillRectangle(Color.Black, new(130, 10, 30, 40));
    g.PopClip();
    g.DrawLine(Color.FromArgb(255, 0, 255), 20, 70, 100, 70, 8);
    g.DrawImage(new Pixels(), new(120, 60, 30, 30));
    g.FillRectangle(Color.FromArgb(128, 0, 0, 255), new(160, 60, 30, 30));
    g.FillRectangle(Color.Black, new(160, 40, 30, 18));
    g.DrawLine(Color.FromArgb(128, 255, 255, 255), 165, 50, 185, 50, 4);
    g.DrawText("Units", new Font("Arial", 9), Color.Black, new(150, 10, 45, 16));
    return g.ToArray();
  }

  private sealed partial class Pixels : IImage {
    public int Width => 2;
    public int Height => 1;

    public bool TryCopyPixels(Span<int> argb) {
      (argb[0], argb[1]) = (unchecked((int)0xFFFF0000), 0);
      return true;
    }

    public void Dispose() { }
  }

  [Test]
  public void Given_AMetafile_When_GdiPlaysIt_Then_EverythingLiesInItsPlace() => Check(PlayedByGdi(Picture()));

  [Test]
  public void Given_AMetafile_When_GdiPlusDrawsIt_Then_EverythingLiesInItsPlace() => Check(DrawnByGdiPlus(Picture()));

  private static void Check(int[] pixels) => Assert.Multiple(() => {
    foreach (var problem in Problems(pixels))
      Assert.Fail(problem);
  });

  /// <summary>The places whose colour is another than expected, beyond the rounding of a blend, and a text that left nothing.</summary>
  internal static List<string> Problems(int[] pixels) {
    var problems = new List<string>();
    foreach (var (what, at, expected) in Places) {
      var found = Color.FromArgb(pixels[at.Y * Width + at.X] | unchecked((int)0xFF000000));
      if (Math.Abs(found.R - expected.R) > 3 || Math.Abs(found.G - expected.G) > 3 || Math.Abs(found.B - expected.B) > 3)
        problems.Add($"{what} at {at.X},{at.Y}: {found} instead of {expected}");
    }

    var dark = 0;
    for (var y = 10; y < 26; ++y)
      for (var x = 150; x < 195; ++x)
        dark += (pixels[y * Width + x] & 255) < 128 ? 1 : 0;
    if (dark < 20)
      problems.Add($"the text left {dark} dark pixels");
    return problems;
  }

  internal static unsafe int[] PlayedByGdi(byte[] file) {
    var metafile = Open(file);
    var context = CreateCompatibleDC(0);
    int[] header = [40, Width, -Height, 1 | 32 << 16, 0, 0, 0, 0, 0, 0];
    var bitmap = CreateDIBSection(context, header, 0, out var bits, 0, 0);
    var before = SelectObject(context, bitmap);
    try {
      int[] all = [0, 0, Width, Height];
      if (!PlayEnhMetaFile(context, metafile, all))
        throw new InvalidOperationException("GDI does not play the metafile.");

      GdiFlush();
      return new Span<int>((void*)bits, Width * Height).ToArray();
    } finally {
      SelectObject(context, before);
      DeleteObject(bitmap);
      DeleteDC(context);
      DeleteEnhMetaFile(metafile);
    }
  }

  internal static unsafe int[] DrawnByGdiPlus(byte[] file) {
    var pixels = new int[Width * Height];
    int[] startup = [1, 0, 0, 0, 0, 0];
    Ok(GdiplusStartup(out var token, startup, 0));
    try {
      Ok(GdipCreateMetafileFromEmf(Open(file), 1, out var metafile));
      fixed (int* scan = pixels) {
        Ok(GdipCreateBitmapFromScan0(Width, Height, Width * 4, 0x26200A, (nint)scan, out var bitmap));
        Ok(GdipGetImageGraphicsContext(bitmap, out var graphics));
        Ok(GdipDrawImageRectI(graphics, metafile, 0, 0, Width, Height));
        GdipDeleteGraphics(graphics);
        GdipDisposeImage(bitmap);
      }

      GdipDisposeImage(metafile);
    } finally {
      GdiplusShutdown(token);
    }

    return pixels;

    static void Ok(int status) {
      if (status != 0)
        throw new InvalidOperationException($"GDI+ answers {status}.");
    }
  }

  private static nint Open(byte[] file)
    => SetEnhMetaFileBits(file.Length, file) is not 0 and var handle ? handle : throw new InvalidOperationException("Windows takes the file for no metafile.");

  [LibraryImport("gdi32.dll")]
  private static partial nint SetEnhMetaFileBits(int size, byte[] data);

  [LibraryImport("gdi32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  private static partial bool PlayEnhMetaFile(nint context, nint metafile, int[] bounds);

  [LibraryImport("gdi32.dll")]
  private static partial int DeleteEnhMetaFile(nint metafile);

  [LibraryImport("gdi32.dll")]
  private static partial nint CreateCompatibleDC(nint context);

  [LibraryImport("gdi32.dll")]
  private static partial nint CreateDIBSection(nint context, int[] info, uint usage, out nint bits, nint section, uint offset);

  [LibraryImport("gdi32.dll")]
  private static partial nint SelectObject(nint context, nint item);

  [LibraryImport("gdi32.dll")]
  private static partial int DeleteObject(nint item);

  [LibraryImport("gdi32.dll")]
  private static partial int DeleteDC(nint context);

  [LibraryImport("gdi32.dll")]
  private static partial int GdiFlush();

  [LibraryImport("gdiplus.dll")]
  private static partial int GdiplusStartup(out nint token, int[] input, nint output);

  [LibraryImport("gdiplus.dll")]
  private static partial void GdiplusShutdown(nint token);

  [LibraryImport("gdiplus.dll")]
  private static partial int GdipCreateMetafileFromEmf(nint metafile, int owns, out nint image);

  [LibraryImport("gdiplus.dll")]
  private static partial int GdipCreateBitmapFromScan0(int width, int height, int stride, int format, nint scan, out nint bitmap);

  [LibraryImport("gdiplus.dll")]
  private static partial int GdipGetImageGraphicsContext(nint image, out nint graphics);

  [LibraryImport("gdiplus.dll")]
  private static partial int GdipDrawImageRectI(nint graphics, nint image, int x, int y, int width, int height);

  [LibraryImport("gdiplus.dll")]
  private static partial int GdipDeleteGraphics(nint graphics);

  [LibraryImport("gdiplus.dll")]
  private static partial int GdipDisposeImage(nint image);
}
