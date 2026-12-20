using System.Drawing;
using System.Globalization;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>
/// A drop-down for choosing a language: every culture the runtime knows, each row showing its flag, its
/// English name, its native name and its code, with an RTL badge on right-to-left languages and a globe
/// for a language without a region. Typing filters the list across all three names. With
/// <see cref="MultiSelect"/> the rows carry check boxes, for "add languages" dialogs.
/// </summary>
/// <remarks>
/// <para>
/// Flags come from <see cref="Flags"/>, an <see cref="ImageList"/> keyed by lower-case region code. The
/// optional <c>Hawkynt.NativeForms.Flags</c> package ships one (<c>FlagImages.CreateImageList()</c>);
/// without it every row shows the globe. Emoji regional-indicator flags are not used: Windows fonts
/// draw them as letter pairs.
/// </para>
/// <para>
/// Under <c>InvariantGlobalization</c> the runtime has no culture data; the picker then lists culture codes
/// only (<see cref="CultureEntry.GetCultures(CultureTypes)"/>) instead of failing.
/// </para>
/// <para>
/// Keyboard: Down, Alt+Down, F4, Enter or typing opens the list; while open, typing filters, Backspace
/// edits the search, Up/Down/Page Up/Page Down/Home/End move, Enter chooses (toggles in multi-select,
/// where Space toggles too) and Escape closes.
/// </para>
/// </remarks>
[DesignerCategory("Selectors")]
public class CulturePicker : OwnerDrawnControl {
  private const int _Padding = 6;
  private const int _FlagSize = 16;
  private const int _ArrowWidth = 18;

  private IReadOnlyList<CultureEntry>? _systemCultures;
  private readonly List<CultureEntry> _filtered = [];
  private readonly List<CultureEntry> _checked = [];
  private bool _filterValid;
  private string _search = string.Empty;
  private string _checkedCaption = string.Empty;
  private int _highlight = -1;
  private int _top;
  private IPopupPeer? _popup;
  private bool _open;

  /// <summary>The flags, keyed by lower-case region code (<c>de</c>, <c>us</c>); <see langword="null"/> shows
  /// the globe on every row.</summary>
  public ImageList? Flags {
    get => field;
    set {
      field = value;
      this.InvalidateAll();
    }
  }

  /// <summary>Which runtime cultures are listed while <see cref="AvailableCultures"/> is not set. Defaults to
  /// neutral and specific cultures.</summary>
  public CultureTypes CultureTypes {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      _systemCultures = null;
      this.FilterChanged();
    }
  } = CultureTypes.NeutralCultures | CultureTypes.SpecificCultures;

  /// <summary>The cultures to offer instead of the runtime's, such as the languages an application ships;
  /// <see langword="null"/> (the default) for every culture the runtime knows.</summary>
  public IReadOnlyList<CultureEntry>? AvailableCultures {
    get => field;
    set {
      field = value;
      this.FilterChanged();
    }
  }

  /// <summary>A filter over the offered cultures, such as "specific cultures only" or "not yet added";
  /// <see langword="null"/> for none.</summary>
  public Func<CultureEntry, bool>? Cultures {
    get => field;
    set {
      field = value;
      this.FilterChanged();
    }
  }

  /// <summary>Whether rows carry check boxes and several cultures can be chosen (<see cref="CheckedCultures"/>).</summary>
  public bool MultiSelect {
    get => field;
    set {
      field = value;
      this.InvalidateAll();
    }
  }

  /// <summary>The text shown while nothing is chosen. Defaults to "Select a language".</summary>
  public string PlaceholderText { get; set; } = "Select a language";

  /// <summary>The hint on the search line of the open list before anything is typed. Defaults to "Type to search".</summary>
  public string SearchPlaceholderText { get; set; } = "Type to search";

  /// <summary>How many rows the list shows before it scrolls. Defaults to 12.</summary>
  public int MaxDropDownRows { get; set; } = 12;

  /// <summary>The chosen culture in single-select mode, or <see langword="null"/>.</summary>
  public CultureEntry? SelectedCulture {
    get => field;
    set {
      if (ReferenceEquals(field, value))
        return;

      field = value;
      this.Invalidate();
      this.OnSelectedCultureChanged(EventArgs.Empty);
    }
  }

  /// <summary>Selects the culture with the given code from the offered list; returns whether it was found.</summary>
  public bool SelectCulture(string name) {
    var all = this.Source;
    for (var i = 0; i < all.Count; ++i)
      if (string.Equals(all[i].Name, name, StringComparison.OrdinalIgnoreCase)) {
        this.SelectedCulture = all[i];
        return true;
      }

    return false;
  }

  /// <summary>Raised after <see cref="SelectedCulture"/> changes.</summary>
  public event EventHandler? SelectedCultureChanged;

  /// <summary>Raises <see cref="SelectedCultureChanged"/>.</summary>
  protected virtual void OnSelectedCultureChanged(EventArgs e) => this.SelectedCultureChanged?.Invoke(this, e);

  /// <summary>The checked cultures in multi-select mode, in the order they were checked.</summary>
  public IReadOnlyList<CultureEntry> CheckedCultures => _checked;

  /// <summary>Raised after <see cref="CheckedCultures"/> changes.</summary>
  public event EventHandler? CheckedCulturesChanged;

  /// <summary>Checks or unchecks a culture.</summary>
  public void SetChecked(CultureEntry culture, bool isChecked) {
    ArgumentNullException.ThrowIfNull(culture);
    if (this.IsChecked(culture) == isChecked)
      return;

    if (isChecked)
      _checked.Add(culture);
    else
      _checked.Remove(culture);

    _checkedCaption = string.Empty;
    this.InvalidateAll();
    this.CheckedCulturesChanged?.Invoke(this, EventArgs.Empty);
  }

  /// <summary>Whether a culture is checked.</summary>
  public bool IsChecked(CultureEntry culture) => _checked.Contains(culture);

  /// <summary>The search typed while the list is open; setting it filters the list.</summary>
  public string SearchText {
    get => _search;
    set {
      value ??= string.Empty;
      if (_search == value)
        return;

      _search = value;
      this.FilterChanged();
    }
  }

  /// <summary>The offered cultures that pass <see cref="Cultures"/> and match <see cref="SearchText"/>.</summary>
  public IReadOnlyList<CultureEntry> FilteredCultures {
    get {
      this.EnsureFiltered();
      return _filtered;
    }
  }

  /// <summary>Whether the list is open.</summary>
  public bool DroppedDown => _open;

  /// <summary>The highlighted row of the open list, or -1.</summary>
  internal int HighlightIndex => _highlight;

  /// <inheritdoc/>
  protected override bool Focusable => true;

  /// <summary>The pixel height of one list row.</summary>
  internal int RowHeight => Math.Max(this.Theme.RowHeight, this.LogicalToDevice(_FlagSize) + 6);

  private IReadOnlyList<CultureEntry> Source => this.AvailableCultures ?? (_systemCultures ??= CultureEntry.GetCultures(this.CultureTypes));

  private void FilterChanged() {
    _filterValid = false;
    _highlight = -1;
    _top = 0;
    this.InvalidateAll();
    if (_open)
      this.ResizePopup();
  }

  private void EnsureFiltered() {
    if (_filterValid)
      return;

    _filterValid = true;
    _filtered.Clear();
    var all = this.Source;
    var filter = this.Cultures;
    for (var i = 0; i < all.Count; ++i) {
      var entry = all[i];
      if ((filter is null || filter(entry)) && entry.Matches(_search))
        _filtered.Add(entry);
    }

    if (_filtered.Count > 0 && _highlight < 0)
      _highlight = this.SelectedCulture is { } selected && _filtered.IndexOf(selected) is >= 0 and var at ? at : 0;
  }

  private void InvalidateAll() {
    this.Invalidate();
    _popup?.InvalidateAll();
  }

  // --- Opening and closing ----------------------------------------------------------------------

  /// <summary>Opens the list below the control. A no-op before realization or while open.</summary>
  public void ShowDropDown() {
    if (_open || this.Backend is not { } backend || !this.Enabled)
      return;

    var popup = _popup ??= this.CreatePopup(backend);
    _open = true;
    this.EnsureFiltered();
    this.ScrollIntoView();
    popup.ShowAt(this.PointToScreen(new Point(0, this.Height)), this.PopupSize());
    this.Invalidate();
  }

  /// <summary>Closes the list and clears the search.</summary>
  public void CloseDropDown() {
    if (!_open)
      return;

    _open = false;
    _popup?.Hide();
    this.SearchText = string.Empty;
    this.Invalidate();
  }

  private IPopupPeer CreatePopup(IPlatformBackend backend) {
    var popup = backend.CreatePopup(this.OwnerWindowPeer);
    popup.LightDismiss = true;
    popup.Paint += (_, e) => this.PaintList(e.Graphics);
    popup.MouseDown += (_, e) => this.OnListMouseDown(e);
    popup.MouseMove += (_, e) => this.OnListMouseMove(e);
    popup.MouseWheel += (_, e) => this.Scroll(e.Delta > 0 ? -3 : 3);
    popup.KeyDown += (_, e) => this.HandleKey(e);
    popup.KeyPress += (_, e) => this.HandleChar(e.KeyChar);
    popup.Dismissed += (_, _) => {
      if (_open)
        this.CloseDropDown();
    };
    return popup;
  }

  private int VisibleRows => Math.Max(1, Math.Min(this.MaxDropDownRows, Math.Max(1, _filtered.Count)));

  private Size PopupSize() => new(Math.Max(this.Width, this.LogicalToDevice(360)), (this.VisibleRows + 1) * this.RowHeight + 2);

  private void ResizePopup() {
    this.EnsureFiltered();
    _popup?.Resize(this.PopupSize());
  }

  /// <inheritdoc/>
  private protected override void OnUnrealized() {
    _open = false;
    _popup?.Dispose();
    _popup = null;
    base.OnUnrealized();
  }

  // --- Input ------------------------------------------------------------------------------------

  /// <inheritdoc/>
  protected override bool IsInputKey(Keys keyData)
      => keyData is Keys.Down or Keys.Up or Keys.Enter or Keys.Space or Keys.Escape or Keys.Back or Keys.PageUp or Keys.PageDown or Keys.Home or Keys.End or Keys.F4 or (Keys.Down | Keys.Alt);

  /// <inheritdoc/>
  protected override void OnKeyDown(KeyEventArgs e) => this.HandleKey(e);

  /// <inheritdoc/>
  protected override void OnKeyPress(KeyPressEventArgs e) => this.HandleChar(e.KeyChar);

  private void HandleKey(KeyEventArgs e) {
    if (!this.Enabled)
      return;

    if (!_open) {
      if (e.KeyCode is Keys.Down or Keys.F4 or Keys.Enter || (e.KeyCode == Keys.Space && !this.MultiSelect)) {
        this.ShowDropDown();
        e.Handled = true;
      }

      return;
    }

    var page = this.VisibleRows;
    switch (e.KeyCode) {
      case Keys.Escape or Keys.F4:
        this.CloseDropDown();
        break;
      case Keys.Up:
        this.MoveHighlight(-1);
        break;
      case Keys.Down:
        this.MoveHighlight(1);
        break;
      case Keys.PageUp:
        this.MoveHighlight(-page);
        break;
      case Keys.PageDown:
        this.MoveHighlight(page);
        break;
      case Keys.Home:
        this.MoveHighlight(-_filtered.Count);
        break;
      case Keys.End:
        this.MoveHighlight(_filtered.Count);
        break;
      case Keys.Enter:
        this.Choose(_highlight);
        break;
      case Keys.Space when this.MultiSelect:
        this.Choose(_highlight);
        break;
      case Keys.Back:
        if (_search.Length > 0)
          this.SearchText = _search[..^1];
        break;
      default:
        return;
    }

    e.Handled = true;
  }

  private void HandleChar(char c) {
    if (!this.Enabled || char.IsControl(c) || (c == ' ' && (this.MultiSelect || !_open)))
      return;

    if (!_open)
      this.ShowDropDown();

    this.SearchText = _search + c;
  }

  private void MoveHighlight(int step) {
    this.EnsureFiltered();
    if (_filtered.Count == 0)
      return;

    _highlight = Math.Clamp(_highlight + step, 0, _filtered.Count - 1);
    this.ScrollIntoView();
    _popup?.InvalidateAll();
  }

  private void ScrollIntoView() {
    var rows = this.VisibleRows;
    if (_highlight < _top)
      _top = _highlight;
    else if (_highlight >= _top + rows)
      _top = _highlight - rows + 1;

    _top = Math.Clamp(_top, 0, Math.Max(0, _filtered.Count - rows));
  }

  private void Scroll(int rows) {
    _top = Math.Clamp(_top + rows, 0, Math.Max(0, _filtered.Count - this.VisibleRows));
    _popup?.InvalidateAll();
  }

  /// <summary>Chooses filtered row <paramref name="index"/>: selects and closes, or toggles in multi-select.</summary>
  private void Choose(int index) {
    if (index < 0 || index >= _filtered.Count)
      return;

    var entry = _filtered[index];
    if (this.MultiSelect) {
      _highlight = index;
      this.SetChecked(entry, !this.IsChecked(entry));
      return;
    }

    this.SelectedCulture = entry;
    this.CloseDropDown();
  }

  private int RowAt(int y) {
    var row = (y / this.RowHeight) - 1; // the first row is the search line
    if (row < 0)
      return -1;

    var index = _top + row;
    return index < _filtered.Count ? index : -1;
  }

  private void OnListMouseDown(MouseEventArgs e) {
    if (e.Button != MouseButtons.Left)
      return;

    var index = this.RowAt(e.Y);
    if (index >= 0)
      this.Choose(index);
  }

  private void OnListMouseMove(MouseEventArgs e) {
    var index = this.RowAt(e.Y);
    if (index < 0 || index == _highlight)
      return;

    _highlight = index;
    _popup?.InvalidateAll();
  }

  /// <inheritdoc/>
  protected override void OnMouseDown(MouseEventArgs e) {
    this.Focus();
    if (e.Button != MouseButtons.Left || !this.Enabled)
      return;

    if (_open)
      this.CloseDropDown();
    else
      this.ShowDropDown();
  }

  // --- Painting ---------------------------------------------------------------------------------

  /// <inheritdoc/>
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics;
    var theme = this.Theme;
    var bounds = new Rectangle(0, 0, this.Width, this.Height);
    var enabled = this.Enabled;
    g.FillRectangle(enabled ? theme.FieldBackground : theme.ControlBackground, bounds);
    g.DrawRectangle(this.Focused ? theme.Accent : theme.Border, new Rectangle(0, 0, this.Width - 1, this.Height - 1));

    var arrow = this.LogicalToDevice(_ArrowWidth);
    GlyphRenderer.DrawComboArrow(g, enabled ? theme.ControlText : theme.DisabledText, new Rectangle(this.Width - arrow, 0, arrow, this.Height), enabled);
    var content = new Rectangle(0, 0, Math.Max(0, this.Width - arrow), this.Height);
    var font = theme.DefaultFont;

    if (this.MultiSelect) {
      var caption = _checked.Count == 0 ? this.PlaceholderText : this.CheckedCaption();
      var padding = this.LogicalToDevice(_Padding);
      g.DrawText(caption, font, _checked.Count == 0 || !enabled ? theme.DisabledText : theme.ControlText,
          new Rectangle(padding, 0, Math.Max(0, content.Width - (2 * padding)), this.Height), ContentAlignment.MiddleLeft);
      return;
    }

    if (this.SelectedCulture is { } selected)
      this.PaintEntry(g, theme, selected, content, enabled ? theme.ControlText : theme.DisabledText, theme.DisabledText, check: null);
    else {
      var padding = this.LogicalToDevice(_Padding);
      g.DrawText(this.PlaceholderText, font, theme.DisabledText, new Rectangle(padding, 0, Math.Max(0, content.Width - (2 * padding)), this.Height), ContentAlignment.MiddleLeft);
    }
  }

  /// <summary>The checked codes joined, rebuilt only when the checked set changes.</summary>
  private string CheckedCaption() {
    if (_checkedCaption.Length > 0)
      return _checkedCaption;

    var names = new string[_checked.Count];
    for (var i = 0; i < names.Length; ++i)
      names[i] = _checked[i].Name;

    return _checkedCaption = string.Join(", ", names);
  }

  private void PaintList(IGraphics g) {
    var theme = this.Theme;
    var font = theme.DefaultFont;
    this.EnsureFiltered();
    var size = this.PopupSize();
    var rowHeight = this.RowHeight;
    var padding = this.LogicalToDevice(_Padding);
    g.FillRectangle(theme.FieldBackground, new Rectangle(Point.Empty, size));
    g.DrawRectangle(theme.Border, new Rectangle(0, 0, size.Width - 1, size.Height - 1));

    // The search line: what has been typed so far, over a rule.
    var search = new Rectangle(1, 1, size.Width - 2, rowHeight);
    g.FillRectangle(theme.ControlBackground, search);
    g.DrawText(_search.Length == 0 ? this.SearchPlaceholderText : _search, font, _search.Length == 0 ? theme.DisabledText : theme.ControlText,
        new Rectangle(padding, search.Y, Math.Max(0, search.Width - (2 * padding)), rowHeight), ContentAlignment.MiddleLeft);
    g.DrawLine(theme.Border, 1, rowHeight, size.Width - 2, rowHeight);

    var rows = this.VisibleRows;
    for (var r = 0; r < rows; ++r) {
      var index = _top + r;
      if (index >= _filtered.Count)
        break;

      var entry = _filtered[index];
      var row = new Rectangle(1, ((r + 1) * rowHeight) + 1, size.Width - 2, rowHeight);
      var highlighted = index == _highlight;
      if (highlighted)
        GlyphRenderer.FillSelection(g, theme, row);

      var text = highlighted ? theme.SelectionText : theme.ControlText;
      var secondary = highlighted ? theme.SelectionText : theme.DisabledText;
      bool? check = this.MultiSelect ? this.IsChecked(entry) : null;
      this.PaintEntry(g, theme, entry, row, text, secondary, check);
    }
  }

  /// <summary>One culture: [check box] flag or globe, English name, native name, RTL badge, code.</summary>
  private void PaintEntry(IGraphics g, ITheme theme, CultureEntry entry, Rectangle row, Color text, Color secondary, bool? check) {
    var font = theme.DefaultFont;
    var padding = this.LogicalToDevice(_Padding);
    var x = row.X + padding;
    if (check is { } isChecked) {
      var box = this.LogicalToDevice(GlyphRenderer.CheckBoxSize);
      GlyphRenderer.DrawCheckBox(g, theme, new Rectangle(x, row.Y + ((row.Height - box) / 2), box, box), isChecked, this.Enabled);
      x += box + padding;
    }

    var flag = this.LogicalToDevice(_FlagSize);
    var flagBounds = new Rectangle(x, row.Y + ((row.Height - flag) / 2), flag, flag);
    if (entry.Region is { } region && this.Flags is { } flags && this.Backend is { } backend && flags.IndexOfKey(region) is >= 0 and var image)
      flags.Draw(g, backend, theme, image, flagBounds);
    else
      PaintGlobe(g, secondary, flagBounds);

    x += flag + padding;

    // The code sits at the right edge, the RTL badge just before it; the names share what is left.
    var codeWidth = g.MeasureText(entry.Name, font).Width;
    var right = row.Right - padding;
    g.DrawText(entry.Name, font, secondary, new Rectangle(right - codeWidth, row.Y, codeWidth, row.Height), ContentAlignment.MiddleRight);
    right -= codeWidth + padding;
    if (entry.IsRightToLeft) {
      var badgeWidth = g.MeasureText("RTL", font).Width + padding;
      var badge = new Rectangle(right - badgeWidth, row.Y + 3, badgeWidth, Math.Max(0, row.Height - 6));
      g.DrawRoundedRectangle(secondary, badge, 3);
      g.DrawText("RTL", font, secondary, badge, ContentAlignment.MiddleCenter);
      right -= badgeWidth + padding;
    }

    var nameWidth = Math.Max(0, right - x);
    var englishWidth = Math.Min(nameWidth, g.MeasureText(entry.EnglishName, font).Width);
    g.DrawText(entry.EnglishName, font, text, new Rectangle(x, row.Y, englishWidth, row.Height), ContentAlignment.MiddleLeft);
    if (!ReferenceEquals(entry.NativeName, entry.EnglishName) && entry.NativeName != entry.EnglishName) {
      var nativeX = x + englishWidth + padding;
      if (nativeX < right)
        g.DrawText(entry.NativeName, font, secondary, new Rectangle(nativeX, row.Y, right - nativeX, row.Height), ContentAlignment.MiddleLeft);
    }
  }

  /// <summary>The globe for a language without a region (or without a flag): a circle, its equator and a meridian ellipse.</summary>
  internal static void PaintGlobe(IGraphics g, Color color, Rectangle bounds) {
    var inset = Math.Max(1, bounds.Width / 8);
    var circle = Rectangle.Inflate(bounds, -inset, -inset);
    g.DrawEllipse(color, circle);
    var midY = circle.Y + (circle.Height / 2);
    g.DrawLine(color, circle.X, midY, circle.Right, midY);
    var meridian = Rectangle.Inflate(circle, -circle.Width / 4, 0);
    g.DrawEllipse(color, meridian);
  }
}
