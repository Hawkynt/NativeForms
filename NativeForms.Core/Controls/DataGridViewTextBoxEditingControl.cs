using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>The text box a <see cref="DataGridView"/> hosts while a <see cref="DataGridViewColumnKind.Text"/> cell
/// edits; made by the grid, never designed.</summary>
[DesignerBrowsable(false)]
public partial class DataGridViewTextBoxEditingControl : TextBox, IDataGridViewEditingControl {
  /// <inheritdoc/>
  public DataGridView? EditingControlDataGridView { get; set; }

  /// <inheritdoc/>
  public object? EditingControlFormattedValue {
    get => this.Text;
    set => this.Text = value as string ?? value?.ToString() ?? string.Empty;
  }

  /// <inheritdoc/>
  public int EditingControlRowIndex { get; set; } = -1;

  /// <inheritdoc/>
  public bool EditingControlValueChanged { get; set; }

  /// <inheritdoc/>
  public object? GetEditingControlFormattedValue(DataGridViewDataErrorContexts context) => this.Text;

  /// <inheritdoc/>
  public void PrepareEditingControlForEdit(bool selectAll) {
    if (selectAll)
      this.SelectAll();
    else
      this.Select(this.Text.Length, 0);
  }

  /// <inheritdoc/>
  public void ApplyCellStyleToEditingControl(DataGridViewCellStyle dataGridViewCellStyle) {
    if (dataGridViewCellStyle.Font is { } font)
      this.Font = font;
    if (!dataGridViewCellStyle.BackColor.IsEmpty)
      this.BackColor = System.Drawing.Color.FromArgb(255, dataGridViewCellStyle.BackColor); // a native field cannot show through
    if (!dataGridViewCellStyle.ForeColor.IsEmpty)
      this.ForeColor = dataGridViewCellStyle.ForeColor;
    if (dataGridViewCellStyle.Alignment is { } alignment)
      this.TextAlign = alignment;
  }

  /// <summary>The text box keeps the caret keys while the caret can still move that way, and Home, End and Delete; the
  /// grid gets the rest, as WinForms' text box editing control decides.</summary>
  public bool EditingControlWantsInputKey(Keys keyData, bool dataGridViewWantsInputKey) {
    switch (keyData & Keys.KeyCode) {
      case Keys.Left:
        return this.SelectionLength > 0 || this.SelectionStart > 0;
      case Keys.Right:
        return this.SelectionLength > 0 || this.SelectionStart < this.Text.Length;
      case Keys.Home or Keys.End or Keys.Delete:
        return true;
      case Keys.Up or Keys.Down or Keys.PageUp or Keys.PageDown:
        return this.Multiline && !dataGridViewWantsInputKey;
      case Keys.Enter:
        return this.Multiline && (keyData & Keys.Shift) != 0;
      default:
        return !dataGridViewWantsInputKey;
    }
  }

  /// <inheritdoc/>
  public Cursor EditingPanelCursor => Cursors.IBeam;

  /// <inheritdoc/>
  public bool RepositionEditingControlOnValueChange => false;

  /// <inheritdoc/>
  protected override void OnTextChanged(EventArgs e) {
    if (this.EditingControlDataGridView is not null)
      this.EditingControlValueChanged = true;
    base.OnTextChanged(e);
  }
}
