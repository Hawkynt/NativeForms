namespace Hawkynt.NativeForms;

/// <summary>Carries a change of <see cref="PropertyGrid.SelectedRow"/>.</summary>
/// <param name="oldSelection">The row selected before, or <see langword="null"/>.</param>
/// <param name="newSelection">The row selected now, or <see langword="null"/>.</param>
public sealed class SelectedRowChangedEventArgs(PropertyGridRow? oldSelection, PropertyGridRow? newSelection) : EventArgs {
  /// <summary>The row selected before, or <see langword="null"/>.</summary>
  public PropertyGridRow? OldSelection { get; } = oldSelection;

  /// <summary>The row selected now, or <see langword="null"/>.</summary>
  public PropertyGridRow? NewSelection { get; } = newSelection;
}
