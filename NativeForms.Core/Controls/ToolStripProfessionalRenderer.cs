using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// The default strip look (<see cref="ToolStripRenderMode.Professional"/>): a hot item is filled with the
/// theme's header colour, a pressed one with its selection colour, and a checked one is framed in the accent —
/// the flat, filled highlight the platforms' own toolbars use, in the theme's colours.
/// </summary>
public class ToolStripProfessionalRenderer : ToolStripRenderer {
  /// <inheritdoc/>
  private protected override bool FillsPressed => true;

  /// <inheritdoc/>
  protected override void OnRenderButtonBackground(ToolStripItemRenderEventArgs e) {
    var b = e.ItemBounds;
    if (e.Pressed)
      GlyphRenderer.FillSelection(e.Graphics, e.Theme, b);
    else if ((e.Selected && e.Enabled) || e.Checked)
      e.Graphics.FillRectangle(e.Theme.HeaderBackground, b);

    if (e.Checked)
      e.Graphics.DrawRectangle(e.Theme.Accent, new(b.X, b.Y, b.Width - 1, b.Height - 1));
  }
}
