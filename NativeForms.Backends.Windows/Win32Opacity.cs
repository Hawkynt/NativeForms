namespace Hawkynt.NativeForms.Backends.Windows;

/// <summary>Whole-window opacity through the layered-window style, shared by forms and popups.</summary>
internal static class Win32Opacity {
  /// <summary>
  /// Composites <paramref name="hwnd"/> at <paramref name="opacity"/> (clamped to 0…1): below 1 the
  /// window becomes layered with a constant alpha; at 1 the layered bit is dropped again so the window
  /// renders on the fast, unlayered path.
  /// </summary>
  internal static void Apply(nint hwnd, double opacity) => Apply(hwnd, opacity, System.Drawing.Color.Empty);

  /// <summary>
  /// Composites <paramref name="hwnd"/> at <paramref name="opacity"/> and keys <paramref name="transparencyKey"/>
  /// out of it (a form's <c>TransparencyKey</c>): pixels of exactly that colour are transparent and let clicks
  /// through. Either one makes the window layered; with neither it goes back to the unlayered path.
  /// </summary>
  internal static void Apply(nint hwnd, double opacity, System.Drawing.Color transparencyKey) {
    if (hwnd == 0)
      return;

    opacity = Math.Clamp(opacity, 0d, 1d);
    var keyed = !transparencyKey.IsEmpty;
    var exStyle = (uint)NativeMethods.GetWindowLongPtrW(hwnd, NativeMethods.GWL_EXSTYLE);
    if (opacity < 1d || keyed) {
      NativeMethods.SetWindowLongPtrW(hwnd, NativeMethods.GWL_EXSTYLE, (nint)(exStyle | NativeMethods.WS_EX_LAYERED));
      var flags = (opacity < 1d ? NativeMethods.LWA_ALPHA : 0) | (keyed ? NativeMethods.LWA_COLORKEY : 0);
      var key = keyed ? (uint)(transparencyKey.R | (transparencyKey.G << 8) | (transparencyKey.B << 16)) : 0;
      NativeMethods.SetLayeredWindowAttributes(hwnd, key, (byte)Math.Round(opacity * 255), flags);
    } else if ((exStyle & NativeMethods.WS_EX_LAYERED) != 0)
      NativeMethods.SetWindowLongPtrW(hwnd, NativeMethods.GWL_EXSTYLE, (nint)(exStyle & ~NativeMethods.WS_EX_LAYERED));
  }
}
