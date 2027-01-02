using System.Drawing;
using Hawkynt.NativeForms.ComponentModel;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>The item-level members of #460: display style, alignment, images, appearance, merge settings,
/// mouse events and the Available/Visible pair.</summary>
[TestFixture]
internal sealed class ToolStripItemBehaviorTests {
  private static ToolStrip CreateStrip(out HeadlessCanvasPeer canvas, out HeadlessBackend backend, int width = 300) {
    var strip = new ToolStrip { Bounds = new(0, 0, width, 28) };
    backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(strip);
    Application.Run(form, backend);
    canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    canvas.ScreenOrigin = new(50, 80);
    return strip;
  }

  [Test]
  public void Image_display_style_draws_only_the_image_and_keeps_the_text_as_tooltip() {
    var strip = CreateStrip(out var canvas, out var backend);
    var button = new ToolStripButton("Save") {
      Image = backend.CreateImage(16, 16, new int[256]),
      DisplayStyle = ToolStripItemDisplayStyle.Image,
    };
    strip.Items.Add(button);

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.Operations.Exists(o => o.StartsWith("image 16x16")), Is.True);
      Assert.That(g.DrewText("Save"), Is.False);
      Assert.That(button.ToolTipText, Is.EqualTo("Save"));
      Assert.That(button.Bounds.Width, Is.EqualTo(16 + (2 * ToolStrip.ButtonPadding)));
    });
  }

  [Test]
  public void Text_display_style_draws_only_the_text() {
    var strip = CreateStrip(out var canvas, out var backend);
    strip.Items.Add(new ToolStripButton("Save") {
      Image = backend.CreateImage(16, 16, new int[256]),
      DisplayStyle = ToolStripItemDisplayStyle.Text,
    });

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.Operations.Exists(o => o.StartsWith("image ")), Is.False);
      Assert.That(g.DrewText("Save"), Is.True);
    });
  }

  [Test]
  public void DisplayStyle_change_raises_its_event() {
    var button = new ToolStripButton("Save");
    var raised = 0;
    button.DisplayStyleChanged += (_, _) => ++raised;

    button.DisplayStyle = ToolStripItemDisplayStyle.Text;
    button.DisplayStyle = ToolStripItemDisplayStyle.Text;

    Assert.That(raised, Is.EqualTo(1));
  }

  [Test]
  public void AutoToolTip_off_leaves_the_tooltip_empty() {
    var button = new ToolStripButton("Save") { AutoToolTip = false };

    Assert.That(button.ToolTipText, Is.Null.Or.Empty);
  }

  [Test]
  public void Right_aligned_items_sit_at_the_far_end_of_the_strip() {
    var strip = CreateStrip(out _, out _);
    var left = new ToolStripButton("Run");
    var right = new ToolStripButton("Help") { Alignment = ToolStripItemAlignment.Right };
    strip.Items.Add(left);
    strip.Items.Add(right);

    Assert.Multiple(() => {
      Assert.That(left.Bounds.X, Is.Zero);
      Assert.That(right.Bounds.Right, Is.EqualTo(300));
    });
  }

  [Test]
  public void Right_aligned_status_label_sits_at_the_right_end() {
    var strip = new StatusStrip { Bounds = new(0, 0, 300, 22), SizingGrip = false };
    var form = new Form();
    form.Controls.Add(strip);
    Application.Run(form, new HeadlessBackend());
    var left = new ToolStripStatusLabel("Ready");
    var right = new ToolStripStatusLabel("Ln 1") { Alignment = ToolStripItemAlignment.Right };
    strip.Items.Add(left);
    strip.Items.Add(right);

    Assert.Multiple(() => {
      Assert.That(left.Bounds.X, Is.Zero);
      Assert.That(right.Bounds.Right, Is.EqualTo(300));
    });
  }

  [Test]
  public void TextImageRelation_ImageAboveText_stacks_icon_over_caption() {
    var strip = CreateStrip(out var canvas, out var backend, 300);
    strip.Height = 50;
    strip.Items.Add(new ToolStripButton("Run") {
      Image = backend.CreateImage(16, 16, new int[256]),
      TextImageRelation = TextImageRelation.ImageAboveText,
    });

    var g = canvas.RaisePaint();
    var image = g.Operations.Find(o => o.StartsWith("image 16x16 @"))!;
    var text = g.Operations.Find(o => o.StartsWith("text \"Run\""))!;
    var imageY = int.Parse(image.Split('@')[1].Split(',')[1]);
    var textY = int.Parse(text.Split('@')[1].Split(',')[1]);

    Assert.That(textY, Is.GreaterThanOrEqualTo(imageY + 16));
  }

  [Test]
  public void ImageTransparentColor_keys_that_colour_out_of_the_image() {
    var strip = CreateStrip(out var canvas, out _);
    var pixels = new int[4];
    Array.Fill(pixels, unchecked((int)0xFFFF00FF));
    pixels[0] = unchecked((int)0xFF000000);
    strip.Items.Add(new ToolStripButton("Run") {
      Image = new AnimatedImage(new DecodedImage(2, 2, [new ImageFrame(pixels, 0)], 0)),
      ImageScaling = ToolStripItemImageScaling.None,
      ImageTransparentColor = Color.Magenta,
    });

    var drawn = (HeadlessImage)canvas.RaisePaint().DrawnImages.Last();

    Assert.Multiple(() => {
      Assert.That(drawn.Pixels![0], Is.EqualTo(unchecked((int)0xFF000000)));
      Assert.That(drawn.Pixels[1] >>> 24, Is.Zero, "magenta became transparent");
      Assert.That(pixels[1], Is.EqualTo(unchecked((int)0xFFFF00FF)), "the source image is left alone");
    });
  }

  [Test]
  public void ImageScaling_None_draws_the_image_at_its_own_size() {
    var strip = CreateStrip(out var canvas, out var backend);
    strip.Items.Add(new ToolStripButton("Run") {
      Image = backend.CreateImage(10, 10, new int[100]),
      ImageScaling = ToolStripItemImageScaling.None,
    });

    var g = canvas.RaisePaint();

    Assert.That(g.Operations.Exists(o => o.StartsWith("image 10x10 @") && o.EndsWith(",10,10")), Is.True);
  }

  [Test]
  public void BackColor_and_ForeColor_paint_the_item() {
    var strip = CreateStrip(out var canvas, out _);
    strip.Items.Add(new ToolStripButton("Run") { BackColor = Color.Red, ForeColor = Color.Blue });

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.Operations, Does.Contain("fill #FFFF0000 0,0,29,28"));
      Assert.That(g.Operations.Exists(o => o.StartsWith("text \"Run\" #FF0000FF")), Is.True);
    });
  }

  [Test]
  public void Margin_spaces_the_items_apart() {
    var strip = CreateStrip(out _, out _);
    var first = new ToolStripButton("Run") { Margin = new Padding(0, 0, 5, 0) };
    var second = new ToolStripButton("Go");
    strip.Items.Add(first);
    strip.Items.Add(second);

    Assert.That(second.Bounds.X, Is.EqualTo(first.Bounds.Right + 5));
  }

  [Test]
  public void Vertical_text_direction_paints_rotated_text() {
    var strip = CreateStrip(out var canvas, out _);
    strip.Height = 60;
    strip.Items.Add(new ToolStripButton("Run") { TextDirection = ToolStripTextDirection.Vertical90 });

    var g = canvas.RaisePaint();

    Assert.That(g.Operations.Exists(o => o.StartsWith("vtext \"Run\"") && o.Contains(" cw ")), Is.True);
  }

  [Test]
  public void Text_direction_inherits_the_strip_setting() {
    var strip = new ToolStrip { TextDirection = ToolStripTextDirection.Vertical270 };
    var button = new ToolStripButton("Run");
    strip.Items.Add(button);

    Assert.Multiple(() => {
      Assert.That(button.TextDirection, Is.EqualTo(ToolStripTextDirection.Inherit));
      Assert.That(button.EffectiveTextDirection, Is.EqualTo(ToolStripTextDirection.Vertical270));
      button.TextDirection = ToolStripTextDirection.Horizontal;
      Assert.That(button.EffectiveTextDirection, Is.EqualTo(ToolStripTextDirection.Horizontal));
    });
  }

  [Test]
  public void Owner_and_OwnerChanged_follow_the_collection() {
    var strip = new ToolStrip();
    var button = new ToolStripButton("Run");
    var changes = 0;
    button.OwnerChanged += (_, _) => ++changes;

    strip.Items.Add(button);
    Assert.That(button.Owner, Is.SameAs(strip));

    strip.Items.Remove(button);
    Assert.Multiple(() => {
      Assert.That(button.Owner, Is.Null);
      Assert.That(changes, Is.EqualTo(2));
    });
  }

  [Test]
  public void OwnerItem_of_a_drop_down_item_is_the_parent_menu_item() {
    var file = new ToolStripMenuItem("File");
    var open = new ToolStripMenuItem("Open");
    file.DropDownItems.Add(open);

    Assert.That(open.OwnerItem, Is.SameAs(file));
  }

  [Test]
  public void Available_hides_the_item_from_the_layout_and_raises_both_events() {
    var strip = CreateStrip(out _, out _);
    var first = new ToolStripButton("Run");
    var second = new ToolStripButton("Go");
    strip.Items.Add(first);
    strip.Items.Add(second);
    int available = 0, visible = 0;
    first.AvailableChanged += (_, _) => ++available;
    first.VisibleChanged += (_, _) => ++visible;

    first.Available = false;

    Assert.Multiple(() => {
      Assert.That(available, Is.EqualTo(1));
      Assert.That(visible, Is.EqualTo(1));
      Assert.That(first.Visible, Is.False);
      Assert.That(second.Bounds.X, Is.Zero);
    });
  }

  [Test]
  public void Visible_reads_false_while_the_strip_is_hidden_but_Available_keeps_the_setting() {
    var strip = new ToolStrip { Visible = false };
    var button = new ToolStripButton("Run");
    strip.Items.Add(button);

    Assert.Multiple(() => {
      Assert.That(button.Available, Is.True);
      Assert.That(button.Visible, Is.False);
    });
  }

  [Test]
  public void Mouse_events_arrive_in_item_coordinates() {
    var strip = CreateStrip(out var canvas, out _);
    strip.Items.Add(new ToolStripButton("Run"));
    var second = new ToolStripButton("Go");
    strip.Items.Add(second);
    var log = new List<string>();
    second.MouseEnter += (_, _) => log.Add("enter");
    second.MouseMove += (_, e) => log.Add($"move {e.X},{e.Y}");
    second.MouseDown += (_, e) => log.Add($"down {e.X},{e.Y}");
    second.MouseUp += (_, e) => log.Add($"up {e.X},{e.Y}");
    second.MouseLeave += (_, _) => log.Add("leave");

    canvas.RaiseMouseMove(33, 5);
    canvas.RaiseMouseDown(33, 5);
    canvas.RaiseMouseUp(33, 5);
    canvas.RaiseMouseMove(5, 5);

    Assert.That(log, Is.EqualTo(new[] { "enter", "move 4,5", "down 4,5", "up 4,5", "leave" }));
  }

  [Test]
  public void MouseHover_fires_once_the_pointer_rests_on_the_item() {
    var strip = CreateStrip(out var canvas, out var backend);
    strip.ShowItemToolTips = false;
    var button = new ToolStripButton("Run");
    strip.Items.Add(button);
    var hovers = 0;
    button.MouseHover += (_, _) => ++hovers;

    canvas.RaiseMouseMove(5, 5);
    Assert.That(hovers, Is.Zero);
    backend.Timers.Single().FireTick();

    Assert.That(hovers, Is.EqualTo(1));
  }

  [Test]
  public void Selected_follows_the_hover_and_raises_SelectedChanged() {
    var strip = CreateStrip(out var canvas, out _);
    var button = new ToolStripButton("Run");
    strip.Items.Add(button);
    var changes = 0;
    button.SelectedChanged += (_, _) => ++changes;

    canvas.RaiseMouseMove(5, 5);
    Assert.That(button.Selected, Is.True);
    canvas.RaiseMouseLeave();

    Assert.Multiple(() => {
      Assert.That(button.Selected, Is.False);
      Assert.That(changes, Is.EqualTo(2));
    });
  }

  [Test]
  public void Pressed_is_true_only_while_the_button_is_held() {
    var strip = CreateStrip(out var canvas, out _);
    var button = new ToolStripButton("Run");
    strip.Items.Add(button);

    canvas.RaiseMouseDown(5, 5);
    Assert.That(button.Pressed, Is.True);
    canvas.RaiseMouseUp(5, 5);

    Assert.That(button.Pressed, Is.False);
  }

  [Test]
  public void DoubleClick_fires_only_when_enabled() {
    var strip = CreateStrip(out var canvas, out _);
    var button = new ToolStripButton("Run");
    strip.Items.Add(button);
    var doubles = 0;
    button.DoubleClick += (_, _) => ++doubles;

    void ClickTwice() {
      for (var i = 0; i < 2; ++i) {
        canvas.RaiseMouseDown(5, 5);
        canvas.RaiseMouseUp(5, 5);
      }
    }

    ClickTwice();
    Assert.That(doubles, Is.Zero, "DoubleClickEnabled is off by default");

    button.DoubleClickEnabled = true;
    ClickTwice();
    Assert.That(doubles, Is.EqualTo(1));
  }

  [Test]
  public void Paint_event_runs_after_the_item_is_drawn_with_its_slot_as_clip() {
    var strip = CreateStrip(out var canvas, out _);
    strip.Items.Add(new ToolStripButton("Run"));
    var second = new ToolStripButton("Go");
    strip.Items.Add(second);
    Rectangle? clip = null;
    second.Paint += (_, e) => clip = e.ClipRectangle;

    canvas.RaisePaint();

    Assert.That(clip, Is.EqualTo(second.Bounds));
  }

  [Test]
  public void LocationChanged_fires_when_an_earlier_item_moves_this_one() {
    var strip = CreateStrip(out _, out _);
    var first = new ToolStripButton("Run");
    var second = new ToolStripButton("Go");
    strip.Items.Add(first);
    strip.Items.Add(second);
    _ = second.Bounds;
    var moves = 0;
    second.LocationChanged += (_, _) => ++moves;

    first.Text = "Running";
    _ = second.Bounds;

    Assert.That(moves, Is.EqualTo(1));
  }

  [Test]
  public void CommandParameter_reaches_the_command_and_the_events_fire() {
    object? received = null;
    var command = new RelayCommand<string>(p => received = p);
    var button = new ToolStripButton("Run");
    int commandChanges = 0, parameterChanges = 0;
    button.CommandChanged += (_, _) => ++commandChanges;
    button.CommandParameterChanged += (_, _) => ++parameterChanges;

    button.Command = command;
    button.CommandParameter = "now";
    button.PerformClick();

    Assert.Multiple(() => {
      Assert.That(received, Is.EqualTo("now"));
      Assert.That(commandChanges, Is.EqualTo(1));
      Assert.That(parameterChanges, Is.EqualTo(1));
    });
  }

  [Test]
  public void CommandCanExecuteChanged_follows_the_command() {
    var enabled = true;
    var command = new RelayCommand(() => { }, () => enabled);
    var button = new ToolStripButton("Run") { Command = command };
    var raised = 0;
    button.CommandCanExecuteChanged += (_, _) => ++raised;

    enabled = false;
    command.RaiseCanExecuteChanged();

    Assert.Multiple(() => {
      Assert.That(raised, Is.EqualTo(1));
      Assert.That(button.Enabled, Is.False);
    });
  }

  [Test]
  public void QueryAccessibilityHelp_lets_a_handler_supply_help() {
    var button = new ToolStripButton("Run");
    button.QueryAccessibilityHelp += (_, e) => e.HelpString = "Runs the build";

    var args = button.QueryAccessibilityHelpArgs();

    Assert.That(args?.HelpString, Is.EqualTo("Runs the build"));
  }

  [Test]
  public void Accessibility_defaults_follow_the_item_kind() {
    Assert.Multiple(() => {
      Assert.That(new ToolStripButton("Run").EffectiveAccessibleRole, Is.EqualTo(AccessibleRole.PushButton));
      Assert.That(new ToolStripMenuItem("Run").EffectiveAccessibleRole, Is.EqualTo(AccessibleRole.MenuItem));
      Assert.That(new ToolStripButton("Run") { AccessibleRole = AccessibleRole.Link }.EffectiveAccessibleRole, Is.EqualTo(AccessibleRole.Link));
      Assert.That(new ToolStripButton("Run") { AccessibleName = "Build" }.EffectiveAccessibleName, Is.EqualTo("Build"));
    });
  }

  [Test]
  public void Name_finds_the_item_by_key() {
    var strip = new ToolStrip();
    var save = new ToolStripButton("Save") { Name = "saveButton" };
    var file = new ToolStripMenuItem("File") { Name = "fileMenu" };
    var open = new ToolStripMenuItem("Open") { Name = "openItem" };
    file.DropDownItems.Add(open);
    strip.Items.Add(save);
    strip.Items.Add(file);

    Assert.Multiple(() => {
      Assert.That(strip.Items["saveButton"], Is.SameAs(save));
      Assert.That(strip.Items["SAVEBUTTON"], Is.SameAs(save));
      Assert.That(strip.Items["missing"], Is.Null);
      Assert.That(strip.Items.ContainsKey("fileMenu"), Is.True);
      Assert.That(strip.Items.IndexOfKey("fileMenu"), Is.EqualTo(1));
      Assert.That(strip.Items.Find("openItem", false), Is.Empty);
      Assert.That(strip.Items.Find("openItem", true), Is.EqualTo(new[] { open }));
    });

    strip.Items.RemoveByKey("saveButton");
    Assert.That(strip.Items.Contains(save), Is.False);
  }

  [Test]
  public void Adding_an_item_to_another_strip_moves_it() {
    var first = new ToolStrip();
    var second = new ToolStrip();
    var button = new ToolStripButton("Run");
    first.Items.Add(button);

    second.Items.Add(button);

    Assert.Multiple(() => {
      Assert.That(first.Items, Is.Empty);
      Assert.That(button.Owner, Is.SameAs(second));
    });
  }

  [Test]
  public void Merge_settings_default_to_append_without_index() {
    var button = new ToolStripButton("Run");

    Assert.Multiple(() => {
      Assert.That(button.MergeAction, Is.EqualTo(MergeAction.Append));
      Assert.That(button.MergeIndex, Is.EqualTo(-1));
    });
  }
}
