using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// What a <c>DrawItem</c> handler of an owner-drawn <see cref="ListBox"/> or <see cref="ComboBox"/>
/// paints: one row, through the toolkit's <see cref="IGraphics"/>.
/// </summary>
/// <remarks>
/// The control hands the same instance to every row of every paint, rewritten in place, so owner
/// drawing allocates nothing per frame; a handler must not keep it beyond the call. The drawing
/// surface is clipped to <see cref="Bounds"/> while the handler runs.
/// </remarks>
public class DrawItemEventArgs : EventArgs, IDisposable {
  private ITheme _theme = null!;

  internal DrawItemEventArgs() { }

  /// <summary>
  /// The arguments of a row painted by hand, as WinForms: in the theme's text colour on the list background, or in
  /// the selection colours while <paramref name="state"/> has <see cref="DrawItemState.Selected"/>.
  /// </summary>
  public DrawItemEventArgs(IGraphics graphics, Font? font, Rectangle rect, int index, DrawItemState state)
    : this(graphics, font, rect, index, state, CurrentTheme.ControlText, CurrentTheme.FieldBackground) { }

  /// <summary>
  /// The arguments of a row painted by hand in <paramref name="foreColor"/> on <paramref name="backColor"/>, as
  /// WinForms: a selected row (<see cref="DrawItemState.Selected"/>) is in the theme's selection colours instead.
  /// <paramref name="font"/> <see langword="null"/> is <see cref="Control.DefaultFont"/>.
  /// </summary>
  public DrawItemEventArgs(IGraphics graphics, Font? font, Rectangle rect, int index, DrawItemState state, Color foreColor, Color backColor) {
    var theme = CurrentTheme;
    var selected = (state & DrawItemState.Selected) != 0;
    this.Reset(graphics, theme, index, rect, state, font ?? Control.DefaultFont, selected ? theme.SelectionText : foreColor, selected ? theme.SelectionBackground : backColor);
  }

  private static ITheme CurrentTheme => Application.Theme ?? Application.SystemTheme;

  /// <summary>The surface to paint on.</summary>
  public IGraphics Graphics { get; private set; } = null!;

  /// <summary>The item's index, or -1 for the empty field of a combo box with nothing selected.</summary>
  public int Index { get; private set; }

  /// <summary>The row's rectangle, in the control's (or the drop-down's) client coordinates.</summary>
  public Rectangle Bounds { get; private set; }

  /// <summary>The row's state: selected, focused, disabled, the combo field.</summary>
  public DrawItemState State { get; private set; }

  /// <summary>The control's font.</summary>
  public Font Font { get; private set; }

  /// <summary>The text colour for the row: the theme's selection text while selected, else the control's.</summary>
  public Color ForeColor { get; private set; }

  /// <summary>The background colour for the row: the theme's selection highlight while selected, else the control's.</summary>
  public Color BackColor { get; private set; }

  /// <summary>Fills <see cref="Bounds"/> with <see cref="BackColor"/>.</summary>
  public virtual void DrawBackground() => this.Graphics.FillRectangle(this.BackColor, this.Bounds);

  /// <summary>Draws the theme's focus ring inside <see cref="Bounds"/> when the row has the focus
  /// (<see cref="DrawItemState.Focus"/> without <see cref="DrawItemState.NoFocusRect"/>).</summary>
  public virtual void DrawFocusRectangle() {
    if ((this.State & (DrawItemState.Focus | DrawItemState.NoFocusRect)) != DrawItemState.Focus)
      return;

    var bounds = this.Bounds;
    if (bounds.Width > 2 && bounds.Height > 2)
      GlyphRenderer.DrawFocusRing(this.Graphics, _theme, new Rectangle(bounds.X, bounds.Y, bounds.Width - 1, bounds.Height - 1));
  }

  /// <summary>Rewrites the instance for the next row.</summary>
  internal DrawItemEventArgs Reset(IGraphics graphics, ITheme theme, int index, Rectangle bounds, DrawItemState state, Font font, Color foreColor, Color backColor) {
    this.Graphics = graphics;
    _theme = theme;
    this.Index = index;
    this.Bounds = bounds;
    this.State = state;
    this.Font = font;
    this.ForeColor = foreColor;
    this.BackColor = backColor;
    return this;
  }

  /// <summary>Lets go of the surface once the paint is over.</summary>
  internal void Release() => this.Graphics = null!;

  /// <summary>Ends the arguments' use, as WinForms; the surface is the caller's and stays open.</summary>
  public void Dispose() {
    this.Dispose(true);
    GC.SuppressFinalize(this);
  }

  /// <summary>Releases what a derived class holds; the arguments themselves own nothing, not even <see cref="Graphics"/>.</summary>
  protected virtual void Dispose(bool disposing) { }
}

/// <summary>
/// What a <c>MeasureItem</c> handler of a <see cref="DrawMode.OwnerDrawVariable"/> list answers: how
/// tall (and wide) one item is.
/// </summary>
/// <remarks>
/// Asked once per item, while the control paints, so <see cref="Graphics"/> measures exactly as the
/// following <c>DrawItem</c> draws. The answer is remembered until the item is replaced. Like
/// <see cref="DrawItemEventArgs"/>, one instance is reused.
/// </remarks>
public sealed class MeasureItemEventArgs : EventArgs {
  internal MeasureItemEventArgs() { }

  /// <summary>The arguments of measuring the item at <paramref name="index"/> by hand, as WinForms: no height or width yet.</summary>
  public MeasureItemEventArgs(IGraphics graphics, int index) : this(graphics, index, 0) { }

  /// <summary>The arguments of measuring the item at <paramref name="index"/> by hand, starting at <paramref name="itemHeight"/>, as WinForms.</summary>
  public MeasureItemEventArgs(IGraphics graphics, int index, int itemHeight) => this.Reset(graphics, index, itemHeight, 0);

  /// <summary>The surface the item will be painted on, for measuring text.</summary>
  public IGraphics Graphics { get; private set; } = null!;

  /// <summary>The item's index.</summary>
  public int Index { get; private set; }

  /// <summary>The item's height; starts at the control's <c>ItemHeight</c>.</summary>
  public int ItemHeight { get; set; }

  /// <summary>The item's width; starts at the width the rows have.</summary>
  public int ItemWidth { get; set; }

  /// <summary>Rewrites the instance for the next item.</summary>
  internal MeasureItemEventArgs Reset(IGraphics graphics, int index, int itemHeight, int itemWidth) {
    this.Graphics = graphics;
    this.Index = index;
    this.ItemHeight = itemHeight;
    this.ItemWidth = itemWidth;
    return this;
  }

  /// <summary>Lets go of the surface once the paint is over.</summary>
  internal void Release() => this.Graphics = null!;
}
