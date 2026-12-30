#if NETFRAMEWORK && !NET46_OR_GREATER
namespace Hawkynt.NativeForms;

/// <summary>
/// A <see cref="HashSet{T}"/> seen as an <see cref="IReadOnlyCollection{T}"/>, which it implements
/// itself only from .NET Framework 4.6. Still an <see cref="ICollection{T}"/>, so a membership test
/// through LINQ keeps the set's constant-time lookup.
/// </summary>
internal sealed partial class ReadOnlySetView<T>(HashSet<T> set) : IReadOnlyCollection<T>, ICollection<T> {
  public int Count => set.Count;
  public bool IsReadOnly => true;
  public bool Contains(T item) => set.Contains(item);
  public void CopyTo(T[] array, int arrayIndex) => set.CopyTo(array, arrayIndex);
  public IEnumerator<T> GetEnumerator() => set.GetEnumerator();
  System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => set.GetEnumerator();
  void ICollection<T>.Add(T item) => throw new NotSupportedException();
  void ICollection<T>.Clear() => throw new NotSupportedException();
  bool ICollection<T>.Remove(T item) => throw new NotSupportedException();
}
#endif
