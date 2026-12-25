namespace Hawkynt.NativeForms.Design.VisualBasic;

/// <summary>
/// Which Visual Basic line each line of a converted C# file came from (#620), so a report entry names both: the
/// <c>.vb</c> line it is about and the <c>.cs</c> line to jump to. The converter tags the lines it writes; later
/// rewrites of the file carry the tags over by a line diff.
/// </summary>
/// <param name="VbFile">The <c>.vb</c> file, as the report names it.</param>
/// <param name="CsFile">The <c>.cs</c> file, as the report names it.</param>
/// <param name="Text">The C# text the tags are for.</param>
/// <param name="Sources">For each line of <paramref name="Text"/>, the Visual Basic line it came from; 0 for none.</param>
internal sealed record VbLineMap(string VbFile, string CsFile, string Text, IReadOnlyList<int> Sources) {
  /// <summary>The 1-based C# line of a Visual Basic line: the first one written for it, else the first after it; 0 for none.</summary>
  internal int CSharpLineOf(int vbLine) {
    if (vbLine <= 0)
      return 0;
    var after = 0;
    for (var i = 0; i < this.Sources.Count; ++i) {
      if (this.Sources[i] == vbLine)
        return i + 1;
      if (after == 0 && this.Sources[i] > vbLine)
        after = i + 1;
    }
    return after;
  }

  /// <summary>The Visual Basic line a 1-based C# line came from, or the nearest tagged line before it; 0 for none.</summary>
  internal int VbLineOf(int csLine) {
    for (var i = Math.Min(csLine, this.Sources.Count) - 1; i >= 0; --i)
      if (this.Sources[i] > 0)
        return this.Sources[i];
    return 0;
  }

  /// <summary>The map for the file rewritten to <paramref name="text"/>; <paramref name="lines"/> receives, for each old line, its new one.</summary>
  internal VbLineMap Through(string text, out int[] lines) {
    var (toOld, toNew) = LineMatch.Map(Lines(this.Text), Lines(text));
    lines = toNew;
    var sources = new int[toOld.Length];
    for (var i = 0; i < sources.Length; ++i)
      sources[i] = toOld[i] < this.Sources.Count ? this.Sources[toOld[i]] : 0;
    return this with { Text = text, Sources = sources };
  }

  /// <summary><c>Form1.cs:42</c>, a place the report window opens.</summary>
  internal static string Place(string file, int line) => file + ":" + line.ToString(System.Globalization.CultureInfo.InvariantCulture);

  private static string[] Lines(string text) {
    // A rewrite may change the line breaks and the indentation (a statement kept under #if moves to column one);
    // the lines stay the same.
    var lines = text.Split('\n').Select(l => l.Trim()).ToArray();
    // The text ends with a line break: there is no line after it.
    return text.EndsWith('\n') ? lines[..^1] : lines;
  }
}
