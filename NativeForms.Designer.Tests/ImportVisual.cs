using System.Globalization;
using System.Net;
using System.Text;
using Hawkynt.NativeForms.Design;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Designer.Tests;

/// <summary>A picture as row-major 0xAARRGGBB pixels.</summary>
internal readonly record struct VisualPicture(int Width, int Height, int[] Argb);

/// <summary>A control's bounds in its form's client coordinates.</summary>
internal readonly record struct VisualBox(int X, int Y, int Width, int Height);

/// <summary>
/// One side's control bounds: the client size and, by name, each control's box; <see langword="null"/> when the
/// conversion has the component but does not show it.
/// </summary>
internal sealed record VisualBounds(string? Type, int ClientWidth, int ClientHeight, IReadOnlyDictionary<string, VisualBox?> Controls);

/// <summary>How many controls of the original stay in place (within a pixel), and what moved, resized or vanished.</summary>
internal sealed record BoundsComparison(int Matched, int Total, IReadOnlyList<string> Differences);

/// <summary>A form's result: the image score (0 to 1) and the controls in place.</summary>
internal sealed record VisualRow(string Sample, string Form, double Score, int Matched, int Total) {
  public string Key => this.Sample + " | " + this.Form;

  public string Measures => FormattableString.Invariant($"{this.Score:0.000} {this.Matched}/{this.Total}");

  public override string ToString() => FormattableString.Invariant($"{this.Key} | {this.Score:0.000} | {this.Matched}/{this.Total}");
}

/// <summary>The ratchet's verdict: what got worse, what improved, and the tightened baseline.</summary>
internal sealed record VisualRatchet(IReadOnlyList<string> Worse, IReadOnlyList<string> Better, IReadOnlyList<string> Baseline);

/// <summary>One report entry: the result, the three pictures (paths relative to the report) and the bounds differences.</summary>
internal sealed record VisualEntry(VisualRow Row, string? Original, string? Converted, string? Diff, IReadOnlyList<string> Differences, string? Problem);

/// <summary>
/// Compares an original WinForms form with its conversion (#477). The score is the mean SSIM (Wang, Bovik,
/// Sheikh and Simoncelli, 2004) of the luma over 8×8 windows at a stride of 4, on the client areas aligned
/// at their top-left corner, times the share of the larger area both cover. Bounds are compared by control
/// name, within a pixel.
/// </summary>
internal static class ImportVisual {
  /// <summary>How much lower a score may come out before the ratchet calls it worse: font smoothing and runner images vary a little.</summary>
  public const double Tolerance = 0.005;

  /// <summary>How far the score of a form whose original changes while it runs (a timer, an animation) may drop.</summary>
  public const double LiveTolerance = 0.25;

  private const int Window = 8;
  private const int Stride = 4;
  private const double C1 = 0.01 * 255 * (0.01 * 255);
  private const double C2 = 0.03 * 255 * (0.03 * 255);
  private const int Changed = 32;
  private const int Red = unchecked((int)0xFFFF0000);
  private const int Magenta = unchecked((int)0xFFFF00FF);

  public static VisualPicture Load(string file) {
    var (width, height, argb) = ImageDecoder.DecodePng(File.ReadAllBytes(file));
    return new(width, height, argb);
  }

  public static void Save(string file, VisualPicture picture) => File.WriteAllBytes(file, PngWriter.Encode(picture.Width, picture.Height, picture.Argb));

  /// <summary>The image score: 1 for the same picture, near 0 for an unrelated one.</summary>
  public static double Similarity(VisualPicture original, VisualPicture converted) {
    var width = Math.Min(original.Width, converted.Width);
    var height = Math.Min(original.Height, converted.Height);
    if (width <= 0 || height <= 0)
      return 0;

    var a = Luma(original, width, height);
    var b = Luma(converted, width, height);
    var windowWidth = Math.Min(Window, width);
    var windowHeight = Math.Min(Window, height);
    double sum = 0;
    var count = 0;
    for (var top = 0; top + windowHeight <= height; top += Stride)
      for (var left = 0; left + windowWidth <= width; left += Stride) {
        sum += Ssim(a, b, width, left, top, windowWidth, windowHeight);
        ++count;
      }

    var coverage = (double)width * height / Math.Max((long)original.Width * original.Height, (long)converted.Width * converted.Height);
    return Math.Clamp(sum / count * coverage, 0, 1);
  }

  /// <summary>
  /// The difference picture over both client areas: changed pixels red, area only one side has magenta, the
  /// rest the original in pale grey.
  /// </summary>
  public static VisualPicture Diff(VisualPicture original, VisualPicture converted) {
    var width = Math.Max(original.Width, converted.Width);
    var height = Math.Max(original.Height, converted.Height);
    var argb = new int[width * height];
    for (var y = 0; y < height; ++y)
      for (var x = 0; x < width; ++x) {
        int pixel;
        if (x >= original.Width || y >= original.Height || x >= converted.Width || y >= converted.Height)
          pixel = Magenta;
        else {
          var p = original.Argb[y * original.Width + x];
          var q = converted.Argb[y * converted.Width + x];
          var delta = Math.Max(Math.Abs(((p >> 16) & 0xFF) - ((q >> 16) & 0xFF)), Math.Max(Math.Abs(((p >> 8) & 0xFF) - ((q >> 8) & 0xFF)), Math.Abs((p & 0xFF) - (q & 0xFF))));
          if (delta > Changed)
            pixel = Red;
          else {
            var grey = 192 + (int)(Luma(p) / 4);
            pixel = unchecked((int)0xFF000000) | (grey << 16) | (grey << 8) | grey;
          }
        }

        argb[y * width + x] = pixel;
      }

    return new(width, height, argb);
  }

  /// <summary>
  /// Reads a bounds file: <c>type | Namespace.Form</c> (optional), <c>client | width | height</c>, then
  /// <c>name | x | y | width | height</c> or <c>name | missing</c> per control.
  /// </summary>
  public static VisualBounds ParseBounds(IEnumerable<string> lines) {
    string? type = null;
    int clientWidth = 0, clientHeight = 0;
    var controls = new Dictionary<string, VisualBox?>(StringComparer.Ordinal);
    foreach (var line in lines) {
      var fields = line.Split(" | ");
      if (fields.Length < 2)
        continue;
      if (fields[0] == "type")
        type = fields[1];
      else if (fields[0] == "converted")
        continue;
      else if (fields[0] == "client" && fields.Length == 3) {
        clientWidth = Number(fields[1]);
        clientHeight = Number(fields[2]);
      } else if (fields.Length == 5)
        controls[fields[0]] = new VisualBox(Number(fields[1]), Number(fields[2]), Number(fields[3]), Number(fields[4]));
      else
        controls[fields[0]] = null;
    }

    return new(type, clientWidth, clientHeight, controls);

    static int Number(string text) => int.Parse(text, NumberStyles.Integer, CultureInfo.InvariantCulture);
  }

  /// <summary>
  /// The running conversion's bounds for the components the original designer code creates (the corpus
  /// test's list): a component the running form does not show is missing, a control it adds on its own is
  /// left out, the client size is the running form's.
  /// </summary>
  public static VisualBounds Running(VisualBounds components, VisualBounds running) {
    var controls = new Dictionary<string, VisualBox?>(StringComparer.Ordinal);
    foreach (var name in components.Controls.Keys)
      controls[name] = running.Controls.GetValueOrDefault(name);

    return new(components.Type, running.ClientWidth, running.ClientHeight, controls);
  }

  /// <summary>
  /// Compares every control the original shows with the converted control of the same name. A control
  /// only the original has (a part a WinForms control creates for itself) is not counted.
  /// </summary>
  public static BoundsComparison CompareBounds(VisualBounds original, VisualBounds converted) {
    var differences = new List<string>();
    if (original.ClientWidth != converted.ClientWidth || original.ClientHeight != converted.ClientHeight)
      differences.Add($"client area resized {Signed(converted.ClientWidth - original.ClientWidth)}, {Signed(converted.ClientHeight - original.ClientHeight)} px");

    int matched = 0, total = 0;
    foreach (var (name, box) in original.Controls.OrderBy(c => c.Key, StringComparer.Ordinal)) {
      if (box is not { } before || !converted.Controls.TryGetValue(name, out var counterpart))
        continue;

      ++total;
      // An empty original (an auto-sized label without text) can only resize.
      if (counterpart is not { } after || (after.Width <= 0 || after.Height <= 0) && before.Width > 0 && before.Height > 0) {
        differences.Add(name + " vanished");
        continue;
      }

      var parts = new List<string>(2);
      if (Math.Abs(after.X - before.X) > 1 || Math.Abs(after.Y - before.Y) > 1)
        parts.Add($"moved {Signed(after.X - before.X)}, {Signed(after.Y - before.Y)} px");
      if (Math.Abs(after.Width - before.Width) > 1 || Math.Abs(after.Height - before.Height) > 1)
        parts.Add($"resized {Signed(after.Width - before.Width)}, {Signed(after.Height - before.Height)} px");
      if (parts.Count == 0)
        ++matched;
      else
        differences.Add(name + " " + string.Join(", ", parts));
    }

    return new(matched, total, differences);

    static string Signed(int value) => value.ToString("+0;-0;+0", CultureInfo.InvariantCulture);
  }

  /// <summary>
  /// Holds <paramref name="actual"/> against the baseline rows (<c>sample | form | score | matched/total</c>).
  /// A form is worse when its score drops by more than <see cref="Tolerance"/>, fewer controls stay in place,
  /// or a form of a sample that ran is no longer compared. The returned baseline keeps the better of each
  /// measure, so it only ever tightens; samples that did not run keep their rows. The forms in
  /// <paramref name="live"/> (<see cref="VisualRow.Key"/>) change while they run and may drop by
  /// <see cref="LiveTolerance"/>.
  /// </summary>
  public static VisualRatchet Ratchet(IEnumerable<string> baseline, IReadOnlyCollection<VisualRow> actual, IReadOnlyCollection<string> samples, IReadOnlyCollection<string>? live = null) {
    var old = new Dictionary<string, VisualRow>(StringComparer.Ordinal);
    foreach (var line in baseline)
      if (Row(line) is { } row)
        old[row.Key] = row;

    var worse = new List<string>();
    var better = new List<string>();
    var result = new Dictionary<string, VisualRow>(old, StringComparer.Ordinal);
    foreach (var row in actual.OrderBy(r => r.Key, StringComparer.Ordinal)) {
      if (!old.TryGetValue(row.Key, out var before)) {
        better.Add($"{row.Key}: new, {row.Measures}");
        result[row.Key] = row with { Score = Math.Round(row.Score, 3) };
        continue;
      }

      var score = Math.Round(row.Score, 3);
      if (score < before.Score - (live?.Contains(row.Key) == true ? LiveTolerance : Tolerance))
        worse.Add(FormattableString.Invariant($"{row.Key}: score {row.Score:0.000} < {before.Score:0.000}"));
      if (row.Matched < before.Matched)
        worse.Add($"{row.Key}: {row.Matched}/{row.Total} controls in place < {before.Matched}/{before.Total}");

      var tightened = before with { Score = Math.Max(before.Score, score), Matched = Math.Max(before.Matched, row.Matched), Total = row.Matched > before.Matched ? row.Total : before.Total };
      if (tightened != before)
        better.Add($"{row.Key}: {before.Measures} -> {tightened.Measures}");
      result[row.Key] = tightened;
    }

    var compared = actual.Select(r => r.Key).ToHashSet(StringComparer.Ordinal);
    foreach (var row in old.Values.OrderBy(r => r.Key, StringComparer.Ordinal))
      if (samples.Contains(row.Sample) && !compared.Contains(row.Key))
        worse.Add($"{row.Key}: not compared any more");

    return new(worse, better, [.. result.Values.OrderBy(r => r.Key, StringComparer.Ordinal).Select(r => r.ToString())]);

    static VisualRow? Row(string line) {
      var fields = line.Split(" | ");
      if (fields.Length != 4 || fields[3].Split('/') is not [var matched, var total])
        return null;

      return new(fields[0], fields[1], double.Parse(fields[2], CultureInfo.InvariantCulture),
        int.Parse(matched, CultureInfo.InvariantCulture), int.Parse(total, CultureInfo.InvariantCulture));
    }
  }

  /// <summary>
  /// The report page: one row per form, worst first, with the original, the conversion and the diff side by
  /// side; then the forms not compared (<c>form: reason</c>).
  /// </summary>
  public static string Html(IEnumerable<VisualEntry> entries, IReadOnlyCollection<string> skipped) {
    var text = new StringBuilder("""
      <!DOCTYPE html>
      <html lang="en"><head><meta charset="utf-8"><title>WinForms import: original against conversion</title>
      <style>
      body{font:14px system-ui,sans-serif;margin:1.5em}table{border-collapse:collapse}td,th{border:1px solid #ccc;padding:.4em;vertical-align:top;text-align:left}
      img{max-width:320px;max-height:240px;image-rendering:pixelated;border:1px solid #999}ul{margin:0;padding-left:1.2em}.problem{color:#b00}
      </style></head><body>
      <h1>WinForms import: original against conversion</h1>
      <p>Score: mean SSIM of the client areas aligned top-left, times the share both cover (1 is identical). In the diff, red pixels changed and magenta area exists on one side only. Controls in place: within a pixel of the original.</p>
      <table><tr><th>Form</th><th>Score</th><th>Controls in place</th><th>Original</th><th>Converted</th><th>Diff</th><th>Differences</th></tr>

      """);
    foreach (var entry in Order(entries)) {
      var row = entry.Row;
      text.Append(FormattableString.Invariant($"<tr><td>{Encode(row.Sample)}<br><b>{Encode(row.Form)}</b></td><td>{row.Score:0.000}</td><td>{row.Matched}/{row.Total}</td>"));
      text.Append(Image(entry.Original)).Append(Image(entry.Converted)).Append(Image(entry.Diff)).Append("<td>");
      if (entry.Problem is not null)
        text.Append("<p class=\"problem\">").Append(Encode(entry.Problem)).Append("</p>");
      if (entry.Differences.Count > 0) {
        text.Append("<ul>");
        foreach (var difference in entry.Differences)
          text.Append("<li>").Append(Encode(difference)).Append("</li>");
        text.Append("</ul>");
      }

      text.Append("</td></tr>\n");
    }

    text.Append("</table>\n");
    if (skipped.Count > 0) {
      text.Append("<h2>Not compared</h2><ul>");
      foreach (var form in skipped)
        text.Append("<li>").Append(Encode(form)).Append("</li>");
      text.Append("</ul>\n");
    }

    return text.Append("</body></html>\n").ToString();

    static string Image(string? path) => path is null ? "<td>–</td>" : $"<td><a href=\"{Encode(path)}\"><img src=\"{Encode(path)}\" alt=\"\"></a></td>";
    static string Encode(string value) => WebUtility.HtmlEncode(value);
  }

  /// <summary>The report as a Markdown table, worst first, then the forms not compared, for the job summary.</summary>
  public static string Markdown(IEnumerable<VisualEntry> entries, IReadOnlyCollection<string> skipped) {
    var text = new StringBuilder("| Sample | Form | Score | Controls in place | Differences |\n|---|---|---:|---:|---|\n");
    foreach (var entry in Order(entries)) {
      var notes = entry.Differences.Take(8).ToList();
      if (entry.Differences.Count > notes.Count)
        notes.Add($"{entry.Differences.Count - 8} more");
      if (entry.Problem is not null)
        notes.Insert(0, entry.Problem);
      text.Append(FormattableString.Invariant($"| {entry.Row.Sample} | {entry.Row.Form} | {entry.Row.Score:0.000} | {entry.Row.Matched}/{entry.Row.Total} | {string.Join("; ", notes).Replace("|", "\\|", StringComparison.Ordinal)} |\n"));
    }

    if (skipped.Count > 0)
      text.Append("\nNot compared: ").AppendJoin("; ", skipped).Append('\n');
    return text.ToString();
  }

  private static IEnumerable<VisualEntry> Order(IEnumerable<VisualEntry> entries)
    => entries.OrderBy(e => e.Row.Score).ThenBy(e => e.Row.Key, StringComparer.Ordinal);

  private static double[] Luma(VisualPicture picture, int width, int height) {
    var luma = new double[width * height];
    for (var y = 0; y < height; ++y)
      for (var x = 0; x < width; ++x)
        luma[y * width + x] = Luma(picture.Argb[y * picture.Width + x]);

    return luma;
  }

  // ITU-R BT.601 weights.
  private static double Luma(int argb) => 0.299 * ((argb >> 16) & 0xFF) + 0.587 * ((argb >> 8) & 0xFF) + 0.114 * (argb & 0xFF);

  private static double Ssim(double[] a, double[] b, int stride, int left, int top, int width, int height) {
    double sumA = 0, sumB = 0;
    for (var y = top; y < top + height; ++y)
      for (var x = left; x < left + width; ++x) {
        sumA += a[y * stride + x];
        sumB += b[y * stride + x];
      }

    var n = (double)width * height;
    var meanA = sumA / n;
    var meanB = sumB / n;
    double varianceA = 0, varianceB = 0, covariance = 0;
    for (var y = top; y < top + height; ++y)
      for (var x = left; x < left + width; ++x) {
        var da = a[y * stride + x] - meanA;
        var db = b[y * stride + x] - meanB;
        varianceA += da * da;
        varianceB += db * db;
        covariance += da * db;
      }

    varianceA /= n;
    varianceB /= n;
    covariance /= n;
    return (2 * meanA * meanB + C1) * (2 * covariance + C2) / ((meanA * meanA + meanB * meanB + C1) * (varianceA + varianceB + C2));
  }
}
