namespace Hawkynt.NativeForms;

/// <summary>
/// A status-bar panel: caption plus optional icon. With <see cref="Spring"/> set the panel absorbs
/// whatever width the fixed panels leave over — several springs share the leftover equally — which
/// is how the classic "message area | details | clock" status-bar layout is built. A status label is a
/// <see cref="ToolStripLabel"/>, so it can be a link as well, and <see cref="BorderSides"/> frames it
/// in a <see cref="BorderStyle"/>.
/// </summary>
public class ToolStripStatusLabel : ToolStripLabel {
  /// <summary>Creates an empty status label.</summary>
  public ToolStripStatusLabel() { }

  /// <summary>Creates a status label with the given caption.</summary>
  public ToolStripStatusLabel(string text) => this.Text = text;

  /// <summary>A status panel shows data (paths, names) and is never keyboard-navigated, so
  /// <c>&amp;</c> is shown as typed unless <see cref="ToolStripItem.UseMnemonic"/> is turned on.</summary>
  private protected override bool DefaultUseMnemonic => false;

  /// <summary>Whether this panel stretches to absorb the width the fixed panels leave unused.</summary>
  public bool Spring {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.NotifyOwner();
    }
  }

  /// <summary>Which edges carry a border; <see cref="ToolStripStatusLabelBorderSides.None"/> for none.</summary>
  public ToolStripStatusLabelBorderSides BorderSides {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.NotifyOwner();
    }
  }

  /// <summary>How the edges in <see cref="BorderSides"/> are drawn. Defaults to
  /// <see cref="Border3DStyle.Flat"/>.</summary>
  public Border3DStyle BorderStyle {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.NotifyOwner();
    }
  } = Border3DStyle.Flat;
}
