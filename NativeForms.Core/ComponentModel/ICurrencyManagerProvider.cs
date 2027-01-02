namespace Hawkynt.NativeForms;

/// <summary>A data source with a currency of its own and of its related lists: a <see cref="BindingSource"/>.</summary>
public interface ICurrencyManagerProvider {
  /// <summary>The currency of the data source itself.</summary>
  CurrencyManager CurrencyManager { get; }

  /// <summary>The currency of the list <paramref name="dataMember"/> of the current item; <see cref="CurrencyManager"/> for an empty member.</summary>
  CurrencyManager GetRelatedCurrencyManager(string? dataMember);
}
