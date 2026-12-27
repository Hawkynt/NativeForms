using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #349: <see cref="ToolStripPanel"/> keeps tool strips in rows (<see cref="ToolStripPanelRow"/>): strips stand side by
/// side at the offsets they ask for, rows stack across the panel, the panel is as thick as its rows, a vertical
/// panel turns its tool strips, and <see cref="ToolStripPanel.Join(ToolStripBase, Point)"/> and moving a strip raft it
/// between rows. A 400 × 300 form.
/// </summary>
[TestFixture]
internal sealed class ToolStripPanelTests {
  private static (Form Form, ToolStripPanel Panel) Scene(DockStyle dock = DockStyle.Top) {
    var form = new Form { Bounds = new(0, 0, 400, 300) };
    var panel = new ToolStripPanel { Dock = dock };
    form.Controls.Add(panel);
    form.RealizeWindow(new HeadlessBackend());
    return (form, panel);
  }

  private static ToolStrip Strip(int buttons = 2) {
    var strip = new ToolStrip();
    for (var i = 0; i < buttons; ++i)
      strip.Items.Add(new ToolStripButton("B" + (i + 1)));

    return strip;
  }

  [Test]
  public void Given_an_empty_docked_panel_then_it_takes_no_room() {
    var (_, panel) = Scene();

    Assert.Multiple(() => {
      Assert.That(panel.Height, Is.Zero);
      Assert.That(panel.Rows, Is.Empty);
      Assert.That(panel.Orientation, Is.EqualTo(Orientation.Horizontal));
      Assert.That(panel.RowMargin, Is.EqualTo(new Padding(3, 0, 0, 0)));
    });
  }

  [Test]
  public void Given_a_strip_added_then_it_sits_in_the_first_row_after_the_row_margin_and_the_panel_is_as_thick_as_it() {
    var (_, panel) = Scene();
    var strip = Strip();

    panel.Controls.Add(strip);

    var row = panel.Rows.Single();
    Assert.Multiple(() => {
      Assert.That(strip.Location, Is.EqualTo(new Point(3, 0)));
      Assert.That(strip.Size, Is.EqualTo(strip.PanelSize()));
      Assert.That(panel.Height, Is.EqualTo(strip.Height));
      Assert.That(row.Controls, Is.EqualTo(new Control[] { strip }));
      Assert.That(row.ToolStripPanel, Is.SameAs(panel));
      Assert.That(row.Bounds, Is.EqualTo(new Rectangle(3, 0, 397, strip.Height)));
      Assert.That(row.Margin, Is.EqualTo(panel.RowMargin));
      Assert.That(strip.GripStyle, Is.EqualTo(ToolStripGripStyle.Visible), "the grip moves a strip in a panel, so it shows there");
    });
  }

  [Test]
  public void Given_the_designer_order_then_each_strip_joins_the_row_at_its_location() {
    var (_, panel) = Scene();
    var (first, second, third) = (Strip(), Strip(), Strip(3));

    panel.BeginInit();
    panel.Controls.Add(first);
    panel.Controls.Add(second);
    panel.Controls.Add(third);
    first.Location = new(3, 0);
    second.Location = new(3, 25);
    third.Location = new(150, 0);
    panel.EndInit();

    var rows = panel.Rows;
    Assert.Multiple(() => {
      Assert.That(rows, Has.Length.EqualTo(2));
      Assert.That(rows[0].Controls, Is.EqualTo(new Control[] { first, third }));
      Assert.That(rows[1].Controls, Is.EqualTo(new Control[] { second }));
      Assert.That(third.Location, Is.EqualTo(new Point(150, 0)));
      Assert.That(second.Location, Is.EqualTo(new Point(3, first.Height)));
      Assert.That(panel.Height, Is.EqualTo(first.Height + second.Height));
    });
  }

  [Test]
  public void Given_two_strips_in_a_row_then_the_second_is_pushed_past_the_first_and_springs_back_when_it_leaves() {
    var (_, panel) = Scene();
    var (first, second) = (Strip(4), Strip());
    panel.Join(first, 0, 0);
    panel.Join(second, 20, 0);

    Assert.That(second.Left, Is.EqualTo(first.Right), "pushed along by the first");

    panel.Controls.Remove(first);

    Assert.Multiple(() => {
      Assert.That(second.Left, Is.EqualTo(20), "back at the offset it asked for");
      Assert.That(panel.Rows.Single().Controls, Is.EqualTo(new Control[] { second }));
    });
  }

  [Test]
  public void Join_without_a_place_puts_the_strip_first_in_the_first_row() {
    var (_, panel) = Scene();
    var (first, second) = (Strip(), Strip());
    panel.Join(first);

    panel.Join(second);

    Assert.Multiple(() => {
      Assert.That(panel.Rows.Single().Controls, Is.EqualTo(new Control[] { second, first }));
      Assert.That(second.Left, Is.EqualTo(3));
      Assert.That(first.Left, Is.EqualTo(second.Right));
    });
  }

  [Test]
  public void Join_by_row_puts_the_strip_at_the_end_of_that_row_or_in_a_new_last_row() {
    var (_, panel) = Scene();
    var (first, second, third) = (Strip(), Strip(), Strip());
    panel.Join(first);

    panel.Join(second, 0);
    var secondLeft = second.Left;
    panel.Join(third, 5);

    var rows = panel.Rows;
    Assert.Multiple(() => {
      Assert.That(secondLeft, Is.EqualTo(first.Right), "laid out as it joins");
      Assert.That(rows, Has.Length.EqualTo(2));
      Assert.That(rows[0].Controls, Is.EqualTo(new Control[] { first, second }));
      Assert.That(rows[1].Controls, Is.EqualTo(new Control[] { third }));
      Assert.That(() => panel.Join(third, -1), Throws.InstanceOf<ArgumentOutOfRangeException>());
      Assert.That(() => panel.Join(null!), Throws.ArgumentNullException);
    });
  }

  [Test]
  public void Join_at_a_point_finds_the_row_there_or_opens_one_before_or_after_the_others() {
    var (_, panel) = Scene();
    var (first, second, third) = (Strip(), Strip(), Strip());
    panel.Join(first);
    var height = first.Height;

    panel.Join(second, new Point(10, height + 5));
    panel.Join(third, new Point(200, 2));

    Assert.Multiple(() => {
      Assert.That(panel.PointToRow(new Point(1, 1)), Is.SameAs(panel.Rows[0]), "the row's margin counts");
      Assert.That(panel.PointToRow(new Point(10, height + 1)), Is.SameAs(panel.Rows[1]));
      Assert.That(panel.PointToRow(new Point(10, 2 * height + 1)), Is.Null);
      Assert.That(panel.Rows[0].Controls, Is.EqualTo(new Control[] { first, third }));
      Assert.That(third.Location, Is.EqualTo(new Point(200, 0)));
      Assert.That(second.Location, Is.EqualTo(new Point(10, height)));
    });
  }

  [Test]
  public void Moving_a_strip_from_code_rafts_it_to_the_row_there_and_an_emptied_row_goes() {
    var (_, panel) = Scene();
    var (first, second) = (Strip(), Strip());
    panel.Join(first);
    panel.Join(second, 1);
    Assert.That(panel.Rows, Has.Length.EqualTo(2));

    second.Location = new Point(250, 0);

    Assert.Multiple(() => {
      Assert.That(panel.Rows, Has.Length.EqualTo(1));
      Assert.That(panel.Rows[0].Controls, Is.EqualTo(new Control[] { first, second }));
      Assert.That(second.Location, Is.EqualTo(new Point(250, 0)));
      Assert.That(panel.Height, Is.EqualTo(first.Height));
    });
  }

  [Test]
  public void Given_a_row_too_short_then_the_gaps_close_from_the_end_and_the_last_strip_shrinks() {
    var (_, panel) = Scene();
    var (first, second) = (Strip(8), Strip(8));
    panel.Join(first, 0, 0);
    panel.Join(second, 300, 0);
    var length = first.PanelSize().Width;
    Assume.That(2 * length, Is.GreaterThan(397));

    Assert.Multiple(() => {
      Assert.That(first.Left, Is.EqualTo(3));
      Assert.That(second.Left, Is.EqualTo(first.Right), "the gap closed");
      Assert.That(second.Right, Is.EqualTo(400), "shrunk to the row's end");
      Assert.That(second.HasOverflow, Is.True, "its last items went to the overflow");
    });
  }

  [Test]
  public void Given_a_vertical_panel_then_its_strips_run_down_columns_and_the_panel_is_as_wide_as_they_are() {
    var (_, panel) = Scene(DockStyle.Left);
    var strip = Strip();

    panel.Controls.Add(strip);

    Assert.Multiple(() => {
      Assert.That(panel.Orientation, Is.EqualTo(Orientation.Vertical));
      Assert.That(panel.RowMargin, Is.EqualTo(new Padding(0, 3, 0, 0)), "the row margin turns with the panel");
      Assert.That(strip.IsVertical, Is.True);
      Assert.That(strip.Orientation, Is.EqualTo(Orientation.Vertical));
      Assert.That(strip.Location, Is.EqualTo(new Point(0, 3)));
      Assert.That(strip.Height, Is.GreaterThan(strip.Width));
      Assert.That(panel.Width, Is.EqualTo(strip.Width));
      Assert.That(panel.Height, Is.EqualTo(300));
    });
  }

  [Test]
  public void Given_a_strip_that_leaves_the_panel_then_it_turns_back_and_hides_its_grip() {
    var (form, panel) = Scene(DockStyle.Left);
    var strip = Strip();
    panel.Controls.Add(strip);

    form.Controls.Add(strip);

    Assert.Multiple(() => {
      Assert.That(strip.IsVertical, Is.False);
      Assert.That(strip.GripStyle, Is.EqualTo(ToolStripGripStyle.Hidden));
      Assert.That(panel.Rows, Is.Empty);
      Assert.That(panel.Width, Is.Zero);
    });
  }

  [Test]
  public void Turning_a_panel_turns_its_strips() {
    var (_, panel) = Scene();
    var strip = Strip();
    panel.Controls.Add(strip);

    panel.Orientation = Orientation.Vertical;

    Assert.Multiple(() => {
      Assert.That(strip.IsVertical, Is.True);
      Assert.That(panel.RowMargin, Is.EqualTo(new Padding(0, 3, 0, 0)));
      Assert.That(() => panel.Orientation = (Orientation)7, Throws.InstanceOf<ArgumentOutOfRangeException>());
    });
  }

  [Test]
  public void A_hidden_strip_takes_no_room_and_its_row_none_while_it_is_alone() {
    var (_, panel) = Scene();
    var strip = Strip();
    panel.Controls.Add(strip);

    strip.Visible = false;

    Assert.That(panel.Height, Is.Zero);
  }

  [Test]
  public void Only_strips_go_into_a_panel() {
    var (_, panel) = Scene();

    Assert.That(() => panel.Controls.Add(new Button()), Throws.InstanceOf<NotSupportedException>());
  }

  [Test]
  public void A_menu_strip_stretches_across_its_row_and_its_row_has_no_margin_at_the_ends() {
    var (_, panel) = Scene();
    var menu = new MenuStrip();
    menu.Items.Add(new ToolStripMenuItem("File"));

    panel.Controls.Add(menu);

    var row = panel.Rows.Single();
    Assert.Multiple(() => {
      Assert.That(row.Margin, Is.EqualTo(new Padding(0, 0, 0, 0)));
      Assert.That(menu.Bounds, Is.EqualTo(new Rectangle(0, 0, 400, menu.Height)));
      Assert.That(menu.GripStyle, Is.EqualTo(ToolStripGripStyle.Hidden));
    });
  }

  [Test]
  public void A_locked_panel_lets_no_strip_move() {
    var (_, panel) = Scene();
    var strip = Strip();
    panel.Join(strip);

    panel.Locked = true;

    Assert.Multiple(() => {
      Assert.That(panel.Rows[0].CanMove(strip), Is.False);
      Assert.That(() => panel.Rows[0].CanMove(null!), Throws.ArgumentNullException);
    });
  }

  [Test]
  public void The_row_collection_adds_inserts_and_removes_rows_and_a_removed_rows_strips_join_again() {
    var (_, panel) = Scene();
    var strip = Strip();
    panel.Join(strip);
    var rows = new ToolStripPanel.ToolStripPanelRowCollection(panel);
    var extra = new ToolStripPanelRow(panel);

    Assert.Multiple(() => {
      Assert.That(rows.Add(extra), Is.Zero);
      Assert.That(rows.Contains(extra), Is.True);
      Assert.That(rows.IndexOf(extra), Is.Zero);
      Assert.That(rows[0], Is.SameAs(extra));
      Assert.That(() => rows.Add(new ToolStripPanelRow(new ToolStripPanel())), Throws.ArgumentException);
    });

    rows.Remove(extra);
    Assert.That(rows.Count, Is.Zero);

    var row = panel.Rows[0];
    row.Dispose();

    Assert.Multiple(() => {
      Assert.That(panel.Rows, Has.Length.EqualTo(1), "the strip joined a row again");
      Assert.That(panel.Rows[0], Is.Not.SameAs(row));
      Assert.That(panel.Rows[0].Controls, Is.EqualTo(new Control[] { strip }));
    });
  }

  [Test]
  public void The_renderer_paints_the_background_and_a_handled_background_is_not_painted_again() {
    var (_, panel) = Scene();
    panel.Controls.Add(Strip());
    var renderer = new PanelRenderer();
    var raised = 0;
    renderer.RenderToolStripPanelBackground += (_, e) => {
      Assert.That(e.ToolStripPanel, Is.SameAs(panel));
      ++raised;
    };
    var changed = 0;
    panel.RendererChanged += (_, _) => ++changed;

    panel.Renderer = renderer;
    var canvas = (HeadlessCanvasPeer)panel.Peer!;
    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(panel.RenderMode, Is.EqualTo(ToolStripRenderMode.Custom));
      Assert.That(changed, Is.EqualTo(1));
      Assert.That(renderer.Initialized, Is.SameAs(panel));
      Assert.That(raised, Is.EqualTo(1));
      Assert.That(g.Operations.Count(o => o.StartsWith("fill #FFFF00FF", StringComparison.Ordinal)), Is.EqualTo(1));
      Assert.That(g.Operations.Any(o => o.StartsWith("fill ", StringComparison.Ordinal) && !o.StartsWith("fill #FFFF00FF", StringComparison.Ordinal)), Is.False, "handled: no background of the panel's own");
    });

    panel.RenderMode = ToolStripRenderMode.System;
    Assert.Multiple(() => {
      Assert.That(panel.Renderer, Is.Not.SameAs(renderer));
      Assert.That(changed, Is.EqualTo(2));
      Assert.That(() => panel.RenderMode = ToolStripRenderMode.Custom, Throws.InstanceOf<NotSupportedException>());
    });
  }

  private sealed class PanelRenderer : ToolStripSystemRenderer {
    public ToolStripPanel? Initialized;

    protected internal override void InitializePanel(ToolStripPanel toolStripPanel) => this.Initialized = toolStripPanel;

    protected override void OnRenderToolStripPanelBackground(ToolStripPanelRenderEventArgs e) {
      e.Graphics.FillRectangle(Color.Magenta, new Rectangle(0, 0, e.ToolStripPanel.Width, e.ToolStripPanel.Height));
      e.Handled = true;
    }
  }
}
