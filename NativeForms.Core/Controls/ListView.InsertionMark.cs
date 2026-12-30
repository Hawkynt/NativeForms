using System.Collections;
using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

// WinForms' ListViewItemSorter, RedrawItems, ArrangeIcons(ListViewAlignment) and InsertionMark (#765).
public partial class ListView {
  /// <summary>
  /// WinForms' <c>ListViewItemSorter</c>: an <see cref="IComparer"/> of two items that orders <see cref="Items"/>, as
  /// <see cref="ItemSorter"/> does with a delegate (which it sets); assigning one sorts at once. Setting
  /// <see cref="ItemSorter"/> drops it.
  /// </summary>
  public IComparer? ListViewItemSorter {
    get => _options is { ItemComparer: { } comparer } options && ReferenceEquals(this.ItemSorter, options.ItemComparison) ? comparer : null;
    set {
      if (value is null) {
        if (_options is { ItemComparison: { } mine } options) {
          if (ReferenceEquals(this.ItemSorter, mine))
            this.ItemSorter = null;
          (options.ItemComparer, options.ItemComparison) = (null, null);
        }

        return;
      }

      Comparison<ListViewItem> comparison = value.Compare;
      (this.Opt.ItemComparer, this.Opt.ItemComparison) = (value, comparison);
      this.ItemSorter = comparison;
    }
  }

  /// <summary>
  /// Repaints the items <paramref name="startIndex"/> to <paramref name="endIndex"/>, as WinForms; with
  /// <paramref name="invalidateOnly"/> off the list paints them at once.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">An index is not an item's.</exception>
  /// <exception cref="ArgumentException"><paramref name="startIndex"/> is after <paramref name="endIndex"/>.</exception>
  public void RedrawItems(int startIndex, int endIndex, bool invalidateOnly) {
    ArgumentOutOfRangeException.ThrowIfNegative(startIndex);
    ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(startIndex, this.RowSourceCount);
    ArgumentOutOfRangeException.ThrowIfNegative(endIndex);
    ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(endIndex, this.RowSourceCount);
    if (startIndex > endIndex)
      throw new ArgumentException("The start index is after the end index.", nameof(startIndex));

    var area = Rectangle.Empty;
    for (var i = startIndex; i <= endIndex; ++i)
      if (this.GetItemBounds(i) is { IsEmpty: false } cell)
        area = area.IsEmpty ? cell : Rectangle.Union(area, cell);

    if (!area.IsEmpty)
      this.Invalidate(area);
    if (!invalidateOnly)
      this.Update();
  }

  /// <summary>
  /// Lays the icon views out again, as <see cref="ArrangeIcons()"/>; the cells keep flowing as <see cref="Alignment"/>
  /// says, whatever <paramref name="value"/> asks.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="value"/> is not a defined alignment.</exception>
  public void ArrangeIcons(ListViewAlignment value) {
    if (!Enum.IsDefined(value))
      throw new ArgumentOutOfRangeException(nameof(value));

    this.ArrangeIcons();
  }

  /// <summary>The insertion mark drawn between items of the icon views while the user drags one, as WinForms'.</summary>
  public ListViewInsertionMark InsertionMark => this.Opt.InsertionMark ??= new(this);

  /// <summary>Draws the insertion mark, if one is placed, over the items.</summary>
  private void PaintInsertionMark(IGraphics g) {
    if (_options?.InsertionMark is { Index: >= 0 } mark && mark.Bounds is { IsEmpty: false } bounds)
      g.FillRectangle(mark.Color, bounds);
  }
}

/// <summary>
/// WinForms' <c>ListViewInsertionMark</c>: a bar at the leading (or, with <see cref="AppearsAfterItem"/>, trailing) edge
/// of the item at <see cref="Index"/>, shown in the <see cref="ListViewView.LargeIcon"/>, <see cref="ListViewView.SmallIcon"/>
/// and <see cref="ListViewView.Tile"/> views, where a dragged item would drop.
/// </summary>
public sealed class ListViewInsertionMark {
  private const int _Width = 2;
  private readonly ListView _owner;
  private int _index = -1;
  private bool _after;
  private Color _color;

  internal ListViewInsertionMark(ListView owner) => _owner = owner;

  /// <summary>Whether the bar stands after the item instead of before it.</summary>
  public bool AppearsAfterItem {
    get => _after;
    set {
      if (_after == value)
        return;

      _after = value;
      _owner.Invalidate();
    }
  }

  /// <summary>The item the bar stands at, or -1 (the default) for no bar.</summary>
  public int Index {
    get => _index;
    set {
      if (_index == value)
        return;

      _index = value;
      _owner.Invalidate();
    }
  }

  /// <summary>The bar's colour; the list's <see cref="Control.ForeColor"/> until one is set.</summary>
  public Color Color {
    get => _color.IsEmpty ? _owner.ForeColor : _color;
    set {
      if (_color == value)
        return;

      _color = value;
      _owner.Invalidate();
    }
  }

  /// <summary>The bar in client coordinates; empty with no bar, out of the icon views, or for an item not shown.</summary>
  public Rectangle Bounds {
    get {
      if (_index < 0 || _index >= _owner.RowSourceCount || _owner.View is not (ListViewView.LargeIcon or ListViewView.SmallIcon or ListViewView.Tile))
        return Rectangle.Empty;

      var cell = _owner.GetItemBounds(_index);
      return cell.IsEmpty ? Rectangle.Empty : new(Math.Max(0, (_after ? cell.Right : cell.X) - (_Width / 2)), cell.Y, _Width, cell.Height);
    }
  }

  /// <summary>The item whose cell centre lies nearest the client point, or -1 for a list without items, as WinForms.</summary>
  public int NearestIndex(Point pt) {
    var best = -1;
    var bestDistance = long.MaxValue;
    for (var i = 0; i < _owner.RowSourceCount; ++i) {
      var cell = _owner.GetItemBounds(i);
      if (cell.IsEmpty)
        continue;

      long dx = cell.X + (cell.Width / 2) - pt.X;
      long dy = cell.Y + (cell.Height / 2) - pt.Y;
      if ((dx * dx) + (dy * dy) < bestDistance) {
        best = i;
        bestDistance = (dx * dx) + (dy * dy);
      }
    }

    return best;
  }
}
