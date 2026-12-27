using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>The editor a <see cref="PropertyGridRow"/>'s value cell uses.</summary>
public enum PropertyGridEditor {
  /// <summary>A free-text field.</summary>
  Text,

  /// <summary>A numeric text field.</summary>
  Number,

  /// <summary>An inline check box toggled between <c>"True"</c> and <c>"False"</c>.</summary>
  Boolean,

  /// <summary>A drop-down of <see cref="PropertyGridRow.Choices"/>.</summary>
  Choice,

  /// <summary>A colour swatch plus its hex value in a text field.</summary>
  Color,

  /// <summary>A three-state check box cycling <c>"True"</c> → <c>"False"</c> → <c>""</c> (null), for a
  /// <c>bool?</c>.</summary>
  TriState,

  /// <summary>A 3×3 alignment picker whose value is a <see cref="Hawkynt.NativeForms.Drawing.ContentAlignment"/> name
  /// (e.g. <c>"MiddleCenter"</c>), or the row's <see cref="PropertyGridRow.GridValues"/> when supplied
  /// (a spatial enum picker such as dock).</summary>
  Align,

  /// <summary>A hosted <see cref="DateTimePicker"/> (date only) — for a <see cref="DateOnly"/>.</summary>
  Date,

  /// <summary>A hosted <see cref="TimePicker"/> — for a <see cref="TimeOnly"/>.</summary>
  Time,

  /// <summary>A hosted <see cref="DateTimePicker"/> with a date+time format — for a <see cref="DateTime"/>.</summary>
  DateTime,

  /// <summary>A check-box flyout of the members of a <c>[Flags]</c> enum; the value is the comma-separated
  /// set of selected names.</summary>
  Flags,

  /// <summary>A secret — a connection password, an API key: the cell shows a fixed-length mask that
  /// reveals neither the value nor its length, and the text field masks what is typed.</summary>
  Password,

  /// <summary>A free-text field plus a "…" button that hands the value to
  /// <see cref="PropertyGridRow.EditValue"/> — a folder or file picker, a connection dialog, any
  /// application editor.</summary>
  Custom,
}

/// <summary>
/// One row in a <see cref="PropertyGrid"/>: a named value backed by delegate get/set (never reflection),
/// an <see cref="Editor"/>, a <see cref="Category"/> it groups under and an optional
/// <see cref="Description"/>. A <see langword="null"/> <see cref="Set"/> makes the row read-only.
/// </summary>
public sealed class PropertyGridRow(string name, Func<string> get, Action<string>? set = null) {
  /// <summary>The property name shown in the left column.</summary>
  public string Name { get; set; } = name;

  /// <summary>Reads the current value as display text.</summary>
  public Func<string> Get { get; set; } = get;

  /// <summary>Commits an edited value, or <see langword="null"/> for a read-only row.</summary>
  public Action<string>? Set { get; set; } = set;

  /// <summary>The category header the row groups under. Defaults to "Misc".</summary>
  public string Category { get; set; } = "Misc";

  /// <summary>A one-line explanation shown in the description strip while the row is selected.</summary>
  public string? Description { get; set; }

  /// <summary>
  /// The application editor a <see cref="PropertyGridEditor.Custom"/> row's "…" button (or F4 /
  /// Alt+Down on the selected row) opens: it receives the current value and returns the new one, or
  /// <see langword="null"/> to keep the value — a cancelled dialog. Without it the row is plain text.
  /// </summary>
  public Func<string, string?>? EditValue { get; set; }

  /// <summary>Which editor the value cell uses. Defaults to <see cref="PropertyGridEditor.Text"/>.</summary>
  public PropertyGridEditor Editor { get; set; } = PropertyGridEditor.Text;

  /// <summary>The options for a <see cref="PropertyGridEditor.Choice"/> or <see cref="PropertyGridEditor.Flags"/> row.</summary>
  public IReadOnlyList<string>? Choices { get; set; }

  /// <summary>For an <see cref="PropertyGridEditor.Align"/> row, the nine values the 3×3 flyout cells map
  /// to (row-major; an empty entry disables that cell). <see langword="null"/> uses the default
  /// <see cref="Hawkynt.NativeForms.Drawing.ContentAlignment"/> names — set it to repurpose the grid for a spatial enum
  /// (dock, anchor).</summary>
  public IReadOnlyList<string>? GridValues { get; set; }

  /// <summary>The inclusive lower bound a <see cref="PropertyGridEditor.Number"/> commit is clamped to,
  /// or <see langword="null"/> for none.</summary>
  public double? Minimum { get; set; }

  /// <summary>The inclusive upper bound a <see cref="PropertyGridEditor.Number"/> commit is clamped to,
  /// or <see langword="null"/> for none.</summary>
  public double? Maximum { get; set; }

  /// <summary>Whether an empty value is allowed (a <c>null</c> number, or the third state of a
  /// <see cref="PropertyGridEditor.TriState"/>). Defaults to <see langword="false"/>.</summary>
  public bool AllowNull { get; set; }

  /// <summary>
  /// Why the row's value is in error, or <see langword="null"/> (or empty) when it is not. While set,
  /// the row shows an error marker and the description strip spells the text out when the row is
  /// selected. The grid sets it when <see cref="Validate"/> rejects a commit or <see cref="Set"/>
  /// throws, and clears it on the next successful commit; an application may set it too, then
  /// repaints the grid (<see cref="Control.Invalidate()"/>) to show it.
  /// </summary>
  public string? ErrorText { get; set; }

  /// <summary>
  /// Checks a value before it is committed: <see langword="null"/> accepts it, any other result is the
  /// error — <see cref="Set"/> is then not called, the result becomes <see cref="ErrorText"/>, and an
  /// inline editor stays open on the rejected text.
  /// </summary>
  public Func<string, string?>? Validate { get; set; }

  /// <summary>
  /// Puts the row's default value back, for <see cref="PropertyGrid.ResetSelectedProperty"/>, or
  /// <see langword="null"/> when the row has no default to return to.
  /// </summary>
  public Action? Reset { get; set; }

  /// <summary>Data the application keeps with the row.</summary>
  public object? Tag { get; set; }

  /// <summary>The text shown for the row: its <see cref="Name"/>, as WinForms' <c>GridItem.Label</c>.</summary>
  public string Label => this.Name;

  /// <summary>The row's current value, as <see cref="Get"/> reads it, as WinForms' <c>GridItem.Value</c>.</summary>
  public object? Value => this.Get();

  /// <summary>What the row stands for: always <see cref="NativeForms.GridItemType.Property"/>, as categories are headers, not rows.</summary>
  public GridItemType GridItemType => GridItemType.Property;

  /// <summary>
  /// Makes the rows below this one, or <see langword="null"/> for a row that is one value. The grid calls it once,
  /// when the row first opens or its <see cref="GridItems"/> are read, and sets their <see cref="Parent"/>. A row
  /// added with <see cref="PropertyGrid.AddRow{T}"/> needs none: its value's own parts are its rows.
  /// </summary>
  public Func<IEnumerable<PropertyGridRow>>? CreateGridItems {
    get => this.Items?.Source;
    set {
      this.Items = value is null ? null : PropertyGridItems.OfSource(value);
      this.Owner?.RowItemsChanged();
    }
  }

  /// <summary>
  /// Whether the row has rows below it to expand: its value has parts (a size, a padding, a font), is an object that
  /// describes itself, or <see cref="CreateGridItems"/> makes rows.
  /// </summary>
  public bool Expandable => this.Items is { } items && items.HasRows(this);

  /// <summary>Whether the rows below this one are shown. Closing a row that holds the selected one selects it instead.</summary>
  /// <exception cref="NotSupportedException">Set to <see langword="true"/> on a row that is not <see cref="Expandable"/>, as in WinForms.</exception>
  public bool Expanded {
    get => this.Items is { IsExpanded: true } && this.Expandable;
    set {
      if (value && !this.Expandable)
        throw new NotSupportedException("The property grid row has no rows below it to expand.");
      if (this.Items is not { } items || items.IsExpanded == value)
        return;

      items.IsExpanded = value;
      this.Owner?.RowItemsChanged();
    }
  }

  /// <summary>The rows below this one, whether they are shown or not; <see cref="GridItemCollection.Empty"/> when it is one value.</summary>
  public GridItemCollection GridItems => this.Items?.RowsOf(this) ?? GridItemCollection.Empty;

  /// <summary>The row this one is a part of, or <see langword="null"/> for a row of the grid itself, as categories are headers, not items.</summary>
  public PropertyGridRow? Parent { get; internal set; }

  /// <summary>Where the rows below this one come from and whether they are shown; <see langword="null"/> for one value.</summary>
  internal PropertyGridItems? Items { get; set; }

  /// <summary>The row of the grid itself this one is below, or this one.</summary>
  internal PropertyGridRow Top => this.Parent is { } parent ? parent.Top : this;

  /// <summary>Whether <paramref name="row"/> is directly below this one now.</summary>
  internal bool HasItem(PropertyGridRow row) {
    foreach (var item in this.GridItems)
      if (ReferenceEquals(item, row))
        return true;

    return false;
  }

  /// <summary>The grid the row, or the row it is below, was added to; <see langword="null"/> for none.</summary>
  internal PropertyGrid? Owner {
    get => this.Parent is { } parent ? parent.Owner : field;
    set;
  }

  /// <summary>Selects the row in its grid, as <see cref="PropertyGrid.SelectedRow"/> does.</summary>
  /// <returns><see langword="true"/> when the row is selected now; <see langword="false"/> when it is in no grid or the grid's filter hides it.</returns>
  public bool Select() {
    if (this.Owner is not { } grid || !grid.Owns(this))
      return false;

    try {
      grid.SelectedRow = this;
    } catch (InvalidOperationException) {
      return false;
    }

    return ReferenceEquals(grid.SelectedRow, this);
  }
}

/// <summary>
/// A two-column property editor: name/value rows grouped under collapsible category headers, each value
/// cell edited by a typed inline editor (text, number, check box, drop-down or colour). Reflection-free —
/// rows are described by delegate get/set — with a description strip along the bottom and a draggable
/// splitter. The inspector a settings screen, an IDE or a file-properties dialog is built from.
/// </summary>
[DesignerCategory("Data and visualization")]
public partial class PropertyGrid : OwnerDrawnControl {
  /// <summary>The Windows Forms default of 130×130.</summary>
  protected override Size DefaultSize => new(130, 130);

  private const int _MinDescriptionHeight = 46; // logical px: the strip's floor at 100 %
  private const int _DescriptionPad = 3;        // logical px above and below the strip's text
  private const int _DescriptionLines = 2;      // description lines the strip has room for
  private const int _Indent = 16;      // property rows sit one glyph-cell in from the category header
  private const int _CellPad = 4;
  private const int _SwatchSize = 12;
  private const int _MaxPopupRows = 10;

  /// <summary>What a <see cref="PropertyGridEditor.Password"/> cell shows: always eight bullets, so the
  /// grid gives away neither the secret nor its length.</summary>
  private const string _PasswordMask = "●●●●●●●●";

  private readonly List<PropertyGridRow> _rows = [];
  private readonly List<string> _collapsed = [];   // category names currently collapsed

  // The flattened visible lines: a category header (no Row, its name in Category) or a row, one of _rows or below
  // one of them. Expandable is what the row said when the lines were laid out. Rebuilt lazily.
  private readonly List<(PropertyGridRow? Row, string Category, bool Expandable)> _visual = [];
  private bool _visualDirty = true;

  private int _topIndex;               // the first visual line painted
  private PropertyGridRow? _selectedRow;
  private Predicate<PropertyGridRow>? _rowFilter;
  private double _splitFraction = 0.42;

  private HoverTip? _tip;              // the trimmed-name tip; created on first hover
  private PropertyGridRow? _tipRow;    // the row whose name the pointer rests on
  private bool _draggingSplit;

  private readonly TextBox _editor;
  private int _editVisual = -1;
  private bool _editRejected;          // a commit from the open editor was refused (ErrorText set)

  // The selected description wrapped to the strip, re-wrapped only when its text or width changes.
  private string? _wrappedDescription;
  private int _wrappedWidth = -1;
  private List<string>? _descriptionLines;

  private IPopupPeer? _choicePopup;
  private int _choiceVisual = -1;
  private int _choiceHover = -1;

  /// <summary>Creates an empty property grid.</summary>
  public PropertyGrid() {
    _editor = new TextBox { BorderStyle = BorderStyle.None, Visible = false, TabStop = false };
    _editor.HostKeyDown += this.OnEditorKeyDown;
    this.Controls.Add(_editor);
  }

  /// <summary>The rows, in insertion order; categories are formed from their <see cref="PropertyGridRow.Category"/>.</summary>
  public IReadOnlyList<PropertyGridRow> Rows => _rows;

  /// <summary>Whether <paramref name="row"/> is one of <see cref="Rows"/>, or below one of them, now.</summary>
  internal bool Owns(PropertyGridRow row) {
    for (; row.Parent is { } parent; row = parent)
      if (!parent.HasItem(row))
        return false;

    foreach (var mine in _rows)
      if (ReferenceEquals(mine, row))
        return true;

    return false;
  }

  /// <summary>Appends a row. Rows sharing a <see cref="PropertyGridRow.Category"/> group under one header.</summary>
  public void AddRow(PropertyGridRow row) {
    ArgumentNullException.ThrowIfNull(row);
    _rows.Add(row);
    row.Owner = this;
    _visualDirty = true;
    this.Invalidate();
  }

  /// <summary>
  /// Adds a strongly-typed row, inferring the editor and the value's text formatting / parsing from
  /// <typeparamref name="T"/> at compile time — no per-row <see cref="PropertyGridRow.Get"/>/<see
  /// cref="PropertyGridRow.Set"/> string plumbing and no reflection: <c>bool</c> → check box,
  /// <c>bool?</c> → tristate, a numeric type → number (clamped to <paramref name="minimum"/>/
  /// <paramref name="maximum"/>, or nullable → allows empty), <see cref="System.Drawing.Color"/> →
  /// colour picker, everything else → text. A value with parts of its own (a size, a point, a rectangle, a
  /// padding, a font, an object that describes itself) opens into <see cref="PropertyGridRow.GridItems"/>. Use <see cref="AddEnumRow{TEnum}(string, Func{TEnum}, Action{TEnum}, string?, string?)"/> for an enum drop-down.
  /// </summary>
  public PropertyGridRow AddRow<T>(
      string name,
      Func<T> get,
      Action<T> set,
      string? category = null,
      string? description = null,
      double? minimum = null,
      double? maximum = null) {
    ArgumentNullException.ThrowIfNull(get);
    ArgumentNullException.ThrowIfNull(set);

    var nullable = Nullable.GetUnderlyingType(typeof(T)) is not null;
    var underlying = Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T);
    // A parse failure or a setter that refuses the value throws, and the grid turns that into the
    // row's ErrorText while the old value stays.
    var row = new PropertyGridRow(name, () => FormatValue(get()), s => set(ParseValue<T>(s))) {
      Editor = EditorFor(underlying, nullable),
      Minimum = minimum,
      Maximum = maximum,
      AllowNull = nullable,
      Description = description,
    };

    if (category is not null)
      row.Category = category;

    if (PropertyGridItems.MayHaveParts(typeof(T))) {
      row.Items = PropertyGridItems.OfValue(row, () => get(), v => set((T)v!));
      if (PropertyGridItems.IsDescribedObject(typeof(T)))
        row.Set = null; // an object is edited through the rows below it: there is no text to read it from
    }

    this.AddRow(row);
    return row;
  }

  /// <summary>Adds a drop-down row for an enum, its options being the enum's names — fully generic, so it
  /// stays reflection-free and AOT-safe.</summary>
  public PropertyGridRow AddEnumRow<TEnum>(
      string name,
      Func<TEnum> get,
      Action<TEnum> set,
      string? category = null,
      string? description = null)
      where TEnum : struct, Enum {
    ArgumentNullException.ThrowIfNull(get);
    ArgumentNullException.ThrowIfNull(set);

    var row = new PropertyGridRow(name, () => get().ToString(), s => {
      if (Enum.TryParse<TEnum>(s, out var value))
        set(value);
    }) {
      Editor = PropertyGridEditor.Choice,
      Choices = Enum.GetNames<TEnum>(),
      Description = description,
    };

    if (category is not null)
      row.Category = category;

    this.AddRow(row);
    return row;
  }

  /// <summary>
  /// Adds a drop-down row for an enum that shows readable names — "SQL Server login" rather than
  /// <c>SqlLogin</c>. <paramref name="displayName"/> names each member (a <see langword="switch"/>
  /// expression, a resource lookup); the cell and the list show those names and a pick commits the
  /// member behind it. Reflection-free like <see cref="AddEnumRow{TEnum}(string, Func{TEnum}, Action{TEnum}, string?, string?)"/>:
  /// no attribute is read at run time.
  /// </summary>
  public PropertyGridRow AddEnumRow<TEnum>(
      string name,
      Func<TEnum> get,
      Action<TEnum> set,
      Func<TEnum, string> displayName,
      string? category = null,
      string? description = null)
      where TEnum : struct, Enum {
    ArgumentNullException.ThrowIfNull(get);
    ArgumentNullException.ThrowIfNull(set);
    ArgumentNullException.ThrowIfNull(displayName);

    var members = Enum.GetValues<TEnum>();
    var names = Array.ConvertAll(members, member => displayName(member));
    var row = new PropertyGridRow(name, () => displayName(get()), s => {
      var index = Array.IndexOf(names, s);
      if (index >= 0)
        set(members[index]);
    }) {
      Editor = PropertyGridEditor.Choice,
      Choices = names,
      Description = description,
    };

    if (category is not null)
      row.Category = category;

    this.AddRow(row);
    return row;
  }

  /// <summary>Adds a check-box flyout row for a <c>[Flags]</c> enum: each member is a toggle, and the value
  /// is the comma-separated set of selected names. Fully generic, so it stays reflection-free.</summary>
  public PropertyGridRow AddFlagsEnumRow<TEnum>(
      string name,
      Func<TEnum> get,
      Action<TEnum> set,
      string? category = null,
      string? description = null)
      where TEnum : struct, Enum {
    ArgumentNullException.ThrowIfNull(get);
    ArgumentNullException.ThrowIfNull(set);

    // The togglable members are every name except the zero member (the "None" of a flags enum).
    var members = new List<string>();
    foreach (var member in Enum.GetNames<TEnum>())
      if (!Enum.Parse<TEnum>(member).Equals(default(TEnum)))
        members.Add(member);

    var row = new PropertyGridRow(name, () => get().ToString(), s => {
      if (Enum.TryParse<TEnum>(s, out var value))
        set(value);
    }) {
      Editor = PropertyGridEditor.Flags,
      Choices = members,
      Description = description,
    };

    if (category is not null)
      row.Category = category;

    this.AddRow(row);
    return row;
  }

  /// <summary>Adds a 3×3 spatial flyout row for an enum (dock, anchor): <paramref name="gridValues"/> maps
  /// the nine cells (row-major, empty = disabled) to enum names. Reflection-free.</summary>
  public PropertyGridRow AddGridEnumRow<TEnum>(
      string name,
      Func<TEnum> get,
      Action<TEnum> set,
      IReadOnlyList<string> gridValues,
      string? category = null,
      string? description = null)
      where TEnum : struct, Enum {
    ArgumentNullException.ThrowIfNull(get);
    ArgumentNullException.ThrowIfNull(set);
    ArgumentNullException.ThrowIfNull(gridValues);

    var row = new PropertyGridRow(name, () => get().ToString(), s => {
      if (Enum.TryParse<TEnum>(s, out var value))
        set(value);
    }) {
      Editor = PropertyGridEditor.Align,
      GridValues = gridValues,
      Description = description,
    };

    if (category is not null)
      row.Category = category;

    this.AddRow(row);
    return row;
  }

  internal static PropertyGridEditor EditorFor(Type underlying, bool nullable)
      => underlying == typeof(bool) ? (nullable ? PropertyGridEditor.TriState : PropertyGridEditor.Boolean)
          : underlying == typeof(Color) ? PropertyGridEditor.Color
          : underlying == typeof(DateOnly) ? PropertyGridEditor.Date
          : underlying == typeof(TimeOnly) ? PropertyGridEditor.Time
          : underlying == typeof(System.DateTime) ? PropertyGridEditor.DateTime
          : IsNumeric(underlying) ? PropertyGridEditor.Number
          : PropertyGridEditor.Text;

  private static bool IsNumeric(Type t)
      => t == typeof(int) || t == typeof(long) || t == typeof(short) || t == typeof(byte) || t == typeof(sbyte)
          || t == typeof(uint) || t == typeof(ulong) || t == typeof(ushort)
          || t == typeof(double) || t == typeof(float) || t == typeof(decimal);

  internal static string FormatValue<T>(T value) => value switch {
    null => string.Empty,
    bool b => b ? "True" : "False",
    Color c => ColorMath.ToHex(c, withAlpha: c.A < 255),
    string s => s,
    _ when PropertyGridItems.TextOf(value) is { } text => text,
    IFormattable f => f.ToString(null, System.Globalization.CultureInfo.CurrentCulture),
    _ => value.ToString() ?? string.Empty,
  };

  private static T ParseValue<T>(string text) => (T)ParseValue(typeof(T), text)!;

  /// <summary>Reads <paramref name="text"/> as a value of <paramref name="type"/>; throws where it is none.</summary>
  internal static object? ParseValue(Type type, string text) {
    var culture = System.Globalization.CultureInfo.CurrentCulture;
    var nullableUnderlying = Nullable.GetUnderlyingType(type);
    if (nullableUnderlying is not null && string.IsNullOrWhiteSpace(text))
      return null; // an empty value on a nullable type is null

    var target = nullableUnderlying ?? type;
    if (target == typeof(bool))
      return string.Equals(text.Trim(), "True", StringComparison.OrdinalIgnoreCase);
    if (target == typeof(Color)) {
      ColorMath.TryParseHex(text, out var c);
      return c;
    }

    return target == typeof(string) ? text
        : target == typeof(DateTime) ? DateTime.Parse(text, culture)
        : target == typeof(DateOnly) ? DateOnly.Parse(text, culture)
        : target == typeof(TimeOnly) ? TimeOnly.Parse(text, culture)
        : target.IsEnum ? Enum.Parse(target, text)
        : PropertyGridItems.TryParse(target, text, culture, out var parts) ? parts
        : Convert.ChangeType(text, target, culture);
  }

  /// <summary>Removes every row.</summary>
  public void ClearRows() {
    this.EndEdit(commit: false);
    foreach (var row in _rows)
      row.Owner = null;
    _rows.Clear();
    _collapsed.Clear();
    _visualDirty = true;
    this.HideNameTip();
    this.SetSelectedRow(null);
    this.Invalidate();
  }

  /// <summary>
  /// Which rows are shown: a row is listed only while the predicate returns <see langword="true"/>
  /// for it, and a category none of whose rows pass loses its header too. <see langword="null"/> (the
  /// default) shows every row. The rows themselves are kept — <see cref="Rows"/> is unchanged — and a
  /// hidden row cannot be reached with the arrow keys. The predicate is evaluated when the grid lays
  /// its rows out; assign it again (the same delegate will do) after the state it reads has changed.
  /// A selected row the filter hides is deselected.
  /// </summary>
  public Predicate<PropertyGridRow>? RowFilter {
    get => _rowFilter;
    set {
      this.CloseEditor();
      this.EndPickerEdit();
      _rowFilter = value;
      _visualDirty = true;
      this.DeselectIfHidden();
      this.Invalidate();
    }
  }

  /// <summary>Raised when <see cref="SelectedRow"/> changes to another row (or to none) — once per
  /// change, never when the selected row is selected again. The arguments carry the row selected before
  /// and the one selected now.</summary>
  public event EventHandler<SelectedRowChangedEventArgs>? SelectedRowChanged;

  /// <summary>Raises <see cref="SelectedRowChanged"/>.</summary>
  protected virtual void OnSelectedRowChanged(SelectedRowChangedEventArgs e) => this.SelectedRowChanged?.Invoke(this, e);

  /// <summary>Selects <paramref name="row"/> (or nothing), raising <see cref="SelectedRowChanged"/>
  /// when that is a change.</summary>
  private void SetSelectedRow(PropertyGridRow? row) {
    if (ReferenceEquals(row, _selectedRow))
      return;

    var old = _selectedRow;
    _selectedRow = row;
    this.Invalidate();
    this.OnSelectedRowChanged(new SelectedRowChangedEventArgs(old, row));
  }

  /// <summary>
  /// Drops the selection when the selected row is no longer laid out (collapsed, filtered): to the nearest row
  /// above it in the hierarchy that is, as WinForms does, or to nothing.
  /// </summary>
  private void DeselectIfHidden() {
    var row = _selectedRow;
    while (row is not null && this.VisualIndexOf(row) < 0)
      row = row.Parent;

    this.SetSelectedRow(row);
  }

  /// <summary>The visual line showing <paramref name="row"/>, or -1 when it is not laid out.</summary>
  private int VisualIndexOf(PropertyGridRow row) {
    this.EnsureVisual();
    for (var v = 0; v < _visual.Count; ++v)
      if (_visual[v].Row is not null && ReferenceEquals(_visual[v].Row!, row))
        return v;

    return -1;
  }

  /// <summary>Whether the row passes <see cref="RowFilter"/>.</summary>
  private bool PassesFilter(PropertyGridRow row) => _rowFilter is null || _rowFilter(row);

  /// <summary>
  /// Puts the selected row's default value back through its <see cref="PropertyGridRow.Reset"/>, raising
  /// <see cref="PropertyValueChanged"/> when the value changes. Nothing happens without a selected row or
  /// without a reset for it.
  /// </summary>
  public void ResetSelectedProperty() {
    if (_selectedRow is not { Reset: { } reset } row)
      return;

    this.EndEdit(commit: false);
    var old = row.Get();
    reset();
    row.ErrorText = null;
    var now = row.Get();
    this.RefreshItems();
    this.Invalidate();
    if (!string.Equals(old, now, StringComparison.Ordinal))
      this.OnPropertyValueChanged(new PropertyValueChangedEventArgs(row, old, now));
  }

  /// <summary>
  /// Where a context menu opened from the keyboard appears, in screen coordinates: below the selected row's
  /// name, or at the top left of the rows when none is selected or it is scrolled out of view.
  /// </summary>
  [DesignerBrowsable(false)]
  public Point ContextMenuDefaultLocation {
    get {
      var visual = _selectedRow is null ? -1 : this.VisualIndexOf(_selectedRow);
      var client = visual < _topIndex || this.LineTop(visual + 1) > this.Height
          ? new Point(0, this.GridTop)
          : new Point(this.LogicalToDevice(_Indent) + IndentOf(_selectedRow!), this.LineTop(visual + 1));
      return this.PointToScreen(client);
    }
  }

  /// <summary>Raised after an editor commits a new value to a row.</summary>
  public event EventHandler<PropertyValueChangedEventArgs>? PropertyValueChanged;

  /// <summary>Raises <see cref="PropertyValueChanged"/>.</summary>
  protected virtual void OnPropertyValueChanged(PropertyValueChangedEventArgs e) => this.PropertyValueChanged?.Invoke(this, e);

  /// <inheritdoc/>
  protected override bool Focusable => true;

  /// <inheritdoc/>
  private protected override Color FallbackBackColor => this.Theme.FieldBackground;

  /// <summary>The selected row, or <see langword="null"/>.</summary>
  /// <remarks>
  /// Setting a row of this grid selects it, expands its category when collapsed, and scrolls it into
  /// view (<see cref="EnsureVisible"/>); <see langword="null"/> clears the selection. Either raises
  /// <see cref="SelectedRowChanged"/> when the selection actually changes. An open inline editor
  /// commits first.
  /// </remarks>
  /// <exception cref="ArgumentException">The row is not one of this grid's <see cref="Rows"/>.</exception>
  /// <exception cref="InvalidOperationException">The row is hidden by <see cref="RowFilter"/>.</exception>
  public PropertyGridRow? SelectedRow {
    get => _selectedRow;
    set {
      if (value is null) {
        this.SetSelectedRow(null);
        return;
      }

      this.Reveal(value);
      this.SetSelectedRow(value);
    }
  }

  /// <summary>The selected row, as WinForms' <c>SelectedGridItem</c>: the same as <see cref="SelectedRow"/>.</summary>
  [DesignerBrowsable(false)]
  public PropertyGridRow? SelectedGridItem {
    get => this.SelectedRow;
    set => this.SelectedRow = value;
  }

  /// <summary>The first visual line shown at the top of the grid — category headers count as lines.
  /// Scrolled by the mouse wheel, the arrow keys, <see cref="EnsureVisible"/> and setting
  /// <see cref="SelectedRow"/>.</summary>
  public int TopIndex => _topIndex;

  /// <summary>
  /// Scrolls the least needed for <paramref name="row"/> to be fully visible: nothing when it already
  /// is, otherwise it lands at the nearer edge — the top when it was above, the bottom when below. A
  /// collapsed category holding it is expanded.
  /// </summary>
  /// <exception cref="ArgumentNullException"><paramref name="row"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentException">The row is not one of this grid's <see cref="Rows"/>.</exception>
  /// <exception cref="InvalidOperationException">The row is hidden by <see cref="RowFilter"/>.</exception>
  public void EnsureVisible(PropertyGridRow row) {
    ArgumentNullException.ThrowIfNull(row);
    this.Reveal(row);
  }

  /// <summary>Validates <paramref name="row"/>, expands its category and scrolls it into view.</summary>
  private void Reveal(PropertyGridRow row) {
    if (!this.Owns(row))
      throw new ArgumentException("The row does not belong to this PropertyGrid.", nameof(row));
    if (!this.PassesFilter(row.Top))
      throw new InvalidOperationException("The row is hidden by the RowFilter.");

    for (var parent = row.Parent; parent is not null; parent = parent.Parent)
      parent.Expanded = true;

    if (_collapsed.Remove(row.Category)) {
      this.CloseEditor();
      this.EndPickerEdit();
      _visualDirty = true;
      this.Invalidate();
    }

    var v = this.VisualIndexOf(row);
    if (v >= 0)
      this.ScrollToLine(v);
  }

  /// <summary>Whole lines that fit between the toolbar and the panes below the rows — at least one.</summary>
  private int VisibleLineCount => Math.Max(1, (this.GridBottom - this.GridTop) / this.RowHeight);

  /// <summary>Scrolls minimally so visual line <paramref name="v"/> is fully visible.</summary>
  private void ScrollToLine(int v) {
    var top = _topIndex;
    if (v < top)
      top = v;
    else if (v >= top + this.VisibleLineCount)
      top = v - this.VisibleLineCount + 1;

    this.ScrollTo(top);
  }

  /// <summary>Sets <see cref="TopIndex"/>, clamped; a hosted editor positioned for the old offset
  /// closes first.</summary>
  private void ScrollTo(int top) {
    this.EnsureVisual();
    top = Math.Clamp(top, 0, Math.Max(0, _visual.Count - this.VisibleLineCount));
    if (top == _topIndex)
      return;

    this.CloseEditor();
    this.EndPickerEdit();
    this.HideNameTip();
    _topIndex = top;
    this.Invalidate();
  }

  /// <summary>The y of visual line <paramref name="v"/> at the current scroll offset.</summary>
  private int LineTop(int v) => this.GridTop + ((v - _topIndex) * this.RowHeight);

  private int RowHeight => this.Theme.RowHeight;
  private int SplitX => Math.Clamp((int)(this.Width * _splitFraction), 60, Math.Max(60, this.Width - 80));
  private int GridBottom => Math.Max(this.GridTop, this.Height - this.HelpHeight - this.CommandsHeight);

  /// <summary>The description strip's height, or 0 while <see cref="HelpVisible"/> is off.</summary>
  private int HelpHeight => this.HelpVisible ? this.DescriptionHeight : 0;

  /// <summary>One line of text in the grid's font, as the backend measures it — DPI-scaled already.</summary>
  private int TextLineHeight => Math.Max(1, (this.Backend?.MeasureText("Ag", this.Font).Height) ?? 16);

  /// <summary>The description strip: room for the row name plus <see cref="_DescriptionLines"/>
  /// wrapped description lines in the current font, never less than the classic 46 px scaled to the
  /// DPI.</summary>
  private int DescriptionHeight
      => Math.Max(
          this.LogicalToDevice(_MinDescriptionHeight),
          (2 * this.LogicalToDevice(_DescriptionPad)) + ((1 + _DescriptionLines) * this.TextLineHeight));

  private void EnsureVisual() {
    if (!_visualDirty)
      return;

    _visualDirty = false;
    _visual.Clear();
    var order = _order ??= [];
    order.Clear();
    for (var i = 0; i < _rows.Count; ++i)
      if (this.PassesFilter(_rows[i]))
        order.Add(i); // a header only appears above a row that is shown

    var sorted = (_sort & PropertySort.Alphabetical) != 0;
    if (sorted)
      order.Sort(this.CompareRowNames);

    if ((_sort & PropertySort.Categorized) == 0) {
      foreach (var i in order)
        this.AddLines(_rows[i]);

      this.ClampTop();
      return;
    }

    // Categories in the order they first appear, or by name; each one's rows keep the order above.
    var categories = _categories ??= [];
    categories.Clear();
    foreach (var i in order)
      if (!categories.Contains(_rows[i].Category))
        categories.Add(_rows[i].Category);

    if (sorted)
      categories.Sort(static (a, b) => CompareNames(a, b));

    foreach (var category in categories) {
      _visual.Add((null, category, false));
      if (_collapsed.Contains(category))
        continue;

      foreach (var i in order)
        if (string.Equals(_rows[i].Category, category, StringComparison.Ordinal))
          this.AddLines(_rows[i]);
    }

    this.ClampTop();
  }

  /// <summary>Orders row indices by row name, ties by the order the rows were added.</summary>
  private int CompareRowNames(int a, int b) {
    var byName = CompareNames(_rows[a].Name, _rows[b].Name);
    return byName != 0 ? byName : a.CompareTo(b);
  }

  /// <summary>The order the sorted views list names in: case-insensitive in the current culture, then exact.</summary>
  private static int CompareNames(string a, string b) {
    var byText = string.Compare(a, b, StringComparison.CurrentCultureIgnoreCase);
    return byText != 0 ? byText : string.CompareOrdinal(a, b);
  }

  /// <summary>Keeps <see cref="TopIndex"/> within the lines there are — after a rebuild or a resize.</summary>
  private void ClampTop() => _topIndex = Math.Clamp(_topIndex, 0, Math.Max(0, _visual.Count - this.VisibleLineCount));

  private bool IsCollapsed(string category) => _collapsed.Contains(category);

  /// <inheritdoc/>
  private protected override void OnBoundsChanged() {
    base.OnBoundsChanged();
    this.CloseEditor();
    this.ClampTop();
    this.Invalidate();
  }

  // --- Painting --------------------------------------------------------------------------------

  /// <inheritdoc/>
  protected override void OnPaint(PaintEventArgs e) {
    this.EnsureVisual();
    var g = e.Graphics;
    var theme = this.Theme;
    var rowHeight = this.RowHeight;
    var splitX = this.SplitX;
    var gridBottom = this.GridBottom;

    var gridTop = this.GridTop;
    var look = _look;

    g.FillRectangle(Pick(look?.ViewBackColor, this.BackColor), new Rectangle(0, 0, this.Width, this.Height));
    if (gridTop > 0)
      this.PaintToolbar(g, theme);

    var y = gridTop;
    for (var v = _topIndex; v < _visual.Count && y < gridBottom; ++v) {
      var (row, category, expandable) = _visual[v];
      if (row is null)
        this.PaintCategory(g, theme, category, y, rowHeight, v > _topIndex);
      else
        this.PaintRow(g, theme, row, expandable, ReferenceEquals(row, _selectedRow), splitX, y, rowHeight);

      y += rowHeight;
    }

    // The value/name splitter.
    g.DrawLine(Pick(look?.LineColor, theme.Border), splitX, gridTop, splitX, gridBottom);

    if (this.CommandsVisible)
      this.PaintCommands(g, theme, gridBottom);
    if (this.HelpVisible)
      this.PaintDescription(g, theme, gridBottom + this.CommandsHeight);

    g.DrawRectangle(Pick(look?.ViewBorderColor, theme.Border), new Rectangle(0, 0, this.Width - 1, this.Height - 1));
  }

  /// <summary>An explicitly set colour, or <paramref name="fallback"/> when it is unset (empty).</summary>
  private static Color Pick(Color? set, Color fallback) => set is { IsEmpty: false } color ? color : fallback;

  private void PaintCategory(IGraphics g, ITheme theme, string category, int y, int rowHeight, bool belowAnother) {
    var look = _look;
    var row = new Rectangle(0, y, this.Width, rowHeight);
    g.FillRectangle(Pick(look?.LineColor, theme.HeaderBackground), row);
    if (belowAnother && look is { CategorySplitterColor.IsEmpty: false })
      g.DrawLine(look.CategorySplitterColor, 0, y, this.Width, y);

    ExpandGlyph.Draw(g, theme, 0, y, rowHeight, rowHeight, !this.IsCollapsed(category), this.CanShowVisualStyleGlyphs);
    g.DrawText(category, this.Font, Pick(look?.CategoryForeColor, theme.HeaderText), new Rectangle(rowHeight, y, this.Width - rowHeight, rowHeight), ContentAlignment.MiddleLeft);
  }

  private void PaintRow(IGraphics g, ITheme theme, PropertyGridRow row, bool expandable, bool selected, int splitX, int y, int rowHeight) {
    var look = _look;
    var text = Pick(look?.ViewForeColor, theme.ControlText);
    var disabled = Pick(look?.DisabledItemForeColor, theme.DisabledText);
    var nameColor = text;
    if (selected) {
      var focused = this.Focused || _editor.Focused;
      var band = new Rectangle(0, y, this.Width, rowHeight);
      if (focused && look is { SelectedItemWithFocusBackColor.IsEmpty: false })
        g.FillRectangle(look.SelectedItemWithFocusBackColor, band);
      else
        GlyphRenderer.FillSelection(g, theme, band);

      nameColor = focused ? Pick(look?.SelectedItemWithFocusForeColor, theme.SelectionText) : theme.SelectionText;
    }

    // The glyph takes the row's indent, where a row without one shows its error marker.
    var indent = IndentOf(row);
    if (expandable)
      ExpandGlyph.Draw(g, theme, indent, y, _Indent, rowHeight, row.Items!.IsExpanded, this.CanShowVisualStyleGlyphs);

    var nameLeft = NameLeft(row, expandable);
    if (!string.IsNullOrEmpty(row.ErrorText))
      this.PaintErrorMarker(g, nameLeft - _CellPad - _Indent, y, rowHeight);

    g.DrawText(row.Name, this.Font, nameColor, new Rectangle(nameLeft, y, NameWidth(splitX, nameLeft), rowHeight), ContentAlignment.MiddleLeft, TextTrimming.Ellipsis);

    if (_editVisual >= 0 && _visual[_editVisual].Row is not null && ReferenceEquals(_visual[_editVisual].Row!, row))
      return; // the hosted text editor covers this value cell

    if (this.IsPickerEditing(row))
      return; // the hosted colour picker covers this value cell

    var valueRect = new Rectangle(splitX + _CellPad, y, this.Width - splitX - (2 * _CellPad), rowHeight);
    var value = row.Get();
    switch (row.Editor) {
      case PropertyGridEditor.Boolean:
        var box = new Rectangle(splitX + _CellPad, y + ((rowHeight - this.Theme.CheckBoxSize) / 2), this.Theme.CheckBoxSize, this.Theme.CheckBoxSize);
        GlyphRenderer.DrawCheckBox(g, theme, box, string.Equals(value, "True", StringComparison.OrdinalIgnoreCase));
        break;

      case PropertyGridEditor.Color:
        var swatch = new Rectangle(splitX + _CellPad, y + ((rowHeight - _SwatchSize) / 2), _SwatchSize, _SwatchSize);
        var swatchText = new Rectangle(swatch.Right + _CellPad, y, valueRect.Width - _SwatchSize, rowHeight);
        if (ColorMath.TryParseHex(value, out var color)) {
          g.FillRectangle(color, swatch);
          g.DrawRectangle(theme.Border, swatch);
          g.DrawText(value, this.Font, text, swatchText, ContentAlignment.MiddleLeft);
        } else {
          // No colour ("automatic"): a crossed-out swatch and a name, so it cannot pass for an
          // unchecked check box.
          g.DrawRectangle(theme.Border, swatch);
          g.DrawLine(theme.DisabledText, swatch.Left, swatch.Bottom - 1, swatch.Right - 1, swatch.Top);
          g.DrawText(Strings.NoColor, this.Font, theme.DisabledText, swatchText, ContentAlignment.MiddleLeft);
        }
        break;

      case PropertyGridEditor.Choice or PropertyGridEditor.Align or PropertyGridEditor.Date
            or PropertyGridEditor.Time or PropertyGridEditor.DateTime or PropertyGridEditor.Flags:
        g.DrawText(value, this.Font, text, valueRect, ContentAlignment.MiddleLeft);
        GlyphRenderer.DrawComboArrow(g, text, new Rectangle(this.Width - 18, y, 14, rowHeight));
        break;

      case PropertyGridEditor.Password:
        if (value.Length > 0)
          g.DrawText(_PasswordMask, this.Font, row.Set is null ? disabled : text, valueRect, ContentAlignment.MiddleLeft);
        break;

      case PropertyGridEditor.Custom when HasCustomEditor(row):
        var button = this.EllipsisButton(y, rowHeight);
        g.DrawText(value, this.Font, text, valueRect with { Width = Math.Max(0, button.Left - valueRect.Left - _CellPad) }, ContentAlignment.MiddleLeft);
        g.FillRectangle(theme.ControlBackground, button);
        g.DrawRectangle(theme.Border, button);
        g.DrawText("…", this.Font, text, button, ContentAlignment.MiddleCenter);
        break;

      case PropertyGridEditor.TriState:
        var tri = new Rectangle(splitX + _CellPad, y + ((rowHeight - this.Theme.CheckBoxSize) / 2), this.Theme.CheckBoxSize, this.Theme.CheckBoxSize);
        var isNull = value.Length == 0 || string.Equals(value, "null", StringComparison.OrdinalIgnoreCase);
        GlyphRenderer.DrawCheckBox(g, theme, tri, string.Equals(value, "True", StringComparison.OrdinalIgnoreCase));
        if (isNull)
          g.FillRectangle(theme.Accent, new Rectangle(tri.X + 3, tri.Y + 3, tri.Width - 6, tri.Height - 6)); // indeterminate square
        break;

      default:
        g.DrawText(value, this.Font, row.Set is null ? disabled : text, valueRect, ContentAlignment.MiddleLeft);
        break;
    }
  }

  /// <summary>The error marker in a row indent: a disc in the alert red with a white "!".</summary>
  private void PaintErrorMarker(IGraphics g, int left, int y, int rowHeight) {
    var size = Math.Max(1, Math.Min(_Indent - 4, rowHeight - 6));
    var disc = new Rectangle(left + ((_Indent - size) / 2), y + ((rowHeight - size) / 2), size, size);
    g.FillEllipse(GlyphRenderer.Warning, disc);
    g.DrawText("!", this.Font, Color.White, disc, ContentAlignment.MiddleCenter);
  }

  /// <summary>The width a name starting at <paramref name="nameLeft"/> has before the splitter.</summary>
  private static int NameWidth(int splitX, int nameLeft) => Math.Max(0, splitX - nameLeft - _CellPad);

  private void PaintDescription(IGraphics g, ITheme theme, int top) {
    var look = _look;
    var bottom = top + this.DescriptionHeight;
    g.FillRectangle(Pick(look?.HelpBackColor, theme.HeaderBackground), new Rectangle(0, top, this.Width, bottom - top));
    g.DrawLine(Pick(look?.HelpBorderColor, theme.Border), 0, top, this.Width, top);
    var selected = this.SelectedRow;
    if (selected is null)
      return;

    var line = this.TextLineHeight;
    var width = Math.Max(0, this.Width - (2 * _CellPad));
    var y = top + this.LogicalToDevice(_DescriptionPad);
    g.DrawText(selected.Name, this.Font, Pick(look?.HelpForeColor, theme.ControlText), new Rectangle(_CellPad, y, width, line), ContentAlignment.MiddleLeft);
    if (selected.ErrorText is { Length: > 0 } error) {
      // The reason a value was refused comes first, on one line, ahead of the description.
      y += line;
      g.DrawText(error, this.Font, GlyphRenderer.Warning, new Rectangle(_CellPad, y, width, line), ContentAlignment.MiddleLeft, TextTrimming.Ellipsis);
    }

    if (string.IsNullOrEmpty(selected.Description))
      return;

    // Whole lines only: a line the strip cannot fit is left out rather than painted half-clipped.
    foreach (var text in this.WrappedDescription(g, selected.Description, width)) {
      y += line;
      if (y + line > bottom)
        break;

      g.DrawText(text, this.Font, Pick(look?.HelpForeColor, theme.HeaderText), new Rectangle(_CellPad, y, width, line), ContentAlignment.TopLeft);
    }
  }

  /// <summary>The description broken into lines of at most <paramref name="width"/>, cached until the
  /// text or the width changes so repainting allocates nothing.</summary>
  private List<string> WrappedDescription(IGraphics g, string description, int width) {
    if (_descriptionLines is { } lines && _wrappedWidth == width && ReferenceEquals(_wrappedDescription, description))
      return lines;

    _wrappedDescription = description;
    _wrappedWidth = width;
    return _descriptionLines = Wrap(g, description, width, this.Font);
  }

  // Apart from the cache check, so the measuring closure is only allocated when the text is re-wrapped.
  private static List<string> Wrap(IGraphics g, string description, int width, Font font)
      => TextWrapper.Wrap(description, width, text => g.MeasureText(text, font).Width);

  // --- Input -----------------------------------------------------------------------------------

  /// <inheritdoc/>
  protected override void OnMouseDown(MouseEventArgs e) {
    this.Focus();
    if (e.Button != MouseButtons.Left)
      return;

    this.EnsureVisual();
    this.HideNameTip();
    if (!this.EndEdit(commit: true))
      return; // the value was refused: the editor stays open on it

    this.EndPickerEdit();

    if (e.Y < this.GridTop) {
      this.ClickToolbar(e.X, e.Y);
      return;
    }

    if (e.Y >= this.GridBottom) {
      this.ClickCommand(e.X, e.Y);
      return;
    }

    if (Math.Abs(e.X - this.SplitX) <= 3) {
      _draggingSplit = true;
      return;
    }

    var v = this.VisualAt(e.Y);
    if (v < 0)
      return;

    var (row, category, expandable) = _visual[v];
    if (row is null) {
      this.ToggleCategory(category);
      return;
    }

    this.SetSelectedRow(row);
    if (expandable && e.X >= IndentOf(row) && e.X < IndentOf(row) + _Indent) {
      row.Expanded = !row.Expanded;
      return;
    }

    if (e.X <= this.SplitX)
      return;

    if (HasCustomEditor(row) && e.X >= this.EllipsisButton(0, this.RowHeight).Left)
      this.RunCustomEditor(row);
    else
      this.ActivateValue(v, row);
  }

  /// <inheritdoc/>
  protected override void OnMouseMove(MouseEventArgs e) {
    if (!_draggingSplit) {
      this.TrackHotCommand(e.X, e.Y);
      this.TrackNameTip(e);
      return;
    }

    _splitFraction = Math.Clamp((double)e.X / Math.Max(1, this.Width), 0.15, 0.85);
    this.Invalidate();
  }

  /// <inheritdoc/>
  protected override void OnMouseUp(MouseEventArgs e) => _draggingSplit = false;

  /// <inheritdoc/>
  protected override void OnMouseLeave(EventArgs e) {
    this.HideNameTip();
    this.TrackHotCommand(-1, -1);
  }

  /// <inheritdoc/>
  protected override void OnMouseWheel(MouseEventArgs e) => this.ScrollTo(_topIndex - (Math.Sign(e.Delta) * 3));

  /// <inheritdoc/>
  private protected override void OnUnrealized() {
    base.OnUnrealized();
    _tipRow = null;
    _tip?.Dispose(); // its timer and popup belong to the backend that just went away
    _tip = null;
  }

  // --- Trimmed-name tooltip --------------------------------------------------------------------

  /// <summary>Follows the pointer over the name column: resting on a name the column trims arms a tip
  /// with the whole name.</summary>
  private void TrackNameTip(MouseEventArgs e) {
    if (this.Backend is null)
      return;

    this.EnsureVisual();
    var v = e.X < this.SplitX ? this.VisualAt(e.Y) : -1;
    var row = v >= 0 ? _visual[v].Row : null;
    (_tip ??= new(this, this.HoveredNameTip)).Location = e.Location;
    if (ReferenceEquals(row, _tipRow))
      return;

    _tipRow = row;
    _tip.Arm();
  }

  /// <summary>The hovered row's full name when the name column trims it, else <see langword="null"/>.</summary>
  private string? HoveredNameTip()
      => _tipRow is { } row && this.Backend is { } backend
          && backend.MeasureText(row.Name, this.Font).Width > NameWidth(this.SplitX, NameLeft(row, row.Expandable))
              ? row.Name
              : null;

  private void HideNameTip() {
    _tipRow = null;
    _tip?.Hide();
  }

  /// <inheritdoc/>
  protected override void OnKeyDown(KeyEventArgs e) {
    switch (e.KeyCode) {
      // Ahead of the plain arrow, which would otherwise take Alt+Down as a move.
      case Keys.F4 or Keys.Down when (e.KeyCode == Keys.F4 || e.Alt) && this.SelectedRow is { } row && HasCustomEditor(row):
        this.RunCustomEditor(row);
        e.Handled = true;
        break;

      case Keys.Down: this.MoveSelection(1); e.Handled = true; break;
      case Keys.Up: this.MoveSelection(-1); e.Handled = true; break;
      case Keys.Right or Keys.Add when _selectedRow is { } closed && this.OpenOrEnter(closed, enter: e.KeyCode == Keys.Right): e.Handled = true; break;
      case Keys.Left or Keys.Subtract when _selectedRow is { } open && this.CloseOrLeave(open, leave: e.KeyCode == Keys.Left): e.Handled = true; break;
      case Keys.Enter or Keys.F2 when _selectedRow is { } selected && this.VisualIndexOf(selected) is var v and >= 0:
        this.ActivateValue(v, selected);
        e.Handled = true;
        break;
    }
  }

  /// <summary>Whether a row offers its "…" button: a writable <see cref="PropertyGridEditor.Custom"/>
  /// row with an <see cref="PropertyGridRow.EditValue"/>.</summary>
  private static bool HasCustomEditor(PropertyGridRow row)
      => row is { Editor: PropertyGridEditor.Custom, EditValue: not null, Set: not null };

  /// <summary>The "…" button at the trailing edge of a value cell.</summary>
  private Rectangle EllipsisButton(int y, int rowHeight) {
    var side = Math.Max(1, rowHeight - 2);
    return new(this.Width - side - 1, y + 1, side, side);
  }

  /// <summary>Hands the row's value to its application editor and commits a non-null answer.</summary>
  private void RunCustomEditor(PropertyGridRow row) {
    if (!this.EndEdit(commit: true))
      return;

    if (row.EditValue?.Invoke(row.Get()) is { } edited)
      this.Commit(row, edited);
  }

  private int VisualAt(int y) {
    var top = this.GridTop;
    if (y < top || y >= this.GridBottom)
      return -1;

    var index = _topIndex + ((y - top) / this.RowHeight);
    return index >= 0 && index < _visual.Count ? index : -1;
  }

  private void MoveSelection(int delta) {
    this.EnsureVisual();
    if (_visual.Count == 0)
      return;

    // From the selected line (or before the first one) to the next property row in that direction,
    // skipping headers; at either end with no row left, the selection stays.
    var v = _selectedRow is { } selected ? this.VisualIndexOf(selected) : -1;
    for (var next = v + delta; next >= 0 && next < _visual.Count; next += delta)
      if (_visual[next].Row is not null) {
        this.ScrollToLine(next);
        this.SetSelectedRow(_visual[next].Row!);
        return;
      }
  }

  private void ToggleCategory(string category) {
    this.CloseEditor();
    if (!_collapsed.Remove(category))
      _collapsed.Add(category);

    _visualDirty = true;
    this.DeselectIfHidden();
    this.Invalidate();
  }

  private void ActivateValue(int visual, PropertyGridRow row) {
    if (row.Set is null)
      return;

    switch (row.Editor) {
      case PropertyGridEditor.Boolean:
        var next = string.Equals(row.Get(), "True", StringComparison.OrdinalIgnoreCase) ? "False" : "True";
        this.Commit(row, next);
        break;

      case PropertyGridEditor.TriState:
        this.Commit(row, NextTriState(row.Get(), row.AllowNull));
        break;

      case PropertyGridEditor.Choice:
        this.OpenChoice(visual, row);
        break;

      case PropertyGridEditor.Align:
        this.OpenAlign(visual, row);
        break;

      case PropertyGridEditor.Color:
        this.OpenColor(visual, row);
        break;

      case PropertyGridEditor.Date:
        this.OpenDate(visual, row, withTime: false);
        break;

      case PropertyGridEditor.DateTime:
        this.OpenDate(visual, row, withTime: true);
        break;

      case PropertyGridEditor.Time:
        this.OpenTime(visual, row);
        break;

      case PropertyGridEditor.Flags:
        this.OpenFlags(visual, row);
        break;

      default:
        this.BeginEdit(visual, row);
        break;
    }
  }

  // True → False → (null) → True. The null third state only appears when the row allows it.
  private static string NextTriState(string value, bool allowNull) {
    if (string.Equals(value, "True", StringComparison.OrdinalIgnoreCase))
      return "False";

    if (string.Equals(value, "False", StringComparison.OrdinalIgnoreCase))
      return allowNull ? string.Empty : "True";

    return "True";
  }

  // --- Hosted text editor ----------------------------------------------------------------------

  private void BeginEdit(int visual, PropertyGridRow row) {
    var y = this.LineTop(visual);
    var splitX = this.SplitX;
    var swatch = row.Editor == PropertyGridEditor.Color ? _SwatchSize + _CellPad : 0;
    _editVisual = visual;
    _editRejected = false;
    _editor.Bounds = new Rectangle(splitX + _CellPad + swatch, y, this.Width - splitX - (2 * _CellPad) - swatch, this.RowHeight);
    _editor.UseSystemPasswordChar = row.Editor == PropertyGridEditor.Password;
    _editor.Text = row.Get();
    _editor.Visible = true;
    _editor.SelectionStart = 0;
    _editor.SelectionLength = _editor.Text.Length;
    _editor.Focus();
    this.Invalidate();
  }

  /// <summary>
  /// Closes the inline editor, committing its text when <paramref name="commit"/> is set. Returns
  /// <see langword="false"/> and leaves the editor open on the rejected text when the commit is
  /// refused (<see cref="PropertyGridRow.Validate"/> or a throwing <see cref="PropertyGridRow.Set"/>).
  /// </summary>
  private bool EndEdit(bool commit) {
    if (_editVisual < 0)
      return true;

    var visual = _editVisual;
    if (commit && visual < _visual.Count && _visual[visual].Row is not null
        && !this.Commit(_visual[visual].Row!, _editor.Text)) {
      _editRejected = true;
      _editor.Focus();
      return false;
    }

    _editVisual = -1;
    _editRejected = false;
    _editor.Visible = false;
    this.Invalidate();
    return true;
  }

  /// <summary>Closes the inline editor whatever its text, for a layout change the editor position
  /// cannot survive. A refused value is dropped but its <see cref="PropertyGridRow.ErrorText"/> stays.</summary>
  private void CloseEditor() {
    if (!this.EndEdit(commit: true))
      this.EndEdit(commit: false);
  }

  /// <summary>Escape: drops the typed text, and with it the error a refused commit of it raised.</summary>
  private void CancelEdit() {
    if (_editRejected && _editVisual >= 0 && _editVisual < _visual.Count && _visual[_editVisual].Row is not null)
      _visual[_editVisual].Row!.ErrorText = null;

    this.EndEdit(commit: false);
  }

  private void OnEditorKeyDown(object? sender, KeyEventArgs e) {
    switch (e.KeyCode) {
      case Keys.Enter:
        if (this.EndEdit(commit: true))
          this.Focus();

        e.Handled = true;
        break;

      case Keys.Escape: this.CancelEdit(); this.Focus(); e.Handled = true; break;
    }
  }

  /// <summary>
  /// Commits <paramref name="value"/> to <paramref name="row"/>: <see cref="PropertyGridRow.Validate"/>
  /// first, then <see cref="PropertyGridRow.Set"/>. A rejection or an exception from the setter becomes
  /// the row's <see cref="PropertyGridRow.ErrorText"/> and returns <see langword="false"/>; success
  /// clears it.
  /// </summary>
  private bool Commit(PropertyGridRow row, string value) {
    value = Normalize(row, value);
    if (row.Validate?.Invoke(value) is { } error) {
      row.ErrorText = error;
      this.Invalidate();
      return false;
    }

    var old = row.Get();
    try {
      row.Set?.Invoke(value);
    } catch (Exception ex) {
      // The setter is application code refusing the value: its message is what the user needs to see.
      row.ErrorText = ex.Message;
      this.Invalidate();
      return false;
    }

    row.ErrorText = null;
    var applied = row.Get();
    this.RefreshItems();
    this.Invalidate();
    if (!string.Equals(old, applied, StringComparison.Ordinal))
      this.OnPropertyValueChanged(new PropertyValueChangedEventArgs(row, old, applied));

    return true;
  }

  // Clamps a numeric commit to the row's Min/Max and honours AllowNull; a value that will not parse is
  // rejected by returning the current value unchanged.
  private static string Normalize(PropertyGridRow row, string value) {
    if (row.Editor != PropertyGridEditor.Number)
      return value;

    var text = value.Trim();
    if (text.Length == 0)
      return row.AllowNull ? string.Empty : row.Get();

    if (!double.TryParse(text, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.CurrentCulture, out var d)
        && !double.TryParse(text, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out d))
      return row.Get(); // unparseable → keep the old value

    if (row.Minimum is { } min)
      d = Math.Max(d, min);
    if (row.Maximum is { } max)
      d = Math.Min(d, max);

    return d.ToString(System.Globalization.CultureInfo.CurrentCulture);
  }

  // --- Choice drop-down ------------------------------------------------------------------------

  private void OpenChoice(int visual, PropertyGridRow row) {
    if (row.Choices is not { Count: > 0 } choices || this.Backend is not { } backend)
      return;

    _choiceVisual = visual;
    _choiceHover = Math.Max(0, IndexOf(choices, row.Get()));
    var popup = _choicePopup ??= this.CreateChoicePopup(backend);
    var rows = Math.Min(choices.Count, _MaxPopupRows);
    var width = Math.Max(80, this.Width - this.SplitX);
    var y = this.LineTop(visual + 1);
    popup.ShowAt(this.PointToScreen(new Point(this.SplitX, y)), new Size(width, rows * this.RowHeight));
    popup.InvalidateAll();
  }

  private IPopupPeer CreateChoicePopup(IPlatformBackend backend) {
    var popup = backend.CreatePopup(this.OwnerWindowPeer);
    popup.Paint += (_, e) => this.OnChoicePaint(e.Graphics);
    popup.MouseMove += (_, e) => this.OnChoiceMouseMove(e);
    popup.MouseDown += (_, e) => this.OnChoiceMouseDown(e);
    popup.KeyDown += (_, e) => this.OnChoiceKeyDown(e);
    popup.Dismissed += (_, _) => { _choiceVisual = -1; _choiceHover = -1; };
    return popup;
  }

  private IReadOnlyList<string> ChoiceList
      => _choiceVisual >= 0 && _choiceVisual < _visual.Count && _visual[_choiceVisual].Row is not null
          ? _visual[_choiceVisual].Row!.Choices ?? [] : [];

  private void OnChoicePaint(IGraphics g) {
    var theme = this.Theme;
    var choices = this.ChoiceList;
    var rowHeight = this.RowHeight;
    var rows = Math.Min(choices.Count, _MaxPopupRows);
    var width = Math.Max(80, this.Width - this.SplitX);
    g.FillRectangle(theme.FieldBackground, new Rectangle(0, 0, width, rows * rowHeight));
    for (var i = 0; i < rows; ++i) {
      var r = new Rectangle(0, i * rowHeight, width, rowHeight);
      if (i == _choiceHover)
        GlyphRenderer.FillSelection(g, theme, r);

      g.DrawText(choices[i], this.Font, i == _choiceHover ? theme.SelectionText : theme.ControlText,
          new Rectangle(r.X + _CellPad, r.Y, r.Width - (2 * _CellPad), r.Height), ContentAlignment.MiddleLeft);
    }

    g.DrawRectangle(theme.Border, new Rectangle(0, 0, width - 1, (rows * rowHeight) - 1));
  }

  private void OnChoiceMouseMove(MouseEventArgs e) {
    var hover = e.Y / this.RowHeight;
    if (hover == _choiceHover || hover < 0 || hover >= Math.Min(this.ChoiceList.Count, _MaxPopupRows))
      return;

    _choiceHover = hover;
    _choicePopup?.InvalidateAll();
  }

  private void OnChoiceMouseDown(MouseEventArgs e) {
    var index = e.Y / this.RowHeight;
    this.PickChoice(index);
  }

  private void OnChoiceKeyDown(KeyEventArgs e) {
    var count = Math.Min(this.ChoiceList.Count, _MaxPopupRows);
    switch (e.KeyCode) {
      case Keys.Down: _choiceHover = _choiceHover + 1 >= count ? 0 : _choiceHover + 1; _choicePopup?.InvalidateAll(); e.Handled = true; break;
      case Keys.Up: _choiceHover = _choiceHover <= 0 ? count - 1 : _choiceHover - 1; _choicePopup?.InvalidateAll(); e.Handled = true; break;
      case Keys.Enter: this.PickChoice(_choiceHover); e.Handled = true; break;
      case Keys.Escape: _choicePopup?.Hide(); _choiceVisual = -1; e.Handled = true; break;
    }
  }

  private void PickChoice(int index) {
    var choices = this.ChoiceList;
    var visual = _choiceVisual;
    if (index < 0 || index >= Math.Min(choices.Count, _MaxPopupRows) || visual < 0)
      return;

    var picked = choices[index];
    _choicePopup?.Hide();
    _choiceVisual = -1;
    if (visual < _visual.Count && _visual[visual].Row is not null)
      this.Commit(_visual[visual].Row!, picked);

    this.Focus();
  }

  private static int IndexOf(IReadOnlyList<string> list, string value) {
    for (var i = 0; i < list.Count; ++i)
      if (string.Equals(list[i], value, StringComparison.Ordinal))
        return i;

    return -1;
  }

  // --- 3×3 alignment picker --------------------------------------------------------------------

  private static readonly string[] _AlignNames =
  [
      "TopLeft", "TopCenter", "TopRight",
        "MiddleLeft", "MiddleCenter", "MiddleRight",
        "BottomLeft", "BottomCenter", "BottomRight",
    ];

  private const int _AlignCell = 22;

  private IPopupPeer? _alignPopup;
  private int _alignVisual = -1;

  private void OpenAlign(int visual, PropertyGridRow row) {
    if (this.Backend is not { } backend)
      return;

    _alignVisual = visual;
    var popup = _alignPopup ??= this.CreateAlignPopup(backend);
    var size = new Size((3 * _AlignCell) + 2, (3 * _AlignCell) + 2);
    var y = this.LineTop(visual + 1);
    popup.ShowAt(this.PointToScreen(new Point(this.SplitX, y)), size);
    popup.InvalidateAll();
  }

  private IPopupPeer CreateAlignPopup(IPlatformBackend backend) {
    var popup = backend.CreatePopup(this.OwnerWindowPeer);
    popup.Paint += (_, e) => this.OnAlignPaint(e.Graphics);
    popup.MouseDown += (_, e) => this.OnAlignMouseDown(e);
    popup.Dismissed += (_, _) => _alignVisual = -1;
    return popup;
  }

  // The nine cell values for the row being grid-edited: its GridValues (spatial enum) or the default
  // alignment names.
  private IReadOnlyList<string> CurrentGridCells()
      => _alignVisual >= 0 && _alignVisual < _visual.Count && _visual[_alignVisual].Row is not null
          && _visual[_alignVisual].Row!.GridValues is { Count: > 0 } custom
              ? custom
              : _AlignNames;

  private void OnAlignPaint(IGraphics g) {
    var theme = this.Theme;
    var cells = this.CurrentGridCells();
    var isAlign = ReferenceEquals(cells, _AlignNames);
    var current = _alignVisual >= 0 && _alignVisual < _visual.Count && _visual[_alignVisual].Row is not null
        ? _visual[_alignVisual].Row!.Get() : string.Empty;

    g.FillRectangle(theme.FieldBackground, new Rectangle(0, 0, (3 * _AlignCell) + 2, (3 * _AlignCell) + 2));
    for (var i = 0; i < 9; ++i) {
      var cell = new Rectangle(1 + ((i % 3) * _AlignCell), 1 + ((i / 3) * _AlignCell), _AlignCell, _AlignCell);
      var name = i < cells.Count ? cells[i] : string.Empty;
      var enabled = name.Length > 0;
      var selected = enabled && string.Equals(name, current, StringComparison.Ordinal);
      if (selected)
        g.FillRectangle(theme.Accent, cell);

      g.DrawRectangle(enabled ? theme.Border : theme.DisabledText, cell);
      if (!enabled)
        continue;

      if (isAlign) {
        // A small dot in the corner/edge/centre the alignment points at.
        var dot = new Rectangle(cell.X + 3 + ((i % 3) * ((cell.Width - 9) / 2)), cell.Y + 3 + ((i / 3) * ((cell.Height - 9) / 2)), 3, 3);
        g.FillRectangle(selected ? theme.SelectionText : theme.ControlText, dot);
      } else {
        var label = name.Length <= 2 ? name : name[..2];
        g.DrawText(label, this.Font, selected ? theme.SelectionText : theme.ControlText, cell, ContentAlignment.MiddleCenter);
      }
    }

    g.DrawRectangle(theme.Border, new Rectangle(0, 0, (3 * _AlignCell) + 1, (3 * _AlignCell) + 1));
  }

  private void OnAlignMouseDown(MouseEventArgs e) {
    var cells = this.CurrentGridCells();
    var col = Math.Clamp((e.X - 1) / _AlignCell, 0, 2);
    var rowIndex = Math.Clamp((e.Y - 1) / _AlignCell, 0, 2);
    var index = (rowIndex * 3) + col;
    var picked = index < cells.Count ? cells[index] : string.Empty;
    var visual = _alignVisual;
    if (picked.Length == 0)
      return; // an empty (disabled) cell

    _alignPopup?.Hide();
    _alignVisual = -1;
    if (visual >= 0 && visual < _visual.Count && _visual[visual].Row is not null)
      this.Commit(_visual[visual].Row!, picked);

    this.Focus();
  }

  // --- Flags checkbox flyout -------------------------------------------------------------------

  private IPopupPeer? _flagsPopup;
  private int _flagsVisual = -1;
  private readonly HashSet<string> _flagsChecked = new(StringComparer.Ordinal);

  private void OpenFlags(int visual, PropertyGridRow row) {
    if (row.Choices is not { Count: > 0 } names || this.Backend is not { } backend)
      return;

    _flagsVisual = visual;
    _flagsChecked.Clear();
    foreach (var part in row.Get().Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
      _flagsChecked.Add(part);

    var popup = _flagsPopup ??= this.CreateFlagsPopup(backend);
    var rows = Math.Min(names.Count, _MaxPopupRows);
    var y = this.LineTop(visual + 1);
    popup.ShowAt(this.PointToScreen(new Point(this.SplitX, y)), new Size(Math.Max(120, this.Width - this.SplitX), rows * this.RowHeight));
    popup.InvalidateAll();
  }

  private IReadOnlyList<string> FlagNames
      => _flagsVisual >= 0 && _flagsVisual < _visual.Count && _visual[_flagsVisual].Row is not null
          ? _visual[_flagsVisual].Row!.Choices ?? [] : [];

  private IPopupPeer CreateFlagsPopup(IPlatformBackend backend) {
    var popup = backend.CreatePopup(this.OwnerWindowPeer);
    popup.Paint += (_, e) => this.OnFlagsPaint(e.Graphics);
    popup.MouseDown += (_, e) => this.OnFlagsMouseDown(e);
    popup.Dismissed += (_, _) => _flagsVisual = -1;
    return popup;
  }

  private void OnFlagsPaint(IGraphics g) {
    var theme = this.Theme;
    var names = this.FlagNames;
    var rowHeight = this.RowHeight;
    var width = Math.Max(120, this.Width - this.SplitX);
    var rows = Math.Min(names.Count, _MaxPopupRows);
    g.FillRectangle(theme.FieldBackground, new Rectangle(0, 0, width, rows * rowHeight));
    for (var i = 0; i < rows; ++i) {
      var r = new Rectangle(0, i * rowHeight, width, rowHeight);
      var box = new Rectangle(r.X + 4, r.Y + ((rowHeight - this.Theme.CheckBoxSize) / 2), this.Theme.CheckBoxSize, this.Theme.CheckBoxSize);
      GlyphRenderer.DrawCheckBox(g, theme, box, _flagsChecked.Contains(names[i]));
      g.DrawText(names[i], this.Font, theme.ControlText, new Rectangle(box.Right + 6, r.Y, r.Width - box.Right - 8, r.Height), ContentAlignment.MiddleLeft);
    }

    g.DrawRectangle(theme.Border, new Rectangle(0, 0, width - 1, (rows * rowHeight) - 1));
  }

  private void OnFlagsMouseDown(MouseEventArgs e) {
    var names = this.FlagNames;
    var index = e.Y / this.RowHeight;
    if (index < 0 || index >= Math.Min(names.Count, _MaxPopupRows))
      return;

    var name = names[index];
    if (!_flagsChecked.Remove(name))
      _flagsChecked.Add(name);

    // Commit the new set (in the enum's declared order) as a comma-separated value.
    var selected = new List<string>();
    foreach (var n in names)
      if (_flagsChecked.Contains(n))
        selected.Add(n);

    var value = selected.Count == 0 ? "0" : string.Join(", ", selected); // "0" parses to the enum's zero member
    if (_flagsVisual >= 0 && _flagsVisual < _visual.Count && _visual[_flagsVisual].Row is not null)
      this.Commit(_visual[_flagsVisual].Row!, value);

    _flagsPopup?.InvalidateAll();
  }

  // --- Hosted picker controls (Color / Date / Time reuse the toolkit's own controls) -----------
  //
  // Only one is open at a time, so a single slot tracks the active control, the row it covers, and a
  // delegate that reads the control's current value and commits it as the row's string.

  private ColorPicker? _colorEditor;
  private DateTimePicker? _dateEditor;
  private TimePicker? _timeEditor;

  private Control? _picker;          // the control currently hosted over a cell
  private int _pickerVisual = -1;
  private Action? _pickerCommit;     // reads _picker's value and commits it to the edited row

  private void OpenColor(int visual, PropertyGridRow row) {
    if (_colorEditor is null) {
      _colorEditor = new ColorPicker { Visible = false, TabStop = false };
      _colorEditor.SelectedColorChanged += (_, _) => this.PickerCommit();
      this.Controls.Add(_colorEditor);
    }

    if (ColorMath.TryParseHex(row.Get(), out var current))
      _colorEditor.SelectedColor = current;

    this.BeginPicker(visual, _colorEditor, () => ColorMath.ToHex(_colorEditor!.SelectedColor, withAlpha: _colorEditor!.SelectedColor.A < 255));
    _colorEditor.OpenDropDown();
  }

  private void OpenDate(int visual, PropertyGridRow row, bool withTime) {
    if (_dateEditor is null) {
      _dateEditor = new DateTimePicker { Visible = false, TabStop = false };
      _dateEditor.ValueChanged += (_, _) => this.PickerCommit();
      this.Controls.Add(_dateEditor);
    }

    _dateEditor.Format = withTime ? DateTimePickerFormat.Custom : DateTimePickerFormat.Short;
    _dateEditor.CustomFormat = withTime ? "yyyy-MM-dd HH:mm" : string.Empty;
    if (System.DateTime.TryParse(row.Get(), out var dt))
      _dateEditor.Value = dt;

    this.BeginPicker(visual, _dateEditor, () => withTime
        ? _dateEditor!.Value.ToString(System.Globalization.CultureInfo.CurrentCulture)
        : DateOnly.FromDateTime(_dateEditor!.Value).ToString(System.Globalization.CultureInfo.CurrentCulture));
  }

  private void OpenTime(int visual, PropertyGridRow row) {
    if (_timeEditor is null) {
      _timeEditor = new TimePicker { Visible = false, TabStop = false };
      _timeEditor.ValueChanged += (_, _) => this.PickerCommit();
      this.Controls.Add(_timeEditor);
    }

    if (TimeOnly.TryParse(row.Get(), out var t))
      _timeEditor.Value = t.ToTimeSpan();
    else if (System.TimeSpan.TryParse(row.Get(), out var ts))
      _timeEditor.Value = ts;

    this.BeginPicker(visual, _timeEditor, () => TimeOnly.FromTimeSpan(_timeEditor!.Value).ToString(System.Globalization.CultureInfo.CurrentCulture));
  }

  private void BeginPicker(int visual, Control picker, Func<string> read) {
    _pickerVisual = visual;
    _picker = picker;
    _pickerCommit = () => {
      if (_pickerVisual >= 0 && _pickerVisual < _visual.Count && _visual[_pickerVisual].Row is not null)
        this.Commit(_visual[_pickerVisual].Row!, read());
    };

    var y = this.LineTop(visual);
    var splitX = this.SplitX;
    picker.Bounds = new Rectangle(splitX + _CellPad, y, this.Width - splitX - (2 * _CellPad), this.RowHeight);
    picker.Visible = true;
    picker.Focus();
    this.Invalidate();
  }

  private void PickerCommit() => _pickerCommit?.Invoke();

  /// <summary>Whether the given row is the one a hosted picker currently covers.</summary>
  private bool IsPickerEditing(PropertyGridRow row)
      => _pickerVisual >= 0 && _pickerVisual < _visual.Count && _visual[_pickerVisual].Row is not null
          && ReferenceEquals(_visual[_pickerVisual].Row!, row);

  private void EndPickerEdit() {
    if (_pickerVisual < 0)
      return;

    _pickerVisual = -1;
    _pickerCommit = null;
    if (_picker is ColorPicker cp)
      cp.CloseDropDown();
    if (_picker is { } p)
      p.Visible = false;

    _picker = null;
    this.Invalidate();
  }
}
