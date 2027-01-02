using System.Text;
using Microsoft.Win32;

namespace Hawkynt.NativeForms.WinForms;

/// <summary>WinForms' <c>System.Windows.Forms.WebBrowserReadyState</c>: how far the current document has loaded.</summary>
public enum WebBrowserReadyState {
  /// <summary>No document has been loaded.</summary>
  Uninitialized = 0,

  /// <summary>A document is loading.</summary>
  Loading = 1,

  /// <summary>The document has loaded but is not interactive yet; the engines do not report this step.</summary>
  Loaded = 2,

  /// <summary>The document is interactive while parts still load; the engines do not report this step.</summary>
  Interactive = 3,

  /// <summary>The document has loaded.</summary>
  Complete = 4,
}

/// <summary>WinForms' <c>System.Windows.Forms.WebBrowserEncryptionLevel</c>: the protection of the current document's connection.</summary>
public enum WebBrowserEncryptionLevel {
  /// <summary>The document did not come over an encrypted connection.</summary>
  Insecure = 0,

  /// <summary>Parts of the document came over an encrypted connection and parts did not.</summary>
  Mixed = 1,

  /// <summary>There is no document to tell.</summary>
  Unknown = 2,

  /// <summary>40-bit encryption.</summary>
  Bit40 = 3,

  /// <summary>56-bit encryption.</summary>
  Bit56 = 4,

  /// <summary>Fortezza encryption.</summary>
  Fortezza = 5,

  /// <summary>128-bit encryption or stronger.</summary>
  Bit128 = 6,
}

/// <summary>WinForms' <c>System.Windows.Forms.WebBrowserRefreshOption</c>: how thoroughly a page is reloaded.</summary>
public enum WebBrowserRefreshOption {
  /// <summary>A reload that may use the cache.</summary>
  Normal = 0,

  /// <summary>A reload of what expired.</summary>
  IfExpired = 1,

  /// <summary>A reload that continues where it stopped.</summary>
  Continue = 2,

  /// <summary>A reload of everything.</summary>
  Completely = 3,
}

/// <summary>
/// WinForms members of <c>System.Windows.Forms.WebBrowser</c> that NativeForms' <see cref="WebView"/> carries in
/// another shape or not at all: the ready state and encryption level, the home and search pages, navigating into a
/// new window or a named frame, and the dialogs Internet Explorer offered.
/// </summary>
public static class WebBrowserCompat {
  private static string? _homePage;
  private static string? _searchPage;

  /// <summary>
  /// The page <c>GoHome</c> loads. Unless set, Internet Explorer's start page on Windows (the user's
  /// <c>Start Page</c> setting), else a blank page; an empty string is a blank page.
  /// </summary>
  public static string? HomePage {
    get => _homePage ?? InternetExplorerPage("Start Page");
    set => _homePage = value;
  }

  /// <summary>
  /// The page <c>GoSearch</c> loads. Unless set, Internet Explorer's search page on Windows (the user's
  /// <c>Search Page</c> setting), else a blank page; an empty string is a blank page.
  /// </summary>
  public static string? SearchPage {
    get => _searchPage ?? InternetExplorerPage("Search Page");
    set => _searchPage = value;
  }

  extension(WebView view) {
    /// <summary>
    /// The browser engine's version, as WinForms' <c>WebBrowser.Version</c> — WebView2's, WebKitGTK's or WebKit's
    /// (<see cref="WebView.EngineVersion"/>) where Windows Forms reported Internet Explorer's; <c>0.0</c> when the
    /// platform has no engine or does not tell.
    /// </summary>
    public Version Version => ParseVersion(WebView.EngineVersion);

    /// <summary>
    /// How far the current document has loaded, as WinForms' <c>WebBrowser.ReadyState</c>: <c>Uninitialized</c>
    /// before the first document, <c>Loading</c> while one loads (<see cref="WebView.IsBusy"/>), <c>Complete</c>
    /// once it has. The engines do not report <c>Loaded</c> and <c>Interactive</c>.
    /// </summary>
    public WebBrowserReadyState ReadyState
      => view.IsBusy ? WebBrowserReadyState.Loading : view.IsDocumentLoaded ? WebBrowserReadyState.Complete : WebBrowserReadyState.Uninitialized;

    /// <summary>
    /// The protection of the current document's connection, as WinForms' <c>WebBrowser.EncryptionLevel</c>:
    /// <c>Bit128</c> for an https document (the engines refuse weaker ciphers and block insecure active content),
    /// <c>Insecure</c> for any other, <c>Unknown</c> without one.
    /// </summary>
    public WebBrowserEncryptionLevel EncryptionLevel
      => view.Url is not { Length: > 0 } url ? WebBrowserEncryptionLevel.Unknown
        : url.StartsWith("https:", StringComparison.OrdinalIgnoreCase) ? WebBrowserEncryptionLevel.Bit128
        : WebBrowserEncryptionLevel.Insecure;

    /// <summary>Whether the browser works offline, as WinForms' <c>WebBrowser.IsOffline</c>: always <see langword="false"/>, as the engines have no offline mode.</summary>
    public bool IsOffline => false;

    /// <summary>Loads <see cref="HomePage"/>, as WinForms' <c>WebBrowser.GoHome</c>.</summary>
    public void GoHome() => Open(view, HomePage);

    /// <summary>Loads <see cref="SearchPage"/>, as WinForms' <c>WebBrowser.GoSearch</c>.</summary>
    public void GoSearch() => Open(view, SearchPage);

    /// <summary>Loads <paramref name="urlString"/> here, or in a new window of its own when <paramref name="newWindow"/> is set.</summary>
    /// <exception cref="ArgumentException">The address is not an absolute http, https or file address.</exception>
    public void Navigate(string urlString, bool newWindow) {
      if (newWindow)
        OpenWindow(view, urlString);
      else
        view.Navigate(urlString);
    }

    /// <summary>Loads <paramref name="url"/>, as WinForms' <c>WebBrowser.Navigate(Uri)</c>.</summary>
    /// <exception cref="ArgumentException">The address is not an absolute http, https or file address.</exception>
    public void Navigate(Uri url) => view.Navigate(Address(url));

    /// <summary>Loads <paramref name="url"/> here, or in a new window of its own when <paramref name="newWindow"/> is set.</summary>
    public void Navigate(Uri url, bool newWindow) => view.Navigate(Address(url), newWindow);

    /// <summary>
    /// Loads <paramref name="urlString"/> into the frame named <paramref name="targetFrameName"/>, as WinForms'
    /// <c>WebBrowser.Navigate(string, string)</c>: an empty name, <c>_self</c>, <c>_parent</c> and <c>_top</c> load
    /// here, <c>_blank</c> and a name the page has no frame of open a new window.
    /// </summary>
    public void Navigate(string urlString, string targetFrameName) {
      switch (targetFrameName) {
        case null or "" or "_self" or "_parent" or "_top":
          view.Navigate(urlString);
          return;
        case "_blank":
          OpenWindow(view, urlString);
          return;
      }

      ArgumentNullException.ThrowIfNull(urlString);
      if (view.IsDocumentLoaded && PageScript.RunBoolean(view, FrameScript(targetFrameName, urlString)))
        return;

      OpenWindow(view, urlString);
    }

    /// <summary>Loads <paramref name="url"/> into the frame named <paramref name="targetFrameName"/>; see <c>Navigate(string, string)</c>.</summary>
    public void Navigate(Uri url, string targetFrameName) => view.Navigate(Address(url), targetFrameName);

    /// <summary>
    /// Loads <paramref name="urlString"/> with a body and headers of the caller's, as WinForms'
    /// <c>WebBrowser.Navigate(string, string, byte[], string)</c>: a POST of <paramref name="postData"/> when it is
    /// not <see langword="null"/>, carrying <paramref name="additionalHeaders"/> (see
    /// <see cref="WebView.Navigate(string, byte[], string)"/>). <c>_blank</c> opens a new window for it; any other
    /// target loads it here, as the page's frames cannot be given a request of the host's. Without body and
    /// headers it is <c>Navigate(string, string)</c>.
    /// </summary>
    public void Navigate(string urlString, string targetFrameName, byte[] postData, string additionalHeaders) {
      if (postData is null && string.IsNullOrEmpty(additionalHeaders)) {
        view.Navigate(urlString, targetFrameName);
        return;
      }

      if (targetFrameName == "_blank")
        OpenWindow(view, urlString, postData, additionalHeaders);
      else
        view.Navigate(urlString, postData, additionalHeaders);
    }

    /// <summary>Loads <paramref name="url"/> with a body and headers of the caller's; see <c>Navigate(string, string, byte[], string)</c>.</summary>
    public void Navigate(Uri url, string targetFrameName, byte[] postData, string additionalHeaders)
      => view.Navigate(Address(url), targetFrameName, postData, additionalHeaders);

    /// <summary>Opens the engine's print dialog for the current document, as WinForms' <c>WebBrowser.ShowPrintDialog</c>.</summary>
    public void ShowPrintDialog() => view.Print();

    /// <summary>
    /// Opens the engine's print UI, as WinForms' <c>WebBrowser.ShowPrintPreviewDialog</c>: WebView2's has the
    /// preview in it, GTK's print dialog and macOS's print panel a preview of their own.
    /// </summary>
    public void ShowPrintPreviewDialog() => view.Print();

    /// <summary>
    /// Opens the engine's print UI, as WinForms' <c>WebBrowser.ShowPageSetupDialog</c>: the engines keep the page
    /// settings (paper, orientation, margins) in their print dialog rather than in a dialog of their own.
    /// </summary>
    public void ShowPageSetupDialog() => view.Print();

    /// <summary>
    /// Shows the current document's properties — title, address, protocol and connection — in a message box,
    /// as WinForms' <c>WebBrowser.ShowPropertiesDialog</c> showed Internet Explorer's page properties.
    /// </summary>
    public void ShowPropertiesDialog() {
      var url = view.Url ?? string.Empty;
      var scheme = Uri.TryCreate(url, UriKind.Absolute, out var uri) ? uri.Scheme.ToUpperInvariant() : string.Empty;
      var text = new StringBuilder()
        .Append(view.DocumentTitle.Length > 0 ? view.DocumentTitle : url).Append("\n\n")
        .Append("Address: ").Append(url).Append('\n')
        .Append("Protocol: ").Append(scheme).Append('\n')
        .Append("Connection: ").Append(view.EncryptionLevel == WebBrowserEncryptionLevel.Bit128 ? "Encrypted" : "Not encrypted");
      MessageBox.Show(text.ToString(), "Properties", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    /// <summary>
    /// Asks where to save the current document and saves its markup there as UTF-8, as WinForms'
    /// <c>WebBrowser.ShowSaveAsDialog</c>; a file of type text gets the page's text instead. Nothing happens
    /// without a loaded document or when the user cancels.
    /// </summary>
    public void ShowSaveAsDialog() {
      if (!view.IsDocumentLoaded)
        return;

      using var dialog = new SaveFileDialog {
        Filter = "Web page, HTML only (*.htm;*.html)|*.htm;*.html|Text file (*.txt)|*.txt",
        DefaultExt = "htm",
        FileName = SafeName(view.DocumentTitle),
      };
      if (dialog.ShowDialog(view.FindForm()) != DialogResult.OK)
        return;

      var text = Path.GetExtension(dialog.FileName).Equals(".txt", StringComparison.OrdinalIgnoreCase);
      var content = PageScript.RunString(view, text ? TextScript : MarkupScript) ?? string.Empty;
      File.WriteAllText(dialog.FileName, content, new UTF8Encoding(false));
    }
  }

  /// <summary>The script that reads a document's markup, with its doctype.</summary>
  internal const string MarkupScript = "(function(d){var t=d.doctype,s=t?'<!DOCTYPE '+t.name+(t.publicId?' PUBLIC \"'+t.publicId+'\"':'')+(t.systemId?' \"'+t.systemId+'\"':'')+'>':'';return s+(d.documentElement?d.documentElement.outerHTML:'');})(document)";

  /// <summary>The script that reads a document's text.</summary>
  private const string TextScript = "document.body?document.body.innerText:''";

  /// <summary>The script that loads an address into the first frame of that name, searched from the top window; <see langword="true"/> when there is one.</summary>
  private static string FrameScript(string name, string url)
    => "(function(n,u){function f(w){try{if(w.name===n)return w;for(var i=0;i<w.frames.length;++i){var r=f(w.frames[i]);if(r)return r;}}catch(e){}return null;}"
      + "var w=f(window.top);if(!w)return false;w.location.href=u;return true;})(" + PageScript.Literal(name) + "," + PageScript.Literal(url) + ")";

  /// <summary>Loads <paramref name="url"/>, or a blank page for none.</summary>
  private static void Open(WebView view, string? url) {
    if (string.IsNullOrEmpty(url))
      view.NavigateToString(string.Empty);
    else
      view.Navigate(url);
  }

  /// <summary>Opens a window of its own, as large as <paramref name="view"/>'s, with a view that loads <paramref name="url"/>.</summary>
  private static void OpenWindow(WebView view, string url, byte[]? postData = null, string? headers = null) {
    var window = new Form { Text = url, Size = view.FindForm()?.Size ?? new System.Drawing.Size(800, 600) };
    var other = new WebView { Dock = DockStyle.Fill };
    other.DocumentTitleChanged += (_, _) => window.Text = other.DocumentTitle;
    other.Navigate(url, postData, headers);
    window.Controls.Add(other);
    window.Show();
  }

  private static string Address(Uri url) {
    ArgumentNullException.ThrowIfNull(url);
    return url.IsAbsoluteUri ? url.AbsoluteUri : url.OriginalString;
  }

  /// <summary>A file name from a document title: its characters a file name cannot hold left out.</summary>
  private static string SafeName(string title) {
    var invalid = Path.GetInvalidFileNameChars();
    var name = new StringBuilder(title.Length);
    foreach (var c in title)
      if (Array.IndexOf(invalid, c) < 0)
        name.Append(c);
    return name.ToString().Trim();
  }

  /// <summary>One of Internet Explorer's pages from the user's settings on Windows, when it is a web address.</summary>
  private static string? InternetExplorerPage(string name) {
    if (!OperatingSystem.IsWindows())
      return null;

    try {
      using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Internet Explorer\Main");
      return key?.GetValue(name) is string page && (page.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || page.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        ? page : null;
    } catch (System.Security.SecurityException) {
      return null;
    } catch (UnauthorizedAccessException) {
      return null;
    }
  }

  /// <summary>The leading numeric parts of an engine version (<c>120.0.2210.91</c>, <c>2.44.1</c>, <c>19618.1.15</c>).</summary>
  internal static Version ParseVersion(string? text) {
    Span<int> parts = stackalloc int[4];
    var count = 0;
    foreach (var range in (text ?? string.Empty).AsSpan().Split('.')) {
      if (count == 4 || !int.TryParse((text ?? string.Empty).AsSpan()[range], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var part))
        break;

      parts[count++] = part;
    }

    return count switch {
      0 => new(0, 0),
      1 => new(parts[0], 0),
      2 => new(parts[0], parts[1]),
      3 => new(parts[0], parts[1], parts[2]),
      _ => new(parts[0], parts[1], parts[2], parts[3]),
    };
  }
}
