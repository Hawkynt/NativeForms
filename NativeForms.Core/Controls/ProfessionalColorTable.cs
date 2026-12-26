using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// The colours a <see cref="ToolStripProfessionalRenderer"/> paints with, one overridable property per part and
/// state, named as in Windows Forms. Each defaults to a colour of the theme (<see cref="Application.Theme"/>, else the
/// desktop's), read at every call, so a table follows a theme switch; derive and override the ones to change, then
/// pass the table to <see cref="ToolStripProfessionalRenderer(ProfessionalColorTable)"/>.
/// </summary>
/// <remarks>
/// The theme colours behind the defaults are the ones the renderer paints with when it has no table of its own:
/// the header background for hot and checked buttons, the selection background for pressed ones and for menu items,
/// the accent for button borders, the border colour for lines and the control background for the strips.
/// </remarks>
public class ProfessionalColorTable {
  /// <summary>The table every renderer without one of its own hands out, and <see cref="ProfessionalColors"/> reads.</summary>
  internal static ProfessionalColorTable Shared => field ??= new();

  /// <summary>Creates a table of the theme's colours.</summary>
  public ProfessionalColorTable() { }

  /// <summary>
  /// Whether the defaults come from the desktop's theme (<see cref="Application.SystemTheme"/>) even while the
  /// application sets its own, and the renderer fills buttons with the solid <c>…Highlight</c> colours instead of
  /// gradients, as Windows Forms does with system colours.
  /// </summary>
  public bool UseSystemColors { get; set; }

  /// <summary>The theme the defaults are taken from.</summary>
  private ITheme Theme => this.UseSystemColors ? Application.SystemTheme : Application.Theme ?? Application.SystemTheme;

  /// <summary>The start of the gradient a checked button is filled with. By default the theme's <see cref="ITheme.HeaderBackground"/>.</summary>
  public virtual Color ButtonCheckedGradientBegin => this.Theme.HeaderBackground;

  /// <summary>The end of the gradient a checked button is filled with. By default the theme's <see cref="ITheme.HeaderBackground"/>.</summary>
  public virtual Color ButtonCheckedGradientEnd => this.Theme.HeaderBackground;

  /// <summary>The middle of the gradient a checked button is filled with. By default the theme's <see cref="ITheme.HeaderBackground"/>.</summary>
  public virtual Color ButtonCheckedGradientMiddle => this.Theme.HeaderBackground;

  /// <summary>The solid fill of a checked button when the table uses the desktop's colours. By default the theme's <see cref="ITheme.HeaderBackground"/>.</summary>
  public virtual Color ButtonCheckedHighlight => this.Theme.HeaderBackground;

  /// <summary>The border of a checked button when the table uses the desktop's colours. By default the theme's <see cref="ITheme.Accent"/>.</summary>
  public virtual Color ButtonCheckedHighlightBorder => this.Theme.Accent;

  /// <summary>The border of a pressed button. By default the theme's <see cref="ITheme.Accent"/>.</summary>
  public virtual Color ButtonPressedBorder => this.Theme.Accent;

  /// <summary>The start of the gradient a pressed button is filled with. By default the theme's <see cref="ITheme.SelectionBackground"/>.</summary>
  public virtual Color ButtonPressedGradientBegin => this.Theme.SelectionBackground;

  /// <summary>The end of the gradient a pressed button is filled with. By default the theme's <see cref="ITheme.SelectionBackground"/>.</summary>
  public virtual Color ButtonPressedGradientEnd => this.Theme.SelectionBackground;

  /// <summary>The middle of the gradient a pressed button is filled with. By default the theme's <see cref="ITheme.SelectionBackground"/>.</summary>
  public virtual Color ButtonPressedGradientMiddle => this.Theme.SelectionBackground;

  /// <summary>The solid fill of a pressed button when the table uses the desktop's colours. By default the theme's <see cref="ITheme.SelectionBackground"/>.</summary>
  public virtual Color ButtonPressedHighlight => this.Theme.SelectionBackground;

  /// <summary>The border of a pressed button when the table uses the desktop's colours. By default the theme's <see cref="ITheme.Accent"/>.</summary>
  public virtual Color ButtonPressedHighlightBorder => this.Theme.Accent;

  /// <summary>The border of a selected (hot) button. By default the theme's <see cref="ITheme.Accent"/>.</summary>
  public virtual Color ButtonSelectedBorder => this.Theme.Accent;

  /// <summary>The start of the gradient a selected (hot) button is filled with. By default the theme's <see cref="ITheme.HeaderBackground"/>.</summary>
  public virtual Color ButtonSelectedGradientBegin => this.Theme.HeaderBackground;

  /// <summary>The end of the gradient a selected (hot) button is filled with. By default the theme's <see cref="ITheme.HeaderBackground"/>.</summary>
  public virtual Color ButtonSelectedGradientEnd => this.Theme.HeaderBackground;

  /// <summary>The middle of the gradient a selected (hot) button is filled with. By default the theme's <see cref="ITheme.HeaderBackground"/>.</summary>
  public virtual Color ButtonSelectedGradientMiddle => this.Theme.HeaderBackground;

  /// <summary>The solid fill of a selected (hot) button when the table uses the desktop's colours. By default the theme's <see cref="ITheme.HeaderBackground"/>.</summary>
  public virtual Color ButtonSelectedHighlight => this.Theme.HeaderBackground;

  /// <summary>The border of a selected (hot) button when the table uses the desktop's colours. By default the theme's <see cref="ITheme.Accent"/>.</summary>
  public virtual Color ButtonSelectedHighlightBorder => this.Theme.Accent;

  /// <summary>The background of a checked menu item's check box. By default the theme's <see cref="ITheme.HeaderBackground"/>.</summary>
  public virtual Color CheckBackground => this.Theme.HeaderBackground;

  /// <summary>The background of the check box of a pressed menu item. By default the theme's <see cref="ITheme.HeaderBackground"/>.</summary>
  public virtual Color CheckPressedBackground => this.Theme.HeaderBackground;

  /// <summary>The background of the check box of a selected menu item. By default the theme's <see cref="ITheme.HeaderBackground"/>.</summary>
  public virtual Color CheckSelectedBackground => this.Theme.HeaderBackground;

  /// <summary>The shadow of the grip's dots. By default the theme's <see cref="ITheme.Border"/>.</summary>
  public virtual Color GripDark => this.Theme.Border;

  /// <summary>The highlight of the grip's dots. By default the theme's <see cref="ITheme.FieldBackground"/>.</summary>
  public virtual Color GripLight => this.Theme.FieldBackground;

  /// <summary>The start of the gradient the image margin of a drop-down is filled with. By default the theme's <see cref="ITheme.ControlBackground"/>.</summary>
  public virtual Color ImageMarginGradientBegin => this.Theme.ControlBackground;

  /// <summary>The end of the gradient the image margin of a drop-down is filled with. By default the theme's <see cref="ITheme.ControlBackground"/>.</summary>
  public virtual Color ImageMarginGradientEnd => this.Theme.ControlBackground;

  /// <summary>The middle of the gradient the image margin of a drop-down is filled with. By default the theme's <see cref="ITheme.ControlBackground"/>.</summary>
  public virtual Color ImageMarginGradientMiddle => this.Theme.ControlBackground;

  /// <summary>The start of the gradient the image margin of a drop-down that shows its hidden items is filled with. By default the theme's <see cref="ITheme.ControlBackground"/>.</summary>
  public virtual Color ImageMarginRevealedGradientBegin => this.Theme.ControlBackground;

  /// <summary>The end of the gradient the image margin of a drop-down that shows its hidden items is filled with. By default the theme's <see cref="ITheme.ControlBackground"/>.</summary>
  public virtual Color ImageMarginRevealedGradientEnd => this.Theme.ControlBackground;

  /// <summary>The middle of the gradient the image margin of a drop-down that shows its hidden items is filled with. By default the theme's <see cref="ITheme.ControlBackground"/>.</summary>
  public virtual Color ImageMarginRevealedGradientMiddle => this.Theme.ControlBackground;

  /// <summary>The border of a drop-down and of a pressed top-level menu item. By default the theme's <see cref="ITheme.Border"/>.</summary>
  public virtual Color MenuBorder => this.Theme.Border;

  /// <summary>The border of a selected menu item. By default the theme's <see cref="ITheme.SelectionBackground"/>.</summary>
  public virtual Color MenuItemBorder => this.Theme.SelectionBackground;

  /// <summary>The start of the gradient a pressed top-level menu item is filled with. By default the theme's <see cref="ITheme.SelectionBackground"/>.</summary>
  public virtual Color MenuItemPressedGradientBegin => this.Theme.SelectionBackground;

  /// <summary>The end of the gradient a pressed top-level menu item is filled with. By default the theme's <see cref="ITheme.SelectionBackground"/>.</summary>
  public virtual Color MenuItemPressedGradientEnd => this.Theme.SelectionBackground;

  /// <summary>The middle of the gradient a pressed top-level menu item is filled with. By default the theme's <see cref="ITheme.SelectionBackground"/>.</summary>
  public virtual Color MenuItemPressedGradientMiddle => this.Theme.SelectionBackground;

  /// <summary>The fill of a selected menu item. By default the theme's <see cref="ITheme.SelectionBackground"/>.</summary>
  public virtual Color MenuItemSelected => this.Theme.SelectionBackground;

  /// <summary>The start of the gradient a selected menu item is filled with. By default the theme's <see cref="ITheme.SelectionBackground"/>.</summary>
  public virtual Color MenuItemSelectedGradientBegin => this.Theme.SelectionBackground;

  /// <summary>The end of the gradient a selected menu item is filled with. By default the theme's <see cref="ITheme.SelectionBackground"/>.</summary>
  public virtual Color MenuItemSelectedGradientEnd => this.Theme.SelectionBackground;

  /// <summary>The start of the gradient a menu strip is filled with. By default the theme's <see cref="ITheme.ControlBackground"/>.</summary>
  public virtual Color MenuStripGradientBegin => this.Theme.ControlBackground;

  /// <summary>The end of the gradient a menu strip is filled with. By default the theme's <see cref="ITheme.ControlBackground"/>.</summary>
  public virtual Color MenuStripGradientEnd => this.Theme.ControlBackground;

  /// <summary>The start of the gradient the overflow button is filled with. By default the theme's <see cref="ITheme.ControlBackground"/>.</summary>
  public virtual Color OverflowButtonGradientBegin => this.Theme.ControlBackground;

  /// <summary>The end of the gradient the overflow button is filled with. By default the theme's <see cref="ITheme.ControlBackground"/>.</summary>
  public virtual Color OverflowButtonGradientEnd => this.Theme.ControlBackground;

  /// <summary>The middle of the gradient the overflow button is filled with. By default the theme's <see cref="ITheme.ControlBackground"/>.</summary>
  public virtual Color OverflowButtonGradientMiddle => this.Theme.ControlBackground;

  /// <summary>The start of the gradient a tool strip container is filled with. By default the theme's <see cref="ITheme.ControlBackground"/>.</summary>
  public virtual Color RaftingContainerGradientBegin => this.Theme.ControlBackground;

  /// <summary>The end of the gradient a tool strip container is filled with. By default the theme's <see cref="ITheme.ControlBackground"/>.</summary>
  public virtual Color RaftingContainerGradientEnd => this.Theme.ControlBackground;

  /// <summary>The line of a separator. By default the theme's <see cref="ITheme.Border"/>.</summary>
  public virtual Color SeparatorDark => this.Theme.Border;

  /// <summary>The highlight line beside a separator. By default the theme's <see cref="ITheme.FieldBackground"/>.</summary>
  public virtual Color SeparatorLight => this.Theme.FieldBackground;

  /// <summary>The line along a status strip's top edge. By default the theme's <see cref="ITheme.Border"/>.</summary>
  public virtual Color StatusStripBorder => this.Theme.Border;

  /// <summary>The start of the gradient a status strip is filled with. By default the theme's <see cref="ITheme.ControlBackground"/>.</summary>
  public virtual Color StatusStripGradientBegin => this.Theme.ControlBackground;

  /// <summary>The end of the gradient a status strip is filled with. By default the theme's <see cref="ITheme.ControlBackground"/>.</summary>
  public virtual Color StatusStripGradientEnd => this.Theme.ControlBackground;

  /// <summary>The shadow line along a tool strip's bottom (or right) edge. By default the theme's <see cref="ITheme.Border"/>.</summary>
  public virtual Color ToolStripBorder => this.Theme.Border;

  /// <summary>The start of the gradient a tool strip content panel is filled with. By default the theme's <see cref="ITheme.ControlBackground"/>.</summary>
  public virtual Color ToolStripContentPanelGradientBegin => this.Theme.ControlBackground;

  /// <summary>The end of the gradient a tool strip content panel is filled with. By default the theme's <see cref="ITheme.ControlBackground"/>.</summary>
  public virtual Color ToolStripContentPanelGradientEnd => this.Theme.ControlBackground;

  /// <summary>The background of a drop-down. By default the theme's <see cref="ITheme.ControlBackground"/>.</summary>
  public virtual Color ToolStripDropDownBackground => this.Theme.ControlBackground;

  /// <summary>The start of the gradient a tool strip is filled with. By default the theme's <see cref="ITheme.ControlBackground"/>.</summary>
  public virtual Color ToolStripGradientBegin => this.Theme.ControlBackground;

  /// <summary>The end of the gradient a tool strip is filled with. By default the theme's <see cref="ITheme.ControlBackground"/>.</summary>
  public virtual Color ToolStripGradientEnd => this.Theme.ControlBackground;

  /// <summary>The middle of the gradient a tool strip is filled with. By default the theme's <see cref="ITheme.ControlBackground"/>.</summary>
  public virtual Color ToolStripGradientMiddle => this.Theme.ControlBackground;

  /// <summary>The start of the gradient a tool strip panel is filled with. By default the theme's <see cref="ITheme.ControlBackground"/>.</summary>
  public virtual Color ToolStripPanelGradientBegin => this.Theme.ControlBackground;

  /// <summary>The end of the gradient a tool strip panel is filled with. By default the theme's <see cref="ITheme.ControlBackground"/>.</summary>
  public virtual Color ToolStripPanelGradientEnd => this.Theme.ControlBackground;
}
