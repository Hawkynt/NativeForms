using System.ComponentModel;
using System.Drawing;

namespace Hawkynt.NativeForms;

// WinForms' geometry queries (#765): the parts of an item's cell, what lies under a point, and the item nearest a point
// in a direction in the icon views. They answer from the same layout the list paints with.
public partial class ListView {
  /// <summary>
  /// A part of the item's cell, as WinForms': <see cref="ItemBoundsPortion.Entire"/> is the cell (<see cref="GetItemRect(int)"/>),
  /// <see cref="ItemBoundsPortion.Icon"/> the icon (no wider than zero in the Details, List and SmallIcon views when the
  /// item shows none), <see cref="ItemBoundsPortion.Label"/> the label and <see cref="ItemBoundsPortion.ItemOnly"/> icon
  /// and label together.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">The index is not an item's.</exception>
  /// <exception cref="InvalidEnumArgumentException">The portion is not one of the defined values.</exception>
  public Rectangle GetItemRect(int index, ItemBoundsPortion portion) {
    ArgumentOutOfRangeException.ThrowIfNegative(index);
    ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, this.RowSourceCount);
    if (portion is < ItemBoundsPortion.Entire or > ItemBoundsPortion.ItemOnly)
      throw new InvalidEnumArgumentException(nameof(portion), (int)portion, typeof(ItemBoundsPortion));

    var cell = this.GetItemBounds(index);
    if (cell.IsEmpty || portion == ItemBoundsPortion.Entire)
      return cell;

    var icon = this.IconBounds(index, cell);
    if (portion == ItemBoundsPortion.Icon)
      return icon;

    var label = this.GetLabelBounds(index);
    return portion == ItemBoundsPortion.Label ? label : Rectangle.Union(icon, label);
  }

  /// <summary>What lies under the point: the item, in the Details view its cell, and the part hit.</summary>
  public ListViewHitTestInfo HitTest(Point point) => this.HitTest(point.X, point.Y);

  /// <summary>
  /// What lies under the client point, as WinForms: the item (the whole cell counts, as for <see cref="GetItemAt"/>);
  /// in the Details view the cell of the column there; and where on the item, the state image, the icon or the label
  /// (a Details column after the first is the label of its cell). Off every item the location is
  /// <see cref="ListViewHitTestLocations.None"/>.
  /// </summary>
  public ListViewHitTestInfo HitTest(int x, int y) {
    if (x < 0 || y < 0 || x >= this.Width || y >= this.Height || this.GetItemAt(x, y) is not { } item)
      return new(null, null, ListViewHitTestLocations.None);

    var index = this.HitTest(x, y, out var cell);
    var column = this.View == ListViewView.Details ? this.ColumnAtX(x) : -1;
    var subItem = column >= 0 && column < item.Cells.Count ? item.Cells[column] : null;
    ListViewHitTestLocations location;
    if (column > 0)
      location = ListViewHitTestLocations.Label;
    else if (this.HasStateSlot && this.IsInCheckGlyph(x, y, cell))
      location = ListViewHitTestLocations.StateImage;
    else if (this.IconBounds(index, cell).Contains(x, y))
      location = ListViewHitTestLocations.Image;
    else
      location = ListViewHitTestLocations.Label;
    return new(item, subItem, location);
  }

  /// <summary>The item nearest the point in the direction; see <see cref="FindNearestItem(SearchDirectionHint, int, int)"/>.</summary>
  public ListViewItem? FindNearestItem(SearchDirectionHint dir, Point point) => this.FindNearestItem(dir, point.X, point.Y);

  /// <summary>
  /// The item whose cell centre lies nearest the client point in the given direction (strictly above, below, left or
  /// right of it), not counting the item under the point; <see langword="null"/> for none. Only the icon views can
  /// answer, as in WinForms.
  /// </summary>
  /// <exception cref="InvalidOperationException">The view is not <see cref="ListViewView.SmallIcon"/> or <see cref="ListViewView.LargeIcon"/>.</exception>
  /// <exception cref="ArgumentOutOfRangeException">The direction is not one of the four.</exception>
  public ListViewItem? FindNearestItem(SearchDirectionHint searchDirection, int x, int y) {
    if (this.View is not (ListViewView.SmallIcon or ListViewView.LargeIcon))
      throw new InvalidOperationException("FindNearestItem works only in the SmallIcon and LargeIcon views.");
    if (searchDirection is < SearchDirectionHint.Left or > SearchDirectionHint.Down)
      throw new ArgumentOutOfRangeException(nameof(searchDirection), searchDirection, null);

    var under = this.HitTest(x, y, out _);
    var best = -1;
    var bestDistance = long.MaxValue;
    for (var i = 0; i < this.RowSourceCount; ++i) {
      if (i == under)
        continue;

      var cell = this.GetItemBounds(i);
      if (cell.IsEmpty)
        continue;

      long dx = cell.X + (cell.Width / 2) - x;
      long dy = cell.Y + (cell.Height / 2) - y;
      var ahead = searchDirection switch {
        SearchDirectionHint.Up => dy < 0,
        SearchDirectionHint.Down => dy > 0,
        SearchDirectionHint.Left => dx < 0,
        _ => dx > 0,
      };
      var distance = (dx * dx) + (dy * dy);
      if (ahead && distance < bestDistance) {
        best = i;
        bestDistance = distance;
      }
    }

    return best >= 0 && this.TryGetRowItem(best, out var item) ? item : null;
  }

  /// <summary>The icon's box inside the item's cell, as the view paints it.</summary>
  private Rectangle IconBounds(int index, Rectangle cell) {
    switch (this.View) {
      case ListViewView.LargeIcon: {
          var size = this.LargeIconSize;
          return new(cell.X + ((cell.Width - size.Width) / 2), cell.Y + 2, size.Width, size.Height);
        }

      case ListViewView.Tile: {
          var size = this.LargeIconSize;
          return new(cell.X + _CellPad, cell.Y + Math.Max(0, (cell.Height - size.Height) / 2), size.Width, size.Height);
        }

      default: {
          var left = cell.X + _CellPad + this.CheckIndent;
          if (this.View == ListViewView.Details && this.Columns.Count > 0)
            left += this.ColumnLeft(0);

          var shows = this.TryGetRowItem(index, out var item) && (item.Image is not null || this.IconEntry(item).List is not null);
          if (this.View == ListViewView.SmallIcon) {
            var size = this.SmallIconSize;
            return new(left, cell.Y + Math.Max(0, (cell.Height - size.Height) / 2), shows ? size.Width : 0, size.Height);
          }

          var side = Math.Max(0, cell.Height - 4);
          return new(left, cell.Y + 2, shows ? side : 0, side);
        }
    }
  }

  /// <summary>The column (by model index) under the client x in the Details view, or -1 past the last.</summary>
  private int ColumnAtX(int x) {
    var left = 0;
    for (var d = 0; d < this.Columns.Count; ++d) {
      var c = this.ColumnAtDisplay(d);
      var width = this.Columns[c].Width;
      if (x >= left && x < left + width)
        return c;

      left += width;
    }

    return this.Columns.Count == 0 ? 0 : -1;
  }
}

/// <summary>A part of a list view item's cell, for <see cref="ListView.GetItemRect(int, ItemBoundsPortion)"/>, as WinForms'.</summary>
public enum ItemBoundsPortion {
  /// <summary>The whole cell.</summary>
  Entire = 0,

  /// <summary>The icon.</summary>
  Icon = 1,

  /// <summary>The label.</summary>
  Label = 2,

  /// <summary>Icon and label together.</summary>
  ItemOnly = 3,
}

/// <summary>Where a <see cref="ListView.HitTest(int, int)"/> point lies, as WinForms' flags (with its values).</summary>
[Flags]
public enum ListViewHitTestLocations {
  /// <summary>On no item.</summary>
  None = 0x1,

  /// <summary>Above the client area.</summary>
  AboveClientArea = 0x100,

  /// <summary>Below the client area.</summary>
  BelowClientArea = 0x10,

  /// <summary>Left of the client area.</summary>
  LeftOfClientArea = 0x40,

  /// <summary>Right of the client area.</summary>
  RightOfClientArea = 0x20,

  /// <summary>On the item's icon.</summary>
  Image = 0x2,

  /// <summary>On the item's state image or check box.</summary>
  StateImage = 0x200,

  /// <summary>On the item's label (or, in the Details view, a later cell).</summary>
  Label = 0x4,
}

/// <summary>What <see cref="ListView.HitTest(int, int)"/> found, as WinForms'.</summary>
public sealed class ListViewHitTestInfo {
  /// <summary>Creates the result.</summary>
  public ListViewHitTestInfo(ListViewItem? hitItem, ListViewItem.ListViewSubItem? hitSubItem, ListViewHitTestLocations hitLocation) {
    this.Item = hitItem;
    this.SubItem = hitSubItem;
    this.Location = hitLocation;
  }

  /// <summary>The item under the point, or <see langword="null"/>.</summary>
  public ListViewItem? Item { get; }

  /// <summary>The cell under the point in the Details view, or <see langword="null"/>.</summary>
  public ListViewItem.ListViewSubItem? SubItem { get; }

  /// <summary>Where on the item the point lies.</summary>
  public ListViewHitTestLocations Location { get; }
}
