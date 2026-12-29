using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>
/// An owner-drawn status bar: a row of <see cref="ToolStripStatusLabel"/> panels (text + icon),
/// embedded <see cref="ToolStripProgressBarItem"/> gauges, hosted controls
/// (<see cref="ToolStripControlHost"/>, e.g. a zoom slider) and an optional size grip in the
/// bottom-right corner. Fixed panels take their measured width (a hosted control its
/// <see cref="ToolStripControlHost.HostWidth"/>, or its own width when that is 0); panels marked
/// <see cref="ToolStripStatusLabel.Spring"/> share whatever width is left over.
/// </summary>
[DesignerCategory("Menus and navigation")]
public class StatusStrip : ToolStripBase {
  /// <summary>The horizontal padding inside a panel.</summary>
  internal const int PanelPadding = 4;

  /// <summary>The edge length of a panel icon.</summary>
  internal const int IconSize = 16;

  /// <summary>The square the size grip occupies in the bottom-right corner.</summary>
  internal const int GripSize = 14;

  /// <summary>The gap kept around a hosted control inside its slot.</summary>
  private const int HostInset = 2;

  /// <inheritdoc cref="Control.AutoSize"/>
  /// <remarks>On by default, as in Windows Forms: the bar grows to one row of panels; off, it keeps the height it is given.</remarks>
  [DesignerBrowsable(true)]
  public override bool AutoSize {
    get => base.AutoSize;
    set => base.AutoSize = value;
  }

  /// <inheritdoc cref="Control.AutoSizeChanged"/>
  public new event EventHandler? AutoSizeChanged {
    add => base.AutoSizeChanged += value;
    remove => base.AutoSizeChanged -= value;
  }

  /// <summary>The strip grows to its row of items itself, on realization and on theme and font
  /// changes; the container's auto-size pass leaves it alone.</summary>
  internal override bool SizesItself => true;

  /// <inheritdoc/>
  private protected override void OnAutoSizeSwitched() => this.GrowToContentHeight();

  /// <summary>A status bar creates a <see cref="ToolStripStatusLabel"/>, or a <see cref="ToolStripSeparator"/> for the text <c>"-"</c>, as in Windows Forms.</summary>
  /// <inheritdoc/>
  protected internal override ToolStripItem CreateDefaultItem(string? text, IImage? image, EventHandler? onClick)
    => text == "-" ? new ToolStripSeparator() : new ToolStripStatusLabel(text, image, onClick);

  /// <summary>Creates an empty status bar with the size grip shown.</summary>
  public StatusStrip() {
    this.AutoSize = true;
    this.Items.Changed += (_, _) => {
      this.SyncHostedControls();
      this.PerformLayout();
      this.UpdateMarquee();
      this.Invalidate();
    };
    this.Items.LiveRegionChanged += (_, item) => this.NotifyLiveRegion(item.DisplayText, item.LiveSetting);
  }

  /// <summary>The Windows Forms default of 200×22.</summary>
  protected override Size DefaultSize => new(200, 22);

  /// <summary>A 16 px icon or a text line, whichever is taller, plus the room above and below and the bar's padding.</summary>
  private protected override int MinimumContentHeight
      => this.AutoSize ? Math.Max(IconSize, this.Backend?.MeasureText("Ag", this.Theme.DefaultFont).Height ?? 0) + (this.IsWindowsForms ? 1 + this.RowMargin(5) : 6) + this.Padding.Vertical : 0;

  /// <summary>A status bar lays its panels out as a table row, as in Windows Forms.</summary>
  private protected override ToolStripLayoutStyle DefaultLayoutStyle => ToolStripLayoutStyle.Table;

  /// <summary>
  /// The icons items without their own <see cref="ToolStripItem.ImageList"/> take their
  /// <see cref="ToolStripItem.ImageIndex"/>/<see cref="ToolStripItem.ImageKey"/> from, as in Windows Forms,
  /// or <see langword="null"/>. Kept on <see cref="ToolStripBase.Items"/>, so the strip carries no extra field.
  /// </summary>
  public ImageList? ImageList {
    get => this.Items.ImageList;
    set {
      this.BindImageListAnimation(this.Items.ImageList, value);
      this.Items.ImageList = value;
    }
  }

  /// <summary>The square the resize grip takes at the right end of the strip, in strip coordinates;
  /// empty while <see cref="SizingGrip"/> is off.</summary>
  public Rectangle SizeGripBounds => this.SizingGrip ? new(Math.Max(0, this.Width - GripSize), 0, Math.Min(GripSize, this.Width), this.Height) : Rectangle.Empty;

  /// <summary>Whether the resize grip is painted in the bottom-right corner.</summary>
  public bool SizingGrip {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.PerformLayout(); // the grip's square is taken from the springs, so hosts behind one move
      this.Invalidate();
    }
  } = true;

  /// <summary>The pixel width panel <paramref name="index"/> currently occupies — fixed panels
  /// their measured width, springs their equal share of the leftover.</summary>
  public int GetItemWidth(int index) => this.ComputeSlots()[index].Width;

  /// <summary>What the size grip takes from the panels: its square, or nothing with the spacing of Windows Forms, whose padding holds it.</summary>
  private int GripExtent => this.SizingGrip && !this.IsWindowsForms ? GripSize : 0;

  /// <summary>The slot of every panel, index-aligned with <see cref="ToolStripBase.Items"/>, reused between passes.</summary>
  private Rectangle[]? _slots;

  /// <summary>
  /// Lays the panels out along the bar: leading panels from the left, springs sharing what is left, and
  /// panels with <see cref="ToolStripItem.Alignment"/> <see cref="ToolStripItemAlignment.Right"/> stacked from
  /// the right edge (before the padding and the size grip), the first of them outermost. A hidden panel gets an empty slot.
  /// </summary>
  private Rectangle[] ComputeSlots() {
    var count = this.Items.Count;
    var slots = _slots is { } cached && cached.Length == count ? cached : _slots = new Rectangle[count];
    this.MeasureSprings(out var springWidth, out var springRemainder, out _);
    var springsSeen = 0;
    var padding = this.Padding;
    var top = padding.Top;
    var height = Math.Max(0, this.Height - padding.Vertical);
    _springLaidOut = false;
    if (this.LayoutStyle == ToolStripLayoutStyle.Table)
      this.OnSpringTableLayoutCore();
    var springs = _springLaidOut || this.LayoutStyle != ToolStripLayoutStyle.Table;
    var x = padding.Left;
    for (var i = 0; i < count; ++i) {
      var item = this.Items[i];
      slots[i] = Rectangle.Empty;
      if (!item.Available || item.Alignment == ToolStripItemAlignment.Right)
        continue;

      var width = springs ? this.PanelWidth(item, springWidth, springRemainder, ref springsSeen) : this.FixedWidth(item);
      var margin = item.Margin;
      slots[i] = new(x + margin.Left, top + margin.Top, width, Math.Max(0, height - margin.Vertical));
      x += width + margin.Horizontal;
    }

    var right = this.Width - padding.Right - this.GripExtent;
    for (var i = 0; i < count; ++i) {
      var item = this.Items[i];
      if (!item.Available || item.Alignment != ToolStripItemAlignment.Right)
        continue;

      var width = springs ? this.PanelWidth(item, springWidth, springRemainder, ref springsSeen) : this.FixedWidth(item);
      var margin = item.Margin;
      right -= width + margin.Horizontal;
      slots[i] = new(right + margin.Left, top + margin.Top, width, Math.Max(0, height - margin.Vertical));
    }

    return slots;
  }

  /// <summary>Set by the base <see cref="OnSpringTableLayoutCore"/> in the pass that called it.</summary>
  private bool _springLaidOut;

  /// <summary>
  /// The spring step of the table layout (the default <see cref="ToolStripLayoutStyle.Table"/>), run each time the bar
  /// lays its panels out (its paint and its bounds queries included): the base shares the width the fixed panels
  /// leave among the <see cref="ToolStripStatusLabel.Spring"/> labels. An override that does not call it keeps every
  /// panel at its measured width.
  /// </summary>
  protected virtual void OnSpringTableLayoutCore() => _springLaidOut = true;

  /// <summary>A panel's width: a spring's share of the leftover (the first ones a pixel more), else its measured width.</summary>
  private int PanelWidth(ToolStripItem item, int springWidth, int springRemainder, ref int springsSeen) {
    if (item is not ToolStripStatusLabel { Spring: true })
      return this.FixedWidth(item);

    var width = springWidth + (springsSeen < springRemainder ? 1 : 0) - item.Margin.Horizontal;
    ++springsSeen;
    return Math.Max(0, width);
  }

  /// <inheritdoc/>
  internal override Rectangle ItemBounds(ToolStripItem item) {
    var index = this.Items.IndexOf(item);
    return index < 0 ? Rectangle.Empty : this.ComputeSlots()[index];
  }

  /// <inheritdoc/>
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics;
    var theme = this.Theme;
    var height = this.Height;
    var full = new Rectangle(0, 0, this.Width, height);
    var renderer = this.Renderer;
    var args = ToolStrip.RenderArguments.Shared;
    var strip = args.Strip;
    strip.Graphics = g;
    strip.Theme = theme;
    strip.ToolStrip = this;
    strip.AffectedBounds = full;
    strip.BackColor = theme.ControlBackground;
    renderer.DrawToolStripBackground(strip);
    this.PaintBackgroundImage(g, full, e.ClipRectangle);
    g.DrawLine(theme.Border, 0, 0, this.Width - 1, 0);

    var slots = this.ComputeSlots();
    for (var i = 0; i < this.Items.Count; ++i) {
      var item = this.Items[i];
      if (!item.Available)
        continue;

      // A hosted control paints itself through its own peer, in the slot the layout pass gave it.
      // Painting never moves it: a bounds write here would be a layout side effect of the paint, and
      // on Win32 moving a child window invalidates this one — the next paint would move it again (#426).
      if (item is not ToolStripControlHost) {
        if (item is ToolStripStatusLabel) {
          var background = args.Item;
          FillItemArgs(background, g, theme, this, item, slots[i]);
          background.Selected = i == _hoverIndex && item.Enabled;
          background.Pressed = i == _pressedIndex;
          renderer.DrawToolStripStatusLabelBackground(background);
        }

        item.PaintBackgroundImage(g, slots[i], this.Backend);
        this.PaintPanel(g, item, i, slots[i]);
      }
    }

    renderer.DrawToolStripBorder(strip);
    if (this.SizingGrip)
      renderer.DrawStatusStripSizingGrip(strip);
  }

  /// <summary>Fills the item arguments of one part.</summary>
  internal static void FillItemArgs(ToolStripItemRenderEventArgs target, IGraphics g, ITheme theme, ToolStripBase strip, ToolStripItem item, Rectangle slot) {
    target.Graphics = g;
    target.Theme = theme;
    target.ToolStrip = strip;
    target.Item = item;
    target.ItemBounds = slot;
    target.Selected = false;
    target.Pressed = false;
    target.Checked = false;
    target.Enabled = item.Enabled;
  }

  private protected override void OnRealized(IControlPeer peer) {
    base.OnRealized(peer);
    this.SyncHostedControls();
    this.UpdateMarquee();

    // Panel widths are measured through the backend, which exists only now: the hosts move into
    // their real slots before the form is shown rather than on its first paint.
    this.PerformLayout();
  }

  /// <summary>A new font measures the panels anew, which moves the hosts behind them.</summary>
  private protected override void OnAppearanceChanged() {
    base.OnAppearanceChanged();
    this.PerformLayout();
  }

  /// <summary>So does a new theme, whose default font the panels are measured in.</summary>
  private protected override void OnThemeChanged() {
    base.OnThemeChanged();
    this.PerformLayout();
  }

  /// <summary>
  /// Lays out any ordinary children (anchor and dock, as every container) and then puts each hosted
  /// control into its item slot. This is the only place a hosted control is moved. The pass runs
  /// under <see cref="Control.PerformLayout()"/>'s re-entry guard, so a hosted control that answers its
  /// new bounds by resizing itself — a composite keeping the height its text box wants — cannot start
  /// another pass from inside this one: it keeps the size it chose, and the strip does not fight it
  /// on every paint (#426).
  /// </summary>
  private protected override void LayoutItems() {
    if (this.Items.Count == 0)
      return;

    var slots = this.ComputeSlots();
    for (var i = 0; i < this.Items.Count; ++i) {
      if (this.Items[i] is not ToolStripControlHost host)
        continue;

      if (host.Available)
        PlaceHost(host, slots[i]);
      else
        SetPlaced(host, false);
    }
  }

  private protected override void OnUnrealized() {
    base.OnUnrealized();
    _marquee?.Dispose();
    _marquee = null;
  }

  /// <summary>The clock of the marquee gauges, created only once one sweeps on a realized bar.</summary>
  private StripMarquee? _marquee;

  /// <summary>Starts, retunes or stops the marquee clock to match the items.</summary>
  private void UpdateMarquee() {
    if (_marquee is null) {
      if (this.Backend is null || !StripMarquee.Needed(this.Items))
        return;

      _marquee = new(this, this.Items);
    }

    _marquee.Update();
  }

  /// <summary>Parents any hosted control that is not yet a child of this bar into it.</summary>
  private void SyncHostedControls() {
    for (var i = 0; i < this.Items.Count; ++i)
      if (this.Items[i] is ToolStripControlHost host && !ReferenceEquals(host.Control.Parent, this))
        this.Controls.Add(host.Control);
  }

  /// <summary>Positions a hosted control inside its slot, vertically centred with a small inset.</summary>
  private static void PlaceHost(ToolStripControlHost host, Rectangle slot) {
    host.PlaceControl(new Rectangle(
        slot.X + HostInset,
        slot.Y + HostInset,
        Math.Max(0, slot.Width - (2 * HostInset)),
        Math.Max(0, slot.Height - (2 * HostInset))));
    SetPlaced(host, true);
  }

  /// <summary>Records whether the layout put the host on screen, pushing the peer veto only when it flips.</summary>
  private static void SetPlaced(ToolStripControlHost host, bool placed) {
    if (host.Placed == placed)
      return;

    host.Placed = placed;
    host.Control.PushPeerVisibleTree();
  }

  /// <summary>The host item a child control belongs to, or <see langword="null"/>.</summary>
  private ToolStripControlHost? FindHost(Control child) {
    for (var i = 0; i < this.Items.Count; ++i)
      if (this.Items[i] is ToolStripControlHost host && ReferenceEquals(host.Control, child))
        return host;

    return null;
  }

  /// <summary>A hosted control is on screen only where the layout placed it, combined with its own
  /// visibility flag; any other child follows its own flag.</summary>
  private protected override bool GetChildPeerVisible(Control child)
      => this.FindHost(child) is { } host ? host.Placed && child.IsVisibleLocal : child.IsVisibleLocal;

  private static readonly object _drawItemEvent = new();

  /// <summary>The arguments of owner-drawn panels, reused by every paint.</summary>
  [ThreadStatic]
  private static StatusStripDrawItemEventArgs? t_drawArgs;

  /// <summary>Raised to paint the content of a panel whose <see cref="ToolStripStatusLabel.OwnerDraw"/> is on:
  /// <see cref="DrawItemEventArgs.Bounds"/>, inside the panel's border, to which the surface is clipped.</summary>
  public event EventHandler<StatusStripDrawItemEventArgs>? DrawItem {
    add => this.AddHandler(_drawItemEvent, value);
    remove => this.RemoveHandler(_drawItemEvent, value);
  }

  /// <summary>Raises <see cref="DrawItem"/>.</summary>
  protected virtual void OnDrawItem(StatusStripDrawItemEventArgs e) => (this.GetHandler(_drawItemEvent) as EventHandler<StatusStripDrawItemEventArgs>)?.Invoke(this, e);

  /// <summary>Has the application paint a panel's content, inside its border and below the bar's top line.</summary>
  private void PaintOwnerDrawn(IGraphics g, ITheme theme, ToolStripStatusLabel panel, int index, Rectangle slot) {
    var sides = panel.BorderSides;
    var left = (sides & ToolStripStatusLabelBorderSides.Left) != 0 ? 1 : 0;
    var right = (sides & ToolStripStatusLabelBorderSides.Right) != 0 ? 1 : 0;
    var bottom = (sides & ToolStripStatusLabelBorderSides.Bottom) != 0 ? 1 : 0;
    var top = Math.Max(1, slot.Y);
    var bounds = new Rectangle(slot.X + left, top, Math.Max(0, slot.Width - left - right), Math.Max(0, slot.Bottom - top - bottom));
    var enabled = panel.Enabled;
    var args = t_drawArgs ??= new();
    args.Panel = panel;
    g.PushClip(bounds);
    try {
      this.OnDrawItem((StatusStripDrawItemEventArgs)args.Reset(g, theme, index, bounds, enabled ? DrawItemState.None : DrawItemState.Disabled | DrawItemState.Grayed,
        panel.Font ?? theme.DefaultFont, enabled ? theme.ControlText : theme.DisabledText, theme.ControlBackground));
    } finally {
      g.PopClip();
      args.Release();
      args.Panel = null!;
    }
  }

  /// <summary>Paints one panel: icon, caption (in the link colours for a link), its border, or the
  /// embedded progress gauge.</summary>
  private void PaintPanel(IGraphics g, ToolStripItem item, int index, Rectangle bounds) {
    var theme = this.Theme;
    if (item is ToolStripProgressBarItem progress) {
      progress.PaintGauge(g, theme, new(bounds.X + 2, bounds.Y + 3, bounds.Width - 4, bounds.Height - 6), this.IsRightToLeft);
      return;
    }

    if (item is ToolStripStatusLabel { OwnerDraw: true } drawn) {
      this.PaintOwnerDrawn(g, theme, drawn, index, bounds);
      PaintFrame();
      return;
    }

    var x = bounds.X + PanelPadding;
    var icon = item.ResolveImage(this.Backend, IconPlacement.DeviceSize(g, new Size(IconSize, IconSize)), theme);
    if (icon is not null) {
      item.DrawIcon(g, icon, new(x, bounds.Y + ((bounds.Height - IconSize) / 2), IconSize, IconSize), this.IsRightToLeft);
      x += IconSize + (item.DisplayText.Length > 0 ? PanelPadding : 0);
    }

    if (item.DisplayText.Length > 0) {
      var textRect = new Rectangle(x, bounds.Y, bounds.Right - x, bounds.Height);
      if (item.HasTextAlign && Horizontal(item.TextAlign) is var horizontal and not 0) {
        var free = bounds.Right - PanelPadding - x - g.MeasureText(item.DisplayText, theme.DefaultFont).Width;
        if (free > 0) {
          var shift = horizontal == 1 ? free / 2 : free;
          textRect = new(x + shift, bounds.Y, textRect.Width - shift, bounds.Height);
        }
      }

      if (item is ToolStripLabel label)
        label.PaintCaption(g, theme, textRect, index == _hoverIndex, index == _pressedIndex && label.ActsAsLink);
      else
        g.DrawText(item.DisplayText, theme.DefaultFont, item.Enabled ? theme.ControlText : theme.DisabledText, textRect, ContentAlignment.MiddleLeft);
    }

    PaintFrame();

    void PaintFrame() {
      if (item is ToolStripStatusLabel { BorderSides: not ToolStripStatusLabelBorderSides.None } framed)
        ToolStripRenderer.PaintBorder(g, theme, bounds, framed.BorderSides, framed.BorderStyle);
    }
  }

  /// <summary>Where an alignment puts text across: 0 at the left, 1 centred, 2 at the right.</summary>
  private static int Horizontal(ContentAlignment alignment) => alignment switch {
    ContentAlignment.TopCenter or ContentAlignment.MiddleCenter or ContentAlignment.BottomCenter => 1,
    ContentAlignment.TopRight or ContentAlignment.MiddleRight or ContentAlignment.BottomRight => 2,
    _ => 0,
  };

  private int _hoverIndex = -1;
  private int _pressedIndex = -1;

  /// <summary>Whether this bar put up the hand cursor for a link panel.</summary>
  private bool _linkCursor;

  /// <summary>The visible, non-hosted panel under <paramref name="x"/>, or -1.</summary>
  private int ItemAt(int x) {
    var slots = this.ComputeSlots();
    for (var i = 0; i < slots.Length; ++i)
      if (this.Items[i].Available && x >= slots[i].X && x < slots[i].Right)
        return this.Items[i] is ToolStripControlHost ? -1 : i;

    return -1;
  }

  /// <inheritdoc/>
  protected override void OnMouseDown(MouseEventArgs e) {
    base.OnMouseDown(e);
    if (e.Button != MouseButtons.Left)
      return;

    var index = this.ItemAt(e.X);
    if (index < 0 || !this.Items[index].Enabled)
      return;

    _pressedIndex = index;
    this.Invalidate();
  }

  /// <inheritdoc/>
  protected override void OnMouseUp(MouseEventArgs e) {
    base.OnMouseUp(e);
    var pressed = _pressedIndex;
    if (pressed < 0)
      return;

    _pressedIndex = -1;
    this.Invalidate();
    if (e.Button != MouseButtons.Left || this.ItemAt(e.X) != pressed)
      return;

    this.RaiseItemClicked(this.Items[pressed]);
    this.Items[pressed].PerformClick();
  }

  /// <inheritdoc/>
  protected override void OnMouseMove(MouseEventArgs e) {
    base.OnMouseMove(e);
    var index = this.ItemAt(e.X);
    if (index == _hoverIndex)
      return;

    _hoverIndex = index;
    this.UpdateLinkCursor();
    this.Invalidate();
  }

  /// <inheritdoc/>
  protected override void OnMouseLeave(EventArgs e) {
    base.OnMouseLeave(e);
    if (_hoverIndex < 0 && _pressedIndex < 0)
      return;

    _hoverIndex = -1;
    _pressedIndex = -1;
    this.UpdateLinkCursor();
    this.Invalidate();
  }

  /// <summary>Shows the hand cursor over a link panel and takes back only a cursor this bar set.</summary>
  private void UpdateLinkCursor() {
    var overLink = _hoverIndex >= 0 && _hoverIndex < this.Items.Count && this.Items[_hoverIndex] is ToolStripLabel { ActsAsLink: true };
    if (overLink == _linkCursor)
      return;

    _linkCursor = overLink;
    if (overLink)
      this.Cursor = Cursors.Hand;
    else
      this.ResetCursor();
  }

  /// <summary>The measured width of a fixed (non-spring) panel.</summary>
  private int FixedWidth(ToolStripItem item) {
    if (item is ToolStripProgressBarItem progress)
      return progress.Width;

    if (item is ToolStripControlHost host)
      return host.HostWidth > 0 ? host.HostWidth : host.Control.Width + (2 * HostInset);

    if (!item.AutoSize && item.Size.Width > 0)
      return item.Size.Width;

    var width = 2 * PanelPadding;
    if (item.HasIcon)
      width += IconSize + (item.DisplayText.Length > 0 ? PanelPadding : 0);

    if (item.DisplayText.Length > 0)
      width += this.Backend?.MeasureText(item.DisplayText, this.Theme.DefaultFont).Width ?? 0;

    return width;
  }

  /// <summary>
  /// Splits the bar's width into the fixed part and the spring share: each spring gets
  /// <paramref name="springWidth"/> pixels and the first <paramref name="springRemainder"/> springs
  /// one extra, so the panels always tile the width within the padding exactly; a share includes the spring's margin.
  /// </summary>
  private void MeasureSprings(out int springWidth, out int springRemainder, out int springCount) {
    var fixedTotal = this.Padding.Horizontal + this.GripExtent;
    springCount = 0;
    for (var i = 0; i < this.Items.Count; ++i) {
      var item = this.Items[i];
      if (!item.Available)
        continue;

      if (item is ToolStripStatusLabel { Spring: true })
        ++springCount;
      else
        fixedTotal += this.FixedWidth(item) + item.Margin.Horizontal;
    }

    var leftover = Math.Max(0, this.Width - fixedTotal);
    springWidth = springCount > 0 ? leftover / springCount : 0;
    springRemainder = springCount > 0 && !this.IsWindowsForms ? leftover % springCount : 0; // Windows Forms leaves the rest
  }
}
