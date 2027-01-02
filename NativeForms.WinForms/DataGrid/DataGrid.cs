using System.Collections;
using System.ComponentModel;
using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Brush = Hawkynt.NativeForms.WinForms.Drawing.Brush;
#if !NETFRAMEWORK // named for every file there
using Graphics = Hawkynt.NativeForms.WinForms.Drawing.Graphics;
#endif
using SolidBrush = Hawkynt.NativeForms.WinForms.Drawing.SolidBrush;
using StringAlignment = Hawkynt.NativeForms.WinForms.Drawing.StringAlignment;
using StringFormat = Hawkynt.NativeForms.WinForms.Drawing.StringFormat;
using StringFormatFlags = Hawkynt.NativeForms.WinForms.Drawing.StringFormatFlags;
using SystemColors = Hawkynt.NativeForms.WinForms.Drawing.SystemColors;

namespace Hawkynt.NativeForms.WinForms;

/// <summary>
/// The .NET Framework <c>DataGrid</c> over a <see cref="DataGridView"/> (#1135), for code that uses what only the original
/// had: the caption above the column headers, sorting as a switch of the whole grid, table styles that apply by the name of
/// the table shown, column classes that paint and edit their cells themselves, the current row shared with other controls
/// (<see cref="ListManager"/>) and the scroll hooks a class deriving from it overrides.
/// </summary>
/// <remarks>
/// The grid shows one table at a time (#1136): a row with relations expands to links, a link leads to the related rows, and
/// the row left shows above them until the user goes back.
/// </remarks>
[Hawkynt.NativeForms.ComponentModel.DesignerBrowsable(false)]
public partial class DataGrid : DataGridView, ISupportInitialize {
  /// <summary>The width of a column that sets none.</summary>
  internal const int DefaultPreferredColumnWidth = 75;

  private const int CaptionMargin = 3;
  private readonly DataGridTableStyle _own = new(true);
  private DataGridColumnStyle[] _columns = [];
  private CurrencyManager? _manager;
  private int _initializing;
  private bool _moving;
  private bool _rebuilding;

  /// <summary>An empty grid with a caption.</summary>
  public DataGrid() {
    this.TableStyles = new(this);
    this.AutoGenerateColumns = false;
    this.BorderStyle = BorderStyle.Fixed3D;
    this.DataSourceChanged += (_, _) => this.Rebind();
    this.DataMemberChanged += (_, _) => this.Rebind();
    this.BindingContextChanged += (_, _) => {
      this.Follow();
      this.FillRelated();
    };
    this.CurrentCellChanged += this.CurrentCellMoved;
    this.CurrentCellDirtyStateChanged += (_, _) => {
      if (this.IsCurrentCellDirty && this.EditingControl is { } editor)
        this.StartedEditing(editor);
    };
    base.Scroll += this.Scrolled;
    _own.DataGrid = this;
    this.Shown = _own;
    this.ApplyStyle();
  }

  // ---- the table and its style

  /// <summary>The styles of the tables the grid may show; the one named as the table shown applies.</summary>
  public GridTableStylesCollection TableStyles { get; }

  /// <summary>The style that applies: one of <see cref="TableStyles"/> or the grid's own.</summary>
  internal DataGridTableStyle Shown { get; private set; }

  /// <summary>Shows <paramref name="dataMember"/> of <paramref name="dataSource"/>.</summary>
  public void SetDataBinding(object? dataSource, string? dataMember) {
    ++_initializing;
    this.DataMember = string.Empty;
    this.DataSource = dataSource;
    this.DataMember = dataMember ?? string.Empty;
    --_initializing;
    this.Rebind();
  }

  /// <summary>The rows shown and which of them is current, shared with the other controls bound to the list.</summary>
  protected internal CurrencyManager? ListManager {
    get {
      this.Follow();
      return _manager;
    }
    set => throw new NotSupportedException("The list follows DataSource and DataMember.");
  }

  /// <summary>Takes up the list of the data source; a new one shows its rows.</summary>
  private void Follow() {
    if (_initializing > 0)
      return;

    CurrencyManager? manager = null;
    if (this.DataSource is { } source)
      try {
        // A data set without a table named is a list of one row, whose relations are its tables.
        manager = (this.DataMember.Length == 0 && source is IListSource { ContainsListCollection: true } tables
          ? this.BindingContext?[tables.GetList()]
          : this.BindingContext?[source, this.DataMember]) as CurrencyManager;
      } catch (ArgumentException) {
        // The member is not there yet: a table still to be added to its data set.
      }
    if (ReferenceEquals(manager, _manager))
      return;

    if (_manager is { } old) {
      old.PositionChanged -= this.PositionMoved;
      old.ListChanged -= this.ListChanged;
      old.MetaDataChanged -= this.MetaDataChanged;
    }

    _manager = manager;
    if (manager is null)
      return;
    manager.PositionChanged += this.PositionMoved;
    manager.ListChanged += this.ListChanged;
    manager.MetaDataChanged += this.MetaDataChanged;
    this.TakePosition();
  }

  private void Rebind() {
    if (_initializing > 0)
      return;
    this.EndSession(abort: true);
    this.ForgetWay();
    this.Follow();
    this.FillRelated();
    this.StylesChanged();
    this.TakePosition();
  }

  /// <summary>Shows the rows of a relation (<c>Customers.Orders</c>), which belong to the parent list's current one.</summary>
  private void FillRelated() {
    if (_manager is { } manager && (this.DataMember.Contains('.') || this.DataMember.Length > 0 && this.DataSource is not IListSource { ContainsListCollection: true }))
      this.Items.ReplaceAll(RowsOf(manager.List));
  }

  private static IEnumerable<object?> RowsOf(IList list) {
    foreach (var row in list)
      yield return row;
  }

  /// <summary>Holds binding back until <see cref="EndInit"/>.</summary>
  public void BeginInit() => ++_initializing;

  /// <summary>Binds after <see cref="BeginInit"/>.</summary>
  public void EndInit() {
    if (_initializing > 0 && --_initializing == 0)
      this.Rebind();
  }

  /// <summary>The fields of the table shown that get a column; a list of related rows gets a link instead.</summary>
  private List<PropertyDescriptor> Fields() {
    var fields = new List<PropertyDescriptor>();
    if (_manager is { } manager)
      foreach (PropertyDescriptor property in manager.GetItemProperties())
        if (property.IsBrowsable && !typeof(IList).IsAssignableFrom(property.PropertyType))
          fields.Add(property);
    return fields;
  }

  /// <summary>Shows the table with the style that applies now.</summary>
  internal void StylesChanged() {
    if (_initializing > 0 || _rebuilding)
      return;

    _rebuilding = true;
    try {
      this.EndSession(abort: true);
      this.Shown = (_manager is { } manager ? this.TableStyles[ListBindingHelper.GetListName(manager.List, null)] : null) ?? _own;
      var style = this.Shown;
      var fields = this.Fields();
      style.GridColumnStyles.Release(generatedOnly: true);
      if (style.GridColumnStyles.Count == 0)
        foreach (var field in fields) {
          var made = this.CreateGridColumn(field, true);
          made.MappingName = field.Name;
          made.HeaderText = field.Name;
          style.GridColumnStyles.AddGenerated(made);
        }

      var shown = new List<DataGridColumnStyle>();
      foreach (DataGridColumnStyle column in style.GridColumnStyles)
        if (fields.Find(field => string.Equals(field.Name, column.MappingName, StringComparison.OrdinalIgnoreCase)) is { } property) {
          column.Attach(property);
          shown.Add(column);
        }

      this.CellPainting -= this.PaintCustomCell;
      this.Columns.Clear();
      _columns = [.. shown];
      foreach (var column in _columns)
        this.Columns.Add(column.Column);
      if (Array.Exists(_columns, static column => column.IsCustom))
        this.CellPainting += this.PaintCustomCell;
      this.FindRelations();
      this.ApplyStyle();
    } finally {
      _rebuilding = false;
    }
  }

  /// <summary>Gives the grid the colours, sizes and switches of the style that applies.</summary>
  internal void ApplyStyle() {
    var style = this.Shown;
    this.RemeasureRelations();
    this.DefaultCellStyle = this.DefaultCellStyle with {
      BackColor = style.BackColorSet,
      ForeColor = style.ForeColorSet,
      SelectionBackColor = style.SelectionBackColorSet,
      SelectionForeColor = style.SelectionForeColorSet,
    };
    this.AlternatingRowsDefaultCellStyle = this.AlternatingRowsDefaultCellStyle with { BackColor = style.AlternatingBackColorSet };
    base.GridColor = style.GridLineColorSet;
    base.ShowGridLines = style.GridLineStyle != DataGridLineStyle.None;
    this.ShowRowHeaders = style.RowHeadersVisible;
    base.RowHeaderWidth = this.LogicalToDevice(style.RowHeaderWidth);

    var caption = this.BandHeight;
    this.EnableHeadersVisualStyles = style.HeaderBackColorSet.IsEmpty && style.HeaderForeColorSet.IsEmpty;
    this.ColumnHeaderDefaultCellStyle = this.ColumnHeaderDefaultCellStyle with {
      BackColor = style.HeaderBackColorSet,
      ForeColor = style.HeaderForeColorSet,
      Font = style.HeaderFontSet,
      Padding = new(0, caption, 0, 0),
    };
    // The caption and the parent rows lie over the top of the header row, which is there for them alone when the headers are hidden.
    this.ShowColumnHeaders = style.ColumnHeadersVisible || caption > 0;
    this.ColumnHeaderHeight = caption + (style.ColumnHeadersVisible ? Math.Max(this.LogicalToDevice(20), this.LineHeight(style.HeaderFont) + 6) : 0);

    var height = this.LogicalToDevice(style.PreferredRowHeight);
    var sorts = style.AllowSorting && _manager?.List is IBindingList { SupportsSorting: true };
    foreach (var column in _columns) {
      height = Math.Max(height, column.GetMinimumHeight());
      column.ApplyWidth();
      column.ApplyReadOnly();
      column.Column.SortMode = sorts ? DataGridViewColumnSortMode.Automatic : DataGridViewColumnSortMode.NotSortable;
    }

    this.RowHeight = height;
    this.Invalidate();
  }

  /// <summary>Makes the column of a field no column names: a check column for a <c>bool</c>, else a text column.</summary>
  protected virtual DataGridColumnStyle CreateGridColumn(PropertyDescriptor prop) => this.CreateGridColumn(prop, false);

  /// <summary>Makes the column of a field no column names, one the grid shows by itself or not.</summary>
  protected virtual DataGridColumnStyle CreateGridColumn(PropertyDescriptor prop, bool isDefault) {
    ArgumentNullException.ThrowIfNull(prop);
    return prop.PropertyType == typeof(bool) ? new DataGridBoolColumn(prop, isDefault) : new DataGridTextBoxColumn(prop, isDefault);
  }

  // ---- the rows and the current one

  private void ListChanged(object? sender, ListChangedEventArgs e) {
    if (_manager is not { } manager)
      return;

    if (!(this.DataSource is BindingSource && this.DataMember.Length == 0)) {
      if (e.ListChangedType == ListChangedType.ItemChanged && e.NewIndex >= 0 && e.NewIndex < this.Items.Count && manager.Count == this.Items.Count)
        this.Items[e.NewIndex] = manager.List[e.NewIndex];
      else
        this.Items.ReplaceAll(RowsOf(manager.List));
    }

    if (e.ListChangedType is ListChangedType.Reset && !this.ShowsFields())
      this.StylesChanged();
    if (e.ListChangedType is ListChangedType.Reset or ListChangedType.ItemDeleted)
      this.ForgetGoneRows();
    this.TakePosition();
  }

  /// <summary>A table, a column or a relation came to the data set or went: the columns and the links are made anew.</summary>
  private void MetaDataChanged(object? sender, EventArgs e) => this.StylesChanged();

  /// <summary>Whether the columns shown are those of the list's fields still.</summary>
  private bool ShowsFields() {
    var fields = this.Fields();
    return Array.TrueForAll(_columns, column => fields.Exists(field => field.Name == column.PropertyDescriptor?.Name))
        && (_columns.Length == fields.Count || !Array.Exists(_columns, static column => column.IsGenerated))
        && (_columns.Length > 0 || fields.Count == 0);
  }

  private void PositionMoved(object? sender, EventArgs e) => this.TakePosition();

  /// <summary>Makes the list's current row the grid's.</summary>
  private void TakePosition() {
    if (_moving || _manager is not { } manager)
      return;

    _moving = true;
    try {
      if (manager.Position < this.Items.Count)
        this.SelectedRowIndex = manager.Position;
    } finally {
      _moving = false;
    }
  }

  /// <summary>The current row, -1 without one.</summary>
  public int CurrentRowIndex {
    get => this.ListManager is { } manager ? manager.Position : -1;
    set {
      if (this.ListManager is { } manager)
        this.SelectedRowIndex = Math.Clamp(value, -1, manager.Count - 1);
    }
  }

  /// <summary>The current cell.</summary>
  public new DataGridCell CurrentCell {
    get => new(Math.Max(0, this.SelectedRowIndex), Math.Max(0, this.CurrentColumnIndex));
    set {
      if (this.Columns.Count == 0 || this.Items.Count == 0)
        return;
      this.SelectedRowIndex = Math.Clamp(value.RowNumber, 0, this.Items.Count - 1);
      this.CurrentColumnIndex = Math.Clamp(value.ColumnNumber, 0, this.Columns.Count - 1);
    }
  }

  /// <summary>The value of a cell.</summary>
  public new object? this[int rowIndex, int columnIndex] {
    get => this.StyleAt(columnIndex).GetColumnValueAtRow(this.CheckedManager(rowIndex), rowIndex);
    set {
      this.StyleAt(columnIndex).SetColumnValueAtRow(this.CheckedManager(rowIndex), rowIndex, value);
      this.Invalidate();
    }
  }

  /// <summary>The value of a cell.</summary>
  public object? this[DataGridCell cell] {
    get => this[cell.RowNumber, cell.ColumnNumber];
    set => this[cell.RowNumber, cell.ColumnNumber] = value;
  }

  private DataGridColumnStyle StyleAt(int columnIndex)
    => columnIndex >= 0 && columnIndex < _columns.Length ? _columns[columnIndex] : throw new ArgumentOutOfRangeException(nameof(columnIndex));

  private CurrencyManager CheckedManager(int rowIndex)
    => this.ListManager is { } manager && rowIndex >= 0 && rowIndex < manager.Count ? manager : throw new ArgumentOutOfRangeException(nameof(rowIndex));

  /// <summary>Selects a row beside those selected already.</summary>
  public void Select(int row) {
    this.MultiSelect = true;
    this.Rows[row].Selected = true;
  }

  /// <summary>Whether a row is selected as a whole.</summary>
  public bool IsSelected(int row) => row >= 0 && row < this.Rows.Count && this.Rows[row].Selected;

  /// <summary>Takes a row out of the selection.</summary>
  public void UnSelect(int row) {
    if (this.IsSelected(row))
      this.Rows[row].Selected = false;
  }

  /// <summary>Leaves no row selected.</summary>
  protected void ResetSelection() {
    for (var row = 0; row < this.Rows.Count; ++row)
      this.UnSelect(row);
  }

  // ---- editing

  /// <summary>The column editing itself, <see langword="null"/> while none does; the grid's own editing is not listed here.</summary>
  private DataGridColumnStyle? _session;
  private int _sessionRow;
  private int _sessionColumn;
  private bool _busy;

  private void CurrentCellMoved(object? sender, EventArgs e) {
    if (_rebuilding)
      return;

    if (_session is not null && !_busy && (this.SelectedRowIndex != _sessionRow || this.CurrentColumnIndex != _sessionColumn) && !this.StoreOnTheWay()) {
      // The value was refused: the cell stays current.
      _busy = true;
      this.CurrentCell = new(_sessionRow, _sessionColumn);
      _busy = false;
      return;
    }

    if (!_moving && _manager is { } manager && this.SelectedRowIndex is var row and >= 0 && row < manager.Count && manager.Position != row) {
      _moving = true;
      try {
        manager.Position = row;
      } finally {
        _moving = false;
      }
    }

    if (!_moving && !_busy)
      this.StartSession(null);
  }

  /// <summary>Stores the value of the cell just left; the list telling of it does not take the grid back to its row.</summary>
  private bool StoreOnTheWay() {
    var was = _moving;
    _moving = true;
    try {
      return this.EndSession(abort: false);
    } finally {
      _moving = was;
    }
  }

  /// <summary>Has the current cell's column edit, when its class edits itself.</summary>
  private void StartSession(string? displayText) {
    if (_session is not null || _busy || !this.IsHandleCreated || _manager is not { } manager)
      return;

    var (row, column) = (this.SelectedRowIndex, this.CurrentColumnIndex);
    if (row < 0 || row >= manager.Count || column < 0 || column >= _columns.Length || _columns[column] is not { IsCustom: true } style)
      return;

    _busy = true;
    try {
      var bounds = this.GetCellBounds(row, column);
      (_session, _sessionRow, _sessionColumn) = (style, row, column);
      style.Edit(manager, row, this.Inside(bounds), style.IsReadOnly, displayText, !bounds.IsEmpty);
    } finally {
      _busy = false;
    }
  }

  /// <summary>Has the column that edits store its value or give it up; <see langword="false"/> when it refuses the value.</summary>
  private bool EndSession(bool abort) {
    if (_session is not { } style || _busy)
      return true;

    _busy = true;
    try {
      // The focus comes back before the editor hides, so it does not wander off to another control.
      if (this.ContainsFocus && !this.Focused)
        this.Focus();
      if (abort || _manager is not { } manager || _sessionRow >= manager.Count)
        style.Abort(_sessionRow);
      else if (!style.Commit(manager, _sessionRow))
        return false;
      style.ConcedeFocus();
      _session = null;
      return true;
    } finally {
      _busy = false;
    }
  }

  /// <summary>Starts editing a cell; <see langword="false"/> when it is read-only.</summary>
  public bool BeginEdit(DataGridColumnStyle gridColumn, int rowNumber) {
    ArgumentNullException.ThrowIfNull(gridColumn);
    var column = Array.IndexOf(_columns, gridColumn);
    if (column < 0 || rowNumber < 0 || rowNumber >= this.Items.Count || gridColumn.IsReadOnly)
      return false;

    this.CurrentCell = new(rowNumber, column);
    if (!gridColumn.IsCustom)
      return this.BeginEdit(rowNumber, column);
    this.StartSession(null);
    return ReferenceEquals(_session, gridColumn);
  }

  /// <summary>Ends editing, storing the value or not; <see langword="false"/> when it is refused.</summary>
  public bool EndEdit(DataGridColumnStyle gridColumn, int rowNumber, bool shouldAbort) {
    if (_session is not null)
      return this.EndSession(shouldAbort);
    if (!shouldAbort)
      return this.EndEdit();
    this.CancelEdit();
    return true;
  }

  /// <summary>Gives up the value the cell being edited holds.</summary>
  protected virtual void CancelEditing() {
    if (_session is not null)
      this.EndSession(true);
    else
      this.CancelEdit();
  }

  /// <summary>Reports an editor the user began to change, from the grid's own editing and from the columns.</summary>
  internal void StartedEditing(Control editor) => this.ColumnStartedEditing(editor);

  /// <summary>The user began to edit in <paramref name="editingControl"/>.</summary>
  protected internal virtual void ColumnStartedEditing(Control editingControl) {
    ArgumentNullException.ThrowIfNull(editingControl);
    this.ColumnStartedEditing(editingControl.Bounds);
  }

  /// <summary>The user began to edit the cell at <paramref name="bounds"/>.</summary>
  protected internal virtual void ColumnStartedEditing(Rectangle bounds) { }

  /// <inheritdoc/>
  protected override void OnEnter(EventArgs e) {
    base.OnEnter(e);
    this.StartSession(null);
  }

  /// <inheritdoc/>
  protected override void OnLeave(EventArgs e) {
    // Handing the focus to a column's editor, or taking it back, is no leaving.
    if (_busy || this.Focused)
      return;
    this.EndSession(abort: false);
    base.OnLeave(e);
  }

  /// <inheritdoc/>
  protected override void OnKeyDown(KeyEventArgs e) {
    if (this.ProcessGridKey(e))
      e.Handled = true;
  }

  /// <summary>A key pressed in a column's editor that belongs to the grid.</summary>
  internal bool EditorKey(KeyEventArgs e)
    => (e.KeyCode is Keys.Enter or Keys.Tab or Keys.Escape or Keys.Up or Keys.Down or Keys.PageUp or Keys.PageDown || (e.KeyCode == Keys.D0 && e.Control) || IsNavigationKey(e))
       && this.ProcessGridKey(e);

  /// <summary>Handles a key as the grid does: moving, editing and copying; <see langword="false"/> when the key means nothing to it.</summary>
  protected bool ProcessGridKey(KeyEventArgs ke) {
    ArgumentNullException.ThrowIfNull(ke);
    if (!this.IsEditing) {
      if (this.ProcessRelationKey(ke))
        return true;

      switch (ke.KeyCode) {
        case Keys.Escape when _session is not null:
          this.EndSession(abort: true);
          this.StartSession(null);
          return true;
        case Keys.D0 when ke.Control && _session is { } style:
          style.EnterNullValue();
          return true;
        case Keys.Enter when this.SelectedRowIndex >= 0 && !ke.Control:
          if (this.SelectedRowIndex < this.Items.Count - 1)
            this.SelectedRowIndex += 1;
          else {
            this.EndSession(abort: false);
            this.StartSession(null);
          }
          return true;
      }
    }

    base.OnKeyDown(ke);
    return ke.Handled;
  }

  /// <summary>Moves by the Tab key; <see langword="false"/> when the key leaves the grid.</summary>
  protected bool ProcessTabKey(Keys keyData) {
    var e = new KeyEventArgs(Keys.Tab, (keyData & Keys.Shift) != 0 ? KeyModifiers.Shift : KeyModifiers.None);
    if (this.ProcessRelationKey(e))
      return true;
    base.OnKeyDown(e);
    return e.Handled;
  }

  // ---- painting

  /// <summary>The height of a line of the grid's text.</summary>
  internal int TextHeight => this.LineHeight(this.Font);

  private int LineHeight(Font font) => this.LogicalToDevice(font.Height);

  /// <summary>The colour behind a cell painted without brushes.</summary>
  internal Color CellBackColor => this.Shown.BackColor;

  /// <summary>The text colour of a cell painted without brushes.</summary>
  internal Color CellForeColor => this.Shown.ForeColor;

  private Graphics? _graphics;
  private IGraphics? _surface;
  private SolidBrush? _back;
  private SolidBrush? _fore;

  /// <summary>A cell without its lines, as the columns paint and edit it.</summary>
  private Rectangle Inside(Rectangle cell) => this.ShowGridLines && cell is { Width: > 0, Height: > 0 } ? new(cell.X, cell.Y, cell.Width - 1, cell.Height - 1) : cell;

  private void PaintCustomCell(object? sender, DataGridViewCellPaintingEventArgs e) {
    if (e.RowIndex < 0 || e.ColumnIndex < 0 || e.ColumnIndex >= _columns.Length || _columns[e.ColumnIndex] is not { IsCustom: true } style
        || _manager is not { } manager || e.RowIndex >= manager.Count)
      return;

    var selected = (e.State & DataGridViewElementStates.Selected) != 0 && this.IsSelected(e.RowIndex);
    var table = this.Shown;
    var back = selected ? table.SelectionBackColor : this.IsAlternate(e.RowIndex) ? table.AlternatingBackColor : table.BackColor;
    style.Paint(this.CompatGraphics(e.Graphics), this.Inside(e.CellBounds), manager, e.RowIndex,
      BrushOf(ref _back, back), BrushOf(ref _fore, selected ? table.SelectionForeColor : table.ForeColor), this.RightToLeft == RightToLeft.Yes);
    e.Handled = true;
  }

  /// <summary>The package's graphics over a surface, kept while the surface stays the same.</summary>
  private Graphics CompatGraphics(IGraphics surface) {
    if (_graphics is not null && ReferenceEquals(_surface, surface))
      return _graphics;
    _graphics?.Dispose();
    return _graphics = new(_surface = surface);
  }

  private bool IsAlternate(int row) => (row & 1) != 0 && !this.Shown.AlternatingBackColorSet.IsEmpty;

  /// <summary>The brush kept for a colour, so that painting makes none.</summary>
  private static Brush BrushOf(ref SolidBrush? brush, Color color) {
    if (brush is null || brush.Color != color)
      brush = new(color);
    return brush;
  }

  private static readonly StringFormat[] _formats = new StringFormat[3];

  /// <summary>Draws the text of a cell on one line, from its middle.</summary>
  internal static void DrawCellText(Graphics g, string text, Font font, Brush brush, Rectangle bounds, ContentAlignment alignment) {
    var index = alignment switch { ContentAlignment.MiddleCenter => 1, ContentAlignment.MiddleRight => 2, _ => 0 };
    var format = _formats[index] ??= new(StringFormatFlags.NoWrap) {
      Alignment = index switch { 1 => StringAlignment.Center, 2 => StringAlignment.Far, _ => StringAlignment.Near },
      LineAlignment = StringAlignment.Center,
    };
    g.DrawString(text, font, brush, bounds, format);
  }

  /// <inheritdoc/>
  protected override void OnPaint(PaintEventArgs e) {
    ArgumentNullException.ThrowIfNull(e);
    this.Follow();
    base.OnPaint(e);
    this.PaintParentRows(e.Graphics);
    if (this.CaptionHeight is not (> 0 and var height))
      return;

    var bounds = new Rectangle(0, 0, this.Width, height);
    e.Graphics.FillRectangle(this.CaptionBackColor, bounds);
    var end = this.HasBackButton ? this.CaptionButton(back: true).X : this.HasDetailsButton ? this.CaptionButton(back: false).X : bounds.Right;
    e.Graphics.PushClip(bounds with { Width = Math.Max(0, end) });
    e.Graphics.DrawText(this.CaptionText, this.CaptionFont, this.CaptionForeColor, Rectangle.Inflate(bounds, -CaptionMargin, 0), ContentAlignment.MiddleLeft);
    e.Graphics.PopClip();
    this.PaintCaptionButtons(e.Graphics);
  }
}
