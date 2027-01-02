namespace Hawkynt.NativeForms;

/// <summary>
/// A script <see cref="WebView.ExecuteScriptAsync(string, CancellationToken)"/> ran failed: it threw, or the
/// engine could not run it. <see cref="Exception.Message"/> is the engine's own description.
/// </summary>
public sealed class WebViewScriptException : Exception {
  /// <summary>Creates the exception with the engine's description and status.</summary>
  public WebViewScriptException(string message, int nativeStatus = 0)
      : base(message) => this.NativeStatus = nativeStatus;

  /// <summary>
  /// The engine's own status code — an <c>HRESULT</c> on Windows, a <c>GError</c> code on GTK, an
  /// <c>NSError</c> code on macOS — or 0 for a script that threw. For diagnostics.
  /// </summary>
  public int NativeStatus { get; }
}
