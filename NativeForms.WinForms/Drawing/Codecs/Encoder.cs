using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Text;

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>A setting of an image encoder, named by GDI+'s GUID, as <c>System.Drawing.Imaging.Encoder</c> (#768).</summary>
/// <remarks>The members and values follow <c>System.Drawing.Common</c> of dotnet/winforms, MIT licence, © .NET Foundation and Contributors.</remarks>
public sealed class Encoder(Guid guid) {
  /// <summary>How a TIFF is compressed: an <see cref="EncoderValue"/> of the compressions.</summary>
  public static readonly Encoder Compression = new(new("e09d739d-ccd4-44ee-8eba-3fbf8be4fc58"));

  /// <summary>A TIFF's bits per pixel: 1, 4, 8, 24 or 32.</summary>
  public static readonly Encoder ColorDepth = new(new("66087055-ad66-4c7c-9a18-38a2310b8337"));

  /// <summary>Interlaced or not; GDI+'s encoders take none.</summary>
  public static readonly Encoder ScanMethod = new(new("3a4e2661-3109-4e56-8536-42c156e7dcfa"));

  /// <summary>The version of the format; GDI+'s encoders take none.</summary>
  public static readonly Encoder Version = new(new("24d18c76-814a-41a4-bf53-1c219cccf797"));

  /// <summary>Progressive or not; GDI+'s encoders take none.</summary>
  public static readonly Encoder RenderMethod = new(new("6d42c53a-229a-4825-8bb7-5c99e2b9a8b8"));

  /// <summary>A JPEG's quality, 0 to 100.</summary>
  public static readonly Encoder Quality = new(new("1d5be4b5-fa4a-452d-9cdd-5db35105e7eb"));

  /// <summary>How a JPEG is turned or mirrored as it is written.</summary>
  public static readonly Encoder Transformation = new(new("8d0eb2d1-a58e-4ea8-aa14-108074b7b6f9"));

  /// <summary>A JPEG's own table of 64 luminance steps.</summary>
  public static readonly Encoder LuminanceTable = new(new("edb33bce-0266-4a77-b904-27216099e717"));

  /// <summary>A JPEG's own table of 64 chrominance steps.</summary>
  public static readonly Encoder ChrominanceTable = new(new("f2e455dc-09b3-4316-8260-676ada32481c"));

  /// <summary>Whether more frames follow: an <see cref="EncoderValue"/> such as <see cref="EncoderValue.MultiFrame"/>.</summary>
  public static readonly Encoder SaveFlag = new(new("292266fc-ac40-47bf-8cfc-a85b89a655de"));

  /// <summary>The colour space; GDI+'s encoders take none.</summary>
  public static readonly Encoder ColorSpace = new(new("ae7a62a0-ee2c-49d8-9d07-1ba8a927596e"));

  /// <summary>Property items by pointer; NativeForms writes those of the image.</summary>
  public static readonly Encoder ImageItems = new(new("63875e13-1f1d-45ab-9195-a29b6066a650"));

  /// <summary>Whether a TIFF is saved as CMYK, which NativeForms does not do.</summary>
  public static readonly Encoder SaveAsCmyk = new(new("a219bbc9-0a9d-4005-a3ee-3a421b8bb06c"));

  /// <summary>The GUID GDI+ names the setting by.</summary>
  public Guid Guid => guid;
}

/// <summary>GDI+'s <c>EncoderParameterValueType</c> (#768): what the values of an <see cref="EncoderParameter"/> are.</summary>
public enum EncoderParameterValueType {
  /// <summary>Unsigned bytes.</summary>
  ValueTypeByte = 1,

  /// <summary>The characters of a string.</summary>
  ValueTypeAscii = 2,

  /// <summary>16-bit integers.</summary>
  ValueTypeShort = 3,

  /// <summary>32-bit integers.</summary>
  ValueTypeLong = 4,

  /// <summary>A numerator and a denominator each.</summary>
  ValueTypeRational = 5,

  /// <summary>A lowest and a highest 32-bit integer each.</summary>
  ValueTypeLongRange = 6,

  /// <summary>Bytes without a meaning of their own.</summary>
  ValueTypeUndefined = 7,

  /// <summary>A lowest and a highest rational each.</summary>
  ValueTypeRationalRange = 8,

  /// <summary>Pointers.</summary>
  ValueTypePointer = 9,
}

/// <summary>GDI+'s <c>EncoderValue</c> (#768): the values of the encoder settings that take one of a list.</summary>
public enum EncoderValue {
  /// <summary>Not used by GDI+.</summary>
  ColorTypeCMYK,

  /// <summary>Not used by GDI+.</summary>
  ColorTypeYCCK,

  /// <summary>LZW, a TIFF's default.</summary>
  CompressionLZW,

  /// <summary>Fax group 3, which makes the image black and white.</summary>
  CompressionCCITT3,

  /// <summary>Fax group 4, which makes the image black and white.</summary>
  CompressionCCITT4,

  /// <summary>Run lengths (PackBits).</summary>
  CompressionRle,

  /// <summary>No compression.</summary>
  CompressionNone,

  /// <summary>Not used by GDI+.</summary>
  ScanMethodInterlaced,

  /// <summary>Not used by GDI+.</summary>
  ScanMethodNonInterlaced,

  /// <summary>Not used by GDI+.</summary>
  VersionGif87,

  /// <summary>Not used by GDI+.</summary>
  VersionGif89,

  /// <summary>Not used by GDI+.</summary>
  RenderProgressive,

  /// <summary>Not used by GDI+.</summary>
  RenderNonProgressive,

  /// <summary>A quarter turn clockwise.</summary>
  TransformRotate90,

  /// <summary>A half turn.</summary>
  TransformRotate180,

  /// <summary>Three quarter turns clockwise.</summary>
  TransformRotate270,

  /// <summary>Mirrored left to right.</summary>
  TransformFlipHorizontal,

  /// <summary>Mirrored top to bottom.</summary>
  TransformFlipVertical,

  /// <summary>The first of several frames: more follow through <c>SaveAdd</c>.</summary>
  MultiFrame,

  /// <summary>The last frame.</summary>
  LastFrame,

  /// <summary>No more frames follow; the file is complete.</summary>
  Flush,

  /// <summary>The next frame is one in time.</summary>
  FrameDimensionTime,

  /// <summary>The next frame is another resolution.</summary>
  FrameDimensionResolution,

  /// <summary>The next frame is a page.</summary>
  FrameDimensionPage,
}

/// <summary>One setting for an image encoder with its values, as <c>System.Drawing.Imaging.EncoderParameter</c> (#768).</summary>
/// <remarks>The members and the layout of the values follow <c>System.Drawing.Common</c> of dotnet/winforms, MIT licence, © .NET Foundation and Contributors.</remarks>
public sealed class EncoderParameter : IDisposable {
  /// <summary>The values as they lie in memory, little-endian.</summary>
  private readonly byte[] _values;

  private Guid _encoder;

  private EncoderParameter(Encoder encoder, EncoderParameterValueType type, int count, byte[] values) {
    ArgumentNullException.ThrowIfNull(encoder);
    (_encoder, this.Type, this.NumberOfValues, _values) = (encoder.Guid, type, count, values);
  }

  private EncoderParameter(Encoder encoder, EncoderParameterValueType type, int count, params ReadOnlySpan<int> values) : this(encoder, type, count, Bytes(values)) { }

  /// <summary>One byte.</summary>
  public EncoderParameter(Encoder encoder, byte value) : this(encoder, value, false) { }

  /// <summary>One byte, or one <paramref name="undefined"/> one.</summary>
  public EncoderParameter(Encoder encoder, byte value, bool undefined) : this(encoder, [value], undefined) { }

  /// <summary>One 16-bit integer.</summary>
  public EncoderParameter(Encoder encoder, short value) : this(encoder, [value]) { }

  /// <summary>One integer, of which GDI+ keeps 32 bits.</summary>
  public EncoderParameter(Encoder encoder, long value) : this(encoder, EncoderParameterValueType.ValueTypeLong, 1, (int)value) { }

  /// <summary>One rational number.</summary>
  public EncoderParameter(Encoder encoder, int numerator, int denominator) : this(encoder, EncoderParameterValueType.ValueTypeRational, 1, numerator, denominator) { }

  /// <summary>One range of integers.</summary>
  public EncoderParameter(Encoder encoder, long rangebegin, long rangeend) : this(encoder, EncoderParameterValueType.ValueTypeLongRange, 1, (int)rangebegin, (int)rangeend) { }

  /// <summary>One range of rational numbers.</summary>
  public EncoderParameter(Encoder encoder, int numerator1, int demoninator1, int numerator2, int demoninator2)
    : this(encoder, EncoderParameterValueType.ValueTypeRationalRange, 1, numerator1, demoninator1, numerator2, demoninator2) { }

  /// <summary>The characters of a string.</summary>
  public EncoderParameter(Encoder encoder, string value) : this(encoder, EncoderParameterValueType.ValueTypeAscii, value.Length, Encoding.Latin1.GetBytes(value)) { }

  /// <summary>Bytes.</summary>
  public EncoderParameter(Encoder encoder, byte[] value) : this(encoder, value, false) { }

  /// <summary>Bytes, or <paramref name="undefined"/> ones.</summary>
  public EncoderParameter(Encoder encoder, byte[] value, bool undefined)
    : this(encoder, undefined ? EncoderParameterValueType.ValueTypeUndefined : EncoderParameterValueType.ValueTypeByte, value.Length, (byte[])value.Clone()) { }

  /// <summary>16-bit integers.</summary>
  public EncoderParameter(Encoder encoder, short[] value) : this(encoder, EncoderParameterValueType.ValueTypeShort, value.Length, Bytes(value)) { }

  /// <summary>Integers, of each of which GDI+ keeps 32 bits.</summary>
  public EncoderParameter(Encoder encoder, long[] value) : this(encoder, EncoderParameterValueType.ValueTypeLong, value.Length, Interleaved([.. value.Select(static v => (int)v)])) { }

  /// <summary>Rational numbers.</summary>
  /// <exception cref="ArgumentException">The arrays differ in length.</exception>
  public EncoderParameter(Encoder encoder, int[] numerator, int[] denominator) : this(encoder, EncoderParameterValueType.ValueTypeRational, numerator.Length, Interleaved(numerator, denominator)) { }

  /// <summary>Ranges of integers.</summary>
  /// <exception cref="ArgumentException">The arrays differ in length.</exception>
  public EncoderParameter(Encoder encoder, long[] rangebegin, long[] rangeend)
    : this(encoder, EncoderParameterValueType.ValueTypeLongRange, rangebegin.Length, Interleaved([.. rangebegin.Select(static v => (int)v)], [.. rangeend.Select(static v => (int)v)])) { }

  /// <summary>Ranges of rational numbers.</summary>
  /// <exception cref="ArgumentException">The arrays differ in length.</exception>
  public EncoderParameter(Encoder encoder, int[] numerator1, int[] denominator1, int[] numerator2, int[] denominator2)
    : this(encoder, EncoderParameterValueType.ValueTypeRationalRange, numerator1.Length, Interleaved(numerator1, denominator1, numerator2, denominator2)) { }

  /// <summary>Values copied from memory, whose address fits 32 bits.</summary>
  [Obsolete("This constructor has been deprecated. Use EncoderParameter(Encoder encoder, int numberValues, EncoderParameterValueType type, IntPtr value) instead.")]
  public EncoderParameter(Encoder encoder, int NumberOfValues, int Type, int Value) : this(encoder, NumberOfValues, (EncoderParameterValueType)Type, Value) { }

  /// <summary>Values copied from memory.</summary>
  /// <exception cref="InvalidOperationException"><paramref name="type"/> is not defined.</exception>
  public EncoderParameter(Encoder encoder, int numberValues, EncoderParameterValueType type, nint value) : this(encoder, type, numberValues, Copied(numberValues, type, value)) { }

  /// <summary>The setting.</summary>
  public Encoder Encoder {
    get => new(_encoder);
    set => _encoder = value.Guid;
  }

  /// <summary>What the values are.</summary>
  public EncoderParameterValueType Type { get; }

  /// <summary>What the values are, as <see cref="Type"/>.</summary>
  public EncoderParameterValueType ValueType => this.Type;

  /// <summary>How many values there are: characters, ranges and rational numbers count once each.</summary>
  public int NumberOfValues { get; }

  /// <summary>The values' bytes.</summary>
  internal ReadOnlySpan<byte> Values => _values;

  /// <summary>The first value where the values are 32-bit integers, as GDI+'s encoders read their settings.</summary>
  internal int? First => this.Type == EncoderParameterValueType.ValueTypeLong && _values.Length >= 4 ? BinaryPrimitives.ReadInt32LittleEndian(_values) : null;

  /// <summary>Nothing to release: the values are managed memory.</summary>
  public void Dispose() { }

  private static byte[] Bytes<T>(ReadOnlySpan<T> values) where T : unmanaged => MemoryMarshal.AsBytes(values).ToArray();
  private static byte[] Bytes(short[] values) => Bytes<short>(values);

  private static byte[] Interleaved(params ReadOnlySpan<int[]> parts) {
    var result = new int[parts[0].Length * parts.Length];
    for (var part = 0; part < parts.Length; ++part) {
      if (parts[part].Length != parts[0].Length)
        throw new ArgumentException("Parameter is not valid.");
      for (var i = 0; i < parts[0].Length; ++i)
        result[(i * parts.Length) + part] = parts[part][i];
    }

    return Bytes<int>(result);
  }

  private static byte[] Copied(int count, EncoderParameterValueType type, nint value) {
    var size = type switch {
      EncoderParameterValueType.ValueTypeByte or EncoderParameterValueType.ValueTypeAscii or EncoderParameterValueType.ValueTypeUndefined => 1,
      EncoderParameterValueType.ValueTypeShort => 2,
      EncoderParameterValueType.ValueTypeLong => 4,
      EncoderParameterValueType.ValueTypeRational or EncoderParameterValueType.ValueTypeLongRange => 8,
      EncoderParameterValueType.ValueTypeRationalRange => 16,
      EncoderParameterValueType.ValueTypePointer => IntPtr.Size,
      _ => throw new InvalidOperationException("Bitmap region is already locked."),
    };
    var bytes = new byte[checked(size * count)];
    if (bytes.Length > 0)
      Marshal.Copy(value, bytes, 0, bytes.Length);
    return bytes;
  }
}

/// <summary>The settings a <c>Save</c> gives the encoder, as <c>System.Drawing.Imaging.EncoderParameters</c> (#768).</summary>
public sealed class EncoderParameters(int count) : IDisposable {
  /// <summary>Room for one setting.</summary>
  public EncoderParameters() : this(1) { }

  /// <summary>The settings.</summary>
  public EncoderParameter[] Param { get; set; } = new EncoderParameter[count];

  /// <summary>The setting of the encoder, or <see langword="null"/>; the last one counts, as in GDI+.</summary>
  internal EncoderParameter? Find(Encoder encoder) {
    EncoderParameter? found = null;
    foreach (var parameter in this.Param ?? [])
      if (parameter is not null && parameter.Encoder.Guid == encoder.Guid)
        found = parameter;
    return found;
  }

  /// <summary>Disposes the settings.</summary>
  public void Dispose() {
    foreach (var parameter in this.Param ?? [])
      parameter?.Dispose();
    this.Param = null!;
  }
}
