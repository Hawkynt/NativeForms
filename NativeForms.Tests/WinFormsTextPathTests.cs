using System.Buffers.Binary;
using System.Drawing;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Backends.Windows;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;
using Hawkynt.NativeForms.WinForms.Drawing;
using FontFamily = Hawkynt.NativeForms.WinForms.Drawing.FontFamily;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #768: text in a path (<see cref="GraphicsPath.AddString(string, FontFamily, int, float, PointF, StringFormat?)"/>)
/// against what GDI+ 10.0.26100 made on Windows Server 2025 (<c>Fixtures/GdiPlus/text.txt</c>): the box of each glyph,
/// and for some every point and its type. A line is compared where the machine has the very font file GDI+ drew it with,
/// which is the Windows runner.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class WinFormsTextPathCaptureTests {
  private const string Fox = "The quick brown fox jumps over the lazy dog";

  /// <summary>The font files by family: regular, bold, italic, both; a style without a file is made from the regular one.</summary>
  private static readonly Dictionary<string, string?[]> Files = new() {
    ["Arial"] = ["arial.ttf", "arialbd.ttf", "ariali.ttf", "arialbi.ttf"],
    ["Times New Roman"] = ["times.ttf"],
    ["Courier New"] = ["cour.ttf"],
    ["Segoe UI"] = ["segoeui.ttf"],
    ["Segoe UI Symbol"] = ["seguisym.ttf"],
    ["Tahoma"] = ["tahoma.ttf", "tahomabd.ttf"],
    ["Impact"] = ["impact.ttf"],
    ["Microsoft Sans Serif"] = ["micross.ttf"],
    ["Calibri"] = ["calibri.ttf"],
    ["Dotum"] = ["gulim.ttc"],
    ["MS Gothic"] = ["msgothic.ttc"],
    ["Ink Free"] = ["Inkfree.ttf"],
    ["Gabriola"] = ["Gabriola.ttf"],
    ["Franklin Gothic Medium"] = ["framd.ttf"],
    ["Lucida Console"] = ["lucon.ttf"],
    ["Comic Sans MS"] = ["comic.ttf"],
    ["Arial Black"] = ["ariblk.ttf"],
  };

  private static readonly Dictionary<string, List<string>> Capture = Read();

  private static Dictionary<string, List<string>> Read() {
    var sections = new Dictionary<string, List<string>>();
    List<string> current = [];
    foreach (var line in File.ReadLines(Path.Combine(TestContext.CurrentContext.TestDirectory, "Fixtures", "GdiPlus", "text.txt")))
      if (line.StartsWith("## ", StringComparison.Ordinal))
        sections[line[3..]] = current = [];
      else if (!line.StartsWith('#'))
        current.Add(line);
    return sections;
  }

  private static readonly string FontFolder = OperatingSystem.IsWindows() ? Environment.GetFolderPath(Environment.SpecialFolder.Fonts) : "/usr/share/fonts/TTF";

  private static readonly Dictionary<string, bool> Known = [];

  /// <summary>Whether the machine's file is the one of the capture.</summary>
  private static bool IsTheFontOfTheCapture(string family) {
    if (Known.TryGetValue(family, out var known))
      return known;

    return Known[family] = Files.TryGetValue(family, out var files) && Array.TrueForAll(files, static name => {
      var path = Path.Combine(FontFolder, name!);
      if (!File.Exists(path))
        return false;

      var data = File.ReadAllBytes(path);
      return Capture["fonts"].Contains($"file {name} {data.Length} {Convert.ToHexString(SHA256.HashData(data))[..16]}");
    });
  }

  [SetUp]
  public void SetUp() {
    BackendRegistry.Clear();
    if (!OperatingSystem.IsWindows())
      Assert.Ignore("The fonts of the capture are Windows' own.");
    BackendRegistry.Register(new Win32Backend());
  }


  [TearDown]
  public void TearDown() => BackendRegistry.Clear();

  // ---- the lines of the capture --------------------------------------------------------------------

  private delegate void Line(string label, string family, params Func<string>[] results);

  private static string Number(float value) => value.ToString("R", CultureInfo.InvariantCulture);

  /// <summary>The box around the points up to each marker.</summary>
  private static string Boxes(GraphicsPath path) {
    var result = new StringBuilder();
    var (points, types) = (path.PathPoints, path.PathTypes);
    for (int i = 0, first = 0; i < points.Length; ++i) {
      if ((types[i] & (byte)PathPointType.PathMarker) == 0 && i < points.Length - 1)
        continue;

      var glyph = points.AsSpan(first, i + 1 - first).ToArray();
      first = i + 1;
      result.Append(FormattableString.Invariant($"{Number(glyph.Min(static p => p.X))},{Number(glyph.Min(static p => p.Y))},{Number(glyph.Max(static p => p.X))},{Number(glyph.Max(static p => p.Y))} "));
    }

    return result.Length == 0 ? "empty" : result.ToString();
  }

  private static string Points(GraphicsPath path) {
    var result = new StringBuilder();
    var (points, types) = (path.PathPoints, path.PathTypes);
    for (var i = 0; i < points.Length; ++i)
      result.Append(FormattableString.Invariant($"{Number(points[i].X)},{Number(points[i].Y)}:{types[i]:x2} "));
    return result.Length == 0 ? "empty" : result.ToString();
  }

  private static string Add(string text, string family, FontStyle style, float size, RectangleF box, StringFormat? format, bool points = false) {
    using var path = new GraphicsPath();
    using var face = new FontFamily(family);
    path.AddString(text, face, (int)style, size, box, format);
    return points ? Points(path) : Boxes(path);
  }

  private static string Arial20(string text, float width, float height, StringFormat? format) => Add(text, "Arial", 0, 20, new(0, 0, width, height), format);

  private static StringFormat With(StringFormat format, Action<StringFormat> change) {
    var copy = new StringFormat(format);
    change(copy);
    return copy;
  }

  private static StringFormat Tabs(StringFormat format, float first, params float[] stops) => With(format, f => f.SetTabStops(first, stops));

  private static string Codes(string text, string digits) => string.Join("-", text.Select(c => ((int)c).ToString(digits, CultureInfo.InvariantCulture)));

  private static void Raw(Line line) {
    var hotkeys = With(StringFormat.GenericTypographic, static f => f.HotkeyPrefix = HotkeyPrefix.Show);
    foreach (var text in new[] { "l&ll", "&l &l", "&ll", "&l", "l&l" })
      foreach (var style in new[] { FontStyle.Regular, FontStyle.Underline })
        line($"hot {style} {text}", "Arial", () => Add(text, "Arial", style, 2048, default, hotkeys, points: true));
    foreach (var text in new[] { "l l", "l\nl", "l l\nl" })
      foreach (var style in new[] { FontStyle.Regular, FontStyle.Underline, FontStyle.Strikeout, FontStyle.Underline | FontStyle.Strikeout })
        line($"line {style} {text.Replace("\n", "\\n")}", "Arial", () => Add(text, "Arial", style, 2048, default, StringFormat.GenericTypographic, points: true));
    foreach (var family in new[] { "Segoe UI Symbol", "Impact", "Tahoma", "Microsoft Sans Serif", "Dotum", "Ink Free", "Gabriola", "MS Gothic", "Franklin Gothic Medium", "Lucida Console", "Comic Sans MS", "Arial Black" })
      foreach (var style in new[] { FontStyle.Regular, FontStyle.Bold, FontStyle.Italic }) {
        var em = new FontFamily(family).GetEmHeight(style);
        line($"face {family} {style} {em}", family, () => Add("AOl", family, style, em, default, StringFormat.GenericTypographic, points: true));
      }
  }

  private static void Rules(Line line) {
    foreach (var height in new[] { 5, 22, 23, 45, 46, 47 })
      foreach (var trimming in new[] { StringTrimming.None, StringTrimming.Character })
        line($"limit {height} {trimming}", "Arial",
            () => Arial20(Fox, 130, height, new(StringFormatFlags.LineLimit) { Trimming = trimming }),
            () => Arial20(Fox, 130, height, new() { Trimming = trimming }));
    foreach (var trimming in Enum.GetValues<StringTrimming>()) {
      StringFormat format = new() { Trimming = trimming }, oneLine = new(StringFormatFlags.NoWrap) { Trimming = trimming };
      line($"para {trimming}", "Arial",
          () => Arial20("ab\ncd\nef", 130, 40, format),
          () => Arial20("ab\nThe quick brown fox jumps\nef", 130, 100, format),
          () => Arial20("ab\nThe quick brown fox jumps\nef", 130, 100, oneLine),
          () => Arial20("ab cd", 130, 20, format));
      line($"path {trimming}", "Arial",
          () => Arial20(@"C:\Windows\System32\drivers\etc\hosts", 200, 20, oneLine),
          () => Arial20(@"C:\Windows\System32\averyveryverylongname.txt", 130, 20, oneLine),
          () => Arial20("/usr/share/fonts/truetype/arial.ttf", 200, 20, oneLine));
      line($"tiny {trimming}", "Arial",
          () => Arial20("Wide", 10, 20, format), () => Arial20("Wide", 40, 20, format), () => Arial20("Wide", 4, 20, format), () => Arial20("Wide word", 40, 20, format));
      line($"right {trimming}", "Arial",
          () => Arial20(Fox, 130, 60, new() { Trimming = trimming, Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Far }));
    }

    foreach (var family in new[] { "Arial", "Segoe UI", "Calibri", "Times New Roman" })
      foreach (var text in new[] { "AVAV", "To Ty", "11", "AV To" })
        line($"kern {family} {text}", family,
            () => Add(text, family, 0, 2048, default, StringFormat.GenericTypographic),
            () => Add(text, family, 0, 2048, default, null));
    foreach (var text in new[] {
      "\u4e2d\u6587\u5b57\u7b26\u4e32", "ab\u4e2dcd ef", "a/b/c/d/e/f/g", "a,b,c,d,e,f", "a.b.c.d.e.f", "10%20%30%40", "aa(bb)cc[dd]", "a+b=c*d&e|f",
      "a\u2013b\u2014cd\u2026ef", "a?b!c;d:efg", "word--next", "-a -b --cc", "x\u200By\u200Bzzzzz", "don't \"quote me\" ok",
    })
      line($"break {Codes(text, "x2")}", "MS Gothic", () => Add(text, "MS Gothic", 0, 20, new(0, 0, 60, 200), null));
    var rightToLeft = new StringFormat(StringFormatFlags.DirectionRightToLeft);
    line("bidi", "Arial",
        () => Arial20("ab \u05d0\u05d1 12 \u05d2 cd", 0, 0, null), () => Arial20("ab \u05d0\u05d1 12 \u05d2 cd", 0, 0, rightToLeft),
        () => Arial20("\u05d0\u05d1 (12) cd!", 0, 0, null), () => Arial20("Hello, (world)!", 0, 0, rightToLeft));
    line("tabright", "Arial",
        () => Arial20("a\tb", 0, 0, Tabs(new() { Alignment = StringAlignment.Far }, 0, 50)),
        () => Arial20("a\tb", 200, 50, Tabs(new() { Alignment = StringAlignment.Center }, 0, 50)),
        () => Arial20("a\tb", 60, 50, Tabs(new(), 0, 50)));
  }

  private static void Heights(Line line) {
    foreach (var (family, em) in new[] { ("Arial", 20f), ("Arial", 40f), ("Segoe UI", 20f), ("Courier New", 20f) })
      foreach (var flags in new StringFormatFlags[] { 0, StringFormatFlags.LineLimit })
        foreach (var trimming in new[] { StringTrimming.None, StringTrimming.Character, StringTrimming.Word, StringTrimming.EllipsisCharacter, StringTrimming.EllipsisPath })
          foreach (var format in new[] { new StringFormat(), StringFormat.GenericTypographic })
            line($"rows {family} {Number(em)} {(int)flags} {trimming}{(format.FormatFlags == 0 ? "" : " typographic")}", family, () => {
              // From which height on one more line shows, told by the points of its letters.
              format.FormatFlags = flags;
              format.Trimming = trimming;
              var (result, last) = (new StringBuilder(), -1);
              using var face = new FontFamily(family);
              for (var height = 0.25f; height < em * 3; height += 0.25f) {
                using var path = new GraphicsPath();
                path.AddString("l\nl\nl\nl", face, 0, em, new RectangleF(0, 0, 300, height), format);
                if (path.PointCount / 4 != last)
                  result.Append(FormattableString.Invariant($"{Number(height)}={last = path.PointCount / 4} "));
              }

              return result.ToString();
            });
    var middle = new StringFormat(StringFormatFlags.NoWrap) { Trimming = StringTrimming.EllipsisPath };
    for (var width = 60; width < 240; width += 12) {
      var room = width;
      line($"tail {width}", "Arial", () => Arial20(@"C:\Windows\lllllllllll", room, 20, middle));
    }

    foreach (var text in new[] { @"aaaa\bbbb\", @"\aaaaaaaaaaaa", "aaaaaa/bbbbbb/cc" })
      line($"tail2 {text}", "Arial", () => Arial20(text, 90, 20, middle));
  }

  private static void Wrap(Line line) {
    foreach (var (name, format) in new[] { ("default", StringFormat.GenericDefault), ("typographic", StringFormat.GenericTypographic), ("new", new StringFormat()) })
      foreach (var box in new RectangleF[] { new(10, 5, 120, 200), new(10, 5, 120, 60), new(10, 5, 120, 0), new(10, 5, 0, 60), new(10, 5, 20, 100) })
        line($"{name} {box.Width}x{box.Height}", "Arial", () => Add(Fox, "Arial", 0, 20, box, format));
    foreach (var trimming in Enum.GetValues<StringTrimming>())
      foreach (var flags in new StringFormatFlags[] { 0, StringFormatFlags.NoWrap, StringFormatFlags.LineLimit, StringFormatFlags.NoClip })
        foreach (var height in new[] { 24, 60 })
          line($"trim {trimming} {(int)flags} {height}", "Arial", () => Arial20(Fox, 130, height, new(flags) { Trimming = trimming }));
    for (var width = 99; width < 107; ++width) {
      var room = width;
      line($"fit {width}", "Arial", () => Arial20("The quick brown", room, 100, null), () => Arial20("The quick brown", room, 100, StringFormat.GenericTypographic));
    }

    line("long", "Arial", static () => Arial20("Donaudampfschifffahrtsgesellschaft and", 100, 200, null));
    line("hyphen", "Arial", static () => Arial20("well-known self/made co\u00ADoperate (a)b x\u00A0y", 70, 300, null));
    line("spaces", "Arial", static () => Arial20("a    b     c ", 50, 300, null));
    line("breaks", "Arial", static () => Arial20("a\r\nb\rc\n\nd\n", 200, 300, null));
  }

  private static void Align(Line line) {
    foreach (var (name, format) in new[] { ("default", StringFormat.GenericDefault), ("typographic", StringFormat.GenericTypographic) })
      foreach (var across in Enum.GetValues<StringAlignment>())
        foreach (var down in Enum.GetValues<StringAlignment>())
          foreach (var flags in new StringFormatFlags[] { 0, StringFormatFlags.DirectionRightToLeft, StringFormatFlags.DirectionVertical, StringFormatFlags.DirectionVertical | StringFormatFlags.DirectionRightToLeft }) {
            var aligned = With(format, f => {
              f.Alignment = across;
              f.LineAlignment = down;
              f.FormatFlags |= flags;
            });
            line($"{name} {across} {down} {(int)flags} rect", "Arial",
                () => $"{Add("Ab  \nCde", "Arial", 0, 20, new(10, 20, 200, 150), aligned)} point {Add("Ab  \nCde", "Arial", 0, 20, new(10, 20, 0, 0), aligned)}");
          }

    var box = new RectangleF(10, 20, 200, 150);
    line("trailing", "Arial",
        () => Add("Ab  ", "Arial", 0, 20, box, new(StringFormatFlags.MeasureTrailingSpaces) { Alignment = StringAlignment.Far }),
        () => Add("Ab  ", "Arial", 0, 20, box, new() { Alignment = StringAlignment.Far }));
    var flat = new RectangleF(10, 20, 50, 10);
    line("overflow", "Arial",
        () => Add("Wide text", "Arial", 0, 20, flat, new(StringFormatFlags.NoWrap) { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.None }),
        () => Add("Wide text", "Arial", 0, 20, flat, new(StringFormatFlags.NoWrap) { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Far, Trimming = StringTrimming.None }));
  }

  private static void Styles(Line line) {
    foreach (var style in new[] { FontStyle.Underline, FontStyle.Strikeout, FontStyle.Underline | FontStyle.Strikeout })
      foreach (var family in new[] { "Arial", "Times New Roman", "Courier New", "Segoe UI" })
        line($"lines {style} {family}", family, () => Add("a b \nc", family, style, 40, default, null) + Add("a b \nc", family, style, 40, default, StringFormat.GenericTypographic));
    line("wrapped", "Arial",
        static () => Add("aa bb cc", "Arial", FontStyle.Underline, 20, new(0, 0, 60, 200), null),
        static () => Add("aa bb", "Arial", FontStyle.Underline, 20, new(0, 0, 160, 200), new() { Alignment = StringAlignment.Center }));
    foreach (var family in new[] { "Arial", "Arial Black", "Tahoma", "Segoe UI Symbol", "Impact", "Microsoft Sans Serif" })
      foreach (var style in new[] { FontStyle.Regular, FontStyle.Bold, FontStyle.Italic, FontStyle.Bold | FontStyle.Italic })
        line($"style {family} {style} True", family, () => Add("TL", family, style, 2048, default, StringFormat.GenericTypographic, points: true));
    foreach (var text in new[] { "AV", "To", "fi", "Te\u0301", "\u00e9", "\u20ac", "\u05d0\u05d1", "a\u05d0b", "\ud83d\ude00", "\u0001", "1/2" })
      foreach (var format in new[] { StringFormat.GenericDefault, StringFormat.GenericTypographic })
        line($"chars {Codes(text, "x4")}", "Arial", () => Add(text, "Arial", 0, 100, default, format));
    foreach (var em in new[] { 1f, 7.3f, 12f, 13.333333f, 100f, 1000f })
      line($"em {Number(em)}", "Arial",
          () => Add("Wing", "Arial", 0, em, new(1.3f, 2.7f, 0, 0), null),
          () => Add("Wing", "Arial", 0, em, new(1.3f, 2.7f, em * 5, em * 3), new() { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center }));
  }

  private static void TabsAndHotkeys(Line line) {
    foreach (var (first, stops) in new (float, float[])[] { (0, []), (0, [100]), (10, [50, 60]), (0, [5, 80]), (0, [40]) })
      foreach (var text in new[] { "a\tb", "\tb", "a\tb\tc\td", "a\t\tb" })
        foreach (var format in new[] { StringFormat.GenericDefault, StringFormat.GenericTypographic })
          line($"tabs {Number(first)} {string.Join(",", stops)} {text.Replace("\t", "\\t")}", "Arial", () => Arial20(text, 0, 0, Tabs(format, first, stops)));
    foreach (var prefix in Enum.GetValues<HotkeyPrefix>())
      foreach (var text in new[] { "a&bc", "a&&b", "ab&", "&a &b", "&\u00e9" })
        foreach (var format in new[] { StringFormat.GenericDefault, StringFormat.GenericTypographic })
          line($"hotkey {prefix} {text}", "Arial", () => Arial20(text, 0, 0, With(format, f => f.HotkeyPrefix = prefix)));
    line("hotkey bold", "Arial", static () => Add("a&bc", "Arial", FontStyle.Bold | FontStyle.Underline, 20, default, new() { HotkeyPrefix = HotkeyPrefix.Show }));
    foreach (var flags in new[] { 1024, 4, 32, 2048, 8192, 16384 })
      line($"flag {flags}", "Arial", () => Arial20("a \u200e\u00ad b", 0, 0, new((StringFormatFlags)flags)));
    line("append", "Arial", static () => {
      using var path = new GraphicsPath();
      path.AddLine(0, 0, 5, 5);
      path.AddString("l", new("Arial"), 0, 20, new PointF(0, 0), null);
      path.AddLine(7, 7, 9, 9);
      return Points(path);
    });
  }

  // ---- comparing -----------------------------------------------------------------------------------

  private static void Compare(string section, Action<Line> lines) {
    var (expected, compared, wrong) = (Capture[section], 0, new List<string>());
    var from = 0;
    lines((label, family, results) => {
      if (!IsTheFontOfTheCapture(family))
        return;

      // The capture has more lines than fonts are listed here; labels repeat, in the same order.
      var at = expected.FindIndex(from, line => line.StartsWith(label + " ", StringComparison.Ordinal));
      if (at < 0) {
        wrong.Add($"{label}: not in the capture");
        return;
      }

      from = at + 1;
      ++compared;
      var actual = string.Join(" | ", results.Select(static result => result()));
      if (Difference(expected[at][(label.Length + 1)..], actual, Tolerance(label)) is { } difference)
        wrong.Add($"{label}: {difference}");
    });
    TestContext.Out.WriteLine($"{section}: {compared} lines compared.");
    Assert.That(wrong, Is.Empty, string.Join('\n', wrong));
    if (compared == 0)
      Assert.Ignore("The machine has other fonts than the capture.");
  }

  /// <summary>
  /// How far apart, in units, two numbers of a line may be. GDI+ runs the instructions of some fonts, which move
  /// points of three of the captured ones by a unit; the bold faces it makes of glyphs with short and sharp edges
  /// differ by up to 1.4 % of the em, 1.9 % where the outlines run the other way round (Dotum); letters that run to
  /// the left stand up to 3 % of themselves aside in a line of both directions.
  /// </summary>
  private static float Tolerance(string label) {
    if (label == "bidi" || label.Contains("05d0"))
      return 0.35f;
    if (label.StartsWith("face ", StringComparison.Ordinal) && label.Contains(" Bold"))
      return (label.StartsWith("face Dotum", StringComparison.Ordinal) ? 0.019f : 0.014f) * int.Parse(label[(label.LastIndexOf(' ') + 1)..], CultureInfo.InvariantCulture);
    return label.StartsWith("face Impact", StringComparison.Ordinal) || label.StartsWith("face Lucida", StringComparison.Ordinal) || label.StartsWith("face Dotum", StringComparison.Ordinal) || label.StartsWith("face Arial Black", StringComparison.Ordinal)
        ? 1.5f : 0.02f;
  }

  /// <summary>
  /// What two results differ in, numbers by more than <paramref name="tolerance"/> units and a point in 1600;
  /// <see langword="null"/> when they agree.
  /// </summary>
  private static string? Difference(string expected, string actual, float tolerance) {
    var (wanted, given) = (expected.Split(' ', StringSplitOptions.RemoveEmptyEntries), actual.Split(' ', StringSplitOptions.RemoveEmptyEntries));
    if (wanted.Length != given.Length)
      return $"{given.Length} parts, not {wanted.Length}\n  GDI+ {expected}\n  here {actual}";

    for (var i = 0; i < wanted.Length; ++i) {
      var (left, right) = (wanted[i].Split(',', ':', '='), given[i].Split(',', ':', '='));
      if (left.Length != right.Length)
        return $"{given[i]}, not {wanted[i]}";

      for (var k = 0; k < left.Length; ++k) {
        if (left[k] == right[k])
          continue;

        if (wanted[i].Contains(':') && k == left.Length - 1 || !float.TryParse(left[k], NumberStyles.Float, CultureInfo.InvariantCulture, out var a) || !float.TryParse(right[k], NumberStyles.Float, CultureInfo.InvariantCulture, out var b)
            || Math.Abs(a - b) > Math.Max(tolerance, Math.Abs(a) * 0.0006f))
          return $"part {i} is {given[i]}, not {wanted[i]}\n  GDI+ {expected}\n  here {actual}";
      }
    }

    return null;
  }

  [Test]
  public void Given_Hotkeys_Rules_AndStyles_When_AddedToAPath_Then_EveryPointIsGdisOwn() => Compare("text raw", Raw);

  [Test]
  public void Given_TooMuchText_When_AddedToAPath_Then_ItBreaksAndIsTrimmedAsGdiPlusDoes() {
    Compare("text wrap", Wrap);
    Compare("text rules", Rules);
  }

  [Test]
  public void Given_ALowBox_When_TextIsAdded_Then_AsManyLinesShowAsInGdiPlus() => Compare("text heights", Heights);

  [Test]
  public void Given_AnAlignmentAndADirection_When_TextIsAdded_Then_ItStandsWhereGdiPlusPutsIt() => Compare("text align", Align);

  [Test]
  public void Given_AStyleTheFontLacks_When_TextIsAdded_Then_ItIsMadeAsGdiMakesIt() => Compare("text styles", Styles);

  [Test]
  public void Given_TabsAndHotkeys_When_TextIsAdded_Then_TheyCountAsInGdiPlus() => Compare("text tabs", TabsAndHotkeys);
}

/// <summary>
/// #768: text in a path from two small fonts of our own (<c>Fixtures/Fonts</c>), one with TrueType and one with
/// PostScript outlines, which the headless backend hands out: an em of 1024 units, a cell of 1000 and 200 and lines 1300
/// apart, so every number can be worked out by hand.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class WinFormsTextPathTests {
  private static byte[] FontFile(string name) => File.ReadAllBytes(Path.Combine(TestContext.CurrentContext.TestDirectory, "Fixtures", "Fonts", name));

  /// <summary>A table of a font file, as a platform hands it out.</summary>
  private static byte[]? Table(byte[] font, string tag) {
    for (var at = 12; at < 12 + BinaryPrimitives.ReadUInt16BigEndian(font.AsSpan(4)) * 16; at += 16)
      if (Encoding.ASCII.GetString(font, at, 4) == tag)
        return font.AsSpan((int)BinaryPrimitives.ReadUInt32BigEndian(font.AsSpan(at + 8)), (int)BinaryPrimitives.ReadUInt32BigEndian(font.AsSpan(at + 12))).ToArray();
    return null;
  }

  [SetUp]
  public void SetUp() {
    BackendRegistry.Clear();
    var fonts = new Dictionary<string, byte[]> { ["Shapes"] = FontFile("shapes.ttf"), ["Curves"] = FontFile("shapes.otf") };
    BackendRegistry.Register(new HeadlessBackend { FontTables = (font, tag) => fonts.TryGetValue(font.Family, out var file) ? Table(file, tag) : null });
  }

  [TearDown]
  public void TearDown() => BackendRegistry.Clear();

  private static GraphicsPath Text(string text, float size = 1024, RectangleF box = default, StringFormat? format = null, FontStyle style = 0, string family = "Shapes") {
    var path = new GraphicsPath();
    path.AddString(text, new(family), (int)style, size, box, format ?? StringFormat.GenericTypographic);
    return path;
  }

  /// <summary>The left and upper edge of each letter.</summary>
  private static string Letters(GraphicsPath path) {
    var result = new List<string>();
    var (points, types) = (path.PathPoints, path.PathTypes);
    for (int i = 0, first = 0; i < points.Length; ++i)
      if ((types[i] & (byte)PathPointType.PathMarker) != 0 || i == points.Length - 1) {
        var letter = points[first..(i + 1)];
        result.Add(FormattableString.Invariant($"{letter.Min(static p => p.X):0.##},{letter.Min(static p => p.Y):0.##}"));
        first = i + 1;
      }

    return string.Join(' ', result);
  }

  [TestCase("Shapes")]
  [TestCase("Curves")]
  public void Given_ALetter_When_AddedToAPath_Then_ItsOutlineStandsOnTheBaseline(string family) {
    using var path = Text("A", family: family, box: new(10, 20, 0, 0));
    Assert.Multiple(() => {
      Assert.That(path.PathPoints, Is.EqualTo(new PointF[] { new(10, 1020), new(10, 320), new(510, 320), new(510, 1020) }));
      Assert.That(path.PathTypes, Is.EqualTo(new byte[] { 0x00, 0x01, 0x01, 0xA1 }));
    });
  }

  [Test]
  public void Given_ATrueTypeCurve_When_AddedToAPath_Then_ItIsACubicOfTheSameShape() {
    // The circle of "B" has no point on its outline: it starts midway between its first and last one.
    using var path = Text("B");
    Assert.Multiple(() => {
      Assert.That(path.PathPoints[0], Is.EqualTo(new PointF(300, 1000)));
      Assert.That(path.PathPoints[3], Is.EqualTo(new PointF(100, 700)));
      Assert.That(path.PathPoints[1].X, Is.EqualTo(300 - (200 * 2 / 3f)).Within(0.001f));
      Assert.That(path.PathPoints[^1], Is.EqualTo(path.PathPoints[0]));
      Assert.That(path.GetBounds(), Is.EqualTo(new RectangleF(100, 400, 400, 600)));
    });
  }

  [Test]
  public void Given_APostScriptCurve_When_AddedToAPath_Then_ItsPointsAreTheFonts() {
    using var path = Text("C", family: "Curves");
    Assert.That(path.PathPoints[4..], Is.EqualTo(new PointF[] { new(250, 150), new(260, 10), new(480, 20), new(450, 150) }));
  }

  [Test]
  public void Given_ALetterMadeOfOthers_When_AddedToAPath_Then_ItsPartsAreScaledAndMoved() {
    using var path = Text("C");
    using var iterator = new GraphicsPathIterator(path);
    using var accent = new GraphicsPath();
    iterator.NextSubpath(accent, out _);
    iterator.NextSubpath(accent, out _);
    Assert.That((iterator.SubpathCount, accent.GetBounds()), Is.EqualTo((2, new RectangleF(250, 0, 200, 300))));
  }

  [Test]
  public void Given_ACharacterBeyondTheFirstPlane_When_AddedToAPath_Then_ItIsOneLetter() {
    using var path = Text("\U0001F600l");
    Assert.That(Letters(path), Is.EqualTo("0,0 1050,300"));
  }

  [Test]
  public void Given_ACharacterTheFontLacks_When_AddedToAPath_Then_ItIsTheFontsBox() {
    using var path = Text("zl");
    Assert.That(Letters(path), Is.EqualTo("50,300 550,300"));
  }

  [Test]
  public void Given_TwoFormats_When_TextIsAdded_Then_OnlyGdisTypographicOneSetsItAsTheFontSays() {
    // The kern table that sets "A" and "B" closer does not count; the other formats keep a sixth of an em free and space
    // letters 3 % wider.
    using var typographic = Text("ABA");
    using var plain = Text("ABA", format: new());
    Assert.Multiple(() => {
      Assert.That(Letters(typographic), Is.EqualTo("0,300 700,400 1200,300"));
      Assert.That(Letters(plain), Is.EqualTo("170.5,300 888.5,400 1406.5,300"));
    });
  }

  [Test]
  public void Given_ANarrowBox_When_TextIsAdded_Then_ItWrapsBetweenWords() {
    using var path = Text("ll ll llllll", box: new(0, 0, 1000, 0));
    Assert.That(Letters(path), Is.EqualTo("50,300 250,300 50,1600 250,1600 50,2900 250,2900 450,2900 650,2900 850,2900 50,4200"));
  }

  [TestCase(StringTrimming.None, "50,300 250,300 450,300 650,300 850,300 1050,300 1250,300 1450,300")]
  [TestCase(StringTrimming.Character, "50,300 250,300 450,300 650,300 850,300 1050,300 1250,300")]
  [TestCase(StringTrimming.EllipsisCharacter, "50,300 250,300 500,900")]
  public void Given_ALongLine_When_ItIsTrimmed_Then_ItEndsAsTheFormatSays(StringTrimming trimming, string letters) {
    using var path = Text("llllllll", box: new(0, 0, 1400, 0), format: With(static f => f.FormatFlags = StringFormatFlags.NoWrap, trimming));
    Assert.That(Letters(path), Is.EqualTo(letters));
  }

  private static StringFormat With(Action<StringFormat> change, StringTrimming trimming = StringTrimming.None) {
    var format = StringFormat.GenericTypographic;
    format.Trimming = trimming;
    change(format);
    return format;
  }

  [Test]
  public void Given_AHotkey_When_ItIsShown_Then_ItsLetterIsUnderlined() {
    using var path = Text("&A", format: With(static f => f.HotkeyPrefix = HotkeyPrefix.Show));
    Assert.That(path.PathPoints[4..], Is.EqualTo(new PointF[] { new(0, 1075), new(600, 1075), new(600, 1125), new(0, 1125) }));
  }

  [Test]
  public void Given_AStyleTheFontLacks_When_TextIsAdded_Then_ItIsMade() {
    using var bold = Text("A", style: FontStyle.Bold);
    using var italic = Text("A", style: FontStyle.Italic);
    Assert.Multiple(() => {
      // GDI makes a face of 1024 units 21 wider and 20 higher, to the right and upwards.
      Assert.That(bold.GetBounds(), Is.EqualTo(new RectangleF(0, 280, 521, 720)));
      Assert.That(italic.PathPoints[1].X, Is.EqualTo(700 * 0.33984375f).Within(1 / 64f));
      Assert.That(italic.PathPoints[0], Is.EqualTo(new PointF(0, 1000)));
    });
  }

  [Test]
  public void Given_TabStops_When_TheyAreSet_Then_TextGoesThereInAPathAndOnASurface() {
    var format = With(static f => f.SetTabStops(100, [400, 300]));
    using var path = Text("l\tl\tl\tl", format: format);
    var surface = new RecordingGraphics();
    using var g = new Graphics(surface);
    var font = new Font("Shapes", 9);
    using var brush = new SolidBrush(Color.Black);
    g.DrawString("l\tl\tl", font, brush, 10, 0, With(static f => f.SetTabStops(100, [400, 300])));
    Assert.Multiple(() => {
      Assert.That(Letters(path), Is.EqualTo("50,300 550,300 850,300 1250,300"));
      Assert.That(format.GetTabStops(out var first), Is.EqualTo(new[] { 400f, 300f }));
      Assert.That(first, Is.EqualTo(100));
      Assert.That(string.Join('\n', surface.Operations), Does.Contain("10,0").And.Contain("510,0").And.Contain("810,0"));
      Assert.That(g.MeasureString("l\tl", font, 0, format).Width, Is.EqualTo(500 + g.MeasureString("l", font).Width));
      Assert.Throws<ArgumentException>(() => format.SetTabStops(-1, []));
      Assert.Throws<NotImplementedException>(() => format.SetTabStops(0, [-1]));
      Assert.Throws<ArgumentNullException>(() => format.SetTabStops(0, null!));
    });
  }

  [TestCase("AB", 600 - 100)] // the pair's own adjustment and the one of its classes
  [TestCase("Al", 600 - 40)]
  [TestCase("Cl", 700 - 40)]
  [TestCase("ll", 200)] // listed for Cyrillic only
  [TestCase("BA", 600)]
  public void Given_AFontThatPositionsGlyphs_When_TextIsAdded_Then_ItIsKernedByThatAndNotByTheKernTable(string text, int advance) {
    using var both = Text(text, family: "Curves");
    using var second = Text(text[1..], family: "Curves");
    var letters = both.PointCount - second.PointCount;
    Assert.That(both.PathPoints[letters].X - second.PathPoints[0].X, Is.EqualTo(advance));
  }

  [Test]
  public void Given_AFontThatAsksForItsTypographicMetrics_Then_TheyAreItsCellAndLine() {
    var file = FontFile("shapes.ttf");
    BackendRegistry.Clear();
    BackendRegistry.Register(new HeadlessBackend {
      FontTables = (_, tag) => {
        var table = Table(file, tag);
        if (tag == "OS/2")
          table![63] |= 0x80;
        return table;
      },
    });
    var family = new FontFamily("Shapes");
    Assert.That((family.GetCellAscent(0), family.GetCellDescent(0), family.GetLineSpacing(0)), Is.EqualTo((800, 200, 1000)));
  }

  [Test]
  public void Given_AFamily_Then_ItsMetricsAreTheFonts() {
    var family = new FontFamily("Shapes");
    Assert.That(
        (family.GetEmHeight(0), family.GetCellAscent(0), family.GetCellDescent(0), family.GetLineSpacing(0)),
        Is.EqualTo((1024, 1000, 200, 1300)));
  }

  [Test]
  public void Given_NothingToDraw_When_TextIsAdded_Then_ThePathStaysAsItIs() {
    using var path = Text("", box: new(1, 2, 3, 4));
    path.AddString("A", new("Shapes"), 0, 0, new Point(1, 2), null);
    path.AddString("A", new("Shapes"), 0, 10, new Rectangle(1, 2, -3, 4), null);
    Assert.Multiple(() => {
      Assert.That(path.PointCount, Is.Zero);
      Assert.Throws<ArgumentNullException>(() => path.AddString(null!, new("Shapes"), 0, 10, new Point(1, 2), null));
      Assert.Throws<ArgumentNullException>(() => path.AddString("A", null!, 0, 10, new Point(1, 2), null));
      Assert.Throws<PlatformNotSupportedException>(() => path.AddString("A", new("Bitmaps"), 0, 10, new Point(1, 2), null));
    });
  }

  [Test]
  public void Given_ADamagedFont_When_TextIsAdded_Then_NothingBreaks() {
    // Every table cut short at every length still gives an answer.
    foreach (var file in new[] { FontFile("shapes.ttf"), FontFile("shapes.otf") })
    foreach (var tag in new[] { "cmap", "glyf", "CFF ", "loca", "hmtx", "GPOS", "maxp", "OS/2", "post" })
      for (var length = 0; length < Table(file, tag)?.Length; length += 3) {
        var cut = length;
        BackendRegistry.Clear();
        BackendRegistry.Register(new HeadlessBackend { FontTables = (_, name) => Table(file, name) is { } table ? name == tag ? table[..cut] : table : null });
        Assert.DoesNotThrow(() => Text("ABC \U0001F600").Dispose(), $"{tag} of {length} bytes");
      }
  }
}
