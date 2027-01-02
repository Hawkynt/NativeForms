namespace Hawkynt.NativeForms.WinForms.Drawing.VisualStyles;

/// <summary>WinForms' <c>System.Windows.Forms.VisualStyles.PushButtonState</c>: the state <see cref="Drawing.ButtonRenderer"/> draws a push button in.</summary>
public enum PushButtonState {
  Normal = 1,
  Hot = 2,
  Pressed = 3,
  Disabled = 4,
  Default = 5,
}

/// <summary>WinForms' <c>System.Windows.Forms.VisualStyles.CheckBoxState</c>: the state <see cref="Drawing.CheckBoxRenderer"/> draws a check box in.</summary>
public enum CheckBoxState {
  UncheckedNormal = 1,
  UncheckedHot = 2,
  UncheckedPressed = 3,
  UncheckedDisabled = 4,
  CheckedNormal = 5,
  CheckedHot = 6,
  CheckedPressed = 7,
  CheckedDisabled = 8,
  MixedNormal = 9,
  MixedHot = 10,
  MixedPressed = 11,
  MixedDisabled = 12,
}

/// <summary>WinForms' <c>System.Windows.Forms.VisualStyles.RadioButtonState</c>: the state <see cref="Drawing.RadioButtonRenderer"/> draws a radio button in.</summary>
public enum RadioButtonState {
  UncheckedNormal = 1,
  UncheckedHot = 2,
  UncheckedPressed = 3,
  UncheckedDisabled = 4,
  CheckedNormal = 5,
  CheckedHot = 6,
  CheckedPressed = 7,
  CheckedDisabled = 8,
}

/// <summary>WinForms' <c>System.Windows.Forms.VisualStyles.GroupBoxState</c>: the state <see cref="Drawing.GroupBoxRenderer"/> draws a group box in.</summary>
public enum GroupBoxState {
  Normal = 1,
  Disabled = 2,
}

/// <summary>WinForms' <c>System.Windows.Forms.VisualStyles.TextBoxState</c>: the state <see cref="Drawing.TextBoxRenderer"/> draws a text box in.</summary>
public enum TextBoxState {
  Normal = 1,
  Hot = 2,
  Selected = 3,
  Disabled = 4,
  Readonly = 6,
  Assist = 7,
}

/// <summary>WinForms' <c>System.Windows.Forms.VisualStyles.ComboBoxState</c>: the state <see cref="Drawing.ComboBoxRenderer"/> draws a combo box in.</summary>
public enum ComboBoxState {
  Normal = 1,
  Hot = 2,
  Pressed = 3,
  Disabled = 4,
  Focused = 5,
}

/// <summary>WinForms' <c>System.Windows.Forms.VisualStyles.ScrollBarArrowButtonState</c>: the direction and state of a scroll bar arrow <see cref="Drawing.ScrollBarRenderer"/> draws.</summary>
public enum ScrollBarArrowButtonState {
  UpNormal = 1,
  UpHot = 2,
  UpPressed = 3,
  UpDisabled = 4,
  DownNormal = 5,
  DownHot = 6,
  DownPressed = 7,
  DownDisabled = 8,
  LeftNormal = 9,
  LeftHot = 10,
  LeftPressed = 11,
  LeftDisabled = 12,
  RightNormal = 13,
  RightHot = 14,
  RightPressed = 15,
  RightDisabled = 16,
}

/// <summary>WinForms' <c>System.Windows.Forms.VisualStyles.ScrollBarState</c>: the state <see cref="Drawing.ScrollBarRenderer"/> draws a thumb or track in.</summary>
public enum ScrollBarState {
  Normal = 1,
  Hot = 2,
  Pressed = 3,
  Disabled = 4,
}

/// <summary>WinForms' <c>System.Windows.Forms.VisualStyles.ScrollBarSizeBoxState</c>: the side of the size box <see cref="Drawing.ScrollBarRenderer"/> draws.</summary>
public enum ScrollBarSizeBoxState {
  RightAlign = 1,
  LeftAlign = 2,
}

/// <summary>WinForms' <c>System.Windows.Forms.VisualStyles.TabItemState</c>: the state <see cref="Drawing.TabRenderer"/> draws a tab in.</summary>
public enum TabItemState {
  Normal = 1,
  Hot = 2,
  Selected = 3,
  Disabled = 4,
}

/// <summary>WinForms' <c>System.Windows.Forms.VisualStyles.TrackBarThumbState</c>: the state <see cref="Drawing.TrackBarRenderer"/> draws a thumb in.</summary>
public enum TrackBarThumbState {
  Normal = 1,
  Hot = 2,
  Pressed = 3,
  Disabled = 5,
}
