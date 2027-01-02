using System.Runtime.CompilerServices;
using System.Drawing;
using Hawkynt.NativeForms.Drawing;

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

/// <summary>A click on a panel of a removed <c>StatusBar</c>, as <c>System.Windows.Forms.StatusBarPanelClickEventArgs</c> (#1135):
/// the status label the panel became, and the button, clicks and place in the bar.</summary>
public class StatusBarPanelClickEventArgs : MouseEventArgs {
  /// <summary>A click on <paramref name="statusBarPanel"/>.</summary>
  public StatusBarPanelClickEventArgs(ToolStripStatusLabel statusBarPanel, MouseButtons button, int clicks, int x, int y) : base(button, clicks, x, y, 0)
    => this.StatusBarPanel = statusBarPanel;

  /// <summary>The label clicked.</summary>
  public ToolStripStatusLabel StatusBarPanel { get; }
}

/// <summary>Handles a click on a panel, as <c>System.Windows.Forms.StatusBarPanelClickEventHandler</c> (#1135).</summary>
public delegate void StatusBarPanelClickEventHandler(object sender, StatusBarPanelClickEventArgs e);

/// <summary>
/// What the removed status bar (#762) had and the status strip it becomes does not: <c>StatusBar.ShowPanels</c>,
/// <c>StatusBar.PanelClick</c> of every mouse button (#1135), and <c>StatusBarPanel.MinWidth</c>, the narrowest a panel of
/// a fixed width gets. Raising it widens such a label that is narrower.
/// </summary>
public static class StatusBarCompat {
  /// <summary>The minimum width of a panel that never set one, as in Windows Forms.</summary>
  private const int DefaultMinWidth = 10;

  private static readonly ConditionalWeakTable<ToolStripStatusLabel, StrongBox<int>> _minWidths = new();

  /// <summary>Whether a bar shows its panels; a bar that is not listed does.</summary>
  private static readonly ConditionalWeakTable<StatusStrip, StrongBox<bool>> _shown = new();

  extension(StatusStrip bar) {
    /// <summary>
    /// Whether the bar shows its items, as WinForms' <c>StatusBar.ShowPanels</c>; while it is <see langword="false"/>
    /// they are hidden, added ones too, and the bar shows its <see cref="Control.Text"/>. A status strip shows its items
    /// until this is set.
    /// </summary>
    public bool ShowPanels {
      get => !_shown.TryGetValue(bar, out var shown) || shown.Value;
      set {
        ArgumentNullException.ThrowIfNull(bar);
        if (_shown.TryGetValue(bar, out var shown))
          shown.Value = value;
        else if (value)
          return;
        else {
          _shown.Add(bar, new(false));
          bar.ItemAdded += HideAdded;
          bar.Paint += PaintText;
          bar.TextChanged += Repaint;
        }

        foreach (var item in bar.Items)
          item.Available = value;
        bar.Invalidate();
      }
    }
  }

  /// <summary>
  /// Sets <c>ShowPanels</c> of a bar whose text a label of its own shows, as the import gives one in
  /// <c>InitializeComponent</c>: that label and the other items take turns.
  /// </summary>
  /// <param name="bar">The status bar.</param>
  /// <param name="text">The label that shows the bar's text.</param>
  /// <param name="value">Whether the panels are shown rather than the text.</param>
  public static void SetShowPanels(StatusStrip bar, ToolStripStatusLabel text, bool value) {
    ArgumentNullException.ThrowIfNull(bar);
    ArgumentNullException.ThrowIfNull(text);
    foreach (var item in bar.Items)
      item.Available = value != (item == text);
  }

  /// <summary>The handlers of each bar's panel clicks, and the label that shows its text, which is no panel.</summary>
  private static readonly ConditionalWeakTable<StatusStrip, PanelClicks> _clicks = new();

  private sealed class PanelClicks {
    public StatusBarPanelClickEventHandler? Handler;
    public ToolStripStatusLabel? Text;
    public ToolStripItem? Pressed;
    public int Clicks;
  }

  /// <summary>
  /// Calls <paramref name="handler"/> for a click of any mouse button on a label of the bar, as WinForms'
  /// <c>StatusBar.PanelClick</c>.
  /// </summary>
  /// <param name="bar">The status bar.</param>
  /// <param name="handler">What to call.</param>
  /// <param name="text">The label that shows the bar's text where the import gave it one; clicks on it are not a panel's.</param>
  public static void AddPanelClick(StatusStrip bar, StatusBarPanelClickEventHandler? handler, ToolStripStatusLabel? text = null) {
    ArgumentNullException.ThrowIfNull(bar);
    if (!_clicks.TryGetValue(bar, out var clicks)) {
      _clicks.Add(bar, clicks = new());
      bar.MouseDown += PressPanel;
      bar.MouseUp += ReleasePanel;
    }

    clicks.Handler += handler;
    clicks.Text ??= text;
  }

  /// <summary>Takes a handler <see cref="AddPanelClick"/> added away again.</summary>
  public static void RemovePanelClick(StatusStrip bar, StatusBarPanelClickEventHandler? handler) {
    ArgumentNullException.ThrowIfNull(bar);
    if (_clicks.TryGetValue(bar, out var clicks))
      clicks.Handler -= handler;
  }

  private static void PressPanel(object? sender, MouseEventArgs e) {
    if (sender is StatusStrip bar && _clicks.TryGetValue(bar, out var clicks))
      (clicks.Pressed, clicks.Clicks) = (bar.GetItemAt(e.Location), Math.Max(1, e.Clicks));
  }

  private static void ReleasePanel(object? sender, MouseEventArgs e) {
    if (sender is not StatusStrip bar || !_clicks.TryGetValue(bar, out var clicks) || clicks.Handler is not { } handler)
      return;
    if (bar.GetItemAt(e.Location) is ToolStripStatusLabel { Enabled: true } panel && ReferenceEquals(panel, clicks.Pressed) && !ReferenceEquals(panel, clicks.Text))
      handler(bar, new(panel, e.Button, clicks.Clicks, e.X, e.Y));
  }

  private static void HideAdded(object? sender, ToolStripItemEventArgs e) {
    if (sender is StatusStrip { ShowPanels: false } && e.Item is { } item)
      item.Available = false;
  }

  private static void Repaint(object? sender, EventArgs e) => (sender as StatusStrip)?.Invalidate();

  private static void PaintText(object? sender, PaintEventArgs e) {
    if (sender is not StatusStrip { ShowPanels: false, Text: { Length: > 0 } text } bar)
      return;
    var right = bar.SizingGrip ? bar.SizeGripBounds.Left : bar.Width;
    e.Graphics.DrawText(text, bar.Font, bar.Enabled ? bar.ForeColor : SystemColors.GrayText, new(TextInset, 0, Math.Max(0, right - TextInset), bar.Height), ContentAlignment.MiddleLeft, TextTrimming.Ellipsis);
  }

  /// <summary>The space left of the bar's text, that of a status label.</summary>
  private const int TextInset = 4;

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
