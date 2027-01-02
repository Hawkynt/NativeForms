using System.Drawing;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>
/// A <see cref="Panel"/> that positions its own children: they flow in <see cref="Control.Controls"/>
/// order along <see cref="FlowDirection"/>, each keeping its own <see cref="Control.Size"/> and offset
/// by its <see cref="Control.Margin"/>, wrapping into a new row or column at the client edge while
/// <see cref="WrapContents"/> is on. Layout runs in logical space, so <see cref="Panel.AutoScroll"/>
/// sees the flowed extent and scrolls the overflow by moving peers.
/// </summary>
[DesignerCategory("Containers and layout")]
public partial class FlowLayoutPanel : Panel, IFlowLayoutHost {
  /// <summary>
  /// The flow settings as Windows Forms' tool strips hand them out: a view of this panel's direction, wrapping and
  /// flow breaks, created on each read.
  /// </summary>
  [DesignerBrowsable(false)]
  public FlowLayoutSettings LayoutSettings => new(this);

  /// <summary>The edge children flow from and the axis they advance along.</summary>
  public FlowDirection FlowDirection {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.PerformLayout();
    }
  } = FlowDirection.LeftToRight;

  /// <summary>Whether the flow wraps at the client edge; off keeps a single row or column.</summary>
  public bool WrapContents {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.PerformLayout();
    }
  } = true;

  /// <summary>The children that end their row or column, in sparse slots: most flows have none.</summary>
  private static readonly AttachedProperty<bool> _flowBreak = new();

  /// <summary>Whether <paramref name="control"/> ends its row (column of a top-down or bottom-up flow): the next
  /// child starts a new one, with <see cref="WrapContents"/> off too.</summary>
  public bool GetFlowBreak(Control control) {
    ArgumentNullException.ThrowIfNull(control);
    return _flowBreak.Get(control);
  }

  bool IFlowLayoutHost.GetFlowBreak(object child) => this.GetFlowBreak(FlowLayoutSettings.ControlOf(child));

  void IFlowLayoutHost.SetFlowBreak(object child, bool value) => this.SetFlowBreak(FlowLayoutSettings.ControlOf(child), value);

  /// <summary>Makes <paramref name="control"/> end its row or column, or flow on again; see <see cref="GetFlowBreak"/>.</summary>
  public void SetFlowBreak(Control control, bool value) {
    ArgumentNullException.ThrowIfNull(control);
    if (_flowBreak.Get(control) == value)
      return;

    if (value)
      _flowBreak.Set(control, true);
    else
      _flowBreak.Clear(control);
    this.PerformLayout();
  }

  /// <summary>
  /// Repositions every child along the flow in a single pass. Runs automatically whenever the
  /// panel resizes, a child joins, leaves or resizes, or a flow property changes. The flow runs
  /// inside <see cref="Control.DisplayRectangle"/>, so <see cref="Control.Padding"/> insets it on
  /// every side. The flow owns every child's position, so
  /// <see cref="Control.Anchor"/>/<see cref="Control.Dock"/> are ignored — the Windows Forms
  /// flow-panel contract.
  /// </summary>
  /// <summary>The flow positions every child itself, so a new one — anchored or not — re-flows the
  /// panel; the base only re-flows for a docked child, which a flow child never is.</summary>
  private protected override void OnChildAdded(Control child) => this.PerformLayout();

  private protected override void OnLayout() {
    var display = this.DisplayRectangle;
    var horizontal = this.FlowDirection is FlowDirection.LeftToRight or FlowDirection.RightToLeft;
    this.Flow(display, horizontal ? display.Width : display.Height, arrange: true);
    this.RefreshAutoScroll();
    this.Invalidate();
  }

  /// <inheritdoc/>
  /// <remarks>
  /// The flowed extent plus the padding, the Windows Forms flow measure: while <see cref="WrapContents"/>
  /// is on, the proposed width (height for a top-down or bottom-up flow) is where a line wraps, so an
  /// auto-sized panel that is given no width keeps every child on one line, and one docked or anchored
  /// to both sides wraps at the width it gets.
  /// </remarks>
  private protected override Size GetPreferredSizeCore(Size proposedSize) {
    var display = this.DisplayRectangle;
    var chrome = this.ChromeSize;
    var horizontal = this.FlowDirection is FlowDirection.LeftToRight or FlowDirection.RightToLeft;
    var proposed = horizontal ? proposedSize.Width - chrome.Width : proposedSize.Height - chrome.Height;
    var lineExtent = this.WrapContents && (horizontal ? proposedSize.Width : proposedSize.Height) > 0 ? Math.Max(1, proposed) : int.MaxValue;
    return this.Flow(display, lineExtent, arrange: false) + chrome;
  }

  /// <summary>
  /// Flows the children inside <paramref name="display"/>, wrapping at <paramref name="lineExtent"/>
  /// along the flow, and answers the extent they cover (margins included). Arranging moves them; a
  /// measure only adds up. An auto-sized child flows at the size it fits its content to.
  /// </summary>
  private Size Flow(Rectangle display, int lineExtent, bool arrange) {
    var direction = this.FlowDirection;
    var horizontal = direction is FlowDirection.LeftToRight or FlowDirection.RightToLeft;
    var main = 0;
    var cross = 0;
    var lineSize = 0;
    var mainExtent = 0;
    var broken = false;
    for (var i = 0; i < this.Controls.Count; ++i) {
      var child = this.Controls[i];
      if (child.IsLayoutExempt)
        continue;

      var margin = child.Margin;
      var size = IsAutoSizedByParent(child) ? AutoSizedSizeOf(child, child.Size) : child.Size;
      var mainConsumed = horizontal ? margin.Horizontal + size.Width : margin.Vertical + size.Height;
      var crossConsumed = horizontal ? margin.Vertical + size.Height : margin.Horizontal + size.Width;
      if (main > 0 && (broken || this.WrapContents && main + mainConsumed > lineExtent)) {
        main = 0;
        cross += lineSize;
        lineSize = 0;
      }

      if (arrange) {
        var location = direction switch {
          FlowDirection.LeftToRight => new Point(display.X + main + margin.Left, display.Y + cross + margin.Top),
          FlowDirection.RightToLeft => new Point(display.Right - main - margin.Right - size.Width, display.Y + cross + margin.Top),
          FlowDirection.TopDown => new Point(display.X + cross + margin.Left, display.Y + main + margin.Top),
          _ => new Point(display.X + cross + margin.Left, display.Bottom - main - margin.Bottom - size.Height),
        };
        child.Bounds = new(location, size);
      }

      main += mainConsumed;
      mainExtent = Math.Max(mainExtent, main);
      lineSize = Math.Max(lineSize, crossConsumed);
      broken = _flowBreak.Get(child);
    }

    var crossExtent = cross + lineSize;
    return horizontal ? new(mainExtent, crossExtent) : new(crossExtent, mainExtent);
  }

  /// <summary>The flow places every child itself, so each one counts towards the scrolled extent with its margin.</summary>
  private protected override bool UsesDefaultLayout => false;
}
