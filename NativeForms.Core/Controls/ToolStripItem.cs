using System.Drawing;
using System.Windows.Input;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// Base class for everything hosted by a strip — menu items, toolbar buttons, separators, status
/// labels. An item is not a <see cref="Control"/>: it owns no peer and no bounds of its own; the
/// hosting strip (or the drop-down engine) lays it out and paints it. State changes bubble to the
/// owning collection so the strip repaints without the item ever knowing who displays it.
/// </summary>
public abstract partial class ToolStripItem : IDisposable {
  /// <summary>The collection currently holding this item, or <see langword="null"/> while detached.</summary>
  internal ToolStripItemCollection? Collection {
    get;
    set {
      if (ReferenceEquals(field, value))
        return;

      field = value;
      this.OnCollectionChangedForBindings();
    }
  }

  /// <summary>The caption. <c>&amp;</c> marks the following character as the mnemonic
  /// (<c>&amp;&amp;</c> escapes a literal ampersand).</summary>
  public string Text {
    get => field;
    set {
      value ??= string.Empty;
      if (field == value)
        return;

      field = value;
      this.ParseMnemonic(value);
      this.NotifyOwner();
      this.OnTextChanged(EventArgs.Empty);
    }
  } = string.Empty;

  /// <summary>
  /// Whether <c>&amp;</c> in <see cref="Text"/> marks the next character as the mnemonic
  /// (<c>&amp;&amp;</c> escapes it). When off, the caption is shown exactly as typed — right for data
  /// such as a file path. Defaults to <see langword="true"/>; a <see cref="ToolStripStatusLabel"/>
  /// defaults to <see langword="false"/>.
  /// </summary>
  public bool UseMnemonic {
    get => _useMnemonic ?? this.DefaultUseMnemonic;
    set {
      if (value == this.UseMnemonic)
        return;

      _useMnemonic = value;
      this.ParseMnemonic(this.Text);
      this.NotifyOwner();
    }
  }

  private bool? _useMnemonic;

  /// <summary>The <see cref="UseMnemonic"/> value of an item nobody set it on.</summary>
  private protected virtual bool DefaultUseMnemonic => true;

  /// <summary>The caption with the mnemonic markers removed — what actually gets painted.</summary>
  internal string DisplayText { get; private set; } = string.Empty;

  /// <summary>The index of the mnemonic character within <see cref="DisplayText"/>, or -1.</summary>
  internal int MnemonicIndex { get; private set; } = -1;

  /// <summary>The part of <see cref="DisplayText"/> before the mnemonic character. Cached at
  /// assignment time so underline painting allocates nothing per frame.</summary>
  internal string MnemonicPrefix { get; private set; } = string.Empty;

  /// <summary>The mnemonic character as a one-char string, for width measurement while painting.</summary>
  internal string MnemonicCharText { get; private set; } = string.Empty;

  /// <summary>A direct icon for the item; wins over <see cref="ImageList"/> + <see cref="ImageIndex"/>.</summary>
  public IImage? Image {
    get => field;
    set {
      if (ReferenceEquals(field, value))
        return;

      field = value;
      this.NotifyOwner();
    }
  }

  /// <summary>
  /// The image painted behind the item's icon and caption, laid out over its slot by
  /// <see cref="BackgroundImageLayout"/>; <see langword="null"/> (the default) for none. A hover or press
  /// highlight paints over it, as in Windows Forms. Kept in a part allocated on the first set, so an
  /// item without one pays a single null reference.
  /// </summary>
  public IImage? BackgroundImage {
    get => _background?.Image;
    set {
      if (ReferenceEquals(_background?.Image, value))
        return;

      (_background ??= new()).Image = value;
      this.NotifyOwner();
    }
  }

  /// <summary>How <see cref="BackgroundImage"/> is laid out over the item: <see cref="ImageLayout.Tile"/> by default.</summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is not an <see cref="ImageLayout"/> member.</exception>
  public ImageLayout BackgroundImageLayout {
    get => _background?.Layout ?? ImageLayout.Tile;
    set {
      if (value is < ImageLayout.None or > ImageLayout.Zoom)
        throw new ArgumentOutOfRangeException(nameof(value), value, "Not an ImageLayout value.");

      if (this.BackgroundImageLayout == value)
        return;

      (_background ??= new()).Layout = value;
      this.NotifyOwner();
    }
  }

  /// <summary>The rarely set background settings, made on the first set.</summary>
  private sealed partial class ItemBackground {
    public IImage? Image;
    public ImageLayout Layout = ImageLayout.Tile;
  }

  private ItemBackground? _background;

  /// <summary>
  /// Paints <see cref="BackgroundImage"/> over <paramref name="bounds"/>, the item's slot; nothing when it
  /// has none. An <see cref="AnimatedImage"/> (what the decoders and the importer hand back) shows its
  /// current frame, which needs the hosting strip's backend.
  /// </summary>
  internal void PaintBackgroundImage(IGraphics graphics, Rectangle bounds, IPlatformBackend? backend) {
    if (_background?.Image is not { } image)
      return;

    if (image is AnimatedImage animated) {
      if (backend is null)
        return;

      image = animated.FrameImage(backend, animated.CurrentFrameIndex(Environment.TickCount64));
    }

    BackgroundImageRenderer.Paint(graphics, image, _background.Layout, bounds, bounds);
  }

  /// <summary>
  /// Whether the icon is drawn flipped left to right when the hosting strip is right to left — for
  /// images that point somewhere (back, forward, indent). Off by default, as in Windows Forms.
  /// </summary>
  public bool RightToLeftAutoMirrorImage {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.NotifyOwner();
    }
  }

  /// <summary>Draws the item's resolved icon into a strip's box, flipped where <see cref="RightToLeftAutoMirrorImage"/> asks for it.</summary>
  internal void DrawIcon(IGraphics g, IImage icon, Rectangle box, bool rightToLeft)
      => IconPlacement.Draw(g, icon, box, this.IconScaling, rightToLeft && this.RightToLeftAutoMirrorImage);

  /// <summary>The icon store <see cref="ImageIndex"/> indexes into: the item's own list, else the
  /// <see cref="ToolStrip.ImageList"/> of the strip that hosts it (the only one Windows Forms has), or
  /// <see langword="null"/> for none.</summary>
  public ImageList? ImageList {
    get => field ?? this.Collection?.ImageList;
    set {
      if (ReferenceEquals(field, value))
        return;

      field = value;
      this.NotifyOwner();
    }
  }

  /// <summary>The index of this item's icon within <see cref="ImageList"/>; negative for none.</summary>
  public int ImageIndex {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.NotifyOwner();
    }
  } = -1;

  /// <summary>The key of this item's icon in the owning toolbar's <c>ImageList</c>, used when
  /// <see cref="ImageIndex"/> is unset (&lt; 0). The index takes precedence when both are set.</summary>
  public string? ImageKey {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.NotifyOwner();
    }
  }

  /// <summary>
  /// Whether the item reacts to the user. With a <see cref="Command"/> attached the command's
  /// <see cref="ICommand.CanExecute"/> gates the effective value on top of the assigned one, so a
  /// view-model guard greys the item out automatically.
  /// </summary>
  public bool Enabled {
    get => field && this.Owner is not ToolStripDropDown { Enabled: false } && (this.Command?.CanExecute(this.CommandParameter) ?? true);
    set {
      if (field == value)
        return;

      var was = this.Enabled;
      field = value;
      this.NotifyOwner();
      if (this.Enabled != was)
        this.OnEnabledChanged(EventArgs.Empty);
    }
  } = true;

  /// <summary>
  /// Whether the strip measures the item — its padding, icon, caption and drop-down arrow — as in
  /// Windows Forms, where it defaults to <see langword="true"/>. Off, the item takes the width of its
  /// <see cref="Size"/>; the height is always the strip's row.
  /// </summary>
  public bool AutoSize {
    get => _settings?.AutoSize ?? true;
    set {
      if (value == this.AutoSize)
        return;

      this.Settings.AutoSize = value;
      this.NotifyOwner();
    }
  }

  /// <summary>
  /// The designed size of the item. The strip lays the item out at this width while
  /// <see cref="AutoSize"/> is off (a zero width falls back to the measured one) and measures it
  /// otherwise; the height follows the strip's row either way.
  /// </summary>
  public Size Size {
    get => _settings?.Size is { IsEmpty: false } size ? size : this.DefaultSize;
    set {
      if (value == this.Size)
        return;

      this.Settings.Size = value;
      if (!this.AutoSize)
        this.NotifyOwner();
    }
  }

  /// <summary>
  /// Whether the item takes part in its strip: it occupies space and paints when there is room. This is
  /// the item's own flag, which <see cref="Visible"/> combines with the visibility of the strip.
  /// </summary>
  public bool Available {
    get => _available;
    set => this.SetVisibleCore(value);
  }

  private bool _available = true;
  private bool _disposed;

  private static readonly object _disposedEvent = new();

  /// <summary>Whether <see cref="Dispose()"/> ran.</summary>
  public bool IsDisposed => _disposed;

  /// <summary>Raised once, after the item was disposed.</summary>
  public event EventHandler? Disposed {
    add => (_events ??= new()).Add(_disposedEvent, value);
    remove => _events?.Remove(_disposedEvent, value);
  }

  /// <summary>Disposes the item: <see cref="Dispose(bool)"/> takes it off its strip and releases what it owns, then
  /// <see cref="Disposed"/> is raised. Safe to call more than once.</summary>
  public void Dispose() {
    if (_disposed)
      return;

    _disposed = true;
    this.Dispose(true);
    (_events?[_disposedEvent] as EventHandler)?.Invoke(this, EventArgs.Empty);
    GC.SuppressFinalize(this);
  }

  /// <summary>Releases the item: takes it out of its strip's or drop-down's <c>Items</c>. A derived item overrides to
  /// release its own parts and calls the base.</summary>
  /// <param name="disposing">Always <see langword="true"/>; items have no finalizer.</param>
  protected virtual void Dispose(bool disposing) {
    if (disposing)
      this.Collection?.Remove(this);
  }

  /// <summary>
  /// Sets whether the item takes part in its strip, as Windows Forms' <c>ToolStripItem.SetVisibleCore</c>: what
  /// <see cref="Available"/> and <see cref="Visible"/> set. A change lays the strip out anew and raises
  /// <see cref="AvailableChanged"/> and <see cref="VisibleChanged"/>.
  /// </summary>
  /// <param name="visible">Whether the item takes part.</param>
  protected internal virtual void SetVisibleCore(bool visible) {
    if (this.Available == visible)
      return;

    _available = visible;
    this.NotifyOwner();
    this.OnAvailableChanged(EventArgs.Empty);
    this.OnVisibleChanged(EventArgs.Empty);
  }

  /// <summary>
  /// Whether the item is shown: it is <see cref="Available"/> and the strip control hosting it is visible.
  /// A detached item, or one in a drop-down, reports its own flag. Setting it sets <see cref="Available"/>.
  /// </summary>
  public bool Visible {
    get => this.Available && (this.Collection?.Host is not Control host || host.Visible);
    set => this.Available = value;
  }

  private static readonly object _textChangedEvent = new();
  private static readonly object _enabledChangedEvent = new();
  private static readonly object _visibleChangedEvent = new();

  /// <summary>The handlers of the item's change events, created on the first subscription — an item
  /// nobody listens to pays one null reference for all of them (PRD §4).</summary>
  private SparseEventList? _events;

  /// <summary>Raised after <see cref="Text"/> changed.</summary>
  public event EventHandler? TextChanged {
    add => (_events ??= new()).Add(_textChangedEvent, value);
    remove => _events?.Remove(_textChangedEvent, value);
  }

  /// <summary>Raised after the assigned <see cref="Enabled"/> flag changed the effective value; a
  /// <see cref="Command"/> guard re-evaluating does not raise it.</summary>
  public event EventHandler? EnabledChanged {
    add => (_events ??= new()).Add(_enabledChangedEvent, value);
    remove => _events?.Remove(_enabledChangedEvent, value);
  }

  /// <summary>Raised after <see cref="Visible"/> changed.</summary>
  public event EventHandler? VisibleChanged {
    add => (_events ??= new()).Add(_visibleChangedEvent, value);
    remove => _events?.Remove(_visibleChangedEvent, value);
  }

  /// <summary>Raises <see cref="TextChanged"/>.</summary>
  protected virtual void OnTextChanged(EventArgs e) => (_events?[_textChangedEvent] as EventHandler)?.Invoke(this, e);

  /// <summary>Raises <see cref="EnabledChanged"/>.</summary>
  protected virtual void OnEnabledChanged(EventArgs e) => (_events?[_enabledChangedEvent] as EventHandler)?.Invoke(this, e);

  /// <summary>Raises <see cref="VisibleChanged"/>.</summary>
  protected virtual void OnVisibleChanged(EventArgs e) => (_events?[_visibleChangedEvent] as EventHandler)?.Invoke(this, e);

  /// <summary>
  /// Hover text for this item, the moral equivalent of <c>ToolStripItem.ToolTipText</c>. An item
  /// owns no peer, so the tip is floated by the hosting <see cref="ToolStrip"/> rather than by the
  /// <see cref="ToolTip"/> component, which registers per <see cref="Control"/> — but the delays
  /// and the popup painting are the same ones. Empty or <see langword="null"/> means no tip.
  /// </summary>
  /// <remarks>
  /// This matters most for an icon-only button, which otherwise states nowhere at all what it does.
  /// </remarks>
  /// <para>With <see cref="AutoToolTip"/> on and no tip text set, the tip is the caption without its
  /// mnemonic marker, as in Windows Forms.</para>
  public string? ToolTipText {
    get => field is { Length: > 0 } || !this.AutoToolTip || this.DisplayText.Length == 0 ? field : this.DisplayText;
    set;
  }

  /// <summary>Arbitrary user data riding along with the item.</summary>
  public object? Tag { get; set; }

  /// <summary>
  /// The MVVM command this item invokes. <see cref="PerformClick"/> executes it, its
  /// <see cref="ICommand.CanExecuteChanged"/> re-evaluates <see cref="Enabled"/>, and the hosting
  /// strip repaints — the same wiring a bound button gets.
  /// </summary>
  public ICommand? Command {
    get => field;
    set {
      if (ReferenceEquals(field, value))
        return;

      if (field is not null)
        field.CanExecuteChanged -= this.OnCanExecuteChanged;

      field = value;
      if (value is not null)
        value.CanExecuteChanged += this.OnCanExecuteChanged;

      this.NotifyOwner();
      this.OnCommandChanged(EventArgs.Empty);
    }
  }

  /// <summary>Raised when the item is activated (click, Enter, shortcut).</summary>
  public event EventHandler? Click;

  /// <summary>Activates the item as a user click would: raises <see cref="Click"/> and executes
  /// <see cref="Command"/>. A no-op while the item is not <see cref="Enabled"/>.</summary>
  public void PerformClick() {
    if (!this.Enabled)
      return;

    this.OnClick(EventArgs.Empty);
    this.OnRequestCommandExecute(EventArgs.Empty);
  }

  /// <summary>
  /// Runs the <see cref="Command"/> after a click, as Windows Forms' <c>ToolStripItem.OnRequestCommandExecute</c>: the
  /// base executes it with <see cref="CommandParameter"/> when it can execute. An override decides whether, or when,
  /// the command runs.
  /// </summary>
  /// <param name="e">Empty.</param>
  protected virtual void OnRequestCommandExecute(EventArgs e) {
    var command = this.Command;
    var parameter = this.CommandParameter;
    if (command is not null && command.CanExecute(parameter))
      command.Execute(parameter);
  }

  /// <summary>Raises <see cref="Click"/>. Subclasses toggle their check state before delegating here.</summary>
  protected virtual void OnClick(EventArgs e) => this.Click?.Invoke(this, e);

  /// <summary>The effective icon: <see cref="Image"/> first, then <see cref="ImageList"/> +
  /// <see cref="ImageIndex"/>/<see cref="ImageKey"/> materialized against <paramref name="backend"/>.</summary>
  /// <remarks>With a <paramref name="target"/> size the list's variant closest to it is chosen, and a
  /// template image is tinted for <paramref name="state"/> in <paramref name="theme"/>'s colours.</remarks>
  internal IImage? ResolveImage(IPlatformBackend? backend, Size target = default, ITheme? theme = null, ImageDrawState state = ImageDrawState.Normal) {
    // An AnimatedImage — what the decoders hand back, and what a caller builds for a drawn icon —
    // describes pixels rather than being a bitmap the backend can blit, so it is resolved to its
    // current frame here. Handing it over raw paints nothing at all.
    if (this.Image is { } image) {
      var direct = this.KeyTransparent(image);
      return direct is AnimatedImage animated && backend is not null
          ? animated.FrameImage(backend, animated.CurrentFrameIndex(Environment.TickCount64))
          : direct;
    }

    var images = this.ImageList;
    var index = ImageList.ResolveIndex(images, this.ImageIndex, this.ImageKey);
    if (images is null || backend is null || index < 0 || index >= images.Count)
      return null;

    return target.IsEmpty || theme is null
        ? images.GetImage(index, backend)
        : images.GetImage(index, backend, target, theme, this.Enabled ? state : ImageDrawState.Disabled);
  }

  /// <summary>How this item's icon is resampled in its slot: its <see cref="ImageList"/>'s
  /// <see cref="NativeForms.ImageList.Scaling"/>, and <see cref="ImageScaling.Crisp"/> for a direct <see cref="Image"/>.</summary>
  internal Drawing.ImageScaling IconScaling => this.Image is null && this.ImageList is { } images ? images.Scaling : Drawing.ImageScaling.Crisp;

  /// <summary>Whether this item shows any icon — a direct <see cref="Image"/> or a resolvable
  /// <see cref="ImageIndex"/>/<see cref="ImageKey"/> in the owning <see cref="ImageList"/>.</summary>
  internal bool HasIcon => this.Image is not null || ImageList.ResolveIndex(this.ImageList, this.ImageIndex, this.ImageKey) >= 0;

  /// <summary>Repaints the item: asks the hosting strip to repaint the item's slot.</summary>
  public void Invalidate() => this.Invalidate(new(Point.Empty, this.Bounds.Size));

  /// <summary>Repaints part of the item, <paramref name="r"/> in the item's own coordinates.</summary>
  public void Invalidate(Rectangle r) {
    if (this.Owner is not ToolStripBase strip)
      return;

    var slot = this.Bounds;
    if (slot.IsEmpty)
      strip.Invalidate();
    else
      strip.Invalidate(new(slot.X + r.X, slot.Y + r.Y, r.Width, r.Height));
  }

  /// <summary>Makes the item the highlighted one of its strip or open drop-down, as if the keyboard had moved to it;
  /// <see cref="Selected"/> turns true, and <see cref="SelectedChanged"/> and <see cref="Highlighted"/> are raised.
  /// In a closed drop-down nothing is highlighted.</summary>
  public void Select() {
    switch (this.Owner) {
      case ToolStripBase strip:
        strip.SelectItem(this);
        break;
      case ToolStripDropDown { Host: { } menu }:
        menu.Highlight(this);
        break;
    }
  }

  /// <summary>The size the strip lays the item out at; <paramref name="constrainingSize"/> is ignored,
  /// as items take their own measured size. Off a strip that measures, the designed <see cref="Size"/>.</summary>
  public Size GetPreferredSize(Size constrainingSize)
      => this.Owner is ToolStripBase strip ? strip.PreferredSizeOf(this) : this.Size;

  /// <summary>Tells the owning collection (and thus the hosting strip) that this item changed.</summary>
  private protected void NotifyOwner() => this.Collection?.NotifyItemChanged();

  /// <summary>
  /// Splits the caption into its painted text and mnemonic metadata: the first single <c>&amp;</c>
  /// marks the following character, <c>&amp;&amp;</c> collapses to a literal ampersand. Runs once
  /// per assignment so the paint path never re-parses or allocates.
  /// </summary>
  private void ParseMnemonic(string text) {
    if (!this.UseMnemonic || !text.Contains('&')) {
      this.DisplayText = text;
      this.MnemonicIndex = -1;
      this.MnemonicPrefix = string.Empty;
      this.MnemonicCharText = string.Empty;
      return;
    }

    var display = new System.Text.StringBuilder(text.Length);
    var mnemonic = -1;
    for (var i = 0; i < text.Length; ++i) {
      var c = text[i];
      if (c == '&' && i + 1 < text.Length) {
        var next = text[i + 1];
        if (next != '&' && mnemonic < 0)
          mnemonic = display.Length;

        display.Append(next);
        ++i;
        continue;
      }

      if (c != '&')
        display.Append(c);
    }

    var result = display.ToString();
    this.DisplayText = result;
    this.MnemonicIndex = mnemonic;
    this.MnemonicPrefix = mnemonic > 0 ? result[..mnemonic] : string.Empty;
    this.MnemonicCharText = mnemonic >= 0 ? result[mnemonic].ToString() : string.Empty;
  }

  /// <summary>The command's guard changed; the effective <see cref="Enabled"/> may differ now.</summary>
  private void OnCanExecuteChanged(object? sender, EventArgs e) {
    this.NotifyOwner();
    this.OnCommandCanExecuteChanged(e);
  }
}
