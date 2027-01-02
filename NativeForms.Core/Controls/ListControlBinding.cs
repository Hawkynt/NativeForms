using System.Collections;
using System.Collections.Specialized;
using System.Globalization;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>
/// The data-binding state of one <see cref="ListControl"/>, created the first time a binding member is used:
/// the data source it mirrors into the items, the display and value members with their resolved
/// accessors, the formatting settings and the events that report their changes.
/// </summary>
/// <remarks>
/// A member name resolves through the item's <see cref="IBindableItem"/> lookup once per item type and is
/// cached, so the paint path reads a property through one delegate call and allocates nothing for it.
/// </remarks>
internal sealed class ListControlBinding(ListControl owner) {
  private IList? _list;
  private INotifyListChanged? _notifier;
  private System.ComponentModel.IBindingList? _bindingList;
  private INotifyCollectionChanged? _collection;
  private BindingSource? _source;

  /// <summary>Set while the items are rebuilt or the selection follows the source, so neither echoes back.</summary>
  private bool _syncing;

  private Func<object?, object?>? _displayAccessor;
  private Func<object?, object?>? _valueAccessor;
  private MemberCache _display;
  private MemberCache _value;
  private Func<object?, string>? _text;
  private Func<object?, object?>? _valueOf;
  private ListControlConvertEventArgs? _formatArgs;
  private bool _formatting;

  public object? DataSource { get; private set; }

  public string DisplayMember { get; private set; } = string.Empty;

  public string ValueMember { get; private set; } = string.Empty;

  public Func<object?, object?>? ValueSelector { get; set; }

  public string FormatString { get; private set; } = string.Empty;

  public bool FormattingEnabled { get; private set; }

  public IFormatProvider? FormatInfo { get; private set; }

  public EventHandler? DataSourceChanged;
  public EventHandler? DisplayMemberChanged;
  public EventHandler? ValueMemberChanged;
  public EventHandler? FormatStringChanged;
  public EventHandler? FormattingEnabledChanged;
  public EventHandler? FormatInfoChanged;
  public EventHandler? SelectedValueChanged;
  public EventHandler<ListControlConvertEventArgs>? Format;

  /// <summary>The text of an item through the display member and formatting; one delegate, made once.</summary>
  private Func<object?, string> Text => _text ??= this.ItemText;

  private Func<object?, object?> ValueOf => _valueOf ??= this.ItemValue;

  // --- Data source --------------------------------------------------------------------------------

  public void SetDataSource(object? value, bool selectFirst = true) {
    if (ReferenceEquals(value, this.DataSource))
      return;

    this.Detach();
    this.DataSource = value;
    this.Attach(value);
    // The order of Windows Forms: unbinding empties the list first, binding tells of the source before its items come.
    if (value is null) {
      owner.SelectedIndex = -1;
      this.Refill(initial: true);
    }

    this.DataSourceChanged?.Invoke(owner, EventArgs.Empty);
    if (value is null || !ReferenceEquals(value, this.DataSource)) // a handler bound another one
      return;

    if (selectFirst || _source is not null)
      this.Refill(initial: true);
    else
      this.RefillKeepingItem();
  }

  private void Attach(object? value) {
    var resolved = value is System.ComponentModel.IListSource { } listSource and not BindingSource ? listSource.GetList() : value;
    _list = resolved as IList;
    if (resolved is BindingSource source) {
      _source = source;
      source.PositionChanged += this.OnSourcePositionChanged;
    }

    if (resolved is INotifyListChanged notifier) {
      _notifier = notifier;
      notifier.ListChanged += this.OnListChanged;
    } else if (resolved is System.ComponentModel.IBindingList bindingList) {
      _bindingList = bindingList;
      bindingList.ListChanged += this.OnBindingListChanged;
    } else if (resolved is INotifyCollectionChanged collection) {
      _collection = collection;
      collection.CollectionChanged += this.OnCollectionChanged;
    }
  }

  private void Detach() {
    _notifier?.ListChanged -= this.OnListChanged;
    _bindingList?.ListChanged -= this.OnBindingListChanged;
    _collection?.CollectionChanged -= this.OnCollectionChanged;
    _source?.PositionChanged -= this.OnSourcePositionChanged;
    _notifier = null;
    _bindingList = null;
    _collection = null;
    _source = null;
    _list = null;
  }

  /// <summary>The source's current items, whatever shape it has.</summary>
  private IEnumerable? Enumerate() => this.DataSource switch {
    null => null,
    _ when _list is not null => _list,
    string => null,
    IEnumerable sequence => sequence,
    var single => new[] { single },
  };

  /// <summary>Replaces the items with the source's, in one notification, keeping the selection where it can.</summary>
  private void Refill(bool initial = false) {
    var items = owner.Items;
    var before = owner.SelectedIndex;
    var selected = initial ? -1 : before;
    _syncing = true;
    try {
      if (initial)
        owner.ForgetSelection();
      items.ReplaceAll(Items(this.Enumerate()));
      var count = items.Count;
      var index = _source is { } source ? source.Position : initial ? 0 : selected;
      owner.SelectedIndex = count == 0 ? -1 : Math.Min(index, count - 1);
    } finally {
      _syncing = false;
    }

    if (initial && before >= 0 && owner.SelectedIndex < 0)
      owner.TellBindingsOfSelection();
  }

  /// <summary>Replaces the items with the source's; what was selected stays so where the source has it, and nothing is otherwise.</summary>
  private void RefillKeepingItem() {
    var items = owner.Items;
    var selected = owner.SelectedIndex is >= 0 and var at && at < items.Count ? items[at] : null;
    items.ReplaceAll(Items(this.Enumerate()));
    owner.SelectedIndex = selected is null ? -1 : items.IndexOf(selected);
  }

  private static IEnumerable<object?> Items(IEnumerable? sequence) {
    if (sequence is null)
      yield break;

    foreach (var item in sequence)
      yield return item;
  }

  private void OnListChanged(object? sender, ListChangedEventArgs e) {
    var items = owner.Items;
    var list = _list;
    if (list is null || owner.ItemsSorted || e.ChangeType == ListChangeType.Reset) {
      this.Refill();
      return;
    }

    switch (e.ChangeType) {
      case ListChangeType.Added when e.Index <= items.Count && items.Count + 1 == list.Count:
        items.Insert(e.Index, list[e.Index]);
        break;

      case ListChangeType.Removed when e.Index < items.Count && items.Count - 1 == list.Count:
        items.RemoveAt(e.Index);
        break;

      case ListChangeType.Replaced when e.Index < items.Count && items.Count == list.Count:
        items[e.Index] = list[e.Index];
        break;

      case ListChangeType.Moved when e.OldIndex < items.Count && e.Index < items.Count && items.Count == list.Count:
        items.Move(e.OldIndex, e.Index);
        break;

      default:
        this.Refill(); // out of step with the source: start over rather than guess
        break;
    }
  }

  private void OnBindingListChanged(object? sender, System.ComponentModel.ListChangedEventArgs e) {
    var change = e.ListChangedType switch {
      System.ComponentModel.ListChangedType.ItemAdded => new ListChangedEventArgs(ListChangeType.Added, e.NewIndex),
      System.ComponentModel.ListChangedType.ItemDeleted => new ListChangedEventArgs(ListChangeType.Removed, e.NewIndex),
      System.ComponentModel.ListChangedType.ItemChanged => new ListChangedEventArgs(ListChangeType.Replaced, e.NewIndex),
      System.ComponentModel.ListChangedType.ItemMoved => new ListChangedEventArgs(ListChangeType.Moved, e.OldIndex, e.NewIndex),
      System.ComponentModel.ListChangedType.Reset => new ListChangedEventArgs(ListChangeType.Reset, -1),
      _ => null, // a schema change: the items are the same
    };
    if (change is not null)
      this.OnListChanged(sender, change);
  }

  private void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) => this.OnListChanged(sender, e.Action switch {
    NotifyCollectionChangedAction.Add when e.NewItems is { Count: 1 } && e.NewStartingIndex >= 0 => new(ListChangeType.Added, e.NewStartingIndex),
    NotifyCollectionChangedAction.Remove when e.OldItems is { Count: 1 } && e.OldStartingIndex >= 0 => new(ListChangeType.Removed, e.OldStartingIndex),
    NotifyCollectionChangedAction.Replace when e.NewItems is { Count: 1 } && e.NewStartingIndex >= 0 => new(ListChangeType.Replaced, e.NewStartingIndex),
    NotifyCollectionChangedAction.Move when e.NewItems is { Count: 1 } => new(ListChangeType.Moved, e.OldStartingIndex, e.NewStartingIndex),
    _ => new(ListChangeType.Reset, -1),
  });

  private void OnSourcePositionChanged(object? sender, EventArgs e) {
    if (_syncing || _source is not { } source)
      return;

    _syncing = true;
    try {
      owner.SelectedIndex = source.Position;
    } finally {
      _syncing = false;
    }
  }

  /// <summary>The selection moved: a bound source follows it, and <see cref="SelectedValueChanged"/> is raised.</summary>
  public void OnSelectionChanged() {
    if (!_syncing && _source is { } source && owner.SelectedIndex is var index and >= 0 && index < source.Count) {
      _syncing = true;
      try {
        source.Position = index;
      } finally {
        _syncing = false;
      }
    }

    this.SelectedValueChanged?.Invoke(owner, EventArgs.Empty);
  }

  // --- Members ------------------------------------------------------------------------------------

  public void SetDisplayMember(string name, Func<object?, object?>? accessor) {
    var changed = name != this.DisplayMember;
    if (!changed && accessor is null)
      return;

    this.DisplayMember = name;
    _displayAccessor = accessor;
    _display = default;
    owner.DisplaySelector = this.Text;
    if (changed)
      this.DisplayMemberChanged?.Invoke(owner, EventArgs.Empty);
  }

  public void SetValueMember(string name, Func<object?, object?>? accessor) {
    var changed = name != this.ValueMember;
    if (!changed && accessor is null)
      return;

    this.ValueMember = name;
    _valueAccessor = accessor;
    _value = default;
    this.ValueSelector = name.Length == 0 && accessor is null ? null : this.ValueOf;
    if (changed)
      this.ValueMemberChanged?.Invoke(owner, EventArgs.Empty);

    this.SelectedValueChanged?.Invoke(owner, EventArgs.Empty);
  }

  public void SetFormatString(string value) {
    if (value == this.FormatString)
      return;

    this.FormatString = value;
    owner.DisplaySelector = this.Text;
    this.FormatStringChanged?.Invoke(owner, EventArgs.Empty);
  }

  public void SetFormattingEnabled(bool value) {
    this.FormattingEnabled = value;
    owner.DisplaySelector = this.Text;
    this.FormattingEnabledChanged?.Invoke(owner, EventArgs.Empty);
  }

  public void SetFormatInfo(IFormatProvider? value) {
    this.FormatInfo = value;
    owner.DisplaySelector = this.Text;
    this.FormatInfoChanged?.Invoke(owner, EventArgs.Empty);
  }

  /// <summary>
  /// An item's text the way Windows Forms' <c>GetItemText</c> makes it: the display member's value, written
  /// in the current culture — or, with formatting on, through the <see cref="Format"/> event first and then
  /// <see cref="FormatString"/> and <see cref="FormatInfo"/>.
  /// </summary>
  private string ItemText(object? item) {
    if (item is null)
      return string.Empty;

    var value = Read(_displayAccessor, this.DisplayMember, ref _display, item);
    if (!this.FormattingEnabled)
      return value is null ? string.Empty : Convert.ToString(value, CultureInfo.CurrentCulture) ?? string.Empty;

    if (this.Format is { } handler) {
      // One set of arguments for every item; a handler that formats another item from inside gets its own.
      var args = _formatting ? new ListControlConvertEventArgs(value, typeof(string), item) : _formatArgs ??= new(null, typeof(string), null);
      var nested = _formatting;
      _formatting = true;
      try {
        args.Reset(value, item);
        handler(owner, args);
        if (!ReferenceEquals(args.Value, item) && args.Value is string text)
          return text;
      } finally {
        _formatting = nested;
      }
    }

    return value switch {
      null => string.Empty,
      IFormattable formattable when this.FormatString.Length > 0 => formattable.ToString(this.FormatString, this.FormatInfo),
      _ => Convert.ToString(value, this.FormatInfo ?? CultureInfo.CurrentCulture) ?? string.Empty,
    };
  }

  /// <summary>The currency manager of the binding source the list is bound to, or <see langword="null"/>.</summary>
  public CurrencyManager? Manager => _source?.CurrencyManager;

  /// <summary>The display member's value of <paramref name="item"/>, unformatted: the item itself without a display member.</summary>
  public object? DisplayValue(object item) => Read(_displayAccessor, this.DisplayMember, ref _display, item);

  /// <summary>The value of the named member of <paramref name="item"/> (the last part of a dotted path), or the item itself without such a member.</summary>
  public static object? Member(object? item, string? field) {
    if (item is null || string.IsNullOrEmpty(field))
      return item;

    var dot = field.LastIndexOf('.');
    return BindableMembers.Find(item, dot < 0 ? field : field[(dot + 1)..]) is { } accessor ? accessor(item) : item;
  }

  private object? ItemValue(object? item) => item is null ? null : Read(_valueAccessor, this.ValueMember, ref _value, item);

  /// <summary>The value a member reads off an item: the typed accessor, else the named member, else the item itself.</summary>
  private static object? Read(Func<object?, object?>? typed, string name, ref MemberCache cache, object item) {
    if (typed is not null)
      return typed(item);
    if (name.Length == 0)
      return item;

    var type = item.GetType();
    if (cache.Type != type) {
      // A path such as "Customers.Name" names the field last, as in Windows Forms' BindingMemberInfo.
      var dot = name.LastIndexOf('.');
      cache = new(type, BindableMembers.Find(item, dot < 0 ? name : name[(dot + 1)..]));
    }

    return cache.Accessor is { } accessor ? accessor(item) : item;
  }

  /// <summary>A member resolved for the last item type seen; lists are almost always of one type.</summary>
  private readonly record struct MemberCache(Type? Type, Func<object?, object?>? Accessor);
}
