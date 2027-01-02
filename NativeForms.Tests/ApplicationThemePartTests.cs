using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #425: an application theme that is not the backend's own paints the chrome it has a colour for
/// itself instead of handing it to the platform's visual style, so a part and the caption on it come
/// from the same theme. Without an application theme, or with the backend's own one, the platform
/// parts stay (#129).
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class ApplicationThemePartTests {
  private static readonly Color _green = Color.FromArgb(0xFF, 0x00, 0x80, 0x00);
  private static readonly Color _magenta = Color.FromArgb(0xFF, 0xFF, 0x00, 0xFF);
  private static readonly Color _navy = Color.FromArgb(0xFF, 0x00, 0x00, 0x80);
  private static readonly Color _white = Color.FromArgb(0xFF, 0xFF, 0xFF, 0xFF);
  private static readonly Color _ink = Color.FromArgb(0xFF, 0xF0, 0xF0, 0xF0);

  [TearDown]
  public void Restore() => Application.Theme = null;

  private static string Hex(Color c) => $"#{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}";

  private static RecordingGraphics Paint(Control control, Size size, HeadlessBackend? backend = null) {
    backend ??= new HeadlessBackend();
    control.Bounds = new(Point.Empty, size);
    var form = new Form { Bounds = new(0, 0, 800, 400) };
    form.Controls.Add(control);
    Application.Run(form, backend);
    var canvas = backend.Created.OfType<HeadlessCanvasPeer>().First();
    var graphics = new RecordingGraphics { AcceptsThemeParts = true, Surface = new(Point.Empty, size) };
    canvas.RaisePaint(graphics);
    return graphics;
  }

  private static DataGridView Grid() {
    var grid = new DataGridView().Classic();
    grid.Columns.Add(new DataGridViewColumn("Name", static o => o));
    grid.Columns.Add(new DataGridViewColumn("Age", static o => o) { Width = 60 });
    return grid;
  }

  private static string[] Parts(RecordingGraphics g) => g.Operations.Where(o => o.StartsWith("part ", StringComparison.Ordinal)).ToArray();

  [Test]
  public void Given_an_application_theme_when_a_grid_paints_then_header_cells_and_filler_fill_from_the_theme() {
    Application.Theme = new StubTheme { HeaderBackground = _green, HeaderText = _magenta };

    var g = Paint(Grid(), new Size(300, 110));

    var greenFills = g.Operations.Where(o => o.StartsWith($"fill {Hex(_green)} ", StringComparison.Ordinal)).ToArray();
    Assert.Multiple(() => {
      Assert.That(Parts(g).Where(p => p.StartsWith("part HeaderItem ", StringComparison.Ordinal)), Is.Empty, "no platform header part");
      Assert.That(greenFills, Has.Length.EqualTo(3), "the filler strip and both header cells");
      Assert.That(g.Operations, Has.Some.StartsWith($"text \"Name\" {Hex(_magenta)} "));
    });
  }

  [Test]
  public void Given_no_application_theme_when_a_grid_paints_then_header_cells_use_the_platform_part() {
    var g = Paint(Grid(), new Size(300, 110));

    Assert.That(Parts(g).Count(p => p.StartsWith("part HeaderItem ", StringComparison.Ordinal)), Is.EqualTo(2));
  }

  [Test]
  public void Given_the_backends_own_theme_as_application_theme_when_a_grid_paints_then_the_platform_parts_stay() {
    var backend = new HeadlessBackend();
    Application.Theme = backend.Theme;

    var g = Paint(Grid(), new Size(300, 110), backend);

    Assert.That(Parts(g).Count(p => p.StartsWith("part HeaderItem ", StringComparison.Ordinal)), Is.EqualTo(2));
  }

  [Test]
  public void Given_an_application_theme_when_a_check_box_paints_then_its_square_is_drawn_from_the_theme() {
    Application.Theme = new StubTheme { Accent = _green };

    var g = Paint(new CheckBox { Text = "x", Checked = true, UseNativeWidget = false }, new Size(160, 24));

    Assert.Multiple(() => {
      Assert.That(Parts(g), Is.Empty);
      Assert.That(g.Operations, Has.Some.StartsWith($"rect {Hex(_green)} "), "the toolkit's own box in the accent");
    });
  }

  [Test]
  public void Given_an_application_theme_when_a_scroll_bar_paints_then_no_platform_part_is_used() {
    Application.Theme = new StubTheme();

    var g = Paint(new VScrollBar { Maximum = 100, LargeChange = 10 }, new Size(17, 200));

    Assert.That(Parts(g), Is.Empty);
  }

  [Test]
  public void Given_an_application_theme_when_a_ribbon_paints_a_checked_toggle_then_the_chip_and_caption_come_from_the_theme() {
    Application.Theme = new StubTheme { SelectionBackground = _navy, SelectionText = _white, ControlText = _ink, HeaderBackground = _ink, Accent = _green };
    var ribbon = new Ribbon();
    var home = new RibbonTab("Home");
    var font = new RibbonGroup("Font");
    font.Items.Add(new RibbonToggleButton("Bold", RibbonItemSize.Small) { Checked = true });
    home.Groups.Add(font);
    ribbon.Tabs.Add(home);

    var g = Paint(ribbon, new Size(600, 120));

    var ops = g.Operations;
    var caption = ops.FindIndex(o => o.StartsWith("text \"Bold\" ", StringComparison.Ordinal));
    var chip = ops.FindLastIndex(caption, o => o.StartsWith("fill ", StringComparison.Ordinal));
    Assert.Multiple(() => {
      Assert.That(caption, Is.GreaterThanOrEqualTo(0));
      Assert.That(chip, Is.GreaterThanOrEqualTo(0));
      Assert.That(ops[chip], Does.StartWith($"fill {Hex(_navy)} "), "the chip is the theme's selection");
      Assert.That(ops[caption], Does.Contain($" {Hex(_white)} "), "the caption contrasts with the chip");
      Assert.That(ops, Has.Some.StartsWith($"rect {Hex(_green)} "), "the chip keeps its accent outline");
    });
  }
}
