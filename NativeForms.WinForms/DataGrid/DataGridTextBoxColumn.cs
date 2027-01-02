using System.ComponentModel;
using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Brush = Hawkynt.NativeForms.WinForms.Drawing.Brush;
#if !NETFRAMEWORK // named for every file there
using Graphics = Hawkynt.NativeForms.WinForms.Drawing.Graphics;
#endif
using SolidBrush = Hawkynt.NativeForms.WinForms.Drawing.SolidBrush;

namespace Hawkynt.NativeForms.WinForms;

/// <summary>The text box a <see cref="DataGridTextBoxColumn"/> edits in, as <c>System.Windows.Forms.DataGridTextBox</c> (#1135).</summary>
[Hawkynt.NativeForms.ComponentModel.DesignerBrowsable(false)]
public class DataGridTextBox : TextBox {
  /// <summary>Whether the box shows the cell unchanged; typing ends that.</summary>
  public bool IsInEditOrNavigateMode { get; set; } = true;

  /// <summary>The grid the box edits in.</summary>
  internal DataGrid? Grid { get; private set; }

  /// <summary>Tells the box which grid it edits in.</summary>
  public void SetDataGrid(DataGrid parentGrid) => this.Grid = parentGrid;

  /// <inheritdoc/>
  protected override void OnKeyDown(KeyEventArgs e) {
    if (this.Grid?.EditorKey(e) == true) {
      e.Handled = true;
      return;
    }
    base.OnKeyDown(e);
  }
}

/// <summary>
/// A text column of a <see cref="DataGrid"/>, as <c>System.Windows.Forms.DataGridTextBoxColumn</c> (#1135). A class deriving from it
/// paints and edits through its overrides; the base calls paint the text and edit it in <see cref="TextBox"/>.
/// </summary>
public class DataGridTextBoxColumn : DataGridColumnStyle {
  private const int MarginX = 2;
  private const int MarginY = 1;
  private DataGridTextBox? _textBox;
  private string _format = string.Empty;
  private int _editRow = -1;
  private bool _filling;

  /// <summary>A text column bound to no field yet.</summary>
  public DataGridTextBoxColumn() => this.Setup();

  /// <summary>A text column of <paramref name="prop"/>.</summary>
  public DataGridTextBoxColumn(PropertyDescriptor? prop) : base(prop) => this.Setup();

  /// <summary>A text column of <paramref name="prop"/>, one the grid made itself or not.</summary>
  public DataGridTextBoxColumn(PropertyDescriptor? prop, bool isDefault) : this(prop) { }

  /// <summary>A text column of <paramref name="prop"/> that formats its values.</summary>
  public DataGridTextBoxColumn(PropertyDescriptor? prop, string format) : this(prop) => this.Format = format;

  /// <summary>A text column of <paramref name="prop"/> that formats its values, one the grid made itself or not.</summary>
  public DataGridTextBoxColumn(PropertyDescriptor? prop, string format, bool isDefault) : this(prop, format) { }

  private void Setup() => this.Column.TextSetter = (item, text) => {
    if (item is not null && this.PropertyDescriptor is { IsReadOnly: false } property)
      property.SetValue(item, this.Parse(text));
  };

  internal override bool IsCustom => this.GetType() != typeof(DataGridTextBoxColumn);

  /// <summary>How the column writes its values: a format string, empty for the value's own text.</summary>
  public string Format {
    get => _format;
    set {
      _format = value ?? string.Empty;
      this.Invalidate();
    }
  }

  /// <summary>The culture of the values' texts; <see langword="null"/> for the current one.</summary>
  public IFormatProvider? FormatInfo { get; set; }

  /// <summary>The box a derived class edits in, made when it is first asked for.</summary>
  public virtual TextBox TextBox => this.Box;

  private DataGridTextBox Box {
    get {
      if (_textBox is not null)
        return _textBox;
      _textBox = new() { BorderStyle = BorderStyle.None, Visible = false, TabStop = false };
      _textBox.TextChanged += (_, _) => {
        if (_filling || !_textBox.IsInEditOrNavigateMode)
          return;
        _textBox.IsInEditOrNavigateMode = false;
        base.ColumnStartedEditing(_textBox);
      };
      return _textBox;
    }
  }

  private protected override object? Read(object? item) => this.Text(this.Field(item));

  /// <summary>The text of a value: formatted, or <see cref="DataGridColumnStyle.NullText"/>.</summary>
  private string Text(object? value) => value switch {
    null or DBNull => this.NullText,
    IFormattable formattable when _format.Length > 0 => formattable.ToString(_format, this.FormatInfo),
    IFormattable formattable when this.FormatInfo is not null => formattable.ToString(null, this.FormatInfo),
    _ => value.ToString() ?? string.Empty,
  };

  /// <summary>The value a text stands for in the field's type.</summary>
  private object? Parse(string text) {
    if (text == this.NullText)
      return DBNull.Value;
    var type = this.PropertyDescriptor!.PropertyType;
    if (type == typeof(string) || type == typeof(object))
      return text;
    var target = Nullable.GetUnderlyingType(type) ?? type;
    if (target == typeof(TimeSpan))
      return TimeSpan.Parse(text, this.FormatInfo);
    if (target == typeof(Guid))
      return Guid.Parse(text);
    return typeof(IConvertible).IsAssignableFrom(target) && !target.IsEnum ? Convert.ChangeType(text, target, this.FormatInfo ?? System.Globalization.CultureInfo.CurrentCulture) : text;
  }

  /// <inheritdoc/>
  protected override void SetDataGridInColumn(DataGrid value) {
    base.SetDataGridInColumn(value);
    if (this.IsCustom)
      this.Host(value);
  }

  private void Host(DataGrid grid) {
    if (ReferenceEquals(this.Box.Grid, grid) && this.Box.Parent is not null)
      return;
    this.Box.SetDataGrid(grid);
    grid.Controls.Add(this.Box);
  }

  /// <inheritdoc/>
  protected internal override void Edit(CurrencyManager source, int rowNum, Rectangle bounds, bool readOnly, string? displayText, bool cellIsVisible) {
    if (this.Grid is { } grid)
      this.Host(grid);
    var box = this.Box;
    _filling = true;
    box.ReadOnly = readOnly || this.IsReadOnly;
    box.TextAlign = this.Alignment;
    box.Text = displayText ?? this.Text(this.GetColumnValueAtRow(source, rowNum));
    _filling = false;
    box.IsInEditOrNavigateMode = true;
    _editRow = rowNum;
    box.Visible = cellIsVisible;
    if (!cellIsVisible)
      return;
    box.Bounds = Rectangle.Inflate(bounds, -MarginX, -MarginY);
    box.Focus();
    if (displayText is null)
      box.SelectAll();
    else {
      box.IsInEditOrNavigateMode = false;
      base.ColumnStartedEditing(box);
      box.Select(box.Text.Length, 0);
    }
  }

  /// <inheritdoc/>
  protected internal override bool Commit(CurrencyManager dataSource, int rowNum) {
    if (_textBox is not { } box || _editRow != rowNum)
      return true;
    if (box.IsInEditOrNavigateMode) {
      this.EndEdit();
      return true;
    }
    try {
      this.SetColumnValueAtRow(dataSource, rowNum, this.Parse(box.Text));
    } catch (Exception e) when (e is FormatException or InvalidCastException or OverflowException or ArgumentException) {
      this.Abort(rowNum);
      return false;
    }
    this.EndEdit();
    return true;
  }

  /// <inheritdoc/>
  protected internal override void Abort(int rowNum) => this.EndEdit();

  /// <summary>Ends the edit without storing it.</summary>
  protected void EndEdit() {
    if (_textBox is { } box)
      box.IsInEditOrNavigateMode = true;
    _editRow = -1;
    this.HideEditBox();
    this.Invalidate();
  }

  /// <summary>Hides the box.</summary>
  protected void HideEditBox() => _textBox?.Visible = false;

  /// <inheritdoc/>
  protected internal override void ConcedeFocus() => this.HideEditBox();

  /// <inheritdoc/>
  protected internal override void EnterNullValue() {
    if (this.IsReadOnly || _textBox is not { Visible: true } box)
      return;
    box.Text = this.NullText;
    box.IsInEditOrNavigateMode = false;
    base.ColumnStartedEditing(box);
  }

  /// <inheritdoc/>
  protected internal override void UpdateUI(CurrencyManager source, int rowNum, string? displayText) => this.Box.Text = displayText ?? this.Text(this.GetColumnValueAtRow(source, rowNum));

  /// <inheritdoc/>
  protected internal override void ReleaseHostedControl() {
    if (_textBox?.Parent is { } parent)
      parent.Controls.Remove(_textBox);
  }

  /// <inheritdoc/>
  protected internal override int GetMinimumHeight() => this.FontHeight + MarginY + 3;

  /// <inheritdoc/>
  protected internal override int GetPreferredHeight(Graphics g, object? value) {
    ArgumentNullException.ThrowIfNull(g);
    var lines = 1;
    foreach (var c in this.Text(value))
      if (c == '\n')
        ++lines;
    return this.FontHeight * lines + MarginY;
  }

  /// <inheritdoc/>
  protected internal override Size GetPreferredSize(Graphics g, object? value) {
    ArgumentNullException.ThrowIfNull(g);
    var size = g.MeasureString(this.Text(value), this.Grid?.Font ?? Control.DefaultFont);
    return new((int)Math.Ceiling(size.Width) + 2 * MarginX + 1, (int)Math.Ceiling(size.Height) + MarginY + 1);
  }

  /// <inheritdoc/>
  protected internal override void Paint(Graphics g, Rectangle bounds, CurrencyManager source, int rowNum) => this.Paint(g, bounds, source, rowNum, false);

  /// <inheritdoc/>
  protected internal override void Paint(Graphics g, Rectangle bounds, CurrencyManager source, int rowNum, bool alignToRight) {
    using var back = new SolidBrush(this.Grid?.CellBackColor ?? SystemColors.Window);
    using var fore = new SolidBrush(this.Grid?.CellForeColor ?? SystemColors.WindowText);
    this.PaintText(g, bounds, this.Text(this.GetColumnValueAtRow(source, rowNum)), back, fore, alignToRight);
  }

  /// <inheritdoc/>
  protected internal override void Paint(Graphics g, Rectangle bounds, CurrencyManager source, int rowNum, Brush backBrush, Brush foreBrush, bool alignToRight)
    => this.PaintText(g, bounds, this.Text(this.GetColumnValueAtRow(source, rowNum)), backBrush, foreBrush, alignToRight);

  /// <summary>Paints a text in the grid's colours.</summary>
  protected void PaintText(Graphics g, Rectangle bounds, string text, bool alignToRight) {
    using var back = new SolidBrush(this.Grid?.CellBackColor ?? SystemColors.Window);
    using var fore = new SolidBrush(this.Grid?.CellForeColor ?? SystemColors.WindowText);
    this.PaintText(g, bounds, text, back, fore, alignToRight);
  }

  /// <summary>Paints a text on a background, aligned as the column is.</summary>
  protected void PaintText(Graphics g, Rectangle textBounds, string text, Brush backBrush, Brush foreBrush, bool alignToRight) {
    ArgumentNullException.ThrowIfNull(g);
    g.FillRectangle(backBrush, textBounds);
    if (string.IsNullOrEmpty(text))
      return;
    var alignment = this.Alignment switch {
      ContentAlignment.MiddleCenter => ContentAlignment.MiddleCenter,
      ContentAlignment.MiddleRight => alignToRight ? ContentAlignment.MiddleLeft : ContentAlignment.MiddleRight,
      _ => alignToRight ? ContentAlignment.MiddleRight : ContentAlignment.MiddleLeft,
    };
    DataGrid.DrawCellText(g, text, this.Grid?.Font ?? Control.DefaultFont, foreBrush, Rectangle.Inflate(textBounds, -MarginX, -MarginY), alignment);
  }
}
