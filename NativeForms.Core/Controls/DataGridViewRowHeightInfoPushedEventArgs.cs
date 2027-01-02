namespace Hawkynt.NativeForms;

/// <summary>A row of a virtual or bound grid took a new height or minimum height (<see cref="DataGridView.RowHeightInfoPushed"/>).
/// Set <see cref="System.ComponentModel.HandledEventArgs.Handled"/> when you keep it, so the grid keeps nothing and asks
/// <see cref="DataGridView.RowHeightInfoNeeded"/> again.</summary>
public sealed class DataGridViewRowHeightInfoPushedEventArgs(int rowIndex, int height, int minimumHeight) : System.ComponentModel.HandledEventArgs {
  /// <summary>The row's model index.</summary>
  public int RowIndex { get; } = rowIndex;

  /// <summary>The row's new height.</summary>
  public int Height { get; } = height;

  /// <summary>The row's new smallest height.</summary>
  public int MinimumHeight { get; } = minimumHeight;
}
