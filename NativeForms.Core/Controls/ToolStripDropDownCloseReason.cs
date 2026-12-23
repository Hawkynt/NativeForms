namespace Hawkynt.NativeForms;

/// <summary>Why a <see cref="ToolStripDropDown"/> closes, as its <see cref="ToolStripDropDown.Closing"/>
/// and <see cref="ToolStripDropDown.Closed"/> events report it.</summary>
public enum ToolStripDropDownCloseReason {
  /// <summary>The application lost the focus, or the surface that opened the drop-down went away or
  /// opened another one.</summary>
  AppFocusChange,

  /// <summary>A click outside the drop-down.</summary>
  AppClicked,

  /// <summary>An item in the drop-down was clicked.</summary>
  ItemClicked,

  /// <summary>The keyboard: Escape, or Left out of a submenu.</summary>
  Keyboard,

  /// <summary><see cref="ToolStripDropDown.Close()"/> was called.</summary>
  CloseCalled,
}
