using System.Collections;
using System.Drawing;
using Hawkynt.NativeForms.ComponentModel;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// An owner-drawn list view painted in the native theme, covering the full
/// <see cref="ListViewView"/> family: <see cref="ListViewView.Details"/> (multi-column grid with a
/// header row), <see cref="ListViewView.List"/> (single vertical column),
/// <see cref="ListViewView.LargeIcon"/>/<see cref="ListViewView.SmallIcon"/> (cells flowing
/// left-to-right in rows) and <see cref="ListViewView.Tile"/> (icon beside a two-line text block).
/// Items can carry check boxes (<see cref="CheckBoxes"/>, vetoable through <see cref="ItemCheck"/>),
/// group into titled sections (<see cref="Groups"/>/<see cref="ShowGroups"/>), sort in place
/// (<see cref="Sorting"/>/<see cref="ItemSorter"/>/<see cref="Sort"/>, with <see cref="ColumnClick"/>
/// on the Details header) and edit their labels through a hosted native text box
/// (<see cref="LabelEdit"/>/<see cref="BeginEdit"/>). Pressing an item and dragging past a few pixels
/// raises <see cref="ItemDrag"/>, and <see cref="GetItemAt"/> resolves a client point to its item, so
/// rows can be dragged onto other controls with <see cref="Control.DoDragDrop(object, DragDropEffects)"/>. Selection follows the classic control:
/// <see cref="MultiSelect"/> (default) gives the extended Ctrl/Shift model with sorted
/// <see cref="SelectedIndices"/> and one <see cref="SelectedIndexChanged"/> per gesture. Painting is
/// virtualized to the visible row window in every view, so it stays cheap for very large
/// <see cref="Items"/> collections.
/// </summary>
/// <remarks>
/// <para>
/// Unlike <see cref="DataGridView"/> — which sorts through an index indirection because its rows are
/// arbitrary bound objects the grid must not reorder — <see cref="Sort"/> mutates the order of
/// <see cref="Items"/> itself, exactly like <c>System.Windows.Forms.ListView</c> does: the items are
/// owned by the control, so item indices always equal presentation order and callers observe the
/// sorted list. Sorting runs on explicit <see cref="Sort"/> calls, on assigning
/// <see cref="Sorting"/>/<see cref="ItemSorter"/> and on Details header clicks; after bulk item
/// mutation, call <see cref="Sort"/> again.
/// </para>
/// <para>
/// Keys typed inside the hosted native editor are not observable from the core, so a label edit has
/// no reliable native Enter moment once the hosted editor holds focus. Edits therefore commit at the honest points available:
/// Enter/Escape while the list surface has focus, any click on the list, <see cref="EndEdit"/>, and
/// starting another edit — mirroring how <see cref="UpDownBase"/> commits its hosted editor.
/// </para>
/// <para>TODO: a virtual-mode item API.</para>
/// </remarks>
public partial class ListView : OwnerDrawnControl {
  /// <summary>The Windows Forms default of 121×97.</summary>
  protected override Size DefaultSize => new(121, 97);

  /// <summary>
  /// Whether the control mirrors its layout when <see cref="Control.RightToLeft"/> resolves to
  /// <see cref="NativeForms.RightToLeft.Yes"/>: columns, icons and the scroll bar run from the right. Painting, mouse coordinates and hosted children
  /// are mirrored together, so the control's own coordinates run from the right. Off by default, as in
  /// Windows Forms; without it only the text direction changes.
  /// </summary>
  public bool RightToLeftLayout {
    get => this.RightToLeftLayoutValue;
    set => this.SetRightToLeftLayout(value);
  }

  /// <summary>Raised after <see cref="RightToLeftLayout"/> changed.</summary>
  public event EventHandler? RightToLeftLayoutChanged {
    add => this.AddHandler(RightToLeftLayoutChangedEvent, value);
    remove => this.RemoveHandler(RightToLeftLayoutChangedEvent, value);
  }

  /// <summary>Raises <see cref="RightToLeftLayoutChanged"/>.</summary>
  protected virtual void OnRightToLeftLayoutChanged(EventArgs e) => this.RaiseEvent(RightToLeftLayoutChangedEvent, e);

  /// <inheritdoc/>
  private protected override bool SupportsRightToLeftLayout => true;

  /// <inheritdoc/>
  private protected override void RaiseRightToLeftLayoutChanged() => this.OnRightToLeftLayoutChanged(EventArgs.Empty);

  /// <inheritdoc/>
  private protected override AccessibleRole DefaultAccessibleRole => AccessibleRole.List;

  /// <inheritdoc/>
  /// <remarks>A list view's background picture sits untiled in the top-left corner unless asked to tile,
  /// as WinForms' <c>ListView</c> does with <c>BackgroundImageTiled</c> off.</remarks>
  private protected override ImageLayout DefaultBackgroundImageLayout => ImageLayout.None;

  private const int _IconGap = 4;
  private const int _CellPad = 2;
  private const int _CheckGap = 4;
  private const int _SmallIconLabelWidth = 100;
  private const int _TileLabelWidth = 120;
  private const int _LargeIconCellPad = 16;
  private const int _LargeIconLabelGap = 4;
  private const int _MinLargeIconCellWidth = 64;
  private const int _SortArrowWidth = 10;
  private const int _DoubleClickMs = 500;

  /// <summary>The selected row indices, always kept sorted ascending.</summary>
  private readonly List<int> _selectedIndices = [];

  /// <summary>An index-aligned mirror of <see cref="Items"/>, so removals can detach the item.</summary>
  private readonly List<ListViewItem> _attachedItems = [];

  private int _focusedIndex = -1;
  private int _anchorIndex = -1;
  private int _topIndex;
  private int? _itemHeight;

  /// <summary>Model item indices in display (group) order; <see langword="null"/> while no grouping is active.</summary>
  private List<int>? _displayItems;

  /// <summary>The flattened visual rows (headers + item runs); <see langword="null"/> while no grouping is active.</summary>
  private List<FlatRow>? _flatRows;

  private bool _flatDirty = true;

  private int _sortColumn = -1;

  private TextBox? _labelEditor;
  private int _editIndex = -1;

  private int _lastClickIndex = -1;
  private long _lastClickTicks;

  private const int _DragThreshold = 4;   // pixels the pointer must travel before a press becomes a drag

  // Item-drag candidate: the item under the last left press, -1 while no press on an item is armed.
  private int _pressIndex = -1;
  private int _pressX, _pressY;
  private DeferredClick _deferredClick;   // the press's selection effect, held back until release

  /// <summary>
  /// A press on an already-selected item keeps the selection intact so the whole set can be dragged;
  /// what a click would have done to it lands on release instead, and only if no drag started.
  /// </summary>
  private enum DeferredClick : byte {
    None,
    SelectOnly,
    Toggle,
  }

  private ListViewItem? _virtualPlaceholder;

  /// <summary>Creates a list view.</summary>
  public ListView() {
    this.Columns = new();
    this.Items = new();
    this.Groups = new();
    this.Columns.ListChanged += this.OnColumnsChanged;
    this.Items.ListChanged += this.OnItemsChanged;
    this.Groups.ListChanged += this.OnGroupsChanged;
  }

  /// <summary>An unset <see cref="Control.BackColor"/> resolves to the theme's field background, so the
  /// list looks like a native list box until an app recolours it.</summary>
  private protected override Color FallbackBackColor => this.Theme.FieldBackground;

  /// <summary>The columns shown in Details view. Mutating this collection repaints the control.</summary>
  public ObservableList<ColumnHeader> Columns { get; }

  /// <summary>The rows shown. Mutating this collection repaints the control.</summary>
  public ObservableList<ListViewItem> Items { get; }

  /// <summary>The groups items can join via <see cref="ListViewItem.Group"/>, rendered in this order.</summary>
  public ObservableList<ListViewGroup> Groups { get; }

  /// <summary>
  /// Whether rows are served on demand by <see cref="RetrieveVirtualItem"/> over a
  /// <see cref="VirtualListSize"/> instead of from <see cref="Items"/>, so a huge folder or search
  /// result never materialises every row. Selection and keyboard navigation stay index-based; grouping,
  /// sorting, check boxes and label editing are inert while virtual. Defaults to <see langword="false"/>.
  /// </summary>
  public bool VirtualMode {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.FinishSelectionGesture(this.ClearSelectionCore());
      _focusedIndex = _anchorIndex = -1;
      _flatDirty = true;
      this.Invalidate();
    }
  }

  /// <summary>The row count exposed while <see cref="VirtualMode"/> is on, or <c>-1</c> for an unknown
  /// size: the list then probes a window past what it has confirmed, growing as you scroll until
  /// <see cref="RetrieveVirtualItem"/> reports the end, at which point the scroll extent is fixed. Setting
  /// it repaints.</summary>
  public int VirtualListSize {
    get => field;
    set {
      value = value < 0 ? -1 : value;
      if (field == value)
        return;

      field = value;
      _discoveredCount = 0;
      _countFinal = false;
      if (this.VirtualMode) {
        _flatDirty = true;
        this.Invalidate();
      }
    }
  }

  private int _discoveredCount;   // confirmed rows in the unknown-size mode
  private bool _countFinal;       // set once the provider reported the end

  /// <summary>Raised while <see cref="VirtualMode"/> is on to fetch the row at
  /// <see cref="RetrieveVirtualItemEventArgs.ItemIndex"/>; the handler sets
  /// <see cref="RetrieveVirtualItemEventArgs.Item"/>. Called once per visible row per paint — keep it cheap.</summary>
  public event EventHandler<RetrieveVirtualItemEventArgs>? RetrieveVirtualItem;

  /// <summary>Whether the list is in the unknown-size virtual mode.</summary>
  private bool UnknownVirtualSize => this.VirtualMode && this.VirtualListSize < 0;

  /// <summary>The number of rows the presentation draws from: the model count normally, the fixed
  /// <see cref="VirtualListSize"/> in known virtual mode, or a probe window past the confirmed rows in the
  /// unknown-size mode (so the user can scroll a little further to discover more, until the end is found).</summary>
  internal int RowSourceCount {
    get {
      if (!this.VirtualMode)
        return this.Items.Count;

      if (!this.UnknownVirtualSize)
        return this.VirtualListSize;

      return _countFinal ? _discoveredCount : Math.Max(_discoveredCount, _topIndex + (2 * this.VisibleRowCount));
    }
  }

  /// <summary>The item for a display row, or <see langword="false"/> when the row turned out not to exist —
  /// which the unknown-size virtual mode only learns by asking, so a row already scheduled for painting can
  /// disappear underneath the paint loop.</summary>
  private bool TryGetRowItem(int index, out ListViewItem item) {
    if (!this.VirtualMode) {
      if (index < 0 || index >= this.Items.Count) {
        item = _virtualPlaceholder ??= new ListViewItem(string.Empty);
        return false;
      }

      item = this.Items[index];
      return true;
    }

    var (served, end) = this.Retrieve(index);
    if (this.UnknownVirtualSize) {
      if (end || served is null) {
        _countFinal = true;
        _discoveredCount = index; // rows [0, index) exist; this one does not
        item = _virtualPlaceholder ??= new ListViewItem(string.Empty);
        return false;
      }

      if (index + 1 > _discoveredCount)
        _discoveredCount = index + 1;
    }

    item = served ?? (_virtualPlaceholder ??= new ListViewItem(string.Empty));
    return served is not null;
  }

  /// <summary>The item for a display row: fetched from <see cref="RetrieveVirtualItem"/> while virtual
  /// (falling back to a shared blank placeholder), otherwise the model item.</summary>
  private ListViewItem GetRowItem(int index) {
    this.TryGetRowItem(index, out var item);
    return item; // the blank placeholder when the row turned out not to exist
  }

  /// <summary>How items are arranged. Defaults to <see cref="ListViewView.Details"/>. Changing the
  /// view commits a pending label edit.</summary>
  public ListViewView View {
    get => field;
    set {
      if (field == value)
        return;

      this.EndEdit(cancel: false);
      field = value;
      this.ResetArrangement();
    }
  } = ListViewView.Details;

  /// <summary>Whether items render under their group's header section (in every view except
  /// <see cref="ListViewView.List"/>, like the classic control). Defaults to
  /// <see langword="true"/>; without any <see cref="Groups"/> it has no effect.</summary>
  public bool ShowGroups {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      _flatDirty = true;
      this.Invalidate();
    }
  } = true;

  /// <summary>Whether clicking anywhere on a Details row selects it. Defaults to <see langword="true"/>.</summary>
  public bool FullRowSelect {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Invalidate();
    }
  } = true;

  /// <summary>Whether the user can select more than one item (Ctrl/Shift click and keyboard, like a
  /// <see cref="SelectionMode.MultiExtended"/> list box). Defaults to <see langword="true"/>, like
  /// the classic control; turning it off collapses the selection to its first item.</summary>
  public bool MultiSelect {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      if (!value && _selectedIndices.Count > 1)
        this.FinishSelectionGesture(this.SelectOnlyCore(_selectedIndices[0]));
    }
  } = true;

  /// <summary>Whether every item shows a themed check box; see <see cref="ListViewItem.Checked"/>.</summary>
  public bool CheckBoxes {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Invalidate();
    }
  }

  /// <summary>Whether the user can edit item labels; see <see cref="BeginEdit"/>.</summary>
  public bool LabelEdit { get; set; }

  /// <summary>The icon store for <see cref="ListViewView.LargeIcon"/> and <see cref="ListViewView.Tile"/>
  /// (via <see cref="ListViewItem.ImageIndex"/>); its image size drives those views' cell size.</summary>
  public ImageList? LargeImageList {
    get => field;
    set {
      if (ReferenceEquals(field, value))
        return;

      this.BindImageListAnimation(field, value);
      field = value;
      this.ResetArrangement();
    }
  }

  /// <summary>The icon store for the remaining views (via <see cref="ListViewItem.ImageIndex"/>);
  /// its image size drives the <see cref="ListViewView.SmallIcon"/> cell size.</summary>
  public ImageList? SmallImageList {
    get => field;
    set {
      if (ReferenceEquals(field, value))
        return;

      this.BindImageListAnimation(field, value);
      field = value;
      this.ResetArrangement();
    }
  }

  /// <summary>
  /// The automatic sort direction over the item text (or the last clicked column's text).
  /// Assigning <see cref="SortOrder.Ascending"/>/<see cref="SortOrder.Descending"/> sorts
  /// immediately; <see cref="SortOrder.None"/> stops sorting without restoring the old order.
  /// </summary>
  public SortOrder Sorting {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      if (value == SortOrder.None) {
        this.Invalidate();
        return;
      }

      this.Sort();
    }
  }

  /// <summary>
  /// An optional custom item ordering — the delegate-shaped stand-in for the classic
  /// <c>ListViewItemSorter</c>. When set it wins over <see cref="Sorting"/>; assigning a
  /// non-<see langword="null"/> comparison sorts immediately.
  /// </summary>
  public Comparison<ListViewItem>? ItemSorter {
    get => field;
    set {
      field = value;
      if (value is not null)
        this.Sort();
    }
  }

  /// <summary>The pixel height of a row (and of the header). Defaults to the theme row height.</summary>
  public int ItemHeight {
    get => _itemHeight ?? this.Theme.RowHeight;
    set {
      _itemHeight = Math.Max(1, value);
      _flatDirty = true;
      this.Invalidate();
    }
  }

  /// <summary>The first selected index, or -1 for none. Setting it replaces the whole selection.</summary>
  public int SelectedIndex {
    get => _selectedIndices.Count > 0 ? _selectedIndices[0] : -1;
    set {
      var clamped = value < -1 || value >= this.RowSourceCount ? -1 : value;
      if (clamped >= 0) {
        _focusedIndex = clamped;
        _anchorIndex = clamped;
        this.EnsureVisible(clamped);
      }

      this.FinishSelectionGesture(clamped < 0 ? this.ClearSelectionCore() : this.SelectOnlyCore(clamped));
    }
  }

  /// <summary>
  /// The selected row indices, sorted ascending, as WinForms' <c>SelectedIndices</c>: <c>Add</c> and <c>Remove</c>
  /// select and deselect a row, <c>Clear</c> deselects every one. Empty for none.
  /// </summary>
  public SelectedIndexCollection SelectedIndices => this.SelectedItems.Indices;

  /// <summary>The selected items, in index order, as WinForms' <c>SelectedItems</c>. A live view over <see cref="SelectedIndices"/>.</summary>
  public SelectedListViewItemCollection SelectedItems => field ??= new(this);

  /// <summary>The checked item indices, sorted ascending. A live view over the items' check states.</summary>
  public CheckedIndexCollection CheckedIndices => field ??= new(this);

  /// <summary>The checked items, in index order. A live view over the items' check states.</summary>
  public CheckedListViewItemCollection CheckedItems => field ??= new(this);

  /// <summary>The first selected item, or <see langword="null"/>.</summary>
  public ListViewItem? SelectedItem {
    get {
      var index = this.SelectedIndex;
      return index >= 0 && index < this.RowSourceCount ? this.GetRowItem(index) : null;
    }
    set => this.SelectedIndex = value is null ? -1 : this.Items.IndexOf(value);
  }

  /// <summary>The caret item keyboard navigation operates on, or -1 before any interaction.</summary>
  public int FocusedIndex => _focusedIndex;

  /// <summary>The item keyboard navigation moves from, as WinForms' <c>FocusedItem</c>; <see langword="null"/> before
  /// any interaction. Setting an item of this list moves the caret there without changing the selection.</summary>
  public ListViewItem? FocusedItem {
    get => _focusedIndex >= 0 && _focusedIndex < this.RowSourceCount && this.TryGetRowItem(_focusedIndex, out var item) ? item : null;
    set {
      if (value is not null && ReferenceEquals(value.Owner, this))
        value.Focused = true;
    }
  }

  /// <summary>Moves the caret to the item at <paramref name="index"/>, or clears it with -1.</summary>
  internal void SetFocusedIndex(int index) {
    if (_focusedIndex == index)
      return;

    _focusedIndex = index;
    this.Invalidate();
  }

  /// <summary>
  /// The item on the first shown row, as WinForms' <c>TopItem</c>; <see langword="null"/> for an empty list. Setting
  /// an item of this list scrolls it to the top, as far as the rows reach; <see langword="null"/> changes nothing.
  /// </summary>
  /// <exception cref="InvalidOperationException">The <see cref="View"/> is <see cref="ListViewView.LargeIcon"/>,
  /// <see cref="ListViewView.SmallIcon"/> or <see cref="ListViewView.Tile"/>, which WinForms refuses too.</exception>
  public ListViewItem? TopItem {
    get {
      this.ThrowIfIconView();
      var rows = this.FlatRowCount;
      for (var r = _topIndex; r < rows; ++r)
        if (this.GetFlatRow(r) is { Count: > 0 } row && this.TryGetRowItem(this.DisplayItem(row.Start), out var item))
          return item;

      return null;
    }
    set {
      this.ThrowIfIconView();
      if (value is null || !ReferenceEquals(value.Owner, this))
        return;

      var row = this.RowOfDisplayPos(this.DisplayPosOf(this.Items.IndexOf(value)));
      if (row < 0)
        return;

      _topIndex = row;
      this.ClampScroll();
      this.Invalidate();
    }
  }

  private void ThrowIfIconView() {
    if (this.View is ListViewView.LargeIcon or ListViewView.SmallIcon or ListViewView.Tile)
      throw new InvalidOperationException("TopItem is not available in the LargeIcon, SmallIcon and Tile views.");
  }

  /// <summary>The cell of the item at <paramref name="index"/>, as WinForms' <c>GetItemRect</c>; see <see cref="GetItemBounds(int)"/>.</summary>
  public Rectangle GetItemRect(int index) => this.GetItemBounds(index);

  /// <summary>Removes every item and every column, as WinForms' <c>Clear</c>.</summary>
  public void Clear() {
    this.Items.Clear();
    this.Columns.Clear();
  }

  /// <summary>
  /// Opens a batch of <see cref="Items"/> changes. The list re-flattens its rows and repaints once at the next frame
  /// however many items changed in between, so there is nothing to hold back; the pair is there so a batch reads the
  /// same as in WinForms.
  /// </summary>
  public void BeginUpdate() { }

  /// <summary>Closes a batch opened by <see cref="BeginUpdate"/>.</summary>
  public void EndUpdate() { }

  /// <summary>The index of the first visible flattened row (scroll position). Group header rows
  /// count as rows; in the icon views a row spans a whole rank of cells.</summary>
  public int TopIndex => _topIndex;

  /// <summary>Whether a label edit is currently in progress.</summary>
  public bool IsEditing => _editIndex >= 0;

  /// <summary>Raised once per gesture when the set of selected indices changes.</summary>
  public event EventHandler? SelectedIndexChanged;

  /// <summary>Raised when a Details column header is clicked.</summary>
  public event EventHandler<ColumnClickEventArgs>? ColumnClick;

  /// <summary>Raised before an item's check state flips; see <see cref="ItemCheckEventArgs"/>.</summary>
  public event EventHandler<ItemCheckEventArgs>? ItemCheck;

  /// <summary>Raised after an item's check state flipped.</summary>
  public event EventHandler<ItemCheckedEventArgs>? ItemChecked;

  /// <summary>Raised when an item is activated: double-clicked, or Enter while it holds the caret.</summary>
  public event EventHandler? ItemActivate;

  /// <summary>Raised before a label edit starts; setting <see cref="LabelEditEventArgs.CancelEdit"/>
  /// keeps the label read-only for this attempt.</summary>
  public event EventHandler<LabelEditEventArgs>? BeforeLabelEdit;

  /// <summary>Raised after a label edit finished; see <see cref="LabelEditEventArgs"/>.</summary>
  public event EventHandler<LabelEditEventArgs>? AfterLabelEdit;

  /// <summary>
  /// Raised when the user starts dragging an item: the left button was pressed on an item (not on
  /// empty space, which starts a rubber band, nor on a check glyph, the header or the scroll bar) and
  /// the pointer travelled a few pixels. <see cref="ItemDragEventArgs.Item"/> is the pressed
  /// <see cref="ListViewItem"/> — in <see cref="VirtualMode"/>, the one <see cref="RetrieveVirtualItem"/>
  /// served for that row. The rest of the press is the drag's: it neither changes the selection nor
  /// counts toward a double-click, and a handler that calls <see cref="Control.DoDragDrop(object, DragDropEffects)"/> hands the
  /// remaining pointer stream to the drag session.
  /// </summary>
  public event EventHandler<ItemDragEventArgs>? ItemDrag;

  /// <summary>
  /// Replaces the rows from a model sequence (one-way binding convenience, the
  /// <see cref="ListControl.DataSource"/> parity for this control). Because a row here is a structured
  /// <see cref="ListViewItem"/> rather than a single display string, the mapping is a
  /// reflection-free item factory instead of a display selector. Each produced item whose
  /// <see cref="ListViewItem.Tag"/> the factory left <see langword="null"/> gets its source model
  /// stored there, so the selection maps back to the model. A <see langword="null"/> sequence
  /// just clears.
  /// </summary>
  /// <typeparam name="T">The model type.</typeparam>
  /// <param name="items">The models to show, or <see langword="null"/> to clear.</param>
  /// <param name="itemFactory">Builds the row for one model.</param>
  public void SetDataSource<T>(IEnumerable<T>? items, Func<T, ListViewItem> itemFactory) {
    ArgumentNullException.ThrowIfNull(itemFactory);

    this.Items.Clear();
    if (items is null)
      return;

    foreach (var model in items) {
      var item = itemFactory(model);
      item.Tag ??= model;
      this.Items.Add(item);
    }
  }

  /// <inheritdoc/>
  protected override bool Focusable => true;

  /// <summary>A running label edit claims Enter (commit) and Escape (cancel) ahead of the form;
  /// outside an edit, Enter is claimed for item activation while an item holds the caret.</summary>
  protected override bool IsInputKey(Keys keyData)
      => this.IsEditing
          ? keyData is Keys.Enter or Keys.Escape
          : keyData == Keys.Enter && _focusedIndex >= 0;

  /// <summary>The pixel height reserved for the header row (0 unless Details with headers shown).</summary>
  protected int HeaderHeight => this.View == ListViewView.Details && this.ShowColumnHeaders ? this.ItemHeight : 0;

  /// <summary>The number of fully visible rows (of cells, in the icon views) in the item area.</summary>
  protected int VisibleRowCount => Math.Max(1, (this.Height - this.HeaderHeight) / this.CellSize.Height);

  // --- Vertical scroll bar (overlay on the right; visible only when the content overflows) ---------

  private const int _ScrollBarWidth = 14;
  private bool _draggingScroll;
  private int _scrollDragOffset;

  /// <summary>The live rubber-band gesture, allocated only while one is in flight.</summary>
  private MarqueeDrag? _marquee;

  /// <summary>Whether the content is taller than the item area, so the scroll bar is drawn.</summary>
  private bool ScrollBarVisible => this.Scrollable && this.FlatRowCount > this.VisibleRowCount;

  private Rectangle ScrollTrack => new(this.Width - _ScrollBarWidth, this.HeaderHeight, _ScrollBarWidth, Math.Max(0, this.Height - this.HeaderHeight));

  private Rectangle ScrollThumb {
    get {
      var track = this.ScrollTrack;
      var total = this.FlatRowCount;
      var visible = this.VisibleRowCount;
      if (total <= visible || track.Height <= 0)
        return Rectangle.Empty;

      var thumbHeight = Math.Max(20, track.Height * visible / total);
      var maxTop = total - visible;
      var travel = track.Height - thumbHeight;
      var y = track.Y + (maxTop <= 0 ? 0 : travel * Math.Clamp(_topIndex, 0, maxTop) / maxTop);
      return new Rectangle(track.X, y, track.Width, thumbHeight);
    }
  }

  /// <summary>Whether the current view lays cells out in a left-to-right grid.</summary>
  private bool IsGridView => this.View is ListViewView.LargeIcon or ListViewView.SmallIcon or ListViewView.Tile;

  /// <summary>Whether items are rendered under group headers right now. The List view never
  /// groups, matching <c>System.Windows.Forms.ListView</c>.</summary>
  private bool GroupingActive => !this.VirtualMode && this.ShowGroups && this.Groups.Count > 0 && this.View != ListViewView.List;

  /// <summary>The icon size of the large-icon views: the large image list's size, or 32×32.</summary>
  private Size LargeIconSize => this.LargeImageList?.ImageSize ?? new Size(32, 32);

  /// <summary>The icon size of the small-icon views: the small image list's size, or 16×16.</summary>
  private Size SmallIconSize => this.SmallImageList?.ImageSize ?? new Size(16, 16);

  /// <summary>
  /// The pixel size of one item cell in the current view. Details and List cells span the full
  /// width at <see cref="ItemHeight"/>; the icon views derive their cell from the icon size plus
  /// the label: LargeIcon centers the icon above one text line, SmallIcon and Tile put a fixed
  /// label block beside the icon (Tile two lines tall).
  /// </summary>
  private Size CellSize {
    get {
      switch (this.View) {
        case ListViewView.LargeIcon: {
            var icon = this.LargeIconSize;
            return new(Math.Max(icon.Width + (2 * _LargeIconCellPad), _MinLargeIconCellWidth), icon.Height + _LargeIconLabelGap + this.LargeIconLabelHeight);
          }

        case ListViewView.SmallIcon: {
            var icon = this.SmallIconSize;
            return new(icon.Width + _IconGap + _SmallIconLabelWidth + (2 * _CellPad), this.ItemHeight);
          }

        case ListViewView.Tile when _options?.TileSize is { IsEmpty: false } tile:
          return new(Math.Max(1, tile.Width), Math.Max(1, tile.Height));

        case ListViewView.Tile: {
            var icon = this.LargeIconSize;
            return new(icon.Width + _IconGap + _TileLabelWidth + (2 * _CellPad), Math.Max(icon.Height + 4, 2 * this.ItemHeight));
          }

        default:
          return new(this.Width, this.ItemHeight);
      }
    }
  }

  /// <summary>The number of cells per row: 1 outside the grid views.</summary>
  private int ItemsPerRow => this.IsGridView ? this.ArrangedPerRow(Math.Max(1, this.Width / this.CellSize.Width)) : 1;

  /// <summary>The check-glyph indent of the inline (non-overlay) views, 0 while checks are off.</summary>
  private int CheckIndent => this.HasStateSlot ? this.StateSlotSize.Width + _CheckGap : 0;

  /// <summary>Raises <see cref="SelectedIndexChanged"/>.</summary>
  protected virtual void OnSelectedIndexChanged(EventArgs e) {
    this.NotifyAccessibleFocusedItem();
    this.SelectedIndexChanged?.Invoke(this, e);
  }

  /// <summary>Raises <see cref="ColumnClick"/>.</summary>
  protected virtual void OnColumnClick(ColumnClickEventArgs e) => this.ColumnClick?.Invoke(this, e);

  /// <summary>Raises <see cref="ItemCheck"/>.</summary>
  protected virtual void OnItemCheck(ItemCheckEventArgs e) => this.ItemCheck?.Invoke(this, e);

  /// <summary>Raises <see cref="ItemChecked"/>.</summary>
  protected virtual void OnItemChecked(ItemCheckedEventArgs e) => this.ItemChecked?.Invoke(this, e);

  /// <summary>Raises <see cref="ItemActivate"/>.</summary>
  protected virtual void OnItemActivate(EventArgs e) => this.ItemActivate?.Invoke(this, e);

  /// <summary>Raises <see cref="BeforeLabelEdit"/>.</summary>
  protected virtual void OnBeforeLabelEdit(LabelEditEventArgs e) => this.BeforeLabelEdit?.Invoke(this, e);

  /// <summary>Raises <see cref="AfterLabelEdit"/>.</summary>
  protected virtual void OnAfterLabelEdit(LabelEditEventArgs e) => this.AfterLabelEdit?.Invoke(this, e);

  /// <summary>Raises <see cref="ItemDrag"/>.</summary>
  protected virtual void OnItemDrag(ItemDragEventArgs e) => this.ItemDrag?.Invoke(this, e);

  // --- Flattened presentation ------------------------------------------------------------------
  //
  // Every view paints "flat rows": group header rows interleaved with runs of items (one item per
  // row in Details/List, up to ItemsPerRow in the grid views). While no grouping is active the
  // rows are pure arithmetic over the item indices — nothing is materialized, so huge ungrouped
  // lists cost nothing. With grouping, the display order and rows are flattened lazily into lists
  // (the TreeRowList idea, localized): structural changes only mark them dirty and the next access
  // rebuilds, never the paint loop itself.

  /// <summary>One visual row: a group header (<see cref="Count"/> &lt; 0) or a run of display positions.</summary>
  private readonly struct FlatRow(int groupIndex, int start, int count) {
    /// <summary>The header's index into <see cref="Groups"/>, or -1 for the default section.</summary>
    public readonly int GroupIndex = groupIndex;

    /// <summary>The first display position of an item row.</summary>
    public readonly int Start = start;

    /// <summary>The number of items in the row, or -1 for a header row.</summary>
    public readonly int Count = count;
  }

  /// <summary>Rebuilds the display order and flat rows when grouping is active and stale.</summary>
  private void EnsureFlat() {
    if (!_flatDirty)
      return;

    _flatDirty = false;
    var columnMajor = this.ColumnMajor;
    if (!this.GroupingActive && !columnMajor) {
      _displayItems = null;
      _flatRows = null;
      this.ClampScroll();
      return;
    }

    var display = _displayItems ??= [];
    var rows = _flatRows ??= [];
    display.Clear();
    rows.Clear();
    if (columnMajor) {
      this.BuildColumnMajor(display, rows);
      this.ClampScroll();
      return;
    }

    var groupCount = this.Groups.Count;
    var buckets = new List<int>?[groupCount + 1];
    for (var i = 0; i < this.Items.Count; ++i) {
      var slot = this.IndexOfGroup(this.Items[i].Group);
      if (slot < 0)
        slot = groupCount;

      (buckets[slot] ??= []).Add(i);
    }

    var itemsPerRow = this.ItemsPerRow;
    for (var slot = 0; slot <= groupCount; ++slot) {
      var bucket = buckets[slot];
      if (bucket is null || bucket.Count == 0)
        continue;

      this.AddGroupRows(display, rows, slot == groupCount ? -1 : slot, bucket, itemsPerRow);
    }

    this.ClampScroll();
  }

  /// <summary>The index of the group in <see cref="Groups"/>, or -1 (ungrouped/unlisted).</summary>
  private int IndexOfGroup(ListViewGroup? group) {
    if (group is null)
      return -1;

    for (var i = 0; i < this.Groups.Count; ++i)
      if (ReferenceEquals(this.Groups[i], group))
        return i;

    return -1;
  }

  /// <summary>The number of flat rows the current presentation occupies.</summary>
  private int FlatRowCount {
    get {
      this.EnsureFlat();
      if (_flatRows is { } rows)
        return rows.Count;

      var itemsPerRow = this.ItemsPerRow;
      return (this.RowSourceCount + itemsPerRow - 1) / itemsPerRow;
    }
  }

  /// <summary>The flat row at the given index.</summary>
  private FlatRow GetFlatRow(int rowIndex) {
    if (_flatRows is { } rows)
      return rows[rowIndex];

    var itemsPerRow = this.ItemsPerRow;
    var start = rowIndex * itemsPerRow;

    // Clamped at zero: a negative Count is the group-header sentinel, and the unknown-size virtual mode
    // can shrink RowSourceCount underneath a row the paint loop already scheduled.
    return new(-1, start, Math.Max(0, Math.Min(itemsPerRow, this.RowSourceCount - start)));
  }

  /// <summary>The pixel height of a flat row: headers at <see cref="ItemHeight"/>, item rows at the cell height.</summary>
  private int RowHeightOf(in FlatRow row) => row.Count < 0 ? this.ItemHeight : this.CellSize.Height;

  /// <summary>The model item index at the given display position.</summary>
  private int DisplayItem(int position) => _displayItems is { } display ? display[position] : position;

  /// <summary>The display position of the given model item index.</summary>
  private int DisplayPosOf(int itemIndex) {
    this.EnsureFlat();
    return _displayItems is { } display ? display.IndexOf(itemIndex) : itemIndex;
  }

  /// <summary>The flat row containing the given display position, or -1.</summary>
  private int RowOfDisplayPos(int position) {
    this.EnsureFlat();
    if (position < 0)
      return -1;

    if (_flatRows is not { } rows)
      return position / this.ItemsPerRow;

    for (var i = 0; i < rows.Count; ++i) {
      var row = rows[i];
      if (row.Count > 0 && position >= row.Start && position < row.Start + row.Count)
        return i;
    }

    return -1;
  }

  /// <summary>
  /// The cell rectangle of the item at the given index, in client coordinates for the current
  /// scroll position (possibly outside the visible area). Details and List cells span the full
  /// control width.
  /// </summary>
  public Rectangle GetItemBounds(int index) {
    ArgumentOutOfRangeException.ThrowIfNegative(index);
    ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, this.RowSourceCount);

    var position = this.DisplayPosOf(index);
    var row = this.RowOfDisplayPos(position);
    if (row < 0)
      return Rectangle.Empty; // in a collapsed group

    var y = this.HeaderHeight;
    if (row >= _topIndex)
      for (var r = _topIndex; r < row; ++r)
        y += this.RowHeightOf(this.GetFlatRow(r));
    else
      for (var r = row; r < _topIndex; ++r)
        y -= this.RowHeightOf(this.GetFlatRow(r));

    var flatRow = this.GetFlatRow(row);
    var cell = this.CellSize;
    return new((position - flatRow.Start) * cell.Width, y, cell.Width, this.RowHeightOf(flatRow));
  }

  /// <summary>Scrolls so the given item index is visible.</summary>
  public void EnsureVisible(int index) {
    if (index < 0 || index >= this.RowSourceCount)
      return;

    var row = this.RowOfDisplayPos(this.DisplayPosOf(index));
    if (row < 0)
      return;

    if (row < _topIndex)
      _topIndex = row;
    else if (row >= _topIndex + this.VisibleRowCount)
      _topIndex = row - this.VisibleRowCount + 1;

    this.ClampScroll();
  }

  private void ClampScroll() {
    var maxTop = this.Scrollable ? Math.Max(0, this.FlatRowCount - this.VisibleRowCount) : 0;
    _topIndex = Math.Clamp(_topIndex, 0, maxTop);
  }

  /// <inheritdoc/>
  private protected override void OnBoundsChanged() => _flatDirty = true;

  /// <inheritdoc/>
  private protected override void OnUnrealized() {
    base.OnUnrealized();
    this.AbandonEdit();

    // A band in flight owns an auto-scroll timer, whose source is the backend that just went away; so do
    // the hover timer and the item tip.
    _marquee?.Dispose();
    _marquee = null;
    this.DisposeHover();
  }

  /// <summary>Drops a pending label edit without committing or raising events — the edited item
  /// vanished (or the control unrealized), so there is nothing left to commit to.</summary>
  private void AbandonEdit() {
    _editIndex = -1;
    if (_labelEditor is { } editor)
      editor.Visible = false;
  }

  /// <inheritdoc/>
  /// <remarks>With <see cref="ControlBehavior.WindowsForms"/> tells of the items that were checked and selected before.</remarks>
  protected override void OnCreateControl() {
    if (Application.FollowsWindowsForms)
      this.TellOfState();

    base.OnCreateControl();
  }

  private void TellOfState() {
    if (!this.VirtualMode)
      for (var i = 0; i < this.Items.Count; ++i)
        if (this.Items[i] is { Checked: true } item) {
          item.SetCheckedCore(false);
          this.RequestItemCheckAt(i, item, true);
        }

    if (_selectedIndices.Count > 0) {
      if (this.HasSelectionListeners)
        this.NotifyRuns([.. _selectedIndices], true);
      this.OnSelectedIndexChanged(EventArgs.Empty);
    }
  }

  // --- Collection bookkeeping ------------------------------------------------------------------

  private void OnItemsChanged(object? sender, ListChangedEventArgs e) {
    this.ResetAccessibleItems();
    var count = this.Items.Count;
    var changed = false;
    var cleared = false;
    ListViewItem? deselected = null;
    switch (e.ChangeType) {
      case ListChangeType.Added: {
          var item = this.Items[e.Index];
          item.Owner = this;
          _attachedItems.Insert(e.Index, item);

          var pos = _selectedIndices.BinarySearch(e.Index);
          for (var i = pos >= 0 ? pos : ~pos; i < _selectedIndices.Count; ++i)
            ++_selectedIndices[i];

          if (_focusedIndex >= e.Index)
            ++_focusedIndex;
          if (_anchorIndex >= e.Index)
            ++_anchorIndex;
          if (_editIndex >= e.Index)
            ++_editIndex;

          // An item that comes selected stays it, as in Windows Forms.
          if (item.Selected) {
            item.SetSelectedCore(false);
            changed = this.MultiSelect ? this.AddToSelectionCore(e.Index) : this.SelectOnlyCore(e.Index);
          }

          break;
        }

      case ListChangeType.Removed: {
          var removed = _attachedItems[e.Index];
          removed.Owner = null;
          removed.SetSelectedCore(false);
          _attachedItems.RemoveAt(e.Index);

          var pos = _selectedIndices.BinarySearch(e.Index);
          var wasSelected = pos >= 0;
          if (wasSelected) {
            _selectedIndices.RemoveAt(pos);
            changed = true;
            deselected = removed;
          }

          for (var i = wasSelected ? pos : ~pos; i < _selectedIndices.Count; ++i)
            --_selectedIndices[i];

          if (_focusedIndex > e.Index)
            --_focusedIndex;
          else if (_focusedIndex >= count)
            _focusedIndex = count - 1;

          if (_anchorIndex > e.Index)
            --_anchorIndex;
          else if (_anchorIndex >= count)
            _anchorIndex = count - 1;

          if (_editIndex == e.Index)
            this.AbandonEdit();
          else if (_editIndex > e.Index)
            --_editIndex;
          break;
        }

      case ListChangeType.Replaced: {
          var old = _attachedItems[e.Index];
          old.Owner = null;
          old.SetSelectedCore(false);

          var item = this.Items[e.Index];
          item.Owner = this;
          item.SetSelectedCore(false);
          _attachedItems[e.Index] = item;

          var pos = _selectedIndices.BinarySearch(e.Index);
          if (pos >= 0) {
            _selectedIndices.RemoveAt(pos);
            changed = true;
            deselected = old;
          }

          break;
        }

      case ListChangeType.Reset: {
          // Covers Clear and the in-place Sort alike: re-attach whatever the list now holds
          // and rebuild the selection from the per-item flags, which survive a reorder.
          var oldCount = _selectedIndices.Count;
          for (var i = 0; i < _attachedItems.Count; ++i)
            _attachedItems[i].Owner = null;

          _attachedItems.Clear();
          _selectedIndices.Clear();
          for (var i = 0; i < count; ++i) {
            var item = this.Items[i];
            item.Owner = this;
            _attachedItems.Add(item);
            if (item.Selected)
              _selectedIndices.Add(i);
          }

          cleared = count == 0 && oldCount > 0; // told to the bindings only, as in Windows Forms
          changed = count > 0 && _selectedIndices.Count != oldCount;
          if (_focusedIndex >= count)
            _focusedIndex = count - 1;
          if (_anchorIndex >= count)
            _anchorIndex = count - 1;
          if (_editIndex >= count)
            this.AbandonEdit();
          break;
        }
    }

    _flatDirty = true;
    this.Invalidate();
    if (!changed || !this.TellsOfChanges) {
      if (changed || cleared)
        this.TellBindings(nameof(this.SelectedIndex), nameof(this.SelectedItem));
      return;
    }

    if (deselected is not null && _options?.ItemSelectionChanged is not null)
      this.OnItemSelectionChanged(new(deselected, e.Index, false));
    this.OnSelectedIndexChanged(EventArgs.Empty);
  }

  private void OnColumnsChanged(object? sender, ListChangedEventArgs e) {
    this.RebuildColumnOrder();
    this.FitAutoWidths(); // a column added with WinForms' -1 or -2 to a shown list fits at once
    this.Invalidate();
  }

  private void OnGroupsChanged(object? sender, ListChangedEventArgs e) {
    this.AttachGroups();
    _flatDirty = true;
    this.Invalidate();
  }

  /// <summary>Called by an attached item after its <see cref="ListViewItem.Group"/> changed.</summary>
  internal void OnItemGroupChanged() {
    _flatDirty = true;
    this.Invalidate();
  }

  // --- Selection core: mutate the sorted index list, keep the item flags aligned ---------------

  /// <summary>Whether the row at the given index is selected.</summary>
  private bool IsSelected(int index) => _selectedIndices.BinarySearch(index) >= 0;

  /// <summary>Mirrors the selection onto the model item's own flag; a no-op in virtual mode, whose rows
  /// are transient and carry no persistent flag.</summary>
  private void SyncItemSelected(int index, bool value) {
    if (!this.VirtualMode && index >= 0 && index < this.Items.Count)
      this.Items[index].SetSelectedCore(value);
  }

  private bool ClearSelectionCore() {
    if (_selectedIndices.Count == 0)
      return false;

    for (var i = 0; i < _selectedIndices.Count; ++i)
      this.SyncItemSelected(_selectedIndices[i], false);

    var previous = this.HasSelectionListeners ? _selectedIndices.ToArray() : null;
    _selectedIndices.Clear();
    if (previous is not null)
      this.NotifyRuns(previous, false);

    return true;
  }

  private bool SelectOnlyCore(int index) {
    if (_selectedIndices.Count == 1 && _selectedIndices[0] == index)
      return false;

    this.ClearSelectionCore();
    _selectedIndices.Add(index);
    this.SyncItemSelected(index, true);
    this.NotifyItemSelection(index, true);
    return true;
  }

  private bool ToggleCore(int index) {
    var pos = _selectedIndices.BinarySearch(index);
    if (pos >= 0) {
      _selectedIndices.RemoveAt(pos);
      this.SyncItemSelected(index, false);
    } else {
      _selectedIndices.Insert(~pos, index);
      this.SyncItemSelected(index, true);
    }

    this.NotifyItemSelection(index, pos < 0);
    return true;
  }

  /// <summary>Adds one index to the sorted selection, reporting whether it was not already there.</summary>
  private bool AddToSelectionCore(int index) {
    var position = _selectedIndices.BinarySearch(index);
    if (position >= 0)
      return false;

    _selectedIndices.Insert(~position, index);
    this.SyncItemSelected(index, true);
    this.NotifyItemSelection(index, true);
    return true;
  }

  private bool SelectRangeCore(int from, int to) {
    var low = Math.Min(from, to);
    var high = Math.Max(from, to);
    if (_selectedIndices.Count == high - low + 1 && _selectedIndices[0] == low && _selectedIndices[^1] == high)
      return false; // sorted and contiguous, so endpoints + count identify the range

    this.ClearSelectionCore();
    for (var i = low; i <= high; ++i) {
      _selectedIndices.Add(i);
      this.SyncItemSelected(i, true);
    }

    if (this.HasSelectionListeners)
      this.NotifyRangeSelection(low, high, true);

    return true;
  }

  /// <summary>Ends a gesture: one repaint and at most one <see cref="SelectedIndexChanged"/>, told when the control is shown where <see cref="Control.TellsOfChanges"/> says so.</summary>
  private void FinishSelectionGesture(bool changed) {
    if (!changed)
      return;

    this.Invalidate();
    if (this.TellsOfChanges)
      this.OnSelectedIndexChanged(EventArgs.Empty);
    else
      this.TellBindings(nameof(this.SelectedIndex), nameof(this.SelectedItem));
  }

  /// <summary>Applies an attached item's <see cref="ListViewItem.Selected"/> write to the selection.</summary>
  internal void SetItemSelected(ListViewItem item, bool value) {
    var index = this.Items.IndexOf(item);
    if (index < 0) {
      item.SetSelectedCore(value);
      return;
    }

    this.SetIndexSelected(index, value);
  }

  // --- Checkboxes ------------------------------------------------------------------------------

  /// <summary>Runs an attached item's <see cref="ListViewItem.Checked"/> write through the vetoable
  /// <see cref="ItemCheck"/>/<see cref="ItemChecked"/> pipeline.</summary>
  internal void RequestItemCheck(ListViewItem item, bool value)
      => this.RequestItemCheckAt(this.Items.IndexOf(item), item, value);

  private void RequestItemCheckAt(int index, ListViewItem item, bool value) {
    var current = item.Checked;
    if (current == value)
      return;

    if (!this.TellsOfChanges) {
      item.SetCheckedCore(value); // OnCreateControl tells of it
      return;
    }

    var args = new ItemCheckEventArgs(index, ItemCheckEventArgs.Of(value), ItemCheckEventArgs.Of(current));
    this.OnItemCheck(args);
    var result = args.NewValue == CheckState.Checked; // an item is checked or not; Indeterminate leaves it unchecked
    if (result == current)
      return;

    item.SetCheckedCore(result);
    this.Invalidate();
    this.OnItemChecked(new(item));
  }

  /// <summary>Flips the check state of every selected item (or of the caret item with no selection).</summary>
  private void ToggleSelectionChecks() {
    if (this.VirtualMode)
      return; // transient virtual rows carry no persistent check state

    if (_selectedIndices.Count == 0) {
      if (_focusedIndex >= 0 && _focusedIndex < this.Items.Count)
        this.RequestItemCheckAt(_focusedIndex, this.Items[_focusedIndex], !this.Items[_focusedIndex].Checked);

      return;
    }

    for (var i = 0; i < _selectedIndices.Count; ++i) {
      var index = _selectedIndices[i];
      this.RequestItemCheckAt(index, this.Items[index], !this.Items[index].Checked);
    }
  }

  // --- Sorting ---------------------------------------------------------------------------------

  /// <summary>
  /// Sorts <see cref="Items"/> in place — stably — by <see cref="ItemSorter"/> when set, else by
  /// the active column's text in the <see cref="Sorting"/> direction; a no-op while neither is
  /// active. Selected items stay selected and the caret follows its item. See the class remarks
  /// for why this mutates the collection where <see cref="DataGridView"/> sorts by indirection.
  /// </summary>
  public void Sort() {
    var comparison = this.ItemSorter;
    if (comparison is null) {
      if (this.Sorting == SortOrder.None)
        return;

      var column = Math.Max(0, _sortColumn);
      var descending = this.Sorting == SortOrder.Descending;
      comparison = (a, b) => {
        var result = string.CompareOrdinal(GetColumnText(a, column), GetColumnText(b, column));
        return descending ? -result : result;
      };
    }

    if (this.Items.Count > 1) {
      var focusedItem = _focusedIndex >= 0 && _focusedIndex < this.Items.Count ? this.Items[_focusedIndex] : null;
      var anchorItem = _anchorIndex >= 0 && _anchorIndex < this.Items.Count ? this.Items[_anchorIndex] : null;

      this.Items.Sort(comparison); // one Reset; the handler re-derives the selection from the item flags

      if (focusedItem is not null)
        _focusedIndex = this.Items.IndexOf(focusedItem);
      if (anchorItem is not null)
        _anchorIndex = this.Items.IndexOf(anchorItem);
    }

    this.Invalidate();
  }

  /// <summary>The text the given column shows for an item: the label, or the mapped sub-item.</summary>
  private static string GetColumnText(ListViewItem item, int column)
      => column <= 0 ? item.Text : column - 1 < item.SubItems.Count ? item.SubItems[column - 1] : string.Empty;

  /// <summary>Handles a click on a Details header: <see cref="ColumnClick"/>, then the automatic sort
  /// when one is active (repeat clicks on the sorted column flip the direction). A
  /// <see cref="ColumnHeaderStyle.Nonclickable"/> header ignores clicks.</summary>
  private void HandleHeaderClick(int columnIndex) {
    if (this.HeaderStyle != ColumnHeaderStyle.Clickable || columnIndex < 0 || columnIndex >= this.Columns.Count)
      return;

    this.OnColumnClick(new(columnIndex));

    var hasSorter = this.ItemSorter is not null;
    if (!hasSorter && this.Sorting == SortOrder.None)
      return;

    if (!hasSorter && columnIndex == _sortColumn) {
      this.Sorting = this.Sorting == SortOrder.Ascending ? SortOrder.Descending : SortOrder.Ascending;
      return;
    }

    _sortColumn = columnIndex;
    this.Sort();
  }

  // --- Label editing ---------------------------------------------------------------------------

  /// <summary>
  /// Starts editing the given item's label: a hosted native text box appears over the label,
  /// pre-filled and fully selected. <see cref="BeforeLabelEdit"/> runs first and may veto the
  /// edit. See the class remarks for the commit points.
  /// </summary>
  /// <exception cref="InvalidOperationException"><see cref="LabelEdit"/> is disabled.</exception>
  /// <exception cref="ArgumentOutOfRangeException">The index is out of range.</exception>
  public void BeginEdit(int index) {
    if (!this.LabelEdit)
      throw new InvalidOperationException("LabelEdit must be enabled to edit item labels.");

    if (this.VirtualMode)
      throw new InvalidOperationException("Label editing is unavailable in virtual mode.");

    ArgumentOutOfRangeException.ThrowIfNegative(index);
    ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, this.Items.Count);

    this.EndEdit(cancel: false);

    var pending = new LabelEditEventArgs(index, this.Items[index].Text);
    this.OnBeforeLabelEdit(pending);
    if (pending.CancelEdit)
      return;

    this.EnsureVisible(index);

    var editor = _labelEditor;
    if (editor is null) {
      _labelEditor = editor = new() { Visible = false, TabStop = false };
      this.Controls.Add(editor);
    }

    _editIndex = index;
    var text = this.Items[index].Text;
    editor.Bounds = this.GetLabelBounds(index);
    editor.Text = text;
    editor.SelectionStart = 0;
    editor.SelectionLength = text.Length;
    editor.Visible = true;
    this.Invalidate();
  }

  /// <summary>
  /// Ends a pending label edit, committing the editor's text (or discarding it when
  /// <paramref name="cancel"/> is set), and raises <see cref="AfterLabelEdit"/> — whose handler
  /// may still veto the commit. A no-op while no edit is in progress.
  /// </summary>
  /// <param name="cancel">Whether to discard the entered text.</param>
  public void EndEdit(bool cancel) {
    var index = _editIndex;
    if (index < 0)
      return;

    _editIndex = -1;
    var editor = _labelEditor!;
    var text = editor.Text;
    editor.Visible = false;

    var args = new LabelEditEventArgs(index, cancel ? null : text);
    this.OnAfterLabelEdit(args);
    if (!cancel && !args.CancelEdit && index < this.Items.Count)
      this.Items[index].Text = text;

    this.Invalidate();
  }

  /// <summary>The rectangle the label (and its hosted editor) occupies inside the item's cell.</summary>
  private Rectangle GetLabelBounds(int index) {
    var cell = this.GetItemBounds(index);
    switch (this.View) {
      case ListViewView.LargeIcon: {
          var icon = this.LargeIconSize;
          return new(cell.X + _CellPad, cell.Y + icon.Height + _LargeIconLabelGap, cell.Width - (2 * _CellPad), this.ItemHeight);
        }

      case ListViewView.Tile: {
          var left = cell.X + _CellPad + this.LargeIconSize.Width + _IconGap;
          return new(left, cell.Y, Math.Max(0, cell.Right - left - _CellPad), cell.Height / 2);
        }

      default: {
          var item = this.GetRowItem(index);
          var left = cell.X + _CellPad + this.CheckIndent;
          if (this.GetIcon(item) is not null)
            left += (this.View == ListViewView.SmallIcon ? this.SmallIconSize.Width : cell.Height - 4) + _IconGap;

          var right = cell.Right;
          if (this.View == ListViewView.Details && this.Columns.Count > 0) {
            var columnLeft = this.ColumnLeft(0);
            left += columnLeft;
            right = cell.X + columnLeft + this.Columns[0].Width;
          }

          return new(left, cell.Y, Math.Max(0, right - left - _CellPad), cell.Height);
        }
    }
  }

  /// <summary>
  /// Paints an item's icon into <paramref name="box"/> through the shared icon path and says whether it
  /// had one. An image-list entry is drawn by <see cref="ImageList.Draw(IGraphics, int, int, int, int, int)"/>: the variant or rescaled copy
  /// at the box's device size, under the list's <see cref="ImageList.Scaling"/>, tinted for
  /// <paramref name="state"/> when it is a template. An explicit <see cref="ListViewItem.Image"/> has no
  /// pixels to rescale and is placed like every other directly set icon (whole-factor enlargement,
  /// smooth reduction).
  /// </summary>
  private bool PaintIcon(IGraphics g, ListViewItem item, Rectangle box, ImageDrawState state) {
    if (item.Image is { } image) {
      if (this.CurrentFrameOf(image) is not { } frame)
        return false;

      IconPlacement.Draw(g, frame, box);
      return true;
    }

    var (list, index) = this.IconEntry(item);
    if (list is null || this.Backend is not { } backend)
      return false;

    list.Draw(g, backend, this.Theme, index, box, this.Enabled ? state : ImageDrawState.Disabled);
    return true;
  }

  /// <summary>The image list and entry an item's icon resolves to, or a <see langword="null"/> list when it has none.</summary>
  private (ImageList? List, int Index) IconEntry(ListViewItem item) {
    var list = this.View is ListViewView.LargeIcon or ListViewView.Tile ? this.LargeImageList : this.SmallImageList;
    if (list is null)
      return (null, -1);

    var index = ImageList.ResolveIndex(list, item.ImageIndex, item.ImageKey);
    return index < 0 || index >= list.Count ? (null, -1) : (list, index);
  }

  /// <summary>The icon an item shows, if any: its explicit image, or its entry in the view's image list.</summary>
  private IImage? GetIcon(ListViewItem item) {
    // Resolve through CurrentFrameOf: an explicitly assigned image may be an AnimatedImage — what
    // the decoders return, and what a caller builds for a thumbnail — which describes pixels
    // rather than being a bitmap the backend can blit. Handed over raw it paints nothing.
    if (item.Image is { } image)
      return this.CurrentFrameOf(image);

    var (list, index) = this.IconEntry(item);
    return list is null || this.Backend is not { } backend ? null : list.GetImage(index, backend);
  }

  // --- Input -----------------------------------------------------------------------------------

  /// <summary>Finds the item cell at the given client coordinates by walking the visible flat rows.</summary>
  private int HitTest(int x, int y, out Rectangle cellBounds) {
    cellBounds = default;
    if (x < 0 || x >= this.Width)
      return -1;

    var yAccum = this.HeaderHeight;
    if (y < yAccum)
      return -1;

    var rowCount = this.FlatRowCount;
    var height = this.Height;
    var cell = this.CellSize;
    var grid = this.IsGridView;
    for (var r = _topIndex; r < rowCount && yAccum < height; ++r) {
      var row = this.GetFlatRow(r);
      var rowHeight = this.RowHeightOf(row);
      if (y < yAccum + rowHeight) {
        if (row.Count < 0)
          return -1; // group header row

        var column = grid ? x / cell.Width : 0;
        if (column >= row.Count)
          return -1;

        cellBounds = new(column * cell.Width, yAccum, cell.Width, rowHeight);
        return this.DisplayItem(row.Start + column);
      }

      yAccum += rowHeight;
    }

    return -1;
  }

  /// <summary>
  /// The item at the given client coordinates, or <see langword="null"/> over the header, a group
  /// header, the scroll bar or empty space. The whole cell counts — in Details the full row width, in
  /// the icon views the full grid cell, not just the icon and label. In <see cref="VirtualMode"/> the
  /// item is fetched through <see cref="RetrieveVirtualItem"/>, as Windows Forms does.
  /// </summary>
  public ListViewItem? GetItemAt(int x, int y) {
    if (this.ScrollBarVisible && x >= this.Width - _ScrollBarWidth)
      return null;

    var index = this.HitTest(x, y, out _);
    return index >= 0 && this.TryGetRowItem(index, out var item) ? item : null;
  }

  /// <summary>Whether the given point hits the check glyph of the cell (overlay corner in the
  /// LargeIcon/Tile views, inline leading glyph elsewhere).</summary>
  private bool IsInCheckGlyph(int x, int y, Rectangle cellBounds) {
    if (this.View is ListViewView.LargeIcon or ListViewView.Tile)
      return x >= cellBounds.X + _CellPad && x < cellBounds.X + _CellPad + this.StateSlotSize.Width
          && y >= cellBounds.Y + _CellPad && y < cellBounds.Y + _CellPad + this.StateSlotSize.Height;

    var left = cellBounds.X + _CellPad + (this.View == ListViewView.Details && this.Columns.Count > 0 ? this.ColumnLeft(0) : 0);
    return x >= left && x < left + this.StateSlotSize.Width;
  }

  /// <inheritdoc/>
  protected override void OnMouseDown(MouseEventArgs e) {
    this.Focus();
    if (e.Button != MouseButtons.Left)
      return;

    this.DisarmItemDrag();

    this.EndEdit(cancel: false); // a click anywhere is a commit point for a pending label edit

    if (this.ScrollBarVisible && e.X >= this.Width - _ScrollBarWidth && e.Y >= this.HeaderHeight) {
      this.BeginScrollDrag(e.Y);
      return;
    }

    if (this.View == ListViewView.Details && this.ShowColumnHeaders && e.Y < this.HeaderHeight) {
      this.HeaderMouseDown(e);
      return;
    }

    var index = this.HitTest(e.X, e.Y, out var cellBounds);
    if (index < 0) {
      _lastClickIndex = -1;
      if (this.HandleGroupHeaderPress(e.X, e.Y))
        return;

      // Empty space is where a rubber band starts, exactly as it does in a file manager: a press
      // on an item means "drag the item", so only the gaps are free to sweep.
      this.BeginMarquee(e);
      return;
    }

    if (this.CheckBoxes && !this.VirtualMode && this.IsInCheckGlyph(e.X, e.Y, cellBounds)) {
      _lastClickIndex = -1;
      this.RequestItemCheckAt(index, this.Items[index], !this.Items[index].Checked);
      return;
    }

    _focusedIndex = index;
    _pressIndex = index;
    _pressX = e.X;
    _pressY = e.Y;
    if (this.MultiSelect && e.Shift) {
      if (_anchorIndex < 0)
        _anchorIndex = index;

      this.FinishSelectionGesture(this.SelectRangeCore(_anchorIndex, index));
      return;
    }

    _anchorIndex = index;
    var wasSoleSelection = _selectedIndices.Count == 1 && _selectedIndices[0] == index;
    var toggle = this.MultiSelect && e.Control;
    if (this.IsSelected(index) && (toggle || _selectedIndices.Count > 1))
      _deferredClick = toggle ? DeferredClick.Toggle : DeferredClick.SelectOnly;
    else
      this.FinishSelectionGesture(toggle ? this.ToggleCore(index) : this.SelectOnlyCore(index));

    if (this.Activation != ItemActivation.Standard) {
      // A one- or two-click activation decides on this press alone; a double-click is two such presses.
      _lastClickIndex = -1;
      if (this.ActivatesOnPress(wasSoleSelection, e))
        this.OnItemActivate(EventArgs.Empty);

      return;
    }

    var now = Environment.TickCount64;
    if (index == _lastClickIndex && now - _lastClickTicks <= _DoubleClickMs) {
      _lastClickIndex = -1;
      this.OnItemActivate(EventArgs.Empty);
      return;
    }

    _lastClickIndex = index;
    _lastClickTicks = now;
  }

  // Starts a thumb drag, or pages toward a click on the track above/below the thumb.
  private void BeginScrollDrag(int y) {
    var thumb = this.ScrollThumb;
    if (thumb.IsEmpty)
      return;

    if (y < thumb.Y)
      _topIndex -= this.VisibleRowCount;
    else if (y >= thumb.Bottom)
      _topIndex += this.VisibleRowCount;
    else {
      _draggingScroll = true;
      _scrollDragOffset = y - thumb.Y;
    }

    this.ClampScroll();
    this.Invalidate();
  }

  private void ScrollDragTo(int y) {
    var track = this.ScrollTrack;
    var total = this.FlatRowCount;
    var visible = this.VisibleRowCount;
    var maxTop = total - visible;
    if (maxTop <= 0)
      return;

    var thumbHeight = Math.Max(20, track.Height * visible / total);
    var travel = track.Height - thumbHeight;
    _topIndex = travel <= 0 ? 0 : (y - _scrollDragOffset - track.Y) * maxTop / travel;
    this.ClampScroll();
    this.Invalidate();
  }

  /// <inheritdoc/>
  protected override void OnMouseMove(MouseEventArgs e) {
    if (_draggingScroll) {
      this.ScrollDragTo(e.Y);
      return;
    }

    if (this.HeaderMouseMove(e))
      return;

    // The press flag, not the move's button field, is the "button is down" signal — platform
    // motion events don't reliably carry it, so tracking it from the down/up pair is portable.
    if (_pressIndex >= 0) {
      this.TrackItemPress(e);
      return;
    }

    if (_marquee is null)
      this.TrackHover(e);

    this.DragMarquee(e);
  }

  /// <inheritdoc/>
  protected override void OnMouseUp(MouseEventArgs e) {
    _draggingScroll = false;
    if (this.HeaderMouseUp())
      return;

    var index = _pressIndex;
    var deferred = _deferredClick;
    this.DisarmItemDrag();
    if (deferred != DeferredClick.None && index < this.RowSourceCount)
      this.FinishSelectionGesture(deferred == DeferredClick.Toggle ? this.ToggleCore(index) : this.SelectOnlyCore(index));

    this.EndMarquee();
  }

  /// <inheritdoc/>
  protected override void OnMouseLeave(EventArgs e) {
    this.DisarmItemDrag(); // a release outside never reaches us
    this.EndHover();
  }

  // --- Item drag -------------------------------------------------------------------------------

  /// <summary>Raises <see cref="ItemDrag"/> once the armed press travelled <see cref="_DragThreshold"/>
  /// pixels on either axis; the press is spent either way the handler goes.</summary>
  private void TrackItemPress(MouseEventArgs e) {
    if (Math.Abs(e.X - _pressX) < _DragThreshold && Math.Abs(e.Y - _pressY) < _DragThreshold)
      return;

    var index = _pressIndex;
    this.DisarmItemDrag();
    _lastClickIndex = -1; // a drag is not the first half of a double-click
    if (this.TryGetRowItem(index, out var item))
      this.OnItemDrag(new ItemDragEventArgs(MouseButtons.Left, item));
  }

  /// <summary>Forgets the item-press candidate and any selection change it held back.</summary>
  private void DisarmItemDrag() {
    _pressIndex = -1;
    _deferredClick = DeferredClick.None;
  }

  // --- Rubber-band selection -------------------------------------------------------------------

  /// <summary>
  /// Arms a rubber band at the press point, snapshotting the selection <em>before</em> the press
  /// changes it. Nothing is selected or deselected until the pointer passes
  /// <see cref="MarqueeDrag.Threshold"/>, so a plain click on empty space behaves as it always did.
  /// </summary>
  private void BeginMarquee(MouseEventArgs e) {
    if (!this.MultiSelect)
      return;

    var combine = (e.Modifiers & KeyModifiers.Control) != 0
        ? MarqueeCombine.Toggle
        : (e.Modifiers & KeyModifiers.Shift) != 0
            ? MarqueeCombine.Add
            : MarqueeCombine.Replace;

    _marquee?.Dispose();
    _marquee = new(new(e.X, e.Y), combine, [.. _selectedIndices]);
  }

  /// <summary>Grows the band to the pointer and re-derives the selection it implies.</summary>
  private void DragMarquee(MouseEventArgs e) {
    var drag = _marquee;
    if (drag is null)
      return;

    if (!drag.MoveTo(new(e.X, e.Y)))
      return;

    this.ApplyMarquee();
    drag.AutoScroll(this.Backend, this.OnMarqueeScroll, e.Y < this.HeaderHeight || e.Y >= this.Height);
    this.Invalidate();
  }

  /// <summary>Ends the gesture, keeping whatever the band last selected.</summary>
  private void EndMarquee() {
    var drag = _marquee;
    if (drag is null)
      return;

    _marquee = null;
    var swept = drag.Active;
    drag.Dispose();

    if (swept)
      this.Invalidate();
  }

  /// <summary>Scrolls one row while the pointer sits outside the viewport, and re-sweeps the band.</summary>
  private void OnMarqueeScroll(object? sender, EventArgs e) {
    var drag = _marquee;
    if (drag is null)
      return;

    _topIndex += drag.Current.Y < this.HeaderHeight ? -1 : 1;
    this.ClampScroll();
    this.ApplyMarquee();
    this.Invalidate();
  }

  /// <summary>
  /// Replaces the selection with the one the band implies, at most one
  /// <see cref="SelectedIndexChanged"/> per move.
  /// </summary>
  private void ApplyMarquee() {
    var drag = _marquee;
    if (drag is null || !drag.Active)
      return;

    this.CollectBandItems(drag.Band, drag.Covered);
    drag.BuildDesired(static _ => true);
    if (drag.Matches(_selectedIndices))
      return;

    this.ClearSelectionCore();
    foreach (var index in drag.Desired)
      this.AddToSelectionCore(index);

    this.FinishSelectionGesture(true);
  }

  /// <summary>
  /// Collects the items whose cells the band touches, walking the visible flat rows once. Only the
  /// visible ones can be touched — the band lives in client coordinates — so this costs a screenful
  /// rather than the whole list, which is what keeps a band over a virtual list of a million rows
  /// as cheap as one over ten.
  /// </summary>
  private void CollectBandItems(Rectangle band, List<int> into) {
    into.Clear();

    var rowCount = this.FlatRowCount;
    var height = this.Height;
    var cell = this.CellSize;
    var y = this.HeaderHeight;

    for (var r = _topIndex; r < rowCount && y < height; ++r) {
      var row = this.GetFlatRow(r);
      var rowHeight = this.RowHeightOf(row);
      if (row.Count == 0)
        break; // the row source ran out, as in the paint walk

      if (row.Count > 0 && band.Y < y + rowHeight && band.Bottom > y)
        for (var k = 0; k < row.Count; ++k) {
          var left = k * cell.Width;
          if (band.X < left + cell.Width && band.Right > left)
            into.Add(this.DisplayItem(row.Start + k));
        }

      y += rowHeight;
    }
  }

  /// <inheritdoc/>
  protected override void OnMouseWheel(MouseEventArgs e) {
    if (!this.Scrollable || this.FlatRowCount <= this.VisibleRowCount) {
      base.OnMouseWheel(e); // nothing to scroll here: the container's turn
      return;
    }

    _topIndex -= Math.Sign(e.Delta) * 3;
    this.ClampScroll();
    this.Invalidate();
  }

  /// <inheritdoc/>
  protected override void OnKeyDown(KeyEventArgs e) {
    if (_editIndex >= 0) {
      if (e.KeyCode == Keys.Enter) {
        this.EndEdit(cancel: false);
        e.Handled = true;
      } else if (e.KeyCode == Keys.Escape) {
        this.EndEdit(cancel: true);
        e.Handled = true;
      }

      return;
    }

    var count = this.RowSourceCount;
    if (e.KeyCode == Keys.Enter) {
      if (_focusedIndex >= 0 && _focusedIndex < count) {
        this.OnItemActivate(EventArgs.Empty);
        e.Handled = true;
      }

      return;
    }

    if (e.KeyCode == Keys.Space) {
      if (LetterSearch.IsRunning(this))
        return; // part of the text being typed

      if (this.CheckBoxes) {
        this.ToggleSelectionChecks();
        e.Handled = true;
      } else if (this.MultiSelect && _focusedIndex >= 0 && _focusedIndex < count) {
        _anchorIndex = _focusedIndex;
        this.FinishSelectionGesture(this.ToggleCore(_focusedIndex));
        e.Handled = true;
      }

      return;
    }

    if (e.KeyCode == Keys.F2 && this.LabelEdit && !this.VirtualMode && _focusedIndex >= 0 && _focusedIndex < count) {
      this.BeginEdit(_focusedIndex);
      e.Handled = true;
      return;
    }

    this.EnsureFlat(); // navigation maps through the display order
    count = _displayItems?.Count ?? count; // a collapsed group's items are not on the way
    var grid = this.IsGridView;
    var columns = this.ItemsPerRow;
    var position = _focusedIndex >= 0 ? this.DisplayPosOf(_focusedIndex) : -1;
    int target;
    switch (e.KeyCode) {
      case Keys.Down when position >= 0 && this.ColumnMajor: target = this.StepRows(position, 1); break;
      case Keys.Up when position >= 0 && this.ColumnMajor: target = this.StepRows(position, -1); break;
      case Keys.Down: target = position < 0 ? 0 : Math.Min(count - 1, position + columns); break;
      case Keys.Up: target = position < 0 ? 0 : Math.Max(0, position - columns); break;
      case Keys.Right when grid: target = position < 0 ? 0 : Math.Min(count - 1, position + 1); break;
      case Keys.Left when grid: target = position < 0 ? 0 : Math.Max(0, position - 1); break;
      case Keys.Home: target = 0; break;
      case Keys.End: target = count - 1; break;
      case Keys.PageDown: target = position < 0 ? 0 : Math.Min(count - 1, position + (columns * this.VisibleRowCount)); break;
      case Keys.PageUp: target = position < 0 ? 0 : Math.Max(0, position - (columns * this.VisibleRowCount)); break;
      default: return;
    }

    e.Handled = true;
    if (target < 0 || target >= count)
      return;

    var itemIndex = this.DisplayItem(target);
    _focusedIndex = itemIndex;
    this.EnsureVisible(itemIndex);
    if (this.MultiSelect && e.Shift) {
      if (_anchorIndex < 0)
        _anchorIndex = itemIndex;

      this.FinishSelectionGesture(this.SelectRangeCore(_anchorIndex, itemIndex));
      return;
    }

    _anchorIndex = itemIndex;
    this.FinishSelectionGesture(this.SelectOnlyCore(itemIndex));
  }

  /// <inheritdoc/>
  /// <remarks>Typed letters select the next item starting with them, by index whatever the view.</remarks>
  protected override void OnKeyPress(KeyPressEventArgs e) {
    if (_editIndex >= 0 || char.IsControl(e.KeyChar) || e.KeyChar == ' ' && !LetterSearch.IsRunning(this))
      return;

    var count = this.RowSourceCount;
    if (count == 0)
      return;

    var text = LetterSearch.Add(this, e.KeyChar, out var next);
    var start = _focusedIndex < 0 ? 0 : (next ? _focusedIndex + 1 : _focusedIndex) % count;
    var target = this.FindTyped(text, start, count);
    if (target < 0)
      return;

    e.Handled = true;
    _focusedIndex = target;
    _anchorIndex = target;
    this.EnsureVisible(target);
    this.FinishSelectionGesture(this.SelectOnlyCore(target));
  }

  /// <summary>The first item from <paramref name="start"/> on, wrapping, whose label starts with <paramref name="text"/> and that
  /// is not in a collapsed group, or -1. In <see cref="VirtualMode"/> the application is asked, with the arguments WinForms has.</summary>
  private int FindTyped(string text, int start, int count) {
    if (this.VirtualMode) {
      var args = new SearchForVirtualItemEventArgs(true, false, false, text, Point.Empty, SearchDirectionHint.Down, start);
      this.OnSearchForVirtualItem(args);
      return args.Index >= 0 && args.Index < this.RowSourceCount ? args.Index : -1;
    }

    for (var i = 0; i < count; ++i) {
      var index = (start + i) % count;
      if (Matches(this.Items[index].Text, text, prefix: true) && this.DisplayPosOf(index) >= 0)
        return index;
    }

    return -1;
  }

  // --- Painting --------------------------------------------------------------------------------

  /// <inheritdoc/>
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics;
    var theme = this.Theme;
    var width = this.Width;
    var height = this.Height;
    this.OnPaintBackground(e);

    var headerHeight = this.HeaderHeight;
    if (headerHeight > 0)
      this.PaintHeader(g, theme, width, headerHeight);

    if (this.VirtualMode)
      this.HintVirtualCache();

    var rowCount = this.FlatRowCount;
    var cell = this.CellSize;
    var y = headerHeight;

    // Rows span the full width, so clip them off the scroll bar's gutter instead of letting a long label
    // run underneath the thumb.
    var gutter = this.ScrollBarVisible ? _ScrollBarWidth : 0;
    if (gutter > 0)
      g.PushClip(new Rectangle(0, 0, Math.Max(0, width - gutter), height));

    // Only what the invalidated region touches is drawn. A cell is a picture and a measured, laid-out
    // name; when one thumbnail arrives in a list of a hundred cells on screen, drawing all hundred
    // for the sake of one is most of the frame, and the backend would clip ninety-nine of them away.
    var gridLines = this.GridLines && this.View == ListViewView.Details;
    var clip = e.ClipRectangle;
    var clipped = clip.Width > 0 && clip.Height > 0 && (clip.Left > 0 || clip.Top > 0 || clip.Right < width || clip.Bottom < height);
    for (var r = _topIndex; r < rowCount && y < height; ++r) {
      var row = this.GetFlatRow(r);
      var rowHeight = this.RowHeightOf(row);
      if (row.Count == 0)
        break; // the row source ran out (unknown-size virtual mode discovers the end as it paints)

      if (clipped && (y >= clip.Bottom || y + rowHeight <= clip.Top)) {
        y += rowHeight;
        continue;
      }

      if (row.Count == _FooterRow)
        this.PaintGroupFooter(g, theme, row.GroupIndex, y, rowHeight);
      else if (row.Count < 0)
        this.PaintGroupHeader(g, theme, row.GroupIndex, y, rowHeight);
      else {
        for (var k = 0; k < row.Count; ++k) {
          var cellX = k * cell.Width;
          if (clipped && this.IsGridView && (cellX >= clip.Right || cellX + cell.Width <= clip.Left))
            continue;

          this.PaintItem(g, theme, this.DisplayItem(row.Start + k), cellX, y, cell.Width, rowHeight);
        }

        if (gridLines)
          g.DrawLine(theme.GridLine, 0, y + rowHeight - 1, width, y + rowHeight - 1);
      }

      y += rowHeight;
    }

    if (gridLines)
      this.PaintGridLines(g, theme, headerHeight, y, width, height);

    this.PaintInsertionMark(g);
    if (_marquee is { Active: true } marquee)
      GlyphRenderer.DrawSelectionBand(g, theme, marquee.Band, theme.FieldBackground);

    if (gutter > 0)
      g.PopClip();

    this.PaintScrollBar(g, theme);
    this.PaintBorder(g, theme, width, height);
  }

  private void PaintScrollBar(IGraphics g, ITheme theme) {
    if (!this.ScrollBarVisible)
      return;

    var track = this.ScrollTrack;
    g.FillRectangle(theme.ControlBackground, track);
    g.DrawLine(theme.Border, track.X, track.Y, track.X, track.Bottom);

    var thumb = this.ScrollThumb;
    if (!thumb.IsEmpty)
      g.FillRoundedRectangle(theme.Border, new Rectangle(thumb.X + 2, thumb.Y + 1, thumb.Width - 4, thumb.Height - 2), (thumb.Width - 4) / 2);
  }

  /// <summary>Draws the themed direction triangle on the active sort column's header.</summary>
  private void PaintSortArrow(IGraphics g, ITheme theme, int headerHeight) {
    if (_sortColumn < 0 || _sortColumn >= this.Columns.Count)
      return;

    if (this.ItemSorter is null && this.Sorting == SortOrder.None)
      return;

    var left = this.ColumnLeft(_sortColumn);
    var ascending = this.ItemSorter is not null || this.Sorting == SortOrder.Ascending;
    GlyphRenderer.DrawSortArrow(g, theme.HeaderText, new Rectangle(left + this.Columns[_sortColumn].Width - 14, 0, _SortArrowWidth, headerHeight), ascending);
  }

  /// <summary>Draws one item cell in the current view.</summary>
  private void PaintItem(IGraphics g, ITheme theme, int index, int cellX, int y, int cellWidth, int rowHeight) {
    if (!this.TryGetRowItem(index, out var item))
      return; // the row does not exist after all — draw nothing rather than a blank placeholder

    var selected = this.IsSelected(index) && this.SelectionShown;
    var hot = index == this.HotIndex && this.HotVisible;
    if (this.OwnerDraw && this.OwnerDrawItem(g, theme, index, item, selected, hot, cellX, y, cellWidth, rowHeight))
      return;

    if (!selected)
      this.PaintItemBackColor(g, item, cellX, y, cellWidth, rowHeight);
    if (hot && !selected)
      this.PaintHotBackground(g, theme, cellX, y, cellWidth, rowHeight);

    switch (this.View) {
      case ListViewView.Details:
        this.PaintDetailsRow(g, theme, item, selected, y, rowHeight);
        break;

      case ListViewView.LargeIcon:
        this.PaintLargeIconCell(g, theme, item, selected, cellX, y, cellWidth, rowHeight);
        break;

      case ListViewView.Tile:
        this.PaintTileCell(g, theme, item, selected, cellX, y, cellWidth, rowHeight);
        break;

      default: // List and SmallIcon: one leading icon plus label
        this.PaintListCell(g, theme, item, selected, cellX, y, cellWidth, rowHeight);
        break;
    }

    if (hot)
      this.PaintHotUnderline(g, index, item, selected ? theme.SelectionText : this.ForeColor);
  }

  private void PaintDetailsRow(IGraphics g, ITheme theme, ListViewItem item, bool selected, int y, int rowHeight) {
    if (selected) {
      var band = this.FullRowSelect || this.Columns.Count == 0
          ? new Rectangle(0, y, this.Width, rowHeight)
          : new Rectangle(this.ColumnLeft(0), y, this.Columns[0].Width, rowHeight);
      GlyphRenderer.FillSelection(g, theme, band);
    }

    if (this.Columns.Count == 0) {
      var indent = this.IndentOf(item);
      this.PaintPrimaryCell(g, theme, item, this.ItemTextColor(theme, item, 0, selected), indent, y, this.Width - indent, rowHeight, ContentAlignment.MiddleLeft);
      return;
    }

    var x = 0;
    for (var d = 0; d < this.Columns.Count; ++d) {
      var c = this.ColumnAtDisplay(d);
      var col = this.Columns[c];
      this.PaintDetailsCell(g, theme, item, this.ItemTextColor(theme, item, c, selected), c, col, x, y, rowHeight);
      x += col.Width;
    }
  }

  /// <summary>
  /// Fills the background an unselected item has of its own (#765): in the Details view each column with its cell's
  /// (the item's while <see cref="ListViewItem.UseItemStyleForSubItems"/> is on), elsewhere the item's cell.
  /// </summary>
  private void PaintItemBackColor(IGraphics g, ListViewItem item, int cellX, int y, int cellWidth, int rowHeight) {
    if (this.View != ListViewView.Details || this.Columns.Count == 0) {
      if (item.PaintStyle(0)?.BackColor is { IsEmpty: false } back)
        g.FillRectangle(back, this.View == ListViewView.Details ? new Rectangle(0, y, this.Width, rowHeight) : new Rectangle(cellX, y, cellWidth, rowHeight));
      return;
    }

    var x = 0;
    for (var d = 0; d < this.Columns.Count; ++d) {
      var c = this.ColumnAtDisplay(d);
      var width = this.Columns[c].Width;
      if (item.PaintStyle(c)?.BackColor is { IsEmpty: false } cell)
        g.FillRectangle(cell, new Rectangle(x, y, width, rowHeight));
      x += width;
    }
  }

  /// <summary>The colour of an item's cell text: the selection's, else the cell's (or item's) own, else the list's.</summary>
  private Color ItemTextColor(ITheme theme, ListViewItem item, int cell, bool selected)
    => selected ? theme.SelectionText : item.PaintStyle(cell)?.ForeColor is { IsEmpty: false } own ? own : this.ForeColor;

  /// <summary>The font of an item's cell text: the cell's (or item's) own, else the list's.</summary>
  private Font ItemFont(ListViewItem item, int cell) => item.PaintStyle(cell)?.Font ?? this.Font;

  /// <summary>How far the Details view indents the item's label: <see cref="ListViewItem.IndentCount"/> small icons.</summary>
  private int IndentOf(ListViewItem item) => item.IndentCount * this.SmallIconSize.Width;

  /// <summary>Paints one Details cell's content: the primary cell for column 0, the sub-item text otherwise.</summary>
  private void PaintDetailsCell(IGraphics g, ITheme theme, ListViewItem item, Color textColor, int c, ColumnHeader col, int x, int y, int rowHeight) {
    g.PushClip(new Rectangle(x, y, col.Width, rowHeight));
    if (c == 0) {
      var indent = Math.Min(this.IndentOf(item), col.Width);
      this.PaintPrimaryCell(g, theme, item, textColor, x + indent, y, col.Width - indent, rowHeight, col.TextAlign);
    } else {
      var text = GetColumnText(item, c);
      var textRect = new Rectangle(x + _CellPad, y, col.Width - (2 * _CellPad), rowHeight);
      var font = this.ItemFont(item, c);
      g.DrawText(TextTrim.ToWidth(g, text, font, textRect.Width), font, textColor, textRect, col.TextAlign);
    }

    g.PopClip();
  }


  /// <summary>Paints the leading cell shared by Details and List: check glyph, icon, then the label.</summary>
  private void PaintPrimaryCell(
      IGraphics g,
      ITheme theme,
      ListViewItem item,
      Color textColor,
      int x,
      int y,
      int width,
      int rowHeight,
      ContentAlignment alignment) {
    var left = x + _CellPad;
    if (this.HasStateSlot) {
      var slot = this.StateSlotSize;
      this.PaintStateGlyph(g, theme, item, new(left, y + Math.Max(0, (rowHeight - slot.Height) / 2), slot.Width, slot.Height));
      left += slot.Width + _CheckGap;
    }

    var primaryIcon = rowHeight - 4;
    if (this.PaintIcon(g, item, new Rectangle(left, y + 2, primaryIcon, primaryIcon), textColor == theme.SelectionText ? ImageDrawState.Selected : ImageDrawState.Normal))
      left += primaryIcon + _IconGap;

    var textRect = new Rectangle(left, y, x + width - left - _CellPad, rowHeight);
    var font = this.ItemFont(item, 0);
    g.DrawText(TextTrim.ToWidth(g, item.Text, font, textRect.Width), font, textColor, textRect, alignment);
  }

  /// <summary>Paints a List or SmallIcon cell: selection fill, check glyph, icon and label.</summary>
  private void PaintListCell(IGraphics g, ITheme theme, ListViewItem item, bool selected, int cellX, int y, int cellWidth, int rowHeight) {
    var smallIcon = this.View == ListViewView.SmallIcon;
    if (selected)
      GlyphRenderer.FillSelection(g, theme, new Rectangle(cellX, y, smallIcon ? cellWidth : this.Width, rowHeight));

    if (smallIcon) {
      g.PushClip(new Rectangle(cellX, y, cellWidth, rowHeight));
      var left = cellX + _CellPad;
      if (this.HasStateSlot) {
        var slot = this.StateSlotSize;
        this.PaintStateGlyph(g, theme, item, new(left, y + Math.Max(0, (rowHeight - slot.Height) / 2), slot.Width, slot.Height));
        left += slot.Width + _CheckGap;
      }

      var iconSize = this.SmallIconSize;
      if (this.PaintIcon(g, item, new Rectangle(left, y + Math.Max(0, (rowHeight - iconSize.Height) / 2), iconSize.Width, iconSize.Height), selected ? ImageDrawState.Selected : ImageDrawState.Normal))
        left += iconSize.Width + _IconGap;

      g.DrawText(item.Text, this.ItemFont(item, 0), this.ItemTextColor(theme, item, 0, selected), new Rectangle(left, y, cellX + cellWidth - left - _CellPad, rowHeight), ContentAlignment.MiddleLeft);
      g.PopClip();
      return;
    }

    this.PaintPrimaryCell(g, theme, item, this.ItemTextColor(theme, item, 0, selected), cellX, y, this.Width, rowHeight, ContentAlignment.MiddleLeft);
  }

  /// <summary>Paints a LargeIcon cell: icon centered above the (clipped) centered label, check overlay top-left.</summary>
  private void PaintLargeIconCell(IGraphics g, ITheme theme, ListViewItem item, bool selected, int cellX, int y, int cellWidth, int rowHeight) {
    if (selected)
      GlyphRenderer.FillSelection(g, theme, new Rectangle(cellX, y, cellWidth, rowHeight));

    var iconSize = this.LargeIconSize;
    this.PaintIcon(g, item, new Rectangle(cellX + ((cellWidth - iconSize.Width) / 2), y + 2, iconSize.Width, iconSize.Height), selected ? ImageDrawState.Selected : ImageDrawState.Normal);

    // Centred, so clipping alone would eat the start of the name as well as the end and say
    // nothing about either. Shortened to fit, the name keeps the part that identifies it.
    var labelRect = new Rectangle(cellX + _CellPad, y + iconSize.Height + _LargeIconLabelGap, cellWidth - (2 * _CellPad), this.LargeIconLabelHeight);
    var color = this.ItemTextColor(theme, item, 0, selected);
    var font = this.ItemFont(item, 0);
    g.PushClip(labelRect);
    if (this.LabelWrap) {
      var (first, second) = this.WrapLabel(g, item.Text, font, labelRect.Width);
      var line = this.WrappedLineHeight;
      g.DrawText(first, font, color, labelRect with { Height = line }, ContentAlignment.MiddleCenter);
      if (second.Length > 0)
        g.DrawText(second, font, color, new Rectangle(labelRect.X, labelRect.Y + line, labelRect.Width, line), ContentAlignment.MiddleCenter);
    } else
      g.DrawText(TextTrim.ToWidth(g, item.Text, font, labelRect.Width), font, color, labelRect, ContentAlignment.MiddleCenter);

    g.PopClip();

    if (this.HasStateSlot) {
      var slot = this.StateSlotSize;
      this.PaintStateGlyph(g, theme, item, new(cellX + _CellPad, y + _CellPad, slot.Width, slot.Height));
    }
  }

  /// <summary>Paints a Tile cell: icon at the left, the label above the greyed first sub-item, check overlay top-left.</summary>
  private void PaintTileCell(IGraphics g, ITheme theme, ListViewItem item, bool selected, int cellX, int y, int cellWidth, int rowHeight) {
    if (selected)
      GlyphRenderer.FillSelection(g, theme, new Rectangle(cellX, y, cellWidth, rowHeight));

    var iconSize = this.LargeIconSize;
    this.PaintIcon(g, item, new Rectangle(cellX + _CellPad, y + Math.Max(0, (rowHeight - iconSize.Height) / 2), iconSize.Width, iconSize.Height), selected ? ImageDrawState.Selected : ImageDrawState.Normal);

    var left = cellX + _CellPad + iconSize.Width + _IconGap;
    var labelWidth = Math.Max(0, cellX + cellWidth - left - _CellPad);
    var lineHeight = rowHeight / 2;
    g.PushClip(new Rectangle(left, y, labelWidth, rowHeight));
    var font = this.ItemFont(item, 0);
    var label = TextTrim.ToWidth(g, item.Text, font, labelWidth);
    g.DrawText(label, font, this.ItemTextColor(theme, item, 0, selected), new Rectangle(left, y, labelWidth, lineHeight), ContentAlignment.MiddleLeft);
    if (item.SubItems.Count > 0)
      g.DrawText(TextTrim.ToWidth(g, item.SubItems[0], this.Font, labelWidth), this.Font, selected ? theme.SelectionText : theme.DisabledText, new Rectangle(left, y + lineHeight, labelWidth, rowHeight - lineHeight), ContentAlignment.MiddleLeft);

    g.PopClip();

    if (this.HasStateSlot) {
      var slot = this.StateSlotSize;
      this.PaintStateGlyph(g, theme, item, new(cellX + _CellPad, y + _CellPad, slot.Width, slot.Height));
    }
  }
}
