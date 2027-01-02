using System.Text;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// A menu entry: caption with mnemonic, optional icon, check or radio mark, keyboard shortcut and a
/// nested drop-down of child items. Radio behavior comes from <see cref="CheckedGroup"/> — checking
/// an item unchecks every sibling in the same group and both paint as radio bullets, sparing the
/// manual sibling bookkeeping classic Windows Forms demands.
/// </summary>
public partial class ToolStripMenuItem : ToolStripDropDownItem {
  /// <inheritdoc/>
  private protected override Padding WindowsFormsMargin(bool status) => Padding.Empty;

  private CheckState _checkState;

  /// <summary>Creates an empty menu item.</summary>
  public ToolStripMenuItem() { }

  /// <summary>Creates a menu item with the given caption.</summary>
  public ToolStripMenuItem(string text) => this.Text = text;

  /// <summary>Creates a menu item with a caption, an icon and a <see cref="ToolStripItem.Click"/> handler, as Windows Forms does.</summary>
  /// <param name="text">The caption; <see langword="null"/> for none.</param>
  /// <param name="image">The icon; <see langword="null"/> for none.</param>
  /// <param name="onClick">Subscribed to <see cref="ToolStripItem.Click"/>; <see langword="null"/> for none.</param>
  public ToolStripMenuItem(string? text, IImage? image, EventHandler? onClick) {
    this.Text = text ?? "";
    this.Image = image;
    this.Click += onClick;
  }

  /// <summary>Creates a menu item with a caption, an icon, a <see cref="ToolStripItem.Click"/> handler and a <see cref="ShortcutKeys"/> chord.</summary>
  /// <param name="text">The caption; <see langword="null"/> for none.</param>
  /// <param name="image">The icon; <see langword="null"/> for none.</param>
  /// <param name="onClick">Subscribed to <see cref="ToolStripItem.Click"/>; <see langword="null"/> for none.</param>
  /// <param name="shortcutKeys">The shortcut chord, for example <c>Keys.Control | Keys.O</c>.</param>
  public ToolStripMenuItem(string? text, IImage? image, EventHandler? onClick, Keys shortcutKeys) : this(text, image, onClick)
    => this.ShortcutKeys = shortcutKeys;

  /// <summary>Creates a menu item with a caption, an icon and the items of its drop-down.</summary>
  /// <param name="text">The caption; <see langword="null"/> for none.</param>
  /// <param name="image">The icon; <see langword="null"/> for none.</param>
  /// <param name="dropDownItems">The drop-down's items, in order.</param>
  public ToolStripMenuItem(string? text, IImage? image, params ToolStripItem[]? dropDownItems) : this(text, image, (EventHandler?)null) {
    if (dropDownItems is { Length: > 0 })
      this.DropDownItems.AddRange(dropDownItems);
  }

  /// <summary>
  /// Whether the item shows its check (or radio) mark: <see cref="CheckState"/> is anything but
  /// <see cref="NativeForms.CheckState.Unchecked"/>. Checking an item that belongs to a
  /// <see cref="CheckedGroup"/> unchecks its sibling group members.
  /// </summary>
  public bool Checked {
    get => _checkState != CheckState.Unchecked;
    set => this.CheckState = value ? CheckState.Checked : CheckState.Unchecked;
  }

  /// <summary>
  /// The three-valued check state. <see cref="NativeForms.CheckState.Indeterminate"/> paints the
  /// mixed mark (a bar) in the check column, the menu counterpart of a mixed check box — "some of
  /// the selection is bold". <see cref="Checked"/> reads <see langword="true"/> for it, as in
  /// Windows Forms.
  /// </summary>
  public CheckState CheckState {
    get => _checkState;
    set {
      if (_checkState == value)
        return;

      var wasChecked = _checkState != CheckState.Unchecked;
      _checkState = value;
      if (value != CheckState.Unchecked)
        this.UncheckGroupSiblings();

      this.NotifyOwner();
      if (wasChecked != (value != CheckState.Unchecked))
        this.CheckedChanged?.Invoke(this, EventArgs.Empty);

      this.CheckStateChanged?.Invoke(this, EventArgs.Empty);
    }
  }

  /// <summary>Whether clicking the item toggles <see cref="Checked"/> automatically.</summary>
  public bool CheckOnClick { get; set; }

  /// <summary>
  /// The radio group this item belongs to, or <see langword="null"/> for an ordinary check item.
  /// Members of one group are mutually exclusive among their siblings and paint a bullet instead
  /// of a check mark.
  /// </summary>
  public string? CheckedGroup { get; set; }

  /// <summary>The shortcut chord that activates this item, for example <c>Keys.Control | Keys.S</c>,
  /// or <see cref="Keys.None"/>. Dispatched by the owning <see cref="MenuStrip"/>.</summary>
  public Keys ShortcutKeys {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      _shortcutText = null;
      this.NotifyOwner();
    }
  }

  /// <summary>Clicks the item when <paramref name="keyData"/> is its <see cref="ShortcutKeys"/> and it is enabled.</summary>
  /// <inheritdoc/>
  protected internal override bool ProcessCmdKey(ref Message m, Keys keyData) {
    if (keyData == Keys.None || keyData != this.ShortcutKeys || !this.Enabled)
      return base.ProcessCmdKey(ref m, keyData);

    this.PerformClick();
    return true;
  }

  /// <summary>
  /// Whether the item is one of the entries <see cref="MenuStrip.MdiWindowListItem"/>'s drop-down lists for the MDI
  /// container's children, which the menu bar adds and removes itself, rather than one of the menu's own items.
  /// </summary>
  public bool IsMdiWindowListEntry => this.IsWindowListEntry;

  /// <summary>Whether the menu bar generated this item for its MDI window list.</summary>
  internal virtual bool IsWindowListEntry => false;

  /// <summary>Overrides the shortcut text shown right-aligned in the drop-down;
  /// <see langword="null"/> renders the formatted <see cref="ShortcutKeys"/>.</summary>
  public string? ShortcutKeyDisplayString {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      _shortcutText = null;
      this.NotifyOwner();
    }
  }

  /// <summary>Raised after <see cref="Checked"/> changes.</summary>
  public event EventHandler? CheckedChanged;

  /// <summary>Raised after <see cref="CheckState"/> changes, including between the two marked
  /// states, which leave <see cref="Checked"/> alone.</summary>
  public event EventHandler? CheckStateChanged;

  /// <summary>
  /// Whether the drop-down row shows the shortcut text right-aligned. Off hides the text only: the
  /// chord in <see cref="ShortcutKeys"/> still fires the item. Defaults to <see langword="true"/>.
  /// </summary>
  public bool ShowShortcutKeys {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.NotifyOwner();
    }
  } = true;

  private string? _shortcutText;

  /// <summary>The shortcut text to render: the explicit display string, else the formatted chord.
  /// Cached so the paint path never re-formats.</summary>
  internal string ShortcutText => !this.ShowShortcutKeys ? string.Empty : (_shortcutText ??= this.ShortcutKeyDisplayString ?? FormatShortcut(this.ShortcutKeys == Keys.None && this.Command is ComponentModel.RoutedCommand { InputGestures: [var gesture, ..] } ? gesture : this.ShortcutKeys));

  /// <summary>A <see cref="ComponentModel.RoutedCommand"/> brings its first key along, which the row shows where it has none of its own.</summary>
  /// <inheritdoc/>
  protected override void OnCommandChanged(EventArgs e) {
    _shortcutText = null;
    base.OnCommandChanged(e);
  }

  /// <inheritdoc/>
  protected override void OnClick(EventArgs e) {
    if (this.CheckOnClick)
      this.Checked = this.CheckedGroup is null ? !this.Checked : true;

    base.OnClick(e);
  }

  /// <summary>Renders a shortcut chord as its display text, for example <c>"Ctrl+Shift+S"</c>.</summary>
  internal static string FormatShortcut(Keys shortcut) {
    if (shortcut == Keys.None)
      return string.Empty;

    var builder = new StringBuilder();
    if ((shortcut & Keys.Control) != 0)
      builder.Append(Strings.ShortcutControlPrefix);
    if ((shortcut & Keys.Shift) != 0)
      builder.Append(Strings.ShortcutShiftPrefix);
    if ((shortcut & Keys.Alt) != 0)
      builder.Append(Strings.ShortcutAltPrefix);

    var code = shortcut & Keys.KeyCode;

    // The OEM keys show the US key cap: their member names are aliased (Oem2 = OemQuestion), so
    // ToString would pick either, and neither reads like a shortcut.
    var cap = code switch {
      Keys.OemSemicolon => ";",
      Keys.Oemplus => "=",
      Keys.Oemcomma => ",",
      Keys.OemMinus => "-",
      Keys.OemPeriod => ".",
      Keys.OemQuestion => "/",
      Keys.Oemtilde => "`",
      Keys.OemOpenBrackets => "[",
      Keys.OemPipe => "\\",
      Keys.OemCloseBrackets => "]",
      Keys.OemQuotes => "'",
      _ => null,
    };
    if (cap is not null)
      return builder.Append(cap).ToString();

    var name = code.ToString();

    // Digits are declared as D0…D9; the display drops the prefix.
    if (name.Length == 2 && name[0] == 'D' && char.IsAsciiDigit(name[1]))
      name = name[1..];

    return builder.Append(name).ToString();
  }

  /// <summary>Turns off every sibling that shares this item's <see cref="CheckedGroup"/>.</summary>
  private void UncheckGroupSiblings() {
    var group = this.CheckedGroup;
    var owner = this.Collection;
    if (group is null || owner is null)
      return;

    for (var i = 0; i < owner.Count; ++i) {
      if (owner[i] is not ToolStripMenuItem sibling || ReferenceEquals(sibling, this) || sibling.CheckedGroup != group || sibling._checkState == CheckState.Unchecked)
        continue;

      // Direct write: the checking item already notifies the owner, and a group member turning
      // off must never re-enter the group scan.
      sibling._checkState = CheckState.Unchecked;
      sibling.CheckedChanged?.Invoke(sibling, EventArgs.Empty);
      sibling.CheckStateChanged?.Invoke(sibling, EventArgs.Empty);
    }
  }
}
