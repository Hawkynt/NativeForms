using System.ComponentModel;
using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using SystemColors = Hawkynt.NativeForms.WinForms.Drawing.SystemColors;

namespace Hawkynt.NativeForms.WinForms;

/// <summary>
/// How a <see cref="DataGrid"/> shows one table, as <c>System.Windows.Forms.DataGridTableStyle</c> (#1135): the style whose
/// <see cref="MappingName"/> is the name of the table shown applies, with its columns, colours and sizes in place of the
/// grid's own. Without columns it gets one for each field of the table.
/// </summary>
public class DataGridTableStyle : Component {
  /// <summary>The style of tables no style names.</summary>
  public static readonly DataGridTableStyle DefaultTableStyle = new(true);

  /// <summary>The width WinForms gives the row headers.</summary>
  private const int DefaultRowHeaderWidth = 35;

  private readonly bool _isDefault;

  /// <summary>A style for a table still to be named.</summary>
  public DataGridTableStyle() : this(false) { }

  /// <summary>A style, the default one of a grid or not.</summary>
  public DataGridTableStyle(bool isDefaultTableStyle) {
    _isDefault = isDefaultTableStyle;
    this.GridColumnStyles = new(this);
  }

  /// <summary>A style for the list of <paramref name="listManager"/>.</summary>
  public DataGridTableStyle(CurrencyManager listManager) : this() {
    ArgumentNullException.ThrowIfNull(listManager);
    this.MappingName = ListBindingHelper.GetListName(listManager.List, null);
  }

  /// <summary>The grid the style belongs to, or <see langword="null"/>.</summary>
  public virtual DataGrid? DataGrid {
    get => field;
    set {
      field = value;
      this.Changed();
    }
  }

  /// <summary>The columns shown, in their order.</summary>
  public virtual GridColumnStylesCollection GridColumnStyles { get; }

  /// <summary>The name of the table the style is for: a <c>DataTable</c>'s name, or the type name of any other list.</summary>
  public string MappingName {
    get => field;
    set {
      value ??= string.Empty;
      if (field == value)
        return;
      if (_isDefault)
        throw new ArgumentException("The default table style has no table of its own.", nameof(value));
      field = value;
      this.MappingNameChanged?.Invoke(this, EventArgs.Empty);
      this.DataGrid?.StylesChanged();
    }
  } = string.Empty;

  /// <summary>Raised after <see cref="MappingName"/> changed.</summary>
  public event EventHandler? MappingNameChanged;

  /// <summary>Whether the grid shows its table with this style.</summary>
  internal bool IsShown => ReferenceEquals(this.DataGrid?.Shown, this);

  /// <summary>The width of the columns that set none.</summary>
  internal int EffectiveColumnWidth => this.PreferredColumnWidth > 0 ? this.PreferredColumnWidth : NativeForms.WinForms.DataGrid.DefaultPreferredColumnWidth;

  /// <summary>The columns changed: a grid showing the style shows them anew.</summary>
  internal void Changed() {
    if (this.IsShown)
      this.DataGrid!.StylesChanged();
  }

  /// <summary>A colour, size or switch changed.</summary>
  private void Restyle(EventHandler? changed) {
    changed?.Invoke(this, EventArgs.Empty);
    if (this.IsShown)
      this.DataGrid!.ApplyStyle();
  }

  /// <summary>The font of the headers; the grid's until it is set.</summary>
  public Font HeaderFont {
    get => this.HeaderFontSet ?? this.DataGrid?.Font ?? Control.DefaultFont;
    set {
      if (this.HeaderFontSet == value)
        return;
      this.HeaderFontSet = value;
      this.Restyle(this.HeaderFontChanged);
    }
  }

  internal Font? HeaderFontSet { get; private set; }

  /// <summary>Raised after <see cref="HeaderFont"/> changed.</summary>
  public event EventHandler? HeaderFontChanged;

  /// <summary>Takes <see cref="HeaderFont"/> back to the grid's font.</summary>
  public void ResetHeaderFont() {
    this.HeaderFontSet = null;
    this.Restyle(this.HeaderFontChanged);
  }

  /// <summary>The background of every second row; <see cref="BackColor"/> until it is set.</summary>
  public Color AlternatingBackColor {
    get => this.AlternatingBackColorSet.IsEmpty ? this.BackColor : this.AlternatingBackColorSet;
    set {
      if (this.AlternatingBackColorSet == value)
        return;
      this.AlternatingBackColorSet = value;
      this.Restyle(this.AlternatingBackColorChanged);
    }
  }

  internal Color AlternatingBackColorSet { get; private set; }

  /// <summary>Takes <see cref="AlternatingBackColor"/> back to its default.</summary>
  public void ResetAlternatingBackColor() => this.AlternatingBackColor = Color.Empty;

  /// <summary>Raised after <see cref="AlternatingBackColor"/> changed.</summary>
  public event EventHandler? AlternatingBackColorChanged;

  /// <summary>The background of the rows.</summary>
  public Color BackColor {
    get => this.BackColorSet.IsEmpty ? SystemColors.Window : this.BackColorSet;
    set {
      if (this.BackColorSet == value)
        return;
      this.BackColorSet = value;
      this.Restyle(this.BackColorChanged);
    }
  }

  internal Color BackColorSet { get; private set; }

  /// <summary>Takes <see cref="BackColor"/> back to its default.</summary>
  public void ResetBackColor() => this.BackColor = Color.Empty;

  /// <summary>Raised after <see cref="BackColor"/> changed.</summary>
  public event EventHandler? BackColorChanged;

  /// <summary>The text colour of the rows.</summary>
  public Color ForeColor {
    get => this.ForeColorSet.IsEmpty ? SystemColors.WindowText : this.ForeColorSet;
    set {
      if (this.ForeColorSet == value)
        return;
      this.ForeColorSet = value;
      this.Restyle(this.ForeColorChanged);
    }
  }

  internal Color ForeColorSet { get; private set; }

  /// <summary>Takes <see cref="ForeColor"/> back to its default.</summary>
  public void ResetForeColor() => this.ForeColor = Color.Empty;

  /// <summary>Raised after <see cref="ForeColor"/> changed.</summary>
  public event EventHandler? ForeColorChanged;

  /// <summary>The colour of the lines between the cells.</summary>
  public Color GridLineColor {
    get => this.GridLineColorSet.IsEmpty ? SystemColors.Control : this.GridLineColorSet;
    set {
      if (this.GridLineColorSet == value)
        return;
      this.GridLineColorSet = value;
      this.Restyle(this.GridLineColorChanged);
    }
  }

  internal Color GridLineColorSet { get; private set; }

  /// <summary>Takes <see cref="GridLineColor"/> back to its default.</summary>
  public void ResetGridLineColor() => this.GridLineColor = Color.Empty;

  /// <summary>Raised after <see cref="GridLineColor"/> changed.</summary>
  public event EventHandler? GridLineColorChanged;

  /// <summary>The background of the headers.</summary>
  public Color HeaderBackColor {
    get => this.HeaderBackColorSet.IsEmpty ? SystemColors.Control : this.HeaderBackColorSet;
    set {
      if (this.HeaderBackColorSet == value)
        return;
      this.HeaderBackColorSet = value;
      this.Restyle(this.HeaderBackColorChanged);
    }
  }

  internal Color HeaderBackColorSet { get; private set; }

  /// <summary>Takes <see cref="HeaderBackColor"/> back to its default.</summary>
  public void ResetHeaderBackColor() => this.HeaderBackColor = Color.Empty;

  /// <summary>Raised after <see cref="HeaderBackColor"/> changed.</summary>
  public event EventHandler? HeaderBackColorChanged;

  /// <summary>The text colour of the headers.</summary>
  public Color HeaderForeColor {
    get => this.HeaderForeColorSet.IsEmpty ? SystemColors.ControlText : this.HeaderForeColorSet;
    set {
      if (this.HeaderForeColorSet == value)
        return;
      this.HeaderForeColorSet = value;
      this.Restyle(this.HeaderForeColorChanged);
    }
  }

  internal Color HeaderForeColorSet { get; private set; }

  /// <summary>Takes <see cref="HeaderForeColor"/> back to its default.</summary>
  public void ResetHeaderForeColor() => this.HeaderForeColor = Color.Empty;

  /// <summary>Raised after <see cref="HeaderForeColor"/> changed.</summary>
  public event EventHandler? HeaderForeColorChanged;

  /// <summary>The colour of the links to related rows, which this grid does not show.</summary>
  public Color LinkColor {
    get => this.LinkColorSet.IsEmpty ? SystemColors.HotTrack : this.LinkColorSet;
    set {
      if (this.LinkColorSet == value)
        return;
      this.LinkColorSet = value;
      this.Restyle(this.LinkColorChanged);
    }
  }

  internal Color LinkColorSet { get; private set; }

  /// <summary>Takes <see cref="LinkColor"/> back to its default.</summary>
  public void ResetLinkColor() => this.LinkColor = Color.Empty;

  /// <summary>Raised after <see cref="LinkColor"/> changed.</summary>
  public event EventHandler? LinkColorChanged;

  /// <summary>The colour of a link under the pointer; this grid shows none.</summary>
  public Color LinkHoverColor {
    get => this.LinkHoverColorSet.IsEmpty ? this.LinkColor : this.LinkHoverColorSet;
    set {
      if (this.LinkHoverColorSet == value)
        return;
      this.LinkHoverColorSet = value;
      this.Restyle(this.LinkHoverColorChanged);
    }
  }

  internal Color LinkHoverColorSet { get; private set; }

  /// <summary>Takes <see cref="LinkHoverColor"/> back to its default.</summary>
  public void ResetLinkHoverColor() => this.LinkHoverColor = Color.Empty;

  /// <summary>Raised after <see cref="LinkHoverColor"/> changed.</summary>
  public event EventHandler? LinkHoverColorChanged;

  /// <summary>The background of the selected rows.</summary>
  public Color SelectionBackColor {
    get => this.SelectionBackColorSet.IsEmpty ? SystemColors.ActiveCaption : this.SelectionBackColorSet;
    set {
      if (this.SelectionBackColorSet == value)
        return;
      this.SelectionBackColorSet = value;
      this.Restyle(this.SelectionBackColorChanged);
    }
  }

  internal Color SelectionBackColorSet { get; private set; }

  /// <summary>Takes <see cref="SelectionBackColor"/> back to its default.</summary>
  public void ResetSelectionBackColor() => this.SelectionBackColor = Color.Empty;

  /// <summary>Raised after <see cref="SelectionBackColor"/> changed.</summary>
  public event EventHandler? SelectionBackColorChanged;

  /// <summary>The text colour of the selected rows.</summary>
  public Color SelectionForeColor {
    get => this.SelectionForeColorSet.IsEmpty ? SystemColors.ActiveCaptionText : this.SelectionForeColorSet;
    set {
      if (this.SelectionForeColorSet == value)
        return;
      this.SelectionForeColorSet = value;
      this.Restyle(this.SelectionForeColorChanged);
    }
  }

  internal Color SelectionForeColorSet { get; private set; }

  /// <summary>Takes <see cref="SelectionForeColor"/> back to its default.</summary>
  public void ResetSelectionForeColor() => this.SelectionForeColor = Color.Empty;

  /// <summary>Raised after <see cref="SelectionForeColor"/> changed.</summary>
  public event EventHandler? SelectionForeColorChanged;

  /// <summary>Whether a click on a column's header sorts the rows.</summary>
  public bool AllowSorting {
    get => field;
    set {
      if (field == value)
        return;
      field = value;
      this.Restyle(this.AllowSortingChanged);
    }
  } = true;

  /// <summary>Raised after <see cref="AllowSorting"/> changed.</summary>
  public event EventHandler? AllowSortingChanged;

  /// <summary>Whether the columns have headers.</summary>
  public bool ColumnHeadersVisible {
    get => field;
    set {
      if (field == value)
        return;
      field = value;
      this.Restyle(this.ColumnHeadersVisibleChanged);
    }
  } = true;

  /// <summary>Raised after <see cref="ColumnHeadersVisible"/> changed.</summary>
  public event EventHandler? ColumnHeadersVisibleChanged;

  /// <summary>Whether lines are drawn between the cells.</summary>
  public DataGridLineStyle GridLineStyle {
    get => field;
    set {
      if (field == value)
        return;
      field = value;
      this.Restyle(this.GridLineStyleChanged);
    }
  } = DataGridLineStyle.Solid;

  /// <summary>Raised after <see cref="GridLineStyle"/> changed.</summary>
  public event EventHandler? GridLineStyleChanged;

  /// <summary>The width of the columns that set none.</summary>
  public int PreferredColumnWidth {
    get => field;
    set {
      if (field == value)
        return;
      field = value;
      this.Restyle(this.PreferredColumnWidthChanged);
    }
  } = DataGrid.DefaultPreferredColumnWidth;

  /// <summary>Raised after <see cref="PreferredColumnWidth"/> changed.</summary>
  public event EventHandler? PreferredColumnWidthChanged;

  /// <summary>The height of the rows; the font's height plus 3 until it is set.</summary>
  public int PreferredRowHeight {
    get => field > 0 ? field : (this.DataGrid?.TextHeight ?? 13) + 3;
    set {
      if (field == value)
        return;
      field = value;
      this.Restyle(this.PreferredRowHeightChanged);
    }
  }

  /// <summary>Raised after <see cref="PreferredRowHeight"/> changed.</summary>
  public event EventHandler? PreferredRowHeightChanged;

  /// <summary>Whether the user cannot edit the table.</summary>
  public bool ReadOnly {
    get => field;
    set {
      if (field == value)
        return;
      field = value;
      this.Restyle(this.ReadOnlyChanged);
    }
  }

  /// <summary>Raised after <see cref="ReadOnly"/> changed.</summary>
  public event EventHandler? ReadOnlyChanged;

  /// <summary>Whether the rows have headers.</summary>
  public bool RowHeadersVisible {
    get => field;
    set {
      if (field == value)
        return;
      field = value;
      this.Restyle(this.RowHeadersVisibleChanged);
    }
  } = true;

  /// <summary>Raised after <see cref="RowHeadersVisible"/> changed.</summary>
  public event EventHandler? RowHeadersVisibleChanged;

  /// <summary>The width of the row headers.</summary>
  public int RowHeaderWidth {
    get => field;
    set {
      if (field == value)
        return;
      field = value;
      this.Restyle(this.RowHeaderWidthChanged);
    }
  } = DefaultRowHeaderWidth;

  /// <summary>Raised after <see cref="RowHeaderWidth"/> changed.</summary>
  public event EventHandler? RowHeaderWidthChanged;

  /// <summary>Starts editing a cell; <see langword="false"/> when the grid refuses.</summary>
  public bool BeginEdit(DataGridColumnStyle gridColumn, int rowNumber) => this.DataGrid?.BeginEdit(gridColumn, rowNumber) == true;

  /// <summary>Ends editing, storing the value or not; <see langword="false"/> when it is refused.</summary>
  public bool EndEdit(DataGridColumnStyle gridColumn, int rowNumber, bool shouldAbort) => this.DataGrid?.EndEdit(gridColumn, rowNumber, shouldAbort) == true;

  /// <inheritdoc/>
  protected override void Dispose(bool disposing) {
    if (disposing)
      foreach (DataGridColumnStyle column in this.GridColumnStyles)
        column.Dispose();
    base.Dispose(disposing);
  }
}
