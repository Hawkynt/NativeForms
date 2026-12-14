using Hawkynt.NativeForms.Backends.MacOS;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// An icon handed to AppKit — a native button's or label's image, a custom cursor, a status-bar
/// item — carries a second representation at twice its pixels, nearest-neighbour, at the same size
/// in points, so a Retina screen draws it pixel for pixel; a picture does not.
/// </summary>
[TestFixture]
public sealed class CocoaIconRepresentationTests {
  [SetUp]
  public void RequireMacOS() {
    if (!OperatingSystem.IsMacOS())
      Assert.Ignore("Builds AppKit images.");
  }

  private static nint Send(nint receiver, string selector) => CocoaRuntime.SendPointer(receiver, CocoaRuntime.sel_registerName(selector));

  private static nint Representations(nint image) => Send(image, "representations");

  private static int[] Checker(int width, int height) {
    var pixels = new int[width * height];
    for (var i = 0; i < pixels.Length; ++i)
      pixels[i] = ((i % width) + (i / width)) % 2 == 0 ? unchecked((int)0xFFE03020) : unchecked((int)0xFF2060C0);

    return pixels;
  }

  [Test]
  public void An_icon_gets_a_doubled_representation_of_the_same_point_size() {
    var image = CocoaImage.CreateNSImage(16, 16, Checker(16, 16));
    try {
      var representations = Representations(image);
      Assert.That((int)CocoaRuntime.SendInteger(representations, CocoaRuntime.sel_registerName("count")), Is.EqualTo(2));

      var doubled = CocoaRuntime.SendPointer(representations, CocoaRuntime.sel_registerName("objectAtIndex:"), 1);
      Assert.Multiple(() => {
        Assert.That((int)CocoaRuntime.SendInteger(doubled, CocoaRuntime.sel_registerName("pixelsWide")), Is.EqualTo(32));
        Assert.That((int)CocoaRuntime.SendInteger(doubled, CocoaRuntime.sel_registerName("pixelsHigh")), Is.EqualTo(32));
      });
    } finally {
      CocoaRuntime.SendVoid(image, CocoaRuntime.sel_registerName("release"));
    }
  }

  [Test]
  public void A_picture_keeps_its_one_representation() {
    const int edge = 512;
    var image = CocoaImage.CreateNSImage(edge, edge, new int[edge * edge]);
    try {
      Assert.That((int)CocoaRuntime.SendInteger(Representations(image), CocoaRuntime.sel_registerName("count")), Is.EqualTo(1));
    } finally {
      CocoaRuntime.SendVoid(image, CocoaRuntime.sel_registerName("release"));
    }
  }
}
