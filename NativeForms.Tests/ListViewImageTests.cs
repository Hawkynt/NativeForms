using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The image lists of <see cref="ListView"/> beyond the item icons (#451): <see cref="ListView.StateImageList"/>
/// in the check slot and <see cref="ListView.GroupImageList"/> before a group caption. Rows are 22 px, the
/// Details header too.
/// </summary>
[TestFixture]
internal sealed class ListViewImageTests {
  private static string Hex(Color c) => $"#{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}";

  private static ListView Make(out HeadlessCanvasPeer canvas) {
    var list = new ListView { Bounds = new(0, 0, 300, 200) };
    list.Columns.Add(new ColumnHeader("Name", 200));
    list.Items.AddRange([new ListViewItem("One"), new ListViewItem("Two")]);
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(list);
    Application.Run(form, backend);
    canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    return list;
  }

  private static ImageList States(int count, int size = 16) {
    var images = new ImageList(size);
    for (var i = 0; i < count; ++i)
      images.Add(new int[size * size]);

    return images;
  }

  [Test]
  public void With_CheckBoxes_the_state_images_replace_the_check_box() {
    var list = Make(out var canvas);
    using var states = States(2);
    list.CheckBoxes = true;
    list.StateImageList = states;

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.Operations.Count(o => o.StartsWith("image ") && o.Contains("@2,")), Is.EqualTo(2), "one state image per row, at the slot");
      Assert.That(g.TextRects.Single(t => t.Text == "One").Bounds.X, Is.GreaterThanOrEqualTo(2 + 16), "the label follows the slot");
    });
  }

  [Test]
  public void A_click_on_a_state_image_toggles_the_check() {
    var list = Make(out var canvas);
    using var states = States(2);
    list.CheckBoxes = true;
    list.StateImageList = states;

    canvas.RaiseMouseDown(10, 30);

    Assert.That(list.Items[0].Checked, Is.True);
  }

  [Test]
  public void Without_CheckBoxes_an_item_shows_the_state_image_it_names() {
    var list = Make(out var canvas);
    using var states = States(3);
    list.StateImageList = states;
    list.Items[1].StateImageIndex = 2;

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.Operations.Count(o => o.StartsWith("image ")), Is.EqualTo(1), "only the item that names one");
      Assert.That(g.TextRects.Single(t => t.Text == "One").Bounds.X, Is.GreaterThanOrEqualTo(2 + 16), "every item keeps the slot");
      Assert.That(new ListViewItem().StateImageIndex, Is.EqualTo(-1));
    });
  }

  [Test]
  public void A_group_header_shows_its_title_image_before_the_caption() {
    var list = Make(out var canvas);
    using var images = States(1);
    var group = new ListViewGroup("Docs") { TitleImageIndex = 0 };
    list.Groups.Add(group);
    list.Items[0].Group = group;
    list.GroupImageList = images;

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.Operations.Any(o => o.StartsWith("image ") && o.Contains("@4,25,16,16")), Is.True, "centered in the 22 px header row under the column header");
      Assert.That(g.TextRects.Single(t => t.Text == "Docs").Bounds.X, Is.GreaterThanOrEqualTo(4 + 16));
    });
  }

  [Test]
  public void A_title_image_can_be_named_by_key() {
    var group = new ListViewGroup("Docs") { TitleImageKey = "folder" };

    Assert.Multiple(() => {
      Assert.That(group.TitleImageKey, Is.EqualTo("folder"));
      Assert.That(group.TitleImageIndex, Is.EqualTo(-1));
    });
  }
}
