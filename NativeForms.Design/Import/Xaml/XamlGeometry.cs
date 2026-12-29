using System.Globalization;

namespace Hawkynt.NativeForms.Design;

/// <summary>A part of a figure, from where the part before it ends.</summary>
internal abstract record XamlSegment(XamlPoint End);

internal sealed record XamlLine(XamlPoint End) : XamlSegment(End);

internal sealed record XamlCubic(XamlPoint Control1, XamlPoint Control2, XamlPoint End) : XamlSegment(End);

internal sealed record XamlQuadratic(XamlPoint Control, XamlPoint End) : XamlSegment(End);

internal sealed record XamlArc(double RadiusX, double RadiusY, double Rotation, bool Large, bool Clockwise, XamlPoint End) : XamlSegment(End);

/// <summary>A connected line.</summary>
internal sealed record XamlFigure(XamlPoint Start) {
  internal List<XamlSegment> Segments { get; } = [];
  internal bool Closed { get; set; }
}

/// <summary>
/// The path mini-language of <c>Path.Data</c>, in absolute coordinates. A port of WPF's <c>AbbreviatedGeometryParser</c>
/// (THIRD-PARTY-NOTICE.dotnet-wpf.txt), so it takes and refuses what WPF does.
/// </summary>
internal sealed record XamlGeometry(bool NonZero, IReadOnlyList<XamlFigure> Figures) {
  /// <summary>Reads a path; <see langword="null"/> when it is not one. An empty text is a path without a figure.</summary>
  internal static XamlGeometry? Parse(string text) {
    var at = 0;
    while (at < text.Length && char.IsWhiteSpace(text[at]))
      ++at;

    // F0 fills even-odd, as without it, and F1 non-zero.
    var nonZero = false;
    if (at < text.Length && text[at] == 'F') {
      do
        ++at;
      while (at < text.Length && char.IsWhiteSpace(text[at]));
      if (at == text.Length || text[at] is not ('0' or '1'))
        return null;
      nonZero = text[at++] == '1';
    }

    var parser = new Parser(text, at);
    return parser.Read() ? new(nonZero, parser.Figures) : null;
  }

  private sealed class Parser(string text, int at) {
    private int _at = at;
    private bool _failed;
    private XamlFigure? _figure;
    private XamlPoint _start;
    private XamlPoint _last;
    private XamlPoint _control;

    internal List<XamlFigure> Figures { get; } = [];

    internal bool Read() {
      var previous = ' ';
      for (var isFirst = true; !_failed; isFirst = false) {
        this.SkipSpace(false);
        if (_at == text.Length || _failed)
          break;

        var command = text[_at++];
        if (isFirst && command is not ('M' or 'm'))
          return false;

        switch (char.ToUpperInvariant(command)) {
          case 'M':
            _last = _start = this.Point(command, false);
            this.Figures.Add(_figure = new(_start));
            previous = 'M';
            while (this.HasNumber(true)) {
              this.Add(new XamlLine(this.Point(command, false)));
              previous = 'L';
            }

            break;
          case 'L' or 'H' or 'V':
            do
              this.Add(new XamlLine(command switch {
                'h' => _last with { X = _last.X + this.Number(false) },
                'H' => _last with { X = this.Number(false) },
                'v' => _last with { Y = _last.Y + this.Number(false) },
                'V' => _last with { Y = this.Number(false) },
                _ => this.Point(command, false),
              }));
            while (this.HasNumber(true));
            previous = 'L';
            break;
          case 'C' or 'S':
            do {
              XamlPoint first;
              if (command is 's' or 'S') {
                first = previous == 'C' ? this.Reflected : _last;
                _control = this.Point(command, false);
              } else {
                first = this.Point(command, false);
                _control = this.Point(command, true);
              }

              this.Add(new XamlCubic(first, _control, this.Point(command, true)));
              previous = 'C';
            } while (this.HasNumber(true));

            break;
          case 'Q' or 'T':
            do {
              XamlPoint end;
              if (command is 't' or 'T') {
                _control = previous == 'Q' ? this.Reflected : _last;
                end = this.Point(command, false);
              } else {
                _control = this.Point(command, false);
                end = this.Point(command, true);
              }

              this.Add(new XamlQuadratic(_control, end));
              previous = 'Q';
            } while (this.HasNumber(true));

            break;
          case 'A':
            do
              this.Add(new XamlArc(this.Number(false), this.Number(true), this.Number(true), this.Flag(), this.Flag(), this.Point(command, true)));
            while (this.HasNumber(true));
            previous = 'A';
            break;
          case 'Z':
            this.Figure.Closed = true;
            _figure = null;
            _last = _start;
            previous = 'Z';
            break;
          default:
            return false;
        }
      }

      return !_failed;
    }

    /// <summary>The current figure; after a closed one, a new one from its start.</summary>
    private XamlFigure Figure {
      get {
        if (_figure is null)
          this.Figures.Add(_figure = new(_start));
        return _figure;
      }
    }

    private XamlPoint Reflected => new(2 * _last.X - _control.X, 2 * _last.Y - _control.Y);

    private void Add(XamlSegment segment) {
      this.Figure.Segments.Add(segment);
      _last = segment.End;
    }

    /// <summary>Skips whitespace and at most one comma, and says whether there was one.</summary>
    private bool SkipSpace(bool takesComma) {
      var comma = false;
      for (; _at < text.Length; ++_at)
        if (text[_at] == ',') {
          if (!takesComma) {
            _failed = true;
            return comma;
          }

          (comma, takesComma) = (true, false);
        } else if (!char.IsWhiteSpace(text[_at]))
          break;
      return comma;
    }

    private bool HasNumber(bool takesComma) {
      if (_failed)
        return false;

      var comma = this.SkipSpace(takesComma);
      if (!_failed && _at < text.Length && text[_at] is '.' or '-' or '+' or >= '0' and <= '9' or 'I' or 'N')
        return true;

      _failed |= comma;
      return false;
    }

    private double Number(bool takesComma) {
      if (!this.HasNumber(takesComma)) {
        _failed = true;
        return 0;
      }

      var start = _at;
      if (text[_at] is '-' or '+')
        ++_at;
      if (_at < text.Length && text[_at] is 'I' or 'N')
        _at = Math.Min(_at + (text[_at] == 'I' ? "Infinity" : "NaN").Length, text.Length);
      else {
        this.SkipDigits();
        if (_at < text.Length && text[_at] == '.') {
          ++_at;
          this.SkipDigits();
        }

        if (_at < text.Length && text[_at] is 'E' or 'e') {
          ++_at;
          if (_at < text.Length && text[_at] is '-' or '+')
            ++_at;
          this.SkipDigits();
        }
      }

      if (double.TryParse(text.AsSpan(start, _at - start), NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
        return value;

      _failed = true;
      return 0;
    }

    private void SkipDigits() {
      while (_at < text.Length && char.IsAsciiDigit(text[_at]))
        ++_at;
    }

    private bool Flag() {
      if (!_failed)
        this.SkipSpace(true);
      if (_failed || _at == text.Length || text[_at] is not ('0' or '1')) {
        _failed = true;
        return false;
      }

      return text[_at++] == '1';
    }

    /// <summary>A point; of a lower-case command it is relative to the last one.</summary>
    private XamlPoint Point(char command, bool takesComma) {
      var x = this.Number(takesComma);
      var y = this.Number(true);
      return char.IsAsciiLetterLower(command) ? new(_last.X + x, _last.Y + y) : new(x, y);
    }
  }
}
