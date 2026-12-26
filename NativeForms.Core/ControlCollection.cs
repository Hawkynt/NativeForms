using System.Collections;

namespace Hawkynt.NativeForms;

/// <summary>
/// The ordered set of child controls owned by a <see cref="Control"/>. Mirrors
/// <c>Control.ControlCollection</c>: adding a control re-parents it (and realizes it immediately
/// when the owner is already live), removing it clears the parent and tears down its native peers.
/// </summary>
public class ControlCollection : IReadOnlyList<Control> {
  private readonly Control _owner;
  private readonly List<Control> _items = [];

  // Internal: only the toolkit derives (TableLayoutControlCollection), through Control's factory.
  internal ControlCollection(Control owner) => _owner = owner;

  /// <summary>The number of child controls.</summary>
  public int Count => _items.Count;

  /// <summary>The child control at the given index.</summary>
  public Control this[int index] => _items[index];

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
    // moves it to the end, the top of the z-order.
    if (ReferenceEquals(control.Parent, _owner) && _items.Contains(control)) {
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

  /// <summary>Moves a child last, to the top of the z-order; whether it moved.</summary>
  internal bool MoveToEnd(Control control) {
    var index = _items.IndexOf(control);
    if (index < 0 || index == _items.Count - 1)
      return false;
    _items.RemoveAt(index);
    _items.Add(control);
    return true;
  }

  /// <summary>Moves a child first, to the bottom of the z-order; whether it moved.</summary>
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
}
