using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.WinForms.Drawing;

namespace Hawkynt.NativeForms.WinForms;

/// <summary>GDI+'s <c>SystemIcons.GetStockIcon</c> on the toolkit's <see cref="SystemIcons"/> (#768).</summary>
public static class StockIconCompat {
  /// <summary>The side of a small icon, in pixels: the Win32 <c>SM_CXSMICON</c> default.</summary>
  private const int SmallSize = 16;

  extension(SystemIcons) {
    /// <summary>
    /// The stock icon, as GDI+'s <c>SystemIcons.GetStockIcon</c>: the platform's own icon where <see cref="SystemIcons"/>
    /// has one for it, the application icon otherwise; 16 pixels with <see cref="StockIconOptions.SmallIcon"/>, else 32.
    /// A new image each call, which the caller disposes.
    /// </summary>
    /// <exception cref="PlatformNotSupportedException">No backend is registered.</exception>
    public static IImage GetStockIcon(StockIconId stockIcon, StockIconOptions options = StockIconOptions.Default)
      => Load(stockIcon, (options & StockIconOptions.SmallIcon) != 0 ? SmallSize : SystemIcons.Size);

    /// <summary>The stock icon at <paramref name="size"/> pixels square, as GDI+'s <c>SystemIcons.GetStockIcon(id, size)</c>.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="size"/> is zero or negative.</exception>
    /// <exception cref="PlatformNotSupportedException">No backend is registered.</exception>
    public static IImage GetStockIcon(StockIconId stockIcon, int size) {
      ArgumentOutOfRangeException.ThrowIfNegativeOrZero(size);
      return Load(stockIcon, size);
    }
  }

  /// <summary>The <see cref="SystemIcon"/> a stock icon stands for.</summary>
  internal static SystemIcon IconOf(StockIconId stockIcon) => stockIcon switch {
    StockIconId.Shield => SystemIcon.Shield,
    StockIconId.Warning => SystemIcon.Warning,
    StockIconId.Info => SystemIcon.Information,
    StockIconId.Error => SystemIcon.Error,
    StockIconId.Help => SystemIcon.Question,
    StockIconId.DesktopPC or StockIconId.MobilePC => SystemIcon.WinLogo,
    _ => SystemIcon.Application,
  };

  private static IImage Load(StockIconId stockIcon, int size) {
    var icon = IconOf(stockIcon);
    var backend = BackendRegistry.Resolve();
    if (backend.GetSystemIcon(icon, size) is { } native)
      return native;

    // No platform icon at that size: a copy of the shared one (the glyph where the platform has none), scaled.
    var shared = icon switch {
      SystemIcon.Shield => SystemIcons.Shield,
      SystemIcon.Warning => SystemIcons.Warning,
      SystemIcon.Information => SystemIcons.Information,
      SystemIcon.Error => SystemIcons.Error,
      SystemIcon.Question => SystemIcons.Question,
      SystemIcon.WinLogo => SystemIcons.WinLogo,
      _ => SystemIcons.Application,
    };
    var pixels = new int[shared.Width * shared.Height];
    if (!shared.TryCopyPixels(pixels))
      return shared;

    return backend.CreateImage(size, size, size == shared.Width && size == shared.Height ? pixels : Icons.Scale(pixels, shared.Width, shared.Height, size, size));
  }
}
