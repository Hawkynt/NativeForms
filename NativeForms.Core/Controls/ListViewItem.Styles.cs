using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

// The item's colours, font and indent, as WinForms' (#765). They are the first cell's style: an item's ForeColor is
// Cells[0].ForeColor, so they are made only when set, and unset ones fall back to the list's.
public sealed partial class ListViewItem {
  private bool _ownCellStyles;
  private int _indentCount;

  /// <summary>Creates an item from its column texts with an icon, text colour, background and font, as WinForms.</summary>
  public ListViewItem(string[]? items, int imageIndex, Color foreColor, Color backColor, Font? font) : this(items, imageIndex)
    => this.SetStyle(foreColor, backColor, font);

  /// <summary>Creates an item from its column texts with an icon key, text colour, background and font, as WinForms.</summary>
  public ListViewItem(string[]? items, string? imageKey, Color foreColor, Color backColor, Font? font) : this(items, imageKey)
    => this.SetStyle(foreColor, backColor, font);

  /// <summary>Creates an item in a group from its column texts with an icon, text colour, background and font, as WinForms.</summary>
  public ListViewItem(string[]? items, int imageIndex, Color foreColor, Color backColor, Font? font, ListViewGroup? group)
    : this(items, imageIndex, foreColor, backColor, font) => this.Group = group;

  /// <summary>Creates an item in a group from its column texts with an icon key, text colour, background and font, as WinForms.</summary>
  public ListViewItem(string[]? items, string? imageKey, Color foreColor, Color backColor, Font? font, ListViewGroup? group)
    : this(items, imageKey, foreColor, backColor, font) => this.Group = group;

  /// <summary>The item's text colour: its own, else the list's. Its cells show it too while <see cref="UseItemStyleForSubItems"/> is on.</summary>
  public Color ForeColor {
    get => this.StyleAt(0)?.ForeColor is { IsEmpty: false } color ? color : this.Owner?.ForeColor ?? (Application.Theme ?? Application.SystemTheme).ControlText;
    set => this.Cells[0].ForeColor = value;
  }

  /// <summary>The item's background: its own, else the list's. Its cells show it too while <see cref="UseItemStyleForSubItems"/> is on.</summary>
  public Color BackColor {
    get => this.StyleAt(0)?.BackColor is { IsEmpty: false } color ? color : this.Owner?.BackColor ?? (Application.Theme ?? Application.SystemTheme).FieldBackground;
    set => this.Cells[0].BackColor = value;
  }

  /// <summary>The item's font: its own, else the list's. Its cells show it too while <see cref="UseItemStyleForSubItems"/> is on.</summary>
  public Font Font {
    get => this.StyleAt(0)?.Font ?? this.Owner?.Font ?? Control.DefaultFont;
    set => this.Cells[0].Font = value;
  }

  /// <summary>
  /// Whether every cell shows the item's <see cref="ForeColor"/>, <see cref="BackColor"/> and <see cref="Font"/>
  /// (the default, as WinForms); off, each cell of the Details view shows its own.
  /// </summary>
  public bool UseItemStyleForSubItems {
    get => !_ownCellStyles;
    set {
      if (_ownCellStyles == !value)
        return;

      _ownCellStyles = !value;
      this.Owner?.Invalidate();
    }
  }

  /// <summary>How many small-icon widths the label is indented in the Details view. Negative values throw, as in WinForms.</summary>
  public int IndentCount {
    get => _indentCount;
    set {
      ArgumentOutOfRangeException.ThrowIfNegative(value);
      if (_indentCount == value)
        return;

      _indentCount = value;
      this.Owner?.Invalidate();
    }
  }

  /// <summary>The image list the item's icon comes from in the list's current view: the large one for LargeIcon and Tile, else the small one.</summary>
  public ImageList? ImageList => this.Owner is not { } list ? null
    : list.View is ListViewView.LargeIcon or ListViewView.Tile ? list.LargeImageList : list.SmallImageList;

  /// <summary>The style cell <paramref name="cell"/> paints with: the item's own while <see cref="UseItemStyleForSubItems"/> is on.</summary>
  internal CellStyle? PaintStyle(int cell) => this.StyleAt(_ownCellStyles ? cell : 0);

  private CellStyle? StyleAt(int cell) => _cells?.StyleAt(cell);

  private void SetStyle(Color foreColor, Color backColor, Font? font) {
    if (!foreColor.IsEmpty)
      this.ForeColor = foreColor;
    if (!backColor.IsEmpty)
      this.BackColor = backColor;
    if (font is { } chosen)
      this.Font = chosen;
  }

  /// <summary>Copies the colours, font, cell styles and indent onto a clone.</summary>
  private void CopyStylesTo(ListViewItem copy) {
    copy._ownCellStyles = _ownCellStyles;
    copy._indentCount = _indentCount;
    if (_cells is null)
      return;

    for (var i = 0; i < copy.Cells.Count && i < _cells.Count; ++i)
      if (_cells.StyleAt(i) is not null)
        copy.Cells[i].CopyStyle(_cells[i]);
  }

  /// <summary>The colours and font a cell has of its own; empty colours and a <see langword="null"/> font are the list's.</summary>
  internal sealed class CellStyle {
    public Color ForeColor;
    public Color BackColor;
    public Font? Font;

    public CellStyle Clone() => (CellStyle)this.MemberwiseClone();
  }
}
