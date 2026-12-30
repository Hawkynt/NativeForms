using System.Drawing;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

[DesignerCategory("Data and visualization")]
public partial class ListView {
  /// <inheritdoc/>
  protected override AccessibleObject CreateAccessibilityInstance() => new ListAccessibleObject(this);

  /// <summary>Forgets the accessible items after the items changed.</summary>
  private void ResetAccessibleItems() {
    if (!this.HasAccessibilityObject)
      return;

    ((ListAccessibleObject)this.AccessibilityObject).Reset();
    this.NotifyAccessible(AccessibleEvent.Reorder);
  }

  /// <summary>Tells the platform the selection, and the focused item with it, moved.</summary>
  private void NotifyAccessibleFocusedItem() {
    if (!this.HasAccessibilityObject || _focusedIndex < 0)
      return;

    var item = ((ListAccessibleObject)this.AccessibilityObject).ItemFor(_focusedIndex);
    this.NotifyAccessible(AccessibleEvent.Selection, item);
    if (this.Focused)
      this.NotifyAccessible(AccessibleEvent.Focus, item);
  }

  /// <summary>The list with one item element per row, made when first asked for, kept until the items change.</summary>
  private sealed class ListAccessibleObject(ListView list) : ControlAccessibleObject(list) {
    private Dictionary<int, AccessibleObject>? _items;

    public ListView List => list;

    public void Reset() => _items = null;

    public AccessibleObject ItemFor(int index) {
      _items ??= [];
      if (!_items.TryGetValue(index, out var item))
        _items[index] = item = new ItemAccessibleObject(this, index);

      return item;
    }

    public override AccessibleStates State
        => base.State | (list.MultiSelect ? AccessibleStates.MultiSelectable : AccessibleStates.None);

    public override int GetChildCount() => list.RowSourceCount;

    public override AccessibleObject? GetChild(int index) => (uint)index < (uint)list.RowSourceCount ? this.ItemFor(index) : null;

    public override AccessibleObject? GetFocused() => list._focusedIndex >= 0 ? this.ItemFor(list._focusedIndex) : null;

    public override AccessibleObject? GetSelected() => list._selectedIndices.Count > 0 ? this.ItemFor(list._selectedIndices[0]) : null;

    /// <summary>The item under the screen point by the list's own hit test, without walking every item.</summary>
    public override AccessibleObject? HitTest(int x, int y) {
      if (!list.IsHandleCreated)
        return null;

      var point = list.PointToClient(new(x, y));
      if (point.X < 0 || point.Y < 0 || point.X >= list.Width || point.Y >= list.Height)
        return null;

      return list.GetItemAt(point.X, point.Y) is not null && list.HitTest(point.X, point.Y, out _) is >= 0 and var index ? this.ItemFor(index) : this;
    }
  }

  /// <summary>One row, named by its text.</summary>
  private sealed class ItemAccessibleObject(ListAccessibleObject owner, int index) : AccessibleObject {
    public override AccessibleObject Parent => owner;

    public override AccessibleRole Role => AccessibleRole.ListItem;

    public override string? Name => owner.List.TryGetRowItem(index, out var item) ? item.Text : null;

    public override int IndexInParent => index;

    public override AccessibleStates State {
      get {
        var list = owner.List;
        var state = AccessibleStates.Selectable | AccessibleStates.Focusable;
        if (list.IsSelected(index))
          state |= AccessibleStates.Selected;

        if (list._focusedIndex == index && list.Focused)
          state |= AccessibleStates.Focused;

        if (list.CheckBoxes && list.TryGetRowItem(index, out var item) && item.Checked)
          state |= AccessibleStates.Checked;

        if (this.Bounds.IsEmpty)
          state |= AccessibleStates.Offscreen;

        return state;
      }
    }

    public override Rectangle Bounds => owner.List.AccessibleScreenBounds(owner.List.GetItemBounds(index));

    public override void Focus() {
      var list = owner.List;
      if (list.TryGetRowItem(index, out var item))
        item.Selected = true;

      list.Focus();
    }

    /// <summary>Takes, extends, adds to or removes from the list's selection, and takes the focus, as the flags say.</summary>
    public override void Select(AccessibleSelection flags) {
      var list = owner.List;
      if (!list.TryGetRowItem(index, out var item))
        return;

      if ((flags & AccessibleSelection.TakeSelection) != 0) {
        list.SelectedIndices.Clear();
        item.Selected = true;
      }

      if ((flags & AccessibleSelection.ExtendSelection) != 0 && list.MultiSelect) {
        var anchor = list._focusedIndex < 0 ? index : list._focusedIndex;
        for (var i = Math.Min(anchor, index); i <= Math.Max(anchor, index); ++i)
          list.SelectedIndices.Add(i);
      }

      if ((flags & AccessibleSelection.AddSelection) != 0)
        item.Selected = true;

      if ((flags & AccessibleSelection.RemoveSelection) != 0)
        item.Selected = false;

      if ((flags & AccessibleSelection.TakeFocus) != 0) {
        list.SetFocusedIndex(index);
        list.Focus();
      }
    }
  }
}
