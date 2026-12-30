using System.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>A <see cref="DataGridView"/> finished filling its rows from the data source
/// (<see cref="DataGridView.DataBindingComplete"/>).</summary>
public sealed class DataGridViewBindingCompleteEventArgs(ListChangedType listChangedType) : EventArgs {
  /// <summary>How the rows changed: <see cref="ListChangedType.Reset"/> for a fill from the data source.</summary>
  public ListChangedType ListChangedType { get; } = listChangedType;
}
