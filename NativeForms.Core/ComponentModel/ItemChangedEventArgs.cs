namespace Hawkynt.NativeForms;

/// <summary>Which item of a <see cref="CurrencyManager"/>'s list changed (<see cref="CurrencyManager.ItemChanged"/>).</summary>
public class ItemChangedEventArgs : EventArgs {
  internal ItemChangedEventArgs(int index) => this.Index = index;

  /// <summary>The index of the item that changed; -1 when the list itself changed.</summary>
  public int Index { get; }
}
