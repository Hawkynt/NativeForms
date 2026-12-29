using System.Drawing;
using Hawkynt.NativeForms.ComponentModel;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Printing;

namespace Hawkynt.NativeForms.Charting;

public partial class Chart {
  /// <summary>What a chart that is saved or printed carries; one that only shows has none of it.</summary>
  private sealed class Output {
    /// <summary>The size to lay out for in place of the control's, or empty.</summary>
    public Size Size;

    /// <summary>Whether a picture is being drawn: without pointer feedback, and with all data in place.</summary>
    public bool Still;

    /// <summary>Whether the picture goes onto a printed page, whose unit is a hundredth of an inch on every screen.</summary>
    public bool OnPaper;

    public ChartPrinting? Printing;
    public ChartSerializer? Serializer;
    public ChartDataManipulator? Data;
  }

  private Output? _output;

  /// <summary>The size the chart is laid out for and drawn in: the control's, or that of the picture in progress.</summary>
  internal Size Extent => _output is { Size.IsEmpty: false } output ? output.Size : new(this.Width, this.Height);

  private bool IsStill => _output is { Still: true };

  /// <summary>Prints the chart, alone or among other things of a page.</summary>
  [DesignerBrowsable(false)]
  public ChartPrinting Printing => (_output ??= new()).Printing ??= new(this);

  /// <summary>Writes the chart, as it shows, to a picture file.</summary>
  /// <param name="fileName">The file to create or replace.</param>
  /// <param name="format">Its format; the extension of the name is not looked at.</param>
  /// <exception cref="InvalidOperationException">No application runs, so there is nothing to draw with.</exception>
  public void SaveImage(string fileName, ChartImageFormat format) {
    ArgumentException.ThrowIfNullOrEmpty(fileName);
    File.WriteAllBytes(fileName, this.EncodeImage(format));
  }

  /// <summary>Writes the chart, as it shows, to a stream.</summary>
  /// <param name="stream">Where to write; it stays open.</param>
  /// <param name="format">The format of the picture.</param>
  /// <exception cref="InvalidOperationException">No application runs, so there is nothing to draw with.</exception>
  public void SaveImage(Stream stream, ChartImageFormat format) {
    ArgumentNullException.ThrowIfNull(stream);
    stream.Write(this.EncodeImage(format));
  }

  /// <summary>Writes the chart, as it shows, to a picture file through an encoder of the caller's.</summary>
  /// <param name="fileName">The file to create or replace.</param>
  /// <param name="write">Writes the picture; it is gone when this returns.</param>
  public void SaveImage(string fileName, Action<IImage, Stream> write) {
    ArgumentException.ThrowIfNullOrEmpty(fileName);
    ArgumentNullException.ThrowIfNull(write);
    using var picture = this.CreateImage();
    using var stream = File.Create(fileName);
    write(picture, stream);
  }

  /// <summary>Writes the chart, as it shows, to a stream through an encoder of the caller's.</summary>
  /// <param name="stream">Where to write; it stays open.</param>
  /// <param name="write">Writes the picture; it is gone when this returns.</param>
  public void SaveImage(Stream stream, Action<IImage, Stream> write) {
    ArgumentNullException.ThrowIfNull(stream);
    ArgumentNullException.ThrowIfNull(write);
    using var picture = this.CreateImage();
    write(picture, stream);
  }

  /// <summary>Draws the chart, as it shows, into a new picture of its size; dispose it when done.</summary>
  /// <exception cref="InvalidOperationException">No application runs, so there is nothing to draw with, or the chart has no size.</exception>
  public IBitmapSurface CreateImage() {
    var backend = this.Backend ?? Application.Current ?? throw new InvalidOperationException("A picture of the chart needs a running application.");
    if (this.Width <= 0 || this.Height <= 0)
      throw new InvalidOperationException("The chart has no size.");

    var back = this.BackColor;
    var surface = backend.CreateBitmapSurface(this.Width, this.Height, back.A == 255 ? back : SurfacePainter.Mix(Color.White, Color.FromArgb(255, back), back.A / 255.0));
    try {
      this.DrawStill(surface.Graphics, default);
    } catch {
      surface.Dispose();
      throw;
    }

    return surface;
  }

  private byte[] EncodeImage(ChartImageFormat format) {
    if (format == ChartImageFormat.Emf)
      return this.CreateMetafile();

    using var picture = this.CreateImage();
    var pixels = new int[picture.Width * picture.Height];
    picture.CopyPixels(pixels);
    return ChartImageWriter.Encode(picture.Width, picture.Height, pixels, format);
  }

  private byte[] CreateMetafile() {
    var backend = this.Backend ?? Application.Current ?? throw new InvalidOperationException("A picture of the chart needs a running application.");
    if (this.Width <= 0 || this.Height <= 0)
      throw new InvalidOperationException("The chart has no size.");

    var back = this.BackColor;
    back = back.A == 255 ? back : SurfacePainter.Mix(Color.White, Color.FromArgb(255, back), back.A / 255.0);
    var graphics = new MetafileGraphics(new(this.Width, this.Height), back, backend.MeasureText);
    graphics.FillRectangle(back, new(0, 0, this.Width, this.Height));
    this.DrawStill(graphics, default);
    return graphics.ToArray();
  }

  /// <summary>Draws the chart at the size and the place of <paramref name="bounds"/>, laid out anew for that size.</summary>
  internal void DrawInto(IGraphics graphics, Rectangle bounds) {
    if (bounds.Width <= 0 || bounds.Height <= 0)
      return;

    // The chart draws from its corner; the recording moves it, whatever the surface.
    var page = new PageRecording();
    var recorder = page.CreateRecorder(graphics.MeasureText, bounds.Location);
    this.DrawStill(recorder, bounds.Size, graphics is PageRecording.Recorder);
    recorder.Finish();
    page.Render(graphics, 1, 1);
  }

  private void DrawStill(IGraphics graphics, Size size, bool onPaper = false) {
    var output = _output ??= new();
    var before = output.Size;
    output.Size = size;
    output.Still = true;
    output.OnPaper = onPaper;
    if (!size.IsEmpty)
      _layoutValid = false;
    var bounds = new Rectangle(Point.Empty, this.Extent);
    graphics.PushClip(bounds);
    try {
      this.OnPaint(new(graphics, bounds));
    } finally {
      graphics.PopClip();
      output.Size = before;
      output.Still = output.OnPaper = false;
      if (!size.IsEmpty)
        _layoutValid = false; // the layout of the picture is not the window's
    }
  }
}
