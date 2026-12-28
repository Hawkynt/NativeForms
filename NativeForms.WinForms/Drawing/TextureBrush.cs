using System.Drawing;
using System.Numerics;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>GDI+'s <c>System.Drawing.Drawing2D.WrapMode</c>: how a texture or gradient repeats beyond its own area.</summary>
public enum WrapMode {
  /// <summary>Repeated.</summary>
  Tile,
  /// <summary>Repeated, every other column mirrored.</summary>
  TileFlipX,
  /// <summary>Repeated, every other row mirrored.</summary>
  TileFlipY,
  /// <summary>Repeated, mirrored both ways every other tile.</summary>
  TileFlipXY,
  /// <summary>Not repeated.</summary>
  Clamp,
}

/// <summary>
/// GDI+'s <c>System.Drawing.TextureBrush</c>: an image (or a part of it) repeated as <see cref="WrapMode"/> says,
/// placed by the brush's <see cref="Transform"/> and then the graphics' world transform. The image's pixels are
/// read once, when the brush is made (<see cref="IImage.TryCopyPixels"/>); filled through
/// <see cref="IGraphics.FillPath(in PixelPattern, ReadOnlySpan{Point}, ReadOnlySpan{int}, Hawkynt.NativeForms.Drawing.FillMode)"/>.
/// </summary>
/// <remarks>An image that gives no pixels back fills nothing.</remarks>
public sealed class TextureBrush : Brush {
  private readonly int[] _pixels;
  private readonly int _width;
  private readonly int _height;
  private Affine _transform = Affine.Identity;

  /// <summary>The whole image, tiled.</summary>
  public TextureBrush(IImage bitmap) : this(bitmap, WrapMode.Tile) { }

  /// <summary>The whole image, repeated as <paramref name="wrapMode"/> says.</summary>
  public TextureBrush(IImage image, WrapMode wrapMode) : this(image, wrapMode, RectangleF.Empty) { }

  /// <summary>The part <paramref name="dstRect"/> of the image (in its pixels), tiled.</summary>
  public TextureBrush(IImage image, RectangleF dstRect) : this(image, WrapMode.Tile, dstRect) { }

  /// <summary>The part <paramref name="dstRect"/> of the image (in its pixels), tiled.</summary>
  public TextureBrush(IImage image, Rectangle dstRect) : this(image, WrapMode.Tile, (RectangleF)dstRect) { }

  /// <summary>The part <paramref name="dstRect"/> of the image, repeated as <paramref name="wrapMode"/> says.</summary>
  public TextureBrush(IImage image, WrapMode wrapMode, Rectangle dstRect) : this(image, wrapMode, (RectangleF)dstRect) { }

  /// <summary>The part <paramref name="dstRect"/> of the image (the whole image when it is empty), repeated as <paramref name="wrapMode"/> says.</summary>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="dstRect"/> lies outside the image.</exception>
  public TextureBrush(IImage image, WrapMode wrapMode, RectangleF dstRect) {
    ArgumentNullException.ThrowIfNull(image);
    this.Image = image;
    this.WrapMode = wrapMode;
    var part = dstRect.IsEmpty ? new Rectangle(0, 0, image.Width, image.Height) : Rectangle.Round(dstRect);
    if (part.Left < 0 || part.Top < 0 || part.Right > image.Width || part.Bottom > image.Height || part.Width <= 0 || part.Height <= 0)
      throw new ArgumentOutOfRangeException(nameof(dstRect), "The rectangle lies outside the image.");

    var whole = new int[image.Width * image.Height];
    if (!image.TryCopyPixels(whole)) {
      _pixels = [];
      return;
    }

    (_width, _height) = (part.Width, part.Height);
    if (part.Size == new Size(image.Width, image.Height)) {
      _pixels = whole;
      return;
    }

    _pixels = new int[part.Width * part.Height];
    for (var y = 0; y < part.Height; ++y)
      whole.AsSpan(((part.Top + y) * image.Width) + part.Left, part.Width).CopyTo(_pixels.AsSpan(y * part.Width));
  }

  /// <summary>The part <paramref name="dstRect"/> of the image, recoloured by <paramref name="imageAttr"/> and repeated as its wrap mode says (<see cref="WrapMode.Clamp"/> unless set).</summary>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="dstRect"/> lies outside the image.</exception>
  public TextureBrush(IImage image, RectangleF dstRect, ImageAttributes? imageAttr) : this(imageAttr?.Apply(image) ?? image, imageAttr?.WrapMode ?? WrapMode.Tile, dstRect) => this.Image = image;

  /// <inheritdoc cref="TextureBrush(IImage, RectangleF, ImageAttributes)"/>
  public TextureBrush(IImage image, Rectangle dstRect, ImageAttributes? imageAttr) : this(image, (RectangleF)dstRect, imageAttr) { }

  private TextureBrush(TextureBrush source) {
    this.Image = source.Image;
    this.WrapMode = source.WrapMode;
    (_pixels, _width, _height, _transform) = (source._pixels, source._width, source._height, source._transform);
  }

  /// <summary>The image the brush was made from.</summary>
  public IImage Image { get; }

  /// <summary>How the image repeats.</summary>
  public WrapMode WrapMode { get; set; }

  /// <summary>A copy of the transform from the image's pixels to the world; setting it copies the matrix in.</summary>
  public Matrix Transform {
    get => new(_transform);
    set => _transform = (value ?? throw new ArgumentNullException(nameof(value))).Value;
  }

  /// <summary>Combines the transform with <paramref name="matrix"/>.</summary>
  public void MultiplyTransform(Matrix matrix, MatrixOrder order = MatrixOrder.Prepend) {
    ArgumentNullException.ThrowIfNull(matrix);
    _transform = _transform.Combine(matrix.Value, order);
  }

  /// <summary>Resets the transform.</summary>
  public void ResetTransform() => _transform = Affine.Identity;

  /// <summary>Adds a clockwise rotation.</summary>
  public void RotateTransform(float angle, MatrixOrder order = MatrixOrder.Prepend) => _transform = _transform.Combine(Affine.Rotation(angle), order);

  /// <summary>Adds a scale.</summary>
  public void ScaleTransform(float sx, float sy, MatrixOrder order = MatrixOrder.Prepend) => _transform = _transform.Combine(Affine.Scaling(sx, sy), order);

  /// <summary>Adds a translation.</summary>
  public void TranslateTransform(float dx, float dy, MatrixOrder order = MatrixOrder.Prepend) => _transform = _transform.Combine(Affine.Translation(dx, dy), order);

  internal override Color Solid => _pixels.Length > 0 ? Color.FromArgb(_pixels[0]) : Color.Empty;

  internal override bool IsPattern => true;

  internal override void FillPattern(Graphics graphics, ReadOnlySpan<Point> device, ReadOnlySpan<int> lengths, Hawkynt.NativeForms.Drawing.FillMode mode) {
    if (_pixels.Length == 0)
      return;

    var m = _transform.Then(graphics.WorldTransform);
    graphics.Surface.FillPath(new PixelPattern(_pixels, _width, _height, new Matrix3x2(m.M11, m.M12, m.M21, m.M22, m.Dx, m.Dy), (PatternWrap)this.WrapMode),
        device, lengths, mode);
  }

  /// <inheritdoc/>
  public override object Clone() => new TextureBrush(this);
}
