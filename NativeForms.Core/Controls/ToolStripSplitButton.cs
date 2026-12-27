using System.Drawing;
using Hawkynt.NativeForms.Drawing;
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

  /// <summary>Creates a split button with a caption and an icon, as Windows Forms does.</summary>
  /// <param name="text">The caption; <see langword="null"/> for none.</param>
  /// <param name="image">The icon; <see langword="null"/> for none.</param>
  public ToolStripSplitButton(string? text, IImage? image) : base(text, image, (EventHandler?)null) { }

  /// <summary>Creates a split button with a caption, an icon and a <see cref="ToolStripItem.Click"/> handler, as Windows Forms does.</summary>
  /// <param name="text">The caption; <see langword="null"/> for none.</param>
  /// <param name="image">The icon; <see langword="null"/> for none.</param>
  /// <param name="onClick">Subscribed to <see cref="ToolStripItem.Click"/>; <see langword="null"/> for none.</param>
  public ToolStripSplitButton(string? text, IImage? image, EventHandler? onClick) : base(text, image, onClick) { }

  /// <summary>Creates a split button with a caption, an icon, a <see cref="ToolStripItem.Click"/> handler and a <see cref="ToolStripItem.Name"/>.</summary>
  /// <param name="text">The caption; <see langword="null"/> for none.</param>
  /// <param name="image">The icon; <see langword="null"/> for none.</param>
  /// <param name="onClick">Subscribed to <see cref="ToolStripItem.Click"/>; <see langword="null"/> for none.</param>
  /// <param name="name">The item's <see cref="ToolStripItem.Name"/>; <see langword="null"/> for none.</param>
  public ToolStripSplitButton(string? text, IImage? image, EventHandler? onClick, string? name) : base(text, image, onClick, name) { }

  /// <summary>Creates a split button with a caption, an icon and the items of its drop-down.</summary>
  /// <param name="text">The caption; <see langword="null"/> for none.</param>
  /// <param name="image">The icon; <see langword="null"/> for none.</param>
  /// <param name="dropDownItems">The drop-down's items, in order.</param>
  public ToolStripSplitButton(string? text, IImage? image, params ToolStripItem[]? dropDownItems) : base(text, image, dropDownItems) { }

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

  /// <summary>Puts <see cref="DropDownButtonWidth"/> back to its default, 12.</summary>
  public virtual void ResetDropDownButtonWidth() => this.DropDownButtonWidth = DefaultDropDownButtonWidth;

  /// <summary>The item's size: its slot on the strip, or the designed <see cref="ToolStripItem.Size"/> off it.</summary>
  private Size PartsSize => this.Bounds is { IsEmpty: false } slot ? slot.Size : this.Size;

  /// <summary>The main (button) zone, in item coordinates: everything left of the splitter.</summary>
  public Rectangle ButtonBounds {
    get {
      var size = this.PartsSize;
      return new(0, 0, Math.Max(0, size.Width - Math.Min(size.Width, this.DropDownButtonWidth) - SplitterWidth), size.Height);
    }
  }

  /// <summary>The one-pixel splitter between the two zones, in item coordinates.</summary>
  public Rectangle SplitterBounds => this.ButtonBounds is var button ? new(button.Right, 0, SplitterWidth, button.Height) : default;

  /// <summary>The arrow zone at the trailing edge, in item coordinates; the zone a press opens the drop-down from.</summary>
  public Rectangle DropDownButtonBounds {
    get {
      var size = this.PartsSize;
      var width = Math.Min(size.Width, this.DropDownButtonWidth);
      return new(size.Width - width, 0, width, size.Height);
    }
  }

  /// <summary>Whether the main zone is held down.</summary>
  public bool ButtonPressed => this.Pressed;

  /// <summary>Whether the main zone shows hot: the item is highlighted or its drop-down is open.</summary>
  public bool ButtonSelected => this.Selected || this.DropDownButtonPressed;

  /// <summary>Whether the arrow zone shows pressed: the drop-down is open.</summary>
  public bool DropDownButtonPressed => this.IsDropDownOpen;

  /// <summary>Whether the arrow zone shows hot: the item is highlighted.</summary>
  public bool DropDownButtonSelected => this.Selected;

  /// <summary>The splitter's width between the zones.</summary>
  private const int SplitterWidth = 1;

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
