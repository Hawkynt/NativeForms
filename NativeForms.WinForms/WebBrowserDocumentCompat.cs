using System.Text;

namespace Hawkynt.NativeForms.WinForms;

/// <summary>
/// WinForms' document members of <c>System.Windows.Forms.WebBrowser</c> on NativeForms' <see cref="WebView"/>: the
/// page's DOM as <see cref="HtmlDocument"/>, and the document as text or a stream.
/// </summary>
public static class WebBrowserDocumentCompat {
  extension(WebView view) {
    /// <summary>
    /// The page's document, as WinForms' <c>WebBrowser.Document</c>; <see langword="null"/> before a document has
    /// loaded or without an engine. Its members run scripts in the page and wait for the answers.
    /// </summary>
    public HtmlDocument? Document => HtmlDom.Of(view).TopDocument();

    /// <summary>
    /// The page's markup, as WinForms' <c>WebBrowser.DocumentText</c>: reading it asks the page for its markup (empty
    /// before a document has loaded); setting it shows <paramref name="value"/> as a new document.
    /// </summary>
    public string DocumentText {
      get => view.IsDocumentLoaded ? PageScript.RunString(view, WebBrowserCompat.MarkupScript) ?? string.Empty : string.Empty;
      set => view.NavigateToString(value ?? string.Empty);
    }

    /// <summary>
    /// The page's markup as a UTF-8 stream, as WinForms' <c>WebBrowser.DocumentStream</c>; setting it shows the
    /// stream's text (UTF-8 unless it starts with another byte order mark) as a new document.
    /// </summary>
    public Stream? DocumentStream {
      get => view.IsDocumentLoaded ? new MemoryStream(Encoding.UTF8.GetBytes(view.DocumentText), writable: false) : null;
      set {
        if (value is null)
          return;

        using var reader = new StreamReader(value, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, bufferSize: 1024, leaveOpen: true);
        view.NavigateToString(reader.ReadToEnd());
      }
    }

    /// <summary>
    /// What kind of document the page is, as WinForms' <c>WebBrowser.DocumentType</c>: <c>HTML Document</c> for an
    /// HTML page, else its media type (<c>document.contentType</c>); empty before a document has loaded.
    /// </summary>
    public string DocumentType {
      get {
        if (!view.IsDocumentLoaded)
          return string.Empty;

        var type = PageScript.RunString(view, "document.contentType") ?? string.Empty;
        return type == "text/html" ? "HTML Document" : type;
      }
    }
  }
}
