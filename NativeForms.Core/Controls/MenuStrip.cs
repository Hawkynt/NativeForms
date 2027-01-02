using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>
/// The application menu bar: a horizontal, owner-drawn row of top-level items whose drop-downs open
/// through the shared <see cref="MenuDropDown"/> engine — icons, check marks, shortcut text, cascading
/// submenus and light dismiss included. Clicking or Enter opens a drop-down, Left/Right walk the
/// top-level items (switching an open menu live), Up/Down move inside the drop-down and Escape walks
/// the cascade closed. Registered shortcut chords (<see cref="ToolStripMenuItem.ShortcutKeys"/>) are
/// dispatched through <see cref="ProcessShortcut"/>.
/// </summary>
/// <remarks>
/// The bar is owner-drawn on every backend for now; the native menu bar mapping (Win32 <c>HMENU</c>,
/// <c>GtkMenuBar</c>, <c>NSMenu</c>) is tracked in <c>docs/PRD.md</c> §7.6. Shortcuts and
/// Alt+mnemonics are dispatched form-wide through the owning form's dialog-key chain, which every
/// focused owner-drawn surface and native widget feeds — the form finds its menu strips and routes chords into
/// <see cref="ProcessShortcut"/> and Alt+letter into <see cref="OpenMnemonic"/>.
/// </remarks>
[DesignerCategory("Menus and navigation")]
public partial class MenuStrip : ToolStripBase {
  /// <inheritdoc/>
  private protected override AccessibleRole DefaultAccessibleRole => AccessibleRole.MenuBar;

  /// <summary>The horizontal padding on each side of a top-level item's caption.</summary>
  internal const int ItemPadding = 8;

  private MenuDropDown? _dropDown;
  private int _hoverIndex = -1;
  private int _openIndex = -1;
  private int _pressedCommand = -1;

  /// <summary>The control that had the focus before the bar took it for a menu, which gets it back after.</summary>
  private Control? _focusReturn;

  /// <summary>Cached size per item, index-aligned with <see cref="ToolStripBase.Items"/>; width 0 marks an
  /// unmeasured slot. Invalidated by the Items.Changed hook, by (un)realization and by a theme
  /// font swap, so per-event hit-testing stops re-measuring text natively on every mouse move.</summary>
  private Size[]? _itemSizes;

  /// <summary>The theme font the cache was measured with; a different snapshot voids it.</summary>
  private Font _measuredFont;

  /// <inheritdoc cref="Control.AutoSize"/>
  /// <remarks>On by default, as in Windows Forms: the bar grows to one line of items; off, it keeps the height it is given.</remarks>
  [DesignerBrowsable(true)]
  public override bool AutoSize {
    get => base.AutoSize;
    set => base.AutoSize = value;
  }

  /// <inheritdoc cref="Control.AutoSizeChanged"/>
  public new event EventHandler? AutoSizeChanged {
    add => base.AutoSizeChanged += value;
    remove => base.AutoSizeChanged -= value;
  }

  /// <summary>The strip grows to its row of items itself, on realization and on theme and font
  /// changes; the container's auto-size pass leaves it alone.</summary>
  internal override bool SizesItself => true;

  /// <inheritdoc/>
  private protected override void OnAutoSizeSwitched() => this.GrowToContentHeight();

  /// <inheritdoc/>
  internal override Rectangle ItemBounds(ToolStripItem item) {
    var index = this.Items.IndexOf(item);
    return index < 0 || !item.Available ? Rectangle.Empty : this.ItemSlot(index, item);
  }

  /// <summary>A menu bar creates a <see cref="ToolStripMenuItem"/>, or a <see cref="ToolStripSeparator"/> for the text <c>"-"</c>, as in Windows Forms.</summary>
  /// <inheritdoc/>
  protected internal override ToolStripItem CreateDefaultItem(string? text, IImage? image, EventHandler? onClick)
    => ToolStripItemFactory.CreateMenuItem(text, image, onClick);

  /// <summary>Creates an empty menu bar.</summary>
  public MenuStrip() {
    this.AutoSize = true;
    this.Items.Changed += (_, _) => {
      _itemSizes = null;
      if (!_measuring) // a MeasureItem handler that changes its item has the next pass measure it again, not this one
        this.GrowToContentHeight();
      this.Invalidate();
    };
  }

  /// <summary>
  /// The icons items without their own <see cref="ToolStripItem.ImageList"/> take their
  /// <see cref="ToolStripItem.ImageIndex"/>/<see cref="ToolStripItem.ImageKey"/> from, as in Windows Forms,
  /// or <see langword="null"/>. Kept on <see cref="ToolStripBase.Items"/>, so the strip carries no extra field.
  /// </summary>
  public ImageList? ImageList {
    get => this.Items.ImageList;
    set {
      this.BindImageListAnimation(this.Items.ImageList, value);
      this.Items.ImageList = value;
    }
  }

  /// <summary>The index of the top-level item whose drop-down is open, or -1.</summary>
  public int OpenIndex => _openIndex;

  /// <inheritdoc/>
  protected override bool Focusable => true;

  /// <summary>The bar is reached with Alt, not Tab — matching Windows Forms.</summary>
  private protected override bool DefaultTabStop => false;

  /// <summary>
  /// Claims the keys an open menu (or a keyboard-hovered bar) consumes, keeping the form's
  /// dialog-key handling — Enter → AcceptButton, Escape → CancelButton, Tab navigation — out of a
  /// running menu interaction.
  /// </summary>
  protected override bool IsInputKey(Keys keyData)
      => _dropDown is { IsOpen: true }
          ? keyData is Keys.Enter or Keys.Escape or Keys.Tab
          : _hoverIndex >= 0 && (keyData == Keys.Enter || this.HoveredItem?.IsInputKey(keyData) == true);

  /// <summary>The top-level item the keyboard is on, or <see langword="null"/>.</summary>
  private ToolStripItem? HoveredItem => _hoverIndex >= 0 && _hoverIndex < this.Items.Count ? this.Items[_hoverIndex] : null;

  /// <summary>The highlighted top-level item: the one whose menu is open, else the one the pointer or the keyboard is on.</summary>
  internal override ToolStripItem? SelectedItem => _openIndex >= 0 && _openIndex < this.Items.Count ? this.Items[_openIndex] : this.HoveredItem;

  /// <inheritdoc/>
  internal override void SelectItem(ToolStripItem item) {
    var index = this.Items.IndexOf(item);
    if (index < 0 || !item.Available)
      return;

    this.MoveHighlight(index, _openIndex);
    this.Invalidate();
  }

  /// <summary>Sets the hovered and the open item; when that changes the highlighted one, both items hear it.</summary>
  private void MoveHighlight(int hover, int open) {
    var old = this.SelectedItem;
    _hoverIndex = hover;
    _openIndex = open;
    var now = this.SelectedItem;
    if (ReferenceEquals(old, now))
      return;

    old?.RaiseSelectedChanged();
    now?.RaiseSelectedChanged();
  }

  /// <summary>
  /// Dispatches a shortcut chord (for example <c>Keys.Control | Keys.S</c>) to the first enabled,
  /// visible menu item registered for it, searching the whole item tree. Returns whether one fired.
  /// </summary>
  internal bool ProcessShortcut(Keys keyData)
      => keyData != Keys.None && (keyData & Keys.KeyCode) != Keys.None && this.DispatchShortcut(this.Items, keyData);

  /// <summary>
  /// Activates the top-level item whose mnemonic matches <paramref name="mnemonic"/> (uppercased) —
  /// the form-wide Alt+letter activation: opens its menu, or runs it when it is a command on the bar.
  /// Focuses the bar first so an open menu keeps receiving keys. Returns whether an enabled item matched.
  /// </summary>
  internal bool OpenMnemonic(char mnemonic) {
    var index = this.MnemonicItem(mnemonic);
    if (index < 0)
      return false;

    this.TakeFocus();
    if (!this.Items[index].ProcessMnemonic(mnemonic))
      this.Activate(index);
    return true;
  }

  /// <summary>
  /// F10 on the form whose main menu this is: focuses the bar and opens the first visible, enabled menu.
  /// Returns whether there was one.
  /// </summary>
  internal bool OpenFirstMenu() {
    if (!this.Visible || !this.Enabled)
      return false;

    for (var i = 0; i < this.Items.Count; ++i) {
      if (this.Items[i] is not ToolStripDropDownItem { Visible: true, Enabled: true, HasDropDownItems: true })
        continue;

      this.TakeFocus();
      this.OpenDropDown(i);
      return true;
    }

    return false;
  }

  /// <summary>The visible, enabled top-level item whose mnemonic is <paramref name="upper"/>, or -1.</summary>
  private int MnemonicItem(char upper) {
    for (var i = 0; i < this.Items.Count; ++i) {
      var item = this.Items[i];
      if (item.Available && item.Enabled && item.MnemonicIndex >= 0 && char.ToUpperInvariant(item.DisplayText[item.MnemonicIndex]) == upper)
        return i;
    }

    return -1;
  }

  /// <summary>Whether the item at <paramref name="index"/> is a command on the bar: a menu item with no drop-down of its own.</summary>
  private bool IsCommand(int index)
      => index >= 0 && index < this.Items.Count && this.Items[index] is ToolStripMenuItem { CanOpenDropDown: false };

  /// <summary>Opens the item's menu, or — for a command on the bar — closes any open menu and runs it.</summary>
  private void Activate(int index) {
    if (!this.IsCommand(index)) {
      this.OpenDropDown(index);
      return;
    }

    this.CloseDropDown();
    this.RaiseItemClicked(this.Items[index]);
    this.Items[index].PerformClick();
    this.EndFocusedInteraction();
  }

  /// <summary>Focuses the bar for a menu interaction, remembering the control that had the focus to give it back after.</summary>
  private void TakeFocus() {
    if (!this.Focused && this.FindForm()?.ActiveControl is { } active && !ReferenceEquals(active, this))
      _focusReturn = active;

    this.Focus();
  }

  /// <inheritdoc/>
  internal override Control? FocusReturn => _focusReturn;

  /// <inheritdoc/>
  private protected override Control? ReleaseFocusReturn() {
    var control = _focusReturn;
    _focusReturn = null;
    return control;
  }

  /// <summary>Opens the drop-down of the item at <paramref name="index"/> below the bar.</summary>
  public void OpenDropDown(int index) {
    if (index < 0 || index >= this.Items.Count || this.Backend is null)
      return;

    if (this.Items[index] is not ToolStripDropDownItem { CanOpenDropDown: true } item || !item.Enabled)
      return;

    // Open first: switching menus re-enters Closed (which resets the open index) via CloseAll. The
    // bar stays in menu mode through the switch, so it reports no deactivation in between.
    var wasActive = _openIndex >= 0;
    _switching = wasActive;
    bool opened;
    try {
      var direction = item.DropDownDirection;
      opened = this.Engine.Open(item.DropDown, this.PointToScreen(DropDownAnchor(this.ItemSlot(index, item), direction)), direction: direction);
    } finally {
      _switching = false;
    }

    if (opened) {
      this.MoveHighlight(_hoverIndex, index);
      if (!wasActive)
        this.OnMenuActivate(EventArgs.Empty);
    } else if (wasActive) {
      this.OnMenuDeactivate(EventArgs.Empty); // the menu it replaced closed, and nothing took its place
      this.EndFocusedInteraction();
    }

    this.Invalidate();
  }

  /// <summary>Closes the open drop-down cascade, if any, unless the drop-down keeps itself open.</summary>
  public void CloseDropDown() => _dropDown?.CloseAll(ToolStripDropDownCloseReason.CloseCalled);

  /// <summary>Set while one top-level menu replaces another, so the close in between is no deactivation.</summary>
  private bool _switching;

  /// <summary>Set while an item's <see cref="ToolStripMenuItem.MeasureItem"/> runs.</summary>
  private bool _measuring;

  /// <summary>Raised when the bar enters menu mode: the first of its drop-downs opens.</summary>
  public event EventHandler? MenuActivate;

  /// <summary>Raised when the bar leaves menu mode: its open drop-down closed and none replaced it.</summary>
  public event EventHandler? MenuDeactivate;

  /// <summary>Raises <see cref="MenuActivate"/>.</summary>
  protected virtual void OnMenuActivate(EventArgs e) => this.MenuActivate?.Invoke(this, e);

  /// <summary>Raises <see cref="MenuDeactivate"/>.</summary>
  protected virtual void OnMenuDeactivate(EventArgs e) => this.MenuDeactivate?.Invoke(this, e);

  /// <summary>The Windows Forms default of 200×24.</summary>
  protected override Size DefaultSize => new(200, 24);

  /// <summary>One text line plus the room above and below it and the bar's padding, or more for an item with a taller font or one the application measures taller.</summary>
  private protected override int MinimumContentHeight {
    get {
      if (!this.AutoSize)
        return 0;

      var height = this.LineHeight(this.Theme.DefaultFont);
      for (var i = 0; i < this.Items.Count; ++i)
        if (this.Items[i] is { Available: true } item && (item.Font is not null || item is ToolStripMenuItem { OwnerDraw: true }))
          height = Math.Max(height, this.ItemSize(i, item).Height);

      return height + this.RowMargin(0) + this.Padding.Vertical;
    }
  }

  /// <summary>The height a caption in <paramref name="font"/> needs on the bar.</summary>
  private int LineHeight(Font font) => (this.Backend?.MeasureText("Ag", font).Height ?? 0) + (this.IsWindowsForms ? 4 : 8);

  /// <inheritdoc/>
  private protected override void OnStripLayoutChanged() {
    _itemSizes = null; // the spacing counts in an item's height
    base.OnStripLayoutChanged();
  }

  private protected override void OnRealized(IControlPeer peer) {
    _itemSizes = null; // measurements now come from the live backend
    base.OnRealized(peer);
  }

  private protected override void OnUnrealized() {
    base.OnUnrealized();
    _dropDown?.CloseAll();
    _dropDown = null;
    _openIndex = -1;
    _itemSizes = null;
    _focusReturn = null;
  }

  /// <summary>The lazily created drop-down engine, wired to reset the bar state on close.</summary>
  private MenuDropDown Engine {
    get {
      var engine = _dropDown;
      if (engine is null) {
        _dropDown = engine = new(this.Backend!, this.Theme);
        engine.Closed += (_, _) => {
          var wasActive = _openIndex >= 0;
          this.MoveHighlight(_hoverIndex, -1);
          this.Invalidate();
          if (wasActive && !_switching) {
            this.OnMenuDeactivate(EventArgs.Empty);
            this.EndFocusedInteraction();
          }
        };
        engine.BarMove = this.OnBarMove;
      }

      // Refreshed on every access rather than captured once: the bar may have been realized
      // — or reparented onto another form — after the engine was built.
      engine.Owner = this.OwnerWindowPeer;
      return engine;
    }
  }

  /// <inheritdoc/>
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics;
    var theme = this.Theme;
    var renderer = this.Renderer;
    var args = ToolStrip.RenderArguments.Shared;
    var full = new Rectangle(0, 0, this.Width, this.Height);
    var strip = args.Strip;
    strip.Graphics = g;
    strip.Theme = theme;
    strip.ToolStrip = this;
    strip.AffectedBounds = full;
    strip.BackColor = theme.ControlBackground;
    renderer.DrawToolStripBackground(strip);
    this.PaintBackgroundImage(g, full, e.ClipRectangle);
    this.PaintMdiGlyphs(g, theme);

    var padding = this.Padding;
    var x = this.ItemsLeft;
    var rowHeight = Math.Max(0, this.Height - padding.Vertical);
    for (var i = 0; i < this.Items.Count; ++i) {
      var item = this.Items[i];
      if (!item.Available)
        continue;

      var width = this.ItemWidth(i, item);
      var margin = item.Margin;
      var rect = new Rectangle(x + margin.Left, padding.Top + margin.Top, width, Math.Max(0, rowHeight - margin.Vertical));
      var open = i == _openIndex;
      var active = open || (i == _hoverIndex && item.Enabled);
      x += width + margin.Horizontal;
      item.PaintBackgroundImage(g, rect, this.Backend);
      if (item is ToolStripMenuItem { OwnerDraw: true } drawn) {
        drawn.PaintOwnerDrawn(g, theme, i, rect, active);
        continue;
      }

      var background = args.Item;
      StatusStrip.FillItemArgs(background, g, theme, this, item, rect);
      background.Selected = active;
      background.Pressed = open;
      renderer.DrawMenuItemBackground(background);

      var text = args.Text;
      StatusStrip.FillItemArgs(text, g, theme, this, item, rect);
      text.Selected = active;
      text.Pressed = open;
      text.Text = item.DisplayText;
      text.TextFont = item.Font ?? theme.DefaultFont;
      text.TextColor = !item.Enabled ? theme.DisabledText : active ? theme.SelectionText : theme.ControlText;
      text.TextDirection = ToolStripTextDirection.Horizontal;
      text.TextFormat = TextFormatFlags.VerticalCenter | TextFormatFlags.Left;
      text.TextRectangle = new(rect.X + ItemPadding, rect.Y, width - (2 * ItemPadding), rect.Height);
      renderer.DrawItemText(text);
    }

    renderer.DrawToolStripBorder(strip);
  }

  /// <inheritdoc/>
  protected override void OnMouseDown(MouseEventArgs e) {
    base.OnMouseDown(e);
    this.TakeFocus();
    if (this.HandleMdiMouseDown(e) || e.Button != MouseButtons.Left)
      return;

    var index = this.ItemAt(e.X);
    if (index < 0)
      return;

    if (index == _openIndex)
      this.CloseDropDown();
    else if (this.IsCommand(index)) {
      // A command runs on the release, as on a native menu bar, so sliding off it cancels.
      this.CloseDropDown();
      if (this.Items[index].Enabled)
        _pressedCommand = index;
    } else
      this.OpenDropDown(index);
  }

  /// <inheritdoc/>
  protected override void OnMouseUp(MouseEventArgs e) {
    base.OnMouseUp(e);
    if (this.HandleMdiMouseUp(e))
      return;

    var pressed = _pressedCommand;
    _pressedCommand = -1;
    if (pressed >= 0 && e.Button == MouseButtons.Left && e.Y >= 0 && e.Y < this.Height && this.ItemAt(e.X) == pressed)
      this.Activate(pressed);
  }

  /// <summary>
  /// Motion the open drop-down's grab redirected to its own surface, reported in screen coordinates.
  /// While a menu is open the bar never sees such motion directly, so this is the only way the
  /// classic gesture — sliding along the bar switches the open menu live — survives the grab: map the
  /// point back onto the bar and open that item's drop-down.
  /// </summary>
  private void OnBarMove(Point screen) {
    if (_openIndex < 0)
      return;

    var origin = this.PointToScreen(Point.Empty);
    var index = this.ItemAt(screen.X - origin.X);
    if (index >= 0 && index != _openIndex)
      this.OpenDropDown(index);
  }

  /// <inheritdoc/>
  protected override void OnMouseMove(MouseEventArgs e) {
    base.OnMouseMove(e);
    var index = this.ItemAt(e.X);
    if (index == _hoverIndex)
      return;

    this.MoveHighlight(index, _openIndex);
    this.Invalidate();

    // The classic menu gesture: while a menu is open, sliding along the bar switches it live.
    if (_openIndex >= 0 && index >= 0 && index != _openIndex)
      this.OpenDropDown(index);
  }

  /// <inheritdoc/>
  protected override void OnMouseLeave(EventArgs e) {
    base.OnMouseLeave(e);
    if (_hoverIndex < 0)
      return;

    this.MoveHighlight(-1, _openIndex);
    this.Invalidate();
  }

  /// <inheritdoc/>
  protected override void OnKeyDown(KeyEventArgs e) {
    base.OnKeyDown(e);
    var engine = _dropDown;
    if (engine is { IsOpen: true }) {
      if (engine.HandleKeyDown(e)) {
        e.Handled = true;
        return;
      }

      // Left/Right fell through the cascade: walk the top-level items with the menu open.
      if (e.KeyCode is Keys.Left or Keys.Right) {
        this.OpenDropDown(this.NextItem(_openIndex, e.KeyCode == Keys.Right ? +1 : -1));
        e.Handled = true;
      }

      return;
    }

    // The item the keyboard is on sees the key first and may keep it, or claim it as its own input.
    if (this.HoveredItem is { } hovered && (hovered.ProcessDialogKey(e.KeyData) || hovered.IsInputKey(e.KeyData))) {
      e.Handled = true;
      return;
    }

    switch (e.KeyCode) {
      case Keys.Right:
        this.MoveHover(+1);
        e.Handled = true;
        return;

      case Keys.Left:
        this.MoveHover(-1);
        e.Handled = true;
        return;

      case Keys.Enter:
        if (_hoverIndex >= 0) {
          this.Activate(_hoverIndex);
          e.Handled = true;
        }

        return;

      case Keys.Down:
        if (_hoverIndex >= 0) {
          this.OpenDropDown(_hoverIndex);
          e.Handled = true;
        }

        return;

      default:
        if (this.ProcessShortcut(e.KeyData))
          e.Handled = true;

        return;
    }
  }

  /// <inheritdoc/>
  protected override void OnKeyPress(KeyPressEventArgs e) {
    base.OnKeyPress(e);
    if (char.IsControl(e.KeyChar))
      return;

    var engine = _dropDown;
    if (engine is { IsOpen: true }) {
      e.Handled = engine.HandleKeyPress(e.KeyChar);
      return;
    }

    // A bare mnemonic letter activates the matching top-level item while the bar has focus.
    var index = this.MnemonicItem(char.ToUpperInvariant(e.KeyChar));
    if (index < 0)
      return;

    if (!this.Items[index].ProcessMnemonic(e.KeyChar))
      this.Activate(index);
    e.Handled = true;
  }

  /// <summary>Moves the keyboard hover to the next visible item in <paramref name="direction"/>.</summary>
  private void MoveHover(int direction) {
    var next = this.NextItem(_hoverIndex, direction);
    if (next == _hoverIndex)
      return;

    this.MoveHighlight(next, _openIndex);
    this.Invalidate();
  }

  /// <summary>The index of the next visible item after <paramref name="start"/>, wrapping around.</summary>
  private int NextItem(int start, int direction) {
    var count = this.Items.Count;
    if (count == 0)
      return -1;

    var index = start;
    for (var step = 0; step < count; ++step) {
      index = ((index + direction) % count + count) % count;
      if (this.Items[index].Available)
        return index;
    }

    return start;
  }

  /// <summary>The pixel width of the top-level item at <paramref name="index"/>, from the cache
  /// when it is warm, measured (and cached) otherwise.</summary>
  private int ItemWidth(int index, ToolStripItem item) => this.ItemSize(index, item).Width;

  /// <summary>As <see cref="ItemWidth"/>, with the height the item needs.</summary>
  private Size ItemSize(int index, ToolStripItem item) {
    var font = this.Theme.DefaultFont;
    var cache = _itemSizes;
    if (cache is null || cache.Length != this.Items.Count || _measuredFont != font) {
      _itemSizes = cache = new Size[this.Items.Count];
      _measuredFont = font;
    }

    var size = cache[index];
    if (size.Width == 0)
      cache[index] = size = this.MeasureItem(index, item);

    return size;
  }

  /// <summary>Measures one top-level item: padded caption plus an optional icon.</summary>
  private Size MeasureItem(int index, ToolStripItem item) {
    var height = this.LineHeight(item.Font ?? this.Theme.DefaultFont);
    if (!item.AutoSize && item.Size.Width > 0)
      return new(item.Size.Width, height);

    var width = (2 * ItemPadding) + this.MeasureItemText(item);
    if (item.HasIcon)
      width += 20;

    if (item is not ToolStripMenuItem { OwnerDraw: true } drawn || this.Backend is not { } backend)
      return new(width, height);

    IBitmapSurface? surface = null;
    var outer = _measuring;
    _measuring = true;
    try {
      var size = drawn.MeasureOwnerDrawn(backend, ref surface, this.Theme, index, new(width - (2 * ItemPadding), height));
      return new((2 * ItemPadding) + size.Width, size.Height);
    } finally {
      _measuring = outer;
      surface?.Dispose();
    }
  }

  /// <summary>Where the first top-level item starts: within the padding, after a maximized child's window icon.</summary>
  private int ItemsLeft => this.MdiLeadingWidth + this.Padding.Left;

  /// <summary>The top-level item's box on the bar: its offset and width, the bar's height within its padding, less its margin.</summary>
  private Rectangle ItemSlot(int index, ToolStripItem item) {
    var (padding, margin) = (this.Padding, item.Margin);
    return new(this.ItemLeft(index) + margin.Left, padding.Top + margin.Top, this.ItemWidth(index, item), Math.Max(0, this.Height - padding.Vertical - margin.Vertical));
  }

  /// <inheritdoc/>
  internal override void ShowItemDropDown(ToolStripDropDownItem item) => this.OpenDropDown(this.Items.IndexOf(item));

  /// <inheritdoc/>
  internal override Point DropDownLocationOf(ToolStripDropDownItem item) {
    var index = this.Items.IndexOf(item);
    if (index < 0 || this.Backend is null)
      return Point.Empty;

    return this.PointToScreen(DropDownOrigin(this.ItemSlot(index, item), item.DropDownDirection, this.Engine.ComputeSize(item.DropDownItems)));
  }

  /// <summary>The x-offset of the visible item at <paramref name="index"/>, before its margin.</summary>
  private int ItemLeft(int index) {
    var x = this.ItemsLeft;
    for (var i = 0; i < index; ++i) {
      var item = this.Items[i];
      if (item.Available)
        x += this.ItemWidth(i, item) + item.Margin.Horizontal;
    }

    return x;
  }

  /// <summary>The index of the visible item under x-coordinate <paramref name="x"/>, or -1.</summary>
  private int ItemAt(int x) {
    var left = this.ItemsLeft;
    for (var i = 0; i < this.Items.Count; ++i) {
      var item = this.Items[i];
      if (!item.Available)
        continue;

      var width = this.ItemWidth(i, item);
      var margin = item.Margin;
      left += margin.Left;
      if (x >= left && x < left + width)
        return i;

      left += width + margin.Right;
    }

    return -1;
  }

  /// <summary>Measures an item's caption with the backend's text engine (falls back to zero before realization).</summary>
  private int MeasureItemText(ToolStripItem item)
      => this.Backend?.MeasureText(item.DisplayText, item.Font ?? this.Theme.DefaultFont).Width ?? 0;

  /// <summary>Depth-first shortcut dispatch over an item tree, through each item's <see cref="ToolStripItem.ProcessCmdKey"/>.</summary>
  private bool DispatchShortcut(ToolStripItemCollection items, Keys keyData) {
    var m = Message.Create(this.Handle, (keyData & Keys.Alt) != 0 ? 0x0104 : 0x0100, (nint)(int)(keyData & Keys.KeyCode), 0);
    return ToolStripItem.DispatchCmdKey(items, ref m, keyData);
  }
}
