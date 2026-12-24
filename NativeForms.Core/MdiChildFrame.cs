using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// The child side of the multiple-document interface: the caption and frame an MDI child form wears inside
/// its container, drawn through <see cref="IGraphics"/> in the platform theme on the canvas the child is
/// realized onto, with the caption buttons, the drag that moves it and the edges that resize it. Created
/// when a form gets an <see cref="Form.MdiParent"/>, so an ordinary form carries none of it.
/// </summary>
internal sealed class MdiChildFrame(MdiClient client) {
  /// <summary>The frame width around a sizable child.</summary>
  internal const int BorderWidth = 4;

  /// <summary>The caption height, buttons included.</summary>
  internal const int CaptionHeight = 22;

  /// <summary>The width of one caption button.</summary>
  internal const int ButtonWidth = 22;

  /// <summary>The width of a minimized child: a caption with room for a short title and its buttons.</summary>
  internal const int MinimizedWidth = 160;

  /// <summary>The height of a minimized child.</summary>
  internal static int MinimizedHeight => CaptionHeight + (2 * BorderWidth);

  /// <summary>The workspace the child lives in.</summary>
  public MdiClient Client { get; } = client;

  /// <summary>The MDI container the workspace fills, or <see langword="null"/> for a workspace placed elsewhere.</summary>
  public Form? Parent => this.Client.Parent as Form;

  /// <summary>Where the child returns to from minimized or maximized; empty while it is restored.</summary>
  public Rectangle RestoreBounds { get; set; }

  /// <summary>Whether the child raised <see cref="Form.Load"/> since it was last realized.</summary>
  public bool Loaded { get; set; }

  /// <summary>Whether the child was laid out on its first show (cascaded or centered) already.</summary>
  public bool Placed { get; set; }

  /// <summary>The child's menu bar while its items are merged into the container's, else <see langword="null"/>.</summary>
  public MenuStrip? MergedMenu { get; set; }

  /// <summary>The items that moved from that menu bar into the container's, in their order.</summary>
  public ToolStripItem[]? MergedItems { get; set; }

  /// <summary>The child's menu bar the first merge hid, and whether it was visible before.</summary>
  private MenuStrip? _hiddenMenu;
  private bool _menuWasVisible;

  /// <summary>Hides the child's menu bar for as long as the child lives in the container.</summary>
  public void HideMenu(MenuStrip menu) {
    if (_hiddenMenu is null) {
      _hiddenMenu = menu;
      _menuWasVisible = menu.IsVisibleLocal;
    }

    menu.Visible = false;
  }

  /// <summary>Gives the child its menu bar back as it leaves the container.</summary>
  public void ShowMenu() {
    if (_hiddenMenu is not { } menu)
      return;

    menu.Visible = _menuWasVisible;
    _hiddenMenu = null;
  }

  private ICanvasPeer? _canvas;
  private IPlatformBackend? _backend;
  private Form? _form;
  private MdiHit _hot;
  private MdiHit _pressed;
  private MdiHit _drag;
  private Point _dragStart;
  private Rectangle _dragBounds;
  private long _lastCaptionPress;

  /// <summary>Hosts <paramref name="form"/> in the workspace, hidden until its first show.</summary>
  public void Join(Form form) {
    form.Visible = false;
    form.Parent?.Controls.Remove(form);
    this.Adopt(form);
    this.Client.Controls.Add(form);
  }

  /// <summary>Takes <paramref name="form"/> on as this frame's child: the client size it had becomes the area inside the frame.</summary>
  public void Adopt(Form form) {
    _form = form;
    var insets = this.Insets(form, FormWindowState.Normal);
    form.Size = new(form.Width + insets.Horizontal, form.Height + insets.Vertical);
  }

  /// <summary>Takes <paramref name="form"/> out of its container, restored, with its client size as before.</summary>
  public void Detach(Form form) {
    if (form.Parent is MdiClient client) {
      if (form.WindowState != FormWindowState.Normal) {
        form.SetMdiWindowState(FormWindowState.Normal);
        if (!this.RestoreBounds.IsEmpty)
          form.Bounds = this.RestoreBounds;
      }

      var insets = this.Insets(form, FormWindowState.Normal);
      client.Controls.Remove(form);
      form.Size = new(Math.Max(0, form.Width - insets.Horizontal), Math.Max(0, form.Height - insets.Vertical));
    }

    this.RestoreBounds = Rectangle.Empty;
  }

  /// <summary>The frame around the client area in the child's current state.</summary>
  public Padding Insets(Form form) => this.Insets(form, form.WindowState);

  /// <summary>The frame around the client area in <paramref name="state"/>: none for a borderless child, the
  /// caption alone for a maximized one in a container without a menu bar to carry its buttons, none at all
  /// with one.</summary>
  public Padding Insets(Form form, FormWindowState state) {
    if (form.FormBorderStyle == FormBorderStyle.None)
      return default(Padding);

    if (state == FormWindowState.Maximized)
      return this.Parent?.MainMenu is { Visible: true } ? default(Padding) : new(0, CaptionHeight, 0, 0);

    return new(BorderWidth, BorderWidth + CaptionHeight, BorderWidth, BorderWidth);
  }

  /// <summary>Whether the child shows its caption at all in its current state.</summary>
  private bool HasCaption(Form form) => this.Insets(form).Top >= CaptionHeight;

  /// <summary>Whether the user can resize the child by its edges.</summary>
  private static bool IsSizable(Form form)
      => form.WindowState == FormWindowState.Normal
          && form.FormBorderStyle is FormBorderStyle.Sizable;

  /// <summary>Wires the canvas the child was realized onto.</summary>
  public void Attach(Form form, ICanvasPeer canvas, IPlatformBackend backend) {
    _form = form;
    _canvas = canvas;
    _backend = backend;
    canvas.SetFocusable(false);
    canvas.Paint += this.OnPaint;
    canvas.MouseDown += this.OnMouseDown;
    canvas.MouseMove += this.OnMouseMove;
    canvas.MouseUp += this.OnMouseUp;
    canvas.MouseLeave += this.OnMouseLeave;
  }

  /// <summary>Unwires the canvas as the child unrealizes; the next show raises Load again.</summary>
  public void Release() {
    if (_canvas is { } canvas) {
      canvas.Paint -= this.OnPaint;
      canvas.MouseDown -= this.OnMouseDown;
      canvas.MouseMove -= this.OnMouseMove;
      canvas.MouseUp -= this.OnMouseUp;
      canvas.MouseLeave -= this.OnMouseLeave;
    }

    _canvas = null;
    _backend = null;
    _hot = _pressed = _drag = MdiHit.None;
    this.Loaded = false;
  }

  /// <summary>Repaints the frame.</summary>
  public void Invalidate() => _canvas?.InvalidateAll();

  /// <summary>Whether the child is the active one of its container.</summary>
  private bool IsActive => _form is { } form && ReferenceEquals(this.Client.ActiveChild, form);

  private void OnPaint(object? sender, PaintEventArgs e) {
    if (_form is not { } form || _backend is not { } backend)
      return;

    var g = e.Graphics;
    var theme = form.ThemeFor(backend);
    var size = form.Size;
    var insets = this.Insets(form);
    var back = form.ExplicitBackColor.IsEmpty ? theme.ControlBackground : form.ExplicitBackColor;
    g.FillRectangle(back, new(0, 0, size.Width, size.Height));
    if (insets == default(Padding))
      return;

    var active = this.IsActive;
    if (insets.Left > 0) {
      g.DrawRectangle(theme.Border, new(0, 0, size.Width - 1, size.Height - 1));
      var inner = new Rectangle(insets.Left - 1, insets.Top - 1, size.Width - insets.Horizontal + 1, size.Height - insets.Vertical + 1);
      if (form.WindowState != FormWindowState.Minimized)
        g.DrawRectangle(theme.Border, inner);
    }

    if (!this.HasCaption(form))
      return;

    var caption = this.CaptionBounds(form);
    var captionBack = active ? theme.Accent : theme.HeaderBackground;
    var captionFore = active ? theme.SelectionText : theme.HeaderText;
    g.FillRectangle(captionBack, caption);

    var buttons = this.ButtonCount(form);
    var textRect = new Rectangle(caption.X + 6, caption.Y, Math.Max(0, caption.Width - 12 - (buttons * ButtonWidth)), caption.Height);
    g.PushClip(textRect);
    g.DrawText(form.Text, theme.DefaultFont, captionFore, textRect, ContentAlignment.MiddleLeft);
    g.PopClip();

    for (var slot = 0; slot < buttons; ++slot) {
      var kind = this.ButtonAt(form, slot);
      var cell = this.ButtonBounds(form, slot);
      if (kind == _pressed && kind == _hot)
        g.FillRectangle(theme.SelectionBackground, cell);
      else if (kind == _hot)
        g.FillRectangle(ColorWithAlpha(theme.SelectionBackground, 128), cell);

      PaintButtonGlyph(g, captionFore, cell, kind);
    }
  }

  /// <summary>Draws one caption-button glyph centred in <paramref name="cell"/> — shared with the menu bar,
  /// which carries the buttons of a maximized child.</summary>
  internal static void PaintButtonGlyph(IGraphics g, Color color, Rectangle cell, MdiHit kind) {
    var side = Math.Max(6, Math.Min(cell.Width, cell.Height) / 2 - 1);
    var box = new Rectangle(cell.X + ((cell.Width - side) / 2), cell.Y + ((cell.Height - side) / 2), side, side);
    switch (kind) {
      case MdiHit.Close:
        g.DrawLine(color, box.Left, box.Top, box.Right, box.Bottom);
        g.DrawLine(color, box.Left, box.Bottom, box.Right, box.Top);
        break;
      case MdiHit.Minimize:
        g.FillRectangle(color, new(box.Left, box.Bottom - 1, box.Width, 2));
        break;
      case MdiHit.Maximize:
        g.DrawRectangle(color, box);
        g.FillRectangle(color, new(box.Left, box.Top, box.Width, 2));
        break;
      case MdiHit.Restore:
        var step = Math.Max(2, side / 4);
        var back = new Rectangle(box.Left + step, box.Top, box.Width - step, box.Height - step);
        var front = new Rectangle(box.Left, box.Top + step, box.Width - step, box.Height - step);
        g.DrawLine(color, back.Left, back.Top, back.Right, back.Top);
        g.DrawLine(color, back.Right, back.Top, back.Right, back.Bottom);
        g.FillRectangle(color, new(back.Left, back.Top, back.Width, 2));
        g.DrawRectangle(color, front);
        g.FillRectangle(color, new(front.Left, front.Top, front.Width, 2));
        break;
    }
  }

  private static Color ColorWithAlpha(Color color, int alpha) => Color.FromArgb(alpha, color.R, color.G, color.B);

  /// <summary>The caption strip in the child's own coordinates.</summary>
  private Rectangle CaptionBounds(Form form) {
    var insets = this.Insets(form);
    var left = insets.Left;
    var top = insets.Left;
    return new(left, top, Math.Max(0, form.Width - (2 * left)), CaptionHeight);
  }

  /// <summary>How many caption buttons the child shows: close always, then restore for a minimized or
  /// maximized child, and maximize and minimize as its boxes allow.</summary>
  private int ButtonCount(Form form) {
    Span<MdiHit> buttons = stackalloc MdiHit[3];
    return Buttons(form, buttons);
  }

  /// <summary>The caption button in <paramref name="slot"/>, counted from the right edge.</summary>
  private MdiHit ButtonAt(Form form, int slot) {
    Span<MdiHit> buttons = stackalloc MdiHit[3];
    return slot < Buttons(form, buttons) ? buttons[slot] : MdiHit.None;
  }

  /// <summary>Fills <paramref name="buttons"/> right to left with the caption buttons of the child's state.</summary>
  internal static int Buttons(Form form, Span<MdiHit> buttons) {
    var count = 0;
    buttons[count++] = MdiHit.Close;
    switch (form.WindowState) {
      case FormWindowState.Normal:
        if (form.MaximizeBox)
          buttons[count++] = MdiHit.Maximize;
        if (form.MinimizeBox)
          buttons[count++] = MdiHit.Minimize;
        break;
      case FormWindowState.Maximized:
        buttons[count++] = MdiHit.Restore;
        if (form.MinimizeBox)
          buttons[count++] = MdiHit.Minimize;
        break;
      default:
        buttons[count++] = MdiHit.Restore;
        if (form.MaximizeBox)
          buttons[count++] = MdiHit.Maximize;
        break;
    }

    return count;
  }

  /// <summary>The rectangle of the caption button in <paramref name="slot"/>.</summary>
  private Rectangle ButtonBounds(Form form, int slot) {
    var caption = this.CaptionBounds(form);
    return new(caption.Right - ((slot + 1) * ButtonWidth), caption.Y, ButtonWidth, caption.Height);
  }

  /// <summary>What lies under <paramref name="point"/>, in the child's own coordinates.</summary>
  internal MdiHit HitTest(Form form, Point point) {
    var size = form.Size;
    if (point.X < 0 || point.Y < 0 || point.X >= size.Width || point.Y >= size.Height)
      return MdiHit.None;

    if (this.HasCaption(form)) {
      var buttons = this.ButtonCount(form);
      for (var slot = 0; slot < buttons; ++slot)
        if (this.ButtonBounds(form, slot).Contains(point))
          return this.ButtonAt(form, slot);
    }

    if (IsSizable(form)) {
      const int Corner = BorderWidth + CaptionHeight / 2;
      var left = point.X < BorderWidth;
      var right = point.X >= size.Width - BorderWidth;
      var top = point.Y < BorderWidth;
      var bottom = point.Y >= size.Height - BorderWidth;
      var nearLeft = point.X < Corner;
      var nearRight = point.X >= size.Width - Corner;
      var nearTop = point.Y < Corner;
      var nearBottom = point.Y >= size.Height - Corner;
      if ((top && nearLeft) || (left && nearTop))
        return MdiHit.TopLeft;
      if ((top && nearRight) || (right && nearTop))
        return MdiHit.TopRight;
      if ((bottom && nearLeft) || (left && nearBottom))
        return MdiHit.BottomLeft;
      if ((bottom && nearRight) || (right && nearBottom))
        return MdiHit.BottomRight;
      if (left)
        return MdiHit.Left;
      if (right)
        return MdiHit.Right;
      if (top)
        return MdiHit.Top;
      if (bottom)
        return MdiHit.Bottom;
    }

    if (this.HasCaption(form) && this.CaptionBounds(form).Contains(point))
      return MdiHit.Caption;

    return MdiHit.Client;
  }

  private void OnMouseDown(object? sender, MouseEventArgs e) {
    if (_form is not { } form || form.Parent is not MdiClient client)
      return;

    client.Activate(form, focus: true);
    if (e.Button != MouseButtons.Left)
      return;

    var hit = this.HitTest(form, e.Location);
    switch (hit) {
      case MdiHit.Close or MdiHit.Minimize or MdiHit.Maximize or MdiHit.Restore:
        _pressed = _hot = hit;
        this.Invalidate();
        return;

      case MdiHit.Caption:
        var now = Environment.TickCount64;
        var doubleClick = e.Clicks >= 2 || now - _lastCaptionPress <= form.ThemeFor(_backend!).DoubleClickTime;
        _lastCaptionPress = doubleClick ? 0 : now;
        if (doubleClick) {
          if (form.WindowState == FormWindowState.Minimized || (form.WindowState == FormWindowState.Normal && form.MaximizeBox))
            form.WindowState = form.WindowState == FormWindowState.Minimized ? FormWindowState.Normal : FormWindowState.Maximized;
          else if (form.WindowState == FormWindowState.Maximized)
            form.WindowState = FormWindowState.Normal;

          return;
        }

        if (form.WindowState == FormWindowState.Maximized)
          return;

        break;

      case MdiHit.None or MdiHit.Client:
        return;
    }

    _drag = hit;
    _dragStart = ToClient(form, e.Location);
    _dragBounds = form.Bounds;
  }

  private void OnMouseMove(object? sender, MouseEventArgs e) {
    if (_form is not { } form)
      return;

    if (_drag != MdiHit.None) {
      this.Drag(form, ToClient(form, e.Location));
      return;
    }

    var hit = this.HitTest(form, e.Location);
    this.UpdateCursor(hit);
    var hot = hit is MdiHit.Close or MdiHit.Minimize or MdiHit.Maximize or MdiHit.Restore ? hit : MdiHit.None;
    if (hot == _hot)
      return;

    _hot = hot;
    this.Invalidate();
  }

  private void OnMouseUp(object? sender, MouseEventArgs e) {
    if (_form is not { } form)
      return;

    if (_drag != MdiHit.None) {
      _drag = MdiHit.None;
      return;
    }

    var pressed = _pressed;
    _pressed = MdiHit.None;
    if (pressed == MdiHit.None)
      return;

    this.Invalidate();
    if (this.HitTest(form, e.Location) != pressed)
      return;

    switch (pressed) {
      case MdiHit.Close:
        form.CloseMdiChild(CloseReason.UserClosing);
        break;
      case MdiHit.Minimize:
        form.WindowState = FormWindowState.Minimized;
        break;
      case MdiHit.Maximize:
        form.WindowState = FormWindowState.Maximized;
        break;
      case MdiHit.Restore:
        form.WindowState = FormWindowState.Normal;
        break;
    }
  }

  private void OnMouseLeave(object? sender, EventArgs e) {
    if (_drag == MdiHit.None)
      this.UpdateCursor(MdiHit.None);

    if (_hot == MdiHit.None)
      return;

    _hot = MdiHit.None;
    this.Invalidate();
  }

  /// <summary>A point in the child's own coordinates, in its container's — stable while the drag moves the child under it.</summary>
  private static Point ToClient(Form form, Point local) => new(local.X + form.Left, local.Y + form.Top);

  /// <summary>Moves or resizes the child by how far the pointer travelled since the press.</summary>
  private void Drag(Form form, Point pointer) {
    var dx = pointer.X - _dragStart.X;
    var dy = pointer.Y - _dragStart.Y;
    var b = _dragBounds;
    if (_drag == MdiHit.Caption) {
      form.Location = new(b.X + dx, b.Y + dy);
      return;
    }

    var minimum = MinimumFrameSize(form);
    int left = b.Left, top = b.Top, right = b.Right, bottom = b.Bottom;
    if (_drag is MdiHit.Left or MdiHit.TopLeft or MdiHit.BottomLeft)
      left = Math.Min(b.Left + dx, right - minimum.Width);
    if (_drag is MdiHit.Right or MdiHit.TopRight or MdiHit.BottomRight)
      right = Math.Max(b.Right + dx, left + minimum.Width);
    if (_drag is MdiHit.Top or MdiHit.TopLeft or MdiHit.TopRight)
      top = Math.Min(b.Top + dy, bottom - minimum.Height);
    if (_drag is MdiHit.Bottom or MdiHit.BottomLeft or MdiHit.BottomRight)
      bottom = Math.Max(b.Bottom + dy, top + minimum.Height);

    var maximum = form.MaximumSize;
    var width = maximum.Width > 0 ? Math.Min(right - left, maximum.Width) : right - left;
    var height = maximum.Height > 0 ? Math.Min(bottom - top, maximum.Height) : bottom - top;
    if (left != b.Left)
      left = right - width;
    if (top != b.Top)
      top = bottom - height;

    form.Bounds = new(left, top, width, height);
  }

  /// <summary>The smallest frame the user can drag the child to: its caption buttons and a sliver of title, or its <see cref="Control.MinimumSize"/>.</summary>
  private static Size MinimumFrameSize(Form form) {
    var minimum = form.MinimumSize;
    return new(Math.Max(minimum.Width, (4 * ButtonWidth) + (2 * BorderWidth)), Math.Max(minimum.Height, MinimizedHeight));
  }

  /// <summary>Shows the resize cursor that matches the edge under the pointer.</summary>
  private void UpdateCursor(MdiHit hit) {
    var cursor = hit switch {
      MdiHit.Left or MdiHit.Right => Cursors.SizeWE,
      MdiHit.Top or MdiHit.Bottom => Cursors.SizeNS,
      MdiHit.TopLeft or MdiHit.BottomRight => Cursors.SizeNWSE,
      MdiHit.TopRight or MdiHit.BottomLeft => Cursors.SizeNESW,
      _ => _form?.Cursor ?? Cursors.Arrow,
    };
    _canvas?.SetCursor(cursor);
  }
}

/// <summary>The parts of an MDI child's frame, and the caption buttons a menu bar carries for a maximized child.</summary>
internal enum MdiHit {
  None,
  Client,
  Caption,
  Minimize,
  Maximize,
  Restore,
  Close,
  Left,
  Right,
  Top,
  Bottom,
  TopLeft,
  TopRight,
  BottomLeft,
  BottomRight,
}
