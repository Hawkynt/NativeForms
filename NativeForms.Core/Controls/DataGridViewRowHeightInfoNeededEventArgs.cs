namespace Hawkynt.NativeForms;

/// <summary>A virtual or bound grid asks for a row's height (<see cref="DataGridView.RowHeightInfoNeeded"/>). One instance
/// serves every row, so do not keep it.</summary>
public sealed class DataGridViewRowHeightInfoNeededEventArgs : EventArgs {
  private int _height;
  private int _minimumHeight;

  internal DataGridViewRowHeightInfoNeededEventArgs() { }

  /// <summary>The row's model index.</summary>
  public int RowIndex { get; private set; }

  /// <summary>The row's height; starts as the height the grid would give it, and never goes below
  /// <see cref="MinimumHeight"/>.</summary>
  public int Height {
    get => _height;
    set => _height = Math.Max(_minimumHeight, value);
  }

  /// <summary>The row's smallest height, at least 2; raising it above <see cref="Height"/> raises the height too.</summary>
  public int MinimumHeight {
    get => _minimumHeight;
    set {
      ArgumentOutOfRangeException.ThrowIfLessThan(value, DataGridView.MinimumRowThickness);
      _minimumHeight = value;
      if (_height < value)
        _height = value;
    }
  }

  internal void Reset(int rowIndex, int height, int minimumHeight) {
    this.RowIndex = rowIndex;
    _minimumHeight = minimumHeight;
    _height = Math.Max(minimumHeight, height);
  }
}
