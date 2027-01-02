using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>#1165: the <see cref="Control.Padding"/> of a tool, menu or status strip keeps its items off the edges.</summary>
[TestFixture]
internal sealed class StripPaddingTests {
  private static readonly Padding _padding = new(9, 4, 7, 2);

  private static HeadlessCanvasPeer Show(ToolStripBase strip, out HeadlessBackend backend) {
    var form = new Form { ClientSize = new(400, 200) };
    form.Controls.Add(strip);
    backend = new();
    Application.Run(form, backend);
    return backend.Created.OfType<HeadlessCanvasPeer>().First();
  }

  private static ToolStripBase Strip(string kind) => kind switch {
    "menu" => new MenuStrip(),
    "status" => new StatusStrip(),
    _ => new ToolStrip(),
  };

  private static ToolStripItem Item(string kind, string text) => kind switch {
    "menu" => new ToolStripMenuItem(text),
    "status" => new ToolStripStatusLabel(text),
    _ => new ToolStripButton(text),
  };

  [TestCase("tool")]
  [TestCase("menu")]
  [TestCase("status")]
  public void Given_AStrip_When_ItGetsAPadding_Then_ItsItemsMoveInsideItAndAreHitThere(string kind) {
    var strip = Strip(kind);
    strip.AutoSize = false;
    strip.Bounds = new(0, 0, 300, 40);
    ToolStripItem first = Item(kind, "One"), second = Item(kind, "Two");
    strip.Items.AddRange(first, second);
    var canvas = Show(strip, out _);
    var (one, two) = (first.Bounds, second.Bounds);

    strip.Padding = _padding;

    Assert.That((first.Bounds, second.Bounds), Is.EqualTo((new Rectangle(one.X + 9, one.Y + 4, one.Width, one.Height - 6), new Rectangle(two.X + 9, two.Y + 4, two.Width, two.Height - 6))));
    var clicked = "";
    first.Click += (_, _) => clicked += "one";
    second.Click += (_, _) => clicked += "two";
    canvas.RaiseMouseDown(two.X + 4, 10);
    canvas.RaiseMouseUp(two.X + 4, 10);
    canvas.RaiseMouseDown(two.X + 10, 10);
    canvas.RaiseMouseUp(two.X + 10, 10);
    Assert.That(clicked, Is.EqualTo("onetwo"));
  }

  [TestCase("tool")]
  [TestCase("menu")]
  [TestCase("status")]
  public void Given_AnAutoSizedStrip_When_ItHasAPadding_Then_ItIsTallerByIt(string kind) {
    ToolStripBase plain = Strip(kind), padded = Strip(kind);
    foreach (var strip in new[] { plain, padded }) {
      strip.Bounds = new(0, 0, 300, 5);
      strip.Items.Add(Item(kind, "One"));
    }

    padded.Padding = _padding;
    Show(plain, out _);
    Show(padded, out _);
    Assert.That(padded.Height, Is.EqualTo(plain.Height + 6));
  }

  [TestCase("tool", 25)]
  [TestCase("menu", 24)]
  [TestCase("status", 22)]
  public void Given_AStripWithTheSpacingOfWindowsForms_When_ItSizesItself_Then_ItIsAsHighAsThere(string kind, int height) {
    var strip = Strip(kind);
    strip.ChildSpacing = ContainerSpacing.WindowsForms;
    strip.Padding = kind switch { "menu" => new(6, 2, 0, 2), "status" => new(1, 0, 14, 0), _ => new(0, 0, 1, 0) };
    strip.Bounds = new(0, 0, 300, 5);
    strip.Items.Add(Item(kind, "One"));
    Show(strip, out _);
    Assert.That(strip.Height, Is.EqualTo(height), "a text line is 16 pixels here");
  }

  [Test]
  public void Given_AStatusStrip_When_ItHasAPadding_Then_TheSpringsAndRightPanelsEndBeforeIt() {
    var strip = new StatusStrip { AutoSize = false, Bounds = new(0, 0, 300, 40), Padding = _padding };
    ToolStripItem spring = new ToolStripStatusLabel("a") { Spring = true }, right = new ToolStripStatusLabel("b") { Alignment = ToolStripItemAlignment.Right };
    strip.Items.AddRange(spring, right);
    Show(strip, out _);
    Assert.That((spring.Bounds.X, spring.Bounds.Right, right.Bounds.Right), Is.EqualTo((9, right.Bounds.X, 300 - 7 - StatusStrip.GripSize)));
  }

  [Test]
  public void Given_AToolStrip_When_ItHasAPadding_Then_TheGripTheOverflowAndTheTrailingItemsKeepInside() {
    var strip = new ToolStrip { AutoSize = false, Bounds = new(0, 0, 80, 40), Padding = _padding, GripStyle = ToolStripGripStyle.Visible };
    for (var i = 0; i < 6; ++i)
      strip.Items.Add(new ToolStripButton("Item " + i));
    Show(strip, out _);
    Assert.That((strip.GripRectangle.Location, strip.OverflowButtonBounds), Is.EqualTo((new Point(9 + 2, 4 + 2), new Rectangle(80 - 7 - ToolStrip.ChevronWidth, 4, ToolStrip.ChevronWidth, 34))));
  }

  [Test]
  public void Given_AToolStrip_When_ItHasAPadding_Then_ItsRowInAPanelIsLargerByIt() {
    ToolStrip plain = new(new ToolStripButton("a")), padded = new(new ToolStripButton("a")) { Padding = _padding };
    Show(plain, out _);
    Show(padded, out _);
    Assert.That(padded.PanelSize(), Is.EqualTo(plain.PanelSize() + new Size(16, 6)));
  }

  [Test]
  public void Given_AMenuStrip_When_ItHasAPadding_Then_MenusOpenBelowTheirItem() {
    var strip = new MenuStrip { AutoSize = false, Bounds = new(0, 0, 300, 40), Padding = _padding };
    var file = new ToolStripMenuItem("File");
    file.DropDownItems.Add("Open");
    strip.Items.Add(file);
    var canvas = Show(strip, out _);
    canvas.ScreenOrigin = new(100, 200);
    Assert.That(file.DropDownLocation, Is.EqualTo(new Point(100 + 9, 200 + 38)));
  }

  [Test]
  public void Given_AHostedControl_When_TheStripHasAPadding_Then_ItSitsInside() {
    foreach (var strip in new ToolStripBase[] { new ToolStrip(), new StatusStrip() }) {
      strip.AutoSize = false;
      strip.Bounds = new(0, 0, 300, 40);
      var box = new Panel { Size = new(50, 10) };
      strip.Items.Add(new ToolStripControlHost(box));
      Show(strip, out _);
      var before = box.Location;
      strip.Padding = _padding;
      Assert.That((box.Left, box.Top), Is.EqualTo((before.X + 9, before.Y + 4)), strip.GetType().Name);
    }
  }
}
