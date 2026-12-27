using System.Drawing;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>
/// A container with a <see cref="ToolStripPanel"/> on each edge and a <see cref="ToolStripContentPanel"/> filling the
/// rest, as Windows Forms' <c>ToolStripContainer</c>: tool strips dock into the edge panels, in rows, and the content
/// panel takes what the edge panels leave. An edge panel that holds no strip takes no room; one can be hidden. The
/// top and bottom panels run the whole width, the left and right ones the height between them.
/// </summary>
/// <remarks>
/// The five panels are permanent children made with the container; put controls into <see cref="ContentPanel"/> and
/// strips into the edge panels (<see cref="ToolStripPanel.Join(ToolStripBase)"/> or their <see cref="Control.Controls"/>).
/// The container's own <see cref="Control.Controls"/> takes nothing else.
/// </remarks>
[DesignerCategory("Menus and navigation")]
public class ToolStripContainer : Panel {
  /// <summary>Set while the constructor adds the panels, the only children the container takes.</summary>
  private readonly bool _built;

  /// <summary>Creates the container with its four empty edge panels and the content panel.</summary>
  public ToolStripContainer() {
    this.ContentPanel = new() { Dock = DockStyle.Fill };
    this.LeftToolStripPanel = new() { Dock = DockStyle.Left };
    this.RightToolStripPanel = new() { Dock = DockStyle.Right };
    this.TopToolStripPanel = new() { Dock = DockStyle.Top };
    this.BottomToolStripPanel = new() { Dock = DockStyle.Bottom };

    // Docking takes the last child first: the bottom and top panels run the whole width, the side panels the rest.
    this.Controls.AddRange(this.ContentPanel, this.LeftToolStripPanel, this.RightToolStripPanel, this.TopToolStripPanel, this.BottomToolStripPanel);
    _built = true;
  }

  /// <summary>The Windows Forms default of 150×175.</summary>
  protected override Size DefaultSize => new(150, 175);

  /// <summary>The panel that fills what the edge panels leave; the container's controls go here.</summary>
  public ToolStripContentPanel ContentPanel { get; }

  /// <summary>The panel along the top edge.</summary>
  public ToolStripPanel TopToolStripPanel { get; }

  /// <summary>The panel along the bottom edge.</summary>
  public ToolStripPanel BottomToolStripPanel { get; }

  /// <summary>The panel along the left edge, between the top and bottom panels; vertical.</summary>
  public ToolStripPanel LeftToolStripPanel { get; }

  /// <summary>The panel along the right edge, between the top and bottom panels; vertical.</summary>
  public ToolStripPanel RightToolStripPanel { get; }

  /// <summary>Whether <see cref="TopToolStripPanel"/> is shown; a hidden one takes no room, its strips with it.</summary>
  public bool TopToolStripPanelVisible {
    get => this.TopToolStripPanel.IsVisibleLocal;
    set => this.TopToolStripPanel.Visible = value;
  }

  /// <summary>Whether <see cref="BottomToolStripPanel"/> is shown.</summary>
  public bool BottomToolStripPanelVisible {
    get => this.BottomToolStripPanel.IsVisibleLocal;
    set => this.BottomToolStripPanel.Visible = value;
  }

  /// <summary>Whether <see cref="LeftToolStripPanel"/> is shown.</summary>
  public bool LeftToolStripPanelVisible {
    get => this.LeftToolStripPanel.IsVisibleLocal;
    set => this.LeftToolStripPanel.Visible = value;
  }

  /// <summary>Whether <see cref="RightToolStripPanel"/> is shown.</summary>
  public bool RightToolStripPanelVisible {
    get => this.RightToolStripPanel.IsVisibleLocal;
    set => this.RightToolStripPanel.Visible = value;
  }

  /// <summary>The container holds its five panels only, as in Windows Forms.</summary>
  /// <exception cref="NotSupportedException">Another control is added.</exception>
  private protected override void OnChildAdding(Control child) {
    if (_built)
      throw new NotSupportedException($"A {nameof(ToolStripContainer)} holds its panels only: add controls to {nameof(this.ContentPanel)} and strips to the edge panels.");

    base.OnChildAdding(child);
  }
}
