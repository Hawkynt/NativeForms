using Hawkynt.NativeForms.Backends;

namespace Hawkynt.NativeForms;

/// <summary>Desktop-wide user preferences an application may want to honour.</summary>
public static partial class SystemInformation {
  /// <summary>
  /// Whether the user lets applications animate their content: <see langword="false"/> when a
  /// reduced-motion preference is set — Windows' "Show animations in Windows"
  /// (<c>SPI_GETCLIENTAREAANIMATION</c>), GTK's <c>gtk-enable-animations</c>, macOS' "Reduce motion".
  /// Skip fades, slides and smooth scrolling when it is off and show the end state at once.
  /// </summary>
  /// <remarks>
  /// Read on every access, so a change in the system settings applies to the next animation. When the
  /// platform cannot tell, or no backend is registered yet, animation is allowed.
  /// </remarks>
  public static bool ClientAreaAnimation {
    get {
      var backend = Application.Current;
      if (backend is null && BackendRegistry.TryResolve() is { } registered)
        backend = registered;

      return backend?.ClientAreaAnimation ?? true;
    }
  }
}
