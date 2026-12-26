using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// Asks an <see cref="ListView.OwnerDraw"/> handler to paint one item (in Details view: the row, before its
/// cells); see <see cref="ListView.DrawItem"/>. Setting <see cref="DrawDefault"/> leaves it to the list. The
/// list reuses one instance for every item of a paint, so keep no reference to it.
/// </summary>
public sealed class DrawListViewItemEventArgs : EventArgs {
  private ListView? _owner;

  /// <summary>Creates arguments for painting <paramref name="item"/> into <paramref name="bounds"/>.</summary>
  public DrawListViewItemEventArgs(IGraphics graphics, ListViewItem item, Rectangle bounds, int itemIndex, ListViewItemStates state) {
    this.Graphics = graphics;
    this.Item = item;
    this.Bounds = bounds;
    this.ItemIndex = itemIndex;
    this.State = state;
  }

  /// <summary>The surface to paint on.</summary>
  public IGraphics Graphics { get; private set; }

  /// <summary>The item to paint.</summary>
  public ListViewItem Item { get; private set; }

  /// <summary>The item's cell: the full row in Details and List view.</summary>
  public Rectangle Bounds { get; private set; }

  /// <summary>The item's index.</summary>
  public int ItemIndex { get; private set; }

  /// <summary>Whether the item is selected, focused, hot, checked or the list is disabled.</summary>
  public ListViewItemStates State { get; private set; }

  /// <summary>Set by the handler to have the list paint the item as it would without owner draw.</summary>
  public bool DrawDefault { get; set; }

  /// <summary>Fills <see cref="Bounds"/> with the selection colour when the item is selected, else with the list's background.</summary>
  public void DrawBackground() {
    if (_owner is { } owner)
      this.Graphics.FillRectangle((this.State & ListViewItemStates.Selected) != 0 ? owner.Theme.SelectionBackground : owner.BackColor, this.Bounds);
  }

  /// <summary>Draws the keyboard focus ring around <see cref="Bounds"/> when the item has the focus.</summary>
  public void DrawFocusRectangle() {
    if (_owner is { } owner && (this.State & ListViewItemStates.Focused) != 0)
      GlyphRenderer.DrawFocusRing(this.Graphics, owner.Theme, new Rectangle(this.Bounds.X, this.Bounds.Y, this.Bounds.Width - 1, this.Bounds.Height - 1));
  }

  /// <summary>Draws the item's label in <see cref="Bounds"/>, shortened to fit, in the list's font and the state's colour.</summary>
  public void DrawText() => this.DrawText(ContentAlignment.MiddleLeft);

  /// <summary>Draws the item's label as <see cref="DrawText()"/>, placed in <see cref="Bounds"/> as <paramref name="alignment"/> says.</summary>
  public void DrawText(ContentAlignment alignment) {
    if (_owner is { } owner)
      DrawCellText(this.Graphics, owner, this.Item.Text, this.Bounds, this.State, alignment);
  }

  internal void Reset(ListView owner, IGraphics graphics, ListViewItem item, Rectangle bounds, int itemIndex, ListViewItemStates state) {
    _owner = owner;
    this.Graphics = graphics;
    this.Item = item;
    this.Bounds = bounds;
    this.ItemIndex = itemIndex;
    this.State = state;
    this.DrawDefault = false;
  }

  internal static void DrawCellText(IGraphics g, ListView owner, string text, Rectangle bounds, ListViewItemStates state, ContentAlignment alignment) {
    var color = (state & ListViewItemStates.Selected) != 0 ? owner.Theme.SelectionText : owner.ForeColor;
    var rect = new Rectangle(bounds.X + 2, bounds.Y, Math.Max(0, bounds.Width - 4), bounds.Height);
    g.DrawText(TextTrim.ToWidth(g, text, owner.Font, rect.Width), owner.Font, color, rect, alignment);
  }
}

/// <summary>
/// Asks an <see cref="ListView.OwnerDraw"/> handler to paint one Details cell; see <see cref="ListView.DrawSubItem"/>.
/// Raised for every column of a row whose <see cref="ListView.DrawItem"/> left <see cref="DrawListViewItemEventArgs.DrawDefault"/>
/// off. Setting <see cref="DrawDefault"/> leaves the cell to the list. The list reuses one instance, so keep no reference to it.
/// </summary>
public sealed class DrawListViewSubItemEventArgs : EventArgs {
  private ListView? _owner;

  /// <summary>Creates arguments for painting one cell.</summary>
  public DrawListViewSubItemEventArgs(IGraphics graphics, Rectangle bounds, ListViewItem item, string text, int itemIndex, int columnIndex, ColumnHeader header, ListViewItemStates itemState) {
    this.Graphics = graphics;
    this.Bounds = bounds;
    this.Item = item;
    this.Text = text;
    this.ItemIndex = itemIndex;
    this.ColumnIndex = columnIndex;
    this.Header = header;
    this.ItemState = itemState;
  }

  /// <summary>The surface to paint on.</summary>
  public IGraphics Graphics { get; private set; }

  /// <summary>The cell.</summary>
  public Rectangle Bounds { get; private set; }

  /// <summary>The row's item.</summary>
  public ListViewItem Item { get; private set; }

  /// <summary>The cell's text: the item's label in column 0, its sub-item for the others (WinForms' <c>SubItem.Text</c>).</summary>
  public string Text { get; private set; }

  /// <summary>The row's index.</summary>
  public int ItemIndex { get; private set; }

  /// <summary>The column's index in <see cref="ListView.Columns"/>.</summary>
  public int ColumnIndex { get; private set; }

  /// <summary>The column.</summary>
  public ColumnHeader Header { get; private set; }

  /// <summary>The row's state.</summary>
  public ListViewItemStates ItemState { get; private set; }

  /// <summary>Set by the handler to have the list paint the cell as it would without owner draw.</summary>
  public bool DrawDefault { get; set; }

  /// <summary>Fills <see cref="Bounds"/> with the selection colour when the row is selected, else with the list's background.</summary>
  public void DrawBackground() {
    if (_owner is { } owner)
      this.Graphics.FillRectangle((this.ItemState & ListViewItemStates.Selected) != 0 ? owner.Theme.SelectionBackground : owner.BackColor, this.Bounds);
  }

  /// <summary>Draws the focus ring around <paramref name="bounds"/> when the row has the focus.</summary>
  public void DrawFocusRectangle(Rectangle bounds) {
    if (_owner is { } owner && (this.ItemState & ListViewItemStates.Focused) != 0)
      GlyphRenderer.DrawFocusRing(this.Graphics, owner.Theme, bounds);
  }

  /// <summary>Draws <see cref="Text"/> in <see cref="Bounds"/>, shortened to fit, aligned as the column.</summary>
  public void DrawText() => this.DrawText(this.Header.TextAlign);

  /// <summary>Draws <see cref="Text"/> as <see cref="DrawText()"/>, placed in <see cref="Bounds"/> as <paramref name="alignment"/> says.</summary>
  public void DrawText(ContentAlignment alignment) {
    if (_owner is { } owner)
      DrawListViewItemEventArgs.DrawCellText(this.Graphics, owner, this.Text, this.Bounds, this.ItemState, alignment);
  }

  /// <summary>The item's cell being drawn, as WinForms' <c>SubItem</c>: <c>Item.Cells[ColumnIndex]</c>, or <see langword="null"/> past its last cell.</summary>
  public ListViewItem.ListViewSubItem? SubItem => this.ColumnIndex >= 0 && this.ColumnIndex < 1 + this.Item.SubItems.Count ? this.Item.Cells[this.ColumnIndex] : null;

  internal void Reset(ListView owner, IGraphics graphics, Rectangle bounds, ListViewItem item, string text, int itemIndex, int columnIndex, ColumnHeader header, ListViewItemStates itemState) {
    _owner = owner;
    this.Graphics = graphics;
    this.Bounds = bounds;
    this.Item = item;
    this.Text = text;
    this.ItemIndex = itemIndex;
    this.ColumnIndex = columnIndex;
    this.Header = header;
    this.ItemState = itemState;
    this.DrawDefault = false;
  }
}

/// <summary>
/// Asks an <see cref="ListView.OwnerDraw"/> handler to paint one Details column header; see
/// <see cref="ListView.DrawColumnHeader"/>. Setting <see cref="DrawDefault"/> leaves it to the list. The list
/// reuses one instance, so keep no reference to it.
/// </summary>
public sealed class DrawListViewColumnHeaderEventArgs : EventArgs {
  /// <summary>Creates arguments for painting one header.</summary>
  public DrawListViewColumnHeaderEventArgs(IGraphics graphics, Rectangle bounds, int columnIndex, ColumnHeader header, ListViewItemStates state, Color foreColor, Color backColor, Font font) {
    this.Graphics = graphics;
    this.Bounds = bounds;
    this.ColumnIndex = columnIndex;
    this.Header = header;
    this.State = state;
    this.ForeColor = foreColor;
    this.BackColor = backColor;
    this.Font = font;
  }

  /// <summary>The surface to paint on.</summary>
  public IGraphics Graphics { get; private set; }

  /// <summary>The header cell.</summary>
  public Rectangle Bounds { get; private set; }

  /// <summary>The column's index in <see cref="ListView.Columns"/>.</summary>
  public int ColumnIndex { get; private set; }

  /// <summary>The column.</summary>
  public ColumnHeader Header { get; private set; }

  /// <summary>Whether the header is pressed (<see cref="ListViewItemStates.Selected"/>) or at rest.</summary>
  public ListViewItemStates State { get; private set; }

  /// <summary>The theme's header text colour.</summary>
  public Color ForeColor { get; private set; }

  /// <summary>The theme's header background.</summary>
  public Color BackColor { get; private set; }

  /// <summary>The theme's header font.</summary>
  public Font Font { get; private set; }

  /// <summary>Set by the handler to have the list paint the header as it would without owner draw.</summary>
  public bool DrawDefault { get; set; }

  /// <summary>Fills <see cref="Bounds"/> with <see cref="BackColor"/>.</summary>
  public void DrawBackground() => this.Graphics.FillRectangle(this.BackColor, this.Bounds);

  /// <summary>Draws the caption in <see cref="Bounds"/>, shortened to fit, aligned as the column.</summary>
  public void DrawText() => this.DrawText(this.Header.TextAlign);

  /// <summary>Draws the caption as <see cref="DrawText()"/>, placed in <see cref="Bounds"/> as <paramref name="alignment"/> says.</summary>
  public void DrawText(ContentAlignment alignment) {
    var rect = new Rectangle(this.Bounds.X + 2, this.Bounds.Y, Math.Max(0, this.Bounds.Width - 4), this.Bounds.Height);
    this.Graphics.DrawText(TextTrim.ToWidth(this.Graphics, this.Header.Text, this.Font, rect.Width), this.Font, this.ForeColor, rect, alignment);
  }

  internal void Reset(IGraphics graphics, Rectangle bounds, int columnIndex, ColumnHeader header, ListViewItemStates state, Color foreColor, Color backColor, Font font) {
    this.Graphics = graphics;
    this.Bounds = bounds;
    this.ColumnIndex = columnIndex;
    this.Header = header;
    this.State = state;
    this.ForeColor = foreColor;
    this.BackColor = backColor;
    this.Font = font;
    this.DrawDefault = false;
  }
}
