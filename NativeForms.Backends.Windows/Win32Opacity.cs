namespace Hawkynt.NativeForms.Backends.Windows;

/// <summary>Whole-window opacity through the layered-window style, shared by forms and popups.</summary>
internal static class Win32Opacity {
  /// <summary>
  /// Composites <paramref name="hwnd"/> at <paramref name="opacity"/> (clamped to 0…1): below 1 the
  /// window becomes layered with a constant alpha; at 1 the layered bit is dropped again so the window
  /// renders on the fast, unlayered path.
  /// </summary>
  internal static void Apply(nint hwnd, double opacity) {
    if (hwnd == 0)
      return;

    opacity = Math.Clamp(opacity, 0d, 1d);
    var exStyle = (uint)NativeMethods.GetWindowLongPtrW(hwnd, NativeMethods.GWL_EXSTYLE);
    if (opacity < 1d) {
      NativeMethods.SetWindowLongPtrW(hwnd, NativeMethods.GWL_EXSTYLE, (nint)(exStyle | NativeMethods.WS_EX_LAYERED));
      NativeMethods.SetLayeredWindowAttributes(hwnd, 0, (byte)Math.Round(opacity * 255), NativeMethods.LWA_ALPHA);
    } else if ((exStyle & NativeMethods.WS_EX_LAYERED) != 0)
      NativeMethods.SetWindowLongPtrW(hwnd, NativeMethods.GWL_EXSTYLE, (nint)(exStyle & ~NativeMethods.WS_EX_LAYERED));
  }
}
