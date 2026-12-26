using System.Drawing;
using Hawkynt.NativeForms.Backends;

namespace Hawkynt.NativeForms.Drawing;

/// <summary>
/// The platform's standard icons, as <c>System.Drawing.SystemIcons</c> offers them: each is the platform's own
/// picture — Win32 <c>LoadIcon</c>, the GTK icon theme, the Cocoa system images — at the system icon size
/// (32 pixels square). A backend without one gets a themed glyph drawn in the same colours as the owner-drawn
/// message box. The images are shared: one per icon and backend, so do not dispose them.
/// </summary>
public static class SystemIcons {
  /// <summary>The side of a system icon, in pixels: the Win32 <c>SM_CXICON</c> default.</summary>
  public const int Size = 32;

  private static readonly (IPlatformBackend Backend, IImage Image)?[] _cache = new (IPlatformBackend, IImage)?[7];

  /// <summary>The default application icon.</summary>
  public static IImage Application => Get(SystemIcon.Application);

  /// <summary>The information icon; the older name of <see cref="Information"/>.</summary>
  public static IImage Asterisk => Get(SystemIcon.Information);

  /// <summary>The error icon.</summary>
  public static IImage Error => Get(SystemIcon.Error);

  /// <summary>The warning icon; the older name of <see cref="Warning"/>.</summary>
  public static IImage Exclamation => Get(SystemIcon.Warning);

  /// <summary>The error icon; the older name of <see cref="Error"/>.</summary>
  public static IImage Hand => Get(SystemIcon.Error);

  /// <summary>The information icon.</summary>
  public static IImage Information => Get(SystemIcon.Information);

  /// <summary>The question icon.</summary>
  public static IImage Question => Get(SystemIcon.Question);

  /// <summary>The warning icon.</summary>
  public static IImage Warning => Get(SystemIcon.Warning);

  /// <summary>The operating system's logo (on GTK the desktop's own, on Cocoa the computer).</summary>
  public static IImage WinLogo => Get(SystemIcon.WinLogo);

  /// <summary>The administrator shield.</summary>
  public static IImage Shield => Get(SystemIcon.Shield);

  /// <summary>The icon <paramref name="icon"/> on <paramref name="backend"/>, loaded once and kept.</summary>
  internal static IImage Get(SystemIcon icon, IPlatformBackend backend) {
    var slot = (int)icon;
    if (_cache[slot] is { } cached && ReferenceEquals(cached.Backend, backend))
      return cached.Image;

    var image = backend.GetSystemIcon(icon, Size) ?? Glyph(icon, backend);
    _cache[slot] = (backend, image);
    return image;
  }

  private static IImage Get(SystemIcon icon)
    => Get(icon, Hawkynt.NativeForms.Application.Current ?? BackendRegistry.TryResolve()
      ?? throw new InvalidOperationException("SystemIcons needs a backend: register one or call it inside Application.Run."));

  /// <summary>
  /// The glyph standing in for a missing platform icon: drawn once over black and once over white, so the
  /// difference of the two gives every pixel its coverage and the picture keeps its transparent edge.
  /// </summary>
  private static IImage Glyph(SystemIcon icon, IPlatformBackend backend) {
    var onBlack = new int[Size * Size];
    var onWhite = new int[Size * Size];
    try {
      using (var surface = backend.CreateBitmapSurface(Size, Size, Color.Black)) {
        Paint(surface.Graphics, icon, backend.Theme.DefaultFont);
        surface.CopyPixels(onBlack);
      }

      using (var surface = backend.CreateBitmapSurface(Size, Size, Color.White)) {
        Paint(surface.Graphics, icon, backend.Theme.DefaultFont);
        surface.CopyPixels(onWhite);
      }
    } catch (NotSupportedException) {
      return backend.CreateImage(Size, Size, new int[Size * Size]);
    }

    var argb = new int[Size * Size];
    for (var i = 0; i < argb.Length; ++i)
      argb[i] = Matte(onBlack[i], onWhite[i]);
    return backend.CreateImage(Size, Size, argb);
  }

  /// <summary>The straight-alpha pixel that shows as <paramref name="onBlack"/> over black and <paramref name="onWhite"/> over white.</summary>
  internal static int Matte(int onBlack, int onWhite) {
    var alpha = 255 - (((onWhite >> 8) & 0xFF) - ((onBlack >> 8) & 0xFF));
    if (alpha <= 0)
      return 0;
    alpha = Math.Min(alpha, 255);
    static int Channel(int value, int shift, int alpha) => Math.Min(255, (((value >> shift) & 0xFF) * 255 + alpha / 2) / alpha);
    return (alpha << 24) | (Channel(onBlack, 16, alpha) << 16) | (Channel(onBlack, 8, alpha) << 8) | Channel(onBlack, 0, alpha);
  }

  private static void Paint(IGraphics g, SystemIcon icon, Font font) {
    var bounds = new Rectangle(1, 1, Size - 2, Size - 2);
    switch (icon) {
      case SystemIcon.Application:
        g.FillRectangle(Color.White, new(2, 5, Size - 4, Size - 9));
        g.FillRectangle(Color.FromArgb(0xFF, 0x2A, 0x7A, 0xD4), new(2, 5, Size - 4, 6));
        g.DrawRectangle(Color.FromArgb(0xFF, 0x40, 0x40, 0x40), new(2, 5, Size - 4, Size - 9));
        return;
      case SystemIcon.WinLogo: {
        var half = (Size - 6) / 2;
        g.FillRectangle(Color.FromArgb(0xFF, 0xF2, 0x50, 0x22), new(2, 2, half, half));
        g.FillRectangle(Color.FromArgb(0xFF, 0x7F, 0xBA, 0x00), new(4 + half, 2, half, half));
        g.FillRectangle(Color.FromArgb(0xFF, 0x00, 0xA4, 0xEF), new(2, 4 + half, half, half));
        g.FillRectangle(Color.FromArgb(0xFF, 0xFF, 0xB9, 0x00), new(4 + half, 4 + half, half, half));
        return;
      }
    }

    var (fill, symbol) = icon switch {
      SystemIcon.Error => (Color.FromArgb(0xFF, 0xD1, 0x34, 0x38), "×"),
      SystemIcon.Warning => (Color.FromArgb(0xFF, 0xE8, 0xA0, 0x0B), "!"),
      SystemIcon.Question => (Color.FromArgb(0xFF, 0x2A, 0x7A, 0xD4), "?"),
      SystemIcon.Shield => (Color.FromArgb(0xFF, 0x2A, 0x7A, 0xD4), "✓"),
      _ => (Color.FromArgb(0xFF, 0x2A, 0x7A, 0xD4), "i"),
    };
    g.FillEllipse(fill, bounds);
    g.DrawText(symbol, new Font(font.Family, font.SizeInPoints * 1.5f, FontStyle.Bold), Color.White, bounds, ContentAlignment.MiddleCenter);
  }
}
