namespace Hawkynt.NativeForms;

/// <summary>
/// A thin dividing line between groups of strip items. Purely visual: it takes no clicks, no focus
/// and no keyboard hover, and every strip paints it in the theme border color.
/// </summary>
public sealed partial class ToolStripSeparator : ToolStripItem {
  /// <inheritdoc/>
  private protected override Padding WindowsFormsMargin(bool status) => Padding.Empty;

  /// <summary>A separator never takes the highlight.</summary>
  public override bool CanSelect => false;
}
