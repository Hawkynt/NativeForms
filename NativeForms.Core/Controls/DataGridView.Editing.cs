using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

// The WinForms editing pipeline around a cell edit (#449): formatting on the way to the screen, parsing,
// value-changed and validated on the way back, data errors, the editor hand-over, the current cell,
// Tab between cells, the editing pencil and the error glyphs. The events live in the control's sparse
// event list and the settings in one lazily made part, so a grid that uses none of it pays nothing.
public partial class DataGridView {
  private static readonly object _cellFormattingEvent = new();
  private static readonly object _cellParsingEvent = new();
  private static readonly object _cellValueChangedEvent = new();
  private static readonly object _cellValidatedEvent = new();
  private static readonly object _dataErrorEvent = new();
  private static readonly object _editingControlShowingEvent = new();
  private static readonly object _currentCellChangedEvent = new();
  private static readonly object _cellErrorTextNeededEvent = new();
  private static readonly object _rowErrorTextNeededEvent = new();

  /// <summary>The pipeline's settings and reusable paint-path arguments, made on first use.</summary>
  private sealed class PipelineState {
    /// <summary>The comparer <see cref="Sort(System.Collections.IComparer)"/> orders the rows by, until a column sorts.</summary>
    public System.Collections.IComparer? RowComparer;
    public DataGridViewRowHeightInfoNeededEventArgs? RowHeightInfo;
    public bool HideEditingIcon;
    public bool HideCellErrors;
    public bool HideRowErrors;
    public bool StandardTab;
    public Func<object?, string?>? RowErrorTextSelector;

    // The current cell last reported through CurrentCellChanged.
    public int ReportedRow = -1;
    public int ReportedColumn = -1;

    // Raised once per painted cell or row while subscribed, so one instance each serves every raise.
    public DataGridViewCellFormattingEventArgs? PaintFormatting;
    public DataGridViewCellErrorTextNeededEventArgs? CellError;
    public DataGridViewRowErrorTextNeededEventArgs? RowError;
    public DataGridViewCellPaintingEventArgs? CellPainting;
    public DataGridViewCellValueEventArgs? CellValue;
    public DataGridViewRowPrePaintEventArgs? RowPrePaint;
    public DataGridViewRowPostPaintEventArgs? RowPostPaint;

    // The area the paint under way redraws, the paint events' ClipBounds; set only while one of them is handled.
    public Rectangle PaintClip;

    // Asked once per row a paint visits while RetrieveVirtualRow serves the rows; a handler that asks for another row
    // while it serves one gets an instance of its own.
    public RetrieveVirtualRowEventArgs? VirtualRowProbe;
    public bool VirtualRowProbeBusy;

    // What has been typed into the open combo popup, for AutoComplete.
    public string? ComboTyped;

    // The editing control a combo cell's edit hands out, while one edits; the popup picks, the control follows.
    public DataGridViewComboBoxEditingControl? ComboEditor;

    // What each row of the paint under way paints, in the order the paint visits them, while RowPrePaint is handled.
    public List<DataGridViewPaintParts>? RowParts;
  }

  private PipelineState? _pipeline;

  private PipelineState Pipeline => _pipeline ??= new();

  /// <summary>The edge of the error glyph a cell or row header shows, before scaling.</summary>
  private const int _ErrorGlyphSize = 12;

  /// <summary>Whether the row header of the edited row shows a pencil instead of the current-row marker
  /// while a cell edits. Defaults to <see langword="true"/>.</summary>
  public bool ShowEditingIcon {
    get => !(_pipeline?.HideEditingIcon ?? false);
    set {
      if (value == this.ShowEditingIcon)
        return;

      this.Pipeline.HideEditingIcon = !value;
      this.Invalidate();
    }
  }

  /// <summary>Whether a cell with error text (<see cref="DataGridViewColumn.ErrorTextSelector"/>,
  /// <see cref="CellErrorTextNeeded"/>) shows the error glyph and the text as its tooltip. Defaults to
  /// <see langword="true"/>.</summary>
  public bool ShowCellErrors {
    get => !(_pipeline?.HideCellErrors ?? false);
    set {
      if (value == this.ShowCellErrors)
        return;

      this.Pipeline.HideCellErrors = !value;
      this.Invalidate();
    }
  }

  /// <summary>Whether a row with error text (<see cref="RowErrorTextSelector"/>, <see cref="RowErrorTextNeeded"/>)
  /// shows the error glyph in its row header. Defaults to <see langword="true"/>.</summary>
  public bool ShowRowErrors {
    get => !(_pipeline?.HideRowErrors ?? false);
    set {
      if (value == this.ShowRowErrors)
        return;

      this.Pipeline.HideRowErrors = !value;
      this.Invalidate();
    }
  }

  /// <summary>
  /// Whether Tab moves the focus to the next control rather than to the next cell. Off (the default), Tab and
  /// Shift+Tab walk the cells in display order, wrapping over the row edges, and leave the grid only past its
  /// last (or before its first) cell; while a cell edits, Tab always commits and moves to the next editable cell.
  /// </summary>
  public bool StandardTab {
    get => _pipeline?.StandardTab ?? false;
    set {
      if (value != this.StandardTab)
        this.Pipeline.StandardTab = value;
    }
  }

  /// <summary>The error text of a row item, shown as the glyph in its row header; <see langword="null"/> or
  /// empty for none. Runs on the paint path: return a cached string, capture nothing.</summary>
  public Func<object?, string?>? RowErrorTextSelector {
    get => _pipeline?.RowErrorTextSelector;
    set {
      if (value == _pipeline?.RowErrorTextSelector)
        return;

      this.Pipeline.RowErrorTextSelector = value;
      this.Invalidate();
    }
  }

  /// <summary>The current cell as (column, row): <see cref="CurrentColumnIndex"/> and
  /// <see cref="SelectedRowIndex"/>, or (-1, -1) without a current row.</summary>
  public Point CurrentCellAddress => _selectedRowIndex < 0 || _columns.Count == 0
      ? new(-1, -1)
      : new(Math.Min(_currentColumnIndex, _columns.Count - 1), _selectedRowIndex);

  /// <summary>
  /// Raised for a cell's value on its way to the screen: when its text is formatted (shown, copied, measured,
  /// filtered — once until the row changes) and when it is painted. A handler can replace the value and
  /// change the style; see <see cref="DataGridViewCellFormattingEventArgs"/>.
  /// </summary>
  public event EventHandler<DataGridViewCellFormattingEventArgs>? CellFormatting {
    add {
      this.AddHandler(_cellFormattingEvent, value);
      this.InvalidateDisplayText();
      this.Invalidate();
    }
    remove {
      this.RemoveHandler(_cellFormattingEvent, value);
      this.InvalidateDisplayText();
      this.Invalidate();
    }
  }

  /// <summary>Raised after <see cref="CellValidating"/> accepted the text of a text or masked-text edit, before
  /// it is stored; see <see cref="DataGridViewCellParsingEventArgs"/>.</summary>
  public event EventHandler<DataGridViewCellParsingEventArgs>? CellParsing {
    add => this.AddHandler(_cellParsingEvent, value);
    remove => this.RemoveHandler(_cellParsingEvent, value);
  }

  /// <summary>Raised after the user changed a cell's value: an edit was stored, a check cell toggled, a choice
  /// or a colour picked, or a cell pasted.</summary>
  public event EventHandler<DataGridViewCellEventArgs>? CellValueChanged {
    add => this.AddHandler(_cellValueChangedEvent, value);
    remove => this.RemoveHandler(_cellValueChangedEvent, value);
  }

  /// <summary>Raised after an edit passed <see cref="CellValidating"/> and was stored, before
  /// <see cref="CellEndEdit"/>.</summary>
  public event EventHandler<DataGridViewCellEventArgs>? CellValidated {
    add => this.AddHandler(_cellValidatedEvent, value);
    remove => this.RemoveHandler(_cellValidatedEvent, value);
  }

  /// <summary>Raised when a column's setter throws while an edit is stored; see
  /// <see cref="DataGridViewDataErrorEventArgs"/>. Without a handler the exception propagates.</summary>
  public event EventHandler<DataGridViewDataErrorEventArgs>? DataError {
    add => this.AddHandler(_dataErrorEvent, value);
    remove => this.RemoveHandler(_dataErrorEvent, value);
  }

  /// <summary>Raised when a hosted editor has been set up over the edited cell, before the user types.</summary>
  public event EventHandler<DataGridViewEditingControlShowingEventArgs>? EditingControlShowing {
    add => this.AddHandler(_editingControlShowingEvent, value);
    remove => this.RemoveHandler(_editingControlShowingEvent, value);
  }

  /// <summary>Raised when the current cell (<see cref="CurrentCellAddress"/>) moved to another row or column.</summary>
  public event EventHandler? CurrentCellChanged {
    add {
      if (this.GetHandler(_currentCellChangedEvent) is null) {
        var address = this.CurrentCellAddress;
        this.Pipeline.ReportedColumn = address.X;
        this.Pipeline.ReportedRow = address.Y;
      }

      this.AddHandler(_currentCellChangedEvent, value);
    }
    remove => this.RemoveHandler(_currentCellChangedEvent, value);
  }

  /// <summary>Raised when a cell's error text is needed (painting, tooltip, <see cref="GetCellErrorText"/>);
  /// a handler supplies or overrides it.</summary>
  public event EventHandler<DataGridViewCellErrorTextNeededEventArgs>? CellErrorTextNeeded {
    add {
      this.AddHandler(_cellErrorTextNeededEvent, value);
      this.Invalidate();
    }
    remove {
      this.RemoveHandler(_cellErrorTextNeededEvent, value);
      this.Invalidate();
    }
  }

  /// <summary>Raised when a row's error text is needed (painting, <see cref="GetRowErrorText"/>); a handler
  /// supplies or overrides it.</summary>
  public event EventHandler<DataGridViewRowErrorTextNeededEventArgs>? RowErrorTextNeeded {
    add {
      this.AddHandler(_rowErrorTextNeededEvent, value);
      this.Invalidate();
    }
    remove {
      this.RemoveHandler(_rowErrorTextNeededEvent, value);
      this.Invalidate();
    }
  }

  /// <summary>Raises <see cref="CellFormatting"/>.</summary>
  protected virtual void OnCellFormatting(DataGridViewCellFormattingEventArgs e)
      => (this.GetHandler(_cellFormattingEvent) as EventHandler<DataGridViewCellFormattingEventArgs>)?.Invoke(this, e);

  /// <summary>Raises <see cref="CellParsing"/>.</summary>
  protected virtual void OnCellParsing(DataGridViewCellParsingEventArgs e)
      => (this.GetHandler(_cellParsingEvent) as EventHandler<DataGridViewCellParsingEventArgs>)?.Invoke(this, e);

  /// <summary>Raises <see cref="CellValueChanged"/>.</summary>
  protected virtual void OnCellValueChanged(DataGridViewCellEventArgs e)
      => (this.GetHandler(_cellValueChangedEvent) as EventHandler<DataGridViewCellEventArgs>)?.Invoke(this, e);

  /// <summary>Raises <see cref="CellValidated"/>.</summary>
  protected virtual void OnCellValidated(DataGridViewCellEventArgs e)
      => (this.GetHandler(_cellValidatedEvent) as EventHandler<DataGridViewCellEventArgs>)?.Invoke(this, e);

  /// <summary>Raises <see cref="DataError"/>.</summary>
  protected virtual void OnDataError(DataGridViewDataErrorEventArgs e)
      => (this.GetHandler(_dataErrorEvent) as EventHandler<DataGridViewDataErrorEventArgs>)?.Invoke(this, e);

  /// <summary>Raises <see cref="EditingControlShowing"/>.</summary>
  protected virtual void OnEditingControlShowing(DataGridViewEditingControlShowingEventArgs e)
      => (this.GetHandler(_editingControlShowingEvent) as EventHandler<DataGridViewEditingControlShowingEventArgs>)?.Invoke(this, e);

  /// <summary>Raises <see cref="CurrentCellChanged"/>.</summary>
  protected virtual void OnCurrentCellChanged(EventArgs e) => this.RaiseEvent(_currentCellChangedEvent, e);

  /// <summary>Raises <see cref="CellErrorTextNeeded"/>.</summary>
  protected virtual void OnCellErrorTextNeeded(DataGridViewCellErrorTextNeededEventArgs e)
      => (this.GetHandler(_cellErrorTextNeededEvent) as EventHandler<DataGridViewCellErrorTextNeededEventArgs>)?.Invoke(this, e);

  /// <summary>Raises <see cref="RowErrorTextNeeded"/>.</summary>
  protected virtual void OnRowErrorTextNeeded(DataGridViewRowErrorTextNeededEventArgs e)
      => (this.GetHandler(_rowErrorTextNeededEvent) as EventHandler<DataGridViewRowErrorTextNeededEventArgs>)?.Invoke(this, e);

  /// <summary>The error text of a cell, empty for none. Indices are model (Items/Columns) indices.</summary>
  public string GetCellErrorText(int rowIndex, int columnIndex) {
    if (rowIndex < 0 || rowIndex >= this.RowSourceCount || columnIndex < 0 || columnIndex >= _columns.Count)
      return string.Empty;

    return this.CellErrorText(_columns[columnIndex], this.GetRowItem(rowIndex), rowIndex, columnIndex);
  }

  /// <summary>The error text of a row, empty for none. The index is a model (Items) index.</summary>
  public string GetRowErrorText(int rowIndex) {
    if (rowIndex < 0 || rowIndex >= this.RowSourceCount)
      return string.Empty;

    return this.RowErrorText(this.GetRowItem(rowIndex), rowIndex);
  }

  /// <summary>Whether a column's cells may carry error text at all, so the paint path asks nothing otherwise.</summary>
  private bool MayHaveCellErrors(DataGridViewColumn column)
      => column.ErrorTextSelector is not null || this.GetHandler(_cellErrorTextNeededEvent) is not null || (_rowState?.AnyCellSettings ?? false);

  /// <summary>Whether rows may carry error text at all.</summary>
  private bool MayHaveRowErrors => _pipeline?.RowErrorTextSelector is not null || this.GetHandler(_rowErrorTextNeededEvent) is not null
      || (_rowState?.AnyErrorText ?? false);

  private string CellErrorText(DataGridViewColumn column, object? item, int rowIndex, int columnIndex) {
    var text = this.OwnCellErrorText(column, item) ?? column.ErrorTextSelector?.Invoke(item);
    if (this.GetHandler(_cellErrorTextNeededEvent) is null)
      return text ?? string.Empty;

    var e = this.Pipeline.CellError ??= new(columnIndex, rowIndex, text);
    e.Reset(columnIndex, rowIndex, text);
    this.OnCellErrorTextNeeded(e);
    return e.ErrorText;
  }

  private string RowErrorText(object? item, int rowIndex) {
    var text = this.OwnRowErrorText(item) ?? _pipeline?.RowErrorTextSelector?.Invoke(item);
    if (this.GetHandler(_rowErrorTextNeededEvent) is null)
      return text ?? string.Empty;

    var e = this.Pipeline.RowError ??= new(rowIndex, text);
    e.Reset(rowIndex, text);
    this.OnRowErrorTextNeeded(e);
    return e.ErrorText;
  }

  /// <summary>The error glyph of a cell or row header, right-aligned and vertically centred in <paramref name="host"/>.</summary>
  private void PaintErrorGlyph(IGraphics g, Rectangle host) {
    var size = Math.Min(this.LogicalToDevice(_ErrorGlyphSize), Math.Max(0, host.Height - 4));
    if (size <= 0 || host.Width < size + 4)
      return;

    ErrorProviderIcon.PaintStandardIcon(g, new Rectangle(host.Right - size - 3, host.Y + ((host.Height - size) / 2), size, size));
  }

  /// <summary>The row-header pencil of the edited row: a slanted body with its point at the lower left.</summary>
  private static void PaintEditingPencil(IGraphics g, Color color, Rectangle bounds) {
    var cx = bounds.X + (bounds.Width / 2);
    var cy = bounds.Y + (bounds.Height / 2);
    ReadOnlySpan<Point> body = [new(cx - 4, cy + 5), new(cx - 5, cy + 2), new(cx + 2, cy - 5), new(cx + 5, cy - 2), new(cx - 2, cy + 5)];
    g.FillPolygon(color, body);
  }

  /// <summary>Moves the current cell to another column and reports the move.</summary>
  private void SetCurrentColumn(int columnIndex) {
    _currentColumnIndex = Math.Max(0, columnIndex);
    this.ReportCurrentCell();
  }

  /// <summary>Raises <see cref="CurrentCellChanged"/> when the current cell is not the one last reported.
  /// Costs one handler lookup while nobody listens.</summary>
  private void ReportCurrentCell() {
    if (!this.ListensToCurrentCell)
      return;

    var state = this.Pipeline;
    var address = this.CurrentCellAddress;
    if (address.X == state.ReportedColumn && address.Y == state.ReportedRow)
      return;

    var from = new Point(state.ReportedColumn, state.ReportedRow);
    state.ReportedColumn = address.X;
    state.ReportedRow = address.Y;
    this.ReportCellMove(from, address);
    if (this.GetHandler(_currentCellChangedEvent) is not null)
      this.OnCurrentCellChanged(EventArgs.Empty);
  }

  /// <summary>The text a cell shows after <see cref="CellFormatting"/>, or <see langword="null"/> while nobody
  /// listens; <paramref name="value"/> and <paramref name="style"/> come back as the handlers left them.</summary>
  private string? FormatThroughEvent(DataGridViewColumn column, int modelIndex, ref object? value, ref DataGridViewCellStyle style) {
    if (this.GetHandler(_cellFormattingEvent) is null)
      return null;

    var e = new DataGridViewCellFormattingEventArgs(_columns.IndexOf(column), modelIndex, value, style);
    this.OnCellFormatting(e);
    if (e.FormattingApplied)
      return e.Value?.ToString() ?? string.Empty;

    value = e.Value;
    style = e.CellStyle;
    return null;
  }

  /// <summary>The style a cell is painted with after <see cref="CellFormatting"/>, through the one reused
  /// argument instance, so the paint path allocates nothing for it.</summary>
  private DataGridViewCellStyle FormatStyleForPaint(DataGridViewColumn column, object? item, int modelIndex, in DataGridViewCellStyle style) {
    if (this.GetHandler(_cellFormattingEvent) is null)
      return style;

    var e = this.Pipeline.PaintFormatting ??= new(0, 0, null, default);
    e.Reset(_columns.IndexOf(column), modelIndex, this.CellValue(column, item), style);
    this.OnCellFormatting(e);
    return e.CellStyle;
  }

  /// <summary>
  /// Stores the text of a text or masked-text edit: <see cref="CellParsing"/> first, asking for the column's
  /// <see cref="DataGridViewColumn.ValueType"/> (else <see cref="string"/>), then the parsed value as it is or the
  /// default conversion of whatever value the handlers left. A typed value goes into the cell of an unbound row, else
  /// through <see cref="DataGridViewColumn.ValueSetter"/>; text goes into the unbound cell, else through
  /// <see cref="DataGridViewColumn.TextSetter"/>. A conversion that fails throws <see cref="FormatException"/>, which
  /// the commit hands to <see cref="DataError"/>.
  /// </summary>
  private void StoreEditedText(int rowIndex, int columnIndex, DataGridViewColumn column, object? item, string text) {
    var valueType = column.ValueType;
    if (valueType is null && this.GetHandler(_cellParsingEvent) is null && !column.IsUnbound && item is not VirtualRow) {
      column.TextSetter!(item, text);
      return;
    }

    var style = this.CellStyle(column, item, rowIndex);
    object? value = text;
    var applied = false;
    if (this.GetHandler(_cellParsingEvent) is not null) {
      var e = new DataGridViewCellParsingEventArgs(rowIndex, columnIndex, text, valueType ?? typeof(string), style);
      this.OnCellParsing(e);
      value = e.Value;
      applied = e.ParsingApplied;
      style = e.InheritedCellStyle;
    }

    var typed = applied || valueType is not null;
    if (!applied)
      value = valueType is null
          ? value as string ?? value?.ToString() ?? string.Empty
          : BindingFormatter.ParseObject(value, valueType, style.FormatProvider, style.NullValue, style.DataSourceNullValueFor(valueType));

    if (item is VirtualRow row)
      this.PushVirtualCellValue(columnIndex, row.Index, value);
    else if (column.IsUnbound && item is object?[] cells && columnIndex < cells.Length)
      cells[columnIndex] = value;
    else if (typed && column.ValueSetter is { } store)
      store(item, value);
    else
      column.TextSetter?.Invoke(item, value as string ?? value?.ToString() ?? string.Empty);
  }

  /// <summary>
  /// Handles a setter that threw while an edit was stored. Returns <see langword="false"/> to let the
  /// exception propagate (nobody listens to <see cref="DataError"/>, or a handler asked for it); otherwise
  /// the cell stays in edit mode (<see cref="DataGridViewDataErrorEventArgs.Cancel"/>) or the edit ends
  /// without a write.
  /// </summary>
  private bool HandleCommitError(Exception exception, int rowIndex, int columnIndex) {
    if (this.GetHandler(_dataErrorEvent) is null)
      return false;

    var e = new DataGridViewDataErrorEventArgs(exception, columnIndex, rowIndex, DataGridViewDataErrorContexts.Parsing | DataGridViewDataErrorContexts.Commit);
    this.OnDataError(e);
    if (e.ThrowException)
      return false;

    if (!e.Cancel)
      this.EndEdit(rowIndex, columnIndex);

    return true;
  }

  /// <summary>Reports a stored value: <see cref="CellValueChanged"/>, then <see cref="CellValidated"/> when
  /// the store followed a validation.</summary>
  private void ReportStored(int rowIndex, int columnIndex, bool validated) {
    this.MarkRowDirty(rowIndex);
    if (this.GetHandler(_cellValueChangedEvent) is not null)
      this.OnCellValueChanged(new(rowIndex, columnIndex));

    if (validated && this.GetHandler(_cellValidatedEvent) is not null)
      this.OnCellValidated(new(rowIndex, columnIndex));
  }

  internal bool IsEditingCell(int columnIndex, int rowIndex) => _editRowIndex == rowIndex && _editColumnIndex == columnIndex && rowIndex >= 0;

  /// <summary>Whether the current cell edits, as WinForms' <c>IsCurrentCellInEditMode</c>: <see cref="IsEditing"/>.</summary>
  public bool IsCurrentCellInEditMode => this.IsEditing;

  /// <summary>Marks the edited cell's value changed or not, as a custom editor tells WinForms' grid: raises
  /// <see cref="CurrentCellDirtyStateChanged"/> when <see cref="IsCurrentCellDirty"/> flips. Does nothing while no cell
  /// edits.</summary>
  /// <param name="dirty">Whether the value changed.</param>
  public void NotifyCurrentCellDirty(bool dirty) {
    if (!this.IsEditing || _editDirty == dirty)
      return;

    _editDirty = dirty;
    this.OnCurrentCellDirtyStateChanged(EventArgs.Empty);
  }

  /// <summary>
  /// Hands a freshly hosted editor and the cell's inherited style to <see cref="EditingControlShowing"/>, then gives
  /// the editor the style's set font, colours and (for a text box) the alignment, as WinForms' editing controls take
  /// them.
  /// </summary>
  private void ShowEditingControl(DataGridViewColumn column, object? item, int rowIndex) {
    if (this.EditingControl is not { } editor)
      return;

    var style = this.CellStyle(column, item, rowIndex);
    if (this.GetHandler(_editingControlShowingEvent) is not null) {
      var e = new DataGridViewEditingControlShowingEventArgs(editor, style);
      this.OnEditingControlShowing(e);
      style = e.CellStyle;
    }

    if (editor is IDataGridViewEditingControl editing) {
      editing.ApplyCellStyleToEditingControl(style with { Alignment = style.Alignment ?? column.Alignment });
      return;
    }

    if (style.Font is { } font)
      editor.Font = font;
    if (!style.BackColor.IsEmpty)
      editor.BackColor = Color.FromArgb(255, style.BackColor); // a native field cannot show through
    if (!style.ForeColor.IsEmpty)
      editor.ForeColor = style.ForeColor;
    if (editor is TextBox box)
      box.TextAlign = style.Alignment ?? column.Alignment;
  }

  /// <summary>
  /// The cell Tab or Shift+Tab moves to outside an edit: the next display column of the current row, else
  /// the first (last) display column of the next (previous) navigable row. <see langword="false"/> past the
  /// grid's last (or before its first) cell, under <see cref="StandardTab"/>, or without a current cell.
  /// </summary>
  private bool TryFindTabCell(int direction, out int rowIndex, out int columnIndex) {
    rowIndex = -1;
    columnIndex = -1;
    if (this.StandardTab || _selectedRowIndex < 0 || _columns.Count == 0)
      return false;

    this.EnsureSortMap();
    this.EnsureDisplayMap();
    var map = _displayMap!;
    var position = Array.IndexOf(map, Math.Min(_currentColumnIndex, _columns.Count - 1)) + direction;
    if (position >= 0 && position < map.Length) {
      rowIndex = _selectedRowIndex;
      columnIndex = map[position];
      return true;
    }

    var display = this.ToDisplayIndex(_selectedRowIndex);
    if (display < 0)
      return false;

    var count = this.RowSourceCount;
    for (var next = display + direction; next >= 0 && next < count; next += direction) {
      var model = this.ToModelIndex(next);
      if (!this.IsRowNavigable(model))
        continue;

      rowIndex = model;
      columnIndex = map[direction > 0 ? 0 : map.Length - 1];
      return true;
    }

    return false;
  }

  /// <summary>Tab outside an edit: moves the current cell to the next (previous) one, scrolling it into view.</summary>
  private bool MoveCurrentCellByTab(int direction) {
    if (!this.TryFindTabCell(direction, out var rowIndex, out var columnIndex))
      return false;

    if (rowIndex != _selectedRowIndex) {
      this.SelectedRowIndex = rowIndex;
      if (_selectedRowIndex != rowIndex)
        return true; // a row-validation veto keeps the current row
    }

    this.SetCurrentColumn(columnIndex);
    if (this.CollapseToCurrentCell(_selectedRowIndex))
      this.OnSelectionChanged(EventArgs.Empty);
    this.Invalidate();
    return true;
  }
}
