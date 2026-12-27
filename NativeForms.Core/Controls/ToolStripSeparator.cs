namespace Hawkynt.NativeForms;

/// <summary>
/// A thin dividing line between groups of strip items. Purely visual: it takes no clicks, no focus
/// and no keyboard hover, and every strip paints it in the theme border color.
/// </summary>
public sealed class ToolStripSeparator : ToolStripItem {
  /// <summary>A separator never takes the highlight.</summary>
  public override bool CanSelect => false;
}
