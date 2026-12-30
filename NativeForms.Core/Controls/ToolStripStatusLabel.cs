using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// A status-bar panel: caption plus optional icon. With <see cref="Spring"/> set the panel absorbs
/// whatever width the fixed panels leave over — several springs share the leftover equally — which
/// is how the classic "message area | details | clock" status-bar layout is built. A status label is a
/// <see cref="ToolStripLabel"/>, so it can be a link as well, and <see cref="BorderSides"/> frames it
/// in a <see cref="BorderStyle"/>.
/// </summary>
public partial class ToolStripStatusLabel : ToolStripLabel, IAutomationLiveRegion {
  /// <inheritdoc/>
  private protected override Padding WindowsFormsMargin(bool status) => new(0, 3, 0, 2);

  /// <summary>Creates an empty status label.</summary>
  public ToolStripStatusLabel() { }

  /// <summary>Creates a status label with the given caption.</summary>
  public ToolStripStatusLabel(string text) => this.Text = text;

  /// <summary>Creates a status label with a caption and an icon, as Windows Forms does.</summary>
  /// <param name="text">The caption; <see langword="null"/> for none.</param>
  /// <param name="image">The icon; <see langword="null"/> for none.</param>
  public ToolStripStatusLabel(string? text, IImage? image) => this.InitializeFrom(text, image, null, null);

  /// <summary>Creates a status label with a caption, an icon and a <see cref="ToolStripItem.Click"/> handler, as Windows Forms does.</summary>
  /// <param name="text">The caption; <see langword="null"/> for none.</param>
  /// <param name="image">The icon; <see langword="null"/> for none.</param>
  /// <param name="onClick">Subscribed to <see cref="ToolStripItem.Click"/>; <see langword="null"/> for none.</param>
  public ToolStripStatusLabel(string? text, IImage? image, EventHandler? onClick) {
    this.Text = text ?? "";
    this.Image = image;
    this.Click += onClick;
  }

  /// <summary>Creates a status label with a caption, an icon, a <see cref="ToolStripItem.Click"/> handler and a <see cref="ToolStripItem.Name"/>.</summary>
  /// <param name="text">The caption; <see langword="null"/> for none.</param>
  /// <param name="image">The icon; <see langword="null"/> for none.</param>
  /// <param name="onClick">Subscribed to <see cref="ToolStripItem.Click"/>; <see langword="null"/> for none.</param>
  /// <param name="name">The item's <see cref="ToolStripItem.Name"/>; <see langword="null"/> for none.</param>
  public ToolStripStatusLabel(string? text, IImage? image, EventHandler? onClick, string? name) => this.InitializeFrom(text, image, onClick, name);

  /// <summary>A status panel shows data (paths, names) and is never keyboard-navigated, so
  /// <c>&amp;</c> is shown as typed unless <see cref="ToolStripItem.UseMnemonic"/> is turned on.</summary>
  private protected override bool DefaultUseMnemonic => false;

  /// <summary>
  /// Whether a screen reader announces the panel's new text when it changes, and how urgently — the live
  /// region a status bar is for. <see cref="AutomationLiveSetting.Off"/> by default. The hosting
  /// <see cref="StatusStrip"/> makes the announcement.
  /// </summary>
  public AutomationLiveSetting LiveSetting { get; set; }

  /// <inheritdoc/>
  protected override void OnTextChanged(EventArgs e) {
    base.OnTextChanged(e);
    if (this.LiveSetting != AutomationLiveSetting.Off)
      this.Collection?.NotifyLiveRegion(this);
  }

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

  /// <summary>
  /// Whether the application draws the panel's content: its <see cref="StatusStrip"/> raises
  /// <see cref="StatusStrip.DrawItem"/> instead of painting the icon and the caption, and still draws the border. The
  /// panel keeps the width it would have, so an owner-drawn one is usually fixed or a <see cref="Spring"/>.
  /// </summary>
  public bool OwnerDraw {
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
