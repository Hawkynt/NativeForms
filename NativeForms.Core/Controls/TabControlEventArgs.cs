namespace Hawkynt.NativeForms;

/// <summary>Identifies the page a <see cref="TabControl"/> event is about.</summary>
public sealed class TabPageEventArgs(TabPage page, int index) : EventArgs {
  /// <summary>The page the event concerns.</summary>
  public TabPage Page { get; } = page;

  /// <summary>The page's index within <see cref="TabControl.TabPages"/> at the time of the event.</summary>
  public int Index { get; } = index;
}

/// <summary>
/// Identifies the page whose close button was pressed, and lets a handler veto the close by setting
/// <see cref="System.ComponentModel.CancelEventArgs.Cancel"/> — the page then stays in the control.
/// </summary>
public sealed class TabPageCancelEventArgs(TabPage page, int index)
    : System.ComponentModel.CancelEventArgs {
  /// <summary>The page about to close.</summary>
  public TabPage Page { get; } = page;

  /// <summary>The page's index within <see cref="TabControl.TabPages"/>.</summary>
  public int Index { get; } = index;
}

/// <summary>Which step of a page switch a <see cref="TabControl"/> selection event reports, matching <c>System.Windows.Forms.TabControlAction</c>.</summary>
public enum TabControlAction {
  /// <summary>The page is about to be selected (<see cref="TabControl.Selecting"/>).</summary>
  Selecting,

  /// <summary>The page has been selected (<see cref="TabControl.Selected"/>).</summary>
  Selected,

  /// <summary>The page is about to be left (<see cref="TabControl.Deselecting"/>).</summary>
  Deselecting,

  /// <summary>The page has been left (<see cref="TabControl.Deselected"/>).</summary>
  Deselected,
}

/// <summary>The page a <see cref="TabControl.Selected"/> or <see cref="TabControl.Deselected"/> event reports.</summary>
public class TabControlEventArgs(TabPage? tabPage, int tabPageIndex, TabControlAction action) : EventArgs {
  /// <summary>The page selected or left; <see langword="null"/> when there was none.</summary>
  public TabPage? TabPage { get; } = tabPage;

  /// <summary>The page's index within <see cref="TabControl.TabPages"/>, or -1 when there was none.</summary>
  public int TabPageIndex { get; } = tabPageIndex;

  /// <summary>Which step of the switch this is.</summary>
  public TabControlAction Action { get; } = action;
}

/// <summary>
/// The page a <see cref="TabControl.Selecting"/> or <see cref="TabControl.Deselecting"/> event
/// reports; setting <see cref="System.ComponentModel.CancelEventArgs.Cancel"/> keeps the current
/// page selected and stops the switch.
/// </summary>
public class TabControlCancelEventArgs(TabPage? tabPage, int tabPageIndex, bool cancel, TabControlAction action)
    : System.ComponentModel.CancelEventArgs(cancel) {
  /// <summary>The page about to be selected or left; <see langword="null"/> when there is none.</summary>
  public TabPage? TabPage { get; } = tabPage;

  /// <summary>The page's index within <see cref="TabControl.TabPages"/>, or -1 when there is none.</summary>
  public int TabPageIndex { get; } = tabPageIndex;

  /// <summary>Which step of the switch this is.</summary>
  public TabControlAction Action { get; } = action;
}
