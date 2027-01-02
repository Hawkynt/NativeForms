using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>
/// A non-visual component that floats any <see cref="Control"/> (<see cref="Child"/>) beside, below, or above
/// <see cref="PlacementTarget"/>, at the pointer, or at screen coordinates. At screen edges it turns to the side
/// with room and clamps into <see cref="Screen.WorkingArea"/>. Unlike <see cref="ToolStripDropDown"/>, clicks
/// inside <see cref="Child"/> never close the popup under menu rules; <see cref="StaysOpen"/> controls whether
/// clicks outside it and Escape dismiss it.
/// </summary>
[DesignerCategory("Common controls")]
public sealed class Popup : Component {
  private IPopupPeer? _popup;
  private DropDownSurface? _surface;
  private IPlatformBackend? _backend;
  private Control? _pendingTarget;
  private Control? _openTarget;
  private bool _open;
  private bool _pendingOpen;

  /// <summary>Creates a popup component.</summary>
  public Popup() { }

  /// <summary>Creates a popup component owned and disposed by <paramref name="container"/>.</summary>
  /// <param name="container">The owning container, such as a form's <c>components</c>.</param>
  public Popup(IContainer container) : this() {
    ArgumentNullException.ThrowIfNull(container);
    container.Add(this);
  }

  /// <summary>The component's name, as set by generated designer code.</summary>
  public string Name {
    get => field;
    set => field = value ?? string.Empty;
  } = string.Empty;

  /// <summary>The control displayed inside the floating surface, or <see langword="null"/> for none.</summary>
  public Control? Child {
    get;
    set {
      if (ReferenceEquals(field, value))
        return;

      var wasOpen = _open;
      if (wasOpen)
        this.CloseCore(hidePeer: true, raiseClosed: false);

      field = value;
      if (wasOpen && value is not null)
        this.OpenCore(raiseOpened: false);
      else if (_pendingOpen && value is not null)
        this.TryOpenOrDefer();
    }
  }

  /// <summary>The anchor control for target-relative placements and the owning window source.</summary>
  public Control? PlacementTarget {
    get;
    set {
      if (ReferenceEquals(field, value))
        return;

      this.UnhookPendingTarget();
      if (_open && value is { IsHandleCreated: false }) {
        this.CloseCore(hidePeer: true, raiseClosed: false);
        _pendingOpen = true;
      }

      field = value;
      if (_pendingOpen)
        this.TryOpenOrDefer();
      else if (_open)
        this.Reposition();
    }
  }

  /// <summary>Where the popup opens relative to <see cref="PlacementTarget"/>, the pointer, or the screen. Defaults to <see cref="PopupPlacement.Bottom"/>.</summary>
  public PopupPlacement Placement {
    get;
    set {
      if (field == value)
        return;

      field = value;
      if (_open)
        this.Reposition();
    }
  } = PopupPlacement.Bottom;

  /// <summary>Horizontal shift in pixels added to the placed screen position.</summary>
  public int HorizontalOffset {
    get;
    set {
      if (field == value)
        return;

      field = value;
      if (_open)
        this.Reposition();
    }
  }

  /// <summary>Vertical shift in pixels added to the placed screen position.</summary>
  public int VerticalOffset {
    get;
    set {
      if (field == value)
        return;

      field = value;
      if (_open)
        this.Reposition();
    }
  }

  /// <summary>
  /// Whether the popup stays open on clicks outside it and on Escape. Defaults to <see langword="true"/>, matching
  /// WPF's <c>Popup.StaysOpen</c>; set to <see langword="false"/> to arm light dismiss.
  /// </summary>
  public bool StaysOpen {
    get;
    set {
      if (field == value)
        return;

      field = value;
      if (_popup is { } popup)
        popup.LightDismiss = !value;
    }
  } = true;

  /// <summary>Whether the platform draws a drop shadow under the popup where supported. Defaults to <see langword="true"/>.</summary>
  public bool DropShadow { get; set; } = true;

  /// <summary>
  /// Whether the popup is open (or scheduled to open once <see cref="PlacementTarget"/> is realized). Setting
  /// <see langword="true"/> opens it; setting <see langword="false"/> closes it.
  /// </summary>
  public bool IsOpen {
    get => _open || _pendingOpen;
    set {
      if (value == this.IsOpen)
        return;

      if (value)
        this.Show();
      else
        this.Close();
    }
  }

  /// <summary>Raised after the popup opens on screen.</summary>
  public event EventHandler? Opened;

  /// <summary>Raised after the popup closes.</summary>
  public event EventHandler? Closed;

  /// <summary>Opens the popup. If <see cref="PlacementTarget"/> is not realized yet, opens automatically when its handle is created.</summary>
  public void Show() {
    if (this.IsDisposedCore || _open)
      return;

    this.TryOpenOrDefer();
  }

  /// <summary>Closes the popup, or cancels a pending deferred opening.</summary>
  public void Close() {
    this.UnhookPendingTarget();
    _pendingOpen = false;
    if (!_open)
      return;

    this.CloseCore(hidePeer: true, raiseClosed: true);
  }

  /// <inheritdoc/>
  protected override void Dispose(bool disposing) {
    this.UnhookPendingTarget();
    _pendingOpen = false;
    if (_open)
      this.CloseCore(hidePeer: true, raiseClosed: false);
    else
      this.DisposePopupPeer();
    _backend = null;
  }

  private void TryOpenOrDefer() {
    var target = this.PlacementTarget;
    if (this.Child is null || (target is not null && !target.IsHandleCreated) || this.ResolveBackend().Backend is null) {
      _pendingOpen = true;
      if (target is not null && !target.IsHandleCreated)
        this.HookPendingTarget(target);
      return;
    }

    _pendingOpen = false;
    this.UnhookPendingTarget();
    this.OpenCore(raiseOpened: true);
  }

  private void HookPendingTarget(Control target) {
    if (ReferenceEquals(_pendingTarget, target))
      return;

    this.UnhookPendingTarget();
    _pendingTarget = target;
    target.HandleCreated += this.OnTargetHandleCreated;
    target.Disposed += this.OnTargetDisposed;
  }

  private void UnhookPendingTarget() {
    if (_pendingTarget is null)
      return;

    _pendingTarget.HandleCreated -= this.OnTargetHandleCreated;
    _pendingTarget.Disposed -= this.OnTargetDisposed;
    _pendingTarget = null;
  }

  private void OnTargetHandleCreated(object? sender, EventArgs e) {
    this.UnhookPendingTarget();
    if (!_pendingOpen || this.IsDisposedCore)
      return;

    _pendingOpen = false;
    this.OpenCore(raiseOpened: true);
  }

  private void OnTargetDisposed(object? sender, EventArgs e) {
    this.UnhookPendingTarget();
    _pendingOpen = false;
  }

  private void HookOpenTarget(Control? target) {
    if (ReferenceEquals(_openTarget, target))
      return;

    this.UnhookOpenTarget();
    if (target is null)
      return;

    _openTarget = target;
    target.Disposed += this.OnOpenTargetDisposed;
  }

  private void UnhookOpenTarget() {
    if (_openTarget is null)
      return;

    _openTarget.Disposed -= this.OnOpenTargetDisposed;
    _openTarget = null;
  }

  private void OnOpenTargetDisposed(object? sender, EventArgs e) {
    this.UnhookOpenTarget();
    if (_open)
      this.CloseCore(hidePeer: true, raiseClosed: true);
  }

  private void OpenCore(bool raiseOpened) {
    var child = this.Child;
    if (child is null)
      return;

    var (backend, owner) = this.ResolveBackend();
    if (backend is null)
      return;

    var size = MeasureChild(child);
    if (child.Size != size)
      child.Size = size;

    var location = this.CalculateLocation(backend, size);
    var popup = backend.CreatePopup(owner);
    popup.LightDismiss = !this.StaysOpen;
    popup.DropShadow = this.DropShadow;
    popup.Dismissed += this.OnPeerDismissed;

    _backend = backend;
    _popup = popup;
    _surface = DropDownSurface.Open(this, child, backend, popup, owner);
    this.HookOpenTarget(this.PlacementTarget);
    _open = true;
    popup.ShowAt(location, size);

    if (raiseOpened)
      this.Opened?.Invoke(this, EventArgs.Empty);
  }

  private void Reposition() {
    if (!_open || _popup is null || _backend is null || this.Child is null)
      return;

    var size = MeasureChild(this.Child);
    if (this.Child.Size != size)
      this.Child.Size = size;

    _popup.ShowAt(this.CalculateLocation(_backend, size), size);
  }

  private void OnPeerDismissed(object? sender, EventArgs e) {
    if (!_open)
      return;

    this.CloseCore(hidePeer: false, raiseClosed: true);
  }

  private void CloseCore(bool hidePeer, bool raiseClosed) {
    _open = false;
    this.UnhookOpenTarget();
    if (_popup is { } popup) {
      popup.Dismissed -= this.OnPeerDismissed;
      if (hidePeer)
        popup.Hide();
    }

    _surface?.Close();
    _surface = null;
    this.DisposePopupPeer();

    if (raiseClosed)
      this.Closed?.Invoke(this, EventArgs.Empty);
  }

  private void DisposePopupPeer() {
    if (_popup is null)
      return;

    _popup.Dismissed -= this.OnPeerDismissed;
    _popup.Dispose();
    _popup = null;
  }

  private (IPlatformBackend? Backend, IWindowPeer? Owner) ResolveBackend() {
    var target = this.PlacementTarget;
    if (target is { Backend: { } targetBackend })
      return (targetBackend, target.OwnerWindowPeer);

    var form = target?.FindForm() ?? Form.ActiveForm;
    if (form is null) {
      var running = Application.Current;
      var open = Form.OpenWindows();
      for (var i = open.Count - 1; i >= 0; --i) {
        if (running is not null && !ReferenceEquals(open[i].Backend, running))
          continue;

        form = open[i];
        break;
      }

      if (form is null && open.Count > 0)
        form = open[open.Count - 1];
    }

    return (form?.Backend ?? Application.Current, form?.WindowPeer);
  }

  private static Size MeasureChild(Control child) {
    var size = child.Size;
    if (child.AutoSize || size.Width <= 0 || size.Height <= 0) {
      var preferred = child.GetPreferredSize(size);
      if (child.AutoSize || size.Width <= 0)
        size.Width = Math.Max(1, preferred.Width);
      if (child.AutoSize || size.Height <= 0)
        size.Height = Math.Max(1, preferred.Height);
    }

    return new(Math.Max(1, size.Width), Math.Max(1, size.Height));
  }

  private Point CalculateLocation(IPlatformBackend backend, Size popupSize) {
    var target = this.PlacementTarget;
    var hasTarget = target is { IsHandleCreated: true };
    var targetRect = hasTarget ? new Rectangle(target!.PointToScreen(Point.Empty), target.Size) : Rectangle.Empty;
    var cursor = backend.GetCursorPosition() ?? Point.Empty;

    var anchorRect = this.Placement switch {
      PopupPlacement.Absolute or PopupPlacement.AbsolutePoint => new Rectangle(this.HorizontalOffset, this.VerticalOffset, 1, 1),
      PopupPlacement.Mouse or PopupPlacement.MousePoint => new Rectangle(cursor.X, cursor.Y, 1, 1),
      _ when hasTarget => targetRect,
      _ => new Rectangle(cursor.X, cursor.Y, 1, 1),
    };
    var workArea = WorkingAreaFor(backend, anchorRect);

    var effectivePlacement = !hasTarget && this.Placement is PopupPlacement.Bottom or PopupPlacement.Top or PopupPlacement.Left or PopupPlacement.Right or PopupPlacement.Center or PopupPlacement.Relative or PopupPlacement.RelativePoint
      ? PopupPlacement.MousePoint
      : this.Placement;

    return ComputeLocation(effectivePlacement, targetRect, cursor, popupSize, this.HorizontalOffset, this.VerticalOffset, workArea);
  }

  /// <summary>The working area of the monitor holding <paramref name="rectangle"/> (or nearest to it) on <paramref name="backend"/>.</summary>
  private static Rectangle WorkingAreaFor(IPlatformBackend backend, Rectangle rectangle) {
    if (backend.GetScreens() is not { Count: > 0 } screens)
      return new(Point.Empty, backend.GetScreenSize());

    var best = screens[0];
    long bestArea = -1;
    long bestDistance = long.MaxValue;
    for (var i = 0; i < screens.Count; ++i) {
      var screen = screens[i];
      var overlap = Rectangle.Intersect(screen.Bounds, rectangle);
      var area = overlap.IsEmpty ? 0 : (long)overlap.Width * overlap.Height;
      if (area > bestArea) {
        best = screen;
        bestArea = area;
        bestDistance = area > 0 ? 0 : DistanceSquared(screen.Bounds, rectangle);
      } else if (area == 0 && bestArea == 0) {
        var distance = DistanceSquared(screen.Bounds, rectangle);
        if (distance < bestDistance) {
          best = screen;
          bestDistance = distance;
        }
      }
    }

    return best.WorkingArea;
  }

  private static long DistanceSquared(Rectangle a, Rectangle b) {
    long dx = Math.Max(0, Math.Max(a.Left - b.Right, b.Left - a.Right));
    long dy = Math.Max(0, Math.Max(a.Top - b.Bottom, b.Top - a.Bottom));
    return (dx * dx) + (dy * dy);
  }

  /// <summary>
  /// Places a popup of <paramref name="popupSize"/> according to <paramref name="placement"/>, flipping to the
  /// opposite side when an edge of <paramref name="workArea"/> clips the requested side and clamping into
  /// <paramref name="workArea"/>.
  /// </summary>
  internal static Point ComputeLocation(
    PopupPlacement placement,
    Rectangle targetRect,
    Point cursor,
    Size popupSize,
    int horizontalOffset,
    int verticalOffset,
    Rectangle workArea) {
    int x;
    int y;
    switch (placement) {
      case PopupPlacement.Bottom:
        x = ClampAxis(targetRect.Left + horizontalOffset, popupSize.Width, workArea.Left, workArea.Right);
        y = FlipOrClamp(
          targetRect.Bottom + verticalOffset,
          targetRect.Top - popupSize.Height - verticalOffset,
          popupSize.Height,
          workArea.Top,
          workArea.Bottom,
          preferFar: true);
        return new(x, y);

      case PopupPlacement.Top:
        x = ClampAxis(targetRect.Left + horizontalOffset, popupSize.Width, workArea.Left, workArea.Right);
        y = FlipOrClamp(
          targetRect.Top - popupSize.Height + verticalOffset,
          targetRect.Bottom - verticalOffset,
          popupSize.Height,
          workArea.Top,
          workArea.Bottom,
          preferFar: false);
        return new(x, y);

      case PopupPlacement.Right:
        x = FlipOrClamp(
          targetRect.Right + horizontalOffset,
          targetRect.Left - popupSize.Width - horizontalOffset,
          popupSize.Width,
          workArea.Left,
          workArea.Right,
          preferFar: true);
        y = ClampAxis(targetRect.Top + verticalOffset, popupSize.Height, workArea.Top, workArea.Bottom);
        return new(x, y);

      case PopupPlacement.Left:
        x = FlipOrClamp(
          targetRect.Left - popupSize.Width + horizontalOffset,
          targetRect.Right - horizontalOffset,
          popupSize.Width,
          workArea.Left,
          workArea.Right,
          preferFar: false);
        y = ClampAxis(targetRect.Top + verticalOffset, popupSize.Height, workArea.Top, workArea.Bottom);
        return new(x, y);

      case PopupPlacement.Center:
        x = ClampAxis(targetRect.Left + ((targetRect.Width - popupSize.Width) / 2) + horizontalOffset, popupSize.Width, workArea.Left, workArea.Right);
        y = ClampAxis(targetRect.Top + ((targetRect.Height - popupSize.Height) / 2) + verticalOffset, popupSize.Height, workArea.Top, workArea.Bottom);
        return new(x, y);

      case PopupPlacement.Relative:
        x = ClampAxis(targetRect.Left + horizontalOffset, popupSize.Width, workArea.Left, workArea.Right);
        y = ClampAxis(targetRect.Top + verticalOffset, popupSize.Height, workArea.Top, workArea.Bottom);
        return new(x, y);

      case PopupPlacement.RelativePoint: {
        var anchorX = targetRect.Left + horizontalOffset;
        var anchorY = targetRect.Top + verticalOffset;
        x = FlipOrClamp(anchorX, anchorX - popupSize.Width, popupSize.Width, workArea.Left, workArea.Right, preferFar: true);
        y = FlipOrClamp(anchorY, anchorY - popupSize.Height, popupSize.Height, workArea.Top, workArea.Bottom, preferFar: true);
        return new(x, y);
      }

      case PopupPlacement.Mouse:
      case PopupPlacement.MousePoint: {
        var anchorX = cursor.X + horizontalOffset;
        var anchorY = cursor.Y + verticalOffset;
        x = FlipOrClamp(anchorX, anchorX - popupSize.Width, popupSize.Width, workArea.Left, workArea.Right, preferFar: true);
        y = FlipOrClamp(anchorY, anchorY - popupSize.Height, popupSize.Height, workArea.Top, workArea.Bottom, preferFar: true);
        return new(x, y);
      }

      case PopupPlacement.Absolute:
      case PopupPlacement.AbsolutePoint:
      default:
        x = ClampAxis(horizontalOffset, popupSize.Width, workArea.Left, workArea.Right);
        y = ClampAxis(verticalOffset, popupSize.Height, workArea.Top, workArea.Bottom);
        return new(x, y);
    }
  }

  private static int FlipOrClamp(int primary, int flipped, int extent, int min, int max, bool preferFar) {
    var overflows = preferFar ? primary + extent > max : primary < min;
    if (!overflows)
      return ClampAxis(primary, extent, min, max);

    var flippedFits = preferFar ? flipped >= min : flipped + extent <= max;
    if (flippedFits)
      return ClampAxis(flipped, extent, min, max);

    var primaryRoom = preferFar ? max - primary : primary + extent - min;
    var flippedRoom = preferFar ? flipped + extent - min : max - flipped;
    return ClampAxis(flippedRoom > primaryRoom ? flipped : primary, extent, min, max);
  }

  private static int ClampAxis(int value, int extent, int min, int max) {
    var upper = max - extent;
    if (upper < min)
      return min;

    return Math.Clamp(value, min, upper);
  }
}
