using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

// The layout settings a flow or table strip hands out (#770): FlowLayoutSettings and TableLayoutSettings as views of
// the strip's flow and grid. Few strips set any, so the state lives in an attached slot made on the first setting
// or read — a strip that never asks pays nothing (PRD §4); an item's flow break, cell and spans live in its own
// rarely-made settings.
public abstract partial class ToolStripBase : IFlowLayoutHost, ITableLayoutHost {
  /// <summary>A strip's flow and grid, and the settings object handed out for its current style.</summary>
  internal sealed partial class StripLayoutState(ToolStripBase owner) {
    public FlowDirection FlowDirection = FlowDirection.LeftToRight;
    public bool WrapContents = true;
    public int ColumnCount;
    public int RowCount;
    public TableLayoutPanelGrowStyle GrowStyle = TableLayoutPanelGrowStyle.AddRows;
    public TableLayoutPanelCellBorderStyle CellBorderStyle;
    public readonly TableLayoutStyleCollection<ColumnStyle> ColumnStyles = new(owner);
    public readonly TableLayoutStyleCollection<RowStyle> RowStyles = new(owner);
    public LayoutSettings? Settings;
    public ToolStripLayoutStyle SettingsStyle = (ToolStripLayoutStyle)(-1);
  }

  private static readonly AttachedProperty<StripLayoutState?> _layoutState = new();

  /// <summary>The flow and grid set through <see cref="LayoutSettings"/>, or <see langword="null"/> while nothing was.</summary>
  internal StripLayoutState? LayoutState => _layoutState.Get(this);

  private StripLayoutState OwnLayoutState {
    get {
      if (_layoutState.Get(this) is { } state)
        return state;

      state = new(this);
      _layoutState.Set(this, state);
      return state;
    }
  }

  /// <summary>
  /// The settings of the strip's <see cref="LayoutStyle"/>, as Windows Forms hands them out:
  /// <see cref="FlowLayoutSettings"/> for <see cref="ToolStripLayoutStyle.Flow"/>, <see cref="TableLayoutSettings"/> for
  /// <see cref="ToolStripLayoutStyle.Table"/> (their children are the strip's items), <see langword="null"/> for the
  /// stacks. Made by <see cref="CreateLayoutSettings"/> when the style changes, the same object meanwhile.
  /// Assigning another strip's or panel's settings copies them here: the direction and wrapping of a flow, the counts,
  /// growth, cell borders and copies of the styles of a grid (the items stay where they are).
  /// </summary>
  /// <exception cref="ArgumentNullException">The value is <see langword="null"/>.</exception>
  [DesignerBrowsable(false)]
  public LayoutSettings? LayoutSettings {
    get {
      var style = this.LayoutStyle;
      if (style is not (ToolStripLayoutStyle.Flow or ToolStripLayoutStyle.Table))
        return this.CreateLayoutSettings(style);

      var state = this.OwnLayoutState;
      if (state.SettingsStyle != style) {
        state.Settings = this.CreateLayoutSettings(style);
        state.SettingsStyle = style;
      }

      return state.Settings;
    }
    set {
      ArgumentNullException.ThrowIfNull(value);
      switch (value) {
        case FlowLayoutSettings flow when !ReferenceEquals(flow.Owner, this): {
          var state = this.OwnLayoutState;
          state.FlowDirection = flow.FlowDirection;
          state.WrapContents = flow.WrapContents;
          this.OnStripLayoutChanged();
          return;
        }
        case TableLayoutSettings table when !ReferenceEquals(table.Owner, this): {
          var state = this.OwnLayoutState;
          state.CellBorderStyle = table.CellBorderStyle;
          state.GrowStyle = table.GrowStyle;
          state.ColumnCount = table.ColumnCount;
          state.RowCount = table.RowCount;
          state.ColumnStyles.Clear();
          foreach (var style in table.ColumnStyles)
            state.ColumnStyles.Add(new ColumnStyle(style.SizeType, style.Width));
          state.RowStyles.Clear();
          foreach (var style in table.RowStyles)
            state.RowStyles.Add(new RowStyle(style.SizeType, style.Height));
          this.OnStripLayoutChanged();
          return;
        }
      }
    }
  }

  /// <summary>
  /// Makes the settings <see cref="LayoutSettings"/> hands out for <paramref name="layoutStyle"/>: a
  /// <see cref="FlowLayoutSettings"/> or <see cref="TableLayoutSettings"/> view of this strip, <see langword="null"/>
  /// for the stacks.
  /// </summary>
  protected virtual LayoutSettings? CreateLayoutSettings(ToolStripLayoutStyle layoutStyle) => layoutStyle switch {
    ToolStripLayoutStyle.Flow => new FlowLayoutSettings(this),
    ToolStripLayoutStyle.Table => new TableLayoutSettings(this),
    _ => null,
  };

  /// <summary>The item a strip's settings arrange: one of this strip's items.</summary>
  private ToolStripItem ItemOf(object child) {
    ArgumentNullException.ThrowIfNull(child);
    return child as ToolStripItem ?? throw new ArgumentException("A tool strip's layout settings arrange its items.", nameof(child));
  }

  private void ChangeLayout<T>(ref T field, T value) {
    if (EqualityComparer<T>.Default.Equals(field, value))
      return;

    field = value;
    this.OnStripLayoutChanged();
  }

  FlowDirection IFlowLayoutHost.FlowDirection {
    get => this.LayoutState?.FlowDirection ?? FlowDirection.LeftToRight;
    set => this.ChangeLayout(ref this.OwnLayoutState.FlowDirection, value);
  }

  bool IFlowLayoutHost.WrapContents {
    get => this.LayoutState?.WrapContents ?? true;
    set => this.ChangeLayout(ref this.OwnLayoutState.WrapContents, value);
  }

  bool IFlowLayoutHost.GetFlowBreak(object child) => this.ItemOf(child).StripCell?.FlowBreak ?? false;

  void IFlowLayoutHost.SetFlowBreak(object child, bool value) {
    var item = this.ItemOf(child);
    if ((item.StripCell?.FlowBreak ?? false) != value)
      this.ChangeLayout(ref item.OwnStripCell.FlowBreak, value);
  }

  TableLayoutPanelCellBorderStyle ITableLayoutHost.CellBorderStyle {
    get => this.LayoutState?.CellBorderStyle ?? TableLayoutPanelCellBorderStyle.None;
    set => this.ChangeLayout(ref this.OwnLayoutState.CellBorderStyle, value);
  }

  int ITableLayoutHost.ColumnCount {
    get => this.LayoutState?.ColumnCount ?? 0;
    set => this.ChangeLayout(ref this.OwnLayoutState.ColumnCount, Math.Max(0, value));
  }

  int ITableLayoutHost.RowCount {
    get => this.LayoutState?.RowCount ?? 0;
    set => this.ChangeLayout(ref this.OwnLayoutState.RowCount, Math.Max(0, value));
  }

  TableLayoutPanelGrowStyle ITableLayoutHost.GrowStyle {
    get => this.LayoutState?.GrowStyle ?? TableLayoutPanelGrowStyle.AddRows;
    set => this.ChangeLayout(ref this.OwnLayoutState.GrowStyle, value);
  }

  TableLayoutStyleCollection<ColumnStyle> ITableLayoutHost.ColumnStyles => this.OwnLayoutState.ColumnStyles;

  TableLayoutStyleCollection<RowStyle> ITableLayoutHost.RowStyles => this.OwnLayoutState.RowStyles;

  TableLayoutPanelCellPosition ITableLayoutHost.GetCellPosition(object child)
      => this.ItemOf(child).StripCell is { } cell ? new(cell.Column, cell.Row) : new(-1, -1);

  void ITableLayoutHost.SetCellPosition(object child, TableLayoutPanelCellPosition cellPosition) {
    var cell = this.ItemOf(child).OwnStripCell;
    cell.Column = Math.Max(-1, cellPosition.Column);
    cell.Row = Math.Max(-1, cellPosition.Row);
    this.OnStripLayoutChanged();
  }

  int ITableLayoutHost.GetColumn(object child) => this.ItemOf(child).StripCell?.Column ?? -1;

  void ITableLayoutHost.SetColumn(object child, int column) {
    var item = this.ItemOf(child);
    this.ChangeLayout(ref item.OwnStripCell.Column, Math.Max(-1, column));
  }

  int ITableLayoutHost.GetRow(object child) => this.ItemOf(child).StripCell?.Row ?? -1;

  void ITableLayoutHost.SetRow(object child, int row) {
    var item = this.ItemOf(child);
    this.ChangeLayout(ref item.OwnStripCell.Row, Math.Max(-1, row));
  }

  int ITableLayoutHost.GetColumnSpan(object child) => this.ItemOf(child).StripCell?.ColumnSpan ?? 1;

  void ITableLayoutHost.SetColumnSpan(object child, int value) {
    var item = this.ItemOf(child);
    this.ChangeLayout(ref item.OwnStripCell.ColumnSpan, Math.Max(1, value));
  }

  int ITableLayoutHost.GetRowSpan(object child) => this.ItemOf(child).StripCell?.RowSpan ?? 1;

  void ITableLayoutHost.SetRowSpan(object child, int value) {
    var item = this.ItemOf(child);
    this.ChangeLayout(ref item.OwnStripCell.RowSpan, Math.Max(1, value));
  }
}
