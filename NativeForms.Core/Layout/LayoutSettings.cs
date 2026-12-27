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

/// <summary>The flow settings of a <see cref="FlowLayoutPanel"/> (<see cref="FlowLayoutPanel.LayoutSettings"/>).</summary>
public sealed class FlowLayoutSettings : LayoutSettings {
  private readonly FlowLayoutPanel _owner;

  internal FlowLayoutSettings(FlowLayoutPanel owner) => _owner = owner;

  /// <inheritdoc/>
  public override LayoutEngine LayoutEngine => _owner.LayoutEngine;

  /// <summary>The panel's <see cref="FlowLayoutPanel.FlowDirection"/>.</summary>
  public FlowDirection FlowDirection {
    get => _owner.FlowDirection;
    set => _owner.FlowDirection = value;
  }

  /// <summary>The panel's <see cref="FlowLayoutPanel.WrapContents"/>.</summary>
  public bool WrapContents {
    get => _owner.WrapContents;
    set => _owner.WrapContents = value;
  }

  /// <summary>The panel's <see cref="FlowLayoutPanel.GetFlowBreak"/>.</summary>
  /// <exception cref="ArgumentException"><paramref name="child"/> is no <see cref="Control"/>.</exception>
  public bool GetFlowBreak(object child) => _owner.GetFlowBreak(ControlOf(child));

  /// <summary>The panel's <see cref="FlowLayoutPanel.SetFlowBreak"/>.</summary>
  /// <exception cref="ArgumentException"><paramref name="child"/> is no <see cref="Control"/>.</exception>
  public void SetFlowBreak(object child, bool value) => _owner.SetFlowBreak(ControlOf(child), value);

  internal static Control ControlOf(object child) {
    ArgumentNullException.ThrowIfNull(child);
    return child as Control ?? throw new ArgumentException("The layout settings arrange controls.", nameof(child));
  }
}

/// <summary>The grid settings of a <see cref="TableLayoutPanel"/> (<see cref="TableLayoutPanel.LayoutSettings"/>).</summary>
public sealed class TableLayoutSettings : LayoutSettings {
  private readonly TableLayoutPanel _owner;

  internal TableLayoutSettings(TableLayoutPanel owner) => _owner = owner;

  /// <summary>The table the settings are a view of.</summary>
  internal TableLayoutPanel Owner => _owner;

  /// <inheritdoc/>
  public override LayoutEngine LayoutEngine => _owner.LayoutEngine;

  /// <summary>The table's <see cref="TableLayoutPanel.CellBorderStyle"/>.</summary>
  public TableLayoutPanelCellBorderStyle CellBorderStyle {
    get => _owner.CellBorderStyle;
    set => _owner.CellBorderStyle = value;
  }

  /// <summary>The table's <see cref="TableLayoutPanel.ColumnCount"/>.</summary>
  public int ColumnCount {
    get => _owner.ColumnCount;
    set => _owner.ColumnCount = value;
  }

  /// <summary>The table's <see cref="TableLayoutPanel.RowCount"/>.</summary>
  public int RowCount {
    get => _owner.RowCount;
    set => _owner.RowCount = value;
  }

  /// <summary>The table's <see cref="TableLayoutPanel.GrowStyle"/>.</summary>
  public TableLayoutPanelGrowStyle GrowStyle {
    get => _owner.GrowStyle;
    set => _owner.GrowStyle = value;
  }

  /// <summary>The table's <see cref="TableLayoutPanel.ColumnStyles"/>.</summary>
  [DesignerBrowsable(false)]
  public TableLayoutStyleCollection<ColumnStyle> ColumnStyles => _owner.ColumnStyles;

  /// <summary>The table's <see cref="TableLayoutPanel.RowStyles"/>.</summary>
  [DesignerBrowsable(false)]
  public TableLayoutStyleCollection<RowStyle> RowStyles => _owner.RowStyles;

  /// <summary>The table's <see cref="TableLayoutPanel.GetCellPosition"/>.</summary>
  public TableLayoutPanelCellPosition GetCellPosition(object control) => _owner.GetCellPosition(FlowLayoutSettings.ControlOf(control));

  /// <summary>The table's <see cref="TableLayoutPanel.SetCellPosition(Control, TableLayoutPanelCellPosition)"/>.</summary>
  public void SetCellPosition(object control, TableLayoutPanelCellPosition cellPosition)
      => _owner.SetCellPosition(FlowLayoutSettings.ControlOf(control), cellPosition);

  /// <summary>The table's <see cref="TableLayoutPanel.GetColumn"/>.</summary>
  public int GetColumn(object control) => _owner.GetColumn(FlowLayoutSettings.ControlOf(control));

  /// <summary>The table's <see cref="TableLayoutPanel.SetColumn"/>.</summary>
  public void SetColumn(object control, int column) => _owner.SetColumn(FlowLayoutSettings.ControlOf(control), column);

  /// <summary>The table's <see cref="TableLayoutPanel.GetRow"/>.</summary>
  public int GetRow(object control) => _owner.GetRow(FlowLayoutSettings.ControlOf(control));

  /// <summary>The table's <see cref="TableLayoutPanel.SetRow"/>.</summary>
  public void SetRow(object control, int row) => _owner.SetRow(FlowLayoutSettings.ControlOf(control), row);

  /// <summary>The table's <see cref="TableLayoutPanel.GetColumnSpan"/>.</summary>
  public int GetColumnSpan(object control) => _owner.GetColumnSpan(FlowLayoutSettings.ControlOf(control));

  /// <summary>The table's <see cref="TableLayoutPanel.SetColumnSpan"/>.</summary>
  public void SetColumnSpan(object control, int value) => _owner.SetColumnSpan(FlowLayoutSettings.ControlOf(control), value);

  /// <summary>The table's <see cref="TableLayoutPanel.GetRowSpan"/>.</summary>
  public int GetRowSpan(object control) => _owner.GetRowSpan(FlowLayoutSettings.ControlOf(control));

  /// <summary>The table's <see cref="TableLayoutPanel.SetRowSpan"/>.</summary>
  public void SetRowSpan(object control, int value) => _owner.SetRowSpan(FlowLayoutSettings.ControlOf(control), value);
}
