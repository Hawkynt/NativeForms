using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="DataGridView.AlternatingRowColor"/> derives from the theme while unset (#126): the field
/// background nudged toward the text colour, so the stripe is subtle in light and dark alike, and no
/// stripe at all in high contrast. An explicit colour still wins until it is reset.
/// </summary>
[TestFixture]
internal sealed class DataGridViewAlternatingRowColorTests {
  private sealed record Row(string Name);

  private static DataGridView Grid() {
    var grid = new DataGridView { Bounds = new(0, 0, 200, 110), AlternatingRows = true };
    grid.Columns.Add(new DataGridViewColumn("Name", static o => ((Row)o!).Name));
    for (var i = 0; i < 3; ++i)
      grid.Items.Add(new Row($"R{i}"));

    return grid;
  }

  private static HeadlessCanvasPeer Realize(DataGridView grid, ITheme theme) {
    var backend = new HeadlessBackend { Theme = theme };
    var form = new Form();
    form.Controls.Add(grid);
    Application.Run(form, backend);
    return backend.Created.OfType<HeadlessCanvasPeer>().Single();
  }

  private static StubTheme Dark() => new() {
    FieldBackground = Color.FromArgb(0xFF, 0x1F, 0x1F, 0x1F),
    ControlText = Color.FromArgb(0xFF, 0xF0, 0xF0, 0xF0),
  };

  [Test]
  public void Given_the_light_default_theme_the_stripe_stays_the_subtle_light_grey()
      => Assert.That(Grid().AlternatingRowColor, Is.EqualTo(Color.FromArgb(0xFF, 0xF6, 0xF6, 0xF6)));

  [Test]
  public void Given_a_dark_theme_the_alternate_rows_are_dark_and_close_to_the_field_background() {
    var grid = Grid();
    var canvas = Realize(grid, Dark());

    var stripe = grid.AlternatingRowColor;
    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(stripe, Is.EqualTo(Color.FromArgb(0xFF, 0x27, 0x27, 0x27)), "4% of the way to the text colour");
      Assert.That(stripe.GetBrightness(), Is.LessThan(0.2f), "dark");
      Assert.That(g.Operations.Exists(static o => o.StartsWith("fill #FF272727")), Is.True, "the second row is painted with it");
    });
  }

  [Test]
  public void Given_high_contrast_the_rows_are_not_striped() {
    var theme = Dark();
    theme.IsHighContrast = true;
    var grid = Grid();
    Realize(grid, theme);

    Assert.That(grid.AlternatingRowColor, Is.EqualTo(theme.FieldBackground));
  }

  [Test]
  public void An_explicit_colour_wins_over_the_theme() {
    var explicitColor = Color.FromArgb(0xFF, 0x10, 0x40, 0x10);
    var grid = Grid();
    grid.AlternatingRowColor = explicitColor;
    var canvas = Realize(grid, Dark());

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(grid.AlternatingRowColor, Is.EqualTo(explicitColor));
      Assert.That(g.Operations.Exists(static o => o.StartsWith("fill #FF104010")), Is.True);
    });
  }

  [Test]
  public void Resetting_returns_to_the_theme_derived_colour() {
    var grid = Grid();
    Realize(grid, Dark());
    grid.AlternatingRowColor = Color.FromArgb(0xFF, 0x10, 0x40, 0x10);

    grid.ResetAlternatingRowColor();

    Assert.That(grid.AlternatingRowColor, Is.EqualTo(Color.FromArgb(0xFF, 0x27, 0x27, 0x27)));
  }

  [Test]
  public void Assigning_empty_is_the_same_as_resetting() {
    var grid = Grid();
    grid.AlternatingRowColor = Color.FromArgb(0xFF, 0x10, 0x40, 0x10);

    grid.AlternatingRowColor = Color.Empty;

    Assert.That(grid.AlternatingRowColor, Is.EqualTo(Color.FromArgb(0xFF, 0xF6, 0xF6, 0xF6)));
  }

  [Test]
  public void Given_a_white_on_black_extreme_the_stripe_still_moves_toward_the_text() {
    var theme = new StubTheme { FieldBackground = Color.FromArgb(0xFF, 0, 0, 0), ControlText = Color.FromArgb(0xFF, 0xFF, 0xFF, 0xFF) };
    var grid = Grid();
    Realize(grid, theme);

    Assert.That(grid.AlternatingRowColor, Is.EqualTo(Color.FromArgb(0xFF, 0x0A, 0x0A, 0x0A)));
  }
}
