using System.Drawing;

namespace Hawkynt.NativeForms.WinForms;

/// <summary>Where <see cref="HtmlElement.InsertAdjacentElement"/> puts an element, as WinForms' <c>System.Windows.Forms.HtmlElementInsertionOrientation</c>.</summary>
public enum HtmlElementInsertionOrientation {
  /// <summary>Before the element.</summary>
  BeforeBegin = 0,

  /// <summary>Inside the element, before its first child.</summary>
  AfterBegin = 1,

  /// <summary>Inside the element, after its last child.</summary>
  BeforeEnd = 2,

  /// <summary>After the element.</summary>
  AfterEnd = 3,
}

/// <summary>
/// An element of a page, as WinForms' <c>System.Windows.Forms.HtmlElement</c>: reading and changing it runs a script
/// in the page and waits for its answer; its events arrive after the page's own handlers ran.
/// </summary>
public sealed class HtmlElement {
  private readonly HtmlRef _o;

  internal HtmlElement(HtmlDom dom, int generation, int id) => _o = new(dom, generation, id);

  /// <summary>Every element inside this one, at any depth.</summary>
  public HtmlElementCollection All => _o.Elements("o.getElementsByTagName('*')");

  /// <summary>The element's children.</summary>
  public HtmlElementCollection Children => _o.Elements("o.children");

  /// <summary>Whether the element can hold others: not a void element such as <c>img</c>, <c>input</c> or <c>br</c>.</summary>
  public bool CanHaveChildren
    => !_o.Boolean("return /^(AREA|BASE|BR|COL|EMBED|HR|IMG|INPUT|LINK|META|PARAM|SOURCE|TRACK|WBR)$/.test(o.tagName);");

  /// <summary>The element's client area: its borders' widths and the size inside them.</summary>
  public Rectangle ClientRectangle => this.Rect("o.clientLeft,o.clientTop,o.clientWidth,o.clientHeight");

  /// <summary>The document the element belongs to.</summary>
  public HtmlDocument? Document => _o.Dom.Document(_o.Generation, HtmlDom.ReadInt(_o.Run("return D.id(o.ownerDocument);")));

  /// <summary>Whether the element takes input (not <c>disabled</c>).</summary>
  public bool Enabled {
    get => !_o.Boolean("return !!o.disabled;");
    set => _o.Do("o.disabled=" + (value ? "false" : "true"));
  }

  /// <summary>The element's first child element.</summary>
  public HtmlElement? FirstChild => _o.Element("o.firstElementChild");

  /// <summary>The element's <c>id</c>.</summary>
  public string Id {
    get => _o.String("return o.id;");
    set => _o.Do("o.id=" + HtmlRef.Text(value));
  }

  /// <summary>The markup inside the element.</summary>
  public string InnerHtml {
    get => _o.String("return o.innerHTML;");
    set => _o.Do("o.innerHTML=" + HtmlRef.Text(value));
  }

  /// <summary>The text inside the element.</summary>
  public string InnerText {
    get => _o.String("return o.innerText;");
    set => _o.Do("o.innerText=" + HtmlRef.Text(value));
  }

  /// <summary>The element's <c>name</c> attribute.</summary>
  public string Name {
    get => _o.String("return o.getAttribute('name')||'';");
    set => _o.Do("o.setAttribute('name'," + HtmlRef.Text(value) + ")");
  }

  /// <summary>The element after this one among its parent's children.</summary>
  public HtmlElement? NextSibling => _o.Element("o.nextElementSibling");

  /// <summary>The positioned ancestor <see cref="OffsetRectangle"/> is relative to.</summary>
  public HtmlElement? OffsetParent => _o.Element("o.offsetParent");

  /// <summary>The element's position and size relative to <see cref="OffsetParent"/>.</summary>
  public Rectangle OffsetRectangle => this.Rect("o.offsetLeft,o.offsetTop,o.offsetWidth,o.offsetHeight");

  /// <summary>The markup of the element and everything inside it.</summary>
  public string OuterHtml {
    get => _o.String("return o.outerHTML;");
    set => _o.Do("o.outerHTML=" + HtmlRef.Text(value));
  }

  /// <summary>The text of the element; setting it replaces the element with the text.</summary>
  public string OuterText {
    get => _o.String("return o.outerText!==undefined?o.outerText:o.innerText;");
    set => _o.Do("if('outerText' in o)o.outerText=" + HtmlRef.Text(value) + ";else o.replaceWith(" + HtmlRef.Text(value) + ")");
  }

  /// <summary>The element's parent element.</summary>
  public HtmlElement? Parent => _o.Element("o.parentElement");

  /// <summary>How far the element's content is scrolled to the left.</summary>
  public int ScrollLeft {
    get => _o.Integer("return o.scrollLeft;");
    set => _o.Do("o.scrollLeft=" + HtmlDom.Number(value));
  }

  /// <summary>The scrolled position and the full size of the element's content.</summary>
  public Rectangle ScrollRectangle => this.Rect("o.scrollLeft,o.scrollTop,o.scrollWidth,o.scrollHeight");

  /// <summary>How far the element's content is scrolled down.</summary>
  public int ScrollTop {
    get => _o.Integer("return o.scrollTop;");
    set => _o.Do("o.scrollTop=" + HtmlDom.Number(value));
  }

  /// <summary>The element's inline style, as CSS text.</summary>
  public string Style {
    get => _o.String("return o.style?o.style.cssText:'';");
    set => _o.Do("if(o.style)o.style.cssText=" + HtmlRef.Text(value));
  }

  /// <summary>The element's place in the tab order.</summary>
  public short TabIndex {
    get => (short)_o.Integer("return o.tabIndex;");
    set => _o.Do("o.tabIndex=" + HtmlDom.Number(value));
  }

  /// <summary>The element's tag name, in capitals for HTML.</summary>
  public string TagName => _o.String("return o.tagName;");

  /// <summary>Adds <paramref name="newElement"/> as the last child and returns it.</summary>
  public HtmlElement? AppendChild(HtmlElement newElement) {
    ArgumentNullException.ThrowIfNull(newElement);
    return _o.Element("o.appendChild(D.o(" + HtmlDom.Number(newElement.Key(_o.Dom, _o.Generation)) + "))");
  }

  /// <summary>Raises <paramref name="eventHandler"/> for the page's <paramref name="eventName"/> events (<c>onclick</c> or <c>click</c>).</summary>
  public void AttachEventHandler(string eventName, EventHandler eventHandler) => _o.Listen(this, HtmlRef.EventType(eventName), eventHandler, true);

  /// <summary>Stops raising a handler <see cref="AttachEventHandler"/> attached.</summary>
  public void DetachEventHandler(string eventName, EventHandler eventHandler) => _o.Listen(this, HtmlRef.EventType(eventName), eventHandler, false);

  /// <summary>Gives the element the input focus.</summary>
  public void Focus() => _o.Do("if(o.focus)o.focus()");

  /// <summary>The value of the attribute <paramref name="attributeName"/>; empty when the element has none.</summary>
  public string GetAttribute(string attributeName) => _o.String("var v=o.getAttribute(" + HtmlRef.Text(attributeName) + ");return v==null?'':v;");

  /// <summary>The elements inside this one with the tag <paramref name="tagName"/>.</summary>
  public HtmlElementCollection GetElementsByTagName(string tagName) => _o.Elements("o.getElementsByTagName(" + HtmlRef.Text(tagName) + ")");

  /// <summary>Puts <paramref name="newElement"/> before, into or after this element and returns it.</summary>
  public HtmlElement? InsertAdjacentElement(HtmlElementInsertionOrientation orient, HtmlElement newElement) {
    ArgumentNullException.ThrowIfNull(newElement);
    var where = orient switch {
      HtmlElementInsertionOrientation.BeforeBegin => "beforebegin",
      HtmlElementInsertionOrientation.AfterBegin => "afterbegin",
      HtmlElementInsertionOrientation.BeforeEnd => "beforeend",
      _ => "afterend",
    };
    return _o.Element("o.insertAdjacentElement('" + where + "',D.o(" + HtmlDom.Number(newElement.Key(_o.Dom, _o.Generation)) + "))");
  }

  /// <summary>Calls the element's method <paramref name="methodName"/> (or reads its property of that name).</summary>
  public object? InvokeMember(string methodName) => this.InvokeMember(methodName, []);

  /// <summary>Calls the element's method <paramref name="methodName"/> with <paramref name="parameter"/> (or reads its property of that name).</summary>
  /// <returns>A string, number, Boolean or <see langword="null"/>; an element comes back as an <see cref="HtmlElement"/>.</returns>
  public object? InvokeMember(string methodName, params object?[]? parameter)
    => _o.Dom.Value(_o.Generation, _o.Run(HtmlDom.Invoke(_o.Dom, _o.Generation, "o", methodName, parameter)));

  /// <summary>Raises the page's <paramref name="eventName"/> event (<c>onclick</c> or <c>click</c>) on the element.</summary>
  public void RaiseEvent(string eventName) {
    var type = HtmlRef.EventType(eventName);
    _o.Do(type == "click" ? "o.click()" : "o.dispatchEvent(new Event(" + HtmlRef.Text(type) + ",{bubbles:true,cancelable:true}))");
  }

  /// <summary>Takes the input focus away from the element.</summary>
  public void RemoveFocus() => _o.Do("if(o.blur)o.blur()");

  /// <summary>Scrolls the element into view, at the top of the area when <paramref name="alignWithTop"/>.</summary>
  public void ScrollIntoView(bool alignWithTop) => _o.Do("o.scrollIntoView(" + (alignWithTop ? "true" : "false") + ")");

  /// <summary>Sets the attribute <paramref name="attributeName"/> to <paramref name="value"/>.</summary>
  public void SetAttribute(string attributeName, string value) => _o.Do("o.setAttribute(" + HtmlRef.Text(attributeName) + "," + HtmlRef.Text(value) + ")");

  /// <summary>The element was clicked.</summary>
  public event EventHandler<HtmlElementEventArgs>? Click { add => _o.Listen(this, "click", value, true); remove => _o.Listen(this, "click", value, false); }

  /// <summary>The element was double-clicked.</summary>
  public event EventHandler<HtmlElementEventArgs>? DoubleClick { add => _o.Listen(this, "dblclick", value, true); remove => _o.Listen(this, "dblclick", value, false); }

  /// <summary>The element is being dragged.</summary>
  public event EventHandler<HtmlElementEventArgs>? Drag { add => _o.Listen(this, "drag", value, true); remove => _o.Listen(this, "drag", value, false); }

  /// <summary>A drag of the element ended.</summary>
  public event EventHandler<HtmlElementEventArgs>? DragEnd { add => _o.Listen(this, "dragend", value, true); remove => _o.Listen(this, "dragend", value, false); }

  /// <summary>Something dragged left the element.</summary>
  public event EventHandler<HtmlElementEventArgs>? DragLeave { add => _o.Listen(this, "dragleave", value, true); remove => _o.Listen(this, "dragleave", value, false); }

  /// <summary>Something is dragged over the element.</summary>
  public event EventHandler<HtmlElementEventArgs>? DragOver { add => _o.Listen(this, "dragover", value, true); remove => _o.Listen(this, "dragover", value, false); }

  /// <summary>The element is about to get the focus (<c>focusin</c>).</summary>
  public event EventHandler<HtmlElementEventArgs>? Focusing { add => _o.Listen(this, "focusin", value, true); remove => _o.Listen(this, "focusin", value, false); }

  /// <summary>The element got the focus.</summary>
  public event EventHandler<HtmlElementEventArgs>? GotFocus { add => _o.Listen(this, "focus", value, true); remove => _o.Listen(this, "focus", value, false); }

  /// <summary>A key went down over the element.</summary>
  public event EventHandler<HtmlElementEventArgs>? KeyDown { add => _o.Listen(this, "keydown", value, true); remove => _o.Listen(this, "keydown", value, false); }

  /// <summary>A character key was pressed over the element.</summary>
  public event EventHandler<HtmlElementEventArgs>? KeyPress { add => _o.Listen(this, "keypress", value, true); remove => _o.Listen(this, "keypress", value, false); }

  /// <summary>A key went up over the element.</summary>
  public event EventHandler<HtmlElementEventArgs>? KeyUp { add => _o.Listen(this, "keyup", value, true); remove => _o.Listen(this, "keyup", value, false); }

  /// <summary>The element is losing the focus (<c>focusout</c>).</summary>
  public event EventHandler<HtmlElementEventArgs>? LosingFocus { add => _o.Listen(this, "focusout", value, true); remove => _o.Listen(this, "focusout", value, false); }

  /// <summary>The element lost the focus.</summary>
  public event EventHandler<HtmlElementEventArgs>? LostFocus { add => _o.Listen(this, "blur", value, true); remove => _o.Listen(this, "blur", value, false); }

  /// <summary>A mouse button went down over the element.</summary>
  public event EventHandler<HtmlElementEventArgs>? MouseDown { add => _o.Listen(this, "mousedown", value, true); remove => _o.Listen(this, "mousedown", value, false); }

  /// <summary>The pointer entered the element.</summary>
  public event EventHandler<HtmlElementEventArgs>? MouseEnter { add => _o.Listen(this, "mouseenter", value, true); remove => _o.Listen(this, "mouseenter", value, false); }

  /// <summary>The pointer left the element.</summary>
  public event EventHandler<HtmlElementEventArgs>? MouseLeave { add => _o.Listen(this, "mouseleave", value, true); remove => _o.Listen(this, "mouseleave", value, false); }

  /// <summary>The pointer moved over the element.</summary>
  public event EventHandler<HtmlElementEventArgs>? MouseMove { add => _o.Listen(this, "mousemove", value, true); remove => _o.Listen(this, "mousemove", value, false); }

  /// <summary>The pointer came over the element or one inside it.</summary>
  public event EventHandler<HtmlElementEventArgs>? MouseOver { add => _o.Listen(this, "mouseover", value, true); remove => _o.Listen(this, "mouseover", value, false); }

  /// <summary>A mouse button went up over the element.</summary>
  public event EventHandler<HtmlElementEventArgs>? MouseUp { add => _o.Listen(this, "mouseup", value, true); remove => _o.Listen(this, "mouseup", value, false); }

  /// <summary>Whether both stand for the same element of the same document.</summary>
  public static bool operator ==(HtmlElement? left, HtmlElement? right) => left is null ? right is null : right is not null && left._o == right._o;

  /// <summary>Whether they stand for different elements.</summary>
  public static bool operator !=(HtmlElement? left, HtmlElement? right) => !(left == right);

  /// <inheritdoc/>
  public override bool Equals(object? obj) => obj is HtmlElement other && other._o == _o;

  /// <inheritdoc/>
  public override int GetHashCode() => _o.GetHashCode();

  /// <summary>The element's number, for a script of the same view and document; 0 (no object) otherwise.</summary>
  internal int Key(HtmlDom dom, int generation) => _o.Key(dom, generation);

  private Rectangle Rect(string values) {
    var numbers = HtmlDom.ReadIds(_o.Run("return [" + values + "].map(function(v){return Math.round(v||0);});"));
    return numbers.Length == 4 ? new(numbers[0], numbers[1], numbers[2], numbers[3]) : Rectangle.Empty;
  }
}
