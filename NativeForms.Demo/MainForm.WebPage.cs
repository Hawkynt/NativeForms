namespace Hawkynt.NativeForms.Demo;

internal sealed partial class MainForm {
  /// <summary>
  /// The Web page (#134): a <see cref="WebView"/> hosting the platform's browser engine, showing a generated
  /// document so the gallery never depends on the network. Without an engine the same control shows its
  /// themed placeholder, and the status line under it says which of the two is on screen.
  /// </summary>
  private TabPage BuildWebPage() {
    var page = new TabPage("Web") { ImageIndex = _IconBlue };
    var state = new Label { Bounds = new(16, 12, 640, 18) };
    var view = new WebView { Bounds = new(16, 36, 640, 380), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom };

    view.NavigateToString(
        "<!doctype html><html><head><title>NativeForms WebView</title></head>"
        + "<body style=\"font-family:sans-serif\"><h1>WebView</h1>"
        + "<p>This page is rendered by the platform's own browser engine: WebView2 on Windows, WebKitGTK on GTK, WKWebView on macOS.</p>"
        + "</body></html>");

    state.Text = WebView.IsAvailable ? "Engine available — loading…" : "No browser engine: the placeholder is shown.";
    view.Navigated += (_, _) => state.Text = $"Loaded: {view.DocumentTitle}";
    view.DocumentTitleChanged += (_, _) => state.Text = $"Loaded: {view.DocumentTitle}";
    view.NavigationFailed += (_, e) => state.Text = e.Error == WebViewError.EngineUnavailable
        ? "No browser engine: the placeholder is shown."
        : $"Navigation failed ({e.Error}).";

    page.Controls.AddRange(state, view);
    this.Publish("web.view", view);
    return page;
  }
}
