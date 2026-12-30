using System.Buffers.Binary;
using System.Drawing;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>GDI+'s <c>System.Drawing.Drawing2D.RegionData</c>: a <see cref="Region"/> as bytes, in GDI+'s own format.</summary>
public sealed class RegionData {
  internal RegionData(byte[] data) => this.Data = data;

  /// <summary>The bytes.</summary>
  public byte[]? Data { get; set; }
}

public sealed partial class Region {
  /// <summary>How the region was put together, which is what its data holds.</summary>
  private RegionNode _shape = RegionNode.Infinite;

  /// <summary>The region <paramref name="rgnData"/> describes.</summary>
  /// <exception cref="ExternalException">The data is no region's.</exception>
  public Region(RegionData rgnData) {
    ArgumentNullException.ThrowIfNull(rgnData);
    ArgumentNullException.ThrowIfNull(rgnData.Data);
    var built = RegionNode.Read(rgnData.Data)?.Build() ?? throw new ExternalException("A generic error occurred in GDI+.");
    (_parts, _infinite, _shape) = (built._parts, built._infinite, built._shape);
  }

  /// <summary>The region as bytes, those GDI+ writes for it; <see cref="Region(RegionData)"/> reads them, and GDI+'s.</summary>
  public RegionData? GetRegionData() => new(_shape.Write());

  /// <summary>Whether both regions cover the same area.</summary>
  public bool Equals(Region region, Graphics g) {
    ArgumentNullException.ThrowIfNull(region);
    ArgumentNullException.ThrowIfNull(g);
    return _infinite == region._infinite && Subtract(_parts, region._parts).Count == 0 && Subtract(region._parts, _parts).Count == 0;
  }
}

/// <summary>
/// One step of a region's making: a rectangle, a path, nothing, everything, or two regions combined. It never changes, so
/// regions share it.
/// </summary>
/// <remarks>
/// Its bytes are GDI+'s, as captured from GDI+ 10.0.26100: the size of what follows the first eight bytes, a CRC-32 over it
/// (from zero, not inverted), then the version, the number of steps under the first, and the steps, each before its two
/// parts. [MS-EMFPLUS] 2.2.1.8 EmfPlusRegion describes the steps.
/// </remarks>
internal sealed class RegionNode {
  private const uint _Version = 0xDBC01002, _Rectangle = 0x10000000, _Path = 0x10000001, _Empty = 0x10000002, _Infinite = 0x10000003;
  private const int _ShortPoints = 0x4000, _Winding = 0x2000, _MostDepth = 1024;

  private readonly uint _kind;
  private readonly RectangleF _rect;
  private readonly GraphicsPath? _path;
  private readonly RegionNode? _left;
  private readonly RegionNode? _right;

  private RegionNode(uint kind) => _kind = kind;
  private RegionNode(RectangleF rect) : this(_Rectangle) => _rect = rect;
  private RegionNode(GraphicsPath path) : this(_Path) => _path = path;
  private RegionNode(CombineMode mode, RegionNode left, RegionNode right) : this((uint)mode) => (_left, _right) = (left, right);

  internal static RegionNode Empty { get; } = new(_Empty);
  internal static RegionNode Infinite { get; } = new(_Infinite);

  internal static RegionNode Of(RectangleF rect) => rect is { Width: > 0, Height: > 0 } ? new(rect) : Empty;

  internal static RegionNode Of(GraphicsPath path) => new((GraphicsPath)path.Clone());

  /// <summary>Combines two regions; everything and nothing need no step of their own where the result is plain.</summary>
  internal RegionNode Combine(RegionNode other, CombineMode mode) => (mode, _kind, other._kind) switch {
    (CombineMode.Intersect, _, _Empty) or (CombineMode.Complement, _, _Empty) => Empty,
    (_, _, _Empty) => this,
    (CombineMode.Intersect, _, _Infinite) => this,
    (CombineMode.Union, _, _Infinite) => Infinite,
    (CombineMode.Exclude, _, _Infinite) => Empty,
    (CombineMode.Xor or CombineMode.Complement, _Infinite, _Infinite) => Empty,
    (CombineMode.Intersect, _Infinite, _) => other,
    (CombineMode.Union, _Infinite, _) => this,
    (CombineMode.Complement, _Infinite, _) => Empty,
    (CombineMode.Intersect or CombineMode.Exclude, _Empty, _) => this,
    (_, _Empty, _) => other,
    _ => new(mode, this, other),
  };

  /// <summary>The same region mapped; a rectangle that is turned becomes a path.</summary>
  internal RegionNode Map(in Affine map) {
    if (_left is not null)
      return new((CombineMode)_kind, _left.Map(map), _right!.Map(map));
    if (_kind is _Empty or _Infinite)
      return this;
    if (_path is null && map.IsAxisAligned)
      return new(map.Bounds(_rect));

    GraphicsPath path;
    if (_path is null) {
      path = new();
      path.AddRectangle(_rect);
    } else
      path = (GraphicsPath)_path.Clone();
    path.Transform(new(map));
    return new(path);
  }

  /// <summary>The region it makes.</summary>
  internal Region Build() {
    if (_left is null) {
      if (_path is not null)
        return new(_path);
      var plain = new Region();
      if (_kind == _Empty)
        plain.MakeEmpty();
      return _kind == _Rectangle ? new(_rect) : plain;
    }

    var region = _left.Build();
    var other = _right!.Build();
    switch ((CombineMode)_kind) {
      case CombineMode.Intersect: region.Intersect(other); break;
      case CombineMode.Union: region.Union(other); break;
      case CombineMode.Xor: region.Xor(other); break;
      case CombineMode.Exclude: region.Exclude(other); break;
      default: region.Complement(other); break;
    }

    return region;
  }

  // ---- as bytes -------------------------------------------------------------------------------------

  private int Steps => _left is null ? 0 : 2 + _left.Steps + _right!.Steps;

  internal byte[] Write() {
    var stream = new MemoryStream();
    using var writer = new BinaryWriter(stream);
    writer.Write(0);
    writer.Write(0);
    writer.Write(_Version);
    writer.Write(this.Steps);
    this.Write(writer);
    writer.Flush();
    var data = stream.ToArray();
    BinaryPrimitives.WriteInt32LittleEndian(data, data.Length - 8);
    BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(4), Checksum(data.AsSpan(8)));
    return data;
  }

  private void Write(BinaryWriter writer) {
    writer.Write(_kind);
    if (_left is not null) {
      _left.Write(writer);
      _right!.Write(writer);
    } else if (_path is not null)
      WritePath(writer, _path);
    else if (_kind == _Rectangle) {
      writer.Write(_rect.X);
      writer.Write(_rect.Y);
      writer.Write(_rect.Width);
      writer.Write(_rect.Height);
    }
  }

  private static void WritePath(BinaryWriter writer, GraphicsPath path) {
    var points = path.RawPoints;
    var types = path.RawTypes;
    var isShort = true;
    foreach (var p in points)
      isShort &= p.X == (short)p.X && p.Y == (short)p.Y;
    var padding = -types.Length & 3;
    writer.Write(12 + (points.Length * (isShort ? 4 : 8)) + types.Length + padding);
    writer.Write(_Version);
    writer.Write(points.Length);
    writer.Write((isShort ? _ShortPoints : 0) | (path.FillMode == FillMode.Winding ? _Winding : 0));
    foreach (var p in points)
      if (isShort) {
        writer.Write((short)p.X);
        writer.Write((short)p.Y);
      } else {
        writer.Write(p.X);
        writer.Write(p.Y);
      }

    writer.Write(types);
    for (var i = 0; i < padding; ++i)
      writer.Write((byte)0);
  }

  /// <summary>The region in the bytes, or <see langword="null"/> when they hold none.</summary>
  internal static RegionNode? Read(ReadOnlySpan<byte> data) {
    if (data.Length < 20)
      return null;

    var size = BinaryPrimitives.ReadInt32LittleEndian(data);
    if (size < 12 || size > data.Length - 8)
      return null;

    var body = data.Slice(8, size);
    if (Checksum(body) != BinaryPrimitives.ReadUInt32LittleEndian(data[4..]) || (BinaryPrimitives.ReadUInt32LittleEndian(body) & 0xFFFFF000) != (_Version & 0xFFFFF000))
      return null;

    body = body[8..];
    return ReadStep(ref body, 0);
  }

  private static RegionNode? ReadStep(ref ReadOnlySpan<byte> data, int depth) {
    if (data.Length < 4 || depth > _MostDepth)
      return null;

    var kind = BinaryPrimitives.ReadUInt32LittleEndian(data);
    data = data[4..];
    switch (kind) {
      case _Empty: return Empty;
      case _Infinite: return Infinite;
      case _Rectangle when data.Length >= 16:
        var rect = new RectangleF(Float(data), Float(data[4..]), Float(data[8..]), Float(data[12..]));
        data = data[16..];
        return Of(rect);
      case _Path when data.Length >= 4:
        var size = BinaryPrimitives.ReadInt32LittleEndian(data);
        if (size < 12 || size > data.Length - 4)
          return null;
        var path = ReadPath(data.Slice(4, size));
        data = data[(4 + size)..];
        return path is null ? null : new(path);
      case >= (uint)CombineMode.Intersect and <= (uint)CombineMode.Complement:
        return ReadStep(ref data, depth + 1) is { } left && ReadStep(ref data, depth + 1) is { } right ? new((CombineMode)kind, left, right) : null;
      default: return null;
    }
  }

  private static float Float(ReadOnlySpan<byte> data) => BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(data));

  private static GraphicsPath? ReadPath(ReadOnlySpan<byte> data) {
    var count = BinaryPrimitives.ReadInt32LittleEndian(data[4..]);
    var flags = BinaryPrimitives.ReadInt32LittleEndian(data[8..]);
    var pointSize = (flags & _ShortPoints) != 0 ? 4 : 8;
    data = data[12..];
    if (count < 0 || (long)count * (pointSize + 1) > data.Length)
      return null;

    var fill = (flags & _Winding) != 0 ? FillMode.Winding : FillMode.Alternate;
    if (count == 0)
      return new(fill);

    var points = new PointF[count];
    for (var i = 0; i < count; ++i) {
      var at = data[(i * pointSize)..];
      points[i] = pointSize == 4 ? new(BinaryPrimitives.ReadInt16LittleEndian(at), BinaryPrimitives.ReadInt16LittleEndian(at[2..])) : new(Float(at), Float(at[4..]));
    }

    return new(points, data.Slice(count * pointSize, count).ToArray(), fill);
  }

  /// <summary>CRC-32 with the usual reflected polynomial, but started at zero and left as it is.</summary>
  private static uint Checksum(ReadOnlySpan<byte> data) {
    var crc = 0u;
    foreach (var b in data) {
      crc ^= b;
      for (var bit = 0; bit < 8; ++bit)
        crc = (crc >> 1) ^ ((crc & 1) * 0xEDB88320u);
    }

    return crc;
  }
}
