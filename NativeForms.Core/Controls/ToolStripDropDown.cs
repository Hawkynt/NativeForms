using Hawkynt.NativeForms.Drawing;
using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.ComponentModel;
using CancelEventArgs = System.ComponentModel.CancelEventArgs;

namespace Hawkynt.NativeForms;

/// <summary>
/// A floating list of strip items: the drop-down of a <see cref="ToolStripDropDownItem"/> (its
/// <see cref="ToolStripDropDownItem.DropDown"/>) and the base of <see cref="ContextMenuStrip"/>. It is a
/// component, not a control: it owns no peer until it opens, and every menu-shaped surface shows it
/// through the shared owner-drawn menu engine, which raises <see cref="Opening"/>, <see cref="Opened"/>,
/// <see cref="Closing"/>, <see cref="Closed"/> and <see cref="ItemClicked"/> on it.
/// </summary>
/// <remarks>
/// <see cref="Opening"/> runs before the drop-down is measured, so a handler can fill <see cref="Items"/>
/// lazily and the items show in the same opening; cancelling it keeps the drop-down closed.
/// <see cref="Closing"/> can keep it open too — the usual way to let several check items be toggled in
/// one go is to cancel a close whose reason is <see cref="ToolStripDropDownCloseReason.ItemClicked"/>.
/// </remarks>
[DesignerBrowsable(false)]
public class ToolStripDropDown : Component, IToolStrip {
  private MenuDropDown? _engine;
  private IPlatformBackend? _backend;

  /// <summary>Creates an empty drop-down.</summary>
  public ToolStripDropDown() => this.Items = new(this);

  /// <summary>The items the drop-down lists.</summary>
  public ToolStripItemCollection Items { get; }

  /// <summary>Whether <see cref="ToolStripManager.Merge(IToolStrip, IToolStrip)"/> may merge this drop-down's
  /// items. Defaults to <see langword="true"/>.</summary>
  public bool AllowMerge { get; set; } = true;

  /// <summary>
  /// The item <see cref="ToolStripItemCollection.Add(string?, IImage?, EventHandler?)"/> creates on this strip:
  /// a <see cref="ToolStripButton"/>, or a <see cref="ToolStripSeparator"/> for the text <c>"-"</c>, as in Windows Forms.
  /// </summary>
  /// <param name="text">The caption; <see langword="null"/> for none.</param>
  /// <param name="image">The icon; <see langword="null"/> for none.</param>
  /// <param name="onClick">Subscribed to <see cref="ToolStripItem.Click"/>; <see langword="null"/> for none.</param>
  protected internal virtual ToolStripItem CreateDefaultItem(string? text, IImage? image, EventHandler? onClick)
    => IToolStrip.CreateButtonItem(text, image, onClick);

  /// <inheritdoc/>
  ToolStripItem IToolStrip.CreateDefaultItem(string? text, IImage? image, EventHandler? onClick) => this.CreateDefaultItem(text, image, onClick);

  /// <inheritdoc/>
  List<ToolStripManager.MergeRecord>? IToolStrip.MergeHistory { get; set; }

  /// <summary>The item whose drop-down this is, or <see langword="null"/> for a free-standing one such
  /// as a context menu. Setting it only changes what the drop-down opens next to; it does not make it
  /// that item's <see cref="ToolStripDropDownItem.DropDown"/>.</summary>
  public ToolStripItem? OwnerItem { get; set; }

  /// <summary>Whether the drop-down is open.</summary>
  public bool IsOpen => this.Host is not null;

  /// <summary>
  /// Whether the drop-down closes by itself: on a click outside it, on a click on one of its items, on
  /// Escape. Off, only <see cref="Close()"/> (or the surface that opened it going away) closes it, and it
  /// takes no pointer grab, so the window underneath keeps working while it is up. Defaults to
  /// <see langword="true"/>.
  /// </summary>
  public bool AutoClose { get; set; } = true;

  /// <summary>Whether the platform draws a shadow under the drop-down, where it can (Win32, Cocoa); a
  /// GTK popup is drawn as the compositor and theme decide. Defaults to <see langword="true"/>.</summary>
  public bool DropShadowEnabled { get; set; } = true;

  /// <summary>Where the drop-downs of this drop-down's items open: <see cref="ToolStripDropDownDirection.Right"/>
  /// of their row by default, <see cref="ToolStripDropDownDirection.Left"/> for the left side, and the
  /// <c>Above…</c> directions align a submenu's bottom with its row.</summary>
  public ToolStripDropDownDirection DefaultDropDownDirection { get; set; } = ToolStripDropDownDirection.Right;

  /// <summary>The engine showing the drop-down right now, or <see langword="null"/> while it is closed.</summary>
  internal MenuDropDown? Host { get; set; }

  /// <summary>Whether a handler waits to fill the drop-down when it opens, which lets an item with no
  /// children yet still offer a drop-down.</summary>
  internal bool HasOpeningHandler => this.Opening is not null;

  /// <summary>Whether the engine opens the drop-down with a search field as its first row.</summary>
  private protected virtual bool Searchable => false;

  /// <summary>Raised before the drop-down opens, and before it is measured: fill <see cref="Items"/>
  /// here to populate it lazily, or set <see cref="CancelEventArgs.Cancel"/> to keep it closed. A
  /// drop-down that is still empty afterwards does not open.</summary>
  public event EventHandler<CancelEventArgs>? Opening;

  /// <summary>Raised after the drop-down is shown.</summary>
  public event EventHandler? Opened;

  /// <summary>Raised before the drop-down closes, with the reason; set
  /// <see cref="CancelEventArgs.Cancel"/> to keep it open.</summary>
  public event EventHandler<ToolStripDropDownClosingEventArgs>? Closing;

  /// <summary>Raised after the drop-down closed, with the reason.</summary>
  public event EventHandler<ToolStripDropDownClosedEventArgs>? Closed;

  /// <summary>Raised when one of the drop-down's items is clicked, before the item's own
  /// <see cref="ToolStripItem.Click"/> and before the drop-down closes.</summary>
  public event EventHandler<ToolStripItemClickedEventArgs>? ItemClicked;

  /// <summary>Raises <see cref="Opening"/>.</summary>
  protected virtual void OnOpening(CancelEventArgs e) => this.Opening?.Invoke(this, e);

  /// <summary>Raises <see cref="Opened"/>.</summary>
  protected virtual void OnOpened(EventArgs e) => this.Opened?.Invoke(this, e);

  /// <summary>Raises <see cref="Closing"/>.</summary>
  protected virtual void OnClosing(ToolStripDropDownClosingEventArgs e) => this.Closing?.Invoke(this, e);

  /// <summary>Raises <see cref="Closed"/>.</summary>
  protected virtual void OnClosed(ToolStripDropDownClosedEventArgs e) => this.Closed?.Invoke(this, e);

  /// <summary>Raises <see cref="ItemClicked"/>.</summary>
  protected virtual void OnItemClicked(ToolStripItemClickedEventArgs e) => this.ItemClicked?.Invoke(this, e);

  internal void RaiseOpening(CancelEventArgs e) => this.OnOpening(e);

  internal void RaiseOpened() => this.OnOpened(EventArgs.Empty);

  internal void RaiseClosing(ToolStripDropDownClosingEventArgs e) => this.OnClosing(e);

  internal void RaiseClosed(ToolStripDropDownCloseReason reason) => this.OnClosed(new(reason));

  internal void RaiseItemClicked(ToolStripItemClickedEventArgs e) => this.OnItemClicked(e);

  /// <summary>
  /// Opens the drop-down at a position given in <paramref name="control"/>'s client space. The control
  /// must be realized — only a live widget knows its screen position.
  /// </summary>
  public void Show(Control control, Point clientLocation) => this.Show(control, clientLocation, ToolStripDropDownDirection.Default);

  /// <summary>Opens the drop-down at a point in <paramref name="control"/>'s client space, extending in
  /// <paramref name="direction"/> from it — <see cref="ToolStripDropDownDirection.AboveLeft"/> puts its
  /// bottom-right corner on the point.</summary>
  public void Show(Control control, Point clientLocation, ToolStripDropDownDirection direction) {
    ArgumentNullException.ThrowIfNull(control);
    var backend = control.Backend;
    if (backend is null)
      return;

    this.OnShowingFor(control);
    this.ShowAt(backend, control.PointToScreen(clientLocation), control.OwnerWindowPeer, direction);
  }

  /// <summary>Called as the drop-down opens for <paramref name="control"/>; a <see cref="ContextMenuStrip"/> keeps it as its <see cref="ContextMenuStrip.SourceControl"/>.</summary>
  private protected virtual void OnShowingFor(Control control) { }

  /// <summary>Opens the drop-down at a point in <paramref name="control"/>'s client space.</summary>
  public void Show(Control control, int x, int y) => this.Show(control, new Point(x, y));

  /// <summary>
  /// Opens the drop-down at a point on the screen, extending down and to the right of it. It belongs to the window
  /// of the strip its <see cref="OwnerItem"/> is on, else to the active form; with neither (no form is up) it does not
  /// open.
  /// </summary>
  public void Show(Point screenLocation) => this.Show(screenLocation, ToolStripDropDownDirection.Default);

  /// <summary>Opens the drop-down at a point on the screen, extending in <paramref name="direction"/> from it.</summary>
  /// <inheritdoc cref="Show(Point)" path="/summary"/>
  public void Show(Point screenLocation, ToolStripDropDownDirection direction) {
    var anchor = (this.OwnerItem?.Owner as Control)?.FindForm() ?? Form.ActiveForm;
    var backend = anchor?.Backend ?? _backend;
    if (backend is null)
      return;

    this.ShowAt(backend, screenLocation, anchor?.WindowPeer, direction);
  }

  /// <summary>Opens the drop-down at a point on the screen.</summary>
  public void Show(int x, int y) => this.Show(new Point(x, y));

  /// <summary>Opens the drop-down where it was last shown; one never shown opens at the pointer.</summary>
  public void Show() {
    if (_shownAt is { } last)
      this.Show(last.Location, last.Direction);
    else
      this.Show(Cursor.Position);
  }

  /// <summary>
  /// Whether the drop-down is open, as <see cref="IsOpen"/>. Setting it to <see langword="false"/> closes it as
  /// <see cref="Close()"/> does; setting it to <see langword="true"/> opens a closed one as <see cref="Show()"/> does.
  /// </summary>
  public bool Visible {
    get => this.IsOpen;
    set {
      if (value == this.IsOpen)
        return;

      if (value)
        this.Show();
      else
        this.Close();
    }
  }

  /// <summary>Where the drop-down was last opened, for <see cref="Show()"/>.</summary>
  private (Point Location, ToolStripDropDownDirection Direction)? _shownAt;

  /// <summary>Opens the drop-down at an absolute screen position on the given backend, unless an
  /// <see cref="Opening"/> handler vetoes it or it has nothing to show.</summary>
  /// <param name="backend">The backend that owns the display connection the drop-down is put up on.</param>
  /// <param name="screenLocation">The point the drop-down hangs from, in screen coordinates.</param>
  /// <param name="owner">The window the cascade belongs to. Not optional: a menu with no owner is an
  /// unrelated top-level window to the display server, which cannot then anchor it and greys out the
  /// window it was opened from.</param>
  /// <param name="direction">Which way the drop-down extends from the point.</param>
  internal void ShowAt(IPlatformBackend backend, Point screenLocation, IWindowPeer? owner, ToolStripDropDownDirection direction = ToolStripDropDownDirection.Default) {
    var engine = _engine;
    if (engine is null || !ReferenceEquals(_backend, backend)) {
      engine?.CloseAll(ToolStripDropDownCloseReason.AppFocusChange);
      _backend = backend;
      _engine = engine = new(backend, Application.ThemeFor(backend));
    }

    engine.Owner = owner;
    _shownAt = (screenLocation, direction);
    engine.Open(this, screenLocation, this.Searchable, direction);
  }

  /// <summary>Closes the drop-down, and any submenu open below it, unless a <see cref="Closing"/>
  /// handler keeps it open.</summary>
  public void Close() => this.Close(ToolStripDropDownCloseReason.CloseCalled);

  /// <summary>Closes the drop-down for <paramref name="reason"/>, unless a <see cref="Closing"/> handler
  /// keeps it open.</summary>
  public void Close(ToolStripDropDownCloseReason reason) => this.Host?.Close(this, reason);

  /// <summary>Closes the drop-down and drops its own engine (and with it the native popups).</summary>
  protected override void Dispose(bool disposing) {
    this.Host?.CloseAll(ToolStripDropDownCloseReason.AppFocusChange);
    _engine?.CloseAll(ToolStripDropDownCloseReason.AppFocusChange);
    _engine = null;
    _backend = null;
  }
}
