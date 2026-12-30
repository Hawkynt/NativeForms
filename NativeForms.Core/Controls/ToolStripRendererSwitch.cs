namespace Hawkynt.NativeForms;

/// <summary>
/// The <c>Renderer</c>/<c>RenderMode</c> pair of the strip panels (Windows Forms' <c>ToolStripRendererSwitcher</c>):
/// a render mode picks a stock renderer or the manager's, and assigning a renderer makes the mode
/// <see cref="ToolStripRenderMode.Custom"/>. A panel keeps the defaults in two words.
/// </summary>
internal struct ToolStripRendererSwitch {
  private ToolStripRenderer? _custom;
  private ToolStripRenderMode? _mode;

  /// <summary>A switch on <see cref="ToolStripRenderMode.ManagerRenderMode"/>.</summary>
  public ToolStripRendererSwitch() { }

  /// <summary>A switch that starts on <paramref name="mode"/>.</summary>
  public ToolStripRendererSwitch(ToolStripRenderMode mode) => _mode = mode;

  /// <summary>The mode; <see cref="ToolStripRenderMode.ManagerRenderMode"/> unless set or given.</summary>
  public readonly ToolStripRenderMode RenderMode => _mode ?? ToolStripRenderMode.ManagerRenderMode;

  /// <summary>The assigned renderer, else the one the mode selects.</summary>
  public readonly ToolStripRenderer Renderer => _custom ?? ToolStripManager.RendererFor(this.RenderMode);

  /// <summary>Selects <paramref name="value"/> and drops an assigned renderer; answers whether anything changed.</summary>
  /// <exception cref="NotSupportedException"><paramref name="value"/> is <see cref="ToolStripRenderMode.Custom"/>.</exception>
  public bool SetRenderMode(ToolStripRenderMode value) {
    if (value is < ToolStripRenderMode.Custom or > ToolStripRenderMode.ManagerRenderMode)
      throw new ArgumentOutOfRangeException(nameof(value), value, "Not a ToolStripRenderMode value.");
    if (value == ToolStripRenderMode.Custom)
      throw new NotSupportedException("Assign Renderer to use a custom renderer; RenderMode cannot be set to Custom.");
    if (value == this.RenderMode && _custom is null)
      return false;

    _mode = value;
    _custom = null;
    return true;
  }

  /// <summary>Assigns <paramref name="value"/> (<see langword="null"/> goes back to the manager's); answers whether anything changed.</summary>
  public bool SetRenderer(ToolStripRenderer? value) {
    if (ReferenceEquals(value, _custom))
      return false;

    _custom = value;
    _mode = value is null ? ToolStripRenderMode.ManagerRenderMode : ToolStripRenderMode.Custom;
    return true;
  }
}
