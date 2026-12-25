namespace Hawkynt.NativeForms;

/// <summary>How a <see cref="DataGridViewColumnKind.ComboBox"/> cell shows that a list opens there, as WinForms' enum of the same name.</summary>
public enum DataGridViewComboBoxDisplayStyle {
  /// <summary>Drawn as a combo box: here the text and the drop-down arrow, as <see cref="DropDownButton"/>.</summary>
  ComboBox,

  /// <summary>The text and a drop-down arrow (the default).</summary>
  DropDownButton,

  /// <summary>The text alone, across the whole cell.</summary>
  Nothing,
}
