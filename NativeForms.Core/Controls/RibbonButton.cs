namespace Hawkynt.NativeForms;

/// <summary>
/// A ribbon push button: icon plus caption, <see cref="RibbonItem.ItemSize"/> deciding between the
/// large single-column form and the small stacked one. Commands wire up exactly like on a toolbar
/// button — <see cref="ToolStripItem.Command"/> executes on click and its guard drives the enabled
/// state.
/// </summary>
public partial class RibbonButton : RibbonItem {
  /// <summary>Creates an empty ribbon button.</summary>
  public RibbonButton() { }

  /// <summary>Creates a large ribbon button with the given caption.</summary>
  public RibbonButton(string text) => this.Text = text;

  /// <summary>Creates a ribbon button with the given caption and size.</summary>
  public RibbonButton(string text, RibbonItemSize size) {
    this.Text = text;
    this.ItemSize = size;
  }

  /// <summary>
  /// A menu the button drops on the press instead of raising <see cref="ToolStripItem.Click"/>. In the
  /// Quick Access Toolbar this makes the hamburger menu of <see cref="MenuButton"/>: without an image the
  /// button shows the three-bar glyph, the menu opens below it on the press and stays open on the release.
  /// In a group it is a drop-down button: the click opens the menu under the button (under the tab strip
  /// when the group sits in a flyout).
  /// </summary>
  public ContextMenuStrip? DropDownMenu {
    get => this.DropDownMenuSlot;
    set => this.DropDownMenuSlot = value;
  }
}
