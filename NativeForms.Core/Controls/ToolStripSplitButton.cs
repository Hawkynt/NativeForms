namespace Hawkynt.NativeForms;

/// <summary>
/// A two-zone toolbar button: the main zone clicks like a plain <see cref="ToolStripButton"/> (and
/// runs the attached command), while the separate arrow zone opens the
/// <see cref="ToolStripDropDownItem.DropDownItems"/> drop-down through the shared menu engine.
/// </summary>
/// <remarks>
/// A click on the main zone raises <see cref="ButtonClick"/> (running <see cref="DefaultItem"/> first,
/// when one is set) and then <see cref="ToolStripItem.Click"/>; a press on the arrow zone only opens the
/// drop-down. With a <see cref="ButtonDoubleClick"/> handler attached, the second click of a double
/// click on the main zone raises that instead of a second click.
/// </remarks>
public class ToolStripSplitButton : ToolStripDropDownItem {
  /// <summary>A button's caption doubles as its tooltip by default, as in Windows Forms.</summary>
  private protected override bool DefaultAutoToolTip => true;

  /// <summary>The arrow zone's width a new split button starts with.</summary>
  internal const int DefaultDropDownButtonWidth = 12;

  /// <summary>Creates an empty split button.</summary>
  public ToolStripSplitButton() { }

  /// <summary>Creates a split button with the given caption.</summary>
  public ToolStripSplitButton(string text) => this.Text = text;

  /// <summary>The pixel width of the arrow zone at the trailing edge; at least 0. Defaults to 12.</summary>
  public int DropDownButtonWidth {
    get => field;
    set {
      var width = Math.Max(0, value);
      if (field == width)
        return;

      field = width;
      this.NotifyOwner();
    }
  } = DefaultDropDownButtonWidth;

  /// <summary>
  /// The drop-down item the main zone runs, or <see langword="null"/> for none: a click on the main
  /// zone clicks it before <see cref="ButtonClick"/> is raised — the "repeat the last choice" button.
  /// </summary>
  public ToolStripItem? DefaultItem {
    get => field;
    set {
      if (ReferenceEquals(field, value))
        return;

      field = value;
      this.DefaultItemChanged?.Invoke(this, EventArgs.Empty);
    }
  }

  /// <summary>Raised when the main zone is clicked — not when the arrow zone opens the drop-down.</summary>
  public event EventHandler? ButtonClick;

  /// <summary>Raised when the main zone is double-clicked.</summary>
  public event EventHandler? ButtonDoubleClick;

  /// <summary>Raised after <see cref="DefaultItem"/> changes.</summary>
  public event EventHandler? DefaultItemChanged;

  /// <summary>When the main zone was last clicked, for telling a double click from two clicks.</summary>
  internal long LastButtonClickTicks;

  /// <summary>Whether anyone listens for <see cref="ButtonDoubleClick"/>; only then does a quick second
  /// click count as a double click rather than another click.</summary>
  internal bool WantsButtonDoubleClick => this.ButtonDoubleClick is not null;

  /// <summary>Clicks the main zone as the user would: runs <see cref="DefaultItem"/>, raises
  /// <see cref="ButtonClick"/>, then <see cref="ToolStripItem.Click"/> and the command. A no-op while
  /// the button is not <see cref="ToolStripItem.Enabled"/>.</summary>
  public void PerformButtonClick() {
    if (!this.Enabled)
      return;

    this.OnButtonClick(EventArgs.Empty);
    this.PerformClick();
  }

  /// <summary>Double-clicks the main zone: raises <see cref="ButtonDoubleClick"/>. A no-op while the
  /// button is not <see cref="ToolStripItem.Enabled"/>.</summary>
  internal void PerformButtonDoubleClick() {
    if (this.Enabled)
      this.OnButtonDoubleClick(EventArgs.Empty);
  }

  /// <summary>Runs <see cref="DefaultItem"/> and raises <see cref="ButtonClick"/>.</summary>
  protected virtual void OnButtonClick(EventArgs e) {
    if (this.DefaultItem is { } item && !ReferenceEquals(item, this))
      item.PerformClick();

    this.ButtonClick?.Invoke(this, e);
  }

  /// <summary>Raises <see cref="ButtonDoubleClick"/>.</summary>
  protected virtual void OnButtonDoubleClick(EventArgs e) => this.ButtonDoubleClick?.Invoke(this, e);
}
