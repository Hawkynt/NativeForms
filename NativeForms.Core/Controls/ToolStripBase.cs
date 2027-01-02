using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;
using System.Drawing;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>
/// What every strip control shares — <see cref="ToolStrip"/>, <see cref="MenuStrip"/> and
/// <see cref="StatusStrip"/>: the item collection, the strip-wide settings (layout style, grip, overflow,
/// image size, renderer, tooltips, merging, reordering, text direction) and the strip events. Windows Forms
/// puts these on <c>ToolStrip</c>, which the menu and status bars derive from; here the three bars are
/// siblings over this base, so each keeps its own layout and input handling.
/// </summary>
/// <remarks>
/// <para>The settings live in one part made on the first change, so a strip that keeps the defaults pays a
/// single null reference for all of them, and the events in the control's sparse event list (PRD §4).</para>
/// <para><see cref="ToolStrip"/> honours every setting. <see cref="MenuStrip"/> and <see cref="StatusStrip"/>
/// keep their own row layout and painting; they honour <see cref="AllowMerge"/>, the item events,
/// <see cref="LayoutCompleted"/> and the change events, and carry the other settings so converted designer
/// code keeps them.</para>
/// </remarks>
public abstract partial class ToolStripBase : OwnerDrawnControl, IToolStrip {
  /// <inheritdoc/>
  private protected override Padding WindowsFormsMargin => Padding.Empty;

  private static readonly object _itemAddedEvent = new();
  private static readonly object _itemRemovedEvent = new();
  private static readonly object _itemClickedEvent = new();
  private static readonly object _beginDragEvent = new();
  private static readonly object _endDragEvent = new();
  private static readonly object _layoutCompletedEvent = new();
  private static readonly object _layoutStyleChangedEvent = new();
  private static readonly object _rendererChangedEvent = new();
  private static readonly object _paintGripEvent = new();

  /// <summary>The default <see cref="ImageScalingSize"/>, as in Windows Forms.</summary>
  internal static readonly Size DefaultImageScalingSize = new(16, 16);


  /// <summary>The strip-wide settings nobody changed yet, made on the first change.</summary>
  private sealed partial class StripSettings {
    public bool AllowMerge = true;
    public bool AllowItemReorder;
    public byte Border;
    public bool? CanOverflow;
    public ToolStripGripStyle? GripStyle;
    public Padding? GripMargin;
    public Size ImageScalingSize = DefaultImageScalingSize;
    public ToolStripLayoutStyle? LayoutStyle;
    public ToolStripRenderMode RenderMode = ToolStripRenderMode.ManagerRenderMode;
    public ToolStripRenderer? Renderer;
    public bool? ShowItemToolTips;
    public bool? Stretch;
    public byte TextDirection = (byte)ToolStripTextDirection.Horizontal;
    public List<ToolStripManager.MergeRecord>? MergeHistory;
    public ToolStripDropDownDirection DropDownDirection = ToolStripDropDownDirection.Default;
  }

  private StripSettings? _settings;

  private StripSettings Settings => _settings ??= new();

  /// <summary>The border of a <see cref="ToolStrip"/>, kept with the settings nobody pays for before the first change.</summary>
  private protected BorderStyle StripBorder {
    get => (BorderStyle)(_settings?.Border ?? 0);
    set => this.Settings.Border = (byte)value;
  }

  /// <summary>Creates an empty strip.</summary>
  private protected ToolStripBase() {
    this.Items = new(this);
    this.ChildSpacingCore = this.DefaultChildSpacing;
    if (this.DefaultDock is var dock and not DockStyle.None)
      this.Dock = dock;
  }

  /// <summary>
  /// The <see cref="ToolStripItem.Margin"/> of items none was assigned: zero (<see cref="ContainerSpacing.None"/>, the
  /// default) or the one Windows Forms starts them with (<see cref="ContainerSpacing.WindowsForms"/>), which converted
  /// strips use. A strip of the latter kind also counts its rows, its grip and the end of a status bar as Windows Forms
  /// does: an auto-sized row is one line and the largest margin high, and the right <see cref="Control.Padding"/> of a
  /// status bar has the size grip in it.
  /// </summary>
  public ContainerSpacing ChildSpacing {
    get => this.ChildSpacingCore;
    set {
      if (value == this.ChildSpacingCore)
        return;

      this.ChildSpacingCore = value;
      this.OnStripLayoutChanged();
      this.GrowToContentHeight();
    }
  }

  /// <summary>The <see cref="ChildSpacing"/> a new strip of this class starts with. Read by the constructor.</summary>
  protected virtual ContainerSpacing DefaultChildSpacing => ContainerSpacing.None;

  /// <summary>Whether the strip spaces its items as Windows Forms does.</summary>
  private protected bool IsWindowsForms => this.ChildSpacingCore == ContainerSpacing.WindowsForms;

  /// <summary>The room the items' margins take above and below a row with the spacing of Windows Forms, at least <paramref name="least"/>.</summary>
  private protected int RowMargin(int least) {
    for (var i = 0; i < this.Items.Count; ++i)
      if (this.Items[i] is { Available: true } item)
        least = Math.Max(least, item.Margin.Vertical);

    return least;
  }

  /// <inheritdoc/>
  /// <remarks>The items without a context of their own use the strip's, so their bindings follow it (#626).</remarks>
  protected override void OnBindingContextChanged(EventArgs e) {
    base.OnBindingContextChanged(e);
    foreach (var item in this.Items)
      item.NotifyBindingContextChanged(force: false);
  }

  /// <inheritdoc/>
  protected override void OnEnabledChanged(EventArgs e) {
    base.OnEnabledChanged(e);
    this.ForEachItem(static item => item.RaiseParentEnabledChanged());
  }

  /// <inheritdoc/>
  protected override void OnBackColorChanged(EventArgs e) {
    base.OnBackColorChanged(e);
    this.ForEachItem(static item => item.RaiseParentBackColorChanged());
  }

  /// <inheritdoc/>
  protected override void OnForeColorChanged(EventArgs e) {
    base.OnForeColorChanged(e);
    this.ForEachItem(static item => item.RaiseParentForeColorChanged());
  }

  /// <inheritdoc/>
  protected override void OnRightToLeftChanged(EventArgs e) {
    base.OnRightToLeftChanged(e);
    this.ForEachItem(static item => item.RaiseParentRightToLeftChanged());
  }

  /// <inheritdoc/>
  protected override void OnFontChanged(EventArgs e) {
    base.OnFontChanged(e);
    this.ForEachItem(static item => item.RaiseOwnerFontChanged());
  }

  /// <summary>Runs <paramref name="action"/> on every item, by index so a handler that edits the list does not break the walk.</summary>
  private void ForEachItem(Action<ToolStripItem> action) {
    var items = this.Items;
    for (var i = 0; i < items.Count; ++i)
      action(items[i]);
  }

  /// <summary>The strip's items. Mutating the collection (or any item in it) lays the strip out anew and repaints it.</summary>
  public ToolStripItemCollection Items { get; }

  /// <summary>Whether <see cref="ToolStripManager.Merge(IToolStrip, IToolStrip)"/> may merge this strip, as
  /// source or target. Defaults to <see langword="true"/>.</summary>
  public bool AllowMerge {
    get => _settings?.AllowMerge ?? true;
    set {
      if (value != this.AllowMerge)
        this.Settings.AllowMerge = value;
    }
  }

  /// <summary>
  /// Whether the user can rearrange the items by dragging them with Alt held, as in Windows Forms.
  /// <see cref="BeginDrag"/> and <see cref="EndDrag"/> bracket the gesture. Off by default.
  /// </summary>
  public bool AllowItemReorder {
    get => _settings?.AllowItemReorder ?? false;
    set {
      if (value != this.AllowItemReorder)
        this.Settings.AllowItemReorder = value;
    }
  }

  /// <summary>Whether items that do not fit move into an overflow drop-down. On by default for a
  /// <see cref="ToolStrip"/>, off for the menu and status bars.</summary>
  public bool CanOverflow {
    get => _settings?.CanOverflow ?? this.DefaultCanOverflow;
    set {
      if (value == this.CanOverflow)
        return;

      this.Settings.CanOverflow = value;
      this.OnStripLayoutChanged();
    }
  }

  /// <summary>The <see cref="CanOverflow"/> of a strip nobody set it on.</summary>
  private protected virtual bool DefaultCanOverflow => false;

  /// <summary>
  /// Whether the strip shows its dotted move grip at the leading edge. Hidden by default: the platforms'
  /// own toolbars show none, and the grip moves nothing outside a tool strip panel; a <see cref="ToolStrip"/> in a
  /// <see cref="ToolStripPanel"/>, where the grip moves it, shows it by default as in Windows Forms.
  /// </summary>
  public ToolStripGripStyle GripStyle {
    get => _settings?.GripStyle ?? this.DefaultGripStyle;
    set {
      if (value is < ToolStripGripStyle.Hidden or > ToolStripGripStyle.Visible)
        throw new ArgumentOutOfRangeException(nameof(value), value, "Not a ToolStripGripStyle value.");

      if (value == this.GripStyle)
        return;

      this.Settings.GripStyle = value;
      this.OnStripLayoutChanged();
    }
  }

  /// <summary>The <see cref="GripStyle"/> of a strip nobody set it on; a derived strip may return another.</summary>
  protected virtual ToolStripGripStyle DefaultGripStyle => ToolStripGripStyle.Hidden;

  /// <summary>The <see cref="GripMargin"/> a strip has until one is set: 2 pixels on every side, as in Windows Forms.</summary>
  protected virtual Padding DefaultGripMargin => new(2);

  /// <summary>The space around the grip. Defaults to <see cref="DefaultGripMargin"/>.</summary>
  public Padding GripMargin {
    get => _settings?.GripMargin ?? this.DefaultGripMargin;
    set {
      if (value == this.GripMargin)
        return;

      this.Settings.GripMargin = value;
      this.OnStripLayoutChanged();
    }
  }

  /// <summary>The size item images are scaled to (<see cref="ToolStripItem.ImageScaling"/>). Defaults to 16×16.</summary>
  public Size ImageScalingSize {
    get => _settings?.ImageScalingSize ?? DefaultImageScalingSize;
    set {
      if (value == this.ImageScalingSize)
        return;

      this.Settings.ImageScalingSize = value;
      this.OnStripLayoutChanged();
    }
  }

  /// <summary>How the strip arranges its items. A <see cref="ToolStrip"/> defaults to
  /// <see cref="ToolStripLayoutStyle.StackWithOverflow"/>, the menu bar to a horizontal stack and the
  /// status bar to <see cref="ToolStripLayoutStyle.Table"/>, as in Windows Forms.</summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is not a <see cref="ToolStripLayoutStyle"/> member.</exception>
  public ToolStripLayoutStyle LayoutStyle {
    get => _settings?.LayoutStyle ?? this.DefaultLayoutStyle;
    set {
      if (value is < ToolStripLayoutStyle.StackWithOverflow or > ToolStripLayoutStyle.Table)
        throw new ArgumentOutOfRangeException(nameof(value), value, "Not a ToolStripLayoutStyle value.");

      if (value == this.LayoutStyle)
        return;

      this.Settings.LayoutStyle = value;
      this.OnStripLayoutChanged();
      this.OnLayoutStyleChanged(EventArgs.Empty);
    }
  }

  /// <summary>Which way the items run: <see cref="NativeForms.Orientation.Vertical"/> for a <see cref="ToolStrip"/> laid out in
  /// a column (<see cref="ToolStrip.IsVertical"/>), else <see cref="NativeForms.Orientation.Horizontal"/>; the menu and status
  /// bars are always horizontal.</summary>
  public Orientation Orientation => this is ToolStrip { IsVertical: true } ? Orientation.Vertical : Orientation.Horizontal;

  /// <summary>
  /// The <see cref="Control.Dock"/> a new strip takes. <see cref="DockStyle.None"/> here: a NativeForms strip stays where
  /// its bounds put it until code docks it, and the import writes Windows Forms' <c>Top</c> (<c>Bottom</c> for a status
  /// strip) out. A derived strip that returns another value is docked that way from its construction.
  /// </summary>
  protected virtual DockStyle DefaultDock => DockStyle.None;

  /// <summary>The largest size an item can take: the strip's <see cref="Control.DisplayRectangle"/>.</summary>
  protected internal virtual Size MaxItemSize => this.DisplayRectangle.Size;

  /// <summary>Clears <see cref="Control.MinimumSize"/>, as in Windows Forms.</summary>
  public void ResetMinimumSize() => this.MinimumSize = Size.Empty;

  /// <summary>
  /// Moves <paramref name="item"/> to <paramref name="location"/> at its current size, through its
  /// <see cref="ToolStripItem.SetBounds"/>: the call a custom layout makes to place an item.
  /// </summary>
  /// <exception cref="ArgumentNullException"><paramref name="item"/> is <see langword="null"/>.</exception>
  /// <exception cref="NotSupportedException"><paramref name="item"/> is not one of this strip's items.</exception>
  protected internal void SetItemLocation(ToolStripItem item, Point location) {
    ArgumentNullException.ThrowIfNull(item);
    if (!ReferenceEquals(item.Owner, this))
      throw new NotSupportedException("A strip can only position its own items.");

    item.SetBounds(new(location, item.Size));
  }

  /// <summary>The <see cref="LayoutStyle"/> of a strip nobody set it on.</summary>
  private protected virtual ToolStripLayoutStyle DefaultLayoutStyle => ToolStripLayoutStyle.HorizontalStackWithOverflow;

  /// <summary>
  /// Which renderer paints the strip: <see cref="ToolStripRenderMode.ManagerRenderMode"/> (the default)
  /// uses <see cref="ToolStripManager.Renderer"/>, <see cref="ToolStripRenderMode.System"/> and
  /// <see cref="ToolStripRenderMode.Professional"/> the stock renderers. Assigning <see cref="Renderer"/>
  /// switches it to <see cref="ToolStripRenderMode.Custom"/>, which cannot be chosen directly.
  /// </summary>
  /// <exception cref="NotSupportedException">The value is <see cref="ToolStripRenderMode.Custom"/>.</exception>
  public ToolStripRenderMode RenderMode {
    get => _settings?.RenderMode ?? ToolStripRenderMode.ManagerRenderMode;
    set {
      if (value is < ToolStripRenderMode.Custom or > ToolStripRenderMode.ManagerRenderMode)
        throw new ArgumentOutOfRangeException(nameof(value), value, "Not a ToolStripRenderMode value.");
      if (value == ToolStripRenderMode.Custom)
        throw new NotSupportedException("Assign Renderer to use a custom renderer; RenderMode cannot be set to Custom.");

      if (value == this.RenderMode && _settings?.Renderer is null)
        return;

      var settings = this.Settings;
      settings.RenderMode = value;
      settings.Renderer = null;
      this.OnRendererChanged(EventArgs.Empty);
    }
  }

  /// <summary>
  /// The renderer that paints the strip. Reading it gives the one <see cref="RenderMode"/> selects;
  /// assigning one sets <see cref="RenderMode"/> to <see cref="ToolStripRenderMode.Custom"/>, and assigning
  /// <see langword="null"/> goes back to <see cref="ToolStripRenderMode.ManagerRenderMode"/>.
  /// </summary>
  public ToolStripRenderer Renderer {
    get => _settings?.Renderer ?? ToolStripManager.RendererFor(this.RenderMode);
    set {
      if (ReferenceEquals(value, _settings?.Renderer))
        return;

      var settings = this.Settings;
      settings.Renderer = value;
      settings.RenderMode = value is null ? ToolStripRenderMode.ManagerRenderMode : ToolStripRenderMode.Custom;
      this.OnRendererChanged(EventArgs.Empty);
    }
  }

  /// <summary>Whether hovering an item shows its <see cref="ToolStripItem.ToolTipText"/>. On by default
  /// for a <see cref="ToolStrip"/>, off for the menu and status bars, as in Windows Forms.</summary>
  public bool ShowItemToolTips {
    get => _settings?.ShowItemToolTips ?? this.DefaultShowItemToolTips;
    set {
      if (value != this.ShowItemToolTips)
        this.Settings.ShowItemToolTips = value;
    }
  }

  /// <summary>The <see cref="ShowItemToolTips"/> of a strip nobody set it on.</summary>
  protected virtual bool DefaultShowItemToolTips => false;

  /// <summary>
  /// Whether the strip spans the whole row of the tool strip panel it sits in rather than its own
  /// length. Off by default for a <see cref="ToolStrip"/>, on for the menu and status bars; a strip docked
  /// straight on a form spans its edge either way.
  /// </summary>
  public bool Stretch {
    get => _settings?.Stretch ?? this.DefaultStretch;
    set {
      if (value != this.Stretch)
        this.Settings.Stretch = value;
    }
  }

  /// <summary>The <see cref="Stretch"/> of a strip nobody set it on.</summary>
  private protected virtual bool DefaultStretch => true;

  /// <summary>Which way the item captions run unless an item says otherwise. Defaults to <see cref="ToolStripTextDirection.Horizontal"/>.</summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is not a <see cref="ToolStripTextDirection"/> member.</exception>
  public ToolStripTextDirection TextDirection {
    get => (ToolStripTextDirection)(_settings?.TextDirection ?? (byte)ToolStripTextDirection.Horizontal);
    set {
      if (value is < ToolStripTextDirection.Inherit or > ToolStripTextDirection.Vertical270)
        throw new ArgumentOutOfRangeException(nameof(value), value, "Not a ToolStripTextDirection value.");

      if (value == this.TextDirection)
        return;

      this.Settings.TextDirection = (byte)value;
      this.OnStripLayoutChanged();
    }
  }

  /// <summary>
  /// The side the strip's drop-down items open on unless an item names its own
  /// <see cref="ToolStripDropDownItem.DropDownDirection"/>. Left at <see cref="ToolStripDropDownDirection.Default"/> it
  /// resolves as in Windows Forms: below a horizontal strip (above one docked at the bottom), to the right of a
  /// vertical one (to the left of one docked right), mirrored right to left.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is not a <see cref="ToolStripDropDownDirection"/> member.</exception>
  public virtual ToolStripDropDownDirection DefaultDropDownDirection {
    get {
      var direction = _settings?.DropDownDirection ?? ToolStripDropDownDirection.Default;
      if (direction != ToolStripDropDownDirection.Default)
        return direction;

      var rightToLeft = this.IsRightToLeft;
      if (this.Orientation == Orientation.Vertical)
        return this.Dock == DockStyle.Right && !rightToLeft ? ToolStripDropDownDirection.Left : ToolStripDropDownDirection.Right;

      return this.Dock == DockStyle.Bottom
          ? rightToLeft ? ToolStripDropDownDirection.AboveLeft : ToolStripDropDownDirection.AboveRight
          : rightToLeft ? ToolStripDropDownDirection.BelowLeft : ToolStripDropDownDirection.BelowRight;
    }
    set {
      if (value is < ToolStripDropDownDirection.AboveLeft or > ToolStripDropDownDirection.Default)
        throw new ArgumentOutOfRangeException(nameof(value), value, "Not a ToolStripDropDownDirection value.");

      if (_settings is null && value == ToolStripDropDownDirection.Default)
        return;

      this.Settings.DropDownDirection = value;
    }
  }

  /// <summary>
  /// The item <see cref="ToolStripItemCollection.Add(string?, IImage?, EventHandler?)"/> creates on this strip:
  /// a <see cref="ToolStripButton"/>, or a <see cref="ToolStripSeparator"/> for the text <c>"-"</c>, as in Windows Forms.
  /// </summary>
  /// <param name="text">The caption; <see langword="null"/> for none.</param>
  /// <param name="image">The icon; <see langword="null"/> for none.</param>
  /// <param name="onClick">Subscribed to <see cref="ToolStripItem.Click"/>; <see langword="null"/> for none.</param>
  protected internal virtual ToolStripItem CreateDefaultItem(string? text, IImage? image, EventHandler? onClick)
    => ToolStripItemFactory.CreateButtonItem(text, image, onClick);

  /// <inheritdoc/>
  ToolStripItem IToolStrip.CreateDefaultItem(string? text, IImage? image, EventHandler? onClick) => this.CreateDefaultItem(text, image, onClick);

  /// <inheritdoc/>
  List<ToolStripManager.MergeRecord>? IToolStrip.MergeHistory {
    get => _settings?.MergeHistory;
    set => this.Settings.MergeHistory = value;
  }

  /// <summary>Whether this is a drop-down; a strip is not (a <see cref="ToolStripDropDown"/> is no strip here).</summary>
  public bool IsDropDown => false;

  /// <summary>The item whose slot on the strip holds (<paramref name="x"/>, <paramref name="y"/>), in the
  /// strip's coordinates, or <see langword="null"/> for none.</summary>
  public ToolStripItem? GetItemAt(int x, int y) {
    var items = this.Items;
    for (var i = 0; i < items.Count; ++i)
      if (items[i] is { Available: true } item && this.ItemBounds(item).Contains(x, y))
        return item;

    return null;
  }

  /// <summary>The item whose slot holds <paramref name="point"/> (strip coordinates), or <see langword="null"/>.</summary>
  public ToolStripItem? GetItemAt(Point point) => this.GetItemAt(point.X, point.Y);

  /// <summary>
  /// The item the keyboard moves to from <paramref name="start"/>: the next one for
  /// <see cref="ArrowDirection.Right"/> and <see cref="ArrowDirection.Down"/>, the previous one for
  /// <see cref="ArrowDirection.Left"/> and <see cref="ArrowDirection.Up"/>, wrapping around and skipping
  /// separators and items that are not available. A <see langword="null"/> start begins at the near end;
  /// <see langword="null"/> when no item qualifies.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="direction"/> is not an <see cref="ArrowDirection"/> member.</exception>
  public virtual ToolStripItem? GetNextItem(ToolStripItem? start, ArrowDirection direction) {
    var step = direction switch {
      ArrowDirection.Right or ArrowDirection.Down => 1,
      ArrowDirection.Left or ArrowDirection.Up => -1,
      _ => throw new ArgumentOutOfRangeException(nameof(direction), direction, "Not an ArrowDirection value."),
    };
    var items = this.Items;
    var count = items.Count;
    if (count == 0)
      return null;

    var from = start is null ? -1 : items.IndexOf(start);
    if (from < 0)
      from = step > 0 ? -1 : count;

    for (var n = 1; n <= count; ++n) {
      var item = items[(((from + (n * step)) % count) + count) % count];
      if (item.Available && item is not ToolStripSeparator)
        return item;
    }

    return null;
  }

  // --- Events ----------------------------------------------------------------------------------

  /// <summary>Raised after an item joined <see cref="Items"/>.</summary>
  public event EventHandler<ToolStripItemEventArgs>? ItemAdded {
    add => this.AddHandler(_itemAddedEvent, value);
    remove => this.RemoveHandler(_itemAddedEvent, value);
  }

  /// <summary>Raised after an item left <see cref="Items"/>.</summary>
  public event EventHandler<ToolStripItemEventArgs>? ItemRemoved {
    add => this.AddHandler(_itemRemovedEvent, value);
    remove => this.RemoveHandler(_itemRemovedEvent, value);
  }

  /// <summary>Raised when an item on the strip is clicked, before the item's own <see cref="ToolStripItem.Click"/>.</summary>
  public event EventHandler<ToolStripItemClickedEventArgs>? ItemClicked {
    add => this.AddHandler(_itemClickedEvent, value);
    remove => this.RemoveHandler(_itemClickedEvent, value);
  }

  /// <summary>Raised when the user starts dragging an item to reorder it (<see cref="AllowItemReorder"/>).</summary>
  public event EventHandler? BeginDrag {
    add => this.AddHandler(_beginDragEvent, value);
    remove => this.RemoveHandler(_beginDragEvent, value);
  }

  /// <summary>Raised when the user drops a dragged item.</summary>
  public event EventHandler? EndDrag {
    add => this.AddHandler(_endDragEvent, value);
    remove => this.RemoveHandler(_endDragEvent, value);
  }

  /// <summary>Raised after a layout pass placed the items.</summary>
  public event EventHandler? LayoutCompleted {
    add => this.AddHandler(_layoutCompletedEvent, value);
    remove => this.RemoveHandler(_layoutCompletedEvent, value);
  }

  /// <summary>Raised after <see cref="LayoutStyle"/> changed.</summary>
  public event EventHandler? LayoutStyleChanged {
    add => this.AddHandler(_layoutStyleChangedEvent, value);
    remove => this.RemoveHandler(_layoutStyleChangedEvent, value);
  }

  /// <summary>Raised after <see cref="Renderer"/> or <see cref="RenderMode"/> changed.</summary>
  public event EventHandler? RendererChanged {
    add => this.AddHandler(_rendererChangedEvent, value);
    remove => this.RemoveHandler(_rendererChangedEvent, value);
  }

  /// <summary>Raised after the grip was painted, with its bounds as the clip rectangle.</summary>
  public event EventHandler<PaintEventArgs>? PaintGrip {
    add => this.AddHandler(_paintGripEvent, value);
    remove => this.RemoveHandler(_paintGripEvent, value);
  }

  /// <summary>Raises <see cref="ItemAdded"/>.</summary>
  protected virtual void OnItemAdded(ToolStripItemEventArgs e) => (this.GetHandler(_itemAddedEvent) as EventHandler<ToolStripItemEventArgs>)?.Invoke(this, e);

  /// <summary>Raises <see cref="ItemRemoved"/>.</summary>
  protected virtual void OnItemRemoved(ToolStripItemEventArgs e) => (this.GetHandler(_itemRemovedEvent) as EventHandler<ToolStripItemEventArgs>)?.Invoke(this, e);

  /// <summary>Raises <see cref="ItemClicked"/>.</summary>
  protected virtual void OnItemClicked(ToolStripItemClickedEventArgs e) => (this.GetHandler(_itemClickedEvent) as EventHandler<ToolStripItemClickedEventArgs>)?.Invoke(this, e);

  /// <summary>Raises <see cref="BeginDrag"/>.</summary>
  protected virtual void OnBeginDrag(EventArgs e) => this.RaiseEvent(_beginDragEvent, e);

  /// <summary>Raises <see cref="EndDrag"/>.</summary>
  protected virtual void OnEndDrag(EventArgs e) => this.RaiseEvent(_endDragEvent, e);

  /// <summary>Raises <see cref="LayoutCompleted"/>.</summary>
  protected virtual void OnLayoutCompleted(EventArgs e) => this.RaiseEvent(_layoutCompletedEvent, e);

  /// <summary>Raises <see cref="LayoutStyleChanged"/>.</summary>
  protected virtual void OnLayoutStyleChanged(EventArgs e) => this.RaiseEvent(_layoutStyleChangedEvent, e);

  /// <summary>Raises <see cref="RendererChanged"/>; the strip repaints in the new renderer, which first gets the strip
  /// through <see cref="ToolStripRenderer.Initialize"/> and <see cref="ToolStripRenderer.InitializeItem"/>.</summary>
  protected virtual void OnRendererChanged(EventArgs e) {
    if (this.IsHandleCreated)
      this.InitializeRenderer();

    this.Invalidate();
    this.RaiseEvent(_rendererChangedEvent, e);
  }

  /// <inheritdoc/>
  private protected override void OnRealized(IControlPeer peer) {
    base.OnRealized(peer);
    this.InitializeRenderer();
  }

  /// <summary>Hands the strip (a <see cref="ToolStrip"/> only) and each of its items to the renderer's Initialize hooks.</summary>
  private void InitializeRenderer() {
    var renderer = this.Renderer;
    if (this is ToolStrip strip)
      renderer.Initialize(strip);

    for (var i = 0; i < this.Items.Count; ++i)
      renderer.InitializeItem(this.Items[i]);
  }

  /// <summary>Raises <see cref="PaintGrip"/>.</summary>
  protected virtual void OnPaintGrip(PaintEventArgs e) => (this.GetHandler(_paintGripEvent) as EventHandler<PaintEventArgs>)?.Invoke(this, e);

  /// <summary>Whether a <see cref="PaintGrip"/> handler listens; the arguments are made only then.</summary>
  private protected bool WantsPaintGrip => this.GetHandler(_paintGripEvent) is not null;

  /// <summary>Raises <see cref="ItemClicked"/> for <paramref name="item"/> through <see cref="OnItemClicked"/>, which a
  /// derived strip may override even when nobody listens.</summary>
  private protected void RaiseItemClicked(ToolStripItem item) => this.OnItemClicked(new(item));

  /// <inheritdoc/>
  void IToolStrip.OnItemAdded(ToolStripItem item) {
    if (this.IsHandleCreated)
      this.Renderer.InitializeItem(item);

    if (this.GetHandler(_itemAddedEvent) is not null)
      this.OnItemAdded(new(item));
  }

  /// <inheritdoc/>
  void IToolStrip.OnItemRemoved(ToolStripItem item) {
    if (this.GetHandler(_itemRemovedEvent) is not null)
      this.OnItemRemoved(new(item));
  }

  // --- Focus -----------------------------------------------------------------------------------

  /// <summary>
  /// Gives the focus back once a menu interaction that took it ends: to the control that had it before, when that
  /// control can still take it. The menu bar calls it when its menu closes, or a command on it ran, while the bar
  /// still has the focus; override to send the focus elsewhere.
  /// </summary>
  protected virtual void RestoreFocus() {
    if (this.ReleaseFocusReturn() is { IsDisposed: false, CanFocus: true } control)
      control.Focus();
  }

  /// <summary>Runs <see cref="RestoreFocus"/> when the strip still has the focus, forgetting the control to return to either way.</summary>
  private protected void EndFocusedInteraction() {
    if (this.Focused)
      this.RestoreFocus();

    this.ReleaseFocusReturn();
  }

  /// <summary>Hands out, and forgets, the control the focus goes back to; none on a strip that never takes it.</summary>
  private protected virtual Control? ReleaseFocusReturn() => null;

  /// <summary>The control the focus goes back to, which stays remembered.</summary>
  internal virtual Control? FocusReturn => null;

  // --- The strip's side of the item state ------------------------------------------------------

  /// <summary>The highlighted item — under the pointer or reached with the keyboard — or <see langword="null"/>.</summary>
  internal virtual ToolStripItem? SelectedItem => null;

  /// <summary>The item being pressed right now, or <see langword="null"/>.</summary>
  internal virtual ToolStripItem? PressedItem => null;

  /// <summary>The slot of <paramref name="item"/> after the last layout pass; empty when it has none.</summary>
  internal virtual Rectangle ItemBounds(ToolStripItem item) => Rectangle.Empty;

  /// <summary>Moves <paramref name="item"/>'s slot to <paramref name="bounds"/> (<see cref="ToolStripItem.SetBounds"/>);
  /// <paramref name="previous"/> is where it was. A strip that places its items itself returns <see langword="false"/>.</summary>
  internal virtual bool PlaceItem(ToolStripItem item, Rectangle bounds, out Rectangle previous) {
    previous = Rectangle.Empty;
    return false;
  }

  /// <summary>Opens <paramref name="item"/>'s drop-down from the strip (<see cref="ToolStripDropDownItem.ShowDropDown"/>);
  /// a strip that opens no drop-downs ignores it.</summary>
  internal virtual void ShowItemDropDown(ToolStripDropDownItem item) { }

  /// <summary>The screen point <paramref name="item"/>'s drop-down opens at (<see cref="ToolStripDropDownItem.DropDownLocation"/>).</summary>
  internal virtual Point DropDownLocationOf(ToolStripDropDownItem item) => Point.Empty;

  /// <summary>The point a drop-down extending in <paramref name="direction"/> hangs from on
  /// <paramref name="slot"/>: the corner the menu engine places it against.</summary>
  internal static Point DropDownAnchor(Rectangle slot, ToolStripDropDownDirection direction) => direction switch {
    ToolStripDropDownDirection.AboveLeft => new(slot.Right, slot.Y),
    ToolStripDropDownDirection.AboveRight or ToolStripDropDownDirection.Left => new(slot.X, slot.Y),
    ToolStripDropDownDirection.BelowLeft => new(slot.Right, slot.Bottom),
    ToolStripDropDownDirection.Right => new(slot.Right, slot.Y),
    _ => new(slot.X, slot.Bottom),
  };

  /// <summary>The top-left corner of a drop-down of <paramref name="size"/> extending in
  /// <paramref name="direction"/> from <paramref name="slot"/>.</summary>
  internal static Point DropDownOrigin(Rectangle slot, ToolStripDropDownDirection direction, Size size) {
    var anchor = DropDownAnchor(slot, direction);
    return direction switch {
      ToolStripDropDownDirection.AboveLeft => new(anchor.X - size.Width, anchor.Y - size.Height),
      ToolStripDropDownDirection.AboveRight => new(anchor.X, anchor.Y - size.Height),
      ToolStripDropDownDirection.BelowLeft or ToolStripDropDownDirection.Left => new(anchor.X - size.Width, anchor.Y),
      _ => anchor,
    };
  }

  /// <summary>Highlights <paramref name="item"/> (<see cref="ToolStripItem.Select"/>); a strip without
  /// a highlight ignores it.</summary>
  internal virtual void SelectItem(ToolStripItem item) { }

  /// <summary>The size the strip measures <paramref name="item"/> at (<see cref="ToolStripItem.GetPreferredSize"/>).</summary>
  internal virtual Size PreferredSizeOf(ToolStripItem item) => item.Size;

  /// <summary>Where the last layout pass put <paramref name="item"/>.</summary>
  internal virtual ToolStripItemPlacement ItemPlacement(ToolStripItem item)
      => item.Available ? ToolStripItemPlacement.Main : ToolStripItemPlacement.None;

  /// <summary>A setting that moves the items changed: lay the strip out anew and repaint it.</summary>
  private protected virtual void OnStripLayoutChanged() {
    this.PerformLayout();
    this.Invalidate();
  }

  /// <summary>Lays out the ordinary children and then the items, and reports the finished pass.</summary>
  private protected sealed override void OnLayout() {
    base.OnLayout();
    this.LayoutItems();
    this.OnLayoutCompleted(EventArgs.Empty);
  }

  /// <summary>Places the items; the strips' share of the layout pass, run after the ordinary children.</summary>
  private protected virtual void LayoutItems() { }
}
