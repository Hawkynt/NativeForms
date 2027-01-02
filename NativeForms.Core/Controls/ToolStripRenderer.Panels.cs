namespace Hawkynt.NativeForms;

// The tool strip panels' part of Windows Forms' renderer shape (#349): the panel background with its
// Draw…/OnRender… pair and Render… event, and the Initialize hook a panel calls when the renderer takes it over.
public abstract partial class ToolStripRenderer {
  private static readonly object _renderToolStripPanelBackgroundEvent = new();

  /// <summary>Raised after <see cref="DrawToolStripPanelBackground"/> painted.</summary>
  public event EventHandler<ToolStripPanelRenderEventArgs>? RenderToolStripPanelBackground {
    add => this.Add(_renderToolStripPanelBackgroundEvent, value);
    remove => _events?.Remove(_renderToolStripPanelBackgroundEvent, value);
  }

  /// <summary>Paints the background of a <see cref="ToolStripPanel"/>.</summary>
  public void DrawToolStripPanelBackground(ToolStripPanelRenderEventArgs e) {
    this.OnRenderToolStripPanelBackground(e);
    this.Raise(_renderToolStripPanelBackgroundEvent, e);
  }

  /// <summary>Paints nothing: the panel paints its own background unless a renderer sets <see cref="ToolStripPanelRenderEventArgs.Handled"/>.</summary>
  protected virtual void OnRenderToolStripPanelBackground(ToolStripPanelRenderEventArgs e) { }

  /// <summary>Called when the renderer takes <paramref name="toolStripPanel"/> over; the base does nothing.</summary>
  protected internal virtual void InitializePanel(ToolStripPanel toolStripPanel) { }
}
