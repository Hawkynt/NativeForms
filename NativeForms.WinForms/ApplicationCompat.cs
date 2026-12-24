namespace Hawkynt.NativeForms.WinForms;

/// <summary>WinForms members of <c>System.Windows.Forms.Application</c> that the toolkit's <see cref="Application"/> does not carry itself.</summary>
public static class ApplicationCompat {
  private static bool _useWaitCursor;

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
  }
}
