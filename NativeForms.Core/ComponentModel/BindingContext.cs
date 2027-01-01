using System.Collections;
using System.Runtime.CompilerServices;
using CollectionChangeAction = System.ComponentModel.CollectionChangeAction;
using CollectionChangeEventArgs = System.ComponentModel.CollectionChangeEventArgs;
using CollectionChangeEventHandler = System.ComponentModel.CollectionChangeEventHandler;
using IListSource = System.ComponentModel.IListSource;

namespace Hawkynt.NativeForms;

/// <summary>
/// The currencies of a form (or of any container that sets its own): one <see cref="BindingManagerBase"/> per
/// data source, so every control bound to the same list follows the same current item.
/// <see cref="Control.BindingContext"/> hands it to the controls below.
/// </summary>
/// <remarks>
/// A <see cref="BindingSource"/> is its own currency (<see cref="BindingSource.CurrencyManager"/>), whatever the
/// context. A list, or a list source such as a <c>DataTable</c>, gets a <see cref="CurrencyManager"/>; any other
/// object a <see cref="PropertyManager"/>. A data member navigates from there:
/// <c>context[customers, "Orders"]</c> follows the orders of the current customer.
/// </remarks>
public partial class BindingContext : IEnumerable<BindingManagerBase> {
  private readonly Dictionary<Key, BindingManagerBase> _managers = new();

  /// <summary>The currency of <paramref name="dataSource"/>.</summary>
  public BindingManagerBase this[object dataSource] => this[dataSource, null];

  /// <summary>The currency of <paramref name="dataMember"/> of <paramref name="dataSource"/>.</summary>
  /// <exception cref="ArgumentNullException"><paramref name="dataSource"/> is <see langword="null"/>.</exception>
  public BindingManagerBase this[object dataSource, string? dataMember] {
    get {
      ArgumentNullException.ThrowIfNull(dataSource);
      dataMember ??= string.Empty;
      if (dataMember.Length == 0 && dataSource is BindingSource source)
        return source.CurrencyManager;

      var key = new Key(dataSource, dataMember);
      if (_managers.TryGetValue(key, out var manager))
        return manager;

      // A source of lists (a DataSet) has no current item of its own: its path starts at it, with a table.
      manager = dataMember.Length > 0 ? this.Related(dataSource, dataMember)
        : dataSource is IListSource { ContainsListCollection: true } ? new PropertyManager(dataSource)
        : dataSource is IList or IListSource or IEnumerable and not string ? new BindingSource(dataSource, null).CurrencyManager
        : new PropertyManager(dataSource);
      _managers[key] = manager;
      return manager;
    }
  }

  /// <summary>The number of currencies made so far (a binding source's own are not counted).</summary>
  public int Count => _managers.Count;

  /// <summary>Whether the context has made the currency of <paramref name="dataSource"/>.</summary>
  public bool Contains(object dataSource) => this.Contains(dataSource, null);

  /// <summary>Whether the context has made the currency of <paramref name="dataMember"/> of <paramref name="dataSource"/>.</summary>
  public bool Contains(object dataSource, string? dataMember) => _managers.ContainsKey(new(dataSource, dataMember ?? string.Empty));

  /// <summary>Always <see langword="false"/>: currencies are made on demand.</summary>
  public bool IsReadOnly => false;

  /// <summary>Raised after a currency was added or removed through <see cref="Add"/> or <see cref="Remove"/>, or the context was cleared.</summary>
  /// <remarks>Windows Forms throws when this is subscribed; here it is raised.</remarks>
  public event CollectionChangeEventHandler? CollectionChanged;

  /// <summary>Makes <paramref name="listManager"/> the currency of <paramref name="dataSource"/>.</summary>
  /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
  protected internal void Add(object dataSource, BindingManagerBase listManager) {
    this.AddCore(dataSource, listManager);
    this.OnCollectionChanged(new(CollectionChangeAction.Add, dataSource));
  }

  /// <summary>Holds <paramref name="listManager"/> as the currency of <paramref name="dataSource"/>.</summary>
  /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
  protected virtual void AddCore(object dataSource, BindingManagerBase listManager) {
    ArgumentNullException.ThrowIfNull(dataSource);
    ArgumentNullException.ThrowIfNull(listManager);
    _managers[new(dataSource, string.Empty)] = listManager;
  }

  /// <summary>Forgets the currency of <paramref name="dataSource"/>; the next lookup makes a new one.</summary>
  /// <exception cref="ArgumentNullException"><paramref name="dataSource"/> is <see langword="null"/>.</exception>
  protected internal void Remove(object dataSource) {
    this.RemoveCore(dataSource);
    this.OnCollectionChanged(new(CollectionChangeAction.Remove, dataSource));
  }

  /// <summary>Drops the currency of <paramref name="dataSource"/>.</summary>
  /// <exception cref="ArgumentNullException"><paramref name="dataSource"/> is <see langword="null"/>.</exception>
  protected virtual void RemoveCore(object dataSource) {
    ArgumentNullException.ThrowIfNull(dataSource);
    _managers.Remove(new(dataSource, string.Empty));
  }

  /// <summary>Forgets every currency.</summary>
  protected internal void Clear() {
    this.ClearCore();
    this.OnCollectionChanged(new(CollectionChangeAction.Refresh, null));
  }

  /// <summary>Drops every currency.</summary>
  protected virtual void ClearCore() => _managers.Clear();

  /// <summary>Raises <see cref="CollectionChanged"/>.</summary>
  protected virtual void OnCollectionChanged(CollectionChangeEventArgs ccevent) => this.CollectionChanged?.Invoke(this, ccevent);

  /// <summary>
  /// Moves <paramref name="binding"/> to the currency of its data source in <paramref name="newBindingContext"/>, or only
  /// out of its currency for <see langword="null"/>. A binding no control holds yet binds when one adds it.
  /// </summary>
  /// <exception cref="ArgumentNullException"><paramref name="binding"/> is <see langword="null"/>.</exception>
  public static void UpdateBinding(BindingContext? newBindingContext, Binding binding) {
    ArgumentNullException.ThrowIfNull(binding);
    binding.UpdateContext(newBindingContext);
  }

  /// <inheritdoc/>
  public IEnumerator<BindingManagerBase> GetEnumerator() => _managers.Values.GetEnumerator();

  IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();

  /// <summary>
  /// The currency of the table <paramref name="member"/> of a source of lists: the one its path already has, else that
  /// of <paramref name="table"/>, which the path keeps from then on. Bindings that name the table and ones with
  /// compiled members so follow the same row.
  /// </summary>
  internal BindingManagerBase TableOf(object source, string member, object table) {
    var key = new Key(source, member);
    return _managers.TryGetValue(key, out var manager) ? manager : _managers[key] = this[table];
  }

  /// <summary>The currency of a member: a binding source over the parent's, which follows its current item.</summary>
  private BindingManagerBase Related(object dataSource, string dataMember) {
    var dot = dataMember.LastIndexOf('.');
    var parent = dot < 0 ? this[dataSource] : this[dataSource, dataMember[..dot]];
    var field = dataMember[(dot + 1)..];
    return parent is CurrencyManager list
      ? new BindingSource(list.Source, field).CurrencyManager
      : new BindingSource(parent.Current, field).CurrencyManager;
  }

  /// <summary>A data source by reference and a member ignoring case, as Windows Forms keys its currencies.</summary>
  private readonly partial struct Key(object dataSource, string dataMember) : IEquatable<Key> {
    private readonly object _dataSource = dataSource;
    private readonly string _dataMember = dataMember;

    public bool Equals(Key other) => ReferenceEquals(_dataSource, other._dataSource) && string.Equals(_dataMember, other._dataMember, StringComparison.OrdinalIgnoreCase);

    public override bool Equals(object? obj) => obj is Key other && this.Equals(other);

    public override int GetHashCode() => HashCode.Combine(ReferenceEqualityComparer.Instance.GetHashCode(_dataSource), StringComparer.OrdinalIgnoreCase.GetHashCode(_dataMember));
  }
}
