using System.Collections.ObjectModel;
using System.Drawing;
using Hawkynt.NativeForms.ComponentModel;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

// The grid's chrome around the rows (the sort toolbar, the commands pane, the help pane's visibility),
// its colours and the row order.
public partial class PropertyGrid {
  private const int _SmallButtonGlyph = 16; // logical px: the toolbar glyph, as WinForms' small images
  private const int _LargeButtonGlyph = 32; // logical px: the glyph under LargeButtons
  private const int _ButtonPad = 3;         // logical px around a toolbar glyph
  private const int _ToolbarPad = 2;        // logical px around the toolbar buttons
  private const int _CommandsPad = 4;       // logical px above and below the command links
  private const int _MaxExpandDepth = 10;   // levels ExpandAllGridItems opens, WinForms' limit
  private const string _CommandSeparator = ", ";

  [Flags]
  private enum Options : byte {
    None = 0,
    HideHelp = 1,
    Toolbar = 2,
    LargeButtons = 4,
    HideCommands = 8,
    ClassicGlyphs = 16,
    FlatToolbar = 32,
  }

  private Options _options;
  private PropertySort _sort = PropertySort.Categorized;
  private PropertyGridAppearance? _look;     // created by the first colour set
  private List<int>? _order;                 // EnsureVisual's scratch: the shown rows in order
  private List<string>? _categories;         // EnsureVisual's scratch: the categories in order
  private CommandCollection? _commands;
  private int _hotCommand = -1;

  // --- Visibility and order ----------------------------------------------------------------------

  /// <summary>Whether the description strip along the bottom is shown. Defaults to <see langword="true"/>.</summary>
  public bool HelpVisible {
    get => (_options & Options.HideHelp) == 0;
    set => this.SetOption(Options.HideHelp, !value);
  }

  /// <summary>
  /// Whether the toolbar along the top is shown: a <em>Categorized</em> and an <em>Alphabetical</em>
  /// button that switch <see cref="PropertySort"/>. Defaults to <see langword="false"/>.
  /// </summary>
  public bool ToolbarVisible {
    get => (_options & Options.Toolbar) != 0;
    set => this.SetOption(Options.Toolbar, value);
  }

  /// <summary>Whether the toolbar buttons are large (32 px glyphs instead of 16 px). Defaults to <see langword="false"/>.</summary>
  public bool LargeButtons {
    get => (_options & Options.LargeButtons) != 0;
    set => this.SetOption(Options.LargeButtons, value);
  }

  /// <summary>
  /// Whether the commands pane is shown when there are <see cref="Commands"/>. Defaults to
  /// <see langword="true"/>.
  /// </summary>
  public bool CommandsVisibleIfAvailable {
    get => (_options & Options.HideCommands) == 0;
    set => this.SetOption(Options.HideCommands, !value);
  }

  /// <summary>Whether the commands pane is shown: <see cref="CommandsVisibleIfAvailable"/> is set and there is a command.</summary>
  [DesignerBrowsable(false)]
  public bool CommandsVisible => this.CommandsVisibleIfAvailable && _commands is { Count: > 0 };

  /// <summary>Whether the commands pane can be shown: there is a command, whatever <see cref="CommandsVisibleIfAvailable"/> says.</summary>
  [DesignerBrowsable(false)]
  public bool CanShowCommands => _commands is { Count: > 0 };

  /// <summary>
  /// Whether the toolbar is drawn flat: the pressed sort button is a flat box framed in the accent colour instead of the platform's
  /// pushed button face. Defaults to <see langword="false"/>.
  /// </summary>
  public bool DrawFlatToolbar {
    get => (_options & Options.FlatToolbar) != 0;
    set => this.SetOption(Options.FlatToolbar, value);
  }

  /// <summary>The picture of the Categorized toolbar button, or <see langword="null"/> for the grid's own glyph.</summary>
  protected virtual IImage? SortByCategoryImage => null;

  /// <summary>The picture of the Alphabetical toolbar button, or <see langword="null"/> for the grid's own glyph.</summary>
  protected virtual IImage? SortByPropertyImage => null;

  /// <summary>
  /// Whether category headers draw the platform's own expand glyph where it has one. Off, they draw the
  /// classic plus/minus box. Defaults to <see langword="true"/>.
  /// </summary>
  public bool CanShowVisualStyleGlyphs {
    get => (_options & Options.ClassicGlyphs) == 0;
    set => this.SetOption(Options.ClassicGlyphs, !value);
  }

  /// <summary>
  /// How the rows are ordered: under category headers or as one list, in the order they were added or
  /// by name. Defaults to <see cref="PropertySort.Categorized"/>. Changing it raises
  /// <see cref="PropertySortChanged"/>; the toolbar buttons change it too.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is not a <see cref="NativeForms.PropertySort"/>.</exception>
  public PropertySort PropertySort {
    get => _sort;
    set {
      if (value is < PropertySort.NoSort or > PropertySort.CategorizedAlphabetical)
        throw new ArgumentOutOfRangeException(nameof(value), value, null);
      if (value == _sort)
        return;

      this.CloseEditor();
      this.EndPickerEdit();
      _sort = value;
      _visualDirty = true;
      this.DeselectIfHidden();
      this.Invalidate();
      this.OnPropertySortChanged(EventArgs.Empty);
    }
  }

  /// <summary>Raised when <see cref="PropertySort"/> changes, from code or from the toolbar.</summary>
  public event EventHandler? PropertySortChanged;

  /// <summary>Raises <see cref="PropertySortChanged"/>.</summary>
  protected virtual void OnPropertySortChanged(EventArgs e) => this.PropertySortChanged?.Invoke(this, e);

  /// <summary>
  /// Expands every category and every row that has rows below it, up to ten levels deep as in WinForms. An object that
  /// leads back to one already open above it stays closed there.
  /// </summary>
  public void ExpandAllGridItems() {
    this.CloseEditor();
    this.EndPickerEdit();
    _collapsed.Clear();
    foreach (var row in _rows)
      row.Items?.ExpandAll(row, _MaxExpandDepth);

    _visualDirty = true;
    this.Invalidate();
  }

  /// <summary>Collapses every category and every row; a selected row inside a category is deselected.</summary>
  public void CollapseAllGridItems() {
    this.CloseEditor();
    this.EndPickerEdit();
    foreach (var row in _rows) {
      row.Items?.CollapseAll();
      if (!_collapsed.Contains(row.Category))
        _collapsed.Add(row.Category);
    }

    _visualDirty = true;
    this.DeselectIfHidden();
    this.Invalidate();
  }

  /// <summary>The links of the commands pane, which shows while there is one and
  /// <see cref="CommandsVisibleIfAvailable"/> is set.</summary>
  [DesignerBrowsable(false)]
  public Collection<PropertyGridCommand> Commands => _commands ??= new(this);

  private void SetOption(Options option, bool on) {
    var next = on ? _options | option : _options & ~option;
    if (next == _options)
      return;

    this.CloseEditor();
    this.EndPickerEdit();
    _options = next;
    this.ClampTop();
    this.Invalidate();
  }

  /// <summary>The commands collection repaints the grid whenever it changes.</summary>
  private sealed class CommandCollection(PropertyGrid owner) : Collection<PropertyGridCommand> {
    protected override void InsertItem(int index, PropertyGridCommand item) {
      ArgumentNullException.ThrowIfNull(item);
      base.InsertItem(index, item);
      owner.OnCommandsChanged();
    }

    protected override void SetItem(int index, PropertyGridCommand item) {
      ArgumentNullException.ThrowIfNull(item);
      base.SetItem(index, item);
      owner.OnCommandsChanged();
    }

    protected override void RemoveItem(int index) {
      base.RemoveItem(index);
      owner.OnCommandsChanged();
    }

    protected override void ClearItems() {
      base.ClearItems();
      owner.OnCommandsChanged();
    }
  }

  private void OnCommandsChanged() {
    this.CloseEditor();
    this.EndPickerEdit();
    _hotCommand = -1;
    this.ClampTop();
    this.Invalidate();
  }

  // --- Colours -----------------------------------------------------------------------------------

  /// <summary>The background of the rows; <see cref="Color.Empty"/> for <see cref="Control.BackColor"/>.</summary>
  public Color ViewBackColor { get => _look?.ViewBackColor ?? Color.Empty; set => this.SetLook(value, static (l, c) => l.ViewBackColor = c); }

  /// <summary>The text of the rows; <see cref="Color.Empty"/> for the theme's text colour.</summary>
  public Color ViewForeColor { get => _look?.ViewForeColor ?? Color.Empty; set => this.SetLook(value, static (l, c) => l.ViewForeColor = c); }

  /// <summary>The frame around the grid; <see cref="Color.Empty"/> for the theme's border.</summary>
  public Color ViewBorderColor { get => _look?.ViewBorderColor ?? Color.Empty; set => this.SetLook(value, static (l, c) => l.ViewBorderColor = c); }

  /// <summary>The category header rows and the name/value splitter; <see cref="Color.Empty"/> for the
  /// theme's header background and border.</summary>
  public Color LineColor { get => _look?.LineColor ?? Color.Empty; set => this.SetLook(value, static (l, c) => l.LineColor = c); }

  /// <summary>The category header text; <see cref="Color.Empty"/> for the theme's header text.</summary>
  public Color CategoryForeColor { get => _look?.CategoryForeColor ?? Color.Empty; set => this.SetLook(value, static (l, c) => l.CategoryForeColor = c); }

  /// <summary>A line above every category header but the first one shown; <see cref="Color.Empty"/> for none.</summary>
  public Color CategorySplitterColor { get => _look?.CategorySplitterColor ?? Color.Empty; set => this.SetLook(value, static (l, c) => l.CategorySplitterColor = c); }

  /// <summary>The value of a read-only row; <see cref="Color.Empty"/> for the theme's disabled text.</summary>
  public Color DisabledItemForeColor { get => _look?.DisabledItemForeColor ?? Color.Empty; set => this.SetLook(value, static (l, c) => l.DisabledItemForeColor = c); }

  /// <summary>The selected row's background while the grid has the focus; <see cref="Color.Empty"/> for the theme's selection.</summary>
  public Color SelectedItemWithFocusBackColor { get => _look?.SelectedItemWithFocusBackColor ?? Color.Empty; set => this.SetLook(value, static (l, c) => l.SelectedItemWithFocusBackColor = c); }

  /// <summary>The selected row's name while the grid has the focus; <see cref="Color.Empty"/> for the theme's selection text.</summary>
  public Color SelectedItemWithFocusForeColor { get => _look?.SelectedItemWithFocusForeColor ?? Color.Empty; set => this.SetLook(value, static (l, c) => l.SelectedItemWithFocusForeColor = c); }

  /// <summary>The description strip's background; <see cref="Color.Empty"/> for the theme's header background.</summary>
  public Color HelpBackColor { get => _look?.HelpBackColor ?? Color.Empty; set => this.SetLook(value, static (l, c) => l.HelpBackColor = c); }

  /// <summary>The description strip's text; <see cref="Color.Empty"/> for the theme's text colours.</summary>
  public Color HelpForeColor { get => _look?.HelpForeColor ?? Color.Empty; set => this.SetLook(value, static (l, c) => l.HelpForeColor = c); }

  /// <summary>The line above the description strip; <see cref="Color.Empty"/> for the theme's border.</summary>
  public Color HelpBorderColor { get => _look?.HelpBorderColor ?? Color.Empty; set => this.SetLook(value, static (l, c) => l.HelpBorderColor = c); }

  /// <summary>The commands pane's background; <see cref="Color.Empty"/> for the theme's header background.</summary>
  public Color CommandsBackColor { get => _look?.CommandsBackColor ?? Color.Empty; set => this.SetLook(value, static (l, c) => l.CommandsBackColor = c); }

  /// <summary>The separators between command links; <see cref="Color.Empty"/> for the theme's text colour.</summary>
  public Color CommandsForeColor { get => _look?.CommandsForeColor ?? Color.Empty; set => this.SetLook(value, static (l, c) => l.CommandsForeColor = c); }

  /// <summary>The line above the commands pane; <see cref="Color.Empty"/> for the theme's border.</summary>
  public Color CommandsBorderColor { get => _look?.CommandsBorderColor ?? Color.Empty; set => this.SetLook(value, static (l, c) => l.CommandsBorderColor = c); }

  /// <summary>A command link; <see cref="Color.Empty"/> for the theme's accent.</summary>
  public Color CommandsLinkColor { get => _look?.CommandsLinkColor ?? Color.Empty; set => this.SetLook(value, static (l, c) => l.CommandsLinkColor = c); }

  /// <summary>The command link under the pointer; <see cref="Color.Empty"/> for <see cref="CommandsLinkColor"/>.</summary>
  public Color CommandsActiveLinkColor { get => _look?.CommandsActiveLinkColor ?? Color.Empty; set => this.SetLook(value, static (l, c) => l.CommandsActiveLinkColor = c); }

  /// <summary>A disabled command link; <see cref="Color.Empty"/> for the theme's disabled text.</summary>
  public Color CommandsDisabledLinkColor { get => _look?.CommandsDisabledLinkColor ?? Color.Empty; set => this.SetLook(value, static (l, c) => l.CommandsDisabledLinkColor = c); }

  private void SetLook(Color value, Action<PropertyGridAppearance, Color> assign) {
    if (_look is null && value.IsEmpty)
      return;

    assign(_look ??= new(), value);
    this.Invalidate();
  }

  // --- Geometry ----------------------------------------------------------------------------------

  /// <summary>The top of the rows: below the toolbar when it is shown.</summary>
  private int GridTop => this.ToolbarVisible ? this.ToolbarButtonSize + (2 * this.LogicalToDevice(_ToolbarPad)) : 0;

  /// <summary>The edge of a square toolbar button.</summary>
  private int ToolbarButtonSize => this.LogicalToDevice((this.LargeButtons ? _LargeButtonGlyph : _SmallButtonGlyph) + (2 * _ButtonPad));

  /// <summary>Toolbar button <paramref name="index"/>: 0 is Categorized, 1 Alphabetical.</summary>
  private Rectangle ToolbarButton(int index) {
    var pad = this.LogicalToDevice(_ToolbarPad);
    var size = this.ToolbarButtonSize;
    return new(pad + (index * (size + pad)), pad, size, size);
  }

  /// <summary>The commands pane's height, or 0 while it is hidden.</summary>
  private int CommandsHeight => this.CommandsVisible ? this.TextLineHeight + (2 * this.LogicalToDevice(_CommandsPad)) : 0;

  // --- Toolbar -----------------------------------------------------------------------------------

  private void PaintToolbar(IGraphics g, ITheme theme) {
    var bottom = this.GridTop;
    g.FillRectangle(theme.ControlBackground, new Rectangle(0, 0, this.Width, bottom));
    g.DrawLine(theme.Border, 0, bottom - 1, this.Width, bottom - 1);

    var categorized = (_sort & PropertySort.Categorized) != 0;
    var categories = this.ToolbarButton(0);
    var names = this.ToolbarButton(1);
    if (categorized)
      this.PaintPressedButton(g, theme, categories);
    else if (_sort == PropertySort.Alphabetical)
      this.PaintPressedButton(g, theme, names);

    var inset = this.LogicalToDevice(_ButtonPad);
    var categoriesGlyph = Rectangle.Inflate(categories, -inset, -inset);
    var namesGlyph = Rectangle.Inflate(names, -inset, -inset);
    if (this.SortByCategoryImage is { } categoryImage)
      IconPlacement.Draw(g, categoryImage, categoriesGlyph);
    else
      PaintCategorizedGlyph(g, theme.ControlText, categoriesGlyph);

    if (this.SortByPropertyImage is { } propertyImage)
      IconPlacement.Draw(g, propertyImage, namesGlyph);
    else
      PaintAlphabeticalGlyph(g, theme.ControlText, namesGlyph);
  }

  /// <summary>The pressed sort button: the platform's pushed face, or a flat highlight under <see cref="DrawFlatToolbar"/>.</summary>
  private void PaintPressedButton(IGraphics g, ITheme theme, Rectangle button) {
    if (!this.DrawFlatToolbar) {
      GlyphRenderer.DrawButtonFace(g, theme, button, true);
      return;
    }

    g.FillRectangle(theme.FieldBackground, button);
    g.DrawRectangle(theme.Accent, new Rectangle(button.X, button.Y, button.Width - 1, button.Height - 1));
  }

  /// <summary>Two groups, each a full-width header line over an indented row line.</summary>
  private static void PaintCategorizedGlyph(IGraphics g, Color color, Rectangle box) {
    var step = Math.Max(2, box.Height / 4);
    var indent = Math.Max(2, box.Width / 4);
    for (var i = 0; i < 4; ++i) {
      var y = box.Top + (i * step) + (step / 2);
      g.DrawLine(color, box.Left + (i % 2 == 0 ? 0 : indent), y, box.Right - 1, y, Math.Max(1, step / 3));
    }
  }

  /// <summary>Four row lines beside a down arrow: a list sorted by name.</summary>
  private static void PaintAlphabeticalGlyph(IGraphics g, Color color, Rectangle box) {
    var step = Math.Max(2, box.Height / 4);
    var arrow = Math.Max(4, box.Width / 3);
    GlyphRenderer.DrawSortArrow(g, color, new Rectangle(box.Left, box.Top, arrow, box.Height), ascending: false);
    for (var i = 0; i < 4; ++i) {
      var y = box.Top + (i * step) + (step / 2);
      g.DrawLine(color, box.Left + arrow + 1, y, box.Right - 1, y, Math.Max(1, step / 3));
    }
  }

  /// <summary>A click on the toolbar: Categorized sorts by category and name, Alphabetical by name alone.</summary>
  private void ClickToolbar(int x, int y) {
    if (this.ToolbarButton(0).Contains(x, y) && (_sort & PropertySort.Categorized) == 0)
      this.PropertySort = PropertySort.CategorizedAlphabetical;
    else if (this.ToolbarButton(1).Contains(x, y) && _sort != PropertySort.Alphabetical)
      this.PropertySort = PropertySort.Alphabetical;
  }

  // --- Commands pane -----------------------------------------------------------------------------

  private void PaintCommands(IGraphics g, ITheme theme, int top) {
    var look = _look;
    var height = this.CommandsHeight;
    g.FillRectangle(Pick(look?.CommandsBackColor, theme.HeaderBackground), new Rectangle(0, top, this.Width, height));
    g.DrawLine(Pick(look?.CommandsBorderColor, theme.Border), 0, top, this.Width, top);

    var link = Pick(look?.CommandsLinkColor, theme.Accent);
    var active = Pick(look?.CommandsActiveLinkColor, link);
    var disabled = Pick(look?.CommandsDisabledLinkColor, theme.DisabledText);
    var separator = Pick(look?.CommandsForeColor, theme.ControlText);
    var font = this.Font;
    var line = this.TextLineHeight;
    var y = top + this.LogicalToDevice(_CommandsPad);
    var x = _CellPad;
    var commands = _commands!;
    for (var i = 0; i < commands.Count; ++i) {
      if (i > 0) {
        var gap = g.MeasureText(_CommandSeparator, font).Width;
        g.DrawText(_CommandSeparator, font, separator, new Rectangle(x, y, gap, line), ContentAlignment.MiddleLeft);
        x += gap;
      }

      var command = commands[i];
      var width = g.MeasureText(command.Text, font).Width;
      var color = !command.Enabled ? disabled : i == _hotCommand ? active : link;
      g.DrawText(command.Text, font, color, new Rectangle(x, y, width, line), ContentAlignment.MiddleLeft);
      x += width;
    }
  }

  /// <summary>The command link at (<paramref name="x"/>, <paramref name="y"/>), or -1.</summary>
  private int CommandAt(int x, int y) {
    if (!this.CommandsVisible || this.Backend is not { } backend)
      return -1;

    var top = this.GridBottom + this.LogicalToDevice(_CommandsPad);
    if (y < top || y >= top + this.TextLineHeight)
      return -1;

    var font = this.Font;
    var left = _CellPad;
    var commands = _commands!;
    for (var i = 0; i < commands.Count; ++i) {
      if (i > 0)
        left += backend.MeasureText(_CommandSeparator, font).Width;

      var width = backend.MeasureText(commands[i].Text, font).Width;
      if (x >= left && x < left + width)
        return i;

      left += width;
    }

    return -1;
  }

  private void ClickCommand(int x, int y) {
    if (this.CommandAt(x, y) is var index and >= 0 && _commands![index] is { Enabled: true } command)
      command.Execute();
  }

  private void TrackHotCommand(int x, int y) {
    var hot = this.CommandAt(x, y);
    if (hot == _hotCommand)
      return;

    _hotCommand = hot;
    this.Invalidate();
  }
}
