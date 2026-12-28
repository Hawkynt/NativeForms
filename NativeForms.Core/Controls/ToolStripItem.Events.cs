using System.Drawing;

namespace Hawkynt.NativeForms;

// Where an item lives (its strip, its parent item, its slot) and the events the strip raises on it. An item
// owns no peer, so the hosting strip hit-tests the pointer and raises these with item-relative coordinates.
// Every slot shares the item's one sparse event list, made on the first subscription.
public abstract partial class ToolStripItem {
  private static readonly object _availableChangedEvent = new();
  private static readonly object _backColorChangedEvent = new();
  private static readonly object _foreColorChangedEvent = new();
  private static readonly object _displayStyleChangedEvent = new();
  private static readonly object _rightToLeftChangedEvent = new();
  private static readonly object _ownerChangedEvent = new();
  private static readonly object _selectedChangedEvent = new();
  private static readonly object _highlightedEvent = new();
  private static readonly object _locationChangedEvent = new();
  private static readonly object _commandChangedEvent = new();
  private static readonly object _commandParameterChangedEvent = new();
  private static readonly object _commandCanExecuteChangedEvent = new();
  private static readonly object _doubleClickEvent = new();
  private static readonly object _mouseDownEvent = new();
  private static readonly object _mouseUpEvent = new();
  private static readonly object _mouseMoveEvent = new();
  private static readonly object _mouseEnterEvent = new();
  private static readonly object _mouseLeaveEvent = new();
  private static readonly object _mouseHoverEvent = new();
  private static readonly object _paintEvent = new();
  private static readonly object _queryAccessibilityHelpEvent = new();

  /// <summary>
  /// The strip or drop-down hosting the item, or <see langword="null"/> while it is detached. Setting it moves the
  /// item to the end of that strip's <see cref="IToolStrip.Items"/>, as Windows Forms does; <see langword="null"/>
  /// takes it off its strip.
  /// </summary>
  public IToolStrip? Owner {
    get => this.Collection?.Host;
    set {
      if (ReferenceEquals(value, this.Owner))
        return;

      if (value is null)
        this.Collection?.Remove(this);
      else
        value.Items.Add(this);
    }
  }

  /// <summary>The drop-down item whose list this item is in, or <see langword="null"/> for an item on a
  /// strip, in a free-standing drop-down such as a context menu, or detached.</summary>
  public ToolStripItem? OwnerItem => this.Owner is ToolStripDropDown dropDown ? dropDown.OwnerItem : null;

  /// <summary>Whether the item is the highlighted one of its strip or open drop-down: under the pointer, or reached
  /// with the keyboard.</summary>
  public bool Selected => this.Owner switch {
    ToolStripBase strip => ReferenceEquals(strip.SelectedItem, this),
    ToolStripDropDown { Host: { } menu } => menu.IsHighlighted(this),
    _ => false,
  };

  /// <summary>Whether the item is being pressed right now.</summary>
  public bool Pressed => this.Owner is ToolStripBase strip && ReferenceEquals(strip.PressedItem, this);

  /// <summary>The item's slot on its strip after the last layout pass, in the strip's coordinates; empty
  /// while it is not on a strip, in the overflow or not placed.</summary>
  public Rectangle Bounds => this.LayoutStrip is { } strip ? strip.ItemBounds(this) : Rectangle.Empty;

  /// <summary>Where the strip's last layout pass put the item: on the strip, in its overflow, or nowhere.</summary>
  public ToolStripItemPlacement Placement => this.LayoutStrip is { } strip ? strip.ItemPlacement(this) : ToolStripItemPlacement.None;

  /// <summary>The strip that lays the item out: its owner when that is a strip; a strip's overflow button names its strip.</summary>
  internal virtual ToolStripBase? LayoutStrip => this.Owner as ToolStripBase;

  /// <summary>The item's width: its slot's after the last layout pass, else the width of its <see cref="Size"/>.
  /// Setting it sets the width of <see cref="Size"/>, which the strip lays the item out at while
  /// <see cref="AutoSize"/> is off.</summary>
  public int Width {
    get => this.Bounds is { IsEmpty: false } slot ? slot.Width : this.Size.Width;
    set => this.Size = this.Size with { Width = value };
  }

  /// <summary>The item's height: its slot's after the last layout pass, else the height of its
  /// <see cref="Size"/>. Setting it sets the height of <see cref="Size"/>; on a strip the item still takes the
  /// row's height.</summary>
  public int Height {
    get => this.Bounds is { IsEmpty: false } slot ? slot.Height : this.Size.Height;
    set => this.Size = this.Size with { Height = value };
  }

  /// <summary>
  /// Where the item's image and caption go, inside the two-pixel edge its hot and pressed backgrounds frame, in
  /// the item's own coordinates (its top-left corner is 0, 0), as in Windows Forms.
  /// </summary>
  public Rectangle ContentRectangle => new(2, 2, Math.Max(0, this.Width - 4), Math.Max(0, this.Height - 4));

  /// <summary>Whether the item lists in a drop-down: a menu's, a context menu, or the overflow of its strip.</summary>
  public bool IsOnDropDown => this.Owner is ToolStripDropDown || this.IsOnOverflow;

  /// <summary>Whether the strip's last layout pass sent the item to its overflow.</summary>
  public bool IsOnOverflow => this.Placement == ToolStripItemPlacement.Overflow;

  /// <summary>Raised after <see cref="Available"/> changed.</summary>
  public event EventHandler? AvailableChanged {
    add => (_events ??= new()).Add(_availableChangedEvent, value);
    remove => _events?.Remove(_availableChangedEvent, value);
  }

  /// <summary>Raised after <see cref="BackColor"/> changed.</summary>
  public event EventHandler? BackColorChanged {
    add => (_events ??= new()).Add(_backColorChangedEvent, value);
    remove => _events?.Remove(_backColorChangedEvent, value);
  }

  /// <summary>Raised after <see cref="ForeColor"/> changed.</summary>
  public event EventHandler? ForeColorChanged {
    add => (_events ??= new()).Add(_foreColorChangedEvent, value);
    remove => _events?.Remove(_foreColorChangedEvent, value);
  }

  /// <summary>Raised after <see cref="DisplayStyle"/> changed.</summary>
  public event EventHandler? DisplayStyleChanged {
    add => (_events ??= new()).Add(_displayStyleChangedEvent, value);
    remove => _events?.Remove(_displayStyleChangedEvent, value);
  }

  /// <summary>Raised after <see cref="RightToLeft"/> changed.</summary>
  public event EventHandler? RightToLeftChanged {
    add => (_events ??= new()).Add(_rightToLeftChangedEvent, value);
    remove => _events?.Remove(_rightToLeftChangedEvent, value);
  }

  /// <summary>Raised after the item moved to another strip or drop-down, or was detached.</summary>
  public event EventHandler? OwnerChanged {
    add => (_events ??= new()).Add(_ownerChangedEvent, value);
    remove => _events?.Remove(_ownerChangedEvent, value);
  }

  /// <summary>Raised after <see cref="Selected"/> changed.</summary>
  public event EventHandler? SelectedChanged {
    add => (_events ??= new()).Add(_selectedChangedEvent, value);
    remove => _events?.Remove(_selectedChangedEvent, value);
  }

  /// <summary>
  /// Raised when the pointer or the keyboard highlights the item on its strip or in its open drop-down: when
  /// <see cref="Selected"/> turns <see langword="true"/>, right after <see cref="SelectedChanged"/>. A disabled item
  /// is highlighted too, though it does not look it. The place to show what a command does in a status bar.
  /// </summary>
  public event EventHandler? Highlighted {
    add => (_events ??= new()).Add(_highlightedEvent, value);
    remove => _events?.Remove(_highlightedEvent, value);
  }

  /// <summary>Raises <see cref="Highlighted"/> as if the user had highlighted the item; the highlight itself stays
  /// where it is (<see cref="Select"/> moves it).</summary>
  public void PerformHighlight() => this.OnHighlighted(EventArgs.Empty);

  /// <summary>Raised after a layout pass moved the item's slot (<see cref="Bounds"/>).</summary>
  public event EventHandler? LocationChanged {
    add => (_events ??= new()).Add(_locationChangedEvent, value);
    remove => _events?.Remove(_locationChangedEvent, value);
  }

  /// <summary>Raised after <see cref="Command"/> changed.</summary>
  public event EventHandler? CommandChanged {
    add => (_events ??= new()).Add(_commandChangedEvent, value);
    remove => _events?.Remove(_commandChangedEvent, value);
  }

  /// <summary>Raised after <see cref="CommandParameter"/> changed.</summary>
  public event EventHandler? CommandParameterChanged {
    add => (_events ??= new()).Add(_commandParameterChangedEvent, value);
    remove => _events?.Remove(_commandParameterChangedEvent, value);
  }

  /// <summary>Raised when the <see cref="Command"/>'s <see cref="System.Windows.Input.ICommand.CanExecuteChanged"/> fires.</summary>
  public event EventHandler? CommandCanExecuteChanged {
    add => (_events ??= new()).Add(_commandCanExecuteChangedEvent, value);
    remove => _events?.Remove(_commandCanExecuteChangedEvent, value);
  }

  /// <summary>Raised on a second click soon after the first while <see cref="DoubleClickEnabled"/> is on.</summary>
  public event EventHandler? DoubleClick {
    add => (_events ??= new()).Add(_doubleClickEvent, value);
    remove => _events?.Remove(_doubleClickEvent, value);
  }

  /// <summary>Raised when a button is pressed over the item, with item-relative coordinates.</summary>
  public event EventHandler<MouseEventArgs>? MouseDown {
    add => (_events ??= new()).Add(_mouseDownEvent, value);
    remove => _events?.Remove(_mouseDownEvent, value);
  }

  /// <summary>Raised when a button pressed over the item is released, with item-relative coordinates.</summary>
  public event EventHandler<MouseEventArgs>? MouseUp {
    add => (_events ??= new()).Add(_mouseUpEvent, value);
    remove => _events?.Remove(_mouseUpEvent, value);
  }

  /// <summary>Raised when the pointer moves over the item, with item-relative coordinates.</summary>
  public event EventHandler<MouseEventArgs>? MouseMove {
    add => (_events ??= new()).Add(_mouseMoveEvent, value);
    remove => _events?.Remove(_mouseMoveEvent, value);
  }

  /// <summary>Raised when the pointer moves onto the item.</summary>
  public event EventHandler? MouseEnter {
    add => (_events ??= new()).Add(_mouseEnterEvent, value);
    remove => _events?.Remove(_mouseEnterEvent, value);
  }

  /// <summary>Raised when the pointer leaves the item.</summary>
  public event EventHandler? MouseLeave {
    add => (_events ??= new()).Add(_mouseLeaveEvent, value);
    remove => _events?.Remove(_mouseLeaveEvent, value);
  }

  /// <summary>Raised when the pointer has rested on the item for the hover delay.</summary>
  public event EventHandler? MouseHover {
    add => (_events ??= new()).Add(_mouseHoverEvent, value);
    remove => _events?.Remove(_mouseHoverEvent, value);
  }

  /// <summary>Raised after the strip painted the item, with the item's slot (in the strip's coordinates)
  /// as <see cref="PaintEventArgs.ClipRectangle"/>. The arguments are made only while a handler listens.</summary>
  public event EventHandler<PaintEventArgs>? Paint {
    add => (_events ??= new()).Add(_paintEvent, value);
    remove => _events?.Remove(_paintEvent, value);
  }

  /// <summary>Raised when an accessibility client asks for the item's help; a handler fills in the answer.</summary>
  public event EventHandler<QueryAccessibilityHelpEventArgs>? QueryAccessibilityHelp {
    add => (_events ??= new()).Add(_queryAccessibilityHelpEvent, value);
    remove => _events?.Remove(_queryAccessibilityHelpEvent, value);
  }

  /// <summary>Raises <see cref="AvailableChanged"/>.</summary>
  protected virtual void OnAvailableChanged(EventArgs e) => this.Raise(_availableChangedEvent, e);

  /// <summary>Raises <see cref="BackColorChanged"/>.</summary>
  protected virtual void OnBackColorChanged(EventArgs e) => this.Raise(_backColorChangedEvent, e);

  /// <summary>Raises <see cref="ForeColorChanged"/>.</summary>
  protected virtual void OnForeColorChanged(EventArgs e) => this.Raise(_foreColorChangedEvent, e);

  /// <summary>Raises <see cref="DisplayStyleChanged"/>.</summary>
  protected virtual void OnDisplayStyleChanged(EventArgs e) => this.Raise(_displayStyleChangedEvent, e);

  /// <summary>Raises <see cref="RightToLeftChanged"/>.</summary>
  protected virtual void OnRightToLeftChanged(EventArgs e) => this.Raise(_rightToLeftChangedEvent, e);

  /// <summary>Raises <see cref="OwnerChanged"/>.</summary>
  protected virtual void OnOwnerChanged(EventArgs e) => this.Raise(_ownerChangedEvent, e);

  /// <summary>Raises <see cref="SelectedChanged"/>.</summary>
  protected virtual void OnSelectedChanged(EventArgs e) => this.Raise(_selectedChangedEvent, e);

  /// <summary>Raises <see cref="Highlighted"/>.</summary>
  protected virtual void OnHighlighted(EventArgs e) => this.Raise(_highlightedEvent, e);

  /// <summary>Raises <see cref="LocationChanged"/>.</summary>
  protected virtual void OnLocationChanged(EventArgs e) => this.Raise(_locationChangedEvent, e);

  /// <summary>Raises <see cref="CommandChanged"/>.</summary>
  protected virtual void OnCommandChanged(EventArgs e) => this.Raise(_commandChangedEvent, e);

  /// <summary>Raises <see cref="CommandParameterChanged"/>.</summary>
  protected virtual void OnCommandParameterChanged(EventArgs e) => this.Raise(_commandParameterChangedEvent, e);

  /// <summary>Raises <see cref="CommandCanExecuteChanged"/>.</summary>
  protected virtual void OnCommandCanExecuteChanged(EventArgs e) => this.Raise(_commandCanExecuteChangedEvent, e);

  /// <summary>Raises <see cref="DoubleClick"/>.</summary>
  protected virtual void OnDoubleClick(EventArgs e) => this.Raise(_doubleClickEvent, e);

  /// <summary>Raises <see cref="MouseDown"/>.</summary>
  protected virtual void OnMouseDown(MouseEventArgs e) => (_events?[_mouseDownEvent] as EventHandler<MouseEventArgs>)?.Invoke(this, e);

  /// <summary>Raises <see cref="MouseUp"/>.</summary>
  protected virtual void OnMouseUp(MouseEventArgs e) => (_events?[_mouseUpEvent] as EventHandler<MouseEventArgs>)?.Invoke(this, e);

  /// <summary>Raises <see cref="MouseMove"/>.</summary>
  protected virtual void OnMouseMove(MouseEventArgs e) => (_events?[_mouseMoveEvent] as EventHandler<MouseEventArgs>)?.Invoke(this, e);

  /// <summary>Raises <see cref="MouseEnter"/>.</summary>
  protected virtual void OnMouseEnter(EventArgs e) => this.Raise(_mouseEnterEvent, e);

  /// <summary>Raises <see cref="MouseLeave"/>.</summary>
  protected virtual void OnMouseLeave(EventArgs e) => this.Raise(_mouseLeaveEvent, e);

  /// <summary>Raises <see cref="MouseHover"/>.</summary>
  protected virtual void OnMouseHover(EventArgs e) => this.Raise(_mouseHoverEvent, e);

  /// <summary>Raises <see cref="Paint"/>.</summary>
  protected virtual void OnPaint(PaintEventArgs e) => (_events?[_paintEvent] as EventHandler<PaintEventArgs>)?.Invoke(this, e);

  /// <summary>Raises <see cref="QueryAccessibilityHelp"/>.</summary>
  protected virtual void OnQueryAccessibilityHelp(QueryAccessibilityHelpEventArgs e)
      => (_events?[_queryAccessibilityHelpEvent] as EventHandler<QueryAccessibilityHelpEventArgs>)?.Invoke(this, e);

  /// <summary>Adds a handler of a derived item's own rare event to the item's one event list; whether it is the event's first.</summary>
  private protected bool AddItemHandler(object key, Delegate? handler) {
    if (handler is null)
      return false;

    var events = _events ??= new();
    var first = !events.Contains(key);
    events.Add(key, handler);
    return first;
  }

  /// <summary>Removes a handler <see cref="AddItemHandler"/> added; whether that was the event's last.</summary>
  private protected bool RemoveItemHandler(object key, Delegate? handler) {
    if (_events is not { } events || !events.Contains(key))
      return false;

    events.Remove(key, handler);
    return !events.Contains(key);
  }

  /// <summary>The handlers of a derived item's own rare event, or <see langword="null"/>.</summary>
  private protected Delegate? ItemHandler(object key) => _events?[key];

  private void Raise(object key, EventArgs e) => (_events?[key] as EventHandler)?.Invoke(this, e);

  // The strip's side: it decides when these happen and calls in.

  /// <summary>Whether anybody listens to the given pointer or paint event — the strip skips building
  /// arguments nobody would read.</summary>
  internal bool WantsMouseEvents => _events is { } events
      && (events[_mouseDownEvent] is not null || events[_mouseUpEvent] is not null || events[_mouseMoveEvent] is not null);

  /// <summary>Whether a <see cref="MouseHover"/> handler listens; the strip runs its hover clock only then.</summary>
  internal bool WantsMouseHover => _events?[_mouseHoverEvent] is not null;

  /// <summary>Whether a <see cref="Paint"/> handler listens.</summary>
  internal bool WantsPaint => _events?[_paintEvent] is not null;

  internal void RaiseOwnerChanged(IToolStrip? before) {
    this.OnParentChanged(before as ToolStripBase, this.Owner as ToolStripBase);
    this.OnOwnerChanged(EventArgs.Empty);
  }

  /// <summary>The item was highlighted, or no longer is.</summary>
  internal void RaiseSelectedChanged() {
    this.OnSelectedChanged(EventArgs.Empty);
    if (this.Selected)
      this.OnHighlighted(EventArgs.Empty);
  }

  internal void RaiseLocationChanged() => this.OnLocationChanged(EventArgs.Empty);
  internal void RaiseDoubleClick() => this.OnDoubleClick(EventArgs.Empty);
  internal void RaiseMouseDown(MouseEventArgs e) => this.OnMouseDown(e);
  internal void RaiseMouseUp(MouseEventArgs e) => this.OnMouseUp(e);
  internal void RaiseMouseMove(MouseEventArgs e) => this.OnMouseMove(e);
  internal void RaiseMouseEnter() => this.OnMouseEnter(EventArgs.Empty);
  internal void RaiseMouseLeave() => this.OnMouseLeave(EventArgs.Empty);
  internal void RaiseMouseHover() => this.OnMouseHover(EventArgs.Empty);
  internal void RaisePaint(PaintEventArgs e) => this.OnPaint(e);

  /// <summary>
  /// Asks the <see cref="QueryAccessibilityHelp"/> handlers for the item's help; <see langword="null"/>
  /// when nobody listens, so a client asking pays nothing.
  /// </summary>
  internal QueryAccessibilityHelpEventArgs? QueryAccessibilityHelpArgs() {
    if (_events?[_queryAccessibilityHelpEvent] is null)
      return null;

    var e = new QueryAccessibilityHelpEventArgs();
    this.OnQueryAccessibilityHelp(e);
    return e;
  }

  /// <summary>When the last click that could start a double click landed, as a tick count; 0 for none.</summary>
  internal long LastClickTicks {
    get => _settings?.LastClickTicks ?? 0;
    set {
      if (_settings is { } settings)
        settings.LastClickTicks = value;
    }
  }
}
