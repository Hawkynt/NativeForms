namespace Hawkynt.NativeForms;

/// <summary>
/// A row of a <see cref="DataGridView"/> as <see cref="DataGridView.SelectedRows"/> hands it out: a view over the
/// row item at <see cref="Index"/>, made when it is read. The grid keeps no row objects, so two views of the same
/// row are equal rather than the same object.
/// </summary>
public sealed class DataGridViewRow : IEquatable<DataGridViewRow> {
  private DataGridViewCellCollection? _cells;

  internal DataGridViewRow(DataGridView grid, int index) {
    this.DataGridView = grid;
    this.Index = index;
  }

  /// <summary>The grid the row belongs to.</summary>
  public DataGridView DataGridView { get; }

  /// <summary>The row's index into <see cref="DataGridView.Items"/>.</summary>
  public int Index { get; }

  /// <summary>The row item, or <see langword="null"/> once the row is gone.</summary>
  public object? DataBoundItem => this.DataGridView.RowItemOrNull(this.Index);

  /// <summary>The row's cells, one per column in <see cref="DataGridView.Columns"/> order.</summary>
  public DataGridViewCellCollection Cells => _cells ??= new(this);

  /// <summary>Whether this is the new row below the last item.</summary>
  public bool IsNewRow => this.Index == this.DataGridView.NewRowIndex;

  /// <summary>
  /// Whether the row is selected as a whole. Setting it selects or deselects the row in
  /// <see cref="DataGridViewSelectionMode.FullRowSelect"/> and <see cref="DataGridViewSelectionMode.RowHeaderSelect"/>
  /// (alongside the others only with <see cref="DataGridView.MultiSelect"/>); selecting it in the other modes
  /// throws <see cref="InvalidOperationException"/>, as in WinForms.
  /// </summary>
  public bool Selected {
    get => this.DataGridView.IsRowSelectedAsWhole(this.Index);
    set => this.DataGridView.SetRowSelected(this.Index, value);
  }

  /// <inheritdoc/>
  public bool Equals(DataGridViewRow? other) => other is not null && ReferenceEquals(other.DataGridView, this.DataGridView) && other.Index == this.Index;

  /// <inheritdoc/>
  public override bool Equals(object? obj) => obj is DataGridViewRow other && this.Equals(other);

  /// <inheritdoc/>
  public override int GetHashCode() => HashCode.Combine(this.DataGridView, this.Index);

  /// <inheritdoc/>
  public override string ToString() => "DataGridViewRow { Index=" + this.Index + " }";
}
