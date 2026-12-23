using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>
/// An owner-drawn toolbar: a horizontal row of <see cref="ToolStripButton"/>s (icon + optional
/// caption, hover/pressed/toggled states, command wiring), separators, and drop-down/split buttons
/// whose menus open through the shared <see cref="MenuDropDown"/> engine. When the bar is too narrow
/// the trailing items collapse behind an overflow chevron that opens them as a popup menu.
/// </summary>
[DesignerCategory("Menus and navigation")]
public class ToolStrip : OwnerDrawnControl {
  /// <inheritdoc/>
  private protected override AccessibleRole DefaultAccessibleRole => AccessibleRole.ToolBar;

  /// <summary>The horizontal padding inside a button, and the gap between its icon and caption.</summary>
  internal const int ButtonPadding = 4;

  /// <summary>The edge length of a button icon.</summary>
  internal const int IconSize = 16;

  /// <summary>The pixel width of a separator item.</summary>
  internal const int SeparatorWidth = 7;

  /// <summary>The width of the arrow zone of drop-down and split buttons.</summary>
  internal const int ArrowZoneWidth = 12;

  /// <summary>The width of the overflow chevron zone at the right edge.</summary>
  internal const int ChevronWidth = 16;

  private MenuDropDown? _dropDown;
  private int _hoverIndex = -1;
  private int _pressedIndex = -1;

  /// <summary>The item a press armed for reordering, and where the press landed.</summary>
  private int _dragIndex = -1;
  private int _dragOriginX;
  private bool _dragging;
  private List<ToolStripItem>? _overflow;

  /// <summary>Cached per-item pixel widths, index-aligned with <see cref="Items"/>; 0 marks an
  /// unmeasured slot. Invalidated by the Items.Changed hook, by (un)realization and by a theme
  /// font swap, so per-event hit-testing stops re-measuring text natively on every mouse move.</summary>
  private int[]? _itemWidths;

  /// <summary>The theme font the cache was measured with; a different snapshot voids it.</summary>
  private Font _measuredFont;

  /// <summary>The floating tip for the hovered item: its surface, delay timer and current state.
  /// An item owns no peer, so the bar shows the tip on its behalf — the per-item sibling of the
  /// <see cref="ToolTip"/> component, sharing its delays and popup painting.</summary>
  private HoverTip? _tip;

  /// <summary>Creates an empty toolbar, auto-sized as in Windows Forms.</summary>
  public ToolStrip() {
    this.AutoSize = true;
    this.Items = new();
    this.Items.Changed += (_, _) => {
      _itemWidths = null;
      this.SyncHostedControls();
      this.UpdateMarquee();
      this.PerformLayout();
      this.Invalidate();
    };
  }

  /// <summary>The toolbar items. Mutating the collection (or any item in it) repaints the bar.</summary>
  public ToolStripItemCollection Items { get; }

  /// <summary>
  /// The icons items without their own <see cref="ToolStripItem.ImageList"/> take their
  /// <see cref="ToolStripItem.ImageIndex"/>/<see cref="ToolStripItem.ImageKey"/> from, as in Windows Forms,
  /// or <see langword="null"/>. Kept on <see cref="Items"/>, so the strip carries no extra field.
  /// </summary>
  public ImageList? ImageList {
    get => this.Items.ImageList;
    set {
      this.BindImageListAnimation(this.Items.ImageList, value);
      this.Items.ImageList = value;
    }
  }

  /// <summary>Whether the bar currently needs the overflow chevron.</summary>
  public bool HasOverflow => this.FirstOverflowIndex() < this.Items.Count;

  /// <summary>The Windows Forms default of 100×25.</summary>
  protected override Size DefaultSize => new(100, 25);

  /// <inheritdoc cref="Control.AutoSize"/>
  /// <remarks>On by default, as in Windows Forms: the bar grows to one row of items (the taller of an icon and a text line, plus the button padding); off, it keeps the height it is given.</remarks>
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

  /// <summary>One row of items: a 16 px icon or a text line, whichever is taller, plus the button
  /// padding above and below and the bottom border.</summary>
  private protected override int MinimumContentHeight {
    get {
      if (!this.AutoSize)
        return 0;

      var line = this.Backend?.MeasureText("Ag", this.Theme.DefaultFont).Height ?? 0;
      return Math.Max(IconSize, line) + (2 * ButtonPadding) + 1;
    }
  }

  private protected override void OnRealized(IControlPeer peer) {
    base.OnRealized(peer);
    _itemWidths = null; // measurements now come from the live backend
    this.SyncHostedControls();
    this.UpdateMarquee();

    // Item widths are measured through the backend, which exists only now: the hosts move into their
    // real slots before the form is shown rather than on its first paint.
    this.PerformLayout();
  }

  /// <summary>A new font measures the items anew, which moves the hosts behind them.</summary>
  private protected override void OnAppearanceChanged() {
    base.OnAppearanceChanged();
    this.PerformLayout();
  }

  /// <summary>So does a new theme, whose default font the items are measured in.</summary>
  private protected override void OnThemeChanged() {
    base.OnThemeChanged();
    this.PerformLayout();
  }

  /// <summary>
  /// Lays out any ordinary children (anchor and dock, as every container) and then puts each hosted
  /// control into its item slot. This is the only place a hosted control is moved. The pass runs
  /// under <see cref="Control.PerformLayout()"/>'s re-entry guard, so a hosted control that answers its
  /// new bounds by resizing itself cannot start another pass from inside this one: it keeps the size
  /// it chose, and the bar does not fight it on every paint (#459).
  /// </summary>
  private protected override void OnLayout() {
    base.OnLayout();
    if (this.Items.Count > 0)
      this.PlaceHostedControls();
  }

  /// <summary>Parents any hosted control that is not yet a child of this bar into it.</summary>
  private void SyncHostedControls() {
    for (var i = 0; i < this.Items.Count; ++i)
      if (this.Items[i] is ToolStripControlHost host && !ReferenceEquals(host.Control.Parent, this))
        this.Controls.Add(host.Control);
  }

  /// <summary>The host item a child control belongs to, or <see langword="null"/> when the control
  /// was parented some other way.</summary>
  private ToolStripControlHost? FindHost(Control child) {
    for (var i = 0; i < this.Items.Count; ++i)
      if (this.Items[i] is ToolStripControlHost host && ReferenceEquals(host.Control, child))
        return host;

    return null;
  }

  /// <summary>A hosted control is on screen only where the layout placed it — not while its item is
  /// in the overflow — combined with its own visibility flag.</summary>
  private protected override bool GetChildPeerVisible(Control child)
      => this.FindHost(child) is { } host ? host.Placed && child.IsVisibleLocal : child.IsVisibleLocal;

  /// <summary>Positions each hosted control in its item slot and vetoes the peer of any host pushed
  /// into the overflow, pushing the veto only when a host's placement actually flips.</summary>
  private void PlaceHostedControls() {
    var firstOverflow = this.FirstOverflowIndex();
    var x = 0;
    for (var i = 0; i < this.Items.Count; ++i) {
      var item = this.Items[i];
      var visible = item.Visible;
      if (item is ToolStripControlHost host) {
        var placed = visible && i < firstOverflow;
        if (placed)
          host.Control.Bounds = new Rectangle(
              x + ButtonPadding,
              2,
              Math.Max(0, this.ItemWidth(i, item) - (2 * ButtonPadding)),
              Math.Max(0, this.Height - 4));

        if (host.Placed != placed) {
          host.Placed = placed;
          host.Control.PushPeerVisibleTree();
        }
      }

      if (visible && i < firstOverflow)
        x += this.ItemWidth(i, item);
    }
  }

  private protected override void OnUnrealized() {
    base.OnUnrealized();
    _dropDown?.CloseAll();
    _dropDown = null;
    _itemWidths = null;
    _tip?.Dispose();
    _tip = null;
    _marquee?.Dispose();
    _marquee = null;
  }

  /// <summary>The clock of the marquee gauges, created only once one sweeps on a realized bar.</summary>
  private StripMarquee? _marquee;

  /// <summary>Starts, retunes or stops the marquee clock to match the items.</summary>
  private void UpdateMarquee() {
    if (_marquee is null) {
      if (this.Backend is null || !StripMarquee.Needed(this.Items))
        return;

      _marquee = new(this, this.Items);
    }

    _marquee.Update();
  }

  /// <summary>The lazily created drop-down engine shared by drop-down buttons and the chevron, with
  /// its owning window refreshed on every access so each cascade is anchored to the current form.</summary>
  private MenuDropDown Engine {
    get {
      var engine = _dropDown ??= new(this.Backend!, this.Theme);
      engine.Owner = this.OwnerWindowPeer;
      return engine;
    }
  }

  /// <inheritdoc/>
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics;
    var theme = this.Theme;
    var height = this.Height;
    var full = new Rectangle(0, 0, this.Width, height);
    g.FillRectangle(theme.ControlBackground, full);
    this.PaintBackgroundImage(g, full, e.ClipRectangle);

    // Hosted controls paint themselves through their own peers, in the slots the layout pass gave
    // them. Painting never moves one: on Win32 moving a child window invalidates this one, so a host
    // that resizes itself when placed would queue the next paint, which would place it again (#459).

    var firstOverflow = this.FirstOverflowIndex();
    var x = 0;
    for (var i = 0; i < firstOverflow; ++i) {
      var item = this.Items[i];
      if (!item.Visible)
        continue;

      var width = this.ItemWidth(i, item);
      this.PaintItem(g, item, i, new(x, 0, width, height));
      x += width;
    }

    if (firstOverflow < this.Items.Count) {
      // The chevron: a down-pointing triangle over a bar, hugging the right edge.
      var zone = new Rectangle(this.Width - ChevronWidth, 0, ChevronWidth, height);
      g.DrawLine(theme.ControlText, zone.X + 4, (height / 2) - 6, zone.X + 11, (height / 2) - 6);
      Glyphs.PaintTriangle(g, theme.ControlText, new(zone.X + 4, (height / 2) - 3, 8, 5), GlyphDirection.Down);
    }
  }

  /// <summary>
  /// Whether dragging an item along the strip reorders it (PRD §14). Off by default, because a
  /// toolbar whose buttons move when you brush past them is worse than one that cannot be rearranged.
  /// </summary>
  /// <remarks>
  /// The gesture users know, rather than the context menu a port had to fall back to. The item moves
  /// in <see cref="Items"/>, so the new order is the one an application saves and restores — there is
  /// no display-order indirection here as there is for grid columns, because a tool strip's order
  /// <em>is</em> its model.
  /// </remarks>
  public bool AllowUserToOrderItems { get; set; }

  /// <summary>Raised after a drag moved an item, with the index it landed on.</summary>
  public event EventHandler<int>? ItemOrderChanged;

  /// <summary>Raises <see cref="ItemOrderChanged"/>.</summary>
  protected virtual void OnItemOrderChanged(int index) => this.ItemOrderChanged?.Invoke(this, index);

  /// <inheritdoc/>
  protected override void OnMouseDown(MouseEventArgs e) {
    base.OnMouseDown(e);

    // A press means the user knows what the button is; the tip has served its purpose and would
    // otherwise hang over whatever the click opens.
    this.HideToolTip();
    if (e.Button != MouseButtons.Left)
      return;

    if (this.HasOverflow && e.X >= this.Width - ChevronWidth) {
      this.OpenOverflow();
      return;
    }

    var index = this.ItemAt(e.X, out var left);
    if (index < 0)
      return;

    var item = this.Items[index];
    if (item is ToolStripSeparator || !item.Enabled)
      return;

    switch (item) {
      case ToolStripSplitButton split when e.X >= left + this.ItemWidth(index, split) - split.DropDownButtonWidth:
      case ToolStripDropDownButton:
        this.OpenItemDropDown((ToolStripDropDownItem)item, left);
        return;

      default:
        _pressedIndex = index;
        if (this.AllowUserToOrderItems) {
          _dragIndex = index;
          _dragOriginX = e.X;
        }

        this.Invalidate();
        return;
    }
  }

  /// <inheritdoc/>
  protected override void OnMouseUp(MouseEventArgs e) {
    base.OnMouseUp(e);
    var pressed = _pressedIndex;
    if (pressed < 0)
      return;

    _pressedIndex = -1;
    var dragged = _dragging;
    _dragIndex = -1;
    _dragging = false;
    this.Invalidate();

    // A drag that moved an item is not also a click on it: the button ends up under the pointer
    // by having been dragged there, and firing its action as well would be a second gesture the
    // user never made.
    if (dragged || e.Button != MouseButtons.Left || this.ItemAt(e.X, out _) != pressed)
      return;

    if (this.Items[pressed] is ToolStripSplitButton split)
      ClickSplitButton(split);
    else
      this.Items[pressed].PerformClick();
  }

  /// <summary>
  /// A release on a split button's main zone: its button click, or — when a
  /// <see cref="ToolStripSplitButton.ButtonDoubleClick"/> handler listens and the previous click on it
  /// was a moment ago — its double click instead.
  /// </summary>
  private static void ClickSplitButton(ToolStripSplitButton split) {
    var now = Environment.TickCount64;
    if (split.WantsButtonDoubleClick && split.LastButtonClickTicks != 0 && now - split.LastButtonClickTicks <= DoubleClickTime) {
      split.LastButtonClickTicks = 0; // consumed; a third click begins a fresh pair
      split.PerformButtonDoubleClick();
      return;
    }

    split.LastButtonClickTicks = now;
    split.PerformButtonClick();
  }

  /// <inheritdoc/>
  protected override void OnMouseMove(MouseEventArgs e) {
    base.OnMouseMove(e);

    if (_dragIndex >= 0 && this.DragItem(e.X))
      return;

    (_tip ??= new(this, this.HoveredTipText)).Location = e.Location;
    var index = this.ItemAt(e.X, out _);
    if (index == _hoverIndex)
      return;

    _hoverIndex = index;
    this.ArmToolTip();
    this.UpdateLinkCursor();
    this.Invalidate();
  }

  /// <summary>
  /// Slides the armed item to whatever position the pointer is over, reporting whether the drag owns
  /// the move. One position per crossing: the item swaps with the neighbour under the pointer, so a
  /// slow drag walks it along rather than teleporting it to the end.
  /// </summary>
  private bool DragItem(int x) {
    if (!_dragging && Math.Abs(x - _dragOriginX) < MarqueeDrag.Threshold)
      return false; // still a click

    _dragging = true;
    var target = this.ItemAt(x, out _);
    if (target < 0 || target == _dragIndex)
      return true;

    var item = this.Items[_dragIndex];
    this.Items.RemoveAt(_dragIndex);
    this.Items.Insert(target, item);
    _dragIndex = target;
    _pressedIndex = target;
    this.Invalidate();
    this.OnItemOrderChanged(target);
    return true;
  }

  /// <inheritdoc/>
  protected override void OnMouseLeave(EventArgs e) {
    base.OnMouseLeave(e);
    this.HideToolTip();
    if (_hoverIndex < 0 && _pressedIndex < 0)
      return;

    _hoverIndex = -1;
    _pressedIndex = -1;
    this.UpdateLinkCursor();
    this.Invalidate();
  }

  // --- Item tooltips ---------------------------------------------------------------------------

  /// <summary>The hovered item's tip text, or <see langword="null"/> when there is nothing to show.</summary>
  private string? HoveredTipText()
      => _hoverIndex >= 0 && _hoverIndex < this.Items.Count && this.Items[_hoverIndex] is { } item
          && item is not ToolStripSeparator
          && item.ToolTipText is { Length: > 0 } text
              ? text
              : null;

  /// <summary>The hovered item changed: takes down any tip that was up and arms the show delay for
  /// the new one, if it has a tip at all.</summary>
  private void ArmToolTip() => _tip?.Arm();

  /// <summary>Hides the tip and disarms any pending delay.</summary>
  private void HideToolTip() => _tip?.Hide();

  /// <summary>Paints one inline item in its current hover/pressed/checked state.</summary>
  private void PaintItem(IGraphics g, ToolStripItem item, int index, Rectangle bounds) {
    var theme = this.Theme;
    if (item is ToolStripControlHost)
      return; // the hosted control paints itself through its own peer

    if (item is ToolStripProgressBarItem gauge) {
      gauge.Paint(g, theme, new(bounds.X + 2, bounds.Y + 4, Math.Max(0, bounds.Width - 4), Math.Max(0, bounds.Height - 8)));
      return;
    }

    if (item is ToolStripSeparator) {
      var mid = bounds.X + (bounds.Width / 2);
      g.DrawLine(theme.Border, mid, 3, mid, bounds.Height - 4);
      return;
    }

    var isChecked = item is ToolStripButton { Checked: true };
    var pressed = index == _pressedIndex;
    var hovered = index == _hoverIndex && item.Enabled;
    item.PaintBackgroundImage(g, bounds, this.Backend);
    if (item is ToolStripLabel label) {
      this.PaintLabel(g, label, bounds, hovered, pressed);
      return;
    }

    if (pressed)
      GlyphRenderer.FillSelection(g, theme, bounds);
    else if (hovered || isChecked)
      g.FillRectangle(theme.HeaderBackground, bounds);

    if (isChecked)
      g.DrawRectangle(theme.Accent, new(bounds.X, bounds.Y, bounds.Width - 1, bounds.Height - 1));

    var textColor = !item.Enabled ? theme.DisabledText : pressed ? theme.SelectionText : theme.ControlText;
    var x = bounds.X + ButtonPadding;
    var icon = item.ResolveImage(this.Backend, IconPlacement.DeviceSize(g, new Size(IconSize, IconSize)), theme, pressed ? ImageDrawState.Selected : ImageDrawState.Normal);
    if (icon is not null) {
      item.DrawIcon(g, icon, new(x, bounds.Y + ((bounds.Height - IconSize) / 2), IconSize, IconSize), this.IsRightToLeft);
      x += IconSize + (item.DisplayText.Length > 0 ? ButtonPadding : 0);
    }

    if (item.DisplayText.Length > 0) {
      var textRect = new Rectangle(x, bounds.Y, bounds.Right - x, bounds.Height);
      ToolStripRenderer.PaintMnemonicText(g, theme.DefaultFont, textColor, item, textRect);
    }

    var arrowWidth = ArrowWidth(item);
    if (arrowWidth > 0) {
      var arrowLeft = bounds.Right - arrowWidth;
      if (item is ToolStripSplitButton)
        g.DrawLine(theme.Border, arrowLeft, 3, arrowLeft, bounds.Height - 4);

      Glyphs.PaintTriangle(g, textColor, new(arrowLeft + ((arrowWidth - 6) / 2), (bounds.Height / 2) - 1, 6, 4), GlyphDirection.Down);
    }
  }

  /// <summary>Paints a label: icon and caption with no hover or pressed fill — a link shows its state
  /// through its colour and underline instead.</summary>
  private void PaintLabel(IGraphics g, ToolStripLabel label, Rectangle bounds, bool hovered, bool pressed) {
    var theme = this.Theme;
    var x = bounds.X + ButtonPadding;
    var icon = label.ResolveImage(this.Backend, IconPlacement.DeviceSize(g, new Size(IconSize, IconSize)), theme);
    if (icon is not null) {
      IconPlacement.Draw(g, icon, new(x, bounds.Y + ((bounds.Height - IconSize) / 2), IconSize, IconSize), label.IconScaling);
      x += IconSize + (label.DisplayText.Length > 0 ? ButtonPadding : 0);
    }

    if (label.DisplayText.Length > 0)
      label.PaintCaption(g, theme, new(x, bounds.Y, bounds.Right - x, bounds.Height), hovered, pressed && label.ActsAsLink);
  }

  /// <summary>Shows the hand cursor while the pointer rests on a link label, and puts back the bar's
  /// own cursor once it leaves one. Only a cursor this bar set is ever taken back.</summary>
  private void UpdateLinkCursor() {
    var overLink = _hoverIndex >= 0 && _hoverIndex < this.Items.Count && this.Items[_hoverIndex] is ToolStripLabel { ActsAsLink: true };
    if (overLink == _linkCursor)
      return;

    _linkCursor = overLink;
    if (overLink)
      this.Cursor = Cursors.Hand;
    else
      this.ResetCursor();
  }

  /// <summary>Whether this bar put up the hand cursor for a link label.</summary>
  private bool _linkCursor;

  /// <summary>Opens a drop-down/split button's menu below the bar, left-aligned with the item.</summary>
  private void OpenItemDropDown(ToolStripDropDownItem item, int left) {
    if (this.Backend is null || !item.CanOpenDropDown)
      return;

    this.Engine.Open(item.DropDown, this.PointToScreen(new(left, this.Height)));
  }

  /// <summary>Opens the overflow popup: every item that did not fit, right-aligned under the chevron.</summary>
  private void OpenOverflow() {
    if (this.Backend is null)
      return;

    var overflow = _overflow ??= [];
    overflow.Clear();
    for (var i = this.FirstOverflowIndex(); i < this.Items.Count; ++i)
      if (this.Items[i].Visible)
        overflow.Add(this.Items[i]);

    if (overflow.Count == 0)
      return;

    var engine = this.Engine;
    var size = engine.ComputeSize(overflow);
    engine.Open(overflow, this.PointToScreen(new(this.Width - size.Width, this.Height)));
  }

  /// <summary>
  /// The index of the first item pushed into the overflow, or the item count when everything fits.
  /// Items overflow as a suffix: layout stops at the first visible item whose right edge would
  /// cross into the chevron zone.
  /// </summary>
  private int FirstOverflowIndex() {
    var total = 0;
    var count = this.Items.Count;
    for (var i = 0; i < count; ++i)
      if (this.Items[i].Visible)
        total += this.ItemWidth(i, this.Items[i]);

    if (total <= this.Width)
      return count;

    var limit = this.Width - ChevronWidth;
    var x = 0;
    for (var i = 0; i < count; ++i) {
      var item = this.Items[i];
      if (!item.Visible)
        continue;

      x += this.ItemWidth(i, item);
      if (x > limit)
        return i;
    }

    return count;
  }

  /// <summary>The index of the inline item under x-coordinate <paramref name="x"/> (its left edge
  /// in <paramref name="left"/>), or -1 for none, the chevron zone or an overflowed item.</summary>
  private int ItemAt(int x, out int left) {
    left = 0;
    var firstOverflow = this.FirstOverflowIndex();
    var position = 0;
    for (var i = 0; i < firstOverflow; ++i) {
      var item = this.Items[i];
      if (!item.Visible)
        continue;

      var width = this.ItemWidth(i, item);
      if (x >= position && x < position + width) {
        left = position;
        return i;
      }

      position += width;
    }

    return -1;
  }

  /// <summary>The pixel width of the item at <paramref name="index"/>, so a test can aim at one
  /// without restating the measuring rules.</summary>
  internal int MeasureItemWidth(int index) => this.ItemWidth(index, this.Items[index]);

  /// <summary>The pixel width of the item at <paramref name="index"/>, from the cache when it is
  /// warm, measured (and cached) otherwise.</summary>
  private int ItemWidth(int index, ToolStripItem item) {
    var font = this.Theme.DefaultFont;
    var cache = _itemWidths;
    if (cache is null || cache.Length != this.Items.Count || _measuredFont != font) {
      _itemWidths = cache = new int[this.Items.Count];
      _measuredFont = font;
    }

    var width = cache[index];
    if (width == 0)
      cache[index] = width = this.MeasureItemWidth(item);

    return width;
  }

  /// <summary>Measures one item: padding, icon, caption and arrow zone as applicable.</summary>
  private int MeasureItemWidth(ToolStripItem item) {
    if (item is ToolStripControlHost host)
      return host.HostWidth;

    if (item is ToolStripProgressBarItem gauge)
      return gauge.Width;

    if (item is ToolStripSeparator)
      return SeparatorWidth;

    if (!item.AutoSize && item.Size.Width > 0)
      return item.Size.Width;

    var width = 2 * ButtonPadding;
    var hasIcon = item.HasIcon;
    if (hasIcon)
      width += IconSize;

    if (item.DisplayText.Length > 0) {
      if (hasIcon)
        width += ButtonPadding;

      width += this.Backend?.MeasureText(item.DisplayText, this.Theme.DefaultFont).Width ?? 0;
    }

    return width + ArrowWidth(item);
  }

  /// <summary>The width of an item's trailing arrow zone: a split button's
  /// <see cref="ToolStripSplitButton.DropDownButtonWidth"/>, none for a drop-down button whose arrow is
  /// hidden, the standard zone for every other drop-down item, and none for anything else.</summary>
  private static int ArrowWidth(ToolStripItem item) => item switch {
    ToolStripSplitButton split => split.DropDownButtonWidth,
    ToolStripDropDownButton { ShowDropDownArrow: false } => 0,
    ToolStripDropDownItem => ArrowZoneWidth,
    _ => 0,
  };
}
