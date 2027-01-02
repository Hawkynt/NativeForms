using System.Collections;
using System.Drawing;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;

namespace Hawkynt.NativeForms.WinForms;

/// <summary>
/// The page side of WinForms' HTML document objects for one <see cref="WebView"/>: a registry in the page that
/// numbers the objects the host holds (elements, documents, windows), the scripts that reach them, and the DOM
/// events the host listens to, which arrive over the view's <c>dom</c> message channel.
/// </summary>
/// <remarks>
/// Every object the host holds is a number in <c>window.__nfDom</c> of the document it came from, and the
/// generation of that document here: a navigation starts a new generation, so an object of an earlier document
/// answers with defaults and raises nothing, as a detached element does. Calls wait for the page's answer
/// (<see cref="PageScript"/>); events come asynchronously, after the page's own handlers ran.
/// </remarks>
internal sealed class HtmlDom {
  private const string _Channel = "dom";

  /// <summary>Creates the registry once per document: object numbers, listeners and the event record.</summary>
  internal const string Prelude = "var D=window.__nfDom;if(!D){D=window.__nfDom={n:[],l:{},"
    + "id:function(o){if(o==null)return 0;var n=this.n,i=n.indexOf(o);if(i<0){n.push(o);i=n.length-1;}return i+1;},"
    + "o:function(i){return i>0?this.n[i-1]||null:null;},"
    + "ids:function(c){var r=[];if(c)for(var i=0;i<c.length;i++)r.push(this.id(c[i]));return r;},"
    + "ev:function(i,t,e){var r={i:i,t:t,y:e.type,a:!!e.altKey,c:!!e.ctrlKey,s:!!e.shiftKey,k:e.keyCode||e.charCode||0,f:0,to:0};"
    + "if(typeof e.clientX==='number'){var out=/out|leave/.test(e.type);r.cx=e.clientX;r.cy=e.clientY;r.ox=e.offsetX;r.oy=e.offsetY;"
    + "r.px=e.pageX;r.py=e.pageY;r.b=e.buttons||0;r.f=this.id(out?e.target:e.relatedTarget);r.to=this.id(out?e.relatedTarget:e.target);}"
    + "if(e.type==='error'){r.m=String(e.message||'');r.u=String(e.filename||'');r.l=e.lineno||0;}return r;},"
    + "on:function(i,t){var o=this.o(i),k=i+':'+t,d=this;if(!o||d.l[k])return;"
    + "d.l[k]=function(e){var n=window.nativeForms;if(n&&n.postChannel)n.postChannel('" + _Channel + "',JSON.stringify(d.ev(i,t,e)));};"
    + "o.addEventListener(t,d.l[k]);},"
    + "off:function(i,t){var o=this.o(i),k=i+':'+t;if(o&&this.l[k])o.removeEventListener(t,this.l[k]);delete this.l[k];}};}";

  private static readonly ConditionalWeakTable<WebView, HtmlDom> _all = new();

  private Dictionary<(int Id, string Type), List<(object Sender, Delegate Handler)>>? _listeners;
  private bool _channel;

  private HtmlDom(WebView view) {
    this.View = view;
    view.Navigated += (_, _) => {
      ++this.Generation;
      _listeners = null;
    };
  }

  internal WebView View { get; }

  /// <summary>Which document the view shows, counted from 0; an object of another one is detached.</summary>
  internal int Generation { get; private set; }

  internal static HtmlDom Of(WebView view) => _all.GetValue(view, static v => new(v));

  /// <summary>Runs <paramref name="body"/> as a function of the page with <c>D</c>, the registry, and returns its answer as JSON.</summary>
  internal string Run(string body) => PageScript.Run(this.View, "(function(){" + Prelude + body + "})()");

  /// <summary>
  /// Runs <paramref name="body"/> with <c>o</c>, the object numbered <paramref name="id"/> in the document of
  /// <paramref name="generation"/>; <c>null</c> without running anything when that document is gone or the object with it.
  /// </summary>
  internal string Run(int generation, int id, string body)
    => generation != this.Generation || id <= 0 ? "null" : this.Run("var o=D.o(" + id.ToString(CultureInfo.InvariantCulture) + ");if(!o)return null;" + body);

  internal HtmlElement? Element(int generation, int id) => id > 0 ? new HtmlElement(this, generation, id) : null;

  internal HtmlDocument? Document(int generation, int id) => id > 0 ? new HtmlDocument(this, generation, id) : null;

  internal HtmlWindow? Window(int generation, int id) => id > 0 ? new HtmlWindow(this, generation, id) : null;

  /// <summary>The top window's document, or <see langword="null"/> without an engine or before a document loaded.</summary>
  internal HtmlDocument? TopDocument() {
    if (!this.View.IsDocumentLoaded)
      return null;

    return this.Document(this.Generation, ReadInt(this.Run("return D.id(document);")));
  }

  /// <summary>
  /// A script that calls the member <paramref name="name"/> of <paramref name="target"/> with <paramref name="arguments"/>
  /// (or reads it, when it is no function) and answers what <see cref="Value"/> reads.
  /// </summary>
  internal static string Invoke(HtmlDom dom, int generation, string target, string name, object?[]? arguments) {
    var list = new StringBuilder("[");
    if (arguments is not null)
      for (var i = 0; i < arguments.Length; ++i)
        list.Append(i == 0 ? "" : ",").Append(Argument(dom, generation, arguments[i]));
    list.Append(']');
    return "var t=" + target + ",f=t[" + PageScript.Literal(name) + "],r=typeof f==='function'?f.apply(t," + list + "):f;"
      + "if(r&&typeof r==='object')return r.nodeType===1?{__nfElement:D.id(r)}:null;return typeof r==='function'?null:r;";
  }

  /// <summary>A value of the host as a script expression: an element of the same document by its number, else JSON.</summary>
  internal static string Argument(HtmlDom dom, int generation, object? value) => value switch {
    HtmlElement element => "D.o(" + Number(element.Key(dom, generation)) + ")",
    _ => ScriptValue.FromObject(value),
  };

  /// <summary>What <see cref="Invoke"/> answered: a string, a number, a Boolean, an element or <see langword="null"/>.</summary>
  internal object? Value(int generation, string json) {
    using var answer = JsonDocument.Parse(json);
    var root = answer.RootElement;
    if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("__nfElement", out var id) && id.ValueKind == JsonValueKind.Number)
      return this.Element(generation, id.GetInt32());

    return ScriptValue.ToObject(json);
  }

  /// <summary>Starts or stops raising <paramref name="handler"/> for the page's <paramref name="type"/> events of an object.</summary>
  internal void Listen(int generation, int id, string type, object sender, Delegate? handler, bool add) {
    if (handler is null || generation != this.Generation || id <= 0)
      return;

    var key = (id, type);
    if (add) {
      _listeners ??= [];
      if (!_listeners.TryGetValue(key, out var list)) {
        _listeners[key] = list = [];
        if (!_channel) {
          _channel = true;
          this.View.SetMessageChannel(_Channel, this.Receive);
        }

        this.Post("D.on(" + id.ToString(CultureInfo.InvariantCulture) + "," + PageScript.Literal(type) + ");");
      }

      list.Add((sender, handler));
      return;
    }

    if (_listeners is null || !_listeners.TryGetValue(key, out var handlers))
      return;

    var at = handlers.FindLastIndex(h => h.Handler == handler);
    if (at < 0)
      return;

    handlers.RemoveAt(at);
    if (handlers.Count > 0)
      return;

    _listeners.Remove(key);
    this.Post("D.off(" + id.ToString(CultureInfo.InvariantCulture) + "," + PageScript.Literal(type) + ");");
  }

  /// <summary>Runs a script whose answer nobody waits for; the engine keeps the order of scripts.</summary>
  private void Post(string body) {
    if (this.View.IsDisposed)
      return;

    _ = this.View.ExecuteScriptAsync("(function(){" + Prelude + body + "})()").ContinueWith(static t => _ = t.Exception, TaskContinuationOptions.OnlyOnFaulted);
  }

  private void Receive(string message) {
    if (_listeners is null)
      return;

    using var json = JsonDocument.Parse(message);
    var root = json.RootElement;
    var key = (Int(root, "i"), Str(root, "t"));
    if (!_listeners.TryGetValue(key, out var handlers))
      return;

    var generation = this.Generation;
    foreach (var (sender, handler) in handlers.ToArray())
      switch (handler) {
        case EventHandler<HtmlElementEventArgs> typed:
          typed(sender, this.Arguments(generation, root));
          break;
        case EventHandler<HtmlElementErrorEventArgs> error:
          error(sender, new(Str(root, "m"), Int(root, "l"), Str(root, "u")));
          break;
        case EventHandler plain:
          plain(sender, EventArgs.Empty);
          break;
      }
  }

  private HtmlElementEventArgs Arguments(int generation, JsonElement root) {
    var buttons = Int(root, "b");
    var pressed = MouseButtons.None;
    if ((buttons & 1) != 0) pressed |= MouseButtons.Left;
    if ((buttons & 2) != 0) pressed |= MouseButtons.Right;
    if ((buttons & 4) != 0) pressed |= MouseButtons.Middle;
    if ((buttons & 8) != 0) pressed |= MouseButtons.XButton1;
    if ((buttons & 16) != 0) pressed |= MouseButtons.XButton2;

    var from = Int(root, "f");
    var to = Int(root, "to");
    return new(
      Str(root, "y"),
      Bool(root, "a"), Bool(root, "c"), Bool(root, "s"),
      Int(root, "k"), pressed,
      new(Int(root, "cx"), Int(root, "cy")),
      new(Int(root, "ox"), Int(root, "oy")),
      new(Int(root, "px"), Int(root, "py")),
      from == 0 ? null : new HtmlElement(this, generation, from),
      to == 0 ? null : new HtmlElement(this, generation, to));
  }

  private static int Int(JsonElement root, string name)
    => root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number ? (int)Math.Round(value.GetDouble()) : 0;

  private static string Str(JsonElement root, string name)
    => root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() ?? string.Empty : string.Empty;

  private static bool Bool(JsonElement root, string name)
    => root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.True;

  internal static string? ReadString(string json) {
    using var answer = JsonDocument.Parse(json);
    return answer.RootElement.ValueKind switch {
      JsonValueKind.String => answer.RootElement.GetString(),
      JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False => answer.RootElement.GetRawText(),
      _ => null,
    };
  }

  internal static int ReadInt(string json) {
    using var answer = JsonDocument.Parse(json);
    return answer.RootElement.ValueKind == JsonValueKind.Number ? (int)Math.Round(answer.RootElement.GetDouble()) : 0;
  }

  internal static bool ReadBool(string json) {
    using var answer = JsonDocument.Parse(json);
    return answer.RootElement.ValueKind == JsonValueKind.True;
  }

  internal static int[] ReadIds(string json) {
    using var answer = JsonDocument.Parse(json);
    if (answer.RootElement.ValueKind != JsonValueKind.Array)
      return [];

    var ids = new int[answer.RootElement.GetArrayLength()];
    var at = 0;
    foreach (var item in answer.RootElement.EnumerateArray())
      ids[at++] = item.ValueKind == JsonValueKind.Number ? item.GetInt32() : 0;
    return ids;
  }


  /// <summary>A CSS or legacy HTML color as the page reports it (<c>#rrggbb</c>, <c>rgb(r, g, b)</c>, a name).</summary>
  internal static Color ReadColor(string? text) {
    if (string.IsNullOrWhiteSpace(text))
      return Color.Empty;

    text = text.Trim();
    if (text.StartsWith("rgb", StringComparison.OrdinalIgnoreCase) && text.IndexOf('(') is var open and > 0 && text.IndexOf(')') is var close && close > open) {
      var parts = text[(open + 1)..close].Split(',');
      if (parts.Length >= 3
          && byte.TryParse(parts[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var r)
          && byte.TryParse(parts[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var g)
          && byte.TryParse(parts[2].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var b))
        return Color.FromArgb(r, g, b);

      return Color.Empty;
    }

    try {
      return ColorTranslator.FromHtml(text);
    } catch (Exception) {
      return Color.Empty;
    }
  }

  /// <summary>A color as a page takes it: <c>#rrggbb</c>.</summary>
  internal static string WriteColor(Color color) => "#" + color.R.ToString("x2", CultureInfo.InvariantCulture) + color.G.ToString("x2", CultureInfo.InvariantCulture) + color.B.ToString("x2", CultureInfo.InvariantCulture);

  internal static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
}

/// <summary>
/// An object of a page the host holds: its number in the page's registry and the document it came from. Two are
/// equal when they stand for the same object.
/// </summary>
internal readonly record struct HtmlRef(HtmlDom Dom, int Generation, int Id) {
  internal string Run(string body) => this.Dom.Run(this.Generation, this.Id, body);

  internal string String(string body) => HtmlDom.ReadString(this.Run(body)) ?? string.Empty;

  internal int Integer(string body) => HtmlDom.ReadInt(this.Run(body));

  internal bool Boolean(string body) => HtmlDom.ReadBool(this.Run(body));

  internal void Do(string body) => this.Run(body + ";return null;");

  /// <summary>The element <paramref name="expression"/> (of <c>o</c>) gives, or <see langword="null"/>.</summary>
  internal HtmlElement? Element(string expression) => this.Dom.Element(this.Generation, HtmlDom.ReadInt(this.Run("return D.id(" + expression + ");")));

  /// <summary>The elements of the collection <paramref name="expression"/> (of <c>o</c>) gives.</summary>
  internal HtmlElementCollection Elements(string expression)
    => new(this.Dom, this.Generation, HtmlDom.ReadIds(this.Run("return D.ids(" + expression + ");")));

  internal void Listen(object sender, string type, Delegate? handler, bool add) => this.Dom.Listen(this.Generation, this.Id, type, sender, handler, add);

  /// <summary>The object's number, for a script of the same view and document; 0 (no object) otherwise.</summary>
  internal int Key(HtmlDom dom, int generation) => this.Dom == dom && this.Generation == generation ? this.Id : 0;

  /// <summary>Strips the <c>on</c> of an Internet Explorer event name (<c>onclick</c> → <c>click</c>).</summary>
  internal static string EventType(string eventName)
    => eventName.StartsWith("on", StringComparison.OrdinalIgnoreCase) ? eventName[2..].ToLowerInvariant() : eventName.ToLowerInvariant();

  internal static string Text(string? text) => PageScript.Literal(text ?? string.Empty);
}
