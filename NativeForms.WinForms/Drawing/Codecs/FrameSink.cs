using System.Buffers.Binary;

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>
/// A TIFF or GIF being written frame by frame, as GDI+'s <c>Save</c> with <see cref="EncoderValue.MultiFrame"/> starts
/// one and <c>SaveAdd</c> goes on: after each frame the file is complete, so one never flushed is whole too.
/// </summary>
internal sealed class FrameSink {
  /// <summary>The file written to, or <see langword="null"/> for a stream.</summary>
  private readonly string? _path;

  private readonly Stream? _stream;

  /// <summary>Where the image starts in the stream, and the bytes it takes so far.</summary>
  private readonly long _start;

  private int _length;

  /// <summary>Where the place of the next page's directory is written.</summary>
  private int _link;

  /// <summary>Whether the frames are pages of a TIFF; those of a GIF otherwise.</summary>
  public bool IsTiff { get; }

  public FrameSink(string? path, Stream? stream, bool tiff, byte[] file) {
    (_path, _stream, this.IsTiff, _length) = (path, stream, tiff, file.Length);
    _start = stream is { CanSeek: true } ? stream.Position : 0;
    if (path is not null)
      File.WriteAllBytes(path, file);
    else
      stream!.Write(file);
    if (tiff)
      _link = Link(file, BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(4)));
  }

  /// <summary>The compression and depth the first page was written with, which the next take unless they say otherwise.</summary>
  public (int Compression, int Depth) Settings { get; init; }

  /// <summary>The palette of a GIF, which a frame need not repeat.</summary>
  public byte[]? Palette { get; init; }

  /// <summary>How many frames the file has.</summary>
  public int Count { get; private set; } = 1;

  /// <summary>Writes a page behind the last.</summary>
  public void Add(int[] pixels, int width, ImageStore? store, int compression, int depth, IEnumerable<PropertyItem> items) {
    var page = TiffWriter.Page(pixels, width, store, compression, depth, items, _length, out var directory);
    this.Write((stream, start) => {
      stream.Position = start + _length;
      stream.Write(page);
      Span<byte> place = stackalloc byte[4];
      BinaryPrimitives.WriteInt32LittleEndian(place, directory);
      stream.Position = start + _link;
      stream.Write(place);
      stream.Position = start + _length + page.Length;
    });
    _link = _length + Link(page, directory - _length);
    _length += page.Length;
    ++this.Count;
  }

  /// <summary>Writes a frame over the trailer of the GIF, and the trailer behind it.</summary>
  public void Add(byte[] frame) {
    this.Write((stream, start) => {
      stream.Position = start + _length - 1;
      stream.Write(frame);
      stream.WriteByte(0x3B);
    });
    _length += frame.Length;
    ++this.Count;
  }

  private static int Link(ReadOnlySpan<byte> file, int directory) => directory + 2 + (BinaryPrimitives.ReadUInt16LittleEndian(file[directory..]) * 12);

  private void Write(Action<Stream, long> write) {
    if (_path is null) {
      write(_stream!, _start);
      return;
    }

    using var file = new FileStream(_path, FileMode.Open, FileAccess.ReadWrite);
    write(file, 0);
  }
}
