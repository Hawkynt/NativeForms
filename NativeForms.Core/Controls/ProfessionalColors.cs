using System.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// The colours of the theme's <see cref="ProfessionalColorTable"/>, as static properties, named as in Windows
/// Forms: what a <see cref="ToolStripProfessionalRenderer"/> without a table of its own paints with.
/// </summary>
public static class ProfessionalColors {
  /// <inheritdoc cref="ProfessionalColorTable.ButtonCheckedGradientBegin"/>
  public static Color ButtonCheckedGradientBegin => ProfessionalColorTable.Shared.ButtonCheckedGradientBegin;

  /// <inheritdoc cref="ProfessionalColorTable.ButtonCheckedGradientEnd"/>
  public static Color ButtonCheckedGradientEnd => ProfessionalColorTable.Shared.ButtonCheckedGradientEnd;

  /// <inheritdoc cref="ProfessionalColorTable.ButtonCheckedGradientMiddle"/>
  public static Color ButtonCheckedGradientMiddle => ProfessionalColorTable.Shared.ButtonCheckedGradientMiddle;

  /// <inheritdoc cref="ProfessionalColorTable.ButtonCheckedHighlight"/>
  public static Color ButtonCheckedHighlight => ProfessionalColorTable.Shared.ButtonCheckedHighlight;

  /// <inheritdoc cref="ProfessionalColorTable.ButtonCheckedHighlightBorder"/>
  public static Color ButtonCheckedHighlightBorder => ProfessionalColorTable.Shared.ButtonCheckedHighlightBorder;

  /// <inheritdoc cref="ProfessionalColorTable.ButtonPressedBorder"/>
  public static Color ButtonPressedBorder => ProfessionalColorTable.Shared.ButtonPressedBorder;

  /// <inheritdoc cref="ProfessionalColorTable.ButtonPressedGradientBegin"/>
  public static Color ButtonPressedGradientBegin => ProfessionalColorTable.Shared.ButtonPressedGradientBegin;

  /// <inheritdoc cref="ProfessionalColorTable.ButtonPressedGradientEnd"/>
  public static Color ButtonPressedGradientEnd => ProfessionalColorTable.Shared.ButtonPressedGradientEnd;

  /// <inheritdoc cref="ProfessionalColorTable.ButtonPressedGradientMiddle"/>
  public static Color ButtonPressedGradientMiddle => ProfessionalColorTable.Shared.ButtonPressedGradientMiddle;

  /// <inheritdoc cref="ProfessionalColorTable.ButtonPressedHighlight"/>
  public static Color ButtonPressedHighlight => ProfessionalColorTable.Shared.ButtonPressedHighlight;

  /// <inheritdoc cref="ProfessionalColorTable.ButtonPressedHighlightBorder"/>
  public static Color ButtonPressedHighlightBorder => ProfessionalColorTable.Shared.ButtonPressedHighlightBorder;

  /// <inheritdoc cref="ProfessionalColorTable.ButtonSelectedBorder"/>
  public static Color ButtonSelectedBorder => ProfessionalColorTable.Shared.ButtonSelectedBorder;

  /// <inheritdoc cref="ProfessionalColorTable.ButtonSelectedGradientBegin"/>
  public static Color ButtonSelectedGradientBegin => ProfessionalColorTable.Shared.ButtonSelectedGradientBegin;

  /// <inheritdoc cref="ProfessionalColorTable.ButtonSelectedGradientEnd"/>
  public static Color ButtonSelectedGradientEnd => ProfessionalColorTable.Shared.ButtonSelectedGradientEnd;

  /// <inheritdoc cref="ProfessionalColorTable.ButtonSelectedGradientMiddle"/>
  public static Color ButtonSelectedGradientMiddle => ProfessionalColorTable.Shared.ButtonSelectedGradientMiddle;

  /// <inheritdoc cref="ProfessionalColorTable.ButtonSelectedHighlight"/>
  public static Color ButtonSelectedHighlight => ProfessionalColorTable.Shared.ButtonSelectedHighlight;

  /// <inheritdoc cref="ProfessionalColorTable.ButtonSelectedHighlightBorder"/>
  public static Color ButtonSelectedHighlightBorder => ProfessionalColorTable.Shared.ButtonSelectedHighlightBorder;

  /// <inheritdoc cref="ProfessionalColorTable.CheckBackground"/>
  public static Color CheckBackground => ProfessionalColorTable.Shared.CheckBackground;

  /// <inheritdoc cref="ProfessionalColorTable.CheckPressedBackground"/>
  public static Color CheckPressedBackground => ProfessionalColorTable.Shared.CheckPressedBackground;

  /// <inheritdoc cref="ProfessionalColorTable.CheckSelectedBackground"/>
  public static Color CheckSelectedBackground => ProfessionalColorTable.Shared.CheckSelectedBackground;

  /// <inheritdoc cref="ProfessionalColorTable.GripDark"/>
  public static Color GripDark => ProfessionalColorTable.Shared.GripDark;

  /// <inheritdoc cref="ProfessionalColorTable.GripLight"/>
  public static Color GripLight => ProfessionalColorTable.Shared.GripLight;

  /// <inheritdoc cref="ProfessionalColorTable.ImageMarginGradientBegin"/>
  public static Color ImageMarginGradientBegin => ProfessionalColorTable.Shared.ImageMarginGradientBegin;

  /// <inheritdoc cref="ProfessionalColorTable.ImageMarginGradientEnd"/>
  public static Color ImageMarginGradientEnd => ProfessionalColorTable.Shared.ImageMarginGradientEnd;

  /// <inheritdoc cref="ProfessionalColorTable.ImageMarginGradientMiddle"/>
  public static Color ImageMarginGradientMiddle => ProfessionalColorTable.Shared.ImageMarginGradientMiddle;

  /// <inheritdoc cref="ProfessionalColorTable.ImageMarginRevealedGradientBegin"/>
  public static Color ImageMarginRevealedGradientBegin => ProfessionalColorTable.Shared.ImageMarginRevealedGradientBegin;

  /// <inheritdoc cref="ProfessionalColorTable.ImageMarginRevealedGradientEnd"/>
  public static Color ImageMarginRevealedGradientEnd => ProfessionalColorTable.Shared.ImageMarginRevealedGradientEnd;

  /// <inheritdoc cref="ProfessionalColorTable.ImageMarginRevealedGradientMiddle"/>
  public static Color ImageMarginRevealedGradientMiddle => ProfessionalColorTable.Shared.ImageMarginRevealedGradientMiddle;

  /// <inheritdoc cref="ProfessionalColorTable.MenuBorder"/>
  public static Color MenuBorder => ProfessionalColorTable.Shared.MenuBorder;

  /// <inheritdoc cref="ProfessionalColorTable.MenuItemBorder"/>
  public static Color MenuItemBorder => ProfessionalColorTable.Shared.MenuItemBorder;

  /// <inheritdoc cref="ProfessionalColorTable.MenuItemPressedGradientBegin"/>
  public static Color MenuItemPressedGradientBegin => ProfessionalColorTable.Shared.MenuItemPressedGradientBegin;

  /// <inheritdoc cref="ProfessionalColorTable.MenuItemPressedGradientEnd"/>
  public static Color MenuItemPressedGradientEnd => ProfessionalColorTable.Shared.MenuItemPressedGradientEnd;

  /// <inheritdoc cref="ProfessionalColorTable.MenuItemPressedGradientMiddle"/>
  public static Color MenuItemPressedGradientMiddle => ProfessionalColorTable.Shared.MenuItemPressedGradientMiddle;

  /// <inheritdoc cref="ProfessionalColorTable.MenuItemSelected"/>
  public static Color MenuItemSelected => ProfessionalColorTable.Shared.MenuItemSelected;

  /// <inheritdoc cref="ProfessionalColorTable.MenuItemSelectedGradientBegin"/>
  public static Color MenuItemSelectedGradientBegin => ProfessionalColorTable.Shared.MenuItemSelectedGradientBegin;

  /// <inheritdoc cref="ProfessionalColorTable.MenuItemSelectedGradientEnd"/>
  public static Color MenuItemSelectedGradientEnd => ProfessionalColorTable.Shared.MenuItemSelectedGradientEnd;

  /// <inheritdoc cref="ProfessionalColorTable.MenuStripGradientBegin"/>
  public static Color MenuStripGradientBegin => ProfessionalColorTable.Shared.MenuStripGradientBegin;

  /// <inheritdoc cref="ProfessionalColorTable.MenuStripGradientEnd"/>
  public static Color MenuStripGradientEnd => ProfessionalColorTable.Shared.MenuStripGradientEnd;

  /// <inheritdoc cref="ProfessionalColorTable.OverflowButtonGradientBegin"/>
  public static Color OverflowButtonGradientBegin => ProfessionalColorTable.Shared.OverflowButtonGradientBegin;

  /// <inheritdoc cref="ProfessionalColorTable.OverflowButtonGradientEnd"/>
  public static Color OverflowButtonGradientEnd => ProfessionalColorTable.Shared.OverflowButtonGradientEnd;

  /// <inheritdoc cref="ProfessionalColorTable.OverflowButtonGradientMiddle"/>
  public static Color OverflowButtonGradientMiddle => ProfessionalColorTable.Shared.OverflowButtonGradientMiddle;

  /// <inheritdoc cref="ProfessionalColorTable.RaftingContainerGradientBegin"/>
  public static Color RaftingContainerGradientBegin => ProfessionalColorTable.Shared.RaftingContainerGradientBegin;

  /// <inheritdoc cref="ProfessionalColorTable.RaftingContainerGradientEnd"/>
  public static Color RaftingContainerGradientEnd => ProfessionalColorTable.Shared.RaftingContainerGradientEnd;

  /// <inheritdoc cref="ProfessionalColorTable.SeparatorDark"/>
  public static Color SeparatorDark => ProfessionalColorTable.Shared.SeparatorDark;

  /// <inheritdoc cref="ProfessionalColorTable.SeparatorLight"/>
  public static Color SeparatorLight => ProfessionalColorTable.Shared.SeparatorLight;

  /// <inheritdoc cref="ProfessionalColorTable.StatusStripBorder"/>
  public static Color StatusStripBorder => ProfessionalColorTable.Shared.StatusStripBorder;

  /// <inheritdoc cref="ProfessionalColorTable.StatusStripGradientBegin"/>
  public static Color StatusStripGradientBegin => ProfessionalColorTable.Shared.StatusStripGradientBegin;

  /// <inheritdoc cref="ProfessionalColorTable.StatusStripGradientEnd"/>
  public static Color StatusStripGradientEnd => ProfessionalColorTable.Shared.StatusStripGradientEnd;

  /// <inheritdoc cref="ProfessionalColorTable.ToolStripBorder"/>
  public static Color ToolStripBorder => ProfessionalColorTable.Shared.ToolStripBorder;

  /// <inheritdoc cref="ProfessionalColorTable.ToolStripContentPanelGradientBegin"/>
  public static Color ToolStripContentPanelGradientBegin => ProfessionalColorTable.Shared.ToolStripContentPanelGradientBegin;

  /// <inheritdoc cref="ProfessionalColorTable.ToolStripContentPanelGradientEnd"/>
  public static Color ToolStripContentPanelGradientEnd => ProfessionalColorTable.Shared.ToolStripContentPanelGradientEnd;

  /// <inheritdoc cref="ProfessionalColorTable.ToolStripDropDownBackground"/>
  public static Color ToolStripDropDownBackground => ProfessionalColorTable.Shared.ToolStripDropDownBackground;

  /// <inheritdoc cref="ProfessionalColorTable.ToolStripGradientBegin"/>
  public static Color ToolStripGradientBegin => ProfessionalColorTable.Shared.ToolStripGradientBegin;

  /// <inheritdoc cref="ProfessionalColorTable.ToolStripGradientEnd"/>
  public static Color ToolStripGradientEnd => ProfessionalColorTable.Shared.ToolStripGradientEnd;

  /// <inheritdoc cref="ProfessionalColorTable.ToolStripGradientMiddle"/>
  public static Color ToolStripGradientMiddle => ProfessionalColorTable.Shared.ToolStripGradientMiddle;

  /// <inheritdoc cref="ProfessionalColorTable.ToolStripPanelGradientBegin"/>
  public static Color ToolStripPanelGradientBegin => ProfessionalColorTable.Shared.ToolStripPanelGradientBegin;

  /// <inheritdoc cref="ProfessionalColorTable.ToolStripPanelGradientEnd"/>
  public static Color ToolStripPanelGradientEnd => ProfessionalColorTable.Shared.ToolStripPanelGradientEnd;
}
