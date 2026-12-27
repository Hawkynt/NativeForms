using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="ProfessionalColorTable"/>, <see cref="ProfessionalColors"/> and the table a
/// <see cref="ToolStripProfessionalRenderer"/> paints with (#761): the defaults follow the theme, a table of its own
/// paints the buttons, the strip, its border, grip and separators.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class ProfessionalColorTableTests {
  private static readonly StubTheme _theme = new() {
    ControlBackground = Color.FromArgb(0xFF, 0x10, 0x10, 0x10),
    HeaderBackground = Color.FromArgb(0xFF, 0x20, 0x20, 0x20),
    SelectionBackground = Color.FromArgb(0xFF, 0x30, 0x30, 0x30),
    Accent = Color.FromArgb(0xFF, 0x40, 0x40, 0x40),
    Border = Color.FromArgb(0xFF, 0x50, 0x50, 0x50),
    FieldBackground = Color.FromArgb(0xFF, 0x60, 0x60, 0x60),
  };

  [TearDown]
  public void Restore() => Application.Theme = null;

  /// <summary>Distinct colours for the parts the tests look at; the rest keep the theme's.</summary>
  private sealed class Palette : ProfessionalColorTable {
    public static readonly Color Hot = Color.FromArgb(0xFF, 0xA1, 0x00, 0x00);
    public static readonly Color HotEnd = Color.FromArgb(0xFF, 0xA2, 0x00, 0x00);
    public static readonly Color Pressed = Color.FromArgb(0xFF, 0xB1, 0x00, 0x00);
    public static readonly Color Checked = Color.FromArgb(0xFF, 0xC1, 0x00, 0x00);
    public static readonly Color Frame = Color.FromArgb(0xFF, 0xD1, 0x00, 0x00);
    public static readonly Color Strip = Color.FromArgb(0xFF, 0x00, 0xA1, 0x00);
    public static readonly Color Edge = Color.FromArgb(0xFF, 0x00, 0xB1, 0x00);
    public static readonly Color Dark = Color.FromArgb(0xFF, 0x00, 0x00, 0xA1);
    public static readonly Color Light = Color.FromArgb(0xFF, 0x00, 0x00, 0xB1);
    public static readonly Color Highlight = Color.FromArgb(0xFF, 0x00, 0x00, 0xC1);
    public static readonly Color MenuBegin = Color.FromArgb(0xFF, 0xE1, 0x00, 0x00);
    public static readonly Color MenuEnd = Color.FromArgb(0xFF, 0xE2, 0x00, 0x00);
    public static readonly Color StatusBegin = Color.FromArgb(0xFF, 0x00, 0xE1, 0x00);
    public static readonly Color StatusEnd = Color.FromArgb(0xFF, 0x00, 0xE2, 0x00);
    public static readonly Color StatusEdge = Color.FromArgb(0xFF, 0x00, 0x00, 0xE1);

    public bool Gradient { get; init; }

    public override Color ButtonSelectedGradientBegin => Hot;
    public override Color ButtonSelectedGradientMiddle => Hot;
    public override Color ButtonSelectedGradientEnd => this.Gradient ? HotEnd : Hot;
    public override Color ButtonSelectedHighlight => Highlight;
    public override Color ButtonPressedGradientBegin => Pressed;
    public override Color ButtonPressedGradientMiddle => Pressed;
    public override Color ButtonPressedGradientEnd => Pressed;
    public override Color ButtonCheckedGradientBegin => Checked;
    public override Color ButtonCheckedGradientMiddle => Checked;
    public override Color ButtonCheckedGradientEnd => Checked;
    public override Color ButtonSelectedBorder => Frame;
    public override Color ToolStripGradientBegin => Strip;
    public override Color ToolStripGradientMiddle => Strip;
    public override Color ToolStripGradientEnd => Strip;
    public override Color ToolStripBorder => Edge;
    public override Color SeparatorDark => Dark;
    public override Color SeparatorLight => Light;
    public override Color GripDark => Dark;
    public override Color GripLight => Light;
    public override Color MenuStripGradientBegin => MenuBegin;
    public override Color MenuStripGradientEnd => MenuEnd;
    public override Color StatusStripGradientBegin => StatusBegin;
    public override Color StatusStripGradientEnd => StatusEnd;
    public override Color StatusStripBorder => StatusEdge;
  }

  private static ToolStrip CreateStrip(ToolStripRenderer renderer, out HeadlessCanvasPeer canvas, int width = 200) {
    var strip = new ToolStrip { Bounds = new(0, 0, width, 25), Renderer = renderer };
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(strip);
    Application.Run(form, backend);
    canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    return strip;
  }

  private static HeadlessCanvasPeer Host(ToolStripBase strip) {
    strip.Bounds = new(0, 0, 200, 24);
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(strip);
    Application.Run(form, backend);
    return backend.Created.OfType<HeadlessCanvasPeer>().Single();
  }

  private static string Hex(Color c) => $"#{c.ToArgb():X8}";

  private static string Box(Rectangle r) => $"{r.X},{r.Y},{r.Width},{r.Height}";

  [Test]
  public void The_defaults_are_the_theme_colours_the_renderer_paints_with() {
    Application.Theme = _theme;
    var table = new ProfessionalColorTable();

    Assert.Multiple(() => {
      Assert.That(table.ButtonSelectedGradientBegin, Is.EqualTo(_theme.HeaderBackground));
      Assert.That(table.ButtonCheckedGradientEnd, Is.EqualTo(_theme.HeaderBackground));
      Assert.That(table.ButtonPressedGradientMiddle, Is.EqualTo(_theme.SelectionBackground));
      Assert.That(table.MenuItemSelected, Is.EqualTo(_theme.SelectionBackground));
      Assert.That(table.ButtonSelectedBorder, Is.EqualTo(_theme.Accent));
      Assert.That(table.GripDark, Is.EqualTo(_theme.Border));
      Assert.That(table.SeparatorLight, Is.EqualTo(_theme.FieldBackground));
      Assert.That(table.ToolStripGradientBegin, Is.EqualTo(_theme.ControlBackground));
      Assert.That(table.ToolStripDropDownBackground, Is.EqualTo(_theme.ControlBackground));
      Assert.That(table.UseSystemColors, Is.False);
    });
  }

  [Test]
  public void ProfessionalColors_reads_the_theme_table() {
    Application.Theme = _theme;

    Assert.Multiple(() => {
      Assert.That(ProfessionalColors.ButtonPressedGradientBegin, Is.EqualTo(_theme.SelectionBackground));
      Assert.That(ProfessionalColors.MenuBorder, Is.EqualTo(_theme.Border));
      Assert.That(ProfessionalColors.StatusStripGradientEnd, Is.EqualTo(_theme.ControlBackground));
    });
  }

  [Test]
  public void UseSystemColors_takes_the_desktop_theme_over_the_application_one() {
    Application.Theme = _theme;
    var table = new ProfessionalColorTable { UseSystemColors = true };

    Assert.That(table.ButtonSelectedBorder, Is.EqualTo(Application.SystemTheme.Accent));
  }

  [Test]
  public void A_renderer_hands_out_the_table_it_was_given_or_the_theme_table() {
    var palette = new Palette();

    Assert.Multiple(() => {
      Assert.That(new ToolStripProfessionalRenderer(palette).ColorTable, Is.SameAs(palette));
      Assert.That(new ToolStripProfessionalRenderer().ColorTable, Is.SameAs(new ToolStripProfessionalRenderer().ColorTable));
      Assert.That(new ToolStripProfessionalRenderer().RoundedEdges, Is.True);
      Assert.That(() => new ToolStripProfessionalRenderer(null!), Throws.ArgumentNullException);
    });
  }

  [Test]
  public void A_hot_button_is_filled_and_framed_from_the_table() {
    var strip = CreateStrip(new ToolStripProfessionalRenderer(new Palette()), out var canvas);
    var button = new ToolStripButton("Go");
    strip.Items.Add(button);

    canvas.RaiseMouseMove(button.Bounds.X + 2, 5);
    var g = canvas.RaisePaint();
    var b = button.Bounds;

    Assert.Multiple(() => {
      Assert.That(g.Operations, Does.Contain($"fill {Hex(Palette.Hot)} {Box(b)}"));
      Assert.That(g.Operations, Does.Contain($"rect {Hex(Palette.Frame)} {Box(new(b.X, b.Y, b.Width - 1, b.Height - 1))}"));
    });
  }

  [Test]
  public void A_gradient_runs_from_its_begin_to_its_end_colour() {
    var strip = CreateStrip(new ToolStripProfessionalRenderer(new Palette { Gradient = true }), out var canvas);
    var button = new ToolStripButton("Go");
    strip.Items.Add(button);

    canvas.RaiseMouseMove(button.Bounds.X + 2, 5);
    var g = canvas.RaisePaint();
    var b = button.Bounds;

    Assert.Multiple(() => {
      Assert.That(g.Operations, Does.Contain($"fill {Hex(Palette.Hot)} {b.X},{b.Y},{b.Width},1"));
      Assert.That(g.Operations, Does.Contain($"fill {Hex(Palette.HotEnd)} {b.X},{b.Bottom - 1},{b.Width},1"));
    });
  }

  [Test]
  public void A_pressed_button_takes_the_pressed_gradient_and_a_checked_one_the_checked_gradient() {
    var strip = CreateStrip(new ToolStripProfessionalRenderer(new Palette()), out var canvas);
    var press = new ToolStripButton("P");
    var check = new ToolStripButton("C") { Checked = true };
    strip.Items.Add(press);
    strip.Items.Add(check);

    canvas.RaiseMouseMove(press.Bounds.X + 2, 5);
    canvas.RaiseMouseDown(press.Bounds.X + 2, 5);
    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.Operations, Does.Contain($"fill {Hex(Palette.Pressed)} {Box(press.Bounds)}"));
      Assert.That(g.Operations, Does.Contain($"fill {Hex(Palette.Checked)} {Box(check.Bounds)}"));
    });
  }

  [Test]
  public void UseSystemColors_fills_a_hot_button_with_the_solid_highlight() {
    var strip = CreateStrip(new ToolStripProfessionalRenderer(new Palette { UseSystemColors = true }), out var canvas);
    var button = new ToolStripButton("Go");
    strip.Items.Add(button);

    canvas.RaiseMouseMove(button.Bounds.X + 2, 5);
    var g = canvas.RaisePaint();

    Assert.That(g.Operations, Does.Contain($"fill {Hex(Palette.Highlight)} {Box(button.Bounds)}"));
  }

  [Test]
  public void The_strip_background_and_its_bottom_border_come_from_the_table() {
    CreateStrip(new ToolStripProfessionalRenderer(new Palette()) { RoundedEdges = false }, out var canvas);

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.Operations, Does.Contain($"fill {Hex(Palette.Strip)} 0,0,200,25"));
      Assert.That(g.Operations, Does.Contain($"line {Hex(Palette.Edge)} 0,24-199,24"));
    });
  }

  [Test]
  public void RoundedEdges_leaves_the_border_corners_out() {
    CreateStrip(new ToolStripProfessionalRenderer(new Palette()), out var canvas);

    var g = canvas.RaisePaint();

    Assert.That(g.Operations, Does.Contain($"line {Hex(Palette.Edge)} 1,24-198,24"));
  }

  [Test]
  public void A_separator_is_a_dark_line_beside_a_light_one() {
    var strip = CreateStrip(new ToolStripProfessionalRenderer(new Palette()), out var canvas);
    strip.Items.Add(new ToolStripButton("A"));
    var separator = new ToolStripSeparator();
    strip.Items.Add(separator);

    var g = canvas.RaisePaint();
    var b = separator.Bounds;
    var mid = b.X + (b.Width / 2);

    Assert.Multiple(() => {
      Assert.That(g.Operations, Does.Contain($"line {Hex(Palette.Dark)} {mid},{b.Y + 5}-{mid},{b.Bottom - 6}"));
      Assert.That(g.Operations, Does.Contain($"line {Hex(Palette.Light)} {mid + 1},{b.Y + 6}-{mid + 1},{b.Bottom - 5}"));
    });
  }

  [Test]
  public void The_grip_dots_are_dark_over_light() {
    var strip = CreateStrip(new ToolStripProfessionalRenderer(new Palette()), out var canvas);
    strip.GripStyle = ToolStripGripStyle.Visible;

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.Operations.Exists(o => o.StartsWith($"fill {Hex(Palette.Light)} ", StringComparison.Ordinal)), Is.True);
      Assert.That(g.Operations.Exists(o => o.StartsWith($"fill {Hex(Palette.Dark)} ", StringComparison.Ordinal)), Is.True);
    });
  }

  [Test]
  public void Without_a_table_the_renderer_keeps_the_theme_look() {
    Application.Theme = _theme;
    var strip = CreateStrip(new ToolStripProfessionalRenderer(), out var canvas);
    var button = new ToolStripButton("Go");
    strip.Items.Add(button);

    canvas.RaiseMouseMove(button.Bounds.X + 2, 5);
    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.Operations, Does.Contain($"fill {Hex(_theme.HeaderBackground)} {Box(button.Bounds)}"));
      Assert.That(g.Operations.Exists(o => o.StartsWith("rect ", StringComparison.Ordinal)), Is.False);
    });
  }

  [Test]
  public void A_menu_strip_runs_the_menu_gradient_across_from_its_begin_to_its_end_colour() {
    var g = Host(new MenuStrip { Renderer = new ToolStripProfessionalRenderer(new Palette()) }).RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.Operations, Does.Contain($"fill {Hex(Palette.MenuBegin)} 0,0,1,24"));
      Assert.That(g.Operations, Does.Contain($"fill {Hex(Palette.MenuEnd)} 199,0,1,24"));
      Assert.That(g.Operations.Exists(o => o.StartsWith($"fill {Hex(Palette.Strip)} ", StringComparison.Ordinal)), Is.False);
      Assert.That(g.Operations.Exists(o => o.StartsWith($"line {Hex(Palette.Edge)} ", StringComparison.Ordinal)), Is.False);
    });
  }

  [Test]
  public void A_right_to_left_menu_strip_runs_the_gradient_from_the_right() {
    var g = Host(new MenuStrip { Renderer = new ToolStripProfessionalRenderer(new Palette()), RightToLeft = RightToLeft.Yes }).RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.Operations, Does.Contain($"fill {Hex(Palette.MenuEnd)} 0,0,1,24"));
      Assert.That(g.Operations, Does.Contain($"fill {Hex(Palette.MenuBegin)} 199,0,1,24"));
    });
  }

  [Test]
  public void A_status_strip_runs_the_status_gradient_and_its_top_line_comes_from_the_table() {
    var g = Host(new StatusStrip { Renderer = new ToolStripProfessionalRenderer(new Palette()) }).RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.Operations, Does.Contain($"fill {Hex(Palette.StatusBegin)} 0,0,1,24"));
      Assert.That(g.Operations, Does.Contain($"fill {Hex(Palette.StatusEnd)} 199,0,1,24"));
      Assert.That(g.Operations, Does.Contain($"line {Hex(Palette.StatusEdge)} 0,0-199,0"));
    });
  }

  [Test]
  public void Without_a_table_a_status_strip_keeps_the_theme_fill_and_line() {
    Application.Theme = _theme;
    var g = Host(new StatusStrip { Renderer = new ToolStripProfessionalRenderer() }).RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.Operations, Does.Contain($"fill {Hex(_theme.ControlBackground)} 0,0,200,24"));
      Assert.That(g.Operations, Does.Contain($"line {Hex(_theme.Border)} 0,0-199,0"));
    });
  }
}
