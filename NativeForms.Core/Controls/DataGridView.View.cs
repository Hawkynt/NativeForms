using System.Drawing;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

// Sorting events, scroll bars and sizing to the content (#449). The events live in the control's sparse event
// list and the two settings in one lazily made part, so a grid that uses none of it pays nothing.
public partial class DataGridView {
  private static readonly object _sortCompareEvent = new();
  private static readonly object _sortedEvent = new();

  /// <summary>The scroll bar and column auto-size settings, made on first use.</summary>
  private sealed class ViewState {
    public ScrollBars ScrollBars = ScrollBars.Both;
    public DataGridViewAutoSizeColumnMode AutoSizeColumnsMode;
  }

  private ViewState? _view;

  /// <summary>
  /// Which scroll bars show once the content overflows the viewport. A bar left out never shows; the wheel and
  /// the keyboard still scroll that way. Defaults to <see cref="ScrollBars.Both"/>.
  /// </summary>
  public ScrollBars ScrollBars {
    get => _view?.ScrollBars ?? ScrollBars.Both;
    set {
      if (value == this.ScrollBars)
        return;

      (_view ??= new()).ScrollBars = value;
      this.Invalidate();
    }
  }

  /// <summary>
  /// The auto-size mode of every column whose own <see cref="DataGridViewColumn.AutoSizeMode"/> is
  /// <see cref="DataGridViewAutoSizeColumnMode.None"/>. Defaults to <see cref="DataGridViewAutoSizeColumnMode.None"/>.
  /// </summary>
  public DataGridViewAutoSizeColumnMode AutoSizeColumnsMode {
    get => _view?.AutoSizeColumnsMode ?? DataGridViewAutoSizeColumnMode.None;
    set {
      if (value == this.AutoSizeColumnsMode)
        return;

      (_view ??= new()).AutoSizeColumnsMode = value;
      this.Invalidate();
      this.RaiseChanged(_autoSizeColumnsModeChangedEvent);
    }
  }

  /// <summary>Raised for every pair of rows a sort compares while the column has no
  /// <see cref="DataGridViewColumn.SortComparison"/> deciding it; a handled comparison wins over the default
  /// order of the cell values. Not raised in <see cref="VirtualMode"/>, where the source sorts.</summary>
  public event EventHandler<DataGridViewSortCompareEventArgs>? SortCompare {
    add => this.AddHandler(_sortCompareEvent, value);
    remove => this.RemoveHandler(_sortCompareEvent, value);
  }

  /// <summary>Raised after <see cref="Sort(DataGridViewColumn?, SortOrder)"/>, or a header click, sorted the rows.</summary>
  public event EventHandler? Sorted {
    add => this.AddHandler(_sortedEvent, value);
    remove => this.RemoveHandler(_sortedEvent, value);
  }

  /// <summary>Raises <see cref="SortCompare"/>.</summary>
  protected virtual void OnSortCompare(DataGridViewSortCompareEventArgs e)
      => (this.GetHandler(_sortCompareEvent) as EventHandler<DataGridViewSortCompareEventArgs>)?.Invoke(this, e);

  /// <summary>Raises <see cref="Sorted"/>.</summary>
  protected virtual void OnSorted(EventArgs e) => this.RaiseEvent(_sortedEvent, e);

  /// <inheritdoc cref="Control.AutoSize"/>
  /// <remarks>The grid fits its row headers and columns side by side and its header row and rows one under the
  /// other, plus the border, so no scroll bar shows; the container applies it in its layout pass. Offered to
  /// the designer, where Windows Forms keeps it hidden on a grid.</remarks>
  [DesignerBrowsable(true)]
  public override bool AutoSize {
    get => base.AutoSize;
    set => base.AutoSize = value;
  }

  /// <inheritdoc cref="Control.AutoSizeChanged"/>
  public new event EventHandler? AutoSizeChanged {
    add => base.AutoSizeChanged += value;
    remove => base.AutoSizeChanged -= value;
  }

  /// <inheritdoc/>
  private protected override Size GetPreferredSizeCore(Size proposedSize) {
    var border = this.BorderStyle == BorderStyle.None ? 0 : 2;
    var height = (long)this.HeaderHeight;
    if (this.VirtualMode)
      height += (long)Math.Max(0, this.RowSourceCount) * this.RowHeight;
    else
      for (var i = 0; i < this.Items.Count; ++i)
        if (!this.IsRowHidden(this.Items[i]))
          height += this.GetRowHeightFor(this.Items[i], i);

    if (this.ShowsNewRow)
      height += this.RowHeight;

    return new(this.ContentLeft + this.TotalColumnWidth + border, (int)Math.Min(int.MaxValue, height + border));
  }

  /// <summary>The auto-size mode that applies to a column: its own, or the grid's where its own is none.</summary>
  private DataGridViewAutoSizeColumnMode InheritedAutoSizeMode(DataGridViewColumn column)
      => column.AutoSizeMode != DataGridViewAutoSizeColumnMode.None ? column.AutoSizeMode : this.AutoSizeColumnsMode;

  private bool AllowsVerticalScrollBar => (this.ScrollBars & ScrollBars.Vertical) != 0;

  private bool AllowsHorizontalScrollBar => (this.ScrollBars & ScrollBars.Horizontal) != 0;

  /// <summary>Orders two rows through <see cref="SortCompare"/>, falling back to the column's order when no
  /// handler decides.</summary>
  private int CompareRowsThroughEvent(DataGridViewSortCompareEventArgs args, DataGridViewColumn column, object? x, object? y, int xIndex, int yIndex) {
    args.Reset(this.CellValue(column, x), this.CellValue(column, y), xIndex, yIndex);
    this.OnSortCompare(args);
    return args.Handled ? args.SortResult : this.CompareRows(column, x, y);
  }
}
