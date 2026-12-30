using System.Drawing;
using System.Globalization;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// A column definition for a <see cref="DataGridView"/>. Cell values are produced by reflection-free
/// selector delegates (row item → value / icon / state), so binding stays trim/AOT-safe. One class
/// covers every <see cref="DataGridViewColumnKind"/> — the kind-specific selectors are simply unused
/// by the other kinds — which keeps the grid's paint switch free of per-cell objects.
/// </summary>
public sealed partial class DataGridViewColumn {
  /// <summary>Creates a column bound to the given value selector.</summary>
  /// <param name="headerText">The text painted in the column header.</param>
  /// <param name="valueSelector">Maps a row item to the value shown in this cell (rendered via <c>ToString()</c>).</param>
  public DataGridViewColumn(string headerText, Func<object?, object?> valueSelector) {
    this.HeaderText = headerText ?? string.Empty;
    this.ValueSelector = valueSelector ?? NoValue;
    this.IsUnbound = valueSelector is null;
  }

  /// <summary>
  /// Creates an unbound column, as the WinForms designer adds one: it shows its own cell of an unbound row — the
  /// <c>object?[]</c> of one value per column that <see cref="DataGridView.Rows"/>, the new row and
  /// <see cref="DataGridView.RowCount"/> add — at the column's index in <see cref="DataGridView.Columns"/>, and
  /// nothing for any other item, until <see cref="ValueSelector"/> is set.
  /// </summary>
  /// <param name="headerText">The text painted in the column header.</param>
  public DataGridViewColumn(string headerText) : this(headerText, null!) { }

  private static readonly Func<object?, object?> NoValue = static _ => null;

  /// <summary>The columns the column belongs to, set while it is in a grid's <see cref="DataGridView.Columns"/>.</summary>
  internal DataGridViewColumnCollection? Owner { get; set; }

  /// <summary>The grid whose <see cref="DataGridView.Columns"/> holds the column, or <see langword="null"/>.</summary>
  public DataGridView? DataGridView => this.Owner?.Grid;

  /// <summary>The column's index in its grid's <see cref="DataGridView.Columns"/>, or -1 outside a grid.</summary>
  public int Index => this.Owner?.IndexOf(this) ?? -1;

  /// <summary>Whether <see cref="DataGridView.AutoGenerateColumns"/> made the column, so a new data source takes it away again.</summary>
  internal bool IsGenerated;

  /// <summary>Whether the column reads its cell of an unbound row: made without a <see cref="ValueSelector"/>.</summary>
  internal bool IsUnbound { get; private set; }

  /// <summary>The text painted in the column header.</summary>
  public string HeaderText {
    get;
    set {
      if (value == field)
        return;
      field = value;
      this.DataGridView?.OnColumnHeaderTextChanged(this);
    }
  }

  /// <summary>The name a row's <see cref="DataGridViewCellCollection"/> finds the column's cell by (<c>Cells["Id"]</c>),
  /// matched regardless of case as in WinForms. Empty by default.</summary>
  public string Name {
    get;
    set {
      value ??= string.Empty;
      if (value == field)
        return;
      field = value;
      this.DataGridView?.OnColumnNameChanged(this);
    }
  } = string.Empty;

  /// <summary>How this column renders and reacts to clicks. Defaults to
  /// <see cref="DataGridViewColumnKind.Text"/>.</summary>
  public DataGridViewColumnKind Kind { get; set; }

  /// <summary>The column width in pixels.</summary>
  public int Width {
    get;
    set {
      if (value == field)
        return;
      field = value;
      this.DataGridView?.OnColumnWidthChanged(this);
    }
  } = 100;

  /// <summary>The narrowest width the column accepts, floored at 2 px: the lower bound of a user's
  /// divider drag and of the share a <see cref="DataGridViewAutoSizeColumnMode.Fill"/> column
  /// receives.</summary>
  public int MinimumWidth {
    get => field;
    set {
      value = Math.Max(2, value);
      if (value == field)
        return;
      field = value;
      this.DataGridView?.OnColumnMinimumWidthChanged(this);
    }
  } = 8;

  /// <summary>The column's share of the leftover viewport width under
  /// <see cref="DataGridViewAutoSizeColumnMode.Fill"/>, relative to the other fill columns'
  /// weights. Kept above zero.</summary>
  public float FillWeight {
    get => field;
    set => field = value > 0f ? value : 1f;
  } = 100f;

  /// <summary>Whether the user may drag this column's divider: <see cref="DataGridViewTriState.True"/>
  /// and <see cref="DataGridViewTriState.False"/> override the grid's
  /// <see cref="DataGridView.AllowUserToResizeColumns"/>; <see cref="DataGridViewTriState.NotSet"/>
  /// (the default) inherits it — WinForms semantics.</summary>
  public DataGridViewTriState Resizable {
    get;
    set {
      if (value == field)
        return;
      field = value;
      this.DataGridView?.OnColumnStateChanged(this, DataGridViewElementStates.Resizable);
    }
  }

  /// <summary>Alignment of the cell content within the column.</summary>
  public ContentAlignment Alignment {
    get;
    set {
      if (value == field)
        return;
      field = value;
      this.DataGridView?.OnColumnAlignmentChanged(this);
    }
  } = ContentAlignment.MiddleLeft;

  /// <summary>
  /// The formatted cell text per model row (a bounded window of rows past a few thousand), filled lazily by the grid and dropped whenever the
  /// rows or this column's text-shaping selectors change. Repainting an unchanged cell must never
  /// re-run a selector, box a value or re-format it — the §4 zero-steady-state-paint-allocation
  /// guarantee for grids.
  /// </summary>
  internal DataGridViewDisplayTextCache? DisplayTextCache;

  /// <summary>Maps a row item to the value shown in this cell (rendered via <c>ToString()</c>).</summary>
  public Func<object?, object?> ValueSelector {
    get => field;
    set {
      field = value ?? NoValue;
      this.IsUnbound = false;
      this.DisplayTextCache = null;
    }
  }

  /// <summary>
  /// The member of the row items the column shows and edits by name, as in WinForms; <c>""</c> (the default) for
  /// none. Setting a name points <see cref="ValueSelector"/>, <see cref="ValueSetter"/> and <see cref="TextSetter"/> at
  /// that member, found through the items' <c>[Bindable]</c> lookup (no reflection) and resolved once per item type;
  /// an edit is parsed into the member's type. An item without the member shows nothing, and a read-only member
  /// takes no edit. Selectors set afterwards replace these; <c>""</c> makes the column unbound again.
  /// </summary>
  public string DataPropertyName {
    get => field ?? string.Empty;
    set {
      value ??= string.Empty;
      if (value == this.DataPropertyName)
        return;

      field = value;
      _boundType = null;
      _boundMember = null;
      if (value.Length > 0)
        this.DataGridView?.OnColumnBound(this);
      if (value.Length == 0) {
        this.ValueSelector = NoValue;
        this.IsUnbound = true;
        this.ValueSetter = null;
        this.TextSetter = null;
        this.DataGridView?.OnColumnDataPropertyNameChanged(this);
        return;
      }

      this.ValueSelector = this.ReadBound;
      this.ValueSetter = this.WriteBound;
      this.TextSetter = this.WriteBound;
      this.DataGridView?.OnColumnDataPropertyNameChanged(this);
    }
  }

  private Type? _boundType;
  private BindableMember? _boundMember;

  /// <summary>The <see cref="DataPropertyName"/> member of <paramref name="item"/>'s type, resolved for the last type seen.</summary>
  private BindableMember? BoundMember(object item) {
    var type = item.GetType();
    if (_boundType != type) {
      _boundMember = BindableMembers.FindBindable(item, this.DataPropertyName);
      _boundType = type;
    }

    return _boundMember;
  }

  private object? ReadBound(object? item) => item is not null && this.BoundMember(item) is { } member ? member.GetValue(item) : null;

  private void WriteBound(object? item, object? value) {
    if (item is null || this.BoundMember(item) is not { IsReadOnly: false } member)
      return;

    var type = member.MemberType;
    if (value is not null && !type.IsInstanceOfType(value) && type != typeof(object))
      value = BindingFormatter.ParseObject(value, type, CultureInfo.CurrentCulture, null, BindingFormatter.DefaultDataSourceNullValue(type));
    member.SetValue(item, value is DBNull ? null : value);
  }

  private void WriteBound(object? item, string text) => this.WriteBound(item, (object?)text);

  /// <summary>Optional selector producing a per-cell icon painted beside the text;
  /// <see langword="null"/> for none. <see cref="TextImageRelation"/> decides which side.</summary>
  public Func<object?, IImage?>? ImageSelector { get; set; }

  /// <summary>Where the <see cref="ImageSelector"/> icon sits relative to the cell text. Defaults to
  /// <see cref="Drawing.TextImageRelation.ImageBeforeText"/>, the classic leading icon.</summary>
  public TextImageRelation TextImageRelation { get; set; } = TextImageRelation.ImageBeforeText;

  /// <summary>The fixed box the cell icon is drawn into, or <see cref="Size.Empty"/> (the default) to
  /// size it to the row height. See <see cref="KeepImageAspectRatio"/>.</summary>
  public Size ImageSize { get; set; }

  /// <summary>
  /// How the <see cref="ImageSelector"/> and <see cref="ImagesSelector"/> images are resampled into their
  /// box. <see cref="Drawing.ImageScaling.Crisp"/> (the default) treats them as icons: drawn pixel for
  /// pixel when they match the box's device size, enlarged by whole factors with nearest-neighbour
  /// sampling and centred when smaller, reduced smoothly when larger. Set
  /// <see cref="Drawing.ImageScaling.Smooth"/> for a column of pictures (photographs, previews), which
  /// then fill their box through the platform's smooth filter at any factor. Badges from
  /// <see cref="OverlayImagesSelector"/> are always icons.
  /// </summary>
  public ImageScaling ImageScaling { get; set; } = ImageScaling.Crisp;

  /// <summary>Whether an icon drawn into an explicit <see cref="ImageSize"/> keeps its aspect ratio,
  /// letterboxed inside that box rather than stretched. Defaults to <see langword="true"/>;
  /// <see langword="false"/> stretches it over the whole box, resampled as <see cref="ImageScaling"/> says.</summary>
  public bool KeepImageAspectRatio { get; set; } = true;

  /// <summary>The largest edge, in pixels, of one icon in a
  /// <see cref="DataGridViewColumnKind.MultiImage"/> cell, or <c>0</c> (the default) to fill the row
  /// height. Icons stay square.</summary>
  public int MaxImageSize { get; set; }

  /// <summary>The gap between adjacent icons in a <see cref="DataGridViewColumnKind.MultiImage"/>
  /// cell. Defaults to <c>4</c>.</summary>
  public int ImageGap { get; set; } = 4;

  /// <summary>The inset from the cell edges for a <see cref="DataGridViewColumnKind.MultiImage"/>
  /// cell's icon strip. Defaults to <c>2</c>.</summary>
  public int ImagePadding { get; set; } = 2;

  /// <summary>Optional per-icon tooltip for a <see cref="DataGridViewColumnKind.MultiImage"/> cell,
  /// taking the row item and the icon index; <see langword="null"/> falls back to
  /// <see cref="TooltipSelector"/>.</summary>
  public Func<object?, int, string?>? ImageTooltipSelector { get; set; }

  /// <summary>
  /// Optional badge icons drawn over the cell's <see cref="ImageSelector"/> icon — the "shortcut
  /// arrow / shared / offline" overlays a file list stacks on one item. The selector returns only the
  /// badges that currently apply, so several conditions compose; they are drawn at the icon's bottom
  /// right, most recent last, each shifted left by one badge width.
  /// </summary>
  public Func<object?, IReadOnlyList<IImage>>? OverlayImagesSelector { get; set; }

  /// <summary>The edge, in pixels, of one <see cref="OverlayImagesSelector"/> badge, or <c>0</c> (the
  /// default) for half the host icon.</summary>
  public int OverlaySize { get; set; }

  /// <summary>Whether every cell in this column refuses edits and check toggling. Combined with the
  /// grid and per-cell levels by <see cref="DataGridView.IsCellReadOnly"/>.</summary>
  public bool ReadOnly {
    get;
    set {
      if (value == field)
        return;
      field = value;
      this.DataGridView?.OnColumnStateChanged(this, DataGridViewElementStates.ReadOnly);
    }
  }

  /// <summary>Optional per-cell read-only predicate over the row item; <see langword="null"/> means
  /// not read-only at the cell level.</summary>
  public Func<object?, bool>? ReadOnlyCellSelector { get; set; }

  /// <summary>Maps a row item to the check state of a <see cref="DataGridViewColumnKind.Check"/>
  /// cell; unset cells render unchecked.</summary>
  public Func<object?, bool>? CheckedSelector { get; set; }

  /// <summary>Writes the toggled check state back to the row item when a
  /// <see cref="DataGridViewColumnKind.Check"/> cell is clicked and the cell is not read-only;
  /// <see langword="null"/> makes the glyph display-only.</summary>
  public Action<object?, bool>? CheckedSetter { get; set; }

  /// <summary>Maps a row item to whether a <see cref="DataGridViewColumnKind.Button"/> cell is
  /// enabled; <see langword="null"/> means always enabled. Disabled buttons grey their text and
  /// raise no <see cref="DataGridView.CellContentClick"/>.</summary>
  public Func<object?, bool>? EnabledSelector { get; set; }

  /// <summary>Maps a row item to the icons of a <see cref="DataGridViewColumnKind.MultiImage"/>
  /// cell, painted side by side. Return a cached list — the selector runs on the paint path.</summary>
  public Func<object?, IReadOnlyList<IImage>>? ImagesSelector { get; set; }

  /// <summary>Maps a row item to the 0..100 fill of a <see cref="DataGridViewColumnKind.Progress"/>
  /// cell; values outside the range are clamped.</summary>
  public Func<object?, int>? ProgressSelector { get; set; }

  /// <summary>
  /// The cell level of the style chain per row item, the counterpart of a WinForms cell's <c>Style</c>;
  /// <see langword="null"/> sets nothing. Returns a value type, so it is safe on the paint path.
  /// </summary>
  public Func<object?, DataGridViewCellStyle>? CellStyleSelector {
    get => field;
    set {
      field = value;
      this.DisplayTextCache = null;
    }
  }

  /// <summary>
  /// The column level of the style chain: what this column's cells inherit below the row levels and above
  /// <see cref="DataGridView.DefaultCellStyle"/>. Assign a whole style to change it.
  /// </summary>
  public DataGridViewCellStyle DefaultCellStyle {
    get => field;
    set {
      if (field == value)
        return;
      field = value;
      this.DisplayTextCache = null;
      this.DataGridView?.OnColumnDefaultCellStyleChanged(this);
    }
  }

  /// <summary>Optional override of the displayed cell text; return <see langword="null"/> to fall
  /// back to <see cref="ValueSelector"/>.</summary>
  public Func<object?, string?>? DisplayTextSelector {
    get => field;
    set {
      field = value;
      this.DisplayTextCache = null;
    }
  }

  /// <summary>Optional formatter over the <see cref="ValueSelector"/> result — the reflection-free
  /// <c>CellFormatting</c> seam: it runs after the value selector and shapes the displayed text
  /// only, so editors still seed from the raw value. Its result is cached per cell until the row
  /// changes, so it never runs per frame.</summary>
  public Func<object?, string>? FormatSelector {
    get => field;
    set {
      field = value;
      this.DisplayTextCache = null;
    }
  }

  /// <summary>Optional per-cell tooltip text, surfaced through
  /// <see cref="DataGridView.GetCellTooltip(int, int)"/>; <see langword="null"/> for none.</summary>
  public Func<object?, string?>? TooltipSelector { get; set; }

  /// <summary>The error text of a cell over the row item, shown as the error glyph in the cell and as its
  /// tooltip while <see cref="DataGridView.ShowCellErrors"/> is on; <see langword="null"/> or empty for none.
  /// Runs on the paint path: return a cached string, capture nothing.</summary>
  public Func<object?, string?>? ErrorTextSelector { get; set; }

  /// <summary>Whether clicking this column's header sorts the grid. Defaults to
  /// <see cref="DataGridViewColumnSortMode.NotSortable"/>.</summary>
  public DataGridViewColumnSortMode SortMode {
    get;
    set {
      if (value == field)
        return;
      field = value;
      this.DataGridView?.OnColumnSortModeChanged(this);
    }
  }

  /// <summary>
  /// The display values this column accepts, or <see langword="null"/> when it filters nothing.
  /// A row shows only while every filtered column accepts the text that column displays for it.
  /// </summary>
  /// <remarks>
  /// Values rather than a predicate, because that is what the filter menu offers and what a saved
  /// layout can round-trip. A column whose set is empty hides every row, which is what unchecking
  /// everything in the menu means and is deliberately not silently corrected to "no filter".
  /// </remarks>
  public IReadOnlyCollection<string>? Filter { get; set; }

  /// <summary>Optional row-item comparison used when this column sorts; <see langword="null"/> falls
  /// back to comparing the values <see cref="ValueSelector"/> produces.</summary>
  public Comparison<object?>? SortComparison { get; set; }

  /// <summary>How the column width is computed. Defaults to
  /// <see cref="DataGridViewAutoSizeColumnMode.None"/>.</summary>
  public DataGridViewAutoSizeColumnMode AutoSizeMode {
    get;
    set {
      if (value == field)
        return;
      var previous = field;
      field = value;
      this.DataGridView?.OnAutoSizeColumnModeChanged(this, previous);
    }
  }

  /// <summary>
  /// Whether a text cell without an icon breaks its text into lines at word boundaries and at its own
  /// line breaks, instead of one line ending in an ellipsis. The lines start at the cell's top; the
  /// last line that fits ends in an ellipsis when more text follows. To grow rows automatically
  /// set <see cref="DataGridView.AutoSizeRowsMode"/>. Defaults to <see langword="false"/>.
  /// </summary>
  public bool WrapText { get; set; }

  /// <summary>Whether the whole column is selected (in <see cref="DataGridViewSelectionMode.FullColumnSelect"/> and
  /// <see cref="DataGridViewSelectionMode.ColumnHeaderSelect"/>); setting it selects the column there and throws
  /// <see cref="InvalidOperationException"/> in the other modes, as in WinForms.</summary>
  public bool Selected {
    get => (this.State & DataGridViewElementStates.Selected) != 0;
    set {
      if (this.DataGridView is { } grid)
        grid.SetColumnSelected(this.Index, value);
    }
  }

  /// <summary>Whether the column shows on screen.</summary>
  public bool Displayed => (this.State & DataGridViewElementStates.Displayed) != 0;

  /// <summary>The column's states: displayed, frozen, read only, resizable, selected, visible; none before it joins a grid.</summary>
  public DataGridViewElementStates State => this.DataGridView is { } grid ? grid.ColumnStatesOf(this.Index) : DataGridViewElementStates.None;

  /// <summary>Whether the column has a style of its own.</summary>
  public bool HasDefaultCellStyle => !this.DefaultCellStyle.IsEmpty;

  /// <summary>The style the column's cells start from: its <see cref="DefaultCellStyle"/> over the grid's.</summary>
  public DataGridViewCellStyle InheritedStyle => this.DataGridView is { } grid ? this.DefaultCellStyle.InheritFrom(grid.DefaultCellStyle) : this.DefaultCellStyle;

  /// <summary>How the column sizes: its own <see cref="AutoSizeMode"/>, else the grid's <see cref="DataGridView.AutoSizeColumnsMode"/>.</summary>
  public DataGridViewAutoSizeColumnMode InheritedAutoSizeMode
      => this.AutoSizeMode != DataGridViewAutoSizeColumnMode.None || this.DataGridView is not { } grid ? this.AutoSizeMode : grid.AutoSizeColumnsMode;

  /// <summary>Whether the column shows a member of the grid's data source (it has a <see cref="DataPropertyName"/> and the
  /// grid a <see cref="DataGridView.DataSource"/>).</summary>
  public bool IsDataBound => this.DataPropertyName.Length > 0 && this.DataGridView?.DataSource is not null;

  /// <summary>The WinForms cell class the column's cells are, by its <see cref="Kind"/>.</summary>
  public Type CellType => this.Kind switch {
    DataGridViewColumnKind.Text or DataGridViewColumnKind.MaskedText => typeof(DataGridViewTextBoxCell),
    DataGridViewColumnKind.Check => typeof(DataGridViewCheckBoxCell),
    DataGridViewColumnKind.ComboBox => typeof(DataGridViewComboBoxCell),
    DataGridViewColumnKind.Button => typeof(DataGridViewButtonCell),
    DataGridViewColumnKind.Link => typeof(DataGridViewLinkCell),
    DataGridViewColumnKind.Image => typeof(DataGridViewImageCell),
    _ => typeof(DataGridViewCell),
  };

  /// <summary>The width the column wants by <paramref name="autoSizeColumnMode"/>: the widest of its cells
  /// for the measuring modes, its <see cref="Width"/> otherwise; its width before the grid is realized.</summary>
  public int GetPreferredWidth(DataGridViewAutoSizeColumnMode autoSizeColumnMode, bool fixedHeight) {
    if (autoSizeColumnMode is DataGridViewAutoSizeColumnMode.None or DataGridViewAutoSizeColumnMode.Fill || this.DataGridView is not { } grid)
      return this.Width;

    var width = this.Width;
    var widest = 0;
    for (var row = 0; row < grid.Rows.Count; ++row)
      widest = Math.Max(widest, grid.PreferredCellSize(this.Index, row).Width);
    return widest > 0 ? Math.Max(this.MinimumWidth, widest) : width;
  }

  /// <summary>Whether the column is pinned at the left edge: frozen columns form the leading run of
  /// the display order and stay put while <see cref="DataGridView.HorizontalOffset"/> scrolls the
  /// rest underneath them.</summary>
  public bool Frozen {
    get;
    set {
      if (value == field)
        return;
      field = value;
      this.DataGridView?.OnColumnStateChanged(this, DataGridViewElementStates.Frozen);
    }
  }

  /// <summary>Whether the column shows. A hidden column takes no space, paints, hit-tests and copies nothing, and the
  /// current cell leaves it, as in WinForms. Defaults to <see langword="true"/>.</summary>
  public bool Visible {
    get => !field;
    set {
      if (field == !value)
        return;

      field = !value;
      this.DataGridView?.OnColumnVisibilityChanged(this);
      this.DataGridView?.OnColumnStateChanged(this, DataGridViewElementStates.Visible);
    }
  }

  /// <summary>The tip the column header shows while the pointer rests on it (with
  /// <see cref="DataGridView.ShowCellToolTips"/>); empty for none.</summary>
  public string ToolTipText {
    get;
    set {
      value ??= string.Empty;
      if (value == field)
        return;
      field = value;
      this.DataGridView?.OnColumnToolTipTextChanged(this);
    }
  } = string.Empty;

  /// <summary>The menu a right-click on one of the column's cells opens when neither
  /// <see cref="DataGridView.CellContextMenuStripNeeded"/> nor <see cref="DataGridView.RowContextMenuStripNeeded"/> gave
  /// one; <see langword="null"/> (the default) falls back to the grid's.</summary>
  public ContextMenuStrip? ContextMenuStrip {
    get;
    set {
      if (ReferenceEquals(value, field))
        return;
      field = value;
      this.DataGridView?.OnColumnContextMenuStripChanged(this);
    }
  }

  /// <summary>Data of the caller's own.</summary>
  public object? Tag { get; set; }

  /// <summary>
  /// Whether a <see cref="DataGridViewColumnKind.Check"/> cell has an indeterminate third state: a click then cycles
  /// unchecked, checked, indeterminate, and a cell that stores its state (no <see cref="CheckedSetter"/>) stores a
  /// <see cref="CheckState"/> unless the values below are set.
  /// </summary>
  public bool ThreeState { get; set; }

  /// <summary>The cell value a <see cref="DataGridViewColumnKind.Check"/> cell without <see cref="CheckedSelector"/>
  /// shows checked, and stores when checked; <see langword="null"/> stands for <see langword="true"/>.</summary>
  public object? TrueValue { get; set; }

  /// <summary>The cell value a check cell shows unchecked, and stores when unchecked; <see langword="null"/> stands
  /// for <see langword="false"/>.</summary>
  public object? FalseValue { get; set; }

  /// <summary>The cell value a <see cref="ThreeState"/> check cell shows indeterminate, and stores when it becomes
  /// so; <see langword="null"/> stands for <see cref="CheckState.Indeterminate"/>.</summary>
  public object? IndeterminateValue { get; set; }

  /// <summary>The caption every <see cref="DataGridViewColumnKind.Button"/> or <see cref="DataGridViewColumnKind.Link"/>
  /// cell shows while <see cref="UseColumnTextForValue"/> is on.</summary>
  public string? Text {
    get => field;
    set {
      field = value;
      this.DisplayTextCache = null;
    }
  }

  /// <summary>Whether button and link cells show <see cref="Text"/> instead of their own value (WinForms'
  /// <c>UseColumnTextForButtonValue</c> and <c>UseColumnTextForLinkValue</c>).</summary>
  public bool UseColumnTextForValue {
    get => field;
    set {
      field = value;
      this.DisplayTextCache = null;
    }
  }

  /// <summary>The column's position in the display order, or a negative value (the default) for its
  /// position in <see cref="DataGridView.Columns"/>. A drag-reorder gesture rewrites it on every
  /// column; assigning it directly reorders the presentation on the next repaint —
  /// <see cref="DataGridView.Columns"/> itself is never reordered.</summary>
  public int DisplayIndex {
    get;
    set {
      if (value == field)
        return;
      field = value;
      this.DataGridView?.OnColumnDisplayIndexChanged(this);
    }
  } = -1;

  /// <summary>
  /// The type a <see cref="DataGridViewColumnKind.Text"/> or <see cref="DataGridViewColumnKind.MaskedText"/> edit
  /// stores: the edited text is converted to it (with the cell style's <see cref="DataGridViewCellStyle.FormatProvider"/>
  /// and <see cref="DataGridViewCellStyle.NullValue"/>) and stored through <see cref="ValueSetter"/>, or into the cell
  /// of an unbound row; it is the <see cref="DataGridViewCellParsingEventArgs.DesiredType"/> of
  /// <see cref="DataGridView.CellParsing"/>. <see langword="null"/> (the default) stores the text as it is, through
  /// <see cref="TextSetter"/>. Set by hand: the grid does not inspect the row items to find it.
  /// </summary>
  public Type? ValueType { get; set; }

  /// <summary>Writes a committed <see cref="DataGridViewColumnKind.Text"/> edit back to the row
  /// item; <see langword="null"/> (the default) makes the cell display-only, like an unset
  /// <see cref="CheckedSetter"/>.</summary>
  public Action<object?, string>? TextSetter { get; set; }

  /// <summary>Maps a row item to the choices a <see cref="DataGridViewColumnKind.ComboBox"/> cell
  /// offers while editing. Return a cached list — required (with <see cref="ValueSetter"/>) for the
  /// cell to enter edit mode.</summary>
  public Func<object?, IReadOnlyList<object?>>? ItemsSelector { get; set; }

  /// <summary>Maps a <see cref="ItemsSelector"/> choice to its display text in the popup list;
  /// <see langword="null"/> falls back to <c>ToString()</c>. It also shapes the closed cell's text
  /// for the <see cref="DataGridViewColumnKind.ListBox"/> and
  /// <see cref="DataGridViewColumnKind.CheckedListBox"/> kinds, so writing it drops the cached
  /// display text.</summary>
  public Func<object?, string>? ItemDisplaySelector {
    get => field;
    set {
      field = value;
      this.DisplayTextCache = null;
    }
  }

  /// <summary>
  /// How a <see cref="DataGridViewColumnKind.ListBox"/> cell's popup lets the user pick:
  /// <see cref="Hawkynt.NativeForms.SelectionMode.One"/> (the default) is a single pick committed
  /// through <see cref="ValueSetter"/>; <see cref="Hawkynt.NativeForms.SelectionMode.MultiSimple"/>
  /// and <see cref="Hawkynt.NativeForms.SelectionMode.MultiExtended"/> turn the cell into a
  /// set-valued one — read through <see cref="CheckedItemsSelector"/>, committed through
  /// <see cref="CheckedItemsSetter"/> — and
  /// <see cref="Hawkynt.NativeForms.SelectionMode.None"/> makes it display-only. Ignored by every
  /// other kind (a <see cref="DataGridViewColumnKind.CheckedListBox"/> cell is always set-valued).
  /// </summary>
  public SelectionMode SelectionMode { get; set; } = SelectionMode.One;

  /// <summary>
  /// Maps a row item to the items currently in the set of a
  /// <see cref="DataGridViewColumnKind.CheckedListBox"/> — or multi-select
  /// <see cref="DataGridViewColumnKind.ListBox"/> — cell. The cell's text is those items' display
  /// texts joined with <c>", "</c>, cached per row, so the selector never runs on the paint path.
  /// </summary>
  public Func<object?, IReadOnlyList<object?>>? CheckedItemsSelector {
    get => field;
    set {
      field = value;
      this.DisplayTextCache = null;
    }
  }

  /// <summary>
  /// Writes the whole picked set back to the row item when a
  /// <see cref="DataGridViewColumnKind.CheckedListBox"/> — or multi-select
  /// <see cref="DataGridViewColumnKind.ListBox"/> — cell commits. The grid hands over a freshly
  /// allocated array holding the picked items in <see cref="ItemsSelector"/> order and keeps no
  /// reference to it, so the setter may store it as-is.
  /// </summary>
  public Action<object?, IReadOnlyList<object?>>? CheckedItemsSetter { get; set; }

  /// <summary>Writes the choice picked in a <see cref="DataGridViewColumnKind.ComboBox"/> editor
  /// back to the row item (row item, chosen value).</summary>
  public Action<object?, object?>? ValueSetter { get; set; }

  /// <summary>Maps a row item to the number a <see cref="DataGridViewColumnKind.NumericUpDown"/>
  /// editor starts from.</summary>
  public Func<object?, decimal>? NumberSelector { get; set; }

  /// <summary>Writes a committed <see cref="DataGridViewColumnKind.NumericUpDown"/> edit back to
  /// the row item, already clamped into [<see cref="Minimum"/>, <see cref="Maximum"/>].</summary>
  public Action<object?, decimal>? NumberSetter { get; set; }

  /// <summary>The lowest value the <see cref="DataGridViewColumnKind.NumericUpDown"/> editor accepts.</summary>
  public decimal Minimum { get; set; }

  /// <summary>The highest value the <see cref="DataGridViewColumnKind.NumericUpDown"/> editor accepts.</summary>
  public decimal Maximum { get; set; } = 100m;

  /// <summary>The step of the <see cref="DataGridViewColumnKind.NumericUpDown"/> editor's spinner
  /// buttons and Up/Down keys.</summary>
  public decimal Increment { get; set; } = 1m;

  /// <summary>The number of decimal digits the <see cref="DataGridViewColumnKind.NumericUpDown"/>
  /// editor displays (0–28).</summary>
  public int DecimalPlaces { get; set; }

  /// <summary>Maps a row item to the date a <see cref="DataGridViewColumnKind.DateTime"/> editor's
  /// popup calendar starts on.</summary>
  public Func<object?, DateTime>? DateSelector { get; set; }

  /// <summary>Writes the day picked in a <see cref="DataGridViewColumnKind.DateTime"/> editor back
  /// to the row item; the time of day of the <see cref="DateSelector"/> value is preserved.</summary>
  public Action<object?, DateTime>? DateSetter { get; set; }

  /// <summary>Maps a row item to the time of day a <see cref="DataGridViewColumnKind.TimePicker"/>
  /// editor starts from.</summary>
  public Func<object?, TimeSpan>? TimeSelector { get; set; }

  /// <summary>Writes a committed <see cref="DataGridViewColumnKind.TimePicker"/> edit back to the
  /// row item, already clamped into [<see cref="MinTime"/>, <see cref="MaxTime"/>].</summary>
  public Action<object?, TimeSpan>? TimeSetter { get; set; }

  /// <summary>The earliest time the <see cref="DataGridViewColumnKind.TimePicker"/> editor accepts.</summary>
  public TimeSpan MinTime { get; set; } = TimeSpan.Zero;

  /// <summary>The latest time the <see cref="DataGridViewColumnKind.TimePicker"/> editor accepts.</summary>
  public TimeSpan MaxTime { get; set; } = new(23, 59, 59);

  /// <summary>Whether the <see cref="DataGridViewColumnKind.TimePicker"/> editor carries a seconds
  /// part.</summary>
  public bool ShowSeconds { get; set; } = true;

  /// <summary>Whether the <see cref="DataGridViewColumnKind.TimePicker"/> editor runs a 24-hour
  /// clock rather than a 12-hour one with an AM/PM part.</summary>
  public bool Use24HourClock { get; set; } = true;

  /// <summary>The input mask a <see cref="DataGridViewColumnKind.MaskedText"/> editor forces —
  /// the <see cref="MaskedTextBox.Mask"/> language; empty hosts a plain masked box.</summary>
  public string Mask {
    get => field;
    set => field = value ?? string.Empty;
  } = string.Empty;

  /// <summary>The image an <see cref="DataGridViewColumnKind.Image"/> cell shows while its value is no image;
  /// <see langword="null"/> (the default) shows nothing.</summary>
  public IImage? Image {
    get;
    set {
      field = value;
      this.DisplayTextCache = null;
    }
  }

  /// <summary>How an <see cref="DataGridViewColumnKind.Image"/> cell lays its image out;
  /// <see cref="DataGridViewImageCellLayout.Normal"/> by default, as in WinForms.</summary>
  public DataGridViewImageCellLayout ImageLayout { get; set; } = DataGridViewImageCellLayout.Normal;

  /// <summary>What the image of an <see cref="DataGridViewColumnKind.Image"/> cell shows, in words: the name and the
  /// description assistive technology reads for the cell; empty (the default) for none.</summary>
  public string Description {
    get;
    set => field = value ?? string.Empty;
  } = string.Empty;

  /// <summary>The most characters a <see cref="DataGridViewColumnKind.Text"/> cell's editor takes; <c>32767</c> by
  /// default, as in WinForms; <c>0</c> for no limit. Values a selector or code stores are not cut.</summary>
  public int MaxInputLength {
    get => field;
    set => field = Math.Max(0, value);
  } = 32767;

  /// <summary>Maps a row item to the swatch color of a <see cref="DataGridViewColumnKind.Color"/>
  /// cell; required (with <see cref="ColorSetter"/>) for the cell to edit.</summary>
  public Func<object?, Color>? ColorSelector { get; set; }

  /// <summary>Writes the color picked in the native color dialog back to the row item when a
  /// <see cref="DataGridViewColumnKind.Color"/> cell edits.</summary>
  public Action<object?, Color>? ColorSetter { get; set; }
}
