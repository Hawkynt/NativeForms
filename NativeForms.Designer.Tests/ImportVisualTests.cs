using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Designer.Tests;

/// <summary>
/// The comparison of each original WinForms corpus form with its conversion (#477): the image score, the
/// control bounds, the ratchet and the report run headless here; the Windows run only feeds them pictures.
/// </summary>
[TestFixture]
internal sealed class ImportVisualTests {
  private const int White = unchecked((int)0xFFFFFFFF);
  private const int Black = unchecked((int)0xFF000000);

  [Test]
  public void Identical_pictures_score_one() {
    var picture = Form(80, 60, button: new(10, 10, 30, 12));
    Assert.That(ImportVisual.Similarity(picture, Form(80, 60, button: new(10, 10, 30, 12))), Is.EqualTo(1).Within(1e-9));
  }

  [Test]
  public void A_moved_or_missing_control_lowers_the_score() {
    var original = Form(80, 60, button: new(10, 10, 30, 12));
    Assert.Multiple(() => {
      Assert.That(ImportVisual.Similarity(original, Form(80, 60, button: new(10, 13, 30, 12))), Is.InRange(0.5, 0.99));
      Assert.That(ImportVisual.Similarity(original, Form(80, 60, button: null)), Is.InRange(0.5, 0.99));
    });
  }

  [Test]
  public void An_inverted_picture_scores_near_zero() {
    var original = Form(64, 64, button: new(8, 8, 40, 20));
    var inverted = new VisualPicture(64, 64, [.. original.Argb.Select(p => p ^ 0x00FFFFFF)]);
    Assert.That(ImportVisual.Similarity(original, inverted), Is.LessThan(0.2));
  }

  [Test]
  public void A_smaller_client_area_costs_the_share_it_lacks() {
    var original = Form(100, 100, button: null);
    var shorter = Form(100, 80, button: null);
    Assert.That(ImportVisual.Similarity(original, shorter), Is.EqualTo(0.8).Within(1e-9));
  }

  [Test]
  public void The_diff_marks_changed_pixels_red_and_area_only_one_side_has_magenta() {
    var original = Form(4, 2, button: null);
    var converted = new VisualPicture(5, 2, [White, White, White, White, White, White, Black, White, White, White]);
    var diff = ImportVisual.Diff(original, converted);
    Assert.Multiple(() => {
      Assert.That((diff.Width, diff.Height), Is.EqualTo((5, 2)));
      Assert.That(diff.Argb[6], Is.EqualTo(unchecked((int)0xFFFF0000)), "changed");
      Assert.That(diff.Argb[4], Is.EqualTo(unchecked((int)0xFFFF00FF)), "only in the conversion");
      Assert.That(diff.Argb[0] & 0x00FFFFFF, Is.Not.EqualTo(0xFF0000), "unchanged pixels stay grey");
    });
  }

  [Test]
  public void A_button_three_pixels_lower_is_named_with_its_offset() {
    var original = ImportVisual.ParseBounds(["client | 300 | 200", "okButton | 10 | 20 | 75 | 23", "nameLabel | 10 | 5 | 40 | 13"]);
    var converted = ImportVisual.ParseBounds(["type | Sample.MainForm", "converted | Sample.MainForm", "client | 300 | 200", "okButton | 10 | 23 | 75 | 23", "nameLabel | 10 | 5 | 41 | 13"]);
    var result = ImportVisual.CompareBounds(original, converted);
    Assert.Multiple(() => {
      Assert.That(result.Differences, Is.EqualTo(new[] { "okButton moved +0, +3 px" }));
      Assert.That((result.Matched, result.Total), Is.EqualTo((2 - 1, 2)), "one pixel is within tolerance");
      Assert.That(converted.Type, Is.EqualTo("Sample.MainForm"));
    });
  }

  [Test]
  public void A_vanished_or_resized_control_and_a_resized_client_area_are_named() {
    var original = ImportVisual.ParseBounds(["client | 300 | 200", "grid | 0 | 0 | 300 | 150", "status | 0 | 180 | 300 | 20", "inner | 1 | 1 | 5 | 5", "empty | 4 | 4 | 0 | 16", "hint | 4 | 160 | 50 | 13"]);
    var converted = ImportVisual.ParseBounds(["client | 296 | 200", "grid | 0 | 0 | 296 | 150", "status | missing", "empty | 4 | 4 | 0 | 0", "hint | 4 | 160 | 0 | 0"]);
    var result = ImportVisual.CompareBounds(original, converted);
    Assert.Multiple(() => {
      Assert.That(result.Differences, Is.EqualTo(new[] { "client area resized -4, +0 px", "empty resized +0, -16 px", "grid resized -4, +0 px", "hint vanished", "status vanished" }),
        "an empty original control can only resize");
      Assert.That((result.Matched, result.Total), Is.EqualTo((0, 4)), "a child the designer never created (inner) is not counted");
    });
  }

  [Test]
  public void The_running_conversion_counts_the_designer_components_only() {
    var components = ImportVisual.ParseBounds(["type | Sample.MainForm", "client | 300 | 200", "okButton | 10 | 20 | 75 | 23", "timer | missing", "hidden | 1 | 1 | 5 | 5"]);
    var running = ImportVisual.ParseBounds(["client | 302 | 200", "okButton | 10 | 21 | 75 | 23", "innerPart | 0 | 0 | 5 | 5"]);
    var merged = ImportVisual.Running(components, running);
    Assert.Multiple(() => {
      Assert.That(merged.Type, Is.EqualTo("Sample.MainForm"));
      Assert.That((merged.ClientWidth, merged.ClientHeight), Is.EqualTo((302, 200)));
      Assert.That(merged.Controls.Keys, Is.EquivalentTo(new[] { "okButton", "timer", "hidden" }));
      Assert.That(merged.Controls["okButton"], Is.EqualTo(new VisualBox(10, 21, 75, 23)));
      Assert.That(merged.Controls["hidden"], Is.Null, "the running form does not show it");
    });
  }

  [Test]
  public void A_worse_score_or_fewer_matched_controls_fails_and_names_the_form() {
    string[] baseline = ["grid | Main.Designer.cs | 0.900 | 5/6", "matching | Form1.Designer.cs | 0.800 | 3/3"];
    var result = ImportVisual.Ratchet(baseline, [Row("grid", "Main.Designer.cs", 0.85, 5, 6), Row("matching", "Form1.Designer.cs", 0.80, 2, 3)], ["grid", "matching"]);
    Assert.That(result.Worse, Is.EqualTo(new[] {
      "grid | Main.Designer.cs: score 0.850 < 0.900",
      "matching | Form1.Designer.cs: 2/3 controls in place < 3/3",
    }));
  }

  [Test]
  public void An_improvement_tightens_the_baseline_and_noise_keeps_it() {
    string[] baseline = ["grid | Main.Designer.cs | 0.900 | 5/6", "grid | Other.Designer.cs | 0.700 | 1/1", "wide | Far.Designer.cs | 0.500 | 0/4"];
    var result = ImportVisual.Ratchet(baseline,
      [Row("grid", "Main.Designer.cs", 0.9512, 6, 6), Row("grid", "Other.Designer.cs", 0.698, 1, 1), Row("grid", "New.Designer.cs", 0.4, 0, 2)], ["grid"]);
    Assert.Multiple(() => {
      Assert.That(result.Worse, Is.Empty, "0.002 below is noise");
      Assert.That(result.Better, Is.EqualTo(new[] { "grid | Main.Designer.cs: 0.900 5/6 -> 0.951 6/6", "grid | New.Designer.cs: new, 0.400 0/2" }));
      Assert.That(result.Baseline, Is.EqualTo(new[] {
        "grid | Main.Designer.cs | 0.951 | 6/6",
        "grid | New.Designer.cs | 0.400 | 0/2",
        "grid | Other.Designer.cs | 0.700 | 1/1",
        "wide | Far.Designer.cs | 0.500 | 0/4",
      }), "a sample that did not run keeps its row");
    });
  }

  [Test]
  public void A_form_whose_original_changes_while_it_runs_may_drop_further() {
    string[] baseline = ["fctb | Logger.Designer.cs | 0.550 | 0/0", "fctb | Main.Designer.cs | 0.550 | 0/0"];
    var result = ImportVisual.Ratchet(baseline, [Row("fctb", "Logger.Designer.cs", 0.50, 0, 0), Row("fctb", "Main.Designer.cs", 0.50, 0, 0)], ["fctb"],
      ["fctb | Logger.Designer.cs"]);
    Assert.Multiple(() => {
      Assert.That(result.Worse, Is.EqualTo(new[] { "fctb | Main.Designer.cs: score 0.500 < 0.550" }), "only the still form is held to the strict tolerance");
      Assert.That(ImportVisual.Ratchet(baseline, [Row("fctb", "Logger.Designer.cs", 0.25, 0, 0)], [], ["fctb | Logger.Designer.cs"]).Worse,
        Is.EqualTo(new[] { "fctb | Logger.Designer.cs: score 0.250 < 0.550" }), "a live form still fails beyond its tolerance");
    });
  }

  [Test]
  public void A_form_that_ran_before_and_is_missing_now_is_worse() {
    var result = ImportVisual.Ratchet(["grid | Main.Designer.cs | 0.900 | 5/6"], [], ["grid"]);
    Assert.That(result.Worse, Is.EqualTo(new[] { "grid | Main.Designer.cs: not compared any more" }));
  }

  [Test]
  public void The_report_lists_the_worst_form_first_with_its_three_pictures_and_differences() {
    VisualEntry[] entries = [
      new(Row("grid", "Main.Designer.cs", 0.9, 1, 1), "grid/Main.Designer.cs.original.png", "grid/Main.Designer.cs.png", "grid/Main.Designer.cs.diff.png", [], null),
      new(Row("matching", "Form1.Designer.cs", 0.5, 0, 1), "matching/Form1.Designer.cs.original.png", "matching/Form1.Designer.cs.png", "matching/Form1.Designer.cs.diff.png", ["okButton moved +0, +3 px"], null),
      new(Row("control", "UserControl1.Designer.cs", 0, 0, 0), null, "control/UserControl1.Designer.cs.png", null, [], "the original did not build"),
    ];
    var html = ImportVisual.Html(entries, ["ookii | TaskDialog.designer.cs: a component, not a control"]);
    var markdown = ImportVisual.Markdown(entries, ["ookii | TaskDialog.designer.cs: a component, not a control"]);
    Assert.Multiple(() => {
      Assert.That(html.IndexOf("UserControl1", StringComparison.Ordinal), Is.LessThan(html.IndexOf("Form1", StringComparison.Ordinal)));
      Assert.That(html.IndexOf("Form1", StringComparison.Ordinal), Is.LessThan(html.IndexOf("Main.Designer", StringComparison.Ordinal)));
      Assert.That(html, Does.Contain("src=\"matching/Form1.Designer.cs.diff.png\""));
      Assert.That(html, Does.Contain("okButton moved +0, +3 px"));
      Assert.That(html, Does.Contain("the original did not build"));
      Assert.That(markdown, Does.Contain("| matching | Form1.Designer.cs | 0.500 | 0/1 | okButton moved +0, +3 px |"));
      Assert.That(html, Does.Contain("<li>ookii | TaskDialog.designer.cs: a component, not a control</li>"));
      Assert.That(markdown, Does.Contain("Not compared: ookii | TaskDialog.designer.cs: a component, not a control"));
    });
  }

  [Test]
  public void A_picture_round_trips_through_png() {
    var picture = Form(7, 5, button: new(1, 1, 3, 2));
    var file = Path.Combine(TestContext.CurrentContext.WorkDirectory, "visual-" + Guid.NewGuid().ToString("N") + ".png");
    try {
      ImportVisual.Save(file, picture);
      var (width, height, argb) = ImageDecoder.DecodePng(File.ReadAllBytes(file));
      Assert.That((width, height, argb), Is.EqualTo((7, 5, picture.Argb)).Using<(int, int, int[]), (int, int, int[])>((a, b) => a.Item1 == b.Item1 && a.Item2 == b.Item2 && a.Item3.SequenceEqual(b.Item3)));
      Assert.That(ImportVisual.Load(file).Argb, Is.EqualTo(picture.Argb));
    } finally {
      File.Delete(file);
    }
  }

  /// <summary>
  /// The Windows run (<c>tests/import-corpus/run.py --visual</c>): every converted corpus form against the
  /// capture of its original build. Writes the report and the tightened baseline into the artifacts and fails
  /// when a form looks worse than <c>tests/import-corpus/visual.txt</c> says it did.
  /// </summary>
  [Test]
  public void Original_and_converted_forms_look_alike() {
    var corpus = Environment.GetEnvironmentVariable("NATIVEFORMS_CORPUS");
    if (string.IsNullOrEmpty(corpus) || Environment.GetEnvironmentVariable("NATIVEFORMS_VISUAL") != "1")
      Assert.Ignore("Run tests/import-corpus/run.py --visual on Windows: it captures the original builds.");

    var artifacts = Path.Combine(corpus!, "artifacts");
    var entries = new List<VisualEntry>();
    var skipped = new List<string>();
    var samples = new List<string>();
    var live = new List<string>();
    foreach (var folder in Directory.EnumerateDirectories(artifacts).Order(StringComparer.Ordinal)) {
      var sample = Path.GetFileName(folder);
      var forms = Directory.EnumerateFiles(folder, "*.bounds.txt")
        .Where(f => !f.EndsWith(".original.bounds.txt", StringComparison.Ordinal) && !f.EndsWith(".converted.bounds.txt", StringComparison.Ordinal))
        .Order(StringComparer.Ordinal).ToList();
      // Every sample of the run counts, so one whose forms all stopped converting shows as worse.
      samples.Add(sample);
      foreach (var file in forms) {
        var stem = file[..^".bounds.txt".Length];
        if (File.Exists(stem + ".original.skip.txt"))
          skipped.Add($"{sample} | {Path.GetFileName(stem)}: {File.ReadAllText(stem + ".original.skip.txt").Trim()}");
        else {
          entries.Add(Compare(sample, stem));
          if (File.Exists(stem + ".original.live.txt"))
            live.Add(entries[^1].Row.Key);
        }
      }
    }

    File.WriteAllText(Path.Combine(artifacts, "visual.html"), ImportVisual.Html(entries, skipped));
    File.WriteAllText(Path.Combine(artifacts, "visual.md"), ImportVisual.Markdown(entries, skipped));
    var baseline = Path.Combine(corpus!, "visual.txt");
    var ratchet = ImportVisual.Ratchet(File.Exists(baseline) ? File.ReadAllLines(baseline) : [], [.. entries.Select(e => e.Row)], samples, live);
    // LF on every host: the file is committed as it comes out.
    var tightened = string.Concat(ratchet.Baseline.Select(line => line + "\n"));
    File.WriteAllText(Path.Combine(artifacts, "visual.txt"), tightened);
    if (Environment.GetEnvironmentVariable("NATIVEFORMS_VISUAL_BASELINE") is { Length: > 0 } regenerate)
      File.WriteAllText(regenerate, tightened);
    foreach (var line in ratchet.Better)
      TestContext.Out.WriteLine("better: " + line);

    Assert.That(ratchet.Worse, Is.Empty, "A converted form looks worse than tests/import-corpus/visual.txt records; see artifacts/visual.html.");

    static VisualEntry Compare(string sample, string stem) {
      var name = Path.GetFileName(stem);
      var components = ImportVisual.ParseBounds(File.ReadAllLines(stem + ".bounds.txt"));
      // The running conversion, as the original runs; the designer's render when the conversion does not run.
      var notes = new List<string>();
      string? convertedPicture = null;
      var converted = components;
      if (File.Exists(stem + ".converted.png") && File.Exists(stem + ".converted.bounds.txt")) {
        convertedPicture = stem + ".converted.png";
        converted = ImportVisual.Running(components, ImportVisual.ParseBounds(File.ReadAllLines(stem + ".converted.bounds.txt")));
      } else if (File.Exists(stem + ".png")) {
        convertedPicture = stem + ".png";
        notes.Add("the conversion did not run (" + FirstLine(stem + ".converted.error.txt", "no capture") + "); compared with the designer's render");
      }

      if (!File.Exists(stem + ".original.png") || convertedPicture is null) {
        var problem = convertedPicture is null ? "the conversion was not rendered" : FirstLine(stem + ".original.error.txt", "the original was not captured");
        return new(new(sample, name, 0, 0, 0), null, Relative(convertedPicture), null, [], problem);
      }

      // What each side did on its way to the screen: retargeted, a dismissed message box, a failing Load.
      foreach (var (file, side) in new[] { (stem + ".original.note.txt", "original"), (stem + ".original.live.txt", "original"), (stem + ".converted.note.txt", "conversion") })
        if (File.Exists(file))
          notes.AddRange(File.ReadAllLines(file).Where(l => l.Length > 0).Select(l => side + ": " + l));

      var original = ImportVisual.Load(stem + ".original.png");
      var picture = ImportVisual.Load(convertedPicture);
      ImportVisual.Save(stem + ".diff.png", ImportVisual.Diff(original, picture));
      var bounds = File.Exists(stem + ".original.bounds.txt")
        ? ImportVisual.CompareBounds(ImportVisual.ParseBounds(File.ReadAllLines(stem + ".original.bounds.txt")), converted)
        : new(0, 0, []);
      return new(new(sample, name, ImportVisual.Similarity(original, picture), bounds.Matched, bounds.Total),
        Relative(stem + ".original.png"), Relative(convertedPicture), Relative(stem + ".diff.png"), bounds.Differences, notes.Count > 0 ? string.Join("; ", notes) : null);

      string? Relative(string? file) => file is null ? null : sample + "/" + Path.GetFileName(file);
    }

    static string FirstLine(string file, string otherwise)
      => File.Exists(file) ? File.ReadLines(file).FirstOrDefault(l => l.Length > 0) ?? otherwise : otherwise;
  }

  private static VisualRow Row(string sample, string form, double score, int matched, int total) => new(sample, form, score, matched, total);

  /// <summary>A white client area with a framed grey button, roughly what a dialog looks like.</summary>
  private static VisualPicture Form(int width, int height, Rectangle? button) {
    var argb = new int[width * height];
    Array.Fill(argb, White);
    if (button is { } b)
      for (var y = b.Y; y < b.Bottom; ++y)
        for (var x = b.X; x < b.Right; ++x)
          argb[y * width + x] = x == b.X || y == b.Y || x == b.Right - 1 || y == b.Bottom - 1 ? Black : unchecked((int)0xFFC0C0C0);

    return new(width, height, argb);
  }
}
