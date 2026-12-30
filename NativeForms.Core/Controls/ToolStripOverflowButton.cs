namespace Hawkynt.NativeForms;

/// <summary>
/// The button a <see cref="ToolStrip"/> shows at its end while items do not fit, the Windows Forms
/// <c>ToolStripOverflowButton</c>. The strip makes it (<see cref="ToolStrip.OverflowButton"/>); it is not one of the strip's
/// <see cref="ToolStripBase.Items"/>, so its <see cref="ToolStripItem.Owner"/> stays <see langword="null"/>, but its
/// <see cref="ToolStripItem.Bounds"/> and <see cref="ToolStripItem.Placement"/> follow the strip's overflow and
/// <see cref="ToolStripDropDownItem.ShowDropDown"/> opens the overflowed items as a click on it does.
/// </summary>
public class ToolStripOverflowButton : ToolStripDropDownButton {
  private readonly ToolStrip _strip;

  internal ToolStripOverflowButton(ToolStrip strip) => _strip = strip;

  /// <inheritdoc/>
  internal override ToolStripBase? LayoutStrip => _strip;

  /// <summary>Makes the overflow drop-down, a <see cref="ToolStripOverflow"/> of this button.</summary>
  protected override ToolStripDropDown CreateDefaultDropDown() => new ToolStripOverflow(this);
}

/// <summary>
/// The drop-down type of a strip's <see cref="ToolStripOverflowButton"/>, the Windows Forms <c>ToolStripOverflow</c>. The
/// strip opens its overflowed items through its own menu engine, in order and without moving them out of
/// <see cref="ToolStripBase.Items"/>, so this drop-down's own <see cref="ToolStripDropDown.Items"/> stay empty.
/// </summary>
public class ToolStripOverflow : ToolStripDropDown {
  /// <summary>Creates the overflow drop-down of <paramref name="parentItem"/>.</summary>
  /// <exception cref="ArgumentNullException"><paramref name="parentItem"/> is <see langword="null"/>.</exception>
  public ToolStripOverflow(ToolStripItem parentItem) {
    ArgumentNullException.ThrowIfNull(parentItem);
    this.OwnerItem = parentItem;
  }
}
