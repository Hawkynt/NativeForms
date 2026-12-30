using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>
/// A context menu: the same item model and owner-drawn drop-down engine as a <see cref="MenuStrip"/>
/// drop-down, opened at an arbitrary screen point instead of below a bar. Assign one to
/// <see cref="Control.ContextMenuStrip"/> and a right-click on an owner-drawn control opens it at
/// the cursor; <see cref="ToolStripDropDown.Show(Control, System.Drawing.Point)"/> opens it
/// programmatically. It is a component, not a control — it owns no peer until it opens and can serve
/// any number of controls at once.
/// </summary>
/// <remarks>
/// Right-click opening reaches every control: owner-drawn ones open it from their canvas mouse
/// pipeline, and native-widget controls (Button, TextBox …) open it from
/// <see cref="Backends.IControlPeer.ContextMenuRequested"/>, which each backend raises from a
/// right-click or the Menu / Shift+F10 keyboard request. The opening, closing and item events, with
/// the close reason, come from <see cref="ToolStripDropDown"/>.
/// </remarks>
[DesignerCategory("Menus and navigation")]
public class ContextMenuStrip : ToolStripDropDownMenu {
  /// <summary>Creates an empty menu.</summary>
  public ContextMenuStrip() { }

  /// <summary>Creates an empty menu that <paramref name="container"/> disposes along with itself.</summary>
  /// <param name="container">The owner, such as a form's <c>components</c>.</param>
  public ContextMenuStrip(IContainer container) {
    ArgumentNullException.ThrowIfNull(container);
    container.Add(this);
  }

  /// <summary>
  /// Whether the menu opens with a search field as its first row, narrowing the items below it as
  /// you type (PRD §14). Off by default, because it costs the menu its mnemonics: type-to-filter and
  /// mnemonic access are the same keystrokes, so one menu cannot offer both.
  /// </summary>
  /// <remarks>
  /// Worth turning on for the menus that got long enough to be worth searching — a column list, a
  /// set of distinct values, a recent-files list — and worth leaving off for the short verb menus
  /// where a mnemonic is faster than a substring.
  /// </remarks>
  public bool ShowSearchBox { get; set; }

  /// <summary>
  /// The control the menu last opened for: the one right-clicked (or asked for its menu from the keyboard), or the one
  /// passed to <see cref="ToolStripDropDown.Show(Control, System.Drawing.Point)"/>. <see langword="null"/> until it opens
  /// for a control; a show at a screen point keeps the last one. A menu shared by several controls tells its handlers
  /// which one it serves through it.
  /// </summary>
  public Control? SourceControl { get; private set; }

  /// <inheritdoc/>
  private protected override bool Searchable => this.ShowSearchBox;

  /// <inheritdoc/>
  private protected override bool InheritsRightToLeft => this.OwnerItem is null ? this.SourceControl?.IsRightToLeft ?? false : base.InheritsRightToLeft;

  /// <inheritdoc/>
  private protected override void OnShowingFor(Control control) => this.SourceControl = control;
}
