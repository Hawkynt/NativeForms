namespace Hawkynt.NativeForms;

public abstract partial class ToolStripBase {
  /// <inheritdoc/>
  /// <remarks>
  /// The strip's element has one child per item a user acts on: each item's <see cref="ToolStripItem.AccessibilityObject"/>.
  /// Separators and hosted controls are left out: a separator does nothing, and a hosted control is a control of its own
  /// that the platform already announces.
  /// </remarks>
  protected override AccessibleObject CreateAccessibilityInstance() => new StripAccessibleObject(this);

  /// <summary>Whether <paramref name="item"/> has an element among the strip's children.</summary>
  private static bool IsAccessibleChild(ToolStripItem item) => item is not (ToolStripSeparator or ToolStripControlHost);

  /// <summary>A strip's element, whose children are its items' elements.</summary>
  private sealed class StripAccessibleObject(ToolStripBase strip) : ControlAccessibleObject(strip) {
    /// <inheritdoc/>
    public override int GetChildCount() {
      var (items, count) = (strip.Items, 0);
      for (var i = 0; i < items.Count; ++i)
        if (IsAccessibleChild(items[i]))
          ++count;

      return count;
    }

    /// <inheritdoc/>
    public override AccessibleObject? GetChild(int index) {
      if (index < 0)
        return null;

      var items = strip.Items;
      for (var i = 0; i < items.Count; ++i)
        if (IsAccessibleChild(items[i]) && index-- == 0)
          return items[i].AccessibilityObject;

      return null;
    }

    /// <inheritdoc/>
    public override AccessibleObject? GetFocused()
        => strip.SelectedItem is { } item && IsAccessibleChild(item) ? item.AccessibilityObject : null;
  }
}
