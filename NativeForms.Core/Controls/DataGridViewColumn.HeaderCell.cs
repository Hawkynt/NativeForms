namespace Hawkynt.NativeForms;

// A column's header cell (#715): WinForms' DataGridViewColumnHeaderCell as a view over the column. Its value is the
// column's HeaderText and its tip the column's ToolTipText; the header style of its own and a sort glyph set by code
// are kept in a part made only for a column that is given one.
public sealed partial class DataGridViewColumn {
  private sealed class HeaderSettings {
    public DataGridViewCellStyle Style;
    public SortOrder? SortGlyph;
    public object? Tag;
    public ContextMenuStrip? ContextMenuStrip;
  }

  private HeaderSettings? _header;

  /// <summary>The column's header cell: a view over the column, so it is the same header however often it is read.</summary>
  public DataGridViewColumnHeaderCell HeaderCell {
    get => new(this);
    set {
      ArgumentNullException.ThrowIfNull(value);
      if (ReferenceEquals(value.OwningColumn, this))
        return;

      // A header cell made on its own, or another column's: the column takes its settings, as WinForms takes the cell.
      this.HeaderText = value.Value as string ?? value.Value?.ToString() ?? string.Empty;
      this.ToolTipText = value.ToolTipText;
      this.HeaderStyle = value.Style;
      this.HeaderTag = value.Tag;
      this.HeaderContextMenuStrip = value.ContextMenuStrip;
      this.DataGridView?.OnColumnHeaderCellChanged(this);
    }
  }

  /// <summary>The column header's own style, over the grid's <see cref="DataGridView.ColumnHeaderDefaultCellStyle"/>.</summary>
  internal DataGridViewCellStyle HeaderStyle {
    get => _header?.Style ?? default;
    set {
      if (value == this.HeaderStyle)
        return;
      (_header ??= new()).Style = value;
      this.DataGridView?.Invalidate();
    }
  }

  /// <summary>The sort glyph code set on the header, or <see langword="null"/> while the grid's sort decides it.</summary>
  internal SortOrder? SortGlyph {
    get => _header?.SortGlyph;
    set {
      if (value == this.SortGlyph)
        return;
      if (value is null && _header is null)
        return;
      (_header ??= new()).SortGlyph = value;
      this.DataGridView?.Invalidate();
    }
  }

  /// <summary>The header cell's <see cref="DataGridViewColumnHeaderCell.Tag"/>.</summary>
  internal object? HeaderTag {
    get => _header?.Tag;
    set {
      if (value is null && _header is null)
        return;
      (_header ??= new()).Tag = value;
    }
  }

  /// <summary>The header cell's <see cref="DataGridViewColumnHeaderCell.ContextMenuStrip"/>.</summary>
  internal ContextMenuStrip? HeaderContextMenuStrip {
    get => _header?.ContextMenuStrip;
    set {
      if (value is null && _header is null)
        return;
      (_header ??= new()).ContextMenuStrip = value;
    }
  }

  /// <summary>Sets the header caption and repaints the grid that shows it.</summary>
  internal void SetHeaderValue(object? value) {
    var text = value as string ?? value?.ToString() ?? string.Empty;
    if (text == this.HeaderText)
      return;
    this.HeaderText = text;
    this.DataGridView?.Invalidate();
  }
}
