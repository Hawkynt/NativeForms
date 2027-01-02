using System.Drawing;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// A <see cref="DesignSurfaceView"/> framed by a horizontal and a vertical <see cref="Ruler"/> and two
/// scroll bars. The rulers follow the view's zoom and scrolling, show the pointer as a hairline and the
/// primary selection's span as a shaded band, and measure in design pixels whatever the zoom. Dragging
/// out of a ruler onto the form adds a guide edges snap to; dragging a guide's marker along the ruler
/// moves it, and dragging it off the ruler away from the form removes it.
/// </summary>
public sealed class DesignRulerFrame : Panel {
  private readonly Panel _corner = new();
  private readonly HScrollBar _horizontalBar = new() { UseNativeWidget = false };
  private readonly VScrollBar _verticalBar = new() { UseNativeWidget = false };
  private bool _syncing;
  private bool _arranging;

  /// <summary>Frames a view.</summary>
  public DesignRulerFrame(DesignSurfaceView view) {
    ArgumentNullException.ThrowIfNull(view);
    this.View = view;
    this.HorizontalRuler = new() { Orientation = Orientation.Horizontal };
    this.VerticalRuler = new() { Orientation = Orientation.Vertical };
    this.Controls.Add(view);
    this.Controls.Add(this.HorizontalRuler);
    this.Controls.Add(this.VerticalRuler);
    this.Controls.Add(_corner);
    this.Controls.Add(_horizontalBar);
    this.Controls.Add(_verticalBar);

    view.ViewportChanged += (_, _) => this.OnViewportChanged();
    view.PointerMoved += (_, p) => {
      this.HorizontalRuler.Position = p.X;
      this.VerticalRuler.Position = p.Y;
    };
    view.Surface.AdornersChanged += (_, _) => this.ShowSelection();
    view.Surface.SceneChanged += (_, _) => this.ShowSelection();
    view.Surface.GuidesChanged += (_, _) => this.ShowGuides();

    this.HookRuler(this.HorizontalRuler, vertical: true);
    this.HookRuler(this.VerticalRuler, vertical: false);
    _horizontalBar.ValueChanged += (_, _) => {
      if (!_syncing)
        view.ScrollOffset = new(_horizontalBar.Value, view.ScrollOffset.Y);
    };
    _verticalBar.ValueChanged += (_, _) => {
      if (!_syncing)
        view.ScrollOffset = new(view.ScrollOffset.X, _verticalBar.Value);
    };
    this.Resize += (_, _) => this.Arrange();
    this.Arrange();
    this.ShowSelection();
    this.ShowGuides();
  }

  /// <summary>The horizontal scroll bar, shown while the content is wider than the view.</summary>
  internal HScrollBar HorizontalBar => _horizontalBar;

  /// <summary>The vertical scroll bar, shown while the content is taller than the view.</summary>
  internal VScrollBar VerticalBar => _verticalBar;

  /// <summary>The framed view.</summary>
  public DesignSurfaceView View { get; }

  /// <summary>The ruler above the view, measuring x; its markers are the vertical guides.</summary>
  public Ruler HorizontalRuler { get; }

  /// <summary>The ruler left of the view, measuring y; its markers are the horizontal guides.</summary>
  public Ruler VerticalRuler { get; }

  /// <summary>Whether the rulers show; on by default.</summary>
  public bool ShowRulers {
    get;
    set {
      if (field == value)
        return;

      field = value;
      this.Arrange();
    }
  } = true;

  /// <summary>The unit both rulers count in; design pixels by default.</summary>
  public RulerUnit Units {
    get => this.HorizontalRuler.Units;
    set {
      this.HorizontalRuler.Units = value;
      this.VerticalRuler.Units = value;
    }
  }

  /// <summary>Lays out the rulers, the corner, the scroll bars and the view.</summary>
  private void Arrange() {
    if (_arranging)
      return;

    _arranging = true;
    try {
      this.ArrangeCore();
    } finally {
      _arranging = false;
    }
  }

  private void ArrangeCore() {
    var rulers = this.ShowRulers;
    var t = rulers ? this.HorizontalRuler.Thickness : 0;
    var bar = this.Theme.ScrollBarSize;
    var content = this.View.ContentSize;
    var width = Math.Max(0, this.Width - t);
    var height = Math.Max(0, this.Height - t);
    var horizontal = content.Width > width;
    var vertical = content.Height > height - (horizontal ? bar : 0);
    horizontal = content.Width > width - (vertical ? bar : 0);
    var viewWidth = Math.Max(0, width - (vertical ? bar : 0));
    var viewHeight = Math.Max(0, height - (horizontal ? bar : 0));

    this.HorizontalRuler.Visible = rulers;
    this.VerticalRuler.Visible = rulers;
    _corner.Visible = rulers;
    _corner.Bounds = new(0, 0, t, t);
    this.HorizontalRuler.Bounds = new(t, 0, viewWidth, t);
    this.VerticalRuler.Bounds = new(0, t, t, viewHeight);
    this.View.Bounds = new(t, t, viewWidth, viewHeight);
    _horizontalBar.Visible = horizontal;
    _verticalBar.Visible = vertical;
    _horizontalBar.Bounds = new(t, t + viewHeight, viewWidth, bar);
    _verticalBar.Bounds = new(t + viewWidth, t, bar, viewHeight);
    this.Sync();
  }

  /// <summary>Brings the rulers and scroll bars in line with the view's zoom, scroll offset and content.</summary>
  private void Sync() {
    var view = this.View;
    var zoom = view.Zoom;
    var origin = view.Origin;
    this.HorizontalRuler.Zoom = zoom;
    this.VerticalRuler.Zoom = zoom;
    this.HorizontalRuler.Origin = -origin.X / zoom;
    this.VerticalRuler.Origin = -origin.Y / zoom;

    var content = view.ContentSize;
    _syncing = true;
    try {
      SyncBar(_horizontalBar, content.Width, view.Width, view.ScrollOffset.X);
      SyncBar(_verticalBar, content.Height, view.Height, view.ScrollOffset.Y);
    } finally {
      _syncing = false;
    }

  }

  /// <summary>The view's zoom, scrolling or content changed: the scroll bars may have to come or go.</summary>
  private void OnViewportChanged() {
    if (_arranging)
      this.Sync();
    else
      this.Arrange();
  }

  private static void SyncBar(ScrollBar bar, int content, int viewport, int value) {
    bar.Minimum = 0;
    bar.Maximum = Math.Max(0, content - 1);
    bar.LargeChange = Math.Max(1, viewport);
    bar.SmallChange = 16;
    bar.Value = Math.Clamp(value, 0, Math.Max(0, content - viewport));
  }

  /// <summary>Shades the primary selection's span on both rulers.</summary>
  private void ShowSelection() {
    var surface = this.View.Surface;
    if (surface.Selection.Primary is not { } name || !surface.Scene.Contains(name)) {
      this.HorizontalRuler.HighlightLength = 0;
      this.VerticalRuler.HighlightLength = 0;
      return;
    }

    var bounds = name == DesignDocument.RootName ? new Rectangle(Point.Empty, surface.Scene.Root.Size) : surface.Scene.BoundsOf(name);
    this.HorizontalRuler.HighlightStart = bounds.X;
    this.HorizontalRuler.HighlightLength = bounds.Width;
    this.VerticalRuler.HighlightStart = bounds.Y;
    this.VerticalRuler.HighlightLength = bounds.Height;
  }

  /// <summary>Marks the surface's guides on the rulers.</summary>
  private void ShowGuides() {
    Fill(this.HorizontalRuler.Markers, this.View.Surface.VerticalGuides);
    Fill(this.VerticalRuler.Markers, this.View.Surface.HorizontalGuides);

    static void Fill(RulerMarkerCollection markers, IList<int> guides) {
      if (markers.Count == guides.Count && markers.Select(m => (int)Math.Round(m)).SequenceEqual(guides))
        return;

      markers.Clear();
      foreach (var guide in guides)
        markers.Add(guide);
    }
  }

  /// <summary>Turns a ruler's guide drags into guides on the surface.</summary>
  private void HookRuler(Ruler ruler, bool vertical) {
    ruler.GuideDragStarted += (_, e) => this.PreviewGuide(vertical, e);
    ruler.GuideDragged += (_, e) => this.PreviewGuide(vertical, e);
    ruler.GuideDropped += (_, e) => this.DropGuide(vertical, e);
  }

  /// <summary>Whether a ruler drag is over the form: past the ruler's inner edge for a new guide, anywhere but beyond its outer edge for a marker.</summary>
  private bool IsOnSurface(bool vertical, RulerGuideEventArgs e) {
    var ruler = vertical ? this.HorizontalRuler : this.VerticalRuler;
    var across = vertical ? e.Location.Y : e.Location.X;
    return e.MarkerIndex >= 0 ? across >= 0 : across >= (vertical ? ruler.Height : ruler.Width);
  }

  /// <summary>A guide drag moved: previews the guide on the form while the pointer is over it.</summary>
  /// <param name="vertical">Whether the guide is vertical (from the horizontal ruler).</param>
  /// <param name="e">The ruler's drag.</param>
  internal void PreviewGuide(bool vertical, RulerGuideEventArgs e)
    => this.View.ShowGuidePreview(vertical, this.IsOnSurface(vertical, e) ? (int)Math.Round(e.Position) : null);

  /// <summary>A guide drag ended: adds the new guide, moves the marker's guide, or removes it when dragged off the ruler away from the form.</summary>
  /// <param name="vertical">Whether the guide is vertical (from the horizontal ruler).</param>
  /// <param name="e">The ruler's drop.</param>
  internal void DropGuide(bool vertical, RulerGuideEventArgs e) {
    this.View.ShowGuidePreview(vertical, null);
    var guides = vertical ? this.View.Surface.VerticalGuides : this.View.Surface.HorizontalGuides;
    var position = (int)Math.Round(e.Position);
    var onSurface = this.IsOnSurface(vertical, e);
    if (e.MarkerIndex < 0) {
      if (onSurface)
        guides.Add(position);
    } else if (e.MarkerIndex < guides.Count) {
      if (onSurface)
        guides[e.MarkerIndex] = position;
      else
        guides.RemoveAt(e.MarkerIndex);
    }

    this.ShowGuides();
  }
}
