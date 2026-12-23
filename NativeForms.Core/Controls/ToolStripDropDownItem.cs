using CancelEventArgs = System.ComponentModel.CancelEventArgs;

namespace Hawkynt.NativeForms;

/// <summary>
/// A strip item that can carry a drop-down of child items: the shared base of
/// <see cref="ToolStripMenuItem"/>, <see cref="ToolStripDropDownButton"/> and
/// <see cref="ToolStripSplitButton"/>, mirroring the Windows Forms hierarchy. The child collection
/// bubbles its changes through this item so the hosting strip repaints (and an open drop-down
/// refreshes) no matter how deep the change happened.
/// </summary>
/// <remarks>
/// <see cref="DropDownOpening"/> runs before the drop-down is measured, so a handler can fill
/// <see cref="DropDownItems"/> on demand; an item with such a handler offers its drop-down (submenu
/// arrow included) even while it has no children yet.
/// </remarks>
public abstract class ToolStripDropDownItem : ToolStripItem {
  private ToolStripDropDown? _dropDown;

  /// <summary>
  /// The drop-down this item opens. Created on first use as a <see cref="ToolStripDropDownMenu"/>, so
  /// leaf items never pay for one; assign another drop-down — a <see cref="ContextMenuStrip"/> shared by
  /// several buttons — to open that instead. Assigning <see langword="null"/> goes back to a fresh default.
  /// </summary>
  public ToolStripDropDown DropDown {
    get => _dropDown ?? this.Attach(new ToolStripDropDownMenu());
    set {
      if (ReferenceEquals(_dropDown, value))
        return;

      if (_dropDown is { } old) {
        old.Items.Changed -= this.OnDropDownItemsChanged;
        if (ReferenceEquals(old.OwnerItem, this))
          old.OwnerItem = null;
      }

      _dropDown = null;
      if (value is not null)
        this.Attach(value);

      this.NotifyOwner();
    }
  }

  /// <summary>The child items shown when this item's drop-down opens: the <see cref="DropDown"/>'s items.</summary>
  public ToolStripItemCollection DropDownItems => this.DropDown.Items;

  /// <summary>Whether a drop-down would show anything — the seam the paint code uses to decide on
  /// the submenu arrow without materializing an empty collection.</summary>
  public bool HasDropDownItems => _dropDown is { Items.Count: > 0 };

  /// <summary>Whether the item offers a drop-down: it has children, or a handler waits to add them
  /// when it opens.</summary>
  internal bool CanOpenDropDown => this.HasDropDownItems || this.DropDownOpening is not null || _dropDown is { HasOpeningHandler: true };

  /// <summary>Raised before the drop-down opens, ahead of the drop-down's own
  /// <see cref="ToolStripDropDown.Opening"/>: add <see cref="DropDownItems"/> here and they show in the
  /// same opening.</summary>
  public event EventHandler? DropDownOpening;

  /// <summary>Raised after the drop-down opened.</summary>
  public event EventHandler? DropDownOpened;

  /// <summary>Raised after the drop-down closed.</summary>
  public event EventHandler? DropDownClosed;

  /// <summary>Raised when an item in the drop-down is clicked, before that item's own
  /// <see cref="ToolStripItem.Click"/>.</summary>
  public event EventHandler<ToolStripItemClickedEventArgs>? DropDownItemClicked;

  /// <summary>Raises <see cref="DropDownOpening"/>.</summary>
  protected virtual void OnDropDownOpening(EventArgs e) => this.DropDownOpening?.Invoke(this, e);

  /// <summary>Raises <see cref="DropDownOpened"/>.</summary>
  protected virtual void OnDropDownOpened(EventArgs e) => this.DropDownOpened?.Invoke(this, e);

  /// <summary>Raises <see cref="DropDownClosed"/>.</summary>
  protected virtual void OnDropDownClosed(EventArgs e) => this.DropDownClosed?.Invoke(this, e);

  /// <summary>Raises <see cref="DropDownItemClicked"/>.</summary>
  protected virtual void OnDropDownItemClicked(ToolStripItemClickedEventArgs e) => this.DropDownItemClicked?.Invoke(this, e);

  /// <summary>
  /// The opening sequence the engine runs before it shows the drop-down: <see cref="DropDownOpening"/>,
  /// then the drop-down's cancelable <see cref="ToolStripDropDown.Opening"/>. Returns whether it may open.
  /// </summary>
  internal bool BeginDropDown(CancelEventArgs e) {
    this.OnDropDownOpening(EventArgs.Empty);
    this.DropDown.RaiseOpening(e);
    return !e.Cancel;
  }

  internal void RaiseDropDownOpened() => this.OnDropDownOpened(EventArgs.Empty);

  internal void RaiseDropDownClosed() => this.OnDropDownClosed(EventArgs.Empty);

  internal void RaiseDropDownItemClicked(ToolStripItemClickedEventArgs e) => this.OnDropDownItemClicked(e);

  /// <summary>Makes <paramref name="dropDown"/> this item's drop-down and listens to its items.</summary>
  private ToolStripDropDown Attach(ToolStripDropDown dropDown) {
    _dropDown = dropDown;
    dropDown.OwnerItem = this;
    dropDown.Items.Changed += this.OnDropDownItemsChanged;
    return dropDown;
  }

  /// <summary>A child changed somewhere below; the hosting strip repaints.</summary>
  private void OnDropDownItemsChanged(object? sender, EventArgs e) => this.NotifyOwner();
}
