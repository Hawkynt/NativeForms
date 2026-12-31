using System.Drawing;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>
/// An owner-drawn container split into two <see cref="Panel"/>s by a draggable bar. The panels are
/// permanent nested children; the splitter is the only strip of the control's own surface left
/// exposed, so mouse input there drags it — with live relayout while the button is held, a cancelable
/// <see cref="SplitterMoving"/> before every step and a single <see cref="SplitterMoved"/> once it is released.
/// Arrow keys nudge the splitter when it has focus.
/// </summary>
[DesignerCategory("Containers and layout")]
public partial class SplitContainer : OwnerDrawnControl, IContainerControl {
  /// <summary>The Windows Forms default of 150×100.</summary>
  protected override Size DefaultSize => new(150, 100);

  private const int _KeyboardStep = 8;
  private const int _GripDotCount = 3;
  private const int _GripDotSize = 2;
  private const int _GripDotSpacing = 6;

  private int _splitterDistance = 50;
  private bool _dragging;

  /// <summary>The pointer's split-axis coordinate when the drag started.</summary>
  private int _dragAnchor;

  /// <summary>The distance when the drag started; <see cref="SplitterIncrement"/> steps count from it.</summary>
  private int _dragStartDistance;

  /// <summary>Whether the sizing cursor is currently pushed, so a move across the band only talks
  /// to the peer on an actual transition.</summary>
  private bool _sizingCursor;

  /// <summary>The split-axis extent at the previous layout; the reference the
  /// <see cref="FixedPanel"/> resize policies work against.</summary>
  private int _lastExtent;

  /// <summary>Creates a split container with its two panels already parented.</summary>
  public SplitContainer() {
    this.Panel1 = new();
    this.Panel2 = new();
    this.Controls.AddRange(this.Panel1, this.Panel2);
  }

  /// <summary>The left (or top) panel.</summary>
  public Panel Panel1 { get; }

  /// <summary>The right (or bottom) panel.</summary>
  public Panel Panel2 { get; }

  /// <summary>
  /// The direction of the splitter bar. The default <see cref="Orientation.Vertical"/> puts the
  /// panels side by side; <see cref="Orientation.Horizontal"/> stacks them.
  /// </summary>
  public Orientation Orientation {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      if (_lastExtent > 0)
        _lastExtent = this.Extent;
      this.LayoutPanels();
      this.Invalidate();
    }
  } = Orientation.Vertical;

  /// <summary>
  /// Which panel keeps its size when the container resizes. The default
  /// <see cref="Hawkynt.NativeForms.FixedPanel.None"/> scales <see cref="SplitterDistance"/>
  /// proportionally — the Windows Forms default behavior.
  /// </summary>
  public FixedPanel FixedPanel { get; set; }

  /// <summary>
  /// Whether <see cref="Panel1"/> is collapsed: its peer hides and <see cref="Panel2"/> takes the
  /// whole area, with no splitter to drag. Collapsing it un-collapses <see cref="Panel2"/> — only
  /// one panel can be collapsed at a time, like the classic control.
  /// </summary>
  public bool Panel1Collapsed {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      if (value && this.Panel2Collapsed)
        this.Panel2Collapsed = false;

      this.Panel1.PushPeerVisibleTree();
      this.LayoutPanels();
      this.Invalidate();
    }
  }

  /// <summary>
  /// Whether <see cref="Panel2"/> is collapsed: its peer hides and <see cref="Panel1"/> takes the
  /// whole area, with no splitter to drag. Collapsing it un-collapses <see cref="Panel1"/> — only
  /// one panel can be collapsed at a time, like the classic control.
  /// </summary>
  public bool Panel2Collapsed {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      if (value && this.Panel1Collapsed)
        this.Panel1Collapsed = false;

      this.Panel2.PushPeerVisibleTree();
      this.LayoutPanels();
      this.Invalidate();
    }
  }

  /// <summary>
  /// The pixel size of <see cref="Panel1"/> along the split axis. Assignments clamp to
  /// <see cref="Panel1MinSize"/>/<see cref="Panel2MinSize"/> against the current control size; one
  /// made before the container's first layout (while it still has its default size) is kept as given
  /// and clamped by the first layout that has a size. An assignment that differs raises
  /// <see cref="SplitterMoved"/> with the centre and the upper-left corner of the bar, as in Windows Forms.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
  public int SplitterDistance {
    get => _splitterDistance;
    set {
      if (value == _splitterDistance)
        return;

      ArgumentOutOfRangeException.ThrowIfNegative(value);
      this.ApplyDistance(value);
      this.RaiseSplitterMovedAtBar();
    }
  }

  /// <summary>The thickness of the splitter bar in pixels.</summary>
  public int SplitterWidth {
    get => field;
    set {
      value = Math.Max(1, value);
      if (field == value)
        return;

      field = value;
      this.LayoutPanels();
      this.Invalidate();
    }
  } = 4;

  /// <summary>
  /// The border drawn around the whole container. The panels and the bar lie inside it, so
  /// <see cref="SplitterDistance"/> counts from the inner edge of the border.
  /// </summary>
  public BorderStyle BorderStyle {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      if (_lastExtent > 0)
        _lastExtent = this.Extent; // the border is no resize: FixedPanel has nothing to absorb
      this.ApplyDistance(_splitterDistance);
      this.LayoutPanels();
      this.Invalidate();
    }
  } = BorderStyle.None;

  /// <summary>
  /// Whether the bar is locked: the pointer can neither drag it nor shows the sizing cursor over it, and the
  /// arrow keys leave it alone. <see cref="SplitterDistance"/> can still be set in code.
  /// </summary>
  public bool IsSplitterFixed {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      if (value) {
        _dragging = false;
        this.UpdateSplitterCursor(false);
      }
    }
  }

  /// <summary>
  /// The step in pixels the bar moves by: a drag moves it in whole steps from where it started, an arrow key
  /// by the smallest whole number of steps that is at least 8 px. At least 1; the default 1 follows the pointer.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is less than 1.</exception>
  public int SplitterIncrement {
    get => field;
    set {
      ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
      field = value;
    }
  } = 1;

  /// <summary>The smallest size <see cref="Panel1"/> may be squeezed to.</summary>
  public int Panel1MinSize {
    get => field;
    set {
      field = Math.Max(0, value);
      if (this.ApplyDistance(_splitterDistance))
        this.RaiseSplitterMovedAtBar();
    }
  } = 25;

  /// <summary>The smallest size <see cref="Panel2"/> may be squeezed to.</summary>
  public int Panel2MinSize {
    get => field;
    set {
      field = Math.Max(0, value);
      if (this.ApplyDistance(_splitterDistance))
        this.RaiseSplitterMovedAtBar();
    }
  } = 25;

  /// <summary>
  /// Raised before each step of a drag or keyboard nudge with the position the bar is about to take; set
  /// <see cref="System.ComponentModel.CancelEventArgs.Cancel"/> to keep it where it is for that step, or change
  /// <see cref="SplitterCancelEventArgs.SplitX"/>/<see cref="SplitterCancelEventArgs.SplitY"/> to move it elsewhere.
  /// </summary>
  public event EventHandler<SplitterCancelEventArgs>? SplitterMoving;

  /// <summary>Raised when a splitter move is committed — mouse release, keyboard nudge, or a new <see cref="SplitterDistance"/> set in code — with the pointer and the bar's new upper-left corner.</summary>
  public event EventHandler<SplitterEventArgs>? SplitterMoved;

  /// <inheritdoc/>
  protected override bool Focusable => true;

  /// <summary>A mnemonic inside is found before the same letter outside.</summary>
  protected override bool ProcessDialogChar(char charCode) => this.ActivateOwnMnemonic(charCode) || base.ProcessDialogChar(charCode);

  /// <summary>It is not typed into: a plain letter goes to the mnemonics.</summary>
  protected override bool IsInputChar(char charCode) => false;

  /// <summary>
  /// The control inside the panels that has the focus, or had it last, as Windows Forms'
  /// <c>ContainerControl.ActiveControl</c>; <see langword="null"/> before the focus ever entered them. Assigning
  /// moves the focus there while the focus is inside the split container (to the splitter for
  /// <see langword="null"/>); otherwise it is remembered. Focusing the split container focuses its splitter.
  /// </summary>
  /// <exception cref="ArgumentException">The control is not inside this split container.</exception>
  [DesignerBrowsable(false)]
  public Control? ActiveControl {
    get => ContainerActivation.Get(this);
    set => ContainerActivation.Set(this, value);
  }

  /// <inheritdoc/>
  bool IContainerControl.ActivateControl(Control active) {
    this.ActiveControl = active;
    return ReferenceEquals(this.ActiveControl, active);
  }

  /// <summary>
  /// Moves the focus to the next (or previous) control inside the panels in tab order, from its
  /// <see cref="ActiveControl"/>, as Windows Forms' <c>ContainerControl.ProcessTabKey</c>; <see langword="false"/> at the
  /// last (first) one, so the form's Tab walk goes on past it. Tab and Shift+Tab inside the split container ask it
  /// first; an override that returns <see langword="true"/> keeps the key.
  /// </summary>
  protected virtual bool ProcessTabKey(bool forward) => this.SelectNextControl(this.ActiveControl, forward, tabStopOnly: true, nested: true, wrap: false);

  /// <summary>Called whenever the focus moved to a control inside the panels, as Windows Forms' <c>ContainerControl.UpdateDefaultButton</c>; the base does nothing.</summary>
  protected virtual void UpdateDefaultButton() { }

  /// <summary>The factor its controls were scaled by for the display: the <see cref="Form.AutoScaleFactor"/> of the form it is on (1×1 off a form); see <see cref="UserControl"/>.</summary>
  protected SizeF AutoScaleFactor => this.FindForm()?.AutoScaleFactor ?? new(1f, 1f);

  /// <summary>The <see cref="Form.CurrentAutoScaleDimensions"/> of the form it is on, which scales it; empty off a form.</summary>
  [DesignerBrowsable(false)]
  public SizeF CurrentAutoScaleDimensions => this.FindForm()?.CurrentAutoScaleDimensions ?? SizeF.Empty;

  private static readonly object _autoValidateChangedEvent = new();

  /// <summary>
  /// Whether moving the focus between the controls in the panels validates them, and whether a cancelled
  /// <see cref="Control.Validating"/> keeps the focus, as <see cref="UserControl.AutoValidate"/>;
  /// <see cref="NativeForms.AutoValidate.Inherit"/>, the initial setting, reads back as the setting of the form or
  /// container around it.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is not an <see cref="NativeForms.AutoValidate"/>.</exception>
  [DesignerBrowsable(false)]
  public AutoValidate AutoValidate {
    get => field != AutoValidate.Inherit ? field : AutoValidateFor(this);
    set {
      if (value is < AutoValidate.Inherit or > AutoValidate.EnableAllowFocusChange)
        throw new ArgumentOutOfRangeException(nameof(value), value, null);

      if (field == value)
        return;

      field = value;
      this.OnAutoValidateChanged(EventArgs.Empty);
    }
  } = AutoValidate.Inherit;

  /// <summary>Raised after <see cref="AutoValidate"/> was assigned a different value.</summary>
  public event EventHandler? AutoValidateChanged {
    add => this.AddHandler(_autoValidateChangedEvent, value);
    remove => this.RemoveHandler(_autoValidateChangedEvent, value);
  }

  /// <summary>Raises <see cref="AutoValidateChanged"/>.</summary>
  protected virtual void OnAutoValidateChanged(EventArgs e) => this.RaiseEvent(_autoValidateChangedEvent, e);

  /// <summary>Validates the controls in the panels that can take the focus, in tab order; see <see cref="Form.ValidateChildren()"/>.</summary>
  public bool ValidateChildren() => this.ValidateChildren(ValidationConstraints.Selectable);

  /// <summary>Validates the controls in the panels in tab order; see <see cref="Form.ValidateChildren(ValidationConstraints)"/>.</summary>
  /// <exception cref="ArgumentOutOfRangeException">The flags are not <see cref="ValidationConstraints"/>.</exception>
  public bool ValidateChildren(ValidationConstraints validationConstraints) {
    if ((int)validationConstraints is < 0 or > 0x1F)
      throw new ArgumentOutOfRangeException(nameof(validationConstraints), validationConstraints, null);

    return !this.PerformContainerValidation(validationConstraints);
  }

  /// <summary>Validates the focused control in the panels and its containers up to this one; see <see cref="Form.Validate()"/>.</summary>
  public bool Validate() => this.Validate(checkAutoValidate: false);

  /// <summary>As <see cref="Validate()"/>; see <see cref="Form.Validate(bool)"/>.</summary>
  public bool Validate(bool checkAutoValidate) => this.FindForm() is not { } form || form.ValidateWithin(this, checkAutoValidate, out _);

  internal bool TabKey(bool forward) => this.ProcessTabKey(forward);

  internal void ActiveControlChanged() => this.UpdateDefaultButton();

  /// <summary>Raises <see cref="SplitterMoving"/>; public, as in Windows Forms, so a caller can announce a move it makes itself.</summary>
  public void OnSplitterMoving(SplitterCancelEventArgs e) => this.SplitterMoving?.Invoke(this, e);

  /// <summary>Raises <see cref="SplitterMoved"/>; public, as in Windows Forms.</summary>
  public void OnSplitterMoved(SplitterEventArgs e) => this.SplitterMoved?.Invoke(this, e);

  /// <summary>
  /// The splitter bar, in the container's client coordinates: between the panels, <see cref="SplitterWidth"/> thick,
  /// across the whole inner height (vertical orientation) or width (horizontal). Empty while a panel is collapsed —
  /// there is no bar to grab then.
  /// </summary>
  [DesignerBrowsable(false)]
  public Rectangle SplitterRectangle => this.GetSplitterBounds();

  /// <summary>The border's thickness on each side: 1 for <see cref="BorderStyle.FixedSingle"/>, 2 for <see cref="BorderStyle.Fixed3D"/>.</summary>
  private int BorderWidth => this.BorderStyle switch {
    BorderStyle.FixedSingle => 1,
    BorderStyle.Fixed3D => 2,
    _ => 0,
  };

  /// <summary>The split-axis extent inside the border.</summary>
  private int Extent => Math.Max(0, (this.Orientation == Orientation.Vertical ? this.Width : this.Height) - (2 * this.BorderWidth));

  /// <summary>A collapsed panel's peer hides while its <em>own</em> visibility flag stays untouched,
  /// so un-collapsing restores exactly what was there — the Expander pattern, including combining
  /// with that own flag rather than the ancestor-walking effective getter. The effective
  /// <see cref="Control.Visible"/> does report <see langword="false"/> while collapsed.</summary>
  private protected override bool GetChildPeerVisible(Control child)
      => child.IsVisibleLocal
         && !(this.Panel1Collapsed && ReferenceEquals(child, this.Panel1))
         && !(this.Panel2Collapsed && ReferenceEquals(child, this.Panel2));

  /// <summary>Re-applies the resize policy and both panels' bounds — the split container owns its
  /// panels' bounds, so the base Anchor/Dock engine is replaced wholesale. Each panel then lays
  /// out its own children per their Anchor/Dock like any plain container. When the split-axis
  /// extent changed, <see cref="FixedPanel"/> decides who absorbs it: the default scales
  /// <see cref="SplitterDistance"/> proportionally, a pinned panel keeps its own size. A no-op
  /// while the control has no size yet, so constructing it never clamps the default distance
  /// away.</summary>
  private protected override void OnLayout() {
    if (this.Width == 0 && this.Height == 0)
      return;

    if (!this.HasItsSize) {
      this.LayoutPanels();
      return;
    }

    var extent = this.Extent;
    var previous = _lastExtent;
    _lastExtent = extent;
    if (previous > 0 && extent != previous)
      _splitterDistance = this.FixedPanel switch {
        FixedPanel.Panel1 => _splitterDistance,
        FixedPanel.Panel2 => _splitterDistance + extent - previous,
        _ => (int)((long)_splitterDistance * extent / previous),
      };

    this.ApplyDistance(_splitterDistance);
    this.LayoutPanels();
  }

  /// <summary>Whether the control has the size it is laid out at: one other than its default, or the
  /// default once it is realized. Until then the form has yet to size it (a dock, an anchor), so
  /// neither the distance clamps nor the resize policy starts counting.</summary>
  private bool HasItsSize => this.IsRealized || this.Size != this.DefaultSize;

  private int ClampDistance(int value) {
    // Until the control has its size there is nothing to clamp against: it still has only its
    // default size, which the form's layout (a dock, an anchor) has yet to replace. Keep the request
    // as given, and the first layout with a size clamps it — otherwise a distance set before the
    // form is shown collapses against the default 150 px.
    var extent = this.Extent;
    if (extent == 0 || !this.HasItsSize)
      return value;

    var available = extent - this.SplitterWidth - this.Panel2MinSize;
    return Math.Max(this.Panel1MinSize, Math.Min(value, available));
  }

  /// <summary>Clamps and applies a new distance; returns whether it actually moved.</summary>
  private bool ApplyDistance(int value) {
    var clamped = this.ClampDistance(value);
    if (clamped == _splitterDistance)
      return false;

    _splitterDistance = clamped;
    this.LayoutPanels();
    this.Invalidate();
    return true;
  }

  /// <summary>Recomputes both panels' bounds from the current distance, orientation and size; a
  /// collapsed panel leaves the whole area to the other one.</summary>
  private void LayoutPanels() {
    var inner = this.Inner;
    if (this.Panel1Collapsed) {
      this.Panel2.Bounds = inner;
      return;
    }

    if (this.Panel2Collapsed) {
      this.Panel1.Bounds = inner;
      return;
    }

    var distance = _splitterDistance;
    var splitterWidth = this.SplitterWidth;
    if (this.Orientation == Orientation.Vertical) {
      this.Panel1.Bounds = new(inner.X, inner.Y, distance, inner.Height);
      this.Panel2.Bounds = new(inner.X + distance + splitterWidth, inner.Y, Math.Max(0, inner.Width - distance - splitterWidth), inner.Height);
    } else {
      this.Panel1.Bounds = new(inner.X, inner.Y, inner.Width, distance);
      this.Panel2.Bounds = new(inner.X, inner.Y + distance + splitterWidth, inner.Width, Math.Max(0, inner.Height - distance - splitterWidth));
    }
  }

  /// <summary>The area inside the border, where the panels and the bar lie.</summary>
  private Rectangle Inner {
    get {
      var border = this.BorderWidth;
      return new(border, border, Math.Max(0, this.Width - (2 * border)), Math.Max(0, this.Height - (2 * border)));
    }
  }

  /// <summary>The strip of the control's own surface occupied by the splitter bar; empty (nothing
  /// to grab) while a panel is collapsed.</summary>
  private Rectangle GetSplitterBounds() {
    if (this.Panel1Collapsed || this.Panel2Collapsed)
      return Rectangle.Empty;

    var inner = this.Inner;
    return this.Orientation == Orientation.Vertical
        ? new(inner.X + _splitterDistance, inner.Y, this.SplitterWidth, inner.Height)
        : new(inner.X, inner.Y + _splitterDistance, inner.Width, this.SplitterWidth);
  }

  /// <summary>
  /// Offers a move to <see cref="SplitterMoving"/> and applies what the handlers leave: the proposed distance,
  /// another position they set, or nothing when they cancel. Returns whether the bar moved.
  /// </summary>
  private bool ProposeDistance(int distance, int pointerX, int pointerY) {
    var clamped = this.ClampDistance(distance);
    if (clamped == _splitterDistance)
      return false;

    var border = this.BorderWidth;
    var vertical = this.Orientation == Orientation.Vertical;
    var e = new SplitterCancelEventArgs(pointerX, pointerY, vertical ? border + clamped : border, vertical ? border : border + clamped);
    this.OnSplitterMoving(e);
    return !e.Cancel && this.ApplyDistance((vertical ? e.SplitX : e.SplitY) - border);
  }

  /// <summary>Raises <see cref="SplitterMoved"/> for the bar's current position.</summary>
  private void RaiseSplitterMoved(int pointerX, int pointerY) {
    var bar = this.GetSplitterBounds();
    this.OnSplitterMoved(new(pointerX, pointerY, bar.X, bar.Y));
  }

  /// <summary>Raises <see cref="SplitterMoved"/> for a move made in code, which has no pointer: the bar's centre stands in for it.</summary>
  private void RaiseSplitterMovedAtBar() {
    var bar = this.GetSplitterBounds();
    this.RaiseSplitterMoved(bar.X + (bar.Width / 2), bar.Y + (bar.Height / 2));
  }

  /// <summary>
  /// The shape the splitter band asks for: west-east arrows for a vertical split, north-south for a
  /// horizontal one — the Windows Forms feedback that tells the user the bar is draggable.
  /// </summary>
  private Cursor SizingCursor => this.Orientation == Orientation.Vertical ? Cursors.SizeWE : Cursors.SizeNS;

  /// <summary>
  /// Applies (or releases) the sizing cursor for the splitter band. The band is a region of this
  /// control's own surface rather than a child control, so the shape is pushed as a region cursor
  /// instead of through <see cref="Control.Cursor"/>, which would tint the whole control and every
  /// child. Only real transitions reach the peer, keeping the mouse-move path allocation-free.
  /// </summary>
  private void UpdateSplitterCursor(bool overSplitter) {
    if (_sizingCursor == overSplitter)
      return;

    _sizingCursor = overSplitter;
    this.SetRegionCursor(overSplitter ? this.SizingCursor : null);
  }

  /// <inheritdoc/>
  protected override void OnMouseDown(MouseEventArgs e) {
    this.Focus();
    if (e.Button != MouseButtons.Left || this.IsSplitterFixed || !this.GetSplitterBounds().Contains(e.Location))
      return;

    _dragging = true;
    _dragAnchor = this.Orientation == Orientation.Vertical ? e.X : e.Y;
    _dragStartDistance = _splitterDistance;
  }

  /// <inheritdoc/>
  protected override void OnMouseMove(MouseEventArgs e) {
    // While a drag is in flight the pointer routinely runs ahead of the bar, so the sizing shape
    // stays up regardless of where it currently is — the same as the classic control.
    if (!_dragging) {
      this.UpdateSplitterCursor(!this.IsSplitterFixed && this.GetSplitterBounds().Contains(e.Location));
      return;
    }

    // Whole increments from where the drag started, truncated toward the start.
    var increment = this.SplitterIncrement;
    var delta = (this.Orientation == Orientation.Vertical ? e.X : e.Y) - _dragAnchor;
    this.ProposeDistance(_dragStartDistance + (delta / increment * increment), e.X, e.Y);
  }

  /// <inheritdoc/>
  protected override void OnMouseUp(MouseEventArgs e) {
    if (!_dragging)
      return;

    _dragging = false;
    this.UpdateSplitterCursor(this.GetSplitterBounds().Contains(e.Location));
    this.RaiseSplitterMoved(e.X, e.Y);
  }

  /// <inheritdoc/>
  protected override void OnMouseLeave(EventArgs e) {
    if (!_dragging)
      this.UpdateSplitterCursor(false);
  }

  /// <inheritdoc/>
  protected override void OnKeyDown(KeyEventArgs e) {
    if (this.Panel1Collapsed || this.Panel2Collapsed || this.IsSplitterFixed)
      return; // no splitter to nudge

    var vertical = this.Orientation == Orientation.Vertical;
    var increment = this.SplitterIncrement;
    var step = (_KeyboardStep + increment - 1) / increment * increment;
    int direction;
    switch (e.KeyCode) {
      case Keys.Left when vertical:
      case Keys.Up when !vertical:
        direction = -1;
        break;
      case Keys.Right when vertical:
      case Keys.Down when !vertical:
        direction = 1;
        break;
      default:
        return;
    }

    e.Handled = true;
    var bar = this.GetSplitterBounds();
    var centerX = bar.X + (bar.Width / 2);
    var centerY = bar.Y + (bar.Height / 2);
    if (this.ProposeDistance(_splitterDistance + (direction * step), centerX, centerY))
      this.RaiseSplitterMoved(centerX, centerY);
  }

  /// <inheritdoc/>
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics;
    var theme = this.Theme;
    var full = new Rectangle(0, 0, this.Width, this.Height);
    g.FillRectangle(theme.ControlBackground, full);
    this.PaintBackgroundImage(g, full, e.ClipRectangle);
    switch (this.BorderStyle) {
      case BorderStyle.FixedSingle:
        g.DrawRectangle(theme.Border, new Rectangle(0, 0, this.Width, this.Height));
        break;
      case BorderStyle.Fixed3D:
        // A sunken double edge: the outer frame, and the inner top/left line that deepens it.
        g.DrawRectangle(theme.Border, new Rectangle(0, 0, this.Width, this.Height));
        g.DrawLine(theme.Border, 1, 1, this.Width - 2, 1);
        g.DrawLine(theme.Border, 1, 1, 1, this.Height - 2);
        break;
      case BorderStyle.None:
      default:
        break;
    }

    // A subtle grip: three dots centered on the bar — none while a panel is collapsed.
    var splitter = this.GetSplitterBounds();
    if (splitter.IsEmpty)
      return;

    var centerX = splitter.X + (splitter.Width / 2);
    var centerY = splitter.Y + (splitter.Height / 2);
    for (var i = 0; i < _GripDotCount; ++i) {
      var offset = (i - (_GripDotCount / 2)) * _GripDotSpacing;
      var dot = this.Orientation == Orientation.Vertical
          ? new Rectangle(centerX - (_GripDotSize / 2), centerY + offset - (_GripDotSize / 2), _GripDotSize, _GripDotSize)
          : new Rectangle(centerX + offset - (_GripDotSize / 2), centerY - (_GripDotSize / 2), _GripDotSize, _GripDotSize);
      g.FillRectangle(theme.Border, dot);
    }
  }
}
