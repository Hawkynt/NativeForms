using ListSortDescription = System.ComponentModel.ListSortDescription;
using ListSortDescriptionCollection = System.ComponentModel.ListSortDescriptionCollection;
using ListSortDirection = System.ComponentModel.ListSortDirection;
using PropertyDescriptor = System.ComponentModel.PropertyDescriptor;
using PropertyDescriptorCollection = System.ComponentModel.PropertyDescriptorCollection;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

// What the source tells about its items in Windows Forms' descriptor terms: their properties, the list's name, the
// sort as descriptors, what it supports, and the currencies of related lists.
public partial class BindingSource : ICurrencyManagerProvider {
  /// <summary>The sort <see cref="ApplySort(ListSortDescriptionCollection)"/> set, or <see langword="null"/>.</summary>
  private ListSortDescriptionCollection? _sortDescriptions;

  /// <summary>The binding sources <see cref="GetRelatedCurrencyManager"/> made, by member.</summary>
  private Dictionary<string, BindingSource>? _related;

  /// <summary>The properties of the items, or of the list <paramref name="listAccessors"/> lead to from them (<see cref="ListBindingHelper"/>).</summary>
  public virtual PropertyDescriptorCollection GetItemProperties(PropertyDescriptor[]? listAccessors)
    => ListBindingHelper.GetListItemProperties(_list, listAccessors);

  /// <summary>The name of the list, or of the list <paramref name="listAccessors"/> lead to (<see cref="ListBindingHelper"/>).</summary>
  public virtual string GetListName(PropertyDescriptor[]? listAccessors) => ListBindingHelper.GetListName(_list, listAccessors);

  /// <summary>
  /// The currency of the list <paramref name="dataMember"/> of the current item, made once per member and following
  /// the current item from then on; <see cref="CurrencyManager"/> for an empty member. A dotted member goes on from
  /// the related list's current item.
  /// </summary>
  public virtual CurrencyManager GetRelatedCurrencyManager(string? dataMember) {
    if (string.IsNullOrEmpty(dataMember))
      return this.CurrencyManager;

    var dot = dataMember.IndexOf('.');
    var member = dot < 0 ? dataMember : dataMember[..dot];
    _related ??= new(StringComparer.OrdinalIgnoreCase);
    if (!_related.TryGetValue(member, out var related))
      _related[member] = related = new(this, member);

    return dot < 0 ? related.CurrencyManager : related.GetRelatedCurrencyManager(dataMember[(dot + 1)..]);
  }

  /// <summary>Lets the list decide again whether <see cref="AddNew"/> may add an item, after <see cref="AllowNew"/> was set.</summary>
  public void ResetAllowNew() {
    if (_allowNew is null)
      return;

    _allowNew = null;
    this.RaiseUnobserved(new(ListChangeType.Reset, -1));
  }

  /// <summary>Orders the items by <paramref name="property"/>: what a grid's column header sorts with.</summary>
  public virtual void ApplySort(PropertyDescriptor property, ListSortDirection sort) {
    ArgumentNullException.ThrowIfNull(property);
    this.ApplySort(new ListSortDescriptionCollection([new(property, sort)]));
  }

  /// <summary>Orders the items by every description in turn, a later one breaking the ties of those before.</summary>
  /// <exception cref="ArgumentException">A description has no property.</exception>
  public virtual void ApplySort(ListSortDescriptionCollection sorts) {
    ArgumentNullException.ThrowIfNull(sorts);
    var keys = new (PropertyDescriptor Property, bool Descending)[sorts.Count];
    for (var i = 0; i < keys.Length; ++i)
      keys[i] = sorts[i] is { PropertyDescriptor: { } property } description
        ? (property, description.SortDirection == ListSortDirection.Descending)
        : throw new ArgumentException("Every sort description needs a property.", nameof(sorts));

    _sort = null;
    _sortDescriptions = sorts;
    _sortComparison = (a, b) => {
      foreach (var (property, descending) in keys) {
        var result = CompareValues(a is null ? null : property.GetValue(a), b is null ? null : property.GetValue(b));
        if (result != 0)
          return descending ? -result : result;
      }

      return 0;
    };
    this.RebuildView();
  }

  /// <summary>
  /// The sort as descriptions: those <see cref="ApplySort(ListSortDescriptionCollection)"/> set, or those of the
  /// members <see cref="Sort"/> names that the items have; empty when the source shows the list's own order.
  /// </summary>
  public ListSortDescriptionCollection SortDescriptions {
    get {
      if (_sortDescriptions is { } set)
        return set;
      if (string.IsNullOrWhiteSpace(_sort))
        return new();

      var properties = this.GetItemProperties(null);
      var descriptions = new List<ListSortDescription>();
      foreach (var (member, descending) in ParseSort(_sort))
        if (properties.Find(member, ignoreCase: true) is { } property)
          descriptions.Add(new(property, descending ? ListSortDirection.Descending : ListSortDirection.Ascending));

      return new([.. descriptions]);
    }
  }

  /// <summary>The property the items are sorted by first, or <see langword="null"/>.</summary>
  public PropertyDescriptor? SortProperty => this.SortDescriptions is { Count: > 0 } sorts ? sorts[0]?.PropertyDescriptor : null;

  /// <summary>The direction of the first sort; ascending when the source does not sort.</summary>
  public ListSortDirection SortDirection => this.SortDescriptions is { Count: > 0 } sorts && sorts[0] is { } first ? first.SortDirection : ListSortDirection.Ascending;

  /// <summary>Always <see langword="true"/>: the source sorts by one property.</summary>
  public bool SupportsSorting => true;

  /// <summary>Always <see langword="true"/>: the source sorts by several properties.</summary>
  public bool SupportsAdvancedSorting => true;

  /// <summary>Always <see langword="true"/>: the source filters itself.</summary>
  public bool SupportsFiltering => true;

  /// <summary>Always <see langword="true"/>: <see cref="Find(string, object?)"/> searches the items.</summary>
  public bool SupportsSearching => true;

  /// <summary>Always <see langword="true"/>: the source raises <see cref="ListChanged"/>.</summary>
  public bool SupportsChangeNotification => true;
}
