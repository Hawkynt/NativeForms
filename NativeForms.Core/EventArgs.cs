using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>Carries the drawing surface and clip region to a paint handler. Valid only for the
/// duration of that paint: canvas peers reuse one instance across frames (via <see cref="Reset"/>)
/// so a steady-state repaint allocates nothing.</summary>
public partial class PaintEventArgs(IGraphics graphics, Rectangle clipRectangle) : EventArgs, IDisposable {
  /// <summary>The surface to draw on.</summary>
  public IGraphics Graphics { get; private set; } = graphics;

  /// <summary>The region that needs repainting; drawing may be clipped to it.</summary>
  public Rectangle ClipRectangle { get; private set; } = clipRectangle;

  /// <summary>Rebinds the instance to the next paint's surface and clip — the peer-side reuse hook.</summary>
  internal void Reset(IGraphics graphics, Rectangle clipRectangle) {
    this.Graphics = graphics;
    this.ClipRectangle = clipRectangle;
  }

  /// <summary>Does nothing: the arguments borrow <see cref="Graphics"/> from whoever made them, who disposes it,
  /// so <c>using (var e = new PaintEventArgs(g, rectangle))</c> reads as in Windows Forms and leaves <c>g</c> usable.</summary>
  public void Dispose() {
    this.Dispose(true);
    GC.SuppressFinalize(this);
  }

  /// <summary>What <see cref="Dispose()"/> runs, for derived arguments that own something; the base does nothing.</summary>
  /// <param name="disposing">Always <see langword="true"/>: there is no finalizer.</param>
  protected virtual void Dispose(bool disposing) { }
}

/// <summary>Names the part of a control an <see cref="Control.Invalidate()"/> asked to repaint, matching
/// <c>System.Windows.Forms.InvalidateEventArgs</c>. Like <see cref="PaintEventArgs"/>, the instance the toolkit
/// raises is reused for the next invalidation: keep <see cref="InvalidRect"/>, not the arguments.</summary>
public sealed partial class InvalidateEventArgs(Rectangle invalidRect) : EventArgs {
  /// <summary>The part to repaint, in the control's client coordinates.</summary>
  public Rectangle InvalidRect { get; private set; } = invalidRect;

  /// <summary>Rebinds the instance to the next invalidation — the reuse hook.</summary>
  internal void Reset(Rectangle invalidRect) => this.InvalidRect = invalidRect;
}

/// <summary>Describes a mouse event, matching <c>System.Windows.Forms.MouseEventArgs</c> plus the
/// modifier keys held at the time — multi-selection gestures (Ctrl/Shift+click) and
/// Shift+wheel scrolling need them.</summary>
public partial class MouseEventArgs(MouseButtons button, int x, int y, int delta, KeyModifiers modifiers, int clicks) : EventArgs {
  /// <summary>An ordinary single press, click or move.</summary>
  /// <remarks>
  /// Spelled out rather than left to a default on <c>clicks</c>, because a default is a compile-time
  /// convenience and this is a runtime contract: a backend assembly built before <see cref="Clicks"/>
  /// existed calls a five-argument constructor, and giving the sixth parameter a default would have
  /// left only a six-argument one in the metadata. Every such backend — every one not rebuilt in the
  /// same release — would then throw <see cref="MissingMethodException"/> on its first mouse event.
  /// </remarks>
  public MouseEventArgs(MouseButtons button, int x, int y, int delta, KeyModifiers modifiers = KeyModifiers.None)
      : this(button, x, y, delta, modifiers, 1) {
  }

  /// <summary>A mouse event as Windows Forms' constructor takes it, the click count second.</summary>
  public MouseEventArgs(MouseButtons button, int clicks, int x, int y, int delta)
      : this(button, x, y, delta, KeyModifiers.None, clicks) {
  }

  /// <summary>The button that changed state (or <see cref="MouseButtons.None"/> for moves).</summary>
  public MouseButtons Button { get; } = button;

  /// <summary>The keyboard modifier flags held while the event happened.</summary>
  public KeyModifiers Modifiers { get; } = modifiers;

  /// <summary>The x-coordinate in the control's client space.</summary>
  public int X { get; } = x;

  /// <summary>The y-coordinate in the control's client space.</summary>
  public int Y { get; } = y;

  /// <summary>The signed wheel delta (0 for non-wheel events).</summary>
  public int Delta { get; } = delta;

  /// <summary>
  /// How many clicks this press completes: 1 for an ordinary press, 2 for the second of a double
  /// click, 3 for a triple.
  /// </summary>
  /// <remarks>
  /// GTK reports a double click as a third event — <c>press, release, press, GDK_2BUTTON_PRESS,
  /// release</c> — where the last is a summary of the two that already arrived rather than a press
  /// of its own. It is forwarded, because controls like <see cref="Ribbon"/> rely on receiving it,
  /// but it says so here: a control that acts once per press (a spinner arrow, say) can skip the
  /// echo instead of counting a double click as three. Backends that report each press exactly once
  /// leave this at 1 throughout, so a control reading it behaves the same everywhere.
  /// </remarks>
  public int Clicks { get; } = clicks;

  /// <summary>Whether Shift was held.</summary>
  public bool Shift => (this.Modifiers & KeyModifiers.Shift) != 0;

  /// <summary>Whether Control was held.</summary>
  public bool Control => (this.Modifiers & KeyModifiers.Control) != 0;

  /// <summary>Whether Alt was held.</summary>
  public bool Alt => (this.Modifiers & KeyModifiers.Alt) != 0;

  /// <summary>The pointer location.</summary>
  public Point Location => new(this.X, this.Y);
}

/// <summary>
/// A mouse event a handler can mark handled, as Windows Forms' <c>System.Windows.Forms.HandledMouseEventArgs</c>: an
/// owner-drawn control's <see cref="Control.MouseWheel"/> arrives as one, so a handler that casts to it and sets
/// <see cref="Handled"/>, as WinForms code does to keep a scrolling parent from scrolling too, works unchanged.
/// </summary>
public partial class HandledMouseEventArgs : MouseEventArgs {
  /// <summary>Arguments that start unhandled, in WinForms' argument order.</summary>
  /// <param name="button">The button that changed state.</param>
  /// <param name="clicks">How many clicks the press completes.</param>
  /// <param name="x">The x-coordinate in the control's client space.</param>
  /// <param name="y">The y-coordinate in the control's client space.</param>
  /// <param name="delta">The signed wheel delta.</param>
  public HandledMouseEventArgs(MouseButtons button, int clicks, int x, int y, int delta) : this(button, clicks, x, y, delta, false) { }

  /// <summary>Arguments that start as <paramref name="defaultHandledValue"/>, in WinForms' argument order.</summary>
  /// <param name="button">The button that changed state.</param>
  /// <param name="clicks">How many clicks the press completes.</param>
  /// <param name="x">The x-coordinate in the control's client space.</param>
  /// <param name="y">The y-coordinate in the control's client space.</param>
  /// <param name="delta">The signed wheel delta.</param>
  /// <param name="defaultHandledValue">What <see cref="Handled"/> starts as.</param>
  public HandledMouseEventArgs(MouseButtons button, int clicks, int x, int y, int delta, bool defaultHandledValue)
      : base(button, x, y, delta, KeyModifiers.None, clicks) => this.Handled = defaultHandledValue;

  /// <summary>Copies <paramref name="e"/>, its modifier keys included, at <paramref name="x"/>.</summary>
  internal HandledMouseEventArgs(MouseEventArgs e, int x) : base(e.Button, x, e.Y, e.Delta, e.Modifiers, e.Clicks) { }

  /// <summary>Whether a handler took the event, so nothing else acts on it.</summary>
  public bool Handled { get; set; }

  /// <summary>Whether the control has no use of its own for the wheel, so the container around it gets the turn.</summary>
  internal bool PassedOn { get; set; }
}

/// <summary>Describes a key-down/up event.</summary>
public sealed partial class KeyEventArgs(Keys keyCode, KeyModifiers modifiers) : EventArgs {
  private bool _suppressKeyPress;

  /// <summary>
  /// Creates the arguments from a key code combined with its modifier bits (<c>Keys.Control | Keys.S</c>), as
  /// <c>System.Windows.Forms.KeyEventArgs(Keys)</c> takes them.
  /// </summary>
  public KeyEventArgs(Keys keyData) : this(keyData & Keys.KeyCode, ModifiersOf(keyData)) { }

  /// <summary>The modifier flags of a key data value's <see cref="Keys.Shift"/>, <see cref="Keys.Control"/> and <see cref="Keys.Alt"/> bits.</summary>
  private static KeyModifiers ModifiersOf(Keys keyData)
      => ((keyData & Keys.Shift) != 0 ? KeyModifiers.Shift : KeyModifiers.None)
         | ((keyData & Keys.Control) != 0 ? KeyModifiers.Control : KeyModifiers.None)
         | ((keyData & Keys.Alt) != 0 ? KeyModifiers.Alt : KeyModifiers.None);

  /// <summary>The virtual key.</summary>
  public Keys KeyCode { get; } = keyCode;

  /// <summary>The active modifier flags.</summary>
  public KeyModifiers Modifiers { get; } = modifiers;

  /// <summary>Whether Shift was held.</summary>
  public bool Shift => (this.Modifiers & KeyModifiers.Shift) != 0;

  /// <summary>Whether Control was held.</summary>
  public bool Control => (this.Modifiers & KeyModifiers.Control) != 0;

  /// <summary>Whether Alt was held.</summary>
  public bool Alt => (this.Modifiers & KeyModifiers.Alt) != 0;

  /// <summary>The key code combined with the active modifier bits — the shape shortcut chords
  /// (<c>Keys.Control | Keys.S</c>) are declared and compared in.</summary>
  public Keys KeyData
      => this.KeyCode
         | (this.Shift ? Keys.Shift : Keys.None)
         | (this.Control ? Keys.Control : Keys.None)
         | (this.Alt ? Keys.Alt : Keys.None);

  /// <summary>Set by a handler to indicate the key was consumed.</summary>
  public bool Handled { get; set; }

  /// <summary>
  /// Whether a platform widget reported the key and acts on it itself once the core has left it unhandled, so the
  /// painted control's own key handling must not run as well.
  /// </summary>
  internal bool IsWidgetKey { get; set; }

  /// <summary>
  /// Whether the character the key types is dropped too: the <see cref="Control.KeyPress"/> that would follow does not
  /// fire and the control does not see the character. Setting it sets <see cref="Handled"/> to the same value, as in
  /// WinForms; <see cref="Handled"/> alone keeps the character.
  /// </summary>
  public bool SuppressKeyPress {
    get => _suppressKeyPress;
    set {
      _suppressKeyPress = value;
      this.Handled = value;
    }
  }
}

/// <summary>Describes a key previewed by <see cref="Control.PreviewKeyDown"/> before the form's
/// dialog-key chain sees it. Setting <see cref="IsInputKey"/> claims the key for the control.</summary>
public sealed partial class PreviewKeyDownEventArgs(Keys keyData) : EventArgs {
  /// <summary>The key code combined with the modifier bits.</summary>
  public Keys KeyData { get; } = keyData;

  /// <summary>The key code without modifiers.</summary>
  public Keys KeyCode => this.KeyData & Keys.KeyCode;

  /// <summary>The key code as a number, as <c>System.Windows.Forms.PreviewKeyDownEventArgs.KeyValue</c>.</summary>
  public int KeyValue => (int)this.KeyCode;

  /// <summary>The modifier bits (<see cref="Keys.Shift"/>, <see cref="Keys.Control"/>, <see cref="Keys.Alt"/>).</summary>
  public Keys Modifiers => this.KeyData & Keys.Modifiers;

  /// <summary>Whether Shift was held.</summary>
  public bool Shift => (this.KeyData & Keys.Shift) != 0;

  /// <summary>Whether Control was held.</summary>
  public bool Control => (this.KeyData & Keys.Control) != 0;

  /// <summary>Whether Alt was held.</summary>
  public bool Alt => (this.KeyData & Keys.Alt) != 0;

  /// <summary>Set to <see langword="true"/> to claim the key as ordinary input: the form's dialog-key
  /// chain (Tab navigation, Enter → AcceptButton, Escape → CancelButton, shortcuts, mnemonics) skips it
  /// and the control's <see cref="Control.KeyDown"/> receives it.</summary>
  public bool IsInputKey { get; set; }
}

/// <summary>
/// Carries the link a <see cref="RichTextBox"/> user activated; see <see cref="RichTextBox.LinkClicked"/>: its text and
/// where it is in the document.
/// </summary>
public sealed partial class LinkClickedEventArgs(string linkText, int linkStart, int linkLength) : EventArgs {
  /// <summary>Carries a link without its place in the document (<see cref="LinkStart"/> and <see cref="LinkLength"/> 0).</summary>
  public LinkClickedEventArgs(string linkText) : this(linkText, 0, 0) { }

  /// <summary>The link's text as it appears in the document (for URLs, the URL itself).</summary>
  public string LinkText { get; } = linkText;

  /// <summary>The index of the link's first character in the document's text.</summary>
  public int LinkStart { get; } = linkStart;

  /// <summary>The number of characters the link spans.</summary>
  public int LinkLength { get; } = linkLength;
}

/// <summary>Carries the size a <see cref="RichTextBox"/> document now needs; see <see cref="RichTextBox.ContentsResized"/>.</summary>
public sealed partial class ContentsResizedEventArgs(Rectangle newRectangle) : EventArgs {
  /// <summary>The document's extent at the view's origin: the box's width and the height the text takes, in pixels.</summary>
  public Rectangle NewRectangle { get; } = newRectangle;
}

/// <summary>
/// Describes an imminent <see cref="Form"/> close, matching
/// <c>System.Windows.Forms.FormClosingEventArgs</c>: the <see cref="CloseReason"/> says who asked,
/// and setting <see cref="System.ComponentModel.CancelEventArgs.Cancel"/> vetoes the close.
/// </summary>
public sealed partial class FormClosingEventArgs(CloseReason closeReason) : System.ComponentModel.CancelEventArgs {
  /// <summary>Creates the arguments with <see cref="System.ComponentModel.CancelEventArgs.Cancel"/> already set to <paramref name="cancel"/>.</summary>
  public FormClosingEventArgs(CloseReason closeReason, bool cancel) : this(closeReason) => this.Cancel = cancel;

  /// <summary>Why the form is closing.</summary>
  public CloseReason CloseReason { get; } = closeReason;
}

/// <summary>Describes a character typed, matching <c>System.Windows.Forms.KeyPressEventArgs</c>.</summary>
public sealed partial class KeyPressEventArgs(char keyChar) : EventArgs {
  /// <summary>
  /// The character produced. A handler may replace it, as in WinForms: the handlers after it and the control's own
  /// <see cref="Control.OnKeyPress"/> see the new character.
  /// </summary>
  public char KeyChar { get; set; } = keyChar;

  /// <summary>Set by a handler to indicate the character was consumed.</summary>
  public bool Handled { get; set; }

  /// <summary>Whether a platform widget reported the character and acts on it itself (<see cref="KeyEventArgs.IsWidgetKey"/>).</summary>
  internal bool IsWidgetKey { get; init; }
}

/// <summary>
/// Describes a help request — F1 pressed while a control has the focus — matching
/// <c>System.Windows.Forms.HelpEventArgs</c>. The request starts at the focused control and moves up
/// its <see cref="Control.Parent"/> chain until a <see cref="Control.HelpRequested"/> handler takes it.
/// </summary>
public sealed partial class HelpEventArgs(Point mousePos) : EventArgs {
  /// <summary>
  /// Where help for the request belongs, in screen coordinates. A key press has no pointer to speak
  /// of, so this is the point just below the focused control's left edge — where
  /// <see cref="Help.ShowPopup"/> puts a help string so it reads as being about that control.
  /// </summary>
  public Point MousePos { get; } = mousePos;

  /// <summary>Whether a handler took the request; an untaken one moves on to the parent.</summary>
  public bool Handled { get; set; }
}

/// <summary>
/// Asks for the help an accessibility client reads for a control or a tool strip item, matching
/// <c>System.Windows.Forms.QueryAccessibilityHelpEventArgs</c>. <see cref="Control.QueryAccessibilityHelp"/>
/// is raised whenever a screen reader asks the control's <see cref="AccessibleObject.Help"/> or
/// <see cref="AccessibleObject.GetHelpTopic"/>, <see cref="ToolStripItem.QueryAccessibilityHelp"/> whenever it
/// asks for an item's help; a handler fills in what to answer. <see cref="HelpProvider"/>
/// answers it with the control's help string, keyword and its <see cref="HelpProvider.HelpNamespace"/>.
/// </summary>
public sealed partial class QueryAccessibilityHelpEventArgs : EventArgs {
  /// <summary>Creates the arguments with nothing filled in.</summary>
  public QueryAccessibilityHelpEventArgs() { }

  /// <summary>Creates the arguments with the given answers.</summary>
  public QueryAccessibilityHelpEventArgs(string? helpNamespace, string? helpString, string? helpKeyword) {
    this.HelpNamespace = helpNamespace;
    this.HelpString = helpString;
    this.HelpKeyword = helpKeyword;
  }

  /// <summary>The help file the topic is in, the file name <see cref="AccessibleObject.GetHelpTopic"/> answers.</summary>
  public string? HelpNamespace { get; set; }

  /// <summary>The help text itself, which <see cref="AccessibleObject.Help"/> answers.</summary>
  public string? HelpString { get; set; }

  /// <summary>The topic in <see cref="HelpNamespace"/>; a number here is the topic id <see cref="AccessibleObject.GetHelpTopic"/> answers.</summary>
  public string? HelpKeyword { get; set; }
}

/// <summary>
/// Names the child a <see cref="Control.ControlAdded"/> or <see cref="Control.ControlRemoved"/> event is
/// about, matching <c>System.Windows.Forms.ControlEventArgs</c>. Like <see cref="PaintEventArgs"/>, the
/// instance the toolkit raises is valid only while the handler runs: it is reused for the next child, so
/// adding a control costs no allocation. Keep <see cref="Control"/>, not the arguments.
/// </summary>
public sealed partial class ControlEventArgs(Control? control) : EventArgs {
  /// <summary>The child that joined or left the container.</summary>
  public Control? Control { get; private set; } = control;

  /// <summary>Rebinds the instance to the next child — the reuse hook.</summary>
  internal void Reset(Control? control) => this.Control = control;
}

/// <summary>
/// Describes a <see cref="Control.Layout"/> pass, matching <c>System.Windows.Forms.LayoutEventArgs</c>:
/// the control whose change asked for it and the property that changed, either of which may be
/// <see langword="null"/> when the pass has no single cause (a resumed layout, an explicit
/// <see cref="Control.PerformLayout()"/>).
/// </summary>
public sealed partial class LayoutEventArgs(Control? affectedControl, string? affectedProperty) : EventArgs {
  /// <summary>The control the change happened on: the container itself, or one of its children.</summary>
  public Control? AffectedControl { get; } = affectedControl;

  /// <summary>The name of the property that changed (<c>"Bounds"</c>, <c>"Dock"</c>, <c>"Parent"</c> …).</summary>
  public string? AffectedProperty { get; } = affectedProperty;

  /// <summary>The component the change happened on, as <c>System.Windows.Forms.LayoutEventArgs.AffectedComponent</c>:
  /// every layout here starts at a control, so this is <see cref="AffectedControl"/>.</summary>
  public object? AffectedComponent => this.AffectedControl;
}

/// <summary>
/// Describes a <see cref="Form"/> that closed, matching <c>System.Windows.Forms.FormClosedEventArgs</c>:
/// the <see cref="CloseReason"/> is the one its <see cref="Form.FormClosing"/> was raised with.
/// </summary>
public sealed partial class FormClosedEventArgs(CloseReason closeReason) : EventArgs {
  /// <summary>Why the form closed.</summary>
  public CloseReason CloseReason { get; } = closeReason;
}

/// <summary>
/// Describes a window that moved to a display of another DPI, matching
/// <c>System.Windows.Forms.DpiChangedEventArgs</c>. Setting
/// <see cref="System.ComponentModel.CancelEventArgs.Cancel"/> keeps the window at its current bounds
/// instead of moving it to <see cref="SuggestedRectangle"/>.
/// </summary>
public sealed partial class DpiChangedEventArgs(int deviceDpiOld, int deviceDpiNew, Rectangle suggestedRectangle) : System.ComponentModel.CancelEventArgs {
  /// <summary>The DPI of the display the window was on.</summary>
  public int DeviceDpiOld { get; } = deviceDpiOld;

  /// <summary>The DPI of the display the window is on now.</summary>
  public int DeviceDpiNew { get; } = deviceDpiNew;

  /// <summary>Where the platform suggests the window goes so it keeps its physical size, in screen coordinates; empty where it suggests none.</summary>
  public Rectangle SuggestedRectangle { get; } = suggestedRectangle;

  /// <inheritdoc/>
  public override string ToString() => $"was {this.DeviceDpiOld}, now {this.DeviceDpiNew}";
}

/// <summary>Describes a keyboard input language the user is switching to, matching <c>System.Windows.Forms.InputLanguageChangingEventArgs</c>; <see cref="System.ComponentModel.CancelEventArgs.Cancel"/> refuses it.</summary>
public sealed partial class InputLanguageChangingEventArgs(InputLanguage inputLanguage, bool sysCharSet) : System.ComponentModel.CancelEventArgs {
  /// <summary>The language asked for.</summary>
  public InputLanguage InputLanguage { get; } = inputLanguage ?? throw new ArgumentNullException(nameof(inputLanguage));

  /// <summary>The culture of the language asked for.</summary>
  public System.Globalization.CultureInfo Culture => this.InputLanguage.Culture;

  /// <summary>Whether the language's character set is the system's.</summary>
  public bool SysCharSet { get; } = sysCharSet;
}

/// <summary>Describes the keyboard input language the form switched to, matching <c>System.Windows.Forms.InputLanguageChangedEventArgs</c>.</summary>
public sealed partial class InputLanguageChangedEventArgs(InputLanguage inputLanguage, byte charSet) : EventArgs {
  /// <summary>The new language.</summary>
  public InputLanguage InputLanguage { get; } = inputLanguage ?? throw new ArgumentNullException(nameof(inputLanguage));

  /// <summary>The culture of the new language.</summary>
  public System.Globalization.CultureInfo Culture => this.InputLanguage.Culture;

  /// <summary>The character set of the new language (a Win32 <c>charset</c> value; 1, <c>DEFAULT_CHARSET</c>, where the platform reports none).</summary>
  public byte CharSet { get; } = charSet;
}
