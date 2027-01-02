using System.Collections.ObjectModel;
using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>An entry of a <see cref="Backstage"/>'s command list: a <see cref="BackstageCommand"/> or a
/// <see cref="BackstagePage"/>.</summary>
public abstract partial class BackstageItem {
  internal Backstage? Owner;

  /// <summary>The caption in the command list.</summary>
  public string Text {
    get => field;
    set {
      field = value ?? string.Empty;
      this.Owner?.Invalidate();
    }
  } = string.Empty;

  /// <summary>Whether the entry can be chosen.</summary>
  public bool Enabled {
    get => field;
    set {
      field = value;
      this.Owner?.Invalidate();
    }
  } = true;
}

/// <summary>A command of a <see cref="Backstage"/> — Save, Print, Close — that raises <see cref="Click"/>.</summary>
public sealed partial class BackstageCommand : BackstageItem {
  /// <summary>Creates a command with the given caption.</summary>
  public BackstageCommand(string text) => this.Text = text;

  /// <summary>Raised when the command is chosen.</summary>
  public event EventHandler? Click;

  /// <summary>Whether choosing the command also closes the backstage. Defaults to <see langword="true"/>.</summary>
  public bool ClosesBackstage { get; set; } = true;

  /// <summary>Raises <see cref="Click"/>, unless disabled.</summary>
  public void PerformClick() {
    if (this.Enabled)
      this.Click?.Invoke(this, EventArgs.Empty);
  }
}

/// <summary>
/// A page of a <see cref="Backstage"/> — Open, Recent, Settings, About — that shows its
/// <see cref="Content"/> to the right of the command list while selected.
/// </summary>
public sealed partial class BackstagePage : BackstageItem {
  /// <summary>Creates a page with the given caption and content.</summary>
  public BackstagePage(string text, Control? content = null) {
    this.Text = text;
    this.Content = content;
  }

  /// <summary>
  /// The control the page shows. It joins the backstage — and so is realized — only when the page is
  /// first shown, so a backstage with ten pages costs one page's widgets until the user looks further.
  /// </summary>
  public Control? Content { get; set; }
}

/// <summary>The page a <see cref="Backstage.PageSelected"/> event is about.</summary>
public sealed partial class BackstagePageEventArgs(BackstagePage page) : EventArgs {
  /// <summary>The page now shown.</summary>
  public BackstagePage Page { get; } = page;
}

/// <summary>The entries of a <see cref="Backstage"/>, in command-list order.</summary>
public sealed partial class BackstageItemCollection : Collection<BackstageItem> {
  private readonly Backstage _owner;

  internal BackstageItemCollection(Backstage owner) => _owner = owner;

  /// <inheritdoc/>
  protected override void InsertItem(int index, BackstageItem item) {
    ArgumentNullException.ThrowIfNull(item);
    item.Owner = _owner;
    base.InsertItem(index, item);
    _owner.OnItemsChanged();
  }

  /// <inheritdoc/>
  protected override void SetItem(int index, BackstageItem item) {
    ArgumentNullException.ThrowIfNull(item);
    this[index].Owner = null;
    item.Owner = _owner;
    base.SetItem(index, item);
    _owner.OnItemsChanged();
  }

  /// <inheritdoc/>
  protected override void RemoveItem(int index) {
    this[index].Owner = null;
    base.RemoveItem(index);
    _owner.OnItemsChanged();
  }

  /// <inheritdoc/>
  protected override void ClearItems() {
    for (var i = 0; i < this.Count; ++i)
      this[i].Owner = null;

    base.ClearItems();
    _owner.OnItemsChanged();
  }
}

/// <summary>
/// The Office-style backstage behind <see cref="Ribbon.ApplicationButton"/>: a view over the whole client
/// area of the form, below the title bar, with a back arrow and a command list down the left and the
/// selected <see cref="BackstagePage"/>'s content beside it. It hides the ribbon and everything else
/// while open; Escape or the back arrow closes it and the window is as it was.
/// </summary>
/// <remarks>
/// <para>
/// Commands raise <see cref="BackstageCommand.Click"/> and, by default, close the backstage; pages raise
/// <see cref="PageSelected"/>. Up and Down walk the list (the back arrow included), Enter or Space chooses
/// the focused entry, and Tab moves into the page content as usual.
/// </para>
/// <para>
/// The backstage joins the form on first open, on top of everything, and stays there hidden while
/// closed, so page content keeps its state between visits. Owner-drawn through
/// <see cref="IGraphics"/>/<see cref="ITheme"/>, it looks the same on every backend; page content is
/// whatever controls the application hands it, native widgets included.
/// </para>
/// </remarks>
[DesignerCategory("Menus and navigation")]
public partial class Backstage : OwnerDrawnControl {
  private const int _ListWidth = 180;
  private const int _RowPadding = 12;
  private const int _ContentMargin = 24;

  private Form? _form;
  private Control? _returnFocus;
  private int _focusRow;      // 0 = the back arrow, 1.. = Items[row - 1]
  private int _hotRow = -1;
  private Font? _headerFont;
  private Font _headerFontSource;

  /// <summary>Creates an empty, closed backstage.</summary>
  public Backstage() {
    this.Items = new BackstageItemCollection(this);
    this.Visible = false;
    this.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
  }

  /// <summary>The commands and pages of the list, top to bottom.</summary>
  public BackstageItemCollection Items { get; }

  /// <summary>The page shown, or <see langword="null"/> before any page was selected.</summary>
  public BackstagePage? SelectedPage { get; private set; }

  /// <summary>Whether the backstage is open.</summary>
  public bool IsOpen { get; private set; }

  /// <summary>The caption of the back arrow, used by assistive technology and the tooltip. Defaults to "Back".</summary>
  public string BackText { get; set; } = "Back";

  /// <summary>Raised when a page is selected and shown.</summary>
  public event EventHandler<BackstagePageEventArgs>? PageSelected;

  /// <summary>Raised after the backstage opened.</summary>
  public event EventHandler? Opened;

  /// <summary>Raised after the backstage closed.</summary>
  public event EventHandler? Closed;

  /// <summary>Raises <see cref="PageSelected"/>.</summary>
  protected virtual void OnPageSelected(BackstagePageEventArgs e) => this.PageSelected?.Invoke(this, e);

  /// <inheritdoc/>
  protected override bool Focusable => true;

  /// <summary>The pixel height of one list row.</summary>
  internal int RowHeight => this.Theme.RowHeight + this.LogicalToDevice(_RowPadding);

  /// <summary>The pixel width of the command list.</summary>
  internal int ListWidth => this.LogicalToDevice(_ListWidth);

  /// <summary>Where page content goes: right of the list, below the page heading.</summary>
  internal Rectangle ContentBounds {
    get {
      var margin = this.LogicalToDevice(_ContentMargin);
      var left = this.ListWidth + margin;
      var top = this.RowHeight + margin;
      return new Rectangle(left, top, Math.Max(0, this.Width - left - margin), Math.Max(0, this.Height - top - margin));
    }
  }

  /// <summary>
  /// Opens the backstage over the whole client area of <paramref name="form"/>, on top of every other
  /// control, and shows the selected page — the first page on the first open.
  /// </summary>
  public void Open(Form form) {
    ArgumentNullException.ThrowIfNull(form);
    if (this.IsOpen)
      return;

    if (!ReferenceEquals(this.Parent, form)) {
      this.Parent?.Controls.Remove(this);
      form.Controls.Add(this);
    } else if (form.Controls.Count > 0 && !ReferenceEquals(form.Controls[form.Controls.Count - 1], this)) {
      // Re-adding puts it last in z-order, over whatever joined the form since the last visit.
      form.Controls.Remove(this);
      form.Controls.Add(this);
    }

    _form = form;
    _returnFocus = form.ActiveControl is { } active && !this.IsSelfOrAncestorOf(active) ? active : null;
    this.Bounds = new Rectangle(Point.Empty, form.ClientSize);
    this.IsOpen = true;
    this.Visible = true;
    _focusRow = this.SelectedPage is { } selected ? this.Items.IndexOf(selected) + 1 : 0;
    if (this.SelectedPage is null && this.FirstPage() is { } first)
      this.SelectPage(first);
    else
      this.LayoutContent();

    this.Focus();
    this.Opened?.Invoke(this, EventArgs.Empty);
  }

  /// <summary>Closes the backstage; the form shows what it showed before.</summary>
  public void Close() {
    if (!this.IsOpen)
      return;

    this.IsOpen = false;
    this.Visible = false;
    _form = null;

    // The keyboard goes back to where it was before the backstage took it — usually the ribbon.
    var target = _returnFocus;
    _returnFocus = null;
    if (target is { Visible: true, Enabled: true })
      target.Focus();

    this.Closed?.Invoke(this, EventArgs.Empty);
  }

  /// <summary>Selects <paramref name="page"/> and shows its content, realizing the content on its first show.</summary>
  /// <exception cref="ArgumentException">The page is not one of <see cref="Items"/>.</exception>
  public void SelectPage(BackstagePage page) {
    ArgumentNullException.ThrowIfNull(page);
    var index = this.Items.IndexOf(page);
    if (index < 0)
      throw new ArgumentException("The page is not part of this backstage.", nameof(page));

    if (!page.Enabled)
      return;

    var previous = this.SelectedPage;
    this.SelectedPage = page;
    _focusRow = index + 1;
    if (previous?.Content is { } old && !ReferenceEquals(old, page.Content))
      old.Visible = false;

    if (page.Content is { } content) {
      // First show: the content joins the backstage now, and only now gets a peer.
      if (!ReferenceEquals(content.Parent, this))
        this.Controls.Add(content);

      content.Visible = true;
    }

    this.LayoutContent();
    this.Invalidate();
    if (!ReferenceEquals(previous, page))
      this.OnPageSelected(new BackstagePageEventArgs(page));
  }

  /// <summary>Chooses the entry of list row <paramref name="row"/>: 0 closes, a command clicks, a page shows.</summary>
  private void Activate(int row) {
    if (row == 0) {
      this.Close();
      return;
    }

    if (row < 1 || row > this.Items.Count)
      return;

    switch (this.Items[row - 1]) {
      case BackstageCommand { Enabled: true } command:
        _focusRow = row;
        command.PerformClick();
        if (command.ClosesBackstage)
          this.Close();
        break;
      case BackstagePage page:
        this.SelectPage(page);
        break;
    }
  }

  private bool IsSelfOrAncestorOf(Control control) {
    for (Control? c = control; c is not null; c = c.Parent)
      if (ReferenceEquals(c, this))
        return true;

    return false;
  }

  private BackstagePage? FirstPage() {
    for (var i = 0; i < this.Items.Count; ++i)
      if (this.Items[i] is BackstagePage { Enabled: true } page)
        return page;

    return null;
  }

  internal void OnItemsChanged() {
    if (this.SelectedPage is { } page && !this.Items.Contains(page)) {
      if (page.Content is { } content && ReferenceEquals(content.Parent, this))
        this.Controls.Remove(content);

      this.SelectedPage = null;
    }

    _focusRow = Math.Clamp(_focusRow, 0, this.Items.Count);
    this.Invalidate();
  }

  private void LayoutContent() {
    if (this.SelectedPage?.Content is { } content)
      content.Bounds = this.ContentBounds;
  }

  /// <inheritdoc/>
  private protected override void OnBoundsChanged() {
    base.OnBoundsChanged();
    this.LayoutContent();
  }

  /// <summary>The list row under a client point, or -1.</summary>
  private int HitTestRow(int x, int y) {
    if (x < 0 || x >= this.ListWidth || y < 0)
      return -1;

    var row = y / this.RowHeight;
    return row <= this.Items.Count ? row : -1;
  }

  /// <inheritdoc/>
  protected override bool IsInputKey(Keys keyData) => keyData is Keys.Up or Keys.Down or Keys.Enter or Keys.Space or Keys.Escape;

  /// <inheritdoc/>
  protected override void OnKeyDown(KeyEventArgs e) {
    switch (e.KeyCode) {
      case Keys.Escape:
        this.Close();
        break;
      case Keys.Up:
        this.MoveFocus(-1);
        break;
      case Keys.Down:
        this.MoveFocus(1);
        break;
      case Keys.Enter or Keys.Space:
        this.Activate(_focusRow);
        break;
      default:
        return;
    }

    e.Handled = true;
  }

  /// <summary>Moves the focused row, skipping disabled entries and stopping at the ends.</summary>
  private void MoveFocus(int step) {
    for (var row = _focusRow + step; row >= 0 && row <= this.Items.Count; row += step) {
      if (row > 0 && !this.Items[row - 1].Enabled)
        continue;

      _focusRow = row;
      this.Invalidate();
      return;
    }
  }

  /// <inheritdoc/>
  protected override void OnMouseDown(MouseEventArgs e) {
    this.Focus();
    if (e.Button != MouseButtons.Left)
      return;

    var row = this.HitTestRow(e.X, e.Y);
    if (row >= 0)
      this.Activate(row);
  }

  /// <inheritdoc/>
  protected override void OnMouseMove(MouseEventArgs e) {
    var row = this.HitTestRow(e.X, e.Y);
    if (row == _hotRow)
      return;

    _hotRow = row;
    this.Invalidate();
  }

  /// <inheritdoc/>
  protected override void OnMouseLeave(EventArgs e) {
    if (_hotRow < 0)
      return;

    _hotRow = -1;
    this.Invalidate();
  }

  /// <summary>The page heading font: the theme font at one and a half times its size, cached per theme font.</summary>
  private Font HeaderFont(Font font) {
    if (_headerFont is { } cached && _headerFontSource.Equals(font))
      return cached;

    var header = new Font(font.Family, font.SizeInPoints * 1.5f, font.Style);
    _headerFontSource = font;
    _headerFont = header;
    return header;
  }

  /// <inheritdoc/>
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics;
    var theme = this.Theme;
    var font = theme.DefaultFont;
    var width = this.Width;
    var height = this.Height;
    var listWidth = this.ListWidth;
    var rowHeight = this.RowHeight;
    var padding = this.LogicalToDevice(_RowPadding);
    g.FillRectangle(theme.ControlBackground, new Rectangle(0, 0, width, height));
    g.FillRectangle(theme.Accent, new Rectangle(0, 0, listWidth, height));

    for (var row = 0; row <= this.Items.Count; ++row) {
      var bounds = new Rectangle(0, row * rowHeight, listWidth, rowHeight);
      if (bounds.Y >= height)
        break;

      var item = row == 0 ? null : this.Items[row - 1];
      var selected = item is not null && ReferenceEquals(item, this.SelectedPage);
      var enabled = item?.Enabled ?? true;
      if (selected)
        g.FillRectangle(theme.ControlBackground, bounds);
      else if (row == _hotRow && enabled)
        g.FillRectangle(theme.SelectionBackground, bounds);

      var color = !enabled ? theme.DisabledText : selected ? theme.ControlText : theme.SelectionText;
      if (row == 0)
        PaintBackArrow(g, color, bounds, this.LogicalToDevice(16), Math.Max(1, this.LogicalToDevice(2)));
      else
        g.DrawText(item!.Text, font, color, new Rectangle(padding, bounds.Y, Math.Max(0, listWidth - (2 * padding)), rowHeight), ContentAlignment.MiddleLeft);

      if (row == _focusRow && this.Focused)
        g.DrawRectangle(selected ? theme.Accent : theme.SelectionText, new Rectangle(bounds.X + 2, bounds.Y + 2, bounds.Width - 4, bounds.Height - 4));
    }

    if (this.SelectedPage is { } page) {
      var margin = this.LogicalToDevice(_ContentMargin);
      g.DrawText(page.Text, this.HeaderFont(font), theme.ControlText, new Rectangle(listWidth + margin, margin / 2, Math.Max(0, width - listWidth - (2 * margin)), rowHeight + (margin / 2)), ContentAlignment.MiddleLeft);
    }
  }

  /// <summary>The back arrow: a shaft and two barbs, left-pointing (right-pointing under right-to-left
  /// layout is left to the mirrored canvas), centred vertically near the left edge of <paramref name="row"/>.</summary>
  internal static void PaintBackArrow(IGraphics g, Color color, Rectangle row, int length, int thickness) {
    var left = row.X + ((row.Height - length) / 2) + 4;
    var y = row.Y + (row.Height / 2);
    var barb = length / 2;
    g.DrawLine(color, left, y, left + length, y, thickness);
    g.DrawLine(color, left, y, left + barb, y - barb, thickness);
    g.DrawLine(color, left, y, left + barb, y + barb, thickness);
  }
}
