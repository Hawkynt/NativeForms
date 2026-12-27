using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The layout members of a strip item, as Windows Forms has them: the strip places each item through
/// <see cref="ToolStripItem.SetBounds"/>, a moved slot raises <see cref="ToolStripItem.OnBoundsChanged"/> and
/// <see cref="ToolStripItem.OnLayout"/>, <see cref="ToolStripItem.DefaultSize"/> is the size before one is set,
/// <see cref="ToolStripItem.SetVisibleCore"/> is what <c>Visible</c> and <c>Available</c> set, and
/// <see cref="ToolStripItem.Anchor"/>/<see cref="ToolStripItem.Dock"/> are kept.
/// </summary>
[TestFixture]
internal sealed class ToolStripItemBoundsTests {
  private static ToolStrip CreateStrip(int width = 300) {
    var strip = new ToolStrip { Bounds = new(0, 0, width, 28) };
    var form = new Form();
    form.Controls.Add(strip);
    Application.Run(form, new HeadlessBackend());
    return strip;
  }

  private sealed class Probe(string text) : ToolStripButton(text) {
    public List<string> Calls { get; } = [];

    public int Shift { get; set; }

    public Size Designed { get; init; }

    protected override Size DefaultSize => this.Designed;

    protected internal override void SetBounds(Rectangle bounds) {
      this.Calls.Add($"set {bounds.X}");
      base.SetBounds(bounds with { X = bounds.X + this.Shift });
    }

    protected override void OnBoundsChanged() {
      this.Calls.Add("bounds");
      base.OnBoundsChanged();
    }

    protected override void OnLayout(LayoutEventArgs e) {
      this.Calls.Add($"layout {e.AffectedProperty}");
      base.OnLayout(e);
    }

    protected internal override void SetVisibleCore(bool visible) {
      this.Calls.Add($"visible {visible}");
      base.SetVisibleCore(visible);
    }

    public void Place(Rectangle bounds) => this.SetBounds(bounds);
  }

  [Test]
  public void Given_a_strip_When_it_lays_out_Then_each_item_is_placed_through_SetBounds_and_an_override_moves_it() {
    var strip = CreateStrip();
    var item = new Probe("Go") { Shift = 5 };
    strip.Items.AddRange(new ToolStripButton("Run"), item);

    var bounds = item.Bounds;

    Assert.Multiple(() => {
      Assert.That(item.Calls, Has.Some.StartsWith("set "));
      Assert.That(bounds.X, Is.EqualTo(int.Parse(item.Calls[^1][4..], System.Globalization.CultureInfo.InvariantCulture) + 5), "the override shifted the slot");
    });
  }

  [Test]
  public void Given_a_laid_out_item_When_an_earlier_one_grows_Then_its_bounds_change_raises_OnBoundsChanged_OnLayout_and_LocationChanged() {
    var strip = CreateStrip();
    var first = new ToolStripButton("Run");
    var item = new Probe("Go");
    strip.Items.AddRange(first, item);
    _ = item.Bounds;
    item.Calls.Clear();
    var moves = 0;
    item.LocationChanged += (_, _) => ++moves;

    first.Text = "Running";
    _ = item.Bounds;

    Assert.Multiple(() => {
      Assert.That(item.Calls.Count(static c => c == "bounds"), Is.EqualTo(1));
      Assert.That(item.Calls, Does.Contain("layout Bounds"));
      Assert.That(item.Calls.IndexOf("bounds"), Is.GreaterThan(item.Calls.IndexOf($"set {item.Bounds.X}")), "placed, then told");
      Assert.That(moves, Is.EqualTo(1));
    });
  }

  [Test]
  public void Given_an_unchanged_layout_When_the_strip_lays_out_again_Then_no_bounds_change_is_raised() {
    var strip = CreateStrip();
    var item = new Probe("Go");
    strip.Items.Add(item);
    _ = item.Bounds;
    item.Calls.Clear();

    strip.PerformLayout();
    strip.Width = 301;
    _ = item.Bounds;

    Assert.That(item.Calls, Has.None.EqualTo("bounds"));
  }

  [Test]
  public void Given_a_laid_out_item_When_code_calls_SetBounds_Then_the_slot_moves_until_the_next_layout() {
    var strip = CreateStrip();
    var item = new Probe("Go");
    strip.Items.Add(item);
    var before = item.Bounds;

    item.Place(new(100, 2, 40, 20));

    Assert.Multiple(() => {
      Assert.That(item.Bounds, Is.EqualTo(new Rectangle(100, 2, 40, 20)));
      Assert.That(item.Calls, Has.Some.EqualTo("bounds"));
    });

    item.Text = "Gone";
    Assert.That(item.Bounds.X, Is.EqualTo(before.X), "the next layout places it again");
  }

  [Test]
  public void Given_an_item_on_no_strip_When_SetBounds_is_called_Then_nothing_happens() {
    var item = new Probe("Go");

    item.Place(new(1, 2, 3, 4));

    Assert.Multiple(() => {
      Assert.That(item.Bounds, Is.EqualTo(Rectangle.Empty));
      Assert.That(item.Calls, Has.None.EqualTo("bounds"));
    });
  }

  [Test]
  public void Given_a_DefaultSize_override_Then_it_is_the_size_until_one_is_set_and_the_strip_honours_it() {
    var strip = CreateStrip();
    var item = new Probe("Go") { Designed = new(60, 20), AutoSize = false };
    strip.Items.Add(item);

    Assert.Multiple(() => {
      Assert.That(item.Size, Is.EqualTo(new Size(60, 20)));
      Assert.That(item.Bounds.Width, Is.EqualTo(60));
      Assert.That(new ToolStripButton("x").Size, Is.EqualTo(Size.Empty), "the base has none: the strip measures the item");
    });

    item.Size = new(30, 20);
    Assert.That(item.Size, Is.EqualTo(new Size(30, 20)));
  }

  [Test]
  public void Given_Visible_or_Available_When_set_Then_SetVisibleCore_does_it() {
    var item = new Probe("Go");
    var changes = 0;
    item.AvailableChanged += (_, _) => ++changes;

    item.Visible = false;
    item.Available = true;

    Assert.Multiple(() => {
      Assert.That(item.Calls, Is.EqualTo(new[] { "visible False", "visible True" }));
      Assert.That(item.Available, Is.True);
      Assert.That(changes, Is.EqualTo(2));
    });
  }

  [Test]
  public void Given_Anchor_and_Dock_Then_they_keep_the_WinForms_defaults_and_what_is_set() {
    var item = new ToolStripButton("Go");
    var defaults = (item.Anchor, item.Dock);

    item.Anchor = AnchorStyles.Top | AnchorStyles.Right;
    item.Dock = DockStyle.Fill;

    Assert.Multiple(() => {
      Assert.That(defaults, Is.EqualTo((AnchorStyles.Top | AnchorStyles.Left, DockStyle.None)));
      Assert.That((item.Anchor, item.Dock), Is.EqualTo((AnchorStyles.Top | AnchorStyles.Right, DockStyle.Fill)));
    });
  }
}
