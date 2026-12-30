using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.ComponentModel;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// Backend-independent icon storage shared by list, tree, combo and toolbar controls. Images are
/// added as raw 32-bit ARGB pixels long before any backend exists — typically while a form is being
/// constructed — and are materialized into native <see cref="IImage"/>s lazily, the first time a
/// realized control paints them. All images share one <see cref="ImageSize"/>, exactly like its
/// Windows Forms namesake, and like it the list is a <see cref="Component"/> a form's
/// <c>components</c> container can own and dispose.
/// </summary>
public sealed partial class ImageList : Component {
  private readonly List<int[]> _pixels = [];
  private readonly List<IImage?> _realized = [];
  private readonly List<string?> _keys = [];
  private readonly List<AnimatedImage?> _animated = [];
  private readonly List<Variant[]?> _variants = [];
  private readonly List<bool> _templates = [];
  private readonly List<Variant[]?> _rescaled = [];
  private IPlatformBackend? _backend;

  /// <summary>How many rescaled copies of one entry are kept, at most; the oldest is dropped first.</summary>
  internal const int RescaledPerEntry = 4;

  // One extra resolution of an entry: its pixels at Scale × ImageSize, realized lazily like the base.
  // Rescaled copies (see Rescaled) use the same shape with a scale of 0.
  private sealed class Variant(double scale, int width, int height, int[] pixels) {
    public double Scale { get; } = scale;
    public int Width { get; } = width;
    public int Height { get; } = height;
    public int[] Pixels { get; } = pixels;
    public IImage? Realized { get; set; }
  }

  // Tinted template images, keyed by (index, colour, size); a bounded ring so a long-running app with
  // many colours does not grow without limit. Dropped whenever the theme changes.
  private int[]? _tintIndex;
  private int[]? _tintColor;
  private int[]? _tintSize;
  private IImage?[]? _tintImage;
  private int _tintNext;
  private ITheme? _tintTheme;
  private int _tintThemeVersion;

  /// <summary>
  /// Raised as any animated entry's frame advances, so every control drawing from this list can
  /// repaint. A control subscribes when the list is assigned and unsubscribes when it is replaced;
  /// the list keeps the shared <see cref="AnimationClock"/> ticking while it holds an animated entry.
  /// </summary>
  public event EventHandler? FrameChanged;

  private void RaiseFrameChanged() => this.FrameChanged?.Invoke(this, EventArgs.Empty);

  /// <summary>The size a list has when none is given, 16 × 16 as in Windows Forms.</summary>
  public static readonly Size DefaultImageSize = new(16, 16);

  /// <summary>Creates a list of <see cref="DefaultImageSize"/> (16 × 16) images, as Windows Forms does.</summary>
  public ImageList() : this(DefaultImageSize) { }

  /// <summary>Creates a list of 16 × 16 images owned by <paramref name="container"/>, which disposes it
  /// with itself — the constructor the Windows Forms designer writes (<c>new ImageList(this.components)</c>).</summary>
  /// <exception cref="ArgumentNullException"><paramref name="container"/> is <see langword="null"/>.</exception>
  public ImageList(IContainer container) : this() {
    ArgumentNullException.ThrowIfNull(container);
    container.Add(this);
  }

  /// <summary>Creates a list whose images are all <paramref name="imageSize"/> pixels.</summary>
  /// <exception cref="ArgumentOutOfRangeException">A dimension is zero or negative.</exception>
  public ImageList(Size imageSize) => this.ImageSize = imageSize;

  /// <summary>Creates a list of square <paramref name="edgeLength"/>-pixel images.</summary>
  public ImageList(int edgeLength) : this(new Size(edgeLength, edgeLength)) { }

  /// <summary>
  /// The pixel size every image in this list has. Set it before adding images, as Windows Forms code
  /// does; changing it later resamples the stored entries to the new size (nearest neighbour, like an
  /// added image of another size) and drops everything realized, where Windows Forms keeps its entries
  /// only until the list was first drawn and loses them after. Per-DPI variants keep their own pixels.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">A dimension is zero or negative.</exception>
  public Size ImageSize {
    get => field;
    set {
      ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(value.Width, 0, nameof(value));
      ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(value.Height, 0, nameof(value));
      if (field == value)
        return;

      var previous = field;
      field = value;
      if (_pixels.Count == 0)
        return;

      for (var i = 0; i < _pixels.Count; ++i)
        if (_animated[i] is null)
          _pixels[i] = Resample(_pixels[i], previous.Width, previous.Height, value.Width, value.Height);

      this.AppearanceChanged();
    }
  }

  /// <summary>
  /// The colour that is transparent in the images: an opaque pixel of exactly this colour is realized
  /// fully transparent, the way WinForms masks a bitmap with it. Applies to every still entry, the ones
  /// already in the list included (designer code sets it after adding the images); the stored pixels
  /// stay as added, so changing it again brings them back. <see cref="Color.Transparent"/> (the default)
  /// or any colour that is not opaque keys nothing.
  /// </summary>
  public Color TransparentColor {
    get => field;
    set {
      if (field.ToArgb() == value.ToArgb())
        return;

      field = value;
      this.AppearanceChanged();
    }
  } = Color.Transparent;

  /// <summary>
  /// The colour depth entries are realized in. <see cref="ColorDepth.Depth32Bit"/> (the default, as in
  /// WinForms) keeps every colour and the alpha channel. Lower depths reduce an entry when it is
  /// realized, as the WinForms list stores it: alpha becomes a mask (below half is transparent, the rest
  /// opaque), 16 bits keep five bits per channel, 8 bits snap to the six-level colour cube and 4 bits to
  /// the 16 standard colours. The stored pixels stay as added.
  /// </summary>
  public ColorDepth ColorDepth {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.AppearanceChanged();
    }
  } = ColorDepth.Depth32Bit;

  /// <summary>Drops everything realized from the old look and asks the controls to repaint.</summary>
  private void AppearanceChanged() {
    this.DisposeRealized();
    for (var i = 0; i < _rescaled.Count; ++i)
      this.DropRescaled(i);

    this.RaiseFrameChanged();
  }

  /// <summary>Whether <see cref="TransparentColor"/> or <see cref="ColorDepth"/> change what is realized.</summary>
  private bool Reduces => this.TransparentColor.A == 0xFF || this.ColorDepth != ColorDepth.Depth32Bit;

  /// <summary>Realizes stored pixels through <see cref="TransparentColor"/> and <see cref="ColorDepth"/>.</summary>
  private IImage Realize(IPlatformBackend backend, int width, int height, int[] pixels)
      => backend.CreateImage(width, height, this.Reduces ? this.Reduce(pixels) : pixels);

  /// <summary>A copy of <paramref name="pixels"/> keyed by <see cref="TransparentColor"/> and reduced to
  /// <see cref="ColorDepth"/>; only called when <see cref="Reduces"/>, once per realized image.</summary>
  private int[] Reduce(int[] pixels) {
    var key = this.TransparentColor.A == 0xFF ? this.TransparentColor.ToArgb() : 0;
    var depth = this.ColorDepth;
    var result = new int[pixels.Length];
    for (var i = 0; i < pixels.Length; ++i) {
      var pixel = pixels[i];
      if (key != 0 && pixel == key)
        continue;

      result[i] = depth == ColorDepth.Depth32Bit ? pixel : ReduceDepth(pixel, depth);
    }

    return result;
  }

  // The 16 standard colours of the Windows default palette, the 4-bit depth's colours.
  private static readonly int[] _SixteenColours = [
    0x000000, 0x800000, 0x008000, 0x808000, 0x000080, 0x800080, 0x008080, 0xC0C0C0,
    0x808080, 0xFF0000, 0x00FF00, 0xFFFF00, 0x0000FF, 0xFF00FF, 0x00FFFF, 0xFFFFFF,
  ];

  /// <summary>One pixel at a depth below 32 bits: a mask for alpha, the colour reduced.</summary>
  private static int ReduceDepth(int pixel, ColorDepth depth) {
    if ((uint)pixel >> 24 < 0x80)
      return 0;

    var r = (pixel >> 16) & 0xFF;
    var g = (pixel >> 8) & 0xFF;
    var b = pixel & 0xFF;
    switch (depth) {
      case ColorDepth.Depth16Bit:
        r = Five(r);
        g = Five(g);
        b = Five(b);
        break;

      case ColorDepth.Depth8Bit:
        r = Six(r);
        g = Six(g);
        b = Six(b);
        break;

      case ColorDepth.Depth4Bit:
        var best = 0;
        var bestDistance = int.MaxValue;
        foreach (var colour in _SixteenColours) {
          var dr = ((colour >> 16) & 0xFF) - r;
          var dg = ((colour >> 8) & 0xFF) - g;
          var db = (colour & 0xFF) - b;
          var distance = (dr * dr) + (dg * dg) + (db * db);
          if (distance < bestDistance) {
            best = colour;
            bestDistance = distance;
          }
        }

        return unchecked((int)0xFF000000) | best;
    }

    return unchecked((int)0xFF000000) | (r << 16) | (g << 8) | b;

    static int Five(int value) => ((value >> 3) << 3) | (value >> 5);
    static int Six(int value) => (int)Math.Round(value / 51.0, MidpointRounding.AwayFromZero) * 51;
  }

  /// <summary>The number of images stored.</summary>
  public int Count => _pixels.Count;

  /// <summary>
  /// Adds an image from row-major 32-bit ARGB pixels and returns its index.
  /// </summary>
  /// <exception cref="ArgumentException">
  /// The pixel count is not <c>ImageSize.Width * ImageSize.Height</c>.
  /// </exception>
  public int Add(ReadOnlySpan<int> argb) {
    var expected = this.ImageSize.Width * this.ImageSize.Height;
    if (argb.Length != expected)
      throw new ArgumentException($"Expected {expected} pixels ({this.ImageSize.Width}×{this.ImageSize.Height}), got {argb.Length}.", nameof(argb));

    return this.Append(argb.ToArray(), null);
  }

  // Every entry is added here, so the parallel per-entry lists cannot drift apart.
  private int Append(int[] pixels, AnimatedImage? animated) {
    _pixels.Add(pixels);
    _realized.Add(null);
    _keys.Add(null);
    _animated.Add(animated);
    _variants.Add(null);
    _templates.Add(false);
    _rescaled.Add(null);
    return _pixels.Count - 1;
  }

  /// <summary>
  /// Adds a still or animated <see cref="AnimatedImage"/> as an entry and returns its index — the
  /// same collection interface, so any control that draws from an image list (tree, list, tab, tool
  /// strip …) can carry an animated icon. The list registers an animated entry with the shared
  /// <see cref="AnimationClock"/> and raises <see cref="FrameChanged"/> as it advances; each frame is
  /// realized against the drawing backend and scaled into the icon slot exactly like a still entry.
  /// </summary>
  public int Add(AnimatedImage image) {
    ArgumentNullException.ThrowIfNull(image);
    var index = this.Append([], image);
    if (image.IsAnimated)
      AnimationClock.Instance.Register(image, image, static () => true, this.RaiseFrameChanged);

    return index;
  }

  /// <summary>Adds an <see cref="AnimatedImage"/> under a lookup <paramref name="key"/>.</summary>
  public int Add(string key, AnimatedImage image) => this.SetKey(this.Add(image), key);

  /// <summary>Adds an image under a lookup <paramref name="key"/> and returns its index — the keyed
  /// counterpart of <see cref="Add(ReadOnlySpan{int})"/>, so controls can reference it by
  /// <c>ImageKey</c> as well as index.</summary>
  public int Add(string key, ReadOnlySpan<int> argb) => this.SetKey(this.Add(argb), key);

  /// <summary>Adds a decoded PNG under a lookup <paramref name="key"/>; see <see cref="AddPng(ReadOnlySpan{byte})"/>.</summary>
  public int AddPng(string key, ReadOnlySpan<byte> png) => this.SetKey(this.AddPng(png), key);

  /// <summary>Adds a decoded ICO under a lookup <paramref name="key"/>; see <see cref="AddIco(ReadOnlySpan{byte})"/>.</summary>
  public int AddIco(string key, ReadOnlySpan<byte> ico) => this.SetKey(this.AddIco(ico), key);

  /// <summary>
  /// Names entry <paramref name="index"/>, so controls find it by <c>ImageKey</c>; a later name replaces an
  /// earlier one. The counterpart of Windows Forms' <c>Images.SetKeyName</c>.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">No entry has that index.</exception>
  public void SetKeyName(int index, string? name) {
    ArgumentOutOfRangeException.ThrowIfNegative(index);
    ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, _pixels.Count);
    _keys[index] = name;
  }

  /// <summary>
  /// Appends a copy of every entry of <paramref name="images"/>, in order, with its key, template flag and
  /// per-DPI variants; pixels of another <see cref="ImageSize"/> are resampled to this one. Animated entries
  /// share their <see cref="AnimatedImage"/>. Adding a list to itself copies the entries it had.
  /// </summary>
  /// <exception cref="ArgumentNullException"><paramref name="images"/> is <see langword="null"/>.</exception>
  public void AddRange(ImageList images) {
    ArgumentNullException.ThrowIfNull(images);
    var count = images.Count;
    for (var i = 0; i < count; ++i) {
      var index = images._animated[i] is { } animated
          ? this.Add(animated)
          : this.AddScaled(images.ImageSize.Width, images.ImageSize.Height, images._pixels[i]);
      _keys[index] = images._keys[i];
      _templates[index] = images._templates[i];
      if (images._variants[i] is { } variants)
        foreach (var variant in variants)
          this.AddVariant(index, variant.Pixels.ToArray(), variant.Width, variant.Height, variant.Scale);
    }

    this.DropTints();
  }

  /// <summary>Records the lookup key for an entry and returns its index.</summary>
  private int SetKey(int index, string? key) {
    _keys[index] = key;
    return index;
  }

  /// <summary>
  /// The index of the image stored under <paramref name="key"/>, or <c>-1</c> when the key is empty
  /// or unknown. Keys are matched case-insensitively, exactly like the Windows Forms namesake.
  /// </summary>
  public int IndexOfKey(string? key) {
    if (string.IsNullOrEmpty(key))
      return -1;

    for (var i = 0; i < _keys.Count; ++i)
      if (string.Equals(_keys[i], key, StringComparison.OrdinalIgnoreCase))
        return i;

    return -1;
  }

  /// <summary>Whether an image is stored under <paramref name="key"/>.</summary>
  public bool ContainsKey(string? key) => this.IndexOfKey(key) >= 0;

  /// <summary>
  /// Resolves a control's image reference to a concrete index: an explicit <paramref name="imageIndex"/>
  /// (&gt;= 0) wins; otherwise <paramref name="imageKey"/> is looked up in <paramref name="images"/>.
  /// Returns <c>-1</c> when neither resolves — the shared rule behind every control's <c>ImageKey</c>.
  /// </summary>
  internal static int ResolveIndex(ImageList? images, int imageIndex, string? imageKey)
      => imageIndex >= 0 ? imageIndex : images?.IndexOfKey(imageKey) ?? -1;

  /// <summary>
  /// Adds an image from encoded PNG bytes (any colour type and bit depth, interlaced or not, with
  /// <c>tRNS</c> transparency; see <see cref="ImageDecoder"/>) and returns its index. A decoded size other than
  /// <see cref="ImageSize"/> is resampled to fit with nearest-neighbor scaling — crisp for the
  /// icon-sized art this list holds, no filtering.
  /// </summary>
  /// <exception cref="FormatException">The bytes are not a valid PNG.</exception>
  public int AddPng(ReadOnlySpan<byte> png) {
    var (width, height, argb) = ImageDecoder.DecodePng(png);
    return this.AddScaled(width, height, argb);
  }

  /// <summary>
  /// Adds an image from encoded ICO bytes, letting the decoder pick the entry closest to
  /// <see cref="ImageSize"/>, and returns its index. A decoded size other than
  /// <see cref="ImageSize"/> is resampled to fit with nearest-neighbor scaling.
  /// </summary>
  /// <exception cref="FormatException">The bytes are not an ICO in the supported subset.</exception>
  public int AddIco(ReadOnlySpan<byte> ico) {
    var (width, height, argb) = ImageDecoder.DecodeIco(ico, this.ImageSize.Width);
    return this.AddScaled(width, height, argb);
  }

  /// <summary>Adds decoded pixels, nearest-neighbor-resampling them to <see cref="ImageSize"/> when needed.</summary>
  private int AddScaled(int width, int height, int[] argb) {
    var targetWidth = this.ImageSize.Width;
    var targetHeight = this.ImageSize.Height;
    return width == targetWidth && height == targetHeight
        ? this.Add(argb)
        : this.Add(Resample(argb, width, height, targetWidth, targetHeight));
  }

  /// <summary>Nearest-neighbor resampling — crisp for icon art, no filtering.</summary>
  private static int[] Resample(int[] argb, int width, int height, int targetWidth, int targetHeight) {
    var scaled = new int[targetWidth * targetHeight];
    for (var y = 0; y < targetHeight; ++y) {
      var sourceRow = (int)((long)y * height / targetHeight) * width;
      var targetRow = y * targetWidth;
      for (var x = 0; x < targetWidth; ++x)
        scaled[targetRow + x] = argb[sourceRow + (int)((long)x * width / targetWidth)];
    }

    return scaled;
  }

  // ---- Per-DPI variants ------------------------------------------------------------------------------

  /// <summary>
  /// Adds one resolution of the image stored under <paramref name="key"/>: <paramref name="scale"/> 1 is
  /// the <see cref="ImageSize"/> original, 1.25, 1.5 and 2 are the crisp variants for those display
  /// scales, so a 16-pixel list takes 20-, 24- and 32-pixel art. The first call for a key creates the
  /// entry (from a larger variant, downsampled, until the 1x original arrives); later calls add
  /// variants to it. Drawing picks the variant closest to the size it draws at and scales only when
  /// none matches. Returns the entry's index.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="scale"/> is not positive.</exception>
  /// <exception cref="FormatException">The bytes are not a valid PNG.</exception>
  public int AddPng(string key, ReadOnlySpan<byte> png, double scale) {
    ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(scale, 0);
    var (width, height, argb) = ImageDecoder.DecodePng(png);
    var index = this.IndexOfKey(key);
    if (index < 0)
      index = this.SetKey(this.AddScaled(width, height, argb), key);
    else if (scale == 1) {
      // The real original replaces whatever was downsampled from a variant.
      _pixels[index] = width == this.ImageSize.Width && height == this.ImageSize.Height
          ? argb
          : Resample(argb, width, height, this.ImageSize.Width, this.ImageSize.Height);
      _realized[index]?.Dispose();
      _realized[index] = null;
      this.DropRescaled(index);
      this.DropTints();
    }

    if (scale != 1)
      this.AddVariant(index, argb, width, height, scale);

    return index;
  }

  /// <summary>
  /// Adds a variant of entry <paramref name="index"/> at <paramref name="scale"/> × <see cref="ImageSize"/>
  /// from row-major 32-bit ARGB pixels of <paramref name="width"/> × <paramref name="height"/>; pixels of
  /// another size are resampled to the scaled size. A variant at a scale already present replaces it.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">The index is out of range, or a size or the scale is
  /// not positive.</exception>
  /// <exception cref="ArgumentException">The pixel count is not <c>width * height</c>.</exception>
  public void AddVariant(int index, ReadOnlySpan<int> argb, int width, int height, double scale) {
    ArgumentOutOfRangeException.ThrowIfNegative(index);
    ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, _pixels.Count);
    ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(width, 0);
    ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(height, 0);
    ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(scale, 0);
    if (argb.Length != width * height)
      throw new ArgumentException($"Expected {width * height} pixels ({width}×{height}), got {argb.Length}.", nameof(argb));

    this.AddVariant(index, argb.ToArray(), width, height, scale);
  }

  private void AddVariant(int index, int[] argb, int width, int height, double scale) {
    var targetWidth = Math.Max(1, (int)Math.Round(this.ImageSize.Width * scale));
    var targetHeight = Math.Max(1, (int)Math.Round(this.ImageSize.Height * scale));
    var pixels = width == targetWidth && height == targetHeight ? argb : Resample(argb, width, height, targetWidth, targetHeight);
    var variant = new Variant(scale, targetWidth, targetHeight, pixels);

    var existing = _variants[index];
    if (existing is not null)
      for (var i = 0; i < existing.Length; ++i)
        if (existing[i].Scale == scale) {
          existing[i].Realized?.Dispose();
          existing[i] = variant;
          this.DropRescaled(index);
          this.DropTints();
          return;
        }

    _variants[index] = existing is null ? [variant] : [.. existing, variant];
    this.DropRescaled(index);
    this.DropTints();
  }

  /// <summary>The scales stored for entry <paramref name="index"/>, the 1x original first.</summary>
  public double[] GetScales(int index) {
    var variants = _variants[index];
    var scales = new double[1 + (variants?.Length ?? 0)];
    scales[0] = 1;
    for (var i = 1; i < scales.Length; ++i)
      scales[i] = variants![i - 1].Scale;

    return scales;
  }

  /// <summary>Whether any entry carries per-DPI variants — then controls that draw at
  /// <see cref="ImageSize"/> draw at <see cref="ImageSize"/> × the display scale instead, from the
  /// matching variant.</summary>
  public bool HasVariants {
    get {
      foreach (var variants in _variants)
        if (variants is not null)
          return true;

      return false;
    }
  }

  /// <summary>The size a control draws an entry at on a display of <paramref name="scale"/>: the scaled
  /// size when the list carries variants, else <see cref="ImageSize"/> as before.</summary>
  internal Size SizeAt(double scale)
      => this.HasVariants && scale != 1
          ? new Size((int)Math.Round(this.ImageSize.Width * scale), (int)Math.Round(this.ImageSize.Height * scale))
          : this.ImageSize;

  // ---- Template images and tint ------------------------------------------------------------------------

  /// <summary>
  /// Marks entry <paramref name="index"/> as a template image: only its alpha channel counts, and it is
  /// painted in a colour that follows the state it is drawn in — <see cref="Tint"/> (by default the
  /// theme's text colour) at rest, the theme's selection text colour when selected and its disabled
  /// text colour when disabled. Monochrome icon sets stay legible on light and dark themes this way.
  /// </summary>
  public void SetTemplate(int index, bool isTemplate = true) {
    if (_templates[index] == isTemplate)
      return;

    _templates[index] = isTemplate;
    this.DropTints();
  }

  /// <summary>Whether entry <paramref name="index"/> is a template image.</summary>
  public bool IsTemplate(int index) => index >= 0 && index < _templates.Count && _templates[index];

  /// <summary>The colour template images are painted in at rest, or <see langword="null"/> (the default)
  /// for the theme's text colour. Selected and disabled states keep the theme's colours.</summary>
  public Color? Tint {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.RaiseFrameChanged();
    }
  }

  /// <summary>How many tinted images are kept in <see cref="RenderingMode.Lite"/>, at most.</summary>
  internal const int LiteTintCacheCapacity = 8;

  private bool _tintLite;

  /// <summary>How many tinted images are kept, 64 by default (at most 8 in <see cref="RenderingMode.Lite"/>);
  /// the oldest is dropped first. Lower it on memory-starved targets; 0 still works but re-tints every paint.</summary>
  public int TintCacheCapacity {
    get => field;
    set {
      ArgumentOutOfRangeException.ThrowIfNegative(value);
      if (field == value)
        return;

      field = value;
      this.DropTints();
      _tintIndex = null;
      _tintColor = null;
      _tintSize = null;
      _tintImage = null;
    }
  } = 64;

  /// <summary>The number of tinted images currently cached.</summary>
  internal int TintCacheCount {
    get {
      var count = 0;
      if (_tintImage is { } images)
        foreach (var image in images)
          if (image is not null)
            ++count;

      return count;
    }
  }

  private void DropTints() {
    if (_tintImage is not { } images)
      return;

    for (var i = 0; i < images.Length; ++i) {
      images[i]?.Dispose();
      images[i] = null;
    }
  }

  /// <summary>Draws image <paramref name="index"/> at <paramref name="pt"/> in <see cref="ImageSize"/>, as WinForms.</summary>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> is not an image's.</exception>
  /// <exception cref="InvalidOperationException">No platform backend is running or registered to make the image.</exception>
  public void Draw(IGraphics g, Point pt, int index) => this.Draw(g, pt.X, pt.Y, index);

  /// <summary>Draws image <paramref name="index"/> at (<paramref name="x"/>, <paramref name="y"/>) in <see cref="ImageSize"/>, as WinForms.</summary>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> is not an image's.</exception>
  /// <exception cref="InvalidOperationException">No platform backend is running or registered to make the image.</exception>
  public void Draw(IGraphics g, int x, int y, int index) => this.Draw(g, x, y, this.ImageSize.Width, this.ImageSize.Height, index);

  /// <summary>
  /// Draws image <paramref name="index"/> into the rectangle at (<paramref name="x"/>, <paramref name="y"/>) of
  /// <paramref name="width"/> by <paramref name="height"/>, as WinForms: the variant that suits the size best,
  /// a template image in the theme's text colour.
  /// </summary>
  /// <exception cref="ArgumentNullException"><paramref name="g"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> is not an image's.</exception>
  /// <exception cref="InvalidOperationException">No platform backend is running or registered to make the image.</exception>
  public void Draw(IGraphics g, int x, int y, int width, int height, int index) {
    ArgumentNullException.ThrowIfNull(g);
    ArgumentOutOfRangeException.ThrowIfNegative(index);
    ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, this.Count);
    var backend = Application.Current ?? _backend ?? BackendRegistry.TryResolve()
        ?? throw new InvalidOperationException("Drawing an image needs a platform backend; none is running or registered.");
    this.Draw(g, backend, Application.ThemeFor(backend), index, new Rectangle(x, y, width, height));
  }

  /// <summary>
  /// Draws entry <paramref name="index"/> into <paramref name="bounds"/>: the variant whose size is
  /// closest to the bounds (unscaled when one matches), tinted for <paramref name="state"/> when it is a
  /// template image. The path every image-bearing control paints through.
  /// </summary>
  internal void Draw(IGraphics g, IPlatformBackend backend, ITheme theme, int index, Rectangle bounds, ImageDrawState state = ImageDrawState.Normal)
      => IconPlacement.Draw(g, this.GetImage(index, backend, IconPlacement.DeviceSize(g, bounds.Size), theme, state), bounds, this.Scaling);

  /// <summary>The image <see cref="Draw(IGraphics, IPlatformBackend, ITheme, int, Rectangle, ImageDrawState)"/> would paint.</summary>
  internal IImage GetImage(int index, IPlatformBackend backend, Size target, ITheme theme, ImageDrawState state) {
    var image = this.GetImage(index, backend, target);
    if (!_templates[index] || _animated[index] is not null)
      return image;

    var color = state switch {
      ImageDrawState.Selected => theme.SelectionText,
      ImageDrawState.Disabled => theme.DisabledText,
      _ => this.Tint ?? theme.ControlText,
    };
    return this.Tinted(index, backend, image.Width, image.Height, color, theme);
  }

  private IImage Tinted(int index, IPlatformBackend backend, int width, int height, Color color, ITheme theme) {
    if (!ReferenceEquals(_tintTheme, theme) || _tintThemeVersion != Application.ThemeVersion) {
      this.DropTints();
      _tintTheme = theme;
      _tintThemeVersion = Application.ThemeVersion;
    }

    // Lite mode keeps a smaller cache; switching modes starts it afresh.
    var lite = Application.IsLite;
    if (lite != _tintLite) {
      this.DropTints();
      _tintLite = lite;
    }

    var argb = color.ToArgb();
    var capacity = lite ? Math.Min(this.TintCacheCapacity, LiteTintCacheCapacity) : this.TintCacheCapacity;
    if (capacity > 0) {
      _tintIndex ??= new int[this.TintCacheCapacity];
      _tintColor ??= new int[this.TintCacheCapacity];
      _tintSize ??= new int[this.TintCacheCapacity];
      _tintImage ??= new IImage?[this.TintCacheCapacity];
      if (_tintNext >= capacity)
        _tintNext = 0;

      for (var i = 0; i < capacity; ++i)
        if (_tintImage[i] is { } cached && _tintIndex[i] == index && _tintColor[i] == argb && _tintSize[i] == width)
          return cached;
    }

    var source = this.PixelsFor(index, width, height);
    if (this.Reduces)
      source = this.Reduce(source);

    var tinted = new int[source.Length];
    var rgb = argb & 0x00FFFFFF;
    var alpha = color.A;
    for (var i = 0; i < source.Length; ++i) {
      var a = (int)((uint)source[i] >> 24) * alpha / 0xFF;
      tinted[i] = (a << 24) | rgb;
    }

    var image = backend.CreateImage(width, height, tinted);
    if (capacity == 0)
      return image;

    _tintImage![_tintNext]?.Dispose();
    _tintIndex![_tintNext] = index;
    _tintColor![_tintNext] = argb;
    _tintSize![_tintNext] = width;
    _tintImage[_tintNext] = image;
    _tintNext = (_tintNext + 1) % capacity;
    return image;
  }

  // The stored pixels of the variant or rescaled copy that is width × height (the original when none is).
  private int[] PixelsFor(int index, int width, int height) {
    if (_variants[index] is { } variants)
      foreach (var variant in variants)
        if (variant.Width == width && variant.Height == height)
          return variant.Pixels;

    if (_rescaled[index] is { } rescaled)
      foreach (var copy in rescaled)
        if (copy.Width == width && copy.Height == height)
          return copy.Pixels;

    return _pixels[index];
  }

  /// <summary>
  /// Adds a copy of the image at <paramref name="baseIndex"/> with a badge composed onto it —
  /// small status overlays like "modified" or "locked" — and returns the new entry's index. The
  /// badge pixels (row-major 32-bit ARGB, <paramref name="badgeWidth"/>×<paramref name="badgeHeight"/>)
  /// are blended over the base with a straight alpha-over: opaque badge pixels overwrite, fully
  /// transparent ones preserve the base. <paramref name="corner"/> anchors the badge within the
  /// image, bottom-right by default. The base entry stays untouched.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">
  /// <paramref name="baseIndex"/> is out of range, or the badge is empty or larger than
  /// <see cref="ImageSize"/>.
  /// </exception>
  /// <exception cref="ArgumentException">
  /// The pixel count is not <c>badgeWidth * badgeHeight</c>.
  /// </exception>
  public int AddBadged(int baseIndex, ReadOnlySpan<int> badgeArgb, int badgeWidth, int badgeHeight, ContentAlignment corner = ContentAlignment.BottomRight) {
    ArgumentOutOfRangeException.ThrowIfNegative(baseIndex);
    ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(baseIndex, _pixels.Count);
    var width = this.ImageSize.Width;
    var height = this.ImageSize.Height;
    ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(badgeWidth, 0);
    ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(badgeHeight, 0);
    ArgumentOutOfRangeException.ThrowIfGreaterThan(badgeWidth, width);
    ArgumentOutOfRangeException.ThrowIfGreaterThan(badgeHeight, height);
    if (badgeArgb.Length != badgeWidth * badgeHeight)
      throw new ArgumentException($"Expected {badgeWidth * badgeHeight} pixels ({badgeWidth}×{badgeHeight}), got {badgeArgb.Length}.", nameof(badgeArgb));

    var left = corner switch {
      ContentAlignment.TopCenter or ContentAlignment.MiddleCenter or ContentAlignment.BottomCenter => (width - badgeWidth) / 2,
      ContentAlignment.TopRight or ContentAlignment.MiddleRight or ContentAlignment.BottomRight => width - badgeWidth,
      _ => 0,
    };
    var top = corner switch {
      ContentAlignment.MiddleLeft or ContentAlignment.MiddleCenter or ContentAlignment.MiddleRight => (height - badgeHeight) / 2,
      ContentAlignment.BottomLeft or ContentAlignment.BottomCenter or ContentAlignment.BottomRight => height - badgeHeight,
      _ => 0,
    };

    var pixels = (int[])_pixels[baseIndex].Clone();
    for (var y = 0; y < badgeHeight; ++y)
      for (var x = 0; x < badgeWidth; ++x) {
        var target = ((top + y) * width) + left + x;
        pixels[target] = BlendOver(badgeArgb[(y * badgeWidth) + x], pixels[target]);
      }

    return this.Append(pixels, null);
  }

  /// <summary>Composes one straight-alpha ARGB source pixel over a destination pixel (Porter-Duff
  /// "over" in integer math). The fast paths keep opaque and transparent badges exact.</summary>
  private static int BlendOver(int source, int destination) {
    var sourceAlpha = (int)((uint)source >> 24);
    if (sourceAlpha == 0xFF)
      return source;

    if (sourceAlpha == 0)
      return destination;

    var inverse = 0xFF - sourceAlpha;
    var destinationAlpha = (int)((uint)destination >> 24);
    var alpha = sourceAlpha + (destinationAlpha * inverse / 0xFF);
    if (alpha == 0)
      return 0;

    var red = BlendChannel((source >> 16) & 0xFF, (destination >> 16) & 0xFF, sourceAlpha, destinationAlpha, inverse, alpha);
    var green = BlendChannel((source >> 8) & 0xFF, (destination >> 8) & 0xFF, sourceAlpha, destinationAlpha, inverse, alpha);
    var blue = BlendChannel(source & 0xFF, destination & 0xFF, sourceAlpha, destinationAlpha, inverse, alpha);
    return (alpha << 24) | (red << 16) | (green << 8) | blue;
  }

  /// <summary>One channel of the alpha-over blend, un-premultiplied by the result alpha.</summary>
  private static int BlendChannel(int source, int destination, int sourceAlpha, int destinationAlpha, int inverse, int alpha)
      => ((source * sourceAlpha) + (destination * destinationAlpha * inverse / 0xFF)) / alpha;

  /// <summary>The raw stored pixels of one entry — the seam badge composition is tested through.</summary>
  internal int[] GetPixels(int index) => _pixels[index];

  /// <summary>Removes all images and disposes any realized native bitmaps.</summary>
  public void Clear() {
    foreach (var animated in _animated)
      if (animated is not null)
        AnimationClock.Instance.Unregister(animated);

    this.DisposeRealized();
    _pixels.Clear();
    _realized.Clear();
    _keys.Clear();
    _animated.Clear();
    _variants.Clear();
    _templates.Clear();
    _rescaled.Clear();
  }

  /// <summary>
  /// The native bitmap for <paramref name="index"/>, created against <paramref name="backend"/> on
  /// first use and cached. A backend change (only possible in tests) drops the previous cache.
  /// </summary>
  internal IImage GetImage(int index, IPlatformBackend backend) {
    if (!ReferenceEquals(_backend, backend)) {
      this.DisposeRealized();
      _backend = backend;
    }

    // An animated entry realizes its current frame against the backend (the frame caches inside the
    // AnimatedImage); a still entry realizes and caches its single bitmap here.
    if (_animated[index] is { } animated)
      return animated.FrameImage(backend, animated.CurrentFrameIndex(Environment.TickCount64));

    return _realized[index] ??= this.Realize(backend, this.ImageSize.Width, this.ImageSize.Height, _pixels[index]);
  }

  /// <summary>
  /// The native bitmap of the variant of <paramref name="index"/> closest in size to
  /// <paramref name="target"/>: an exact match is drawn unscaled; otherwise the nearest one, preferring
  /// the larger on a tie, since scaling down loses less than scaling up. Under
  /// <see cref="ImageScaling.Crisp"/> a target no variant matches gets a copy rescaled to exactly that
  /// size (see <see cref="Rescale"/>), made once and cached, so the backend never resamples an icon.
  /// </summary>
  internal IImage GetImage(int index, IPlatformBackend backend, Size target) {
    var original = this.GetImage(index, backend);
    if (_animated[index] is not null)
      return original;

    var variants = _variants[index];
    var best = -1;
    var bestWidth = this.ImageSize.Width;
    var bestDistance = Math.Abs(this.ImageSize.Width - target.Width);
    if (variants is not null)
      for (var i = 0; i < variants.Length; ++i) {
        var distance = Math.Abs(variants[i].Width - target.Width);
        if (distance < bestDistance || (distance == bestDistance && variants[i].Width > bestWidth)) {
          best = i;
          bestWidth = variants[i].Width;
          bestDistance = distance;
        }
      }

    var (width, height, pixels) = best < 0
        ? (this.ImageSize.Width, this.ImageSize.Height, _pixels[index])
        : (variants![best].Width, variants[best].Height, variants[best].Pixels);
    if (this.Scaling == ImageScaling.Crisp && target.Width > 0 && target.Height > 0 && (width != target.Width || height != target.Height))
      return this.Rescaled(index, backend, pixels, width, height, target);

    if (best < 0)
      return original;

    var variant = variants![best];
    return variant.Realized ??= this.Realize(backend, variant.Width, variant.Height, variant.Pixels);
  }

  /// <summary>
  /// How an entry is resampled when it is drawn at a size none of its variants has. The default,
  /// <see cref="ImageScaling.Crisp"/>, suits icon art: the list makes a copy at exactly the drawn
  /// size in device pixels — enlarged with the xBRZ pixel-art scaler, reduced with an area filter —
  /// and the platform draws that copy pixel for pixel. <see cref="ImageScaling.Smooth"/> leaves the
  /// scaling to the platform's smooth filter, which suits a list of photograph thumbnails.
  /// </summary>
  public ImageScaling Scaling {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      for (var i = 0; i < _rescaled.Count; ++i)
        this.DropRescaled(i);

      this.DropTints();
      this.RaiseFrameChanged();
    }
  } = ImageScaling.Crisp;

  /// <summary>The cached copy of entry <paramref name="index"/> rescaled to <paramref name="target"/>, made on first use.</summary>
  private IImage Rescaled(int index, IPlatformBackend backend, int[] pixels, int width, int height, Size target) {
    var copies = _rescaled[index];
    if (copies is not null)
      foreach (var copy in copies)
        if (copy.Width == target.Width && copy.Height == target.Height)
          return copy.Realized ??= this.Realize(backend, copy.Width, copy.Height, copy.Pixels);

    var made = new Variant(0, target.Width, target.Height, Rescale(pixels, width, height, target.Width, target.Height));
    if (copies is null)
      _rescaled[index] = [made];
    else if (copies.Length < RescaledPerEntry)
      _rescaled[index] = [.. copies, made];
    else {
      copies[0].Realized?.Dispose();
      _rescaled[index] = [.. copies.AsSpan(1), made];
    }

    return made.Realized = this.Realize(backend, made.Width, made.Height, made.Pixels);
  }

  /// <summary>Drops the rescaled copies of entry <paramref name="index"/>, after its pixels changed.</summary>
  private void DropRescaled(int index) {
    if (_rescaled[index] is not { } copies)
      return;

    foreach (var copy in copies)
      copy.Realized?.Dispose();

    _rescaled[index] = null;
  }

  /// <summary>The number of rescaled copies entry <paramref name="index"/> currently keeps.</summary>
  internal int RescaledCount(int index) => _rescaled[index]?.Length ?? 0;

  /// <summary>
  /// Straight-alpha ARGB pixels resampled to <paramref name="targetWidth"/> × <paramref name="targetHeight"/>
  /// for <see cref="ImageScaling.Crisp"/>. An enlargement goes through xBRZ at the smallest whole
  /// factor (2× to 6×, repeated beyond that) that reaches the target, so hard edges stay hard and
  /// diagonals are smoothed rather than stepped; whatever that overshoots, and any reduction, is then
  /// area-averaged down to the exact size in premultiplied alpha. Nothing on this path interpolates
  /// bilinearly.
  /// </summary>
  internal static int[] Rescale(int[] argb, int width, int height, int targetWidth, int targetHeight) {
    while (width < targetWidth || height < targetHeight) {
      var needed = Math.Max((targetWidth + width - 1) / width, (targetHeight + height - 1) / height);
      var factor = Math.Clamp(needed, Xbrz.MinScale, Xbrz.MaxScale);
      argb = Xbrz.ScaleIcon(argb, width, height, factor);
      width *= factor;
      height *= factor;
    }

    return width == targetWidth && height == targetHeight ? argb : AreaDownscale(argb, width, height, targetWidth, targetHeight);
  }

  /// <summary>
  /// Box-filters straight-alpha ARGB pixels down to the target size: every target pixel is the
  /// coverage-weighted mean of the source pixels under it, taken in premultiplied alpha so a
  /// transparent neighbour does not darken an edge.
  /// </summary>
  internal static int[] AreaDownscale(int[] argb, int width, int height, int targetWidth, int targetHeight) {
    var result = new int[targetWidth * targetHeight];
    var scaleX = (double)width / targetWidth;
    var scaleY = (double)height / targetHeight;
    for (var ty = 0; ty < targetHeight; ++ty) {
      var top = ty * scaleY;
      var bottom = top + scaleY;
      for (var tx = 0; tx < targetWidth; ++tx) {
        var left = tx * scaleX;
        var right = left + scaleX;
        double a = 0, r = 0, g = 0, b = 0;
        for (var sy = (int)top; sy < Math.Min(height, (int)Math.Ceiling(bottom)); ++sy) {
          var wy = Math.Min(bottom, sy + 1) - Math.Max(top, sy);
          for (var sx = (int)left; sx < Math.Min(width, (int)Math.Ceiling(right)); ++sx) {
            var weight = wy * (Math.Min(right, sx + 1) - Math.Max(left, sx));
            var pixel = (uint)argb[(sy * width) + sx];
            var alpha = (pixel >> 24) * weight;
            a += alpha;
            r += ((pixel >> 16) & 0xFF) * alpha;
            g += ((pixel >> 8) & 0xFF) * alpha;
            b += (pixel & 0xFF) * alpha;
          }
        }

        var area = scaleX * scaleY;
        var outAlpha = (int)Math.Round(a / area);
        result[(ty * targetWidth) + tx] = outAlpha <= 0
            ? 0
            : (Math.Min(255, outAlpha) << 24)
              | (Math.Min(255, (int)Math.Round(r / a)) << 16)
              | (Math.Min(255, (int)Math.Round(g / a)) << 8)
              | Math.Min(255, (int)Math.Round(b / a));
      }
    }

    return result;
  }

  /// <summary>Disposes all realized native bitmaps; the pixel data stays usable.</summary>
  /// <param name="disposing">Always <see langword="true"/>; see <see cref="Component.Dispose(bool)"/>.</param>
  protected override void Dispose(bool disposing) {
    foreach (var animated in _animated)
      if (animated is not null)
        AnimationClock.Instance.Unregister(animated);

    this.DisposeRealized();
    _backend = null;
  }

  private void DisposeRealized() {
    for (var i = 0; i < _realized.Count; ++i) {
      _realized[i]?.Dispose();
      _realized[i] = null;
      if (_variants[i] is { } variants)
        foreach (var variant in variants) {
          variant.Realized?.Dispose();
          variant.Realized = null;
        }

      if (_rescaled[i] is { } rescaled)
        foreach (var copy in rescaled) {
          copy.Realized?.Dispose();
          copy.Realized = null;
        }
    }

    this.DropTints();
  }
}

/// <summary>The colour depth an <see cref="ImageList"/> realizes its entries in, as in WinForms.</summary>
public enum ColorDepth {
  /// <summary>The 16 standard colours, alpha as a mask.</summary>
  Depth4Bit = 4,

  /// <summary>The six-level colour cube, alpha as a mask.</summary>
  Depth8Bit = 8,

  /// <summary>Five bits per channel, alpha as a mask.</summary>
  Depth16Bit = 16,

  /// <summary>Full colour, alpha as a mask.</summary>
  Depth24Bit = 24,

  /// <summary>Full colour with the alpha channel: the pixels as added.</summary>
  Depth32Bit = 32,
}

/// <summary>The state an <see cref="ImageList"/> entry is drawn in, which picks a template image's colour.</summary>
public enum ImageDrawState {
  /// <summary>At rest: <see cref="ImageList.Tint"/>, else the theme's text colour.</summary>
  Normal,

  /// <summary>Selected or highlighted: the theme's selection text colour.</summary>
  Selected,

  /// <summary>Disabled: the theme's disabled text colour.</summary>
  Disabled,
}
