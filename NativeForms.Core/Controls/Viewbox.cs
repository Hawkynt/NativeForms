using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.ComponentModel;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// A <see cref="Panel"/> that lays its content child out at the size the child wants and scales it to
/// fit the container according to <see cref="Stretch"/> and <see cref="StretchDirection"/>, centred in
/// <see cref="Control.DisplayRectangle"/> and clipped to it. Owner-drawn children paint scaled onto the
/// viewbox surface and receive inversely mapped pointer input; native-only children (and controls with
/// <see cref="Control.UseNativeWidget"/> explicitly set to <see langword="true"/>) keep their native
/// peer positioned at the scaled rectangle with a proportionally scaled font.
/// </summary>
[DesignerCategory("Containers and layout")]
public partial class Viewbox : Panel {
  private OwnerDrawnControl? _capturedChild;
  private OwnerDrawnControl? _hoveredChild;
  private PaintEventArgs? _childPaintArgs;
  private bool _layingOut;

  /// <summary>How the child scales to fit the container. Defaults to <see cref="Stretch.Uniform"/>.</summary>
  public Stretch Stretch {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.PerformLayout();
      this.Invalidate();
    }
  } = Stretch.Uniform;

  /// <summary>Which direction the child may be scaled. Defaults to <see cref="StretchDirection.Both"/>.</summary>
  public StretchDirection StretchDirection {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.PerformLayout();
      this.Invalidate();
    }
  } = StretchDirection.Both;

  /// <inheritdoc/>
  private protected override bool UsesDefaultLayout => false;

  /// <inheritdoc/>
  private protected override bool RealizesChildrenItself => true;

  /// <summary>The first visible child in <see cref="Control.Controls"/>, or <see langword="null"/> when empty.</summary>
  internal Control? ContentChild {
    get {
      if (this.ChildrenOrNull is not { } children)
        return null;

      for (var i = 0; i < children.Count; ++i)
        if (children[i].IsVisibleLocal)
          return children[i];

      return null;
    }
  }

  /// <summary>Whether <paramref name="control"/> is painted scaled onto the viewbox canvas rather than hosted as a native peer.</summary>
  internal static bool IsPaintedScaled(Control control)
      => control is OwnerDrawnControl and not WebView && control.UseNativeWidget != true;

  /// <summary>Computes the scale factors and centred top-left offset for <paramref name="content"/> inside <paramref name="available"/>.</summary>
  internal void ComputeTransform(Rectangle available, Size content, out double scaleX, out double scaleY, out double offsetX, out double offsetY) {
    ComputeScale(this.Stretch, this.StretchDirection, available.Size, content, out scaleX, out scaleY);
    offsetX = available.X + Math.Floor((available.Width - (content.Width * scaleX)) / 2.0);
    offsetY = available.Y + Math.Floor((available.Height - (content.Height * scaleY)) / 2.0);
  }

  /// <summary>Computes the scale factors for <paramref name="content"/> inside <paramref name="available"/>.</summary>
  private static void ComputeScale(Stretch stretch, StretchDirection direction, Size available, Size content, out double scaleX, out double scaleY) {
    if (content.Width <= 0 || content.Height <= 0 || available.Width <= 0 || available.Height <= 0) {
      scaleX = 1.0;
      scaleY = 1.0;
      return;
    }

    var rx = (double)available.Width / content.Width;
    var ry = (double)available.Height / content.Height;
    switch (stretch) {
      case Stretch.None:
        scaleX = 1.0;
        scaleY = 1.0;
        break;
      case Stretch.Fill:
        scaleX = rx;
        scaleY = ry;
        break;
      case Stretch.UniformToFill:
        scaleX = scaleY = Math.Max(rx, ry);
        break;
      case Stretch.Uniform:
      default:
        scaleX = scaleY = Math.Min(rx, ry);
        break;
    }

    switch (direction) {
      case StretchDirection.UpOnly:
        if (scaleX < 1.0)
          scaleX = 1.0;
        if (scaleY < 1.0)
          scaleY = 1.0;
        break;
      case StretchDirection.DownOnly:
        if (scaleX > 1.0)
          scaleX = 1.0;
        if (scaleY > 1.0)
          scaleY = 1.0;
        break;
    }
  }

  private static Size DesiredChildSize(Control child)
      => child.AutoSize ? child.GetPreferredSize(Size.Empty) : child.Size;

  /// <inheritdoc/>
  private protected override Size GetPreferredSizeCore(Size proposedSize) {
    var chrome = this.ChromeSize;
    if (this.ContentChild is not { } child)
      return chrome;

    var content = DesiredChildSize(child);
    if (content.Width <= 0 || content.Height <= 0)
      return chrome;

    var hasW = proposedSize.Width > 0;
    var hasH = proposedSize.Height > 0;
    if (!hasW && !hasH)
      return new(content.Width + chrome.Width, content.Height + chrome.Height);

    var availW = hasW ? Math.Max(0, proposedSize.Width - chrome.Width) : int.MaxValue;
    var availH = hasH ? Math.Max(0, proposedSize.Height - chrome.Height) : int.MaxValue;

    double sx, sy;
    if (hasW && hasH) {
      ComputeScale(this.Stretch, this.StretchDirection, new(availW, availH), content, out sx, out sy);
    } else {
      var r = hasW ? (double)availW / content.Width : (double)availH / content.Height;
      sx = sy = this.Stretch switch {
        Stretch.None => 1.0,
        Stretch.Fill => r,
        Stretch.Uniform or Stretch.UniformToFill => r,
        _ => r,
      };
      if (this.Stretch == Stretch.Fill) {
        if (!hasW)
          sx = 1.0;
        if (!hasH)
          sy = 1.0;
      }

      if (this.StretchDirection == StretchDirection.UpOnly) {
        sx = Math.Max(1.0, sx);
        sy = Math.Max(1.0, sy);
      } else if (this.StretchDirection == StretchDirection.DownOnly) {
        sx = Math.Min(1.0, sx);
        sy = Math.Min(1.0, sy);
      }
    }

    return new(
        (int)Math.Ceiling(content.Width * sx) + chrome.Width,
        (int)Math.Ceiling(content.Height * sy) + chrome.Height);
  }

  /// <inheritdoc/>
  private protected override void OnLayout() {
    if (_layingOut)
      return;

    _layingOut = true;
    try {
      if (this.ContentChild is { } child) {
        var desired = DesiredChildSize(child);
        if (child.Location != Point.Empty || child.Size != desired)
          child.Bounds = new(Point.Empty, desired);
      }

      this.SyncNativeDescendants();
    } finally {
      _layingOut = false;
    }

    this.Invalidate();
  }

  /// <inheritdoc/>
  private protected override void OnChildAdded(Control child) {
    base.OnChildAdded(child);
    this.PerformLayout();
  }

  /// <inheritdoc/>
  private protected override void OnChildRemoved(Control child) {
    if (ReferenceEquals(_capturedChild, child) || IsDescendantOf(_capturedChild, child))
      _capturedChild = null;
    if (ReferenceEquals(_hoveredChild, child) || IsDescendantOf(_hoveredChild, child))
      _hoveredChild = null;

    base.OnChildRemoved(child);
    this.PerformLayout();
  }

  /// <inheritdoc/>
  private protected override void OnChildLayoutChanged(Control child) {
    if (!_layingOut)
      this.PerformLayout();
  }

  /// <inheritdoc/>
  private protected override void OnChildVisibilityChanged(Control child) {
    this.PerformLayout();
    this.Invalidate();
  }

  /// <inheritdoc/>
  protected override void OnResize(EventArgs e) {
    base.OnResize(e);
    this.SyncNativeDescendants();
    this.Invalidate();
  }

  /// <inheritdoc/>
  private protected override void OnChildrenRealized(IContainerPeer container, IPlatformBackend backend) {
    if (this.ChildrenOrNull is { } children)
      for (var i = 0; i < children.Count; ++i)
        this.RealizeSubtree(children[i], container, backend);

    this.PerformLayout();
  }

  /// <inheritdoc/>
  private protected override void OnAddedChildRealized(Control child) {
    if (this.Peer is IContainerPeer container && this.Backend is { } backend)
      this.RealizeSubtree(child, container, backend);
    else if (this.FindScaledHost() is { } outer)
      outer.RealizeScaledSubtree(child);

    this.PerformLayout();
  }

  /// <inheritdoc/>
  private protected override void OnChildPeerUnrealizing(Control child) => this.UnrealizeScaledSubtree(child);

  /// <summary>Realizes a control added anywhere inside a virtually-hosted subtree under this viewbox.</summary>
  internal void RealizeScaledSubtree(Control child) {
    if (this.Peer is IContainerPeer container && this.Backend is { } backend) {
      this.RealizeSubtree(child, container, backend);
      this.SyncNativeDescendants();
      this.Invalidate();
    } else if (this.FindScaledHost() is { } outer)
      outer.RealizeScaledSubtree(child);
  }

  /// <summary>Removes any native descendant peers hosted on this viewbox's container peer.</summary>
  internal void UnrealizeScaledSubtree(Control child) {
    if (this.Peer is IContainerPeer container)
      RemoveNativePeers(child, container);
    else if (this.FindScaledHost() is { } outer)
      outer.UnrealizeScaledSubtree(child);
  }

  private void RealizeSubtree(Control control, IContainerPeer container, IPlatformBackend backend) {
    if (!IsPaintedScaled(control)) {
      var peer = control.RealizeSelf(backend);
      container.AddChild(peer);
      control.RegisterMessageTargets(backend);
      return;
    }

    control.AttachVirtualBackend(backend);
    if (control.ChildrenOrNull is { } children)
      for (var i = 0; i < children.Count; ++i)
        this.RealizeSubtree(children[i], container, backend);
  }

  private static void RemoveNativePeers(Control control, IContainerPeer container) {
    if (control.Peer is { } peer) {
      container.RemoveChild(peer);
      return;
    }

    if (control.ChildrenOrNull is { } children)
      for (var i = 0; i < children.Count; ++i)
        RemoveNativePeers(children[i], container);
  }

  /// <summary>Maps a descendant's bounds from its local parent space into this viewbox's scaled client space.</summary>
  internal Rectangle MapDescendantPeerBounds(Control descendant) {
    if (this.ContentChild is not { } content)
      return descendant.Bounds;

    this.ComputeTransform(this.DisplayRectangle, content.Size, out var sx, out var sy, out var ox, out var oy);
    var origin = OriginInContent(descendant, content);
    var left = (int)Math.Round(ox + (origin.X * sx));
    var top = (int)Math.Round(oy + (origin.Y * sy));
    var right = (int)Math.Round(ox + ((origin.X + descendant.Width) * sx));
    var bottom = (int)Math.Round(oy + ((origin.Y + descendant.Height) * sy));
    return Rectangle.FromLTRB(left, top, Math.Max(left, right), Math.Max(top, bottom));
  }

  /// <summary>Scales <paramref name="font"/> by the current uniform font scale factor of this viewbox.</summary>
  internal Font ScaleFont(Font font) {
    if (this.ContentChild is not { } content)
      return font;

    this.ComputeTransform(this.DisplayRectangle, content.Size, out var sx, out var sy, out _, out _);
    var scale = Math.Min(sx, sy);
    if (Math.Abs(scale - 1.0) < 1e-4)
      return font;

    return new(font.Family, Math.Max(1f, (float)(font.SizeInPoints * scale)), font.Style);
  }

  private void SyncNativeDescendants() {
    if (this.Peer is null || this.ChildrenOrNull is not { } children)
      return;

    var content = this.ContentChild;
    for (var i = 0; i < children.Count; ++i) {
      var child = children[i];
      var active = ReferenceEquals(child, content);
      this.SyncNativeSubtree(child, active);
    }
  }

  private void SyncNativeSubtree(Control control, bool active) {
    if (control.Peer is { } peer) {
      if (active && control.Visible) {
        peer.SetBounds(this.MapDescendantPeerBounds(control));
        peer.SetFont(this.ScaleFont(control.Font));
        peer.SetVisible(true);
      } else {
        peer.SetVisible(false);
      }

      return;
    }

    if (control.ChildrenOrNull is { } children)
      for (var i = 0; i < children.Count; ++i)
        this.SyncNativeSubtree(children[i], active);
  }

  /// <summary>Accumulates <paramref name="descendant"/>'s top-left corner relative to <paramref name="content"/>.</summary>
  private static Point OriginInContent(Control descendant, Control content) {
    int x = 0, y = 0;
    for (var c = descendant; c is not null && !ReferenceEquals(c, content); c = c.Parent) {
      x += c.Left;
      y += c.Top;
    }

    return new(x, y);
  }

  /// <inheritdoc/>
  protected override void OnPaint(PaintEventArgs e) {
    if (this.ContentChild is not { } content)
      return;

    var display = this.DisplayRectangle;
    if (display.Width <= 0 || display.Height <= 0 || content.Width <= 0 || content.Height <= 0)
      return;

    this.ComputeTransform(display, content.Size, out var sx, out var sy, out var ox, out var oy);
    var g = e.Graphics;
    g.PushClip(display);
    try {
      this.PaintSubtree(g, content, 0, 0, ox, oy, sx, sy);
    } finally {
      g.PopClip();
    }
  }

  private void PaintSubtree(IGraphics target, Control control, int accX, int accY, double ox, double oy, double sx, double sy) {
    if (!control.IsVisibleInParent)
      return;

    // A control with a live native peer is painted by the platform itself.
    if (control.Peer is not null)
      return;

    if (control is not OwnerDrawnControl drawn)
      return;

    var reuse = !ReferenceEquals(target, ScaledGraphics.Shared);
    var scaled = reuse ? ScaledGraphics.Shared : new ScaledGraphics();
    var saved = reuse ? scaled.Save() : default;
    var bounds = new Rectangle(0, 0, drawn.Width, drawn.Height);
    var args = _childPaintArgs ??= new(scaled, bounds);

    scaled.Bind(target, ox + (accX * sx), oy + (accY * sy), sx, sy);
    scaled.PushClip(bounds);
    try {
      args.Reset(scaled, bounds);
      drawn.PaintInto(args);

      // A nested Viewbox already painted its own scaled subtree inside PaintInto.
      if (drawn is not Viewbox && drawn.ChildrenOrNull is { } children)
        for (var i = 0; i < children.Count; ++i) {
          var child = children[drawn.FirstChildOnTop ? children.Count - 1 - i : i];
          this.PaintSubtree(target, child, accX + child.Left, accY + child.Top, ox, oy, sx, sy);
        }
    } finally {
      scaled.Bind(target, ox + (accX * sx), oy + (accY * sy), sx, sy);
      scaled.PopClip();
      if (reuse)
        scaled.Restore(saved);
    }
  }

  /// <summary>Maps a point in viewbox client coordinates into content-child coordinates; returns <see langword="false"/> when outside the display area or when content is empty.</summary>
  private bool TryToContent(Point viewPoint, out Control content, out double contentX, out double contentY) {
    contentX = 0;
    contentY = 0;
    content = this.ContentChild!;
    if (content is null)
      return false;

    var display = this.DisplayRectangle;
    if (!display.Contains(viewPoint) || content.Width <= 0 || content.Height <= 0)
      return false;

    this.ComputeTransform(display, content.Size, out var sx, out var sy, out var ox, out var oy);
    if (sx <= 0 || sy <= 0)
      return false;

    contentX = (viewPoint.X - ox) / sx;
    contentY = (viewPoint.Y - oy) / sy;
    return true;
  }

  /// <summary>Maps a point in viewbox client coordinates into a captured descendant's local coordinates.</summary>
  private Point ToDescendantLocal(Point viewPoint, Control descendant, Control content) {
    this.ComputeTransform(this.DisplayRectangle, content.Size, out var sx, out var sy, out var ox, out var oy);
    var cx = sx > 0 ? (viewPoint.X - ox) / sx : 0;
    var cy = sy > 0 ? (viewPoint.Y - oy) / sy : 0;
    var origin = OriginInContent(descendant, content);
    return new((int)Math.Floor(cx - origin.X), (int)Math.Floor(cy - origin.Y));
  }

  /// <summary>Finds the topmost visible owner-drawn descendant containing (<paramref name="localX"/>, <paramref name="localY"/>) in content coordinates.</summary>
  private static OwnerDrawnControl? HitTestSubtree(Control control, double localX, double localY, out Point hitLocal) {
    hitLocal = Point.Empty;
    if (!control.IsVisibleInParent || control.Peer is not null)
      return null;

    if (localX < 0 || localY < 0 || localX >= control.Width || localY >= control.Height)
      return null;

    if (control is not Viewbox && control.ChildrenOrNull is { } children)
      for (var i = children.Count - 1; i >= 0; --i) {
        var child = children[control.FirstChildOnTop ? children.Count - 1 - i : i];
        if (HitTestSubtree(child, localX - child.Left, localY - child.Top, out hitLocal) is { } hit)
          return hit;
      }

    if (control is OwnerDrawnControl drawn) {
      hitLocal = new((int)Math.Floor(localX), (int)Math.Floor(localY));
      return drawn;
    }

    return null;
  }

  private static bool IsDescendantOf(Control? candidate, Control ancestor) {
    for (var c = candidate; c is not null; c = c.Parent)
      if (ReferenceEquals(c, ancestor))
        return true;

    return false;
  }

  /// <inheritdoc/>
  protected override void OnMouseDown(MouseEventArgs e) {
    base.OnMouseDown(e);
    if (!this.TryToContent(e.Location, out var content, out var cx, out var cy))
      return;

    if (HitTestSubtree(content, cx, cy, out var local) is not { } target)
      return;

    _capturedChild = target;
    target.DispatchScaledMouseDown(new(e.Button, local.X, local.Y, e.Delta, e.Modifiers, e.Clicks));
  }

  /// <inheritdoc/>
  protected override void OnMouseMove(MouseEventArgs e) {
    base.OnMouseMove(e);
    if (_capturedChild is { } captured && this.ContentChild is { } capContent) {
      var local = this.ToDescendantLocal(e.Location, captured, capContent);
      captured.DispatchScaledMouseMove(new(e.Button, local.X, local.Y, e.Delta, e.Modifiers, e.Clicks));
      return;
    }

    OwnerDrawnControl? hit = null;
    Point hitLocal = Point.Empty;
    if (this.TryToContent(e.Location, out var content, out var cx, out var cy))
      hit = HitTestSubtree(content, cx, cy, out hitLocal);

    if (!ReferenceEquals(_hoveredChild, hit)) {
      _hoveredChild?.DispatchScaledMouseLeave();
      _hoveredChild = hit;
    }

    hit?.DispatchScaledMouseMove(new(e.Button, hitLocal.X, hitLocal.Y, e.Delta, e.Modifiers, e.Clicks));
  }

  /// <inheritdoc/>
  protected override void OnMouseUp(MouseEventArgs e) {
    base.OnMouseUp(e);
    if (_capturedChild is { } captured) {
      _capturedChild = null;
      if (this.ContentChild is { } content) {
        var local = this.ToDescendantLocal(e.Location, captured, content);
        captured.DispatchScaledMouseUp(new(e.Button, local.X, local.Y, e.Delta, e.Modifiers, e.Clicks));
      }

      return;
    }

    if (this.TryToContent(e.Location, out var current, out var cx, out var cy)
        && HitTestSubtree(current, cx, cy, out var hitLocal) is { } target)
      target.DispatchScaledMouseUp(new(e.Button, hitLocal.X, hitLocal.Y, e.Delta, e.Modifiers, e.Clicks));
  }

  /// <inheritdoc/>
  protected override void OnMouseLeave(EventArgs e) {
    base.OnMouseLeave(e);
    if (_hoveredChild is { } hovered) {
      _hoveredChild = null;
      hovered.DispatchScaledMouseLeave();
    }
  }

  /// <inheritdoc/>
  protected override void OnMouseWheel(MouseEventArgs e) {
    if (this.TryToContent(e.Location, out var content, out var cx, out var cy)
        && HitTestSubtree(content, cx, cy, out var local) is { } target) {
      target.DispatchScaledMouseWheel(new(e.Button, local.X, local.Y, e.Delta, e.Modifiers, e.Clicks));
      return;
    }

    base.OnMouseWheel(e);
  }
}
