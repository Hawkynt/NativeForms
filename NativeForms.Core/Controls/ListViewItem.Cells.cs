using System.Collections;
using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

public sealed partial class ListViewItem {
  private ListViewSubItemCollection? _cells;

  /// <summary>
  /// Every cell of the item's row as an object, the item's own <see cref="Text"/> first and then the
  /// <see cref="SubItems"/> texts, as WinForms' <c>SubItems</c>: <c>Cells[1].Text</c> is the second column. A cell
  /// object reads and writes the same texts, so <see cref="Text"/>, <see cref="SubItems"/> and the cells always agree.
  /// </summary>
  public ListViewSubItemCollection Cells => _cells ??= new(this);

  /// <summary>Whether a cell after the first is keyed <paramref name="key"/> (ignoring case), without making the cell objects.</summary>
  internal bool HasSubItemKeyed(string key) => _cells?.IndexOfKey(key) > 0;

  /// <summary>Creates an item whose first text is the label and whose others are the remaining columns, as WinForms' <c>ListViewItem(string[])</c>.</summary>
  /// <param name="items">The texts, first column first; <see langword="null"/> or empty makes an empty item.</param>
  public ListViewItem(string[]? items) {
    if (items is not { Length: > 0 })
      return;

    this.Text = items[0];
    for (var i = 1; i < items.Length; ++i)
      this.SubItems.Add(items[i] ?? string.Empty);
  }

  /// <summary>Creates an item from its column texts with an icon by index.</summary>
  public ListViewItem(string[]? items, int imageIndex) : this(items) => this.ImageIndex = imageIndex;

  /// <summary>Creates an item from its column texts with an icon by key.</summary>
  public ListViewItem(string[]? items, string? imageKey) : this(items) => this.ImageKey = imageKey;

  /// <summary>Creates an item with the given label and an icon by index.</summary>
  public ListViewItem(string text, int imageIndex) : this(text) => this.ImageIndex = imageIndex;

  /// <summary>Creates an item from cell objects, which become its <see cref="Cells"/>; the first is the label.</summary>
  /// <param name="subItems">The cells, first column first.</param>
  /// <param name="imageIndex">The icon's index, or -1.</param>
  public ListViewItem(ListViewSubItem[] subItems, int imageIndex) {
    ArgumentNullException.ThrowIfNull(subItems);
    for (var i = 0; i < subItems.Length; ++i)
      ArgumentNullException.ThrowIfNull(subItems[i], nameof(subItems));

    // The first cell object is the label's own, as WinForms makes the array the item's cells.
    if (subItems.Length > 0)
      this.Cells[0] = subItems[0];
    for (var i = 1; i < subItems.Length; ++i)
      this.Cells.Add(subItems[i]);
    this.ImageIndex = imageIndex;
  }

  /// <summary>Creates an item from cell objects with an icon by key.</summary>
  public ListViewItem(ListViewSubItem[] subItems, string? imageKey) : this(subItems, -1) => this.ImageKey = imageKey;

  /// <summary>Creates an empty item in the given group.</summary>
  public ListViewItem(ListViewGroup? group) => this.Group = group;

  /// <summary>Creates an item with the given label in the given group.</summary>
  public ListViewItem(string text, ListViewGroup? group) : this(text) => this.Group = group;

  /// <summary>Creates an item with the given label and icon in the given group.</summary>
  public ListViewItem(string text, int imageIndex, ListViewGroup? group) : this(text, imageIndex) => this.Group = group;

  /// <summary>Creates an item from its column texts in the given group.</summary>
  public ListViewItem(string[]? items, ListViewGroup? group) : this(items) => this.Group = group;

  /// <summary>Creates an item from its column texts and icon in the given group.</summary>
  public ListViewItem(string[]? items, int imageIndex, ListViewGroup? group) : this(items, imageIndex) => this.Group = group;

  /// <summary>Creates an item from its column texts and icon key in the given group.</summary>
  public ListViewItem(string[]? items, string? imageKey, ListViewGroup? group) : this(items, imageKey) => this.Group = group;

  /// <summary>Creates an item from cell objects and icon in the given group.</summary>
  public ListViewItem(ListViewSubItem[] subItems, int imageIndex, ListViewGroup? group) : this(subItems, imageIndex) => this.Group = group;

  /// <summary>Creates an item from cell objects and icon key in the given group.</summary>
  public ListViewItem(ListViewSubItem[] subItems, string? imageKey, ListViewGroup? group) : this(subItems, imageKey) => this.Group = group;

  /// <summary>The text of cell <paramref name="index"/>: the label for 0, else the sub-item text.</summary>
  private string CellText(int index) => index == 0 ? this.Text : this.SubItems[index - 1];

  private void SetCellText(int index, string text) {
    if (index == 0)
      this.Text = text;
    else if (this.SubItems[index - 1] != text) {
      this.SubItems[index - 1] = text;
      this.Owner?.Invalidate();
    }
  }

  /// <summary>
  /// One cell of a <see cref="ListViewItem"/>'s row, as WinForms' <c>ListViewSubItem</c>. While it is one of an item's
  /// <see cref="Cells"/> its <see cref="Text"/> is that cell's text; on its own it keeps its text until it is added.
  /// </summary>
  public sealed partial class ListViewSubItem {
    private string _text = string.Empty;

    /// <summary>Creates a cell with no text.</summary>
    public ListViewSubItem() { }

    /// <summary>Creates a cell with the given text; the owner is only remembered until the cell is added to an item.</summary>
    public ListViewSubItem(ListViewItem? owner, string? text) {
      _ = owner;
      _text = text ?? string.Empty;
    }

    /// <summary>Creates a cell with the given text, colours and font, as WinForms; empty colours and a <see langword="null"/> font keep the list's.</summary>
    public ListViewSubItem(ListViewItem? owner, string? text, Color foreColor, Color backColor, Font? font) : this(owner, text) {
      if (!foreColor.IsEmpty || !backColor.IsEmpty || font is not null)
        this.Style = new() { ForeColor = foreColor, BackColor = backColor, Font = font };
    }

    /// <summary>The item whose cell this is, or <see langword="null"/> before it is added.</summary>
    internal ListViewItem? Item { get; set; }

    /// <summary>The cell's position in its item's <see cref="Cells"/>, or -1.</summary>
    internal int Index => this.Item?._cells?.IndexOf(this) ?? -1;

    /// <summary>The cell's text; never <see langword="null"/>.</summary>
    public string Text {
      get => this.Index is >= 0 and var index ? this.Item!.CellText(index) : _text;
      set {
        value ??= string.Empty;
        if (this.Index is >= 0 and var index)
          this.Item!.SetCellText(index, value);
        else
          _text = value;
      }
    }

    /// <summary>The cell's key for <see cref="ListViewSubItemCollection.IndexOfKey"/>; the first cell's is the item's <see cref="ListViewItem.Name"/>.</summary>
    public string Name {
      get => this.Index == 0 ? this.Item!.Name : field;
      set {
        value ??= string.Empty;
        if (this.Index == 0)
          this.Item!.Name = value;
        else
          field = value;
      }
    } = string.Empty;

    /// <summary>Arbitrary caller data associated with the cell.</summary>
    public object? Tag { get; set; }

    /// <summary>The colours and font set on the cell, or <see langword="null"/> while it has none of its own.</summary>
    internal CellStyle? Style { get; private set; }

    /// <summary>The cell's text colour: its own, else the list's, as WinForms.</summary>
    public Color ForeColor {
      get => this.Style?.ForeColor is { IsEmpty: false } color ? color : this.Item?.Owner?.ForeColor ?? AmbientTheme.ControlText;
      set => this.Restyle(static (style, value) => style.ForeColor = value, value);
    }

    /// <summary>The cell's background: its own, else the list's, as WinForms.</summary>
    public Color BackColor {
      get => this.Style?.BackColor is { IsEmpty: false } color ? color : this.Item?.Owner?.BackColor ?? AmbientTheme.FieldBackground;
      set => this.Restyle(static (style, value) => style.BackColor = value, value);
    }

    /// <summary>The cell's font: its own, else the list's, as WinForms.</summary>
    public Font Font {
      get => this.Style?.Font ?? this.Item?.Owner?.Font ?? Control.DefaultFont;
      set => this.Restyle(static (style, value) => style.Font = value, value);
    }

    /// <summary>Drops the cell's own colours and font, so it shows the list's again.</summary>
    public void ResetStyle() {
      if (this.Style is null)
        return;

      this.Style = null;
      this.Item?.Owner?.Invalidate();
    }

    /// <summary>Gives the cell another's colours and font (a copy), as a cell made from it.</summary>
    internal void CopyStyle(ListViewSubItem from) => this.Style = from.Style?.Clone();

    private void Restyle<T>(Action<CellStyle, T> set, T value) {
      set(this.Style ??= new(), value);
      this.Item?.Owner?.Invalidate();
    }

    private static ITheme AmbientTheme => Application.Theme ?? Application.SystemTheme;

    /// <summary>
    /// The cell in client coordinates while its item is in a list in the Details view: the whole row for the first
    /// cell, its column otherwise, as WinForms. Empty in the other views, for a cell without a column and off a list.
    /// </summary>
    public System.Drawing.Rectangle Bounds
        => this.Item is { Owner: { } list } item && this.Index is >= 0 and var cell && item.Index is >= 0 and var row
            ? list.GetSubItemBounds(row, cell)
            : System.Drawing.Rectangle.Empty;

    /// <summary>Detaches the cell, keeping the text it shows.</summary>
    internal void Detach() {
      if (this.Index is >= 0 and var index)
        _text = this.Item!.CellText(index);
      this.Item = null;
    }

    /// <summary>Detaches the cell that stood at <paramref name="index"/>, keeping the text there if there still is one.</summary>
    internal void DetachAt(int index) {
      if (this.Item is { } item)
        _text = index < 1 + item.SubItems.Count ? item.CellText(index) : _text;
      this.Item = null;
    }

    /// <inheritdoc/>
    public override string ToString() => $"ListViewSubItem: {{{this.Text}}}";
  }

  /// <summary>
  /// An item's <see cref="Cells"/>, as WinForms' <c>ListViewSubItemCollection</c>: cell 0 is the item's label, the
  /// others its <see cref="SubItems"/>. Cell objects are made the first time they are asked for and kept, so the same
  /// cell answers every time; a change made straight to <see cref="SubItems"/> that adds or removes a text starts the
  /// cells afresh.
  /// </summary>
  public sealed partial class ListViewSubItemCollection : IList<ListViewSubItem>, IReadOnlyList<ListViewSubItem>, IList {
    private readonly ListViewItem _owner;
    private readonly List<ListViewSubItem?> _views = [null];

    /// <summary>Creates the cells of <paramref name="owner"/>; the same as its <see cref="Cells"/>.</summary>
    public ListViewSubItemCollection(ListViewItem owner) => _owner = owner ?? throw new ArgumentNullException(nameof(owner));

    /// <summary>The number of cells: the label and every sub-item.</summary>
    public int Count => 1 + _owner.SubItems.Count;

    /// <inheritdoc/>
    public bool IsReadOnly => false;

    /// <summary>The cell at <paramref name="index"/>; setting it puts another cell object (and its text) in that place.</summary>
    public ListViewSubItem this[int index] {
      get {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, this.Count);
        this.Sync();
        if (_views[index] is { } view)
          return view;

        var made = new ListViewSubItem { Item = _owner };
        _views[index] = made;
        return made;
      }
      set {
        ArgumentNullException.ThrowIfNull(value);
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, this.Count);
        this.Sync();
        if (ReferenceEquals(_views[index], value))
          return;

        var text = value.Text;
        value.Item?._cells?.Release(value);
        _views[index]?.Detach();
        _views[index] = value;
        value.Item = _owner;
        _owner.SetCellText(index, text);
      }
    }

    /// <summary>The first cell whose <see cref="ListViewSubItem.Name"/> is <paramref name="key"/> (ignoring case), or <see langword="null"/>.</summary>
    public ListViewSubItem? this[string? key] => this.IndexOfKey(key) is >= 0 and var index ? this[index] : null;

    /// <summary>Adds a cell with the given text and returns it.</summary>
    public ListViewSubItem Add(string? text) => this.Add(new ListViewSubItem(_owner, text));

    /// <summary>Adds a cell with the given text, colours and font and returns it.</summary>
    public ListViewSubItem Add(string? text, Color foreColor, Color backColor, Font? font)
      => this.Add(new ListViewSubItem(_owner, text, foreColor, backColor, font));

    /// <summary>Adds the given cell, which takes its text along, and returns it.</summary>
    public ListViewSubItem Add(ListViewSubItem item) {
      this.Insert(this.Count, item);
      return item;
    }

    /// <summary>Adds a cell for every text; <see langword="null"/> entries are skipped, as in WinForms.</summary>
    public void AddRange(params string[] items) {
      ArgumentNullException.ThrowIfNull(items);
      foreach (var text in items)
        if (text is not null)
          this.Add(text);
    }

    /// <summary>Adds every cell; <see langword="null"/> entries are skipped, as in WinForms.</summary>
    public void AddRange(params ListViewSubItem[] items) {
      ArgumentNullException.ThrowIfNull(items);
      foreach (var item in items)
        if (item is not null)
          this.Add(item);
    }

    /// <summary>Puts <paramref name="item"/> at <paramref name="index"/>, the later cells moving one column on.</summary>
    public void Insert(int index, ListViewSubItem item) {
      ArgumentNullException.ThrowIfNull(item);
      ArgumentOutOfRangeException.ThrowIfNegative(index);
      ArgumentOutOfRangeException.ThrowIfGreaterThan(index, this.Count);
      this.Sync();
      var text = item.Text;
      item.Item?._cells?.Release(item);
      if (index == 0) {
        _owner.SubItems.Insert(0, _owner.Text);
        _owner.Text = text;
      } else
        _owner.SubItems.Insert(index - 1, text);

      _views.Insert(index, item);
      item.Item = _owner;
      _owner.Owner?.Invalidate();
    }

    /// <summary>Removes every cell: the label and all sub-item texts are cleared, leaving the one blank first cell.</summary>
    public void Clear() {
      this.Sync();
      for (var i = 0; i < _views.Count; ++i)
        _views[i]?.DetachAt(i);
      _views.Clear();
      _views.Add(null);
      _owner.SubItems.Clear();
      _owner.Text = string.Empty;
      _owner.Owner?.Invalidate();
    }

    /// <summary>Removes the cell at <paramref name="index"/>; removing the first makes the next one the label.</summary>
    public void RemoveAt(int index) {
      ArgumentOutOfRangeException.ThrowIfNegative(index);
      ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, this.Count);
      this.Sync();
      _views[index]?.Detach();
      if (index > 0)
        _owner.SubItems.RemoveAt(index - 1);
      else if (_owner.SubItems.Count > 0) {
        _owner.Text = _owner.SubItems[0];
        _owner.SubItems.RemoveAt(0);
      } else {
        _owner.Text = string.Empty;
        _views[0] = null;
        return;
      }

      _views.RemoveAt(index);
      _owner.Owner?.Invalidate();
    }

    /// <summary>Removes the given cell, if it is one of these.</summary>
    public bool Remove(ListViewSubItem? item) {
      if (this.IndexOf(item) is not (>= 0 and var index))
        return false;

      this.RemoveAt(index);
      return true;
    }

    /// <summary>Removes the first cell keyed <paramref name="key"/>, if any.</summary>
    public void RemoveByKey(string? key) {
      if (this.IndexOfKey(key) is >= 0 and var index)
        this.RemoveAt(index);
    }

    /// <summary>The position of the given cell object, or -1.</summary>
    public int IndexOf(ListViewSubItem? item) {
      if (item is null)
        return -1;

      this.Sync();
      for (var i = 0; i < _views.Count; ++i)
        if (ReferenceEquals(_views[i], item))
          return i;
      return -1;
    }

    /// <summary>Whether the given cell object is one of these.</summary>
    public bool Contains(ListViewSubItem? item) => this.IndexOf(item) >= 0;

    /// <summary>The position of the first cell whose <see cref="ListViewSubItem.Name"/> is <paramref name="key"/> (ignoring case), or -1 for none or an empty key.</summary>
    public int IndexOfKey(string? key) {
      if (string.IsNullOrEmpty(key))
        return -1;

      if (string.Equals(_owner.Name, key, StringComparison.OrdinalIgnoreCase))
        return 0;

      this.Sync();
      for (var i = 1; i < _views.Count; ++i)
        if (_views[i] is { } view && string.Equals(view.Name, key, StringComparison.OrdinalIgnoreCase))
          return i;
      return -1;
    }

    /// <summary>Whether a cell is keyed <paramref name="key"/> (ignoring case).</summary>
    public bool ContainsKey(string? key) => this.IndexOfKey(key) >= 0;

    /// <inheritdoc/>
    public void CopyTo(ListViewSubItem[] array, int arrayIndex) {
      ArgumentNullException.ThrowIfNull(array);
      for (var i = 0; i < this.Count; ++i)
        array[arrayIndex + i] = this[i];
    }

    /// <inheritdoc/>
    public IEnumerator<ListViewSubItem> GetEnumerator() {
      for (var i = 0; i < this.Count; ++i)
        yield return this[i];
    }

    /// <summary>Lets go of a cell object that moves to another place; the text it showed here stays, under a new cell object.</summary>
    private void Release(ListViewSubItem item) {
      if (this.IndexOf(item) is >= 0 and var index)
        _views[index] = null;
    }

    /// <summary>
    /// Keeps one slot per cell after <see cref="SubItems"/> was changed straight, starting the cells after the label
    /// afresh when a text came or went. The label's cell stays, and with it the item's own style.
    /// </summary>
    private void Sync() {
      if (_views.Count == this.Count)
        return;

      var label = _views[0];
      for (var i = 1; i < _views.Count; ++i)
        _views[i]?.DetachAt(i);
      _views.Clear();
      _views.Add(label);
      for (var i = 1; i < this.Count; ++i)
        _views.Add(null);
    }

    /// <summary>The style of cell <paramref name="index"/> if its cell object was made, without making any; for painting.</summary>
    internal CellStyle? StyleAt(int index)
      => index == 0 ? _views[0]?.Style : _views.Count == this.Count && index < _views.Count ? _views[index]?.Style : null;

    void ICollection<ListViewSubItem>.Add(ListViewSubItem item) => this.Add(item);
    IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();
    bool IList.IsFixedSize => false;
    bool ICollection.IsSynchronized => false;
    object ICollection.SyncRoot => this;
    object? IList.this[int index] { get => this[index]; set => this[index] = (ListViewSubItem)value!; }
    int IList.Add(object? value) => this.IndexOf(this.Add((ListViewSubItem)value!));
    bool IList.Contains(object? value) => value is ListViewSubItem item && this.Contains(item);
    int IList.IndexOf(object? value) => value is ListViewSubItem item ? this.IndexOf(item) : -1;
    void IList.Insert(int index, object? value) => this.Insert(index, (ListViewSubItem)value!);
    void IList.Remove(object? value) => this.Remove(value as ListViewSubItem);
    void ICollection.CopyTo(Array array, int index) {
      for (var i = 0; i < this.Count; ++i)
        array.SetValue(this[i], index + i);
    }
  }
}
