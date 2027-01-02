using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>GDI+'s <c>System.Drawing.Imaging.ColorAdjustType</c>: which kind of drawing a colour adjustment applies to.</summary>
public enum ColorAdjustType {
  /// <summary>Every kind that has no adjustment of its own.</summary>
  Default = 0,
  /// <summary>Images.</summary>
  Bitmap = 1,
  /// <summary>Brushes.</summary>
  Brush = 2,
  /// <summary>Pens.</summary>
  Pen = 3,
  /// <summary>Text.</summary>
  Text = 4,
  /// <summary>The number of kinds; not a kind itself.</summary>
  Count = 5,
  /// <summary>Reserved; not a kind itself.</summary>
  Any = 6,
}

/// <summary>GDI+'s <c>System.Drawing.Imaging.ColorMatrixFlag</c>: which pixels a colour matrix changes.</summary>
public enum ColorMatrixFlag {
  /// <summary>Every pixel.</summary>
  Default = 0,
  /// <summary>Every pixel but the greys (red, green and blue equal).</summary>
  SkipGrays = 1,
  /// <summary>The greys through the grey matrix, the others through the colour matrix.</summary>
  AltGrays = 2,
}

/// <summary>GDI+'s <c>System.Drawing.Imaging.ColorMapType</c>: what a colour remap table applies to.</summary>
public enum ColorMapType {
  /// <summary>Every kind of drawing.</summary>
  Default = 0,
  /// <summary>Brushes.</summary>
  Brush = 1,
}

/// <summary>GDI+'s <c>System.Drawing.Imaging.ColorChannelFlag</c>: a CMYK output channel.</summary>
public enum ColorChannelFlag {
  /// <summary>Cyan.</summary>
  ColorChannelC = 0,
  /// <summary>Magenta.</summary>
  ColorChannelM = 1,
  /// <summary>Yellow.</summary>
  ColorChannelY = 2,
  /// <summary>Black.</summary>
  ColorChannelK = 3,
  /// <summary>The last selected channel.</summary>
  ColorChannelLast = 4,
}

/// <summary>GDI+'s <c>System.Drawing.Imaging.ColorMap</c>: one colour of an image and the colour drawn instead.</summary>
public sealed class ColorMap {
  /// <summary>A map from and to <see cref="Color.Empty"/>; set both colours.</summary>
  public ColorMap() { }

  /// <summary>A map from <paramref name="oldColor"/> to <paramref name="newColor"/>.</summary>
  public ColorMap(Color oldColor, Color newColor) => (this.OldColor, this.NewColor) = (oldColor, newColor);

  /// <summary>The colour to replace; a pixel matches when its ARGB value is exactly this one's.</summary>
  public Color OldColor { get; set; }

  /// <summary>The colour drawn instead.</summary>
  public Color NewColor { get; set; }
}

/// <summary>
/// GDI+'s <c>System.Drawing.Imaging.ColorMatrix</c>: a 5 × 5 matrix a pixel's red, green, blue, alpha and a constant 1
/// (as a row vector) are multiplied with. It starts as the identity.
/// </summary>
public sealed class ColorMatrix {
  private readonly float[] _m = new float[25];

  /// <summary>The identity.</summary>
  public ColorMatrix() {
    for (var i = 0; i < 5; ++i)
      _m[(i * 5) + i] = 1;
  }

  /// <summary>A copy of the 5 × 5 values of <paramref name="newColorMatrix"/>, row by row.</summary>
  /// <exception cref="ArgumentNullException"><paramref name="newColorMatrix"/> or a row is <see langword="null"/>.</exception>
  /// <exception cref="IndexOutOfRangeException">It has fewer than 5 rows or a row fewer than 5 values.</exception>
  public ColorMatrix(float[][] newColorMatrix) {
    ArgumentNullException.ThrowIfNull(newColorMatrix);
    for (var row = 0; row < 5; ++row) {
      ArgumentNullException.ThrowIfNull(newColorMatrix[row]);
      for (var column = 0; column < 5; ++column)
        _m[(row * 5) + column] = newColorMatrix[row][column];
    }
  }

  /// <summary>The 25 values, row by row.</summary>
  /// <exception cref="ArgumentException"><paramref name="newColorMatrix"/> does not hold 25 values.</exception>
  public ColorMatrix(params ReadOnlySpan<float> newColorMatrix) {
    if (newColorMatrix.Length != 25)
      throw new ArgumentException("A colour matrix has 25 values.", nameof(newColorMatrix));
    newColorMatrix.CopyTo(_m);
  }

  /// <summary>The value in <paramref name="row"/> and <paramref name="column"/>, both 0 to 4.</summary>
  public float this[int row, int column] {
    get => _m[Index(row, column)];
    set => _m[Index(row, column)] = value;
  }

  private static int Index(int row, int column) {
    ArgumentOutOfRangeException.ThrowIfGreaterThan((uint)row, 4u, nameof(row));
    ArgumentOutOfRangeException.ThrowIfGreaterThan((uint)column, 4u, nameof(column));
    return (row * 5) + column;
  }

#pragma warning disable CS1591 // The 25 cells, each the value in the row and column its name gives.
  public float Matrix00 { get => _m[0]; set => _m[0] = value; }
  public float Matrix01 { get => _m[1]; set => _m[1] = value; }
  public float Matrix02 { get => _m[2]; set => _m[2] = value; }
  public float Matrix03 { get => _m[3]; set => _m[3] = value; }
  public float Matrix04 { get => _m[4]; set => _m[4] = value; }
  public float Matrix10 { get => _m[5]; set => _m[5] = value; }
  public float Matrix11 { get => _m[6]; set => _m[6] = value; }
  public float Matrix12 { get => _m[7]; set => _m[7] = value; }
  public float Matrix13 { get => _m[8]; set => _m[8] = value; }
  public float Matrix14 { get => _m[9]; set => _m[9] = value; }
  public float Matrix20 { get => _m[10]; set => _m[10] = value; }
  public float Matrix21 { get => _m[11]; set => _m[11] = value; }
  public float Matrix22 { get => _m[12]; set => _m[12] = value; }
  public float Matrix23 { get => _m[13]; set => _m[13] = value; }
  public float Matrix24 { get => _m[14]; set => _m[14] = value; }
  public float Matrix30 { get => _m[15]; set => _m[15] = value; }
  public float Matrix31 { get => _m[16]; set => _m[16] = value; }
  public float Matrix32 { get => _m[17]; set => _m[17] = value; }
  public float Matrix33 { get => _m[18]; set => _m[18] = value; }
  public float Matrix34 { get => _m[19]; set => _m[19] = value; }
  public float Matrix40 { get => _m[20]; set => _m[20] = value; }
  public float Matrix41 { get => _m[21]; set => _m[21] = value; }
  public float Matrix42 { get => _m[22]; set => _m[22] = value; }
  public float Matrix43 { get => _m[23]; set => _m[23] = value; }
  public float Matrix44 { get => _m[24]; set => _m[24] = value; }
#pragma warning restore CS1591

  /// <summary>
  /// The matrix in 1/256 steps, as GDI+ applies it, and whether its colour columns are the identity's (then it
  /// changes nothing).
  /// </summary>
  internal bool Round(Span<int> values) {
    var identity = true;
    for (var column = 0; column < 4; ++column)
      for (var row = 0; row < 5; ++row) {
        var value = _m[(row * 5) + column];
        if (value != (row == column ? 1f : 0f))
          identity = false;
        values[(row * 5) + column] = (int)MathF.Floor((value * 256f) + 0.5f);
      }

    return identity;
  }
}

/// <summary>
/// GDI+'s <c>System.Drawing.Imaging.ImageAttributes</c>: how <see cref="Graphics.DrawImage(IImage, Rectangle, int, int, int, int, GraphicsUnit, ImageAttributes)"/>
/// recolours an image's pixels before it is drawn: a colour key made transparent, a remap table, a colour matrix
/// (with the grey options), gamma and a threshold, each set for every kind of drawing (<see cref="ColorAdjustType.Default"/>)
/// or for one; an image uses the <see cref="ColorAdjustType.Bitmap"/> settings where there are any, else the default
/// ones, setting by setting. <see cref="SetNoOp()"/> turns them off.
/// </summary>
/// <remarks>
/// <para>The adjustment works on the image's pixels (<see cref="IImage.TryCopyPixels"/>); an image that gives none is
/// drawn as it is. The recoloured copy is kept until the image or a setting changes, so a repaint with the same
/// image and attributes adjusts nothing; an off-screen bitmap is recoloured on every draw, as it may have been
/// drawn on. Dispose the attributes to release the copy.</para>
/// <para>The colour key, remap table, matrices and gamma follow Wine's GDI+ (<c>apply_image_attributes</c>,
/// LGPL-2.1-or-later, see THIRD-PARTY-NOTICE.wine.txt), in its order. The threshold, which Wine leaves out, comes
/// last, per the GDI+ documentation: each colour component above it becomes 255, the others 0.</para>
/// </remarks>
public sealed class ImageAttributes : ICloneable, IDisposable {
  private const int Kinds = (int)ColorAdjustType.Count;

  private enum NoOp : byte { Undefined, Set, Cleared }

  /// <summary>The settings of one kind of drawing.</summary>
  private sealed class Settings {
    public NoOp NoOp;
    public bool KeyEnabled;
    public int KeyLow;
    public int KeyHigh;
    public (int Old, int New)[]? Remap;
    public int[]? Matrix;
    public int[]? GrayMatrix;
    public bool MatrixIdentity;
    public ColorMatrixFlag MatrixFlags;
    public bool GammaEnabled;
    public float Gamma;
    public bool ThresholdEnabled;
    public float Threshold;

    public Settings Clone() {
      var copy = (Settings)this.MemberwiseClone();
      copy.Remap = this.Remap is null ? null : [.. this.Remap];
      copy.Matrix = this.Matrix is null ? null : [.. this.Matrix];
      copy.GrayMatrix = this.GrayMatrix is null ? null : [.. this.GrayMatrix];
      return copy;
    }
  }

  private readonly Settings?[] _settings = new Settings?[Kinds];
  private int _version;
  private IImage? _source;
  private int _sourceVersion = -1;
  private IImage? _adjusted;
  private int[]? _pixels;

  /// <summary>Attributes that adjust nothing.</summary>
  public ImageAttributes() { }

  /// <summary>How pixels beyond the image's edge are drawn: kept, NativeForms draws an image clamped to its edges.</summary>
  public WrapMode WrapMode { get; private set; } = WrapMode.Clamp;

  private Settings For(ColorAdjustType type) {
    if ((uint)type >= Kinds)
      throw new ArgumentException($"{type} is not a kind of drawing.", nameof(type));

    ++_version;
    return _settings[(int)type] ??= new();
  }

  // ---- no-op --------------------------------------------------------------------------------------

  /// <summary>Turns every adjustment off, for every kind of drawing that has no setting of its own.</summary>
  public void SetNoOp() => this.SetNoOp(ColorAdjustType.Default);

  /// <summary>Turns every adjustment of the kind off.</summary>
  public void SetNoOp(ColorAdjustType type) => this.For(type).NoOp = NoOp.Set;

  /// <summary>Turns the adjustments back on.</summary>
  public void ClearNoOp() => this.ClearNoOp(ColorAdjustType.Default);

  /// <summary>Turns the adjustments of the kind back on, even when the default ones are off.</summary>
  public void ClearNoOp(ColorAdjustType type) => this.For(type).NoOp = NoOp.Cleared;

  // ---- colour key ---------------------------------------------------------------------------------

  /// <summary>Makes every pixel whose red, green and blue each lie between the two colours' transparent.</summary>
  public void SetColorKey(Color colorLow, Color colorHigh) => this.SetColorKey(colorLow, colorHigh, ColorAdjustType.Default);

  /// <summary>Makes every pixel whose red, green and blue each lie between the two colours' transparent, for the kind.</summary>
  public void SetColorKey(Color colorLow, Color colorHigh, ColorAdjustType type) {
    var settings = this.For(type);
    (settings.KeyEnabled, settings.KeyLow, settings.KeyHigh) = (true, colorLow.ToArgb(), colorHigh.ToArgb());
  }

  /// <summary>Removes the colour key.</summary>
  public void ClearColorKey() => this.ClearColorKey(ColorAdjustType.Default);

  /// <summary>Removes the colour key of the kind.</summary>
  public void ClearColorKey(ColorAdjustType type) => this.For(type).KeyEnabled = false;

  // ---- remap tables -------------------------------------------------------------------------------

  /// <summary>Draws each pixel of a map's old colour in its new colour; the first matching map wins.</summary>
  /// <exception cref="ArgumentNullException"><paramref name="map"/> is <see langword="null"/>.</exception>
  public void SetRemapTable(ColorMap[] map) => this.SetRemapTable(map, ColorAdjustType.Default);

  /// <summary>Draws each pixel of a map's old colour in its new colour, for the kind.</summary>
  /// <exception cref="ArgumentNullException"><paramref name="map"/> is <see langword="null"/>.</exception>
  public void SetRemapTable(ColorMap[] map, ColorAdjustType type) {
    ArgumentNullException.ThrowIfNull(map);
    this.SetRemapTable(type, (ReadOnlySpan<ColorMap>)map);
  }

  /// <summary>Draws each pixel of a map's old colour in its new colour.</summary>
  public void SetRemapTable(params ReadOnlySpan<ColorMap> map) => this.SetRemapTable(ColorAdjustType.Default, map);

  /// <summary>Draws each pixel of a map's old colour in its new colour, for the kind.</summary>
  public void SetRemapTable(ColorAdjustType type, params ReadOnlySpan<ColorMap> map) {
    var table = new (int, int)[map.Length];
    for (var i = 0; i < map.Length; ++i) {
      ArgumentNullException.ThrowIfNull(map[i], nameof(map));
      table[i] = (map[i].OldColor.ToArgb(), map[i].NewColor.ToArgb());
    }
    this.For(type).Remap = table;
  }

  /// <summary>Draws each pixel of a pair's old colour in its new colour.</summary>
  public void SetRemapTable(params ReadOnlySpan<(Color OldColor, Color NewColor)> map) => this.SetRemapTable(ColorAdjustType.Default, map);

  /// <summary>Draws each pixel of a pair's old colour in its new colour, for the kind.</summary>
  public void SetRemapTable(ColorAdjustType type, params ReadOnlySpan<(Color OldColor, Color NewColor)> map) {
    var table = new (int, int)[map.Length];
    for (var i = 0; i < map.Length; ++i)
      table[i] = (map[i].OldColor.ToArgb(), map[i].NewColor.ToArgb());
    this.For(type).Remap = table;
  }

  /// <summary>Removes the remap table.</summary>
  public void ClearRemapTable() => this.ClearRemapTable(ColorAdjustType.Default);

  /// <summary>Removes the remap table of the kind.</summary>
  public void ClearRemapTable(ColorAdjustType type) => this.For(type).Remap = null;

  /// <summary>The remap table of brushes: kept; GDI+ applies it to metafile records only, and NativeForms draws none.</summary>
  /// <exception cref="ArgumentNullException"><paramref name="map"/> is <see langword="null"/>.</exception>
  public void SetBrushRemapTable(ColorMap[] map) {
    ArgumentNullException.ThrowIfNull(map);
    this.SetRemapTable(ColorAdjustType.Brush, (ReadOnlySpan<ColorMap>)map);
  }

  /// <summary>The remap table of brushes: kept; GDI+ applies it to metafile records only, and NativeForms draws none.</summary>
  public void SetBrushRemapTable(params ReadOnlySpan<ColorMap> map) => this.SetRemapTable(ColorAdjustType.Brush, map);

  /// <summary>The remap table of brushes: kept; GDI+ applies it to metafile records only, and NativeForms draws none.</summary>
  public void SetBrushRemapTable(params ReadOnlySpan<(Color OldColor, Color NewColor)> map) => this.SetRemapTable(ColorAdjustType.Brush, map);

  /// <summary>Removes the remap table of brushes.</summary>
  public void ClearBrushRemapTable() => this.ClearRemapTable(ColorAdjustType.Brush);

  // ---- colour matrices ----------------------------------------------------------------------------

  /// <summary>Multiplies every pixel with a copy of the matrix.</summary>
  public void SetColorMatrix(ColorMatrix newColorMatrix) => this.SetColorMatrices(newColorMatrix, null, ColorMatrixFlag.Default, ColorAdjustType.Default);

  /// <summary>Multiplies the pixels the flags name with a copy of the matrix.</summary>
  public void SetColorMatrix(ColorMatrix newColorMatrix, ColorMatrixFlag flags) => this.SetColorMatrices(newColorMatrix, null, flags, ColorAdjustType.Default);

  /// <summary>Multiplies the pixels the flags name with a copy of the matrix, for the kind.</summary>
  public void SetColorMatrix(ColorMatrix newColorMatrix, ColorMatrixFlag mode, ColorAdjustType type) => this.SetColorMatrices(newColorMatrix, null, mode, type);

  /// <summary>Multiplies every pixel with a copy of the colour matrix.</summary>
  public void SetColorMatrices(ColorMatrix newColorMatrix, ColorMatrix? grayMatrix) => this.SetColorMatrices(newColorMatrix, grayMatrix, ColorMatrixFlag.Default, ColorAdjustType.Default);

  /// <summary>Multiplies the pixels the flags name with copies of the matrices.</summary>
  public void SetColorMatrices(ColorMatrix newColorMatrix, ColorMatrix? grayMatrix, ColorMatrixFlag flags) => this.SetColorMatrices(newColorMatrix, grayMatrix, flags, ColorAdjustType.Default);

  /// <summary>
  /// Multiplies the pixels the flags name with copies of the matrices, for the kind: every pixel with the colour
  /// matrix, or the greys left alone (<see cref="ColorMatrixFlag.SkipGrays"/>) or multiplied with the grey matrix
  /// (<see cref="ColorMatrixFlag.AltGrays"/>).
  /// </summary>
  /// <exception cref="ArgumentNullException"><paramref name="newColorMatrix"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentException"><see cref="ColorMatrixFlag.AltGrays"/> without a grey matrix, or another flag.</exception>
  public void SetColorMatrices(ColorMatrix newColorMatrix, ColorMatrix? grayMatrix, ColorMatrixFlag mode, ColorAdjustType type) {
    ArgumentNullException.ThrowIfNull(newColorMatrix);
    if (mode is not (ColorMatrixFlag.Default or ColorMatrixFlag.SkipGrays or ColorMatrixFlag.AltGrays) || mode == ColorMatrixFlag.AltGrays && grayMatrix is null)
      throw new ArgumentException("AltGrays needs a grey matrix.", nameof(mode));

    var settings = this.For(type);
    var matrix = new int[25];
    var identity = newColorMatrix.Round(matrix);
    int[]? gray = null;
    if (mode == ColorMatrixFlag.AltGrays) {
      gray = new int[25];
      identity &= grayMatrix!.Round(gray);
    }
    // An identity of its own changes nothing, and it hides the default matrices, as in GDI+.
    (settings.Matrix, settings.GrayMatrix, settings.MatrixIdentity, settings.MatrixFlags) = (matrix, gray, identity, mode);
  }

  /// <summary>Removes the colour matrices.</summary>
  public void ClearColorMatrix() => this.ClearColorMatrix(ColorAdjustType.Default);

  /// <summary>Removes the colour matrices of the kind.</summary>
  public void ClearColorMatrix(ColorAdjustType type) {
    var settings = this.For(type);
    (settings.Matrix, settings.GrayMatrix) = (null, null);
  }

  // ---- gamma and threshold ------------------------------------------------------------------------

  /// <summary>Raises each colour component, as a fraction of 255, to the power <paramref name="gamma"/>.</summary>
  public void SetGamma(float gamma) => this.SetGamma(gamma, ColorAdjustType.Default);

  /// <summary>Raises each colour component, as a fraction of 255, to the power <paramref name="gamma"/>, for the kind.</summary>
  public void SetGamma(float gamma, ColorAdjustType type) {
    var settings = this.For(type);
    (settings.GammaEnabled, settings.Gamma) = (true, gamma);
  }

  /// <summary>Removes the gamma.</summary>
  public void ClearGamma() => this.ClearGamma(ColorAdjustType.Default);

  /// <summary>Removes the gamma of the kind.</summary>
  public void ClearGamma(ColorAdjustType type) => this.For(type).GammaEnabled = false;

  /// <summary>Sets each colour component above <paramref name="threshold"/> (0 to 1) times 255 to 255, the others to 0.</summary>
  public void SetThreshold(float threshold) => this.SetThreshold(threshold, ColorAdjustType.Default);

  /// <summary>Sets each colour component above <paramref name="threshold"/> (0 to 1) times 255 to 255, the others to 0, for the kind.</summary>
  public void SetThreshold(float threshold, ColorAdjustType type) {
    var settings = this.For(type);
    (settings.ThresholdEnabled, settings.Threshold) = (true, threshold);
  }

  /// <summary>Removes the threshold.</summary>
  public void ClearThreshold() => this.ClearThreshold(ColorAdjustType.Default);

  /// <summary>Removes the threshold of the kind.</summary>
  public void ClearThreshold(ColorAdjustType type) => this.For(type).ThresholdEnabled = false;

  // ---- wrap mode ----------------------------------------------------------------------------------

  /// <summary>Keeps how pixels beyond the image's edge are drawn; NativeForms draws an image clamped to its edges.</summary>
  public void SetWrapMode(WrapMode mode) => this.SetWrapMode(mode, Color.Empty, clamp: false);

  /// <summary>Keeps how pixels beyond the image's edge are drawn; NativeForms draws an image clamped to its edges.</summary>
  public void SetWrapMode(WrapMode mode, Color color) => this.SetWrapMode(mode, color, clamp: false);

  /// <summary>Keeps how pixels beyond the image's edge are drawn; NativeForms draws an image clamped to its edges.</summary>
  public void SetWrapMode(WrapMode mode, Color color, bool clamp) => this.WrapMode = mode;

  // ---- copies and disposal -----------------------------------------------------------------------

  /// <summary>An independent copy of the settings.</summary>
  public object Clone() {
    var copy = new ImageAttributes { WrapMode = this.WrapMode };
    for (var i = 0; i < Kinds; ++i)
      copy._settings[i] = _settings[i]?.Clone();
    return copy;
  }

  /// <summary>Releases the recoloured copy of the last image.</summary>
  public void Dispose() {
    _adjusted?.Dispose();
    (_adjusted, _source, _pixels) = (null, null, null);
  }

  // ---- the adjustment -----------------------------------------------------------------------------

  /// <summary>
  /// Adjusts the palette's entries as the pixels of an image are, as GDI+'s <c>GetAdjustedPalette</c>. System.Drawing.Common 10.0.0
  /// threw GDI+'s answer away and left the palette as it was; this does what the call is for.
  /// </summary>
  /// <exception cref="ArgumentNullException"><paramref name="palette"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentException"><paramref name="type"/> is not one of bitmap, brush, pen and text, or the palette is empty.</exception>
  public void GetAdjustedPalette(ColorPalette palette, ColorAdjustType type) {
    ArgumentNullException.ThrowIfNull(palette);
    if (type is <= ColorAdjustType.Default or > ColorAdjustType.Text || palette.Entries.Length == 0)
      throw new ArgumentException("Parameter is not valid.", nameof(type));
    if (!this.Adjusts(type))
      return;

    var colors = palette.ToArgb();
    this.Adjust(colors, type);
    for (var i = 0; i < colors.Length; ++i)
      palette.Entries[i] = Color.FromArgb(colors[i]);
  }

  /// <summary>
  /// The image as <paramref name="type"/> draws it: a recoloured copy, or the image itself when nothing adjusts
  /// it or it gives no pixels.
  /// </summary>
  internal IImage Apply(IImage image, ColorAdjustType type = ColorAdjustType.Bitmap) {
    if (!this.Adjusts(type))
      return image;
    if (ReferenceEquals(image, _source) && _sourceVersion == _version && _adjusted is not null && image is not IBitmapSurface)
      return _adjusted;

    var length = image.Width * image.Height;
    if (length <= 0)
      return image;
    if (_pixels is null || _pixels.Length != length)
      _pixels = new int[length];
    if (!image.TryCopyPixels(_pixels))
      return image;

    this.Adjust(_pixels, type);
    var adjusted = BackendRegistry.Resolve().CreateImage(image.Width, image.Height, _pixels);
    _adjusted?.Dispose();
    (_adjusted, _source, _sourceVersion) = (adjusted, image, _version);
    return adjusted;
  }

  /// <summary>Whether drawing of the kind changes any pixel.</summary>
  private bool Adjusts(ColorAdjustType type) {
    var own = _settings[(int)type];
    var all = _settings[(int)ColorAdjustType.Default];
    if (own?.NoOp == NoOp.Set || own?.NoOp is null or NoOp.Undefined && all?.NoOp == NoOp.Set)
      return false;

    return own is not null && Any(own) || all is not null && Any(all);

    static bool Any(Settings s) => s.KeyEnabled || s.Remap is not null || s.Matrix is not null && !s.MatrixIdentity || s.GammaEnabled || s.ThresholdEnabled;
  }

  /// <summary>Recolours ARGB pixels in place, each setting of the kind where it has one, else the default one.</summary>
  internal void Adjust(Span<int> pixels, ColorAdjustType type) {
    var own = _settings[(int)type];
    var all = _settings[(int)ColorAdjustType.Default];

    if ((own is { KeyEnabled: true } ? own : all is { KeyEnabled: true } ? all : null) is { } key) {
      var (low, high) = (key.KeyLow, key.KeyHigh);
      for (var i = 0; i < pixels.Length; ++i) {
        var p = pixels[i];
        if (InRange(p, low, high, 0) && InRange(p, low, high, 8) && InRange(p, low, high, 16))
          pixels[i] = 0;
      }
    }

    if ((own?.Remap ?? all?.Remap) is { } table)
      for (var i = 0; i < pixels.Length; ++i)
        foreach (var (from, to) in table)
          if (pixels[i] == from) {
            pixels[i] = to;
            break;
          }

    if ((own is { Matrix: not null } ? own : all is { Matrix: not null } ? all : null) is { Matrix: { } matrix, MatrixIdentity: false } matrices)
      for (var i = 0; i < pixels.Length; ++i) {
        if (matrices.MatrixFlags == ColorMatrixFlag.Default || !IsGray(pixels[i]))
          pixels[i] = Transform(pixels[i], matrix);
        else if (matrices.MatrixFlags == ColorMatrixFlag.AltGrays)
          pixels[i] = Transform(pixels[i], matrices.GrayMatrix!);
      }

    if ((own is { GammaEnabled: true } ? own : all is { GammaEnabled: true } ? all : null) is { } gamma) {
      Span<byte> curve = stackalloc byte[256];
      for (var c = 0; c < 256; ++c)
        curve[c] = (byte)Math.Clamp(MathF.Floor(MathF.Pow(c / 255f, gamma.Gamma) * 255f), 0, 255);
      for (var i = 0; i < pixels.Length; ++i)
        pixels[i] = Map(pixels[i], curve);
    }

    if ((own is { ThresholdEnabled: true } ? own : all is { ThresholdEnabled: true } ? all : null) is { } threshold) {
      Span<byte> curve = stackalloc byte[256];
      var cut = threshold.Threshold * 255f;
      for (var c = 0; c < 256; ++c)
        curve[c] = c > cut ? (byte)255 : (byte)0;
      for (var i = 0; i < pixels.Length; ++i)
        pixels[i] = Map(pixels[i], curve);
    }

    static bool InRange(int pixel, int low, int high, int shift) {
      var c = (pixel >> shift) & 0xFF;
      return c >= ((low >> shift) & 0xFF) && c <= ((high >> shift) & 0xFF);
    }

    static int Map(int pixel, ReadOnlySpan<byte> curve)
      => (int)((uint)pixel & 0xFF000000) | (curve[(pixel >> 16) & 0xFF] << 16) | (curve[(pixel >> 8) & 0xFF] << 8) | curve[pixel & 0xFF];
  }

  private static bool IsGray(int pixel) {
    var (r, g, b) = ((pixel >> 16) & 0xFF, (pixel >> 8) & 0xFF, pixel & 0xFF);
    return r == g && g == b;
  }

  /// <summary>The pixel's red, green, blue, alpha and 255 times the matrix in 1/256 steps, clamped to a byte each.</summary>
  private static int Transform(int pixel, ReadOnlySpan<int> m) {
    Span<int> v = [(pixel >> 16) & 0xFF, (pixel >> 8) & 0xFF, pixel & 0xFF, (pixel >> 24) & 0xFF, 255];
    Span<int> result = stackalloc int[4];
    for (var column = 0; column < 4; ++column) {
      var sum = 0;
      for (var row = 0; row < 5; ++row)
        sum += m[(row * 5) + column] * v[row];
      result[column] = Math.Clamp(sum / 256, 0, 255);
    }

    return (result[3] << 24) | (result[0] << 16) | (result[1] << 8) | result[2];
  }
}
