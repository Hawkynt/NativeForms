namespace Hawkynt.NativeForms;

// Application.AddMessageFilter (#578). The filters are one static array, replaced on every change, so the loop
// reads it without a lock or a copy and a filter may add or remove filters while it runs.
public static partial class Application {
  private static IMessageFilter[] _messageFilters = [];

  /// <summary>
  /// Adds a filter that sees messages before they are dispatched. Win32 offers it every message its loops take
  /// from the queue; GTK and Cocoa offer the input messages they synthesize (<c>docs/backends.md</c>).
  /// </summary>
  public static void AddMessageFilter(IMessageFilter value) {
    ArgumentNullException.ThrowIfNull(value);
    _messageFilters = [.. _messageFilters, value];
  }

  /// <summary>Removes a filter <see cref="AddMessageFilter"/> added; one that is not there is ignored.</summary>
  public static void RemoveMessageFilter(IMessageFilter value) {
    var filters = _messageFilters;
    var index = Array.IndexOf(filters, value);
    if (index < 0)
      return;

    var rest = new IMessageFilter[filters.Length - 1];
    Array.Copy(filters, rest, index);
    Array.Copy(filters, index + 1, rest, index, rest.Length - index);
    _messageFilters = rest;
  }

  /// <summary>Whether any filter is installed: backends synthesize nothing while there is none.</summary>
  internal static bool HasMessageFilters => _messageFilters.Length != 0;

  /// <summary>
  /// Offers <paramref name="message"/> to the filters in the order they were added, and answers whether one swallowed
  /// it; the first that does ends the chain, as in Windows Forms. The backends run it on what their loops take.
  /// </summary>
  public static bool FilterMessage(ref Message message) {
    foreach (var filter in _messageFilters)
      if (filter.PreFilterMessage(ref message))
        return true;
    return false;
  }
}
