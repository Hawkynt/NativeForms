using System.Drawing;

namespace Hawkynt.NativeForms.Diagrams;

public partial class DiagramControl {
  /// <summary>What a pressed button is doing.</summary>
  private enum Drag : byte { None, Pressed, Panning, Slider }

  private HoverTip? _tip;
  private DiagramElement? _hovered;
  private HashSet<DiagramElement>? _selected;
  private Point _pressedAt;
  private Point _dragFrom;
  private MouseButtons _pressedWith;
  private Drag _drag;

  /// <summary>Whether a tip names the element under the pointer.</summary>
  public bool EnableTooltips { get; set; } = true;

  /// <summary>What brings the tip up.</summary>
  public DiagramTooltipTrigger TooltipTrigger { get; set; } = DiagramTooltipTrigger.Hover;

  /// <summary>What a click selects.</summary>
  public DiagramSelectionMode SelectionMode {
    get;
    set {
      field = value;
      if (value == DiagramSelectionMode.None)
        this.ClearSelection();
    }
  }

  /// <summary>Raised when a <see cref="DiagramNode"/> is clicked.</summary>
  public event EventHandler<DiagramNodeEventArgs>? NodeClicked;

  /// <summary>Raised when a <see cref="DiagramEdge"/> is clicked.</summary>
  public event EventHandler<DiagramEdgeEventArgs>? EdgeClicked;

  /// <summary>Raised when a <see cref="DiagramSankeyLink"/> is clicked.</summary>
  public event EventHandler<DiagramLinkEventArgs>? LinkClicked;

  /// <summary>Raised when an element of any kind is clicked, before the event of its kind.</summary>
  public event EventHandler<DiagramElementEventArgs>? ElementClicked;

  /// <summary>Raised when the pointer moves onto another <see cref="DiagramNode"/>.</summary>
  public event EventHandler<DiagramNodeEventArgs>? NodeHovered;

  /// <summary>Raised when the pointer moves onto another <see cref="DiagramEdge"/>.</summary>
  public event EventHandler<DiagramEdgeEventArgs>? EdgeHovered;

  /// <summary>Raised when the pointer moves onto another element of any kind.</summary>
  public event EventHandler<DiagramElementEventArgs>? ElementHovered;

  /// <summary>Raised when <see cref="SelectedElements"/> changed.</summary>
  public event EventHandler? SelectionChanged;

  /// <summary>Raises <see cref="NodeClicked"/>.</summary>
  protected virtual void OnNodeClicked(DiagramNodeEventArgs e) => this.NodeClicked?.Invoke(this, e);

  /// <summary>Raises <see cref="EdgeClicked"/>.</summary>
  protected virtual void OnEdgeClicked(DiagramEdgeEventArgs e) => this.EdgeClicked?.Invoke(this, e);

  /// <summary>Raises <see cref="LinkClicked"/>.</summary>
  protected virtual void OnLinkClicked(DiagramLinkEventArgs e) => this.LinkClicked?.Invoke(this, e);

  /// <summary>Raises <see cref="ElementClicked"/>.</summary>
  protected virtual void OnElementClicked(DiagramElementEventArgs e) => this.ElementClicked?.Invoke(this, e);

  /// <summary>Raises <see cref="NodeHovered"/>.</summary>
  protected virtual void OnNodeHovered(DiagramNodeEventArgs e) => this.NodeHovered?.Invoke(this, e);

  /// <summary>Raises <see cref="EdgeHovered"/>.</summary>
  protected virtual void OnEdgeHovered(DiagramEdgeEventArgs e) => this.EdgeHovered?.Invoke(this, e);

  /// <summary>Raises <see cref="ElementHovered"/>.</summary>
  protected virtual void OnElementHovered(DiagramElementEventArgs e) => this.ElementHovered?.Invoke(this, e);

  /// <summary>Raises <see cref="SelectionChanged"/>.</summary>
  protected virtual void OnSelectionChanged(EventArgs e) => this.SelectionChanged?.Invoke(this, e);

  /// <summary>The selected elements, in no particular order.</summary>
  [ComponentModel.DesignerBrowsable(false)]
  public IReadOnlyCollection<DiagramElement> SelectedElements => (IReadOnlyCollection<DiagramElement>?)_selected ?? [];

  /// <summary>The element under the pointer, or <see langword="null"/>.</summary>
  [ComponentModel.DesignerBrowsable(false)]
  public DiagramElement? HoveredElement => _hovered;

  /// <summary>Whether an element is selected.</summary>
  public bool IsSelected(DiagramElement element) => _selected?.Contains(element) == true;

  /// <summary>Selects or unselects an element.</summary>
  public void SetSelected(DiagramElement element, bool selected) {
    ArgumentNullException.ThrowIfNull(element);
    if (selected ? (_selected ??= []).Add(element) : _selected?.Remove(element) == true)
      this.SelectionMoved();
  }

  /// <summary>Unselects everything.</summary>
  public void ClearSelection() {
    if (_selected is not { Count: > 0 })
      return;

    _selected.Clear();
    this.SelectionMoved();
  }

  private void SelectionMoved() {
    this.Invalidate();
    this.OnSelectionChanged(EventArgs.Empty);
  }

  /// <summary>What lies at a point of the control: an element, the legend, the title, the plot.</summary>
  public DiagramHitTestResult HitTest(int x, int y) => this.HitTest(new Point(x, y));

  /// <summary>What lies at a point of the control: an element, the legend, the title, the plot.</summary>
  public DiagramHitTestResult HitTest(Point location) {
    this.EnsureLayout(null);
    var layout = _layout!;
    if (layout.LegendBounds.Contains(location))
      return new(DiagramHitTestElement.Legend);
    if (layout.Title.Contains(location) || layout.Subtitle.Contains(location))
      return new(DiagramHitTestElement.Title);
    if (!layout.Plot.Contains(location))
      return new(DiagramHitTestElement.None);

    if (this.ElementAt(location) is not { } element)
      return new(DiagramHitTestElement.PlotArea);

    return new(element.Kind, element, this.HitBounds(element));
  }

  private DiagramElement? ElementAt(Point location) {
    this.EnsureLayout(null);
    var layout = _layout!;
    if (!layout.Plot.Contains(location) || layout.LegendBounds.Contains(location))
      return null;

    if (layout.Hits is { } hits) {
      var at = this.BeforeZoom(layout, location);
      foreach (var (element, box) in hits)
        if (box.Contains(at))
          return element;
    }

    var view = this.CurrentView(layout);
    return layout.Scene.HitTest(view.ToScene(location), this.Scale(4) / view.Scale);
  }

  /// <summary>Where a point of the control is at a zoom of 1.</summary>
  private PointF BeforeZoom(LayoutState layout, Point at)
    => new((at.X - layout.Plot.X - _pan.X) / this.ZoomLevel + layout.Plot.X, (at.Y - layout.Plot.Y - _pan.Y) / this.ZoomLevel + layout.Plot.Y);

  /// <summary>What an element covers in the control.</summary>
  internal Rectangle HitBounds(DiagramElement element) {
    this.EnsureLayout(null);
    if (_layout!.Hits is { } hits)
      foreach (var (hit, box) in hits)
        if (ReferenceEquals(hit, element))
          return Rectangle.Round(new RectangleF(
              (box.X - _layout.Plot.X) * this.ZoomLevel + _layout.Plot.X + _pan.X,
              (box.Y - _layout.Plot.Y) * this.ZoomLevel + _layout.Plot.Y + _pan.Y,
              box.Width * this.ZoomLevel, box.Height * this.ZoomLevel));

    var bounds = _layout!.Scene.BoundsOf(element);
    return bounds.IsEmpty ? Rectangle.Empty : this.CurrentView(_layout).ToDevice(bounds);
  }

  /// <inheritdoc/>
  protected override void OnMouseWheel(MouseEventArgs e) {
    ArgumentNullException.ThrowIfNull(e);
    if (!this.EnableZoom || e.Delta == 0 || !this.PlotArea.Contains(e.Location)) {
      base.OnMouseWheel(e);
      return;
    }

    this.ZoomAt(e.Delta > 0 ? this.ZoomLevel * (1 + this.ZoomStep) : this.ZoomLevel / (1 + this.ZoomStep), e.Location);
  }

  /// <inheritdoc/>
  protected override void OnMouseDown(MouseEventArgs e) {
    ArgumentNullException.ThrowIfNull(e);
    base.OnMouseDown(e);
    this.EndZoomEdit(apply: true);
    if (e.Button == MouseButtons.Left && this.PressZoomIndicator(e.Location))
      return;

    _pressedAt = _dragFrom = e.Location;
    _pressedWith = e.Button;
    _drag = Drag.Pressed;
  }

  /// <inheritdoc/>
  protected override void OnMouseMove(MouseEventArgs e) {
    ArgumentNullException.ThrowIfNull(e);
    base.OnMouseMove(e);
    switch (_drag) {
      case Drag.Slider:
        this.DragSlider(e.X);
        return;
      case Drag.Pressed when this.StartsPan(e.Location):
        _drag = Drag.Panning;
        _tip?.Hide();
        this.SetRegionCursor(Cursors.SizeAll);
        break;
    }

    if (_drag == Drag.Panning) {
      this.PanOffset = new(_pan.X + e.X - _dragFrom.X, _pan.Y + e.Y - _dragFrom.Y);
      _dragFrom = e.Location;
      return;
    }

    this.Hover(e.Location);
  }

  /// <summary>Whether the pointer left the place it was pressed at with a button that drags: the middle one always, the left one while the picture does not simply fit.</summary>
  private bool StartsPan(Point at) {
    if (_pressedWith != MouseButtons.Middle && (_pressedWith != MouseButtons.Left || !this.IsUserZoomed) || !this.PlotArea.Contains(_pressedAt))
      return false;

    var far = this.Scale(4);
    return Math.Abs(at.X - _pressedAt.X) >= far || Math.Abs(at.Y - _pressedAt.Y) >= far;
  }

  /// <inheritdoc/>
  protected override void OnMouseUp(MouseEventArgs e) {
    ArgumentNullException.ThrowIfNull(e);
    base.OnMouseUp(e);
    var drag = _drag;
    _drag = Drag.None;
    switch (drag) {
      case Drag.Panning:
        this.SetRegionCursor(null);
        return;
      case Drag.Pressed when e.Button == MouseButtons.Left:
        this.ClickAt(e);
        return;
    }
  }

  private void ClickAt(MouseEventArgs e) {
    var element = this.ElementAt(e.Location);
    if (this.SelectionMode != DiagramSelectionMode.None)
      this.Select(element, this.SelectionMode == DiagramSelectionMode.Multiple && (e.Modifiers & KeyModifiers.Control) != 0);
    if (element is null)
      return;

    if (this.EnableTooltips && this.TooltipTrigger is DiagramTooltipTrigger.Click or DiagramTooltipTrigger.Both)
      this.ShowTip(element, e.Location);
    this.OnElementClicked(new(element, this.HitBounds(element)));
    switch (element) {
      case DiagramNode node:
        this.OnNodeClicked(new(node));
        break;
      case DiagramEdge edge:
        this.OnEdgeClicked(new(edge));
        break;
      case DiagramSankeyLink link:
        this.OnLinkClicked(new(link));
        break;
    }
  }

  private void Select(DiagramElement? element, bool add) {
    if (add) {
      if (element is not null)
        this.SetSelected(element, !this.IsSelected(element));
      return;
    }

    if (element is null) {
      this.ClearSelection();
      return;
    }

    if (_selected is { Count: 1 } && _selected.Contains(element))
      return;

    var selected = _selected ??= [];
    selected.Clear();
    selected.Add(element);
    this.SelectionMoved();
  }

  private void Hover(Point at) {
    var element = this.ElementAt(at);
    if (ReferenceEquals(element, _hovered))
      return;

    _hovered = element;
    this.Invalidate();
    if (element is null) {
      _tip?.Hide();
      return;
    }

    if (this.EnableTooltips && this.TooltipTrigger is DiagramTooltipTrigger.Hover or DiagramTooltipTrigger.Both)
      this.ShowTip(element, at);
    else
      _tip?.Hide();

    this.OnElementHovered(new(element, this.HitBounds(element)));
    switch (element) {
      case DiagramNode node:
        this.OnNodeHovered(new(node));
        break;
      case DiagramEdge edge:
        this.OnEdgeHovered(new(edge));
        break;
    }
  }

  private void ShowTip(DiagramElement element, Point at) {
    _hovered = element;
    var tip = _tip ??= new(this, this.HoveredTipText);
    tip.Location = at;
    tip.Arm();
  }

  internal string? HoveredTipText() => _hovered?.Describe();

  /// <inheritdoc/>
  protected override void OnMouseLeave(EventArgs e) {
    base.OnMouseLeave(e);
    _tip?.Hide();
    if (_hovered is null)
      return;

    _hovered = null;
    this.Invalidate();
  }

  /// <inheritdoc/>
  protected override void OnKeyDown(KeyEventArgs e) {
    ArgumentNullException.ThrowIfNull(e);
    var step = this.Scale(40);
    switch (e.KeyCode) {
      case Keys.Add or Keys.Oemplus when this.EnableZoom:
        this.ZoomAboutMiddle(1 + this.ZoomStep);
        break;
      case Keys.Subtract or Keys.OemMinus when this.EnableZoom:
        this.ZoomAboutMiddle(1 / (1 + this.ZoomStep));
        break;
      case Keys.D0 or Keys.NumPad0 when (e.Modifiers & KeyModifiers.Control) != 0 && this.EnableZoom:
        this.ResetZoom();
        break;
      case Keys.Left when this.IsUserZoomed:
        this.PanOffset = new(_pan.X + step, _pan.Y);
        break;
      case Keys.Right when this.IsUserZoomed:
        this.PanOffset = new(_pan.X - step, _pan.Y);
        break;
      case Keys.Up when this.IsUserZoomed:
        this.PanOffset = new(_pan.X, _pan.Y + step);
        break;
      case Keys.Down when this.IsUserZoomed:
        this.PanOffset = new(_pan.X, _pan.Y - step);
        break;
      default:
        base.OnKeyDown(e);
        return;
    }

    e.Handled = true;
  }
}
