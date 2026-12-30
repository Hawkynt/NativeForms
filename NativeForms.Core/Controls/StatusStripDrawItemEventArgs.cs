using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// What a <see cref="StatusStrip.DrawItem"/> handler paints: one <see cref="ToolStripStatusLabel.OwnerDraw"/> panel. The
/// strip hands the same instance to every panel of every paint, so a handler must not keep it.
/// </summary>
public partial class StatusStripDrawItemEventArgs : DrawItemEventArgs {
  internal StatusStripDrawItemEventArgs() { }

  /// <summary>The arguments of a panel painted by hand, in the theme's text colour on the field background.</summary>
  /// <param name="graphics">The surface.</param>
  /// <param name="font">The font; <see langword="null"/> for <see cref="Control.DefaultFont"/>.</param>
  /// <param name="rect">Where the panel's content goes.</param>
  /// <param name="index">The panel's index on its strip.</param>
  /// <param name="state">The panel's state.</param>
  /// <param name="panel">The panel.</param>
  public StatusStripDrawItemEventArgs(IGraphics graphics, Font? font, Rectangle rect, int index, DrawItemState state, ToolStripStatusLabel panel)
    : base(graphics, font, rect, index, state) => this.Panel = panel;

  /// <summary>The arguments of a panel painted by hand in <paramref name="foreColor"/> on <paramref name="backColor"/>.</summary>
  /// <inheritdoc cref="StatusStripDrawItemEventArgs(IGraphics, Font?, Rectangle, int, DrawItemState, ToolStripStatusLabel)"/>
  /// <param name="graphics">The surface.</param>
  /// <param name="font">The font; <see langword="null"/> for <see cref="Control.DefaultFont"/>.</param>
  /// <param name="rect">Where the panel's content goes.</param>
  /// <param name="index">The panel's index on its strip.</param>
  /// <param name="state">The panel's state.</param>
  /// <param name="panel">The panel.</param>
  /// <param name="foreColor">The text colour.</param>
  /// <param name="backColor">The background colour.</param>
  public StatusStripDrawItemEventArgs(IGraphics graphics, Font? font, Rectangle rect, int index, DrawItemState state, ToolStripStatusLabel panel, Color foreColor, Color backColor)
    : base(graphics, font, rect, index, state, foreColor, backColor) => this.Panel = panel;

  /// <summary>The panel to draw.</summary>
  public ToolStripStatusLabel Panel { get; internal set; } = null!;
}
