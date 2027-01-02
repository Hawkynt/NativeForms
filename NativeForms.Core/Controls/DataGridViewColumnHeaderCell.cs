namespace Hawkynt.NativeForms;

/// <summary>
/// A column's header cell, as WinForms' <c>DataGridViewColumnHeaderCell</c>: <see cref="DataGridViewColumn.HeaderCell"/>
/// hands out a view over the column, so <see cref="Value"/> is its <see cref="DataGridViewColumn.HeaderText"/>. One made
/// with <c>new</c> keeps its settings until a column's <see cref="DataGridViewColumn.HeaderCell"/> takes them.
/// </summary>
public sealed partial class DataGridViewColumnHeaderCell : IEquatable<DataGridViewColumnHeaderCell> {
  private object? _value;
  private string _toolTipText = string.Empty;
  private DataGridViewCellStyle _style;
  private SortOrder _sortGlyph;
  private object? _tag;
  private ContextMenuStrip? _contextMenuStrip;

  /// <summary>A header cell of no column, holding its own settings.</summary>
  public DataGridViewColumnHeaderCell() { }

  internal DataGridViewColumnHeaderCell(DataGridViewColumn column) => this.OwningColumn = column;

  /// <summary>The column the header belongs to, or <see langword="null"/> for one made on its own.</summary>
  public DataGridViewColumn? OwningColumn { get; }

  /// <summary>A column header belongs to no row: <see langword="null"/>, as in WinForms.</summary>
  public DataGridViewRow? OwningRow => null;

  /// <summary>Data of the caller's own, kept with the column.</summary>
  public object? Tag {
    get => this.OwningColumn is { } column ? column.HeaderTag : _tag;
    set {
      if (this.OwningColumn is { } column)
        column.HeaderTag = value;
      else
        _tag = value;
    }
  }

  /// <summary>The menu a right-click on the header opens; <see cref="DataGridView.CellContextMenuStripNeeded"/> starts from
  /// it, and without one the column's and the grid's menu follow.</summary>
  public ContextMenuStrip? ContextMenuStrip {
    get => this.OwningColumn is { } column ? column.HeaderContextMenuStrip : _contextMenuStrip;
    set {
      if (this.OwningColumn is { } column)
        column.HeaderContextMenuStrip = value;
      else
        _contextMenuStrip = value;
    }
  }

  /// <summary>Headers never edit: always <see langword="true"/>; setting it throws <see cref="InvalidOperationException"/>.</summary>
  public bool ReadOnly {
    get => true;
    set => throw new InvalidOperationException("A header cell is always read-only.");
  }

  /// <summary>The grid the column is in, or <see langword="null"/>.</summary>
  public DataGridView? DataGridView => this.OwningColumn?.DataGridView;

  /// <summary>The column's index, or -1.</summary>
  public int ColumnIndex => this.OwningColumn?.Index ?? -1;

  /// <summary>A column header's row index: -1, as in WinForms.</summary>
  public int RowIndex => -1;

  /// <summary>The caption: the column's <see cref="DataGridViewColumn.HeaderText"/>.</summary>
  public object? Value {
    get => this.OwningColumn is { } column ? column.HeaderText : _value;
    set {
      if (this.OwningColumn is { } column)
        column.SetHeaderValue(value);
      else
        _value = value;
    }
  }

  /// <summary>The caption as it is painted.</summary>
  public object? FormattedValue => this.Value as string ?? this.Value?.ToString() ?? string.Empty;

  /// <summary>The tip the header shows: the column's <see cref="DataGridViewColumn.ToolTipText"/>.</summary>
  public string ToolTipText {
    get => this.OwningColumn?.ToolTipText ?? _toolTipText;
    set {
      if (this.OwningColumn is { } column)
        column.ToolTipText = value;
      else
        _toolTipText = value ?? string.Empty;
    }
  }

  /// <summary>The header's own style, over the grid's <see cref="DataGridView.ColumnHeaderDefaultCellStyle"/>; a value, so
  /// assign a changed copy.</summary>
  public DataGridViewCellStyle Style {
    get => this.OwningColumn?.HeaderStyle ?? _style;
    set {
      if (this.OwningColumn is { } column)
        column.HeaderStyle = value;
      else
        _style = value;
    }
  }

  /// <summary>The style the header paints with, as WinForms' <c>InheritedStyle</c> walks it: its own <see cref="Style"/>,
  /// then the grid's <see cref="DataGridView.ColumnHeaderDefaultCellStyle"/> and <see cref="DataGridView.DefaultCellStyle"/>.</summary>
  public DataGridViewCellStyle InheritedStyle
      => this.DataGridView is { } grid
          ? this.Style.InheritFrom(grid.ColumnHeaderDefaultCellStyle).InheritFrom(grid.DefaultCellStyle)
          : this.Style;

  /// <summary>The sort arrow the header shows: the grid's sort of the column, unless code set one; a sort clears what
  /// code set.</summary>
  public SortOrder SortGlyphDirection {
    get {
      if (this.OwningColumn is not { } column)
        return _sortGlyph;
      if (column.SortGlyph is { } glyph)
        return glyph;
      return column.DataGridView is { } grid && ReferenceEquals(grid.SortedColumn, column) ? grid.SortOrder : SortOrder.None;
    }
    set {
      if (this.OwningColumn is { } column)
        column.SortGlyph = value;
      else
        _sortGlyph = value;
    }
  }

  /// <inheritdoc/>
  public bool Equals(DataGridViewColumnHeaderCell? other)
      => other is not null && (this.OwningColumn is { } column ? ReferenceEquals(column, other.OwningColumn) : ReferenceEquals(this, other));

  /// <inheritdoc/>
  public override bool Equals(object? obj) => this.Equals(obj as DataGridViewColumnHeaderCell);

  /// <inheritdoc/>
  public override int GetHashCode() => this.OwningColumn is { } column ? column.GetHashCode() : base.GetHashCode();

  /// <inheritdoc/>
  public override string ToString() => $"DataGridViewColumnHeaderCell {{ ColumnIndex={this.ColumnIndex} }}";
}
