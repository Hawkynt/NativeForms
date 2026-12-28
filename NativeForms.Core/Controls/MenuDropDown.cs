using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;
using CancelEventArgs = System.ComponentModel.CancelEventArgs;

namespace Hawkynt.NativeForms;

/// <summary>
/// The owner-drawn drop-down engine every menu-shaped surface shares: <see cref="MenuStrip"/>
/// drop-downs, <see cref="ContextMenuStrip"/>, tool-strip drop-down/split buttons and the overflow
/// chevron all open their items through one instance of this class, so a menu looks and behaves
/// identically wherever it pops up. Each cascade level is one <see cref="IPopupPeer"/> painting rows
/// with an icon/check column, mnemonic-underlined text, right-aligned shortcut text, a submenu arrow
/// and separator lines. Submenus cascade as child popups anchored right of their parent item; light
/// dismissal of any level, a committing click or Escape at the root closes the whole cascade.
/// </summary>
/// <remarks>
/// Menus are owner-drawn on every backend for now — a native <c>HMENU</c>/<c>GtkMenuBar</c>/<c>NSMenu</c>
/// mapping is tracked in <c>docs/PRD.md</c> §7.6. Multi-level light dismiss leans on the backend's
/// grab behavior: opening a child level briefly suppresses the parent's dismissal so the grab handoff
/// does not read as a click-outside.
/// <para>
/// A level opened for a <see cref="ToolStripDropDown"/> raises its events: its owner item's
/// <see cref="ToolStripDropDownItem.DropDownOpening"/> and its own cancelable
/// <see cref="ToolStripDropDown.Opening"/> before it is measured (so handlers may fill it), then
/// <c>Opened</c>; <see cref="ToolStripDropDown.Closing"/> (cancelable, honouring
/// <see cref="ToolStripDropDown.AutoClose"/>) and <c>Closed</c> with the reason; and
/// <see cref="ToolStripDropDown.ItemClicked"/> before a committed item's click. Its
/// <see cref="ToolStripDropDownMenu"/> margins shape the leading columns, and its
/// <see cref="ToolStripDropDown.DefaultDropDownDirection"/> the side its submenus open on. A right-to-left
/// drop-down (<see cref="ToolStripDropDown.RightToLeft"/>) is the mirror image of a left-to-right one.
/// </para>
/// <para>
/// The rows of a level are one column of uniform height, computed as they are needed. Only a level with an
/// owner-drawn item, a caption in a taller font or a column break keeps a rectangle per row (<c>Level.Slots</c>).
/// </para>
/// </remarks>
internal sealed class MenuDropDown {
  /// <summary>The width of the leading column carrying the icon or check/radio mark.</summary>
  internal const int IconColumnWidth = 24;

  /// <summary>The gap before the captions of a menu that shows neither an image nor a check margin.</summary>
  internal const int NoMarginPadding = 6;

  /// <summary>The width of the trailing column carrying the submenu arrow.</summary>
  internal const int ArrowColumnWidth = 16;

  /// <summary>The pixel height of a separator row.</summary>
  internal const int SeparatorHeight = 5;

  /// <summary>The room above and below a caption whose own font is taller than the themed row, together.</summary>
  internal const int CaptionPadding = 4;

  /// <summary>The minimum gap between an item's text and its shortcut text.</summary>
  internal const int ShortcutGap = 16;

  /// <summary>The room between two columns for the line of a <see cref="ToolStripMenuItem.BarBreak"/>.</summary>
  internal const int ColumnBarWidth = 5;

  private readonly IPlatformBackend _backend;
  private readonly ITheme _theme;
  private readonly List<Level> _levels = [];
  private bool _suppressDismiss;

  /// <summary>One open cascade level: its popup surface, items and hover state.</summary>
  private sealed class Level {
    public IPopupPeer Popup = null!;
    public required IReadOnlyList<ToolStripItem> Items { get; init; }

    /// <summary>The drop-down the level shows, whose events it raises; <see langword="null"/> for a
    /// plain item list (the overflow chevron, a breadcrumb).</summary>
    public ToolStripDropDown? DropDown { get; init; }

    /// <summary>The item the level hangs from, whose <c>DropDown…</c> events it raises.</summary>
    public ToolStripDropDownItem? OwnerItem { get; init; }
    public Point Location;
    public Size Size;

    /// <summary>The highlighted row, or -1; moved by <see cref="SetHover"/>, which tells the items.</summary>
    public int HoverIndex = -1;

    /// <summary>Whether the level is laid out right to left.</summary>
    public bool RightToLeft;

    /// <summary>Each item's row, empty for one not shown; <see langword="null"/> while the rows are one column of
    /// uniform height.</summary>
    public Rectangle[]? Slots;

    /// <summary>Whether this level carries a search field, which only a root level ever does.</summary>
    public bool Searchable;

    /// <summary>What has been typed into that field; empty means every item shows.</summary>
    public string Filter = string.Empty;

    /// <summary>What holds the hosted controls; <see langword="null"/> for a level without any.</summary>
    public DropDownSurface? Surface;
  }

  /// <summary>
  /// Motion the open cascade's grab/capture redirected away from the control underneath, reported in
  /// screen coordinates when it lands on no level of the cascade at all — a menu bar uses it to slide
  /// its open top-level menu to the item the pointer slid onto, the gesture the grab would otherwise
  /// swallow. Left null by owners with no such surface.
  /// </summary>
  internal Action<Point>? BarMove;

  /// <summary>Creates an engine bound to the backend whose popups and text metrics it uses.</summary>
  public MenuDropDown(IPlatformBackend backend, ITheme theme) {
    _backend = backend;
    _theme = theme;
  }

  /// <summary>Whether at least one cascade level is open.</summary>
  public bool IsOpen => _levels.Count > 0;

  /// <summary>
  /// The window every level of the cascade belongs to. Set it before
  /// <see cref="Open(IReadOnlyList{ToolStripItem}, Point)"/>: the engine
  /// outlives any single opening and the owning control may not have been realized when the engine
  /// was built, so the owner is read afresh each time rather than captured in the constructor.
  /// </summary>
  public IWindowPeer? Owner { get; set; }

  /// <summary>Raised once when the cascade fully closes, whatever caused it.</summary>
  public event EventHandler? Closed;

  /// <summary>Opens the root level at a screen position, closing any cascade already open.</summary>
  public void Open(IReadOnlyList<ToolStripItem> items, Point screenLocation)
      => this.Open(items, screenLocation, searchable: false);

  /// <summary>
  /// Opens the root level, optionally with a search field as its first row: typing narrows the rows
  /// below it instead of running the mnemonics (PRD §14).
  /// </summary>
  public void Open(IReadOnlyList<ToolStripItem> items, Point screenLocation, bool searchable) {
    this.CloseAll();
    var level = this.CreateLevel(items, null, null, searchable);
    level.Location = screenLocation;
    this.ShowLevel(level);
  }

  /// <summary>
  /// Opens <paramref name="dropDown"/> as the root level, closing any cascade already open: raises its
  /// opening events (a handler may fill or veto it), measures it, and places it so it extends from
  /// <paramref name="point"/> in <paramref name="direction"/>. Returns whether it opened — not when
  /// <see cref="ToolStripDropDown.Opening"/> was cancelled or the drop-down is still empty.
  /// </summary>
  public bool Open(ToolStripDropDown dropDown, Point point, bool searchable = false, ToolStripDropDownDirection direction = ToolStripDropDownDirection.Default) {
    this.CloseAll();
    var owner = dropDown.OwnerItem as ToolStripDropDownItem;
    if (owner is not null && !ReferenceEquals(owner.DropDown, dropDown))
      owner = null;

    if (!BeginOpen(dropDown, owner))
      return false;

    var level = this.CreateLevel(dropDown.Items, dropDown, owner, searchable);
    this.HostControls(level);
    if (direction == ToolStripDropDownDirection.Default && level.RightToLeft)
      direction = ToolStripDropDownDirection.BelowLeft;
    level.Location = Place(point, level.Size, direction);
    this.ShowLevel(level);
    return true;
  }

  /// <summary>Closes every level, deepest first, and raises <see cref="Closed"/> once — the teardown
  /// a menu's owner does when it goes away or opens another menu, which no handler can veto.</summary>
  public void CloseAll() => this.CloseFrom(0, ToolStripDropDownCloseReason.AppFocusChange, force: true);

  /// <summary>Closes the cascade for <paramref name="reason"/>, deepest level first; a level whose
  /// drop-down keeps itself open (<see cref="ToolStripDropDown.AutoClose"/> off, or a cancelled
  /// <see cref="ToolStripDropDown.Closing"/>) stays, with every level above it. Returns whether the
  /// whole cascade closed.</summary>
  public bool CloseAll(ToolStripDropDownCloseReason reason) => this.CloseFrom(0, reason, force: false);

  /// <summary>Closes <paramref name="dropDown"/>'s level and every level below it, unless one of them
  /// keeps itself open.</summary>
  internal void Close(ToolStripDropDown dropDown, ToolStripDropDownCloseReason reason) {
    for (var i = 0; i < _levels.Count; ++i)
      if (ReferenceEquals(_levels[i].DropDown, dropDown)) {
        this.CloseFrom(i, reason, force: false);
        return;
      }
  }

  /// <summary>
  /// Closes the levels from the deepest up to the one at <paramref name="from"/>. Unless
  /// <paramref name="force"/>d, a level whose drop-down will not close stops the walk: it and every
  /// shallower level stay, and <paramref name="hidden"/> — the level the platform already hid when it
  /// dismissed it — is shown again if it is among them. Returns whether every level asked to close did.
  /// </summary>
  private bool CloseFrom(int from, ToolStripDropDownCloseReason reason, bool force, Level? hidden = null) {
    if (_levels.Count == 0 || from >= _levels.Count)
      return true;

    var closedAny = false;
    for (var i = _levels.Count - 1; i >= from; --i) {
      var level = _levels[i];
      if (!force && !MayClose(level, reason)) {
        if (hidden is not null && _levels.Contains(hidden))
          this.Reshow(hidden);

        if (closedAny)
          _levels[^1].Popup.Regrab();

        return false;
      }

      _levels.RemoveAt(i);
      this.TearDownLevel(level, reason);
      closedAny = true;
    }

    if (_levels.Count == 0)
      this.Closed?.Invoke(this, EventArgs.Empty);
    else if (closedAny)
      _levels[^1].Popup.Regrab();

    return true;
  }

  /// <summary>Whether a level may close for <paramref name="reason"/>: a plain list always may; a
  /// drop-down not when <see cref="ToolStripDropDown.AutoClose"/> is off and the close is not an
  /// explicit one, nor when a <see cref="ToolStripDropDown.Closing"/> handler cancels.</summary>
  private static bool MayClose(Level level, ToolStripDropDownCloseReason reason) {
    if (level.DropDown is not { } dropDown)
      return true;

    if (!dropDown.AutoClose && reason != ToolStripDropDownCloseReason.CloseCalled)
      return false;

    var closing = new ToolStripDropDownClosingEventArgs(reason);
    dropDown.RaiseClosing(closing);
    return !closing.Cancel;
  }

  /// <summary>Puts a level the platform hid on its dismissal back on screen, where it was.</summary>
  private void Reshow(Level level) {
    _suppressDismiss = true;
    try {
      level.Popup.ShowAt(level.Location, level.Size);
    } finally {
      _suppressDismiss = false;
    }
  }

  /// <summary>
  /// The opening sequence of a drop-down: its owner item's <see cref="ToolStripDropDownItem.DropDownOpening"/>
  /// and its own cancelable <see cref="ToolStripDropDown.Opening"/>, both before it is measured so a
  /// handler can fill it. Returns whether it may open: not cancelled, and something to show.
  /// </summary>
  private static bool BeginOpen(ToolStripDropDown dropDown, ToolStripDropDownItem? owner) {
    var opening = new CancelEventArgs();
    if (owner is not null)
      owner.BeginDropDown(opening);
    else
      dropDown.RaiseOpening(opening);

    if (opening.Cancel)
      return false;

    var items = dropDown.Items;
    for (var i = 0; i < items.Count; ++i)
      if (items[i].Available)
        return true;

    return false;
  }

  /// <summary>Where a root level of <paramref name="size"/> goes so it extends from
  /// <paramref name="point"/> in <paramref name="direction"/>.</summary>
  private static Point Place(Point point, Size size, ToolStripDropDownDirection direction) => direction switch {
    ToolStripDropDownDirection.AboveLeft => new(point.X - size.Width, point.Y - size.Height),
    ToolStripDropDownDirection.AboveRight => new(point.X, point.Y - size.Height),
    ToolStripDropDownDirection.BelowLeft or ToolStripDropDownDirection.Left => new(point.X - size.Width, point.Y),
    _ => point,
  };

  /// <summary>The width of a level's leading columns: the image margin, the check margin, both, or a
  /// small gap when its menu shows neither. A plain list has the one combined column.</summary>
  private static int LeadingWidth(Level? level) {
    if (level?.DropDown is not ToolStripDropDownMenu menu)
      return IconColumnWidth;

    var width = (menu.ShowCheckMargin ? IconColumnWidth : 0) + (menu.ShowImageMargin ? IconColumnWidth : 0);
    return width > 0 ? width : NoMarginPadding;
  }

  /// <summary>The height a level's search field occupies, zero when it has none.</summary>
  private int SearchHeight(Level level) => level.Searchable ? _theme.RowHeight : 0;

  /// <summary>
  /// Whether a row shows: an item hidden by the application never does, and while a filter is
  /// active only the items whose text contains it do. Separators go while filtering — a divider
  /// between groups that are no longer both there separates nothing.
  /// </summary>
  private static bool RowVisible(Level level, ToolStripItem item) {
    if (!item.Available)
      return false;

    if (level.Filter.Length == 0)
      return true;

    return item is not ToolStripSeparator
        && item.DisplayText.Contains(level.Filter, StringComparison.CurrentCultureIgnoreCase);
  }

  /// <summary>The size a level needs as it currently stands, filter and search field included.</summary>
  private Size ComputeLevelSize(Level level) {
    if (NeedsSlots(level.Items)) {
      var needed = this.ArrangeSlots(level);
      var given = level.DropDown?.SizeFor(needed) ?? needed;
      if (given.Width != needed.Width)
        Widen(level, given.Width - needed.Width);
      return given;
    }

    level.Slots = null;
    var size = this.ComputeSize(level.Items, level);
    size = new(Math.Max(size.Width, _MinSearchableWidth * (level.Searchable ? 1 : 0)), size.Height);
    return level.DropDown?.SizeFor(size) ?? size;
  }

  /// <summary>
  /// Carries the captions of the only or last column to the edge of a drop-down whose size was set. Hosted controls keep
  /// their size.
  /// </summary>
  private static void Widen(Level level, int by) {
    var slots = level.Slots!;
    var last = 0;
    foreach (var slot in slots)
      last = Math.Max(last, slot.X);

    for (var i = 0; i < slots.Length; ++i) {
      if (slots[i].Height == 0)
        continue;
      if (level.RightToLeft)
        slots[i].X += by;
      else if (slots[i].X == last && level.Items[i] is not ToolStripControlHost)
        slots[i].Width = Math.Max(0, slots[i].Width + by);
    }
  }

  /// <summary>The size <paramref name="dropDown"/> has while it is open here, else the size it would open with.</summary>
  internal Size SizeOf(ToolStripDropDown dropDown) {
    foreach (var level in _levels)
      if (ReferenceEquals(level.DropDown, dropDown))
        return level.Size;

    return this.CreateLevel(dropDown.Items, dropDown, null, searchable: false).Size;
  }

  /// <summary>Repaints <paramref name="dropDown"/>'s level, if it is open here.</summary>
  internal void Repaint(ToolStripDropDown dropDown) {
    foreach (var level in _levels)
      if (ReferenceEquals(level.DropDown, dropDown))
        level.Popup.InvalidateAll();
  }

  /// <summary>The theme a level is painted and measured with: the desktop's, as its drop-down restyles it.</summary>
  private ITheme ThemeOf(Level? level) => level?.DropDown?.ThemeOn(_theme) ?? _theme;

  /// <summary>Wide enough for a search field to be worth typing into, however short the items are.</summary>
  private const int _MinSearchableWidth = 160;

  /// <summary>
  /// Computes the popup size a set of items needs: an icon column, the widest text, the widest
  /// shortcut (when any item declares one), an arrow column and a 1-pixel border all around.
  /// </summary>
  internal Size ComputeSize(IReadOnlyList<ToolStripItem> items)
      => NeedsSlots(items) ? this.ArrangeSlots(new() { Items = items }) : this.ComputeSize(items, level: null);

  /// <summary>
  /// Whether a list has a row of its own size (an owner-drawn item, a hosted control, a font taller than the themed row)
  /// or a second column.
  /// </summary>
  private bool NeedsSlots(IReadOnlyList<ToolStripItem> items) {
    for (var i = 0; i < items.Count; ++i)
      if (items[i] is ToolStripMenuItem { HasOwnRowLayout: true } or ToolStripControlHost || this.CaptionRowHeight(items[i]) != _theme.RowHeight)
        return true;

    return false;
  }

  /// <summary>The height of a row with a caption: the themed one, or more where the item's own font does not fit it.</summary>
  private int CaptionRowHeight(ToolStripItem item)
      => item.Font is { } font && item is not ToolStripSeparator ? Math.Max(_theme.RowHeight, _backend.MeasureText("Ag", font).Height + CaptionPadding) : _theme.RowHeight;

  /// <summary>
  /// Places the rows of a level with owner-drawn items or columns into <see cref="Level.Slots"/> and returns the size
  /// they need. Each column is as wide as its own widest row; the popup is as tall as the tallest column.
  /// </summary>
  private Size ArrangeSlots(Level level) {
    var items = level.Items;
    var slots = new Rectangle[items.Count];
    level.Slots = slots;

    var font = this.ThemeOf(level).DefaultFont;
    var margins = LeadingWidth(level) + ArrowColumnWidth;
    var padding = level.DropDown is { } dropDown && DropDownSurface.Needed(items) ? dropDown.Padding : Padding.Empty;
    var top = 1 + this.SearchHeight(level) + padding.Top;
    var left = 1 + padding.Left;
    var y = top;
    var bottom = top;
    var first = 0; // the first item of the column being filled
    var text = 0;
    var shortcut = 0;
    var own = 0;
    var hosted = 0;
    var texts = false; // whether the column has a row with a caption
    IBitmapSurface? surface = null;
    try {
      for (var i = 0; i < items.Count; ++i) {
        var item = items[i];
        if (!RowVisible(level, item))
          continue;

        var menuItem = item as ToolStripMenuItem;
        if (y > top && menuItem is { StartsColumn: true }) {
          left += CloseColumn(i, 0) + (menuItem.BarBreak ? ColumnBarWidth : 0);
          first = i;
          y = top;
          text = shortcut = own = hosted = 0;
          texts = false;
        }

        var height = SeparatorHeight;
        if (item is ToolStripControlHost host && level.DropDown is not null) {
          var size = host.DropDownSlotSize;
          hosted = Math.Max(hosted, HostLeading(level) + size.Width);
          height = size.Height;
        } else if (item is not ToolStripSeparator) {
          texts = true;
          height = this.CaptionRowHeight(item);
          var itemFont = item.Font ?? font;
          var textWidth = _backend.MeasureText(item.DisplayText, itemFont).Width;
          var shortcutWidth = menuItem is { ShortcutText.Length: > 0 } ? _backend.MeasureText(menuItem.ShortcutText, itemFont).Width : 0;
          if (menuItem is { OwnerDraw: true }) {
            var size = menuItem.MeasureOwnerDrawn(_backend, ref surface, _theme, i, new(textWidth + (shortcutWidth > 0 ? ShortcutGap + shortcutWidth : 0), height));
            own = Math.Max(own, size.Width);
            height = size.Height;
          } else {
            text = Math.Max(text, textWidth);
            shortcut = Math.Max(shortcut, shortcutWidth);
          }
        }

        slots[i] = new(left, y, 0, height);
        y += height;
        bottom = Math.Max(bottom, y);
      }
    } finally {
      surface?.Dispose();
    }

    var width = left + CloseColumn(items.Count, level.Searchable ? _MinSearchableWidth - left - 1 : 0) + padding.Right + 1;
    if (level.RightToLeft)
      for (var i = 0; i < slots.Length; ++i)
        if (slots[i].Height > 0)
          slots[i].X = width - slots[i].Right;

    return new(width, bottom + padding.Bottom + 1);

    int CloseColumn(int end, int minimum) {
      var columnWidth = Math.Max(minimum, Math.Max(hosted, texts || hosted == 0 ? margins + Math.Max(own, text + (shortcut > 0 ? ShortcutGap + shortcut : 0)) : 0));
      for (var i = first; i < end; ++i)
        if (slots[i].Height > 0)
          slots[i].Width = columnWidth;

      return columnWidth;
    }
  }

  private Size ComputeSize(IReadOnlyList<ToolStripItem> items, Level? level) {
    var font = this.ThemeOf(level).DefaultFont;
    var maxText = 0;
    var maxShortcut = 0;
    var height = 2 + (level is null ? 0 : this.SearchHeight(level));
    for (var i = 0; i < items.Count; ++i) {
      var item = items[i];
      if (level is null ? !item.Available : !RowVisible(level, item))
        continue;

      if (item is ToolStripSeparator) {
        height += SeparatorHeight;
        continue;
      }

      height += _theme.RowHeight;
      var itemFont = item.Font ?? font;
      maxText = Math.Max(maxText, _backend.MeasureText(item.DisplayText, itemFont).Width);
      if (item is ToolStripMenuItem { ShortcutText.Length: > 0 } menuItem)
        maxShortcut = Math.Max(maxShortcut, _backend.MeasureText(menuItem.ShortcutText, itemFont).Width);
    }

    var width = 2 + LeadingWidth(level) + maxText + (maxShortcut > 0 ? ShortcutGap + maxShortcut : 0) + ArrowColumnWidth;
    return new(width, height);
  }

  /// <summary>Routes a key while the cascade is open. Returns whether the key was consumed; an
  /// unconsumed Left/Right lets the owning menu bar move its top-level selection instead.</summary>
  public bool HandleKeyDown(KeyEventArgs e) {
    if (_levels.Count == 0)
      return false;

    var level = _levels[^1];
    // The item the keyboard is on sees the key first and may keep it, or claim it as its own input.
    if (Hovered(level) is { } hovered && (hovered.ProcessDialogKey(e.KeyData) || hovered.IsInputKey(e.KeyData)))
      return true;
    if (level.DropDown?.ProcessDialogKey(e.KeyData) == true || _levels.Count == 0)
      return true;

    switch (e.KeyCode) {
      case Keys.Down:
        this.MoveHover(level, +1);
        return true;

      case Keys.Up:
        this.MoveHover(level, -1);
        return true;

      case Keys.Enter:
        this.ActivateHover(level);
        return true;

      case Keys.Escape:
        // Escape backs out one step at a time: first whatever was typed, then the level.
        if (level.Searchable && level.Filter.Length > 0) {
          this.SetFilter(level, string.Empty);
          return true;
        }

        this.CloseDeepest(ToolStripDropDownCloseReason.Keyboard);
        return true;

      case Keys.Back:
        if (!level.Searchable || level.Filter.Length == 0)
          return false;

        this.SetFilter(level, level.Filter[..^1]);
        return true;

      // The arrow towards the submenus descends or moves a column on; the other one moves a column back or closes.
      case Keys.Right or Keys.Left when e.KeyCode == Keys.Right != level.RightToLeft:
        if (Hovered(level) is ToolStripDropDownItem { CanOpenDropDown: true, Enabled: true } parent) {
          this.OpenSubmenu(level, level.HoverIndex, parent);
          return true;
        }

        return this.MoveColumn(level, e.KeyCode == Keys.Right);

      case Keys.Right or Keys.Left:
        if (this.MoveColumn(level, e.KeyCode == Keys.Right))
          return true;

        if (_levels.Count > 1) {
          this.CloseDeepest(ToolStripDropDownCloseReason.Keyboard);
          return true;
        }

        return false;

      default:
        return false;
    }
  }

  /// <summary>The item the keyboard is on in <paramref name="level"/>, or <see langword="null"/>.</summary>
  private static ToolStripItem? Hovered(Level level)
      => level.HoverIndex >= 0 && level.HoverIndex < level.Items.Count ? level.Items[level.HoverIndex] : null;

  /// <summary>Whether <paramref name="item"/> is the highlighted row of an open level.</summary>
  internal bool IsHighlighted(ToolStripItem item) {
    for (var i = 0; i < _levels.Count; ++i)
      if (ReferenceEquals(Hovered(_levels[i]), item))
        return true;

    return false;
  }

  /// <summary>Highlights <paramref name="item"/> in the open level that shows it.</summary>
  internal void Highlight(ToolStripItem item) {
    for (var i = 0; i < _levels.Count; ++i) {
      var level = _levels[i];
      if (!ReferenceEquals(level.DropDown, item.Owner))
        continue;

      for (var index = 0; index < level.Items.Count; ++index)
        if (ReferenceEquals(level.Items[index], item) && item is not ToolStripSeparator && RowVisible(level, item)) {
          if (index != level.HoverIndex) {
            this.CloseBelow(level);
            this.SetHover(level, index);
          }

          return;
        }
    }
  }

  /// <summary>
  /// Moves a level's highlight and repaints it; the item that lost it and the one that got it hear so. Returns whether
  /// the level is still open afterwards, as their handlers may close the menu.
  /// </summary>
  private bool SetHover(Level level, int index) {
    if (index == level.HoverIndex)
      return true;

    var old = Hovered(level);
    level.HoverIndex = index;
    level.Popup.InvalidateAll();
    if (level.DropDown is null)
      return true; // a plain list shows items that belong to another strip

    old?.RaiseSelectedChanged();
    if (level.HoverIndex == index)
      Hovered(level)?.RaiseSelectedChanged();

    return _levels.Contains(level);
  }

  /// <summary>Activates the first item in the deepest level whose mnemonic matches
  /// <paramref name="c"/>; returns whether one did.</summary>
  public bool HandleKeyPress(char c) {
    if (_levels.Count == 0)
      return false;

    var level = _levels[^1];
    if (Hovered(level) is { } hovered && hovered.IsInputChar(c))
      return true;

    // A searchable level spends its keystrokes on the filter. Mnemonics and type-to-filter are the
    // same keys, so one level cannot offer both — and a menu that was opened to be searched has
    // said which it wants.
    if (level.Searchable) {
      if (char.IsControl(c))
        return false;

      this.SetFilter(level, level.Filter + c);
      return true;
    }

    var upper = char.ToUpperInvariant(c);
    for (var i = 0; i < level.Items.Count; ++i) {
      var item = level.Items[i];
      if (!item.Available || item.MnemonicIndex < 0 || char.ToUpperInvariant(item.DisplayText[item.MnemonicIndex]) != upper)
        continue;

      if (this.SetHover(level, i) && !item.ProcessMnemonic(c))
        this.ActivateHover(level);
      return true;
    }

    return false;
  }

  /// <summary>
  /// Replaces a level's filter and re-fits its popup to what is left. The surface is resized in
  /// place rather than re-shown, so the light-dismiss grab it holds is never handed round mid-typing.
  /// </summary>
  private void SetFilter(Level level, string filter) {
    if (level.Filter == filter)
      return;

    level.Filter = filter;

    // A submenu whose parent row may have just been filtered away has nothing left to hang from.
    this.CloseBelow(level);

    // The highlighted row keeps its highlight only if it survived the narrowing.
    if (level.HoverIndex >= 0 && (level.HoverIndex >= level.Items.Count || !RowVisible(level, level.Items[level.HoverIndex])))
      if (!this.SetHover(level, -1))
        return;

    level.Size = this.ComputeLevelSize(level);
    level.Popup.Resize(level.Size);
    PlaceHosted(level);
    level.Popup.InvalidateAll();
  }

  /// <summary>Closes only the deepest level, unless it keeps itself open; closing the root closes
  /// the cascade.</summary>
  private void CloseDeepest(ToolStripDropDownCloseReason reason) {
    if (_levels.Count > 0)
      this.CloseFrom(_levels.Count - 1, reason, force: false);
  }

  /// <summary>Hides and disposes one level's popup, already taken off the level list, and raises its
  /// drop-down's closed events.</summary>
  private void TearDownLevel(Level level, ToolStripDropDownCloseReason reason) {
    _suppressDismiss = true;
    try {
      level.Popup.Hide();
      level.Surface?.Close();
      level.Popup.Dispose();
    } finally {
      _suppressDismiss = false;
    }

    if (level.DropDown is not { } dropDown)
      return;

    if (ReferenceEquals(dropDown.Host, this))
      dropDown.Host = null;

    var highlighted = Hovered(level);
    level.HoverIndex = -1;
    highlighted?.RaiseSelectedChanged();
    dropDown.RaiseClosed(reason);
    level.OwnerItem?.RaiseDropDownClosed();
  }

  /// <summary>A level for <paramref name="items"/>, measured but not yet placed or shown.</summary>
  private Level CreateLevel(IReadOnlyList<ToolStripItem> items, ToolStripDropDown? dropDown, ToolStripDropDownItem? owner, bool searchable) {
    var level = new Level { Items = items, DropDown = dropDown, OwnerItem = owner, Searchable = searchable, RightToLeft = dropDown?.IsRightToLeft ?? false };
    level.Size = this.ComputeLevelSize(level);
    return level;
  }

  /// <summary>
  /// Puts the controls hosted in a level that is about to open on its popup, and measures the level again: a control
  /// that sizes itself knows its size only now. Does nothing for a level that hosts none.
  /// </summary>
  private void HostControls(Level level) {
    if (level.DropDown is not { } dropDown || !DropDownSurface.Needed(level.Items))
      return;

    level.Popup = _backend.CreatePopup(this.Owner);
    level.Popup.DropShadow = dropDown.DropShadowEnabled; // read when the window is made, which hosting does at once
    level.Surface = DropDownSurface.Open(dropDown, _backend, level.Popup, this.Owner);
    level.Size = this.ComputeLevelSize(level);
    PlaceHosted(level);
  }

  /// <summary>Moves each hosted control into its row and hides those whose row does not show.</summary>
  private static void PlaceHosted(Level level) {
    if (level.Surface is null || level.Slots is not { } slots)
      return;

    for (var i = 0; i < slots.Length && i < level.Items.Count; ++i)
      if (level.Items[i] is ToolStripControlHost host)
        DropDownSurface.Place(host, HostArea(level, slots[i]));
  }

  /// <summary>The part of a row a hosted control gets: all of it, but for the image and check margins of a menu.</summary>
  private static Rectangle HostArea(Level level, Rectangle row)
      => row.Height == 0 ? Rectangle.Empty : InRow(level, row, row with { X = row.X + HostLeading(level), Width = row.Width - HostLeading(level) });

  /// <summary>The width a menu keeps free in front of a hosted control; a plain drop-down keeps none.</summary>
  private static int HostLeading(Level level) => level.DropDown is ToolStripDropDownMenu ? LeadingWidth(level) : 0;

  /// <summary>Creates the popup of a placed level, wires it, shows it and raises the opened events.</summary>
  private void ShowLevel(Level level) {
    var popup = level.Popup ??= _backend.CreatePopup(this.Owner);
    var dropDown = level.DropDown;
    popup.DropShadow = dropDown?.DropShadowEnabled ?? true;
    if (dropDown is { AutoClose: false })
      popup.LightDismiss = false; // stays up while the window underneath keeps working
    popup.Paint += (_, e) => this.PaintLevel(level, e.Graphics);
    popup.MouseMove += (_, e) => this.OnLevelMouseMove(level, e);
    popup.MouseDown += (_, e) => this.OnLevelMouseDown(level, e);
    popup.KeyDown += (_, e) => e.Handled = this.HandleKeyDown(e); // backends with a keyboard grab route keys here
    popup.KeyPress += (_, e) => e.Handled = this.HandleKeyPress(e.KeyChar);
    popup.OutsidePress = this.RouteOutsidePress; // a click on a shallower level is not an outside dismissal
    popup.OutsidePointerMove = this.RouteOutsideMove; // motion the grab redirected here belongs to the level under it
    popup.Dismissed += (_, _) => {
      if (_suppressDismiss)
        return;

      // A level that is no longer the deepest one lost its grab to a child it just opened — the
      // grab handoff, which some backends report asynchronously, after the synchronous
      // _suppressDismiss window has closed. Only the current (deepest) level's dismissal is a real
      // light-dismiss, so a parent's grab-broken never tears the open submenu cascade down.
      if (_levels.Count == 0 || !ReferenceEquals(_levels[^1], level))
        return;

      this.CloseFrom(0, ToolStripDropDownCloseReason.AppClicked, force: false, hidden: level);
    };

    // Showing this level takes the light-dismiss grab from the current deepest one, which fires a
    // grab-broken on it asynchronously; tell it that break is an expected handoff so it stays open
    // instead of tearing the cascade down. A nested level also anchors to the one that opened it, so
    // a stacked-popup server maps it as a child of the top-most popup rather than of the root window.
    if (_levels.Count > 0) {
      _levels[^1].Popup.ExpectGrabHandoff();
      popup.SetParentPopup(_levels[^1].Popup);
    }

    _levels.Add(level);

    // The grab moving to the new popup must not read as the previous level being dismissed.
    _suppressDismiss = true;
    try {
      popup.ShowAt(level.Location, level.Size);
    } finally {
      _suppressDismiss = false;
    }

    if (dropDown is null)
      return;

    dropDown.Host = this;
    dropDown.RaiseOpened();
    level.OwnerItem?.RaiseDropDownOpened();
  }

  /// <summary>
  /// Opens <paramref name="parent"/>'s drop-down as a child level beside its row — right of it, or on
  /// the side the level's <see cref="ToolStripDropDown.DefaultDropDownDirection"/> names. Returns whether
  /// it opened: its opening handlers may veto it or leave it empty.
  /// </summary>
  private bool OpenSubmenu(Level level, int index, ToolStripDropDownItem parent) {
    this.CloseBelow(level);
    var dropDown = parent.DropDown;
    if (!BeginOpen(dropDown, parent) || !_levels.Contains(level))
      return false;

    var child = this.CreateLevel(dropDown.Items, dropDown, parent, searchable: false);
    this.HostControls(child);
    var row = this.RowBounds(level, index);
    var rowTop = level.Location.Y + row.Y;
    var direction = level.DropDown?.DefaultDropDownDirection ?? ToolStripDropDownDirection.Right;
    var x = direction is ToolStripDropDownDirection.Left or ToolStripDropDownDirection.AboveLeft or ToolStripDropDownDirection.BelowLeft
        ? level.Location.X + row.X - 1 - child.Size.Width
        : level.Location.X + row.Right + 1;
    var y = direction is ToolStripDropDownDirection.AboveLeft or ToolStripDropDownDirection.AboveRight
        ? rowTop + row.Height - child.Size.Height
        : rowTop;
    child.Location = new(x, y);
    this.ShowLevel(child);
    return true;
  }

  /// <summary>Closes every level deeper than <paramref name="level"/> — the pointer or the keyboard
  /// moved on, which no handler can veto.</summary>
  private void CloseBelow(Level level) {
    var index = _levels.IndexOf(level);
    if (index >= 0)
      this.CloseFrom(index + 1, ToolStripDropDownCloseReason.AppFocusChange, force: true);
  }

  /// <summary>Enter/mnemonic on the hovered row: descend into a submenu or commit the item.</summary>
  private void ActivateHover(Level level) {
    var index = level.HoverIndex;
    if (index < 0 || index >= level.Items.Count)
      return;

    var item = level.Items[index];
    if (item is ToolStripSeparator || !RowVisible(level, item))
      return;

    if (item is ToolStripControlHost host && level.Surface is not null) {
      host.Focus(); // its control is what there is to use, so the drop-down stays
      return;
    }

    if (item is ToolStripDropDownItem { CanOpenDropDown: true } parent) {
      if (parent.Enabled && this.OpenSubmenu(level, index, parent))
        this.MoveHover(_levels[^1], +1); // land on the first selectable child row

      return;
    }

    if (!item.Enabled)
      return;

    // The drop-down hears of the click first, then the cascade closes (unless it keeps itself open),
    // then the item runs — the order WinForms raises them in.
    if (level.DropDown is { } dropDown) {
      var clicked = new ToolStripItemClickedEventArgs(item);
      dropDown.RaiseItemClicked(clicked);
      level.OwnerItem?.RaiseDropDownItemClicked(clicked);
    }

    if (item.DismissWhenClicked)
      this.CloseAll(ToolStripDropDownCloseReason.ItemClicked);
    item.PerformClick();
    this.Refit();
  }

  /// <summary>Re-measures and repaints every level still open, after an item that stayed up changed
  /// (a check toggled, a row added).</summary>
  internal void Refit() {
    for (var i = 0; i < _levels.Count; ++i) {
      var level = _levels[i];
      level.Surface?.Adopt();
      var size = this.ComputeLevelSize(level);
      if (size != level.Size) {
        level.Size = size;
        level.Popup.Resize(size);
      }

      PlaceHosted(level);
      level.Popup.InvalidateAll();
    }
  }

  /// <summary>Moves the hover row by steps of <paramref name="direction"/>, skipping separators
  /// and invisible items, without wrapping.</summary>
  private void MoveHover(Level level, int direction) {
    var index = level.HoverIndex;
    for (var i = index + direction; i >= 0 && i < level.Items.Count; i += direction) {
      var item = level.Items[i];
      if (item is ToolStripSeparator || !RowVisible(level, item))
        continue;

      // The keyboard reaching a hosted control hands itself over to it.
      if (this.SetHover(level, i) && item is ToolStripControlHost host && level.Surface is not null)
        host.Focus();
      return;
    }
  }

  /// <summary>Moves the highlight to the nearest row of the next column to the right or left. Returns whether there is one.</summary>
  private bool MoveColumn(Level level, bool right) {
    if (level.Slots is not { } slots || Hovered(level) is null || level.HoverIndex >= slots.Length)
      return false;

    var from = slots[level.HoverIndex];
    var best = -1;
    var bestAcross = 0;
    var bestDown = 0;
    for (var i = 0; i < slots.Length && i < level.Items.Count; ++i) {
      var slot = slots[i];
      var across = right ? slot.X - from.X : from.X - slot.X;
      if (slot.Height == 0 || across <= 0 || level.Items[i] is ToolStripSeparator)
        continue;

      var down = Math.Abs((2 * slot.Y) + slot.Height - (2 * from.Y) - from.Height);
      if (best >= 0 && (across > bestAcross || (across == bestAcross && down >= bestDown)))
        continue;

      best = i;
      bestAcross = across;
      bestDown = down;
    }

    if (best < 0)
      return false;

    this.SetHover(level, best);
    return true;
  }

  /// <summary>
  /// A pointer motion the deepest level's grab redirected here, in screen coordinates (the backend whose
  /// grab reports out-of-surface motion). Delivers it to the level actually under the pointer via the same
  /// dispatch the canvas path uses, so the parent re-highlights and can cascade a sibling submenu.
  /// </summary>
  private void RouteOutsideMove(Point screen) {
    if (_levels.Count == 0)
      return;

    var deepest = _levels[^1];
    this.OnLevelMouseMove(deepest, new MouseEventArgs(MouseButtons.None, screen.X - deepest.Location.X, screen.Y - deepest.Location.Y, 0));
  }

  /// <summary>Hover tracking: highlights the row under the pointer and cascades into submenus.</summary>
  private void OnLevelMouseMove(Level level, MouseEventArgs e) {
    // The deepest level holds the grab, so the display server delivers motion that is really over a
    // shallower level to this one instead. Reconstruct the screen point and dispatch to the level the
    // pointer is actually over, so moving back onto the parent updates its highlight and can open a
    // sibling submenu — without this, an open submenu freezes hover tracking on every level above it.
    var screen = new Point(level.Location.X + e.X, level.Location.Y + e.Y);
    var overAnyLevel = false;
    for (var i = _levels.Count - 1; i >= 0; --i) {
      var over = _levels[i];
      if (!new Rectangle(over.Location, over.Size).Contains(screen))
        continue;

      overAnyLevel = true;
      if (!ReferenceEquals(over, level)) {
        this.OnLevelMouseMove(over, new MouseEventArgs(e.Button, screen.X - over.Location.X, screen.Y - over.Location.Y, e.Delta));
        return;
      }

      break;
    }

    // The point is on no level of the cascade — the pointer is over whatever the menu was covering
    // the surface of, typically the owning bar. Hand it to the owner so it can follow the pointer.
    if (!overAnyLevel) {
      this.BarMove?.Invoke(screen);
      return;
    }

    var index = this.ItemAt(level, e.X, e.Y);
    if (index == level.HoverIndex || !this.SetHover(level, index))
      return;

    if (index >= 0 && level.Items[index] is ToolStripDropDownItem { CanOpenDropDown: true } parent && parent.Enabled)
      this.OpenSubmenu(level, index, parent);
    else
      this.CloseBelow(level);
  }

  /// <summary>A left click on a row: opens its submenu or commits it and closes the cascade.</summary>
  private void OnLevelMouseDown(Level level, MouseEventArgs e) {
    if (e.Button != MouseButtons.Left)
      return;

    var index = this.ItemAt(level, e.X, e.Y);
    if (index >= 0 && this.SetHover(level, index))
      this.ActivateHover(level);
  }

  /// <summary>
  /// A press outside the deepest (grab-holding) level, in screen coordinates. The grab that catches a
  /// genuine outside click also redirects clicks on shallower levels of this same cascade — so a click on
  /// an open parent menu would otherwise read as an outside dismissal. If the point lies on a shallower
  /// level, close the levels below it and deliver the press there (switching submenu or committing the
  /// row); only a point on no level at all is a real dismissal, left for the popup to perform.
  /// </summary>
  private bool RouteOutsidePress(Point screen) {
    for (var i = _levels.Count - 1; i >= 0; --i) {
      var level = _levels[i];
      if (!new Rectangle(level.Location, level.Size).Contains(screen))
        continue;

      if (ReferenceEquals(level, _levels[^1]))
        return false; // the deepest level itself — inside it, so not our concern

      this.CloseBelow(level);
      this.OnLevelMouseDown(level, new MouseEventArgs(MouseButtons.Left, screen.X - level.Location.X, screen.Y - level.Location.Y, 0));
      return true;
    }

    return false;
  }

  /// <summary>The index of the visible row at a client-space point, or -1.</summary>
  private int ItemAt(Level level, int x, int y) {
    if (level.Slots is { } slots) {
      for (var i = 0; i < slots.Length && i < level.Items.Count; ++i)
        if (slots[i].Contains(x, y))
          return level.Items[i] is ToolStripSeparator ? -1 : i;

      return -1;
    }

    var top = 1 + this.SearchHeight(level);
    for (var i = 0; i < level.Items.Count; ++i) {
      var item = level.Items[i];
      if (!RowVisible(level, item))
        continue;

      var height = item is ToolStripSeparator ? SeparatorHeight : _theme.RowHeight;
      if (y >= top && y < top + height)
        return item is ToolStripSeparator ? -1 : i;

      top += height;
    }

    return -1;
  }

  /// <summary>The row at <paramref name="index"/> within its popup.</summary>
  private Rectangle RowBounds(Level level, int index) {
    if (level.Slots is { } slots)
      return index < slots.Length ? slots[index] : Rectangle.Empty;

    var top = 1 + this.SearchHeight(level);
    for (var i = 0; i < index; ++i) {
      var item = level.Items[i];
      if (RowVisible(level, item))
        top += item is ToolStripSeparator ? SeparatorHeight : _theme.RowHeight;
    }

    return new(1, top, level.Size.Width - 2, level.Items[index] is ToolStripSeparator ? SeparatorHeight : _theme.RowHeight);
  }

  /// <summary><paramref name="part"/> of a row as it is, or its mirror image in the row when the level is right to left.</summary>
  private static Rectangle InRow(Level level, Rectangle row, Rectangle part)
      => level.RightToLeft ? part with { X = row.X + row.Right - part.Right } : part;

  /// <summary>Paints one level: background, rows (mark/icon, text, shortcut, arrow), border.</summary>
  private void PaintLevel(Level level, IGraphics g) {
    var theme = this.ThemeOf(level);
    var size = level.Size;
    g.FillRectangle(theme.ControlBackground, new(0, 0, size.Width, size.Height));

    var top = 1;
    if (level.Searchable) {
      var field = new Rectangle(1, top, size.Width - 2, _theme.RowHeight);
      GlyphRenderer.DrawSearchField(g, theme, field, enabled: true, showClear: level.Filter.Length > 0);

      var textRect = new Rectangle(
          field.X + GlyphRenderer.SearchGlyphZoneWidth,
          field.Y,
          Math.Max(0, field.Width - GlyphRenderer.SearchGlyphZoneWidth - GlyphRenderer.SearchClearZoneWidth),
          field.Height);

      var typed = level.Filter.Length > 0;
      g.DrawText(
          typed ? level.Filter : Strings.SearchPlaceholder,
          theme.DefaultFont,
          typed ? theme.ControlText : theme.DisabledText,
          textRect,
          ContentAlignment.MiddleLeft);

      top += _theme.RowHeight;
    }

    // The leading columns: one carrying the icon, or the mark of an item without one; a separate
    // check column first when the menu asks for it; neither when it shows no margins at all.
    var leading = LeadingWidth(level);
    var checkMargin = level.DropDown is ToolStripDropDownMenu { ShowCheckMargin: true };
    var imageMargin = level.DropDown is not ToolStripDropDownMenu { ShowImageMargin: false };
    var imageColumn = checkMargin ? IconColumnWidth : 0;
    var rightToLeft = level.RightToLeft;
    var slots = level.Slots;
    var columnTop = top;
    for (var i = 0; i < level.Items.Count; ++i) {
      var item = level.Items[i];
      if (!RowVisible(level, item))
        continue;

      Rectangle row;
      if (slots is null) {
        row = new(1, top, size.Width - 2, item is ToolStripSeparator ? SeparatorHeight : theme.RowHeight);
        top += row.Height;
      } else if (i < slots.Length && slots[i].Height > 0)
        row = slots[i];
      else
        continue; // added since the level was laid out

      if (item is ToolStripSeparator) {
        var line = InRow(level, row, new(row.X + leading, row.Y + (SeparatorHeight / 2), row.Width - leading, 1));
        g.DrawLine(theme.Border, line.X, line.Y, line.Right - 1, line.Y);
        continue;
      }

      if (item is ToolStripControlHost && level.Surface is not null)
        continue; // the control paints itself, in its own peer

      if (slots is not null && item is ToolStripMenuItem { BarBreak: true } && row.Y == columnTop && (rightToLeft ? row.Right < size.Width - 1 : row.X > 1)) {
        var bar = rightToLeft ? row.Right + (ColumnBarWidth / 2) : row.X - ColumnBarWidth + (ColumnBarWidth / 2);
        g.DrawLine(theme.Border, bar, row.Y, bar, size.Height - 2);
      }

      var rowHeight = row.Height;
      var hovered = i == level.HoverIndex && item.Enabled;
      var textColor = !item.Enabled ? theme.DisabledText : hovered ? theme.SelectionText : theme.ControlText;
      if (item is ToolStripMenuItem { OwnerDraw: true } drawn) {
        drawn.PaintOwnerDrawn(g, theme, i, row, hovered);
        PaintArrow();
        continue;
      }

      item.PaintBackgroundImage(g, row, _backend);
      if (hovered)
        GlyphRenderer.FillSelection(g, theme, row);

      var edge = rowHeight - 6;
      var icon = imageMargin
          ? item.ResolveImage(_backend, IconPlacement.DeviceSize(g, new Size(edge, edge)), theme, hovered ? ImageDrawState.Selected : ImageDrawState.Normal)
          : null;
      if (icon is not null)
        item.DrawIcon(g, icon, InRow(level, row, new(row.X + imageColumn + ((IconColumnWidth - edge) / 2), row.Y + 3, edge, edge)), rightToLeft);

      if ((checkMargin || (imageMargin && icon is null)) && item is ToolStripMenuItem { Checked: true } checkedItem) {
        var markX = rightToLeft ? row.Right - IconColumnWidth : row.X;
        if (checkedItem.CheckState == CheckState.Indeterminate)
          ToolStripRenderer.PaintMixedMark(g, textColor, markX, row.Y, IconColumnWidth, rowHeight);
        else if (checkedItem.CheckedGroup is not null)
          ToolStripRenderer.PaintRadioMark(g, textColor, markX, row.Y, IconColumnWidth, rowHeight);
        else
          ToolStripRenderer.PaintCheckMark(g, textColor, markX, row.Y, IconColumnWidth, rowHeight);
      }

      var textRect = InRow(level, row, new(row.X + leading, row.Y, row.Width - leading - ArrowColumnWidth, rowHeight));
      var font = item.Font ?? theme.DefaultFont;
      ToolStripRenderer.PaintMnemonicText(g, font, textColor, item, textRect, rightToLeft);

      if (item is ToolStripMenuItem { ShortcutText.Length: > 0 } withShortcut)
        g.DrawText(withShortcut.ShortcutText, font, textColor, textRect, rightToLeft ? ContentAlignment.MiddleLeft : ContentAlignment.MiddleRight);

      PaintArrow();

      void PaintArrow() {
        if (item is ToolStripDropDownItem { CanOpenDropDown: true })
          Glyphs.PaintTriangle(g, textColor, InRow(level, row, new(row.Right - ArrowColumnWidth + 5, row.Y + ((rowHeight - 7) / 2), 4, 7)),
              rightToLeft ? GlyphDirection.Left : GlyphDirection.Right);
      }
    }

    g.DrawRectangle(theme.Border, new(0, 0, size.Width - 1, size.Height - 1));
  }
}
