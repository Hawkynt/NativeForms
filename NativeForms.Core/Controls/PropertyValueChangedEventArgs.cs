namespace Hawkynt.NativeForms;

/// <summary>Carries a committed value change from a <see cref="PropertyGrid"/> row.</summary>
public sealed class PropertyValueChangedEventArgs(PropertyGridRow row, string oldValue, string newValue) : EventArgs {
  /// <summary>
  /// Arguments for a change of <paramref name="changedItem"/> from <paramref name="oldValue"/>, as WinForms'
  /// constructor takes them: the new value is what the row reads now.
  /// </summary>
  /// <exception cref="ArgumentNullException"><paramref name="changedItem"/> is <see langword="null"/>.</exception>
  public PropertyValueChangedEventArgs(PropertyGridRow changedItem, object? oldValue)
      : this(changedItem ?? throw new ArgumentNullException(nameof(changedItem)), oldValue?.ToString() ?? string.Empty, changedItem.Get()) { }

  /// <summary>The row whose value changed.</summary>
  public PropertyGridRow Row { get; } = row;

  /// <summary>The row whose value changed, as WinForms names it.</summary>
  public PropertyGridRow ChangedItem => this.Row;

  /// <summary>The value before the edit.</summary>
  public string OldValue { get; } = oldValue;

  /// <summary>The value after the edit.</summary>
  public string NewValue { get; } = newValue;
}
