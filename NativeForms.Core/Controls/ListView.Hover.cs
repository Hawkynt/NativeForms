using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

// The pointer over the items: hot tracking, hover selection, activation styles, item tooltips and
// ItemMouseHover.
public partial class ListView {
  /// <summary>How long the pointer rests on an item before it counts as hovering, in milliseconds.</summary>
  private const int _HoverDelay = 400;

  /// <summary>
  /// Whether the item under the pointer is highlighted, as WinForms' <c>HotTracking</c>. Turning it on also
  /// turns on <see cref="HoverSelection"/> and sets <see cref="Activation"/> to
  /// <see cref="ItemActivation.OneClick"/>, as WinForms does. Defaults to <see langword="false"/>.
  /// </summary>
  public bool HotTracking {
    get => _options?.HotTracking ?? false;
    set {
      if (this.HotTracking == value)
        return;

      var options = this.Opt;
      options.HotTracking = value;
      if (value) {
        options.HoverSelection = true;
        options.Activation = ItemActivation.OneClick;
      }

      this.Invalidate();
    }
  }

  /// <summary>Whether resting the pointer on an item selects it (alone), as WinForms' <c>HoverSelection</c>.
  /// Defaults to <see langword="false"/>.</summary>
  public bool HoverSelection {
    get => _options?.HoverSelection ?? false;
    set {
      if (this.HoverSelection == value)
        return;

      this.Opt.HoverSelection = value;
    }
  }

  /// <summary>
  /// Which gesture raises <see cref="ItemActivate"/>: <see cref="ItemActivation.Standard"/> (the default) a
  /// double-click or Enter, <see cref="ItemActivation.OneClick"/> a single click,
  /// <see cref="ItemActivation.TwoClick"/> a click on the item that is already selected. The last two
  /// underline the item under the pointer and show the hand cursor over items; Enter activates in all three.
  /// </summary>
  public ItemActivation Activation {
    get => _options?.Activation ?? ItemActivation.Standard;
    set {
      if (this.Activation == value)
        return;

      if (!Enum.IsDefined(value))
        throw new ArgumentOutOfRangeException(nameof(value));

      this.Opt.Activation = value;
      this.Invalidate();
    }
  }

  /// <summary>Whether an item's <see cref="ListViewItem.ToolTipText"/> pops up while the pointer rests on it,
  /// with the <see cref="ToolTip"/> component's delays. Defaults to <see langword="false"/>.</summary>
  public bool ShowItemToolTips {
    get => _options?.ShowItemToolTips ?? false;
    set {
      if (this.ShowItemToolTips == value)
        return;

      this.Opt.ShowItemToolTips = value;
      if (!value)
        this.HideItemTip();
    }
  }

  /// <summary>Raised when the pointer has rested on an item for a moment; once per item it enters.</summary>
  public event EventHandler<ListViewItemMouseHoverEventArgs>? ItemMouseHover {
    add => this.Opt.ItemMouseHover += value;
    remove {
      if (_options is { } options)
        options.ItemMouseHover -= value;
    }
  }

  /// <summary>Raises <see cref="ItemMouseHover"/>.</summary>
  protected virtual void OnItemMouseHover(ListViewItemMouseHoverEventArgs e) => _options?.ItemMouseHover?.Invoke(this, e);

  /// <summary>The item under the pointer, or -1.</summary>
  private int HotIndex => _options?.HotIndex ?? -1;

  /// <summary>Whether the pointer's position over the items matters at all.</summary>
  private bool TracksHover
      => _options is { } options
          && (options.HotTracking || options.HoverSelection || options.Activation != ItemActivation.Standard
              || options.ShowItemToolTips || options.ItemMouseHover is not null);

  /// <summary>Whether the item under the pointer is drawn differently.</summary>
  private bool HotVisible => _options is { } options && (options.HotTracking || options.Activation != ItemActivation.Standard);

  /// <summary>Follows the pointer over the items while nothing is pressed.</summary>
  private void TrackHover(MouseEventArgs e) {
    if (!this.TracksHover)
      return;

    var options = this.Opt;
    var index = this.ScrollBarVisible && e.X >= this.Width - _ScrollBarWidth ? -1 : this.HitTest(e.X, e.Y, out _);
    if (options.ShowItemToolTips && this.Backend is not null) {
      (options.Tip ??= new(this, this.HoveredItemTip)).Location = e.Location;
      if (index != options.TipIndex) {
        options.TipIndex = index;
        options.Tip.Arm();
      }
    }

    if (index == options.HotIndex)
      return;

    options.HotIndex = index;
    if (options.Activation != ItemActivation.Standard)
      this.SetRegionCursor(index >= 0 ? Cursors.Hand : null);

    if (this.HotVisible)
      this.Invalidate();

    this.ArmHover(index);
  }

  /// <summary>Starts the rest timer for the item just entered, or stops it off the items.</summary>
  private void ArmHover(int index) {
    var options = this.Opt;
    if (index < 0 || (!options.HoverSelection && options.ItemMouseHover is null) || this.Backend is not { } backend) {
      options.HoverTimer?.Stop();
      return;
    }

    var timer = options.HoverTimer;
    if (timer is null) {
      options.HoverTimer = timer = new Timer(backend) { Interval = _HoverDelay };
      timer.Tick += this.OnHoverTick;
    }

    timer.Stop();
    timer.Start();
  }

  /// <summary>The pointer rested: raises <see cref="ItemMouseHover"/> and, with <see cref="HoverSelection"/>,
  /// selects the item.</summary>
  private void OnHoverTick(object? sender, EventArgs e) {
    if (_options is not { } options)
      return;

    options.HoverTimer?.Stop();
    var index = options.HotIndex;
    if (index < 0 || index >= this.RowSourceCount || !this.TryGetRowItem(index, out var item))
      return;

    this.OnItemMouseHover(new ListViewItemMouseHoverEventArgs(item));
    if (!options.HoverSelection || (this.IsSelected(index) && _selectedIndices.Count == 1))
      return;

    _focusedIndex = index;
    _anchorIndex = index;
    this.FinishSelectionGesture(this.SelectOnlyCore(index));
  }

  /// <summary>The pointer left the list: nothing is hot, no hover is pending and no tip stays up.</summary>
  private void EndHover() {
    if (_options is not { } options)
      return;

    options.HoverTimer?.Stop();
    this.HideItemTip();
    if (options.HotIndex < 0)
      return;

    options.HotIndex = -1;
    if (options.Activation != ItemActivation.Standard)
      this.SetRegionCursor(null);

    if (this.HotVisible)
      this.Invalidate();
  }

  /// <summary>Releases the hover timer and the tip with the backend they belong to.</summary>
  private void DisposeHover() {
    if (_options is not { } options)
      return;

    options.HoverTimer?.Dispose();
    options.HoverTimer = null;
    options.Tip?.Dispose();
    options.Tip = null;
    options.TipIndex = -1;
    options.HotIndex = -1;
  }

  /// <summary>The hovered item's tip text, or <see langword="null"/> when there is nothing to show.</summary>
  private string? HoveredItemTip() {
    if (_options is not { ShowItemToolTips: true, TipIndex: >= 0 } options || options.TipIndex >= this.RowSourceCount)
      return null;

    return this.TryGetRowItem(options.TipIndex, out var item) && item.ToolTipText is { Length: > 0 } text ? text : null;
  }

  private void HideItemTip() {
    if (_options is not { } options)
      return;

    options.TipIndex = -1;
    options.Tip?.Hide();
  }

  /// <summary>
  /// Whether a press on an item activates it, by <see cref="Activation"/>: always with
  /// <see cref="ItemActivation.OneClick"/>, on the item that already was the selection with
  /// <see cref="ItemActivation.TwoClick"/>. Standard activation is the double-click the caller detects.
  /// </summary>
  private bool ActivatesOnPress(bool wasSoleSelection, MouseEventArgs e)
      => !e.Shift && !e.Control && this.Activation switch {
        ItemActivation.OneClick => true,
        ItemActivation.TwoClick => wasSoleSelection,
        _ => false,
      };

  /// <summary>The hot highlight: the selection colour a quarter of the way over the background.</summary>
  private Color HotFill(ITheme theme) {
    var a = theme.SelectionBackground;
    var b = this.BackColor;
    return Color.FromArgb(0xFF, (a.R + (3 * b.R)) / 4, (a.G + (3 * b.G)) / 4, (a.B + (3 * b.B)) / 4);
  }

  /// <summary>Draws the hot item's highlight (with <see cref="HotTracking"/>) under its cell.</summary>
  private void PaintHotBackground(IGraphics g, ITheme theme, int cellX, int y, int cellWidth, int rowHeight) {
    if (!this.HotTracking)
      return;

    var width = this.View is ListViewView.Details or ListViewView.List ? this.Width : cellWidth;
    g.FillRectangle(this.HotFill(theme), new Rectangle(this.View is ListViewView.Details or ListViewView.List ? 0 : cellX, y, width, rowHeight));
  }

  /// <summary>Underlines the hot item's label (with a one- or two-click <see cref="Activation"/>).</summary>
  private void PaintHotUnderline(IGraphics g, int index, ListViewItem item, Color color) {
    if (this.Activation == ItemActivation.Standard || item.Text.Length == 0)
      return;

    var label = this.GetLabelBounds(index);
    var size = g.MeasureText(item.Text, this.Font);
    var width = Math.Min(size.Width, label.Width);
    var lineHeight = this.View == ListViewView.LargeIcon && this.LabelWrap ? this.WrappedLineHeight : label.Height;
    var x = this.View == ListViewView.LargeIcon ? label.X + ((label.Width - width) / 2) : label.X;
    var y = label.Y + Math.Min(lineHeight - 1, (lineHeight + size.Height) / 2);
    g.DrawLine(color, x, y, x + width, y);
  }
}
