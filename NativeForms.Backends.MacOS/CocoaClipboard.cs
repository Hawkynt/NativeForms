namespace Hawkynt.NativeForms.Backends.MacOS;

/// <summary>
/// The Cocoa side of <see cref="ClipboardContent"/> (#764): the general <c>NSPasteboard</c> is cleared once, then
/// takes the text under <c>public.utf8-plain-text</c>, the image as TIFF, the files as <c>NSURL</c> file URLs
/// (<c>writeObjects:</c>, what Finder pastes) and every further format as <c>NSData</c> under its pasteboard type
/// (<see cref="TypeOf"/>). Reading takes <c>dataForType:</c> and the file URLs back.
/// </summary>
internal static unsafe class CocoaClipboard {
  /// <summary>
  /// The pasteboard type of a <see cref="DataFormats"/> name: the UTI of rich text, HTML, CSV, wave audio and TIFF, the
  /// name itself for any other format (the pasteboard turns a type that is no UTI into a dynamic one).
  /// </summary>
  internal static string TypeOf(string format)
      => format.Equals(DataFormats.Rtf, StringComparison.OrdinalIgnoreCase) ? "public.rtf"
       : format.Equals(DataFormats.Html, StringComparison.OrdinalIgnoreCase) ? "public.html"
       : format.Equals(DataFormats.CommaSeparatedValue, StringComparison.OrdinalIgnoreCase) ? "public.comma-separated-values-text"
       : format.Equals(DataFormats.WaveAudio, StringComparison.OrdinalIgnoreCase) ? "com.microsoft.waveform-audio"
       : format.Equals(DataFormats.Tiff, StringComparison.OrdinalIgnoreCase) ? "public.tiff"
       : format;

  private static nint General() => CocoaRuntime.SendToClass("NSPasteboard", "generalPasteboard");

  internal static bool? Set(ClipboardContent content) {
    var board = General();
    if (board == 0)
      return false;

    CocoaRuntime.SendPointer(board, CocoaRuntime.sel_registerName("clearContents"));
    if (content.Files is { Length: > 0 } files)
      WriteFiles(board, files);
    if (content.Text is { } text)
      WithString(text, value => WithString("public.utf8-plain-text",
          type => CocoaRuntime.SendVoid(board, CocoaRuntime.sel_registerName("setString:forType:"), value, type)));
    if (content.Image is CocoaImage image)
      CocoaBackend.PutImage(board, image);

    var dataClass = CocoaRuntime.objc_getClass("NSData");
    foreach (var (name, bytes) in content.Formats) {
      if (dataClass == 0)
        break;
      nint data;
      fixed (byte* raw = bytes)
        data = CocoaRuntime.SendPointer(dataClass, CocoaRuntime.sel_registerName("dataWithBytes:length:"), (nint)raw, bytes.Length);
      if (data != 0)
        WithString(TypeOf(name), type => CocoaRuntime.SendPointer(board, CocoaRuntime.sel_registerName("setData:forType:"), data, type));
    }

    return true;
  }

  internal static byte[]? Get(string format) {
    var board = General();
    if (board == 0)
      return null;

    var type = CocoaRuntime.NSString(TypeOf(format));
    if (type == 0)
      return null;
    try {
      var data = CocoaRuntime.SendPointer(board, CocoaRuntime.sel_registerName("dataForType:"), type);
      if (data == 0)
        return null;
      var bytes = CocoaRuntime.SendPointer(data, CocoaRuntime.sel_registerName("bytes"));
      var length = (int)CocoaRuntime.SendInteger(data, CocoaRuntime.sel_registerName("length"));
      return bytes == 0 || length <= 0 ? [] : new ReadOnlySpan<byte>((void*)bytes, length).ToArray();
    } finally {
      CocoaNative.CFRelease(type);
    }
  }

  internal static string[]? GetFiles() {
    var board = General();
    return board == 0 ? null : CocoaExternalDrop.ReadFileUrls(board) is { Length: > 0 } files ? files : null;
  }

  /// <summary>Writes <paramref name="paths"/> as file URLs, which Finder and every other application paste as files.</summary>
  private static void WriteFiles(nint board, string[] paths) {
    var arrays = CocoaRuntime.objc_getClass("NSMutableArray");
    var urls = CocoaRuntime.objc_getClass("NSURL");
    var items = arrays == 0 || urls == 0 ? 0 : CocoaRuntime.SendIndex(arrays, CocoaRuntime.sel_registerName("arrayWithCapacity:"), paths.Length);
    if (items == 0)
      return;

    foreach (var path in paths)
      WithString(path, text => {
        var url = CocoaRuntime.SendPointer(urls, CocoaRuntime.sel_registerName("fileURLWithPath:"), text);
        if (url != 0)
          CocoaRuntime.SendVoid(items, CocoaRuntime.sel_registerName("addObject:"), url);
      });
    CocoaRuntime.SendBool(board, CocoaRuntime.sel_registerName("writeObjects:"), items);
  }

  /// <summary>Runs <paramref name="use"/> with <paramref name="text"/> as an <c>NSString</c>, released afterwards.</summary>
  private static void WithString(string text, Action<nint> use) {
    var value = CocoaRuntime.NSString(text);
    if (value == 0)
      return;
    try {
      use(value);
    } finally {
      CocoaNative.CFRelease(value);
    }
  }
}
