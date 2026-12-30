using System.Runtime.CompilerServices;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.WinForms;

/// <summary>
/// The members of the .NET Framework <c>Menu</c>, <c>MainMenu</c>, <c>ContextMenu</c> and <c>MenuItem</c> that their
/// successors <see cref="MenuStrip"/>, <see cref="ContextMenuStrip"/> and <see cref="ToolStripMenuItem"/> do not carry
/// themselves (#762). The import turns the removed menus into those successors; these keep the code that used the
/// old members.
/// </summary>
/// <remarks>
/// A <c>Menu</c> is either a strip (<see cref="IToolStrip"/>: a menu strip or a context menu strip) or an item, so
/// most members come twice. Merging follows the .NET Framework rules with the successors' settings: an item's
/// <see cref="ToolStripItem.MergeAction"/> is its <c>MergeType</c> (<c>Append</c> and <c>Insert</c> for <c>Add</c>,
/// <c>MatchOnly</c> for <c>MergeItems</c>) and its <see cref="ToolStripItem.MergeIndex"/> its <c>MergeOrder</c>
/// (0 when unset).
/// </remarks>
public static class MenuCompat {
  private static readonly ConditionalWeakTable<ToolStripDropDown, string> _names = new();

  /// <summary>
  /// Gives an item what the eight-argument constructor of the removed <c>MenuItem</c> took, and returns it; the import
  /// writes that constructor as this call on a new item (#1020).
  /// </summary>
  /// <param name="item">The item to set up.</param>
  /// <param name="mergeType">Its <see cref="ToolStripItem.MergeAction"/>.</param>
  /// <param name="mergeOrder">Its <see cref="ToolStripItem.MergeIndex"/>.</param>
  /// <param name="shortcut">Its <see cref="ToolStripMenuItem.ShortcutKeys"/>.</param>
  /// <param name="text">Its caption; <see langword="null"/> for none.</param>
  /// <param name="onClick">Subscribed to <see cref="ToolStripItem.Click"/>; <see langword="null"/> for none.</param>
  /// <param name="onPopup">Subscribed to <see cref="ToolStripDropDownItem.DropDownOpening"/>; <see langword="null"/> for none.</param>
  /// <param name="onSelect">Subscribed to <see cref="ToolStripItem.Highlighted"/>; <see langword="null"/> for none.</param>
  /// <param name="items">The items of its drop-down, in order; <see langword="null"/> for none.</param>
  public static T SetUp<T>(T item, MergeAction mergeType, int mergeOrder, Keys shortcut, string? text, EventHandler? onClick, EventHandler? onPopup, EventHandler? onSelect, ToolStripItem[]? items)
      where T : ToolStripMenuItem {
    ArgumentNullException.ThrowIfNull(item);
    item.MergeAction = mergeType;
    item.MergeIndex = mergeOrder;
    item.ShortcutKeys = shortcut;
    item.Text = text ?? "";
    item.Click += onClick;
    item.DropDownOpening += onPopup;
    item.Highlighted += onSelect;
    if (items is { Length: > 0 })
      item.DropDownItems.AddRange(items);
    return item;
  }

  extension(ToolStripMenuItem item) {
    /// <summary>Whether the item holds drop-down items, as WinForms' <c>Menu.IsParent</c>.</summary>
    public bool IsParent => item.HasDropDownItems;

    /// <summary>
    /// The item that lists the MDI children, as WinForms' <c>Menu.MdiListItem</c>: the menu strip's
    /// <see cref="MenuStrip.MdiWindowListItem"/> where that is this item or one of its drop-down items, else
    /// <see langword="null"/>.
    /// </summary>
    public ToolStripMenuItem? MdiListItem => item.GetMainMenu()?.MdiWindowListItem is { } list && (list == item || IsBelow(list, item)) ? list : null;

    /// <summary>
    /// The access key of the item, as WinForms' <c>MenuItem.Mnemonic</c>: the uppercase character after the single
    /// <c>&amp;</c> in <see cref="ToolStripItem.Text"/>, or <c>'\0'</c> when there is none (<c>&amp;&amp;</c> is a literal ampersand).
    /// </summary>
    public char Mnemonic => MnemonicOf(item.Text);

    /// <summary>
    /// Whether the item is the menu's default item, as WinForms' <c>MenuItem.DefaultItem</c>: it is shown in the bold
    /// menu font (<see cref="ToolStripItem.Font"/>). Windows also runs the default item on a double click of its
    /// parent; the toolkit does not.
    /// </summary>
    public bool DefaultItem {
      get => item.Font is { } font && (font.Style & FontStyle.Bold) != 0;
      set {
        ArgumentNullException.ThrowIfNull(item);
        if (value) {
          var font = item.Font ?? SystemInformation.MenuFont;
          item.Font = font.WithStyle(font.Style | FontStyle.Bold);
        } else if (item.Font is { } bold && (bold.Style & FontStyle.Bold) != 0)
          item.Font = bold.WithStyle(bold.Style & ~FontStyle.Bold);
      }
    }

    /// <summary>
    /// Whether the item lists the MDI children of the form, as WinForms' <c>MenuItem.MdiList</c>: it is the
    /// <see cref="MenuStrip.MdiWindowListItem"/> of the menu strip it is on. Set it once the item is on the menu
    /// strip; on an item that is not, setting it changes nothing.
    /// </summary>
    public bool MdiList {
      get => item.GetMainMenu()?.MdiWindowListItem == item;
      set {
        if (item.GetMainMenu() is not { } menu)
          return;
        if (value)
          menu.MdiWindowListItem = item;
        else if (menu.MdiWindowListItem == item)
          menu.MdiWindowListItem = null;
      }
    }

    /// <summary>
    /// A copy of the item with copies of its drop-down items, as WinForms' <c>MenuItem.CloneMenu()</c>. Clicking a
    /// copy clicks the original, so the original's <c>Click</c> handlers run, with the original as sender, and
    /// highlighting it runs the original's <c>Highlighted</c> handlers. The original measures and draws the copy of an
    /// owner-drawn item, its overrides included. Its <c>DropDownOpening</c> and <c>SelectedChanged</c> handlers stay
    /// with the original.
    /// </summary>
    public ToolStripMenuItem CloneMenu() {
      var copy = new ToolStripMenuItem();
      copy.CloneMenu(item);
      return copy;
    }

    /// <summary>A copy of the item, as WinForms' <c>MenuItem.MergeMenu()</c>; see <c>CloneMenu()</c> of an item.</summary>
    public ToolStripMenuItem MergeMenu() => item.CloneMenu();

    /// <summary>
    /// Makes the item a copy of <paramref name="source"/>, as WinForms' protected <c>MenuItem.CloneMenu(MenuItem)</c>:
    /// its settings, and copies of its drop-down items after the item's own.
    /// </summary>
    /// <param name="source">The item to copy.</param>
    public void CloneMenu(ToolStripMenuItem source) {
      ArgumentNullException.ThrowIfNull(item);
      ArgumentNullException.ThrowIfNull(source);
      item.Text = source.Text;
      item.Checked = source.Checked;
      item.CheckState = source.CheckState;
      item.CheckOnClick = source.CheckOnClick;
      item.CheckedGroup = source.CheckedGroup;
      item.ShortcutKeys = source.ShortcutKeys;
      item.ShortcutKeyDisplayString = source.ShortcutKeyDisplayString;
      item.ShowShortcutKeys = source.ShowShortcutKeys;
      item.Enabled = source.Enabled;
      item.Available = source.Available;
      item.Image = source.Image;
      item.ToolTipText = source.ToolTipText;
      item.Tag = source.Tag;
      item.Font = source.Font;
      item.MergeAction = source.MergeAction;
      item.MergeIndex = source.MergeIndex;
      item.RightToLeft = source.RightToLeft;
      item.Break = source.Break;
      item.BarBreak = source.BarBreak;
      item.OwnerDraw = source.OwnerDraw;
      item.Click += (_, _) => source.PerformClick();
      item.Highlighted += (_, _) => source.PerformHighlight();
      item.MeasureItem += (_, e) => source.PerformMeasureItem(e);
      item.DrawItem += (_, e) => source.PerformDrawItem(e);
      foreach (var child in source.DropDownItems)
        item.DropDownItems.Add(CloneItem(child));
    }

    /// <summary>
    /// Merges copies of <paramref name="source"/>'s drop-down items into the item's, as WinForms'
    /// <c>MenuItem.MergeMenu(MenuItem)</c>; see <c>MergeMenu</c> of a strip.
    /// </summary>
    /// <param name="source">The item whose drop-down items are merged in.</param>
    public void MergeMenu(ToolStripMenuItem source) {
      ArgumentNullException.ThrowIfNull(source);
      Merge(item.DropDownItems, source.DropDownItems);
    }

    /// <summary>Merges copies of a strip's items into the item's drop-down items; see <c>MergeMenu</c> of a strip.</summary>
    /// <param name="source">The menu strip or context menu strip whose items are merged in.</param>
    public void MergeMenu(IToolStrip source) {
      ArgumentNullException.ThrowIfNull(source);
      Merge(item.DropDownItems, source.Items);
    }

    /// <summary>
    /// Merges copies of the items of a menu written as <see langword="object"/> (a <c>Menu</c> variable becomes one)
    /// into the item's drop-down items: a menu item's drop-down items or a strip's items.
    /// </summary>
    /// <param name="source">A <see cref="ToolStripMenuItem"/>, <see cref="MenuStrip"/> or <see cref="ContextMenuStrip"/>.</param>
    /// <exception cref="ArgumentException"><paramref name="source"/> is no menu.</exception>
    public void MergeMenu(object source) => Merge(item.DropDownItems, ItemsOf(source));

    /// <summary>
    /// Where an item of the merge order goes among the drop-down items, as WinForms' protected
    /// <c>Menu.FindMergePosition</c>: the index of the first item whose merge order (its <see cref="ToolStripItem.MergeIndex"/>, 0 when unset) is above it.
    /// </summary>
    /// <param name="mergeOrder">The merge order of the item to place.</param>
    public int FindMergePosition(int mergeOrder) => MergePosition(item.DropDownItems, mergeOrder);

    /// <summary>The menu strip the item is on, through its owner items, as WinForms' <c>Menu.GetMainMenu</c>; <see langword="null"/> on a context menu or none.</summary>
    public MenuStrip? GetMainMenu() => Root(item) as MenuStrip;

    /// <summary>The context menu strip the item is on, through its owner items, as WinForms' <c>Menu.GetContextMenu</c>; <see langword="null"/> on a menu strip or none.</summary>
    public ContextMenuStrip? GetContextMenu() => Root(item) as ContextMenuStrip;
  }

  extension(IToolStrip menu) {
    /// <summary>Whether the strip holds items, as WinForms' <c>Menu.IsParent</c>.</summary>
    public bool IsParent => menu.Items.Count > 0;

    /// <summary>The item that lists the MDI children, as WinForms' <c>Menu.MdiListItem</c>: a menu strip's <see cref="MenuStrip.MdiWindowListItem"/>.</summary>
    public ToolStripMenuItem? MdiListItem => (menu as MenuStrip)?.MdiWindowListItem;

    /// <summary>
    /// Makes the strip hold copies of <paramref name="source"/>'s items after its own, as WinForms' protected
    /// <c>Menu.CloneMenu(Menu)</c>; see <c>CloneMenu()</c> of an item for what a copy keeps.
    /// </summary>
    /// <param name="source">The strip whose items are copied.</param>
    public void CloneMenu(IToolStrip source) {
      ArgumentNullException.ThrowIfNull(menu);
      ArgumentNullException.ThrowIfNull(source);
      foreach (var child in source.Items)
        menu.Items.Add(CloneItem(child));
    }

    /// <summary>
    /// Merges copies of <paramref name="source"/>'s items into the strip's, as WinForms' <c>Menu.MergeMenu(Menu)</c>.
    /// Each item goes by its <see cref="ToolStripItem.MergeAction"/>: <c>Append</c> and <c>Insert</c> add it before the
    /// first item of a higher merge order (<see cref="ToolStripItem.MergeIndex"/>, 0 when unset); <c>Replace</c> puts it
    /// in place of the items of its order, <c>MatchOnly</c> merges its drop-down items into theirs; <c>Remove</c>
    /// leaves it out. An item of the strip whose own action is <c>Append</c> or <c>Insert</c> is never replaced.
    /// </summary>
    /// <param name="source">The strip whose items are merged in.</param>
    public void MergeMenu(IToolStrip source) {
      ArgumentNullException.ThrowIfNull(menu);
      ArgumentNullException.ThrowIfNull(source);
      Merge(menu.Items, source.Items);
    }

    /// <summary>Merges copies of an item's drop-down items into the strip's items; see <c>MergeMenu</c> of a strip.</summary>
    /// <param name="source">The item whose drop-down items are merged in.</param>
    public void MergeMenu(ToolStripMenuItem source) {
      ArgumentNullException.ThrowIfNull(menu);
      ArgumentNullException.ThrowIfNull(source);
      Merge(menu.Items, source.DropDownItems);
    }

    /// <summary>Merges copies of the items of a menu written as <see langword="object"/> into the strip's items; see the other overloads.</summary>
    /// <param name="source">A <see cref="ToolStripMenuItem"/>, <see cref="MenuStrip"/> or <see cref="ContextMenuStrip"/>.</param>
    /// <exception cref="ArgumentException"><paramref name="source"/> is no menu.</exception>
    public void MergeMenu(object source) {
      ArgumentNullException.ThrowIfNull(menu);
      Merge(menu.Items, ItemsOf(source));
    }

    /// <summary>Where an item of the merge order goes among the strip's items, as WinForms' protected <c>Menu.FindMergePosition</c>.</summary>
    /// <param name="mergeOrder">The merge order of the item to place.</param>
    public int FindMergePosition(int mergeOrder) => MergePosition(menu.Items, mergeOrder);

    /// <summary>The strip itself when it is a menu strip, as WinForms' <c>Menu.GetMainMenu</c>.</summary>
    public MenuStrip? GetMainMenu() => menu as MenuStrip;

    /// <summary>The strip itself when it is a context menu strip, as WinForms' <c>Menu.GetContextMenu</c>.</summary>
    public ContextMenuStrip? GetContextMenu() => menu as ContextMenuStrip;
  }

  extension(MenuStrip menu) {
    /// <summary>A new menu strip with copies of the items, as WinForms' <c>MainMenu.CloneMenu()</c>; see <c>CloneMenu()</c> of an item.</summary>
    public MenuStrip CloneMenu() {
      var copy = new MenuStrip();
      copy.CloneMenu((IToolStrip)menu);
      return copy;
    }
  }

  extension(ContextMenuStrip menu) {
    /// <summary>A new context menu strip with copies of the items; see <c>CloneMenu()</c> of an item.</summary>
    public ContextMenuStrip CloneMenu() {
      var copy = new ContextMenuStrip();
      copy.CloneMenu((IToolStrip)menu);
      return copy;
    }
  }

  extension(ToolStripDropDown menu) {
    /// <summary>
    /// The name the code gave the context menu, as WinForms' <c>Menu.Name</c>; a menu strip and a menu item have a
    /// <c>Name</c> of their own. Kept beside the drop-down, so one without a name pays nothing.
    /// </summary>
    public string Name {
      get => _names.TryGetValue(menu, out var name) ? name : "";
      set {
        ArgumentNullException.ThrowIfNull(menu);
        if (string.IsNullOrEmpty(value))
          _names.Remove(menu);
        else
          _names.AddOrUpdate(menu, value);
      }
    }
  }

  /// <summary>The access key in a text: the character after the first single <c>&amp;</c>, upper-cased, or <c>'\0'</c>.</summary>
  internal static char MnemonicOf(string? text) {
    if (text is null)
      return '\0';
    for (var i = 0; i < text.Length - 1; ++i) {
      if (text[i] != '&')
        continue;
      if (text[i + 1] != '&')
        return char.ToUpperInvariant(text[i + 1]);
      ++i;
    }
    return '\0';
  }

  /// <summary>The items of a menu: a menu item's drop-down items, a strip's items.</summary>
  private static ToolStripItemCollection ItemsOf(object source) => source switch {
    ToolStripMenuItem item => item.DropDownItems,
    IToolStrip strip => strip.Items,
    null => throw new ArgumentNullException(nameof(source)),
    _ => throw new ArgumentException("The source is no menu: a menu item, a menu strip or a context menu strip.", nameof(source)),
  };

  /// <summary>The strip at the top of an item's chain of owner items.</summary>
  private static IToolStrip? Root(ToolStripItem item) {
    var top = item;
    while (top.OwnerItem is { } owner)
      top = owner;
    return top.Owner;
  }

  /// <summary>Whether <paramref name="item"/> is among the drop-down items of <paramref name="parent"/>, at any depth.</summary>
  private static bool IsBelow(ToolStripItem item, ToolStripMenuItem parent) {
    for (var owner = item.OwnerItem; owner is not null; owner = owner.OwnerItem)
      if (owner == parent)
        return true;
    return false;
  }

  private static ToolStripItem CloneItem(ToolStripItem item) {
    if (item is ToolStripMenuItem menuItem)
      return menuItem.CloneMenu();
    return new ToolStripSeparator { MergeAction = item.MergeAction, MergeIndex = item.MergeIndex, Available = item.Available, Tag = item.Tag };
  }

  private static int Order(ToolStripItem item) => Math.Max(item.MergeIndex, 0);

  private static int MergePosition(ToolStripItemCollection items, int mergeOrder) {
    for (var i = 0; i < items.Count; ++i)
      if (Order(items[i]) > mergeOrder)
        return i;
    return items.Count;
  }

  // The .NET Framework's Menu.MergeMenu, with MergeAction for MergeType and MergeIndex for MergeOrder.
  private static void Merge(ToolStripItemCollection target, ToolStripItemCollection source) {
    foreach (var item in (ToolStripItem[])[.. source]) {
      switch (item.MergeAction) {
        case MergeAction.Append or MergeAction.Insert:
          target.Insert(MergePosition(target, Order(item)), CloneItem(item));
          break;
        case MergeAction.Replace or MergeAction.MatchOnly: {
          var order = Order(item);
          var found = false;
          for (var i = 0; i < target.Count; ++i) {
            var existing = target[i];
            if (Order(existing) != order || existing.MergeAction is MergeAction.Append or MergeAction.Insert)
              continue;
            found = true;
            if (item.MergeAction == MergeAction.MatchOnly && existing.MergeAction == MergeAction.MatchOnly
                && existing is ToolStripMenuItem into && item is ToolStripMenuItem from)
              into.MergeMenu(from);
            else {
              target.RemoveAt(i);
              target.Insert(i, CloneItem(item));
            }
          }
          if (!found)
            target.Insert(MergePosition(target, order), CloneItem(item));
          break;
        }
      }
    }
  }
}
