using System.Drawing;
using System.Globalization;
using Hawkynt.NativeForms.Flags;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="CulturePicker"/>: search across English, native and code, the RTL badge, flags from the
/// optional <see cref="FlagImages"/> package with a globe for neutral cultures, multi-select, and the
/// code-only degradation under <c>InvariantGlobalization</c> (which this test project runs with).
/// </summary>
[TestFixture]
internal sealed class CulturePickerTests {
  private static readonly CultureEntry[] _sample = [
    new("de", "German", "Deutsch"),
    new("de-AT", "German (Austria)", "Deutsch (Österreich)"),
    new("de-CH", "German (Switzerland)", "Deutsch (Schweiz)"),
    new("de-DE", "German (Germany)", "Deutsch (Deutschland)"),
    new("fr-FR", "French (France)", "français (France)"),
    new("ar-SA", "Arabic (Saudi Arabia)", "العربية (المملكة العربية السعودية)", isRightToLeft: true),
    new("en-US", "English (United States)", "English (United States)"),
  ];

  private static (CulturePicker Picker, HeadlessBackend Backend, HeadlessCanvasPeer Canvas) Create(Action<CulturePicker>? setup = null) {
    var picker = new CulturePicker { Bounds = new(10, 10, 300, 26), AvailableCultures = _sample };
    setup?.Invoke(picker);
    var backend = new HeadlessBackend();
    var form = new Form { Bounds = new(0, 0, 500, 400) };
    form.Controls.Add(picker);
    Application.Run(form, backend);
    var canvas = backend.Created.OfType<HeadlessCanvasPeer>().First(c => c.Bounds == picker.Bounds);
    return (picker, backend, canvas);
  }

  private static HeadlessPopupPeer Popup(HeadlessBackend backend) => backend.Created.OfType<HeadlessPopupPeer>().Single();

  private static string[] Names(IEnumerable<CultureEntry> entries) => entries.Select(e => e.Name).ToArray();

  [Test]
  public void Searching_deu_lists_the_german_cultures_by_their_native_name() {
    var (picker, _, _) = Create();

    picker.SearchText = "deu";

    Assert.That(Names(picker.FilteredCultures), Is.SupersetOf(new[] { "de-DE", "de-AT", "de-CH" }).And.Not.Contains("fr-FR"));
  }

  [TestCase("french", "fr-FR")]
  [TestCase("FRANÇAIS", "fr-FR")]
  [TestCase("sa", "ar-SA")]
  public void The_search_covers_the_english_name_the_native_name_and_the_code(string search, string expected) {
    var (picker, _, _) = Create();

    picker.SearchText = search;

    Assert.That(Names(picker.FilteredCultures), Does.Contain(expected));
  }

  [Test]
  public void A_right_to_left_culture_wears_the_rtl_badge() {
    var (picker, backend, _) = Create();
    picker.ShowDropDown();

    var g = Popup(backend).RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.TextDraws.Count(t => t.Text == "RTL"), Is.EqualTo(1), "only ar-SA is right to left");
      Assert.That(g.Operations.Count(o => o.StartsWith("round ")), Is.EqualTo(1), "the badge frame");
    });
  }

  [Test]
  public void Rows_show_the_flag_of_their_region_and_a_neutral_culture_the_globe() {
    var flags = FlagImages.CreateImageList(["de", "fr"]);
    var (picker, backend, _) = Create(p => {
      p.Flags = flags;
      p.AvailableCultures = [new("de", "German", "Deutsch"), new("de-DE", "German (Germany)", "Deutsch (Deutschland)"), new("fr-FR", "French (France)", "français (France)")];
    });
    picker.ShowDropDown();

    var g = Popup(backend).RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.Operations.Count(o => o.StartsWith("image 16x16")), Is.EqualTo(2), "de-DE and fr-FR");
      Assert.That(g.Operations.Count(o => o.StartsWith("ellipse ")), Is.EqualTo(2), "the globe of \"de\": outline and meridian");
    });
  }

  [Test]
  public void Typing_opens_the_list_filters_it_and_enter_chooses() {
    var (picker, backend, canvas) = Create();
    var changes = 0;
    picker.SelectedCultureChanged += (_, _) => ++changes;
    picker.Focus();

    canvas.RaiseKeyPress('f');
    canvas.RaiseKeyPress('r');
    var openWhileTyping = picker.DroppedDown;
    var filtered = Names(picker.FilteredCultures);
    canvas.RaiseKeyDown(Keys.Enter);

    Assert.Multiple(() => {
      Assert.That(openWhileTyping);
      Assert.That(filtered, Is.EqualTo(new[] { "fr-FR" }));
      Assert.That(picker.SelectedCulture?.Name, Is.EqualTo("fr-FR"));
      Assert.That(changes, Is.EqualTo(1));
      Assert.That(picker.DroppedDown, Is.False);
      Assert.That(picker.SearchText, Is.Empty, "closing clears the search");
      Assert.That(Popup(backend).IsShown, Is.False);
    });
  }

  [Test]
  public void Arrows_move_and_a_click_on_a_row_chooses_it() {
    var (picker, backend, canvas) = Create();
    canvas.RaiseMouseDown(5, 5);
    var popup = Popup(backend);

    canvas.RaiseKeyDown(Keys.Down);
    var highlighted = picker.HighlightIndex;
    popup.RaiseMouseDown(20, (3 * picker.RowHeight) + 5); // the search line, then rows 0 and 1, then row 2

    Assert.Multiple(() => {
      Assert.That(highlighted, Is.EqualTo(1));
      Assert.That(picker.SelectedCulture, Is.SameAs(picker.FilteredCultures[2]));
    });
  }

  [Test]
  public void Multi_select_toggles_checks_and_stays_open() {
    var (picker, _, canvas) = Create(p => p.MultiSelect = true);
    var changes = 0;
    picker.CheckedCulturesChanged += (_, _) => ++changes;
    picker.Focus();
    canvas.RaiseKeyDown(Keys.Down); // opens on the first row

    canvas.RaiseKeyDown(Keys.Space);
    canvas.RaiseKeyDown(Keys.Down);
    canvas.RaiseKeyDown(Keys.Enter);
    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(Names(picker.CheckedCultures), Is.EqualTo(Names(picker.FilteredCultures.Take(2))));
      Assert.That(changes, Is.EqualTo(2));
      Assert.That(picker.DroppedDown, "choosing in multi-select keeps the list open");
      Assert.That(g.DrewText(string.Join(", ", Names(picker.CheckedCultures))), "the face lists the checked codes");
    });
  }

  [Test]
  public void The_cultures_filter_narrows_what_is_offered() {
    var (picker, _, _) = Create(p => p.Cultures = c => !c.IsNeutral && c.Name.StartsWith("de", StringComparison.Ordinal));

    Assert.That(Names(picker.FilteredCultures), Is.EquivalentTo(new[] { "de-AT", "de-CH", "de-DE" }));
  }

  [Test]
  public void Escape_closes_without_choosing() {
    var (picker, _, canvas) = Create();
    canvas.RaiseMouseDown(5, 5);

    canvas.RaiseKeyDown(Keys.Escape);

    Assert.Multiple(() => {
      Assert.That(picker.DroppedDown, Is.False);
      Assert.That(picker.SelectedCulture, Is.Null);
    });
  }

  [Test]
  public void Under_invariant_globalization_the_runtime_list_degrades_to_codes_and_does_not_throw() {
    var entries = CultureEntry.GetCultures(CultureTypes.NeutralCultures | CultureTypes.SpecificCultures, invariant: true);
    var picker = new CulturePicker { Bounds = new(10, 10, 300, 26) };
    var backend = new HeadlessBackend();
    var form = new Form { Bounds = new(0, 0, 500, 400) };
    form.Controls.Add(picker);
    Application.Run(form, backend);

    Assert.Multiple(() => {
      Assert.That(Names(entries), Does.Contain("de-DE").And.Contain("ar-SA").And.Contain("de"));
      Assert.That(entries.Single(e => e.Name == "de-DE").EnglishName, Is.EqualTo("de-DE"), "codes only");
      Assert.That(entries.Single(e => e.Name == "ar-SA").IsRightToLeft, "the badge still shows");
      Assert.DoesNotThrow(() => {
        picker.ShowDropDown();
        Popup(backend).RaisePaint();
        Assert.That(picker.SelectCulture("de-DE"));
      });
      Assert.That(picker.FilteredCultures, Is.Not.Empty);
    });
  }

  [Test]
  public void The_runtime_list_never_throws_and_never_lists_the_invariant_culture() {
    var entries = CultureEntry.GetCultures();

    Assert.Multiple(() => {
      Assert.That(entries, Is.Not.Empty);
      Assert.That(entries.Any(e => e.Name.Length == 0), Is.False);
    });
  }

  [TestCase("de-DE", "de")]
  [TestCase("sr-Latn-RS", "rs")]
  [TestCase("es-419", "419")]
  [TestCase("de", null)]
  [TestCase("zh-Hant", null)]
  public void The_flag_region_is_the_last_region_subtag(string name, string? region)
      => Assert.That(CultureEntry.RegionOf(name), Is.EqualTo(region));

  // --- the flag package ----------------------------------------------------------------------------

  [Test]
  public void Every_flag_is_shipped_at_every_size_as_a_square_png() {
    Assert.That(FlagImages.Regions, Has.Count.GreaterThan(250).And.Contains("de").And.Contains("eu"));
    foreach (var region in FlagImages.Regions)
      foreach (var size in FlagImages.Sizes) {
        var png = FlagImages.GetPng(region, size);
        Assert.That(png, Is.Not.Null, $"{region} at {size}");
        var (width, height, _) = Drawing.ImageDecoder.DecodePng(png);
        Assert.That((width, height), Is.EqualTo((size, size)), $"{region} at {size}");
      }
  }

  [Test]
  public void The_flag_image_list_carries_the_larger_renderings_as_dpi_variants() {
    var list = FlagImages.CreateImageList(["DE", "xx-unknown", "fr"]);

    Assert.Multiple(() => {
      Assert.That(list.Count, Is.EqualTo(2), "an unknown region is skipped");
      Assert.That(list.GetScales(list.IndexOfKey("de")), Is.EqualTo(new[] { 1.0, 1.5, 2.0 }));
      Assert.That(FlagImages.GetPng("zz", 16), Is.Null);
    });
  }
}
