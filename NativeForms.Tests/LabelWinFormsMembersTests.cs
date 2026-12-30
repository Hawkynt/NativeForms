using System.Drawing;
using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #443: <see cref="Label.AutoEllipsis"/>, the image-list members and the changed events. The headless
/// backend measures 7 px per character and 16 px per line.
/// </summary>
[TestFixture]
internal sealed class LabelWinFormsMembersTests {
  private const int _Icon = 16;

  private static HeadlessBackend Realize(Control control) {
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(control);
    Application.Run(form, backend);
    return backend;
  }

  private static HeadlessCanvasPeer CanvasOf(HeadlessBackend backend) => backend.Created.OfType<HeadlessCanvasPeer>().First();

  private static ImageList Images(int count, params string[] keys) {
    var images = new ImageList(_Icon);
    for (var i = 0; i < count; ++i) {
      var pixels = new int[_Icon * _Icon];
      Array.Fill(pixels, i + 1);
      if (i < keys.Length)
        images.Add(keys[i], pixels);
      else
        images.Add(pixels);
    }

    return images;
  }

  private static int[] DrawnIndices(RecordingGraphics g) => [.. g.DrawnImages.Select(i => ((HeadlessImage)i).Pixels![0] - 1)];

  [TearDown]
  public void RestorePromotion() => Application.PreferNativeWidgets = true;

  [Test]
  public void Defaults_match_Windows_Forms() {
    var label = new Label();

    Assert.Multiple(() => {
      Assert.That(label.AutoEllipsis, Is.False);
      Assert.That(label.ImageList, Is.Null);
      Assert.That(label.ImageIndex, Is.EqualTo(-1));
      Assert.That(label.ImageKey, Is.Empty);
      Assert.That(label.FlatStyle, Is.EqualTo(FlatStyle.Standard));
    });
  }

  [Test]
  public void FlatStyle_is_kept_and_changes_nothing_drawn() {
    var label = new Label { Text = "Flat", Bounds = new(0, 0, 100, 20), Padding = new(1) };
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(label);
    Application.Run(form, backend);
    var canvas = (HeadlessCanvasPeer)label.Peer!;
    var before = canvas.RaisePaint().Operations;

    label.FlatStyle = FlatStyle.Flat;

    Assert.Multiple(() => {
      Assert.That(label.FlatStyle, Is.EqualTo(FlatStyle.Flat));
      Assert.That(canvas.RaisePaint().Operations, Is.EqualTo(before));
      Assert.That(() => label.FlatStyle = (FlatStyle)42, Throws.InstanceOf<ArgumentOutOfRangeException>());
    });
  }

  [Test]
  public void Given_AutoEllipsis_and_text_wider_than_the_label_then_the_widget_ellipsizes_and_a_tip_shows_the_full_text() {
    var label = new Label { Text = "A caption far too long for it", Bounds = new(0, 0, 70, 20), AutoEllipsis = true };
    var backend = Realize(label);

    Assert.Multiple(() => {
      Assert.That(label.IsNativeWidget, Is.True, "the platform static ellipsizes by itself");
      Assert.That(backend.Created.OfType<HeadlessLabelPeer>().Single().AutoEllipsis, Is.True);
      Assert.That(label.EllipsisToolTipText, Is.EqualTo("A caption far too long for it"));
    });

    label.Width = 400;
    Assert.That(label.EllipsisToolTipText, Is.Null, "the whole text fits, so there is nothing to tip");

    label.Text = "Another text that is longer than four hundred pixels once it is measured";
    Assert.That(label.EllipsisToolTipText, Is.EqualTo(label.Text));

    label.AutoEllipsis = false;
    Assert.That(label.EllipsisToolTipText, Is.Null);
  }

  [Test]
  public void A_painted_label_ends_a_line_that_does_not_fit_in_an_ellipsis() {
    var label = new Label { Text = "A caption far too long", Bounds = new(0, 0, 70, 16), AutoEllipsis = true, AutoSize = true };
    label.MaximumSize = new(70, 16);
    label.UseNativeWidget = false;
    var g = CanvasOf(Realize(label)).RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.DrewText("…"), Is.True, string.Join("\n", g.Operations));
      Assert.That(g.DrewText("A caption far too long"), Is.False);
    });
  }

  [Test]
  public void A_painted_wrapping_label_cuts_its_last_visible_line() {
    var label = new Label { Text = "one two three four five six seven", Bounds = new(0, 0, 70, 32), AutoEllipsis = true, UseNativeWidget = false };
    var g = CanvasOf(Realize(label)).RaisePaint();
    var texts = g.Operations.Where(o => o.StartsWith("text ", StringComparison.Ordinal)).ToList();

    Assert.Multiple(() => {
      Assert.That(texts, Has.Count.EqualTo(2), "only the two lines the height holds");
      Assert.That(texts[1], Does.Contain("…"), "the second carries the rest, cut");
      Assert.That(label.EllipsisToolTipText, Is.EqualTo(label.Text));
    });
  }

  [Test]
  public void Without_AutoEllipsis_a_painted_line_is_drawn_whole() {
    var label = new Label { Text = "A caption far too long", Bounds = new(0, 0, 70, 16), AutoSize = true, MaximumSize = new(70, 16), UseNativeWidget = false };
    var g = CanvasOf(Realize(label)).RaisePaint();

    Assert.That(g.DrewText("…"), Is.False);
  }

  [Test]
  public void ImageIndex_draws_the_list_entry_and_moves_the_label_to_the_painter() {
    using var images = Images(3);
    var label = new Label { Text = "Save", Bounds = new(0, 0, 120, 24) };
    var backend = Realize(label);
    Assert.That(label.IsNativeWidget, Is.True);

    label.ImageList = images;
    Assert.That(label.IsNativeWidget, Is.True, "a list alone shows nothing");

    label.ImageIndex = 2;
    Assert.Multiple(() => {
      Assert.That(label.IsNativeWidget, Is.False);
      Assert.That(DrawnIndices(CanvasOf(backend).RaisePaint()), Is.EqualTo(new[] { 2 }));
    });

    label.ImageIndex = -1;
    Assert.That(label.IsNativeWidget, Is.True, "back on the widget once no entry is shown");
  }

  [Test]
  public void ImageKey_picks_by_name_and_the_two_clear_each_other() {
    using var images = Images(3, "open", "save", "close");
    var label = new Label { Text = "Save", Bounds = new(0, 0, 120, 24), ImageList = images, ImageIndex = 0 };
    var backend = Realize(label);

    label.ImageKey = "CLOSE";
    Assert.Multiple(() => {
      Assert.That(label.ImageIndex, Is.EqualTo(-1), "setting the key clears the index");
      Assert.That(DrawnIndices(CanvasOf(backend).RaisePaint()), Is.EqualTo(new[] { 2 }), "keys match in any case");
    });

    label.ImageIndex = 1;
    Assert.Multiple(() => {
      Assert.That(label.ImageKey, Is.Empty, "setting the index clears the key");
      Assert.That(DrawnIndices(CanvasOf(backend).RaisePaint()), Is.EqualTo(new[] { 1 }));
    });

    label.ImageIndex = 7;
    Assert.That(label.IsNativeWidget, Is.True, "an index past the list shows nothing");
    Assert.That(() => label.ImageIndex = -2, Throws.TypeOf<ArgumentOutOfRangeException>());
  }

  [Test]
  public void An_Image_of_its_own_wins_over_the_list() {
    using var images = Images(2);
    var own = new HeadlessImage(10, 10);
    var label = new Label { Text = "x", Bounds = new(0, 0, 120, 24), ImageList = images, ImageIndex = 1, Image = own };
    var g = CanvasOf(Realize(label)).RaisePaint();

    Assert.That(g.DrawnImages, Is.EqualTo(new[] { own }));
  }

  [Test]
  public void AutoSize_makes_room_for_the_list_image() {
    using var images = Images(1);
    var label = new Label { Text = "abc", ImageList = images, ImageIndex = 0, AutoSize = true };
    Realize(label);

    Assert.That(label.Size, Is.EqualTo(new Size(_Icon + ContentLayout.Gap + 21, 16)));
  }

  [Test]
  public void TextAlignChanged_and_AutoSizeChanged_are_raised_on_a_change_only() {
    var label = new Label();
    var aligned = 0;
    var sized = 0;
    label.TextAlignChanged += (_, _) => ++aligned;
    label.AutoSizeChanged += (_, _) => ++sized;

    label.TextAlign = ContentAlignment.MiddleRight;
    label.TextAlign = ContentAlignment.MiddleRight;
    label.AutoSize = true;
    label.AutoSize = true;

    Assert.That((aligned, sized), Is.EqualTo((1, 1)));
  }
}
