using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

// The members Windows Forms' ToolStripDropDown has as a ToolStrip, so a ContextMenuStrip can be styled, sized and
// passed around like the strips (#1030). It stays a component. Everything here sits in one object made by the first
// setter, so a menu nobody styles pays a single reference.
public partial class ToolStripDropDown {
  private Look? _look;

  /// <summary>What was set on the drop-down, and the theme it is painted with while it differs from the desktop's.</summary>
  private sealed partial class Look : ITheme {
    public string Name = string.Empty;
    public ToolStripRenderer? Renderer;
    public ToolStripRenderMode RenderMode = ToolStripRenderMode.ManagerRenderMode;
    public Color BackColor;
    public Color ForeColor;
    public Font? Font;
    public Padding Padding;
    public Padding Margin;
    public Size MinimumSize;
    public Size Size;
    public bool Fixed;
    public bool Disabled;

    /// <summary>The theme underneath, set for each paint and measurement.</summary>
    public ITheme Base = null!;

    /// <summary>The colour table in effect, or <see langword="null"/> while the theme's colours are.</summary>
    public ProfessionalColorTable? Table;

    public Color ControlBackground => !this.BackColor.IsEmpty ? this.BackColor : this.Table?.ToolStripDropDownBackground ?? this.Base.ControlBackground;
    public Color ControlText => this.ForeColor.IsEmpty ? this.Base.ControlText : this.ForeColor;
    public Color SelectionBackground => this.Table?.MenuItemSelected ?? this.Base.SelectionBackground;

    // Windows Forms' professional renderer keeps a hot row's text colour: its row colours are light washes.
    public Color SelectionText => this.Table is null ? this.Base.SelectionText : this.ControlText;
    public Color Border => this.Table?.MenuBorder ?? this.Base.Border;
    public Font DefaultFont => this.Font ?? this.Base.DefaultFont;

    public Color WindowBackground => this.Base.WindowBackground;
    public Color DisabledText => this.Base.DisabledText;
    public Color FieldBackground => this.Base.FieldBackground;
    public Color Accent => this.Base.Accent;
    public Color GridLine => this.Base.GridLine;
    public Color WindowFrame => this.Base.WindowFrame;
    public Color HeaderBackground => this.Base.HeaderBackground;
    public Color HeaderText => this.Base.HeaderText;
    public bool IsHighContrast => this.Base.IsHighContrast;
    public int RowHeight => this.Base.RowHeight;
    public int ScrollBarSize => this.Base.ScrollBarSize;
    public int DoubleClickTime => this.Base.DoubleClickTime;
    public int ButtonCornerRadius => this.Base.ButtonCornerRadius;
    public int CheckBoxSize => this.Base.CheckBoxSize;
  }

  /// <summary>The name code finds the drop-down by; the toolkit never reads it. Defaults to the empty string.</summary>
  public string Name {
    get => _look?.Name ?? string.Empty;
    set => (_look ??= new()).Name = value ?? string.Empty;
  }

  /// <summary>
  /// Which renderer the menu takes its colours from, as <see cref="ToolStripBase.RenderMode"/>. Assigning
  /// <see cref="Renderer"/> switches it to <see cref="ToolStripRenderMode.Custom"/>, which cannot be chosen directly.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is not a <see cref="ToolStripRenderMode"/> member.</exception>
  /// <exception cref="NotSupportedException">The value is <see cref="ToolStripRenderMode.Custom"/>.</exception>
  public ToolStripRenderMode RenderMode {
    get => _look?.RenderMode ?? ToolStripRenderMode.ManagerRenderMode;
    set {
      if (value is < ToolStripRenderMode.Custom or > ToolStripRenderMode.ManagerRenderMode)
        throw new ArgumentOutOfRangeException(nameof(value), value, "Not a ToolStripRenderMode value.");
      if (value == ToolStripRenderMode.Custom)
        throw new NotSupportedException("Assign Renderer to use a custom renderer; RenderMode cannot be set to Custom.");
      if (value == this.RenderMode)
        return;

      var look = _look ??= new();
      look.RenderMode = value;
      look.Renderer = null;
      this.Host?.Repaint(this);
    }
  }

  /// <summary>
  /// The renderer the menu takes its colours from: the one assigned, else the one <see cref="RenderMode"/> selects; the
  /// drop-down an item made itself follows the strip or menu the item is on. Assigning <see langword="null"/> goes
  /// back to <see cref="ToolStripRenderMode.ManagerRenderMode"/>.
  /// </summary>
  /// <remarks>
  /// The menu engine paints the rows on every platform and asks the renderer only for its
  /// <see cref="ToolStripProfessionalRenderer.ColorTable"/>, when it has one of its own: the drop-down background, the
  /// hot row (<see cref="ProfessionalColorTable.MenuItemSelected"/>) and the border and separators
  /// (<see cref="ProfessionalColorTable.MenuBorder"/>). The <c>OnRender…</c> methods are not called for a drop-down.
  /// </remarks>
  public ToolStripRenderer Renderer {
    get => _look?.Renderer
        ?? (this is { IsAutoGenerated: true, RenderMode: ToolStripRenderMode.ManagerRenderMode, OwnerItem.Owner: { } owner } ? owner.Renderer : ToolStripManager.RendererFor(this.RenderMode));
    set {
      if (value is null ? this.RenderMode == ToolStripRenderMode.ManagerRenderMode : ReferenceEquals(value, _look?.Renderer))
        return;

      var look = _look ??= new();
      look.Renderer = value;
      look.RenderMode = value is null ? ToolStripRenderMode.ManagerRenderMode : ToolStripRenderMode.Custom;
      this.Host?.Repaint(this);
    }
  }

  /// <summary>The menu's background; <see cref="Color.Empty"/> goes back to the renderer's, else the theme's.</summary>
  public Color BackColor {
    get => this.CurrentTheme.ControlBackground;
    set {
      (_look ??= new()).BackColor = value;
      this.Host?.Repaint(this);
    }
  }

  /// <summary>The colour of the captions; <see cref="Color.Empty"/> goes back to the theme's.</summary>
  public Color ForeColor {
    get => this.CurrentTheme.ControlText;
    set {
      (_look ??= new()).ForeColor = value;
      this.Host?.Repaint(this);
    }
  }

  /// <summary>The font of the captions, the theme's by default. The rows keep the theme's height.</summary>
  public Font Font {
    get => this.CurrentTheme.DefaultFont;
    set => (_look ??= new()).Font = value;
  }

  /// <summary>
  /// The space around the items of a drop-down that hosts controls. Kept for code that reads it in a menu without any,
  /// whose rows reach its border on every platform. Empty by default.
  /// </summary>
  public Padding Padding {
    get => _look?.Padding ?? Padding.Empty;
    set {
      if (value == this.Padding)
        return;

      (_look ??= new()).Padding = value;
      this.Host?.Refit();
    }
  }

  /// <summary>Kept for code that reads it: a drop-down floats, so nothing is laid out around it. Empty by default.</summary>
  public Padding Margin {
    get => _look?.Margin ?? Padding.Empty;
    set => (_look ??= new()).Margin = value;
  }

  /// <summary>The least size the drop-down opens with; 0 in a dimension leaves it to the items.</summary>
  public Size MinimumSize {
    get => _look?.MinimumSize ?? Size.Empty;
    set {
      if (value == this.MinimumSize)
        return;

      (_look ??= new()).MinimumSize = value;
      this.Host?.Refit();
    }
  }

  /// <summary>Whether the drop-down is as large as its items need (the default). Off, it opens with the <see cref="Size"/> set.</summary>
  public bool AutoSize {
    get => _look is not { Fixed: true };
    set {
      if (value == this.AutoSize)
        return;

      (_look ??= new()).Fixed = !value;
      this.Host?.Refit();
    }
  }

  /// <summary>
  /// The size of the open drop-down, or the size it would open with: measured from its items on the backend it last
  /// opened on, else on the active form's. Empty while there is neither. The size set shows only without
  /// <see cref="AutoSize"/>.
  /// </summary>
  public Size Size {
    get {
      if (this.Host is { } host)
        return host.SizeOf(this);
      if (_look is { Fixed: true, Size: { IsEmpty: false } set })
        return set;

      return (_backend ?? Form.ActiveForm?.Backend) is { } backend
          ? (_engine ?? new MenuDropDown(backend, Application.ThemeFor(backend))).SizeOf(this)
          : Size.Empty;
    }
    set {
      (_look ??= new()).Size = value;
      if (!this.AutoSize)
        this.Host?.Refit();
    }
  }

  /// <summary>The width of <see cref="Size"/>.</summary>
  public int Width {
    get => this.Size.Width;
    set => this.Size = new(value, _look?.Size.Height ?? 0);
  }

  /// <summary>The height of <see cref="Size"/>.</summary>
  public int Height {
    get => this.Size.Height;
    set => this.Size = new(_look?.Size.Width ?? 0, value);
  }

  /// <summary>Whether the items react to the user; off, every item is greyed and none can be clicked.</summary>
  public bool Enabled {
    get => _look is not { Disabled: true };
    set {
      if (value == this.Enabled)
        return;

      (_look ??= new()).Disabled = !value;
      this.Host?.Repaint(this);
    }
  }

  /// <summary>
  /// Whether a control the drop-down hosts has the focus, or is just being given it. An open menu without one gets its
  /// keys from the window underneath, which keeps the focus.
  /// </summary>
  public bool Focused => this.IsOpen && DropDownSurface.For(this.Items) is { HasFocus: true };

  /// <summary>Whether the drop-down has been disposed.</summary>
  public bool IsDisposed => this.IsDisposedCore;

  /// <summary>Does nothing: a drop-down is laid out when it opens. Here for generated code that brackets its set-up with it.</summary>
  public void SuspendLayout() { }

  /// <summary>Does nothing, as <see cref="SuspendLayout"/>.</summary>
  public void ResumeLayout() { }

  /// <summary>Does nothing, as <see cref="SuspendLayout"/>.</summary>
  /// <param name="performLayout">Whether to lay out at once, which a closed drop-down has no use for.</param>
  public void ResumeLayout(bool performLayout) { }

  /// <summary>Does nothing, as <see cref="SuspendLayout"/>.</summary>
  public void PerformLayout() { }

  /// <summary>The theme the drop-down is painted with on <paramref name="theme"/>.</summary>
  internal ITheme ThemeOn(ITheme theme) {
    var table = (this.Renderer as ToolStripProfessionalRenderer)?.OwnColorTable;
    if (_look is null && table is null)
      return theme;

    var look = _look ??= new();
    look.Base = theme;
    look.Table = table;
    return look;
  }

  /// <summary><paramref name="needed"/>, the size the items need, as <see cref="AutoSize"/> and <see cref="MinimumSize"/> make it.</summary>
  internal Size SizeFor(Size needed) => _look switch {
    null => needed,
    { Fixed: true, Size: { IsEmpty: false } size } => size,
    { MinimumSize: var least } => new(Math.Max(least.Width, needed.Width), Math.Max(least.Height, needed.Height)),
  };

  /// <summary>The theme the drop-down would be painted with now.</summary>
  private ITheme CurrentTheme => this.ThemeOn(_backend is { } backend ? Application.ThemeFor(backend) : Application.Theme ?? Application.SystemTheme);
}
