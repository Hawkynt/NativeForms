using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

// The menu bar's part in the multiple-document interface: merging, the window list and the caption
// buttons of a maximized child. Lives in a lazily created part, so a plain menu bar carries one null.
public partial class MenuStrip {
  private MdiPart? _mdi;

  /// <summary>
  /// The menu whose drop-down lists the MDI container's child forms — a separator and one entry per shown
  /// child, numbered, the active one checked; choosing an entry activates that child (restoring it when it is
  /// minimized). <see langword="null"/> (the default) lists them nowhere. Only the menu bar of the container
  /// itself carries the list.
  /// </summary>
  public ToolStripMenuItem? MdiWindowListItem {
    get => _mdi?.WindowListItem;
    set {
      if (ReferenceEquals(value, this.MdiWindowListItem))
        return;

      var part = _mdi ??= new();
      part.ClearWindowList();
      part.WindowListItem = value;
      if (this.Parent is Form form)
        this.RefreshMdiState(form);
    }
  }

  /// <summary>The maximized active child of the MDI container this is the menu bar of, or <see langword="null"/>:
  /// while there is one, the bar carries its caption buttons.</summary>
  private Form? MaximizedMdiChild
      => this.Parent is Form form && form.ActiveMdiChild is { WindowState: FormWindowState.Maximized } child && ReferenceEquals(form.MainMenu, this)
          ? child
          : null;

  /// <summary>Where the top-level items start: after the maximized child's window icon, when there is one.</summary>
  private int MdiLeadingWidth => this.MaximizedMdiChild is null ? 0 : this.Height;

  /// <summary>The window list and the caption buttons follow the container's children: rebuilds the list and repaints.</summary>
  internal void RefreshMdiState(Form container) {
    _mdi?.RebuildWindowList(container);
    this.Invalidate();
  }

  /// <summary>The caption button of the maximized child under <paramref name="point"/>, the window icon as
  /// <see cref="MdiHit.Caption"/>, or <see cref="MdiHit.None"/>.</summary>
  private MdiHit MdiGlyphAt(Point point) {
    if (this.MaximizedMdiChild is not { } child || point.Y < 0 || point.Y >= this.Height)
      return MdiHit.None;

    if (point.X >= 0 && point.X < this.Height)
      return MdiHit.Caption;

    Span<MdiHit> buttons = stackalloc MdiHit[3];
    var count = MdiChildFrame.Buttons(child, buttons);
    for (var slot = 0; slot < count; ++slot)
      if (this.MdiButtonBounds(slot).Contains(point))
        return buttons[slot];

    return MdiHit.None;
  }

  /// <summary>The caption button in <paramref name="slot"/>, counted from the right edge of the bar.</summary>
  private Rectangle MdiButtonBounds(int slot) {
    var width = this.Height;
    return new(this.Width - ((slot + 1) * width), 0, width, this.Height);
  }

  /// <summary>Paints the maximized child's window icon and caption buttons.</summary>
  private void PaintMdiGlyphs(IGraphics g, ITheme theme) {
    if (this.MaximizedMdiChild is not { } child)
      return;

    var side = this.Height;
    var icon = new Rectangle(side / 4, side / 4, side / 2, side / 2);
    g.DrawRectangle(theme.ControlText, icon);
    g.FillRectangle(theme.ControlText, new(icon.X, icon.Y, icon.Width, Math.Max(2, side / 8)));

    Span<MdiHit> buttons = stackalloc MdiHit[3];
    var count = MdiChildFrame.Buttons(child, buttons);
    var pressed = _mdi?.Pressed ?? MdiHit.None;
    for (var slot = 0; slot < count; ++slot) {
      var cell = this.MdiButtonBounds(slot);
      if (buttons[slot] == pressed)
        GlyphRenderer.FillSelection(g, theme, cell);

      MdiChildFrame.PaintButtonGlyph(g, buttons[slot] == pressed ? theme.SelectionText : theme.ControlText, cell, buttons[slot]);
    }
  }

  /// <summary>A press on the maximized child's glyphs: the icon opens its window menu, a button arms. Returns whether the press was theirs.</summary>
  private bool HandleMdiMouseDown(MouseEventArgs e) {
    var hit = this.MdiGlyphAt(e.Location);
    if (hit == MdiHit.None || e.Button != MouseButtons.Left)
      return hit != MdiHit.None;

    if (hit == MdiHit.Caption) {
      this.OpenMdiWindowMenu();
      return true;
    }

    (_mdi ??= new()).Pressed = hit;
    this.Invalidate();
    return true;
  }

  /// <summary>The release that completes a press on a caption button of the maximized child. Returns whether the release was theirs.</summary>
  private bool HandleMdiMouseUp(MouseEventArgs e) {
    if (_mdi is not { Pressed: not MdiHit.None } part)
      return false;

    var pressed = part.Pressed;
    part.Pressed = MdiHit.None;
    this.Invalidate();
    if (this.MdiGlyphAt(e.Location) == pressed && this.MaximizedMdiChild is { } child)
      RunMdiCommand(child, pressed);

    return true;
  }

  /// <summary>Does what a caption button of <paramref name="child"/> stands for.</summary>
  private static void RunMdiCommand(Form child, MdiHit command) {
    switch (command) {
      case MdiHit.Close:
        child.CloseMdiChild(CloseReason.UserClosing);
        break;
      case MdiHit.Minimize:
        child.WindowState = FormWindowState.Minimized;
        break;
      case MdiHit.Maximize:
        child.WindowState = FormWindowState.Maximized;
        break;
      case MdiHit.Restore:
        child.WindowState = FormWindowState.Normal;
        break;
    }
  }

  /// <summary>Opens the maximized child's window menu below its icon: restore, minimize, close and next.</summary>
  private void OpenMdiWindowMenu() {
    if (this.MaximizedMdiChild is not { } child || this.Backend is null)
      return;

    var restore = new ToolStripMenuItem("&Restore");
    restore.Click += (_, _) => RunMdiCommand(child, MdiHit.Restore);
    var minimize = new ToolStripMenuItem("Mi&nimize") { Enabled = child.MinimizeBox };
    minimize.Click += (_, _) => RunMdiCommand(child, MdiHit.Minimize);
    var close = new ToolStripMenuItem("&Close") { ShortcutKeys = Keys.Control | Keys.F4 };
    close.Click += (_, _) => RunMdiCommand(child, MdiHit.Close);
    var next = new ToolStripMenuItem("Nex&t") { ShortcutKeys = Keys.Control | Keys.F6 };
    next.Click += (_, _) => (child.Parent as MdiClient)?.ActivateNextChild(forward: true);

    var items = new ToolStripItemCollection();
    items.AddRange(restore, minimize, new ToolStripSeparator(), close, new ToolStripSeparator(), next);
    this.Engine.Open(items, this.PointToScreen(new(0, this.Height)));
  }

  /// <summary>The lazily created MDI state of a menu bar.</summary>
  private sealed partial class MdiPart {
    /// <summary>The menu that carries the window list.</summary>
    public ToolStripMenuItem? WindowListItem { get; set; }

    /// <summary>The caption button of the maximized child that is pressed.</summary>
    public MdiHit Pressed { get; set; }

    /// <summary>The separator ahead of the generated entries, while they are shown.</summary>
    private ToolStripSeparator? _separator;

    /// <summary>Takes the generated separator and entries out of the window-list menu.</summary>
    public void ClearWindowList() {
      if (this.WindowListItem is not { } item || !item.HasDropDownItems)
        return;

      var items = item.DropDownItems;
      for (var i = items.Count - 1; i >= 0; --i)
        if (items[i] is WindowListEntry || ReferenceEquals(items[i], _separator))
          items.RemoveAt(i);

      _separator = null;
    }

    /// <summary>Lists the shown children of <paramref name="container"/> in the window-list menu, the active one checked.</summary>
    public void RebuildWindowList(Form container) {
      this.ClearWindowList();
      if (this.WindowListItem is not { } item || container.MdiClient is not { } client)
        return;

      var items = item.DropDownItems;
      var number = 0;
      foreach (var child in client.MdiChildren) {
        if (!child.IsVisibleLocal)
          continue;

        if (number == 0 && items.Count > 0)
          items.Add(_separator = new());

        ++number;
        var text = child.Text.Replace("&", "&&", StringComparison.Ordinal);
        items.Add(new WindowListEntry(child) {
          Text = number <= 9 ? $"&{number} {text}" : text,
          Checked = ReferenceEquals(child, container.ActiveMdiChild),
        });
      }
    }
  }

  /// <summary>One entry of the window list: choosing it activates its child, restoring it when it is minimized.</summary>
  private sealed partial class WindowListEntry(Form child) : ToolStripMenuItem {
    /// <inheritdoc/>
    internal override bool IsWindowListEntry => true;

    /// <inheritdoc/>
    protected override void OnClick(EventArgs e) {
      base.OnClick(e);
      if (child.MdiParent is not { } container)
        return;

      if (child.WindowState == FormWindowState.Minimized)
        child.WindowState = FormWindowState.Normal;

      container.ActivateMdiChild(child);
    }
  }
}
