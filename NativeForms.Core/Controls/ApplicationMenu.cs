using CancelEventArgs = System.ComponentModel.CancelEventArgs;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>The recent item a <see cref="ApplicationMenu.RecentItemClicked"/> event is about.</summary>
public sealed class RecentItemEventArgs(RecentItem item) : EventArgs {
  /// <summary>The item that was chosen.</summary>
  public RecentItem Item { get; } = item;
}

/// <summary>
/// The light alternative to a <see cref="Backstage"/> behind <see cref="Ribbon.ApplicationButton"/>:
/// a <see cref="ContextMenuStrip"/> with the application's commands in <see cref="ToolStripDropDown.Items"/>
/// and, below them, a recent-items section filled from <see cref="RecentItems"/> each time it opens —
/// pinned entries first, each showing the file name with the full path as its tooltip.
/// </summary>
/// <remarks>
/// The recent section is rebuilt on every open, so it always shows the list as it is now; the items it
/// adds are its own and are removed again on the next open. A click on one raises
/// <see cref="RecentItemClicked"/> rather than an item <c>Click</c> the application would have to wire.
/// </remarks>
[DesignerCategory("Menus and navigation")]
public class ApplicationMenu : ContextMenuStrip {
  private readonly List<ToolStripItem> _recentRows = [];

  /// <summary>Creates an empty application menu.</summary>
  public ApplicationMenu() => this.Opening += this.OnOwnOpening;

  /// <summary>The list shown below the commands, or <see langword="null"/> for none.</summary>
  public RecentItems? RecentItems { get; set; }

  /// <summary>The heading of the recent section. Defaults to "Recent".</summary>
  public string RecentTitle { get; set; } = "Recent";

  /// <summary>How many recent entries the menu shows at most. Defaults to 10.</summary>
  public int MaxRecentShown { get; set; } = 10;

  /// <summary>Raised when an entry of the recent section is chosen.</summary>
  public event EventHandler<RecentItemEventArgs>? RecentItemClicked;

  /// <summary>Raises <see cref="RecentItemClicked"/>.</summary>
  protected virtual void OnRecentItemClicked(RecentItemEventArgs e) => this.RecentItemClicked?.Invoke(this, e);

  private void OnOwnOpening(object? sender, CancelEventArgs e) => this.RebuildRecentSection();

  /// <summary>Replaces the recent rows from the last open with the list as it is now.</summary>
  internal void RebuildRecentSection() {
    for (var i = 0; i < _recentRows.Count; ++i)
      this.Items.Remove(_recentRows[i]);

    _recentRows.Clear();
    if (this.RecentItems is not { Count: > 0 } recent || this.MaxRecentShown <= 0)
      return;

    if (this.Items.Count > 0)
      this.AddRow(new ToolStripSeparator());

    this.AddRow(new ToolStripMenuItem(this.RecentTitle) { Enabled = false });
    var shown = Math.Min(recent.Count, this.MaxRecentShown);
    for (var i = 0; i < shown; ++i) {
      var item = recent[i];

      // A pinned block is set off from the rest by its own separator, as the pin sorts it first.
      if (i > 0 && recent[i - 1].Pinned && !item.Pinned)
        this.AddRow(new ToolStripSeparator());

      var row = new ToolStripMenuItem(item.DisplayName) { ToolTipText = item.Path, Tag = item };
      row.Click += this.OnRecentRowClick;
      this.AddRow(row);
    }
  }

  private void AddRow(ToolStripItem row) {
    _recentRows.Add(row);
    this.Items.Add(row);
  }

  private void OnRecentRowClick(object? sender, EventArgs e) {
    if (sender is ToolStripItem { Tag: RecentItem item })
      this.OnRecentItemClicked(new RecentItemEventArgs(item));
  }
}
