using System.Diagnostics.CodeAnalysis;
using System.Drawing;
using Hawkynt.NativeForms.ComponentModel;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

// Owner drawing, drop-down sizing, sorting, the field's flat styles, completion sources and the
// user-only events: the settings most combos leave alone, in one lazily created part, each defaulting
// to what Windows Forms defaults it to.
public partial class ComboBox {
  /// <summary>The state of the rarely changed settings; <see langword="null"/> until one is.</summary>
  private sealed class Extras {
    public DrawMode DrawMode;
    public int? ItemHeight;
    public int DropDownHeight;
    public int DropDownWidth;
    public bool NoIntegralHeight;
    public int MaxLength;
    public bool Sorted;
    public bool Sorting;
    public FlatStyle FlatStyle = FlatStyle.Standard;
    public AutoCompleteSource AutoCompleteSource = AutoCompleteSource.ListItems;
    public AutoCompleteStringCollection? CustomSource;

    /// <summary>The suggestions of a completion source other than the items; the drop-down's rows while set.</summary>
    public List<string>? TextMatches;

    public ItemHeightCache? Heights;
    public bool Measuring;
    public bool Hovered;

    /// <summary>Set while code, not the user, writes the editor, so <see cref="TextUpdate"/> stays quiet.</summary>
    public bool ProgrammaticText;

    public EventHandler<DrawItemEventArgs>? DrawItem;
    public EventHandler<MeasureItemEventArgs>? MeasureItem;
    public EventHandler? SelectionChangeCommitted;
    public EventHandler? TextUpdate;
    public EventHandler? DropDownStyleChanged;
    public DrawItemEventArgs? DrawArgs;
    public MeasureItemEventArgs? MeasureArgs;
  }

  private Extras? _extras;

  private Extras Ensure() => _extras ??= new();

  /// <summary>
  /// Who paints the items: the combo itself (<see cref="DrawMode.Normal"/>), or <see cref="DrawItem"/>
  /// handlers — the drop-down's rows and, in the <see cref="ComboBoxStyle.DropDownList"/> style, the
  /// closed field (<see cref="DrawItemState.ComboBoxEdit"/>) — at one <see cref="ItemHeight"/> or at
  /// heights <see cref="MeasureItem"/> reports per item. A platform combo paints its own, so an
  /// owner-drawn combo keeps the painter.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is not a <see cref="NativeForms.DrawMode"/>.</exception>
  public DrawMode DrawMode {
    get => _extras?.DrawMode ?? DrawMode.Normal;
    set {
      if (!Enum.IsDefined(value))
        throw new ArgumentOutOfRangeException(nameof(value), value, null);
      if (this.DrawMode == value)
        return;

      var extras = this.Ensure();
      extras.DrawMode = value;
      extras.Heights = value == DrawMode.OwnerDrawVariable ? new ItemHeightCache(this.Items.Count) : null;
      this.ReconsiderPromotion();
      this.Invalidate();
    }
  }

  /// <summary>
  /// The height of an owner-drawn row; the starting answer of <see cref="MeasureItem"/> in a
  /// <see cref="DrawMode.OwnerDrawVariable"/> combo. Defaults to the theme row height, which is also
  /// what a <see cref="DrawMode.Normal"/> drop-down's rows always use.
  /// </summary>
  public int ItemHeight {
    get => _extras?.ItemHeight ?? this.Theme.RowHeight;
    set {
      value = Math.Max(1, value);
      if (_extras?.ItemHeight == value)
        return;

      var extras = this.Ensure();
      extras.ItemHeight = value;
      extras.Heights?.Reset(this.Items.Count);
      this.Invalidate();
    }
  }

  /// <summary>Raised for each drop-down row and for the closed field while the combo is owner-drawn.</summary>
  public event EventHandler<DrawItemEventArgs>? DrawItem {
    add => this.Ensure().DrawItem += value;
    remove {
      if (_extras is { } extras)
        extras.DrawItem -= value;
    }
  }

  /// <summary>Raised once per item of a <see cref="DrawMode.OwnerDrawVariable"/> combo to learn its
  /// height; subscribing asks again for every item.</summary>
  public event EventHandler<MeasureItemEventArgs>? MeasureItem {
    add {
      var extras = this.Ensure();
      extras.MeasureItem += value;
      extras.Heights?.Reset(this.Items.Count);
    }
    remove {
      if (_extras is { } extras)
        extras.MeasureItem -= value;
    }
  }

  /// <summary>
  /// Raised when the <em>user</em> picks an item — from the drop-down, with the arrow keys or by typing
  /// its first letter in the closed field — after <see cref="SelectedIndexChanged"/>. Assigning
  /// <see cref="SelectedIndex"/>, <see cref="SelectedItem"/>, <see cref="ListControl.SelectedValue"/> or
  /// <see cref="Text"/> never raises it.
  /// </summary>
  public event EventHandler? SelectionChangeCommitted {
    add => this.Ensure().SelectionChangeCommitted += value;
    remove {
      if (_extras is { } extras)
        extras.SelectionChangeCommitted -= value;
    }
  }

  /// <summary>Raised when the user edits the text of an editable combo, before <see cref="Control.TextChanged"/>;
  /// assigning <see cref="Text"/> or selecting an item does not raise it.</summary>
  public event EventHandler? TextUpdate {
    add => this.Ensure().TextUpdate += value;
    remove {
      if (_extras is { } extras)
        extras.TextUpdate -= value;
    }
  }

  /// <summary>Raised when <see cref="DropDownStyle"/> changes.</summary>
  public event EventHandler? DropDownStyleChanged {
    add => this.Ensure().DropDownStyleChanged += value;
    remove {
      if (_extras is { } extras)
        extras.DropDownStyleChanged -= value;
    }
  }

  /// <summary>
  /// The pixel height of the drop-down; 0 (the default) sizes it to <see cref="MaxDropDownItems"/>
  /// rows instead. It never grows past the rows there are.
  /// </summary>
  public int DropDownHeight {
    get => _extras?.DropDownHeight ?? 0;
    set {
      value = Math.Max(0, value);
      if (value == this.DropDownHeight)
        return;

      this.Ensure().DropDownHeight = value;
      this.ReconsiderPromotion();
      if (_droppedDown)
        this.ResizeDropDown();
    }
  }

  /// <summary>The pixel width of the drop-down; it is never narrower than the field, and 0 (the
  /// default) makes it exactly as wide.</summary>
  public int DropDownWidth {
    get => _extras?.DropDownWidth ?? 0;
    set {
      value = Math.Max(0, value);
      if (value == this.DropDownWidth)
        return;

      this.Ensure().DropDownWidth = value;
      this.ReconsiderPromotion();
      if (_droppedDown)
        this.ResizeDropDown();
    }
  }

  /// <summary>Whether a drop-down sized by <see cref="DropDownHeight"/> shrinks to whole rows (the
  /// default) rather than showing part of the last one.</summary>
  public bool IntegralHeight {
    get => !(_extras?.NoIntegralHeight ?? false);
    set {
      if (value == this.IntegralHeight)
        return;

      this.Ensure().NoIntegralHeight = !value;
      if (_droppedDown)
        this.ResizeDropDown();
    }
  }

  /// <summary>The most characters the user can type into an editable combo; 0 (the default) for no limit.</summary>
  public int MaxLength {
    get => _extras?.MaxLength ?? 0;
    set {
      value = Math.Max(0, value);
      if (value == this.MaxLength)
        return;

      this.Ensure().MaxLength = value;
      if (_editor is { } editor)
        editor.MaxLength = value;
    }
  }

  /// <summary>
  /// Whether the items are kept in culture order by their display text: turning it on sorts them, and
  /// while it is on every added or replaced item moves to its place. The selection follows its item.
  /// </summary>
  public bool Sorted {
    get => _extras?.Sorted ?? false;
    set {
      if (value == this.Sorted)
        return;

      this.Ensure().Sorted = value;
      if (value)
        this.SortItems();
    }
  }

  /// <summary>
  /// How the closed field is drawn: <see cref="FlatStyle.Standard"/> and <see cref="FlatStyle.System"/>
  /// (the platform's own combo when it can be promoted) show the theme's field; <see cref="FlatStyle.Flat"/>
  /// sets the arrow off in a flat button-coloured box; <see cref="FlatStyle.Popup"/> is flat until the
  /// pointer is over it or it has the focus.
  /// </summary>
  public FlatStyle FlatStyle {
    get => _extras?.FlatStyle ?? FlatStyle.Standard;
    set {
      if (value == this.FlatStyle)
        return;

      this.Ensure().FlatStyle = value;
      this.ReconsiderPromotion();
      this.Invalidate();
    }
  }

  /// <summary>
  /// Where <see cref="AutoCompleteMode"/> takes its candidates from: the items (the default), the
  /// strings of <see cref="AutoCompleteCustomSource"/>, the file system, or nowhere. Unlike Windows
  /// Forms, whose default is <see cref="AutoCompleteSource.None"/>, a mode alone completes against the
  /// items.
  /// </summary>
  public AutoCompleteSource AutoCompleteSource {
    get => _extras?.AutoCompleteSource ?? AutoCompleteSource.ListItems;
    set {
      if (value == this.AutoCompleteSource)
        return;

      this.Ensure().AutoCompleteSource = value;
      this.ClearSuggestions();
    }
  }

  /// <summary>
  /// The strings an <see cref="AutoCompleteSource.CustomSource"/> completion offers. Assigning a collection makes the
  /// combo complete from it; assigning <see langword="null"/> leaves an empty one.
  /// </summary>
  /// <remarks>The designer edits the strings in place, so the property is not one it assigns.</remarks>
  [AllowNull]
  [DesignerBrowsable(false)]
  public AutoCompleteStringCollection AutoCompleteCustomSource {
    get => this.Ensure().CustomSource ??= new();
    set {
      if (ReferenceEquals(value, _extras?.CustomSource))
        return;

      this.Ensure().CustomSource = value;
      this.ClearSuggestions();
    }
  }

  /// <summary>Raises <see cref="DrawItem"/>.</summary>
  protected virtual void OnDrawItem(DrawItemEventArgs e) => _extras?.DrawItem?.Invoke(this, e);

  /// <summary>Raises <see cref="MeasureItem"/>.</summary>
  protected virtual void OnMeasureItem(MeasureItemEventArgs e) => _extras?.MeasureItem?.Invoke(this, e);

  /// <summary>Raises <see cref="SelectionChangeCommitted"/>.</summary>
  protected virtual void OnSelectionChangeCommitted(EventArgs e) => _extras?.SelectionChangeCommitted?.Invoke(this, e);

  /// <summary>Raises <see cref="TextUpdate"/>.</summary>
  protected virtual void OnTextUpdate(EventArgs e) => _extras?.TextUpdate?.Invoke(this, e);

  /// <summary>Raises <see cref="DropDownStyleChanged"/>.</summary>
  protected virtual void OnDropDownStyleChanged(EventArgs e) => _extras?.DropDownStyleChanged?.Invoke(this, e);

  /// <summary>Whether <see cref="DrawItem"/> paints the items.</summary>
  private bool IsOwnerDrawn => this.DrawMode != DrawMode.Normal;

  /// <summary>The settings a platform combo shows as well; any other value keeps the painter.</summary>
  private bool AppearanceIsNativeEligible
      => _extras is not { } extras
      || (extras.DrawMode == DrawMode.Normal
          && extras.FlatStyle is FlatStyle.Standard or FlatStyle.System
          && extras.DropDownHeight == 0
          && extras.DropDownWidth == 0);

  /// <summary>Selects an item because the user picked it, raising <see cref="SelectionChangeCommitted"/>
  /// after <see cref="SelectedIndexChanged"/> when the selection actually moved.</summary>
  private void SelectByUser(int index) {
    var before = _selectedIndex;
    this.SelectedIndex = index;
    if (_selectedIndex != before)
      this.OnSelectionChangeCommitted(EventArgs.Empty);
  }

  // --- Rows of the drop-down ---------------------------------------------------------------------

  /// <summary>The height of a drop-down row: measured or <see cref="ItemHeight"/> when owner-drawn,
  /// the theme's row height otherwise and for suggestions that are not items.</summary>
  private int PopupRowHeight(int row) {
    if (!this.IsOwnerDrawn || _extras!.TextMatches is not null)
      return this.Theme.RowHeight;

    return _extras.Heights is { } heights ? heights.Get(this.ItemIndexAt(row), this.ItemHeight) : this.ItemHeight;
  }

  /// <summary>The drop-down's size for the rows it has now: <see cref="DropDownHeight"/> or
  /// <see cref="MaxDropDownItems"/> rows high, at least as wide as the field.</summary>
  private Size PopupSizeFor() {
    var rows = this.RowCount;
    var limit = this.DropDownHeight;
    var height = 0;
    if (limit > 0) {
      var row = 0;
      while (row < rows && height + this.PopupRowHeight(row) <= limit)
        height += this.PopupRowHeight(row++);

      if (row < rows && (!this.IntegralHeight || row == 0))
        height = limit; // a partial last row, or one row taller than the whole drop-down
    } else
      for (var row = 0; row < Math.Min(rows, this.MaxDropDownItems); ++row)
        height += this.PopupRowHeight(row);

    if (height == 0)
      height = this.Theme.RowHeight;

    return new(Math.Max(this.Width, this.DropDownWidth), height);
  }

  /// <summary>How many whole rows fit in the drop-down below <paramref name="top"/>; at least one.</summary>
  private int PopupRowsFitting(int top) {
    var used = 0;
    var rows = 0;
    for (var row = top; row < this.RowCount && used + this.PopupRowHeight(row) <= _popupSize.Height; ++row) {
      used += this.PopupRowHeight(row);
      ++rows;
    }

    return Math.Max(1, rows);
  }

  /// <summary>The highest top row that still fills the drop-down.</summary>
  private int PopupMaxTop() {
    var used = 0;
    var top = this.RowCount;
    while (top > 0 && used + this.PopupRowHeight(top - 1) <= _popupSize.Height) {
      used += this.PopupRowHeight(top - 1);
      --top;
    }

    return Math.Min(top, Math.Max(0, this.RowCount - 1));
  }

  /// <summary>The row at a y coordinate of the drop-down, or -1 below the last.</summary>
  private int PopupRowAt(int y) {
    var bottom = 0;
    for (var row = _popupTopIndex; row < this.RowCount; ++row) {
      bottom += this.PopupRowHeight(row);
      if (y < bottom)
        return row;
    }

    return -1;
  }

  /// <summary>Asks <see cref="MeasureItem"/> for every unmeasured item, on the drop-down's surface or,
  /// outside a paint, on a one-pixel off-screen surface of the backend's.</summary>
  private void EnsureMeasured(IGraphics? graphics) {
    if (_extras is not { Heights: { HasUnmeasured: true } heights, Measuring: false } extras)
      return;

    IBitmapSurface? surface = null;
    if (graphics is null) {
      if (this.Backend is not { } backend)
        return;

      try {
        surface = backend.CreateBitmapSurface(1, 1, this.BackColor);
      } catch (NotSupportedException) {
        return;
      }

      graphics = surface.Graphics;
    }

    extras.Measuring = true;
    var args = extras.MeasureArgs ??= new();
    var width = Math.Max(this.Width, this.DropDownWidth);
    try {
      for (var i = 0; i < this.Items.Count; ++i)
        if (!heights.IsMeasured(i)) {
          this.OnMeasureItem(args.Reset(graphics, i, this.ItemHeight, width));
          heights.Set(i, args.ItemHeight);
        }
    } finally {
      args.Release();
      extras.Measuring = false;
      surface?.Dispose();
    }
  }

  /// <summary>Paints one item through <see cref="DrawItem"/>, clipped to its bounds.</summary>
  private void PaintOwnerItem(IGraphics g, ITheme theme, int index, Rectangle bounds, DrawItemState state) {
    var selected = (state & DrawItemState.Selected) != 0;
    if (!this.Enabled)
      state |= DrawItemState.Disabled;

    var fore = selected ? theme.SelectionText : this.Enabled ? this.ForeColor : theme.DisabledText;
    var back = selected ? theme.SelectionBackground : this.BackColor;
    var args = this.Ensure().DrawArgs ??= new();
    g.PushClip(bounds);
    try {
      this.OnDrawItem(args.Reset(g, theme, index, bounds, state, this.Font, fore, back));
    } finally {
      g.PopClip();
      args.Release();
    }
  }

  /// <summary>Whether the field is drawn flat right now, which <see cref="FlatStyle.Popup"/> is only
  /// while neither the pointer nor the focus is on it.</summary>
  private bool DrawsFlat
      => this.FlatStyle switch {
        FlatStyle.Flat => true,
        FlatStyle.Popup => !(_extras!.Hovered || _focused),
        _ => false,
      };

  /// <inheritdoc/>
  protected override void OnMouseMove(MouseEventArgs e) {
    base.OnMouseMove(e);
    if (this.FlatStyle != FlatStyle.Popup || _extras!.Hovered)
      return;

    _extras.Hovered = true;
    this.Invalidate();
  }

  /// <inheritdoc/>
  protected override void OnMouseLeave(EventArgs e) {
    base.OnMouseLeave(e);
    if (_extras is not { Hovered: true } extras)
      return;

    extras.Hovered = false;
    this.Invalidate();
  }

  // --- Sorting -----------------------------------------------------------------------------------

  /// <summary>Sorts the items in place, then re-sends a promoted combo's copy once.</summary>
  private void SortItems() {
    var extras = this.Ensure();
    extras.Sorting = true;
    try {
      ItemSorting.SortAll(this.Items, this.DisplaySelector);
    } finally {
      extras.Sorting = false;
    }

    if (_native is { } peer)
      this.PushNativeItems(peer);

    this.Invalidate();
  }

  /// <summary>Puts a newly added or replaced item where <see cref="Sorted"/> wants it.</summary>
  private void PlaceSorted(ListChangedEventArgs e) {
    if (_extras is not { Sorted: true, Sorting: false })
      return;

    if (e.ChangeType is ListChangeType.Added or ListChangeType.Replaced)
      ItemSorting.Place(this.Items, e.Index, this.DisplaySelector);
    else if (e.ChangeType == ListChangeType.Reset && this.Items.Count > 1)
      this.SortItems(); // a whole new set of items, as a rebound data source brings
  }

  // --- Completion sources ------------------------------------------------------------------------

  /// <summary>The most suggestions a file-system source lists, so a huge folder does not stall typing.</summary>
  private const int _MaxFileSuggestions = 200;

  /// <summary>The candidates of a source other than the items that start with <paramref name="prefix"/>.</summary>
  private List<string> CollectTextCandidates(string prefix) {
    var matches = new List<string>();
    switch (this.AutoCompleteSource) {
      case AutoCompleteSource.CustomSource:
        if (_extras?.CustomSource is { } custom)
          foreach (var candidate in custom)
            if (candidate is not null && candidate.StartsWith(prefix, StringComparison.CurrentCultureIgnoreCase))
              matches.Add(candidate);
        break;

      case AutoCompleteSource.FileSystem:
      case AutoCompleteSource.FileSystemDirectories:
        CollectPaths(prefix, this.AutoCompleteSource == AutoCompleteSource.FileSystemDirectories, matches);
        break;
    }

    return matches;
  }

  /// <summary>The entries of the folder a typed path names whose names continue it.</summary>
  private static void CollectPaths(string typed, bool directoriesOnly, List<string> matches) {
    try {
      var endsInSeparator = typed.EndsWith(Path.DirectorySeparatorChar) || typed.EndsWith(Path.AltDirectorySeparatorChar);
      var folder = endsInSeparator ? typed : Path.GetDirectoryName(typed);
      if (string.IsNullOrEmpty(folder) || !Path.IsPathRooted(folder) || !Directory.Exists(folder))
        return;

      var name = endsInSeparator ? string.Empty : Path.GetFileName(typed);
      var entries = directoriesOnly ? Directory.EnumerateDirectories(folder) : Directory.EnumerateFileSystemEntries(folder);
      foreach (var entry in entries) {
        if (!Path.GetFileName(entry).StartsWith(name, StringComparison.OrdinalIgnoreCase))
          continue;

        // Keep what the user typed as the prefix, so the completion extends their text exactly.
        matches.Add(typed[..(typed.Length - name.Length)] + Path.GetFileName(entry));
        if (matches.Count >= _MaxFileSuggestions)
          break;
      }

      matches.Sort(StringComparer.CurrentCultureIgnoreCase);
    } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or System.Security.SecurityException) {
      matches.Clear();
    }
  }

  /// <summary>Commits a suggestion that is not an item: the field takes its text, and the item with
  /// exactly that text, if there is one, becomes the selection.</summary>
  private void CommitText(string text) {
    this.CloseDropDown();
    _extras!.TextMatches = null;
    if (_editor is { } editor) {
      _autoCompleting = true;
      try {
        editor.Text = text;
        editor.Select(text.Length, 0);
      } finally {
        _autoCompleting = false;
      }

      _typedText = text;
    }

    for (var i = 0; i < this.Items.Count; ++i)
      if (string.Equals(this.DisplaySelector(this.Items[i]), text, StringComparison.CurrentCulture)) {
        this.SelectByUser(i);
        break;
      }

    this.OnTextChanged(EventArgs.Empty);
  }
}
