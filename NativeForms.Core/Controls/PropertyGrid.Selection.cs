using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

// The objects the grid shows: each one describes itself through IGridEditable, never through reflection.
public partial class PropertyGrid {
  private object[] _selectedObjects = [];

  /// <summary>
  /// The object whose properties the grid shows, or <see langword="null"/>. Setting it replaces the rows
  /// with the ones the object adds through <see cref="IGridEditable.PopulateGrid"/>; an object that does
  /// not implement <see cref="IGridEditable"/> shows no rows. Reading it with several
  /// <see cref="SelectedObjects"/> gives the first.
  /// </summary>
  public object? SelectedObject {
    get => _selectedObjects.Length > 0 ? _selectedObjects[0] : null;
    set => this.SelectedObjects = value is null ? [] : [value];
  }

  /// <summary>
  /// The objects whose properties the grid shows. With several, it lists the rows every object has (by
  /// name and editor): a row shows the shared value, or nothing where the values differ, and a commit
  /// writes all of them. A row read-only on any object is read-only. Setting a different selection raises
  /// <see cref="SelectedObjectsChanged"/> once; setting the same objects again only re-reads the rows.
  /// Open rows stay open, and the selected row is kept, when the new rows have one of the same name.
  /// </summary>
  /// <exception cref="ArgumentException">An element is <see langword="null"/>.</exception>
  [DesignerBrowsable(false)]
  public object[] SelectedObjects {
    get => [.. _selectedObjects];
    set {
      value ??= [];
      foreach (var item in value)
        if (item is null)
          throw new ArgumentException("A selected object is null.", nameof(value));

      var same = value.Length == _selectedObjects.Length;
      for (var i = 0; same && i < value.Length; ++i)
        same = ReferenceEquals(value[i], _selectedObjects[i]);

      _selectedObjects = [.. value];
      this.ShowSelectedObjects();
      if (!same)
        this.OnSelectedObjectsChanged(EventArgs.Empty);
    }
  }

  /// <summary>Raised when <see cref="SelectedObject"/> or <see cref="SelectedObjects"/> is set to another selection.</summary>
  public event EventHandler? SelectedObjectsChanged;

  /// <summary>Raises <see cref="SelectedObjectsChanged"/>.</summary>
  protected virtual void OnSelectedObjectsChanged(EventArgs e) => this.SelectedObjectsChanged?.Invoke(this, e);

  /// <summary>Replaces the rows with the selection's, keeping the selected row by name.</summary>
  private void ShowSelectedObjects() {
    var keep = _selectedRow;
    var before = _rows.ToArray();
    this.EndEdit(commit: false);
    this.EndPickerEdit();
    this.HideNameTip();
    _rows.Clear();
    _visualDirty = true;

    var objects = _selectedObjects;
    if (objects.Length == 1)
      (objects[0] as IGridEditable)?.PopulateGrid(this);
    else if (objects.Length > 1)
      this.MergeRows(objects);

    PropertyGridItems.KeepExpanded(before, _rows);
    var again = keep is null ? null : this.SameRow(keep);
    this.SetSelectedRow(again is not null && this.VisualIndexOf(again) >= 0 ? again : null);
    this.ClampTop();
    this.Invalidate();
  }

  /// <summary>The row now at the place <paramref name="old"/> had: the same names from the top down.</summary>
  private PropertyGridRow? SameRow(PropertyGridRow old) {
    if (old.Parent is { } parent)
      return this.SameRow(parent)?.GridItems[old.Name];

    foreach (var row in _rows)
      if (string.Equals(row.Name, old.Name, StringComparison.Ordinal) && this.PassesFilter(row) && !_collapsed.Contains(row.Category))
        return row;

    return null;
  }

  /// <summary>Lets every object add its rows, then keeps the rows all of them have, merged into one each.</summary>
  private void MergeRows(object[] objects) {
    var starts = new int[objects.Length + 1];
    for (var i = 0; i < objects.Length; ++i) {
      starts[i] = _rows.Count;
      if (objects[i] is not IGridEditable editable) {
        _rows.Clear(); // an object that describes nothing shares nothing
        return;
      }

      editable.PopulateGrid(this);
    }

    starts[objects.Length] = _rows.Count;
    var added = _rows.ToArray();
    _rows.Clear();
    for (var r = starts[0]; r < starts[1]; ++r) {
      var first = added[r];
      var parts = new PropertyGridRow[objects.Length];
      parts[0] = first;
      var shared = true;
      for (var o = 1; shared && o < objects.Length; ++o) {
        parts[o] = Find(added, starts[o], starts[o + 1], first);
        shared = parts[o] is not null;
      }

      if (shared) {
        var merged = Merge(parts);
        merged.Owner = this;
        _rows.Add(merged);
      }
    }
  }

  private static PropertyGridRow Find(PropertyGridRow[] rows, int start, int end, PropertyGridRow like) {
    for (var i = start; i < end; ++i)
      if (string.Equals(rows[i].Name, like.Name, StringComparison.Ordinal) && rows[i].Editor == like.Editor)
        return rows[i];

    return null!;
  }

  /// <summary>One row over the same property of several objects.</summary>
  internal static PropertyGridRow Merge(PropertyGridRow[] parts) {
    var first = parts[0];
    var writable = true;
    foreach (var part in parts)
      writable &= part.Set is not null;

    return new(first.Name, () => SharedValue(parts), writable ? value => { foreach (var part in parts) part.Set!(value); } : null) {
      Category = first.Category,
      Description = first.Description,
      Editor = first.Editor,
      Choices = first.Choices,
      GridValues = first.GridValues,
      Minimum = first.Minimum,
      Maximum = first.Maximum,
      AllowNull = first.AllowNull,
      EditValue = first.EditValue,
      Reset = Array.TrueForAll(parts, static p => p.Reset is not null) ? () => { foreach (var part in parts) part.Reset!(); } : null,
      Validate = value => {
        foreach (var part in parts)
          if (part.Validate?.Invoke(value) is { } error)
            return error;

        return null;
      },
      Items = Array.TrueForAll(parts, static p => p.Items is not null) ? PropertyGridItems.OfMerged(parts) : null,
    };
  }

  /// <summary>The value every part shows, or an empty text where they differ.</summary>
  private static string SharedValue(PropertyGridRow[] parts) {
    var value = parts[0].Get();
    for (var i = 1; i < parts.Length; ++i)
      if (!string.Equals(parts[i].Get(), value, StringComparison.Ordinal))
        return string.Empty;

    return value;
  }
}
