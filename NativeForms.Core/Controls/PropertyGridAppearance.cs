using System.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// The rarely set colours of a <see cref="PropertyGrid"/>, allocated on the first explicit set so a grid
/// painted in the theme pays one null reference. <see cref="Color.Empty"/> means "the theme's".
/// </summary>
internal sealed class PropertyGridAppearance {
  public Color ViewBackColor;
  public Color ViewForeColor;
  public Color ViewBorderColor;
  public Color LineColor;
  public Color CategoryForeColor;
  public Color CategorySplitterColor;
  public Color DisabledItemForeColor;
  public Color SelectedItemWithFocusBackColor;
  public Color SelectedItemWithFocusForeColor;
  public Color HelpBackColor;
  public Color HelpForeColor;
  public Color HelpBorderColor;
  public Color CommandsBackColor;
  public Color CommandsForeColor;
  public Color CommandsBorderColor;
  public Color CommandsLinkColor;
  public Color CommandsActiveLinkColor;
  public Color CommandsDisabledLinkColor;
}
