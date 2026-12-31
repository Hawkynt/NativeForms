using System.Globalization;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>
/// A <see cref="ToolStrip"/> that pages through a <see cref="BindingSource"/>: first, previous, the position
/// box with the count beside it, next, last, add and delete — the Windows Forms <c>BindingNavigator</c>.
/// Each part is an ordinary item the navigator finds through its property (<see cref="MoveNextItem"/>,
/// <see cref="PositionItem"/>, …), so designer-written code that builds its own items binds the same way
/// as <see cref="AddStandardItems"/>.
/// </summary>
/// <remarks>
/// The items follow the source: the position box shows the current position counting from one, the count
/// item <see cref="CountItemFormat"/> with the item count, and the move, add and delete items are enabled
/// only where they can act. Typing a position and pressing Enter (or leaving the box) moves there.
/// </remarks>
[DesignerCategory("Menus and navigation")]
public partial class BindingNavigator : ToolStrip, System.ComponentModel.ISupportInitialize {
  private BindingSource? _source;
  private bool _initializing;
  private ToolStripItem? _moveFirst;
  private ToolStripItem? _movePrevious;
  private ToolStripItem? _moveNext;
  private ToolStripItem? _moveLast;
  private ToolStripItem? _addNew;
  private ToolStripItem? _delete;
  private ToolStripItem? _position;
  private ToolStripItem? _count;

  /// <summary>Creates a navigator without items, as Windows Forms does; <see cref="AddStandardItems"/> adds them.</summary>
  public BindingNavigator() { }

  /// <summary>Creates a navigator, with the standard items when <paramref name="addStandardItems"/> is set.</summary>
  public BindingNavigator(bool addStandardItems) {
    if (addStandardItems)
      this.AddStandardItems();
  }

  /// <summary>Creates a navigator with the standard items over <paramref name="bindingSource"/>.</summary>
  public BindingNavigator(BindingSource? bindingSource) : this(true) => this.BindingSource = bindingSource;

  /// <summary>
  /// Creates a navigator for designer-written code, which adds its items itself. A navigator is a control,
  /// so the container does not own it; the form's controls do.
  /// </summary>
  public BindingNavigator(IContainer? container) => _ = container;

  /// <summary>The source the navigator pages through.</summary>
  public BindingSource? BindingSource {
    get => _source;
    set {
      if (ReferenceEquals(value, _source))
        return;

      if (_source is { } old) {
        old.ListChanged -= this.OnSourceChanged;
        old.PositionChanged -= this.OnSourceChanged;
        old.DataSourceChanged -= this.OnSourceChanged;
        old.DataMemberChanged -= this.OnSourceChanged;
      }

      _source = value;
      if (value is not null) {
        value.ListChanged += this.OnSourceChanged;
        value.PositionChanged += this.OnSourceChanged;
        value.DataSourceChanged += this.OnSourceChanged;
        value.DataMemberChanged += this.OnSourceChanged;
      }

      this.RefreshItemsInternal();
    }
  }

  /// <summary>The item that moves to the first record.</summary>
  public ToolStripItem? MoveFirstItem {
    get => _moveFirst;
    set => this.Wire(ref _moveFirst, value, this.OnMoveFirst);
  }

  /// <summary>The item that moves to the previous record.</summary>
  public ToolStripItem? MovePreviousItem {
    get => _movePrevious;
    set => this.Wire(ref _movePrevious, value, this.OnMovePrevious);
  }

  /// <summary>The item that moves to the next record.</summary>
  public ToolStripItem? MoveNextItem {
    get => _moveNext;
    set => this.Wire(ref _moveNext, value, this.OnMoveNext);
  }

  /// <summary>The item that moves to the last record.</summary>
  public ToolStripItem? MoveLastItem {
    get => _moveLast;
    set => this.Wire(ref _moveLast, value, this.OnMoveLast);
  }

  /// <summary>The item that adds a record through <see cref="BindingSource.AddNew"/>.</summary>
  public ToolStripItem? AddNewItem {
    get => _addNew;
    set => this.Wire(ref _addNew, value, this.OnAddNew);
  }

  /// <summary>The item that removes the current record.</summary>
  public ToolStripItem? DeleteItem {
    get => _delete;
    set => this.Wire(ref _delete, value, this.OnDelete);
  }

  /// <summary>The item that shows the current position, counting from one; a <see cref="ToolStripTextBox"/> lets the user type one.</summary>
  public ToolStripItem? PositionItem {
    get => _position;
    set {
      if (ReferenceEquals(value, _position))
        return;

      if (_position is ToolStripTextBox oldBox) {
        oldBox.KeyDown -= this.OnPositionKeyDown;
        oldBox.Leave -= this.OnPositionLeave;
      }

      _position = value;
      if (value is ToolStripTextBox box) {
        box.KeyDown += this.OnPositionKeyDown;
        box.Leave += this.OnPositionLeave;
      }

      this.RefreshItemsInternal();
    }
  }

  /// <summary>The item that shows the number of records, through <see cref="CountItemFormat"/>.</summary>
  public ToolStripItem? CountItem {
    get => _count;
    set {
      if (ReferenceEquals(value, _count))
        return;

      _count = value;
      this.RefreshItemsInternal();
    }
  }

  /// <summary>How <see cref="CountItem"/> shows the count: a composite format with the count as <c>{0}</c>.</summary>
  public string CountItemFormat {
    get => field;
    set {
      field = value ?? string.Empty;
      this.RefreshItemsInternal();
    }
  } = "of {0}";

  /// <summary>Raised after the items were brought up to date with the source.</summary>
  public event EventHandler? RefreshItems;

  /// <summary>
  /// Adds the standard items — first, previous, position, count, next, last, add, delete, with separators —
  /// and points the item properties at them.
  /// </summary>
  public virtual void AddStandardItems() {
    var first = new ToolStripButton("|<") { ToolTipText = "Move first" };
    var previous = new ToolStripButton("<") { ToolTipText = "Move previous" };
    var position = new ToolStripTextBox { HostWidth = 50, ToolTipText = "Current position" };
    var count = new ToolStripLabel { ToolTipText = "Total number of items" };
    var next = new ToolStripButton(">") { ToolTipText = "Move next" };
    var last = new ToolStripButton(">|") { ToolTipText = "Move last" };
    var add = new ToolStripButton("+") { ToolTipText = "Add new" };
    var delete = new ToolStripButton("\u00D7") { ToolTipText = "Delete" };
    this.Items.AddRange(first, previous, new ToolStripSeparator(), position, count, new ToolStripSeparator(),
      next, last, new ToolStripSeparator(), add, delete);
    this.MoveFirstItem = first;
    this.MovePreviousItem = previous;
    this.PositionItem = position;
    this.CountItem = count;
    this.MoveNextItem = next;
    this.MoveLastItem = last;
    this.AddNewItem = add;
    this.DeleteItem = delete;
  }

  /// <summary>Ends a pending edit of the source before the navigator moves, as Windows Forms validates first.</summary>
  /// <returns>Always <see langword="true"/>: NativeForms validates through the controls' own events.</returns>
  public bool Validate() {
    _source?.EndEdit();
    return true;
  }

  /// <summary>Holds the items' refresh back while designer-written code sets the navigator up.</summary>
  public void BeginInit() => _initializing = true;

  /// <summary>Ends <see cref="BeginInit"/> and brings the items up to date once.</summary>
  public void EndInit() {
    _initializing = false;
    this.RefreshItemsInternal();
  }

  private void RefreshItemsInternal() {
    if (!_initializing)
      this.OnRefreshItems();
  }

  /// <summary>Brings the items up to date with the source.</summary>
  protected virtual void RefreshItemsCore() {
    var source = _source;
    var count = source?.Count ?? 0;
    var position = source?.Position ?? -1;
    SetEnabled(_moveFirst, position > 0);
    SetEnabled(_movePrevious, position > 0);
    SetEnabled(_moveNext, position >= 0 && position < count - 1);
    SetEnabled(_moveLast, position >= 0 && position < count - 1);
    SetEnabled(_addNew, source is { AllowNew: true });
    SetEnabled(_delete, source is { AllowRemove: true } && count > 0);
    if (_position is { } positionItem) {
      SetText(positionItem, source is null ? string.Empty : (position + 1).ToString(CultureInfo.CurrentCulture));
      positionItem.Enabled = count > 0;
    }

    if (_count is { } countItem) {
      SetText(countItem, string.Format(CultureInfo.CurrentCulture, this.CountItemFormat, count));
      countItem.Enabled = source is not null;
    }
  }

  /// <summary>Brings the items up to date (<see cref="RefreshItemsCore"/>), then raises <see cref="RefreshItems"/>.</summary>
  protected virtual void OnRefreshItems() {
    this.RefreshItemsCore();
    this.RefreshItems?.Invoke(this, EventArgs.Empty);
  }

  private void Wire(ref ToolStripItem? slot, ToolStripItem? value, EventHandler handler) {
    if (ReferenceEquals(slot, value))
      return;

    slot?.Click -= handler;
    slot = value;
    value?.Click += handler;
    this.RefreshItemsInternal();
  }

  private static void SetEnabled(ToolStripItem? item, bool enabled) {
    if (item is not null)
      item.Enabled = enabled;
  }

  private static void SetText(ToolStripItem item, string text) {
    if (item is ToolStripTextBox box)
      box.Text = text;
    else
      item.Text = text;
  }

  private void OnSourceChanged(object? sender, EventArgs e) => this.RefreshItemsInternal();

  private void OnMoveFirst(object? sender, EventArgs e) {
    if (this.Validate())
      _source?.MoveFirst();
  }

  private void OnMovePrevious(object? sender, EventArgs e) {
    if (this.Validate())
      _source?.MovePrevious();
  }

  private void OnMoveNext(object? sender, EventArgs e) {
    if (this.Validate())
      _source?.MoveNext();
  }

  private void OnMoveLast(object? sender, EventArgs e) {
    if (this.Validate())
      _source?.MoveLast();
  }

  private void OnAddNew(object? sender, EventArgs e) {
    if (this.Validate() && _source is { AllowNew: true } source)
      source.AddNew();

    this.RefreshItemsInternal();
  }

  private void OnDelete(object? sender, EventArgs e) {
    if (this.Validate() && _source is { AllowRemove: true, Count: > 0 } source)
      source.RemoveCurrent();

    this.RefreshItemsInternal();
  }

  private void OnPositionKeyDown(object? sender, KeyEventArgs e) {
    if (e.KeyCode != Keys.Enter)
      return;

    this.ApplyTypedPosition();
    e.Handled = true;
  }

  private void OnPositionLeave(object? sender, EventArgs e) => this.ApplyTypedPosition();

  /// <summary>Moves to the position typed into the box, counting from one; anything else puts the current position back.</summary>
  private void ApplyTypedPosition() {
    if (_source is { } source && _position is ToolStripTextBox box
        && int.TryParse(box.Text, NumberStyles.Integer, CultureInfo.CurrentCulture, out var typed))
      source.Position = typed - 1;

    this.RefreshItemsInternal();
  }
}
