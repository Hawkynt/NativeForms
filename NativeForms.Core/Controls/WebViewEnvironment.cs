using System.Diagnostics.CodeAnalysis;

namespace Hawkynt.NativeForms;

/// <summary>Process-wide settings for the browser engine behind every <see cref="WebView"/>.</summary>
public static class WebViewEnvironment {
  /// <summary>
  /// Where the engine keeps its profile — cookies, cache, local storage. Defaults to
  /// <c>%LOCALAPPDATA%\&lt;process name&gt;\WebView2</c> (the local application-data folder on every
  /// platform); assigning <see langword="null"/> or an empty string restores the default.
  /// </summary>
  /// <remarks>
  /// Read once, when the first <see cref="WebView"/> starts the engine; a later change applies only to a
  /// process that has not started it yet. Used by WebView2 on Windows; WebKitGTK keeps its own
  /// ephemeral-by-default data manager.
  /// </remarks>
  [AllowNull]
  public static string UserDataFolder {
    get => _userDataFolder ?? DefaultUserDataFolder;
    set => _userDataFolder = string.IsNullOrEmpty(value) ? null : value;
  }

  private static string? _userDataFolder;

  /// <summary>The default profile folder: the local application-data folder, the process name, <c>WebView2</c>.</summary>
  internal static string DefaultUserDataFolder
      => Path.Combine(
          Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
          Path.GetFileNameWithoutExtension(Environment.ProcessPath) is { Length: > 0 } name ? name : "NativeForms",
          "WebView2");
}
