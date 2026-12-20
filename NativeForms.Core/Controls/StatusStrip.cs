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
/// <see cref="ToolStripControlHost.HostWidth"/>); panels marked
/// <see cref="ToolStripStatusLabel.Spring"/> share whatever width is left over.
/// </summary>
[DesignerCategory("Menus and navigation")]
public class StatusStrip : OwnerDrawnControl {
  /// <summary>The horizontal padding inside a panel.</summary>
  internal const int PanelPadding = 4;

  /// <summary>The edge length of a panel icon.</summary>
  internal const int IconSize = 16;

  /// <summary>The square the size grip occupies in the bottom-right corner.</summary>
  internal const int GripSize = 14;

  /// <summary>The gap kept around a hosted control inside its slot.</summary>
  private const int HostInset = 2;

  /// <summary>Creates an empty status bar with the size grip shown.</summary>
  public StatusStrip() {
    this.Items = new();
    this.Items.Changed += (_, _) => {
      this.SyncHostedControls();
      this.Invalidate();
    };
  }

  /// <summary>The Windows Forms default of 200×22.</summary>
  protected override Size DefaultSize => new(200, 22);

  /// <summary>A 16 px icon or a text line, whichever is taller, plus the padding above and below.</summary>
  private protected override int MinimumContentHeight
      => Math.Max(IconSize, this.Backend?.MeasureText("Ag", this.Theme.DefaultFont).Height ?? 0) + 6;

  /// <summary>The panels. Mutating the collection (or any item in it) repaints the bar.</summary>
  public ToolStripItemCollection Items { get; }

  /// <summary>Whether the resize grip is painted in the bottom-right corner.</summary>
  public bool SizingGrip {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Invalidate();
    }
  } = true;

  /// <summary>The pixel width panel <paramref name="index"/> currently occupies — fixed panels
  /// their measured width, springs their equal share of the leftover.</summary>
  public int GetItemWidth(int index) {
    this.MeasureSprings(out var springWidth, out var springRemainder, out _);
    var springsSeen = 0;
    for (var i = 0; i < index; ++i)
      if (this.Items[i] is ToolStripStatusLabel { Spring: true } && this.Items[i].Visible)
        ++springsSeen;

    var item = this.Items[index];
    return item is ToolStripStatusLabel { Spring: true }
        ? springWidth + (springsSeen < springRemainder ? 1 : 0)
        : this.FixedWidth(item);
  }

  /// <inheritdoc/>
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics;
    var theme = this.Theme;
    var height = this.Height;
    g.FillRectangle(theme.ControlBackground, new(0, 0, this.Width, height));
    g.DrawLine(theme.Border, 0, 0, this.Width - 1, 0);

    this.MeasureSprings(out var springWidth, out var springRemainder, out _);
    var springsSeen = 0;
    var x = 0;
    for (var i = 0; i < this.Items.Count; ++i) {
      var item = this.Items[i];
      if (!item.Visible) {
        if (item is ToolStripControlHost hidden)
          SetPlaced(hidden, false);

        continue;
      }

      int width;
      if (item is ToolStripStatusLabel { Spring: true }) {
        width = springWidth + (springsSeen < springRemainder ? 1 : 0);
        ++springsSeen;
      } else
        width = this.FixedWidth(item);

      if (item is ToolStripControlHost host)
        PlaceHost(host, new(x, 0, width, height)); // the control paints itself through its own peer
      else
        this.PaintPanel(g, item, new(x, 0, width, height));

      x += width;
    }

    if (this.SizingGrip)
      PaintGrip(g, theme, this.Width, height);
  }

  private protected override void OnRealized(IControlPeer peer) {
    base.OnRealized(peer);
    this.SyncHostedControls();
  }

  /// <summary>Parents any hosted control that is not yet a child of this bar into it.</summary>
  private void SyncHostedControls() {
    for (var i = 0; i < this.Items.Count; ++i)
      if (this.Items[i] is ToolStripControlHost host && !ReferenceEquals(host.Control.Parent, this))
        this.Controls.Add(host.Control);
  }

  /// <summary>Positions a hosted control inside its slot, vertically centred with a small inset.</summary>
  private static void PlaceHost(ToolStripControlHost host, Rectangle slot) {
    host.Control.Bounds = new Rectangle(
        slot.X + HostInset,
        slot.Y + HostInset,
        Math.Max(0, slot.Width - (2 * HostInset)),
        Math.Max(0, slot.Height - (2 * HostInset)));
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

  /// <summary>Paints one panel: icon, caption, or the embedded progress gauge.</summary>
  private void PaintPanel(IGraphics g, ToolStripItem item, Rectangle bounds) {
    var theme = this.Theme;
    if (item is ToolStripProgressBarItem progress) {
      progress.Paint(g, theme, new(bounds.X + 2, bounds.Y + 3, bounds.Width - 4, bounds.Height - 6));
      return;
    }

    var x = bounds.X + PanelPadding;
    var icon = item.ResolveImage(this.Backend, IconPlacement.DeviceSize(g, new Size(IconSize, IconSize)), theme);
    if (icon is not null) {
      IconPlacement.Draw(g, icon, new(x, bounds.Y + ((bounds.Height - IconSize) / 2), IconSize, IconSize), item.IconScaling);
      x += IconSize + (item.DisplayText.Length > 0 ? PanelPadding : 0);
    }

    if (item.DisplayText.Length == 0)
      return;

    var textColor = item.Enabled ? theme.ControlText : theme.DisabledText;
    g.DrawText(item.DisplayText, theme.DefaultFont, textColor, new(x, bounds.Y, bounds.Right - x, bounds.Height), ContentAlignment.MiddleLeft);
  }

  /// <summary>Paints the diagonal dot grip in the bottom-right corner.</summary>
  private static void PaintGrip(IGraphics g, ITheme theme, int width, int height) {
    // Three diagonal rows of 2×2 dots, shortest row innermost — the classic resize affordance.
    for (var row = 0; row < 3; ++row)
      for (var dot = 0; dot <= row; ++dot) {
        var x = width - 3 - (row * 4) + (dot * 4);
        var y = height - 3 - (dot * 4);
        g.FillRectangle(theme.DisabledText, new(x, y, 2, 2));
      }
  }

  /// <summary>The measured width of a fixed (non-spring) panel.</summary>
  private int FixedWidth(ToolStripItem item) {
    if (item is ToolStripProgressBarItem progress)
      return progress.Width;

    if (item is ToolStripControlHost host)
      return host.HostWidth;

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
  /// one extra, so the panels always tile the full width exactly.
  /// </summary>
  private void MeasureSprings(out int springWidth, out int springRemainder, out int springCount) {
    var fixedTotal = this.SizingGrip ? GripSize : 0;
    springCount = 0;
    for (var i = 0; i < this.Items.Count; ++i) {
      var item = this.Items[i];
      if (!item.Visible)
        continue;

      if (item is ToolStripStatusLabel { Spring: true })
        ++springCount;
      else
        fixedTotal += this.FixedWidth(item);
    }

    var leftover = Math.Max(0, this.Width - fixedTotal);
    springWidth = springCount > 0 ? leftover / springCount : 0;
    springRemainder = springCount > 0 ? leftover % springCount : 0;
  }
}
