using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>The combo box a <see cref="DataGridView"/> hands out while a <see cref="DataGridViewColumnKind.ComboBox"/>
/// cell edits, as WinForms' editing control of that name: its <see cref="ListControl.Items"/> are the cell's choices and
/// its <see cref="ComboBox.SelectedIndex"/> follows the pick. The grid picks in its own popup list, so the control is
/// never hosted on screen; made by the grid, never designed.</summary>
[DesignerBrowsable(false)]
public class DataGridViewComboBoxEditingControl : ComboBox, IDataGridViewEditingControl {
  /// <summary>A drop-down list, as the grid makes it.</summary>
  public DataGridViewComboBoxEditingControl() => this.DropDownStyle = ComboBoxStyle.DropDownList;

  /// <inheritdoc/>
  public DataGridView? EditingControlDataGridView { get; set; }

  /// <summary>The selected choice's text; setting it selects the choice with that text, ignoring case.</summary>
  public object? EditingControlFormattedValue {
    get => this.GetItemText(this.SelectedItem);
    set {
      var text = value as string ?? value?.ToString() ?? string.Empty;
      for (var i = 0; i < this.Items.Count; ++i)
        if (string.Equals(this.GetItemText(this.Items[i]), text, StringComparison.OrdinalIgnoreCase)) {
          this.SelectedIndex = i;
          return;
        }
    }
  }

  /// <inheritdoc/>
  public int EditingControlRowIndex { get; set; } = -1;

  /// <inheritdoc/>
  public bool EditingControlValueChanged { get; set; }

  /// <inheritdoc/>
  public object? GetEditingControlFormattedValue(DataGridViewDataErrorContexts context) => this.EditingControlFormattedValue;

  /// <summary>A drop-down list has no text to select: nothing to do, as in WinForms.</summary>
  public void PrepareEditingControlForEdit(bool selectAll) { }

  /// <inheritdoc/>
  protected override void OnSelectedIndexChanged(EventArgs e) {
    if (this.EditingControlDataGridView is not null)
      this.EditingControlValueChanged = true;
    base.OnSelectedIndexChanged(e);
  }
}
