using System.Drawing;

namespace Hawkynt.NativeForms.WinForms;

/// <summary>
/// A page's document, as WinForms' <c>System.Windows.Forms.HtmlDocument</c> (from <c>WebBrowser.Document</c>):
/// reading and changing it runs a script in the page and waits for its answer; its events arrive after the page's
/// own handlers ran.
/// </summary>
public sealed class HtmlDocument {
  private readonly HtmlRef _o;

  internal HtmlDocument(HtmlDom dom, int generation, int id) => _o = new(dom, generation, id);

  /// <summary>The element with the input focus.</summary>
  public HtmlElement? ActiveElement => _o.Element("o.activeElement");

  /// <summary>The color of a link being clicked (<c>alinkColor</c>).</summary>
  public Color ActiveLinkColor {
    get => HtmlDom.ReadColor(_o.String("return o.alinkColor;"));
    set => _o.Do("o.alinkColor='" + HtmlDom.WriteColor(value) + "'");
  }

  /// <summary>Every element of the document.</summary>
  public HtmlElementCollection All => _o.Elements("o.getElementsByTagName('*')");

  /// <summary>The document's background color (<c>bgColor</c>).</summary>
  public Color BackColor {
    get => HtmlDom.ReadColor(_o.String("return o.bgColor;"));
    set => _o.Do("o.bgColor='" + HtmlDom.WriteColor(value) + "'");
  }

  /// <summary>The <c>body</c> element.</summary>
  public HtmlElement? Body => _o.Element("o.body");

  /// <summary>The document's cookies, as <c>name=value</c> pairs separated by semicolons; setting one adds or replaces it.</summary>
  public string Cookie {
    get => _o.String("return o.cookie;");
    set => _o.Do("o.cookie=" + HtmlRef.Text(value));
  }

  /// <summary>The encoding the engine reads documents in unless they say otherwise: the document's character set.</summary>
  public string DefaultEncoding => _o.String("return o.characterSet;");

  /// <summary>The domain of the document's server.</summary>
  public string Domain {
    get => _o.String("return o.domain;");
    set => _o.Do("try{o.domain=" + HtmlRef.Text(value) + ";}catch(e){}");
  }

  /// <summary>The document's character set; the engines decide it as the document loads, so setting it does nothing.</summary>
  public string Encoding {
    get => _o.String("return o.characterSet;");
    set { }
  }

  /// <summary>Whether the document has the input focus.</summary>
  public bool Focused => _o.Boolean("return o.hasFocus();");

  /// <summary>The document's text color (<c>fgColor</c>).</summary>
  public Color ForeColor {
    get => HtmlDom.ReadColor(_o.String("return o.fgColor;"));
    set => _o.Do("o.fgColor='" + HtmlDom.WriteColor(value) + "'");
  }

  /// <summary>The document's forms.</summary>
  public HtmlElementCollection Forms => _o.Elements("o.forms");

  /// <summary>The document's images.</summary>
  public HtmlElementCollection Images => _o.Elements("o.images");

  /// <summary>The color of links (<c>linkColor</c>).</summary>
  public Color LinkColor {
    get => HtmlDom.ReadColor(_o.String("return o.linkColor;"));
    set => _o.Do("o.linkColor='" + HtmlDom.WriteColor(value) + "'");
  }

  /// <summary>The document's links.</summary>
  public HtmlElementCollection Links => _o.Elements("o.links");

  /// <summary>Whether the document runs right to left (<c>dir="rtl"</c>).</summary>
  public bool RightToLeft {
    get => _o.Boolean("return o.dir==='rtl';");
    set => _o.Do("o.dir='" + (value ? "rtl" : "ltr") + "'");
  }

  /// <summary>The document's title.</summary>
  public string Title {
    get => _o.String("return o.title;");
    set => _o.Do("o.title=" + HtmlRef.Text(value));
  }

  /// <summary>The document's address.</summary>
  public Uri? Url => Uri.TryCreate(_o.String("return o.URL;"), UriKind.Absolute, out var url) ? url : null;

  /// <summary>The color of visited links (<c>vlinkColor</c>).</summary>
  public Color VisitedLinkColor {
    get => HtmlDom.ReadColor(_o.String("return o.vlinkColor;"));
    set => _o.Do("o.vlinkColor='" + HtmlDom.WriteColor(value) + "'");
  }

  /// <summary>The window the document is shown in.</summary>
  public HtmlWindow? Window => _o.Dom.Window(_o.Generation, _o.Integer("return D.id(o.defaultView);"));

  /// <summary>Raises <paramref name="eventHandler"/> for the page's <paramref name="eventName"/> events (<c>onclick</c> or <c>click</c>).</summary>
  public void AttachEventHandler(string eventName, EventHandler eventHandler) => _o.Listen(this, HtmlRef.EventType(eventName), eventHandler, true);

  /// <summary>A new element with the tag <paramref name="elementTag"/>, not in the document yet.</summary>
  public HtmlElement? CreateElement(string elementTag) => _o.Element("o.createElement(" + HtmlRef.Text(elementTag) + ")");

  /// <summary>Stops raising a handler <see cref="AttachEventHandler"/> attached.</summary>
  public void DetachEventHandler(string eventName, EventHandler eventHandler) => _o.Listen(this, HtmlRef.EventType(eventName), eventHandler, false);

  /// <summary>Runs the editing command <paramref name="command"/> (<c>document.execCommand</c>).</summary>
  public void ExecCommand(string command, bool showUI, object? value)
    => _o.Do("o.execCommand(" + HtmlRef.Text(command) + "," + (showUI ? "true" : "false") + "," + HtmlDom.Argument(_o.Dom, _o.Generation, value) + ")");

  /// <summary>Gives the document's window the input focus.</summary>
  public void Focus() {
    _o.Dom.View.Focus();
    _o.Do("if(o.defaultView)o.defaultView.focus()");
  }

  /// <summary>The element with the id <paramref name="id"/>.</summary>
  public HtmlElement? GetElementById(string id) => _o.Element("o.getElementById(" + HtmlRef.Text(id) + ")");

  /// <summary>The element at <paramref name="point"/> of the window's client area.</summary>
  public HtmlElement? GetElementFromPoint(Point point)
    => _o.Element("o.elementFromPoint(" + HtmlDom.Number(point.X) + "," + HtmlDom.Number(point.Y) + ")");

  /// <summary>The elements with the tag <paramref name="tagName"/>.</summary>
  public HtmlElementCollection GetElementsByTagName(string tagName) => _o.Elements("o.getElementsByTagName(" + HtmlRef.Text(tagName) + ")");

  /// <summary>Calls the page's global function <paramref name="scriptName"/>.</summary>
  public object? InvokeScript(string scriptName) => this.InvokeScript(scriptName, []);

  /// <summary>Calls the page's global function <paramref name="scriptName"/> with <paramref name="args"/>.</summary>
  /// <returns>A string, number, Boolean or <see langword="null"/>; an element comes back as an <see cref="HtmlElement"/>.</returns>
  public object? InvokeScript(string scriptName, object?[]? args)
    => _o.Dom.Value(_o.Generation, _o.Run(HtmlDom.Invoke(_o.Dom, _o.Generation, "(o.defaultView||window)", scriptName, args)));

  /// <summary>Opens the document for <see cref="Write"/> anew, replacing its history entry when <paramref name="replaceInHistory"/>.</summary>
  public HtmlDocument? OpenNew(bool replaceInHistory)
    => _o.Dom.Document(_o.Generation, _o.Integer("return D.id(o.open('text/html'," + (replaceInHistory ? "'replace'" : "''") + "));"));

  /// <summary>Writes <paramref name="text"/> into the document.</summary>
  public void Write(string text) => _o.Do("o.write(" + HtmlRef.Text(text) + ")");

  /// <summary>The document was clicked.</summary>
  public event EventHandler<HtmlElementEventArgs>? Click { add => _o.Listen(this, "click", value, true); remove => _o.Listen(this, "click", value, false); }

  /// <summary>The page is about to show its context menu.</summary>
  public event EventHandler<HtmlElementEventArgs>? ContextMenuShowing { add => _o.Listen(this, "contextmenu", value, true); remove => _o.Listen(this, "contextmenu", value, false); }

  /// <summary>An element of the document is about to get the focus (<c>focusin</c>).</summary>
  public event EventHandler<HtmlElementEventArgs>? Focusing { add => _o.Listen(this, "focusin", value, true); remove => _o.Listen(this, "focusin", value, false); }

  /// <summary>An element of the document is losing the focus (<c>focusout</c>).</summary>
  public event EventHandler<HtmlElementEventArgs>? LosingFocus { add => _o.Listen(this, "focusout", value, true); remove => _o.Listen(this, "focusout", value, false); }

  /// <summary>A mouse button went down over the document.</summary>
  public event EventHandler<HtmlElementEventArgs>? MouseDown { add => _o.Listen(this, "mousedown", value, true); remove => _o.Listen(this, "mousedown", value, false); }

  /// <summary>The pointer left the document (<c>mouseout</c> to nowhere).</summary>
  public event EventHandler<HtmlElementEventArgs>? MouseLeave { add => _o.Listen(this, "mouseleave", value, true); remove => _o.Listen(this, "mouseleave", value, false); }

  /// <summary>The pointer moved over the document.</summary>
  public event EventHandler<HtmlElementEventArgs>? MouseMove { add => _o.Listen(this, "mousemove", value, true); remove => _o.Listen(this, "mousemove", value, false); }

  /// <summary>The pointer came over an element of the document.</summary>
  public event EventHandler<HtmlElementEventArgs>? MouseOver { add => _o.Listen(this, "mouseover", value, true); remove => _o.Listen(this, "mouseover", value, false); }

  /// <summary>A mouse button went up over the document.</summary>
  public event EventHandler<HtmlElementEventArgs>? MouseUp { add => _o.Listen(this, "mouseup", value, true); remove => _o.Listen(this, "mouseup", value, false); }

  /// <summary>
  /// Never raised: Internet Explorer's <c>onstop</c> (the user pressed Stop) has no counterpart in the engines'
  /// documents; <see cref="WebView.Stop"/> is the host's own call.
  /// </summary>
  public event EventHandler<HtmlElementEventArgs>? Stop { add { } remove { } }

  /// <summary>Whether both stand for the same document.</summary>
  public static bool operator ==(HtmlDocument? left, HtmlDocument? right) => left is null ? right is null : right is not null && left._o == right._o;

  /// <summary>Whether they stand for different documents.</summary>
  public static bool operator !=(HtmlDocument? left, HtmlDocument? right) => !(left == right);

  /// <inheritdoc/>
  public override bool Equals(object? obj) => obj is HtmlDocument other && other._o == _o;

  /// <inheritdoc/>
  public override int GetHashCode() => _o.GetHashCode();
}
