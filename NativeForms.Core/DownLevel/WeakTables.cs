#if !(NETCOREAPP2_0_OR_GREATER || NETSTANDARD2_1_OR_GREATER)
using System.Runtime.CompilerServices;

namespace Hawkynt.NativeForms;

/// <summary>What <see cref="ConditionalWeakTable{TKey, TValue}"/> lacks before .NET Core 2.0.</summary>
internal static class WeakTables {
  /// <summary>Stores <paramref name="value"/> for <paramref name="key"/>, in place of the one there. The toolkit calls it from the UI thread only.</summary>
  public static void AddOrUpdate<TKey, TValue>(this ConditionalWeakTable<TKey, TValue> table, TKey key, TValue value) where TKey : class where TValue : class {
    table.Remove(key);
    table.Add(key, value);
  }
}
#endif
