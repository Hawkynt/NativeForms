using System.Collections;

namespace Hawkynt.NativeForms;

/// <summary>
/// The ordered set of child controls owned by a <see cref="Control"/>. Mirrors
/// <c>Control.ControlCollection</c>: adding a control re-parents it (and realizes it immediately
/// when the owner is already live), removing it clears the parent and tears down its native peers.
/// </summary>
public partial class ControlCollection : IReadOnlyList<Control> {
  private readonly Control _owner;
  private readonly List<Control> _items = [];

  // Internal: only the toolkit derives (TableLayoutControlCollection), through Control's factory.
  internal ControlCollection(Control owner) => _owner = owner;

  /// <summary>The control whose children these are.</summary>
  public Control Owner => _owner;

  /// <summary>The number of child controls.</summary>
  public int Count => _items.Count;

  /// <summary>The child control at the given index.</summary>
  public Control this[int index] => _items[index];

  /// <summary>The first child named <paramref name="key"/> (ignoring case), or <see langword="null"/>.</summary>
  public Control? this[string? key] => this.IndexOfKey(key) is var index and >= 0 ? _items[index] : null;

  /// <summary>
  /// Adds a control and sets its <see cref="Control.Parent"/> to the owner. When the owner is
  /// already realized as a container, the control (and its subtree) realizes immediately.
  /// </summary>
  public void Add(Control control) => this.Insert(_items.Count, control);

  /// <summary>
  /// Adds a control at <paramref name="index"/> of the collection rather than at its end — the
  /// toolkit's own way to put a docked fill control (an MDI container's client area) where it is
  /// laid out last, behind siblings that were added before it.
  /// </summary>
  internal void Insert(int index, Control control) {
    ArgumentNullException.ThrowIfNull(control);

    // As in Windows Forms, a control has one parent: adding one that has another moves it, and adding a child again
    // moves it to the end, the top of the z-order (its bottom with the first child on top).
    if (ReferenceEquals(control.Parent, _owner) && _items.Contains(control)) {
      if (_owner.FirstChildOnTop)
        control.SendToBack();
      else
        control.BringToFront();
      return;
    }
    if (control.Parent is { } previous && previous.HasChildren)
      previous.Controls.Remove(control);
    index = Math.Min(index, _items.Count);

    _owner.NotifyChildAdding(control);
    var before = control.CaptureAmbient();
    control.SetParentCore(_owner);
    _items.Insert(index, control);

    // Read before realizing, so the control's own theme stays the same on both sides of the compare.
    var after = control.CaptureAmbient();
    control.AdoptInheritedTheme();
    _owner.RealizeAddedChild(control);
    _owner.NotifyChildAdded(control);
    if (_owner.FirstChildOnTop)
      _owner.RaiseSiblingsOver(control);
    control.RaiseParentChanged();
    control.RaiseAmbientChanges(before, after);
    _owner.RaiseControlAdded(control);
  }

  /// <summary>Adds several controls in order. For absolutely-placed or anchored children this is
  /// linear (the base <see cref="Control.OnChildAdded"/> lays out only for a docked child); a
  /// layout panel that positions its own children re-flows per add, so wrap a large batch into it
  /// in <see cref="Control.SuspendLayout"/>/<see cref="Control.ResumeLayout()"/> to keep it linear.</summary>
  public void AddRange(params Control[] controls) {
    ArgumentNullException.ThrowIfNull(controls);
    foreach (var control in controls)
      this.Add(control);
  }

  /// <summary>
  /// Removes a control, clears its parent and disposes its peer tree, returning the control to its
  /// unrealized (but re-realizable) shape. Returns whether it was present.
  /// </summary>
  public bool Remove(Control control) {
    if (!_items.Contains(control))
      return false;

    var before = control.CaptureAmbient();
    _items.Remove(control);
    control.SetParentCore(null);
    var after = control.CaptureAmbient();
    _owner.UnrealizeChildPeer(control);
    control.DisposePeerTree();
    _owner.NotifyChildRemoved(control);
    control.RaiseParentChanged();
    control.RaiseAmbientChanges(before, after);
    _owner.RaiseControlRemoved(control);
    return true;
  }

  /// <summary>
  /// The controls named <paramref name="key"/> (ignoring case) among the children, and with
  /// <paramref name="searchAllChildren"/> among all descendants, depth first, as WinForms' <c>Controls.Find</c>.
  /// </summary>
  /// <exception cref="ArgumentException"><paramref name="key"/> is null or empty.</exception>
  public Control[] Find(string key, bool searchAllChildren) {
    ArgumentException.ThrowIfNullOrEmpty(key);
    var found = new List<Control>();
    Collect(this, key, searchAllChildren, found);
    return [.. found];

    static void Collect(ControlCollection controls, string key, bool deep, List<Control> found) {
      foreach (var control in controls._items)
        if (string.Equals(control.Name, key, StringComparison.OrdinalIgnoreCase))
          found.Add(control);
      if (deep)
        foreach (var control in controls._items)
          if (control.HasChildren)
            Collect(control.Controls, key, deep, found);
    }
  }

  /// <summary>The position of a child, or -1 when it is none.</summary>
  public int IndexOf(Control? control) => control is null ? -1 : _items.IndexOf(control);

  /// <summary>The position of a child.</summary>
  /// <exception cref="ArgumentException"><paramref name="child"/> is not a child of the owner.</exception>
  public int GetChildIndex(Control child) => this.GetChildIndex(child, true);

  /// <summary>The position of a child; for a control that is none, -1, or with <paramref name="throwException"/> an exception.</summary>
  /// <exception cref="ArgumentException"><paramref name="child"/> is not a child and <paramref name="throwException"/> is set.</exception>
  public int GetChildIndex(Control child, bool throwException) {
    var index = this.IndexOf(child);
    if (index < 0 && throwException)
      throw new ArgumentException("The control is not a child of this control.", nameof(child));
    return index;
  }

  /// <summary>
  /// Moves a child to <paramref name="newIndex"/>; -1 or an index past the end moves it last. The index is the
  /// docking order (the last child docks first), and the native children are stacked again in the new order, the
  /// last one on top (the first one with <see cref="ContainerChildOrder.WindowsForms"/>).
  /// </summary>
  /// <exception cref="ArgumentException"><paramref name="child"/> is not a child of the owner.</exception>
  public void SetChildIndex(Control child, int newIndex) {
    var index = this.GetChildIndex(child);
    if (newIndex < 0 || newIndex >= _items.Count)
      newIndex = _items.Count - 1;
    if (newIndex == index)
      return;

    _items.RemoveAt(index);
    _items.Insert(newIndex, child);
    _owner.RestackChildren(Math.Min(index, newIndex), Math.Max(index, newIndex));
    _owner.PerformLayout(child, "ChildIndex");
  }

  /// <summary>Removes the child at <paramref name="index"/>, as <see cref="Remove"/> does.</summary>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> is not a position in the collection.</exception>
  public void RemoveAt(int index) => this.Remove(_items[index]);

  /// <summary>The position of the first child named <paramref name="key"/> (ignoring case), or -1.</summary>
  public int IndexOfKey(string? key) {
    if (string.IsNullOrEmpty(key))
      return -1;
    for (var i = 0; i < _items.Count; ++i)
      if (string.Equals(_items[i].Name, key, StringComparison.OrdinalIgnoreCase))
        return i;
    return -1;
  }

  /// <summary>Whether a child is named <paramref name="key"/> (ignoring case).</summary>
  public bool ContainsKey(string? key) => this.IndexOfKey(key) >= 0;

  /// <summary>Removes the first child named <paramref name="key"/> (ignoring case), if there is one.</summary>
  public void RemoveByKey(string? key) {
    var index = this.IndexOfKey(key);
    if (index >= 0)
      this.RemoveAt(index);
  }

  /// <summary>Moves a child last, as a rule to the top of the z-order; whether it moved.</summary>
  internal bool MoveToEnd(Control control) {
    var index = _items.IndexOf(control);
    if (index < 0 || index == _items.Count - 1)
      return false;
    _items.RemoveAt(index);
    _items.Add(control);
    return true;
  }

  /// <summary>Moves a child first, as a rule to the bottom of the z-order; whether it moved.</summary>
  internal bool MoveToStart(Control control) {
    var index = _items.IndexOf(control);
    if (index <= 0)
      return false;
    _items.RemoveAt(index);
    _items.Insert(0, control);
    return true;
  }

  /// <summary>Whether the control is a direct child.</summary>
  public bool Contains(Control control) => _items.Contains(control);

  /// <summary>Removes every child, clearing their parents and disposing their peer trees.</summary>
  public void Clear() {
    if (_items.Count == 0)
      return;

    var removed = _items.ToArray();
    var before = new Control.AmbientState[removed.Length];
    var after = new Control.AmbientState[removed.Length];
    for (var i = 0; i < removed.Length; ++i)
      before[i] = removed[i].CaptureAmbient();

    for (var i = 0; i < removed.Length; ++i) {
      var control = removed[i];
      control.SetParentCore(null);
      after[i] = control.CaptureAmbient();
      _owner.UnrealizeChildPeer(control);
      control.DisposePeerTree();
      _owner.NotifyChildRemoved(control);
    }

    // Told once the collection is empty: a listener may touch this collection again (an error
    // icon leaving with its control), which it could not while the loop above enumerates it.
    _items.Clear();
    for (var i = 0; i < removed.Length; ++i) {
      removed[i].RaiseParentChanged();
      removed[i].RaiseAmbientChanges(before[i], after[i]);
      _owner.RaiseControlRemoved(removed[i]);
    }
  }

  /// <inheritdoc/>
  public IEnumerator<Control> GetEnumerator() => _items.GetEnumerator();

  IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();

  /// <summary>Whether the collection refuses changes: never for a control's children, as in Windows Forms.</summary>
  public virtual bool IsReadOnly => false;

  /// <summary>Copies the children, in order, into <paramref name="array"/> from <paramref name="index"/> on.</summary>
  public void CopyTo(Array array, int index) => ((ICollection)_items).CopyTo(array, index);
}
