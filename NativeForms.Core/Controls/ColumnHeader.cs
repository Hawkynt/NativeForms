using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// A single column in a <see cref="ListView"/>'s <see cref="ListView.Columns"/> collection (Details
/// view). Carries the header caption, the pixel width of the column, how its cell text is aligned, an
/// optional header icon from the owner's <see cref="ListView.SmallImageList"/> and where the column is
/// shown (<see cref="DisplayIndex"/>).
/// </summary>
public class ColumnHeader {
  /// <summary>Creates an empty column of default width.</summary>
  public ColumnHeader() { }

  /// <summary>Creates a column with the given caption.</summary>
  /// <param name="text">The header caption.</param>
  public ColumnHeader(string text) => this.Text = text;

  /// <summary>Creates a column with the given caption and width.</summary>
  /// <param name="text">The header caption.</param>
  /// <param name="width">The column width in pixels.</param>
  public ColumnHeader(string text, int width) {
    this.Text = text;
    this.Width = width;
  }

  /// <summary>The header caption.</summary>
  public string Text {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.OnChanged();
    }
  } = string.Empty;

  /// <summary>
  /// The column width in pixels. Defaults to 120. WinForms' -1 fits the column to its content and -2 to its caption
  /// (the last column then reaching the list's right edge): at once on a shown list, else when the list is shown.
  /// </summary>
  public int Width {
    get => field;
    set {
      if (value is AutoContentWidth or AutoHeaderWidth && this.Owner?.FittedWidth(this, value == AutoContentWidth ? ColumnHeaderAutoResizeStyle.ColumnContent : ColumnHeaderAutoResizeStyle.HeaderSize) is { } fitted)
        value = fitted;

      if (field == value)
        return;

      var old = field;
      field = value;
      this.OnChanged();
      if (old != value)
        this.Owner?.OnColumnWidthChanged(this);
    }
  } = 120;

  /// <summary>WinForms' width that fits a column to its content (<c>LVSCW_AUTOSIZE</c>).</summary>
  internal const int AutoContentWidth = -1;

  /// <summary>WinForms' width that fits a column to its caption (<c>LVSCW_AUTOSIZE_USEHEADER</c>).</summary>
  internal const int AutoHeaderWidth = -2;

  /// <summary>Sizes the column as <paramref name="headerAutoResize"/> says, as <see cref="ListView.AutoResizeColumn"/>;
  /// a column in no list keeps its width.</summary>
  public void AutoResize(ColumnHeaderAutoResizeStyle headerAutoResize) {
    if (this.Owner is { } owner && owner.Columns.IndexOf(this) is >= 0 and var index)
      owner.AutoResizeColumn(index, headerAutoResize);
  }

  /// <summary>The images of the column's list, its <see cref="ListView.SmallImageList"/>, that
  /// <see cref="ImageIndex"/> and <see cref="ImageKey"/> pick from; <see langword="null"/> for a column in no list.</summary>
  public ImageList? ImageList => this.Owner?.SmallImageList;

  /// <summary>A copy of the column's caption, width and alignment, as WinForms' <c>Clone</c>; in no list.</summary>
  public ColumnHeader Clone() => new() { Text = this.Text, Width = this.Width, TextAlign = this.TextAlign };

  /// <summary>How the header and cell text are aligned. Defaults to <see cref="ContentAlignment.MiddleLeft"/>.</summary>
  public ContentAlignment TextAlign {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.OnChanged();
    }
  } = ContentAlignment.MiddleLeft;

  /// <summary>The index of the header icon in the owning <see cref="ListView.SmallImageList"/>, or -1 for
  /// none (the default). It wins over <see cref="ImageKey"/>.</summary>
  public int ImageIndex {
    get => field;
    set {
      value = Math.Max(-1, value);
      if (field == value)
        return;

      field = value;
      this.OnChanged();
    }
  } = -1;

  /// <summary>The key of the header icon in the owning <see cref="ListView.SmallImageList"/>, used while
  /// <see cref="ImageIndex"/> is -1.</summary>
  public string? ImageKey {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.OnChanged();
    }
  }

  /// <summary>Arbitrary caller data associated with the column.</summary>
  public object? Tag { get; set; }

  /// <summary>
  /// The column's key, as WinForms' <c>Name</c>: what <c>Columns.IndexOfKey</c>, <c>ContainsKey</c> and
  /// <c>RemoveByKey</c> look it up by, ignoring case. Empty (the default) is no key; <see langword="null"/> is
  /// normalized to empty. It is never painted.
  /// </summary>
  public string Name {
    get => field;
    set => field = value ?? string.Empty;
  } = string.Empty;

  /// <summary>The list view the column belongs to, or <see langword="null"/> while it is not in one.</summary>
  public ListView? ListView => this.Owner;

  /// <summary>The column's position in its list view's <see cref="ListView.Columns"/>, or -1 while it is not in one.</summary>
  public int Index => this.Owner?.Columns.IndexOf(this) ?? -1;

  /// <summary>
  /// Where the column is shown, counted from the left, while <see cref="ListView.Columns"/> keeps the
  /// order the sub-items follow. Setting it on an attached column moves it there and shifts the columns in
  /// between, as dragging its header does (<see cref="ListView.AllowColumnReorder"/>); a column not yet
  /// attached keeps the value until it is added. Reads the column's position in
  /// <see cref="ListView.Columns"/> until anything reorders it.
  /// </summary>
  public int DisplayIndex {
    get => this.Owner?.GetDisplayIndex(this) ?? (this.RequestedDisplayIndex < 0 ? 0 : this.RequestedDisplayIndex);
    set {
      if (this.Owner is { } owner)
        owner.SetDisplayIndex(this, value);
      else
        this.RequestedDisplayIndex = value;
    }
  }

  /// <summary>The display position asked for before the column was attached, or -1.</summary>
  internal int RequestedDisplayIndex { get; set; } = -1;

  /// <summary>The list view this column belongs to, or <see langword="null"/>.</summary>
  internal ListView? Owner { get; set; }

  /// <summary>Raised after any visual property changed so an owning control can repaint.</summary>
  internal event EventHandler? Changed;

  /// <summary>Raises <see cref="Changed"/>.</summary>
  private protected void OnChanged() {
    this.Changed?.Invoke(this, EventArgs.Empty);
    this.Owner?.Invalidate();
  }
}
