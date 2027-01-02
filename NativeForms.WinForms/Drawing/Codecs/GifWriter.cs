namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>GIF 89a files as GDI+ writes them, written anew from the specification: a palette of 256 colours for the whole file, a frame behind a control block that names the transparent index.</summary>
internal static class GifWriter {
  /// <summary>A file of the one frame, with the delay and the number of loops of <paramref name="items"/>.</summary>
  public static byte[] File(int width, ImageStore store, List<PropertyItem> items) {
    var height = store.Indices!.Length / width;
    var file = new List<byte>("GIF89a"u8.ToArray());
    Short(width);
    Short(height);
    // A palette of 256 colours of 8 bits a channel for the whole file, no background, square pixels.
    file.AddRange([0xF7, 0, 0]);
    file.AddRange(Colours(store));
    if (Item(items, Metadata.LoopCount) is [var loops, ..]) {
      file.AddRange([0x21, 0xFF, 11, .. "NETSCAPE2.0"u8, 3, 1]);
      Short(loops);
      file.Add(0);
    }

    file.AddRange(Frame(store, width, items, 0, items, null));
    file.Add(0x3B);
    return [.. file];

    void Short(int value) => file.AddRange([(byte)value, (byte)(value >> 8)]);
  }

  private static int[] Item(List<PropertyItem> items, int id) => items.Find(i => i.Id == id) is { } item ? Exif.Integers(item) : [];

  /// <summary>One frame: a control block where it has a delay or a transparent index, and its picture, with its own palette where that is not <paramref name="shared"/>.</summary>
  /// <param name="store">The frame's indices and palette.</param>
  /// <param name="width">Its width.</param>
  /// <param name="items">Its own items.</param>
  /// <param name="index">Which frame of the file it is.</param>
  /// <param name="first">The items of the file's first image, which may hold the delays of all.</param>
  /// <param name="shared">The palette of the file, or <see langword="null"/> where it is this one's.</param>
  public static byte[] Frame(ImageStore store, int width, List<PropertyItem> items, int index, List<PropertyItem> first, byte[]? shared) {
    var indices = store.Indices!;
    var height = indices.Length / width;
    var transparent = Array.FindIndex(store.Palette!.Entries, static c => c.A == 0);
    var palette = Colours(store);
    var local = shared is not null && !palette.AsSpan().SequenceEqual(shared);
    var delays = Item(first, Metadata.FrameDelay);
    var delay = index < delays.Length ? delays[index] : Item(items, Metadata.FrameDelay) is [var own, ..] ? own : -1;
    // GDI+ names the transparent entry of its own accord only where the image says nothing of its frames.
    if (Item(items, Metadata.IndexTransparent) is [var named, ..])
      transparent = named;
    else if (delay >= 0 && transparent >= 0 && indices.AsSpan().IndexOf((byte)transparent) < 0)
      transparent = -1;
    List<byte> frame = [];
    if (transparent >= 0 || delay >= 0)
      frame.AddRange([0x21, 0xF9, 4, (byte)(transparent >= 0 ? 1 : 0), (byte)Math.Max(0, delay), (byte)(Math.Max(0, delay) >> 8), (byte)Math.Max(0, transparent), 0]);
    frame.AddRange([0x2C, 0, 0, 0, 0, (byte)width, (byte)(width >> 8), (byte)height, (byte)(height >> 8), (byte)(local ? 0x87 : 0)]);
    if (local)
      frame.AddRange(palette);
    frame.Add(8);
    var codes = Lzw.EncodeGif(indices, 8);
    for (var at = 0; at < codes.Length; at += 255) {
      var count = Math.Min(255, codes.Length - at);
      frame.Add((byte)count);
      frame.AddRange(codes.AsSpan(at, count));
    }

    frame.Add(0);
    return [.. frame];
  }

  public static byte[] Colours(ImageStore store) {
    var palette = store.Palette!.Entries;
    var colours = new byte[768];
    for (var i = 0; i < Math.Min(256, palette.Length); ++i)
      (colours[i * 3], colours[(i * 3) + 1], colours[(i * 3) + 2]) = (palette[i].R, palette[i].G, palette[i].B);
    return colours;
  }
}
