namespace Hawkynt.NativeForms;

/// <summary>
/// A row's header cell, as WinForms' <c>DataGridViewRowHeaderCell</c>: <see cref="DataGridViewRow.HeaderCell"/> hands
/// out a view over the row, keeping its <see cref="Value"/> and <see cref="ToolTipText"/> with the row item. The value
/// paints in the row header beside the current-row marker; <see cref="ErrorText"/> is the row's. One made with
/// <c>new</c> keeps its settings until a row's <see cref="DataGridViewRow.HeaderCell"/> takes them.
/// </summary>
public sealed partial class DataGridViewRowHeaderCell : IEquatable<DataGridViewRowHeaderCell> {
  private object? _value;
  private string _toolTipText = string.Empty;
  private string _errorText = string.Empty;
  private object? _tag;
  private ContextMenuStrip? _contextMenuStrip;
  private DataGridViewCellStyle _style;

  /// <summary>A header cell of no row, holding its own settings.</summary>
  public DataGridViewRowHeaderCell() => this.RowIndex = -1;

  internal DataGridViewRowHeaderCell(DataGridView grid, int rowIndex) => (this.DataGridView, this.RowIndex) = (grid, rowIndex);

  /// <summary>The grid, or <see langword="null"/> for one made on its own.</summary>
  public DataGridView? DataGridView { get; }

  /// <summary>The row's model index, or -1 for one made on its own.</summary>
  public int RowIndex { get; }

  /// <summary>A row header belongs to no column: <see langword="null"/>, as in WinForms.</summary>
  public DataGridViewColumn? OwningColumn => null;

  /// <summary>Data of the caller's own, kept with the row item.</summary>
  public object? Tag {
    get => this.DataGridView is { } grid ? grid.GetRowHeaderTag(this.RowIndex) : _tag;
    set {
      if (this.DataGridView is { } grid)
        grid.SetRowHeaderTag(this.RowIndex, value);
      else
        _tag = value;
    }
  }

  /// <summary>The menu a right-click on the header opens; <see cref="DataGridView.CellContextMenuStripNeeded"/> starts from
  /// it, and without one the row's and the grid's menu follow.</summary>
  public ContextMenuStrip? ContextMenuStrip {
    get => this.DataGridView is { } grid ? grid.GetRowHeaderContextMenuStrip(this.RowIndex) : _contextMenuStrip;
    set {
      if (this.DataGridView is { } grid)
        grid.SetRowHeaderContextMenuStrip(this.RowIndex, value);
      else
        _contextMenuStrip = value;
    }
  }

  /// <summary>The header's own style, over the grid's <see cref="DataGridView.RowHeaderDefaultCellStyle"/>; a value, so
  /// assign a changed copy.</summary>
  public DataGridViewCellStyle Style {
    get => this.DataGridView is { } grid ? grid.GetRowHeaderStyle(this.RowIndex) : _style;
    set {
      if (this.DataGridView is { } grid)
        grid.SetRowHeaderStyle(this.RowIndex, value);
      else
        _style = value;
    }
  }

  /// <summary>The style the header paints with, as WinForms' <c>InheritedStyle</c> walks it: its own <see cref="Style"/>,
  /// then the grid's <see cref="DataGridView.RowHeaderDefaultCellStyle"/> and <see cref="DataGridView.DefaultCellStyle"/>.</summary>
  public DataGridViewCellStyle InheritedStyle
      => this.DataGridView is { } grid
          ? this.Style.InheritFrom(grid.RowHeaderDefaultCellStyle).InheritFrom(grid.DefaultCellStyle)
          : this.Style;

  /// <summary>Headers never edit: always <see langword="true"/>; setting it throws <see cref="InvalidOperationException"/>.</summary>
  public bool ReadOnly {
    get => true;
    set => throw new InvalidOperationException("A header cell is always read-only.");
  }

  /// <summary>A row header's column index: -1, as in WinForms.</summary>
  public int ColumnIndex => -1;

  /// <summary>The row the header belongs to, or <see langword="null"/>.</summary>
  public DataGridViewRow? OwningRow => this.DataGridView is { } grid ? new(grid, this.RowIndex) : null;

  /// <summary>What the header shows (a row number, a mark), painted as text; <see langword="null"/> for nothing.</summary>
  public object? Value {
    get => this.DataGridView is { } grid ? grid.GetRowHeaderValue(this.RowIndex) : _value;
    set {
      if (this.DataGridView is { } grid)
        grid.SetRowHeaderValue(this.RowIndex, value);
      else
        _value = value;
    }
  }

  /// <summary>The value as it is painted.</summary>
  public object? FormattedValue => this.Value as string ?? this.Value?.ToString() ?? string.Empty;

  /// <summary>The tip the header shows while <see cref="DataGridView.ShowCellToolTips"/> is on; the row's error text
  /// comes first while <see cref="DataGridView.ShowRowErrors"/> is on. Empty for none.</summary>
  public string ToolTipText {
    get => this.DataGridView is { } grid ? grid.GetRowHeaderToolTipText(this.RowIndex) : _toolTipText;
    set {
      if (this.DataGridView is { } grid)
        grid.SetRowHeaderToolTipText(this.RowIndex, value);
      else
        _toolTipText = value ?? string.Empty;
    }
  }

  /// <summary>The row's <see cref="DataGridViewRow.ErrorText"/>.</summary>
  public string ErrorText {
    get => this.OwningRow?.ErrorText ?? _errorText;
    set {
      if (this.OwningRow is { } row)
        row.ErrorText = value;
      else
        _errorText = value ?? string.Empty;
    }
  }

  /// <inheritdoc/>
  public bool Equals(DataGridViewRowHeaderCell? other)
      => other is not null && (this.DataGridView is null ? ReferenceEquals(this, other)
          : ReferenceEquals(other.DataGridView, this.DataGridView) && other.RowIndex == this.RowIndex);

  /// <inheritdoc/>
  public override bool Equals(object? obj) => this.Equals(obj as DataGridViewRowHeaderCell);

  /// <inheritdoc/>
  public override int GetHashCode() => this.DataGridView is null ? base.GetHashCode() : HashCode.Combine(this.DataGridView, this.RowIndex);

  /// <inheritdoc/>
  public override string ToString() => $"DataGridViewRowHeaderCell {{ RowIndex={this.RowIndex} }}";
}
