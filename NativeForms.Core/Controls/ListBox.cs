using System.Collections;
using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.ComponentModel;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// An owner-drawn list painted in the native theme, with optional per-item icons, wheel/keyboard
/// scrolling and the full set of WinForms selection modes (<see cref="SelectionMode"/>). Items are
/// arbitrary objects; their text and icon are produced by reflection-free selector delegates, so
/// binding stays trim/AOT-safe.
/// </summary>
[DesignerCategory("Common controls")]
public partial class ListBox : ListControl {
  /// <summary>The Windows Forms default of 120×96.</summary>
  protected override Size DefaultSize => new(120, 96);

  /// <inheritdoc/>
  private protected override AccessibleRole DefaultAccessibleRole => AccessibleRole.List;

  private const int _IconGap = 4;

  /// <summary>Painted only while there are more rows than fit; null-object until then.</summary>
  private readonly RowScrollBar _scrollBar = new();

  /// <summary>The selected row indices, always kept sorted ascending.</summary>
  private readonly List<int> _selectedIndices = [];

  private int _focusedIndex = -1;
  private int _anchorIndex = -1;
  private int _topIndex;
  private int? _itemHeight;

  /// <summary>An unset <see cref="Control.BackColor"/> resolves to the theme's field background —
  /// the list is an editable-field surface, like the WinForms per-control default.</summary>
  private protected override Color FallbackBackColor => this.Theme.FieldBackground;

  /// <inheritdoc/>
  private protected override bool UsesFieldColors => true;

  /// <summary>Creates a list box.</summary>
  public ListBox() => this.Items.ListChanged += this.OnItemsListChanged;

  /// <summary>Produces the display text for an item. Defaults to <c>ToString()</c>.</summary>
  public override Func<object?, string> DisplaySelector {
    get => field;
    set {
      field = value ?? (static item => item?.ToString() ?? string.Empty);
      var resorted = false;
      if (_extras is { } extras) {
        extras.WidestRow = -1;
        if (extras.Sorted) {
          this.SortItems(); // the order is by display text, so new text is a new order
          resorted = true;
        }
      }

      if (_native is { } peer && !resorted)
        this.PushNativeItems(peer); // the widget shows its own copy of the texts

      this.Invalidate();
    }
  } = static item => item?.ToString() ?? string.Empty;

  /// <inheritdoc/>
  internal override bool ItemsSorted => this.Sorted;

  /// <inheritdoc/>
  protected override bool AllowSelection => this.SelectionMode != SelectionMode.None;

  /// <summary>Optional selector producing an icon for an item; <see langword="null"/> for none.</summary>
  public Func<object?, IImage?>? ImageSelector {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      if (_extras is { } extras)
        extras.WidestRow = -1;

      this.ReconsiderPromotion(); // per-item icons are what a stock list cannot show
      this.Invalidate();
    }
  }

  /// <summary>
  /// The pixel height of a row. Defaults to the theme row height. In a
  /// <see cref="DrawMode.OwnerDrawVariable"/> list it is the height <see cref="MeasureItem"/> starts
  /// from, so changing it measures every item again.
  /// </summary>
  public virtual int ItemHeight {
    get => _itemHeight ?? this.Theme.RowHeight;
    set {
      _itemHeight = Math.Max(1, value);
      _extras?.Heights?.Reset(this.Items.Count);
      if (_extras is { } extras)
        extras.WidestRow = -1;
      this.ReconsiderPromotion(); // a stock list lays rows out at its own height
      this.Invalidate();
    }
  }

  /// <summary>How the user selects items. Changing the mode clears the selection. With
  /// <see cref="ControlBehavior.WindowsForms"/> it raises no selection event, and only <see cref="SelectionMode.None"/> clears the
  /// selection, while <see cref="SelectionMode.One"/> keeps its first row.</summary>
  public SelectionMode SelectionMode {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      if (Application.FollowsWindowsForms) {
        var kept = value switch { SelectionMode.None => 0, SelectionMode.One => 1, _ => int.MaxValue };
        if (_selectedIndices.Count > kept) {
          _selectedIndices.RemoveRange(kept, _selectedIndices.Count - kept);
          this.TellBindingsOfSelection();
        }

        _native?.SetSelectedIndex(this.SelectedIndex);
        this.Invalidate();
      } else
        this.FinishSelectionGesture(this.ClearSelectionCore());
      this.ReconsiderPromotion(); // only the single-selection mode maps onto a stock list
    }
  } = SelectionMode.One;

  /// <summary>
  /// The first selected index, or -1 for none. Setting it replaces the whole selection with the
  /// one item (in <see cref="SelectionMode.None"/> it only moves the caret).
  /// </summary>
  public override int SelectedIndex {
    get => _selectedIndices.Count > 0 ? _selectedIndices[0] : -1;
    set {
      var clamped = value < -1 || value >= this.Items.Count ? -1 : value;
      if (clamped >= 0) {
        _focusedIndex = clamped;
        _anchorIndex = clamped;
        this.EnsureVisible(clamped);
      }

      if (this.SelectionMode == SelectionMode.None)
        return;

      this.FinishSelectionGesture(clamped < 0 ? this.ClearSelectionCore() : this.SelectOnlyCore(clamped));
    }
  }

  /// <summary>The selected row indices, sorted ascending; empty for none. <c>Add</c>, <c>Remove</c> and
  /// <c>Clear</c> select and deselect rows, as WinForms' <c>SelectedIndexCollection</c>.</summary>
  public SelectedIndexCollection SelectedIndices => this.SelectedItems.Indices;

  /// <summary>The selected items, in index order; a live view over <see cref="SelectedIndices"/>. <c>Add</c>,
  /// <c>Remove</c> and <c>Clear</c> select and deselect them, as WinForms' <c>SelectedObjectCollection</c>.</summary>
  public SelectedObjectCollection SelectedItems => field ??= new(this);

  /// <summary>The first selected item, or <see langword="null"/>. An object that is not in the list selects none, or with <see cref="ControlBehavior.WindowsForms"/> leaves the selection alone.</summary>
  public object? SelectedItem {
    get {
      var index = this.SelectedIndex;
      return index >= 0 ? this.Items[index] : null;
    }
    set {
      var index = value is null ? -1 : this.Items.IndexOf(value);
      if (value is null || index >= 0 || !Application.FollowsWindowsForms)
        this.SelectedIndex = index;
    }
  }

  /// <summary>The caret row keyboard navigation operates on — independent of the selection in the
  /// multi modes — or -1 before any interaction.</summary>
  /// <remarks>A promoted list has one selection and one caret, and the platform keeps them together.</remarks>
  public int FocusedIndex => _native is null ? _focusedIndex : this.SelectedIndex;

  /// <summary>
  /// The index of the first visible row (scroll position); in a <see cref="MultiColumn"/> list the first item of the
  /// first visible column. Setting it scrolls there, as far as the rows reach: the last row stays at the bottom.
  /// Set before the list is shown, it opens scrolled there.
  /// </summary>
  public int TopIndex {
    get => _native is { } peer ? peer.GetTopIndex() : _topIndex;
    set {
      value = Math.Max(0, value);
      if (_native is { } peer) {
        peer.SetTopIndex(value);
        return;
      }

      _topIndex = value;
      if (!this.IsRealized)
        return;

      this.ClampScroll();
      this.Invalidate();
    }
  }

  /// <summary>What <see cref="FindString(string?)"/> and <see cref="FindStringExact(string?)"/> return when no item matches.</summary>
  public const int NoMatches = -1;

  /// <summary>
  /// The index of the first item whose display text starts with <paramref name="s"/>, compared without regard to
  /// case; <see cref="NoMatches"/> when none does or <paramref name="s"/> is <see langword="null"/>.
  /// </summary>
  public int FindString(string? s) => this.FindString(s, -1);

  /// <summary>
  /// The index of the first item after <paramref name="startIndex"/> whose display text starts with
  /// <paramref name="s"/>, compared without regard to case. The search wraps past the last item to the first and
  /// ends at <paramref name="startIndex"/>; -1 starts at the top.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">The list has items and <paramref name="startIndex"/> is below -1 or not below their count.</exception>
  public int FindString(string? s, int startIndex) => this.FindItem(s, startIndex, exact: false);

  /// <summary>
  /// The index of the first item whose display text is <paramref name="s"/>, compared without regard to case;
  /// <see cref="NoMatches"/> when none is or <paramref name="s"/> is <see langword="null"/>.
  /// </summary>
  public int FindStringExact(string? s) => this.FindStringExact(s, -1);

  /// <summary>
  /// The index of the first item after <paramref name="startIndex"/> whose display text is <paramref name="s"/>,
  /// compared without regard to case, wrapping like <see cref="FindString(string?, int)"/>.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">The list has items and <paramref name="startIndex"/> is below -1 or not below their count.</exception>
  public int FindStringExact(string? s, int startIndex) => this.FindItem(s, startIndex, exact: true);

  /// <summary>
  /// Opens a batch of <see cref="ListControl.Items"/> changes. The list repaints at the next frame however many
  /// items changed in between, so there is nothing to hold back; the pair is there so a batch reads the same as in
  /// WinForms.
  /// </summary>
  public void BeginUpdate() { }

  /// <summary>Closes a batch opened by <see cref="BeginUpdate"/>.</summary>
  public void EndUpdate() { }

  private IListBoxPeer? _native;
  private bool? _nativeOffered;


  /// <summary>Whether this list is currently rendered by a real platform widget.</summary>
  public override bool IsNativeWidget => _native is not null;

  /// <summary>
  /// Whether the current property values are all expressible by a platform list. A stock list shows
  /// rows of plain text at its own row height and carries one selection, so per-item icons, a custom
  /// <see cref="ItemHeight"/>, every multi-selection mode, owner drawing (<see cref="DrawMode"/>), columns,
  /// a horizontal or always-visible scroll bar, partial rows, unexpanded tabs and a missing border keep
  /// the painter.
  /// </summary>
  /// <remarks>
  /// A subclass that paints anything of its own into a row — a check box, a badge — must override this
  /// to <see langword="false"/>: a platform list has no idea the extra content exists and would drop it
  /// silently. <see cref="CheckedListBox"/> is the one in this library.
  /// </remarks>
  private protected virtual bool IsNativeEligible
      => this.SelectionMode == SelectionMode.One
      && this.ImageSelector is null
      && _itemHeight is null
      && this.AppearanceIsNativeEligible;

  /// <summary>What <see cref="IsNativeWidget"/> would be if the peer were built right now.</summary>
  private bool WouldBeNative
      => (this.UseNativeWidget ?? Application.PreferNativeWidgets) && this.IsNativeEligible && (_nativeOffered ?? true);

  /// <inheritdoc/>
  private protected override IControlPeer CreatePeer(IPlatformBackend backend) {
    if ((this.UseNativeWidget ?? Application.PreferNativeWidgets) && this.IsNativeEligible) {
      var offered = backend.CreateListBox();
      _nativeOffered = offered is not null;
      if (offered is { } peer) {
        _native = peer;
        this.PushNativeItems(peer);
        if (_topIndex > 0)
          peer.SetTopIndex(_topIndex);
        peer.SelectionChanged += this.OnNativeSelectionChanged;
        peer.ItemActivated += this.OnNativeItemActivated;
        return peer;
      }
    }

    return base.CreatePeer(backend);
  }

  /// <inheritdoc/>
  private protected override void OnUnrealized() {
    if (_native is { } peer) {
      peer.SelectionChanged -= this.OnNativeSelectionChanged;
      peer.ItemActivated -= this.OnNativeItemActivated;
      _native = null;
    }

    base.OnUnrealized();
  }

  /// <summary>Re-realizes the control when a property change crossed the eligibility line.</summary>
  private void ReconsiderPromotion() {
    if (this.IsNativeWidget != this.WouldBeNative)
      this.RerealizePeer();
  }

  /// <summary>Renders every item through <see cref="DisplaySelector"/> and hands the list over whole.</summary>
  private void PushNativeItems(IListBoxPeer peer) {
    var count = this.Items.Count;
    var texts = count == 0 ? [] : new string[count];
    for (var i = 0; i < count; ++i)
      texts[i] = this.DisplaySelector(this.Items[i]) ?? string.Empty;

    peer.SetItems(texts, this.SelectedIndex);
  }

  /// <summary>The widget's selection moved; mirror it through the same path a click takes.</summary>
  private void OnNativeSelectionChanged(object? sender, EventArgs e) {
    if (_native is not { } peer)
      return;

    var index = peer.GetSelectedIndex();
    this.FinishSelectionGesture(index < 0 ? this.ClearSelectionCore() : this.SelectOnlyCore(index));
  }

  /// <summary>
  /// A row was double-clicked or activated with Enter. Both platforms fold those into one activation,
  /// and the owner-drawn list reports the same thing as a double click, so that is what is raised.
  /// </summary>
  private void OnNativeItemActivated(object? sender, EventArgs e)
      => this.RaiseMouseDoubleClick(new(MouseButtons.Left, 2, 0, 0, 0));

  /// <summary>Raised once per gesture when the set of selected indices changes.</summary>
  public event EventHandler? SelectedIndexChanged;


  /// <summary>
  /// Replaces the items from a sequence and resolves <paramref name="displayMember"/> to an accessor at
  /// compile time, so the Windows Forms shape — a data source plus a member <em>name</em> — works
  /// without reflection.
  /// </summary>
  /// <remarks>
  /// The name goes through the lookup the <c>[Bindable]</c> generator emitted on <typeparamref name="T"/>.
  /// A name the type does not have throws here, at the call, rather than yielding blank rows later.
  /// </remarks>
  /// <typeparam name="T">The item type, which must carry <c>[Bindable]</c>.</typeparam>
  /// <param name="items">The items to show.</param>
  /// <param name="displayMember">The property whose value is displayed, or <see langword="null"/>.</param>
  /// <exception cref="ArgumentException">The named member is not a public readable property of <typeparamref name="T"/>.</exception>
  public void SetDataSource<T>(IEnumerable<T> items, string? displayMember = null)
      where T : IBindableMembers {
    ArgumentNullException.ThrowIfNull(items);

    if (displayMember is not null) {
      var accessor = BindableMembers.Require<T>(displayMember, nameof(displayMember));
      this.DisplaySelector = item => accessor(item)?.ToString() ?? string.Empty;
    }

    this.Items.Clear();
    foreach (var item in items)
      this.Items.Add(item);
  }

  /// <inheritdoc/>
  protected override bool Focusable => true;

  /// <summary>The number of fully visible rows below <see cref="TopIndex"/>; for a
  /// <see cref="MultiColumn"/> list, the items of the fully visible columns.</summary>
  protected int VisibleRowCount {
    get {
      var layout = this.ComputeLayout();
      return layout.MultiColumn
          ? layout.RowsPerColumn * layout.VisibleColumns
          : this.RowsFitting(_topIndex, layout.ClientHeight);
    }
  }

  /// <summary>The width the rows have, which is the control's less whatever the bar takes.</summary>
  protected int ContentWidth => this.ComputeLayout().ClientWidth;

  /// <summary>Whether the row at the given index is selected.</summary>
  public bool GetSelected(int index) => _selectedIndices.BinarySearch(index) >= 0;

  /// <summary>
  /// Selects or deselects the row at the given index without touching the rest of the selection —
  /// the programmatic sibling of the multi-selection gestures, raising
  /// <see cref="SelectedIndexChanged"/> at most once per call. In <see cref="SelectionMode.One"/>
  /// selecting a row replaces the previous selection.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">The index is out of range.</exception>
  /// <exception cref="ArgumentException"><see cref="SelectionMode"/> is <see cref="SelectionMode.None"/>.</exception>
  public void SetSelected(int index, bool value) {
    ArgumentOutOfRangeException.ThrowIfNegative(index);
    ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, this.Items.Count);
    if (this.SelectionMode == SelectionMode.None)
      throw new ArgumentException("SetSelected cannot be used while SelectionMode is None.");

    var selected = this.GetSelected(index);
    var changed = value
        ? this.SelectionMode == SelectionMode.One ? this.SelectOnlyCore(index) : !selected && this.ToggleCore(index)
        : selected && this.ToggleCore(index);
    this.FinishSelectionGesture(changed);
  }

  /// <summary>Deselects every row, raising <see cref="SelectedIndexChanged"/> once when anything
  /// was selected.</summary>
  public void ClearSelected() => this.FinishSelectionGesture(this.ClearSelectionCore());

  /// <summary>The index of the row at the given client coordinates, or -1 for none.</summary>
  public int IndexFromPoint(int x, int y) {
    if (x < 0 || x >= this.Width || y < 0 || y >= this.Height)
      return -1;

    // The widget lays its own rows out, so it is the only honest source of this once promoted.
    if (_native is { } peer)
      return peer.IndexFromPoint(x, y);

    // A press on a bar is not a press on the row behind it.
    var layout = this.ComputeLayout();
    if (x >= layout.ClientWidth || y >= layout.ClientHeight)
      return -1;

    var count = this.Items.Count;
    if (layout.MultiColumn) {
      var row = y / this.ItemHeight;
      if (row >= layout.RowsPerColumn)
        return -1;

      var index = _topIndex + (x / this.EffectiveColumnWidth * layout.RowsPerColumn) + row;
      return index < count ? index : -1;
    }

    this.EnsureMeasured(null);
    var top = 0;
    for (var i = _topIndex; i < count; ++i) {
      top += this.RowHeightAt(i);
      if (y < top)
        return i;
    }

    return -1;
  }

  /// <summary>Raises <see cref="SelectedIndexChanged"/>.</summary>
  /// <remarks>After <see cref="ListControl.SelectedValueChanged"/>, as in WinForms; a bound <see cref="BindingSource"/> has moved along by then.</remarks>
  protected override void OnSelectedIndexChanged(EventArgs e) {
    base.OnSelectedIndexChanged(e);
    this.SelectedIndexChanged?.Invoke(this, e);
  }

  /// <inheritdoc/>
  internal override void ForgetSelection() => _selectedIndices.Clear();

  /// <summary>
  /// The text of the selected item, or the assigned text without one. Assigning selects the first item with that text,
  /// ignoring case, as in WinForms.
  /// </summary>
  public override string Text {
    get => this.SelectionMode != SelectionMode.None && this.SelectedIndex is >= 0 and var index ? this.GetItemText(this.Items[index]) : base.Text;
    set {
      base.Text = value;
      if (this.SelectionMode == SelectionMode.None || this.SelectedIndex is >= 0 and var index && this.GetItemText(this.Items[index]) == value)
        return;

      for (var i = 0; i < this.Items.Count; ++i)
        if (string.Equals(this.GetItemText(this.Items[i]), value, StringComparison.CurrentCultureIgnoreCase)) {
          this.SelectedIndex = i;
          return;
        }
    }
  }

  /// <summary>
  /// Reacts to a mutation of <see cref="ListControl.Items"/>: keeps the selection, caret and anchor pointing at
  /// the same items (pruning what vanished; clearing the list raises no selection event), clamps the scroll position and repaints. Subclasses
  /// override to keep parallel per-item state aligned, then call the base.
  /// </summary>
  protected virtual void OnItemsChanged(ListChangedEventArgs e) {
    var count = this.Items.Count;
    var changed = false;
    var silent = false;
    this.ApplyToExtras(e);
    switch (e.ChangeType) {
      case ListChangeType.Moved: {
          // The same items stay selected; only their indices shift between the two ends of the move.
          for (var i = 0; i < _selectedIndices.Count; ++i)
            _selectedIndices[i] = MovedIndex(_selectedIndices[i], e.OldIndex, e.Index);

          _selectedIndices.Sort();
          _focusedIndex = MovedIndex(_focusedIndex, e.OldIndex, e.Index);
          _anchorIndex = MovedIndex(_anchorIndex, e.OldIndex, e.Index);
          break;
        }

      case ListChangeType.Added: {
          var pos = _selectedIndices.BinarySearch(e.Index);
          for (var i = pos >= 0 ? pos : ~pos; i < _selectedIndices.Count; ++i)
            ++_selectedIndices[i];

          if (_focusedIndex >= e.Index)
            ++_focusedIndex;
          if (_anchorIndex >= e.Index)
            ++_anchorIndex;
          break;
        }

      case ListChangeType.Removed: {
          var pos = _selectedIndices.BinarySearch(e.Index);
          var wasSelected = pos >= 0;
          if (wasSelected) {
            _selectedIndices.RemoveAt(pos);
            changed = this.TellsOfChanges;
            silent = !changed;
          }

          for (var i = wasSelected ? pos : ~pos; i < _selectedIndices.Count; ++i)
            --_selectedIndices[i];

          // Single-selection keeps a row selected: the neighbor takes over when the selected row vanishes.
          if (wasSelected && this.SelectionMode == SelectionMode.One && count > 0 && !Application.FollowsWindowsForms)
            _selectedIndices.Add(Math.Min(e.Index, count - 1));

          if (_focusedIndex > e.Index)
            --_focusedIndex;
          else if (_focusedIndex >= count)
            _focusedIndex = count - 1;

          if (_anchorIndex > e.Index)
            --_anchorIndex;
          else if (_anchorIndex >= count)
            _anchorIndex = count - 1;
          break;
        }

      case ListChangeType.Reset: {
          while (_selectedIndices.Count > 0 && _selectedIndices[^1] >= count) {
            _selectedIndices.RemoveAt(_selectedIndices.Count - 1);
            changed = count > 0; // cleared: no event
            silent = !changed;
          }

          if (_focusedIndex >= count)
            _focusedIndex = count - 1;
          if (_anchorIndex >= count)
            _anchorIndex = count - 1;
          break;
        }

      case ListChangeType.Replaced:
        changed = _selectedIndices.BinarySearch(e.Index) >= 0
          && (Application.FollowsWindowsForms ? this.IsRealized : !Equals(e.OldItem, this.Items[e.Index]));
        break;
    }

    // The widget holds its own copy of the list, so any structural change re-sends it whole — but a
    // whole-list sort re-sends it once at the end rather than once per move.
    if (_native is { } peer && _extras is not { Sorting: true })
      this.PushNativeItems(peer);

    this.ClampScroll();
    this.Invalidate();
    if (silent)
      this.TellBindingsOfSelection();
    if (changed)
      this.OnSelectedIndexChanged(EventArgs.Empty);
  }

  private void OnItemsListChanged(object? sender, ListChangedEventArgs e) {
    this.OnItemsChanged(e);
    this.PlaceSorted(e);
  }

  /// <summary>Where an index ends up when the item at <paramref name="from"/> moves to <paramref name="to"/>.</summary>
  internal static int MovedIndex(int index, int from, int to)
      => index == from ? to
      : from < to && index > from && index <= to ? index - 1
      : to < from && index >= to && index < from ? index + 1
      : index;

  // --- Selection core: mutate the sorted index list, report whether anything changed ----------

  private bool ClearSelectionCore() {
    if (_selectedIndices.Count == 0)
      return false;

    _selectedIndices.Clear();
    return true;
  }

  private bool SelectOnlyCore(int index) {
    if (_selectedIndices.Count == 1 && _selectedIndices[0] == index)
      return false;

    _selectedIndices.Clear();
    _selectedIndices.Add(index);
    return true;
  }

  private bool ToggleCore(int index) {
    var pos = _selectedIndices.BinarySearch(index);
    if (pos >= 0)
      _selectedIndices.RemoveAt(pos);
    else
      _selectedIndices.Insert(~pos, index);

    return true;
  }

  private bool SelectRangeCore(int from, int to) {
    var low = Math.Min(from, to);
    var high = Math.Max(from, to);
    if (_selectedIndices.Count == high - low + 1 && _selectedIndices[0] == low && _selectedIndices[^1] == high)
      return false; // sorted and contiguous, so endpoints + count identify the range

    _selectedIndices.Clear();
    for (var i = low; i <= high; ++i)
      _selectedIndices.Add(i);

    return true;
  }

  /// <summary>Ends a user gesture: one repaint and at most one <see cref="SelectedIndexChanged"/>.</summary>
  private void FinishSelectionGesture(bool changed) {
    if (!changed)
      return;

    _native?.SetSelectedIndex(this.SelectedIndex);
    this.Invalidate();
    this.OnSelectedIndexChanged(EventArgs.Empty);
  }

  /// <inheritdoc/>
  protected override void OnMouseDown(MouseEventArgs e) {
    this.Focus();
    if (e.Button != MouseButtons.Left)
      return;

    if (_native is null && this.MouseDownOnBars(this.ComputeLayout(), e.Location))
      return;

    var row = this.IndexFromPoint(e.X, e.Y);
    if (row < 0)
      return;

    _focusedIndex = row;
    switch (this.SelectionMode) {
      case SelectionMode.None:
        this.Invalidate();
        break;

      case SelectionMode.One:
        _anchorIndex = row;
        this.FinishSelectionGesture(this.SelectOnlyCore(row));
        break;

      case SelectionMode.MultiSimple:
        _anchorIndex = row;
        this.FinishSelectionGesture(this.ToggleCore(row));
        break;

      case SelectionMode.MultiExtended when e.Shift:
        if (_anchorIndex < 0)
          _anchorIndex = row;

        this.FinishSelectionGesture(this.SelectRangeCore(_anchorIndex, row));
        break;

      case SelectionMode.MultiExtended when e.Control:
        _anchorIndex = row;
        this.FinishSelectionGesture(this.ToggleCore(row));
        break;

      case SelectionMode.MultiExtended:
        _anchorIndex = row;
        this.FinishSelectionGesture(this.SelectOnlyCore(row));
        break;
    }
  }

  /// <inheritdoc/>
  protected override void OnMouseWheel(MouseEventArgs e) {
    // A multi-column list scrolls sideways, a column a notch, as its scroll bar does.
    var layout = this.ComputeLayout();
    if (layout.MultiColumn ? layout.Columns <= layout.VisibleColumns : this.MaxTopIndex(layout.ClientHeight) == 0) {
      base.OnMouseWheel(e); // nothing to scroll here: the container's turn
      return;
    }

    if (layout.MultiColumn)
      _topIndex -= Math.Sign(e.Delta) * layout.RowsPerColumn;
    else
      _topIndex -= Math.Sign(e.Delta) * 3;

    this.ClampScroll();
    this.Invalidate();
  }

  /// <inheritdoc/>
  protected override void OnMouseMove(MouseEventArgs e) {
    if (_scrollBar.IsDragging) {
      var layout = this.ComputeLayout();
      var count = this.Items.Count;
      _topIndex = _scrollBar.Drag(this.VerticalStrip(layout), count, count - this.MaxTopIndex(layout.ClientHeight), e.Y);
      this.ClampScroll();
      this.Invalidate();
    } else if (_extras?.HorizontalBar is { IsDragging: true } bar) {
      var layout = this.ComputeLayout();
      var (units, visible, _) = this.HorizontalUnits(layout);
      this.ScrollHorizontally(layout, bar.Drag(this.HorizontalStrip(layout), units, visible, e.X));
    }
  }

  /// <inheritdoc/>
  protected override void OnMouseUp(MouseEventArgs e) {
    _scrollBar.Release();
    _extras?.HorizontalBar?.Release();
  }

  /// <inheritdoc/>
  protected override void OnGotFocus(EventArgs e) {
    base.OnGotFocus(e);
    if (this.IsOwnerDrawn)
      this.Invalidate(); // the focused row's state changes
  }

  /// <inheritdoc/>
  protected override void OnLostFocus(EventArgs e) {
    base.OnLostFocus(e);
    if (this.IsOwnerDrawn)
      this.Invalidate();
  }

  /// <inheritdoc/>
  protected override void OnKeyDown(KeyEventArgs e) {
    if (e.IsWidgetKey)
      return; // the platform widget moves its own selection

    var mode = this.SelectionMode;
    var count = this.Items.Count;

    if (e.KeyCode == Keys.Space && mode is SelectionMode.MultiSimple or SelectionMode.MultiExtended) {
      if (_focusedIndex >= 0 && _focusedIndex < count) {
        _anchorIndex = _focusedIndex;
        this.FinishSelectionGesture(this.ToggleCore(_focusedIndex));
      }

      e.Handled = true;
      return;
    }

    var columnStep = this.MultiColumn ? this.ComputeLayout().RowsPerColumn : 0;
    var target = e.KeyCode switch {
      Keys.Right when columnStep > 0 => Math.Min(count - 1, _focusedIndex + columnStep),
      Keys.Left when columnStep > 0 => Math.Max(0, _focusedIndex - columnStep),
      Keys.Down => Math.Min(count - 1, _focusedIndex + 1),
      Keys.Up => Math.Max(0, _focusedIndex - 1),
      Keys.Home => 0,
      Keys.End => count - 1,
      Keys.PageDown => Math.Min(count - 1, _focusedIndex + this.VisibleRowCount),
      Keys.PageUp => Math.Max(0, _focusedIndex - this.VisibleRowCount),
      _ => -2,
    };
    if (target == -2)
      return;

    e.Handled = true;
    if (target >= 0 && target < count)
      this.MoveCaret(target, e.Shift);
  }

  /// <inheritdoc/>
  /// <remarks>A letter moves to the next item starting with it, as in the native list; Space belongs to the toggle in
  /// <see cref="SelectionMode.MultiSimple"/>.</remarks>
  protected override void OnKeyPress(KeyPressEventArgs e) {
    if (e.IsWidgetKey || char.IsControl(e.KeyChar) || e.KeyChar == ' ' && this.SelectionMode == SelectionMode.MultiSimple)
      return;

    var target = this.FindLetter(e.KeyChar, _focusedIndex);
    if (target < 0)
      return;

    e.Handled = true;
    this.MoveCaret(target, extend: false);
  }

  /// <summary>Moves the caret to a row by the keyboard and selects as the mode says; <paramref name="extend"/> is Shift held.</summary>
  private void MoveCaret(int target, bool extend) {
    _focusedIndex = target;
    this.EnsureVisible(target);
    switch (this.SelectionMode) {
      case SelectionMode.None:
      case SelectionMode.MultiSimple:
        this.Invalidate(); // the caret moved; the selection stays put
        break;

      case SelectionMode.One:
        _anchorIndex = target;
        this.FinishSelectionGesture(this.SelectOnlyCore(target));
        break;

      case SelectionMode.MultiExtended when extend:
        if (_anchorIndex < 0)
          _anchorIndex = target;

        this.FinishSelectionGesture(this.SelectRangeCore(_anchorIndex, target));
        break;

      case SelectionMode.MultiExtended:
        _anchorIndex = target;
        this.FinishSelectionGesture(this.SelectOnlyCore(target));
        break;
    }
  }

  /// <inheritdoc/>
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics;
    var theme = this.Theme;
    g.FillRectangle(this.BackColor, new Rectangle(0, 0, this.Width, this.Height));

    this.EnsureMeasured(g);
    var layout = this.ComputeLayout();
    var ownerDrawn = this.IsOwnerDrawn;
    if (layout.MultiColumn)
      this.PaintColumns(g, theme, layout, ownerDrawn);
    else
      this.PaintRows(g, theme, layout, ownerDrawn);

    this.PaintBars(g, theme, layout);
    if (this.BorderStyle != BorderStyle.None)
      g.DrawRectangle(theme.Border, new Rectangle(0, 0, this.Width, this.Height));
  }

  /// <summary>
  /// Draws one row's content (icon and text) inside the given bounds; the selection highlight is
  /// already painted. Subclasses override to add leading adornments and delegate to the base with
  /// the remaining, right-shifted bounds.
  /// </summary>
  protected virtual void OnDrawRow(IGraphics g, int index, Rectangle bounds, bool selected) {
    var item = this.Items[index];
    var text = this.DisplaySelector(item);
    DrawRowContent(
        g,
        this.Theme,
        bounds,
        text,
        this.ImageSelector?.Invoke(item),
        selected,
        this.Font,
        this.ForeColor,
        tabs: this.UseTabStops && text.Contains('\t') ? this.TabsForRow() : null);
  }

  /// <summary>
  /// Paints the icon-plus-text body of one list row — the single row renderer every list-shaped
  /// surface shares (list box rows, combo drop-down rows), so they stay pixel-identical. The
  /// optional font/color pair lets a hosting control apply its own appearance to unselected rows
  /// (selected rows keep the theme's selection text, like Windows Forms); callers without a
  /// hosting control (drop-down popups) omit them and get the plain theme rendering.
  /// </summary>
  internal static void DrawRowContent(
      IGraphics g,
      ITheme theme,
      Rectangle bounds,
      string text,
      IImage? icon,
      bool selected,
      Font? font = null,
      Color foreColor = default,
      ImageScaling scaling = ImageScaling.Crisp,
      TabbedText? tabs = null) {
    var textLeft = bounds.X + 2;
    if (icon is not null) {
      var iconSize = RowIconSize(bounds);
      IconPlacement.Draw(g, icon, new Rectangle(textLeft, bounds.Y + 2, iconSize, iconSize), scaling);
      textLeft += iconSize + _IconGap;
    }

    var textColor = selected ? theme.SelectionText : foreColor.IsEmpty ? theme.ControlText : foreColor;
    var textRect = new Rectangle(textLeft, bounds.Y, bounds.Right - textLeft, bounds.Height);
    if (tabs is not null && text.Contains('\t'))
      DrawTabbedText(g, tabs, text, font ?? theme.DefaultFont, textColor, textRect);
    else
      g.DrawText(text, font ?? theme.DefaultFont, textColor, textRect, ContentAlignment.MiddleLeft);
  }

  /// <summary>The edge of the square icon box <see cref="DrawRowContent"/> gives a row of <paramref name="bounds"/>.</summary>
  internal static int RowIconSize(Rectangle bounds) => bounds.Height - 4;

  /// <summary>
  /// The selected row indices of a <see cref="ListBox"/>, sorted ascending, as WinForms'
  /// <c>ListBox.SelectedIndexCollection</c>: a live view that selects and deselects rows through <see cref="Add"/>,
  /// <see cref="Remove"/> and <see cref="Clear"/>. Like WinForms it reports <see cref="IsReadOnly"/>.
  /// </summary>
  public sealed partial class SelectedIndexCollection : IReadOnlyList<int>, ICollection {
    private readonly ListBox _owner;

    /// <summary>The collection of <paramref name="owner"/>, as WinForms' constructor.</summary>
    public SelectedIndexCollection(ListBox owner) => _owner = owner ?? throw new ArgumentNullException(nameof(owner));

    /// <inheritdoc/>
    public int Count => _owner._selectedIndices.Count;

    /// <summary>The index of the <paramref name="index"/>-th selected row.</summary>
    public int this[int index] => _owner._selectedIndices[index];

    /// <summary><see langword="true"/>, as WinForms reports it; <see cref="Add"/> and <see cref="Remove"/> still select.</summary>
    public bool IsReadOnly => true;

    /// <summary>Whether the row at <paramref name="selectedIndex"/> is selected.</summary>
    public bool Contains(int selectedIndex) => _owner._selectedIndices.BinarySearch(selectedIndex) >= 0;

    /// <summary>Where <paramref name="selectedIndex"/> stands among the selected rows, or -1 when it is not selected.</summary>
    public int IndexOf(int selectedIndex) => _owner._selectedIndices.BinarySearch(selectedIndex) is >= 0 and var at ? at : -1;

    /// <summary>Selects the row at <paramref name="index"/>, as <see cref="SetSelected"/>.</summary>
    public void Add(int index) => _owner.SetSelected(index, true);

    /// <summary>Deselects the row at <paramref name="index"/>; an unselected or unknown row does nothing.</summary>
    public void Remove(int index) {
      if (this.Contains(index))
        _owner.SetSelected(index, false);
    }

    /// <summary>Deselects every row, as <see cref="ClearSelected"/>.</summary>
    public void Clear() => _owner.ClearSelected();

    /// <summary>Copies the selected indices into <paramref name="destination"/> from <paramref name="index"/> on.</summary>
    public void CopyTo(Array destination, int index) {
      ArgumentNullException.ThrowIfNull(destination);
      var selected = _owner._selectedIndices;
      for (var i = 0; i < selected.Count; ++i)
        destination.SetValue(selected[i], index + i);
    }

    bool ICollection.IsSynchronized => false;

    object ICollection.SyncRoot => this;

    /// <inheritdoc/>
    public IEnumerator<int> GetEnumerator() => _owner._selectedIndices.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();
  }

  /// <summary>
  /// The selected items of a <see cref="ListBox"/>, in index order, as WinForms' <c>ListBox.SelectedObjectCollection</c>:
  /// a live view that selects and deselects items through <see cref="Add"/>, <see cref="Remove"/> and
  /// <see cref="Clear"/>. Like WinForms it reports <see cref="IsReadOnly"/> and refuses assigning through the indexer.
  /// </summary>
  public sealed partial class SelectedObjectCollection : IReadOnlyList<object?>, ICollection {
    private readonly ListBox _owner;

    /// <summary>The collection of <paramref name="owner"/>, as WinForms' constructor.</summary>
    public SelectedObjectCollection(ListBox owner) => _owner = owner ?? throw new ArgumentNullException(nameof(owner));

    /// <summary>The index view this item view maps, made on first use.</summary>
    internal SelectedIndexCollection Indices => field ??= new(_owner);

    /// <inheritdoc/>
    public int Count => _owner._selectedIndices.Count;

    /// <summary>The <paramref name="index"/>-th selected item; assigning one throws <see cref="NotSupportedException"/>, as in WinForms.</summary>
    public object? this[int index] {
      get => _owner.Items[_owner._selectedIndices[index]];
      set => throw new NotSupportedException("The selected items are changed by selecting rows.");
    }

    /// <summary><see langword="true"/>, as WinForms reports it; <see cref="Add"/> and <see cref="Remove"/> still select.</summary>
    public bool IsReadOnly => true;

    /// <summary>Whether <paramref name="selectedObject"/> is a selected item.</summary>
    public bool Contains(object? selectedObject) => this.IndexOf(selectedObject) >= 0;

    /// <summary>Where <paramref name="selectedObject"/> stands among the selected items, or -1 when it is not selected.</summary>
    public int IndexOf(object? selectedObject) {
      var selected = _owner._selectedIndices;
      for (var i = 0; i < selected.Count; ++i)
        if (Equals(_owner.Items[selected[i]], selectedObject))
          return i;

      return -1;
    }

    /// <summary>Selects the first row holding <paramref name="value"/>; an item not in the list does nothing.</summary>
    public void Add(object? value) {
      if (_owner.Items.IndexOf(value) is >= 0 and var index)
        _owner.SetSelected(index, true);
    }

    /// <summary>Deselects <paramref name="value"/>; an unselected item does nothing.</summary>
    public void Remove(object? value) {
      if (this.IndexOf(value) is >= 0 and var at)
        _owner.SetSelected(_owner._selectedIndices[at], false);
    }

    /// <summary>Deselects every row, as <see cref="ClearSelected"/>.</summary>
    public void Clear() => _owner.ClearSelected();

    /// <summary>Copies the selected items into <paramref name="destination"/> from <paramref name="index"/> on.</summary>
    public void CopyTo(Array destination, int index) {
      ArgumentNullException.ThrowIfNull(destination);
      var selected = _owner._selectedIndices;
      for (var i = 0; i < selected.Count; ++i)
        destination.SetValue(_owner.Items[selected[i]], index + i);
    }

    bool ICollection.IsSynchronized => false;

    object ICollection.SyncRoot => this;

    /// <inheritdoc/>
    public IEnumerator<object?> GetEnumerator() {
      for (var i = 0; i < _owner._selectedIndices.Count; ++i)
        yield return _owner.Items[_owner._selectedIndices[i]];
    }

    IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();
  }
}
