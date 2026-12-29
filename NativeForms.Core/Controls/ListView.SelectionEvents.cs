namespace Hawkynt.NativeForms;

// Per-item selection notifications: ItemSelectionChanged for single items, and in virtual mode
// VirtualItemsSelectionRangeChanged for runs, so a range over a million virtual rows is one event.
public partial class ListView {
  /// <summary>
  /// Raised for every item whose selection changes, after the selection holds the change and before the
  /// gesture's <see cref="SelectedIndexChanged"/>. In <see cref="VirtualMode"/> a run selected or deselected at
  /// once (Shift ranges, clearing several rows) raises <see cref="VirtualItemsSelectionRangeChanged"/> instead,
  /// as in WinForms.
  /// </summary>
  public event EventHandler<ListViewItemSelectionChangedEventArgs>? ItemSelectionChanged {
    add => this.Opt.ItemSelectionChanged += value;
    remove {
      if (_options is { } options)
        options.ItemSelectionChanged -= value;
    }
  }

  /// <summary>Raised in <see cref="VirtualMode"/> when a run of rows is selected or deselected at once; see
  /// <see cref="ItemSelectionChanged"/>.</summary>
  public event EventHandler<ListViewVirtualItemsSelectionRangeChangedEventArgs>? VirtualItemsSelectionRangeChanged {
    add => this.Opt.VirtualItemsSelectionRangeChanged += value;
    remove {
      if (_options is { } options)
        options.VirtualItemsSelectionRangeChanged -= value;
    }
  }

  /// <summary>Raises <see cref="ItemSelectionChanged"/>.</summary>
  protected virtual void OnItemSelectionChanged(ListViewItemSelectionChangedEventArgs e) => _options?.ItemSelectionChanged?.Invoke(this, e);

  /// <summary>Raises <see cref="VirtualItemsSelectionRangeChanged"/>.</summary>
  protected virtual void OnVirtualItemsSelectionRangeChanged(ListViewVirtualItemsSelectionRangeChangedEventArgs e)
      => _options?.VirtualItemsSelectionRangeChanged?.Invoke(this, e);

  /// <summary>Whether anybody listens to per-item selection changes, so the selection core only does the
  /// bookkeeping for them when it is wanted.</summary>
  private bool HasSelectionListeners
      => _options is { } options && (options.ItemSelectionChanged is not null || options.VirtualItemsSelectionRangeChanged is not null);

  /// <summary>Reports one item's new selection state.</summary>
  private void NotifyItemSelection(int index, bool selected) {
    if (_options?.ItemSelectionChanged is null || !this.TellsOfChanges || !this.TryGetRowItem(index, out var item))
      return;

    this.OnItemSelectionChanged(new ListViewItemSelectionChangedEventArgs(item, index, selected));
  }

  /// <summary>Reports a run of rows: one range event in virtual mode (a single row as an item event), an
  /// item event per row otherwise.</summary>
  private void NotifyRangeSelection(int low, int high, bool selected) {
    if (!this.TellsOfChanges)
      return;

    if (this.VirtualMode && low < high) {
      this.OnVirtualItemsSelectionRangeChanged(new ListViewVirtualItemsSelectionRangeChangedEventArgs(low, high, selected));
      return;
    }

    for (var i = low; i <= high; ++i)
      this.NotifyItemSelection(i, selected);
  }

  /// <summary>Reports the rows of a selection that was just cleared or, with the control, first shown, as runs of consecutive indices.</summary>
  private void NotifyRuns(int[] rows, bool selected) {
    var start = 0;
    for (var i = 1; i <= rows.Length; ++i) {
      if (i < rows.Length && rows[i] == rows[i - 1] + 1)
        continue;

      this.NotifyRangeSelection(rows[start], rows[i - 1], selected);
      start = i;
    }
  }
}
