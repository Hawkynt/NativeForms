using System.Runtime.CompilerServices;

namespace Hawkynt.NativeForms.WinForms;

/// <summary>How a removed <c>StatusBarPanel</c> sized itself (#762); the importer translates it to the status label's
/// <see cref="ToolStripStatusLabel.Spring"/> and <see cref="ToolStripItem.AutoSize"/>.</summary>
public enum StatusBarPanelAutoSize {
  /// <summary>As wide as its width says: a label with <see cref="ToolStripItem.AutoSize"/> off.</summary>
  None = 1,

  /// <summary>Shares the bar's spare width: a <see cref="ToolStripStatusLabel.Spring"/> label.</summary>
  Spring = 2,

  /// <summary>As wide as its text and icon: a label with <see cref="ToolStripItem.AutoSize"/> on.</summary>
  Contents = 3,
}

/// <summary>The border of a removed <c>StatusBarPanel</c> (#762); the importer translates it to the status label's
/// <see cref="ToolStripStatusLabel.BorderSides"/> and <see cref="ToolStripStatusLabel.BorderStyle"/>.</summary>
public enum StatusBarPanelBorderStyle {
  /// <summary>No border.</summary>
  None = 1,

  /// <summary>A raised border on all sides.</summary>
  Raised = 2,

  /// <summary>A sunken border on all sides, the panel's default.</summary>
  Sunken = 3,
}

/// <summary>Who draws a removed <c>StatusBarPanel</c> (#762); the importer translates it to the status label's
/// <see cref="ToolStripStatusLabel.OwnerDraw"/>.</summary>
public enum StatusBarPanelStyle {
  /// <summary>The bar shows the panel's text and icon, the panel's default.</summary>
  Text = 1,

  /// <summary>The bar's <see cref="StatusStrip.DrawItem"/> paints the panel.</summary>
  OwnerDraw = 2,
}

/// <summary>
/// <c>StatusBarPanel.MinWidth</c> of the removed status bar (#762) on the status label it becomes: the narrowest a
/// panel of a fixed width gets. Raising it widens such a label that is narrower.
/// </summary>
public static class StatusBarCompat {
  /// <summary>The minimum width of a panel that never set one, as in Windows Forms.</summary>
  private const int DefaultMinWidth = 10;

  private static readonly ConditionalWeakTable<ToolStripStatusLabel, StrongBox<int>> _minWidths = new();

  extension(ToolStripStatusLabel label) {
    /// <summary>The narrowest the label gets while it has a fixed width (<see cref="ToolStripItem.AutoSize"/> off and no
    /// <see cref="ToolStripStatusLabel.Spring"/>); 10 unless set.</summary>
    public int MinWidth {
      get => _minWidths.TryGetValue(label, out var box) ? box.Value : DefaultMinWidth;
      set {
        ArgumentOutOfRangeException.ThrowIfNegative(value);
        _minWidths.AddOrUpdate(label, new(value));
        if (!label.AutoSize && !label.Spring && label.Size.Width < value)
          label.Width = value;
      }
    }
  }
}
