using System.ComponentModel;
using System.Drawing;
using Brush = Hawkynt.NativeForms.WinForms.Drawing.Brush;
using ButtonState = Hawkynt.NativeForms.WinForms.Drawing.ButtonState;
using ControlPaint = Hawkynt.NativeForms.WinForms.Drawing.ControlPaint;
#if !NETFRAMEWORK // named for every file there
using Graphics = Hawkynt.NativeForms.WinForms.Drawing.Graphics;
#endif
using SolidBrush = Hawkynt.NativeForms.WinForms.Drawing.SolidBrush;

namespace Hawkynt.NativeForms.WinForms;

/// <summary>A check column of a <see cref="DataGrid"/>, as <c>System.Windows.Forms.DataGridBoolColumn</c> (#1135).</summary>
public class DataGridBoolColumn : DataGridColumnStyle {
  private const int BoxSize = 14;

  /// <summary>A check column bound to no field yet.</summary>
  public DataGridBoolColumn() => this.Setup();

  /// <summary>A check column of <paramref name="prop"/>.</summary>
  public DataGridBoolColumn(PropertyDescriptor? prop) : base(prop) => this.Setup();

  /// <summary>A check column of <paramref name="prop"/>, one the grid made itself or not.</summary>
  public DataGridBoolColumn(PropertyDescriptor? prop, bool isDefault) : this(prop) { }

  private void Setup() {
    this.Column.Kind = DataGridViewColumnKind.Check;
    this.Column.CheckedSelector = item => Equals(this.Field(item), this.TrueValue);
    this.Column.CheckedSetter = (item, value) => {
      if (item is null || this.PropertyDescriptor is not { IsReadOnly: false } property)
        return;
      property.SetValue(item, value ? this.TrueValue : this.FalseValue);
      this.Grid?.StartedEditing(this.Grid);
    };
  }

  internal override bool IsCustom => this.GetType() != typeof(DataGridBoolColumn);

  /// <summary>Checking works through <see cref="Edit"/> of a derived class, so only a refused edit turns the box off.</summary>
  internal override void ApplyReadOnly() => this.Column.ReadOnly = this.IsReadOnly;

  private protected override object? Read(object? item) => this.Field(item);

  /// <summary>The value of a checked cell.</summary>
  public object? TrueValue {
    get => field;
    set {
      if (Equals(field, value))
        return;
      field = value;
      this.TrueValueChanged?.Invoke(this, EventArgs.Empty);
      this.Invalidate();
    }
  } = true;

  /// <summary>The value of an unchecked cell.</summary>
  public object? FalseValue {
    get => field;
    set {
      if (Equals(field, value))
        return;
      field = value;
      this.FalseValueChanged?.Invoke(this, EventArgs.Empty);
      this.Invalidate();
    }
  } = false;

  /// <summary>The value of a cell that is neither.</summary>
  public object? NullValue { get; set; } = DBNull.Value;

  /// <summary>Whether a cell can be neither checked nor unchecked; the box shows such a value unchecked.</summary>
  public bool AllowNull {
    get => field;
    set {
      if (field == value)
        return;
      field = value;
      this.AllowNullChanged?.Invoke(this, EventArgs.Empty);
    }
  } = true;

  /// <summary>Raised after <see cref="AllowNull"/> changed.</summary>
  public event EventHandler? AllowNullChanged;

  /// <summary>Raised after <see cref="FalseValue"/> changed.</summary>
  public event EventHandler? FalseValueChanged;

  /// <summary>Raised after <see cref="TrueValue"/> changed.</summary>
  public event EventHandler? TrueValueChanged;

  /// <inheritdoc/>
  protected internal override void Edit(CurrencyManager source, int rowNum, Rectangle bounds, bool readOnly, string? displayText, bool cellIsVisible) { }

  /// <inheritdoc/>
  protected internal override bool Commit(CurrencyManager dataSource, int rowNum) => true;

  /// <inheritdoc/>
  protected internal override void Abort(int rowNum) { }

  /// <inheritdoc/>
  protected internal override int GetMinimumHeight() => BoxSize + 2;

  /// <inheritdoc/>
  protected internal override int GetPreferredHeight(Graphics g, object? value) => BoxSize + 2;

  /// <inheritdoc/>
  protected internal override Size GetPreferredSize(Graphics g, object? value) => new(BoxSize + 2, BoxSize + 2);

  /// <inheritdoc/>
  protected internal override void Paint(Graphics g, Rectangle bounds, CurrencyManager source, int rowNum) => this.Paint(g, bounds, source, rowNum, false);

  /// <inheritdoc/>
  protected internal override void Paint(Graphics g, Rectangle bounds, CurrencyManager source, int rowNum, bool alignToRight) {
    using var back = new SolidBrush(this.Grid?.CellBackColor ?? SystemColors.Window);
    using var fore = new SolidBrush(this.Grid?.CellForeColor ?? SystemColors.WindowText);
    this.Paint(g, bounds, source, rowNum, back, fore, alignToRight);
  }

  /// <inheritdoc/>
  protected internal override void Paint(Graphics g, Rectangle bounds, CurrencyManager source, int rowNum, Brush backBrush, Brush foreBrush, bool alignToRight) {
    ArgumentNullException.ThrowIfNull(g);
    g.FillRectangle(backBrush, bounds);
    var size = Math.Min(BoxSize, Math.Min(bounds.Width, bounds.Height));
    var box = new Rectangle(bounds.X + (bounds.Width - size) / 2, bounds.Y + (bounds.Height - size) / 2, size, size);
    ControlPaint.DrawCheckBox(g, box, Equals(this.GetColumnValueAtRow(source, rowNum), this.TrueValue) ? ButtonState.Checked : ButtonState.Normal);
  }
}
