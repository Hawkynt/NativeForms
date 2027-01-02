namespace Hawkynt.NativeForms.Design;

/// <summary>
/// The selected components of a design surface, by name. One of them is the primary selection (the
/// one the property grid shows and arrow-key resizing follows); the others are secondary. The form
/// itself (<see cref="DesignDocument.RootName"/>) is only ever selected alone.
/// </summary>
public sealed class DesignSelection {
  private readonly List<string> _names = [];

  /// <summary>The selected names, primary first.</summary>
  public IReadOnlyList<string> Names => _names;

  /// <summary>The primary selection, or <see langword="null"/> when nothing is selected.</summary>
  public string? Primary => _names.Count > 0 ? _names[0] : null;

  /// <summary>How many components are selected.</summary>
  public int Count => _names.Count;

  /// <summary>Raised when the selection or its primary changes.</summary>
  public event EventHandler? Changed;

  /// <summary>Whether a component is selected.</summary>
  public bool Contains(string name) => _names.Contains(name);

  /// <summary>Selects exactly one component, or nothing for <see langword="null"/>.</summary>
  public void Set(string? name) => this.Set(name is null ? [] : [name]);

  /// <summary>Selects exactly these components; the first is primary. With the form among others, the form is dropped.</summary>
  public void Set(IEnumerable<string> names) {
    ArgumentNullException.ThrowIfNull(names);
    List<string> next = [];
    foreach (var name in names)
      if (!next.Contains(name))
        next.Add(name);

    if (next.Count > 1)
      next.Remove(DesignDocument.RootName);

    this.Replace(next);
  }

  /// <summary>Adds a component and makes it primary (Shift+click); selecting a component deselects the form.</summary>
  public void Add(string name) {
    ArgumentNullException.ThrowIfNull(name);
    if (name == DesignDocument.RootName) {
      this.Set(name);
      return;
    }

    List<string> next = [name, .. _names.Where(n => n != name && n != DesignDocument.RootName)];
    this.Replace(next);
  }

  /// <summary>Selects an unselected component (as primary), or deselects a selected one (Ctrl+click).</summary>
  public void Toggle(string name) {
    ArgumentNullException.ThrowIfNull(name);
    if (!_names.Contains(name)) {
      this.Add(name);
      return;
    }

    this.Replace([.. _names.Where(n => n != name)]);
  }

  /// <summary>Makes an already selected component primary, keeping the others; selects it alone when it was not selected.</summary>
  public void MakePrimary(string name) {
    ArgumentNullException.ThrowIfNull(name);
    if (_names.Contains(name))
      this.Replace([name, .. _names.Where(n => n != name)]);
    else
      this.Set(name);
  }

  /// <summary>Drops the names that no longer exist, keeping the order; used after undo, redo and deletion.</summary>
  /// <returns>Whether anything was dropped.</returns>
  public bool Retain(Func<string, bool> exists) {
    ArgumentNullException.ThrowIfNull(exists);
    var kept = _names.Where(exists).ToList();
    if (kept.Count == _names.Count)
      return false;

    this.Replace(kept);
    return true;
  }

  private void Replace(List<string> next) {
    if (next.SequenceEqual(_names))
      return;

    _names.Clear();
    _names.AddRange(next);
    this.Changed?.Invoke(this, EventArgs.Empty);
  }
}
