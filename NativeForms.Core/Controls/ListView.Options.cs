using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

public partial class ListView {
  /// <summary>The rarely used options and their runtime state, allocated on the first write.</summary>
  private Options? _options;

  /// <summary>The options, created on first use; reads go through <see cref="_options"/> so an untouched list allocates nothing.</summary>
  private Options Opt => _options ??= new();

  /// <summary>
  /// What a list view needs only once an app asks for it: the WinForms-shaped options (grid lines, header
  /// style, column reordering, owner draw, hover behaviour, …), their event slots and the gesture state
  /// behind them. One reference on the list until then, so the common list pays for none of it.
  /// </summary>
  private sealed class Options {
    public bool GridLines;
    public bool AllowColumnReorder;
    public ColumnHeaderStyle HeaderStyle = ColumnHeaderStyle.Clickable;
    public BorderStyle BorderStyle = BorderStyle.Fixed3D;
    public bool Scrollable = true;
    public bool HideSelection = true;
    public System.Drawing.Size TileSize;
    public bool LabelWrap = true;
    public ListViewAlignment Alignment = ListViewAlignment.Top;
    public bool AutoArrange = true;
    public ImageList? StateImageList;
    public ImageList? GroupImageList;
    public bool HotTracking;
    public bool HoverSelection;
    public ItemActivation Activation;
    public bool ShowItemToolTips;
    public bool OwnerDraw;

    public EventHandler<DrawListViewItemEventArgs>? DrawItem;
    public EventHandler<DrawListViewSubItemEventArgs>? DrawSubItem;
    public EventHandler<DrawListViewColumnHeaderEventArgs>? DrawColumnHeader;

    /// <summary>The owner-draw arguments, one reused instance per kind.</summary>
    public DrawListViewItemEventArgs? DrawItemArgs;
    public DrawListViewSubItemEventArgs? DrawSubItemArgs;
    public DrawListViewColumnHeaderEventArgs? DrawColumnHeaderArgs;

    /// <summary>The virtual mode's arguments, one reused instance per kind; <see langword="null"/> while a handler has it.</summary>
    public RetrieveVirtualItemEventArgs? RetrieveArgs;
    public CacheVirtualItemsEventArgs? CacheArgs;

    public EventHandler<ListViewItemMouseHoverEventArgs>? ItemMouseHover;
    public EventHandler<ListViewGroupEventArgs>? GroupCollapsedStateChanged;
    public EventHandler<ListViewGroupEventArgs>? GroupTaskLinkClick;
    public EventHandler<CacheVirtualItemsEventArgs>? CacheVirtualItems;
    public EventHandler<SearchForVirtualItemEventArgs>? SearchForVirtualItem;

    /// <summary>The virtual rows the last <see cref="ListView.CacheVirtualItems"/> named.</summary>
    public int CacheStart = -1;
    public int CacheEnd = -1;
    public EventHandler<ListViewItemSelectionChangedEventArgs>? ItemSelectionChanged;
    public EventHandler<ListViewVirtualItemsSelectionRangeChangedEventArgs>? VirtualItemsSelectionRangeChanged;

    /// <summary>The item under the pointer, or -1.</summary>
    public int HotIndex = -1;

    /// <summary>Fires once the pointer rested on <see cref="HotIndex"/>; made on the first hover that needs it.</summary>
    public Timer? HoverTimer;

    /// <summary>The item tip, and the item it is armed for (-1 for none).</summary>
    public HoverTip? Tip;
    public int TipIndex = -1;

    /// <summary>The <see cref="ListView.ListViewItemSorter"/> and the comparison made of it for <see cref="ListView.ItemSorter"/>.</summary>
    public System.Collections.IComparer? ItemComparer;
    public Comparison<ListViewItem>? ItemComparison;

    /// <summary>The <see cref="ListView.InsertionMark"/>, made when first asked for.</summary>
    public ListViewInsertionMark? InsertionMark;

    /// <summary>The cells per row <see cref="ListView.AutoArrange"/> off fixed, or 0 while none is fixed.</summary>
    public int FrozenPerRow;

    /// <summary>The wrapped LargeIcon labels, by text; made on the first wrap.</summary>
    public Dictionary<string, WrappedLabel>? WrappedLabels;

    public EventHandler<ColumnReorderedEventArgs>? ColumnReordered;
    public EventHandler<ColumnWidthChangingEventArgs>? ColumnWidthChanging;
    public EventHandler<ColumnWidthChangedEventArgs>? ColumnWidthChanged;

    /// <summary>The model column index at each display position, or <see langword="null"/> while the display order is the model order.</summary>
    public int[]? ColumnOrder;

    /// <summary>The column whose trailing divider is being dragged, or -1.</summary>
    public int ResizeColumn = -1;
    public int ResizeStartX;
    public int ResizeStartWidth;

    /// <summary>The column whose header is pressed (a click or a reorder drag in waiting), or -1.</summary>
    public int PressedColumn = -1;
    public int PressX;

    /// <summary>Whether the pressed header travelled far enough to be a reorder drag.</summary>
    public bool Reordering;

    /// <summary>The display position a reorder drag would drop the column at.</summary>
    public int DropDisplayIndex = -1;

    /// <summary>Whether the resize cursor is up because the pointer is over a header divider.</summary>
    public bool DividerCursor;
  }
}
