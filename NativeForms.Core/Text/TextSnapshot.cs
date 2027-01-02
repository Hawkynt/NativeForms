namespace Hawkynt.NativeForms.Text;

/// <summary>
/// An immutable copy of a <see cref="CodeTextBox"/>'s text at one <see cref="Version"/>, handed to
/// asynchronous providers so they can read it off the UI thread while the user keeps typing. The lines
/// are shared strings, so taking one copies references, not characters, and the editor hands the same
/// snapshot to every request made at one version.
/// </summary>
public sealed class TextSnapshot {
  private readonly string[] _lines;
  private int[]? _lineStarts;

  internal TextSnapshot(int version, string[] lines) {
    this.Version = version;
    _lines = lines;
  }

  /// <summary>The editor's text version this snapshot was taken at; every edit increments it.</summary>
  public int Version { get; }

  /// <summary>The number of lines (at least one).</summary>
  public int LineCount => _lines.Length;

  /// <summary>The lines, without their line breaks.</summary>
  public IReadOnlyList<string> Lines => _lines;

  /// <summary>The text length, a line break counting as one character.</summary>
  public int Length {
    get {
      var starts = this.LineStarts;
      return starts[^1] + _lines[^1].Length;
    }
  }

  /// <summary>The text of one line, without its line break.</summary>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="line"/> is not a line of the snapshot.</exception>
  public string GetLine(int line) {
    ArgumentOutOfRangeException.ThrowIfNegative(line);
    ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(line, _lines.Length);
    return _lines[line];
  }

  /// <summary>The whole text, lines joined with '\n'.</summary>
  public string GetText() => string.Join('\n', _lines);

  /// <summary>The text of a range, clamped to the snapshot.</summary>
  public string GetText(int offset, int length) {
    var total = this.Length;
    offset = Math.Clamp(offset, 0, total);
    length = Math.Clamp(length, 0, total - offset);
    if (length == 0)
      return string.Empty;

    var (line, col) = this.GetPosition(offset);
    var builder = new System.Text.StringBuilder(length);
    while (builder.Length < length) {
      var text = _lines[line];
      var take = Math.Min(text.Length - col, length - builder.Length);
      builder.Append(text, col, take);
      if (builder.Length < length) {
        builder.Append('\n');
        ++line;
        col = 0;
      }
    }

    return builder.ToString();
  }

  /// <summary>The offset of a line/column position, both clamped to the snapshot.</summary>
  public int GetOffset(int line, int column) {
    line = Math.Clamp(line, 0, _lines.Length - 1);
    return this.LineStarts[line] + Math.Clamp(column, 0, _lines[line].Length);
  }

  /// <summary>The line/column position of an offset, clamped to the snapshot.</summary>
  public (int Line, int Column) GetPosition(int offset) {
    var starts = this.LineStarts;
    offset = Math.Clamp(offset, 0, this.Length);
    var line = Array.BinarySearch(starts, offset);
    if (line < 0)
      line = ~line - 1;

    return (line, offset - starts[line]);
  }

  /// <summary>The offset each line starts at, computed on first use.</summary>
  private int[] LineStarts {
    get {
      if (_lineStarts is { } starts)
        return starts;

      starts = new int[_lines.Length];
      for (int i = 1, offset = 0; i < _lines.Length; ++i)
        starts[i] = offset += _lines[i - 1].Length + 1;

      return _lineStarts = starts;
    }
  }
}
