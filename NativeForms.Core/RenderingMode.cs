namespace Hawkynt.NativeForms;

/// <summary>How much decorative work the toolkit does when it paints; see <see cref="Application.RenderingMode"/>.</summary>
public enum RenderingMode {
  /// <summary>Everything: anti-aliasing, gradients, shadows, animations, the usual caches and buffering.</summary>
  Full,

  /// <summary>
  /// For thin clients, embedded boards and remote desktops: no animations (animated images hold their
  /// first frame, fades and slides jump to the end), no decorative anti-aliasing, flat fills instead of
  /// gradients, no shadows, smaller bitmap caches, and no off-screen buffer where the backend would add
  /// one of its own.
  /// </summary>
  Lite,
}

/// <summary>What makes <see cref="Application.AutoRenderingMode"/> choose <see cref="RenderingMode.Lite"/>.</summary>
[Flags]
public enum LiteModeTriggers {
  /// <summary>Nothing: automatic mode always chooses <see cref="RenderingMode.Full"/>.</summary>
  None = 0,

  /// <summary>The session is remote: a Windows remote desktop, or an X session forwarded over SSH or a
  /// network display.</summary>
  RemoteSession = 1,

  /// <summary>The desktop asks applications to reduce motion (client-area animation turned off).</summary>
  ReducedMotion = 2,
}
