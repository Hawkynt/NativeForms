using Hawkynt.NativeForms.WinForms.Drawing.VisualStyles;
using Microsoft.Win32;

namespace Hawkynt.NativeForms.WinForms;

/// <summary>WinForms members of <c>System.Windows.Forms.Application</c> that the toolkit's <see cref="Application"/> does not carry itself.</summary>
public static class ApplicationCompat {
  private static bool _useWaitCursor;
  private static VisualStyleState _visualStyleState = VisualStyleState.ClientAndNonClientAreasEnabled;

  extension(Application) {
    /// <summary>
    /// Whether every open form shows the wait cursor, as WinForms' <c>Application.UseWaitCursor</c>: setting it sets
    /// <c>UseWaitCursor</c> on each form in <see cref="Application.OpenForms"/>, and so on all
    /// their controls. A form opened while it is on does not pick it up.
    /// </summary>
    public static bool UseWaitCursor {
      get => _useWaitCursor;
      set {
        _useWaitCursor = value;
        foreach (var form in Application.OpenForms)
          form.UseWaitCursor = value;
      }
    }

    /// <summary>
    /// The registry key for data every user shares, as WinForms' <c>Application.CommonAppDataRegistry</c>:
    /// <c>HKEY_LOCAL_MACHINE\Software\CompanyName\ProductName\ProductVersion</c>, created when missing. Windows only;
    /// elsewhere use <see cref="Application.CommonAppDataPath"/>.
    /// </summary>
    /// <exception cref="PlatformNotSupportedException">Not on Windows: there is no registry.</exception>
    public static RegistryKey CommonAppDataRegistry => AppDataKey(machine: true);

    /// <summary>
    /// The user's registry key for application data, as WinForms' <c>Application.UserAppDataRegistry</c>:
    /// <c>HKEY_CURRENT_USER\Software\CompanyName\ProductName\ProductVersion</c>, created when missing. Windows only;
    /// elsewhere use <see cref="Application.UserAppDataPath"/>.
    /// </summary>
    /// <exception cref="PlatformNotSupportedException">Not on Windows: there is no registry.</exception>
    public static RegistryKey UserAppDataRegistry => AppDataKey(machine: false);

    /// <summary>
    /// Where visual styles apply, as WinForms' <c>Application.VisualStyleState</c>: client and non-client areas
    /// until set. <see cref="VisualStyleRenderer.IsSupported"/> follows the client area, so ported owner-draw code
    /// takes its classic path when the client area is turned off. The backends draw their own widgets and window
    /// frames in the platform's style either way.
    /// </summary>
    public static VisualStyleState VisualStyleState {
      get => _visualStyleState;
      set => _visualStyleState = value;
    }
  }

  /// <summary><c>Software\CompanyName\ProductName\ProductVersion</c> under the machine's or the user's hive, created when missing.</summary>
  private static RegistryKey AppDataKey(bool machine) {
    if (!OperatingSystem.IsWindows())
      throw new PlatformNotSupportedException("The registry exists on Windows only; use the AppDataPath folders elsewhere.");

    var name = $@"Software\{Application.CompanyName}\{Application.ProductName}\{Application.ProductVersion}";
    return (machine ? Registry.LocalMachine : Registry.CurrentUser).CreateSubKey(name);
  }
}
