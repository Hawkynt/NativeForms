using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// A toolbar button whose whole surface opens a drop-down of its <see cref="ToolStripDropDownItem.DropDownItems"/>
/// through the shared menu engine; the trailing arrow zone just makes the affordance visible.
/// </summary>
public partial class ToolStripDropDownButton : ToolStripDropDownItem {
  /// <summary>A button's caption doubles as its tooltip by default, as in Windows Forms.</summary>
  protected override bool DefaultAutoToolTip => true;

  /// <summary>Creates an empty drop-down button.</summary>
  public ToolStripDropDownButton() { }

  /// <summary>Creates a drop-down button with the given caption.</summary>
  public ToolStripDropDownButton(string text) => this.Text = text;

  /// <summary>Creates a drop-down button with a caption and an icon, as Windows Forms does.</summary>
  /// <param name="text">The caption; <see langword="null"/> for none.</param>
  /// <param name="image">The icon; <see langword="null"/> for none.</param>
  public ToolStripDropDownButton(string? text, IImage? image) : base(text, image, (EventHandler?)null) { }

  /// <summary>Creates a drop-down button with a caption, an icon and a <see cref="ToolStripItem.Click"/> handler, as Windows Forms does.</summary>
  /// <param name="text">The caption; <see langword="null"/> for none.</param>
  /// <param name="image">The icon; <see langword="null"/> for none.</param>
  /// <param name="onClick">Subscribed to <see cref="ToolStripItem.Click"/>; <see langword="null"/> for none.</param>
  public ToolStripDropDownButton(string? text, IImage? image, EventHandler? onClick) : base(text, image, onClick) { }

  /// <summary>Creates a drop-down button with a caption, an icon, a <see cref="ToolStripItem.Click"/> handler and a <see cref="ToolStripItem.Name"/>.</summary>
  /// <param name="text">The caption; <see langword="null"/> for none.</param>
  /// <param name="image">The icon; <see langword="null"/> for none.</param>
  /// <param name="onClick">Subscribed to <see cref="ToolStripItem.Click"/>; <see langword="null"/> for none.</param>
  /// <param name="name">The item's <see cref="ToolStripItem.Name"/>; <see langword="null"/> for none.</param>
  public ToolStripDropDownButton(string? text, IImage? image, EventHandler? onClick, string? name) : base(text, image, onClick, name) { }

  /// <summary>Creates a drop-down button with a caption, an icon and the items of its drop-down.</summary>
  /// <param name="text">The caption; <see langword="null"/> for none.</param>
  /// <param name="image">The icon; <see langword="null"/> for none.</param>
  /// <param name="dropDownItems">The drop-down's items, in order.</param>
  public ToolStripDropDownButton(string? text, IImage? image, params ToolStripItem[]? dropDownItems) : base(text, image, dropDownItems) { }

  /// <summary>
  /// Whether the trailing arrow is drawn. Off, the button is as wide as its icon and caption and
  /// looks like a plain button — the whole surface still opens the drop-down. Defaults to
  /// <see langword="true"/>.
  /// </summary>
  public bool ShowDropDownArrow {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.NotifyOwner();
    }
  } = true;
}
