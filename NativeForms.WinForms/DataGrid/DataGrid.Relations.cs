using System.Collections;
using System.ComponentModel;
using System.Data;
using System.Diagnostics.CodeAnalysis;
using System.Drawing;
using Hawkynt.NativeForms.Drawing;
#if !NETFRAMEWORK // named for every file there
using Graphics = Hawkynt.NativeForms.WinForms.Drawing.Graphics;
#endif
using SystemColors = Hawkynt.NativeForms.WinForms.Drawing.SystemColors;

namespace Hawkynt.NativeForms.WinForms;

// Related rows (#1136): the links below an expanded row, the way to the rows they lead to and back, and the parent rows
// under the caption. Behaviour as DataGrid, DataGridRelationshipRow, DataGridParentRows and DataGridState of
// dotnet/winforms v3.0.0 (see Drawing/THIRD-PARTY-NOTICE.winforms.txt).
public partial class DataGrid {
  /// <summary>The space between the border of a row's links and their texts.</summary>
  private const int LinkMargin = 2;

  /// <summary>What a grid knows of related rows; there is none before a table with relations is shown.</summary>
  private Relations? _relations;
  private bool _navigating;
  private bool _pressTaken;

  /// <summary>The links of the table shown and the rows navigated through to it.</summary>
  private sealed class Relations {
    /// <summary>The relations of the table shown, by the names of its list fields.</summary>
    public string[] Names = [];

    /// <summary>The rows that show their links.</summary>
    public HashSet<object> Expanded = new(ReferenceEqualityComparer.Instance);

    /// <summary>The rows navigated from, the first one first.</summary>
    public readonly List<ParentRow> Parents = [];

    /// <summary>The width the links take, -1 until it is measured.</summary>
    public int Width = -1;

    /// <summary>The first field the parent rows show, when they do not fit.</summary>
    public int FirstField;

    /// <summary>The link the keyboard is on, with its row; -1 for none.</summary>
    public (int Row, int Link) Focused = (-1, -1);

    /// <summary>The link the pointer is on, with its row; -1 for none.</summary>
    public (int Row, int Link) Hovered = (-1, -1);
  }

  /// <summary>A table the grid went away from, and the place it was at.</summary>
  private sealed class ParentRow(string member, CurrencyManager manager, DataGridColumnStyle[] columns) {
    public string Member => member;
    public CurrencyManager Manager => manager;
    public DataGridColumnStyle[] Columns => columns;
    public required object Item;
    public required HashSet<object> Expanded;
    public int TopRow;
    public int Left;
    public int Column;
    public (string Name, SortOrder Order) Sorted;

    /// <summary>The name of the table, then the header and the text of each field with their widths; made when they are painted.</summary>
    public string? Label;

    /// <summary>What a screen reader reads of the row, made when it asks.</summary>
    public AccessibleObject? Accessible;
    public (string Header, int HeaderWidth, string Text, int TextWidth)[] Fields = [];
  }

  // ---- the relations of the table shown

  private static bool IsRelation(PropertyDescriptor property) => typeof(IList).IsAssignableFrom(property.PropertyType) && !property.PropertyType.IsArray;

  /// <summary>Takes up the relations of the table shown.</summary>
  private void FindRelations() {
    List<string>? names = null;
    if (_manager is { } manager)
      foreach (PropertyDescriptor property in manager.GetItemProperties())
        if (IsRelation(property))
          (names ??= []).Add(property.Name);

    if (names is null && _relations is null)
      return;
    var relations = _relations ??= new();
    relations.Names = names is null ? [] : [.. names];
    (relations.Focused, relations.Hovered, relations.Width) = ((-1, -1), (-1, -1), -1);
    if (names is null)
      relations.Expanded.Clear();
  }

  /// <summary>The texts and sizes painted are made anew: the font, the style or a parent's row changed.</summary>
  private void RemeasureRelations() {
    if (_relations is not { } relations)
      return;
    relations.Width = -1;
    foreach (var parent in relations.Parents)
      parent.Label = null;
  }

  /// <summary>Whether the rows of the table shown have links the user may follow.</summary>
  [MemberNotNullWhen(true, nameof(_relations))]
  private bool HasLinks => _relations is { Names.Length: > 0 } && this.AllowNavigation;

  /// <summary>Forgets the way to the table shown, as another one is shown.</summary>
  private void ForgetWay() {
    if (_navigating || _relations is not { } relations)
      return;
    for (var i = relations.Parents.Count - 1; i >= 0; --i)
      this.Unfollow(relations.Parents[i]);
    relations.Parents.Clear();
    relations.Expanded.Clear();
    relations.FirstField = 0;
  }

  /// <summary>Lets go of the expanded rows that are gone.</summary>
  private void ForgetGoneRows() {
    if (_relations is not { Expanded: { Count: > 0 } expanded })
      return;
    var there = new HashSet<object>(ReferenceEqualityComparer.Instance);
    foreach (var item in this.Items)
      if (item is not null)
        there.Add(this.KeyOf(item));
    expanded.IntersectWith(there);
  }

  /// <summary>
  /// What stands for a row wherever the grid takes it from: the data row, as each view of a table has row views of its own,
  /// and the data set for the one row it is itself.
  /// </summary>
  private object KeyOf(object item) => item is DataRowView view ? view.Row : item is ICustomTypeDescriptor && this.DataMember.Length == 0 && this.DataSource is IListSource { ContainsListCollection: true } tables ? tables : item;

  // ---- expanding

  /// <summary>Whether the user can navigate to related rows: rows with relations can be expanded to show links to them.</summary>
  public bool AllowNavigation {
    get => field;
    set {
      if (field == value)
        return;
      field = value;
      if (!value)
        _relations?.Expanded.Clear();
      this.Relayout();
      this.OnAllowNavigationChanged(EventArgs.Empty);
    }
  } = true;

  /// <summary>Shows the links of a row to its related rows, or those of all rows for -1.</summary>
  /// <exception cref="ArgumentOutOfRangeException">There is no such row.</exception>
  public void Expand(int row) => this.SetExpanded(row, true);

  /// <summary>Hides the links of a row to its related rows, or those of all rows for -1.</summary>
  /// <exception cref="ArgumentOutOfRangeException">There is no such row.</exception>
  public void Collapse(int row) => this.SetExpanded(row, false);

  /// <summary>Whether a row shows the links to its related rows.</summary>
  /// <exception cref="ArgumentOutOfRangeException">There is no such row.</exception>
  public bool IsExpanded(int rowNumber) {
    this.CheckRow(rowNumber, 0);
    return rowNumber < this.Items.Count && this.IsExpandedItem(this.Items[rowNumber]);
  }

  private void CheckRow(int row, int first) {
    if (row < first || row >= Math.Max(1, this.Items.Count))
      throw new ArgumentOutOfRangeException(nameof(row), row, "The grid has no such row.");
  }

  private bool IsExpandedItem(object? item) => item is not null && _relations is { Expanded: { Count: > 0 } expanded } && expanded.Contains(this.KeyOf(item));

  private void SetExpanded(int row, bool expand) {
    this.CheckRow(row, -1);
    if (!this.HasLinks || this.Items.Count == 0 || !this.EndSession(abort: false))
      return;

    var expanded = _relations.Expanded;
    if (row >= 0) {
      if (this.Items[row] is { } item)
        _ = expand ? expanded.Add(this.KeyOf(item)) : expanded.Remove(this.KeyOf(item));
    } else if (expand) {
      foreach (var item in this.Items)
        if (item is not null)
          expanded.Add(this.KeyOf(item));
    } else
      expanded.Clear();
    this.Relayout();
    this.TellExpanded(row);
    if (this.ContainsFocus && _relations.Focused.Row < 0)
      this.StartSession(null);
  }

  /// <summary>Lays the rows out anew after rows or parent rows came or went.</summary>
  private void Relayout() {
    if (_initializing == 0)
      this.ApplyStyle();
    this.OnRowLayoutChanged();
  }

  // ---- the links

  private int LinkHeight => this.TextHeight + 1;

  private protected override bool HasRowStrips => this.HasLinks && _relations.Expanded.Count > 0;

  private protected override int RowStripHeight(object? item)
    => this.HasLinks && this.IsExpandedItem(item) ? _relations.Names.Length * this.LinkHeight + 2 * (LinkMargin + 1) : 0;

  /// <summary>The box the links of an expanded row are in: from the row's header on, whatever columns are scrolled to.</summary>
  private Rectangle LinkBox(Rectangle strip) {
    var relations = _relations!;
    if (relations.Width < 0 && this.Backend is { } backend) {
      relations.Width = 0;
      foreach (var name in relations.Names)
        relations.Width = Math.Max(relations.Width, backend.MeasureText(name, this.Font).Width);
    }

    return new(this.ShowRowHeaders ? base.RowHeaderWidth : 0, strip.Y, Math.Max(0, relations.Width) + 2 * (LinkMargin + 1), strip.Height);
  }

  /// <summary>Where a link lies in the box of its row.</summary>
  private Rectangle LinkBounds(Rectangle box, int link) => new(box.X + 1 + LinkMargin, box.Y + 1 + LinkMargin + link * this.LinkHeight, box.Width - 2 * (LinkMargin + 1), this.LinkHeight);

  private protected override void PaintRowStrip(IGraphics g, Rectangle strip, object? item, int modelIndex) {
    var relations = _relations!;
    var style = this.Shown;
    var box = this.LinkBox(strip);
    g.FillRectangle(this.BackgroundColor, strip with { X = box.X, Width = Math.Max(box.Width, strip.Right - box.X) });
    g.FillRectangle(style.BackColor, box);
    g.DrawRectangle(this.GridColor, new(box.X, box.Y, box.Width - 1, box.Height - 1));
    for (var link = 0; link < relations.Names.Length; ++link) {
      var bounds = this.LinkBounds(box, link);
      var color = relations.Hovered == (modelIndex, link) ? style.LinkHoverColor : style.LinkColor;
      var name = relations.Names[link];
      g.DrawText(name, this.Font, color, bounds, ContentAlignment.MiddleLeft);
      var size = g.MeasureText(name, this.Font);
      var line = bounds.Y + (bounds.Height + size.Height) / 2 - 1;
      g.DrawLine(color, bounds.X, line, bounds.X + size.Width, line);
      if (this.Focused && this.FocusedLink == link && relations.Focused.Row == modelIndex)
        GlyphRenderer.DrawFocusRing(g, this.Theme, bounds);
    }
  }

  /// <summary>Where the expander of a row lies in the row's header: at its right end.</summary>
  private Rectangle ExpanderBounds(Rectangle header) {
    var size = ExpandGlyph.SizeFor(this.Theme);
    return new(header.Right - size - this.LogicalToDevice(4), header.Y + (header.Height - size) / 2, size, size);
  }

  private protected override void PaintRowHeaderExtra(IGraphics g, Rectangle cell, object? item) {
    if (!this.HasLinks || item is null)
      return;
    var glyph = this.ExpanderBounds(cell);
    if (glyph.X > cell.X)
      ExpandGlyph.Draw(g, this.Theme, glyph.X, glyph.Y, glyph.Width, glyph.Height, this.IsExpandedItem(item));
  }

  /// <summary>The link at a point, with its row; -1 for none.</summary>
  private (int Row, int Link) LinkAt(int x, int y) {
    if (!this.HasRowStrips || this.HitTestRowStrip(y, out var item, out var top) is not (>= 0 and var row))
      return (-1, -1);
    var box = this.LinkBox(new(0, top, this.Width, this.RowStripHeight(item)));
    if (x >= box.X && x < box.Right)
      for (var link = 0; link < _relations!.Names.Length; ++link)
        if (this.LinkBounds(box, link) is var bounds && y >= bounds.Y && y < bounds.Bottom)
          return (row, link);
    return (-1, -1);
  }

  /// <summary>Takes a press on an expander, a link or the space beside the links; <see langword="false"/> for any other place.</summary>
  private bool PressRelation(MouseEventArgs e) {
    if (!this.HasLinks)
      return false;

    var kind = base.HitTest(e.X, e.Y).Type;
    if (kind is DataGridViewHitTestType.VerticalScrollBar or DataGridViewHitTestType.HorizontalScrollBar)
      return false;

    _relations.Focused = (-1, -1);
    if (this.LinkAt(e.X, e.Y) is (>= 0 and var linked, var link)) {
      this.Focus();
      this.NavigateTo(linked, _relations.Names[link]);
      return true;
    }

    // The row's header is as high as the row with its links: it selects the row and sizes it there too.
    if (kind != DataGridViewHitTestType.RowHeader && this.HitTestRowStrip(e.Y, out _, out _) is >= 0 and var beside) {
      this.Focus();
      this.SelectedRowIndex = beside;
      return true;
    }

    if (kind != DataGridViewHitTestType.RowHeader || base.HitTest(e.X, e.Y) is not { RowIndex: >= 0 and var row } hit || row >= this.Items.Count)
      return false;
    var glyph = this.ExpanderBounds(new(0, hit.RowY, base.RowHeaderWidth, this.Rows[row].Height));
    if (!Rectangle.Inflate(glyph, 2, 2).Contains(e.X, e.Y))
      return false;
    this.Focus();
    this.SetExpanded(row, !this.IsExpanded(row));
    return true;
  }

  /// <summary>Marks the link under the pointer; <see langword="true"/> while the pointer is not on the rows' own cells.</summary>
  private bool HoverRelation(int x, int y) {
    if (_relations is not { } relations)
      return false;

    var hovered = y < this.BandHeight ? (-1, -1) : this.LinkAt(x, y);
    if (hovered != relations.Hovered) {
      relations.Hovered = hovered;
      this.SetRegionCursor(hovered.Item1 >= 0 ? Cursors.Hand : null);
      this.Invalidate();
    }

    return hovered.Item1 >= 0;
  }

  /// <inheritdoc/>
  protected override void OnMouseMove(MouseEventArgs e) {
    ArgumentNullException.ThrowIfNull(e);
    if (!this.HoverRelation(e.X, e.Y))
      base.OnMouseMove(e);
  }

  /// <inheritdoc/>
  protected override void OnMouseLeave(EventArgs e) {
    this.HoverRelation(-1, -1);
    base.OnMouseLeave(e);
  }

  // ---- navigating

  /// <summary>
  /// Shows the rows <paramref name="relationName"/> relates to a row, with that row as a parent row above them. Does nothing
  /// while <see cref="AllowNavigation"/> is off or the row's edit is refused; for a relation the table does not have it goes back.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">There is no such row.</exception>
  public void NavigateTo(int rowNumber, string relationName) {
    if (!this.AllowNavigation)
      return;
    if (rowNumber < 0 || rowNumber >= this.Items.Count)
      throw new ArgumentOutOfRangeException(nameof(rowNumber), rowNumber, "The grid has no such row.");
    if (_manager is not { } manager || !this.StoreEdit())
      return;

    var name = Array.Find(_relations?.Names ?? [], known => string.Equals(known, relationName, StringComparison.OrdinalIgnoreCase));
    if (name is null) {
      this.NavigateBack();
      return;
    }

    try {
      manager.EndCurrentEdit();
    } catch (Exception) {
      // Whatever the row or a handler of its table refuses, the row stays.
      return;
    }

    if (rowNumber >= manager.Count || manager.List[rowNumber] is not { } item)
      return;

    var relations = _relations!;
    var parent = new ParentRow(this.DataMember, manager, _columns) {
      Item = this.KeyOf(item),
      Expanded = relations.Expanded,
      TopRow = this.TopRow,
      Left = this.HorizontalOffset,
      Column = this.CurrentColumnIndex,
      Sorted = this.SortedColumn is { } sorted ? (sorted.Name, this.SortOrder) : default,
    };
    if (manager.Position != rowNumber)
      manager.Position = rowNumber;
    relations.Parents.Add(parent);
    relations.Expanded = new(ReferenceEqualityComparer.Instance);
    relations.FirstField = 0;
    manager.ListChanged += this.ParentTableChanged;
    manager.PositionChanged += this.ParentRowMoved;

    this.Show(this.DataMember.Length == 0 ? name : this.DataMember + "." + name);
    this.HorizontalOffset = 0;
    this.OnNavigate(new(true));
  }

  /// <summary>Goes back to the row the grid navigated from. Does nothing without one, or while the row's edit is refused.</summary>
  public void NavigateBack() {
    if (_relations is not { Parents: { Count: > 0 } parents } || !this.StoreEdit())
      return;

    try {
      _manager?.EndCurrentEdit();
    } catch (Exception) {
      // The row stays as it was: the grid leaves its table.
      _manager?.CancelCurrentEdit();
    }

    this.Return(parents.Count - 1);
    this.OnNavigate(new(false));
  }

  /// <summary>Shows the table of a parent row again, at the place the grid left it.</summary>
  private void Return(int index) {
    var relations = _relations!;
    var parent = relations.Parents[index];
    for (var i = relations.Parents.Count - 1; i >= index; --i)
      this.Unfollow(relations.Parents[i]);
    relations.Parents.RemoveRange(index, relations.Parents.Count - index);
    relations.Expanded = parent.Expanded;
    if (!this.AllowNavigation)
      relations.Expanded.Clear();
    relations.FirstField = 0;

    this.Show(parent.Member);
    this.ForgetGoneRows();
    // The columns the grid makes for a table are new ones: they take the widths and the order the user gave the old ones.
    foreach (var column in _columns)
      if (Array.Find(parent.Columns, old => old.MappingName == column.MappingName) is { } old && !ReferenceEquals(old, column) && old.Column.Width != column.Column.Width)
        column.Width = old.Column.Width;
    if (parent.Sorted.Order != SortOrder.None && Array.Find(_columns, column => column.Column.Name == parent.Sorted.Name) is { } sorted)
      this.Sort(sorted.Column, parent.Sorted.Order);
    this.OnRowLayoutChanged();
    this.TopRow = parent.TopRow;
    this.HorizontalOffset = parent.Left;
    if (_columns.Length > 0)
      this.CurrentColumnIndex = Math.Clamp(parent.Column, 0, _columns.Length - 1);
  }

  /// <summary>Shows another table of the data source without forgetting the way to it.</summary>
  private void Show(string member) {
    // The rows go before the list does: that moves neither the list left nor the way to the new one.
    var (navigating, moving) = (_navigating, _moving);
    _navigating = _moving = true;
    try {
      this.DataMember = member;
    } finally {
      (_navigating, _moving) = (navigating, moving);
    }

    this.TakePosition();

    if (this.ContainsFocus)
      this.StartSession(null);
  }

  /// <summary>Stores what is being edited; <see langword="false"/> when the value is refused.</summary>
  private bool StoreEdit() => this.EndSession(abort: false) && (!this.IsEditing || this.EndEdit());

  private void Unfollow(ParentRow parent) {
    parent.Manager.ListChanged -= this.ParentTableChanged;
    parent.Manager.PositionChanged -= this.ParentRowMoved;
  }

  private void ParentRowMoved(object? sender, EventArgs e) => this.RefreshParents();

  /// <summary>A parent table changed: its row shows its fields anew, and when the row is gone the grid shows the table again.</summary>
  private void ParentTableChanged(object? sender, ListChangedEventArgs e) {
    if (_relations is not { Parents: var parents })
      return;
    var index = parents.FindIndex(parent => ReferenceEquals(parent.Manager, sender));
    if (index >= 0 && e.ListChangedType is ListChangedType.ItemDeleted or ListChangedType.Reset && !this.HasRow(parents[index])) {
      this.EndSession(abort: true);
      this.CancelEdit();
      this.Return(index);
      return;
    }

    this.RefreshParents();
  }

  private bool HasRow(ParentRow parent) {
    if (ReferenceEquals(parent.Item, this.DataSource))
      return true;
    foreach (var item in parent.Manager.List)
      if (item is not null && ReferenceEquals(this.KeyOf(item), parent.Item))
        return true;
    return false;
  }

  private void RefreshParents() {
    this.RemeasureRelations();
    this.Invalidate();
  }

  // ---- parent rows

  /// <summary>Whether the rows navigated from show above the column headers.</summary>
  public bool ParentRowsVisible {
    get => field;
    set {
      if (field == value)
        return;
      field = value;
      this.Relayout();
      this.TellParentRows();
      this.OnParentRowsVisibleChanged(EventArgs.Empty);
    }
  } = true;

  /// <summary>What names the fields of a parent row: its table, its columns, both or nothing.</summary>
  public DataGridParentRowsLabelStyle ParentRowsLabelStyle {
    get => field;
    set {
      if (!Enum.IsDefined(value))
        throw new InvalidEnumArgumentException(nameof(value), (int)value, typeof(DataGridParentRowsLabelStyle));
      if (field == value)
        return;
      field = value;
      this.RefreshParents();
      this.OnParentRowsLabelStyleChanged(EventArgs.Empty);
    }
  } = DataGridParentRowsLabelStyle.Both;

  /// <summary>The background of the parent rows; the theme's control background until it is set.</summary>
  public Color ParentRowsBackColor {
    get => field.IsEmpty ? SystemColors.Control : field;
    set {
      field = value;
      this.Invalidate();
    }
  }

  /// <summary>The text colour of the parent rows; the theme's window text until it is set.</summary>
  public Color ParentRowsForeColor {
    get => field.IsEmpty ? SystemColors.WindowText : field;
    set {
      field = value;
      this.Invalidate();
    }
  }

  private int ParentRowHeight => this.TextHeight + this.LogicalToDevice(4);

  /// <summary>The height of the parent rows, 0 while there are none or they are hidden.</summary>
  private int ParentRowsHeight => this.ParentRowsVisible && _relations is { Parents.Count: > 0 and var count } ? count * this.ParentRowHeight + 1 : 0;

  /// <summary>The height of the caption with the parent rows, which lie over the top of the column headers.</summary>
  private int BandHeight => this.CaptionHeight + this.ParentRowsHeight;

  /// <summary>The row navigated from as its table has it now.</summary>
  private static object? ItemOf(ParentRow parent) => parent.Manager.Position is >= 0 and var row && row < parent.Manager.Count ? parent.Manager.List[row] : null;

  /// <summary>Makes the texts of a parent row and measures them.</summary>
  private void Label(IGraphics g, ParentRow parent) {
    var labels = this.ParentRowsLabelStyle;
    parent.Label = (labels & DataGridParentRowsLabelStyle.TableName) != 0 && ListBindingHelper.GetListName(parent.Manager.List, null) is { Length: > 0 } name ? name + ": " : string.Empty;
    var columns = parent.Columns;
    if (parent.Fields.Length != columns.Length)
      parent.Fields = new (string, int, string, int)[columns.Length];
    var item = ItemOf(parent);
    for (var i = 0; i < columns.Length; ++i) {
      var header = (labels & DataGridParentRowsLabelStyle.ColumnName) != 0 ? columns[i].HeaderText + ": " : string.Empty;
      var text = columns[i].TextOf(item);
      parent.Fields[i] = (header, header.Length == 0 ? 0 : g.MeasureText(header, this.Font).Width, text, columns[i].WidthOf(this.CompatGraphics(g), item, text, g, this.Font));
    }
  }

  /// <summary>Where the arrow that moves the fields of the parent rows lies: the left or the right one, at the end of the first parent row.</summary>
  private Rectangle ArrowBounds(bool right) {
    var size = this.ParentRowHeight;
    return new(this.Width - (right ? 1 : 2) * size, this.CaptionHeight, size, size);
  }

  /// <summary>The width the table names take before the fields, so that the fields of all parent rows start alike.</summary>
  private int LabelsWidth(IGraphics g, List<ParentRow> parents, Font bold) {
    var width = 0;
    foreach (var parent in parents) {
      if (parent.Label is null)
        this.Label(g, parent);
      if (parent.Label!.Length > 0)
        width = Math.Max(width, g.MeasureText(parent.Label, bold).Width);
    }

    return width;
  }

  private static int FieldWidth((string Header, int HeaderWidth, string Text, int TextWidth) field) => field.HeaderWidth + field.TextWidth + 2 * CaptionMargin + 1;

  /// <summary>Whether the parent rows have fields that do not fit, on either side; found out when they are painted.</summary>
  private bool _fieldsLeft;
  private bool _fieldsRight;

  private void PaintParentRows(IGraphics g) {
    if (this.ParentRowsHeight is not (> 0 and var height))
      return;

    var parents = _relations!.Parents;
    var first = _relations.FirstField;
    var (back, fore, line) = (this.ParentRowsBackColor, this.ParentRowsForeColor, this.GridColor);
    var area = new Rectangle(0, this.CaptionHeight, this.Width, height);
    var rowHeight = this.ParentRowHeight;
    var bold = this.CaptionFont;
    g.FillRectangle(back, area);

    var start = this.LabelsWidth(g, parents, bold) + CaptionMargin;
    var widest = 0;
    foreach (var parent in parents) {
      var width = 0;
      for (var i = first; i < parent.Fields.Length; ++i)
        width += FieldWidth(parent.Fields[i]);
      widest = Math.Max(widest, width);
    }

    _fieldsLeft = first > 0;
    _fieldsRight = start + widest > this.Width - (_fieldsLeft ? 2 * rowHeight : 0);
    var end = _fieldsLeft || _fieldsRight ? this.ArrowBounds(right: false).X : this.Width;
    g.PushClip(area with { Width = Math.Max(0, end) });
    for (var index = 0; index < parents.Count; ++index) {
      var parent = parents[index];
      var row = new Rectangle(CaptionMargin, area.Y + index * rowHeight, start, rowHeight);
      g.DrawText(parent.Label!, bold, fore, row, ContentAlignment.MiddleLeft);
      var x = start;
      for (var i = first; i < parent.Fields.Length && x < end; ++i) {
        var field = parent.Fields[i];
        x += CaptionMargin;
        g.DrawText(field.Header, this.Font, fore, new(x, row.Y, field.HeaderWidth, rowHeight), ContentAlignment.MiddleLeft);
        x += field.HeaderWidth;
        var bounds = new Rectangle(x, row.Y + 1, field.TextWidth, rowHeight - 2);
        if (!parent.Columns[i].PaintParent(this.CompatGraphics(g), bounds, parent.Manager, BrushOf(ref _back, back), BrushOf(ref _fore, fore), this.RightToLeft == RightToLeft.Yes))
          g.DrawText(field.Text, this.Font, fore, bounds, ContentAlignment.MiddleLeft);
        x += field.TextWidth + CaptionMargin;
        g.DrawLine(line, x, row.Y, x, row.Bottom - 1);
        ++x;
      }

      g.DrawLine(line, 0, row.Bottom - 1, end - 1, row.Bottom - 1);
    }

    g.PopClip();
    g.DrawLine(line, 0, area.Bottom - 1, area.Right - 1, area.Bottom - 1);
    if (_fieldsLeft)
      DrawArrow(g, fore, this.ArrowBounds(right: false), left: true);
    if (_fieldsRight)
      DrawArrow(g, fore, this.ArrowBounds(right: true), left: false);
  }

  /// <summary>Draws a triangle that points to the left or to the right.</summary>
  private static void DrawArrow(IGraphics g, Color color, Rectangle bounds, bool left) {
    var size = Math.Max(3, Math.Min(bounds.Width, bounds.Height) / 4);
    var (x, y) = (bounds.X + (bounds.Width - size) / 2, bounds.Y + bounds.Height / 2);
    for (var i = 0; i < size; ++i) {
      var half = left ? i : size - 1 - i;
      g.FillRectangle(color, new Rectangle(x + i, y - half, 1, 2 * half + 1));
    }
  }

  // ---- the caption's buttons

  /// <summary>Whether the caption has its button back to the parent row.</summary>
  private bool HasBackButton => this.CaptionHeight > 0 && this.AllowNavigation && _relations is { Parents.Count: > 0 };

  /// <summary>Whether the caption has its button that hides and shows the parent rows.</summary>
  private bool HasDetailsButton => this.CaptionHeight > 0 && _relations is { Parents.Count: > 0 };

  /// <summary>Where a button of the caption lies: the one for the parent rows at the right end, the back button before it.</summary>
  private Rectangle CaptionButton(bool back) {
    var size = Math.Max(1, this.CaptionHeight - this.LogicalToDevice(4));
    return new(this.Width - (back ? 2 : 1) * (size + this.LogicalToDevice(4)), (this.CaptionHeight - size) / 2, size, size);
  }

  private void PaintCaptionButtons(IGraphics g) {
    var color = this.CaptionForeColor;
    if (this.HasBackButton) {
      var bounds = this.CaptionButton(back: true);
      DrawArrow(g, color, bounds with { Width = bounds.Width * 3 / 4 }, left: true);
      g.FillRectangle(color, new Rectangle(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2, bounds.Width / 3, 1));
    }

    if (this.HasDetailsButton) {
      // A list with an arrow: up while the parent rows show, down while they are hidden.
      var bounds = this.CaptionButton(back: false);
      g.DrawRectangle(color, new(bounds.X, bounds.Y, bounds.Width - 1, bounds.Height - 1));
      GlyphRenderer.DrawSortArrow(g, color, bounds, ascending: this.ParentRowsVisible);
    }
  }

  /// <summary>A press on the caption or the parent rows: their buttons.</summary>
  private void PressBand(MouseEventArgs e) {
    if (e.Button != MouseButtons.Left)
      return;

    this.Focus();
    if (this.HasBackButton && this.CaptionButton(back: true).Contains(e.X, e.Y))
      this.OnBackButtonClicked(this, EventArgs.Empty);
    else if (this.HasDetailsButton && this.CaptionButton(back: false).Contains(e.X, e.Y))
      this.OnShowParentDetailsButtonClicked(this, EventArgs.Empty);
    else if (_relations is { } relations && this.ParentRowsHeight > 0) {
      if (_fieldsLeft && this.ArrowBounds(right: false).Contains(e.X, e.Y))
        --relations.FirstField;
      else if (_fieldsRight && this.ArrowBounds(right: true).Contains(e.X, e.Y))
        ++relations.FirstField;
      else
        return;
      this.Invalidate();
    }
  }

  // ---- keys

  /// <summary>The link the keyboard is on in the current row, -1 for none.</summary>
  private int FocusedLink => this.HasLinks && _relations.Focused.Row == this.SelectedRowIndex && _relations.Focused.Link < _relations.Names.Length ? _relations.Focused.Link : -1;

  private void FocusLink(int row, int link) {
    if (_relations is not { } relations || relations.Focused == (row, link))
      return;
    relations.Focused = (row, link);
    this.TellFocusedLink();
    this.Invalidate();
  }

  /// <inheritdoc/>
  protected override bool IsInputKey(Keys keyData)
    => base.IsInputKey(keyData) || !this.IsEditing && keyData is Keys.Tab or (Keys.Tab | Keys.Shift) && this.LinkByTab(keyData != Keys.Tab, move: false);

  /// <summary>
  /// Whether the Tab key goes to a link: from the last column of a row through its links, back from the first column
  /// through those of the row above. <paramref name="move"/> goes there.
  /// </summary>
  private bool LinkByTab(bool back, bool move) {
    if (!this.HasLinks || this.StandardTab || this.SelectedRowIndex is not (>= 0 and var row) || row >= this.Items.Count)
      return false;

    var (link, count) = (this.FocusedLink, _relations.Names.Length);
    if (link >= 0) {
      link += back ? -1 : 1;
      if (link >= 0 && link < count) {
        if (move)
          this.FocusLink(row, link);
        return true;
      }

      // Past the first link lies the row's last column, past the last one the next row.
      if (move) {
        this.FocusLink(-1, -1);
        if (back)
          this.StartSession(null);
      }

      return back;
    }

    if (back) {
      if (this.CurrentColumnIndex > 0 || this.DisplayIndexOf(row) is not (> 0 and var display))
        return false;
      if (!move)
        return true;
      if (!this.StoreEdit())
        return true;
      row = this.ToModelIndex(display - 1);
      link = count - 1;
    } else {
      if (this.CurrentColumnIndex < _columns.Length - 1)
        return false;
      if (!move)
        return true;
      if (!this.StoreEdit())
        return true;
      link = 0;
    }

    _relations.Focused = (row, link);
    if (!this.IsExpanded(row))
      this.SetExpanded(row, true);
    if (back) {
      this.CurrentColumnIndex = Math.Max(0, _columns.Length - 1);
      this.SelectedRowIndex = row;
      this.EndSession(abort: false);
    }

    this.TellFocusedLink();
    this.Invalidate();
    return true;
  }

  /// <summary>Whether a key pressed in a column's editor is one of navigation.</summary>
  private static bool IsNavigationKey(KeyEventArgs e)
    => e.KeyCode is Keys.F5 || e.Alt && e.KeyCode is Keys.Left || e.Control && e.KeyCode is Keys.Add or Keys.Oemplus or Keys.Subtract or Keys.OemMinus;

  /// <summary>Handles the keys that expand rows, follow links and go back; <see langword="false"/> for any other.</summary>
  private bool ProcessRelationKey(KeyEventArgs e) {
    if (_relations is not { } relations)
      return false;

    var parents = relations.Parents.Count > 0;
    var row = this.SelectedRowIndex;
    switch (e.KeyCode) {
      case Keys.Left when e.Alt && parents && this.AllowNavigation:
        this.NavigateBack();
        return true;
      case Keys.PageUp or Keys.PageDown when e.Control && !e.Alt && parents:
        this.ParentRowsVisible = e.KeyCode == Keys.PageDown;
        return true;
      case Keys.Add or Keys.Oemplus when e.Control && this.HasLinks:
      case Keys.Down when e.Alt && this.HasLinks:
        this.SetExpanded(-1, true);
        return true;
      case Keys.Subtract or Keys.OemMinus when e.Control && this.HasLinks:
      case Keys.Up when e.Alt && this.HasLinks:
        this.SetExpanded(-1, false);
        return true;
      case Keys.F5 when this.HasLinks && row >= 0 && row < this.Items.Count:
        this.FocusLink(-1, -1);
        this.SetExpanded(row, !this.IsExpanded(row));
        return true;
      case Keys.Enter when this.FocusedLink is >= 0 and var link:
        this.FocusLink(-1, -1);
        this.NavigateTo(row, relations.Names[link]);
        return true;
      case Keys.Tab when !e.Control && !e.Alt:
        return this.LinkByTab(e.Shift, move: true);
      case Keys.ShiftKey or Keys.ControlKey or Keys.Menu:
        return false;
      default:
        this.FocusLink(-1, -1);
        return false;
    }
  }

  // ---- events

  /// <summary>Raised after <see cref="AllowNavigation"/> changed.</summary>
  public event EventHandler? AllowNavigationChanged;

  /// <summary>Raised after <see cref="ParentRowsVisible"/> changed.</summary>
  public event EventHandler? ParentRowsVisibleChanged;

  /// <summary>Raised after <see cref="ParentRowsLabelStyle"/> changed.</summary>
  public event EventHandler? ParentRowsLabelStyleChanged;

  /// <summary>Raised after the grid went to related rows or back.</summary>
  public event NavigateEventHandler? Navigate;

  /// <summary>Raised after a click on the caption's back button took the grid back.</summary>
  public event EventHandler? BackButtonClick;

  /// <summary>Raised after a click on the caption's button hid or showed the parent rows.</summary>
  public event EventHandler? ShowParentDetailsButtonClick;

  /// <summary>Raises <see cref="AllowNavigationChanged"/>.</summary>
  protected virtual void OnAllowNavigationChanged(EventArgs e) => this.AllowNavigationChanged?.Invoke(this, e);

  /// <summary>Raises <see cref="ParentRowsVisibleChanged"/>.</summary>
  protected virtual void OnParentRowsVisibleChanged(EventArgs e) => this.ParentRowsVisibleChanged?.Invoke(this, e);

  /// <summary>Raises <see cref="ParentRowsLabelStyleChanged"/>.</summary>
  protected virtual void OnParentRowsLabelStyleChanged(EventArgs e) => this.ParentRowsLabelStyleChanged?.Invoke(this, e);

  /// <summary>Raises <see cref="Navigate"/>.</summary>
  protected void OnNavigate(NavigateEventArgs e) => this.Navigate?.Invoke(this, e);

  /// <summary>Goes back to the parent row and raises <see cref="BackButtonClick"/>.</summary>
  protected void OnBackButtonClicked(object? sender, EventArgs e) {
    this.NavigateBack();
    this.BackButtonClick?.Invoke(sender, e);
  }

  /// <summary>Hides or shows the parent rows and raises <see cref="ShowParentDetailsButtonClick"/>.</summary>
  protected void OnShowParentDetailsButtonClicked(object? sender, EventArgs e) {
    this.ParentRowsVisible = !this.ParentRowsVisible;
    this.ShowParentDetailsButtonClick?.Invoke(sender, e);
  }
}
