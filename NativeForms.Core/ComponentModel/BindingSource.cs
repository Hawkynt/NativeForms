using System.Collections;
using System.Collections.Specialized;
using AddingNewEventArgs = System.ComponentModel.AddingNewEventArgs;
using AddingNewEventHandler = System.ComponentModel.AddingNewEventHandler;
using IBindingList = System.ComponentModel.IBindingList;
using IEditableObject = System.ComponentModel.IEditableObject;
using IListSource = System.ComponentModel.IListSource;
using INotifyPropertyChanged = System.ComponentModel.INotifyPropertyChanged;
using ListChangedType = System.ComponentModel.ListChangedType;
using PropertyChangedEventArgs = System.ComponentModel.PropertyChangedEventArgs;
using PropertyChangedEventHandler = System.ComponentModel.PropertyChangedEventHandler;
using System.Globalization;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>
/// A current-item view over a list — the Windows Forms <c>BindingSource</c> and its currency manager in one,
/// without reflection: <see cref="Current"/> and <see cref="Position"/> with the move methods, adding and
/// removing through the source, an optional sorted and filtered view, and change events a list control or a
/// <see cref="BindingNavigator"/> follows.
/// </summary>
/// <remarks>
/// <para>
/// It is a <see cref="INotifyPropertyChanged"/> source for <c>Bind</c>: <c>Current</c> and <c>Position</c>
/// are reported as they change, and so is an edit of the current item when it reports its own changes, so a
/// text box bound to <c>Current</c> follows both navigation and editing.
/// </para>
/// <para>
/// Member names (<see cref="DataMember"/>, <see cref="Sort"/>, <see cref="Find(string, object?)"/>) resolve
/// through the items' <see cref="IBindableItem"/> lookup, which the <c>[Bindable]</c> generator writes; new code
/// uses <see cref="SortComparison"/> and <see cref="FilterPredicate"/> instead. A string <see cref="Filter"/>
/// is the <c>DataView</c> row-filter language, evaluated by the source itself over the same lookup.
/// </para>
/// </remarks>
public partial class BindingSource : Component, IList, INotifyListChanged, INotifyPropertyChanged {
  private object? _dataSource;
  private string _dataMember = string.Empty;

  /// <summary>The list the source works on: the resolved data source, or one of its own.</summary>
  private IList _list;

  /// <summary>Whether <see cref="_list"/> reports its own changes, so mutations through the source need no notification of their own.</summary>
  private bool _listNotifies;

  private INotifyListChanged? _notifier;
  private IBindingList? _bindingList;
  private INotifyCollectionChanged? _collection;

  /// <summary>The sorted or filtered items, or <see langword="null"/> while the source shows the list as it is.</summary>
  private List<object?>? _view;

  private BindingSource? _parent;
  private int _position = -1;
  private object? _current;
  private INotifyPropertyChanged? _currentNotifier;
  private object? _pendingNew;
  private bool? _allowNew;
  private string? _sort;
  private string? _filter;
  private Func<object?, bool>? _filterExpression;
  private Comparison<object?>? _sortComparison;
  private Func<object?, bool>? _filterPredicate;
  private bool _suspended;
  private CurrencyManager? _currencyManager;

  /// <summary>Creates a source over a list of its own, which <see cref="Add"/> and <see cref="AddNew"/> fill.</summary>
  public BindingSource() => this.Rebind();

  /// <summary>Creates a source owned by <paramref name="container"/>, as designer-written code does.</summary>
  /// <exception cref="ArgumentNullException"><paramref name="container"/> is <see langword="null"/>.</exception>
  public BindingSource(IContainer container) : this() {
    ArgumentNullException.ThrowIfNull(container);
    container.Add(this);
  }

  /// <summary>Creates a source over <paramref name="dataSource"/>, or over its <paramref name="dataMember"/>.</summary>
  public BindingSource(object? dataSource, string? dataMember) : this() {
    _dataMember = dataMember ?? string.Empty;
    this.DataSource = dataSource;
  }

  // --- Source -------------------------------------------------------------------------------------

  /// <summary>
  /// What the source works on: an <see cref="IList"/> (followed when it reports changes, as an
  /// <see cref="ObservableList{T}"/>, an <see cref="IBindingList"/> or an
  /// <see cref="INotifyCollectionChanged"/> collection does), an <see cref="IListSource"/>, another binding
  /// source, any other sequence (copied into a list of its own), a <see cref="Type"/> (an empty list of that
  /// type, the designer's way of saying what the items will be), or a single object (a list of one).
  /// <see langword="null"/> gives the source an empty list of its own.
  /// </summary>
  public object? DataSource {
    get => _dataSource;
    set {
      if (ReferenceEquals(value, _dataSource))
        return;

      _dataSource = value;
      this.Rebind();
      this.DataSourceChanged?.Invoke(this, EventArgs.Empty);
    }
  }

  /// <summary>
  /// The list-valued property of <see cref="DataSource"/> to work on — of the current item when the data
  /// source is another binding source (a master-detail pair) — or empty for the data source itself. The name
  /// resolves through the object's <see cref="IBindableItem"/> lookup, else through the typed descriptors of the
  /// list it is an item of (<see cref="System.ComponentModel.ITypedList"/>): a <c>DataSet</c>'s table, or the
  /// relation of a <c>DataTable</c>'s current row, which the data set describes itself. One neither has raises
  /// <see cref="DataError"/> and leaves the source empty.
  /// </summary>
  public string DataMember {
    get => _dataMember;
    set {
      value ??= string.Empty;
      if (value == _dataMember)
        return;

      _dataMember = value;
      this.Rebind();
      this.DataMemberChanged?.Invoke(this, EventArgs.Empty);
    }
  }

  /// <summary>The list the source works on, without its sort and filter.</summary>
  public IList List => _list;

  /// <summary>Makes the item <see cref="AddNew"/> adds when no <see cref="AddingNew"/> handler supplies one; the reflection-free stand-in for Windows Forms creating it from the item type.</summary>
  public Func<object?>? NewItemFactory { get; set; }

  /// <summary>Whether the source raises <see cref="ListChanged"/>; while off, a list control bound to it is not told about changes until <see cref="ResetBindings"/>.</summary>
  public bool RaiseListChangedEvents { get; set; } = true;

  /// <summary>Whether <see cref="AddNew"/> may add an item; by default whether the list can grow.</summary>
  public bool AllowNew {
    get => _allowNew ?? (!_list.IsFixedSize && !_list.IsReadOnly);
    set {
      if (value == this.AllowNew && _allowNew is not null)
        return;

      _allowNew = value;
      this.RaiseUnobserved(new(ListChangeType.Reset, -1));
    }
  }

  /// <summary>Whether items may be changed through the source.</summary>
  public bool AllowEdit => !_list.IsReadOnly;

  /// <summary>Whether items may be removed through the source.</summary>
  public bool AllowRemove => !_list.IsFixedSize && !_list.IsReadOnly;

  /// <summary>Whether <see cref="SuspendBinding"/> holds the source's change notifications back.</summary>
  public bool IsBindingSuspended => _suspended;

  // --- Sort and filter ----------------------------------------------------------------------------

  /// <summary>
  /// The order the source shows the items in, as Windows Forms writes it: member names with an optional
  /// <c>ASC</c> or <c>DESC</c>, comma-separated (<c>"Name, Id DESC"</c>). The names resolve through the
  /// items' <see cref="IBindableItem"/> lookup; <see cref="SortComparison"/> is the typed form and wins
  /// when both are set. <see langword="null"/> or empty shows the list's own order.
  /// </summary>
  /// <exception cref="ArgumentException">The text is not a sort description.</exception>
  public string? Sort {
    get => _sort;
    set {
      if (value == _sort && _sortDescriptions is null)
        return;

      if (!string.IsNullOrWhiteSpace(value))
        _ = ParseSort(value);

      // A text sort replaces the one ApplySort set.
      if (_sortDescriptions is not null)
        _sortComparison = null;
      _sort = value;
      _sortDescriptions = null;
      this.RebuildView();
    }
  }

  /// <summary>Orders the items the source shows; <see langword="null"/> for <see cref="Sort"/>, or the list's own order.</summary>
  public Comparison<object?>? SortComparison {
    get => _sortComparison;
    set {
      _sortComparison = value;
      _sortDescriptions = null;
      this.RebuildView();
    }
  }

  /// <summary>
  /// Which items the source shows, in the <c>DataView</c> row-filter language Windows Forms hands to the
  /// list: comparisons of members with literals (<c>Age &gt;= 18</c>, <c>Name = 'Ada'</c>), <c>LIKE</c> with
  /// a leading or trailing <c>*</c> or <c>%</c>, <c>IN (…)</c>, <c>IS [NOT] NULL</c>, joined with
  /// <c>AND</c>, <c>OR</c>, <c>NOT</c> and parentheses. Strings compare without regard to case, as a
  /// <c>DataTable</c> does by default. The members resolve through the items' <see cref="IBindableItem"/>
  /// lookup; <see cref="FilterPredicate"/> is the typed form, and both apply when both are set.
  /// </summary>
  /// <exception cref="ArgumentException">The text is not a filter expression this understands.</exception>
  public string? Filter {
    get => _filter;
    set {
      if (value == _filter)
        return;

      _filterExpression = string.IsNullOrWhiteSpace(value) ? null : FilterExpression.Parse(value, this.Value);
      _filter = value;
      this.RebuildView();
    }
  }

  /// <summary>Which items the source shows; <see langword="null"/> shows them all.</summary>
  public Func<object?, bool>? FilterPredicate {
    get => _filterPredicate;
    set {
      _filterPredicate = value;
      this.RebuildView();
    }
  }

  /// <summary>Whether the source sorts the items itself.</summary>
  public bool IsSorted => _sortComparison is not null || !string.IsNullOrWhiteSpace(_sort);

  /// <summary>Shows the list's own order again.</summary>
  public void RemoveSort() {
    _sort = null;
    _sortComparison = null;
    _sortDescriptions = null;
    this.RebuildView();
  }

  /// <summary>Shows every item again.</summary>
  public void RemoveFilter() {
    _filterPredicate = null;
    _filterExpression = null;
    _filter = null;
    this.RebuildView();
  }

  // --- Currency -----------------------------------------------------------------------------------

  /// <summary>The number of items the source shows.</summary>
  public int Count => _view?.Count ?? _list.Count;

  /// <summary>The item at <paramref name="index"/> of what the source shows.</summary>
  public object? this[int index] {
    get => _view is { } view ? view[index] : _list[index];
    set {
      if (_view is { } view) {
        _list[_list.IndexOf(view[index])] = value;
        if (!_listNotifies)
          this.RebuildView();
        return;
      }

      _list[index] = value;
      if (!_listNotifies)
        this.OnListChanged(new(ListChangeType.Replaced, index));
    }
  }

  /// <summary>The current item, or <see langword="null"/> when the source is empty.</summary>
  public object? Current => _position >= 0 && _position < this.Count ? this[_position] : null;

  /// <summary>The index of <see cref="Current"/>, or -1 when the source is empty. Setting it clamps to the items.</summary>
  public int Position {
    get => _position;
    set {
      var count = this.Count;
      var clamped = count == 0 ? -1 : Math.Clamp(value, 0, count - 1);
      if (clamped == _position)
        return;

      this.EndEdit();
      _position = clamped;
      this.OnPositionChanged();
    }
  }

  /// <summary>Moves to the first item.</summary>
  public void MoveFirst() => this.Position = 0;

  /// <summary>Moves to the previous item, if there is one.</summary>
  public void MovePrevious() => this.Position = Math.Max(0, _position - 1);

  /// <summary>Moves to the next item, if there is one.</summary>
  public void MoveNext() => this.Position = _position + 1;

  /// <summary>Moves to the last item.</summary>
  public void MoveLast() => this.Position = this.Count - 1;

  // --- Editing ------------------------------------------------------------------------------------

  /// <summary>
  /// Adds a new item and makes it current: the one an <see cref="AddingNew"/> handler supplies, else the one
  /// <see cref="NewItemFactory"/> makes. Until <see cref="EndEdit"/> (or a move) commits it,
  /// <see cref="CancelEdit"/> takes it out again.
  /// </summary>
  /// <exception cref="InvalidOperationException"><see cref="AllowNew"/> is off, or nothing supplied an item.</exception>
  public virtual object? AddNew() {
    if (!this.AllowNew)
      throw new InvalidOperationException("This binding source does not allow new items (AllowNew is false).");

    this.EndEdit();
    var args = new AddingNewEventArgs();
    this.AddingNew?.Invoke(this, args);
    var item = args.NewObject ?? this.NewItemFactory?.Invoke()
      ?? throw new InvalidOperationException("No AddingNew handler or NewItemFactory supplied the new item; NativeForms does not create items from their type by reflection.");

    this.Add(item);
    this.Position = this.IndexOf(item); // a move commits, so the item is pending only from here
    _pendingNew = item;
    return item;
  }

  /// <summary>
  /// Commits the current edit: the controls bound to the current item through <see cref="Binding"/>s write their
  /// values to it, a new item stays, and an <see cref="IEditableObject"/> current item ends its edit.
  /// </summary>
  public void EndEdit() {
    _currencyManager?.PullData();
    _pendingNew = null;
    (this.Current as IEditableObject)?.EndEdit();
  }

  /// <summary>Cancels the current edit: a new item <see cref="AddNew"/> added is taken out, an <see cref="IEditableObject"/> current item rolls back.</summary>
  public void CancelEdit() {
    if (_pendingNew is { } pending) {
      _pendingNew = null;
      this.Remove(pending);
      return;
    }

    (this.Current as IEditableObject)?.CancelEdit();
    _currencyManager?.PushData();
  }

  /// <summary>Adds an item to the list, at the end.</summary>
  /// <returns>Its index among what the source shows.</returns>
  public virtual int Add(object? value) {
    var index = _list.Add(value);
    if (!_listNotifies) {
      if (_view is not null)
        this.RebuildView();
      else
        this.OnListChanged(new(ListChangeType.Added, index));
    }

    return this.IndexOf(value);
  }

  /// <summary>Inserts an item into the list.</summary>
  public virtual void Insert(int index, object? value) {
    _list.Insert(_view is null ? index : this.ListIndex(index), value);
    if (!_listNotifies) {
      if (_view is not null)
        this.RebuildView();
      else
        this.OnListChanged(new(ListChangeType.Added, index));
    }
  }

  /// <summary>Removes an item from the list.</summary>
  public virtual void Remove(object? value) {
    var index = this.IndexOf(value);
    if (index >= 0)
      this.RemoveAt(index);
  }

  /// <summary>Removes the item at <paramref name="index"/> of what the source shows.</summary>
  public virtual void RemoveAt(int index) {
    var item = this[index];
    if (ReferenceEquals(item, _pendingNew))
      _pendingNew = null;

    if (_view is not null) {
      _list.RemoveAt(_list.IndexOf(item));
      if (!_listNotifies)
        this.RebuildView();
      return;
    }

    _list.RemoveAt(index);
    if (!_listNotifies)
      this.OnListChanged(new(ListChangeType.Removed, index));
  }

  /// <summary>Removes the current item.</summary>
  /// <exception cref="InvalidOperationException">There is no current item, or the list cannot shrink.</exception>
  public void RemoveCurrent() {
    if (!this.AllowRemove)
      throw new InvalidOperationException("Items cannot be removed from this list.");
    if (_position < 0 || _position >= this.Count)
      throw new InvalidOperationException("There is no current item to remove.");

    this.RemoveAt(_position);
  }

  /// <summary>Removes every item from the list.</summary>
  public virtual void Clear() {
    _pendingNew = null;
    _list.Clear();
    if (!_listNotifies) {
      if (_view is not null)
        this.RebuildView();
      else
        this.OnListChanged(new(ListChangeType.Reset, -1));
    }
  }

  /// <summary>Whether the source shows <paramref name="value"/>.</summary>
  public bool Contains(object? value) => this.IndexOf(value) >= 0;

  /// <summary>The index of <paramref name="value"/> among what the source shows, or -1.</summary>
  public int IndexOf(object? value) => _view is { } view ? view.IndexOf(value) : _list.IndexOf(value);

  /// <summary>
  /// The index of the first item whose <paramref name="propertyName"/> equals <paramref name="key"/>, or -1.
  /// The name resolves through the items' <see cref="IBindableItem"/> lookup.
  /// </summary>
  public int Find(string propertyName, object? key) {
    ArgumentNullException.ThrowIfNull(propertyName);
    for (var i = 0; i < this.Count; ++i) {
      var item = this[i];
      if (BindableMembers.Find(item, propertyName) is { } accessor && Equals(accessor(item), key))
        return i;
    }

    return -1;
  }

  /// <summary>The index of the first item <paramref name="match"/> accepts, or -1.</summary>
  public int Find(Func<object?, bool> match) {
    ArgumentNullException.ThrowIfNull(match);
    for (var i = 0; i < this.Count; ++i)
      if (match(this[i]))
        return i;

    return -1;
  }

  // --- Notifications ------------------------------------------------------------------------------

  /// <summary>Tells everything bound to the source to read it again: one <see cref="ListChangeType.Reset"/>.</summary>
  /// <param name="metadataChanged">Whether the items' shape changed too: the currency raises <see cref="NativeForms.CurrencyManager.MetaDataChanged"/>; NativeForms binds through selectors, so it reads the same either way.</param>
  public void ResetBindings(bool metadataChanged) {
    if (metadataChanged)
      _currencyManager?.OnMetaDataChanged(EventArgs.Empty);
    this.RebuildView();
  }

  /// <summary>Tells everything bound to the current item to read it again.</summary>
  public void ResetCurrentItem() {
    if (_position >= 0)
      this.ResetItem(_position);
  }

  /// <summary>Tells everything bound to the item at <paramref name="itemIndex"/> to read it again.</summary>
  public void ResetItem(int itemIndex) {
    this.RaiseUnobserved(new(ListChangeType.Replaced, itemIndex));
    if (itemIndex == _position)
      this.OnCurrentItemChanged();
  }

  /// <summary>Holds change notifications back until <see cref="ResumeBinding"/>.</summary>
  public void SuspendBinding() => _suspended = true;

  /// <summary>Lets change notifications through again, with one reset for whatever happened meanwhile.</summary>
  public void ResumeBinding() {
    if (!_suspended)
      return;

    _suspended = false;
    this.ResetBindings(false);
  }

  /// <summary>Raised when <see cref="AddNew"/> needs the new item; set <see cref="AddingNewEventArgs.NewObject"/>.</summary>
  public event AddingNewEventHandler? AddingNew;

  /// <summary>Raised after <see cref="Current"/> changed to another item.</summary>
  public event EventHandler? CurrentChanged;

  /// <summary>Raised when the current item is another one, or reports a change of its own.</summary>
  public event EventHandler? CurrentItemChanged;

  /// <summary>Raised for a problem the source handles itself instead of throwing, such as a <see cref="DataMember"/> the data source does not have.</summary>
  public event EventHandler<BindingManagerDataErrorEventArgs>? DataError;

  /// <summary>Raised after a <see cref="Binding"/> to this source moved a value, with <see cref="Binding.FormattingEnabled"/> set: how it ended, and whether to cancel.</summary>
  public event EventHandler<BindingCompleteEventArgs>? BindingComplete;

  /// <summary>The currency of this source: what the <see cref="Binding"/>s to it follow, in any <see cref="BindingContext"/>.</summary>
  public CurrencyManager CurrencyManager => _currencyManager ??= new(this);

  internal void RaiseBindingComplete(BindingCompleteEventArgs e) => this.BindingComplete?.Invoke(this, e);

  /// <summary>Raised when <see cref="DataMember"/> changes.</summary>
  public event EventHandler? DataMemberChanged;

  /// <summary>Raised when <see cref="DataSource"/> changes.</summary>
  public event EventHandler? DataSourceChanged;

  /// <summary>Raised after every change of what the source shows, relative to its sort and filter.</summary>
  public event EventHandler<ListChangedEventArgs>? ListChanged;

  /// <summary>Raised when <see cref="Position"/> changes.</summary>
  public event EventHandler? PositionChanged;

  /// <inheritdoc/>
  public event PropertyChangedEventHandler? PropertyChanged;

  private static readonly PropertyChangedEventArgs _CurrentArgs = new(nameof(Current));
  private static readonly PropertyChangedEventArgs _PositionArgs = new(nameof(Position));
  private static readonly PropertyChangedEventArgs _CountArgs = new(nameof(Count));

  // --- Plumbing -----------------------------------------------------------------------------------

  /// <summary>Resolves the data source and member into the list the source works on, and starts over at its first item.</summary>
  [System.Diagnostics.CodeAnalysis.MemberNotNull(nameof(_list))]
  private void Rebind() {
    this.Detach();
    _pendingNew = null;
    var resolved = this.Resolve();
    _list = resolved as IList ?? Copy(resolved);
    _listNotifies = false;
    if (_list is INotifyListChanged notifier) {
      _notifier = notifier;
      notifier.ListChanged += this.OnInnerListChanged;
      _listNotifies = true;
    } else if (_list is IBindingList bindingList) {
      _bindingList = bindingList;
      bindingList.ListChanged += this.OnInnerBindingListChanged;
      _listNotifies = true;
    } else if (_list is INotifyCollectionChanged collection) {
      _collection = collection;
      collection.CollectionChanged += this.OnInnerCollectionChanged;
      _listNotifies = true;
    }

    this.BuildView();
    this.RaiseUnobserved(new(ListChangeType.Reset, -1));
    this.SetPosition(this.Count > 0 ? 0 : -1, force: true);
  }

  private object? Resolve() {
    var source = _dataSource;
    // The list the member's owner is an item of, whose typed descriptors may name the member (a DataTable's relations).
    object? owners = null;
    if (source is BindingSource parent && _dataMember.Length > 0) {
      _parent = parent;
      parent.CurrentChanged += this.OnParentCurrentChanged;
      owners = parent.List;
      source = parent.Current;
      if (source is null)
        return null;
    } else if (_dataMember.Length > 0 && source is not null) {
      // The member of a list source is read off the list's first item, as Windows Forms reads it off the
      // list's current item when nothing else is current.
      if (source is not IListSource and IList { Count: > 0 } list) {
        owners = list;
        source = list[0];
      }
    }

    if (_dataMember.Length > 0) {
      if (source is Type)
        return null; // the designer's item type: no items yet, whatever the member
      if (source is IListSource listSource) {
        // A DataSet's list is one item whose typed descriptors are its tables.
        source = listSource.GetList();
        if (source is IList { Count: > 0 } items && BindableMembers.Find(source, _dataMember) is null) {
          owners = items;
          source = items[0];
        }
      }

      if (BindableMembers.Find(source, _dataMember) is { } accessor)
        source = accessor(source);
      else if (BindableMembers.TryReadTypedListMember(owners, source, _dataMember, out var member))
        source = member;
      else {
        this.DataError?.Invoke(this, new(new ArgumentException(
          $"'{_dataMember}' is not a member of {source?.GetType().Name ?? "the data source"}; mark its class [Bindable] (and partial) so the member can be found without reflection.")));
        return null;
      }
    }

    return source switch {
      null or Type => null,
      IListSource listSource => listSource.GetList(),
      _ => source,
    };
  }

  /// <summary>A list of the source's own for whatever was not one: a sequence's items, a single object, or nothing.</summary>
  private static ObservableList<object?> Copy(object? resolved) {
    var list = new ObservableList<object?>();
    switch (resolved) {
      case null:
        break;
      case string text:
        list.Add(text);
        break;
      case IEnumerable sequence:
        foreach (var item in sequence)
          list.Add(item);
        break;
      default:
        list.Add(resolved);
        break;
    }

    return list;
  }

  private void Detach() {
    _notifier?.ListChanged -= this.OnInnerListChanged;
    _bindingList?.ListChanged -= this.OnInnerBindingListChanged;
    _collection?.CollectionChanged -= this.OnInnerCollectionChanged;
    _parent?.CurrentChanged -= this.OnParentCurrentChanged;
    _notifier = null;
    _bindingList = null;
    _collection = null;
    _parent = null;
  }

  private void OnParentCurrentChanged(object? sender, EventArgs e) => this.Rebind();

  /// <summary>Sorts and filters the list into <see cref="_view"/>, or drops the view when neither applies.</summary>
  private void BuildView() {
    _reportedMissing = false;
    var comparison = _sortComparison ?? (string.IsNullOrWhiteSpace(_sort) ? null : SortComparer(ParseSort(_sort)));
    if (comparison is null && _filterPredicate is null && _filterExpression is null) {
      _view = null;
      return;
    }

    var view = new List<object?>(_list.Count);
    foreach (var item in _list)
      if ((_filterPredicate is not { } keep || keep(item)) && (_filterExpression is not { } expression || expression(item)))
        view.Add(item);

    if (comparison is not null) {
      // Stable: equal items keep the list's order.
      var order = new List<(object? Item, int Index)>(view.Count);
      for (var i = 0; i < view.Count; ++i)
        order.Add((view[i], i));

      order.Sort((a, b) => comparison(a.Item, b.Item) is var result and not 0 ? result : a.Index.CompareTo(b.Index));
      for (var i = 0; i < view.Count; ++i)
        view[i] = order[i].Item;
    }

    _view = view;
  }

  /// <summary>Rebuilds the view after its sort or filter changed, keeping the current item current where it is still shown.</summary>
  private void RebuildView() {
    var current = this.Current;
    this.BuildView();
    this.RaiseUnobserved(new(ListChangeType.Reset, -1));
    var index = current is null ? -1 : this.IndexOf(current);
    this.SetPosition(index >= 0 ? index : this.Count > 0 ? 0 : -1, force: !ReferenceEquals(current, this.Current));
  }

  /// <summary>The list index of the item shown at <paramref name="index"/>; the count for one past the end.</summary>
  private int ListIndex(int index) => _view is { } view && index < view.Count ? _list.IndexOf(view[index]) : _list.Count;

  private void OnInnerListChanged(object? sender, ListChangedEventArgs e) {
    if (_view is not null) {
      this.RebuildView(); // positions in the list are not positions in the view
      return;
    }

    this.OnListChanged(e);
  }

  private void OnInnerBindingListChanged(object? sender, System.ComponentModel.ListChangedEventArgs e) {
    var change = e.ListChangedType switch {
      ListChangedType.ItemAdded => new ListChangedEventArgs(ListChangeType.Added, e.NewIndex),
      ListChangedType.ItemDeleted => new ListChangedEventArgs(ListChangeType.Removed, e.NewIndex),
      ListChangedType.ItemChanged => new ListChangedEventArgs(ListChangeType.Replaced, e.NewIndex),
      ListChangedType.ItemMoved => new ListChangedEventArgs(ListChangeType.Moved, e.OldIndex, e.NewIndex),
      ListChangedType.Reset => new ListChangedEventArgs(ListChangeType.Reset, -1),
      _ => null,
    };
    if (change is not null)
      this.OnInnerListChanged(sender, change);
    else
      // A field of the rows came, changed or went.
      _currencyManager?.OnMetaDataChanged(EventArgs.Empty);
  }

  private void OnInnerCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    => this.OnInnerListChanged(sender, new(ListChangeType.Reset, -1));

  /// <summary>A change of what the source shows that the list itself did not report: raise it, unless the view is rebuilt from it.</summary>
  private void RaiseUnobserved(ListChangedEventArgs e) {
    if (this.RaiseListChangedEvents && !_suspended)
      this.ListChanged?.Invoke(this, e);
  }

  /// <summary>Follows one change of what the source shows: keeps the current item current, then tells the bound controls.</summary>
  private void OnListChanged(ListChangedEventArgs e) {
    var count = this.Count;
    var position = _position;
    switch (e.ChangeType) {
      case ListChangeType.Added when position >= e.Index:
        position++;
        break;
      case ListChangeType.Removed when position > e.Index:
        position--;
        break;
      case ListChangeType.Moved:
        position = ListBox.MovedIndex(position, e.OldIndex, e.Index);
        break;
    }

    if (position < 0 && count > 0)
      position = 0;

    this.RaiseUnobserved(e);
    this.PropertyChanged?.Invoke(this, _CountArgs);
    this.SetPosition(count == 0 ? -1 : Math.Min(position, count - 1), force: false);
  }

  /// <summary>Moves to <paramref name="position"/> and raises what changed: the position, and the current item when it is another one.</summary>
  private void SetPosition(int position, bool force) {
    var moved = position != _position;
    _position = position;
    if (moved)
      this.OnPositionChanged();
    else if (force || !ReferenceEquals(_current, this.Current))
      this.OnCurrentChanged();
  }

  private void OnPositionChanged() {
    if (!_suspended) {
      this.PositionChanged?.Invoke(this, EventArgs.Empty);
      this.PropertyChanged?.Invoke(this, _PositionArgs);
    }

    this.OnCurrentChanged();
  }

  private void OnCurrentChanged() {
    _currentNotifier?.PropertyChanged -= this.OnCurrentPropertyChanged;
    _current = this.Current;
    _currentNotifier = _current as INotifyPropertyChanged;
    _currentNotifier?.PropertyChanged += this.OnCurrentPropertyChanged;
    if (_suspended)
      return;

    this.CurrentChanged?.Invoke(this, EventArgs.Empty);
    this.OnCurrentItemChanged();
  }

  private void OnCurrentPropertyChanged(object? sender, PropertyChangedEventArgs e) {
    if (_position >= 0)
      this.RaiseUnobserved(new(ListChangeType.Replaced, _position));

    this.OnCurrentItemChanged();
  }

  private void OnCurrentItemChanged() {
    if (_suspended)
      return;

    this.CurrentItemChanged?.Invoke(this, EventArgs.Empty);
    this.PropertyChanged?.Invoke(this, _CurrentArgs);
  }

  /// <summary>Releases the source's subscriptions to its list and to its parent source.</summary>
  protected override void Dispose(bool disposing) {
    if (disposing) {
      this.Detach();
      _currentNotifier?.PropertyChanged -= this.OnCurrentPropertyChanged;
      _currentNotifier = null;
    }

    base.Dispose(disposing);
  }

  // --- Sort descriptions --------------------------------------------------------------------------

  /// <summary>The members and directions of a Windows Forms sort string.</summary>
  /// <exception cref="ArgumentException">A part is not <c>Member</c>, <c>Member ASC</c> or <c>Member DESC</c>.</exception>
  private static (string Member, bool Descending)[] ParseSort(string sort) {
    var parts = sort.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
    var keys = new (string, bool)[parts.Length];
    for (var i = 0; i < parts.Length; ++i) {
      var words = parts[i].Split(' ', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
      var descending = words.Length == 2 && words[1].Equals("DESC", StringComparison.OrdinalIgnoreCase);
      if (words.Length is 0 or > 2 || words.Length == 2 && !descending && !words[1].Equals("ASC", StringComparison.OrdinalIgnoreCase))
        throw new ArgumentException($"'{parts[i]}' is not a sort description: write a member name, optionally followed by ASC or DESC.", nameof(sort));

      keys[i] = (words[0].Trim('[', ']'), descending);
    }

    return keys;
  }

  private Comparison<object?> SortComparer((string Member, bool Descending)[] keys) => (a, b) => {
    foreach (var (member, descending) in keys) {
      var result = CompareValues(Value(a, member), Value(b, member));
      if (result != 0)
        return descending ? -result : result;
    }

    return 0;
  };

  /// <summary>An item's member for sorting and filtering; a member the item does not have reads as <see langword="null"/> and is reported once.</summary>
  private object? Value(object? item, string member) {
    if (BindableMembers.Find(item, member) is { } accessor)
      return accessor(item);
    if (item is not null && !_reportedMissing) {
      _reportedMissing = true;
      this.DataError?.Invoke(this, new(new ArgumentException($"'{member}' is not a member of {item.GetType().Name}; mark its class [Bindable] (and partial) to sort or filter by it.")));
    }

    return null;
  }

  private bool _reportedMissing;

  /// <summary>Orders two member values: nulls first, numbers by value whatever their type, strings in the current culture.</summary>
  internal static int CompareValues(object? left, object? right, bool ignoreCase = false) => (left, right) switch {
    (null, null) => 0,
    (null, _) => -1,
    (_, null) => 1,
    (string l, string r) => string.Compare(l, r, CultureInfo.CurrentCulture, ignoreCase ? CompareOptions.IgnoreCase : CompareOptions.None),
    _ when IsNumber(left) && IsNumber(right) => Convert.ToDecimal(left, CultureInfo.InvariantCulture).CompareTo(Convert.ToDecimal(right, CultureInfo.InvariantCulture)),
    (IComparable l, _) when left.GetType() == right.GetType() => l.CompareTo(right),
    _ => string.Compare(Convert.ToString(left, CultureInfo.CurrentCulture), Convert.ToString(right, CultureInfo.CurrentCulture), CultureInfo.CurrentCulture,
      ignoreCase ? CompareOptions.IgnoreCase : CompareOptions.None),
  };

  private static bool IsNumber(object value) => value is sbyte or byte or short or ushort or int or uint or long or ulong or float or double or decimal
    && (value is not (float or double) || double.IsFinite(Convert.ToDouble(value, CultureInfo.InvariantCulture)));

  // --- IList --------------------------------------------------------------------------------------

  bool IList.IsFixedSize => _list.IsFixedSize;

  bool IList.IsReadOnly => _list.IsReadOnly;

  bool ICollection.IsSynchronized => false;

  object ICollection.SyncRoot => this;

  void ICollection.CopyTo(Array array, int index) {
    for (var i = 0; i < this.Count; ++i)
      array.SetValue(this[i], index + i);
  }

  /// <summary>Enumerates what the source shows.</summary>
  public IEnumerator GetEnumerator() {
    for (var i = 0; i < this.Count; ++i)
      yield return this[i];
  }
}

/// <summary>The problem a <see cref="BindingSource"/> reports through <see cref="BindingSource.DataError"/> instead of throwing it.</summary>
public partial class BindingManagerDataErrorEventArgs(Exception exception) : EventArgs {
  /// <summary>What went wrong.</summary>
  public Exception Exception { get; } = exception;
}
