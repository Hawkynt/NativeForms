namespace Hawkynt.NativeForms;

public abstract partial class ToolStripBase {
  /// <inheritdoc/>
  /// <remarks>The strip's element has one child per item: each item's <see cref="ToolStripItem.AccessibilityObject"/>.</remarks>
  protected override AccessibleObject CreateAccessibilityInstance() => new StripAccessibleObject(this);

  /// <summary>A strip's element, whose children are its items' elements.</summary>
  private sealed class StripAccessibleObject(ToolStripBase strip) : ControlAccessibleObject(strip) {
    /// <inheritdoc/>
    public override int GetChildCount() => strip.Items.Count;

    /// <inheritdoc/>
    public override AccessibleObject? GetChild(int index)
        => index >= 0 && index < strip.Items.Count ? strip.Items[index].AccessibilityObject : null;

    /// <inheritdoc/>
    public override AccessibleObject? GetFocused() => strip.SelectedItem?.AccessibilityObject;
  }
}
