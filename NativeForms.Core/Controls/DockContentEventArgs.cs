using System.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>Names the pane a <see cref="DockPanel"/> event is about.</summary>
/// <param name="content">The pane.</param>
public class DockContentEventArgs(DockContent content) : EventArgs {
  /// <summary>The pane.</summary>
  public DockContent Content { get; } = content;
}

/// <summary>Data for <see cref="DockPanel.ContentClosing"/>: set <see cref="CancelEventArgs.Cancel"/> to keep the pane.</summary>
/// <param name="content">The pane about to close.</param>
public class DockContentClosingEventArgs(DockContent content) : CancelEventArgs {
  /// <summary>The pane about to close.</summary>
  public DockContent Content { get; } = content;
}
