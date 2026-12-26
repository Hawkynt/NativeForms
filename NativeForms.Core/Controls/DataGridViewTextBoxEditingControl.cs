using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>The text box a <see cref="DataGridView"/> hosts while a <see cref="DataGridViewColumnKind.Text"/> cell
/// edits; made by the grid, never designed.</summary>
[DesignerBrowsable(false)]
public class DataGridViewTextBoxEditingControl : TextBox, IDataGridViewEditingControl {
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
  protected override void OnTextChanged(EventArgs e) {
    if (this.EditingControlDataGridView is not null)
      this.EditingControlValueChanged = true;
    base.OnTextChanged(e);
  }
}
