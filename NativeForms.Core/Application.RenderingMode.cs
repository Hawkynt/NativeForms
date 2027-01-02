using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

public static partial class Application {
  private static RenderingMode _renderingMode;
  private static bool _autoRenderingMode;
  private static IPlatformBackend? _autoSource;

  /// <summary>
  /// How much decorative work painting does: <see cref="NativeForms.RenderingMode.Full"/> (the default) or
  /// <see cref="NativeForms.RenderingMode.Lite"/> for weak or remote targets. Every owner-drawn control
  /// follows it, and a change repaints them at once. Assigning a mode turns
  /// <see cref="AutoRenderingMode"/> off.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is not a defined mode.</exception>
  public static RenderingMode RenderingMode {
    get => _renderingMode;
    set {
      if (!Enum.IsDefined(value))
        throw new ArgumentOutOfRangeException(nameof(value), value, null);

      _autoRenderingMode = false;
      SetRenderingMode(value);
    }
  }

  /// <summary>
  /// Whether the toolkit picks <see cref="RenderingMode"/> itself: <see cref="NativeForms.RenderingMode.Lite"/>
  /// while one of the <see cref="LiteModeTriggers"/> holds, re-checked when the loop starts and when the
  /// desktop announces a settings change. Off by default.
  /// </summary>
  public static bool AutoRenderingMode {
    get => _autoRenderingMode;
    set {
      _autoRenderingMode = value;
      if (value && Current is { } backend)
        ApplyAutoRenderingMode(backend);
    }
  }

  /// <summary>What makes <see cref="AutoRenderingMode"/> choose Lite: a remote session and a desktop that
  /// asks for reduced motion, by default.</summary>
  public static LiteModeTriggers LiteModeTriggers { get; set; } = LiteModeTriggers.RemoteSession | LiteModeTriggers.ReducedMotion;

  /// <summary>Raised after <see cref="RenderingMode"/> changes, by assignment or automatically.</summary>
  public static event EventHandler? RenderingModeChanged;

  /// <summary>Whether painting runs in <see cref="NativeForms.RenderingMode.Lite"/>.</summary>
  internal static bool IsLite => _renderingMode == RenderingMode.Lite;

  /// <summary>Whether a control may animate on <paramref name="backend"/>: not in Lite mode, and not where the
  /// desktop asks for reduced motion.</summary>
  internal static bool AnimationsAllowed(IPlatformBackend? backend) => !IsLite && (backend?.ClientAreaAnimation ?? true);

  /// <summary>The mode <see cref="AutoRenderingMode"/> would choose on <paramref name="backend"/>.</summary>
  internal static RenderingMode RecommendedRenderingMode(IPlatformBackend backend) {
    var triggers = LiteModeTriggers;
    if ((triggers & LiteModeTriggers.RemoteSession) != 0 && backend.IsRemoteSession == true)
      return RenderingMode.Lite;

    if ((triggers & LiteModeTriggers.ReducedMotion) != 0 && backend.ClientAreaAnimation == false)
      return RenderingMode.Lite;

    return RenderingMode.Full;
  }

  private static void ApplyAutoRenderingMode(IPlatformBackend backend, bool tellBackend = true)
      => SetRenderingMode(RecommendedRenderingMode(backend), tellBackend);

  /// <summary>Called as the loop starts: picks the automatic mode, tells the backend, and keeps watching
  /// the desktop's settings for the automatic mode.</summary>
  private static void AttachRenderingMode(IPlatformBackend backend) {
    // The backend hears the mode exactly once here, whether or not the automatic choice changed it.
    if (_autoRenderingMode)
      ApplyAutoRenderingMode(backend, tellBackend: false);

    backend.SetLiteRendering(IsLite);
    if (_autoSource is not null)
      _autoSource.ThemeChanged -= OnDesktopSettingsChanged;

    _autoSource = backend;
    backend.ThemeChanged += OnDesktopSettingsChanged;
  }

  private static void DetachRenderingMode(IPlatformBackend backend) {
    backend.ThemeChanged -= OnDesktopSettingsChanged;
    if (ReferenceEquals(_autoSource, backend))
      _autoSource = null;
  }

  private static void OnDesktopSettingsChanged(object? sender, EventArgs e) {
    if (_autoRenderingMode && sender is IPlatformBackend backend)
      ApplyAutoRenderingMode(backend);
  }

  private static void SetRenderingMode(RenderingMode value, bool tellBackend = true) {
    if (_renderingMode == value)
      return;

    _renderingMode = value;
    var lite = value == RenderingMode.Lite;
    AnimationClock.Instance.Suspended = lite;
    if (tellBackend)
      Current?.SetLiteRendering(lite);
    RenderingModeChanged?.Invoke(null, EventArgs.Empty);
  }
}
