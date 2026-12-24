using System.Collections;
using System.Runtime.CompilerServices;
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
public class BindingContext : IEnumerable<BindingManagerBase> {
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

  /// <inheritdoc/>
  public IEnumerator<BindingManagerBase> GetEnumerator() => _managers.Values.GetEnumerator();

  IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();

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
  private readonly struct Key(object dataSource, string dataMember) : IEquatable<Key> {
    private readonly object _dataSource = dataSource;
    private readonly string _dataMember = dataMember;

    public bool Equals(Key other) => ReferenceEquals(_dataSource, other._dataSource) && string.Equals(_dataMember, other._dataMember, StringComparison.OrdinalIgnoreCase);

    public override bool Equals(object? obj) => obj is Key other && this.Equals(other);

    public override int GetHashCode() => HashCode.Combine(RuntimeHelpers.GetHashCode(_dataSource), StringComparer.OrdinalIgnoreCase.GetHashCode(_dataMember));
  }
}
