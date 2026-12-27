namespace Hawkynt.NativeForms;

// The content panel's part of Windows Forms' renderer shape (#349): its background with the Draw…/OnRender…
// pair and Render… event, and the Initialize hook a content panel calls when the renderer takes it over.
public abstract partial class ToolStripRenderer {
  private static readonly object _renderToolStripContentPanelBackgroundEvent = new();

  /// <summary>Raised after <see cref="DrawToolStripContentPanelBackground"/> painted.</summary>
  public event EventHandler<ToolStripContentPanelRenderEventArgs>? RenderToolStripContentPanelBackground {
    add => this.Add(_renderToolStripContentPanelBackgroundEvent, value);
    remove => _events?.Remove(_renderToolStripContentPanelBackgroundEvent, value);
  }

  /// <summary>Paints the background of a <see cref="ToolStripContentPanel"/>.</summary>
  public void DrawToolStripContentPanelBackground(ToolStripContentPanelRenderEventArgs e) {
    this.OnRenderToolStripContentPanelBackground(e);
    this.Raise(_renderToolStripContentPanelBackgroundEvent, e);
  }

  /// <summary>Paints nothing: the content panel paints its own background unless a renderer sets <see cref="ToolStripContentPanelRenderEventArgs.Handled"/>.</summary>
  protected virtual void OnRenderToolStripContentPanelBackground(ToolStripContentPanelRenderEventArgs e) { }

  /// <summary>Called when the renderer takes <paramref name="contentPanel"/> over; the base does nothing.</summary>
  protected internal virtual void InitializeContentPanel(ToolStripContentPanel contentPanel) { }
}
