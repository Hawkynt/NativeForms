using System.Drawing;

namespace Hawkynt.NativeForms;

public abstract partial class ToolStripItem {
  /// <summary>
  /// The element assistive technology knows the item by, as Windows Forms' <c>ToolStripItem.AccessibilityObject</c>:
  /// a child of its strip's element. Made on the first request by <see cref="CreateAccessibilityInstance"/>, so an item
  /// nobody reads with assistive technology never allocates it.
  /// </summary>
  public AccessibleObject AccessibilityObject {
    get {
      if (_settings?.Accessibility?.Element is { } made)
        return made;

      var created = this.CreateAccessibilityInstance();
      this.AccessibilityPart.Element = created;
      return created;
    }
  }

  /// <summary>
  /// What <see cref="AccessibleObject.DoDefaultAction"/> does, in a word, as assistive technology announces it;
  /// <see langword="null"/> (the default) says "Press", or "Open" for an item with a drop-down.
  /// </summary>
  public string? AccessibleDefaultActionDescription {
    get => _settings?.Accessibility?.DefaultActionDescription;
    set {
      if (value != this.AccessibleDefaultActionDescription)
        this.AccessibilityPart.DefaultActionDescription = value;
    }
  }

  /// <summary>Creates <see cref="AccessibilityObject"/>; the base makes a <see cref="ToolStripItemAccessibleObject"/>.</summary>
  /// <returns>The item's accessible element.</returns>
  protected virtual AccessibleObject CreateAccessibilityInstance() => new ToolStripItemAccessibleObject(this);

  /// <summary>
  /// The accessible element of a strip item, as Windows Forms' <c>ToolStripItem.ToolStripItemAccessibleObject</c>: name,
  /// description and role as the item's <see cref="AccessibleName"/>, <see cref="AccessibleDescription"/> and
  /// <see cref="AccessibleRole"/> say (else its caption and kind), its state from enabled, visible, selected, pressed and
  /// checked, its slot as <see cref="Bounds"/>; the default action clicks it.
  /// </summary>
  /// <param name="ownerItem">The item the element stands for.</param>
  public class ToolStripItemAccessibleObject(ToolStripItem ownerItem) : AccessibleObject {
    /// <summary>The item the element stands for.</summary>
    protected ToolStripItem OwnerItem { get; } = ownerItem ?? throw new ArgumentNullException(nameof(ownerItem));

    /// <inheritdoc/>
    public override string? Name => this.OwnerItem.EffectiveAccessibleName;

    /// <inheritdoc/>
    public override string? Description => this.OwnerItem.AccessibleDescription;

    /// <inheritdoc/>
    public override AccessibleRole Role => this.OwnerItem.EffectiveAccessibleRole;

    /// <inheritdoc/>
    public override AccessibleStates State {
      get {
        var item = this.OwnerItem;
        var state = AccessibleStates.None;
        if (!item.Enabled)
          state |= AccessibleStates.Unavailable;
        if (!item.Visible)
          state |= AccessibleStates.Invisible;
        if (item.Selected)
          state |= AccessibleStates.Selected;
        if (item.Pressed)
          state |= AccessibleStates.Pressed;
        if (item is ToolStripMenuItem { Checked: true } or ToolStripButton { Checked: true })
          state |= AccessibleStates.Checked;

        return state | _addedStates;
      }
    }

    private AccessibleStates _addedStates;

    /// <summary>Adds <paramref name="state"/> to what <see cref="State"/> reports from now on, for a state the item cannot tell itself.</summary>
    public void AddState(AccessibleStates state) => _addedStates |= state;

    /// <inheritdoc/>
    public override Rectangle Bounds => this.OwnerItem.Owner is Control strip ? strip.AccessibleScreenBounds(this.OwnerItem.Bounds) : Rectangle.Empty;

    /// <inheritdoc/>
    public override string? DefaultAction => this.OwnerItem.AccessibleDefaultActionDescription
        ?? (this.OwnerItem is ToolStripDropDownItem { HasDropDownItems: true } ? "Open" : "Press");

    /// <summary>The element of the strip the item is on, or <see langword="null"/> while it is on none.</summary>
    public override AccessibleObject? Parent => this.OwnerItem.Owner is Control strip ? strip.AccessibilityObject : null;

    /// <inheritdoc/>
    public override Control? Owner => this.OwnerItem.Owner as Control;

    /// <summary>Clicks the item, or opens its drop-down when it has one.</summary>
    public override void DoDefaultAction() {
      if (this.OwnerItem is ToolStripDropDownItem { HasDropDownItems: true } parent)
        parent.ShowDropDown();
      else
        this.OwnerItem.PerformClick();
    }
  }
}
