using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// An Office-style ribbon (§7.9): a strip of <see cref="RibbonTab"/>s across the top, each showing its
/// <see cref="RibbonGroup"/>s side by side — every group a framed box with its caption running along
/// the bottom edge. Items come in two sizes: <see cref="RibbonItemSize.Large"/> (big icon over the
/// caption, full group height) and <see cref="RibbonItemSize.Small"/> (small icon beside the caption,
/// three stacked per column), and that stacking is what makes a ribbon read as a ribbon. Groups that
/// no longer fit collapse into a single drop-down button, and <see cref="Minimized"/> folds the group
/// area away entirely, leaving the tabs.
/// </summary>
/// <remarks>
/// Items are <see cref="ToolStripItem"/>s, not controls: the ribbon lays them out and paints them, so
/// a hundred buttons cost a hundred small objects rather than a hundred native widgets. A
/// <see cref="RibbonHostItem"/> is the exception — it hosts a real <see cref="Control"/>, which the
/// ribbon parents into itself and whose peer it hides while the owning tab is unselected, the ribbon
/// is minimized or the group has collapsed. Every measured caption width is cached on its item and
/// keyed by the theme font, so the pointer path never re-measures text.
/// </remarks>
public partial class Ribbon : OwnerDrawnControl {
  /// <summary>Horizontal padding of a tab caption in the strip.</summary>
  private const int _TabPadding = 12;

  /// <summary>Extra height the tab strip carries over a plain theme row.</summary>
  private const int _TabChrome = 4;

  /// <summary>Thickness of the accent underline under the selected tab.</summary>
  private const int _UnderlineThickness = 2;

  /// <summary>Padding between a group's frame and its content.</summary>
  private const int _GroupPadding = 4;

  /// <summary>Gap between two adjacent groups.</summary>
  private const int _GroupGap = 2;

  /// <summary>Width a group folds down to once it has collapsed into its drop-down button; wider when its caption needs it.</summary>
  private const int _CollapsedGroupWidth = 68;

  /// <summary>Edge length of the icon on a large item.</summary>
  private const int _LargeIconSize = 32;

  /// <summary>Edge length of the icon on a small item.</summary>
  private const int _SmallIconSize = 16;

  /// <summary>Width of one Quick Access Toolbar button in the tab strip, and its icon edge.</summary>
  private const int _QatButtonSize = 22;
  private const int _QatIconSize = 16;

  /// <summary>Horizontal padding inside an item, and the gap between its icon and caption.</summary>
  private const int _ItemPadding = 4;

  /// <summary>The narrowest a large item may be, so a one-word caption still reads as a column.</summary>
  private const int _MinLargeItemWidth = 44;

  /// <summary>The caption width past which a large item's multi-word caption wraps onto two lines,
  /// keeping the button compact instead of stretching it to the full single-line width.</summary>
  private const int _MaxLargeCaptionWidth = 60;

  // The icon boxes, the quick-access button and the large-item widths above are 96-dpi design
  // lengths; these are them in device pixels at the backend's current DPI scale.
  private int LargeIconSize => this.LogicalToDevice(_LargeIconSize);
  private int SmallIconSize => this.LogicalToDevice(_SmallIconSize);
  private int QatButtonSize => this.LogicalToDevice(_QatButtonSize);
  private int QatIconSize => this.LogicalToDevice(_QatIconSize);
  private int MinLargeItemWidth => this.LogicalToDevice(_MinLargeItemWidth);
  private int MaxLargeCaptionWidth => this.LogicalToDevice(_MaxLargeCaptionWidth);

  /// <summary>How many small items stack into one column.</summary>
  private const int _SmallRowsPerColumn = 3;

  /// <summary>How close together two presses on the same tab count as a double-click.</summary>
  private const long _DoubleClickMs = 500;

  /// <summary>How long after a minimize toggle a further tab press is swallowed — long enough to
  /// eat the trailing <c>GDK_2BUTTON_PRESS</c> a real double-click delivers as an extra press,
  /// short enough that a deliberate follow-up click still lands.</summary>
  private const long _ToggleGuardMs = 60;

  /// <summary>The height to restore to when the ribbon is un-minimized, captured the moment it was
  /// minimized so a plain container can re-flow the content below.</summary>
  private int _expandedHeight;

  private long _lastTabDownTicks;
  private int _lastTabDownTab = -1;
  private long _toggleGuardTicks;

  private IPopupPeer? _flyoutPopup;
  private bool _flyoutShown;

  private IPopupPeer? _gridPopup;
  private GridPickerCore? _gridCore;
  private RibbonGridButton? _gridButton;
  private Size _gridSize;

  /// <summary>The theme font every cached caption width was measured with; a different snapshot
  /// voids them all. Held once per ribbon rather than once per item, so two hundred buttons carry
  /// one font key between them.</summary>
  private Font _measuredFont;

  /// <summary>The DPI scale every cached measurement was taken at. The font is kept in points, so a
  /// DPI change leaves it equal while every measured pixel moves; this voids them too.</summary>
  private double _measuredScale;

  /// <summary>The height of one line of text in <see cref="_measuredFont"/>; zero until measured.</summary>
  private int _lineHeight;

  /// <summary>The <see cref="NaturalHeight"/> last announced through <see cref="PreferredHeightChanged"/>.</summary>
  private int _announcedNaturalHeight;

  private int _selectedIndex = -1;
  private int _hotTab = -1;
  private int _hotQat = -1;
  private int _hotGroup = -1;
  private int _hotItem = -1;
  private HoverTip? _tip;
  private int _pressedGroup = -1;
  private int _pressedItem = -1;

  /// <summary>Edge thickness of the colour marker on a visible contextual tab.</summary>
  private const int _ContextualMarkerHeight = 3;

  /// <summary>Creates an empty ribbon.</summary>
  public Ribbon() {
    this.Tabs = new(this);
    this.QuickAccessItems = new(this);
    this.ContextualTabGroups = new(this);
  }

  /// <summary>The tabs, left to right. The first one added becomes the selected one.</summary>
  public RibbonTabCollection Tabs { get; }

  /// <summary>The Quick Access Toolbar — icon-only command buttons at the right of the tab strip,
  /// reachable from any tab.</summary>
  public RibbonQuickAccessCollection QuickAccessItems { get; }

  /// <summary>Repaints the tab strip after a quick-access change.</summary>
  internal void OnQuickAccessChanged() => this.Invalidate();

  /// <summary>The contextual tab groups — colour-coded tab families shown only in context.</summary>
  public RibbonContextualTabGroupCollection ContextualTabGroups { get; }

  /// <summary>
  /// A contextual group's visibility changed: if the selected tab is now hidden, hand the selection
  /// to the nearest still-shown tab (or none), then repaint.
  /// </summary>
  internal void OnContextualVisibilityChanged() {
    if (this.SelectedTab is { IsStripVisible: false })
      this.SelectedIndex = this.FirstVisibleTab();

    this.Invalidate();
  }

  /// <summary>The index of the first strip-visible tab, or -1 when none is shown.</summary>
  private int FirstVisibleTab() {
    for (var i = 0; i < this.Tabs.Count; ++i)
      if (this.Tabs[i].IsStripVisible)
        return i;

    return -1;
  }

  /// <summary>The icons <see cref="RibbonGroup.ImageIndex"/> and the items' image indices point
  /// into, or <see langword="null"/>.</summary>
  public ImageList? ImageList {
    get => field;
    set {
      if (ReferenceEquals(field, value))
        return;

      this.BindImageListAnimation(field, value);
      field = value;
      this.Invalidate();
    }
  }

  /// <summary>The index of the selected tab, or -1 while there are no tabs.</summary>
  public int SelectedIndex {
    get => _selectedIndex;
    set {
      var clamped = value < 0 || value >= this.Tabs.Count ? -1 : value;
      if (clamped == _selectedIndex)
        return;

      this.CloseFieldPopups();
      _selectedIndex = clamped;
      _hotGroup = _hotItem = _pressedGroup = _pressedItem = -1;
      this.PerformLayout();
      this.PushHostedVisibility();
      this.Invalidate();
      this.OnSelectedIndexChanged(EventArgs.Empty);
    }
  }

  /// <summary>The selected tab, or <see langword="null"/> while there are no tabs.</summary>
  public RibbonTab? SelectedTab {
    get => _selectedIndex >= 0 && _selectedIndex < this.Tabs.Count ? this.Tabs[_selectedIndex] : null;
    set => this.SelectedIndex = value is null ? -1 : this.Tabs.IndexOf(value);
  }

  /// <summary>
  /// Whether the group area is folded away, leaving only the tab strip — the Office "minimize the
  /// ribbon" state. Hosted controls go with it; the tabs stay clickable.
  /// </summary>
  public bool Minimized {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.CloseFieldPopups();
      this.CloseFlyout();

      // Office folds the whole group area away: the control shrinks to just its tab strip,
      // remembering the height to grow back to. There is no automatic layout owner here, so the
      // honest contract is that the control changes its own height and raises
      // PreferredHeightChanged; a plain container re-flows the content below off that.
      if (value) {
        _expandedHeight = this.Height;
        this.Height = this.TabStripHeight;
      } else if (_expandedHeight > 0) {
        this.Height = _expandedHeight;
      }

      this.PerformLayout();
      this.PushHostedVisibility();
      this.Invalidate();
      this.MinimizedChanged?.Invoke(this, EventArgs.Empty);
      this.PreferredHeightChanged?.Invoke(this, EventArgs.Empty);
    }
  }

  /// <summary>Raised when <see cref="SelectedIndex"/> changes.</summary>
  public event EventHandler? SelectedIndexChanged;

  /// <summary>
  /// Clicks the first visible, enabled item whose <see cref="RibbonItem.ShortcutKeys"/> equals
  /// <paramref name="keyData"/>: the Quick Access Toolbar first, then every tab in order — not only
  /// the selected one, since a shortcut belongs to the command, not to the page showing it — skipping
  /// the tabs of a hidden contextual group. Returns whether one fired.
  /// </summary>
  internal bool ProcessShortcut(Keys keyData) {
    if (keyData == Keys.None || !this.Enabled)
      return false;

    if (this.ApplicationButton is { Enabled: true } application && application.ShortcutKeys == keyData) {
      application.PerformClick();
      return true;
    }

    for (var i = 0; i < this.QuickAccessItems.Count; ++i)
      if (TryFire(this.QuickAccessItems[i], keyData))
        return true;

    for (var t = 0; t < this.Tabs.Count; ++t) {
      var tab = this.Tabs[t];
      if (!tab.IsStripVisible)
        continue;

      for (var g = 0; g < tab.Groups.Count; ++g) {
        var items = tab.Groups[g].Items;
        for (var i = 0; i < items.Count; ++i)
          if (items[i] is RibbonItem item && TryFire(item, keyData))
            return true;
      }
    }

    return false;

    static bool TryFire(RibbonItem item, Keys keyData) {
      if (item.ShortcutKeys != keyData || !item.Available || !item.Enabled)
        return false;

      item.PerformClick();
      return true;
    }
  }

  /// <summary>Raised after <see cref="Minimized"/> changes.</summary>
  public event EventHandler? MinimizedChanged;

  /// <summary>Raised after <see cref="PreferredHeight"/> changes because the ribbon was minimized or
  /// restored, or after <see cref="NaturalHeight"/> changes because the font could first be measured
  /// or a theme or DPI change altered it, so a host can resize the ribbon and re-flow the content
  /// sitting below it.</summary>
  public event EventHandler? PreferredHeightChanged;

  /// <summary>The pixel height of the tab strip along the top.</summary>
  public int TabStripHeight => this.Theme.RowHeight + _TabChrome;

  /// <summary>
  /// The height the ribbon wants to be: just the <see cref="TabStripHeight"/> while
  /// <see cref="Minimized"/>, else the strip plus a full group area. Minimizing already shrinks the
  /// control to it and raises <see cref="PreferredHeightChanged"/>; this getter lets a host read the
  /// target directly.
  /// </summary>
  public int PreferredHeight => this.Minimized ? this.TabStripHeight : Math.Max(this.TabStripHeight, this.Height);

  /// <summary>The pixel height of the group area below the tab strip; zero while minimized.</summary>
  public int GroupAreaHeight => this.Minimized ? 0 : Math.Max(0, this.Height - this.TabStripHeight);

  /// <summary>The group-area height the tab-click flyout paints — the height the ribbon had before
  /// it was minimized, so the flyout shows exactly what the expanded ribbon would.</summary>
  private int ExpandedGroupAreaHeight
      => Math.Max(0, (_expandedHeight > 0 ? _expandedHeight : this.Height) - this.TabStripHeight);

  /// <inheritdoc/>
  protected override bool Focusable => true;

  /// <summary>Raises <see cref="SelectedIndexChanged"/>.</summary>
  protected virtual void OnSelectedIndexChanged(EventArgs e) => this.SelectedIndexChanged?.Invoke(this, e);

  // --- Collection plumbing ----------------------------------------------------------------------

  /// <summary>Called by <see cref="RibbonTabCollection.Add"/> after the tab joined the list.</summary>
  internal void OnTabAdded(RibbonTab tab, int index) {
    if (_selectedIndex < 0)
      _selectedIndex = index;
    else if (index <= _selectedIndex)
      ++_selectedIndex;  // the selected tab moved one slot right; it stays the selected one

    this.NotifyTabChanged();
  }

  /// <summary>Called by <see cref="RibbonTabCollection"/> after the tab left the list.</summary>
  internal void OnTabRemoved(RibbonTab tab, int index) {
    for (var g = 0; g < tab.Groups.Count; ++g) {
      var group = tab.Groups[g];
      for (var i = 0; i < group.Items.Count; ++i)
        if (group.Items[i] is RibbonHostItem host) {
          host.Placed = false;
          this.Controls.Remove(host.Control);
        }
    }

    if (this.Tabs.Count == 0)
      _selectedIndex = -1;
    else if (index <= _selectedIndex)
      _selectedIndex = Math.Clamp(_selectedIndex - 1, 0, this.Tabs.Count - 1);

    this.NotifyTabChanged();
  }

  /// <summary>A tab, group or item changed: adopt any new hosted control, re-lay out, repaint.</summary>
  internal void NotifyTabChanged() {
    this.SyncHostedControls();
    this.PerformLayout();
    this.PushHostedVisibility();
    this.Invalidate();
    this.InvalidateOpenFlyouts();
  }

  /// <summary>Parents every hosted control that is not a child of this ribbon yet.</summary>
  private void SyncHostedControls() {
    for (var t = 0; t < this.Tabs.Count; ++t) {
      var tab = this.Tabs[t];
      for (var g = 0; g < tab.Groups.Count; ++g) {
        var group = tab.Groups[g];
        for (var i = 0; i < group.Items.Count; ++i)
          if (group.Items[i] is RibbonHostItem host && !ReferenceEquals(host.Control.Parent, this))
            this.Controls.Add(host.Control);
      }
    }
  }

  /// <summary>Re-pushes the peer visibility of every hosted control through this ribbon's veto.</summary>
  private void PushHostedVisibility() {
    if (this.ChildrenOrNull is not { } children)
      return;

    for (var i = 0; i < children.Count; ++i)
      children[i].PushPeerVisibleTree();
  }

  /// <summary>
  /// A hosted control is on screen only while the layout actually placed it — its tab is selected,
  /// the ribbon is not minimized and its group has not collapsed into a drop-down. Combined with the
  /// child's <em>own</em> flag, never with the effective <see cref="Control.Visible"/>, for the same
  /// reason <see cref="Expander"/> gives: that getter walks the ancestor chain.
  /// </summary>
  private protected override bool GetChildPeerVisible(Control child)
      => this.FindHost(child) is { } host ? host.Placed && child.IsVisibleLocal : child.IsVisibleLocal;

  /// <summary>The host item a child control belongs to, or <see langword="null"/> when the control
  /// was parented some other way.</summary>
  private RibbonHostItem? FindHost(Control child) {
    for (var t = 0; t < this.Tabs.Count; ++t) {
      var tab = this.Tabs[t];
      for (var g = 0; g < tab.Groups.Count; ++g) {
        var group = tab.Groups[g];
        for (var i = 0; i < group.Items.Count; ++i)
          if (group.Items[i] is RibbonHostItem host && ReferenceEquals(host.Control, child))
            return host;
      }
    }

    return null;
  }

  // --- Measurement ------------------------------------------------------------------------------

  /// <summary>
  /// The theme font measurements are taken with, dropping every cached width when the snapshot has
  /// moved (a theme change, a DPI change). Every measuring path goes through here, so a stale
  /// width cannot outlive the font it was taken with.
  /// </summary>
  private Font MeasurementFont() {
    var font = this.Theme.DefaultFont;
    var scale = this.Backend?.GetDpiScale() ?? 1.0;
    if (_measuredFont.Equals(font) && _measuredScale == scale)
      return font;

    _measuredFont = font;
    _measuredScale = scale;
    _lineHeight = 0;
    for (var i = 0; i < this.Tabs.Count; ++i)
      this.Tabs[i].InvalidateMeasurements();

    this.ApplicationButton?.CachedWidth = -1;
    return font;
  }

  /// <summary>The pixel width of one item at its own size.</summary>
  private int ItemWidth(RibbonItem item) {
    var font = this.MeasurementFont();
    if (item is RibbonHostItem host)
      return host.HostWidth + (2 * _ItemPadding);

    if (item is RibbonFieldItem field)
      return this.FieldItemWidth(field, font);

    if (item.ItemSize == RibbonItemSize.Large)
      return Math.Max(this.MinLargeItemWidth, item.WrapLarge(this.Backend, font, this.MaxLargeCaptionWidth).Width + (2 * _ItemPadding));

    var text = item.TextWidth(this.Backend, font);
    return (2 * _ItemPadding) + this.SmallIconSize + _ItemPadding + text;
  }

  /// <summary>
  /// Collects the next column of a group into <paramref name="slots"/>: either one large item or up
  /// to three small ones. <paramref name="cursor"/> is advanced past everything consumed (invisible
  /// items included), and the return value is the column's pixel width.
  /// </summary>
  private int ScanColumn(RibbonGroup group, ref int cursor, Span<int> slots, out int count, out bool isLarge) {
    count = 0;
    isLarge = false;
    var items = group.Items;
    while (cursor < items.Count && (items[cursor] is not RibbonItem || !items[cursor].Available))
      ++cursor;

    if (cursor >= items.Count)
      return 0;

    var first = (RibbonItem)items[cursor];
    if (IsLargeLayout(first)) {
      slots[0] = cursor++;
      count = 1;
      isLarge = true;
      return this.ItemWidth(first);
    }

    var width = 0;
    while (cursor < items.Count && count < _SmallRowsPerColumn) {
      if (items[cursor] is not RibbonItem item || !item.Available) {
        ++cursor;
        continue;
      }

      if (IsLargeLayout(item))
        break;

      width = Math.Max(width, this.ItemWidth(item));
      slots[count++] = cursor++;
    }

    return width;
  }

  /// <summary>Whether an item takes a whole column at full group height. A field never does: a value box
  /// stretched over the group height would not read as a field, so it stacks like a small item.</summary>
  private static bool IsLargeLayout(RibbonItem item) => item.ItemSize == RibbonItemSize.Large && item is not RibbonFieldItem;

  /// <summary>The natural pixel width of a group — its columns, or its caption when that is wider.</summary>
  private int GroupWidth(RibbonGroup group) {
    Span<int> slots = stackalloc int[_SmallRowsPerColumn];
    var cursor = 0;
    var content = 0;
    while (cursor < group.Items.Count) {
      var width = this.ScanColumn(group, ref cursor, slots, out var count, out _);
      if (count == 0)
        break;

      content += width;
    }

    var caption = group.CaptionWidth(this.Backend, this.MeasurementFont());
    return Math.Max(content, caption) + (2 * _GroupPadding);
  }

  /// <summary>The width of a group folded into its drop-down button: the button, or the caption under it when that is wider.</summary>
  private int CollapsedWidth(RibbonGroup group)
      => Math.Max(_CollapsedGroupWidth, group.CaptionWidth(this.Backend, this.MeasurementFont()) + (2 * _GroupPadding));

  /// <summary>The height available to a group's items, above its caption strip, for a group area of
  /// the given height.</summary>
  private int GroupContentHeight(int areaHeight)
      => Math.Max(0, areaHeight - this.CaptionStripHeight() - (2 * _GroupPadding));

  /// <summary>The height of the caption strip along a group's bottom edge: room for one line.</summary>
  private int CaptionStripHeight() => Math.Max(Math.Max(12, this.Theme.RowHeight - 6), this.LineHeight());

  /// <summary>
  /// The height of one line of text in the theme font, measured once per font. Before a backend
  /// exists there is nothing to measure with, and the caption strip's own height stands in.
  /// </summary>
  private int LineHeight() {
    var font = this.MeasurementFont();
    if (_lineHeight > 0)
      return _lineHeight;

    if (this.Backend is not { } backend)
      return Math.Max(12, this.Theme.RowHeight - 6);

    return _lineHeight = Math.Max(1, backend.MeasureText("Ag", font).Height);
  }

  /// <summary>
  /// The height at which every item fits: the tab strip, then a group area holding three small
  /// items at the theme's row height or a large item's icon over two caption lines, whichever is
  /// taller, plus the group padding and a caption strip that holds a whole line. The theme's row
  /// height and font follow the display's scaling, so this does too; a host with no reason to
  /// choose a height of its own sizes the ribbon to this rather than to a fixed number.
  /// </summary>
  public int NaturalHeight {
    get {
      var line = this.LineHeight();
      var smallColumn = _SmallRowsPerColumn * this.Theme.RowHeight;
      var largeItem = 2 + this.LargeIconSize + 2 + (2 * line) + 2; // inset, icon, gap, two lines, foot — as PaintItem places them
      return this.TabStripHeight + (2 * _GroupPadding) + this.CaptionStripHeight() + Math.Max(smallColumn, largeItem);
    }
  }

  // --- Layout -----------------------------------------------------------------------------------

  /// <summary>
  /// Assigns every group of the selected tab its rectangle, decides which ones have to collapse and
  /// positions the hosted controls. Idempotent and allocation-free, so both the layout pass and the
  /// paint path can run it and cannot disagree about where anything sits.
  /// </summary>
  private void ArrangeGroups() {
    // Every hosted control starts each pass unplaced; only the ones this tab actually lays out
    // earn their peer back.
    for (var t = 0; t < this.Tabs.Count; ++t) {
      var other = this.Tabs[t];
      for (var g = 0; g < other.Groups.Count; ++g) {
        var group = other.Groups[g];
        for (var i = 0; i < group.Items.Count; ++i)
          if (group.Items[i] is RibbonHostItem host)
            host.Placed = false;
      }
    }

    if (this.SelectedTab is not { } tab)
      return;

    var groups = tab.Groups;
    if (this.Minimized) {
      for (var g = 0; g < groups.Count; ++g) {
        groups[g].IsCollapsed = false;
        groups[g].Bounds = Rectangle.Empty;
      }

      return;
    }

    this.ArrangeGroupArea(tab, this.TabStripHeight, this.GroupAreaHeight, this.Width, placeHosted: true);
  }

  /// <summary>
  /// Positions a tab's groups inside a group area of the given origin, height and width: decides
  /// which fold into their drop-down button and assigns every group its rectangle. Shared by the
  /// expanded ribbon (area below the strip, hosting live controls) and the minimized tab-click
  /// flyout (area at the top of its popup, painting only the item glyphs). Idempotent and
  /// allocation-free, so the layout pass and the paint path can both run it.
  /// </summary>
  private void ArrangeGroupArea(RibbonTab tab, int top, int areaHeight, int width, bool placeHosted) {
    var groups = tab.Groups;
    var total = 0;
    for (var g = 0; g < groups.Count; ++g) {
      groups[g].IsCollapsed = false;
      total += this.GroupWidth(groups[g]) + _GroupGap;
    }

    // Office folds the rightmost groups first; each one that goes shrinks to the chevron button.
    for (var g = groups.Count - 1; g >= 0 && total > width; --g) {
      var natural = this.GroupWidth(groups[g]);
      var collapsed = this.CollapsedWidth(groups[g]);
      if (natural <= collapsed)
        continue;

      groups[g].IsCollapsed = true;
      total -= natural - collapsed;
    }

    var x = 0;
    for (var g = 0; g < groups.Count; ++g) {
      var group = groups[g];
      var groupWidth = group.IsCollapsed ? this.CollapsedWidth(group) : this.GroupWidth(group);
      group.Bounds = new(x, top, groupWidth, areaHeight);
      x += groupWidth + _GroupGap;

      if (placeHosted && !group.IsCollapsed)
        this.PlaceHostedControls(group, areaHeight);
    }
  }

  /// <summary>Gives every hosted control of a laid-out group its bounds and marks it placed.</summary>
  private void PlaceHostedControls(RibbonGroup group, int areaHeight) {
    Span<int> slots = stackalloc int[_SmallRowsPerColumn];
    var contentHeight = this.GroupContentHeight(areaHeight);
    var rowHeight = contentHeight / _SmallRowsPerColumn;
    var cursor = 0;
    var x = group.Bounds.X + _GroupPadding;
    var top = group.Bounds.Y + _GroupPadding;
    while (cursor < group.Items.Count) {
      var width = this.ScanColumn(group, ref cursor, slots, out var count, out var isLarge);
      if (count == 0)
        break;

      for (var j = 0; j < count; ++j) {
        if (group.Items[slots[j]] is not RibbonHostItem host)
          continue;

        var bounds = isLarge
            ? new Rectangle(x + _ItemPadding, top, width - (2 * _ItemPadding), contentHeight)
            : new Rectangle(x + _ItemPadding, top + (j * rowHeight), width - (2 * _ItemPadding), rowHeight);

        host.Control.Bounds = bounds;
        host.Placed = true;
      }

      x += width;
    }
  }

  /// <inheritdoc/>
  private protected override void OnLayout() {
    this.ArrangeGroups();

    // The arrangement is what decides whether a hosted control is on screen, so its verdict has
    // to reach the peers in the same pass. Without this a resize that collapses a group leaves
    // that group's hosted control painted at its old place — Visible reports false, because the
    // getter asks the veto live, while the widget is still up. The property and the pixels must
    // not be allowed to disagree.
    this.PushHostedVisibility();
    this.Invalidate();
  }

  /// <inheritdoc/>
  private protected override void OnRealized(IControlPeer peer) {
    base.OnRealized(peer);

    // The theme — and with it every metric the arrangement is built on — is only known now, and
    // so is the backend every caption width has to be measured through.
    for (var i = 0; i < this.Tabs.Count; ++i)
      this.Tabs[i].InvalidateMeasurements();

    this.PerformLayout();
    this.PushHostedVisibility();
    this.AnnounceNaturalHeight();
  }

  /// <inheritdoc/>
  private protected override void OnThemeChanged() {
    base.OnThemeChanged();
    this.PerformLayout();
    this.AnnounceNaturalHeight();
  }

  /// <summary>
  /// Raises <see cref="PreferredHeightChanged"/> when <see cref="NaturalHeight"/> differs from the
  /// last one announced: once the backend can measure the font, and after a theme or DPI change
  /// alters the row height or the font. A host sizing the ribbon to its natural height re-flows.
  /// </summary>
  private void AnnounceNaturalHeight() {
    var natural = this.NaturalHeight;
    if (natural == _announcedNaturalHeight)
      return;

    _announcedNaturalHeight = natural;
    this.PreferredHeightChanged?.Invoke(this, EventArgs.Empty);
  }

  /// <inheritdoc/>
  private protected override void OnUnrealized() {
    base.OnUnrealized();
    this.DisposeFieldPopups();
    _tip?.Dispose();
    _tip = null;

    _flyoutPopup?.Dispose();
    _flyoutPopup = null;
    _flyoutShown = false;

    _gridPopup?.Dispose();
    _gridPopup = null;
    _gridCore = null;
    _gridButton = null;
  }

  // --- Hit testing ------------------------------------------------------------------------------

  /// <summary>The tab index under header x-coordinate <paramref name="x"/>, or -1.</summary>
  private int HitTestTab(int x) {
    var font = this.MeasurementFont();
    var right = this.ApplicationButtonWidth(font);
    if (x < right)
      return -1; // the application button
    for (var i = 0; i < this.Tabs.Count; ++i) {
      if (!this.Tabs[i].IsStripVisible)
        continue;

      right += this.Tabs[i].TextWidth(this.Backend, font) + (2 * _TabPadding);
      if (x < right)
        return i;
    }

    return -1;
  }

  /// <summary>The index of the group under client point, or -1.</summary>
  private int HitTestGroup(int x, int y) {
    if (this.SelectedTab is not { } tab || this.Minimized)
      return -1;

    for (var g = 0; g < tab.Groups.Count; ++g)
      if (tab.Groups[g].Bounds.Contains(x, y))
        return g;

    return -1;
  }

  /// <summary>The index of the item within a group under a client point, for a group area of the
  /// given height, or -1.</summary>
  private int HitTestItem(RibbonGroup group, int x, int y, int areaHeight)
      => this.HitTestItem(group, group.Bounds, group.IsCollapsed, x, y, areaHeight, out _);

  /// <summary>The index of the item under a point for a group laid out at <paramref name="groupBounds"/>
  /// — on whichever surface shows it — with the item's rectangle, or -1.</summary>
  private int HitTestItem(RibbonGroup group, Rectangle groupBounds, bool collapsed, int x, int y, int areaHeight, out Rectangle itemBounds) {
    itemBounds = Rectangle.Empty;
    if (collapsed)
      return -1;

    Span<int> slots = stackalloc int[_SmallRowsPerColumn];
    var contentHeight = this.GroupContentHeight(areaHeight);
    var rowHeight = contentHeight / _SmallRowsPerColumn;
    var cursor = 0;
    var left = groupBounds.X + _GroupPadding;
    var top = groupBounds.Y + _GroupPadding;
    while (cursor < group.Items.Count) {
      var width = this.ScanColumn(group, ref cursor, slots, out var count, out var isLarge);
      if (count == 0)
        break;

      if (x >= left && x < left + width)
        for (var j = 0; j < count; ++j) {
          var bounds = isLarge
              ? new Rectangle(left, top, width, contentHeight)
              : new Rectangle(left, top + (j * rowHeight), width, rowHeight);

          if (bounds.Contains(x, y)) {
            itemBounds = bounds;
            return slots[j];
          }
        }

      left += width;
    }

    return -1;
  }

  // --- Input ------------------------------------------------------------------------------------

  /// <inheritdoc/>
  protected override void OnMouseDown(MouseEventArgs e) {
    _tip?.Hide();
    this.Focus();
    if (e.Button != MouseButtons.Left)
      return;

    // A press on a field belongs to the field; any other press ends what the last field was doing.
    if (this.TryPressFieldOnRibbon(e.X, e.Y))
      return;

    this.EndFieldInteraction();
    if (e.Y < this.TabStripHeight) {
      var qat = this.HitTestQuickAccess(e.X);
      if (qat >= 0) {
        var button = this.QuickAccessItems[qat];
        if (button.DropDownMenu is { } menu) {
          // Opens on the press, like MenuButton; a press while it is open closes it.
          if (menu.IsOpen)
            menu.Close();
          else if (button.Enabled)
            menu.Show(this, new Point(this.QuickAccessLeft() + (qat * this.QatButtonSize), this.TabStripHeight));

          return;
        }

        button.PerformClick();
        return;
      }

      if (this.HitTestApplicationButton(e.X)) {
        this.ApplicationButton!.PerformClick();
        return;
      }

      this.HandleTabPress(e.X);
      return;
    }

    var groupIndex = this.HitTestGroup(e.X, e.Y);
    if (groupIndex < 0 || this.SelectedTab is not { } selected)
      return;

    var group = selected.Groups[groupIndex];
    if (group.IsCollapsed) {
      this.OpenGroupFlyout(group, RibbonSurface.Ribbon);
      return;
    }

    var itemIndex = this.HitTestItem(group, e.X, e.Y, this.GroupAreaHeight);
    if (itemIndex < 0 || group.Items[itemIndex] is RibbonHostItem || !group.Items[itemIndex].Enabled)
      return;

    _pressedGroup = groupIndex;
    _pressedItem = itemIndex;
    this.Invalidate();
  }

  /// <inheritdoc/>
  protected override void OnMouseUp(MouseEventArgs e) {
    var pressedGroup = _pressedGroup;
    var pressedItem = _pressedItem;
    if (pressedGroup < 0 || pressedItem < 0)
      return;

    _pressedGroup = _pressedItem = -1;
    this.Invalidate();
    if (e.Button != MouseButtons.Left || this.SelectedTab is not { } selected)
      return;

    var group = selected.Groups[pressedGroup];
    if (this.HitTestGroup(e.X, e.Y) != pressedGroup || this.HitTestItem(group, group.Bounds, group.IsCollapsed, e.X, e.Y, this.GroupAreaHeight, out var itemBounds) != pressedItem)
      return;

    // A grid button opens its Table picker in a popup under the group, a drop-down button its menu
    // under itself; everything else clicks.
    if (group.Items[pressedItem] is RibbonGridButton gridButton)
      this.OpenGridPicker(gridButton, group);
    else if (!this.TryOpenDropDown(group.Items[pressedItem], new Point(itemBounds.X, itemBounds.Bottom)))
      group.Items[pressedItem].PerformClick();
  }

  /// <summary>
  /// Opens a <see cref="RibbonButton.DropDownMenu"/> at a client point in place of a click, as a split-less
  /// drop-down button does; a press while it is open closes it.
  /// </summary>
  /// <returns>Whether <paramref name="item"/> has a drop-down menu.</returns>
  private bool TryOpenDropDown(ToolStripItem item, Point at) {
    if (item is not RibbonButton { DropDownMenu: { } menu })
      return false;

    if (menu.IsOpen)
      menu.Close();
    else
      menu.Show(this, at);

    return true;
  }

  /// <inheritdoc/>
  protected override void OnMouseMove(MouseEventArgs e) {
    var inStrip = e.Y < this.TabStripHeight;
    var qat = inStrip ? this.HitTestQuickAccess(e.X) : -1;
    var tab = inStrip && qat < 0 ? this.HitTestTab(e.X) : -1;
    var application = inStrip && qat < 0 && this.HitTestApplicationButton(e.X);
    var groupIndex = this.HitTestGroup(e.X, e.Y);
    var itemIndex = groupIndex >= 0 && this.SelectedTab is { } selected
        ? this.HitTestItem(selected.Groups[groupIndex], e.X, e.Y, this.GroupAreaHeight)
        : -1;

    if (tab == _hotTab && qat == _hotQat && groupIndex == _hotGroup && itemIndex == _hotItem && application == _hotApplication)
      return;

    _hotApplication = application;
    _hotTab = tab;
    _hotQat = qat;
    _hotGroup = groupIndex;
    _hotItem = itemIndex;
    var tip = _tip ??= new HoverTip(this, this.HoveredTipText);
    tip.Location = e.Location;
    tip.Arm();
    this.Invalidate();
  }

  /// <summary>
  /// The tip of the hovered Quick Access button or group item: its <see cref="ToolStripItem.ToolTipText"/>,
  /// else, for a Quick Access button (icon only) or a collapsed caption, its text; <see langword="null"/> for none.
  /// </summary>
  private string? HoveredTipText() {
    if (_hotQat >= 0 && _hotQat < this.QuickAccessItems.Count) {
      var button = this.QuickAccessItems[_hotQat];
      return button.ToolTipText is { Length: > 0 } tip ? tip : Mnemonics.Strip(button.Text) is { Length: > 0 } text ? text : null;
    }

    if (_hotGroup >= 0 && _hotItem >= 0 && this.SelectedTab is { } tab && _hotGroup < tab.Groups.Count) {
      var items = tab.Groups[_hotGroup].Items;
      if (_hotItem < items.Count && items[_hotItem] is { ToolTipText: { Length: > 0 } itemTip })
        return itemTip;
    }

    return null;
  }

  /// <inheritdoc/>
  protected override void OnMouseLeave(EventArgs e) {
    _tip?.Hide();
    if (_hotTab < 0 && _hotQat < 0 && _hotGroup < 0 && _hotItem < 0 && _pressedGroup < 0 && !_hotApplication)
      return;

    _hotApplication = false;
    _hotTab = _hotQat = _hotGroup = _hotItem = _pressedGroup = _pressedItem = -1;
    this.Invalidate();
  }

  /// <inheritdoc/>
  protected override bool IsInputKey(Keys keyData) => keyData is Keys.Left or Keys.Right || this.FieldWantsKey(keyData);

  /// <inheritdoc/>
  protected override void OnKeyDown(KeyEventArgs e) {
    if (this.HandleFieldKeyDown(e)) {
      e.Handled = true;
      return;
    }

    var count = this.Tabs.Count;
    if (count == 0)
      return;

    var handled = true;
    switch (e.KeyCode) {
      case Keys.Tab when e.Control: {
          var target = this.StepVisibleTab(_selectedIndex, e.Shift ? -1 : 1, wrap: true);
          if (target >= 0)
            this.SelectedIndex = target;
          break;
        }

      case Keys.Left: {
          var target = this.StepVisibleTab(_selectedIndex, -1, wrap: false);
          if (target >= 0)
            this.SelectedIndex = target;
          else
            handled = false;
          break;
        }

      case Keys.Right: {
          var target = this.StepVisibleTab(_selectedIndex, 1, wrap: false);
          if (target >= 0)
            this.SelectedIndex = target;
          else
            handled = false;
          break;
        }

      default:
        handled = false;
        break;
    }

    e.Handled = handled;
  }

  /// <summary>The next strip-visible tab from <paramref name="from"/> in the given direction,
  /// wrapping when asked, or -1 when the walk runs off the end (or nothing else is shown).</summary>
  private int StepVisibleTab(int from, int step, bool wrap) {
    var count = this.Tabs.Count;
    var i = from;
    for (var n = 0; n < count; ++n) {
      i = wrap ? ((((i + step) % count) + count) % count) : i + step;
      if (i < 0 || i >= count)
        return -1;

      if (this.Tabs[i].IsStripVisible)
        return i;
    }

    return -1;
  }

  /// <summary>
  /// Reacts to a press on the tab strip: a double press on the same tab toggles
  /// <see cref="Minimized"/> (Office behaviour), a single press selects the tab and — while
  /// minimized — opens or swaps the tab-click flyout, or closes it when the active tab is pressed
  /// again.
  /// </summary>
  private void HandleTabPress(int x) {
    var tab = this.HitTestTab(x);
    if (tab < 0)
      return;

    var now = Environment.TickCount64;

    // Swallow the trailing GDK_2BUTTON_PRESS a real double-click delivers as an extra press, so a
    // double-click that minimized the ribbon does not immediately re-open a flyout.
    if (now - _toggleGuardTicks < _ToggleGuardMs)
      return;

    if (tab == _lastTabDownTab && now - _lastTabDownTicks <= _DoubleClickMs) {
      _lastTabDownTab = -1;
      _lastTabDownTicks = 0;
      _toggleGuardTicks = now;
      this.Minimized = !this.Minimized;
      return;
    }

    _lastTabDownTicks = now;
    _lastTabDownTab = tab;

    if (!this.Minimized) {
      this.SelectedIndex = tab;
      return;
    }

    if (_flyoutShown && tab == _selectedIndex) {
      this.CloseFlyout();
      return;
    }

    this.SelectedIndex = tab;
    this.OpenFlyout();
  }

  // --- The tab-click flyout ---------------------------------------------------------------------

  /// <summary>Opens (or, when already up, repaints for the newly selected tab) the transient flyout
  /// that shows the selected tab's groups directly under the strip while the ribbon is minimized.</summary>
  private void OpenFlyout() {
    if (this.Backend is null || this.SelectedTab is null)
      return;

    var areaHeight = this.ExpandedGroupAreaHeight;
    if (areaHeight <= 0)
      return;

    if (_flyoutShown) {
      _flyoutPopup?.InvalidateAll();
      return;
    }

    var popup = _flyoutPopup ??= this.CreateFlyoutPopup();
    _flyoutShown = true;
    this.SyncOwnsOpenPopup();
    _hotGroup = _hotItem = _pressedGroup = _pressedItem = -1;
    popup.ShowAt(this.PointToScreen(new Point(0, this.TabStripHeight)), new Size(this.Width, areaHeight));
  }

  /// <summary>Takes the flyout down and clears the hover/press it tracked. A no-op while closed.</summary>
  private void CloseFlyout() {
    if (!_flyoutShown)
      return;

    _flyoutShown = false;
    this.CloseFieldPopupsOn(RibbonSurface.TabFlyout);
    this.SyncOwnsOpenPopup();
    _hotGroup = _hotItem = _pressedGroup = _pressedItem = -1;
    _flyoutPopup?.Hide();
    this.Invalidate();
  }

  /// <summary>Builds the flyout's popup surface and wires its paint and input once.</summary>
  private IPopupPeer CreateFlyoutPopup() {
    var popup = this.Backend!.CreatePopup(this.OwnerWindowPeer);
    popup.Paint += (_, e) => this.PaintFlyout(e.Graphics);
    popup.MouseMove += (_, e) => this.OnFlyoutMouseMove(e);
    popup.MouseDown += (_, e) => this.OnFlyoutMouseDown(e);
    popup.KeyDown += (_, e) => // backends with a keyboard grab route keys here
    {
      if (this.HandleFieldKeyDown(e)) {
        e.Handled = true;
        return;
      }

      if (e.KeyCode is not Keys.Escape)
        return;

      this.CloseFlyout();
      e.Handled = true;
    };
    popup.KeyPress += (_, e) => this.HandleFieldKeyPress(e);
    popup.Dismissed += (_, _) => this.CloseFlyout();
    return popup;
  }

  /// <summary>Lays out the selected tab's groups at the top of the flyout (allocation-free, so a
  /// paint and a hit test cannot disagree) and returns them with the flyout's group-area height.</summary>
  private RibbonTab? ArrangeFlyout(out int areaHeight) {
    areaHeight = this.ExpandedGroupAreaHeight;
    if (this.SelectedTab is not { } tab)
      return null;

    this.ArrangeGroupArea(tab, 0, areaHeight, this.Width, placeHosted: false);
    return tab;
  }

  /// <summary>Highlights the flyout row under the pointer.</summary>
  private void OnFlyoutMouseMove(MouseEventArgs e) {
    if (this.ArrangeFlyout(out var areaHeight) is not { } tab)
      return;

    var groupIndex = this.FlyoutHitGroup(tab, e.X, e.Y);
    var itemIndex = groupIndex >= 0 ? this.HitTestItem(tab.Groups[groupIndex], e.X, e.Y, areaHeight) : -1;
    if (groupIndex == _hotGroup && itemIndex == _hotItem)
      return;

    _hotGroup = groupIndex;
    _hotItem = itemIndex;
    _flyoutPopup?.InvalidateAll();
  }

  /// <summary>A click inside the flyout activates the item under it and closes the flyout.</summary>
  private void OnFlyoutMouseDown(MouseEventArgs e) {
    if (e.Button != MouseButtons.Left || this.ArrangeFlyout(out var areaHeight) is not { } tab)
      return;

    var groupIndex = this.FlyoutHitGroup(tab, e.X, e.Y);
    if (groupIndex < 0)
      return;

    var group = tab.Groups[groupIndex];
    if (group.IsCollapsed) {
      this.EndFieldInteraction();
      this.OpenGroupFlyout(group, RibbonSurface.TabFlyout);
      return;
    }

    var itemIndex = this.HitTestItem(group, group.Bounds, false, e.X, e.Y, areaHeight, out var itemBounds);
    if (itemIndex >= 0 && group.Items[itemIndex] is RibbonFieldItem field) {
      this.PressField(field, itemBounds, e.X, e.Y, RibbonSurface.TabFlyout);
      return;
    }

    this.EndFieldInteraction();
    if (itemIndex < 0 || group.Items[itemIndex] is RibbonHostItem || !group.Items[itemIndex].Enabled)
      return;

    var item = group.Items[itemIndex];
    this.CloseFlyout();
    if (item is not RibbonGridButton && !this.TryOpenDropDown(item, new Point(itemBounds.X, this.TabStripHeight)))
      item.PerformClick();
  }

  /// <summary>The flyout group under a client point, or -1.</summary>
  private int FlyoutHitGroup(RibbonTab tab, int x, int y) {
    for (var g = 0; g < tab.Groups.Count; ++g)
      if (tab.Groups[g].Bounds.Contains(x, y))
        return g;

    return -1;
  }

  /// <summary>Paints the flyout: the selected tab's group area, exactly as the expanded ribbon draws
  /// it, at the top of the popup.</summary>
  private void PaintFlyout(IGraphics g) {
    var theme = this.Theme;
    if (this.ArrangeFlyout(out var areaHeight) is not { } tab)
      return;

    var size = new Size(this.Width, areaHeight);
    g.FillRectangle(theme.ControlBackground, new Rectangle(0, 0, size.Width, size.Height));

    var contentHeight = this.GroupContentHeight(areaHeight);
    var captionHeight = this.CaptionStripHeight();
    for (var i = 0; i < tab.Groups.Count; ++i) {
      var group = tab.Groups[i];
      this.PaintGroup(
          g, theme, group, group.Bounds, group.IsCollapsed,
          i == _hotGroup ? _hotItem : -1, i == _pressedGroup ? _pressedItem : -1,
          contentHeight, captionHeight, RibbonSurface.TabFlyout);
    }

    g.DrawRectangle(theme.Border, new Rectangle(0, 0, size.Width - 1, size.Height - 1));
  }

  /// <summary>Paints a recessed placeholder box where a hosted control would sit, so the flyout
  /// shows a glyph for the item rather than a gap — the control itself never moves into the popup.</summary>
  private void PaintHostPlaceholder(IGraphics g, ITheme theme, Rectangle rect) {
    var box = new Rectangle(
        rect.X + _ItemPadding,
        rect.Y + 2,
        Math.Max(0, rect.Width - (2 * _ItemPadding)),
        Math.Max(0, rect.Height - 4));
    if (box.Width <= 0 || box.Height <= 0)
      return;

    g.FillRectangle(theme.HeaderBackground, box);
    g.DrawRectangle(theme.Border, new Rectangle(box.X, box.Y, box.Width - 1, box.Height - 1));
  }

  // --- The Table grid picker --------------------------------------------------------------------

  /// <summary>Opens a <see cref="GridPickerCore"/> in a popup under a grid button's group, and
  /// reports the chosen dimensions back through the button.</summary>
  private void OpenGridPicker(RibbonGridButton button, RibbonGroup group) {
    if (this.Backend is null)
      return;

    var popup = this.EnsureGridPopup();
    _gridButton = button;
    _gridCore!.MaxColumns = button.MaxColumns;
    _gridCore.MaxRows = button.MaxRows;
    _gridCore.ClearHover();
    _gridSize = _gridCore.PreferredSize(this.Theme);
    this.SyncOwnsOpenPopup();
    popup.ShowAt(this.PointToScreen(new Point(group.Bounds.X, group.Bounds.Bottom)), _gridSize);
  }

  /// <summary>Builds the grid picker's popup surface and its shared engine once.</summary>
  private IPopupPeer EnsureGridPopup() {
    if (_gridPopup is { } existing)
      return existing;

    var core = _gridCore = new GridPickerCore {
      Invalidated = () => _gridPopup?.InvalidateAll(),
      RangeSelected = this.OnGridRangeSelected,
      Canceled = this.CloseGridPicker,
    };

    var popup = _gridPopup = this.Backend!.CreatePopup(this.OwnerWindowPeer);
    popup.Paint += (_, e) => core.Paint(e.Graphics, this.Theme, _gridSize);
    popup.MouseMove += (_, e) => core.HandleMouseMove(this.Theme, _gridSize, e);
    popup.MouseDown += (_, e) => core.HandleMouseDown(this.Theme, _gridSize, e);
    popup.KeyDown += (_, e) => core.HandleKeyDown(e); // backends with a keyboard grab route keys here
    popup.Dismissed += (_, _) => this.CloseGridPicker();
    return popup;
  }

  /// <summary>Commits a picked table: closes the popup, then fires the button's event.</summary>
  private void OnGridRangeSelected(int rows, int columns) {
    var button = _gridButton;
    this.CloseGridPicker();
    button?.RaiseRangeSelected(rows, columns);
  }

  /// <summary>Takes the grid picker down. A no-op while it is closed.</summary>
  private void CloseGridPicker() {
    if (_gridButton is null)
      return;

    _gridButton = null;
    this.SyncOwnsOpenPopup();
    _gridPopup?.Hide();
  }

  // --- Painting ---------------------------------------------------------------------------------

  /// <inheritdoc/>
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics;
    var theme = this.Theme;
    var width = this.Width;
    g.FillRectangle(theme.ControlBackground, new Rectangle(0, 0, width, this.Height));

    var stripHeight = this.TabStripHeight;
    g.FillRectangle(theme.HeaderBackground, new Rectangle(0, 0, width, stripHeight));
    g.DrawLine(theme.Border, 0, stripHeight - 1, width - 1, stripHeight - 1);
    this.PaintTabStrip(g, theme, stripHeight);

    if (this.Minimized || this.SelectedTab is not { } tab)
      return;

    // Paint reruns the arrangement rather than trusting a stale one: the theme metrics the
    // layout pass used may predate realization, and this is the first place they are certainly
    // final. It is idempotent and allocates nothing, so running it here costs only arithmetic.
    this.ArrangeGroups();

    var contentHeight = this.GroupContentHeight(this.GroupAreaHeight);
    var captionHeight = this.CaptionStripHeight();
    for (var i = 0; i < tab.Groups.Count; ++i) {
      var group = tab.Groups[i];
      this.PaintGroup(
          g, theme, group, group.Bounds, group.IsCollapsed,
          i == _hotGroup ? _hotItem : -1, i == _pressedGroup ? _pressedItem : -1,
          contentHeight, captionHeight, RibbonSurface.Ribbon);
    }
  }

  /// <summary>Paints the tab captions, the accent underline and the hover feedback.</summary>
  private void PaintTabStrip(IGraphics g, ITheme theme, int stripHeight) {
    // The strip paints before the groups are arranged, so this is the first measuring call of the
    // frame — it has to be the one that notices a font change.
    var font = this.MeasurementFont();
    var qatLeft = this.QuickAccessLeft(); // tabs stop short of the quick-access buttons
    g.PushClip(new Rectangle(0, 0, qatLeft, stripHeight));
    var x = this.ApplicationButtonWidth(font);
    this.PaintApplicationButton(g, theme, font, x, stripHeight);
    for (var i = 0; i < this.Tabs.Count && x < qatLeft; ++i) {
      var tab = this.Tabs[i];
      if (!tab.IsStripVisible)
        continue;

      var width = tab.TextWidth(this.Backend, font) + (2 * _TabPadding);
      var active = i == _selectedIndex;
      if (active || i == _hotTab)
        g.FillRectangle(theme.ControlBackground, new Rectangle(x, 0, width, stripHeight));

      // A visible contextual tab wears a colour marker at the top edge in its group's colour.
      if (tab.ContextualGroup is { } contextual)
        g.FillRectangle(contextual.Color, new Rectangle(x, 0, width, _ContextualMarkerHeight));

      if (active)
        g.FillRectangle(
            tab.ContextualGroup?.Color ?? theme.Accent,
            new Rectangle(x, stripHeight - _UnderlineThickness, width, _UnderlineThickness));

      g.DrawText(
          tab.Text,
          font,
          active ? theme.ControlText : theme.HeaderText,
          new Rectangle(x + _TabPadding, 0, Math.Max(0, width - (2 * _TabPadding)), stripHeight),
          ContentAlignment.MiddleLeft);

      x += width;
    }

    g.PopClip();
    this.PaintQuickAccess(g, theme, stripHeight);
  }

  /// <summary>The x where the Quick Access Toolbar starts, or the full width when it is empty.</summary>
  private int QuickAccessLeft() {
    var count = this.QuickAccessItems.Count;
    return count == 0 ? this.Width : Math.Max(0, this.Width - (count * this.QatButtonSize));
  }

  /// <summary>Paints the quick-access buttons — a hover highlight and each item's icon.</summary>
  private void PaintQuickAccess(IGraphics g, ITheme theme, int stripHeight) {
    var count = this.QuickAccessItems.Count;
    if (count == 0)
      return;

    var left = this.QuickAccessLeft();
    for (var i = 0; i < count; ++i) {
      var item = this.QuickAccessItems[i];
      var rect = new Rectangle(left + (i * this.QatButtonSize), 0, this.QatButtonSize, stripHeight);
      if (i == _hotQat && item.Enabled)
        g.FillRectangle(theme.HeaderBackground, rect);

      if (item.ResolveImage(this.Backend, IconPlacement.DeviceSize(g, new Size(this.QatIconSize, this.QatIconSize)), theme) is { } icon)
        IconPlacement.Draw(g, icon, new Rectangle(
            rect.X + ((this.QatButtonSize - this.QatIconSize) / 2),
            rect.Y + ((stripHeight - this.QatIconSize) / 2),
            this.QatIconSize,
            this.QatIconSize), item.IconScaling);
      else if (item.DropDownMenu is not null)
        MenuButton.PaintGlyph(g, item.Enabled ? theme.ControlText : theme.DisabledText, rect, this.QatIconSize, this.QatIconSize / 3, Math.Max(1, this.QatIconSize / 8));
    }
  }

  /// <summary>The quick-access button index under a tab-strip x, or -1.</summary>
  private int HitTestQuickAccess(int x) {
    var count = this.QuickAccessItems.Count;
    if (count == 0)
      return -1;

    var left = this.QuickAccessLeft();
    if (x < left)
      return -1;

    var index = (x - left) / this.QatButtonSize;
    return index >= 0 && index < count ? index : -1;
  }

  /// <summary>Paints one group at <paramref name="bounds"/> on a surface: its frame, its items (or its
  /// collapsed button) and its caption strip. <paramref name="hotItem"/> and <paramref name="pressedItem"/>
  /// index into the group's items, -1 for none.</summary>
  private void PaintGroup(
      IGraphics g, ITheme theme, RibbonGroup group, Rectangle bounds, bool collapsed,
      int hotItem, int pressedItem, int contentHeight, int captionHeight, RibbonSurface surface) {
    if (bounds.Width <= 0 || bounds.Height <= 0)
      return;

    g.DrawRectangle(theme.Border, new Rectangle(bounds.X, bounds.Y, bounds.Width - 1, bounds.Height - 1));

    var captionRect = new Rectangle(bounds.X + 1, bounds.Bottom - captionHeight - 1, bounds.Width - 2, captionHeight);
    g.FillRectangle(theme.HeaderBackground, captionRect);
    g.DrawText(group.Text, theme.DefaultFont, theme.HeaderText, captionRect, ContentAlignment.MiddleCenter);

    if (collapsed) {
      this.PaintCollapsedGroup(g, theme, group, bounds, contentHeight);
      return;
    }

    Span<int> slots = stackalloc int[_SmallRowsPerColumn];
    var rowHeight = contentHeight / _SmallRowsPerColumn;
    var cursor = 0;
    var x = bounds.X + _GroupPadding;
    var top = bounds.Y + _GroupPadding;
    while (cursor < group.Items.Count) {
      var width = this.ScanColumn(group, ref cursor, slots, out var count, out var isLarge);
      if (count == 0)
        break;

      for (var j = 0; j < count; ++j) {
        if (group.Items[slots[j]] is not RibbonItem item)
          continue;

        var rect = isLarge
            ? new Rectangle(x, top, width, contentHeight)
            : new Rectangle(x, top + (j * rowHeight), width, rowHeight);

        // A hosted control never re-parents into the flyout — it stays where it is placed under
        // the expanded ribbon. The flyout shows a placeholder glyph in its slot instead; the
        // expanded ribbon skips it, because the live control sits there.
        if (item is RibbonHostItem) {
          if (surface != RibbonSurface.Ribbon)
            this.PaintHostPlaceholder(g, theme, rect);

          continue;
        }

        var hovered = slots[j] == hotItem && item.Enabled;
        if (item is RibbonFieldItem field) {
          this.PaintField(g, theme, field, rect, hovered, surface);
          continue;
        }

        this.PaintItem(g, theme, item, slots[j] == pressedItem, hovered, rect, isLarge);
      }

      x += width;
    }
  }

  /// <summary>Paints a group that has folded into its drop-down button: icon, caption and chevron.</summary>
  private void PaintCollapsedGroup(IGraphics g, ITheme theme, RibbonGroup group, Rectangle bounds, int contentHeight) {
    var face = new Rectangle(bounds.X + _GroupPadding, bounds.Y + _GroupPadding, bounds.Width - (2 * _GroupPadding), contentHeight);
    var groupImage = ImageList.ResolveIndex(this.ImageList, group.ImageIndex, group.ImageKey);
    if (this.ImageList is { } images && groupImage >= 0 && groupImage < images.Count && this.Backend is { } backend) {
      images.Draw(
          g, backend, theme, groupImage,
          new Rectangle(face.X + ((face.Width - this.LargeIconSize) / 2), face.Y + 2, this.LargeIconSize, this.LargeIconSize),
          this.Enabled ? ImageDrawState.Normal : ImageDrawState.Disabled);
    }

    Glyphs.PaintTriangle(
        g,
        theme.ControlText,
        new Rectangle(face.X + ((face.Width - 8) / 2), face.Bottom - 8, 8, 5),
        GlyphDirection.Down);
  }

  /// <summary>Paints one item in its current hover/pressed/checked state, large or small.</summary>
  private void PaintItem(IGraphics g, ITheme theme, RibbonItem item, bool pressed, bool hovered, Rectangle bounds, bool isLarge) {
    var isChecked = item is RibbonToggleButton { Checked: true };

    // A checked chip is a selection: its fill and its caption are the theme's selection pair, so the
    // caption contrasts with the chip under any theme.
    var selected = pressed || isChecked;
    if (selected)
      GlyphRenderer.FillSelection(g, theme, bounds);
    else if (hovered)
      g.FillRectangle(theme.HeaderBackground, bounds);

    if (isChecked)
      g.DrawRectangle(theme.Accent, new Rectangle(bounds.X, bounds.Y, bounds.Width - 1, bounds.Height - 1));

    var textColor = !item.Enabled ? theme.DisabledText : selected ? theme.SelectionText : theme.ControlText;
    var iconEdge = isLarge ? this.LargeIconSize : this.SmallIconSize;
    var icon = item.ResolveImage(this.Backend, IconPlacement.DeviceSize(g, new Size(iconEdge, iconEdge)), theme, selected ? ImageDrawState.Selected : ImageDrawState.Normal);
    var font = theme.DefaultFont;

    if (isLarge) {
      if (icon is not null)
        IconPlacement.Draw(g, icon, new Rectangle(bounds.X + ((bounds.Width - this.LargeIconSize) / 2), bounds.Y + 2, this.LargeIconSize, this.LargeIconSize), item.IconScaling);

      var textTop = bounds.Y + 2 + (icon is not null ? this.LargeIconSize + 2 : 0);
      var captionHeight = Math.Max(0, bounds.Bottom - textTop);
      var (line1, line2, _) = item.WrapLarge(this.Backend, font, this.MaxLargeCaptionWidth);
      if (line2 is null) {
        g.DrawText(line1, font, textColor, new Rectangle(bounds.X, textTop, bounds.Width, captionHeight), ContentAlignment.TopCenter);
        return;
      }

      var half = captionHeight / 2;
      g.DrawText(line1, font, textColor, new Rectangle(bounds.X, textTop, bounds.Width, half), ContentAlignment.TopCenter);
      g.DrawText(line2, font, textColor, new Rectangle(bounds.X, textTop + half, bounds.Width, captionHeight - half), ContentAlignment.TopCenter);
      return;
    }

    var x = bounds.X + _ItemPadding;
    if (icon is not null) {
      IconPlacement.Draw(g, icon, new Rectangle(x, bounds.Y + ((bounds.Height - this.SmallIconSize) / 2), this.SmallIconSize, this.SmallIconSize), item.IconScaling);
      x += this.SmallIconSize + _ItemPadding;
    }

    g.DrawText(
        item.DisplayText,
        font,
        textColor,
        new Rectangle(x, bounds.Y, Math.Max(0, bounds.Right - _ItemPadding - x), bounds.Height),
        ContentAlignment.MiddleLeft);
  }
}
