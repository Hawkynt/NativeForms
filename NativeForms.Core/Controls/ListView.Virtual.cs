using System.Drawing;

namespace Hawkynt.NativeForms;

// Virtual mode beyond RetrieveVirtualItem: the cache hint before a paint fetches rows, and the search
// the list cannot run over rows it does not hold.
public partial class ListView {
  /// <summary>
  /// Raised in <see cref="VirtualMode"/> before a paint asks <see cref="RetrieveVirtualItem"/> for rows the
  /// previous paint did not show, naming the whole visible range so the handler can load it in one go.
  /// A repaint of the same rows raises nothing.
  /// </summary>
  public event EventHandler<CacheVirtualItemsEventArgs>? CacheVirtualItems {
    add => this.Opt.CacheVirtualItems += value;
    remove {
      if (_options is { } options)
        options.CacheVirtualItems -= value;
    }
  }

  /// <summary>
  /// Raised in <see cref="VirtualMode"/> by <see cref="FindItemWithText(string, bool, int, bool)"/> and by letters typed on the list: the
  /// handler looks the text up in its own rows and sets <see cref="SearchForVirtualItemEventArgs.Index"/>.
  /// </summary>
  public event EventHandler<SearchForVirtualItemEventArgs>? SearchForVirtualItem {
    add => this.Opt.SearchForVirtualItem += value;
    remove {
      if (_options is { } options)
        options.SearchForVirtualItem -= value;
    }
  }

  /// <summary>Raises <see cref="CacheVirtualItems"/>.</summary>
  protected virtual void OnCacheVirtualItems(CacheVirtualItemsEventArgs e) => _options?.CacheVirtualItems?.Invoke(this, e);

  /// <summary>Raises <see cref="SearchForVirtualItem"/>.</summary>
  protected virtual void OnSearchForVirtualItem(SearchForVirtualItemEventArgs e) => _options?.SearchForVirtualItem?.Invoke(this, e);

  /// <summary>The first item whose label starts with <paramref name="text"/> (ignoring case), or <see langword="null"/>.</summary>
  public ListViewItem? FindItemWithText(string text) => this.FindItemWithText(text, includeSubItemsInSearch: false, startIndex: 0, isPrefixSearch: true);

  /// <summary>The first item from <paramref name="startIndex"/> on whose label (or, with
  /// <paramref name="includeSubItemsInSearch"/>, a sub-item) starts with <paramref name="text"/>, ignoring case.</summary>
  public ListViewItem? FindItemWithText(string text, bool includeSubItemsInSearch, int startIndex)
      => this.FindItemWithText(text, includeSubItemsInSearch, startIndex, isPrefixSearch: true);

  /// <summary>
  /// The first item from <paramref name="startIndex"/> on whose label (or, with
  /// <paramref name="includeSubItemsInSearch"/>, a sub-item) starts with — or, without
  /// <paramref name="isPrefixSearch"/>, equals — <paramref name="text"/>, ignoring case; <see langword="null"/>
  /// for none. In <see cref="VirtualMode"/> the list asks <see cref="SearchForVirtualItem"/> and returns the
  /// row the handler names.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="startIndex"/> is outside the rows.</exception>
  public ListViewItem? FindItemWithText(string text, bool includeSubItemsInSearch, int startIndex, bool isPrefixSearch) {
    ArgumentNullException.ThrowIfNull(text);
    var count = this.RowSourceCount;
    if (count == 0)
      return null;

    ArgumentOutOfRangeException.ThrowIfNegative(startIndex);
    ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(startIndex, count);

    if (this.VirtualMode) {
      var args = new SearchForVirtualItemEventArgs(true, isPrefixSearch, includeSubItemsInSearch, text, Point.Empty, SearchDirectionHint.Down, startIndex);
      this.OnSearchForVirtualItem(args);
      return args.Index >= 0 && args.Index < this.RowSourceCount && this.TryGetRowItem(args.Index, out var found) ? found : null;
    }

    for (var i = startIndex; i < count; ++i) {
      var item = this.Items[i];
      if (Matches(item.Text, text, isPrefixSearch))
        return item;

      if (!includeSubItemsInSearch)
        continue;

      for (var s = 0; s < item.SubItems.Count; ++s)
        if (Matches(item.SubItems[s], text, isPrefixSearch))
          return item;
    }

    return null;
  }

  private static bool Matches(string candidate, string text, bool prefix)
      => prefix ? candidate.StartsWith(text, StringComparison.CurrentCultureIgnoreCase) : string.Equals(candidate, text, StringComparison.CurrentCultureIgnoreCase);

  /// <summary>
  /// Asks <see cref="RetrieveVirtualItem"/> for a row, with the one instance of the arguments: it is taken while a handler
  /// has it, so a handler that asks the list for another row gets its own.
  /// </summary>
  private (ListViewItem? Item, bool EndOfList) Retrieve(int index) {
    if (this.RetrieveVirtualItem is not { } handler)
      return default;

    var options = this.Opt;
    var args = options.RetrieveArgs ?? new(index);
    options.RetrieveArgs = null;
    args.ItemIndex = index;
    handler(this, args);
    var answer = (args.Item, args.EndOfList);
    (args.Item, args.EndOfList) = (null, false); // the row is the handler's, and the next request starts clean
    options.RetrieveArgs = args;
    return answer;
  }

  /// <summary>Raises <see cref="CacheVirtualItems"/> for the rows this paint shows, when they differ from the last ones.</summary>
  private void HintVirtualCache() {
    if (_options is not { CacheVirtualItems: not null } options)
      return;

    var count = this.RowSourceCount;
    if (count == 0)
      return;

    var perRow = this.ItemsPerRow;
    var start = Math.Min(count - 1, _topIndex * perRow);
    var end = Math.Min(count - 1, ((_topIndex + this.VisibleRowCount + 1) * perRow) - 1);
    if (start == options.CacheStart && end == options.CacheEnd)
      return;

    options.CacheStart = start;
    options.CacheEnd = end;
    var args = options.CacheArgs ?? new(start, end);
    options.CacheArgs = null;
    (args.StartIndex, args.EndIndex) = (start, end);
    this.OnCacheVirtualItems(args);
    options.CacheArgs = args;
  }
}
