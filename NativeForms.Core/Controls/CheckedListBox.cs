using System.Collections;
using System.Drawing;
using Hawkynt.NativeForms.ComponentModel;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// Describes a pending check-state change in a <see cref="CheckedListBox"/>, a <see cref="ListView"/> or a grid's
/// drop-down list, as Windows Forms' <c>ItemCheckEventArgs</c>. Raised before the state changes; a handler vetoes it
/// by resetting <see cref="NewValue"/> to <see cref="CurrentValue"/>, or redirects it to another state.
/// </summary>
/// <param name="index">The index of the item about to change.</param>
/// <param name="newCheckValue">The state the item is about to take.</param>
/// <param name="currentValue">The item's state right now.</param>
public sealed partial class ItemCheckEventArgs(int index, CheckState newCheckValue, CheckState currentValue) : EventArgs {
  /// <summary>The index of the item about to change.</summary>
  public int Index { get; } = index;

  /// <summary>The item's check state right now.</summary>
  public CheckState CurrentValue { get; } = currentValue;

  /// <summary>The state the item is about to take; writable so a handler can override or veto it.</summary>
  public CheckState NewValue { get; set; } = newCheckValue;

  /// <summary>The check state of a two-state check: <see cref="CheckState.Checked"/> or <see cref="CheckState.Unchecked"/>.</summary>
  internal static CheckState Of(bool isChecked) => isChecked ? CheckState.Checked : CheckState.Unchecked;
}

/// <summary>
/// A <see cref="ListBox"/> whose rows carry a themed check square in front of the text. Checking is
/// independent of selection: by default the first click on a row selects it and a further click
/// toggles its check (<see cref="CheckOnClick"/> makes every click toggle), Space toggles the
/// selected rows, and every flip is announced through the vetoable <see cref="ItemCheck"/> event.
/// </summary>
[DesignerCategory("Data and visualization")]
public partial class CheckedListBox : ListBox {
  /// <inheritdoc/>
  private protected override AccessibleRole DefaultAccessibleRole => AccessibleRole.List;

  /// <inheritdoc/>
  /// <remarks>
  /// Never: the check box in each row is this control's own painting, and a platform list would drop it
  /// without a trace (PRD §12).
  /// </remarks>
  private protected override bool IsNativeEligible => false;

  private const int _GlyphGap = 4;

  /// <summary>The check list each <see cref="ListControl.Items"/> list belongs to, for the <c>Items.Add</c> overloads with a check state.</summary>
  private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ObservableList<object?>, CheckedListBox> _owners = new();

  /// <summary>Creates an empty check list.</summary>
  public CheckedListBox() => _owners.AddOrUpdate(this.Items, this);

  /// <summary>The check list <paramref name="items"/> belongs to, or <see langword="null"/>.</summary>
  internal static CheckedListBox? OwnerOf(ObservableList<object?> items) => _owners.TryGetValue(items, out var owner) ? owner : null;

  /// <summary>Per-item check states, index-aligned with <see cref="ListControl.Items"/>.</summary>
  private readonly List<CheckState> _checkStates = [];

  /// <summary>Whether a single click toggles the check; otherwise a row must be selected first and
  /// only a click on the already-selected row toggles.</summary>
  public bool CheckOnClick { get; set; }

  /// <summary>
  /// Whether the check boxes carry a sunken three-dimensional edge, the classic look, on top of the
  /// theme's box. Off by default: the theme's own flat box.
  /// </summary>
  public bool ThreeDCheckBoxes {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Invalidate();
    }
  }

  /// <summary>Always <see cref="DrawMode.Normal"/>: the rows carry this control's check boxes, so it
  /// paints them itself, and assigning another mode is ignored, as in Windows Forms.</summary>
  public override DrawMode DrawMode {
    get => DrawMode.Normal;
    set { }
  }

  /// <inheritdoc/>
  private protected override bool SupportsOwnerDraw => false;

  /// <summary>The checked row indices, sorted ascending; a live view over the check states, as WinForms'
  /// <c>CheckedIndexCollection</c>. An indeterminate row counts as checked.</summary>
  public CheckedIndexCollection CheckedIndices => field ??= new(this);

  /// <summary>The checked items, in index order; a live view over the check states, as WinForms'
  /// <c>CheckedItemCollection</c>. An indeterminate item counts as checked.</summary>
  public CheckedItemCollection CheckedItems => field ??= new(this);

  /// <summary>Raised before an item's check state flips; see <see cref="ItemCheckEventArgs"/>.</summary>
  public event EventHandler<ItemCheckEventArgs>? ItemCheck;

  /// <summary>Whether the item at the given index is checked: <see cref="CheckState.Checked"/> or
  /// <see cref="CheckState.Indeterminate"/>, as in Windows Forms.</summary>
  public bool GetItemChecked(int index) => _checkStates[index] != CheckState.Unchecked;

  /// <summary>
  /// Checks or unchecks the item, raising <see cref="ItemCheck"/> first; a handler may veto or redirect the change.
  /// Setting the state an item already has does nothing.
  /// </summary>
  public void SetItemChecked(int index, bool value) => this.SetItemCheckState(index, ItemCheckEventArgs.Of(value));

  /// <summary>The item's check state, as Windows Forms' <c>GetItemCheckState</c>.</summary>
  public CheckState GetItemCheckState(int index) => _checkStates[index];

  /// <summary>
  /// Sets the item's check state, <see cref="CheckState.Indeterminate"/> included, raising <see cref="ItemCheck"/>
  /// first; a handler may veto or redirect the change. Setting the state an item already has does nothing.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">No item has that index.</exception>
  public void SetItemCheckState(int index, CheckState value) {
    var current = _checkStates[index];
    if (current == value)
      return;

    var args = new ItemCheckEventArgs(index, value, current);
    this.OnItemCheck(args);
    if (args.NewValue == current)
      return;

    _checkStates[index] = args.NewValue;
    this.Invalidate();
  }

  /// <summary>Adds <paramref name="item"/> to <see cref="ListControl.Items"/> checked or not and returns its index.</summary>
  internal int AddItem(object? item, CheckState state) {
    _addState = state; // the Added notification takes it, so it travels with the item when Sorted places it
    try {
      this.Items.Add(item);
    } finally {
      _addState = CheckState.Unchecked;
    }

    return this.ItemsSorted ? this.Items.IndexOf(item) : this.Items.Count - 1;
  }

  /// <summary>The state an item being added takes: <see cref="CheckState.Unchecked"/> but inside <see cref="AddItem"/>.</summary>
  private CheckState _addState;

  /// <summary>Raises <see cref="ItemCheck"/>.</summary>
  protected virtual void OnItemCheck(ItemCheckEventArgs e) => this.ItemCheck?.Invoke(this, e);

  /// <inheritdoc/>
  protected override void OnItemsChanged(ListChangedEventArgs e) {
    switch (e.ChangeType) {
      case ListChangeType.Added:
        _checkStates.Insert(e.Index, _addState);
        break;

      case ListChangeType.Removed:
        _checkStates.RemoveAt(e.Index);
        break;

      case ListChangeType.Replaced:
        _checkStates[e.Index] = CheckState.Unchecked;
        break;

      case ListChangeType.Moved: {
          var state = _checkStates[e.OldIndex];
          _checkStates.RemoveAt(e.OldIndex);
          _checkStates.Insert(e.Index, state);
          break;
        }

      case ListChangeType.Reset:
        _checkStates.Clear();
        for (var i = this.Items.Count; i > 0; --i)
          _checkStates.Add(CheckState.Unchecked);
        break;
    }

    base.OnItemsChanged(e);
  }

  /// <inheritdoc/>
  protected override void OnMouseDown(MouseEventArgs e) {
    if (e.Button != MouseButtons.Left) {
      base.OnMouseDown(e);
      return;
    }

    var row = this.IndexFromPoint(e.X, e.Y);
    var toggles = row >= 0 && (this.CheckOnClick || this.GetSelected(row));
    base.OnMouseDown(e); // focus + selection gesture first, like the classic control
    if (toggles)
      this.SetItemChecked(row, !this.GetItemChecked(row));
  }

  /// <inheritdoc/>
  protected override void OnKeyDown(KeyEventArgs e) {
    if (e.KeyCode != Keys.Space || e.IsWidgetKey) {
      base.OnKeyDown(e);
      return;
    }

    var selected = this.SelectedIndices;
    for (var i = 0; i < selected.Count; ++i)
      this.SetItemChecked(selected[i], !this.GetItemChecked(selected[i]));

    e.Handled = true;
  }

  /// <inheritdoc/>
  protected override void OnDrawRow(IGraphics g, int index, Rectangle bounds, bool selected) {
    var boxTop = bounds.Y + Math.Max(0, (bounds.Height - this.Theme.CheckBoxSize) / 2);
    var box = new Rectangle(bounds.X + 2, boxTop, this.Theme.CheckBoxSize, this.Theme.CheckBoxSize);
    GlyphRenderer.DrawCheckBox(g, this.Theme, box, _checkStates[index]);
    if (this.ThreeDCheckBoxes)
      DrawSunkenEdge(g, this.Theme, box);

    var indent = this.Theme.CheckBoxSize + _GlyphGap + 2;
    base.OnDrawRow(g, index, new Rectangle(bounds.X + indent, bounds.Y, bounds.Width - indent, bounds.Height), selected);
  }

  /// <summary>
  /// The classic sunken edge around a check box: shadow along the top and left, light along the bottom
  /// and right, two lines deep, in shades of the theme's border so it reads in a dark theme too.
  /// </summary>
  private static void DrawSunkenEdge(IGraphics g, ITheme theme, Rectangle box) {
    var border = theme.Border;
    var shadow = Shade(border, 0.55);
    var darkShadow = Shade(border, 0.3);
    var light = theme.FieldBackground;
    var (left, top, right, bottom) = (box.Left, box.Top, box.Right - 1, box.Bottom - 1);
    g.DrawLine(shadow, left, top, right, top);
    g.DrawLine(shadow, left, top, left, bottom);
    g.DrawLine(light, left, bottom, right, bottom);
    g.DrawLine(light, right, top, right, bottom);
    g.DrawLine(darkShadow, left + 1, top + 1, right - 1, top + 1);
    g.DrawLine(darkShadow, left + 1, top + 1, left + 1, bottom - 1);
    g.DrawLine(border, left + 1, bottom - 1, right - 1, bottom - 1);
    g.DrawLine(border, right - 1, top + 1, right - 1, bottom - 1);
  }

  /// <summary>Darkens a colour towards black by <paramref name="factor"/> (1 keeps it).</summary>
  private static Color Shade(Color color, double factor)
      => Color.FromArgb(color.A, (int)(color.R * factor), (int)(color.G * factor), (int)(color.B * factor));

  /// <summary>
  /// The checked row indices of a <see cref="CheckedListBox"/>, sorted ascending, as WinForms'
  /// <c>CheckedListBox.CheckedIndexCollection</c>: a live, read-only view over the check states.
  /// </summary>
  public sealed partial class CheckedIndexCollection : IReadOnlyList<int>, ICollection {
    private readonly CheckedListBox _owner;

    internal CheckedIndexCollection(CheckedListBox owner) => _owner = owner;

    /// <inheritdoc/>
    public int Count {
      get {
        var count = 0;
        var states = _owner._checkStates;
        for (var i = 0; i < states.Count; ++i)
          if (states[i] != CheckState.Unchecked)
            ++count;

        return count;
      }
    }

    /// <summary>The index of the <paramref name="index"/>-th checked row.</summary>
    public int this[int index] {
      get {
        var states = _owner._checkStates;
        for (var i = 0; i < states.Count; ++i)
          if (states[i] != CheckState.Unchecked && index-- == 0)
            return i;

        throw new ArgumentOutOfRangeException(nameof(index));
      }
    }

    /// <summary><see langword="true"/>: rows are checked through the list.</summary>
    public bool IsReadOnly => true;

    /// <summary>Whether the row at <paramref name="index"/> is checked or indeterminate.</summary>
    public bool Contains(int index) => (uint)index < (uint)_owner._checkStates.Count && _owner._checkStates[index] != CheckState.Unchecked;

    /// <summary>Where the row at <paramref name="index"/> stands among the checked rows, or -1 when it is unchecked.</summary>
    public int IndexOf(int index) {
      if (!this.Contains(index))
        return -1;

      var at = 0;
      for (var i = 0; i < index; ++i)
        if (_owner._checkStates[i] != CheckState.Unchecked)
          ++at;

      return at;
    }

    /// <summary>Copies the checked indices into <paramref name="destination"/> from <paramref name="index"/> on.</summary>
    public void CopyTo(Array destination, int index) {
      ArgumentNullException.ThrowIfNull(destination);
      foreach (var row in this)
        destination.SetValue(row, index++);
    }

    bool ICollection.IsSynchronized => false;

    object ICollection.SyncRoot => this;

    /// <inheritdoc/>
    public IEnumerator<int> GetEnumerator() {
      for (var i = 0; i < _owner._checkStates.Count; ++i)
        if (_owner._checkStates[i] != CheckState.Unchecked)
          yield return i;
    }

    IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();
  }

  /// <summary>
  /// The checked items of a <see cref="CheckedListBox"/>, in index order, as WinForms'
  /// <c>CheckedListBox.CheckedItemCollection</c>: a live, read-only view; assigning through the indexer throws.
  /// </summary>
  public sealed partial class CheckedItemCollection : IReadOnlyList<object?>, ICollection {
    private readonly CheckedListBox _owner;

    internal CheckedItemCollection(CheckedListBox owner) => _owner = owner;

    /// <inheritdoc/>
    public int Count => _owner.CheckedIndices.Count;

    /// <summary>The <paramref name="index"/>-th checked item; assigning one throws <see cref="NotSupportedException"/>, as in WinForms.</summary>
    public object? this[int index] {
      get => _owner.Items[_owner.CheckedIndices[index]];
      set => throw new NotSupportedException("The checked items are changed by checking rows.");
    }

    /// <summary><see langword="true"/>: items are checked through the list.</summary>
    public bool IsReadOnly => true;

    /// <summary>Whether <paramref name="item"/> is checked or indeterminate.</summary>
    public bool Contains(object? item) => this.IndexOf(item) >= 0;

    /// <summary>Where <paramref name="item"/> stands among the checked items, or -1 when it is not checked.</summary>
    public int IndexOf(object? item) {
      var at = 0;
      var states = _owner._checkStates;
      for (var i = 0; i < states.Count; ++i) {
        if (states[i] == CheckState.Unchecked)
          continue;

        if (Equals(_owner.Items[i], item))
          return at;

        ++at;
      }

      return -1;
    }

    /// <summary>Copies the checked items into <paramref name="destination"/> from <paramref name="index"/> on.</summary>
    public void CopyTo(Array destination, int index) {
      ArgumentNullException.ThrowIfNull(destination);
      foreach (var item in this)
        destination.SetValue(item, index++);
    }

    bool ICollection.IsSynchronized => false;

    object ICollection.SyncRoot => this;

    /// <inheritdoc/>
    public IEnumerator<object?> GetEnumerator() {
      for (var i = 0; i < _owner._checkStates.Count; ++i)
        if (_owner._checkStates[i] != CheckState.Unchecked)
          yield return _owner.Items[i];
    }

    IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();
  }
}

/// <summary>
/// The Windows Forms <c>CheckedListBox.ObjectCollection.Add</c> overloads on a <see cref="CheckedListBox"/>'s
/// <see cref="ListControl.Items"/>: an item added with its check state.
/// </summary>
public static partial class CheckedListBoxItemsExtensions {
  extension(ObservableList<object?> items) {
    /// <summary>Adds <paramref name="item"/> checked or not and returns its index.</summary>
    /// <exception cref="InvalidOperationException">The list is not a <see cref="CheckedListBox"/>'s items.</exception>
    public int Add(object? item, bool isChecked) => Owner(items).AddItem(item, ItemCheckEventArgs.Of(isChecked));

    /// <summary>Adds <paramref name="item"/> with the check state <paramref name="check"/> and returns its index.</summary>
    /// <exception cref="InvalidOperationException">The list is not a <see cref="CheckedListBox"/>'s items.</exception>
    public int Add(object? item, CheckState check) => Owner(items).AddItem(item, check);
  }

  private static CheckedListBox Owner(ObservableList<object?> items)
    => CheckedListBox.OwnerOf(items) ?? throw new InvalidOperationException("Only a CheckedListBox's items take a check state.");
}
