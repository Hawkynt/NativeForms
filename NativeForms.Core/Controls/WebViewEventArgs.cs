using System.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>Why a <see cref="WebView"/> navigation did not complete.</summary>
public enum WebViewError {
  /// <summary>The engine reported a failure it did not classify.</summary>
  Unknown,

  /// <summary>
  /// No browser engine is present — the WebView2 runtime is missing, WebKitGTK is not installed, or the
  /// backend has no engine at all. The control shows a themed placeholder instead of web content.
  /// </summary>
  EngineUnavailable,

  /// <summary>The host name could not be resolved.</summary>
  HostNotFound,

  /// <summary>The server could not be reached or refused the connection.</summary>
  CannotConnect,

  /// <summary>The server did not answer in time.</summary>
  Timeout,

  /// <summary>The server's certificate was rejected.</summary>
  Certificate,

  /// <summary>The connection broke while the page was loading.</summary>
  ConnectionLost,

  /// <summary>The navigation was stopped before it finished (by the engine, a newer navigation or the page).</summary>
  Aborted,
}

/// <summary>Carries a top-level navigation the <see cref="WebView"/> is about to start; set
/// <see cref="CancelEventArgs.Cancel"/> to keep the view where it is.</summary>
public sealed class WebViewNavigatingEventArgs(string url, string targetFrameName = "") : CancelEventArgs {
  /// <summary>The address the view is about to load.</summary>
  public string Url { get; } = url;

  /// <summary>
  /// The name of the frame the navigation loads into: empty for the main frame, which is the only one WebView2
  /// and WKWebView report. WebKitGTK also asks about sub-frames and passes the frame's name where it knows it.
  /// </summary>
  public string TargetFrameName { get; } = targetFrameName;
}

/// <summary>Carries the address a <see cref="WebView"/> finished loading.</summary>
public sealed class WebViewNavigatedEventArgs(string url) : EventArgs {
  /// <summary>The address that was loaded.</summary>
  public string Url { get; } = url;
}

/// <summary>Carries a navigation that failed, and why.</summary>
public sealed class WebViewNavigationFailedEventArgs(string url, WebViewError error, int nativeStatus = 0) : EventArgs {
  /// <summary>The address that failed to load; empty when the view had none yet.</summary>
  public string Url { get; } = url;

  /// <summary>The kind of failure.</summary>
  public WebViewError Error { get; } = error;

  /// <summary>
  /// The engine's own status code for the failure — a <c>COREWEBVIEW2_WEB_ERROR_STATUS</c> on Windows, a
  /// <c>GError</c> code on GTK — or 0 when there is none. For diagnostics; branch on <see cref="Error"/>.
  /// </summary>
  public int NativeStatus { get; } = nativeStatus;
}

/// <summary>
/// Carries a page's request for a new window (a link with <c>target="_blank"</c>, <c>window.open</c>). The view
/// never opens a window of its own: set <see cref="CancelEventArgs.Cancel"/> to drop the request, or leave it to
/// load <see cref="Url"/> in this view.
/// </summary>
public sealed class WebViewNewWindowEventArgs(string url) : CancelEventArgs {
  /// <summary>The address the page wants to open; empty when it gave none.</summary>
  public string Url { get; } = url;
}

/// <summary>
/// Carries how far the current top-level load has come, as the Windows Forms <c>WebBrowser</c> reports it:
/// <see cref="CurrentProgress"/> out of <see cref="MaximumProgress"/>.
/// </summary>
public sealed class WebViewProgressChangedEventArgs(long currentProgress, long maximumProgress) : EventArgs {
  /// <summary>How much has loaded, from 0 to <see cref="MaximumProgress"/>.</summary>
  public long CurrentProgress { get; } = currentProgress;

  /// <summary>The value <see cref="CurrentProgress"/> reaches when the load is complete.</summary>
  public long MaximumProgress { get; } = maximumProgress;
}

/// <summary>
/// Carries a download the engine is about to start instead of showing the response. Set <see cref="CancelEventArgs.Cancel"/> to refuse it.
/// </summary>
public sealed class WebViewDownloadStartingEventArgs(string url, string suggestedFileName = "") : CancelEventArgs {
  /// <summary>The address being downloaded.</summary>
  public string Url { get; } = url;

  /// <summary>The file name the server or engine suggests, or empty when there is none.</summary>
  public string SuggestedFileName { get; } = suggestedFileName;
}

/// <summary>
/// Carries a message a page sent with <c>window.nativeForms.postMessage(text)</c>; see
/// <see cref="WebView.WebMessageReceived"/>.
/// </summary>
public sealed class WebViewMessageReceivedEventArgs(string message) : EventArgs {
  /// <summary>The text the page sent: what it passed, converted to a string.</summary>
  public string Message { get; } = message;
}

/// <summary>The pieces of a request <see cref="WebView.Navigate(string, byte[], string)"/> hands the engines.</summary>
internal static class WebViewRequest {
  /// <summary>
  /// The headers of an HTTP-style block — <c>Name: value</c> lines separated by CR LF, LF or CR — in order; lines
  /// without a name or colon are skipped.
  /// </summary>
  internal static List<(string Name, string Value)> Headers(string? headers) {
    List<(string, string)> result = [];
    if (string.IsNullOrEmpty(headers))
      return result;

    foreach (var line in headers.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)) {
      var colon = line.IndexOf(':');
      if (colon <= 0)
        continue;
      var name = line[..colon].Trim();
      if (name.Length > 0)
        result.Add((name, line[(colon + 1)..].Trim()));
    }

    return result;
  }

  /// <summary>
  /// The fields of an <c>application/x-www-form-urlencoded</c> body, decoded (<c>+</c> as a space, percent escapes as
  /// UTF-8), in order; a body that is no such list comes back as one field named by the whole body.
  /// </summary>
  internal static List<(string Name, string Value)> FormFields(byte[] body) {
    List<(string, string)> result = [];
    var text = System.Text.Encoding.UTF8.GetString(body);
    foreach (var pair in text.Split('&', StringSplitOptions.RemoveEmptyEntries)) {
      var equals = pair.IndexOf('=');
      result.Add(equals < 0 ? (Decode(pair), string.Empty) : (Decode(pair[..equals]), Decode(pair[(equals + 1)..])));
    }

    return result;

    static string Decode(string part) {
      try {
        return Uri.UnescapeDataString(part.Replace('+', ' '));
      } catch (UriFormatException) {
        return part;
      }
    }
  }
}
