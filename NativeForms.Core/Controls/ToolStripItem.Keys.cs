namespace Hawkynt.NativeForms;

public abstract partial class ToolStripItem {
  /// <summary>
  /// Processes a command key, as Windows Forms' <c>ToolStripItem.ProcessCmdKey</c>: a menu bar hands every shortcut
  /// chord the form did not take to each of its items, drop-downs included, until one returns <see langword="true"/>.
  /// The base takes nothing; a <see cref="ToolStripMenuItem"/> clicks on its own <see cref="ToolStripMenuItem.ShortcutKeys"/>.
  /// </summary>
  /// <param name="m">The key message: a <c>WM_KEYDOWN</c> for the key code.</param>
  /// <param name="keyData">The key with its modifiers.</param>
  /// <returns>Whether the item consumed the key.</returns>
  protected internal virtual bool ProcessCmdKey(ref Message m, Keys keyData) => false;

  /// <summary>
  /// Processes a key that goes down while the keyboard is on the item in an open menu or on the menu bar, before
  /// the menu handles it (moving the highlight, Enter, Escape). <see langword="true"/> keeps the key from the menu.
  /// The base leaves every key to the menu, which clicks the item on Enter as Windows Forms' base does.
  /// </summary>
  /// <param name="keyData">The key with its modifiers.</param>
  /// <returns>Whether the item consumed the key.</returns>
  protected internal virtual bool ProcessDialogKey(Keys keyData) => false;

  /// <summary>
  /// Processes the item's mnemonic, typed in its open menu or with Alt on the menu bar. <see langword="true"/> keeps
  /// it from the menu. The base leaves it to the menu, which clicks the item or opens its drop-down, as Windows Forms'
  /// base does.
  /// </summary>
  /// <param name="charCode">The character typed.</param>
  /// <returns>Whether the item consumed the mnemonic.</returns>
  protected internal virtual bool ProcessMnemonic(char charCode) => false;

  /// <summary>
  /// Whether the item takes <paramref name="keyData"/> itself while the keyboard is on it: the menu then leaves the
  /// key alone (after <see cref="ProcessDialogKey"/> saw it), and on the menu bar the form's dialog keys do not get it.
  /// The base claims none.
  /// </summary>
  /// <param name="keyData">The key with its modifiers.</param>
  /// <returns>Whether the item takes the key as input.</returns>
  protected internal virtual bool IsInputKey(Keys keyData) => false;

  /// <summary>
  /// Whether the item takes <paramref name="charCode"/> itself while the keyboard is on it in an open menu: the
  /// character is then no mnemonic and no search text. The base claims none.
  /// </summary>
  /// <param name="charCode">The character typed.</param>
  /// <returns>Whether the item takes the character as input.</returns>
  protected internal virtual bool IsInputChar(char charCode) => false;

  /// <summary>Hands a shortcut chord to <paramref name="items"/> and their drop-downs, depth first, through <see cref="ProcessCmdKey"/>.</summary>
  internal static bool DispatchCmdKey(ToolStripItemCollection items, ref Message m, Keys keyData) {
    for (var i = 0; i < items.Count; ++i) {
      var item = items[i];
      if (!item.Available)
        continue;
      if (item.ProcessCmdKey(ref m, keyData))
        return true;
      if (item is ToolStripDropDownItem { HasDropDownItems: true } parent && DispatchCmdKey(parent.DropDownItems, ref m, keyData))
        return true;
    }

    return false;
  }
}
