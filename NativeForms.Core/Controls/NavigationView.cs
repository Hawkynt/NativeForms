using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>
/// A left navigation rail — the modern app-shell side bar: a vertical list of icon + caption items with a
/// hamburger button that collapses the rail to icons-only, an accent stripe on the selected item, and
/// <see cref="SelectedIndexChanged"/> so the host swaps the content region beside it. Owner-drawn and
/// native-themed; icons come from an <see cref="ImageList"/>.
/// </summary>
/// <remarks>
/// <see cref="PaneDisplayMode"/> picks how the pane opens: <see cref="NavigationViewPaneDisplayMode.Inline"/>
/// pushes the content aside, <see cref="NavigationViewPaneDisplayMode.CompactOverlay"/> keeps an icon rail
/// and floats the open pane over the content, and <see cref="NavigationViewPaneDisplayMode.Minimal"/> shows
/// only the hamburger button and slides the pane in over the content. An overlay pane closes on a click
/// outside it (light dismiss), on Escape and after a selection; it slides open and shut over 150 ms unless
/// the desktop asks for reduced motion.
/// </remarks>
[DesignerCategory("Menus and navigation")]
public class NavigationView : OwnerDrawnControl {
  private const int _RowHeight = 34;
  private const int _IconZone = 40;
  private const int _CollapsedWidth = 44;
  private const int _Stripe = 3;
  private const int _DefaultOpenPaneLength = 240;
  private const double _SlideMilliseconds = 150;

  private readonly List<(string Text, int ImageIndex)> _items = [];

  /// <summary>The icon source for the item images.</summary>
  public ImageList? ImageList {
    get => field;
    set { if (field != value) { field = value; this.Invalidate(); } }
  }

  /// <summary>Adds a navigation item; returns its index.</summary>
  public int AddItem(string text, int imageIndex = -1) {
    _items.Add((text ?? string.Empty, imageIndex));
    if (_selectedIndex < 0)
      _selectedIndex = 0;

    this.Invalidate();
    return _items.Count - 1;
  }

  /// <summary>The item captions, top to bottom.</summary>
  public IReadOnlyList<string> Items => _items.ConvertAll(i => i.Text);

  /// <summary>The selected item, or <c>-1</c> when empty.</summary>
  public int SelectedIndex {
    get => _selectedIndex;
    set {
      value = _items.Count == 0 ? -1 : Math.Clamp(value, 0, _items.Count - 1);
      if (_selectedIndex == value)
        return;

      _selectedIndex = value;
      this.Invalidate();
      this.OnSelectedIndexChanged(EventArgs.Empty);
    }
  }

  private int _selectedIndex = -1;

  private int _expandedWidth;

  /// <summary>Whether the rail is collapsed to an icons-only strip. Toggled by the hamburger button.
  /// Collapsing narrows the rail to <see cref="_CollapsedWidth"/> and expanding restores the width it
  /// had before, so the content region beside it reflows automatically.</summary>
  public bool Collapsed {
    get => field;
    set {
      if (field == value)
        return;

      if (this.PaneDisplayMode != NavigationViewPaneDisplayMode.Inline) {
        // The overlay modes keep their own footprint; Collapsed maps onto the floating pane.
        field = value;
        this.IsPaneOpen = !value;
        this.OnCollapsedChanged(EventArgs.Empty);
        return;
      }

      if (value)
        _expandedWidth = this.Width;

      field = value;
      this.Width = value ? _CollapsedWidth : Math.Max(_CollapsedWidth, _expandedWidth);
      this.Invalidate();
      this.OnCollapsedChanged(EventArgs.Empty);
    }
  }

  /// <summary>Raised when <see cref="SelectedIndex"/> changes.</summary>
  public event EventHandler? SelectedIndexChanged;

  /// <summary>Raised when <see cref="Collapsed"/> changes — the host resizes the rail in response.</summary>
  public event EventHandler? CollapsedChanged;

  /// <summary>Raises <see cref="SelectedIndexChanged"/>.</summary>
  protected virtual void OnSelectedIndexChanged(EventArgs e) => this.SelectedIndexChanged?.Invoke(this, e);

  /// <summary>Raises <see cref="CollapsedChanged"/>.</summary>
  protected virtual void OnCollapsedChanged(EventArgs e) => this.CollapsedChanged?.Invoke(this, e);

  /// <summary>The width the rail wants: a fixed strip while collapsed or in an overlay mode, otherwise its
  /// current width.</summary>
  public int PreferredWidth => this.Collapsed || this.PaneDisplayMode != NavigationViewPaneDisplayMode.Inline
      ? _CollapsedWidth
      : Math.Max(_CollapsedWidth, this.Width);

  /// <summary>
  /// How the pane opens. Switching to <see cref="NavigationViewPaneDisplayMode.CompactOverlay"/> narrows
  /// the control to its icon rail; <see cref="NavigationViewPaneDisplayMode.Minimal"/> shrinks it to the
  /// hamburger button. The bounds the control had in <see cref="NavigationViewPaneDisplayMode.Inline"/>
  /// come back when it returns there. An open overlay pane closes on any switch.
  /// </summary>
  public NavigationViewPaneDisplayMode PaneDisplayMode {
    get => field;
    set {
      if (field == value)
        return;

      this.ClosePane(animate: false);
      if (field == NavigationViewPaneDisplayMode.Inline)
        _inlineSize = this.Size;

      field = value;
      this.Size = value switch {
        NavigationViewPaneDisplayMode.CompactOverlay => new Size(_CollapsedWidth, _inlineSize.Height),
        NavigationViewPaneDisplayMode.Minimal => new Size(_CollapsedWidth, _RowHeight),
        _ => _inlineSize,
      };
      this.Invalidate();
      this.OnPaneDisplayModeChanged(EventArgs.Empty);
    }
  }

  private Size _inlineSize;

  /// <summary>The width of the open pane in the overlay modes. Defaults to 240.</summary>
  public int OpenPaneLength {
    get => field;
    set => field = Math.Max(_CollapsedWidth, value);
  } = _DefaultOpenPaneLength;

  /// <summary>
  /// Whether the pane is open: in <see cref="NavigationViewPaneDisplayMode.Inline"/> the opposite of
  /// <see cref="Collapsed"/>; in the overlay modes whether the pane floats over the content.
  /// </summary>
  public bool IsPaneOpen {
    get => this.PaneDisplayMode == NavigationViewPaneDisplayMode.Inline ? !this.Collapsed : _overlayOpen;
    set {
      if (this.PaneDisplayMode == NavigationViewPaneDisplayMode.Inline) {
        this.Collapsed = !value;
        return;
      }

      if (value)
        this.OpenPane();
      else
        this.ClosePane(animate: true);
    }
  }

  /// <summary>Raised when <see cref="PaneDisplayMode"/> changes.</summary>
  public event EventHandler? PaneDisplayModeChanged;

  /// <summary>Raised when an overlay pane opens.</summary>
  public event EventHandler? PaneOpened;

  /// <summary>Raised when an overlay pane closes.</summary>
  public event EventHandler? PaneClosed;

  /// <summary>Raises <see cref="PaneDisplayModeChanged"/>.</summary>
  protected virtual void OnPaneDisplayModeChanged(EventArgs e) => this.PaneDisplayModeChanged?.Invoke(this, e);

  /// <summary>Raises <see cref="PaneOpened"/>.</summary>
  protected virtual void OnPaneOpened(EventArgs e) => this.PaneOpened?.Invoke(this, e);

  /// <summary>Raises <see cref="PaneClosed"/>.</summary>
  protected virtual void OnPaneClosed(EventArgs e) => this.PaneClosed?.Invoke(this, e);

  // ---- The overlay pane ---------------------------------------------------------------------------

  private IPopupPeer? _pane;
  private bool _overlayOpen;
  private bool _animating;
  private double _paneProgress;   // 0 = shut, 1 = fully open
  private bool _paneOpening;

  /// <summary>The overlay pane's current width while it slides, or its full width.</summary>
  internal int OverlayWidth => _CollapsedWidth + (int)Math.Round((this.OpenPaneLength - _CollapsedWidth) * _paneProgress);

  /// <summary>The overlay pane's height: the rail's in compact mode; in minimal mode down to the bottom of
  /// the parent, so it covers the content beside and below the button.</summary>
  internal int OverlayHeight => this.PaneDisplayMode == NavigationViewPaneDisplayMode.Minimal
      ? Math.Max(_RowHeight, (this.Parent is Form form ? form.ClientSize.Height : this.Parent?.Height ?? _inlineSize.Height) - this.Top)
      : this.Height;

  private void OpenPane() {
    if (_overlayOpen || this.Backend is not { } backend)
      return;

    var pane = _pane ??= this.CreatePanePopup(backend);
    _overlayOpen = true;
    var animate = Application.AnimationsAllowed(backend);
    _paneProgress = animate ? 0 : 1;
    pane.ShowAt(this.PointToScreen(Point.Empty), new Size(this.OverlayWidth, this.OverlayHeight));
    this.Invalidate();
    this.OnPaneOpened(EventArgs.Empty);
    if (animate)
      this.StartSlide(opening: true);
  }

  private void ClosePane(bool animate) {
    if (!_overlayOpen)
      return;

    if (animate && Application.AnimationsAllowed(this.Backend) && _pane is not null) {
      this.StartSlide(opening: false);
      return;
    }

    this.FinishClose();
  }

  private void FinishClose() {
    this.StopSlide();
    _overlayOpen = false;
    _paneProgress = 0;
    _pane?.Hide();
    this.Invalidate();
    this.OnPaneClosed(EventArgs.Empty);
  }

  private void StartSlide(bool opening) {
    _paneOpening = opening;
    if (_animating)
      return;

    _animating = true;
    FrameClock.Frame += this.OnSlideFrame;
  }

  private void StopSlide() {
    if (!_animating)
      return;

    _animating = false;
    FrameClock.Frame -= this.OnSlideFrame;
  }

  private void OnSlideFrame(object? sender, FrameEventArgs e) {
    var step = e.Elapsed.TotalMilliseconds / _SlideMilliseconds;
    _paneProgress = Math.Clamp(_paneProgress + (_paneOpening ? step : -step), 0, 1);
    if (!_paneOpening && _paneProgress <= 0) {
      this.FinishClose();
      return;
    }

    _pane?.Resize(new Size(this.OverlayWidth, this.OverlayHeight));
    _pane?.InvalidateAll();
    if (_paneOpening && _paneProgress >= 1)
      this.StopSlide();
  }

  private IPopupPeer CreatePanePopup(IPlatformBackend backend) {
    var pane = backend.CreatePopup(this.OwnerWindowPeer);
    pane.LightDismiss = true;
    pane.Paint += (_, e) => this.PaintPane(e.Graphics, this.Theme, this.OverlayWidth, this.OverlayHeight, expanded: true);
    pane.MouseDown += (_, e) => this.OnPaneMouseDown(e);
    pane.KeyDown += (_, e) => this.OnPaneKeyDown(e);
    pane.Dismissed += (_, _) => {
      if (_overlayOpen)
        this.FinishClose();
    };
    return pane;
  }

  private void OnPaneMouseDown(MouseEventArgs e) {
    if (e.Button != MouseButtons.Left)
      return;

    if (e.Y < _RowHeight) {
      this.ClosePane(animate: true);
      return;
    }

    var index = (e.Y - _RowHeight) / _RowHeight;
    if (index < 0 || index >= _items.Count)
      return;

    this.SelectedIndex = index;
    this.ClosePane(animate: true);
  }

  private void OnPaneKeyDown(KeyEventArgs e) {
    switch (e.KeyCode) {
      case Keys.Escape:
        this.FinishClose();
        this.Focus();
        e.Handled = true;
        break;
      case Keys.Enter:
        this.ClosePane(animate: true);
        this.Focus();
        e.Handled = true;
        break;
      case Keys.Up when this.SelectedIndex > 0:
        this.SelectedIndex--;
        _pane?.InvalidateAll();
        e.Handled = true;
        break;
      case Keys.Down when this.SelectedIndex < _items.Count - 1:
        this.SelectedIndex++;
        _pane?.InvalidateAll();
        e.Handled = true;
        break;
    }
  }

  /// <inheritdoc/>
  private protected override void OnUnrealized() {
    this.StopSlide();
    _overlayOpen = false;
    _pane?.Dispose();
    _pane = null;
    base.OnUnrealized();
  }

  /// <inheritdoc/>
  protected override bool Focusable => true;

  private Rectangle HamburgerRect => new(0, 0, this.Width, _RowHeight);
  private int ItemTop(int i) => _RowHeight + (i * _RowHeight);

  /// <inheritdoc/>
  protected override void OnPaint(PaintEventArgs e) {
    var mode = this.PaneDisplayMode;
    var expanded = mode == NavigationViewPaneDisplayMode.Inline && !this.Collapsed;
    if (mode == NavigationViewPaneDisplayMode.Minimal) {
      // Only the button: the pane lives in the overlay.
      e.Graphics.FillRectangle(this.Theme.HeaderBackground, new Rectangle(0, 0, this.Width, this.Height));
      this.PaintHamburger(e.Graphics, this.Theme);
      return;
    }

    this.PaintPane(e.Graphics, this.Theme, this.Width, this.Height, expanded);
  }

  private void PaintHamburger(IGraphics g, ITheme theme) {
    var h = this.HamburgerRect;
    for (var i = 0; i < 3; ++i)
      g.DrawLine(theme.ControlText, 14, h.Y + 12 + (i * 5), 26, h.Y + 12 + (i * 5), 2);
  }

  // The rail or the overlay pane: the hamburger row, then the items with captions when expanded.
  private void PaintPane(IGraphics g, ITheme theme, int width, int height, bool expanded) {
    var backend = this.Backend;
    g.FillRectangle(theme.HeaderBackground, new Rectangle(0, 0, width, height));

    // The hamburger toggle at the top.
    this.PaintHamburger(g, theme);

    for (var i = 0; i < _items.Count; ++i) {
      var row = new Rectangle(0, this.ItemTop(i), width, _RowHeight);
      var selected = i == this.SelectedIndex;
      if (selected) {
        g.FillRectangle(Blend(theme.Accent, theme.HeaderBackground, 0.18), row);
        g.FillRectangle(theme.Accent, new Rectangle(0, row.Y, _Stripe, row.Height));
      }

      var item = _items[i];
      if (this.ImageList is { } images && item.ImageIndex >= 0 && item.ImageIndex < images.Count && backend is { }) {
        var size = images.SizeAt(backend.GetDpiScale());
        images.Draw(g, backend, theme, item.ImageIndex, new Rectangle(((_IconZone - size.Width) / 2) + _Stripe, row.Y + ((_RowHeight - size.Height) / 2), size.Width, size.Height), this.Enabled ? ImageDrawState.Normal : ImageDrawState.Disabled);
      }

      if (expanded && width > _IconZone + 6)
        g.DrawText(item.Text, this.Font, selected ? theme.ControlText : theme.HeaderText,
            new Rectangle(_IconZone, row.Y, width - _IconZone - 6, _RowHeight), ContentAlignment.MiddleLeft);
    }

    g.DrawLine(theme.Border, width - 1, 0, width - 1, height); // divider against the content
  }

  /// <inheritdoc/>
  protected override void OnMouseDown(MouseEventArgs e) {
    this.Focus();
    if (e.Button != MouseButtons.Left)
      return;

    if (this.HamburgerRect.Contains(e.Location)) {
      if (this.PaneDisplayMode == NavigationViewPaneDisplayMode.Inline)
        this.Collapsed = !this.Collapsed;
      else
        this.IsPaneOpen = !this.IsPaneOpen;

      return;
    }

    if (this.PaneDisplayMode == NavigationViewPaneDisplayMode.Minimal)
      return;

    var index = (e.Y - _RowHeight) / _RowHeight;
    if (index >= 0 && index < _items.Count)
      this.SelectedIndex = index;
  }

  /// <inheritdoc/>
  protected override void OnKeyDown(KeyEventArgs e) {
    switch (e.KeyCode) {
      case Keys.Escape when _overlayOpen:
        this.FinishClose();
        e.Handled = true;
        break;
      case Keys.Up when this.SelectedIndex > 0:
        this.SelectedIndex--;
        e.Handled = true;
        break;
      case Keys.Down when this.SelectedIndex < _items.Count - 1:
        this.SelectedIndex++;
        e.Handled = true;
        break;
    }
  }

  private static Color Blend(Color a, Color b, double t)
      => Color.FromArgb(255,
          (int)Math.Round((a.R * t) + (b.R * (1 - t))),
          (int)Math.Round((a.G * t) + (b.G * (1 - t))),
          (int)Math.Round((a.B * t) + (b.B * (1 - t))));
}

/// <summary>How a <see cref="NavigationView"/> shows its pane.</summary>
public enum NavigationViewPaneDisplayMode {
  /// <summary>The pane sits beside the content and pushes it aside as it expands (the original behaviour).</summary>
  Inline,

  /// <summary>An icon rail sits beside the content; the expanded pane floats over the content without moving
  /// it and closes on a click outside.</summary>
  CompactOverlay,

  /// <summary>Only the hamburger button shows; the pane slides in over the content.</summary>
  Minimal,
}
