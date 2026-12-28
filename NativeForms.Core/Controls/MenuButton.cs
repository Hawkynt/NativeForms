using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>Where a <see cref="MenuButton"/> opens its menu.</summary>
public enum MenuButtonDropDirection {
  /// <summary>Below the button, left edges aligned (right edges under right-to-left layout).</summary>
  Below,

  /// <summary>Beside the button, top edges aligned: to its right, or its left under right-to-left layout.</summary>
  Beside,
}

/// <summary>
/// The "hamburger" button of a modern application shell: a flat icon button that drops a full cascading
/// <see cref="Menu"/> of secondary commands. The default glyph is the three-bar menu glyph drawn as
/// vectors, so no icon font is needed; <see cref="Image"/> replaces it. The menu opens on the press and
/// stays open on the release of the same click; Space, Enter, Down and the <see cref="ShortcutKeys"/>
/// chord (Alt+F by default) open it from the keyboard, Escape closes it and returns the focus here.
/// Host it on a <see cref="ToolStrip"/> through <see cref="ToolStripControlHost"/>.
/// </summary>
[DesignerCategory("Menus and navigation")]
public class MenuButton : OwnerDrawnControl {
  private const int _GlyphWidth = 14;
  private const int _GlyphGap = 4;
  private const int _GlyphThickness = 2;

  private bool _hovered;

  /// <summary>The menu the button opens, or <see langword="null"/> for none.</summary>
  public ContextMenuStrip? Menu {
    get => field;
    set {
      if (ReferenceEquals(field, value))
        return;

      if (field is { } old)
        old.Closed -= this.OnMenuClosed;

      field = value;
      if (value is not null)
        value.Closed += this.OnMenuClosed;
    }
  }

  /// <summary>An icon drawn in place of the three-bar glyph, or <see langword="null"/> for the glyph.</summary>
  public IImage? Image {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.UpdateImageAnimation();
      this.Invalidate();
    }
  }

  /// <inheritdoc/>
  private protected override IImage? AnimatedImageSlot => this.Image;

  /// <summary>Where the menu opens. Defaults to <see cref="MenuButtonDropDirection.Below"/>.</summary>
  public MenuButtonDropDirection DropDirection { get; set; }

  /// <summary>The chord that opens the menu from anywhere on the form, Alt+F by default (the File key);
  /// <see cref="Keys.None"/> for none.</summary>
  public Keys ShortcutKeys { get; set; } = Keys.Alt | Keys.F;

  /// <summary>Whether the menu is open.</summary>
  public bool IsMenuOpen => this.Menu is { IsOpen: true };

  /// <summary>Raised just before the menu opens.</summary>
  public event EventHandler? MenuOpening;

  /// <summary>Raises <see cref="MenuOpening"/>.</summary>
  protected virtual void OnMenuOpening(EventArgs e) => this.MenuOpening?.Invoke(this, e);

  /// <inheritdoc/>
  protected override bool Focusable => true;

  /// <summary>It is not typed into: a plain letter goes to the mnemonics.</summary>
  protected override bool IsInputChar(char charCode) => false;

  /// <inheritdoc/>
  private protected override Color FallbackBackColor => this.Parent?.BackColor ?? this.Theme.ControlBackground;

  /// <summary>Opens the menu. A no-op before realization, without a menu, or while it is open.</summary>
  public void ShowMenu() {
    if (this.Menu is not { } menu || this.Backend is null || menu.IsOpen || !this.Enabled)
      return;

    this.OnMenuOpening(EventArgs.Empty);
    menu.Show(this, this.MenuLocation());
    this.Invalidate();
  }

  /// <summary>Closes the menu, if open.</summary>
  public void CloseMenu() => this.Menu?.Close();

  private Point MenuLocation() {
    var rtl = this.IsRightToLeft;
    return this.DropDirection == MenuButtonDropDirection.Beside
        ? new Point(rtl ? 0 : this.Width, 0)
        : new Point(0, this.Height);
  }

  private void OnMenuClosed(object? sender, EventArgs e) {
    this.Invalidate();
    // The menu is gone; the keyboard comes back to the button that opened it.
    if (this.Backend is not null && this.Visible && this.Enabled)
      this.Focus();
  }

  /// <summary>Runs the form-level <see cref="ShortcutKeys"/> chord.</summary>
  internal bool ProcessShortcut(Keys keyData) {
    if (this.ShortcutKeys == Keys.None || keyData != this.ShortcutKeys || !this.Visible || !this.Enabled || this.Menu is null)
      return false;

    this.Focus();
    this.ShowMenu();
    return true;
  }

  /// <inheritdoc/>
  protected override bool IsInputKey(Keys keyData) => keyData is Keys.Enter or Keys.Space or Keys.Down && this.Enabled;

  /// <inheritdoc/>
  protected override void OnKeyDown(KeyEventArgs e) {
    if (!this.Enabled)
      return;

    switch (e.KeyCode) {
      case Keys.Enter or Keys.Space or Keys.Down:
        this.ShowMenu();
        e.Handled = true;
        break;
      case Keys.Escape when this.IsMenuOpen:
        this.CloseMenu();
        e.Handled = true;
        break;
    }
  }

  /// <inheritdoc/>
  protected override void OnMouseDown(MouseEventArgs e) {
    if (!this.Enabled || e.Button != MouseButtons.Left)
      return;

    this.Focus();
    if (this.IsMenuOpen) {
      // A second press on the button closes what the first opened, like any menu button.
      this.CloseMenu();
      return;
    }

    // Open on the press, not the release: the release of this same click must leave it open (#56).
    this.ShowMenu();
  }

  /// <inheritdoc/>
  protected override void OnMouseMove(MouseEventArgs e) {
    if (_hovered)
      return;

    _hovered = true;
    this.Invalidate();
  }

  /// <inheritdoc/>
  protected override void OnMouseLeave(EventArgs e) {
    _hovered = false;
    this.Invalidate();
  }

  /// <inheritdoc/>
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics;
    var theme = this.Theme;
    var bounds = new Rectangle(0, 0, this.Width, this.Height);
    g.FillRectangle(this.BackColor, bounds);

    var open = this.IsMenuOpen;
    if (open)
      GlyphRenderer.FillSelection(g, theme, bounds);
    else if (_hovered && this.Enabled)
      g.FillRectangle(theme.HeaderBackground, bounds);

    if (this.Focused && !open)
      g.DrawRectangle(theme.Accent, new Rectangle(0, 0, this.Width - 1, this.Height - 1));

    var color = !this.Enabled ? theme.DisabledText : open ? theme.SelectionText : theme.ControlText;
    if (this.Image is { } image && this.CurrentFrameOf(image) is { } frame) {
      var size = new Size(Math.Min(frame.Width, this.Width), Math.Min(frame.Height, this.Height));
      IconPlacement.Draw(g, frame, new Rectangle((this.Width - size.Width) / 2, (this.Height - size.Height) / 2, size.Width, size.Height));
      return;
    }

    PaintGlyph(g, color, bounds, this.LogicalToDevice(_GlyphWidth), this.LogicalToDevice(_GlyphGap), Math.Max(1, this.LogicalToDevice(_GlyphThickness)));
  }

  /// <summary>The three-bar menu glyph centred in <paramref name="bounds"/>, drawn as lines.</summary>
  internal static void PaintGlyph(IGraphics g, Color color, Rectangle bounds, int width, int gap, int thickness) {
    var left = bounds.X + ((bounds.Width - width) / 2);
    var top = bounds.Y + ((bounds.Height - (2 * gap)) / 2);
    for (var i = 0; i < 3; ++i) {
      var y = top + (i * gap);
      g.DrawLine(color, left, y, left + width, y, thickness);
    }
  }
}
