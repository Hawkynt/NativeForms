using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// A single row in a <see cref="ListView"/>. <see cref="Text"/> is the primary (first-column) label;
/// <see cref="SubItems"/> supplies the text for the remaining Details-view columns (and the Tile
/// view's second line) and <see cref="Image"/>/<see cref="ImageIndex"/> select the item's icon.
/// While the item is attached to a control, <see cref="Selected"/> and <see cref="Checked"/> writes
/// route through the owner so its selection set, events and paint stay consistent.
/// </summary>
public partial class ListViewItem {
  private bool _selected;
  private bool _checked;

  /// <summary>Creates an empty item.</summary>
  public ListViewItem() { }

  /// <summary>Creates an item with the given primary text.</summary>
  /// <param name="text">The first-column label.</param>
  public ListViewItem(string text) => this.Text = text;

  /// <summary>Creates an item with primary text and additional column texts.</summary>
  /// <param name="text">The first-column label.</param>
  /// <param name="subItems">The texts for the remaining columns.</param>
  public ListViewItem(string text, params string[] subItems) {
    this.Text = text;
    this.SubItems.AddRange(subItems);
  }

  /// <summary>The primary label, shown in the first column and in every non-Details view.</summary>
  public string Text {
    get => field;
    set {
      value ??= string.Empty;
      if (field == value)
        return;

      field = value;
      this.Owner?.Invalidate();
    }
  } = string.Empty;

  /// <summary>The texts for the additional Details-view columns, in column order.</summary>
  public List<string> SubItems { get; private set; } = [];

  /// <summary>The item's explicit icon; <see langword="null"/> falls back to <see cref="ImageIndex"/>.</summary>
  public IImage? Image { get; set; }

  /// <summary>The index into the owner's image list (large or small, per view), or -1 for no icon.</summary>
  public int ImageIndex { get; set; } = -1;

  /// <summary>The key of this item's icon in the owning <c>ListView.SmallImageList</c>/<c>LargeImageList</c>,
  /// used when <see cref="ImageIndex"/> is unset (&lt; 0). The index takes precedence when both are set.</summary>
  public string? ImageKey { get; set; }

  /// <summary>The index of the item's state image in the owner's <see cref="ListView.StateImageList"/>, or -1
  /// for none (the default). With <see cref="ListView.CheckBoxes"/> the check state picks the image instead.</summary>
  public int StateImageIndex {
    get => field;
    set {
      value = Math.Max(-1, value);
      if (field == value)
        return;

      field = value;
      this.Owner?.Invalidate();
    }
  } = -1;

  /// <summary>The group this item is rendered under, or <see langword="null"/> for the default section.</summary>
  public ListViewGroup? Group {
    get => field;
    set {
      if (ReferenceEquals(field, value))
        return;

      field = value;
      this.Owner?.OnItemGroupChanged();
    }
  }

  /// <summary>The text that pops up while the pointer rests on the item and the owner's
  /// <see cref="ListView.ShowItemToolTips"/> is on; empty (the default) shows none.</summary>
  public string ToolTipText { get; set => field = value ?? string.Empty; } = string.Empty;

  /// <summary>Arbitrary caller data associated with the item.</summary>
  public object? Tag { get; set; }

  /// <summary>The item's key, as WinForms' <c>Name</c>. Empty (the default) is no key; <see langword="null"/> is
  /// normalized to empty. It is never painted.</summary>
  public string Name {
    get => field;
    set => field = value ?? string.Empty;
  } = string.Empty;

  /// <summary>The list the item is in, or <see langword="null"/>.</summary>
  public ListView? ListView => this.Owner;

  /// <summary>The item's position in its list's <see cref="ListView.Items"/>, or -1 for an item in no list.</summary>
  public int Index => this.Owner?.Items.IndexOf(this) ?? -1;

  /// <summary>The item's cell in client coordinates, as <see cref="ListView.GetItemBounds(int)"/>; empty for an item in
  /// no list or in a collapsed group.</summary>
  public System.Drawing.Rectangle Bounds
      => this.Owner is { } owner && this.Index is >= 0 and var index ? owner.GetItemBounds(index) : System.Drawing.Rectangle.Empty;

  /// <summary>
  /// Where the item's cell is, its top-left corner in client coordinates, as WinForms; (-1, -1) for an item in no list.
  /// Setting it in the LargeIcon, SmallIcon or Tile view moves the item to the cell nearest the point (to the end past
  /// the last cell): the list keeps its icons on a grid, so the item takes that cell's place in
  /// <see cref="ListView.Items"/>. The other views, and an item in no list, place nothing, as in WinForms.
  /// </summary>
  public System.Drawing.Point Position {
    get => this.Owner is { } owner && this.Index is >= 0 and var index ? owner.GetItemBounds(index).Location : new(-1, -1);
    set {
      if (this.Owner is { } owner)
        owner.MoveItemToward(this.Index, value);
    }
  }

  /// <summary>
  /// Whether the item is its list's <see cref="ListView.FocusedItem"/>, the caret keyboard navigation moves from.
  /// Setting it moves the caret without changing the selection; an item in no list is never focused.
  /// </summary>
  public bool Focused {
    get => this.Owner is { } owner && owner.FocusedIndex >= 0 && owner.FocusedIndex == this.Index;
    set {
      if (this.Owner is not { } owner || this.Index is not (>= 0 and var index))
        return;

      if (value)
        owner.SetFocusedIndex(index);
      else if (owner.FocusedIndex == index)
        owner.SetFocusedIndex(-1);
    }
  }

  /// <summary>A part of the item's cell in its list, as <see cref="ListView.GetItemRect(int, ItemBoundsPortion)"/>; empty in no list.</summary>
  public System.Drawing.Rectangle GetBounds(ItemBoundsPortion portion)
    => this.Owner is { } list && this.Index is >= 0 and var index ? list.GetItemRect(index, portion) : System.Drawing.Rectangle.Empty;

  /// <summary>The item's cell under the client point in the Details view, or <see langword="null"/> when the point is not on this item.</summary>
  public ListViewSubItem? GetSubItemAt(int x, int y)
    => this.Owner?.HitTest(x, y) is { } hit && ReferenceEquals(hit.Item, this) ? hit.SubItem : null;

  /// <summary>The item nearest this one in the direction, in the icon views of its list; see <see cref="ListView.FindNearestItem(SearchDirectionHint, int, int)"/>.</summary>
  public ListViewItem? FindNearestItem(SearchDirectionHint searchDirection) {
    var bounds = this.Bounds;
    return this.Owner?.FindNearestItem(searchDirection, bounds.X + (bounds.Width / 2), bounds.Y + (bounds.Height / 2));
  }

  /// <summary>Scrolls the item's list until the item is on screen; see <see cref="ListView.EnsureVisible(int)"/>.</summary>
  public virtual void EnsureVisible() {
    if (this.Owner is { } owner && this.Index is >= 0 and var index)
      owner.EnsureVisible(index);
  }

  /// <summary>Removes the item from its list; a no-op for an item in no list.</summary>
  public virtual void Remove() => this.Owner?.Items.Remove(this);

  /// <summary>
  /// A copy of the item, as WinForms' <c>Clone</c>: its text and column texts, icon, images, tip, <see cref="Tag"/>
  /// (the same object), group and check state. The copy is in no list and not selected; like WinForms it has no
  /// <see cref="Name"/>.
  /// </summary>
  /// <remarks>The copy of a derived item is of that class, made by <see cref="CreateCloneInstance"/>.</remarks>
  public virtual ListViewItem Clone() {
    var copy = this.CreateCloneInstance();
    copy.Text = this.Text;
    copy.SubItems = [.. this.SubItems];
    copy._cells = null;
    copy.Image = this.Image;
    copy.ImageIndex = this.ImageIndex;
    copy.ImageKey = this.ImageKey;
    copy.StateImageIndex = this.StateImageIndex;
    copy.ToolTipText = this.ToolTipText;
    copy.Tag = this.Tag;
    copy.Group = this.Group;
    copy.Checked = this.Checked;
    this.CopyStylesTo(copy);
    return copy;
  }

  /// <summary>
  /// The item <see cref="Clone"/> fills: of this item's class, in no list and not selected. Here it has the fields of a
  /// derived class as they are, the subscribers of its own events among them. Windows Forms runs the class's
  /// parameterless constructor instead; a class that wants that returns <c>new</c> of itself. For a class without a
  /// public one Windows Forms throws; here the copy is made all the same.
  /// </summary>
  protected virtual ListViewItem CreateCloneInstance() {
    var copy = (ListViewItem)this.MemberwiseClone();
    copy.Owner = null;
    copy._selected = false;
    copy.Name = string.Empty;
    return copy;
  }

  /// <summary>
  /// Whether the item is currently selected. Writes on an attached item change the owner's
  /// selection (respecting <see cref="ListView.MultiSelect"/>) and raise its selection event.
  /// </summary>
  public bool Selected {
    get => _selected;
    set {
      if (this.Owner is { } owner)
        owner.SetItemSelected(this, value);
      else
        _selected = value;
    }
  }

  /// <summary>
  /// Whether the item is checked (<see cref="ListView.CheckBoxes"/>). Writes on an attached item
  /// run through the owner's vetoable <see cref="ListView.ItemCheck"/> pipeline.
  /// </summary>
  public bool Checked {
    get => _checked;
    set {
      if (this.Owner is { } owner)
        owner.RequestItemCheck(this, value);
      else
        _checked = value;
    }
  }

  /// <summary>The control this item currently belongs to, or <see langword="null"/>.</summary>
  internal ListView? Owner { get; set; }

  /// <summary>Writes the selection flag directly, bypassing the owner routing.</summary>
  internal void SetSelectedCore(bool value) => _selected = value;

  /// <summary>Writes the check flag directly, bypassing the veto pipeline.</summary>
  internal void SetCheckedCore(bool value) => _checked = value;

  /// <summary>Starts editing this item's label on its owning control; see <see cref="ListView.BeginEdit(int)"/>.</summary>
  /// <exception cref="InvalidOperationException">The item is not attached to a control, or its
  /// owner's <see cref="ListView.LabelEdit"/> is disabled.</exception>
  public void BeginEdit() {
    var owner = this.Owner ?? throw new InvalidOperationException("The item is not attached to a ListView.");
    owner.BeginEdit(owner.Items.IndexOf(this));
  }
}
