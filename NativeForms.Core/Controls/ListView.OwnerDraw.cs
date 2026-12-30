using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

// Owner draw: DrawItem, DrawSubItem and DrawColumnHeader over the IGraphics surface, each part falling
// back to the list's own painting when the handler sets DrawDefault (or nobody handles it). One
// reusable argument object per kind, so an owner-drawn repaint allocates nothing either.
public partial class ListView {
  /// <summary>
  /// Whether the app paints the items and headers itself, as WinForms' <c>OwnerDraw</c>: every item raises
  /// <see cref="DrawItem"/>; in Details view a row whose handler leaves
  /// <see cref="DrawListViewItemEventArgs.DrawDefault"/> off then raises <see cref="DrawSubItem"/> for each of
  /// its cells, and each header raises <see cref="DrawColumnHeader"/>. A part whose handler sets
  /// <c>DrawDefault</c>, or that nobody handles, is painted as without owner draw. Defaults to <see langword="false"/>.
  /// </summary>
  public bool OwnerDraw {
    get => _options?.OwnerDraw ?? false;
    set {
      if (this.OwnerDraw == value)
        return;

      this.Opt.OwnerDraw = value;
      this.Invalidate();
    }
  }

  /// <summary>Raised to paint an item while <see cref="OwnerDraw"/> is on.</summary>
  public event EventHandler<DrawListViewItemEventArgs>? DrawItem {
    add => this.Opt.DrawItem += value;
    remove {
      if (_options is { } options)
        options.DrawItem -= value;
    }
  }

  /// <summary>Raised to paint a Details cell while <see cref="OwnerDraw"/> is on and the row's
  /// <see cref="DrawItem"/> did not leave it to the list.</summary>
  public event EventHandler<DrawListViewSubItemEventArgs>? DrawSubItem {
    add => this.Opt.DrawSubItem += value;
    remove {
      if (_options is { } options)
        options.DrawSubItem -= value;
    }
  }

  /// <summary>Raised to paint a Details column header while <see cref="OwnerDraw"/> is on.</summary>
  public event EventHandler<DrawListViewColumnHeaderEventArgs>? DrawColumnHeader {
    add => this.Opt.DrawColumnHeader += value;
    remove {
      if (_options is { } options)
        options.DrawColumnHeader -= value;
    }
  }

  /// <summary>Raises <see cref="DrawItem"/>; without a handler the item is left to the list.</summary>
  protected virtual void OnDrawItem(DrawListViewItemEventArgs e) {
    if (_options?.DrawItem is { } handler)
      handler(this, e);
    else
      e.DrawDefault = true;
  }

  /// <summary>Raises <see cref="DrawSubItem"/>; without a handler the cell is left to the list.</summary>
  protected virtual void OnDrawSubItem(DrawListViewSubItemEventArgs e) {
    if (_options?.DrawSubItem is { } handler)
      handler(this, e);
    else
      e.DrawDefault = true;
  }

  /// <summary>Raises <see cref="DrawColumnHeader"/>; without a handler the header is left to the list.</summary>
  protected virtual void OnDrawColumnHeader(DrawListViewColumnHeaderEventArgs e) {
    if (_options?.DrawColumnHeader is { } handler)
      handler(this, e);
    else
      e.DrawDefault = true;
  }

  /// <summary>The owner-draw state of an item.</summary>
  private ListViewItemStates ItemStates(int index, ListViewItem item, bool selected, bool hot) {
    ListViewItemStates state = 0;
    if (selected)
      state |= ListViewItemStates.Selected;
    if (index == _focusedIndex && this.Focused)
      state |= ListViewItemStates.Focused;
    if (hot)
      state |= ListViewItemStates.Hot;
    if (this.CheckBoxes && item.Checked)
      state |= ListViewItemStates.Checked;
    if (!this.Enabled)
      state |= ListViewItemStates.Grayed;

    return state == 0 ? ListViewItemStates.Default : state;
  }

  /// <summary>
  /// Offers an item to the owner-draw handlers; <see langword="true"/> when they painted it, so the list's
  /// own painting is skipped. In Details view a row the item handler did not leave to the list is offered
  /// cell by cell, and a cell left to the list gets its own default painting.
  /// </summary>
  private bool OwnerDrawItem(IGraphics g, ITheme theme, int index, ListViewItem item, bool selected, bool hot, int cellX, int y, int cellWidth, int rowHeight) {
    var options = this.Opt;
    var state = this.ItemStates(index, item, selected, hot);
    var wide = this.View is ListViewView.Details or ListViewView.List;
    var bounds = wide ? new Rectangle(0, y, this.Width, rowHeight) : new Rectangle(cellX, y, cellWidth, rowHeight);
    var args = options.DrawItemArgs ??= new(g, item, bounds, index, state);
    args.Reset(this, g, item, bounds, index, state);
    this.OnDrawItem(args);
    if (args.DrawDefault)
      return false;

    if (this.View != ListViewView.Details || this.Columns.Count == 0)
      return true;

    var textColor = selected ? theme.SelectionText : this.ForeColor;
    var x = 0;
    for (var d = 0; d < this.Columns.Count; ++d) {
      var c = this.ColumnAtDisplay(d);
      var column = this.Columns[c];
      var cell = new Rectangle(x, y, column.Width, rowHeight);
      var sub = options.DrawSubItemArgs ??= new(g, cell, item, string.Empty, index, c, column, state);
      sub.Reset(this, g, cell, item, GetColumnText(item, c), index, c, column, state);
      this.OnDrawSubItem(sub);
      if (sub.DrawDefault) {
        if (selected && (this.FullRowSelect || c == 0))
          GlyphRenderer.FillSelection(g, theme, cell);

        this.PaintDetailsCell(g, theme, item, textColor, c, column, x, y, rowHeight);
      }

      x += column.Width;
    }

    return true;
  }

  /// <summary>Offers a header cell to <see cref="DrawColumnHeader"/>; <see langword="true"/> when it was painted.</summary>
  private bool OwnerDrawHeader(IGraphics g, ITheme theme, int columnIndex, ColumnHeader column, Rectangle bounds) {
    var options = this.Opt;
    var state = options.PressedColumn == columnIndex ? ListViewItemStates.Selected : ListViewItemStates.Default;
    var args = options.DrawColumnHeaderArgs ??= new(g, bounds, columnIndex, column, state, theme.HeaderText, theme.HeaderBackground, theme.DefaultFont);
    args.Reset(g, bounds, columnIndex, column, state, theme.HeaderText, theme.HeaderBackground, theme.DefaultFont);
    this.OnDrawColumnHeader(args);
    return !args.DrawDefault;
  }
}
