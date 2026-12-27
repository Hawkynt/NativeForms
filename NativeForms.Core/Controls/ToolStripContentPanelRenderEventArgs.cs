using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// What a <see cref="ToolStripRenderer"/> paints a <see cref="NativeForms.ToolStripContentPanel"/>'s background with. A
/// renderer that paints it sets <see cref="Handled"/>; otherwise the panel paints its own. A panel refills one instance
/// for every paint, so painting allocates nothing; a renderer keeps no reference to it.
/// </summary>
public class ToolStripContentPanelRenderEventArgs : EventArgs {
  internal ToolStripContentPanelRenderEventArgs() { }

  /// <summary>Arguments for painting <paramref name="contentPanel"/> on <paramref name="g"/>.</summary>
  public ToolStripContentPanelRenderEventArgs(IGraphics g, ToolStripContentPanel contentPanel) {
    ArgumentNullException.ThrowIfNull(g);
    ArgumentNullException.ThrowIfNull(contentPanel);
    this.Reset(g, contentPanel);
  }

  /// <summary>Where to paint, in the panel's coordinates.</summary>
  public IGraphics Graphics { get; private set; } = null!;

  /// <summary>The panel being painted.</summary>
  public ToolStripContentPanel ToolStripContentPanel { get; private set; } = null!;

  /// <summary>Whether the renderer painted the background, so the panel paints none of its own.</summary>
  public bool Handled { get; set; }

  /// <summary>Refills the arguments for another paint.</summary>
  internal void Reset(IGraphics g, ToolStripContentPanel contentPanel) {
    this.Graphics = g;
    this.ToolStripContentPanel = contentPanel;
    this.Handled = false;
  }
}
