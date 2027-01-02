using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

// What an item shows and where: its size, display style, alignment, image scaling, the appearance overrides and the
// merge settings. Most items never change any of these, so they live in one part made on the first set —
// an item that keeps the defaults pays a single null reference for all of them (PRD §4).
public abstract partial class ToolStripItem {
  /// <summary>The rarely changed settings of an item, made on the first set.</summary>
  private sealed class ItemSettings {
    public bool AutoSize = true;
    public Size Size;
    public ToolStripItemDisplayStyle? DisplayStyle;
    public ToolStripItemAlignment Alignment;
    public ContentAlignment ImageAlign = ContentAlignment.MiddleCenter;
    public ContentAlignment? TextAlign;
    public TextImageRelation TextImageRelation = TextImageRelation.ImageBeforeText;
    public ToolStripItemImageScaling ImageScaling = ToolStripItemImageScaling.SizeToFit;
    public ToolStripItemOverflow? Overflow;
    public bool? AutoToolTip;
    public bool DoubleClickEnabled;
    public Color BackColor;
    public Color ForeColor;
    public Color ImageTransparentColor;
    public Font? Font;
    public Padding? Margin;
    public Padding? Padding;
    public MergeAction MergeAction;
    public int MergeIndex = -1;
    public ToolStripTextDirection TextDirection;
    public RightToLeft RightToLeft = RightToLeft.Inherit;
    public object? CommandParameter;
    public AnchorStyles Anchor = AnchorStyles.Top | AnchorStyles.Left;
    public DockStyle Dock;
    public bool AllowDrop;

    /// <summary>The image <see cref="KeyedImage"/> was keyed from, and with which colour.</summary>
    public IImage? KeyedSource;
    public Color KeyedColor;

    /// <summary><see cref="Image"/> with <see cref="ImageTransparentColor"/> keyed out, made once per image and colour.</summary>
    public AnimatedImage? KeyedImage;

    /// <summary>When the last click that could start a double click landed, as a tick count.</summary>
    public long LastClickTicks;

    /// <summary>The item's data binding state, made on first use (#626).</summary>
    public ItemBindings? Bindings;

    /// <summary>What assistive technology is told about the item, made on the first accessibility setting or request.</summary>
    public ItemAccessibility? Accessibility;

    /// <summary>Where a flow or table strip's layout settings put the item, made on the first such setting (#770).</summary>
    public LayoutCell? Cell;
  }

  /// <summary>An item's place in a flow or table strip: its flow break, the cell it was pinned to and its spans.</summary>
  internal sealed class LayoutCell {
    public bool FlowBreak;
    public int Column = -1;
    public int Row = -1;
    public int ColumnSpan = 1;
    public int RowSpan = 1;
  }

  /// <summary>The item's place set through its strip's layout settings, or <see langword="null"/> while it has none.</summary>
  internal LayoutCell? StripCell => _settings?.Cell;

  /// <summary>The item's place, made on the first setting.</summary>
  internal LayoutCell OwnStripCell => this.Settings.Cell ??= new();

  /// <summary>The accessibility settings of an item and its accessible element; one part, since few items set any.</summary>
  private sealed class ItemAccessibility {
    public string? Name;
    public string? Description;
    public AccessibleRole Role;
    public string? DefaultActionDescription;
    public AccessibleObject? Element;
  }

  private ItemSettings? _settings;

  private ItemSettings Settings => _settings ??= new();

  /// <summary>
  /// The item's name: what <see cref="ToolStripItemCollection.this[string]"/>, <see cref="ToolStripItemCollection.Find"/>
  /// and the designer know it by. Empty by default.
  /// </summary>
  public string Name {
    get => field;
    set => field = value ?? string.Empty;
  } = string.Empty;

  /// <summary>What the item shows: its image, its text, both (the default) or neither.</summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is not a <see cref="ToolStripItemDisplayStyle"/> member.</exception>
  public ToolStripItemDisplayStyle DisplayStyle {
    get => _settings?.DisplayStyle ?? this.DefaultDisplayStyle;
    set {
      if (value is < ToolStripItemDisplayStyle.None or > ToolStripItemDisplayStyle.ImageAndText)
        throw new ArgumentOutOfRangeException(nameof(value), value, "Not a ToolStripItemDisplayStyle value.");

      if (value == this.DisplayStyle)
        return;

      this.Settings.DisplayStyle = value;
      this.NotifyOwner();
      this.OnDisplayStyleChanged(EventArgs.Empty);
    }
  }

  /// <summary>The <see cref="DisplayStyle"/> of an item nobody set it on.</summary>
  protected virtual ToolStripItemDisplayStyle DefaultDisplayStyle => ToolStripItemDisplayStyle.ImageAndText;

  /// <summary>
  /// Which end of a stacking strip the item sits at. <see cref="ToolStripItemAlignment.Right"/> items are
  /// placed from the trailing edge inwards, the first of them outermost — the usual spot for a status
  /// panel or a help button.
  /// </summary>
  public ToolStripItemAlignment Alignment {
    get => _settings?.Alignment ?? ToolStripItemAlignment.Left;
    set {
      if (value == this.Alignment)
        return;

      this.Settings.Alignment = value;
      this.NotifyOwner();
    }
  }

  /// <summary>Where the image sits in the item's box. Defaults to <see cref="ContentAlignment.MiddleCenter"/>.</summary>
  public ContentAlignment ImageAlign {
    get => _settings?.ImageAlign ?? ContentAlignment.MiddleCenter;
    set {
      if (value == this.ImageAlign)
        return;

      this.Settings.ImageAlign = value;
      this.NotifyOwner();
    }
  }

  /// <summary>Where the text sits in the item's box — and, with the image beside or above it, where the
  /// pair sits. Defaults to <see cref="ContentAlignment.MiddleCenter"/>.</summary>
  public ContentAlignment TextAlign {
    get => _settings?.TextAlign ?? ContentAlignment.MiddleCenter;
    set {
      if (_settings?.TextAlign == value)
        return;

      this.Settings.TextAlign = value;
      this.NotifyOwner();
    }
  }

  /// <summary>Whether <see cref="TextAlign"/> was set, even to its default: a status bar panel keeps its caption at the
  /// left edge unless it was told where.</summary>
  internal bool HasTextAlign => _settings?.TextAlign is not null;

  /// <summary>Where the image goes relative to the text. Defaults to <see cref="TextImageRelation.ImageBeforeText"/>.</summary>
  public TextImageRelation TextImageRelation {
    get => _settings?.TextImageRelation ?? TextImageRelation.ImageBeforeText;
    set {
      if (value == this.TextImageRelation)
        return;

      this.Settings.TextImageRelation = value;
      this.NotifyOwner();
    }
  }

  /// <summary>Whether the image is scaled to the strip's <see cref="ToolStripBase.ImageScalingSize"/>
  /// (the default) or keeps its own size.</summary>
  public ToolStripItemImageScaling ImageScaling {
    get => _settings?.ImageScaling ?? ToolStripItemImageScaling.SizeToFit;
    set {
      if (value == this.ImageScaling)
        return;

      this.Settings.ImageScaling = value;
      this.NotifyOwner();
    }
  }

  /// <summary>
  /// A colour painted as transparent in <see cref="Image"/> — the magenta key of classic toolbar
  /// bitmaps. <see cref="Color.Empty"/> (the default) keys nothing. Applies to decoded images
  /// (<see cref="AnimatedImage"/>, which is what the decoders and the importer produce); a backend bitmap
  /// keeps its pixels.
  /// </summary>
  public Color ImageTransparentColor {
    get => _settings?.ImageTransparentColor ?? Color.Empty;
    set {
      if (value == this.ImageTransparentColor)
        return;

      this.Settings.ImageTransparentColor = value;
      this.NotifyOwner();
    }
  }

  /// <summary>Whether the item may move into the strip's overflow drop-down: when needed (the default),
  /// always, or never.</summary>
  public ToolStripItemOverflow Overflow {
    get => _settings?.Overflow ?? this.DefaultOverflow;
    set {
      if (value == this.Overflow)
        return;

      this.Settings.Overflow = value;
      this.NotifyOwner();
    }
  }

  /// <summary>The <see cref="Overflow"/> of an item nobody set it on.</summary>
  private protected virtual ToolStripItemOverflow DefaultOverflow => ToolStripItemOverflow.AsNeeded;

  /// <summary>
  /// Whether the item's caption doubles as its tooltip while <see cref="ToolTipText"/> is empty. On by
  /// default for buttons, drop-down buttons and split buttons — whose icon-only form otherwise says
  /// nowhere what it does — and off for everything else, as in Windows Forms.
  /// </summary>
  public bool AutoToolTip {
    get => _settings?.AutoToolTip ?? this.DefaultAutoToolTip;
    set {
      if (value == this.AutoToolTip)
        return;

      this.Settings.AutoToolTip = value;
    }
  }

  /// <summary>The <see cref="AutoToolTip"/> of an item nobody set it on.</summary>
  protected virtual bool DefaultAutoToolTip => false;

  /// <summary>Whether a second click soon after the first raises <see cref="DoubleClick"/> rather than a
  /// second <see cref="Click"/>. Off by default.</summary>
  public bool DoubleClickEnabled {
    get => _settings?.DoubleClickEnabled ?? false;
    set {
      if (value != this.DoubleClickEnabled)
        this.Settings.DoubleClickEnabled = value;
    }
  }

  /// <summary>The fill behind the item; <see cref="Color.Empty"/> (the default) leaves the strip's own
  /// background, and a hover or press highlight paints over it.</summary>
  public Color BackColor {
    get => _settings?.BackColor ?? Color.Empty;
    set {
      if (value == this.BackColor)
        return;

      this.Settings.BackColor = value;
      this.NotifyOwner();
      this.OnBackColorChanged(EventArgs.Empty);
    }
  }

  /// <summary>The colour of the item's text; <see cref="Color.Empty"/> (the default) uses the theme's.</summary>
  public Color ForeColor {
    get => _settings?.ForeColor ?? Color.Empty;
    set {
      if (value == this.ForeColor)
        return;

      this.Settings.ForeColor = value;
      this.NotifyOwner();
      this.OnForeColorChanged(EventArgs.Empty);
    }
  }

  /// <summary>The font of the item's text; <see langword="null"/> (the default) uses the theme's.</summary>
  public Font? Font {
    get => _settings?.Font;
    set {
      if (value == this.Font)
        return;

      this.Settings.Font = value;
      this.NotifyOwner();
      this.OnFontChanged(EventArgs.Empty);
    }
  }

  /// <summary>
  /// The space kept free around the item on the strip. Defaults to none — the button padding inside an
  /// item already spaces a toolbar the way the platform does — or to what Windows Forms starts the item with on a
  /// strip whose <see cref="ToolStripBase.ChildSpacing"/> says so.
  /// </summary>
  public Padding Margin {
    get => _settings?.Margin ?? this.DefaultMargin;
    set {
      // Kept even when it equals the default, which depends on the strip the item joins.
      if (value == _settings?.Margin)
        return;

      var old = this.Margin;
      this.Settings.Margin = value;
      if (old != value)
        this.NotifyOwner();
    }
  }

  /// <summary>Extra space inside the item, around its image and text, on top of the standard button padding.</summary>
  public Padding Padding {
    get => _settings?.Padding ?? this.DefaultPadding;
    set {
      if (value == this.Padding)
        return;

      this.Settings.Padding = value;
      this.NotifyOwner();
    }
  }

  /// <summary>Which way the item's text runs; <see cref="ToolStripTextDirection.Inherit"/> (the default)
  /// follows the strip's <see cref="ToolStripBase.TextDirection"/>.</summary>
  public ToolStripTextDirection TextDirection {
    get => _settings?.TextDirection ?? ToolStripTextDirection.Inherit;
    set {
      if (value is < ToolStripTextDirection.Inherit or > ToolStripTextDirection.Vertical270)
        throw new ArgumentOutOfRangeException(nameof(value), value, "Not a ToolStripTextDirection value.");

      if (value == this.TextDirection)
        return;

      this.Settings.TextDirection = value;
      this.NotifyOwner();
    }
  }

  /// <summary>The direction the item's text runs in; it follows the strip's effective direction, which in
  /// turn follows its parents.</summary>
  internal ToolStripTextDirection EffectiveTextDirection
      => this.TextDirection != ToolStripTextDirection.Inherit ? this.TextDirection
          : this.Owner is ToolStripBase strip ? strip.TextDirection is ToolStripTextDirection.Inherit ? ToolStripTextDirection.Horizontal : strip.TextDirection
          : ToolStripTextDirection.Horizontal;

  /// <summary>
  /// Whether the item lays out right to left; <see cref="NativeForms.RightToLeft.Inherit"/> (the default) follows the
  /// hosting strip, whose own setting follows its parents.
  /// </summary>
  public RightToLeft RightToLeft {
    get => _settings?.RightToLeft ?? RightToLeft.Inherit;
    set {
      if (value == this.RightToLeft)
        return;

      this.Settings.RightToLeft = value;
      this.NotifyOwner();
      this.OnRightToLeftChanged(EventArgs.Empty);
    }
  }

  /// <summary>
  /// What <see cref="ToolStripManager.Merge(IToolStrip, IToolStrip)"/> does with this item when its strip is
  /// merged into another: append it (the default), insert it at <see cref="MergeIndex"/>, replace or remove
  /// the matching target item, or only match it so its drop-down items merge.
  /// </summary>
  public MergeAction MergeAction {
    get => _settings?.MergeAction ?? MergeAction.Append;
    set {
      if (value is < MergeAction.Append or > MergeAction.MatchOnly)
        throw new ArgumentOutOfRangeException(nameof(value), value, "Not a MergeAction value.");

      if (value != this.MergeAction)
        this.Settings.MergeAction = value;
    }
  }

  /// <summary>Where <see cref="MergeAction.Insert"/> puts the item in the target, and which target item the
  /// matching actions fall back to when no text matches; -1 (the default) for none.</summary>
  public int MergeIndex {
    get => _settings?.MergeIndex ?? -1;
    set {
      if (value != this.MergeIndex)
        this.Settings.MergeIndex = value;
    }
  }

  /// <summary>The name an accessibility client reads for the item; <see langword="null"/> (the default)
  /// reads its caption.</summary>
  public string? AccessibleName {
    get => _settings?.Accessibility?.Name;
    set {
      if (value != this.AccessibleName)
        this.AccessibilityPart.Name = value;
    }
  }

  /// <summary>The description an accessibility client reads for the item.</summary>
  public string? AccessibleDescription {
    get => _settings?.Accessibility?.Description;
    set {
      if (value != this.AccessibleDescription)
        this.AccessibilityPart.Description = value;
    }
  }

  /// <summary>The role reported to accessibility clients; <see cref="NativeForms.AccessibleRole.Default"/> lets the item
  /// report its kind (push button, menu item, separator, …).</summary>
  public AccessibleRole AccessibleRole {
    get => _settings?.Accessibility?.Role ?? AccessibleRole.Default;
    set {
      if (value != this.AccessibleRole)
        this.AccessibilityPart.Role = value;
    }
  }

  /// <summary>The item's accessibility part, made on first use.</summary>
  private ItemAccessibility AccessibilityPart => this.Settings.Accessibility ??= new();

  /// <summary>The role reported to accessibility clients when <see cref="AccessibleRole"/> is left at its default.</summary>
  internal AccessibleRole EffectiveAccessibleRole => this.AccessibleRole != AccessibleRole.Default ? this.AccessibleRole : this switch {
    ToolStripMenuItem => AccessibleRole.MenuItem,
    ToolStripProgressBarItem => AccessibleRole.ProgressBar,
    ToolStripLabel { IsLink: true } => AccessibleRole.Link,
    ToolStripLabel => AccessibleRole.StaticText,
    ToolStripButton { CheckOnClick: true } => AccessibleRole.CheckButton,
    _ => AccessibleRole.PushButton,
  };

  /// <summary>The name reported to accessibility clients: <see cref="AccessibleName"/>, else the caption, else (an
  /// icon-only item) its <see cref="ToolTipText"/>.</summary>
  internal string EffectiveAccessibleName
    => this.AccessibleName ?? (this.DisplayText.Length > 0 ? this.DisplayText : this.ToolTipText ?? string.Empty);

  /// <summary>The value the <see cref="Command"/> receives in <see cref="System.Windows.Input.ICommand.CanExecute"/>
  /// and <see cref="System.Windows.Input.ICommand.Execute"/>; <see langword="null"/> by default.</summary>
  public object? CommandParameter {
    get => _settings?.CommandParameter is TargetedParameter targeted ? targeted.Parameter : _settings?.CommandParameter;
    set {
      if (Equals(value, this.CommandParameter))
        return;

      this.Settings.CommandParameter = this.CommandTarget is { } target ? new TargetedParameter(value, target) : value;
      this.NotifyOwner();
      this.OnCommandParameterChanged(EventArgs.Empty);
    }
  }

  /// <summary>Whether the item's image is painted: it has one and its display style shows images.</summary>
  internal bool ShowsImage => this.DisplayStyle is ToolStripItemDisplayStyle.Image or ToolStripItemDisplayStyle.ImageAndText && this.HasIcon;

  /// <summary>Whether the item's text is painted: it has some and its display style shows text.</summary>
  internal bool ShowsText => this.DisplayStyle is ToolStripItemDisplayStyle.Text or ToolStripItemDisplayStyle.ImageAndText && this.DisplayText.Length > 0;

  /// <summary>
  /// The size the image is painted at in a strip whose <see cref="ToolStripBase.ImageScalingSize"/> is
  /// <paramref name="scalingSize"/>: that size, or the image's own with <see cref="ToolStripItemImageScaling.None"/>.
  /// </summary>
  internal Size ImageSlotSize(Size scalingSize) {
    if (this.ImageScaling == ToolStripItemImageScaling.SizeToFit || this.Image is not { } image)
      return scalingSize;

    return new(image.Width, image.Height);
  }

  /// <summary>
  /// <paramref name="image"/> with <see cref="ImageTransparentColor"/> keyed out, built once and kept until
  /// the image or the colour changes; the image itself when nothing is keyed or it has no pixels to key.
  /// </summary>
  internal IImage KeyTransparent(IImage image) {
    if (_settings is not { ImageTransparentColor: { IsEmpty: false } key } settings || image is not AnimatedImage decoded)
      return image;

    if (!ReferenceEquals(settings.KeyedSource, image) || settings.KeyedColor != key || settings.KeyedImage is null) {
      settings.KeyedImage?.Dispose();
      settings.KeyedImage = decoded.WithTransparentKey(key);
      settings.KeyedSource = image;
      settings.KeyedColor = key;
    }

    return settings.KeyedImage;
  }
}
