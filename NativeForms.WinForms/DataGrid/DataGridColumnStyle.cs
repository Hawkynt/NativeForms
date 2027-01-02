using System.ComponentModel;
using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Brush = Hawkynt.NativeForms.WinForms.Drawing.Brush;
#if !NETFRAMEWORK // named for every file there
using Graphics = Hawkynt.NativeForms.WinForms.Drawing.Graphics;
#endif

namespace Hawkynt.NativeForms.WinForms;

/// <summary>
/// How a column of a <see cref="DataGrid"/> reads, paints and edits its cells, as
/// <c>System.Windows.Forms.DataGridColumnStyle</c> (#1135). It drives a <see cref="DataGridViewColumn"/> of the grid: a class
/// deriving from it paints every cell through <see cref="Paint(Graphics, Rectangle, CurrencyManager, int, Brush, Brush, bool)"/>
/// and edits through <see cref="Edit(CurrencyManager, int, Rectangle, bool, string, bool)"/>, <see cref="Commit"/> and
/// <see cref="Abort"/>; the package's own column styles leave both to the grid.
/// </summary>
public abstract class DataGridColumnStyle : Component {
  private protected const string DefaultNullText = "(null)";
  private string _mappingName = string.Empty;
  private string _headerText = string.Empty;
  private string _nullText = DefaultNullText;
  private ContentAlignment _alignment = ContentAlignment.MiddleLeft;
  private int _width = -1;
  private bool _readOnly;

  /// <summary>A column bound to no field yet.</summary>
  protected DataGridColumnStyle() : this(null) { }

  /// <summary>A column that shows <paramref name="prop"/>.</summary>
  protected DataGridColumnStyle(PropertyDescriptor? prop) {
    this.Column = new(string.Empty, item => this.Read(item)) { SortComparison = (left, right) => Compare(this.Field(left), this.Field(right)) };
    this.PropertyDescriptor = prop;
    if (prop is null)
      return;
    this.MappingName = prop.Name;
    _readOnly = prop.IsReadOnly;
  }

  /// <summary>The grid's column this style drives.</summary>
  public DataGridViewColumn Column { get; }

  /// <summary>The table style the column belongs to, or <see langword="null"/>.</summary>
  public virtual DataGridTableStyle? DataGridTableStyle { get; internal set; }

  /// <summary>The grid the column is shown in, or <see langword="null"/>.</summary>
  private protected DataGrid? Grid => this.DataGridTableStyle?.DataGrid;

  /// <summary>The field the column shows; the grid sets it from <see cref="MappingName"/>.</summary>
  public virtual PropertyDescriptor? PropertyDescriptor { get; set; }

  /// <summary>The name of the field the column shows.</summary>
  public string MappingName {
    get => _mappingName;
    set {
      value ??= string.Empty;
      if (_mappingName == value)
        return;
      _mappingName = value;
      this.Column.Name = value;
      this.MappingNameChanged?.Invoke(this, EventArgs.Empty);
      this.DataGridTableStyle?.Changed();
    }
  }

  /// <summary>The text of the column's header; a column the grid made has its field's name.</summary>
  public virtual string HeaderText {
    get => _headerText;
    set {
      value ??= string.Empty;
      if (_headerText == value)
        return;
      _headerText = value;
      this.Column.HeaderText = value;
      this.HeaderTextChanged?.Invoke(this, EventArgs.Empty);
    }
  }

  /// <summary>Whether the grid made the column for a field no column names.</summary>
  internal bool IsGenerated { get; set; }

  /// <summary>Clears <see cref="HeaderText"/>.</summary>
  public void ResetHeaderText() => this.HeaderText = string.Empty;

  /// <summary>What a cell without a value shows: <c>(null)</c> until it is set.</summary>
  public virtual string NullText {
    get => _nullText;
    set {
      value ??= string.Empty;
      if (_nullText == value)
        return;
      _nullText = value;
      this.NullTextChanged?.Invoke(this, EventArgs.Empty);
      this.Invalidate();
    }
  }

  /// <summary>Where the cells and the header put their text.</summary>
  public virtual ContentAlignment Alignment {
    get => _alignment;
    set {
      if (_alignment == value)
        return;
      _alignment = value;
      this.Column.Alignment = value;
      this.AlignmentChanged?.Invoke(this, EventArgs.Empty);
    }
  }

  /// <summary>The column's width; the table style's <see cref="DataGridTableStyle.PreferredColumnWidth"/> until it is set.</summary>
  public virtual int Width {
    get => _width < 0 ? this.DataGridTableStyle?.EffectiveColumnWidth ?? DataGrid.DefaultPreferredColumnWidth : this.DataGridTableStyle?.IsShown == true ? this.Column.Width : _width;
    set {
      if (_width == value)
        return;
      _width = value;
      this.ApplyWidth();
      this.WidthChanged?.Invoke(this, EventArgs.Empty);
    }
  }

  /// <summary>Whether the user cannot edit the column.</summary>
  public virtual bool ReadOnly {
    get => _readOnly;
    set {
      if (_readOnly == value)
        return;
      _readOnly = value;
      this.ApplyReadOnly();
      this.ReadOnlyChanged?.Invoke(this, EventArgs.Empty);
    }
  }

  /// <summary>The height of the header's font.</summary>
  protected int FontHeight => this.Grid is { } grid ? grid.TextHeight : 13;

  /// <summary>Raised after <see cref="Alignment"/> changed.</summary>
  public event EventHandler? AlignmentChanged;

  /// <summary>Raised after <see cref="HeaderText"/> changed.</summary>
  public event EventHandler? HeaderTextChanged;

  /// <summary>Raised after <see cref="MappingName"/> changed.</summary>
  public event EventHandler? MappingNameChanged;

  /// <summary>Raised after <see cref="NullText"/> changed.</summary>
  public event EventHandler? NullTextChanged;

  /// <summary>Raised after <see cref="ReadOnly"/> changed.</summary>
  public event EventHandler? ReadOnlyChanged;

  /// <summary>Raised after <see cref="Width"/> was set.</summary>
  public event EventHandler? WidthChanged;

  /// <summary>
  /// Whether the class paints and edits its cells itself: any class but the package's own, whose cells the grid paints
  /// and edits.
  /// </summary>
  internal virtual bool IsCustom => true;

  /// <summary>The value the grid's own painting, sorting and copying read.</summary>
  private protected virtual object? Read(object? item) => this.Field(item) is var value && value is null or DBNull ? this.NullText : value;

  /// <summary>Orders two values of a column as a sorted list does: nothing first.</summary>
  private static int Compare(object? left, object? right) => (left is null or DBNull, right is null or DBNull) switch {
    (true, true) => 0,
    (true, false) => -1,
    (false, true) => 1,
    _ => left is IComparable comparable && left.GetType() == right!.GetType() ? comparable.CompareTo(right) : string.Compare(left!.ToString(), right!.ToString(), StringComparison.CurrentCulture),
  };

  /// <summary>The field's value of an item, <see langword="null"/> without a field.</summary>
  private protected object? Field(object? item) => item is null ? null : this.PropertyDescriptor?.GetValue(item);

  /// <summary>The text of the field in a parent row.</summary>
  internal string TextOf(object? item) => item is null ? string.Empty : this.Read(item)?.ToString() ?? string.Empty;

  /// <summary>Whether a class of the project paints the column, and still belongs to a grid.</summary>
  private bool PaintsItself => this.IsCustom && this.DataGridTableStyle is not null;

  /// <summary>The width the field takes in a parent row.</summary>
  internal int WidthOf(Graphics g, object? item, string text, IGraphics surface, Font font)
    => this.PaintsItself ? this.GetPreferredSize(g, this.Field(item)).Width : text.Length == 0 ? 0 : surface.MeasureText(text, font).Width;

  /// <summary>Has a class that paints its cells itself paint the field of the list's current row; <see langword="false"/> for the package's own.</summary>
  internal bool PaintParent(Graphics g, Rectangle bounds, CurrencyManager source, Brush back, Brush fore, bool alignToRight) {
    if (!this.PaintsItself || source.Position is not (>= 0 and var row) || row >= source.Count)
      return false;
    this.Paint(g, bounds, source, row, back, fore, alignToRight);
    return true;
  }

  /// <summary>Takes the field, width and editing the grid gives the column when it shows it.</summary>
  internal void Attach(PropertyDescriptor property) {
    this.PropertyDescriptor = property;
    this.ApplyWidth();
    this.ApplyReadOnly();
    if (this.Grid is { } grid)
      this.SetDataGridInColumn(grid);
  }

  internal void ApplyWidth() {
    var width = _width < 0 ? this.DataGridTableStyle?.EffectiveColumnWidth ?? DataGrid.DefaultPreferredColumnWidth : _width;
    this.Column.MinimumWidth = Math.Min(this.Column.MinimumWidth, Math.Max(2, width));
    this.Column.Width = width;
  }

  /// <summary>The grid's own editing is off for a class that edits itself.</summary>
  internal virtual void ApplyReadOnly() => this.Column.ReadOnly = this.IsCustom || this.IsReadOnly;

  /// <summary>Whether the column, its table or its grid refuses edits.</summary>
  internal bool IsReadOnly => _readOnly || this.PropertyDescriptor?.IsReadOnly == true || this.DataGridTableStyle?.ReadOnly == true || this.Grid?.ReadOnly == true;

  /// <summary>The value of the column in row <paramref name="rowNum"/> of <paramref name="source"/>.</summary>
  protected internal virtual object? GetColumnValueAtRow(CurrencyManager source, int rowNum) {
    this.CheckValidDataSource(source);
    return this.PropertyDescriptor!.GetValue(source.List[rowNum]!);
  }

  /// <summary>Stores a value of the column in row <paramref name="rowNum"/> of <paramref name="source"/>.</summary>
  protected internal virtual void SetColumnValueAtRow(CurrencyManager source, int rowNum, object? value) {
    this.CheckValidDataSource(source);
    if (this.PropertyDescriptor!.IsReadOnly)
      throw new ArgumentException($"The field '{this.MappingName}' cannot be written.");
    this.PropertyDescriptor.SetValue(source.List[rowNum]!, value);
  }

  /// <summary>Throws unless the column has a field to read from <paramref name="value"/>.</summary>
  protected void CheckValidDataSource(CurrencyManager value) {
    ArgumentNullException.ThrowIfNull(value);
    if (this.PropertyDescriptor is null)
      throw new InvalidOperationException($"The column '{this.MappingName}' is bound to no field.");
  }

  /// <summary>Gives up an edit of row <paramref name="rowNum"/>.</summary>
  protected internal abstract void Abort(int rowNum);

  /// <summary>Stores the edit of row <paramref name="rowNum"/>; <see langword="false"/> when the value is refused.</summary>
  protected internal abstract bool Commit(CurrencyManager dataSource, int rowNum);

  /// <summary>Hides the editor after an edit ended.</summary>
  protected internal virtual void ConcedeFocus() { }

  /// <summary>Starts editing the cell of row <paramref name="rowNum"/> at <paramref name="bounds"/>.</summary>
  protected internal virtual void Edit(CurrencyManager source, int rowNum, Rectangle bounds, bool readOnly) => this.Edit(source, rowNum, bounds, readOnly, null, true);

  /// <summary>Starts editing with a text the user typed, or <see langword="null"/>.</summary>
  protected internal virtual void Edit(CurrencyManager source, int rowNum, Rectangle bounds, bool readOnly, string? displayText) => this.Edit(source, rowNum, bounds, readOnly, displayText, true);

  /// <summary>Starts editing the cell, which may be scrolled out of view.</summary>
  protected internal abstract void Edit(CurrencyManager source, int rowNum, Rectangle bounds, bool readOnly, string? displayText, bool cellIsVisible);

  /// <summary>Puts the value for nothing into the editor.</summary>
  protected internal virtual void EnterNullValue() { }

  /// <summary>Shows a value typed into another editor of the row.</summary>
  protected internal virtual void UpdateUI(CurrencyManager source, int rowNum, string? displayText) { }

  /// <summary>Lets go of an editor the grid hosted.</summary>
  protected internal virtual void ReleaseHostedControl() { }

  /// <summary>The least height of a row.</summary>
  protected internal abstract int GetMinimumHeight();

  /// <summary>The height a value asks for.</summary>
  protected internal abstract int GetPreferredHeight(Graphics g, object? value);

  /// <summary>The size a value asks for.</summary>
  protected internal abstract Size GetPreferredSize(Graphics g, object? value);

  /// <summary>Paints a cell in the grid's colours, from the left.</summary>
  protected internal abstract void Paint(Graphics g, Rectangle bounds, CurrencyManager source, int rowNum);

  /// <summary>Paints a cell in the grid's colours.</summary>
  protected internal abstract void Paint(Graphics g, Rectangle bounds, CurrencyManager source, int rowNum, bool alignToRight);

  /// <summary>Paints a cell with the row's or the selection's brushes.</summary>
  protected internal virtual void Paint(Graphics g, Rectangle bounds, CurrencyManager source, int rowNum, Brush backBrush, Brush foreBrush, bool alignToRight)
    => this.Paint(g, bounds, source, rowNum, alignToRight);

  /// <summary>Tells the grid that the user began to edit in <paramref name="editingControl"/>.</summary>
  protected internal virtual void ColumnStartedEditing(Control editingControl) => this.Grid?.StartedEditing(editingControl);

  /// <summary>Called with the grid when the column is shown in it.</summary>
  protected virtual void SetDataGridInColumn(DataGrid value) => this.SetDataGrid(value);

  /// <summary>Called with the grid when the column is shown in it.</summary>
  protected virtual void SetDataGrid(DataGrid value) { }

  /// <summary>Repaints the column.</summary>
  protected virtual void Invalidate() => this.Grid?.Invalidate();

  /// <summary>Holds repainting back; the toolkit gathers repaints itself.</summary>
  protected void BeginUpdate() { }

  /// <summary>Repaints after <see cref="BeginUpdate"/>.</summary>
  protected void EndUpdate() => this.Invalidate();

  /// <summary>The grid's column a style drives, so a style is taken where a column is.</summary>
  public static implicit operator DataGridViewColumn(DataGridColumnStyle style) => style.Column;
}
