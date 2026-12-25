namespace Hawkynt.NativeForms;

/// <summary>
/// A toolbar button whose whole surface opens a drop-down of its <see cref="ToolStripDropDownItem.DropDownItems"/>
/// through the shared menu engine; the trailing arrow zone just makes the affordance visible.
/// </summary>
public class ToolStripDropDownButton : ToolStripDropDownItem {
  /// <summary>A button's caption doubles as its tooltip by default, as in Windows Forms.</summary>
  private protected override bool DefaultAutoToolTip => true;

  /// <summary>Creates an empty drop-down button.</summary>
  public ToolStripDropDownButton() { }

  /// <summary>Creates a drop-down button with the given caption.</summary>
  public ToolStripDropDownButton(string text) => this.Text = text;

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
