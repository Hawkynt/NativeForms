using System.Drawing;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends.Gtk;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The <see cref="CodeTextBox"/> completion glyphs painted through Cairo onto an in-memory image surface
/// (#51): every kind leaves ink inside its cell and none outside it, at 96 dpi and at twice that, where
/// the headless recorder only sees the calls and not what anti-aliased Cairo makes of them.
/// </summary>
[TestFixture]
public sealed partial class GtkCompletionGlyphTests {
  private const string Cairo = "libcairo.so.2";
  private const int _ArgB32 = 0;
  private const int _Size = 48;

  [LibraryImport(Cairo)] private static partial nint cairo_create(nint surface);
  [LibraryImport(Cairo)] private static partial void cairo_destroy(nint cr);
  [LibraryImport(Cairo)] private static partial void cairo_surface_flush(nint surface);

  private static IEnumerable<TestCaseData> Cases() {
    foreach (var kind in Enum.GetValues<CodeCompletionKind>()) {
      yield return new TestCaseData(kind, 16).SetName($"{kind} glyph stays in a 16 px cell");
      yield return new TestCaseData(kind, 32).SetName($"{kind} glyph stays in a 32 px cell");
    }
  }

  [TestCaseSource(nameof(Cases))]
  public void A_glyph_inks_its_cell_and_nothing_outside(CodeCompletionKind kind, int cellSize) {
    if (!OperatingSystem.IsLinux() || !NativeLibrary.TryLoad(Cairo, out _))
      Assert.Ignore("Paints through Cairo.");

    var stride = NativeMethods.cairo_format_stride_for_width(_ArgB32, _Size);
    var pixels = Marshal.AllocHGlobal(stride * _Size);
    var surface = NativeMethods.cairo_image_surface_create_for_data(pixels, _ArgB32, _Size, _Size, stride);
    var cr = cairo_create(surface);
    try {
      var graphics = new GtkGraphics(cr);
      graphics.FillRectangle(Color.White, new Rectangle(0, 0, _Size, _Size));
      var cell = new Rectangle(8, 8, cellSize, cellSize);

      CompletionGlyphs.Paint(graphics, DefaultTheme.Instance, kind, cell, selected: false);
      cairo_surface_flush(surface);

      var inside = 0;
      var outside = 0;
      for (var y = 0; y < _Size; ++y)
        for (var x = 0; x < _Size; ++x) {
          var argb = Marshal.ReadInt32(pixels, (y * stride) + (x * 4)) & 0xFFFFFF;
          if (argb == 0xFFFFFF)
            continue;

          if (cell.Contains(x, y))
            ++inside;
          else
            ++outside;
        }

      Assert.Multiple(() => {
        Assert.That(inside, Is.GreaterThan(cellSize / 2), "the glyph leaves visible ink");
        Assert.That(outside, Is.Zero, "no ink spills out of the cell");
      });
    } finally {
      cairo_destroy(cr);
      NativeMethods.cairo_surface_destroy(surface);
      Marshal.FreeHGlobal(pixels);
    }
  }
}
