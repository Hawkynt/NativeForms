using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>
/// The layout settings of a container, as Windows Forms hands them out: a view of the container's own layout
/// properties, so code written against the settings object reads and changes the container.
/// </summary>
public abstract class LayoutSettings {
  private protected LayoutSettings() { }

  /// <summary>The engine the settings belong to: the container's <see cref="Control.LayoutEngine"/>.</summary>
  public virtual LayoutEngine? LayoutEngine => null;
}

/// <summary>What <see cref="FlowLayoutSettings"/> is a view of: a <see cref="FlowLayoutPanel"/> or a flow tool strip.</summary>
internal interface IFlowLayoutHost {
  LayoutEngine LayoutEngine { get; }
  FlowDirection FlowDirection { get; set; }
  bool WrapContents { get; set; }
  bool GetFlowBreak(object child);
  void SetFlowBreak(object child, bool value);
}

/// <summary>The flow settings of a <see cref="FlowLayoutPanel"/> (<see cref="FlowLayoutPanel.LayoutSettings"/>), or of
/// a tool strip laid out as <see cref="ToolStripLayoutStyle.Flow"/> (<see cref="ToolStripBase.LayoutSettings"/>), whose
/// children are its items.</summary>
public sealed class FlowLayoutSettings : LayoutSettings {
  private readonly IFlowLayoutHost _owner;

  internal FlowLayoutSettings(IFlowLayoutHost owner) => _owner = owner;

  /// <summary>The panel or strip the settings are a view of.</summary>
  internal object Owner => _owner;

  /// <inheritdoc/>
  public override LayoutEngine LayoutEngine => _owner.LayoutEngine;

  /// <summary>The direction the children flow in (<see cref="FlowLayoutPanel.FlowDirection"/>).</summary>
  public FlowDirection FlowDirection {
    get => _owner.FlowDirection;
    set => _owner.FlowDirection = value;
  }

  /// <summary>Whether the flow wraps at the edge (<see cref="FlowLayoutPanel.WrapContents"/>).</summary>
  public bool WrapContents {
    get => _owner.WrapContents;
    set => _owner.WrapContents = value;
  }

  /// <summary>Whether <paramref name="child"/> ends its row or column (<see cref="FlowLayoutPanel.GetFlowBreak"/>).</summary>
  /// <exception cref="ArgumentException"><paramref name="child"/> is no control of the panel's kind (an item of a strip's).</exception>
  public bool GetFlowBreak(object child) => _owner.GetFlowBreak(child);

  /// <summary>Makes <paramref name="child"/> end its row or column (<see cref="FlowLayoutPanel.SetFlowBreak"/>).</summary>
  /// <exception cref="ArgumentException"><paramref name="child"/> is no control of the panel's kind (an item of a strip's).</exception>
  public void SetFlowBreak(object child, bool value) => _owner.SetFlowBreak(child, value);

  internal static Control ControlOf(object child) {
    ArgumentNullException.ThrowIfNull(child);
    return child as Control ?? throw new ArgumentException("The layout settings arrange controls.", nameof(child));
  }
}

/// <summary>What <see cref="TableLayoutSettings"/> is a view of: a <see cref="TableLayoutPanel"/> or a table tool strip.</summary>
internal interface ITableLayoutHost {
  LayoutEngine LayoutEngine { get; }
  TableLayoutPanelCellBorderStyle CellBorderStyle { get; set; }
  int ColumnCount { get; set; }
  int RowCount { get; set; }
  TableLayoutPanelGrowStyle GrowStyle { get; set; }
  TableLayoutStyleCollection<ColumnStyle> ColumnStyles { get; }
  TableLayoutStyleCollection<RowStyle> RowStyles { get; }
  TableLayoutPanelCellPosition GetCellPosition(object child);
  void SetCellPosition(object child, TableLayoutPanelCellPosition cellPosition);
  int GetColumn(object child);
  void SetColumn(object child, int column);
  int GetRow(object child);
  void SetRow(object child, int row);
  int GetColumnSpan(object child);
  void SetColumnSpan(object child, int value);
  int GetRowSpan(object child);
  void SetRowSpan(object child, int value);
}

/// <summary>The grid settings of a <see cref="TableLayoutPanel"/> (<see cref="TableLayoutPanel.LayoutSettings"/>), or
/// of a tool strip laid out as <see cref="ToolStripLayoutStyle.Table"/> (<see cref="ToolStripBase.LayoutSettings"/>),
/// whose children are its items.</summary>
public sealed class TableLayoutSettings : LayoutSettings {
  private readonly ITableLayoutHost _owner;

  internal TableLayoutSettings(ITableLayoutHost owner) => _owner = owner;

  /// <summary>The panel or strip the settings are a view of.</summary>
  internal object Owner => _owner;

  /// <inheritdoc/>
  public override LayoutEngine LayoutEngine => _owner.LayoutEngine;

  /// <summary>The grid lines between cells (<see cref="TableLayoutPanel.CellBorderStyle"/>).</summary>
  public TableLayoutPanelCellBorderStyle CellBorderStyle {
    get => _owner.CellBorderStyle;
    set => _owner.CellBorderStyle = value;
  }

  /// <summary>The number of columns (<see cref="TableLayoutPanel.ColumnCount"/>).</summary>
  public int ColumnCount {
    get => _owner.ColumnCount;
    set => _owner.ColumnCount = value;
  }

  /// <summary>The number of rows (<see cref="TableLayoutPanel.RowCount"/>).</summary>
  public int RowCount {
    get => _owner.RowCount;
    set => _owner.RowCount = value;
  }

  /// <summary>How the grid grows for a child no free cell holds (<see cref="TableLayoutPanel.GrowStyle"/>).</summary>
  public TableLayoutPanelGrowStyle GrowStyle {
    get => _owner.GrowStyle;
    set => _owner.GrowStyle = value;
  }

  /// <summary>The sizing rules per column (<see cref="TableLayoutPanel.ColumnStyles"/>).</summary>
  [DesignerBrowsable(false)]
  public TableLayoutStyleCollection<ColumnStyle> ColumnStyles => _owner.ColumnStyles;

  /// <summary>The sizing rules per row (<see cref="TableLayoutPanel.RowStyles"/>).</summary>
  [DesignerBrowsable(false)]
  public TableLayoutStyleCollection<RowStyle> RowStyles => _owner.RowStyles;

  /// <summary>The cell <paramref name="control"/> was pinned to, or (-1, -1) (<see cref="TableLayoutPanel.GetCellPosition"/>).</summary>
  public TableLayoutPanelCellPosition GetCellPosition(object control) => _owner.GetCellPosition(control);

  /// <summary>Pins <paramref name="control"/> to a cell (<see cref="TableLayoutPanel.SetCellPosition(Control, TableLayoutPanelCellPosition)"/>).</summary>
  public void SetCellPosition(object control, TableLayoutPanelCellPosition cellPosition) => _owner.SetCellPosition(control, cellPosition);

  /// <summary>The column <paramref name="control"/> was pinned to, or -1 (<see cref="TableLayoutPanel.GetColumn"/>).</summary>
  public int GetColumn(object control) => _owner.GetColumn(control);

  /// <summary>Pins <paramref name="control"/> to a column (<see cref="TableLayoutPanel.SetColumn"/>).</summary>
  public void SetColumn(object control, int column) => _owner.SetColumn(control, column);

  /// <summary>The row <paramref name="control"/> was pinned to, or -1 (<see cref="TableLayoutPanel.GetRow"/>).</summary>
  public int GetRow(object control) => _owner.GetRow(control);

  /// <summary>Pins <paramref name="control"/> to a row (<see cref="TableLayoutPanel.SetRow"/>).</summary>
  public void SetRow(object control, int row) => _owner.SetRow(control, row);

  /// <summary>The number of columns <paramref name="control"/> spans (<see cref="TableLayoutPanel.GetColumnSpan"/>).</summary>
  public int GetColumnSpan(object control) => _owner.GetColumnSpan(control);

  /// <summary>Stretches <paramref name="control"/> across columns, at least one (<see cref="TableLayoutPanel.SetColumnSpan"/>).</summary>
  public void SetColumnSpan(object control, int value) => _owner.SetColumnSpan(control, value);

  /// <summary>The number of rows <paramref name="control"/> spans (<see cref="TableLayoutPanel.GetRowSpan"/>).</summary>
  public int GetRowSpan(object control) => _owner.GetRowSpan(control);

  /// <summary>Stretches <paramref name="control"/> across rows, at least one (<see cref="TableLayoutPanel.SetRowSpan"/>).</summary>
  public void SetRowSpan(object control, int value) => _owner.SetRowSpan(control, value);
}
