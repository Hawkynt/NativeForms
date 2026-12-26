namespace Hawkynt.NativeForms.Backends;

/// <summary>The icons <see cref="Drawing.SystemIcons"/> offers, which a backend loads from the platform
/// (<see cref="IPlatformBackend.GetSystemIcon"/>). <see cref="Drawing.SystemIcons.Asterisk"/>, <see cref="Drawing.SystemIcons.Exclamation"/>
/// and <see cref="Drawing.SystemIcons.Hand"/> are the older names of <see cref="Information"/>, <see cref="Warning"/> and <see cref="Error"/>.</summary>
public enum SystemIcon {
  /// <summary>The default application icon (Win32 <c>IDI_APPLICATION</c>).</summary>
  Application,

  /// <summary>The error icon (Win32 <c>IDI_HAND</c>).</summary>
  Error,

  /// <summary>The question icon (Win32 <c>IDI_QUESTION</c>).</summary>
  Question,

  /// <summary>The warning icon (Win32 <c>IDI_EXCLAMATION</c>).</summary>
  Warning,

  /// <summary>The information icon (Win32 <c>IDI_ASTERISK</c>).</summary>
  Information,

  /// <summary>The operating system's logo (Win32 <c>IDI_WINLOGO</c>).</summary>
  WinLogo,

  /// <summary>The administrator shield (Win32 <c>IDI_SHIELD</c>).</summary>
  Shield,
}
