using System.Drawing;
using System.Text.Json.Nodes;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Design.Tests;

[TestFixture]
public sealed class DesignerSchemaTests {
  private static readonly JsonObject _Schema = DesignerSchema.Object("Test.",
    DesignerSchema.Required("name", DesignerSchema.String("A name.")),
    DesignerSchema.Optional("kind", DesignerSchema.String("A kind.", "a", "b")),
    DesignerSchema.Optional("count", DesignerSchema.Integer("A count.", 1, 10)),
    DesignerSchema.Optional("scale", DesignerSchema.Number("A scale.", 0.5, 2)),
    DesignerSchema.Optional("flag", DesignerSchema.Boolean("A flag.")),
    DesignerSchema.Optional("value", DesignerSchema.Scalar("A value.")),
    DesignerSchema.Optional("items", DesignerSchema.Array("Items.", DesignerSchema.Object("An item.", DesignerSchema.Required("x", DesignerSchema.Integer("X."))), 1)));

  private static IReadOnlyList<DesignerSchemaError> Validate(string json) => DesignerSchema.Validate(_Schema, JsonNode.Parse(json));

  [Test]
  public void Given_AValidObject_Then_ThereAreNoErrors()
    => Assert.That(Validate("""{ "name": "n", "kind": "b", "count": 3, "scale": 1.5, "flag": true, "value": 4, "items": [ { "x": 1 } ] }"""), Is.Empty);

  [TestCase("""{ }""", "name", "is required")]
  [TestCase("""{ "name": 1 }""", "name", "must be a string, not a number")]
  [TestCase("""{ "name": "n", "kind": "c" }""", "kind", "must be one of a, b")]
  [TestCase("""{ "name": "n", "count": 0 }""", "count", "must be at least 1")]
  [TestCase("""{ "name": "n", "count": 11 }""", "count", "must be at most 10")]
  [TestCase("""{ "name": "n", "count": 1.5 }""", "count", "must be an integer, not a number")]
  [TestCase("""{ "name": "n", "scale": 3 }""", "scale", "must be at most 2")]
  [TestCase("""{ "name": "n", "flag": "yes" }""", "flag", "must be a boolean, not a string")]
  [TestCase("""{ "name": "n", "value": [] }""", "value", "must be a string or a number or a boolean, not an array")]
  [TestCase("""{ "name": "n", "items": [] }""", "items", "needs at least 1 item")]
  [TestCase("""{ "name": "n", "items": [ { "x": "1" } ] }""", "items[0].x", "must be an integer, not a string")]
  [TestCase("""{ "name": "n", "extra": 1 }""", "extra", "is not an argument of this command")]
  public void Given_AMismatch_Then_TheErrorNamesTheField(string json, string field, string message) {
    var errors = Validate(json);
    Assert.Multiple(() => {
      Assert.That(errors, Has.Count.EqualTo(1));
      Assert.That(errors[0].Field, Is.EqualTo(field));
      Assert.That(errors[0].Message, Is.EqualTo(message));
      Assert.That(errors[0].ToString(), Is.EqualTo(field + ": " + message));
    });
  }

  [Test]
  public void Given_NotAnObject_Then_TheWholeValueIsNamed()
    => Assert.That(DesignerSchema.Validate(_Schema, null)[0].ToString(), Is.EqualTo("must be an object, not null"));

  [Test]
  public void Given_ABuiltSchema_Then_ItIsPlainJsonSchema() {
    Assert.Multiple(() => {
      Assert.That(_Schema["type"]!.GetValue<string>(), Is.EqualTo("object"));
      Assert.That(_Schema["additionalProperties"]!.GetValue<bool>(), Is.False);
      Assert.That(_Schema["required"]!.AsArray().Select(n => n!.GetValue<string>()), Is.EqualTo(new[] { "name" }));
      Assert.That(_Schema["properties"]!["kind"]!["enum"]!.AsArray(), Has.Count.EqualTo(2));
    });
  }
}

[TestFixture]
public sealed class TextDiffTests {
  [Test]
  public void Given_EqualTexts_Then_TheDiffIsEmpty() {
    var diff = TextDiff.Compare("a.cs", "x\n", "x\n");
    Assert.Multiple(() => {
      Assert.That(diff.Diff, Is.Empty);
      Assert.That((diff.RemovedLines, diff.AddedLines), Is.EqualTo((0, 0)));
    });
  }

  [Test]
  public void Given_OneChangedLine_Then_TheHunkHasThreeLinesOfContext() {
    var before = string.Join("\n", Enumerable.Range(1, 10).Select(i => "line" + i)) + "\n";
    var after = before.Replace("line5\n", "five\n", StringComparison.Ordinal);
    Assert.That(TextDiff.Compare("a.cs", before, after).Diff, Is.EqualTo(
      "--- a/a.cs\n+++ b/a.cs\n@@ -2,7 +2,7 @@\n line2\n line3\n line4\n-line5\n+five\n line6\n line7\n line8\n"));
  }

  [Test]
  public void Given_ChangesFarApart_Then_TheyAreSeparateHunks() {
    var before = string.Join("\n", Enumerable.Range(1, 20).Select(i => "l" + i)) + "\n";
    var after = before.Replace("l2\n", "two\n", StringComparison.Ordinal).Replace("l18\n", "eighteen\n", StringComparison.Ordinal);
    var diff = TextDiff.Compare("a.cs", before, after).Diff;
    Assert.Multiple(() => {
      Assert.That(diff.Split('\n').Count(l => l.StartsWith("@@", StringComparison.Ordinal)), Is.EqualTo(2));
      Assert.That(diff, Does.Contain("@@ -1,5 +1,5 @@"));
      Assert.That(diff, Does.Contain("@@ -15,6 +15,6 @@"));
    });
  }

  [Test]
  public void Given_ANewFile_Then_ItIsAllAdditionsFromDevNull() {
    var diff = TextDiff.Compare("b.cs", null, "a\nb\n");
    Assert.Multiple(() => {
      Assert.That(diff.Diff, Is.EqualTo("--- /dev/null\n+++ b/b.cs\n@@ -0,0 +1,2 @@\n+a\n+b\n"));
      Assert.That(diff.AddedLines, Is.EqualTo(2));
    });
  }

  [Test]
  public void Given_CrlfText_Then_LinesCompareWithoutTheirEndings()
    => Assert.That(TextDiff.Compare("a.cs", "a\r\nb\r\n", "a\r\nc\r\n").Diff, Does.EndWith("@@ -1,2 +1,2 @@\n a\n-b\n+c\n"));
}

[TestFixture]
public sealed class RenderingTests {
  [Test]
  public void Given_Pixels_When_WrittenAsPng_Then_TheToolkitDecoderReadsThemBack() {
    int[] argb = [unchecked((int)0xFFFF0000), unchecked((int)0xFF00FF00), unchecked((int)0xFF0000FF), unchecked((int)0xFF123456), unchecked((int)0xFFFFFFFF), unchecked((int)0xFF000000)];
    var (width, height, decoded) = ImageDecoder.DecodePng(PngWriter.Encode(3, 2, argb));
    Assert.Multiple(() => {
      Assert.That((width, height), Is.EqualTo((3, 2)));
      Assert.That(decoded, Is.EqualTo(argb));
    });
  }

  [Test]
  public void Given_TooFewPixels_Then_EncodingIsRefused()
    => Assert.Throws<ArgumentException>(() => PngWriter.Encode(2, 2, new int[3]));

  [Test]
  public void Given_TheSoftwareSurface_When_ShapesAreDrawn_Then_TheyCoverTheirPixelsWithinTheClip() {
    using var surface = new SoftwareBitmapSurface(20, 20, Color.White);
    var g = surface.Graphics;
    g.FillRectangle(Color.Red, new(2, 2, 4, 4));
    g.PushClip(new(10, 10, 5, 5));
    g.FillRectangle(Color.Blue, new(0, 0, 20, 20));
    g.PopClip();
    g.DrawLine(Color.Lime, 0, 19, 19, 19);
    g.FillRectangle(Color.FromArgb(128, 0, 0, 0), new(16, 0, 2, 2));

    Assert.Multiple(() => {
      Assert.That(surface.GetPixel(3, 3), Is.EqualTo(Color.Red.ToArgb()));
      Assert.That(surface.GetPixel(6, 6), Is.EqualTo(Color.White.ToArgb()));
      Assert.That(surface.GetPixel(12, 12), Is.EqualTo(Color.Blue.ToArgb()));
      Assert.That(surface.GetPixel(9, 9), Is.EqualTo(Color.White.ToArgb()));
      Assert.That(surface.GetPixel(15, 15), Is.EqualTo(Color.White.ToArgb()));
      Assert.That(surface.GetPixel(10, 19), Is.EqualTo(Color.Lime.ToArgb()));
      Assert.That(surface.GetPixel(16, 0), Is.EqualTo(Color.FromArgb(255, 127, 127, 127).ToArgb()));
    });
  }

  [Test]
  public void Given_TheSoftwareSurface_When_TextIsDrawn_Then_ItIsGreekedOnTheBaseline() {
    using var surface = new SoftwareBitmapSurface(100, 30, Color.White);
    var font = new Font("Sans", 9);
    var size = surface.Graphics.MeasureText("ab c", font);
    surface.Graphics.DrawText("ab c", font, Color.Black, new(0, 0, 100, 30), ContentAlignment.MiddleLeft);
    var argb = new int[100 * 30];
    surface.CopyPixels(argb);
    Assert.Multiple(() => {
      Assert.That(size.Width, Is.EqualTo(4 * 7));
      Assert.That(argb.Count(p => p == Color.Black.ToArgb()), Is.GreaterThan(0));
      Assert.That(Enumerable.Range(0, 30).All(y => surface.GetPixel(2 * 7 + 3, y) != Color.Black.ToArgb()), Is.True, "the space stays blank");
    });
  }

  [Test]
  public void Given_ADisposedSoftwareSurface_Then_ItIsUnusable() {
    var surface = new SoftwareBitmapSurface(1, 1, Color.White);
    surface.Dispose();
    Assert.Throws<ObjectDisposedException>(() => _ = surface.Graphics);
  }

  [Test]
  public void Given_ATransformedGraphics_Then_CoordinatesFontsAndThicknessAreOffsetAndScaled() {
    using var surface = new SoftwareBitmapSurface(40, 40, Color.White);
    var g = new TransformedGraphics(surface.Graphics, new(10, 10), 2);
    g.FillRectangle(Color.Red, new(1, 1, 2, 2));
    Assert.Multiple(() => {
      Assert.That(surface.GetPixel(12, 12), Is.EqualTo(Color.Red.ToArgb()));
      Assert.That(surface.GetPixel(15, 15), Is.EqualTo(Color.Red.ToArgb()));
      Assert.That(surface.GetPixel(16, 16), Is.EqualTo(Color.White.ToArgb()));
      Assert.That(surface.GetPixel(11, 11), Is.EqualTo(Color.White.ToArgb()));
      // Text is measured at the zoomed font and scaled back, so it matches the unzoomed measure to a pixel.
      Assert.That(g.MeasureText("ab", new Font("Sans", 9)).Width, Is.EqualTo(surface.Graphics.MeasureText("ab", new Font("Sans", 9)).Width).Within(1));
    });
  }

  [Test]
  public void Given_AScene_When_Rendered_Then_ChildrenAreClippedToTheirContainer() {
    var designer = InspectorSamples.Editor.Replace("this.panel1.Size = new Size(150, 120);", "this.panel1.Size = new Size(150, 120);\n            this.panel1.BackColor = Color.Red;", StringComparison.Ordinal);
    var session = DesignSession.Open(designer);
    var picture = DesignRenderer.Render(session.Surface.Scene, 1, (w, h, c) => new SoftwareBitmapSurface(w, h, c));
    Assert.Multiple(() => {
      Assert.That(picture.Argb[60 * 400 + 260], Is.EqualTo(Color.Red.ToArgb()), "inside the panel");
      Assert.That(picture.Argb[200 * 400 + 260], Is.Not.EqualTo(Color.Red.ToArgb()), "below the panel");
    });
  }
}

[TestFixture]
public sealed class DesignSessionTests {
  [Test]
  public void Given_DesignerText_When_Opened_Then_TheSessionHasEveryPartWired() {
    var session = DesignSession.Open(InspectorSamples.Editor, InspectorSamples.EditorCode, designerFileName: "Editor.Designer.cs");
    Assert.Multiple(() => {
      Assert.That(session.Commands, Is.SameAs(session.Surface.Commands));
      Assert.That(session.Commands.CodeFileName, Is.EqualTo("Editor.cs"));
      Assert.That(session.Inspector.Surface, Is.SameAs(session.Surface));
      Assert.That(session.Outline.Root.Children.Select(c => c.Name), Does.Contain("button1"));
      Assert.That(session.History.CodeBehind, Is.EqualTo(InspectorSamples.EditorCode));
    });
  }

  [Test]
  public void Given_TextWithErrors_Then_OpeningIsRefused()
    => Assert.Throws<ArgumentException>(() => DesignSession.Open("class {"));
}
