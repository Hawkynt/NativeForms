using System.Drawing;

namespace Hawkynt.NativeForms.WinForms.Drawing;

public sealed partial class Graphics {
  /// <summary>What lies outside a container: the way from its world to the device, and the clip it cannot leave.</summary>
  /// <param name="Transform">From the container's world to the device.</param>
  /// <param name="Clip">The outer clip in device pixels.</param>
  /// <param name="Holes">What is cut out of it.</param>
  /// <param name="Pushed">Whether that clip is on the surface's stack.</param>
  /// <param name="Outer">The container around this one.</param>
  internal sealed record Container(Affine Transform, RectangleF? Clip, Rectangle[] Holes, bool Pushed, Container? Outer) {
    internal int Depth { get; } = (Outer?.Depth ?? 0) + 1;

    /// <summary>Whether any of a device rectangle, or a point given as an empty one, lies inside the clips outside.</summary>
    internal bool Shows(RectangleF device) {
      if (this.Clip is { } clip) {
        if (device is { Width: 0, Height: 0 } ? !clip.Contains(device.Location) : !clip.IntersectsWith(device))
          return false;
        if (!device.IsEmpty)
          device.Intersect(clip);
      }

      foreach (RectangleF hole in this.Holes)
        if (hole.Contains(device))
          return false;
      return this.Outer is null || this.Outer.Shows(device);
    }
  }

  /// <summary>The world transform by itself; <see cref="_transform"/> has the containers' in it.</summary>
  private Affine World {
    set {
      _world = value;
      _transform = _container is { } container ? value.Then(container.Transform) : value;
    }
  }

  /// <summary>
  /// Saves the state and starts afresh inside it: the world transform is the identity, no clip is set and the quality
  /// settings are the default ones, while the transform and the clip so far still apply to all that is drawn.
  /// </summary>
  public GraphicsContainer BeginContainer() => this.Enter(_transform);

  /// <summary>
  /// Saves the state and starts afresh inside it, as <see cref="BeginContainer()"/>, with <paramref name="srcrect"/> of
  /// the container mapped to <paramref name="dstrect"/> outside it. An empty source only saves, as in GDI+.
  /// </summary>
  /// <param name="dstrect">Where the source rectangle goes, in the world outside.</param>
  /// <param name="srcrect">A rectangle in the container.</param>
  /// <param name="unit">The unit of <paramref name="srcrect"/>.</param>
  /// <exception cref="ArgumentException"><paramref name="unit"/> is <see cref="GraphicsUnit.World"/> or <see cref="GraphicsUnit.Display"/>.</exception>
  public GraphicsContainer BeginContainer(RectangleF dstrect, RectangleF srcrect, GraphicsUnit unit) {
    var source = Pixels(srcrect, unit, this.DpiX);
    if (source.Width == 0 || source.Height == 0)
      return new(this.Current);

    var (sx, sy) = (dstrect.Width / source.Width, dstrect.Height / source.Height);
    return this.Enter(new Affine(sx, 0, 0, sy, dstrect.X - (source.X * sx), dstrect.Y - (source.Y * sy)).Then(_transform));
  }

  /// <inheritdoc cref="BeginContainer(RectangleF, RectangleF, GraphicsUnit)"/>
  public GraphicsContainer BeginContainer(Rectangle dstrect, Rectangle srcrect, GraphicsUnit unit) => this.BeginContainer((RectangleF)dstrect, (RectangleF)srcrect, unit);

  /// <summary>Restores what <see cref="BeginContainer()"/> saved, and ends the containers begun since as well.</summary>
  public void EndContainer(GraphicsContainer container) => this.Apply((container ?? throw new ArgumentNullException(nameof(container))).Saved);

  private GraphicsContainer Enter(Affine transform) {
    var saved = this.Current;
    _container = new(transform, _clip, saved.Holes, _pushed, _container);

    // The clip so far stays on the surface's stack, below whatever is set inside.
    _pushed = false;
    _clip = null;
    _holes?.Clear();
    this.World = Affine.Identity;
    this.SmoothingMode = SmoothingMode.None;
    this.TextRenderingHint = TextRenderingHint.SystemDefault;
    this.InterpolationMode = InterpolationMode.Bilinear;
    this.CompositingQuality = CompositingQuality.Default;
    this.CompositingMode = CompositingMode.SourceOver;
    this.PixelOffsetMode = PixelOffsetMode.Default;
    this.TextContrast = 4;
    this.PageUnit = GraphicsUnit.Display;
    this.PageScale = 1;
    return new(saved);
  }

  /// <summary>A rectangle in a unit as one in pixels.</summary>
  /// <exception cref="ArgumentException">The unit is no length.</exception>
  private static RectangleF Pixels(RectangleF rect, GraphicsUnit unit, float dpi = 96) {
    var scale = unit switch {
      GraphicsUnit.Pixel => 1,
      GraphicsUnit.Point => dpi / 72,
      GraphicsUnit.Inch => dpi,
      GraphicsUnit.Document => dpi / 300,
      GraphicsUnit.Millimeter => dpi / 25.4f,
      _ => throw new ArgumentException("Parameter is not valid."),
    };
    return new(rect.X * scale, rect.Y * scale, rect.Width * scale, rect.Height * scale);
  }
}
