using System.Drawing;
using System.Numerics;
using System.Runtime.CompilerServices;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Printing;

namespace Hawkynt.NativeForms.Drawing;

/// <summary>
/// The surface <see cref="Control.CreateGraphics"/> hands out: drawing and measuring on a control outside its
/// paint, the counterpart of Windows Forms' <c>Control.CreateGraphics</c>.
/// </summary>
/// <remarks>
/// <para>It measures text on every backend, with the same native text engine as the paint surface, whether or not
/// the control is realized.</para>
/// <para>Where the platform draws outside a paint (Win32, on the window's device context) every call draws at once
/// (<see cref="DrawsImmediately"/>), and the platform's next repaint of the window erases it, as in Windows Forms.
/// GTK 3 and Cocoa draw only inside a paint. There the calls on a realized <see cref="OwnerDrawnControl"/> are
/// recorded and drawn over its own painting (after <see cref="Control.Paint"/>) on every repaint. The first call asks
/// for that repaint. The drawing lasts until the control is next invalidated, which erases it as a repaint does in
/// Windows Forms. A native control there (a <see cref="Form"/>, a <see cref="Button"/>) offers no surface to draw
/// over, so its drawing is dropped, as is any drawing on a control that is not realized.</para>
/// <para>Dispose it when done: on Win32 it holds a device context until then.</para>
/// </remarks>
public sealed partial class ControlGraphics : IGraphics, IDisposable {
  /// <summary>The drawing waiting to be replayed over each owner-drawn control, held weakly so a dropped control takes it along.</summary>
  private static readonly ConditionalWeakTable<OwnerDrawnControl, Overlay> _overlays = new();

  /// <summary>How many controls may hold an overlay; zero lets a repaint and an invalidate skip the lookup.</summary>
  private static int _overlayCount;

  private readonly Control _control;
  private IGraphics? _direct;
  private Overlay? _discard;
  private bool _disposed;

  internal ControlGraphics(Control control) {
    _control = control;
    if (control.Peer is { } peer && control.Backend is { } backend)
      _direct = backend.CreateWindowGraphics(peer);
  }

  /// <summary>
  /// Whether the drawing reaches the screen at once, on the window itself, rather than at the control's next repaint.
  /// </summary>
  public bool DrawsImmediately => _direct is not null;

  /// <summary>Releases the window's surface; later drawing throws. Drawing already replayed over the control stays.</summary>
  public void Dispose() {
    if (_disposed)
      return;

    _disposed = true;
    (_direct as IDisposable)?.Dispose();
    _direct = null;
  }

  /// <summary>Where a call draws: the window, the control's overlay, or nowhere the user sees.</summary>
  private IGraphics Target {
    get {
      ObjectDisposedException.ThrowIf(_disposed, this);
      if (_direct is { } direct)
        return direct;

      if (_control is OwnerDrawnControl owner && owner.Peer is ICanvasPeer canvas) {
        if (!_overlays.TryGetValue(owner, out var overlay)) {
          overlay = new Overlay(Measure);
          _overlays.Add(owner, overlay);
          ++_overlayCount;
        }

        // One repaint shows everything drawn since the last one.
        if (!overlay.Pending) {
          overlay.Pending = true;
          canvas.InvalidateAll();
        }

        return overlay.Recorder;
      }

      return (_discard ??= new Overlay(Measure)).Recorder;
    }
  }

  private Size Measure(string text, Font font) => (_control.Backend ?? BackendRegistry.Resolve()).MeasureText(text, font);

  /// <summary>Draws what was drawn on <paramref name="control"/> outside its paint over the paint so far.</summary>
  internal static void Replay(OwnerDrawnControl control, IGraphics graphics) {
    if (_overlayCount > 0 && _overlays.TryGetValue(control, out var overlay)) {
      overlay.Pending = false;
      overlay.Page.Render(graphics, 1, 1);
    }
  }

  /// <summary>Forgets the drawing over <paramref name="control"/>: it is being invalidated, and its repaint erases it.</summary>
  internal static void Erase(OwnerDrawnControl control) {
    if (_overlayCount > 0 && _overlays.Remove(control))
      --_overlayCount;
  }

  /// <summary>One control's recorded drawing.</summary>
  private sealed partial class Overlay {
    public readonly PageRecording Page = new();
    public readonly PageRecording.Recorder Recorder;

    /// <summary>A repaint was asked for and has not painted yet.</summary>
    public bool Pending;

    public Overlay(Func<string, Font, Size> measure) => this.Recorder = this.Page.CreateRecorder(measure, Point.Empty);
  }

  /// <inheritdoc/>
  public void FillRectangle(Color color, Rectangle bounds) => this.Target.FillRectangle(color, bounds);

  /// <inheritdoc/>
  public void DrawRectangle(Color color, Rectangle bounds, int thickness = 1) => this.Target.DrawRectangle(color, bounds, thickness);

  /// <inheritdoc/>
  public void FillEllipse(Color color, Rectangle bounds) => this.Target.FillEllipse(color, bounds);

  /// <inheritdoc/>
  public void DrawEllipse(Color color, Rectangle bounds, int thickness = 1) => this.Target.DrawEllipse(color, bounds, thickness);

  /// <inheritdoc/>
  public void FillRoundedRectangle(Color color, Rectangle bounds, int radius) => this.Target.FillRoundedRectangle(color, bounds, radius);

  /// <inheritdoc/>
  public void DrawRoundedRectangle(Color color, Rectangle bounds, int radius, int thickness = 1)
      => this.Target.DrawRoundedRectangle(color, bounds, radius, thickness);

  /// <inheritdoc/>
  public void DrawLine(Color color, int x1, int y1, int x2, int y2, int thickness = 1) => this.Target.DrawLine(color, x1, y1, x2, y2, thickness);

  /// <inheritdoc/>
  public void DrawLine(Color color, int x1, int y1, int x2, int y2, int thickness, DashStyle dashStyle)
      => this.Target.DrawLine(color, x1, y1, x2, y2, thickness, dashStyle);

  /// <inheritdoc/>
  public void DrawText(string text, Font font, Color color, Rectangle bounds, ContentAlignment alignment = ContentAlignment.TopLeft)
      => this.Target.DrawText(text, font, color, bounds, alignment);

  /// <inheritdoc/>
  public void DrawText(string text, Font font, Color color, Rectangle bounds, ContentAlignment alignment, TextTrimming trimming)
      => this.Target.DrawText(text, font, color, bounds, alignment, trimming);

  /// <inheritdoc/>
  public void DrawText(string text, Font font, Color color, Rectangle bounds, ContentAlignment alignment, TextTrimming trimming, Matrix3x2 transform)
      => this.Target.DrawText(text, font, color, bounds, alignment, trimming, transform);

  /// <inheritdoc/>
  public void DrawTextRotated(string text, Font font, Color color, Rectangle bounds, bool clockwise)
      => this.Target.DrawTextRotated(text, font, color, bounds, clockwise);

  /// <inheritdoc/>
  /// <remarks>Measures on the window's surface where it draws at once, otherwise with the backend's text engine.</remarks>
  public Size MeasureText(string text, Font font) {
    ObjectDisposedException.ThrowIf(_disposed, this);
    return _direct?.MeasureText(text, font) ?? this.Measure(text, font);
  }

  /// <inheritdoc/>
  public string Ellipsize(string text, Font font, int maxWidth) => TextTrim.ToWidth(this, text, font, maxWidth);

  /// <inheritdoc/>
  public void DrawImage(IImage image, Rectangle bounds) => this.Target.DrawImage(image, bounds);

  /// <inheritdoc/>
  public void DrawImage(IImage image, Rectangle bounds, ImageScaling scaling) => this.Target.DrawImage(image, bounds, scaling);

  /// <inheritdoc/>
  public void DrawImage(IImage image, Rectangle bounds, ImageScaling scaling, Matrix3x2 transform) => this.Target.DrawImage(image, bounds, scaling, transform);

  /// <inheritdoc/>
  public void DrawImageMirrored(IImage image, Rectangle bounds, ImageScaling scaling) => this.Target.DrawImageMirrored(image, bounds, scaling);

  /// <inheritdoc/>
  public void PushClip(Rectangle bounds) => this.Target.PushClip(bounds);

  /// <inheritdoc/>
  public void PushClip(ReadOnlySpan<Point> points, ReadOnlySpan<int> figureLengths, FillMode fillMode = FillMode.Alternate)
      => this.Target.PushClip(points, figureLengths, fillMode);

  /// <inheritdoc/>
  public void PopClip() => this.Target.PopClip();

  /// <inheritdoc/>
  public void FillGradient(Color start, Color end, Rectangle bounds, GradientDirection direction, int radius = 0)
      => this.Target.FillGradient(start, end, bounds, direction, radius);

  /// <inheritdoc/>
  public void DrawShadow(Rectangle shape, int radius, Point offset, int blur, Color color) => this.Target.DrawShadow(shape, radius, offset, blur, color);

  /// <inheritdoc/>
  public bool DrawThemePart(ThemePart part, ThemePartState state, Rectangle bounds) => this.Target.DrawThemePart(part, state, bounds);

  /// <inheritdoc/>
  public void DrawPolyline(Color color, ReadOnlySpan<Point> points, int thickness = 1, DashStyle dashStyle = DashStyle.Solid)
      => this.Target.DrawPolyline(color, points, thickness, dashStyle);

  /// <inheritdoc/>
  public void DrawPolygon(Color color, ReadOnlySpan<Point> points, int thickness = 1, DashStyle dashStyle = DashStyle.Solid)
      => this.Target.DrawPolygon(color, points, thickness, dashStyle);

  /// <inheritdoc/>
  public void FillPolygon(Color color, ReadOnlySpan<Point> points) => this.Target.FillPolygon(color, points);

  /// <inheritdoc/>
  public void FillPath(Color color, ReadOnlySpan<Point> points, ReadOnlySpan<int> figureLengths, FillMode fillMode = FillMode.Alternate)
      => this.Target.FillPath(color, points, figureLengths, fillMode);

  /// <inheritdoc/>
  public void FillPath(in PixelPattern pattern, ReadOnlySpan<Point> points, ReadOnlySpan<int> figureLengths, FillMode fillMode = FillMode.Alternate)
      => this.Target.FillPath(pattern, points, figureLengths, fillMode);

  /// <inheritdoc/>
  public void DrawBezier(Color color, Point start, Point control1, Point control2, Point end, int thickness = 1, DashStyle dashStyle = DashStyle.Solid)
      => this.Target.DrawBezier(color, start, control1, control2, end, thickness, dashStyle);
}
