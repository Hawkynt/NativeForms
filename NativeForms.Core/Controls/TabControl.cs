using System.Collections;
using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>
/// An owner-drawn tab control. The header strip is painted in the native theme — caption (and
/// optional <see cref="ImageList"/> icon) per tab, an accent underline on the active tab, hover
/// feedback, and scroll arrows when the tabs overflow — while every <see cref="TabPage"/> is a real
/// nested container whose children realize as native peers. Exactly one page is visible at a time;
/// switching flips page visibility and re-applies the content-area bounds.
/// </summary>
/// <remarks>
/// The strip sits on any edge through <see cref="Alignment"/>. Top and bottom lay the tabs out
/// horizontally, their widths measured from the captions; left and right run a vertical strip whose
/// width is the widest caption and stack the tabs as themed rows with horizontal captions (the
/// toolkit has no rotated-text primitive, so side tabs read left-to-right rather than rotated — a
/// documented deviation from Windows Forms). <see cref="Multiline"/> wraps the tabs into several rows
/// (columns on a side strip) instead of scrolling, <see cref="SizeMode"/> and <see cref="ItemSize"/>
/// fix or stretch their size, and <see cref="Appearance"/> paints them as buttons. Header hit zones
/// come from the most recent arrangement, which every paint and layout pass refreshes.
/// </remarks>
[DesignerCategory("Containers and layout")]
public partial class TabControl : OwnerDrawnControl {
  /// <summary>The Windows Forms default of 200×100.</summary>
  protected override Size DefaultSize => new(200, 100);

  /// <summary>
  /// Whether the control mirrors its layout when <see cref="Control.RightToLeft"/> resolves to
  /// <see cref="NativeForms.RightToLeft.Yes"/>: the tabs run from the right and a side strip moves to the other side. Painting, mouse coordinates and hosted children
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
  private protected override AccessibleRole DefaultAccessibleRole => AccessibleRole.PageTabList;

  private const int _IconGap = 4;
  private const int _UnderlineThickness = 2;
  private const int _ArrowWidth = 16;
  private const int _ArrowGlyphSize = 8;
  private const int _MinVerticalStripWidth = 24;
  private const int _CloseZone = 18;
  private const int _CloseGlyphSize = 8;
  private const int _DividerInset = 4;

  /// <summary>The caption spacing the strip has always used: 10 px beside, 3 px above and below the caption.</summary>
  private static readonly Point _DefaultItemPadding = new(10, 3);

  private readonly List<int> _tabWidths = [];      // per-tab size along the flow axis
  private readonly List<int> _tabRows = [];        // per-tab row of a multiline strip, 0 holding the first tab
  private readonly List<Rectangle> _tabRects = []; // per-tab bounds from the last arrangement; empty while scrolled away
  private Extras? _extras;
  private TabAlignment _alignment = TabAlignment.Top;
  private int _verticalStripWidth = _MinVerticalStripWidth;
  private int _selectedIndex = -1;
  private int _firstVisibleTab;
  private int _hotTab = -1;
  private int _rowCount = 1;
  private bool _overflow;

  /// <summary>
  /// The settings and handlers most tab controls never touch, allocated on first use so a plain tab
  /// control pays one reference for all of them.
  /// </summary>
  private sealed partial class Extras {
    public TabAppearance Appearance;
    public TabDrawMode DrawMode;
    public TabSizeMode SizeMode;
    public Size ItemSize;
    public Point ItemPadding = _DefaultItemPadding;
    public bool HotTrack;
    public bool Multiline;
    public bool ShowToolTips;
    public EventHandler<TabControlCancelEventArgs>? Deselecting;
    public EventHandler<TabControlCancelEventArgs>? Selecting;
    public EventHandler<TabControlEventArgs>? Deselected;
    public EventHandler<TabControlEventArgs>? Selected;
    public EventHandler<DrawItemEventArgs>? DrawItem;
    public DrawItemEventArgs? DrawArgs;
    public HoverTip? Tip;
    public int TipTab = -1;
  }

  private Extras Ensure() => _extras ??= new();

  /// <summary>Creates an empty tab control.</summary>
  public TabControl() => this.TabPages = new(this);

  /// <summary>The pages, in tab order. Adding a page parents it into <see cref="Control.Controls"/>.</summary>
  public TabPageCollection TabPages { get; }

  /// <summary>The icons referenced by each page's <see cref="TabPage.ImageIndex"/>, or <see langword="null"/>.</summary>
  public ImageList? ImageList {
    get => field;
    set {
      if (ReferenceEquals(field, value))
        return;

      this.BindImageListAnimation(field, value);
      field = value;
      this.PerformLayout(); // icons widen the captions
    }
  }

  /// <summary>Which edge the header strip is painted along; <see cref="TabAlignment.Top"/> by default.</summary>
  public TabAlignment Alignment {
    get => _alignment;
    set {
      if (_alignment == value)
        return;

      _alignment = value;
      this.PerformLayout(); // the content area moved to a different edge
      this.Invalidate();
    }
  }

  /// <summary>
  /// How the tabs are painted: <see cref="TabAppearance.Normal"/> tabs over a framed page, or push
  /// buttons (<see cref="TabAppearance.Buttons"/>, <see cref="TabAppearance.FlatButtons"/>) in the
  /// theme's button style, the selected one pressed.
  /// </summary>
  public TabAppearance Appearance {
    get => _extras?.Appearance ?? TabAppearance.Normal;
    set {
      if (this.Appearance == value)
        return;

      this.Ensure().Appearance = value;
      this.Invalidate();
    }
  }

  /// <summary>
  /// Who paints the tabs' content: the control (<see cref="TabDrawMode.Normal"/>), or a
  /// <see cref="DrawItem"/> handler (<see cref="TabDrawMode.OwnerDrawFixed"/>) once the control has
  /// painted the tab's background and frame.
  /// </summary>
  public TabDrawMode DrawMode {
    get => _extras?.DrawMode ?? TabDrawMode.Normal;
    set {
      if (this.DrawMode == value)
        return;

      this.Ensure().DrawMode = value;
      this.Invalidate();
    }
  }

  /// <summary>Whether the caption under the pointer is painted in the theme's hot-track (accent) colour; off by default.</summary>
  public bool HotTrack {
    get => _extras?.HotTrack ?? false;
    set {
      if (this.HotTrack == value)
        return;

      this.Ensure().HotTrack = value;
      this.Invalidate();
    }
  }

  /// <summary>
  /// The size of every tab in logical (96-DPI) pixels, scaled to the monitor's DPI. A height above 0
  /// sets the height of a row of tabs (the width of a side strip); a width above 0 sets every tab's
  /// length along the strip while <see cref="SizeMode"/> is <see cref="TabSizeMode.Fixed"/>. Empty by
  /// default: the tabs are sized from their captions.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">A dimension is negative.</exception>
  public Size ItemSize {
    get => _extras?.ItemSize ?? Size.Empty;
    set {
      ArgumentOutOfRangeException.ThrowIfNegative(value.Width);
      ArgumentOutOfRangeException.ThrowIfNegative(value.Height);
      if (this.ItemSize == value)
        return;

      this.Ensure().ItemSize = value;
      this.PerformLayout();
    }
  }

  /// <summary>
  /// The space around each tab's caption: <see cref="Point.X"/> pixels before and after it,
  /// <see cref="Point.Y"/> pixels above and below it — Windows Forms' <c>TabControl.Padding</c>.
  /// (10, 3) by default.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">A component is negative.</exception>
  public Point ItemPadding {
    get => _extras?.ItemPadding ?? _DefaultItemPadding;
    set {
      ArgumentOutOfRangeException.ThrowIfNegative(value.X);
      ArgumentOutOfRangeException.ThrowIfNegative(value.Y);
      if (this.ItemPadding == value)
        return;

      this.Ensure().ItemPadding = value;
      this.PerformLayout();
    }
  }

  /// <summary>
  /// Whether tabs that do not fit wrap into further rows (columns on a side strip) instead of
  /// scrolling behind arrow buttons; off by default. The row holding the selected tab always sits
  /// next to the page, as in Windows.
  /// </summary>
  public bool Multiline {
    get => _extras?.Multiline ?? false;
    set {
      if (this.Multiline == value)
        return;

      this.Ensure().Multiline = value;
      _firstVisibleTab = 0;
      this.PerformLayout();
    }
  }

  /// <summary>Whether a page's <see cref="TabPage.ToolTipText"/> pops up while the pointer rests on its tab, with the <see cref="ToolTip"/> component's delays; off by default.</summary>
  public bool ShowToolTips {
    get => _extras?.ShowToolTips ?? false;
    set {
      if (this.ShowToolTips == value)
        return;

      this.Ensure().ShowToolTips = value;
      if (!value)
        this.HideTabTip();
    }
  }

  /// <summary>
  /// How the tabs are sized: from their captions (<see cref="TabSizeMode.Normal"/>), all the same
  /// (<see cref="TabSizeMode.Fixed"/>), or stretched to fill each row of a multiline strip
  /// (<see cref="TabSizeMode.FillToRight"/>).
  /// </summary>
  public TabSizeMode SizeMode {
    get => _extras?.SizeMode ?? TabSizeMode.Normal;
    set {
      if (this.SizeMode == value)
        return;

      this.Ensure().SizeMode = value;
      this.PerformLayout();
    }
  }

  /// <summary>The number of rows of tabs the strip shows: 1 unless <see cref="Multiline"/> wrapped them.</summary>
  public int RowCount => _rowCount;

  /// <summary>The number of pages, as WinForms' <c>TabCount</c>: <c>TabPages.Count</c>.</summary>
  public int TabCount => this.TabPages.Count;

  /// <summary>The index of the visible page, or -1 while there are no pages.</summary>
  /// <remarks>
  /// Once the control is shown, a change raises <see cref="Deselecting"/> and <see cref="Deselected"/> for the page
  /// being left, then, with the new index in place, <see cref="Selecting"/>, <see cref="Selected"/> and
  /// <see cref="SelectedIndexChanged"/>, the Windows Forms order; <see cref="Deselecting"/> and <see cref="Selecting"/>
  /// can cancel it. Before that only <see cref="SelectedIndexChanged"/> is
  /// raised, or with <see cref="ControlBehavior.WindowsForms"/> nothing.
  /// </remarks>
  public int SelectedIndex {
    get => _selectedIndex;
    set {
      var clamped = value < 0 || value >= this.TabPages.Count ? -1 : value;
      if (clamped == _selectedIndex)
        return;

      var previous = _selectedIndex;
      var previousPage = this.SelectedTab;
      var shown = this.IsRealized;
      if (shown) {
        if (!this.LeavePage(previousPage, previous))
          return;

        if (clamped >= this.TabPages.Count) // a handler took pages out
          clamped = -1;

        _selectedIndex = clamped;
        if (!this.ConfirmPage(clamped)) {
          if (_selectedIndex == clamped)
            _selectedIndex = previous < this.TabPages.Count ? previous : -1;
          return;
        }

        if (_selectedIndex != clamped)
          return; // a handler selected another page, which has told of itself
      }

      if (previousPage is not null)
        previousPage.Visible = false;

      _selectedIndex = clamped;
      this.UpdateTabSelection(false);
      if (clamped >= 0 && clamped < _firstVisibleTab)
        _firstVisibleTab = clamped;

      if (shown)
        this.ArrangeTabs(null); // a multiline strip brings the selected row next to the page

      this.Invalidate();
      if (shown)
        this.TellSelected();
      else if (this.TellsOfChanges)
        this.OnSelectedIndexChanged(EventArgs.Empty);
      else
        this.TellBindings(nameof(this.SelectedIndex));
    }
  }

  /// <summary>The visible page, or <see langword="null"/> while there are no pages.</summary>
  public TabPage? SelectedTab {
    get => _selectedIndex >= 0 && _selectedIndex < this.TabPages.Count ? this.TabPages[_selectedIndex] : null;
    set => this.SelectedIndex = value is null ? -1 : this.TabPages.IndexOf(value);
  }

  /// <summary>Whether each tab paints a close (×) button; off by default.</summary>
  public bool ShowCloseButtons {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.PerformLayout(); // the reserved close zone widens every caption
      this.Invalidate();
    }
  }

  /// <summary>Raised when <see cref="SelectedIndex"/> changes.</summary>
  public event EventHandler? SelectedIndexChanged;

  /// <summary>Selects the page at <paramref name="index"/>, as <see cref="SelectedIndex"/> does.</summary>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> is not a page's.</exception>
  public void SelectTab(int index) => this.SelectedIndex = this.PageIndex(index);

  /// <summary>Selects <paramref name="tabPage"/>.</summary>
  /// <exception cref="ArgumentException"><paramref name="tabPage"/> is not one of the pages.</exception>
  public void SelectTab(TabPage tabPage) => this.SelectedIndex = this.PageIndex(tabPage);

  /// <summary>Selects the page named <paramref name="tabPageName"/> (ignoring case).</summary>
  /// <exception cref="ArgumentException">No page has that name.</exception>
  public void SelectTab(string tabPageName) => this.SelectedIndex = this.PageIndex(tabPageName);

  /// <summary>Moves the selection off the page at <paramref name="index"/>, to the next page, or from the last
  /// back to the first; a page that is not selected stays as it is.</summary>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> is not a page's.</exception>
  public void DeselectTab(int index) => this.Deselect(this.PageIndex(index));

  /// <summary>Moves the selection off <paramref name="tabPage"/>, as <see cref="DeselectTab(int)"/> does.</summary>
  /// <exception cref="ArgumentException"><paramref name="tabPage"/> is not one of the pages.</exception>
  public void DeselectTab(TabPage tabPage) => this.Deselect(this.PageIndex(tabPage));

  /// <summary>Moves the selection off the page named <paramref name="tabPageName"/>, as <see cref="DeselectTab(int)"/> does.</summary>
  /// <exception cref="ArgumentException">No page has that name.</exception>
  public void DeselectTab(string tabPageName) => this.Deselect(this.PageIndex(tabPageName));

  /// <summary>Removes every page: <see cref="TabPages"/>' <see cref="TabPageCollection.Clear"/>.</summary>
  public void RemoveAll() => this.TabPages.Clear();

  /// <summary>The page at <paramref name="index"/>, as a control.</summary>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> is not a page's.</exception>
  public Control GetControl(int index) => this.TabPages[this.PageIndex(index)];

  /// <summary>The pages, in order.</summary>
  protected virtual object[] GetItems() {
    var items = new object[this.TabPages.Count];
    for (var i = 0; i < items.Length; ++i)
      items[i] = this.TabPages[i];
    return items;
  }

  /// <summary>Shows the selected page in the content area and hides the others; the selection calls it.
  /// <paramref name="updateFocus"/> is not used: the keyboard focus stays where it is.</summary>
  protected virtual void UpdateTabSelection(bool updateFocus) => this.ShowSelectedPage();

  private void Deselect(int index) {
    if (index == _selectedIndex)
      this.SelectedIndex = index < this.TabPages.Count - 1 ? index + 1 : 0;
  }

  private int PageIndex(int index)
      => index >= 0 && index < this.TabPages.Count ? index : throw new ArgumentOutOfRangeException(nameof(index), index, "There is no page at that index.");

  private int PageIndex(TabPage tabPage) {
    ArgumentNullException.ThrowIfNull(tabPage);
    var index = this.TabPages.IndexOf(tabPage);
    return index >= 0 ? index : throw new ArgumentException("The page is not one of this control's pages.", nameof(tabPage));
  }

  private int PageIndex(string tabPageName) {
    ArgumentNullException.ThrowIfNull(tabPageName);
    var index = this.TabPages.IndexOfKey(tabPageName);
    return index >= 0 ? index : throw new ArgumentException($"No page is named '{tabPageName}'.", nameof(tabPageName));
  }

  /// <summary>Raised before the selected page is left; set <see cref="System.ComponentModel.CancelEventArgs.Cancel"/> to keep it selected.</summary>
  public event EventHandler<TabControlCancelEventArgs>? Deselecting {
    add => this.Ensure().Deselecting += value;
    remove {
      if (_extras is { } extras)
        extras.Deselecting -= value;
    }
  }

  /// <summary>Raised before a page is selected, after <see cref="Deselecting"/>; set <see cref="System.ComponentModel.CancelEventArgs.Cancel"/> to stop the switch.</summary>
  public event EventHandler<TabControlCancelEventArgs>? Selecting {
    add => this.Ensure().Selecting += value;
    remove {
      if (_extras is { } extras)
        extras.Selecting -= value;
    }
  }

  /// <summary>Raised after the previously selected page was left.</summary>
  public event EventHandler<TabControlEventArgs>? Deselected {
    add => this.Ensure().Deselected += value;
    remove {
      if (_extras is { } extras)
        extras.Deselected -= value;
    }
  }

  /// <summary>Raised after a page was selected, before <see cref="SelectedIndexChanged"/>.</summary>
  public event EventHandler<TabControlEventArgs>? Selected {
    add => this.Ensure().Selected += value;
    remove {
      if (_extras is { } extras)
        extras.Selected -= value;
    }
  }

  /// <summary>
  /// Raised once per tab while a <see cref="TabDrawMode.OwnerDrawFixed"/> strip paints, after the
  /// control drew the tab's background and frame; the handler paints the content inside
  /// <see cref="DrawItemEventArgs.Bounds"/>, to which the surface is clipped.
  /// </summary>
  public event EventHandler<DrawItemEventArgs>? DrawItem {
    add => this.Ensure().DrawItem += value;
    remove {
      if (_extras is { } extras)
        extras.DrawItem -= value;
    }
  }

  /// <summary>Raised when a tab's close button is pressed, before the page is removed; cancelable.</summary>
  public event EventHandler<TabPageCancelEventArgs>? TabClosing;

  /// <summary>Raised after a tab's close button removed its page.</summary>
  public event EventHandler<TabPageEventArgs>? TabClosed;

  /// <summary>Raises <see cref="TabClosing"/>.</summary>
  protected virtual void OnTabClosing(TabPageCancelEventArgs e) => this.TabClosing?.Invoke(this, e);

  /// <summary>Raises <see cref="TabClosed"/>.</summary>
  protected virtual void OnTabClosed(TabPageEventArgs e) => this.TabClosed?.Invoke(this, e);

  /// <summary>Raises <see cref="Deselecting"/>.</summary>
  protected virtual void OnDeselecting(TabControlCancelEventArgs e) => _extras?.Deselecting?.Invoke(this, e);

  /// <summary>Raises <see cref="Selecting"/>.</summary>
  protected virtual void OnSelecting(TabControlCancelEventArgs e) => _extras?.Selecting?.Invoke(this, e);

  /// <summary>Raises <see cref="Deselected"/>.</summary>
  protected virtual void OnDeselected(TabControlEventArgs e) => _extras?.Deselected?.Invoke(this, e);

  /// <summary>Raises <see cref="Selected"/>.</summary>
  protected virtual void OnSelected(TabControlEventArgs e) => _extras?.Selected?.Invoke(this, e);

  /// <summary>Raises <see cref="DrawItem"/>.</summary>
  protected virtual void OnDrawItem(DrawItemEventArgs e) => _extras?.DrawItem?.Invoke(this, e);

  /// <summary>Asks <see cref="Deselecting"/> whether the page may be left, and tells of it with <see cref="Deselected"/>.</summary>
  private bool LeavePage(TabPage? page, int index) {
    var deselecting = new TabControlCancelEventArgs(page, index, false, TabControlAction.Deselecting);
    this.OnDeselecting(deselecting);
    if (deselecting.Cancel)
      return false;

    this.OnDeselected(new(page, index, TabControlAction.Deselected));
    return true;
  }

  /// <summary>Asks <see cref="Selecting"/> whether the page that is the selected one by now may stay it.</summary>
  private bool ConfirmPage(int index) {
    var selecting = new TabControlCancelEventArgs(this.SelectedTab, index, false, TabControlAction.Selecting);
    this.OnSelecting(selecting);
    return !selecting.Cancel;
  }

  private void TellSelected() {
    this.OnSelected(new(this.SelectedTab, _selectedIndex, TabControlAction.Selected));
    this.OnSelectedIndexChanged(EventArgs.Empty);
  }

  /// <summary>
  /// The pixel height of one row of horizontal tabs (and the height of each stacked side tab while
  /// <see cref="ItemSize"/> sets no height): the theme's row height plus the caption padding.
  /// </summary>
  public int HeaderHeight => !this.Vertical && this.ItemSize.Height > 0 ? this.LogicalToDevice(this.ItemSize.Height) : this.CaptionRowHeight;

  /// <summary>The theme's row height plus the vertical caption padding on both sides.</summary>
  private int CaptionRowHeight => this.Theme.RowHeight + (2 * this.ItemPadding.Y);

  /// <summary>Whether the strip runs down a side edge (tabs stacked) rather than along top/bottom.</summary>
  private bool Vertical => _alignment is TabAlignment.Left or TabAlignment.Right;

  /// <summary>The cross-axis thickness of one row of tabs: the row height, or the side strip's width.</summary>
  private int LineThickness
      => this.ItemSize.Height > 0 ? this.LogicalToDevice(this.ItemSize.Height)
          : this.Vertical ? _verticalStripWidth : this.CaptionRowHeight;

  /// <summary>The cross-axis thickness of the whole strip: one line per row of tabs.</summary>
  private int StripThickness => _rowCount * this.LineThickness;

  /// <summary>The length of the axis the tabs flow along: the width (horizontal) or the height (vertical).</summary>
  private int FlowExtent => this.Vertical ? this.Height : this.Width;

  /// <summary>The header strip rectangle on its aligned edge.</summary>
  private Rectangle GetHeaderRect() {
    var t = this.StripThickness;
    return _alignment switch {
      TabAlignment.Top => new(0, 0, this.Width, t),
      TabAlignment.Bottom => new(0, this.Height - t, this.Width, t),
      TabAlignment.Left => new(0, 0, t, this.Height),
      _ => new(this.Width - t, 0, t, this.Height),
    };
  }

  /// <summary>
  /// The bounds of a tab's header, in client coordinates, from the latest arrangement;
  /// <see cref="Rectangle.Empty"/> while the tab is scrolled out of the strip or the control has not
  /// been shown yet.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> is not a page index.</exception>
  public Rectangle GetTabRect(int index) {
    ArgumentOutOfRangeException.ThrowIfNegative(index);
    ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, this.TabPages.Count);
    if (_tabRects.Count != this.TabPages.Count)
      this.ArrangeTabs(null);

    return index < _tabRects.Count ? _tabRects[index] : Rectangle.Empty;
  }

  /// <summary>Remeasures the vertical strip width from the widest caption; a no-op while horizontal.</summary>
  private void RefreshStripWidth() {
    if (!this.Vertical || this.Backend is not { } backend)
      return;

    var font = this.Theme.DefaultFont;
    var widest = _MinVerticalStripWidth;
    for (var i = 0; i < this.TabPages.Count; ++i)
      widest = Math.Max(widest, this.CaptionWidth(null, backend, this.TabPages[i], font));

    _verticalStripWidth = widest;
  }

  /// <summary>The length a tab's caption needs: padding, icon, text and the close zone.</summary>
  private int CaptionWidth(IGraphics? g, IPlatformBackend? backend, TabPage page, Font font) {
    var text = g is not null ? g.MeasureText(page.Text, font) : backend!.MeasureText(page.Text, font);
    var width = (2 * this.ItemPadding.X) + text.Width;
    if (this.ImageList is { } images && page.ResolveImageIndex(images) >= 0)
      width += images.ImageSize.Width + _IconGap;
    if (this.ShowCloseButtons)
      width += _CloseZone;

    return width;
  }

  /// <summary>Whether the last arrangement needed the header scroll arrows (tabs overflow the strip).</summary>
  internal bool ShowsOverflowArrows => _overflow;

  /// <summary>The index of the leftmost tab currently shown in the header strip.</summary>
  internal int FirstVisibleTab => _firstVisibleTab;

  /// <inheritdoc/>
  protected override bool Focusable => true;

  /// <summary>Raises <see cref="SelectedIndexChanged"/>.</summary>
  protected virtual void OnSelectedIndexChanged(EventArgs e) => this.SelectedIndexChanged?.Invoke(this, e);

  /// <summary>The client rectangle beside the header strip that pages fill.</summary>
  private Rectangle GetContentArea() {
    var t = this.StripThickness;

    // Inset the page one pixel on the three control-edge sides, so the outer border ring stays on
    // the TabControl's own canvas instead of being hidden under the opaque page surface.
    return _alignment switch {
      TabAlignment.Top => new(1, t, Math.Max(0, this.Width - 2), Math.Max(0, this.Height - t - 1)),
      TabAlignment.Bottom => new(1, 1, Math.Max(0, this.Width - 2), Math.Max(0, this.Height - t - 1)),
      TabAlignment.Left => new(t, 1, Math.Max(0, this.Width - t - 1), Math.Max(0, this.Height - 2)),
      _ => new(1, 1, Math.Max(0, this.Width - t - 1), Math.Max(0, this.Height - 2)),
    };
  }

  /// <summary>Makes the selected page visible with up-to-date content-area bounds.</summary>
  private void ShowSelectedPage() {
    if (_selectedIndex < 0 || _selectedIndex >= this.TabPages.Count)
      return;

    var page = this.TabPages[_selectedIndex];
    page.Bounds = this.GetContentArea();
    page.Visible = true;
  }

  /// <inheritdoc/>
  private protected override void OnRealized(IControlPeer peer) {
    base.OnRealized(peer);

    // The theme (and with it the strip thickness) is only known now — refresh the page bounds
    // before the pages themselves realize.
    this.RefreshStripWidth();
    this.ArrangeTabs(null);
    for (var i = 0; i < this.TabPages.Count; ++i)
      this.TabPages[i].Bounds = this.GetContentArea();
  }

  /// <inheritdoc/>
  private protected override void OnUnrealized() {
    base.OnUnrealized();
    if (_extras is not { } extras)
      return;

    extras.TipTab = -1;
    extras.Tip?.Dispose(); // its timer and popup belong to the backend that just went away
    extras.Tip = null;
  }

  /// <summary>Re-applies the content-area bounds to every page — the tab control owns its pages'
  /// bounds, so the base Anchor/Dock engine is replaced wholesale. Each page then lays out its
  /// own children per their Anchor/Dock like any plain container.</summary>
  private protected override void OnLayout() {
    this.RefreshStripWidth();
    this.ArrangeTabs(null);
    for (var i = 0; i < this.TabPages.Count; ++i)
      this.TabPages[i].Bounds = this.GetContentArea();

    this.Invalidate();
  }

  /// <summary>A page's caption or icon changed: its tab may need another size, a side strip
  /// another width and a multiline strip another row count.</summary>
  internal void OnPageCaptionChanged() {
    if (this.IsRealized)
      this.PerformLayout();
    else
      this.Invalidate();
  }

  /// <summary>Called by <see cref="TabPageCollection.Insert(int, TabPage)"/> after the page joined the list at
  /// <paramref name="index"/>: the selected page stays selected (its index moves with it).</summary>
  internal void OnPageInserted(TabPage page, int index) {
    if (_selectedIndex < 0)
      _selectedIndex = 0;
    else if (index <= _selectedIndex)
      ++_selectedIndex;

    page.Visible = index == _selectedIndex;
    this.Controls.Add(page);
    this.PlaceAdoptedPage(page);
  }

  /// <summary>Called by <see cref="TabPageCollection.Add(TabPage)"/> after the page joined the list.</summary>
  internal void OnPageAdded(TabPage page) {
    this.OnPageAdopted(page, place: false);
    this.Controls.Add(page);
    // Placed once it is a child, so the page knows whether the tab control around it has its size yet
    // and does not take the content area of a default-sized one as its anchor baseline.
    this.PlaceAdoptedPage(page);
  }

  /// <summary>Selection and geometry bookkeeping for a page that just joined <see cref="TabPages"/> —
  /// shared by <see cref="TabPageCollection.Add(TabPage)"/> and the designer-style
  /// <c>Controls.Add(tabPage)</c> route.</summary>
  private void OnPageAdopted(TabPage page, bool place = true) {
    if (_selectedIndex < 0)
      _selectedIndex = 0;

    page.Visible = this.TabPages.Count - 1 == _selectedIndex;
    if (place)
      this.PlaceAdoptedPage(page);
  }

  /// <summary>Gives a new page its bounds: a realized control lays out again (the new tab can wrap a
  /// multiline strip into another row), an unrealized one hands the page its content area.</summary>
  private void PlaceAdoptedPage(TabPage page) {
    if (this.IsRealized)
      this.PerformLayout();
    else
      page.Bounds = this.GetContentArea();

    this.Invalidate();
  }

  /// <summary>
  /// Routes designer-style <c>Controls.Add(tabPage)</c> into <see cref="TabPages"/>, exactly like
  /// Windows Forms; anything that is not a <see cref="TabPage"/> is rejected — a tab control hosts
  /// pages only.
  /// </summary>
  /// <exception cref="InvalidOperationException">The child is not a <see cref="TabPage"/>.</exception>
  private protected override void OnChildAdded(Control child) {
    if (child is not TabPage page) {
      this.Controls.Remove(child);
      throw new InvalidOperationException(
          "Only TabPage instances can be added to a TabControl — add pages through TabPages or Controls.Add(tabPage), and put other controls onto a page.");
    }

    if (this.TabPages.IndexOf(page) < 0) {
      this.TabPages.Adopt(page);
      this.OnPageAdopted(page);
    }

    base.OnChildAdded(child);
  }

  /// <summary>Called by <see cref="TabPageCollection"/> after the page left the list at <paramref name="index"/>.</summary>
  internal void OnPageRemoved(TabPage page, int index) {
    this.Controls.Remove(page);
    page.Visible = true; // restore the page's stand-alone default
    if (_hotTab >= this.TabPages.Count)
      _hotTab = -1;

    var selected = index == _selectedIndex;
    var windowsForms = Application.FollowsWindowsForms;
    if (index < _selectedIndex)
      --_selectedIndex;
    else if (selected && windowsForms)
      this.SelectAfterRemoval();
    else if (selected) {
      _selectedIndex = Math.Min(index, this.TabPages.Count - 1);
      this.ShowSelectedPage();
    }

    _firstVisibleTab = Math.Clamp(_firstVisibleTab, 0, Math.Max(0, this.TabPages.Count - 1));
    if (this.IsRealized)
      this.PerformLayout(); // one tab fewer can drop a row of a multiline strip

    this.Invalidate();
    if (!selected || this.TabPages.Replacing)
      return;

    if (!windowsForms) {
      if (this.TabPages.Count > 0)
        this.OnSelectedIndexChanged(EventArgs.Empty);
      else
        this.TellBindings(nameof(this.SelectedIndex));
    } else if (this.IsRealized)
      this.TellSelected();
    else
      this.TellBindings(nameof(this.SelectedIndex));
  }

  /// <summary>
  /// The selected page is gone and the first one takes over, as Windows Forms has it, whose events tell of leaving no page (-1)
  /// and of selecting that one. Without a page there is nothing a handler could keep, so <c>Cancel</c> has no effect.
  /// </summary>
  private void SelectAfterRemoval() {
    var tell = this.IsRealized && !this.TabPages.Replacing;
    _selectedIndex = -1;
    if (tell)
      this.LeavePage(null, -1);

    _selectedIndex = this.TabPages.Count > 0 ? 0 : -1;
    if (tell)
      this.ConfirmPage(_selectedIndex);

    this.ShowSelectedPage();
  }

  /// <summary>
  /// Lays the tabs out: measures each tab's size along the strip (through the paint's graphics, or
  /// the backend outside a paint), applies <see cref="SizeMode"/> and <see cref="ItemSize"/>, wraps
  /// a <see cref="Multiline"/> strip into rows with the selected row next to the page — or flags a
  /// single overflowing row for the scroll arrows — and records every tab's rectangle. Reuses its
  /// lists, so a steady-state paint allocates nothing.
  /// </summary>
  private void ArrangeTabs(IGraphics? g) {
    _tabWidths.Clear();
    _tabRows.Clear();
    _tabRects.Clear();
    var count = this.TabPages.Count;
    var backend = this.Backend;
    if (count == 0 || (g is null && backend is null)) {
      _rowCount = 1;
      _overflow = false;
      return;
    }

    var font = this.Theme.DefaultFont;
    var sizeMode = this.SizeMode;
    var itemWidth = this.ItemSize.Width > 0 ? this.LogicalToDevice(this.ItemSize.Width) : 0;
    var fixedWidth = sizeMode == TabSizeMode.Fixed && itemWidth > 0;
    var widest = 0;
    for (var i = 0; i < count; ++i) {
      var flow = this.Vertical
          ? fixedWidth ? itemWidth : this.CaptionRowHeight
          : fixedWidth ? itemWidth : this.CaptionWidth(g, backend, this.TabPages[i], font);
      _tabWidths.Add(flow);
      widest = Math.Max(widest, flow);
    }

    if (sizeMode == TabSizeMode.Fixed && !fixedWidth)
      for (var i = 0; i < count; ++i)
        _tabWidths[i] = widest;

    // Rows: a single one that may overflow, or as many as a multiline strip needs to fit.
    var extent = this.FlowExtent;
    var multiline = this.Multiline;
    var row = 0;
    var used = 0;
    var total = 0;
    for (var i = 0; i < count; ++i) {
      var flow = _tabWidths[i];
      if (multiline && used > 0 && used + flow > extent) {
        ++row;
        used = 0;
      }

      _tabRows.Add(row);
      used += flow;
      total += flow;
    }

    _rowCount = row + 1;
    _overflow = !multiline && total > extent;
    if (!_overflow)
      _firstVisibleTab = 0;

    if (sizeMode == TabSizeMode.FillToRight && _rowCount > 1)
      this.StretchRows(extent);

    var thickness = this.LineThickness;
    var header = this.GetHeaderRect();
    var origin = this.Vertical ? header.X : header.Y;
    var outerFirst = _alignment is TabAlignment.Top or TabAlignment.Left; // the outermost row is painted first
    var selectedRow = _selectedIndex >= 0 && _selectedIndex < count ? _tabRows[_selectedIndex] : 0;
    var position = 0;
    var lastRow = 0;
    for (var i = 0; i < count; ++i) {
      if (i < _firstVisibleTab) {
        _tabRects.Add(Rectangle.Empty);
        continue;
      }

      var tabRow = _tabRows[i];
      if (tabRow != lastRow) {
        lastRow = tabRow;
        position = 0;
      }

      var distance = (tabRow - selectedRow + _rowCount) % _rowCount; // 0 = next to the page
      var line = outerFirst ? _rowCount - 1 - distance : distance;
      var cross = origin + (line * thickness);
      var flow = _tabWidths[i];
      _tabRects.Add(this.Vertical ? new(cross, position, thickness, flow) : new(position, cross, flow, thickness));
      position += flow;
    }
  }

  /// <summary>Spreads each row's leftover length over its tabs, so every row of the strip ends flush with it.</summary>
  private void StretchRows(int extent) {
    var count = _tabWidths.Count;
    for (var start = 0; start < count;) {
      var end = start;
      var used = 0;
      while (end < count && _tabRows[end] == _tabRows[start])
        used += _tabWidths[end++];

      var leftover = extent - used;
      var tabs = end - start;
      if (leftover > 0)
        for (var i = start; i < end; ++i)
          _tabWidths[i] += (leftover / tabs) + (i == end - 1 ? leftover % tabs : 0);

      start = end;
    }
  }

  /// <summary>The flow coordinate where the tab area ends (arrows start there when overflowing).</summary>
  private int TabStripEnd => _overflow ? Math.Max(0, this.FlowExtent - (2 * _ArrowWidth)) : this.FlowExtent;

  /// <summary>The tab under a client point, from the last arrangement; -1 for none.</summary>
  private int HitTestTab(Point p) {
    if (_overflow && this.FlowOf(p) >= this.TabStripEnd)
      return -1;

    for (var i = 0; i < _tabRects.Count; ++i)
      if (_tabRects[i].Contains(p))
        return i;

    return -1;
  }

  /// <summary>The flow coordinate (x horizontally, y vertically) of a header-strip point.</summary>
  private int FlowOf(Point p) => this.Vertical ? p.Y : p.X;

  /// <inheritdoc/>
  protected override void OnMouseDown(MouseEventArgs e) {
    this.HideTabTip();
    this.Focus();
    if (e.Button != MouseButtons.Left || !this.GetHeaderRect().Contains(e.Location))
      return;

    var flow = this.FlowOf(e.Location);
    if (_overflow && flow >= this.TabStripEnd) {
      var scrollForward = flow >= this.FlowExtent - _ArrowWidth;
      _firstVisibleTab = Math.Clamp(_firstVisibleTab + (scrollForward ? 1 : -1), 0, Math.Max(0, this.TabPages.Count - 1));
      this.ArrangeTabs(null);
      this.Invalidate();
      return;
    }

    var hit = this.HitTestTab(e.Location);
    if (hit < 0)
      return;

    if (this.ShowCloseButtons && CloseBox(this.TabRectOf(hit)).Contains(e.Location)) {
      this.CloseTab(hit);
      return;
    }

    this.SelectedIndex = hit;
  }

  /// <summary>The on-screen rectangle of a currently visible tab, or <see cref="Rectangle.Empty"/>.</summary>
  private Rectangle TabRectOf(int index) => index >= 0 && index < _tabRects.Count ? _tabRects[index] : Rectangle.Empty;

  /// <summary>The close-button glyph box at the trailing edge of a tab.</summary>
  private static Rectangle CloseBox(Rectangle tab) {
    if (tab.IsEmpty)
      return Rectangle.Empty;

    var x = tab.Right - _CloseZone + ((_CloseZone - _CloseGlyphSize) / 2);
    var y = tab.Y + ((tab.Height - _CloseGlyphSize) / 2);
    return new(x, y, _CloseGlyphSize, _CloseGlyphSize);
  }

  /// <summary>Fires the cancelable close for the tab and removes its page when nothing vetoes it.</summary>
  private void CloseTab(int index) {
    var page = this.TabPages[index];
    var closing = new TabPageCancelEventArgs(page, index);
    this.OnTabClosing(closing);
    if (closing.Cancel)
      return;

    this.TabPages.Remove(page);
    this.OnTabClosed(new TabPageEventArgs(page, index));
  }

  /// <inheritdoc/>
  protected override void OnMouseMove(MouseEventArgs e) {
    var hit = this.GetHeaderRect().Contains(e.Location) ? this.HitTestTab(e.Location) : -1;
    this.TrackTabTip(hit, e.Location);
    if (hit == _hotTab)
      return;

    _hotTab = hit;
    this.Invalidate();
  }

  /// <inheritdoc/>
  protected override void OnMouseLeave(EventArgs e) {
    this.HideTabTip();
    if (_hotTab < 0)
      return;

    _hotTab = -1;
    this.Invalidate();
  }

  // --- Tab tooltips ------------------------------------------------------------------------------

  /// <summary>Follows the pointer for <see cref="ShowToolTips"/>: entering another tab arms its tip.</summary>
  private void TrackTabTip(int hit, Point location) {
    if (_extras is not { ShowToolTips: true } extras || this.Backend is null)
      return;

    (extras.Tip ??= new(this, this.HoveredTabTip)).Location = location;
    if (hit == extras.TipTab)
      return;

    extras.TipTab = hit;
    extras.Tip.Arm();
  }

  /// <summary>The hovered tab's tip text, or <see langword="null"/> when there is nothing to show.</summary>
  private string? HoveredTabTip()
      => _extras is { ShowToolTips: true, TipTab: var tab } && tab >= 0 && tab < this.TabPages.Count
          && this.GetToolTipText(this.TabPages[tab]) is { Length: > 0 } text ? text : null;

  /// <summary>The tip of a page's tab: its <see cref="TabPage.ToolTipText"/>; override to give another.</summary>
  protected virtual string GetToolTipText(object item) => item is TabPage page ? page.ToolTipText : "";

  private void HideTabTip() {
    if (_extras is not { } extras)
      return;

    extras.TipTab = -1;
    extras.Tip?.Hide();
  }

  /// <inheritdoc/>
  protected override void OnKeyDown(KeyEventArgs e) {
    var count = this.TabPages.Count;
    var handled = true;
    switch (e.KeyCode) {
      case Keys.Tab when e.Control && count > 0:
        this.SelectedIndex = e.Shift
            ? (_selectedIndex - 1 + count) % count
            : (_selectedIndex + 1) % count;
        break;
      case Keys.Left when _selectedIndex > 0:
        this.SelectedIndex = _selectedIndex - 1;
        break;
      case Keys.Right when _selectedIndex < count - 1:
        this.SelectedIndex = _selectedIndex + 1;
        break;
      default:
        handled = false;
        break;
    }

    e.Handled = handled;
  }

  /// <inheritdoc/>
  /// <remarks>An owner-drawn strip tells its handler whether the selected tab holds a visible focus, so it
  /// is drawn again when the window starts or stops showing focus rectangles.</remarks>
  protected override void OnChangeUICues(UICuesEventArgs e) {
    base.OnChangeUICues(e);
    if (e.ChangeFocus && this.DrawMode == TabDrawMode.OwnerDrawFixed)
      this.Invalidate();
  }

  // --- Painting ----------------------------------------------------------------------------------

  /// <inheritdoc/>
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics;
    var theme = this.Theme;
    this.ArrangeTabs(g);
    var header = this.GetHeaderRect();
    var appearance = this.Appearance;
    var framed = appearance == TabAppearance.Normal;
    g.FillRectangle(theme.ControlBackground, new Rectangle(0, 0, this.Width, this.Height));
    if (framed) {
      g.FillRectangle(theme.HeaderBackground, header);
      this.PaintStripBorder(g, theme, header);
    }

    var stripEnd = this.TabStripEnd;
    if (_overflow)
      g.PushClip(this.Vertical
          ? new Rectangle(header.X, 0, header.Width, stripEnd)
          : new Rectangle(0, header.Y, stripEnd, header.Height));

    var ownerDrawn = this.DrawMode == TabDrawMode.OwnerDrawFixed;
    for (var i = 0; i < _tabRects.Count; ++i) {
      var tab = _tabRects[i];
      if (!tab.IsEmpty && (!_overflow || this.FlowOf(tab.Location) < stripEnd))
        this.PaintTab(g, theme, i, tab, appearance, ownerDrawn);
    }

    if (_overflow) {
      g.PopClip();
      this.PaintOverflowArrows(g, theme, header, stripEnd);
    }

    // The outer frame last, so a selected tab's top-edge fill cannot erase it — together with the
    // strip/page divider this gives the WinForms look of a bordered page well. Button strips have
    // no page well, as in Windows Forms.
    if (framed)
      g.DrawRectangle(theme.Border, new Rectangle(0, 0, this.Width, this.Height));
  }

  /// <summary>Draws the divider between the strip and the content, along the strip's content-facing edge.</summary>
  private void PaintStripBorder(IGraphics g, ITheme theme, Rectangle header) {
    switch (_alignment) {
      case TabAlignment.Top:
        g.DrawLine(theme.Border, 0, header.Bottom - 1, this.Width - 1, header.Bottom - 1);
        break;
      case TabAlignment.Bottom:
        g.DrawLine(theme.Border, 0, header.Y, this.Width - 1, header.Y);
        break;
      case TabAlignment.Left:
        g.DrawLine(theme.Border, header.Right - 1, 0, header.Right - 1, this.Height - 1);
        break;
      default:
        g.DrawLine(theme.Border, header.X, 0, header.X, this.Height - 1);
        break;
    }
  }

  /// <summary>The face of a button-style tab: the tab less a one-pixel margin all round, so neighbours stay apart.</summary>
  private static Rectangle ButtonFace(Rectangle tab) => new(tab.X + 1, tab.Y + 1, Math.Max(0, tab.Width - 3), Math.Max(0, tab.Height - 3));

  private void PaintTab(IGraphics g, ITheme theme, int index, Rectangle tab, TabAppearance appearance, bool ownerDrawn) {
    var active = index == _selectedIndex;
    var hot = index == _hotTab;
    Color back;
    Color ink;
    var normal = appearance == TabAppearance.Normal;
    if (normal) {
      if (active || hot)
        g.FillRectangle(theme.ControlBackground, tab);

      // Windows frames an owner-drawn tab after its WM_DRAWITEM, so a handler's background never covers the frame.
      if (!ownerDrawn)
        this.PaintTabFrame(g, theme, tab, active);

      back = active || hot ? theme.ControlBackground : theme.HeaderBackground;
      ink = active ? theme.ControlText : theme.HeaderText;
    } else {
      // Buttons are always raised; flat buttons show a frame only while pressed or hovered.
      var face = ButtonFace(tab);
      if (active)
        GlyphRenderer.DrawButtonFace(g, theme, face, this.Enabled, theme.SelectionBackground);
      else if (appearance == TabAppearance.Buttons || hot)
        GlyphRenderer.DrawButtonFace(g, theme, face, this.Enabled);

      if (appearance == TabAppearance.FlatButtons)
        this.PaintFlatDivider(g, theme, index, tab);

      back = active ? theme.SelectionBackground : theme.ControlBackground;
      ink = active ? theme.SelectionText : theme.ControlText;
    }

    if (hot && !active && this.HotTrack)
      ink = theme.Accent;

    if (ownerDrawn) {
      this.RaiseDrawItem(g, theme, index, tab, active, hot, ink, back);
      if (normal)
        this.PaintTabFrame(g, theme, tab, active);
    } else
      this.PaintTabContent(g, theme, index, tab, ink);

    if (this.ShowCloseButtons) {
      var box = CloseBox(tab);
      g.DrawLine(ink, box.Left, box.Top, box.Right, box.Bottom);
      g.DrawLine(ink, box.Left, box.Bottom, box.Right, box.Top);
    }
  }

  /// <summary>The border of a normal tab and, on the selected one, its accent.</summary>
  private void PaintTabFrame(IGraphics g, ITheme theme, Rectangle tab, bool active) {
    this.PaintTabBorder(g, theme, tab, active);
    if (active)
      g.FillRectangle(theme.Accent, this.AccentRect(tab));
  }

  /// <summary>The icon and caption of a tab the control paints itself.</summary>
  private void PaintTabContent(IGraphics g, ITheme theme, int index, Rectangle tab, Color ink) {
    var page = this.TabPages[index];
    var padding = this.ItemPadding.X;
    var textLeft = tab.X + padding;
    var imageIndex = page.ResolveImageIndex(this.ImageList);
    if (this.ImageList is { } images && imageIndex >= 0 && imageIndex < images.Count && this.Backend is { } backend) {
      var iconSize = images.SizeAt(backend.GetDpiScale());
      var iconTop = tab.Y + ((tab.Height - iconSize.Height) / 2);
      images.Draw(g, backend, theme, imageIndex, new Rectangle(textLeft, iconTop, iconSize.Width, iconSize.Height), this.Enabled ? ImageDrawState.Normal : ImageDrawState.Disabled);
      textLeft += iconSize.Width + _IconGap;
    }

    var textRight = tab.Right - padding - (this.ShowCloseButtons ? _CloseZone : 0);
    var textRect = new Rectangle(textLeft, tab.Y, textRight - textLeft, tab.Height);
    g.DrawText(page.Text, theme.DefaultFont, ink, textRect, ContentAlignment.MiddleLeft);
  }

  /// <summary>Hands a tab's content to <see cref="DrawItem"/>, clipped to the tab, through one reused argument instance.</summary>
  private void RaiseDrawItem(IGraphics g, ITheme theme, int index, Rectangle tab, bool active, bool hot, Color ink, Color back) {
    var state = active ? DrawItemState.Selected : DrawItemState.None;
    // Windows marks the tab ODS_FOCUS only while its window shows focus cues, that is once the keyboard was used.
    if (active && this.Focused && this.ShowFocusCues)
      state |= DrawItemState.Focus;
    if (hot && this.HotTrack)
      state |= DrawItemState.HotLight;
    if (!this.Enabled)
      state |= DrawItemState.Disabled;

    var args = this.Ensure().DrawArgs ??= new();
    g.PushClip(tab);
    try {
      this.OnDrawItem(args.Reset(g, theme, index, tab, state, this.Font, ink, back));
    } finally {
      g.PopClip();
      args.Release();
    }
  }

  /// <summary>The divider a flat-button strip draws after a tab that has a neighbour in its row.</summary>
  private void PaintFlatDivider(IGraphics g, ITheme theme, int index, Rectangle tab) {
    var next = index + 1;
    if (next >= _tabRects.Count || _tabRows[next] != _tabRows[index] || _tabRects[next].IsEmpty)
      return;

    if (this.Vertical)
      g.DrawLine(theme.Border, tab.X + _DividerInset, tab.Bottom - 1, tab.Right - 1 - _DividerInset, tab.Bottom - 1);
    else
      g.DrawLine(theme.Border, tab.Right - 1, tab.Y + _DividerInset, tab.Right - 1, tab.Bottom - 1 - _DividerInset);
  }

  /// <summary>Outlines one tab on the three edges that face away from the page, so every header reads as a
  /// tab rather than a flat label. The active tab additionally erases the strip/page divider beneath it, so
  /// it merges into the page well the way a selected WinForms tab does.</summary>
  private void PaintTabBorder(IGraphics g, ITheme theme, Rectangle tab, bool active) {
    var border = theme.Border;
    var right = tab.Right - 1;
    var bottom = tab.Bottom - 1;
    switch (_alignment) {
      case TabAlignment.Top:
        g.DrawLine(border, tab.X, tab.Y, right, tab.Y);
        g.DrawLine(border, tab.X, tab.Y, tab.X, bottom);
        g.DrawLine(border, right, tab.Y, right, bottom);
        if (active)
          g.DrawLine(theme.ControlBackground, tab.X + 1, bottom, right - 1, bottom);
        break;
      case TabAlignment.Bottom:
        g.DrawLine(border, tab.X, bottom, right, bottom);
        g.DrawLine(border, tab.X, tab.Y, tab.X, bottom);
        g.DrawLine(border, right, tab.Y, right, bottom);
        if (active)
          g.DrawLine(theme.ControlBackground, tab.X + 1, tab.Y, right - 1, tab.Y);
        break;
      case TabAlignment.Left:
        g.DrawLine(border, tab.X, tab.Y, tab.X, bottom);
        g.DrawLine(border, tab.X, tab.Y, right, tab.Y);
        g.DrawLine(border, tab.X, bottom, right, bottom);
        if (active)
          g.DrawLine(theme.ControlBackground, right, tab.Y + 1, right, bottom - 1);
        break;
      default: // Right
        g.DrawLine(border, right, tab.Y, right, bottom);
        g.DrawLine(border, tab.X, tab.Y, right, tab.Y);
        g.DrawLine(border, tab.X, bottom, right, bottom);
        if (active)
          g.DrawLine(theme.ControlBackground, tab.X, tab.Y + 1, tab.X, bottom - 1);
        break;
    }
  }

  /// <summary>The accent bar for the active tab, on the edge that faces the content area.</summary>
  private Rectangle AccentRect(Rectangle tab) => _alignment switch {
    TabAlignment.Top => new(tab.X, tab.Bottom - _UnderlineThickness, tab.Width, _UnderlineThickness),
    TabAlignment.Bottom => new(tab.X, tab.Y, tab.Width, _UnderlineThickness),
    TabAlignment.Left => new(tab.Right - _UnderlineThickness, tab.Y, _UnderlineThickness, tab.Height),
    _ => new(tab.X, tab.Y, _UnderlineThickness, tab.Height),
  };

  private void PaintOverflowArrows(IGraphics g, ITheme theme, Rectangle header, int stripEnd) {
    var (back, forward) = this.Vertical ? (GlyphDirection.Up, GlyphDirection.Down) : (GlyphDirection.Left, GlyphDirection.Right);
    Glyphs.PaintTriangle(g, theme.ControlText, this.ArrowGlyphRect(header, stripEnd), back);
    Glyphs.PaintTriangle(g, theme.ControlText, this.ArrowGlyphRect(header, stripEnd + _ArrowWidth), forward);
  }

  /// <summary>Centers an arrow glyph in the <see cref="_ArrowWidth"/> cell that begins at the given flow offset.</summary>
  private Rectangle ArrowGlyphRect(Rectangle header, int flowStart) {
    var glyphInset = (_ArrowWidth - _ArrowGlyphSize) / 2;
    return this.Vertical
        ? new(header.X + ((header.Width - _ArrowGlyphSize) / 2), flowStart + glyphInset, _ArrowGlyphSize, _ArrowGlyphSize)
        : new(flowStart + glyphInset, header.Y + ((header.Height - _ArrowGlyphSize) / 2), _ArrowGlyphSize, _ArrowGlyphSize);
  }
}

/// <summary>
/// The ordered set of pages owned by a <see cref="TabControl"/>. Adding a page parents it into the
/// tab control (realizing it immediately when the control is live); removing it tears its peer tree
/// down and hands the selection to a neighboring page.
/// </summary>
public sealed partial class TabPageCollection : IReadOnlyList<TabPage> {
  private readonly TabControl _owner;
  private readonly List<TabPage> _pages = [];

  internal TabPageCollection(TabControl owner) => _owner = owner;

  /// <summary>The number of pages.</summary>
  public int Count => _pages.Count;

  /// <summary>Whether a page is being put in another's place, so taking the old one out tells of no selection.</summary>
  internal bool Replacing { get; private set; }

  /// <summary>The page at the given index; assigning puts another page in its place (selected if the old one was).</summary>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> is not a page's.</exception>
  public TabPage this[int index] {
    get => _pages[index];
    set {
      ArgumentNullException.ThrowIfNull(value);
      var old = _pages[index];
      if (ReferenceEquals(old, value))
        return;

      var selected = _owner.SelectedIndex == index;
      this.Remove(value);
      index = Math.Min(index, _pages.Count);
      this.Replacing = true;
      try {
        this.Remove(old);
        this.Insert(index, value);
      } finally {
        this.Replacing = false;
      }

      if (selected)
        _owner.SelectedIndex = index;
    }
  }

  /// <summary>The first page named <paramref name="key"/> (ignoring case), or <see langword="null"/>.</summary>
  public TabPage? this[string? key] => this.IndexOfKey(key) is var index and >= 0 ? _pages[index] : null;

  /// <summary>Always <see langword="false"/>: pages can be added and removed.</summary>
  public bool IsReadOnly => false;

  /// <summary>The index of the page, or -1 when it is not part of this control.</summary>
  public int IndexOf(TabPage page) => _pages.IndexOf(page);

  /// <summary>Whether the page is one of this control's.</summary>
  public bool Contains(TabPage page) => _pages.Contains(page);

  /// <summary>The index of the first page named <paramref name="key"/> (ignoring case), or -1.</summary>
  public int IndexOfKey(string? key) {
    if (string.IsNullOrEmpty(key))
      return -1;
    for (var i = 0; i < _pages.Count; ++i)
      if (string.Equals(_pages[i].Name, key, StringComparison.OrdinalIgnoreCase))
        return i;
    return -1;
  }

  /// <summary>Whether a page is named <paramref name="key"/> (ignoring case).</summary>
  public bool ContainsKey(string? key) => this.IndexOfKey(key) >= 0;

  /// <summary>Appends a new page with the caption <paramref name="text"/>.</summary>
  public void Add(string text) => this.Add(new TabPage(text));

  /// <summary>Appends a new page named <paramref name="key"/> with the caption <paramref name="text"/>.</summary>
  public void Add(string key, string text) => this.Add(new TabPage(text) { Name = key });

  /// <summary>Appends a new page named <paramref name="key"/> with a caption and the icon at <paramref name="imageIndex"/>.</summary>
  public void Add(string key, string text, int imageIndex) => this.Add(new TabPage(text) { Name = key, ImageIndex = imageIndex });

  /// <summary>Appends a new page named <paramref name="key"/> with a caption and the icon keyed <paramref name="imageKey"/>.</summary>
  public void Add(string key, string text, string imageKey) => this.Add(new TabPage(text) { Name = key, ImageKey = imageKey });

  /// <summary>Puts <paramref name="page"/> at <paramref name="index"/> (the count appends it); the selected page stays selected.</summary>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> is negative or past the count.</exception>
  public void Insert(int index, TabPage page) {
    ArgumentNullException.ThrowIfNull(page);
    ArgumentOutOfRangeException.ThrowIfNegative(index);
    ArgumentOutOfRangeException.ThrowIfGreaterThan(index, _pages.Count);
    if (_pages.Contains(page))
      throw new ArgumentException("The page is already one of this control's pages.", nameof(page));

    _pages.Insert(index, page);
    _owner.OnPageInserted(page, index);
  }

  /// <summary>Inserts a new page with the caption <paramref name="text"/>.</summary>
  public void Insert(int index, string text) => this.Insert(index, new TabPage(text));

  /// <summary>Inserts a new page named <paramref name="key"/> with the caption <paramref name="text"/>.</summary>
  public void Insert(int index, string key, string text) => this.Insert(index, new TabPage(text) { Name = key });

  /// <summary>Inserts a new page named <paramref name="key"/> with a caption and the icon at <paramref name="imageIndex"/>.</summary>
  public void Insert(int index, string key, string text, int imageIndex) => this.Insert(index, new TabPage(text) { Name = key, ImageIndex = imageIndex });

  /// <summary>Inserts a new page named <paramref name="key"/> with a caption and the icon keyed <paramref name="imageKey"/>.</summary>
  public void Insert(int index, string key, string text, string imageKey) => this.Insert(index, new TabPage(text) { Name = key, ImageKey = imageKey });

  /// <summary>Appends a page; the first page added becomes the selected one.</summary>
  public void Add(TabPage page) {
    ArgumentNullException.ThrowIfNull(page);
    _pages.Add(page);
    _owner.OnPageAdded(page);
  }

  /// <summary>Registers a page that arrived through <c>Controls.Add(tabPage)</c> — it is already a
  /// child control, so only the page list itself needs the entry.</summary>
  internal void Adopt(TabPage page) => _pages.Add(page);

  /// <summary>Appends several pages in order.</summary>
  public void AddRange(params TabPage[] pages) {
    ArgumentNullException.ThrowIfNull(pages);
    foreach (var page in pages)
      this.Add(page);
  }

  /// <summary>Removes a page, disposing its peer tree. Returns whether it was present.</summary>
  public bool Remove(TabPage page) {
    var index = _pages.IndexOf(page);
    if (index < 0)
      return false;

    _pages.RemoveAt(index);
    _owner.OnPageRemoved(page, index);
    return true;
  }

  /// <summary>Removes the page at <paramref name="index"/>, as <see cref="Remove"/> does.</summary>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> is not a page's.</exception>
  public void RemoveAt(int index) => this.Remove(_pages[index]);

  /// <summary>Removes the first page named <paramref name="key"/> (ignoring case), if there is one.</summary>
  public void RemoveByKey(string? key) {
    var index = this.IndexOfKey(key);
    if (index >= 0)
      this.RemoveAt(index);
  }

  /// <summary>Removes every page.</summary>
  public void Clear() {
    while (_pages.Count > 0)
      this.Remove(_pages[^1]);
  }

  /// <inheritdoc/>
  public IEnumerator<TabPage> GetEnumerator() => _pages.GetEnumerator();

  IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();
}
