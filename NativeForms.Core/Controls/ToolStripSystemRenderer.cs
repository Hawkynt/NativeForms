namespace Hawkynt.NativeForms;

/// <summary>
/// The classic strip look (<see cref="ToolStripRenderMode.System"/>): items stay flat until hot, when they
/// rise in a one-line bevel; pressed and checked items sink. The bevel is drawn in the theme's border and
/// field colours, so it follows the theme like every other part.
/// </summary>
public class ToolStripSystemRenderer : ToolStripRenderer {
  /// <inheritdoc/>
  protected override void OnRenderButtonBackground(ToolStripItemRenderEventArgs e) {
    var b = e.ItemBounds;
    if (e.Pressed || e.Checked) {
      if (e.Checked && !e.Pressed)
        e.Graphics.FillRectangle(e.Theme.FieldBackground, b);

      PaintBorder(e.Graphics, e.Theme, b, ToolStripStatusLabelBorderSides.All, Border3DStyle.SunkenOuter);
    } else if (e.Selected && e.Enabled)
      PaintBorder(e.Graphics, e.Theme, b, ToolStripStatusLabelBorderSides.All, Border3DStyle.RaisedInner);
  }
}
