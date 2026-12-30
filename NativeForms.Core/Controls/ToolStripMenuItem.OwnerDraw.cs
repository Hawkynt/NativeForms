using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

// Items the application measures and draws itself, and items that start a column of their drop-down. The three
// settings share one byte and the handlers the item's sparse event list, so an item using neither pays nothing.
public partial class ToolStripMenuItem {
  private static readonly object _drawItemEvent = new();
  private static readonly object _measureItemEvent = new();

  [Flags]
  private enum RowOptions : byte {
    OwnerDraw = 1,
    Break = 2,
    BarBreak = 4,
  }

  private RowOptions _rowOptions;

  private bool HasRowOption(RowOptions option) => (_rowOptions & option) != 0;

  private void SetRowOption(RowOptions option, bool value) {
    if (value == this.HasRowOption(option))
      return;

    _rowOptions = value ? _rowOptions | option : _rowOptions & ~option;
    this.NotifyOwner();
  }

  /// <summary>
  /// Whether the application draws the item instead of the menu: <see cref="MeasureItem"/> is raised when the
  /// drop-down opens (or the menu bar lays out) and <see cref="DrawItem"/> on every paint. The menu still draws the
  /// submenu arrow. Off by default.
  /// </summary>
  public bool OwnerDraw {
    get => this.HasRowOption(RowOptions.OwnerDraw);
    set => this.SetRowOption(RowOptions.OwnerDraw, value);
  }

  /// <summary>
  /// Whether the item starts a new column of its drop-down. An item on a menu bar stays in the bar's one row, and the
  /// first item a drop-down shows starts its first column either way.
  /// </summary>
  public bool Break {
    get => this.HasRowOption(RowOptions.Break);
    set => this.SetRowOption(RowOptions.Break, value);
  }

  /// <summary>As <see cref="Break"/>, with a vertical line between the new column and the one before it.</summary>
  public bool BarBreak {
    get => this.HasRowOption(RowOptions.BarBreak);
    set => this.SetRowOption(RowOptions.BarBreak, value);
  }

  /// <summary>Raised to paint the item while <see cref="OwnerDraw"/> is on: draw the whole
  /// <see cref="DrawItemEventArgs.Bounds"/>, to which the surface is clipped. The arguments are reused, so a handler
  /// must not keep them.</summary>
  public event EventHandler<DrawItemEventArgs>? DrawItem {
    add => this.AddItemHandler(_drawItemEvent, value);
    remove => this.RemoveItemHandler(_drawItemEvent, value);
  }

  /// <summary>
  /// Raised to size the item while <see cref="OwnerDraw"/> is on. <see cref="MeasureItemEventArgs.ItemWidth"/> is the
  /// width between the mark column and the arrow column, which the menu adds as Windows does; both sizes start at those
  /// of a themed row. A menu bar grows to the tallest of its items.
  /// </summary>
  public event EventHandler<MeasureItemEventArgs>? MeasureItem {
    add => this.AddItemHandler(_measureItemEvent, value);
    remove => this.RemoveItemHandler(_measureItemEvent, value);
  }

  /// <summary>Raises <see cref="DrawItem"/> with the arguments of another item, which this one paints.</summary>
  /// <param name="e">What that item's <see cref="OnDrawItem"/> was called with.</param>
  public void PerformDrawItem(DrawItemEventArgs e) {
    ArgumentNullException.ThrowIfNull(e);
    this.OnDrawItem(e);
  }

  /// <summary>Raises <see cref="MeasureItem"/> with the arguments of another item, which this one sizes.</summary>
  /// <param name="e">What that item's <see cref="OnMeasureItem"/> was called with.</param>
  public void PerformMeasureItem(MeasureItemEventArgs e) {
    ArgumentNullException.ThrowIfNull(e);
    this.OnMeasureItem(e);
  }

  /// <summary>Raises <see cref="DrawItem"/>.</summary>
  protected virtual void OnDrawItem(DrawItemEventArgs e) => (this.ItemHandler(_drawItemEvent) as EventHandler<DrawItemEventArgs>)?.Invoke(this, e);

  /// <summary>Raises <see cref="MeasureItem"/>.</summary>
  protected virtual void OnMeasureItem(MeasureItemEventArgs e) => (this.ItemHandler(_measureItemEvent) as EventHandler<MeasureItemEventArgs>)?.Invoke(this, e);

  /// <summary>Whether the item's row differs from the uniform themed ones, so its drop-down needs a layout of its own.</summary>
  internal bool HasOwnRowLayout => _rowOptions != 0;

  /// <summary>Whether the item starts a column.</summary>
  internal bool StartsColumn => (_rowOptions & (RowOptions.Break | RowOptions.BarBreak)) != 0;

  /// <summary>Asks the application for the item's size, starting at <paramref name="themed"/>.</summary>
  /// <param name="backend">The backend whose text engine measures.</param>
  /// <param name="surface">The measuring surface, made on the first item and kept for the next; the caller disposes it.</param>
  /// <param name="theme">The theme the item is drawn in.</param>
  /// <param name="index">The item's index in its collection.</param>
  /// <param name="themed">The size a themed row would have.</param>
  internal Size MeasureOwnerDrawn(IPlatformBackend backend, ref IBitmapSurface? surface, ITheme theme, int index, Size themed) {
    try {
      surface ??= backend.CreateBitmapSurface(1, 1, theme.ControlBackground);
    } catch (NotSupportedException) {
      return themed; // nothing to measure on
    }

    var args = new MeasureItemEventArgs();
    try {
      this.OnMeasureItem(args.Reset(surface.Graphics, index, themed.Height, themed.Width));
      return new(Math.Max(0, args.ItemWidth), Math.Max(1, args.ItemHeight));
    } finally {
      args.Release();
    }
  }

  /// <summary>Has the application paint the item into <paramref name="bounds"/>.</summary>
  internal void PaintOwnerDrawn(IGraphics g, ITheme theme, int index, Rectangle bounds, bool highlighted) {
    var state = highlighted ? DrawItemState.Selected : DrawItemState.None;
    if (!this.Enabled)
      state |= DrawItemState.Disabled | DrawItemState.Grayed;
    if (this.Checked)
      state |= DrawItemState.Checked;

    var args = ToolStrip.RenderArguments.Shared.Draw;
    g.PushClip(bounds);
    try {
      this.OnDrawItem(args.Reset(g, theme, index, bounds, state, this.Font ?? theme.DefaultFont,
        highlighted ? theme.SelectionText : this.Enabled ? theme.ControlText : theme.DisabledText,
        highlighted ? theme.SelectionBackground : theme.ControlBackground));
    } finally {
      g.PopClip();
      args.Release();
    }
  }
}
