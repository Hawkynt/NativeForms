using System.Collections;
using System.Drawing;

namespace Hawkynt.NativeForms.WinForms;

/// <summary>
/// A page's window or frame, as WinForms' <c>System.Windows.Forms.HtmlWindow</c>: reading and changing it runs a
/// script in the page and waits for its answer; its events arrive after the page's own handlers ran. A frame of
/// another origin answers only what the browser lets a page see of it (its frames, closing, navigating).
/// </summary>
public sealed class HtmlWindow {
  private readonly HtmlRef _o;

  internal HtmlWindow(HtmlDom dom, int generation, int id) => _o = new(dom, generation, id);

  /// <summary>The window's document; <see langword="null"/> for a frame of another origin.</summary>
  public HtmlDocument? Document => _o.Dom.Document(_o.Generation, _o.Integer("try{return D.id(o.document);}catch(e){return 0;}"));

  /// <summary>The window's frames.</summary>
  public HtmlWindowCollection Frames => new(_o.Dom, _o.Generation, HtmlDom.ReadIds(_o.Run("var r=[];for(var i=0;i<o.frames.length;i++)r.push(D.id(o.frames[i]));return r;")));

  /// <summary>The window's history.</summary>
  public HtmlHistory History => new(_o);

  /// <summary>Whether the window was closed.</summary>
  public bool IsClosed => _o.Boolean("return !!o.closed;");

  /// <summary>The window's name.</summary>
  public string Name {
    get => _o.String("try{return o.name;}catch(e){return '';}");
    set => _o.Do("try{o.name=" + HtmlRef.Text(value) + ";}catch(e){}");
  }

  /// <summary>The window that opened this one.</summary>
  public HtmlWindow? Opener => _o.Dom.Window(_o.Generation, _o.Integer("try{return D.id(o.opener);}catch(e){return 0;}"));

  /// <summary>The window holding this frame; the window itself for the top one.</summary>
  public HtmlWindow? Parent => _o.Dom.Window(_o.Generation, _o.Integer("return D.id(o.parent);"));

  /// <summary>Where the window is on the screen.</summary>
  public Point Position {
    get {
      var at = HtmlDom.ReadIds(_o.Run("try{return [Math.round(o.screenX),Math.round(o.screenY)];}catch(e){return [0,0];}"));
      return at.Length == 2 ? new(at[0], at[1]) : Point.Empty;
    }
  }

  /// <summary>The window's outer size; setting it resizes the window as the page may.</summary>
  public Size Size {
    get {
      var size = HtmlDom.ReadIds(_o.Run("try{return [Math.round(o.outerWidth),Math.round(o.outerHeight)];}catch(e){return [0,0];}"));
      return size.Length == 2 ? new(size[0], size[1]) : Size.Empty;
    }
    set => this.ResizeTo(value);
  }

  /// <summary>The text the page shows as its status (<c>window.status</c>).</summary>
  public string StatusBarText {
    get => _o.String("try{return o.status;}catch(e){return '';}");
    set => _o.Do("try{o.status=" + HtmlRef.Text(value) + ";}catch(e){}");
  }

  /// <summary>The window's address.</summary>
  public Uri? Url => Uri.TryCreate(_o.String("try{return o.location.href;}catch(e){return '';}"), UriKind.Absolute, out var url) ? url : null;

  /// <summary>The <c>frame</c> or <c>iframe</c> element holding this window; <see langword="null"/> for the top one.</summary>
  public HtmlElement? WindowFrameElement => _o.Element("(function(){try{return o.frameElement;}catch(e){return null;}})()");

  /// <summary>Shows the page's message box with <paramref name="message"/> and waits until it is closed.</summary>
  public void Alert(string message) => this.Dialog("o.alert(" + HtmlRef.Text(message) + ");return null;");

  /// <summary>Raises <paramref name="eventHandler"/> for the page's <paramref name="eventName"/> events (<c>onload</c> or <c>load</c>).</summary>
  public void AttachEventHandler(string eventName, EventHandler eventHandler) => _o.Listen(this, HtmlRef.EventType(eventName), eventHandler, true);

  /// <summary>Closes the window, where the page may.</summary>
  public void Close() => _o.Do("o.close()");

  /// <summary>Shows the page's confirmation box with <paramref name="message"/>; whether OK was chosen.</summary>
  public bool Confirm(string message) => HtmlDom.ReadBool(this.Dialog("return !!o.confirm(" + HtmlRef.Text(message) + ");"));

  /// <summary>Stops raising a handler <see cref="AttachEventHandler"/> attached.</summary>
  public void DetachEventHandler(string eventName, EventHandler eventHandler) => _o.Listen(this, HtmlRef.EventType(eventName), eventHandler, false);

  /// <summary>Gives the window the input focus.</summary>
  public void Focus() => _o.Do("o.focus()");

  /// <summary>Moves the window to <paramref name="point"/> on the screen, as far as the page may.</summary>
  public void MoveTo(Point point) => this.MoveTo(point.X, point.Y);

  /// <summary>Moves the window to (<paramref name="x"/>, <paramref name="y"/>) on the screen, as far as the page may.</summary>
  public void MoveTo(int x, int y) => _o.Do("o.moveTo(" + HtmlDom.Number(x) + "," + HtmlDom.Number(y) + ")");

  /// <summary>Loads <paramref name="url"/> in the window.</summary>
  public void Navigate(Uri url) => this.Navigate(url?.ToString() ?? throw new ArgumentNullException(nameof(url)));

  /// <summary>Loads <paramref name="urlString"/> in the window.</summary>
  public void Navigate(string urlString) => _o.Do("o.location.href=" + HtmlRef.Text(urlString));

  /// <summary>Opens <paramref name="url"/> in the window or frame <paramref name="target"/> with the <c>window.open</c> <paramref name="windowOptions"/>.</summary>
  public HtmlWindow? Open(Uri url, string target, string windowOptions, bool replaceEntry)
    => this.Open(url?.ToString() ?? throw new ArgumentNullException(nameof(url)), target, windowOptions, replaceEntry);

  /// <summary>Opens <paramref name="urlString"/> in the window or frame <paramref name="target"/> with the <c>window.open</c> <paramref name="windowOptions"/>.</summary>
  /// <remarks>A new window is the view's <see cref="WebView.NewWindow"/> request; <paramref name="replaceEntry"/> is not passed, as <c>window.open</c> has no such argument any more.</remarks>
  public HtmlWindow? Open(string urlString, string target, string windowOptions, bool replaceEntry)
    => _o.Dom.Window(_o.Generation, _o.Integer("return D.id(o.open(" + HtmlRef.Text(urlString) + "," + HtmlRef.Text(target) + "," + HtmlRef.Text(windowOptions) + "));"));

  /// <summary>Opens <paramref name="url"/> in a new window.</summary>
  public HtmlWindow? OpenNew(Uri url, string windowOptions) => this.Open(url, "_blank", windowOptions, false);

  /// <summary>Opens <paramref name="urlString"/> in a new window.</summary>
  public HtmlWindow? OpenNew(string urlString, string windowOptions) => this.Open(urlString, "_blank", windowOptions, false);

  /// <summary>Shows the page's input box with <paramref name="message"/> and <paramref name="defaultInputValue"/>; the text entered, or <see langword="null"/> when cancelled.</summary>
  public string? Prompt(string message, string defaultInputValue)
    => HtmlDom.ReadString(this.Dialog("var v=o.prompt(" + HtmlRef.Text(message) + "," + HtmlRef.Text(defaultInputValue) + ");return v==null?null:String(v);"));

  /// <summary>Takes the input focus away from the window.</summary>
  public void RemoveFocus() => _o.Do("o.blur()");

  /// <summary>Resizes the window to <paramref name="size"/>, as far as the page may.</summary>
  public void ResizeTo(Size size) => this.ResizeTo(size.Width, size.Height);

  /// <summary>Resizes the window, as far as the page may.</summary>
  public void ResizeTo(int width, int height) => _o.Do("o.resizeTo(" + HtmlDom.Number(width) + "," + HtmlDom.Number(height) + ")");

  /// <summary>Scrolls the document to <paramref name="point"/>.</summary>
  public void ScrollTo(Point point) => this.ScrollTo(point.X, point.Y);

  /// <summary>Scrolls the document to (<paramref name="x"/>, <paramref name="y"/>).</summary>
  public void ScrollTo(int x, int y) => _o.Do("o.scrollTo(" + HtmlDom.Number(x) + "," + HtmlDom.Number(y) + ")");

  /// <summary>A script of the page raised an error the page did not handle.</summary>
  public event EventHandler<HtmlElementErrorEventArgs>? Error { add => _o.Listen(this, "error", value, true); remove => _o.Listen(this, "error", value, false); }

  /// <summary>The window got the focus.</summary>
  public event EventHandler<HtmlElementEventArgs>? GotFocus { add => _o.Listen(this, "focus", value, true); remove => _o.Listen(this, "focus", value, false); }

  /// <summary>The window's document finished loading.</summary>
  public event EventHandler<HtmlElementEventArgs>? Load { add => _o.Listen(this, "load", value, true); remove => _o.Listen(this, "load", value, false); }

  /// <summary>The window lost the focus.</summary>
  public event EventHandler<HtmlElementEventArgs>? LostFocus { add => _o.Listen(this, "blur", value, true); remove => _o.Listen(this, "blur", value, false); }

  /// <summary>The window was resized.</summary>
  public event EventHandler<HtmlElementEventArgs>? Resize { add => _o.Listen(this, "resize", value, true); remove => _o.Listen(this, "resize", value, false); }

  /// <summary>The window's document was scrolled.</summary>
  public event EventHandler<HtmlElementEventArgs>? Scroll { add => _o.Listen(this, "scroll", value, true); remove => _o.Listen(this, "scroll", value, false); }

  /// <summary>The window's document is being unloaded; the page may be gone before the host hears of it.</summary>
  public event EventHandler<HtmlElementEventArgs>? Unload { add => _o.Listen(this, "unload", value, true); remove => _o.Listen(this, "unload", value, false); }

  /// <summary>Whether both stand for the same window.</summary>
  public static bool operator ==(HtmlWindow? left, HtmlWindow? right) => left is null ? right is null : right is not null && left._o == right._o;

  /// <summary>Whether they stand for different windows.</summary>
  public static bool operator !=(HtmlWindow? left, HtmlWindow? right) => !(left == right);

  /// <inheritdoc/>
  public override bool Equals(object? obj) => obj is HtmlWindow other && other._o == _o;

  /// <inheritdoc/>
  public override int GetHashCode() => _o.GetHashCode();

  /// <summary>Runs a script that shows one of the page's dialogs, waiting as long as the user takes.</summary>
  private string Dialog(string body) {
    var timeout = PageScript.Timeout;
    PageScript.Timeout = Timeout.InfiniteTimeSpan;
    try {
      return _o.Run(body);
    } finally {
      PageScript.Timeout = timeout;
    }
  }
}

/// <summary>A window's history, as WinForms' <c>System.Windows.Forms.HtmlHistory</c>.</summary>
public sealed class HtmlHistory : IDisposable {
  private readonly HtmlRef _o;

  internal HtmlHistory(HtmlRef window) => _o = window;

  /// <summary>How many entries the history has.</summary>
  public int Length => _o.Integer("return o.history.length;");

  /// <summary>Goes <paramref name="numberBack"/> entries back.</summary>
  public void Back(int numberBack) {
    if (numberBack > 0)
      this.Go(-numberBack);
  }

  /// <summary>Goes <paramref name="numberForward"/> entries forward.</summary>
  public void Forward(int numberForward) {
    if (numberForward > 0)
      this.Go(numberForward);
  }

  /// <summary>Goes <paramref name="relativePosition"/> entries back (negative) or forward.</summary>
  public void Go(int relativePosition) => _o.Do("o.history.go(" + HtmlDom.Number(relativePosition) + ")");

  /// <summary>Loads <paramref name="url"/> in the window.</summary>
  public void Go(Uri url) => this.Go(url?.ToString() ?? throw new ArgumentNullException(nameof(url)));

  /// <summary>Loads <paramref name="urlString"/> in the window.</summary>
  public void Go(string urlString) => _o.Do("o.location.href=" + HtmlRef.Text(urlString));

  /// <summary>Does nothing: the history holds nothing of the host's.</summary>
  public void Dispose() { }
}

/// <summary>The frames of a window, as WinForms' <c>System.Windows.Forms.HtmlWindowCollection</c>: a snapshot taken when it was asked for.</summary>
public sealed class HtmlWindowCollection : IReadOnlyList<HtmlWindow>, ICollection {
  private readonly HtmlDom _dom;
  private readonly int _generation;
  private readonly int[] _ids;

  internal HtmlWindowCollection(HtmlDom dom, int generation, int[] ids) => (_dom, _generation, _ids) = (dom, generation, ids);

  /// <summary>How many frames there are.</summary>
  public int Count => _ids.Length;

  /// <summary>The frame at <paramref name="index"/>.</summary>
  public HtmlWindow this[int index] => _dom.Window(_generation, _ids[index]) ?? throw new ArgumentOutOfRangeException(nameof(index));

  /// <summary>The frame named <paramref name="windowId"/>, or <see langword="null"/>.</summary>
  public HtmlWindow? this[string windowId] {
    get {
      foreach (var window in this)
        if (window.Name == windowId)
          return window;

      return null;
    }
  }

  bool ICollection.IsSynchronized => false;

  object ICollection.SyncRoot => this;

  void ICollection.CopyTo(Array array, int index) {
    foreach (var window in this)
      array.SetValue(window, index++);
  }

  /// <inheritdoc/>
  public IEnumerator<HtmlWindow> GetEnumerator() {
    for (var i = 0; i < _ids.Length; ++i)
      yield return this[i];
  }

  IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();
}

/// <summary>Elements of a page, as WinForms' <c>System.Windows.Forms.HtmlElementCollection</c>: a snapshot taken when it was asked for.</summary>
public sealed class HtmlElementCollection : IReadOnlyList<HtmlElement>, ICollection {
  private readonly HtmlDom _dom;
  private readonly int _generation;
  private readonly int[] _ids;

  internal HtmlElementCollection(HtmlDom dom, int generation, int[] ids) => (_dom, _generation, _ids) = (dom, generation, ids);

  /// <summary>How many elements there are.</summary>
  public int Count => _ids.Length;

  /// <summary>The element at <paramref name="index"/>.</summary>
  public HtmlElement this[int index] => _dom.Element(_generation, _ids[index]) ?? throw new ArgumentOutOfRangeException(nameof(index));

  /// <summary>The first element whose id or name is <paramref name="elementId"/>, or <see langword="null"/>.</summary>
  public HtmlElement? this[string elementId] {
    get {
      foreach (var element in this)
        if (element.Id == elementId || element.Name == elementId)
          return element;

      return null;
    }
  }

  bool ICollection.IsSynchronized => false;

  object ICollection.SyncRoot => this;

  /// <summary>The elements whose <c>name</c> is <paramref name="name"/>.</summary>
  public HtmlElementCollection GetElementsByName(string name) {
    var ids = new List<int>();
    for (var i = 0; i < _ids.Length; ++i)
      if (this[i].Name == name)
        ids.Add(_ids[i]);

    return new(_dom, _generation, [.. ids]);
  }

  void ICollection.CopyTo(Array array, int index) {
    foreach (var element in this)
      array.SetValue(element, index++);
  }

  /// <inheritdoc/>
  public IEnumerator<HtmlElement> GetEnumerator() {
    for (var i = 0; i < _ids.Length; ++i)
      yield return this[i];
  }

  IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();
}

/// <summary>A DOM event of a page, as WinForms' <c>System.Windows.Forms.HtmlElementEventArgs</c>.</summary>
/// <remarks>
/// The engines hand the host an event after the page's own handlers ran, so <see cref="ReturnValue"/> and
/// <see cref="BubbleEvent"/> can be set but neither cancels the default action nor stops the event.
/// </remarks>
public sealed class HtmlElementEventArgs : EventArgs {
  internal HtmlElementEventArgs(string eventType, bool alt, bool ctrl, bool shift, int key, MouseButtons buttons,
      Point client, Point offset, Point page, HtmlElement? from, HtmlElement? to) {
    this.EventType = eventType;
    (this.AltKeyPressed, this.CtrlKeyPressed, this.ShiftKeyPressed) = (alt, ctrl, shift);
    this.KeyPressedCode = key;
    this.MouseButtonsPressed = buttons;
    (this.ClientMousePosition, this.OffsetMousePosition, this.MousePosition) = (client, offset, page);
    (this.FromElement, this.ToElement) = (from, to);
  }

  /// <summary>Whether Alt was down.</summary>
  public bool AltKeyPressed { get; }

  /// <summary>Whether the event goes on to the elements around; setting it has no effect (see the remarks).</summary>
  public bool BubbleEvent { get; set; } = true;

  /// <summary>The pointer's position in the window's client area.</summary>
  public Point ClientMousePosition { get; }

  /// <summary>Whether Ctrl was down.</summary>
  public bool CtrlKeyPressed { get; }

  /// <summary>The DOM event's type, such as <c>click</c>.</summary>
  public string EventType { get; }

  /// <summary>The element the pointer came from (mouse events).</summary>
  public HtmlElement? FromElement { get; }

  /// <summary>The key's code (key events).</summary>
  public int KeyPressedCode { get; }

  /// <summary>The mouse buttons that were down.</summary>
  public MouseButtons MouseButtonsPressed { get; }

  /// <summary>The pointer's position in the document (<c>pageX</c>, <c>pageY</c>).</summary>
  public Point MousePosition { get; }

  /// <summary>The pointer's position in the element the event happened on.</summary>
  public Point OffsetMousePosition { get; }

  /// <summary>Whether the page's default action goes ahead; setting it has no effect (see the remarks).</summary>
  public bool ReturnValue { get; set; } = true;

  /// <summary>Whether Shift was down.</summary>
  public bool ShiftKeyPressed { get; }

  /// <summary>The element the pointer went to (mouse events).</summary>
  public HtmlElement? ToElement { get; }
}

/// <summary>A script error of a page, as WinForms' <c>System.Windows.Forms.HtmlElementErrorEventArgs</c>.</summary>
/// <remarks>The error has already gone to the page's console when the host hears of it, so <see cref="Handled"/> has no effect.</remarks>
public sealed class HtmlElementErrorEventArgs : EventArgs {
  internal HtmlElementErrorEventArgs(string description, int lineNumber, string url) {
    this.Description = description;
    this.LineNumber = lineNumber;
    this.Url = Uri.TryCreate(url, UriKind.Absolute, out var address) ? address : null;
  }

  /// <summary>The error's message.</summary>
  public string Description { get; }

  /// <summary>Whether the host handled the error; setting it has no effect (see the remarks).</summary>
  public bool Handled { get; set; }

  /// <summary>The line of the script the error came from.</summary>
  public int LineNumber { get; }

  /// <summary>The address of the script the error came from.</summary>
  public Uri? Url { get; }
}
