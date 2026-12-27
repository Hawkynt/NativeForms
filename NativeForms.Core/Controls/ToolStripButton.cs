using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// A toolbar button: an icon, an optional caption, and — with <see cref="CheckOnClick"/> — latching
/// toggle behavior. Commands wire up exactly like on a menu item: <see cref="ToolStripItem.Command"/>
/// executes on click and its guard drives the enabled state.
/// </summary>
public class ToolStripButton : ToolStripItem {
  /// <summary>A button's caption doubles as its tooltip by default, as in Windows Forms.</summary>
  private protected override bool DefaultAutoToolTip => true;

  /// <summary>Creates an empty toolbar button.</summary>
  public ToolStripButton() { }

  /// <summary>Creates a toolbar button with the given caption.</summary>
  public ToolStripButton(string text) => this.Text = text;

  /// <summary>Creates a toolbar button with a caption and an icon, as Windows Forms does.</summary>
  /// <param name="text">The caption; <see langword="null"/> for none.</param>
  /// <param name="image">The icon; <see langword="null"/> for none.</param>
  public ToolStripButton(string? text, IImage? image) : base(text, image, (EventHandler?)null) { }

  /// <summary>Creates a toolbar button with a caption, an icon and a <see cref="ToolStripItem.Click"/> handler, as Windows Forms does.</summary>
  /// <param name="text">The caption; <see langword="null"/> for none.</param>
  /// <param name="image">The icon; <see langword="null"/> for none.</param>
  /// <param name="onClick">Subscribed to <see cref="ToolStripItem.Click"/>; <see langword="null"/> for none.</param>
  public ToolStripButton(string? text, IImage? image, EventHandler? onClick) : base(text ?? "", image, onClick) { }

  /// <summary>Creates a toolbar button with a caption, an icon, a <see cref="ToolStripItem.Click"/> handler and a <see cref="ToolStripItem.Name"/>.</summary>
  /// <param name="text">The caption; <see langword="null"/> for none.</param>
  /// <param name="image">The icon; <see langword="null"/> for none.</param>
  /// <param name="onClick">Subscribed to <see cref="ToolStripItem.Click"/>; <see langword="null"/> for none.</param>
  /// <param name="name">The item's <see cref="ToolStripItem.Name"/>; <see langword="null"/> for none.</param>
  public ToolStripButton(string? text, IImage? image, EventHandler? onClick, string? name) : base(text, image, onClick, name) { }

  /// <summary>Whether the button is latched down (toggle state): <see cref="CheckState"/> is
  /// anything but <see cref="NativeForms.CheckState.Unchecked"/>. Setting it picks
  /// <see cref="NativeForms.CheckState.Checked"/> or <see cref="NativeForms.CheckState.Unchecked"/>.</summary>
  public bool Checked {
    get => this.CheckState != CheckState.Unchecked;
    set => this.CheckState = value ? CheckState.Checked : CheckState.Unchecked;
  }

  /// <summary>
  /// The three-valued toggle state. A toolbar button has no mixed glyph of its own, so
  /// <see cref="NativeForms.CheckState.Indeterminate"/> latches it down like
  /// <see cref="NativeForms.CheckState.Checked"/>, as in Windows Forms; the value is kept so the
  /// application reads back what it set.
  /// </summary>
  public CheckState CheckState {
    get => field;
    set {
      if (field == value)
        return;

      var wasChecked = field != CheckState.Unchecked;
      field = value;
      this.NotifyOwner();
      if (wasChecked != (value != CheckState.Unchecked))
        this.CheckedChanged?.Invoke(this, EventArgs.Empty);

      this.CheckStateChanged?.Invoke(this, EventArgs.Empty);
    }
  }

  /// <summary>Whether clicking toggles <see cref="Checked"/> automatically.</summary>
  public bool CheckOnClick { get; set; }

  /// <summary>Raised after <see cref="Checked"/> changes.</summary>
  public event EventHandler? CheckedChanged;

  /// <summary>Raised after <see cref="CheckState"/> changes, including between the two latched
  /// states, which leave <see cref="Checked"/> alone.</summary>
  public event EventHandler? CheckStateChanged;

  /// <inheritdoc/>
  protected override void OnClick(EventArgs e) {
    if (this.CheckOnClick)
      this.Checked = !this.Checked;

    base.OnClick(e);
  }
}
