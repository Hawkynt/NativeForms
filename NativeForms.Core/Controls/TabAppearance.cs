namespace Hawkynt.NativeForms;

/// <summary>How a <see cref="TabControl"/> paints its tabs, matching <c>System.Windows.Forms.TabAppearance</c>.</summary>
public enum TabAppearance {
  /// <summary>Classic tabs over a framed page well (the default).</summary>
  Normal,

  /// <summary>Each tab is a push button; the selected one is drawn pressed.</summary>
  Buttons,

  /// <summary>Flat buttons separated by divider lines; the selected one is drawn pressed and hovered ones get a frame.</summary>
  FlatButtons,
}
