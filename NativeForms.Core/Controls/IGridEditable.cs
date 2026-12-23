namespace Hawkynt.NativeForms;

/// <summary>
/// An object that describes itself to a <see cref="PropertyGrid"/>: assigning it to
/// <see cref="PropertyGrid.SelectedObject"/> or <see cref="PropertyGrid.SelectedObjects"/> calls
/// <see cref="PopulateGrid"/>, which adds one delegate-backed row per property. The source generator
/// implements it for every <see cref="GridEditableAttribute"/> class; implement it by hand for anything
/// else. This is what stands in for the reflection a WinForms property grid uses, so selecting an object
/// stays trim- and NativeAOT-safe.
/// </summary>
/// <example>
/// <code>
/// [GridEditable]
/// public partial class Settings {
///   [GridCategory("General")] public string Name { get; set; } = "";
/// }
///
/// grid.SelectedObject = new Settings();   // the generated PopulateGrid adds the rows
/// </code>
/// </example>
public interface IGridEditable {
  /// <summary>Adds a row per editable property to <paramref name="grid"/>.</summary>
  void PopulateGrid(PropertyGrid grid);
}
