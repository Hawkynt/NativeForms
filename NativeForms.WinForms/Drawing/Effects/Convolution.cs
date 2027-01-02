using System.Drawing;

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>
/// The Gaussian convolution behind GDI+'s <see cref="BlurEffect"/> and <see cref="SharpenEffect"/> (#768), on straight
/// ARGB pixels: each line is averaged down by a power of two for a radius of 20 and more, convolved with a kernel in
/// 8.8 fixed point, and interpolated back up. Implemented from a description of what GDI+ calculates and checked against pixels
/// captured from GDI+ 10.0.26100, which it matches.
/// </summary>
/// <remarks>
/// GDI+ blurs the columns only from a radius of 20 on. Below it, it stores the blurred columns of the first
/// <c>ceil(height / width)</c> rows only, so the picture is blurred along its rows. Windows 10 and 11 both do this,
/// and so does this class, as converted code is to look as it did.
/// </remarks>
internal readonly struct Convolution {
  private const int Channels = 4;

  /// <summary>How many times a line is halved.</summary>
  private readonly int _shift;

  /// <summary>The contribution of a channel value at each distance, in 1/256: 256 entries per distance.</summary>
  private readonly int[] _weights;

  /// <summary>The farthest distance <see cref="_weights"/> holds.</summary>
  private readonly int _reach;

  public Convolution(float radius) {
    _shift = radius >= 1f ? Math.Min(8, (int)Math.Max(0, Math.Log(((FloorSingle)radius * 0.1f).Value) / Math.Log(2))) : 0;
    var scaled = (FloorSingle)radius / (1 << _shift);
    var count = (int)MathF.Ceiling(scaled.Value) + 1;
    var bell = new FloorSingle[count];
    FloorSingle at = 0f;
    FloorSingle sum = 0f;
    for (var i = 0; i < count; ++i) {
      bell[i] = FloorSingle.Of(Math.Exp(-(at * at).Value));
      at += (FloorSingle)1.4f / scaled;
      sum += (i == 0 ? 1f : 2f) * bell[i];
    }

    // GDI+ handles the kernel in fours, which decides how far a line's ends are extended.
    var taps = (count + 3) / 4 * 4;
    _reach = taps - 1;
    _weights = new int[taps * 256];
    var unit = 1f / sum;
    for (var i = 0; i < count; ++i) {
      var weight = unit * bell[i];
      // The middle is added once for each side.
      if (i == 0)
        weight *= 0.5f;
      for (var value = 0; value < 256; ++value)
        _weights[(i * 256) + value] = (int)((value * weight * 262144f) + 512f).Value >> 10;
    }
  }

  /// <summary>
  /// Convolves <paramref name="area"/> of <paramref name="source"/> into <paramref name="target"/>, both
  /// <paramref name="width"/> pixels wide. Beyond the area's edges lies nothing (<paramref name="fade"/>) or the area
  /// mirrored.
  /// </summary>
  public void Run(ReadOnlySpan<int> source, Span<int> target, int width, Rectangle area, bool fade) {
    var length = Math.Max(area.Width, area.Height);
    var line = new byte[length * Channels];
    var padded = new byte[(length + (2 * _reach)) * Channels];
    var convolved = new byte[(length + 1) * Channels];
    for (var y = area.Top; y < area.Bottom; ++y) {
      var row = source.Slice((y * width) + area.Left, area.Width);
      Load(row, 1, area.Width, line);
      this.Line(line, area.Width, padded, convolved, fade);
      Store(line, area.Width, target.Slice((y * width) + area.Left, area.Width), 1);
    }

    var stored = _shift == 0 ? Math.Min(area.Height, (area.Height + width - 1) / width) : area.Height;
    for (var x = area.Left; x < area.Right; ++x) {
      var column = target[((area.Top * width) + x)..];
      Load(column, width, area.Height, line);
      this.Line(line, area.Height, padded, convolved, fade);
      Store(line, stored, column, width);
    }
  }

  private static void Load(ReadOnlySpan<int> pixels, int stride, int count, Span<byte> line) {
    for (var i = 0; i < count; ++i) {
      var pixel = pixels[i * stride];
      var at = i * Channels;
      line[at] = (byte)pixel;
      line[at + 1] = (byte)(pixel >> 8);
      line[at + 2] = (byte)(pixel >> 16);
      line[at + 3] = (byte)(pixel >> 24);
    }
  }

  private static void Store(ReadOnlySpan<byte> line, int count, Span<int> pixels, int stride) {
    for (var i = 0; i < count; ++i) {
      var at = i * Channels;
      pixels[i * stride] = line[at] | (line[at + 1] << 8) | (line[at + 2] << 16) | (line[at + 3] << 24);
    }
  }

  /// <summary>Convolves <paramref name="count"/> pixels of <paramref name="line"/> in place.</summary>
  private void Line(Span<byte> line, int count, Span<byte> padded, Span<byte> convolved, bool fade) {
    var small = this.Average(line, count, padded[(_reach * Channels)..]);
    this.Extend(padded, small, fade);
    var weights = _weights;
    for (var i = 0; i < small * Channels; ++i) {
      var middle = i + (_reach * Channels);
      var sum = 128;
      for (var distance = 0; distance <= _reach; ++distance)
        sum += weights[(distance * 256) + padded[middle - (distance * Channels)]] + weights[(distance * 256) + padded[middle + (distance * Channels)]];
      convolved[i] = (byte)(sum >> 8);
    }

    // GDI+ takes the slope at a line's start from its second pixel; behind a single one lies the first of the padding.
    if (small == 1)
      padded[..Channels].CopyTo(convolved[Channels..]);

    if (_shift == 0)
      convolved[..(count * Channels)].CopyTo(line);
    else
      for (var channel = 0; channel < Channels; ++channel)
        this.Interpolate(convolved[channel..], small, line[channel..], count);
  }

  /// <summary>Each 2^shift pixels of a line as their average; the pixels made.</summary>
  private int Average(ReadOnlySpan<byte> line, int count, Span<byte> small) {
    if (_shift == 0) {
      line[..(count * Channels)].CopyTo(small);
      return count;
    }

    var block = 1 << _shift;
    var made = (count + block - 1) >> _shift;
    for (var i = 0; i < made; ++i) {
      var from = i << _shift;
      var to = Math.Min(count, from + block);
      for (var channel = 0; channel < Channels; ++channel) {
        var sum = 0;
        for (var at = from; at < to; ++at)
          sum += line[(at * Channels) + channel];
        small[(i * Channels) + channel] = (byte)(sum / (to - from));
      }
    }

    return made;
  }

  /// <summary>Fills <see cref="_reach"/> pixels before and behind the line: nothing, the line mirrored about its end pixel, or, for a line too short to mirror, its end pixel.</summary>
  private void Extend(Span<byte> padded, int count, bool fade) {
    var before = padded[..(_reach * Channels)];
    var behind = padded.Slice((_reach + count) * Channels, _reach * Channels);
    if (fade) {
      before.Clear();
      behind.Clear();
      return;
    }

    var last = _reach + count - 1;
    for (var i = 1; i <= _reach; ++i) {
      var offset = _reach < count ? i : 0;
      padded.Slice((_reach + offset) * Channels, Channels).CopyTo(padded[((_reach - i) * Channels)..]);
      padded.Slice((last - offset) * Channels, Channels).CopyTo(padded[((last + i) * Channels)..]);
    }
  }

  /// <summary>One channel of a small line back at full length: straight lines between the block centres, continued at both ends, in 9.7 fixed point.</summary>
  private void Interpolate(ReadOnlySpan<byte> small, int count, Span<byte> line, int length) {
    var block = 1 << _shift;
    var bits = 7 - _shift;
    var half = block / 2;
    var slope = (short)((small[Channels] - small[0]) << bits);

    var step = (short)-slope;
    var value = Continue((short)((small[0] * 128) + (step / 2)), (short)(step / 2));
    for (var i = Math.Min(half, length) - 1; i >= 0; --i) {
      line[i * Channels] = (byte)(value >> 7);
      value = Continue((short)(value + step), step);
    }

    var at = Math.Min(half, length - 1);
    // GDI+ leaves the last pixel of a line that ends there as it was, unless a second block reaches it.
    var ends = at == length - 1;
    for (var i = 0; i < count - 1; ++i) {
      slope = (short)((small[(i + 1) * Channels] - small[i * Channels]) << bits);
      value = (short)((slope / 2) + (small[i * Channels] * 128));
      for (var end = Math.Min(at + block, length); at < end; ++at) {
        line[at * Channels] = (byte)(value >> 7);
        value += slope;
      }
    }

    if (ends)
      return;

    slope = count > 1 ? slope : step;
    value = Continue((short)((small[(count - 1) * Channels] * 128) + (slope / 2)), (short)(slope / 2));
    for (; at < length; ++at) {
      line[at * Channels] = (byte)(value >> 7);
      value = Continue((short)(value + slope), slope);
    }
  }

  /// <summary>A continued value that left the range of a byte, held at the end it left by.</summary>
  private static short Continue(short value, short step) => value >= 0 ? value : step < 0 ? (short)0 : (short)0x7F80;
}
