using System.Drawing;
using System.Reflection;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.WinForms;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#470: GDI+ painting code converted onto the compatibility package's <c>Graphics</c> over <see cref="IGraphics"/>.</summary>
[TestFixture]
internal sealed class WinFormsDrawingConversionTests {
  private const string Designer = """
    namespace Store;
    partial class Sketch {
      private void InitializeComponent() {
        this.canvas = new System.Windows.Forms.Panel();
        this.SuspendLayout();
        this.canvas.BackColor = System.Drawing.SystemColors.Control;
        this.canvas.Location = new System.Drawing.Point(0, 0);
        this.canvas.Name = "canvas";
        this.canvas.Size = new System.Drawing.Size(200, 100);
        this.canvas.Paint += new System.Windows.Forms.PaintEventHandler(this.CanvasPaint);
        this.ClientSize = new System.Drawing.Size(200, 100);
        this.Controls.Add(this.canvas);
        this.ResumeLayout(false);
      }
      private System.Windows.Forms.Panel canvas;
    }
    """;

  private const string Code = """
    using System;
    using System.Drawing;
    using System.Drawing.Drawing2D;
    using System.Windows.Forms;
    namespace Store;
    public partial class Sketch : Form {
      private readonly Pen _frame = new Pen(Color.Green);
      public Sketch() {
        InitializeComponent();
        canvas.Paint += (s, args) => { args.Graphics.DrawLine(Pens.Red, 0, 0, 1, 1); };
      }
      public void CanvasPaint(object sender, PaintEventArgs e) {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.FillRectangle(Brushes.Red, new Rectangle(0, 0, 10, 10));
        using var pen = new Pen(Color.Blue, 2);
        e.Graphics.DrawLine(pen, 0, 50, 100, 50);
        using (var path = new GraphicsPath()) {
          path.AddRectangle(new Rectangle(20, 0, 10, 10));
          e.Graphics.FillPath(SystemBrushes.Highlight, path);
        }
        TextRenderer.DrawText(e.Graphics, "Hi", this.Font, new Rectangle(0, 60, 80, 20), Color.Black, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
        Outline(e.Graphics);
      }
      private void Outline(Graphics g) => g.DrawRectangle(_frame, 0, 0, 9, 9);
      public void Framed(PaintEventArgs e) => e.Graphics.DrawEllipse(Pens.Black, 0, 0, 5, 5);
      private void Handles(object sender, PaintEventArgs e) {
        using var region = new Region(new Rectangle(0, 0, 9, 9));
        region.ReleaseHrgn(region.GetHrgn(e.Graphics));
      }
      private void Device(PaintEventArgs e) {
        e.Graphics.ReleaseHdc(e.Graphics.GetHdc());
      }
    }
    """;

  /// <summary>A Graphics the project hands around in members of its own is the converted one already.</summary>
  [Test]
  public void Given_a_Graphics_in_a_property_of_the_project_Then_it_is_not_wrapped_again() {
    const string engine = """
      using System.Drawing;
      using System.Drawing.Drawing2D;
      using System.Windows.Forms;
      namespace Store;
      public class Engine {
        public Graphics Graphics { get; set; }
        public Graphics Surface() => this.Graphics;
      }
      public class Board : Control {
        private readonly Engine engine = new Engine();
        protected override void OnPaint(PaintEventArgs e) {
          engine.Graphics = e.Graphics;
          Matrix before = engine.Graphics.Transform.Clone();
          Dot(engine.Graphics);
          Dot(engine.Surface());
          engine.Graphics.Transform = before;
        }
        private static void Dot(Graphics g) => g.FillRectangle(Brushes.Red, 0, 0, 1, 1);
      }
      """;
    var result = WinFormsConverter.Convert(new Dictionary<string, string> { ["Engine.cs"] = engine }, referenceDirectory: WinFormsReference.Instance.Folder);
    var code = result.Files["Engine.cs"];
    Assert.Multiple(() => {
      Assert.That(result.Report.Items, Has.None.Matches<MigrationItem>(static i => i.Outcome == MigrationOutcome.NeedsAttention), string.Join("\n", result.Report.Items));
      Assert.That(code, Does.Contain("Dot(engine.Graphics);").And.Contain("Dot(engine.Surface());").And.Not.Contain("WINFORMS_ORIGINAL"));
    });
  }

  /// <summary>A surface that records the draw calls the test reads.</summary>
  private sealed class Recording : IGraphics {
    public readonly List<string> Calls = [];
    public readonly List<IImage> Images = [];

    public double DeviceScale => 1;
    public void FillRectangle(Color color, Rectangle bounds) => this.Calls.Add($"fill {Name(color)} {bounds.X},{bounds.Y},{bounds.Width},{bounds.Height}");
    public void DrawRectangle(Color color, Rectangle bounds, int thickness = 1) => this.Calls.Add($"rect {Name(color)} {bounds.X},{bounds.Y},{bounds.Width},{bounds.Height} {thickness}");
    public void FillEllipse(Color color, Rectangle bounds) => this.Calls.Add($"fillellipse {Name(color)}");
    public void DrawEllipse(Color color, Rectangle bounds, int thickness = 1) => this.Calls.Add($"ellipse {Name(color)} {bounds.X},{bounds.Y},{bounds.Width},{bounds.Height}");
    public void FillRoundedRectangle(Color color, Rectangle bounds, int radius) { }
    public void DrawRoundedRectangle(Color color, Rectangle bounds, int radius, int thickness = 1) { }
    public void DrawLine(Color color, int x1, int y1, int x2, int y2, int thickness = 1) => this.Calls.Add($"line {Name(color)} {x1},{y1} {x2},{y2} {thickness}");
    public void DrawLine(Color color, int x1, int y1, int x2, int y2, int thickness, DashStyle dashStyle) => this.DrawLine(color, x1, y1, x2, y2, thickness);
    public void FillPath(Color color, ReadOnlySpan<Point> points, ReadOnlySpan<int> figureLengths, FillMode fillMode = FillMode.Alternate)
      => this.Calls.Add($"fillpath {Name(color)} {points.Length} {fillMode}");
    public void DrawText(string text, Hawkynt.NativeForms.Drawing.Font font, Color color, Rectangle bounds, ContentAlignment alignment = ContentAlignment.TopLeft)
      => this.Calls.Add($"text {text} {Name(color)} {bounds.X},{bounds.Y},{bounds.Width},{bounds.Height} {alignment}");
    public void DrawText(string text, Hawkynt.NativeForms.Drawing.Font font, Color color, Rectangle bounds, ContentAlignment alignment, TextTrimming trimming) => this.DrawText(text, font, color, bounds, alignment);
    public Size MeasureText(string text, Hawkynt.NativeForms.Drawing.Font font) => new(text.Length * 7, 15);
    public void FillPath(in PixelPattern pattern, ReadOnlySpan<Point> points, ReadOnlySpan<int> figureLengths, FillMode fillMode = FillMode.Alternate)
      => this.Calls.Add($"pattern {pattern.Width}x{pattern.Height} {pattern.Wrap} {points.Length}");
    public void DrawImage(IImage image, Rectangle bounds) => this.Images.Add(image);
    public void PushClip(Rectangle bounds) { }
    public void PopClip() { }

    internal static string Name(Color color) => color.IsNamedColor ? color.Name : $"#{color.ToArgb():X8}";
  }

  private static WinFormsConversionResult Convert(string code, string? designer = Designer) {
    var sources = new Dictionary<string, string> { ["Sketch.cs"] = code };
    if (designer is not null)
      sources["Sketch.Designer.cs"] = designer;
    return WinFormsConverter.Convert(sources, referenceDirectory: WinFormsReference.Instance.Folder);
  }

  [Test]
  public void Given_PaintHandlers_Then_TheyDrawThroughThePackagesGraphics() {
    var result = Convert(Code);
    var code = result.Files["Sketch.cs"];

    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("using var __graphics = new global::Hawkynt.NativeForms.WinForms.Drawing.Graphics(e.Graphics);"), code);
      Assert.That(code, Does.Contain("__graphics.FillRectangle(global::Hawkynt.NativeForms.WinForms.Drawing.Brushes.Red, new Rectangle(0, 0, 10, 10));"), code);
      Assert.That(code, Does.Contain("using var pen = new global::Hawkynt.NativeForms.WinForms.Drawing.Pen(Color.Blue, 2);"), code);
      Assert.That(code, Does.Contain("private void Outline(global::Hawkynt.NativeForms.WinForms.Drawing.Graphics g)"), code);
      Assert.That(code, Does.Contain("Outline(__graphics);"), code);
      Assert.That(code, Does.Contain("using var __argsGraphics = new global::Hawkynt.NativeForms.WinForms.Drawing.Graphics(args.Graphics);"), "a lambda wraps its own surface");
      Assert.That(code, Does.Contain("=> new global::Hawkynt.NativeForms.WinForms.Drawing.Graphics(e.Graphics).DrawEllipse("), "an expression body wraps the surface where it is used");
      Assert.That(code, Does.Not.Contain("System.Drawing.Drawing2D"), "every Drawing2D name is written in full");
      Assert.That(result.Files["Sketch.Designer.cs"], Does.Contain("this.canvas.BackColor = System.Drawing.SystemColors.Control;"), "the designer keeps its colours");
      Assert.That(result.UsesCompat, Is.True, "the project needs the package");
    });
  }

  [Test]
  public void Given_ConvertedPaintHandler_Then_ItDrawsTheFillsLinesAndTextOfTheOriginal() {
    var result = Convert(Code);
    var form = Run(result.Files);
    var surface = new Recording();

    form.GetType().GetMethod("CanvasPaint")!.Invoke(form, [form, new PaintEventArgs(surface, new(0, 0, 200, 100))]);
    form.GetType().GetMethod("Framed")!.Invoke(form, [new PaintEventArgs(surface, new(0, 0, 200, 100))]);

    Assert.That(surface.Calls, Is.EqualTo(new[] {
      "fill Red 0,0,10,10",
      "line Blue 0,50 100,50 2",
      $"fillpath {Recording.Name((Application.Theme ?? Application.SystemTheme).SelectionBackground)} 4 Alternate",
      "text Hi Black 0,60,80,20 MiddleRight",
      "rect Green 0,0,10,10 1",
      "ellipse Black 0,0,6,6",
    }), string.Join("\n", surface.Calls));
  }

  private const string Brushed = """
    using System.Drawing;
    using System.Drawing.Drawing2D;
    using System.Windows.Forms;
    namespace Store;
    public partial class Sketch : Form {
      public Image Picture { get; set; }
      public void Brushed(object sender, PaintEventArgs e) {
        e.Graphics.RenderingOrigin = new Point(1, 2);
        using (var hatch = new HatchBrush(HatchStyle.DiagonalCross, Color.Red, Color.White))
          e.Graphics.FillRectangle(hatch, 0, 0, 16, 16);
        using (var path = new GraphicsPath()) {
          path.AddEllipse(0, 0, 40, 20);
          using var glow = new PathGradientBrush(path) { CenterColor = Color.White, SurroundColors = new[] { Color.Navy }, FocusScales = new PointF(0.2f, 0.2f) };
          glow.SetSigmaBellShape(0.5f);
          e.Graphics.FillPath(glow, path);
        }
        using var tiles = new TextureBrush(Picture, WrapMode.TileFlipXY);
        tiles.TranslateTransform(3, 0);
        e.Graphics.FillEllipse(tiles, 0, 0, 10, 10);
      }
    }
    """;

  private const string Offscreen = """
    using System.Drawing;
    using System.Windows.Forms;
    namespace Store;
    public partial class Sketch : Form {
      public void Offscreen(object sender, PaintEventArgs e) {
        using var bitmap = new Bitmap(20, 10);
        using (var g = Graphics.FromImage(bitmap)) {
          g.ExcludeClip(new Rectangle(0, 0, 5, 5));
          g.FillRectangle(Brushes.Red, 0, 0, 20, 10);
        }
        e.Graphics.DrawImage(bitmap, 0, 0);
        var format = new StringFormat();
        format.SetMeasurableCharacterRanges(new[] { new CharacterRange(0, 2) });
        var regions = e.Graphics.MeasureCharacterRanges("abc", Font, new RectangleF(0, 0, 100, 20), format);
        e.Graphics.FillRegion(Brushes.Blue, regions[0]);
      }
    }
    """;

  [Test]
  public void Given_AnOffScreenBitmapACutOutClipAndCharacterRanges_Then_TheyConvertAndBuild() {
    var result = Convert(Offscreen, designer: null);
    var code = result.Files["Sketch.cs"];
    Run(result.Files);

    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("global::Hawkynt.NativeForms.WinForms.Drawing.Bitmaps.Create(20, 10)"), code);
      Assert.That(code, Does.Contain("global::Hawkynt.NativeForms.WinForms.Drawing.Graphics.FromImage(bitmap)"), code);
      Assert.That(code, Does.Contain("new global::Hawkynt.NativeForms.WinForms.Drawing.CharacterRange(0, 2)"), code);
      Assert.That(code, Does.Not.Contain("WINFORMS_ORIGINAL"), code);
      Assert.That(result.Report.Items.Where(i => i.Item == "Offscreen" && i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty);
    });
  }

  /// <summary>A 2 × 2 image that gives its pixels back.</summary>
  private sealed class Picture : IImage {
    public int Width => 2;
    public int Height => 2;
    public void Dispose() { }
    public bool TryCopyPixels(Span<int> argb) {
      int[] pixels = [1, 2, 3, 4];
      pixels.CopyTo(argb);
      return true;
    }
  }

  [Test]
  public void Given_HatchTextureAndPathGradientBrushes_Then_TheyConvertAndFillWithPatterns() {
    var result = Convert(Brushed, designer: null);
    var code = result.Files["Sketch.cs"];
    var form = Run(result.Files);
    form.GetType().GetProperty("Picture")!.SetValue(form, new Picture());
    var surface = new Recording();

    form.GetType().GetMethod("Brushed")!.Invoke(form, [form, new PaintEventArgs(surface, new(0, 0, 200, 100))]);

    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("new global::Hawkynt.NativeForms.WinForms.Drawing.HatchBrush(global::Hawkynt.NativeForms.WinForms.Drawing.HatchStyle.DiagonalCross"), code);
      Assert.That(code, Does.Contain("new global::Hawkynt.NativeForms.WinForms.Drawing.PathGradientBrush(path)"), code);
      Assert.That(code, Does.Contain("global::Hawkynt.NativeForms.WinForms.Drawing.WrapMode.TileFlipXY"), code);
      Assert.That(result.Report.Items.Where(i => i.Item == "Brushed" && i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty);
      Assert.That(surface.Calls, Has.Count.EqualTo(3), string.Join("\n", surface.Calls));
      Assert.That(surface.Calls[0], Is.EqualTo("pattern 8x8 Tile 4"), "the hatch fills the rectangle's corners");
      Assert.That(surface.Calls[1], Does.StartWith("pattern 4").And.Contain("x2").And.Contain(" Clamp "), "the gradient over the ellipse's box");
      Assert.That(surface.Calls[2], Does.StartWith("pattern 2x2 TileFlipXY "), "the texture over the ellipse");
    });
  }

  private const string Shaded = """
    using System.Drawing;
    using System.Drawing.Drawing2D;
    using System.Windows.Forms;
    namespace Store;
    public partial class Sketch : Form {
      public void Shaded(object sender, PaintEventArgs e) {
        var bounds = new Rectangle(0, 0, 40, 20);
        using (var brush = new LinearGradientBrush(bounds, Color.White, Color.Navy, LinearGradientMode.Vertical)) {
          var blend = new Blend();
          blend.Factors = new float[] { 0f, 0.6f, 1f };
          blend.Positions = new float[] { 0f, 0.5f, 1f };
          brush.Blend = blend;
          e.Graphics.FillRectangle(brush, bounds);
        }
        using (var glass = new LinearGradientBrush(bounds, Color.Empty, Color.Empty, 0f)) {
          var colors = new ColorBlend(3);
          colors.Colors = new[] { Color.Red, Color.Lime, Color.Blue };
          colors.Positions = new[] { 0f, 0.5f, 1f };
          glass.InterpolationColors = colors;
          glass.SetSigmaBellShape(0.5f);
          glass.WrapMode = WrapMode.TileFlipXY;
          glass.RotateTransform(30);
          glass.ResetTransform();
          e.Graphics.FillEllipse(glass, bounds);
        }
      }
    }
    """;

  [Test]
  public void Given_ALinearGradientWithABlendOrSeveralColours_Then_ItConvertsAndFillsWithAPattern() {
    var result = Convert(Shaded, designer: null);
    var code = result.Files["Sketch.cs"];
    var form = Run(result.Files);
    var surface = new Recording();

    form.GetType().GetMethod("Shaded")!.Invoke(form, [form, new PaintEventArgs(surface, new(0, 0, 200, 100))]);

    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("new global::Hawkynt.NativeForms.WinForms.Drawing.Blend()"), code);
      Assert.That(code, Does.Contain("new global::Hawkynt.NativeForms.WinForms.Drawing.ColorBlend(3)"), code);
      Assert.That(code, Does.Not.Contain("WINFORMS_ORIGINAL"), code);
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty,
        string.Join("\n", result.Report.Items.Select(i => $"{i.Item}: {i.Detail}")));
      Assert.That(surface.Calls, Has.Count.EqualTo(2), string.Join("\n", surface.Calls));
      Assert.That(surface.Calls[0], Does.StartWith("pattern 40x20 Clamp "), "the shaped gradient over the rectangle");
      Assert.That(surface.Calls[1], Does.StartWith("pattern 40x20 Clamp "), "the bell over the ellipse's box");
    });
  }

  private const string Framed = """
    using System.Drawing;
    using System.Windows.Forms;
    namespace Store;
    public partial class Sketch : Form {
      public void Framed(object sender, PaintEventArgs e) {
        using (var frame = new Region(new Rectangle(0, 0, 30, 30))) {
          frame.Exclude(new Rectangle(5, 5, 20, 20));
          e.Graphics.FillRegion(Brushes.Red, frame);
          e.Graphics.Clip = frame;
        }
      }
    }
    """;

  [Test]
  public void Given_ARegionWithARectangleExcluded_Then_ItConvertsFillsTheFrameAndClipsWithTheHole() {
    var result = Convert(Framed, designer: null);
    var code = result.Files["Sketch.cs"];
    var form = Run(result.Files);
    var surface = new Recording();

    form.GetType().GetMethod("Framed")!.Invoke(form, [form, new PaintEventArgs(surface, new(0, 0, 200, 100))]);

    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("new global::Hawkynt.NativeForms.WinForms.Drawing.Region("), code);
      Assert.That(code, Does.Not.Contain("WINFORMS_ORIGINAL"), code);
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty,
        string.Join("\n", result.Report.Items.Select(i => $"{i.Item}: {i.Detail}")));
      Assert.That(surface.Calls.Count(c => c.StartsWith("fill ", StringComparison.Ordinal)), Is.EqualTo(4), string.Join("\n", surface.Calls));
    });
  }

  [Test]
  public void Given_PointsTransformedBetweenCoordinateSpaces_Then_TheyConvertAndMapThroughTheWorldTransform() {
    const string mapped = """
      using System.Drawing;
      using System.Drawing.Drawing2D;
      using System.Windows.Forms;
      namespace Store;
      public partial class Sketch : Form {
        public PointF Mapped;
        private void Mapping(object sender, PaintEventArgs e) {
          e.Graphics.TranslateTransform(10, 20);
          var points = new[] { new PointF(1, 2) };
          e.Graphics.TransformPoints(CoordinateSpace.Device, CoordinateSpace.World, points);
          Mapped = points[0];
        }
      }
      """;
    var result = Convert(mapped, designer: null);
    var code = result.Files["Sketch.cs"];
    var form = Run(result.Files);
    form.GetType().GetMethod("Mapping", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(form, [form, new PaintEventArgs(new Recording(), new(0, 0, 50, 50))]);

    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("global::Hawkynt.NativeForms.WinForms.Drawing.CoordinateSpace.Device"), code);
      Assert.That(code, Does.Not.Contain("WINFORMS_ORIGINAL"), code);
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty,
        string.Join("\n", result.Report.Items.Select(i => $"{i.Item}: {i.Detail}")));
      Assert.That(form.GetType().GetField("Mapped")!.GetValue(form), Is.EqualTo(new PointF(11, 22)));
    });
  }

  private const string Created = """
    using System.Drawing;
    using System.Windows.Forms;
    namespace Store;
    public partial class Sketch : Form {
      private readonly Panel canvas = new Panel();
      public int Measured() {
        using (Graphics g = CreateGraphics())
          return (int)g.MeasureString("abc", Font).Width;
      }
      public void Marker() {
        var g = canvas.CreateGraphics();
        g.DrawLine(Pens.Red, 0, 0, 5, 5);
        g.Dispose();
      }
    }
    """;

  [Test]
  public void Given_AParallelogramMatrix_Then_ItConvertsAndBuilds() {
    const string skew = """
      using System.Drawing;
      using System.Drawing.Drawing2D;
      using System.Windows.Forms;
      namespace Store;
      public partial class Sketch : Form {
        public void Skewed(object sender, PaintEventArgs e) {
          using (var matrix = new Matrix(new Rectangle(0, 0, 10, 10), new[] { new Point(0, 0), new Point(10, 0), new Point(5, 10) })) {
            e.Graphics.Transform = matrix;
            e.Graphics.FillRectangle(Brushes.Red, 0, 0, 10, 10);
          }
        }
      }
      """;
    var result = Convert(skew, designer: null);

    Run(result.Files);
    Assert.That(result.Files["Sketch.cs"], Does.Not.Contain("WINFORMS_ORIGINAL"), result.Files["Sketch.cs"]);
  }

  [Test]
  public void Given_InPlaceImageEdits_Then_TheyAssignTheEditedCopyAndBuild() {
    const string edits = """
      using System.Drawing;
      using System.Drawing.Imaging;
      using System.Windows.Forms;
      namespace Store;
      public partial class Sketch : Form {
        private Bitmap picture;
        public Image Picture { get; set; }
        public Image Turn(Image image) {
          image.RotateFlip(RotateFlipType.Rotate90FlipNone);
          Picture.RotateFlip(RotateFlipType.RotateNoneFlipY);
          return image;
        }
        public void Mirror() => Picture.RotateFlip(RotateFlipType.RotateNoneFlipX);
        public Bitmap Key(Bitmap bitmap) {
          bitmap.MakeTransparent(Color.Magenta);
          this.picture = bitmap;
          this.picture.MakeTransparent();
          var part = bitmap.Clone(new Rectangle(0, 0, 1, 1), PixelFormat.Format32bppArgb);
          part.SetResolution(96, 96);
          return (Bitmap)part.GetThumbnailImage(1, 1, null, System.IntPtr.Zero);
        }
      }
      """;
    var result = Convert(edits, designer: null);
    var code = result.Files["Sketch.cs"];
    var form = Run(result.Files);
    BackendRegistry.Clear();
    BackendRegistry.Register(new LoopBackend());
    object? turned;
    try {
      form.GetType().GetProperty("Picture")!.SetValue(form, new LoopImage(1, 2, [1, 2]));
      turned = form.GetType().GetMethod("Turn")!.Invoke(form, [new LoopImage(1, 2, [1, 2])]);
    } finally {
      BackendRegistry.Clear();
    }

    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("image = image.RotateFlipped("), code);
      Assert.That(code, Does.Contain("Picture = Picture.RotateFlipped(RotateFlipType.RotateNoneFlipY)").Or.Contain("Picture = Picture.RotateFlipped(global::Hawkynt.NativeForms.WinForms.Drawing.RotateFlipType.RotateNoneFlipY)"), code);
      Assert.That(code, Does.Contain("=> Picture = Picture.RotateFlipped("), code);
      Assert.That(code, Does.Contain("bitmap = bitmap.MadeTransparent("), code);
      Assert.That(code, Does.Contain("this.picture = this.picture.MadeTransparent()"), code);
      Assert.That(code, Does.Not.Contain("WINFORMS_ORIGINAL"), code);
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty,
        string.Join("\n", result.Report.Items.Select(i => $"{i.Item}: {i.Detail}")));
      Assert.That(((LoopImage)turned!).Pixels, Is.EqualTo(new[] { 2, 1 }), "a quarter turn of a column is a row, read bottom-up");
      Assert.That(((LoopImage)form.GetType().GetProperty("Picture")!.GetValue(form)!).Pixels, Is.EqualTo(new[] { 2, 1 }), "flipped vertically");
    });
  }

  [Test]
  public void Given_ImageEffects_Then_TheyRunInThePackageAndBuild() {
    const string effects = """
      using System.Drawing;
      using System.Drawing.Imaging;
      using System.Drawing.Imaging.Effects;
      using System.Windows.Forms;
      namespace Store;
      public partial class Sketch : Form {
        public Bitmap Negative(Bitmap bitmap) {
          using (var invert = new InvertEffect())
            bitmap.ApplyEffect(invert);
          return bitmap;
        }
        public Bitmap Left(Bitmap bitmap) {
          bitmap.ApplyEffect(new InvertEffect(), new Rectangle(0, 0, 1, 1));
          return bitmap;
        }
        public void Every(ColorMatrix matrix, byte[] table) {
          using var sheet = new Bitmap(4, 4);
          Effect[] all = [
            new BlurEffect(3, true), new SharpenEffect(3, 50), new BrightnessContrastEffect(10, 20), new ColorBalanceEffect(1, 2, 3),
            new LevelsEffect(100, 0, 0), new TintEffect(Color.Red, 50), new TintEffect(30, 50), new ColorMatrixEffect(matrix),
            new ColorLookupTableEffect(table, table, table, table), new GrayScaleEffect(), new SepiaEffect(), new VividEffect(),
            new ExposureCurveEffect(CurveChannel.All, 10), new DensityCurveEffect(CurveChannel.Red, 10), new ContrastCurveEffect(CurveChannel.Green, 10),
            new HighlightCurveEffect(CurveChannel.Blue, 10), new ShadowCurveEffect(CurveChannel.All, 10), new MidtoneCurveEffect(CurveChannel.All, 10),
            new WhiteSaturationCurveEffect(CurveChannel.All, 200), new BlackSaturationCurveEffect(CurveChannel.All, 10),
          ];
          foreach (var effect in all)
            sheet.ApplyEffect(effect);
        }
      }
      """;
    var result = Convert(effects, designer: null);
    var code = result.Files["Sketch.cs"];
    var form = Run(result.Files);
    BackendRegistry.Clear();
    BackendRegistry.Register(new LoopBackend());
    object? negative, left;
    try {
      negative = form.GetType().GetMethod("Negative")!.Invoke(form, [new LoopImage(2, 1, [unchecked((int)0xFF102030), unchecked((int)0xFFFFFFFF)])]);
      left = form.GetType().GetMethod("Left")!.Invoke(form, [new LoopImage(2, 1, [unchecked((int)0xFF102030), unchecked((int)0xFFFFFFFF)])]);
    } finally {
      BackendRegistry.Clear();
    }

    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("bitmap = bitmap.WithEffect(invert)"), code);
      Assert.That(code, Does.Contain("sheet.ApplyEffect(effect)"), code);
      Assert.That(code, Does.Not.Contain("WINFORMS_ORIGINAL"), code);
      Assert.That(code, Does.Not.Contain("System.Drawing.Imaging"), code);
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty,
        string.Join("\n", result.Report.Items.Select(i => $"{i.Item}: {i.Detail}")));
      Assert.That(((LoopImage)negative!).Pixels, Is.EqualTo(new[] { unchecked((int)0xFFEFDFCF), unchecked((int)0xFF000000) }));
      Assert.That(((LoopImage)left!).Pixels, Is.EqualTo(new[] { unchecked((int)0xFFEFDFCF), unchecked((int)0xFFFFFFFF) }), "only the area");
    });
  }

  [Test]
  public void Given_PalettesAndFormatConversions_Then_TheyConvertBuildAndRun() {
    const string palettes = """
      using System.Drawing;
      using System.Drawing.Imaging;
      using System.Windows.Forms;
      namespace Store;
      public partial class Sketch : Form {
        public Bitmap Indexed(Bitmap bitmap) {
          bitmap.ConvertFormat(PixelFormat.Format8bppIndexed);
          return bitmap;
        }
        public Bitmap Blue(Bitmap bitmap) {
          ColorPalette palette = bitmap.Palette;
          for (int i = 0; i < palette.Entries.Length; i++)
            palette.Entries[i] = Color.FromArgb(0, 0, palette.Entries[i].R);
          bitmap.Palette = palette;
          return bitmap;
        }
        public Bitmap Dithered(Bitmap bitmap) {
          bitmap.ConvertFormat(PixelFormat.Format4bppIndexed, DitherType.Ordered8x8, PaletteType.FixedHalftone8, new ColorPalette(PaletteType.FixedHalftone8), 50f);
          return bitmap;
        }
        public ColorPalette Every(ImageAttributes attributes, Bitmap bitmap) {
          using var sheet = new Bitmap(4, 4, PixelFormat.Format8bppIndexed);
          sheet.ConvertFormat(PixelFormat.Format1bppIndexed, DitherType.Solid, PaletteType.FixedBlackAndWhite, new ColorPalette(PaletteType.FixedBlackAndWhite), 0);
          sheet.Palette = new ColorPalette(Color.Red, Color.Blue);
          var best = ColorPalette.CreateOptimalPalette(16, false, bitmap);
          attributes.GetAdjustedPalette(best, ColorAdjustType.Bitmap);
          return (best.Flags & (int)PaletteFlags.HasAlpha) == 0 ? sheet.Palette : best;
        }
      }
      """;
    var result = Convert(palettes, designer: null);
    var code = result.Files["Sketch.cs"];
    var form = Run(result.Files);
    BackendRegistry.Clear();
    BackendRegistry.Register(new LoopBackend());
    object? indexed, blue, dithered;
    try {
      object? Call(string name, object? image) => form.GetType().GetMethod(name)!.Invoke(form, [image]);
      IImage Two() => new LoopImage(2, 1, [unchecked((int)0xFFFF0000), unchecked((int)0xFF00FF00)]);
      indexed = Call("Indexed", Two());
      blue = Call("Blue", indexed);
      dithered = Call("Dithered", Two());
    } finally {
      BackendRegistry.Clear();
    }

    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("bitmap = bitmap.WithPalette(palette)"), code);
      Assert.That(code, Does.Contain("bitmap = bitmap.WithFormat("), code);
      Assert.That(code, Does.Contain("sheet.ConvertFormat("), code);
      Assert.That(code, Does.Not.Contain("WINFORMS_ORIGINAL"), code);
      Assert.That(code, Does.Not.Contain("System.Drawing.Imaging"), code);
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty,
        string.Join("\n", result.Report.Items.Select(i => $"{i.Item}: {i.Detail}")));
      Assert.That(((LoopImage)indexed!).Pixels, Is.EqualTo(new[] { unchecked((int)0xFFFF0000), unchecked((int)0xFF00FF00) }));
      Assert.That(((LoopImage)blue!).Pixels, Is.EqualTo(new[] { unchecked((int)0xFF0000FF), unchecked((int)0xFF000000) }));
      Assert.That(((LoopImage)dithered!).Pixels, Is.EqualTo(new[] { unchecked((int)0xFFFF0000), unchecked((int)0xFF00FF00) }));
    });
  }

  [Test]
  public void Given_AnInPlaceEditOnAnImageTheCodeCannotAssign_Then_TheMethodIsKept() {
    const string edits = """
      using System.Drawing;
      using System.Windows.Forms;
      namespace Store;
      public partial class Sketch : Form {
        public Image Make() => null;
        public void Turn() => Make().RotateFlip(RotateFlipType.Rotate90FlipNone);
      }
      """;
    var result = Convert(edits, designer: null);

    Assert.That(result.Files["Sketch.cs"], Does.Contain("#if WINFORMS_ORIGINAL"));
  }

  [Test]
  public void Given_SystemFonts_Then_TheyReadTheThemesFontInAndOutsideDrawingCode() {
    const string fonts = """
      using System.Drawing;
      using System.Windows.Forms;
      namespace Store;
      public partial class Sketch : Form {
        public void UseMenuFont() => Font = SystemFonts.MenuFont;
        public void Caption(object sender, PaintEventArgs e) => e.Graphics.DrawString("x", SystemFonts.CaptionFont, Brushes.Black, 0, 0);
        public bool Known(string name) => SystemFonts.GetFontByName(name) != null;
      }
      """;
    var result = Convert(fonts, designer: null);
    var code = result.Files["Sketch.cs"];
    Run(result.Files);

    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("global::Hawkynt.NativeForms.WinForms.Drawing.SystemFonts.MenuFont"), code);
      Assert.That(code, Does.Not.Contain("WINFORMS_ORIGINAL"), code);
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty,
        string.Join("\n", result.Report.Items.Select(i => $"{i.Item}: {i.Detail}")));
    });
  }

  [Test]
  public void Given_APaintHandlerThatBuffersByHand_Then_ItConvertsAndRendersTheBufferOntoTheSurface() {
    const string buffered = """
      using System.Drawing;
      using System.Windows.Forms;
      namespace Store;
      public partial class Sketch : Form {
        public void Frame(object sender, PaintEventArgs e) {
          using (var buffer = BufferedGraphicsManager.Current.Allocate(e.Graphics, new Rectangle(0, 0, 4, 4))) {
            buffer.Graphics.Clear(Color.White);
            buffer.Graphics.FillRectangle(Brushes.Red, 1, 1, 2, 2);
            buffer.Render(e.Graphics);
          }
        }
      }
      """;
    var result = Convert(buffered, designer: null);
    var code = result.Files["Sketch.cs"];
    var form = Run(result.Files);
    var surface = new Recording();
    BackendRegistry.Clear();
    BackendRegistry.Register(new LoopBackend());
    try {
      form.GetType().GetMethod("Frame")!.Invoke(form, [form, new PaintEventArgs(surface, new(0, 0, 200, 100))]);
    } finally {
      BackendRegistry.Clear();
    }

    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("global::Hawkynt.NativeForms.WinForms.Drawing.BufferedGraphicsManager.Current.Allocate("), code);
      Assert.That(code, Does.Not.Contain("WINFORMS_ORIGINAL"), code);
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty,
        string.Join("\n", result.Report.Items.Select(i => $"{i.Item}: {i.Detail}")));
      Assert.That(surface.Images, Has.Count.EqualTo(1), "the buffer is drawn onto the paint surface once");
    });
  }

  [Test]
  public void Given_CreateGraphics_Then_TheControlsGraphicsIsWrappedInThePackagesGraphicsAndBuilds() {
    var result = Convert(Created, designer: null);
    var code = result.Files["Sketch.cs"];
    var form = Run(result.Files);

    form.GetType().GetMethod("Marker")!.Invoke(form, []);

    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("Graphics g = new global::Hawkynt.NativeForms.WinForms.Drawing.Graphics(CreateGraphics())"), code);
      Assert.That(code, Does.Contain("var g = new global::Hawkynt.NativeForms.WinForms.Drawing.Graphics(canvas.CreateGraphics());"), code);
      Assert.That(code, Does.Not.Contain("WINFORMS_ORIGINAL"), code);
      Assert.That(result.Report.Items.Where(i => i.Item is "Measured" or "Marker" && i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty,
        string.Join("\n", result.Report.Items.Select(i => $"{i.Item}: {i.Detail}")));
    });
  }

  private const string Recoloured = """
    using System.Drawing;
    using System.Drawing.Imaging;
    using System.Windows.Forms;
    namespace Store;
    public partial class Sketch : Form {
      public Image Picture { get; set; }
      public void Recolour(object sender, PaintEventArgs e) {
        var map = new ColorMap[1];
        map[0] = new ColorMap();
        map[0].OldColor = Color.Red;
        map[0].NewColor = Color.Blue;
        using (var attributes = new ImageAttributes()) {
          attributes.SetRemapTable(map, ColorAdjustType.Bitmap);
          attributes.SetColorMatrix(new ColorMatrix { Matrix33 = 1f });
          e.Graphics.DrawImage(Picture, new Rectangle(0, 0, 2, 1), 0, 0, Picture.Width, Picture.Height, GraphicsUnit.Pixel, attributes);
        }
      }
    }
    """;

  [Test]
  public void Given_ImageAttributesWithARemapTable_Then_TheyConvertAndDrawTheImageRecoloured() {
    var result = Convert(Recoloured, designer: null);
    var code = result.Files["Sketch.cs"];
    var form = Run(result.Files);
    var surface = new Recording();
    BackendRegistry.Clear();
    BackendRegistry.Register(new LoopBackend());
    try {
      form.GetType().GetProperty("Picture")!.SetValue(form, new LoopImage(2, 1, [System.Drawing.Color.Red.ToArgb(), System.Drawing.Color.Lime.ToArgb()]));
      form.GetType().GetMethod("Recolour")!.Invoke(form, [form, new PaintEventArgs(surface, new(0, 0, 200, 100))]);
    } finally {
      BackendRegistry.Clear();
    }

    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("new global::Hawkynt.NativeForms.WinForms.Drawing.ImageAttributes()"), code);
      Assert.That(code, Does.Contain("global::Hawkynt.NativeForms.WinForms.Drawing.ColorAdjustType.Bitmap"), code);
      Assert.That(code, Does.Not.Contain("System.Drawing.Imaging"), "every imaging name is written in full");
      Assert.That(code, Does.Not.Contain("WINFORMS_ORIGINAL"), code);
      Assert.That(result.Report.Items.Where(i => i.Item == "Recolour" && i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty);
      Assert.That(((LoopImage)surface.Images.Single()).Pixels, Is.EqualTo(new[] { System.Drawing.Color.Blue.ToArgb(), System.Drawing.Color.Lime.ToArgb() }));
    });
  }

  [Test]
  public void Given_ACmykOutputChannel_Then_TheMethodIsKeptAndTheMemberNamed() {
    const string cmyk = """
      using System.Drawing;
      using System.Drawing.Imaging;
      using System.Windows.Forms;
      namespace Store;
      public partial class Sketch : Form {
        public Image Picture { get; set; }
        public void Separate(object sender, PaintEventArgs e) {
          var attributes = new ImageAttributes();
          attributes.SetOutputChannel(ColorChannelFlag.ColorChannelC);
          e.Graphics.DrawImage(Picture, new Rectangle(0, 0, 2, 1), 0, 0, 2, 1, GraphicsUnit.Pixel, attributes);
        }
      }
      """;
    var result = Convert(cmyk, designer: null);

    Assert.Multiple(() => {
      Assert.That(result.Files["Sketch.cs"], Does.Contain("#if WINFORMS_ORIGINAL"));
      Assert.That(result.Report.Items.Single(i => i.Item == "Separate").Detail, Does.Contain("ImageAttributes.SetOutputChannel"));
    });
  }

  private const string Fonts = """
    using System.Drawing;
    using System.Windows.Forms;
    namespace Store;
    public partial class Sketch : Form {
      public int Lines(int count) => Font.Height * count;
      public string Describe() {
        var font = new Font("Sans", 9f, FontStyle.Bold);
        var clone = (Font)font.Clone();
        font.Dispose();
        return clone.Name + (clone.Bold ? " bold " : " ") + clone.Size + (clone.Italic || clone.Underline || clone.Strikeout ? "" : " plain");
      }
      public void Caption(object sender, PaintEventArgs e) {
        e.Graphics.DrawString("x", Font, Brushes.Black, 0, Font.GetHeight(e.Graphics));
      }
    }
    """;

  [Test]
  public void Given_GdiPlusFontMembers_Then_TheyReadThroughThePackageAndBuild() {
    var result = Convert(Fonts, designer: null);
    var code = result.Files["Sketch.cs"];
    var form = Run(result.Files);

    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("using Hawkynt.NativeForms.WinForms;"), code);
      Assert.That(code, Does.Contain("Font.Height * count"), code);
      Assert.That(code, Does.Not.Contain("WINFORMS_ORIGINAL"), code);
      Assert.That(result.UsesCompat, Is.True, "the project needs the package");
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty,
        string.Join("\n", result.Report.Items.Select(i => $"{i.Item}: {i.Detail}")));
      Assert.That(form.GetType().GetMethod("Describe")!.Invoke(form, []), Is.EqualTo("Sans bold 9 plain"));
      Assert.That(form.GetType().GetMethod("Lines")!.Invoke(form, [2]), Is.GreaterThan(0));
    });
  }

  private const string Pictures = """
    using System.Drawing;
    using System.IO;
    using System.Windows.Forms;
    namespace Store;
    public partial class Sketch : Form {
      public Image Load(string path) => Image.FromFile(path);
      public Bitmap Open(string path) => new Bitmap(path);
      public Image Read(Stream stream) => new Bitmap(stream);
      public Color Corner(Bitmap picture) => picture.GetPixel(0, 0);
      public Image Copy(Image picture) => (Image)picture.Clone();
      public Bitmap Editable(Image picture) {
        var copy = new Bitmap(picture, picture.Width * 2, picture.Height);
        copy.SetPixel(0, 0, Color.Red);
        return copy;
      }
    }
    """;

  [Test]
  public void Given_GdiPlusImageMembers_Then_TheyLoadCopyAndReadThroughThePackageAndBuild() {
    var result = Convert(Pictures, designer: null);
    var code = result.Files["Sketch.cs"];
    Run(result.Files);

    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("using Hawkynt.NativeForms.WinForms;"), code);
      Assert.That(code, Does.Contain("global::Hawkynt.NativeForms.WinForms.Drawing.Bitmaps.FromFile(path)"), code);
      Assert.That(code, Does.Contain("global::Hawkynt.NativeForms.WinForms.Drawing.Bitmaps.FromStream(stream)"), code);
      Assert.That(code, Does.Contain("global::Hawkynt.NativeForms.WinForms.Drawing.Bitmaps.Create(picture, picture.Width * 2, picture.Height)"), code);
      Assert.That(code, Does.Not.Contain("WINFORMS_ORIGINAL"), code);
      Assert.That(result.UsesCompat, Is.True);
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty,
        string.Join("\n", result.Report.Items.Select(i => $"{i.Item}: {i.Detail}")));
    });
  }

  private const string Families = """
    using System.Drawing;
    using System.Drawing.Text;
    using System.Windows.Forms;
    namespace Store;
    public partial class Sketch : Form {
      public string Faces() {
        var mono = new Font(FontFamily.GenericMonospace, 10f);
        var family = new FontFamily("Sans");
        var heading = new Font(family, 12f, FontStyle.Bold, GraphicsUnit.Point);
        var serif = new FontFamily(GenericFontFamilies.Serif);
        return Font.FontFamily.Name + "|" + heading.FontFamily.Name + "|" + mono.Size + "|" + family.IsStyleAvailable(FontStyle.Italic) + "|" + (serif.Name.Length > 0);
      }
    }
    """;

  [Test]
  public void Given_GdiPlusFontFamilies_Then_TheyConvertBuildAndNameTheFonts() {
    var result = Convert(Families, designer: null);
    var code = result.Files["Sketch.cs"];
    var form = Run(result.Files);

    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("new global::Hawkynt.NativeForms.WinForms.Drawing.FontFamily(\"Sans\")"), code);
      Assert.That(code, Does.Contain("global::Hawkynt.NativeForms.WinForms.Drawing.GenericFontFamilies.Serif"), code);
      Assert.That(code, Does.Not.Contain("System.Drawing.Text"), code);
      Assert.That(code, Does.Not.Contain("WINFORMS_ORIGINAL"), code);
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty,
        string.Join("\n", result.Report.Items.Select(i => $"{i.Item}: {i.Detail}")));
      Assert.That(form.GetType().GetMethod("Faces")!.Invoke(form, []), Does.EndWith("|Sans|10|True|True"));
    });
  }

  [Test]
  public void Given_AnImageAnimatorThatRepaintsOnEachFrame_Then_ItConvertsAndBuilds() {
    const string animated = """
      using System;
      using System.Drawing;
      using System.Windows.Forms;
      namespace Store;
      public partial class Sketch : Form {
        private Image picture;
        public bool Start(Image image) {
          picture = image;
          if (!ImageAnimator.CanAnimate(picture))
            return false;
          ImageAnimator.Animate(picture, OnFrameChanged);
          return true;
        }
        public void Stop() => ImageAnimator.StopAnimate(picture, OnFrameChanged);
        private void OnFrameChanged(object sender, EventArgs e) => Invalidate();
        private void Draw(object sender, PaintEventArgs e) {
          ImageAnimator.UpdateFrames(picture);
          e.Graphics.DrawImage(picture, 0, 0);
        }
      }
      """;
    var result = Convert(animated, designer: null);
    var code = result.Files["Sketch.cs"];
    var form = Run(result.Files);

    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("global::Hawkynt.NativeForms.WinForms.Drawing.ImageAnimator.Animate(picture, OnFrameChanged)"), code);
      Assert.That(code, Does.Not.Contain("WINFORMS_ORIGINAL"), code);
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty,
        string.Join("\n", result.Report.Items.Select(i => $"{i.Item}: {i.Detail}")));
      Assert.That(form.GetType().GetMethod("Start")!.Invoke(form, [new LoopImage(2, 2, new int[4])]), Is.False, "a still image cannot animate");
    });
  }

  [Test]
  public void Given_LockBitsOnABitmap_Then_ItConvertsBuildsAndWritesThePixels() {
    const string locking = """
      using System.Drawing;
      using System.Drawing.Imaging;
      using System.Runtime.InteropServices;
      using System.Windows.Forms;
      namespace Store;
      public partial class Sketch : Form {
        public Bitmap Fill(int argb) {
          var bitmap = new Bitmap(2, 1, PixelFormat.Format32bppArgb);
          var data = bitmap.LockBits(new Rectangle(0, 0, bitmap.Width, bitmap.Height), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
          Marshal.Copy(new[] { argb, argb }, 0, data.Scan0, data.Stride / 4 * data.Height);
          bitmap.UnlockBits(data);
          return bitmap;
        }
        public int Depth(Image image) => Image.GetPixelFormatSize(image.PixelFormat);
      }
      """;
    var result = Convert(locking, designer: null);
    var code = result.Files["Sketch.cs"];
    Run(result.Files);

    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("global::Hawkynt.NativeForms.WinForms.Drawing.Bitmaps.Create(2, 1, global::Hawkynt.NativeForms.WinForms.Drawing.PixelFormat.Format32bppArgb)"), code);
      Assert.That(code, Does.Contain("global::Hawkynt.NativeForms.WinForms.Drawing.ImageLockMode.WriteOnly"), code);
      Assert.That(code, Does.Not.Contain("WINFORMS_ORIGINAL"), code);
      Assert.That(result.UsesCompat, Is.True);
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty,
        string.Join("\n", result.Report.Items.Select(i => $"{i.Item}: {i.Detail}")));
    });
  }

  [Test]
  public void Given_ABitmapMadeForAGraphics_Then_ItBecomesAnOffScreenBitmapAndBuilds() {
    const string matching = """
      using System.Drawing;
      using System.Windows.Forms;
      namespace Store;
      public partial class Sketch : Form {
        private Bitmap cache;
        private void Cached(object sender, PaintEventArgs e) {
          cache = new Bitmap(4, 3, e.Graphics);
          using (var g = Graphics.FromImage(cache))
            g.Clear(Color.Red);
          e.Graphics.DrawImage(cache, 0, 0);
        }
      }
      """;
    var result = Convert(matching, designer: null);
    var code = result.Files["Sketch.cs"];
    Run(result.Files);

    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("global::Hawkynt.NativeForms.WinForms.Drawing.Bitmaps.Create(4, 3, __graphics)"), code);
      Assert.That(code, Does.Not.Contain("WINFORMS_ORIGINAL"), code);
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty,
        string.Join("\n", result.Report.Items.Select(i => $"{i.Item}: {i.Detail}")));
    });
  }

  [Test]
  public void Given_ImageSave_Then_ItConvertsBuildsAndWritesTheFile() {
    const string saving = """
      using System.Drawing;
      using System.Drawing.Imaging;
      using System.IO;
      using System.Windows.Forms;
      namespace Store;
      public partial class Sketch : Form {
        public void Export(Image image, string path) {
          image.Save(path);
          image.Save(Path.ChangeExtension(path, ".bmp"), ImageFormat.Bmp);
        }
        public string Kind(Image image) => image.RawFormat.Equals(ImageFormat.MemoryBmp) ? "memory" : ImageFormat.Png.ToString();
        public void Keep(Icon icon, Stream stream) => icon.Save(stream);
      }
      """;
    var result = Convert(saving, designer: null);
    var code = result.Files["Sketch.cs"];
    var form = Run(result.Files);
    var path = Path.Combine(TestContext.CurrentContext.WorkDirectory, "nativeforms-save-" + Guid.NewGuid().ToString("N") + ".png");
    BackendRegistry.Clear();
    BackendRegistry.Register(new LoopBackend());
    try {
      form.GetType().GetMethod("Export")!.Invoke(form, [new LoopImage(1, 1, [System.Drawing.Color.Red.ToArgb()]), path]);
    } finally {
      BackendRegistry.Clear();
    }

    try {
      Assert.Multiple(() => {
        Assert.That(code, Does.Contain("global::Hawkynt.NativeForms.WinForms.Drawing.ImageFormat.Bmp"), code);
        Assert.That(code, Does.Not.Contain("WINFORMS_ORIGINAL"), code);
        Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty,
          string.Join("\n", result.Report.Items.Select(i => $"{i.Item}: {i.Detail}")));
        Assert.That(ImageDecoder.Decode(File.ReadAllBytes(path)).Frames[0].Argb, Is.EqualTo(new[] { System.Drawing.Color.Red.ToArgb() }));
        Assert.That(File.Exists(Path.ChangeExtension(path, ".bmp")), Is.True);
      });
    } finally {
      File.Delete(path);
      File.Delete(Path.ChangeExtension(path, ".bmp"));
    }
  }

  [Test]
  public void Given_ALabelThatDrawsItsImageItself_Then_DrawImageGetsTheToolkitsSurfaceAndDraws() {
    // Label.DrawImage is protected and not virtual in Windows Forms: a derived label calls it, none overrides it.
    const string source = """
      using System.Drawing;
      using System.Windows.Forms;
      namespace Store;
      public class FramedLabel : Label {
        protected override void OnPaint(PaintEventArgs e) => DrawImage(e.Graphics, Image, ClientRectangle, ContentAlignment.TopLeft);
        public void Frame(Graphics g, Rectangle r) {
          this.DrawImage(g, Image, r, ContentAlignment.MiddleCenter);
          base.DrawImage(g, Image, r, ContentAlignment.BottomRight);
        }
      }
      public partial class Sketch : Form {
        public Image Draw() {
          var red = new Bitmap(4, 4);
          using (var g = Graphics.FromImage(red)) g.Clear(Color.Red);
          var canvas = new Bitmap(40, 40);
          using (var g = Graphics.FromImage(canvas)) new FramedLabel { Image = red }.Frame(g, new Rectangle(0, 0, 40, 40));
          return canvas;
        }
      }
      """;
    var result = Convert(source, designer: null);
    var code = result.Files["Sketch.cs"];

    Assert.That(code, Does.Contain("DrawImage(e.Graphics, Image").And.Contain("this.DrawImage(g.Surface, Image").And.Contain("base.DrawImage(g.Surface, Image").And.Not.Contain("WINFORMS_ORIGINAL"), code);
    BackendRegistry.Clear();
    BackendRegistry.Register(new LoopBackend());
    try {
      var form = Run(result.Files);
      var canvas = (LoopBitmap)form.GetType().GetMethod("Draw")!.Invoke(form, null)!;
      // Centred in 40 x 40, then four pixels in from the bottom right corner, as CalcImageRenderBounds places them.
      Assert.That(canvas.Images, Is.EqualTo(new[] { new Rectangle(18, 18, 4, 4), new Rectangle(32, 32, 4, 4) }));
    } finally {
      BackendRegistry.Clear();
    }
  }

  [Test]
  public void Given_CustomCapsOutlinesWarpsAndRegionData_Then_TheyConvertBuildAndRun() {
    const string outlining = """
      using System.Drawing;
      using System.Drawing.Drawing2D;
      using System.Windows.Forms;
      namespace Store;
      public partial class Sketch : Form {
        protected override void OnPaint(PaintEventArgs e) {
          base.OnPaint(e);
          using (var cap = new AdjustableArrowCap(4, 6, true) { MiddleInset = 1 })
          using (var pen = new Pen(Color.Red, 2) { CustomEndCap = cap, StartCap = LineCap.RoundAnchor })
            e.Graphics.DrawLine(pen, 10, 30, 90, 30);
          using (var pen = new Pen(Color.Blue, 8) { CompoundArray = new float[] { 0f, 0.25f, 0.75f, 1f } })
            e.Graphics.DrawRectangle(pen, 20, 20, 40, 40);
          e.Graphics.Flush(FlushIntention.Sync);
        }
        public string Outline() {
          using (var path = new GraphicsPath()) {
            path.AddLine(0, 0, 40, 0);
            path.SetMarkers();
            path.AddEllipse(0, 0, 20, 20);
            string parts = "";
            using (var iterator = new GraphicsPathIterator(path)) {
              int start, end;
              bool closed;
              while (iterator.NextSubpath(out start, out end, out closed) > 0)
                parts += start + "-" + end + (closed ? "c " : " ");
              parts += iterator.HasCurve() + " ";
            }
            path.ClearMarkers();
            path.Widen(new Pen(Color.Black, 2));
            path.Warp(new[] { new PointF(0, 0), new PointF(200, 0), new PointF(0, 200) }, new RectangleF(0, 0, 100, 100), null, WarpMode.Bilinear);
            return parts + path.GetBounds(new Matrix(), Pens.Black).Width.ToString("0");
          }
        }
        public bool SameRegion(Graphics g) {
          using (var region = new Region(new Rectangle(0, 0, 10, 10))) {
            region.Exclude(new Rectangle(2, 2, 3, 3));
            RegionData data = region.GetRegionData();
            using (var again = new Region(data))
              return data.Data.Length == 60 && again.Equals(region, g) && !again.Equals(new Region(), g);
          }
        }
        public CustomLineCap Cap() {
          using (var figure = new GraphicsPath()) {
            figure.AddLines(new[] { new Point(-3, -2), new Point(0, 3), new Point(3, -2) });
            var cap = new CustomLineCap(null, figure, LineCap.Round, 1f) { StrokeJoin = LineJoin.Round, WidthScale = 0.5f };
            cap.SetStrokeCaps(LineCap.Round, LineCap.Round);
            return cap;
          }
        }
      }
      """;
    var result = Convert(outlining, designer: null);
    var code = result.Files["Sketch.cs"];
    var form = Run(result.Files);
    using var g = new Hawkynt.NativeForms.WinForms.Drawing.Graphics(new Recording());
    Assert.Multiple(() => {
      Assert.That(code, Does.Not.Contain("WINFORMS_ORIGINAL"), code);
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty,
        string.Join("\n", result.Report.Items.Select(i => $"{i.Item}: {i.Detail}")));
      Assert.That(form.GetType().GetMethod("Outline")!.Invoke(form, []), Is.EqualTo("0-1 2-14c True 96"));
      Assert.That(form.GetType().GetMethod("SameRegion")!.Invoke(form, [g]), Is.True);
      Assert.That(form.GetType().GetMethod("Cap")!.Invoke(form, []), Has.Property("BaseInset").EqualTo(1));
    });
  }

  [Test]
  public void Given_TextInAPathTabStopsAndFaceMetrics_Then_TheyConvertBuildAndRun() {
    const string outlined = """
      using System.Drawing;
      using System.Drawing.Drawing2D;
      using System.Windows.Forms;
      namespace Store;
      public partial class Sketch : Form {
        protected override void OnPaint(PaintEventArgs e) {
          base.OnPaint(e);
          using (var path = new GraphicsPath())
          using (var format = new StringFormat { Alignment = StringAlignment.Center }) {
            path.AddString("Title", Font.FontFamily, (int)FontStyle.Bold, 32f, ClientRectangle, format);
            e.Graphics.DrawPath(Pens.Black, path);
            e.Graphics.FillPath(Brushes.White, path);
          }
        }
        public int Points(string text) {
          using (var family = new FontFamily("Arial"))
          using (var path = new GraphicsPath()) {
            path.AddString(text, family, (int)FontStyle.Regular, 20f, new PointF(0, 0), StringFormat.GenericTypographic);
            path.AddString(text, family, 0, 20f, new Point(0, 0), null);
            return path.PointCount;
          }
        }
        public string Stops() {
          using (var format = new StringFormat()) {
            format.SetTabStops(10f, new float[] { 20f, 30f });
            float first;
            float[] stops = format.GetTabStops(out first);
            return first + ":" + stops.Length;
          }
        }
        public bool Metrics() {
          FontFamily family = Font.FontFamily;
          return family.GetCellAscent(FontStyle.Regular) + family.GetCellDescent(FontStyle.Regular) <= family.GetLineSpacing(FontStyle.Regular) + family.GetEmHeight(FontStyle.Regular);
        }
      }
      """;
    var result = Convert(outlined, designer: null);
    var code = result.Files["Sketch.cs"];
    var form = Run(result.Files);
    Assert.Multiple(() => {
      Assert.That(code, Does.Not.Contain("WINFORMS_ORIGINAL"), code);
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty,
        string.Join("\n", result.Report.Items.Select(i => $"{i.Item}: {i.Detail}")));
      Assert.That(form.GetType().GetMethod("Points")!.Invoke(form, [""]), Is.Zero);
      Assert.That(form.GetType().GetMethod("Stops")!.Invoke(form, []), Is.EqualTo("10:2"));
      Assert.That(form.GetType().GetMethod("Metrics")!.Invoke(form, []), Is.True);
    });
  }

  [Test]
  public void Given_FontsOfTheApplicationAndThePlatform_Then_TheyConvertBuildAndRun() {
    const string drawing = """
      using System;
      using System.Drawing;
      using System.Drawing.Text;
      using System.IO;
      using System.Linq;
      using System.Runtime.InteropServices;
      using System.Windows.Forms;
      namespace Store;
      public partial class Sketch : Form {
        private readonly PrivateFontCollection fonts = new PrivateFontCollection();
        private readonly ComboBox names = new ComboBox();
        public string Load(string path) {
          byte[] data = File.ReadAllBytes(path);
          IntPtr memory = Marshal.AllocCoTaskMem(data.Length);
          Marshal.Copy(data, 0, memory, data.Length);
          fonts.AddMemoryFont(memory, data.Length);
          Marshal.FreeCoTaskMem(memory);
          fonts.AddFontFile(path);
          names.Font = new Font(fonts.Families[0], 12f, FontStyle.Bold);
          using (var family = new FontFamily("NativeForms Shapes", fonts))
            return names.Font.Name + "/" + fonts.Families.Length + "/" + family.GetName(0);
        }
        public string List() {
          using (InstalledFontCollection installed = new InstalledFontCollection()) {
            FontCollection all = installed;
            foreach (FontFamily family in all.Families)
              if (family.IsStyleAvailable(FontStyle.Regular))
                names.Items.Add(family.Name);
          }
          return names.Items.Count + "/" + FontFamily.Families.Count() + "/" + FontFamily.Families.Any(f => f.Name == "Arial");
        }
        protected override void OnPaint(PaintEventArgs e) {
          base.OnPaint(e);
          e.Graphics.DrawString(FontFamily.GetFamilies(e.Graphics)[0].Name, names.Font, Brushes.Black, 0, 0);
        }
      }
      """;
    var result = Convert(drawing, designer: null);
    var code = result.Files["Sketch.cs"];
    var form = Run(result.Files);
    Assert.Multiple(() => {
      Assert.That(code, Does.Not.Contain("WINFORMS_ORIGINAL"), code);
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty,
        string.Join("\n", result.Report.Items.Select(i => $"{i.Item}: {i.Detail}")));
    });

    BackendRegistry.Clear();
    BackendRegistry.Register(new LoopBackend());
    try {
      var path = Path.Combine(TestContext.CurrentContext.TestDirectory, "shapes.ttf");
      Assert.That(form.GetType().GetMethod("Load")!.Invoke(form, [path]), Is.EqualTo("NativeForms Shapes/1/NativeForms Shapes"));
      Assert.That(form.GetType().GetMethod("List")!.Invoke(form, []), Is.EqualTo("2/2/True"));
    } finally {
      BackendRegistry.Clear();
    }
  }

  [Test]
  public void Given_ConvertersAndPixelsInMemory_Then_TheyConvertBuildAndRun() {
    const string drawing = """
      using System;
      using System.ComponentModel;
      using System.Drawing;
      using System.Drawing.Imaging;
      using System.Runtime.InteropServices;
      using System.Windows.Forms;
      namespace Store;
      public sealed class DirectBitmap : IDisposable {
        public Bitmap Bitmap { get; private set; }
        public Int32[] Bits { get; private set; }
        private GCHandle BitsHandle;
        public DirectBitmap(int width, int height) {
          Bits = new Int32[width * height];
          BitsHandle = GCHandle.Alloc(Bits, GCHandleType.Pinned);
          Bitmap = new Bitmap(width, height, width * 4, PixelFormat.Format32bppPArgb, BitsHandle.AddrOfPinnedObject());
        }
        public void Dispose() { Bitmap.Dispose(); BitsHandle.Free(); }
      }
      public partial class Sketch : Form {
        private Image logo;
        private readonly TypeConverter images = TypeDescriptor.GetConverter(typeof(Bitmap));
        public void Load() {
          logo = new Bitmap(typeof(Sketch), "logo.png");
          Icon = new Icon(GetType(), "app.ico");
        }
        public string Fonts(string text) {
          var converter = new FontConverter();
          Font font = (Font)converter.ConvertFromInvariantString(text);
          Font again = (Font)TypeDescriptor.GetConverter(typeof(Font)).ConvertFromInvariantString(text);
          string unit = new FontConverter.FontUnitConverter().ConvertToInvariantString(GraphicsUnit.Point);
          string name = (string)new FontConverter.FontNameConverter().ConvertFrom("ari");
          return TypeDescriptor.GetConverter(font).ConvertToInvariantString(font) + "/" + again.Size.ToString(System.Globalization.CultureInfo.InvariantCulture) + "/" + unit + "/" + name;
        }
        public string Pictures() {
          using (var direct = new DirectBitmap(2, 1)) {
            direct.Bits[1] = unchecked((int)0xFF102030);
            byte[] bytes = (byte[])images.ConvertTo(direct.Bitmap, typeof(byte[]));
            using (Image image = (Image)new ImageConverter().ConvertFrom(bytes)) {
              ImageFormat format = (ImageFormat)TypeDescriptor.GetConverter(typeof(ImageFormat)).ConvertFromString("Png");
              return image.Width + "/" + ((Bitmap)image).GetPixel(1, 0).ToArgb().ToString("x8") + "/" + format;
            }
          }
        }
        protected override void OnPaint(PaintEventArgs e) {
          base.OnPaint(e);
          e.Graphics.DrawImage(logo, 0, 0);
        }
      }
      """;
    var result = Convert(drawing, designer: null);
    var code = result.Files["Sketch.cs"];
    var form = Run(result.Files);
    Assert.Multiple(() => {
      Assert.That(code, Does.Not.Contain("WINFORMS_ORIGINAL"), code);
      Assert.That(code, Does.Contain("global::Hawkynt.NativeForms.WinForms.Drawing.Bitmaps.FromResource(typeof(Sketch), \"logo.png\")"), code);
      Assert.That(code, Does.Contain("global::Hawkynt.NativeForms.WinForms.Drawing.Icons.FromResource(GetType(), \"app.ico\")"), code);
      Assert.That(code, Does.Not.Contain("TypeDescriptor.GetConverter"), code);
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty,
        string.Join("\n", result.Report.Items.Select(i => $"{i.Item}: {i.Detail}")));
    });

    BackendRegistry.Clear();
    BackendRegistry.Register(new LoopBackend());
    try {
      Assert.That(form.GetType().GetMethod("Fonts")!.Invoke(form, ["Arial, 9.75pt, style=Bold"]), Is.EqualTo("Arial, 9.75pt, style=Bold/9.75/Point/Arial"));
      Assert.That(form.GetType().GetMethod("Pictures")!.Invoke(form, []), Is.EqualTo("2/ff102030/Png"));
    } finally {
      BackendRegistry.Clear();
    }
  }

  [Test]
  public void Given_ContainersPartsOfImagesAndWhatFits_Then_TheyConvertBuildAndRun() {
    const string drawing = """
      using System;
      using System.Drawing;
      using System.Drawing.Drawing2D;
      using System.Drawing.Imaging;
      using System.Windows.Forms;
      namespace Store;
      public partial class Sketch : Form {
        private int asked;
        private bool Stop(IntPtr data) { asked += (int)data; return false; }
        private static bool Never() { return false; }
        protected override void OnPaint(PaintEventArgs e) {
          base.OnPaint(e);
          GraphicsContainer container = e.Graphics.BeginContainer(ClientRectangle, new Rectangle(0, 0, 100, 100), GraphicsUnit.Pixel);
          e.Graphics.DrawCurve(Pens.Black, new Point[] { new Point(1, 1), new Point(5, 9), new Point(9, 1) }, 0, 1, 0.5f);
          e.Graphics.EndContainer(container);
        }
        public int Draw() {
          using (var canvas = new Bitmap(20, 20))
          using (var picture = new Bitmap(4, 4))
          using (Graphics g = Graphics.FromImage(canvas))
          using (var attributes = new ImageAttributes()) {
            Point[] corners = { new Point(9, 0), new Point(9, 9), new Point(0, 0) };
            g.DrawImage(picture, corners, new Rectangle(1, 1, 2, 2), GraphicsUnit.Pixel, attributes);
            g.DrawImage(picture, 1, 2, new Rectangle(1, 1, 2, 2), GraphicsUnit.Pixel);
            g.DrawImage(picture, new Rectangle(0, 0, 9, 9), 0, 0, 4, 4, GraphicsUnit.Pixel, attributes, new Graphics.DrawImageAbort(Stop), new IntPtr(40));
            Graphics.DrawImageAbort stop = Stop;
            g.DrawImage(picture, corners, new Rectangle(0, 0, 4, 4), GraphicsUnit.Pixel, attributes, stop, 2);
            Image.GetThumbnailImageAbort never = new Image.GetThumbnailImageAbort(Never);
            using (Image small = picture.GetThumbnailImage(2, 2, never, IntPtr.Zero))
              return asked + small.Width;
          }
        }
        public string Pages(string text) {
          using (Graphics g = CreateGraphics()) {
            int characters, lines;
            g.MeasureString(text, Font, new SizeF(1000, 1000), StringFormat.GenericTypographic, out characters, out lines);
            return characters + "/" + lines;
          }
        }
      }
      """;
    var result = Convert(drawing, designer: null);
    var code = result.Files["Sketch.cs"];
    var form = Run(result.Files);
    Assert.Multiple(() => {
      Assert.That(code, Does.Not.Contain("WINFORMS_ORIGINAL"), code);
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty,
        string.Join("\n", result.Report.Items.Select(i => $"{i.Item}: {i.Detail}")));
    });

    BackendRegistry.Clear();
    BackendRegistry.Register(new LoopBackend());
    try {
      Assert.That(form.GetType().GetMethod("Draw")!.Invoke(form, []), Is.EqualTo(44));
      Assert.That(form.GetType().GetMethod("Pages")!.Invoke(form, ["one\ntwo\nthree"]), Is.EqualTo("13/3"));
    } finally {
      BackendRegistry.Clear();
    }
  }

  [Test]
  public void Given_EncodersFramesAndPropertyItems_Then_TheyConvertBuildAndWriteTheFile() {
    const string exporting = """
      using System.Drawing;
      using System.Drawing.Imaging;
      using System.IO;
      using System.Linq;
      using System.Windows.Forms;
      namespace Store;
      public partial class Sketch : Form {
        static ImageCodecInfo GetEncoder(string mime) {
          foreach (ImageCodecInfo codec in ImageCodecInfo.GetImageEncoders())
            if (codec.MimeType == mime)
              return codec;
          return null;
        }
        public byte[] Photo(Image image, long quality) {
          using (var stream = new MemoryStream()) {
            var settings = new EncoderParameters(1);
            settings.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, quality);
            image.Save(stream, GetEncoder("image/jpeg"), settings);
            return stream.ToArray();
          }
        }
        public byte[] Pages(Image[] pages) {
          using (var stream = new MemoryStream()) {
            var tiff = ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == ImageFormat.Tiff.Guid);
            var settings = new EncoderParameters(2);
            settings.Param[0] = new EncoderParameter(Encoder.SaveFlag, (long)EncoderValue.MultiFrame);
            settings.Param[1] = new EncoderParameter(Encoder.Compression, (long)EncoderValue.CompressionLZW);
            Image first = pages[0];
            first.Save(stream, tiff, settings);
            settings.Param[0] = new EncoderParameter(Encoder.SaveFlag, (long)EncoderValue.FrameDimensionPage);
            for (int i = 1; i < pages.Length; i++)
              first.SaveAdd(pages[i], settings);
            settings.Param[0] = new EncoderParameter(Encoder.SaveFlag, (long)EncoderValue.Flush);
            first.SaveAdd(settings);
            return stream.ToArray();
          }
        }
        public int LastWidth(byte[] file) {
          using (Image image = Image.FromStream(new MemoryStream(file))) {
            var dimension = new FrameDimension(image.FrameDimensionsList[0]);
            int count = image.GetFrameCount(dimension);
            image.SelectActiveFrame(FrameDimension.Page, count - 1);
            return image.Width * 100 + count;
          }
        }
        public int Orientation(Image image) {
          const int id = 0x112;
          if ((image.Flags & (int)ImageFlags.ReadOnly) != 0 && image.PropertyIdList.Contains(id)) {
            PropertyItem item = image.GetPropertyItem(id);
            item.Value[0] = 1;
            image.SetPropertyItem(item);
            image.RemovePropertyItem(id);
          }
          return image.PropertyItems.Length;
        }
      }
      """;
    var result = Convert(exporting, designer: null);
    var code = result.Files["Sketch.cs"];
    var form = Run(result.Files);
    BackendRegistry.Clear();
    BackendRegistry.Register(new LoopBackend());
    try {
      IImage small = new LoopImage(1, 1, [System.Drawing.Color.Red.ToArgb()]);
      IImage wide = new LoopImage(3, 1, [-1, -1, -1]);
      var photo = (byte[])form.GetType().GetMethod("Photo")!.Invoke(form, [small, 40L])!;
      var pages = (byte[])form.GetType().GetMethod("Pages")!.Invoke(form, [new[] { small, wide }])!;

      Assert.Multiple(() => {
        Assert.That(code, Does.Not.Contain("WINFORMS_ORIGINAL"), code);
        Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty,
          string.Join("\n", result.Report.Items.Select(i => $"{i.Item}: {i.Detail}")));
        Assert.That(photo[..2], Is.EqualTo(new byte[] { 0xFF, 0xD8 }));
        Assert.That(form.GetType().GetMethod("LastWidth")!.Invoke(form, [pages]), Is.EqualTo(302));
        Assert.That(form.GetType().GetMethod("Orientation")!.Invoke(form, [small]), Is.Zero);
      });
    } finally {
      BackendRegistry.Clear();
    }
  }

  [Test]
  public void Given_TheGdiPlusTable_Then_EveryShimEnumHasGdiPlusValues() {
    var package = typeof(Hawkynt.NativeForms.WinForms.Drawing.Bitmaps).Assembly;
    var compared = 0;
    Assert.Multiple(() => {
      foreach (var row in GdiPlusMapping.Default.Types) {
        if (row.Target is not { } target || package.GetType(target) is not { IsEnum: true } shim
            || WinFormsReference.Instance.WinForms.GetTypeByMetadataName(row.Source) is not { TypeKind: Microsoft.CodeAnalysis.TypeKind.Enum } original)
          continue;
        ++compared;
        foreach (var field in original.GetMembers().OfType<Microsoft.CodeAnalysis.IFieldSymbol>().Where(f => f.HasConstantValue))
          Assert.That(Enum.IsDefined(shim, field.Name) ? System.Convert.ToInt64(Enum.Parse(shim, field.Name)) : (long?)null,
            Is.EqualTo(System.Convert.ToInt64(field.ConstantValue)), $"{row.Source}.{field.Name}");
      }
    });
    Assert.That(compared, Is.GreaterThan(10));
  }

  [Test]
  public void Given_GdiPlusIconMembers_Then_TheyLoadScaleAndReadThroughThePackageAndBuild() {
    const string icons = """
      using System.Drawing;
      using System.IO;
      using System.Windows.Forms;
      namespace Store;
      public partial class Sketch : Form {
        public Icon Open(string path) => new Icon(path);
        public Icon Small(string path) => new Icon(path, 16, 16);
        public Icon Read(Stream stream) => new Icon(stream, new Size(32, 32));
        public Icon Scaled(Icon icon) => new Icon(icon, 48, 48);
        public Image Picture(Icon icon) {
          var bitmap = icon.ToBitmap();
          bitmap.Tag = icon.Size;
          return bitmap;
        }
        public string Describe(Image image) => image.Size + " " + image.HorizontalResolution + " " + image.Tag;
      }
      """;
    var result = Convert(icons, designer: null);
    var code = result.Files["Sketch.cs"];
    Run(result.Files);

    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("global::Hawkynt.NativeForms.WinForms.Drawing.Icons.FromFile(path)"), code);
      Assert.That(code, Does.Contain("global::Hawkynt.NativeForms.WinForms.Drawing.Icons.FromFile(path, 16, 16)"), code);
      Assert.That(code, Does.Contain("global::Hawkynt.NativeForms.WinForms.Drawing.Icons.FromStream(stream, new "), code);
      Assert.That(code, Does.Contain("global::Hawkynt.NativeForms.WinForms.Drawing.Icons.Create(icon, 48, 48)"), code);
      Assert.That(code, Does.Contain("using Hawkynt.NativeForms.WinForms;"), code);
      Assert.That(code, Does.Not.Contain("WINFORMS_ORIGINAL"), code);
      Assert.That(result.UsesCompat, Is.True);
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty,
        string.Join("\n", result.Report.Items.Select(i => $"{i.Item}: {i.Detail}")));
    });
  }

  [Test]
  public void Given_GraphicsFromHwnd_Then_ItConvertsToThePackagesGraphicsAndMeasures() {
    const string measuring = """
      using System;
      using System.Drawing;
      using System.Windows.Forms;
      namespace Store;
      public partial class Sketch : Form {
        public float Measure(string text) {
          using (var desktop = Graphics.FromHwnd(IntPtr.Zero))
          using (var own = Graphics.FromHwnd(this.Handle))
            return Math.Max(desktop.MeasureString(text, Font).Width, own.MeasureString(text, Font).Width);
        }
      }
      """;
    var result = Convert(measuring, designer: null);
    var code = result.Files["Sketch.cs"];
    var form = Run(result.Files);
    BackendRegistry.Clear();
    BackendRegistry.Register(new LoopBackend());
    object? width;
    try {
      width = form.GetType().GetMethod("Measure")!.Invoke(form, ["Hello"]);
    } finally {
      BackendRegistry.Clear();
    }

    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("global::Hawkynt.NativeForms.WinForms.Drawing.Graphics.FromHwnd("), code);
      Assert.That(code, Does.Not.Contain("WINFORMS_ORIGINAL"), code);
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty,
        string.Join("\n", result.Report.Items.Select(i => $"{i.Item}: {i.Detail}")));
      Assert.That((float)width!, Is.GreaterThan(0f));
    });
  }

  [Test]
  public void Given_VisualStyleElementsAndARenderer_Then_TheyConvertToTheVisualStylesShimAndBuild() {
    const string styled = """
      using System.Drawing;
      using System.Windows.Forms;
      using System.Windows.Forms.VisualStyles;
      namespace Store;
      public static class Elements {
        private static VisualStyleElement _main;
        public static VisualStyleElement Main => _main ?? (_main = VisualStyleElement.CreateElement("TEXTSTYLE", 1, 0));
      }
      public partial class Sketch : Form {
        public string Probe() {
          var caption = System.Windows.Forms.VisualStyles.VisualStyleElement.Window.Caption.Active;
          var button = VisualStyleElement.Button.PushButton.Default;
          return caption.ClassName + "|" + button.Part + "|" + button.State + "|" + VisualStyleRenderer.IsSupported + "|" + VisualStyleRenderer.IsElementDefined(Elements.Main);
        }
        private void Draw(object sender, PaintEventArgs e) {
          if (!VisualStyleRenderer.IsSupported)
            return;
          var renderer = new VisualStyleRenderer(VisualStyleElement.Button.PushButton.Normal);
          renderer.DrawBackground(e.Graphics, ClientRectangle, e.ClipRectangle);
          var text = new VisualStyleRenderer(Elements.Main);
          Rectangle extent = text.GetTextExtent(e.Graphics, ClientRectangle, "Hello", TextFormatFlags.WordBreak);
          text.DrawText(e.Graphics, extent, "Hello", false, TextFormatFlags.WordBreak);
        }
      }
      """;
    var result = Convert(styled, designer: null);
    var code = result.Files["Sketch.cs"];
    var form = Run(result.Files);

    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("global::Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.VisualStyleElement.Window.Caption.Active"), code);
      Assert.That(code, Does.Contain("new global::Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.VisualStyleRenderer("), code);
      Assert.That(code, Does.Not.Contain("WINFORMS_ORIGINAL"), code);
      Assert.That(code, Does.Not.Contain("using System.Windows.Forms.VisualStyles"), code);
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty,
        string.Join("\n", result.Report.Items.Select(i => $"{i.Item}: {i.Detail}")));
      Assert.That(form.GetType().GetMethod("Probe")!.Invoke(form, []), Is.EqualTo("WINDOW|1|5|True|True"));
    });
  }

  [Test]
  public void Given_TheControlRenderers_Then_TheyConvertToTheDrawingShimAndBuild() {
    const string owner = """
      using System.Drawing;
      using System.Windows.Forms;
      using System.Windows.Forms.VisualStyles;
      namespace Store;
      public partial class Sketch : Form {
        public string Probe() {
          return ButtonRenderer.RenderMatchingApplicationState + "|" + TextBoxRenderer.IsSupported + "|" + ProgressBarRenderer.ChunkThickness + "|" + ScrollBarRenderer.IsSupported;
        }
        private void Draw(object sender, PaintEventArgs e) {
          var g = e.Graphics;
          ButtonRenderer.DrawButton(g, new Rectangle(0, 0, 80, 24), "OK", Font, true, PushButtonState.Default);
          CheckBoxRenderer.DrawCheckBox(g, new Point(2, 30), new Rectangle(20, 30, 60, 16), "Check", Font, false, CheckBoxState.MixedHot);
          RadioButtonRenderer.DrawRadioButton(g, new Point(2, 50), RadioButtonState.CheckedNormal);
          GroupBoxRenderer.DrawGroupBox(g, new Rectangle(0, 70, 100, 40), "Group", Font, GroupBoxState.Normal);
          TextBoxRenderer.DrawTextBox(g, new Rectangle(0, 120, 100, 20), "Text", Font, TextBoxState.Readonly);
          ComboBoxRenderer.DrawTextBox(g, new Rectangle(0, 150, 100, 20), ComboBoxState.Focused);
          ComboBoxRenderer.DrawDropDownButton(g, new Rectangle(80, 150, 20, 20), ComboBoxState.Hot);
          ProgressBarRenderer.DrawHorizontalBar(g, new Rectangle(0, 180, 100, 12));
          ProgressBarRenderer.DrawHorizontalChunks(g, new Rectangle(1, 181, 40, 10));
          ScrollBarRenderer.DrawArrowButton(g, new Rectangle(0, 200, 16, 16), ScrollBarArrowButtonState.LeftPressed);
          ScrollBarRenderer.DrawSizeBox(g, new Rectangle(0, 220, 16, 16), ScrollBarSizeBoxState.RightAlign);
          TabRenderer.DrawTabItem(g, new Rectangle(0, 240, 60, 20), "Tab", Font, TabItemState.Selected);
          TabRenderer.DrawTabPage(g, new Rectangle(0, 260, 100, 40));
          TrackBarRenderer.DrawHorizontalTrack(g, new Rectangle(0, 310, 100, 4));
          TrackBarRenderer.DrawBottomPointingThumb(g, new Rectangle(10, 300, 11, 21), TrackBarThumbState.Hot);
          TrackBarRenderer.DrawHorizontalTicks(g, new Rectangle(0, 325, 100, 4), 5, EdgeStyle.Etched);
        }
      }
      """;
    var result = Convert(owner, designer: null);
    var code = result.Files["Sketch.cs"];
    var form = Run(result.Files);

    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("global::Hawkynt.NativeForms.WinForms.Drawing.ButtonRenderer.DrawButton("), code);
      Assert.That(code, Does.Contain("global::Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.PushButtonState.Default"), code);
      Assert.That(code, Does.Not.Contain("WINFORMS_ORIGINAL"), code);
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty,
        string.Join("\n", result.Report.Items.Select(i => $"{i.Item}: {i.Detail}")));
      Assert.That(form.GetType().GetMethod("Probe")!.Invoke(form, []), Is.EqualTo("True|True|8|True"));
    });
  }

  [Test]
  public void Given_TheUxThemeHandleOfARenderer_Then_TheMethodIsKeptAndTheHandleNamed() {
    const string handle = """
      using System;
      using System.Windows.Forms;
      using System.Windows.Forms.VisualStyles;
      namespace Store;
      public partial class Sketch : Form {
        public IntPtr Theme() => new VisualStyleRenderer(VisualStyleElement.Window.Caption.Active).Handle;
      }
      """;
    var result = Convert(handle, designer: null);

    Assert.Multiple(() => {
      Assert.That(result.Files["Sketch.cs"], Does.Contain("#if WINFORMS_ORIGINAL"));
      Assert.That(result.Report.Items.Single(i => i.Item == "Theme").Detail, Does.Contain("VisualStyleRenderer.Handle"));
    });
  }

  [Test]
  public void Given_StockIcons_Then_TheyConvertToThePackagesStockIconsAtTheirSizes() {
    const string icons = """
      using System.Drawing;
      using System.Windows.Forms;
      namespace Store;
      public partial class Sketch : Form {
        public int[] Sizes() {
          using var shield = SystemIcons.GetStockIcon(StockIconId.Shield, StockIconOptions.SmallIcon);
          using var computer = SystemIcons.GetStockIcon(StockIconId.DesktopPC);
          using var folder = SystemIcons.GetStockIcon(StockIconId.Folder, 48);
          return [shield.Width, computer.Width, folder.Height];
        }
      }
      """;
    var result = Convert(icons, designer: null);
    var code = result.Files["Sketch.cs"];
    var form = Run(result.Files);
    BackendRegistry.Clear();
    BackendRegistry.Register(new LoopBackend());
    object? sizes;
    try {
      sizes = form.GetType().GetMethod("Sizes")!.Invoke(form, null);
    } finally {
      BackendRegistry.Clear();
    }

    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("global::Hawkynt.NativeForms.WinForms.Drawing.StockIconId.Shield"), code);
      Assert.That(code, Does.Not.Contain("WINFORMS_ORIGINAL"), code);
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty,
        string.Join("\n", result.Report.Items.Select(i => $"{i.Item}: {i.Detail}")));
      Assert.That(sizes, Is.EqualTo(new[] { 16, 32, 48 }));
    });
  }

  [Test]
  public void Given_AFontMadeFromAWin32Handle_Then_TheMethodIsKeptAndTheHandleNamed() {
    const string handles = """
      using System;
      using System.Drawing;
      using System.Windows.Forms;
      namespace Store;
      public partial class Sketch : Form {
        public void Native(object sender, PaintEventArgs e) {
          e.Graphics.DrawString("x", Font.FromHfont(IntPtr.Zero), Brushes.Black, 0, 0);
        }
      }
      """;
    var result = Convert(handles, designer: null);

    Assert.Multiple(() => {
      Assert.That(result.Files["Sketch.cs"], Does.Contain("#if WINFORMS_ORIGINAL"));
      Assert.That(result.Report.Items.Single(i => i.Item == "Native").Detail, Does.Contain("Font.FromHfont"));
    });
  }

  [Test]
  public void Given_ACustomDashPattern_Then_ItConvertsAndDrawsTheDashes() {
    const string dashed = """
      using System.Drawing;
      using System.Drawing.Drawing2D;
      using System.Windows.Forms;
      namespace Store;
      public partial class Sketch : Form {
        public void Dashed(object sender, PaintEventArgs e) {
          using var pen = new Pen(Color.Black, 1) { DashStyle = DashStyle.Custom, DashPattern = new[] { 2f, 2f }, DashOffset = 0f };
          e.Graphics.DrawLine(pen, 0, 0, 7, 0);
        }
      }
      """;
    var result = Convert(dashed, designer: null);
    var form = Run(result.Files);
    var surface = new Recording();

    form.GetType().GetMethod("Dashed")!.Invoke(form, [form, new PaintEventArgs(surface, new(0, 0, 200, 100))]);

    Assert.Multiple(() => {
      Assert.That(result.Files["Sketch.cs"], Does.Contain("global::Hawkynt.NativeForms.Drawing.DashStyle.Custom"));
      Assert.That(result.Files["Sketch.cs"], Does.Not.Contain("WINFORMS_ORIGINAL"));
      Assert.That(surface.Calls, Is.EqualTo(new[] { "line Black 0,0 2,0 1", "line Black 4,0 6,0 1" }), string.Join("\n", surface.Calls));
    });
  }

  [Test]
  public void Given_APenWithATransformAlignmentAndMiterLimit_Then_ItConvertsAndTheTransformWidensTheStroke() {
    const string pens = """
      using System.Drawing;
      using System.Drawing.Drawing2D;
      using System.Windows.Forms;
      namespace Store;
      public partial class Sketch : Form {
        public void Wide(object sender, PaintEventArgs e) {
          using var pen = new Pen(Color.Black, 1) { Alignment = PenAlignment.Inset, MiterLimit = 3f };
          pen.ScaleTransform(3, 3);
          if (pen.PenType == PenType.SolidColor)
            e.Graphics.DrawLine(pen, 0, 0, 7, 0);
        }
      }
      """;
    var result = Convert(pens, designer: null);
    var form = Run(result.Files);
    var surface = new Recording();

    form.GetType().GetMethod("Wide")!.Invoke(form, [form, new PaintEventArgs(surface, new(0, 0, 200, 100))]);

    Assert.Multiple(() => {
      Assert.That(result.Files["Sketch.cs"], Does.Contain("global::Hawkynt.NativeForms.WinForms.Drawing.PenAlignment.Inset"));
      Assert.That(result.Files["Sketch.cs"], Does.Not.Contain("WINFORMS_ORIGINAL"));
      Assert.That(surface.Calls, Is.EqualTo(new[] { "line Black 0,0 7,0 3" }), string.Join("\n", surface.Calls));
    });
  }

  [Test]
  public void Given_APathBuiltFromPointsAndTypes_Then_ItConvertsAndReversesAndHitTestsItsOutline() {
    const string paths = """
      using System.Drawing;
      using System.Drawing.Drawing2D;
      using System.Windows.Forms;
      namespace Store;
      public partial class Sketch : Form {
        public object[] Probe() {
          var types = new[] { (byte)PathPointType.Start, (byte)PathPointType.Line, (byte)(PathPointType.Line | PathPointType.CloseSubpath) };
          using var path = new GraphicsPath(new[] { new PointF(0, 0), new PointF(10, 0), new PointF(10, 10) }, types, FillMode.Winding);
          using var pen = new Pen(Color.Black, 2);
          var onEdge = path.IsOutlineVisible(5, 1, pen);
          path.Reverse();
          return [onEdge, path.PathTypes.Length, path.PathData.Points[0]];
        }
      }
      """;
    var result = Convert(paths, designer: null);
    var form = Run(result.Files);

    var probe = (object[])form.GetType().GetMethod("Probe")!.Invoke(form, null)!;

    Assert.Multiple(() => {
      Assert.That(result.Files["Sketch.cs"], Does.Contain("global::Hawkynt.NativeForms.WinForms.Drawing.PathPointType.CloseSubpath"));
      Assert.That(result.Files["Sketch.cs"], Does.Not.Contain("WINFORMS_ORIGINAL"));
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty,
        string.Join("\n", result.Report.Items.Select(i => $"{i.Item}: {i.Detail}")));
      Assert.That(probe, Is.EqualTo(new object[] { true, 3, new PointF(10, 10) }));
    });
  }

  [Test]
  public void Given_UnsupportedGdiPlusMembers_Then_TheMethodIsKeptAndReportedWithFileAndLine() {
    var result = Convert(Code);
    var code = result.Files["Sketch.cs"];
    var handles = result.Report.Items.Single(i => i.Item == "Handles");
    var device = result.Report.Items.Single(i => i.Item == "Device");

    Assert.Multiple(() => {
      Assert.That(handles.Outcome, Is.EqualTo(MigrationOutcome.NeedsAttention));
      Assert.That(handles.File, Is.EqualTo("Sketch.cs"));
      Assert.That(handles.Line, Is.EqualTo(Line(Code, "private void Handles(")));
      Assert.That(handles.Detail, Does.Contain("Region.GetHrgn").And.Contain("WINFORMS_ORIGINAL"));
      Assert.That(device.Detail, Does.Contain("Graphics.GetHdc"));
      Assert.That(device.Line, Is.EqualTo(Line(Code, "private void Device(")));
      Assert.That(code, Does.Match(@"#if WINFORMS_ORIGINAL\s+private void Handles\("), code);
    });
  }

  [Test]
  public void Given_ConvertedSample_Then_ItBuildsAndTheDesignerOpensItWithoutParseDiagnostics() {
    var result = Convert(Code);
    WinFormsConversionTests.Compile(result.Files);
    var designer = DesignDocument.Parse(result.Files["Sketch.Designer.cs"]);

    Assert.Multiple(() => {
      Assert.That(designer.Diagnostics, Is.Empty);
      Assert.That(DesignScene.Build(designer, ToolkitCatalog.Catalog).Find("canvas"), Is.TypeOf<Panel>());
      Assert.That(result.Report.Items.Where(i => i.Item.StartsWith("CS", StringComparison.Ordinal)), Is.Empty, "nothing is left for the compiler to report");
    });
  }

  [Test]
  public void Given_DrawingThatFailsOnAToolkitMember_Then_TheWholeMethodIsKeptAndThePackageIsNotNeeded() {
    const string grid = """
      using System.Drawing;
      using System.Windows.Forms;
      namespace Store;
      public partial class Sketch : Form {
        private DataGridView grid = new DataGridView();
        public Sketch() { grid.Paint += GridPaint; }
        private void GridPaint(object sender, PaintEventArgs e) {
          Rectangle r = grid.EditingPanel.Bounds;
          r.Width = r.Width / grid.ColumnCount;
          using (var brush = new SolidBrush(Color.Red))
            e.Graphics.FillRectangle(brush, r);
        }
      }
      """;
    var result = Convert(grid, designer: null);
    var code = result.Files["Sketch.cs"];

    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("#if WINFORMS_ORIGINAL"), code);
      Assert.That(result.Report.Items.Where(i => i.Item == "GridPaint").Select(i => i.Outcome), Is.EqualTo(new[] { MigrationOutcome.NeedsAttention }));
      Assert.That(result.Report.Items.Single(i => i.Item == "GridPaint").Detail, Does.Contain("EditingPanel"));
      Assert.That(result.Report.Items.Where(i => i.Item == "ColumnCount"), Is.Empty, "what the conversion did inside the kept method is not reported");
      Assert.That(result.UsesCompat, Is.False, "the drawing that would need the package is not compiled");
    });
    WinFormsConversionTests.Compile(result.Files);
  }

  [Test]
  public void Given_AnEmptyBitmapMadeOutsideDrawingCode_Then_ItBecomesThePackagesOffScreenBitmapAndCompiles() {
    const string bitmaps = """
      using System.Drawing;
      using System.Windows.Forms;
      namespace Store;
      public partial class Sketch : Form {
        public int Size() {
          var image = new Bitmap(16, 16);
          Bitmap other = new Bitmap(32, 2);
          return image.Width + other.Width;
        }
        public Bitmap Resource() {
          var image = new Bitmap(typeof(Sketch), "logo.png");
          return image;
        }
      }
      """;
    var result = Convert(bitmaps, designer: null);
    var code = result.Files["Sketch.cs"];

    Assert.Multiple(() => {
      Assert.That(code, Does.Not.Contain("new global::Hawkynt.NativeForms.Drawing.IImage"), code);
      Assert.That(code, Does.Contain("Bitmaps.Create(16, 16)").And.Contain("Bitmaps.Create(32, 2)"), code);
      Assert.That(code, Does.Contain("Bitmaps.FromResource(typeof(Sketch), \"logo.png\")").And.Not.Contain("WINFORMS_ORIGINAL"), code);
      Assert.That(() => Run(result.Files), Throws.Nothing);
    });
  }

  [Test]
  public void Given_AnIconLoadedOutsideDrawingCode_Then_ItBecomesThePackagesIconAndCompiles() {
    const string icons = """
      using System.Drawing;
      using System.Windows.Forms;
      namespace Store;
      public partial class Sketch : Form {
        public Icon Load(string path) {
          var icon = new Icon(path);
          return new Icon(icon, 16, 16);
        }
      }
      """;
    var result = Convert(icons, designer: null);
    var code = result.Files["Sketch.cs"];

    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("Icons.FromFile(path)").And.Contain("Icons.Create(icon, 16, 16)"), code);
      Assert.That(code, Does.Not.Contain("WINFORMS_ORIGINAL"), code);
      Assert.That(() => Run(result.Files), Throws.Nothing);
    });
  }

  [TestCase("private Bitmap _cache = new Bitmap(8, 4); public int Wide8() => _cache.Width;", TestName = "EmptyBitmap_Field")]
  [TestCase("private readonly Image _cache = new Bitmap(8, 4); public int Wide8() => _cache.Width;", TestName = "EmptyBitmap_ImageField")]
  [TestCase("private Bitmap _cache = new(8, 4); public int Wide8() => _cache.Width;", TestName = "EmptyBitmap_TargetTypedField")]
  [TestCase("public int Wide8() { Bitmap b = new(8, 4); return b.Width; }", TestName = "EmptyBitmap_TargetTypedLocal")]
  [TestCase("private Bitmap Cache { get; } = new Bitmap(8, 4); public int Wide8() => Cache.Width;", TestName = "EmptyBitmap_Property")]
  [TestCase("private static Bitmap Make() { return new Bitmap(8, 4); } public int Wide8() => Make().Width;", TestName = "EmptyBitmap_Return")]
  [TestCase("private static Bitmap Make() => new Bitmap(8, 4); public int Wide8() => Make().Width;", TestName = "EmptyBitmap_ExpressionBody")]
  [TestCase("private static int Wide(Image image) => image.Width; public int Wide8() => Wide(new Bitmap(8, 4));", TestName = "EmptyBitmap_Argument")]
  [TestCase("public int Wide8() { System.Func<Bitmap> make = () => new Bitmap(8, 4); return make().Width; }", TestName = "EmptyBitmap_Lambda")]
  [TestCase("private Bitmap _cache = new Bitmap(8, 4, System.Drawing.Imaging.PixelFormat.Format32bppArgb); public int Wide8() => _cache.Width;", TestName = "EmptyBitmap_FormattedField")]
  [TestCase("private static Bitmap Make(Image like) => new Bitmap(8, 4, like.PixelFormat); public int Wide8() => Make(new Bitmap(1, 1)).Width;", TestName = "EmptyBitmap_FormatOfAnotherImage")]
  public void Given_AnEmptyBitmapAnywhereInCSharp_Then_ItConvertsAndRuns(string members)
    => AssertBitmapWidth($$"""
      using System.Drawing;
      using System.Windows.Forms;
      namespace Store;
      public partial class Sketch : Form {
        {{members}}
      }
      """);

  [TestCase("Private _cache As New Bitmap(8, 4)", "Return _cache.Width", TestName = "EmptyBitmap_VbField")]
  [TestCase("Private _cache As Bitmap = New Bitmap(8, 4)", "Return _cache.Width", TestName = "EmptyBitmap_VbInitializer")]
  [TestCase("Private Function Make() As Bitmap\nReturn New Bitmap(8, 4)\nEnd Function", "Return Make().Width", TestName = "EmptyBitmap_VbReturn")]
  [TestCase("Private Function Wide(image As Image) As Integer\nReturn image.Width\nEnd Function", "Return Wide(New Bitmap(8, 4))", TestName = "EmptyBitmap_VbArgument")]
  public void Given_AnEmptyBitmapAnywhereInVisualBasic_Then_ItConvertsAndRuns(string member, string body)
    => AssertBitmapWidth(VbTestConverter.Convert($"""
      Namespace Global.Store
      Partial Public Class Sketch
      Inherits Form
      {member}
      Public Function Wide8() As Integer
      {body}
      End Function
      End Class
      End Namespace
      """).CSharp);

  /// <summary>Converts the form, runs it and reads the width of its 8 pixel wide bitmap with <c>Wide8()</c>.</summary>
  private static void AssertBitmapWidth(string source) {
    var result = Convert(source, designer: null);
    var code = result.Files["Sketch.cs"];
    Assert.That(code, Does.Contain("Bitmaps.Create(8, 4").And.Not.Contain("WINFORMS_ORIGINAL"), code);
    BackendRegistry.Clear();
    BackendRegistry.Register(new LoopBackend());
    try {
      var form = Run(result.Files);
      Assert.That(form.GetType().GetMethod("Wide8", Type.EmptyTypes)!.Invoke(form, null), Is.EqualTo(8), code);
    } finally {
      BackendRegistry.Clear();
    }
  }

  [Test]
  public void Given_TheGdiPlusTable_Then_EverySourceExistsInTheReferencePackAndEveryTargetInThePackage() {
    var problems = new List<string>();
    foreach (var type in GdiPlusMapping.Default.Types) {
      // A nested type (FontConverter.FontNameConverter) is listed by its C# name, as code names it.
      var source = WinFormsReference.Instance.Source(type.Source)
        ?? (type.Source.LastIndexOf('.') is var dot and > 0 ? WinFormsReference.Instance.Source(type.Source[..dot] + "+" + type.Source[(dot + 1)..]) : null);
      if (source is null) {
        problems.Add($"{type.Source}: not in the reference pack");
        continue;
      }

      var members = source.GetMembers().Where(m => m.DeclaredAccessibility == Accessibility.Public && !m.IsImplicitlyDeclared
        && m is not IMethodSymbol { MethodKind: not MethodKind.Ordinary } && !m.Name.EndsWith("Internal", StringComparison.Ordinal)
        && m is not IMethodSymbol { Name: "Equals", Parameters.Length: 1 } && m.Name is not ("GetHashCode" or "ToString" or "Finalize" or "value__"))
        .Select(m => m.Name).ToHashSet(StringComparer.Ordinal);
      foreach (var member in type.Members)
        if (!members.Contains(member.Source))
          problems.Add($"{type.Source}.{member.Source}: not in the reference pack");
      if (!type.AllMembers && type.IsSupported)
        // A nested type may have a row of its own instead.
        foreach (var member in members.Where(m => type.Members.All(l => l.Source != m) && GdiPlusMapping.Default.Types.All(t => t.Source != $"{type.Source}.{m}")))
          problems.Add($"{type.Source}.{member}: not listed");

      if (type.Target is not { } target)
        continue;
      if (WinFormsReference.Instance.Target(target) is not { } shim) {
        problems.Add($"{type.Source}: {target} does not exist");
        continue;
      }
      if (target.StartsWith("System.", StringComparison.Ordinal) || !target.StartsWith(GdiPlusMapping.ShimNamespace, StringComparison.Ordinal))
        continue;
      var available = shim.GetMembers().Select(m => m.Name).ToHashSet(StringComparer.Ordinal);
      foreach (var member in type.AllMembers ? members.Where(type.Maps) : type.Members.Where(m => m.IsMapped).Select(m => m.Source))
        if (!available.Contains(member) && GdiPlusMapping.Default.Types.All(t => t.Source != $"{type.Source}.{member}"))
          problems.Add($"{type.Source}.{member}: {target} has no {member}");
    }

    Assert.That(problems, Is.Empty, string.Join("\n", problems));
  }

  private static int Line(string text, string marker) => text[..text.IndexOf(marker, StringComparison.Ordinal)].Count(c => c == '\n') + 1;

  private static Form Run(IReadOnlyDictionary<string, string> files) {
    WinFormsConversionTests.Compile(files);
    var compilation = WinFormsReference.Instance.Toolkit
      .AddSyntaxTrees(files.Select(f => CSharpSyntaxTree.ParseText(f.Value, path: f.Key)))
      .WithAssemblyName("Converted" + Guid.NewGuid().ToString("N"))
      .WithOptions(new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
    using var image = new MemoryStream();
    var emitted = compilation.Emit(image);
    Assert.That(emitted.Success, Is.True, string.Join("\n", emitted.Diagnostics));
    _ = typeof(ControlCompat);
    var assembly = Assembly.Load(image.ToArray());
    return (Form)Activator.CreateInstance(assembly.GetType("Store.Sketch")!)!;
  }
}
