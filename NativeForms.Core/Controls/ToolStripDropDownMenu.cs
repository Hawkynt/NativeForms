using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>
/// A drop-down laid out as a menu, with a leading margin for item images and one for check marks — the
/// drop-down every <see cref="ToolStripDropDownItem"/> gets by default, and the base of
/// <see cref="ContextMenuStrip"/>.
/// </summary>
/// <remarks>
/// With only the image margin (the default) one column carries an item's icon, or its check mark when
/// it has none. <see cref="ShowCheckMargin"/> adds a column of its own for the marks, so a checked item
/// can show its icon too; with neither margin the captions start at the left edge and neither icons nor
/// marks are drawn.
/// </remarks>
[DesignerBrowsable(false)]
public class ToolStripDropDownMenu : ToolStripDropDown {
  /// <summary>Whether a separate column carries the check and radio marks. Defaults to <see langword="false"/>.</summary>
  public bool ShowCheckMargin { get; set; }

  /// <summary>Whether a column carries the item icons (and the marks, without a check margin).
  /// Defaults to <see langword="true"/>.</summary>
  public bool ShowImageMargin { get; set; } = true;

  /// <summary>A menu drop-down creates a <see cref="ToolStripMenuItem"/>, or a <see cref="ToolStripSeparator"/> for the text <c>"-"</c>, as in Windows Forms.</summary>
  /// <inheritdoc/>
  protected internal override ToolStripItem CreateDefaultItem(string? text, IImage? image, EventHandler? onClick)
    => IToolStrip.CreateMenuItem(text, image, onClick);
}
