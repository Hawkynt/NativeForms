using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>
/// The centre of a <see cref="ToolStripContainer"/>, as Windows Forms' <c>ToolStripContentPanel</c>: a
/// <see cref="Panel"/> for the container's controls whose background its <see cref="Renderer"/> paints
/// (<see cref="ToolStripRenderer.DrawToolStripContentPanelBackground"/>), the panel's own where the renderer leaves it.
/// <see cref="Load"/> is raised once, when the panel first gets its native surface.
/// </summary>
[DesignerCategory("Menus and navigation")]
[DesignerBrowsable(false)]
public class ToolStripContentPanel : Panel {
  private static readonly object _loadEvent = new();
  private static readonly object _rendererChangedEvent = new();

  private ToolStripRendererSwitch _renderers = new(ToolStripRenderMode.System);
  private bool _loaded;

  /// <summary>The arguments the background is painted with, made on the first paint and refilled after.</summary>
  private ToolStripContentPanelRenderEventArgs? _paintArgs;

  /// <summary>Raised once, when the panel first gets its native surface (Windows Forms: its handle).</summary>
  public event EventHandler? Load {
    add => this.AddHandler(_loadEvent, value);
    remove => this.RemoveHandler(_loadEvent, value);
  }

  /// <summary>Raises <see cref="Load"/>.</summary>
  protected virtual void OnLoad(EventArgs e) => this.RaiseEvent(_loadEvent, e);

  /// <summary>
  /// Which renderer paints the background: <see cref="ToolStripRenderMode.System"/> by default, as in Windows Forms;
  /// assigning <see cref="Renderer"/> switches to <see cref="ToolStripRenderMode.Custom"/>, which cannot be chosen directly.
  /// </summary>
  /// <exception cref="NotSupportedException">The value is <see cref="ToolStripRenderMode.Custom"/>.</exception>
  public ToolStripRenderMode RenderMode {
    get => _renderers.RenderMode;
    set {
      if (_renderers.SetRenderMode(value))
        this.OnRendererChanged(EventArgs.Empty);
    }
  }

  /// <summary>The renderer that paints the background; assigning one sets <see cref="RenderMode"/> to <see cref="ToolStripRenderMode.Custom"/>.</summary>
  public ToolStripRenderer Renderer {
    get => _renderers.Renderer;
    set {
      if (_renderers.SetRenderer(value))
        this.OnRendererChanged(EventArgs.Empty);
    }
  }

  /// <summary>Raised after <see cref="Renderer"/> or <see cref="RenderMode"/> changed.</summary>
  public event EventHandler? RendererChanged {
    add => this.AddHandler(_rendererChangedEvent, value);
    remove => this.RemoveHandler(_rendererChangedEvent, value);
  }

  /// <summary>Raises <see cref="RendererChanged"/>; the new renderer first gets the panel through <see cref="ToolStripRenderer.InitializeContentPanel"/>.</summary>
  protected virtual void OnRendererChanged(EventArgs e) {
    this.Renderer.InitializeContentPanel(this);
    this.Invalidate();
    this.RaiseEvent(_rendererChangedEvent, e);
  }

  /// <inheritdoc/>
  private protected override void OnRealized(Backends.IControlPeer peer) {
    base.OnRealized(peer);
    if (_loaded)
      return;

    _loaded = true;
    this.OnLoad(EventArgs.Empty);
  }

  /// <summary>The renderer paints the background; when it leaves it, the panel paints its own.</summary>
  protected override void OnPaintBackground(PaintEventArgs e) {
    var args = _paintArgs ??= new();
    args.Reset(e.Graphics, this);
    this.Renderer.DrawToolStripContentPanelBackground(args);
    if (!args.Handled)
      base.OnPaintBackground(e);
  }
}
