using System.Collections.Specialized;
#if NET9_0_OR_GREATER
using System.Reflection.Metadata;
#endif
using System.Runtime.InteropServices;
using System.Text;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// The system clipboard, as <c>System.Windows.Forms.Clipboard</c>: text, images, file lists, the text formats of
/// <see cref="TextDataFormat"/>, audio and further formats by name (#764). Calls go through the running application's
/// backend (<c>OpenClipboard</c>/<c>SetClipboardData</c> on Win32, <c>GtkClipboard</c> on GTK, <c>NSPasteboard</c> on
/// Cocoa), so a message loop must be active. Other applications see text, images, files and formats whose data is a
/// string, bytes or a stream; any other object stays in this process, which reads back the very object it placed for as
/// long as the clipboard still holds its content.
/// </summary>
public static class Clipboard {
  /// <summary>The private format that tells this process the clipboard still holds the content it placed.</summary>
  internal const string OwnerFormat = "NativeForms.ClipboardOwner";

  /// <summary>The data object this process placed last, kept for its objects, and the token placed with it.</summary>
  private static DataObject? _owned;
  private static byte[]? _token;

  /// <summary>Places <paramref name="text"/> on the clipboard, replacing its current content.</summary>
  /// <exception cref="ArgumentException"><paramref name="text"/> is null or empty — matching the
  /// Windows Forms contract, which refuses to clear the clipboard through <c>SetText</c>.</exception>
  /// <exception cref="InvalidOperationException">No application message loop is running.</exception>
  public static void SetText(string text) {
    ArgumentException.ThrowIfNullOrEmpty(text);
    Backend.SetClipboardText(text);
    Disown();
  }

  /// <summary>Places <paramref name="text"/> on the clipboard in <paramref name="format"/>, replacing its current content.</summary>
  /// <exception cref="ArgumentException"><paramref name="text"/> is null or empty.</exception>
  /// <exception cref="System.ComponentModel.InvalidEnumArgumentException"><paramref name="format"/> is not a defined value.</exception>
  public static void SetText(string text, TextDataFormat format) {
    ArgumentException.ThrowIfNullOrEmpty(text);
    var data = new DataObject();
    data.SetText(text, format);
    SetDataObject(data, true);
  }

  /// <summary>The clipboard's plain-text content, or the empty string while it holds no text.</summary>
  /// <exception cref="InvalidOperationException">No application message loop is running.</exception>
  public static string GetText() => Backend.GetClipboardText() ?? string.Empty;

  /// <summary>The clipboard's text in <paramref name="format"/>, or the empty string while it holds none.</summary>
  /// <exception cref="System.ComponentModel.InvalidEnumArgumentException"><paramref name="format"/> is not a defined value.</exception>
  public static string GetText(TextDataFormat format) {
    var name = DataObject.NameOf(format);
    return format is TextDataFormat.Text or TextDataFormat.UnicodeText ? GetText() : GetData(name) as string ?? string.Empty;
  }

  /// <summary>Whether the clipboard currently holds text.</summary>
  /// <exception cref="InvalidOperationException">No application message loop is running.</exception>
  public static bool ContainsText() => Backend.GetClipboardText() is { Length: > 0 };

  /// <summary>Whether the clipboard currently holds text in <paramref name="format"/>.</summary>
  public static bool ContainsText(TextDataFormat format) => GetText(format).Length > 0;

  /// <summary>Empties the clipboard.</summary>
  /// <exception cref="InvalidOperationException">No application message loop is running.</exception>
  public static void Clear() {
    Backend.ClearClipboard();
    Disown();
  }

  /// <summary>Places <paramref name="image"/> on the clipboard, replacing its current content.</summary>
  /// <exception cref="NotSupportedException">The platform's clipboard cannot hold images through this backend.</exception>
  /// <exception cref="InvalidOperationException">No application message loop is running.</exception>
  public static void SetImage(IImage image) {
    ArgumentNullException.ThrowIfNull(image);
    if (!Backend.SetClipboardImage(image))
      throw new NotSupportedException("This backend cannot put images on the clipboard.");
    Disown();
  }

  /// <summary>The image on the clipboard, or <see langword="null"/> while it holds none.</summary>
  /// <exception cref="InvalidOperationException">No application message loop is running.</exception>
  public static IImage? GetImage() => Backend.GetClipboardImage();

  /// <summary>Whether the clipboard currently holds an image.</summary>
  /// <exception cref="InvalidOperationException">No application message loop is running.</exception>
  public static bool ContainsImage() {
    var image = Backend.GetClipboardImage();
    image?.Dispose();
    return image is not null;
  }

  /// <summary>Places <paramref name="audioBytes"/> on the clipboard as wave audio (<see cref="DataFormats.WaveAudio"/>).</summary>
  public static void SetAudio(byte[] audioBytes) {
    ArgumentNullException.ThrowIfNull(audioBytes);
    SetAudio(new MemoryStream(audioBytes));
  }

  /// <summary>Places <paramref name="audioStream"/> on the clipboard as wave audio (<see cref="DataFormats.WaveAudio"/>).</summary>
  public static void SetAudio(Stream audioStream) {
    ArgumentNullException.ThrowIfNull(audioStream);
    var data = new DataObject();
    data.SetAudio(audioStream);
    SetDataObject(data, true);
  }

  /// <summary>The wave audio on the clipboard, or <see langword="null"/>.</summary>
  public static Stream? GetAudioStream() => GetData(DataFormats.WaveAudio) as Stream;

  /// <summary>Whether the clipboard holds wave audio.</summary>
  public static bool ContainsAudio() => ContainsData(DataFormats.WaveAudio);

  /// <summary>Places the files <paramref name="filePaths"/> on the clipboard, as Explorer, Finder or a file manager copies them.</summary>
  /// <exception cref="ArgumentException">The list is empty, or a path is empty or not fully qualified.</exception>
  public static void SetFileDropList(StringCollection filePaths) {
    ArgumentNullException.ThrowIfNull(filePaths);
    if (filePaths.Count == 0)
      throw new ArgumentException("The file list is empty.", nameof(filePaths));
    foreach (var path in filePaths)
      if (string.IsNullOrEmpty(path) || !Path.IsPathFullyQualified(path))
        throw new ArgumentException($"'{path}' is not a fully qualified path.", nameof(filePaths));

    var data = new DataObject();
    data.SetFileDropList(filePaths);
    SetDataObject(data, true);
  }

  /// <summary>The files on the clipboard, or an empty list.</summary>
  public static StringCollection GetFileDropList() {
    var list = new StringCollection();
    if (GetData(DataFormats.FileDrop) is string[] paths)
      list.AddRange(paths);
    return list;
  }

  /// <summary>Whether the clipboard holds files.</summary>
  public static bool ContainsFileDropList() => GetData(DataFormats.FileDrop) is string[] { Length: > 0 };

  /// <summary>
  /// Places <paramref name="data"/> on the clipboard under <paramref name="format"/>. Other applications see a string,
  /// bytes or a stream; any other object stays in this process.
  /// </summary>
  public static void SetData(string format, object data) {
    ArgumentException.ThrowIfNullOrWhiteSpace(format);
    ArgumentNullException.ThrowIfNull(data);
    var dataObject = new DataObject();
    dataObject.SetData(format, data);
    SetDataObject(dataObject, true);
  }

  /// <summary>
  /// Places <paramref name="data"/> under <paramref name="format"/> as Windows Forms' JSON variant would. The object stays
  /// in this process, which reads it back unchanged; it is not serialized, which for an arbitrary
  /// <typeparamref name="T"/> needs reflection that NativeAOT does not allow.
  /// </summary>
  public static void SetDataAsJson<T>(string format, T data) {
    ArgumentException.ThrowIfNullOrWhiteSpace(format);
    var dataObject = new DataObject();
    dataObject.SetDataAsJson(format, data);
    SetDataObject(dataObject, true);
  }

  /// <summary>
  /// The data on the clipboard under <paramref name="format"/>, or <see langword="null"/>: the object this process placed,
  /// else what the platform holds — text formats as a string, files as a <c>string[]</c>, an image, any other format as a
  /// <see cref="MemoryStream"/> of its bytes.
  /// </summary>
  public static object? GetData(string format) {
    if (string.IsNullOrWhiteSpace(format))
      return null;

    return IsOwnedNow() ? _owned!.GetData(format) : Read(format);
  }

  /// <summary>Whether the clipboard holds data under <paramref name="format"/>.</summary>
  public static bool ContainsData(string format) => GetData(format) is not null;

  /// <summary>The data under the full name of <typeparamref name="T"/>, when it is a <typeparamref name="T"/>.</summary>
  public static bool TryGetData<T>(out T data) => TryGetData(typeof(T).FullName!, out data);

  /// <summary>The data under <paramref name="format"/>, when it is a <typeparamref name="T"/>.</summary>
  public static bool TryGetData<T>(string format, out T data) {
    if (GetData(format) is T value) {
      data = value;
      return true;
    }

    data = default!;
    return false;
  }

#if NET9_0_OR_GREATER
  /// <summary>As <see cref="TryGetData{T}(string, out T)"/>; nothing is deserialized, so <paramref name="resolver"/> is not asked.</summary>
  public static bool TryGetData<T>(string format, Func<TypeName, Type?> resolver, out T data) => TryGetData(format, out data);
#endif

  /// <summary>
  /// Places <paramref name="data"/> on the clipboard: an <see cref="IDataObject"/> with every format it holds, a string as
  /// text, an image as an image, anything else as an object of this process.
  /// </summary>
  /// <exception cref="InvalidOperationException">No application message loop is running.</exception>
  public static void SetDataObject(object data) => SetDataObject(data, true);

  /// <summary>
  /// Places <paramref name="data"/> on the clipboard like <see cref="SetDataObject(object)"/>. The content always stays
  /// on the clipboard after the application exits where the platform keeps it, so <paramref name="copy"/> changes nothing.
  /// </summary>
  /// <exception cref="InvalidOperationException">No application message loop is running.</exception>
  public static void SetDataObject(object data, bool copy) => SetDataObject(data, copy, 10, 100);

  /// <summary>
  /// Places <paramref name="data"/> on the clipboard like <see cref="SetDataObject(object)"/>, trying
  /// <paramref name="retryTimes"/> more times <paramref name="retryDelay"/> milliseconds apart while another
  /// application holds the clipboard (Win32's <c>OpenClipboard</c> fails then).
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="retryTimes"/> or <paramref name="retryDelay"/> is negative.</exception>
  /// <exception cref="ExternalException">The clipboard stayed busy.</exception>
  /// <exception cref="InvalidOperationException">No application message loop is running.</exception>
  public static void SetDataObject(object data, bool copy, int retryTimes, int retryDelay) {
    ArgumentNullException.ThrowIfNull(data);
    ArgumentOutOfRangeException.ThrowIfNegative(retryTimes);
    ArgumentOutOfRangeException.ThrowIfNegative(retryDelay);

    var dataObject = data as DataObject ?? (data is IDataObject other ? new DataObject(other) : new DataObject(data));
    var token = Guid.NewGuid().ToByteArray();
    var content = Encode(dataObject, token);
    for (var attempt = 0; ; ++attempt) {
      switch (Backend.SetClipboardContent(content)) {
        case true:
          (_owned, _token) = (dataObject, token);
          return;

        case null:
          PlaceTextOrImage(dataObject, data);
          return;
      }

      if (attempt >= retryTimes)
        throw new ExternalException("The clipboard is held by another application.");
      Thread.Sleep(retryDelay);
    }
  }

  /// <summary>
  /// What the clipboard holds now, as a <see cref="DataObject"/>: the one this process placed while the clipboard still
  /// holds it, else the text, image, files, the text formats of <see cref="TextDataFormat"/> and wave audio it carries.
  /// </summary>
  /// <exception cref="InvalidOperationException">No application message loop is running.</exception>
  public static IDataObject GetDataObject() {
    if (IsOwnedNow())
      return _owned!;

    var data = new DataObject();
    if (Backend.GetClipboardText() is { Length: > 0 } text) {
      data.SetData(DataFormats.UnicodeText, text);
      data.SetData(DataFormats.Text, text);
    }
    if (Backend.GetClipboardImage() is { } image)
      data.SetData(DataFormats.Bitmap, image);
    foreach (var format in (ReadOnlySpan<string>)[DataFormats.FileDrop, DataFormats.Rtf, DataFormats.Html, DataFormats.CommaSeparatedValue, DataFormats.WaveAudio])
      if (Read(format) is { } value)
        data.SetData(format, value);
    return data;
  }

  /// <summary>Forgets the content this process placed: the clipboard holds something else now.</summary>
  private static void Disown() => (_owned, _token) = (null, null);

  /// <summary>Whether the clipboard still holds the content this process placed last (its token is still there).</summary>
  private static bool IsOwnedNow()
      => _owned is not null && _token is { } token && Backend.GetClipboardFormat(OwnerFormat) is { } held && held.AsSpan().SequenceEqual(token);

  /// <summary>
  /// The parts of <paramref name="data"/> another application can read: the text, the image, the files, and every further
  /// format whose data is a string (UTF-8), bytes or a stream; then the owner token.
  /// </summary>
  internal static ClipboardContent Encode(IDataObject data, byte[] token) {
    string? text = null;
    IImage? image = null;
    string[]? files = null;
    var formats = new List<KeyValuePair<string, byte[]>>();
    foreach (var format in data.GetFormats(false)) {
      var value = data.GetData(format, false);
      if (IsName(format, DataFormats.UnicodeText, DataFormats.Text, DataFormats.StringFormat) && value is string plain)
        text ??= plain;
      else if (IsName(format, DataFormats.Bitmap, DataFormats.BitmapObject) && value is IImage picture)
        image ??= picture;
      else if (IsName(format, DataFormats.FileDrop, DataFormats.FileNameUnicode, DataFormats.FileNameAnsi) && value is string[] paths)
        files ??= paths;
      else if (BytesOf(value) is { } bytes)
        formats.Add(new(format, bytes));
    }

    formats.Add(new(OwnerFormat, token));
    return new() { Text = text, Image = image, Files = files, Formats = formats };
  }

  /// <summary>What another application placed under <paramref name="format"/>, decoded by the kind of format.</summary>
  private static object? Read(string format) {
    var backend = Backend;
    if (IsName(format, DataFormats.UnicodeText, DataFormats.Text, DataFormats.StringFormat))
      return backend.GetClipboardText() is { Length: > 0 } text ? text : null;
    if (IsName(format, DataFormats.Bitmap, DataFormats.BitmapObject))
      return backend.GetClipboardImage();
    if (IsName(format, DataFormats.FileDrop, DataFormats.FileNameUnicode, DataFormats.FileNameAnsi))
      return backend.GetClipboardFiles() is { Length: > 0 } files ? files : null;
    if (backend.GetClipboardFormat(format) is not { } bytes)
      return null;

    return IsName(format, DataFormats.Rtf, DataFormats.Html, DataFormats.CommaSeparatedValue, DataFormats.OemText)
        ? Encoding.UTF8.GetString(bytes).TrimEnd('\0')
        : new MemoryStream(bytes, false);
  }

  /// <summary>The bytes another application can read of <paramref name="value"/>, or <see langword="null"/> for an object only this process knows.</summary>
  private static byte[]? BytesOf(object? value) {
    switch (value) {
      case string text:
        return Encoding.UTF8.GetBytes(text);
      case byte[] bytes:
        return bytes;
      case MemoryStream memory:
        return memory.ToArray();
      case Stream { CanSeek: true, CanRead: true } stream:
        var position = stream.Position;
        try {
          stream.Position = 0;
          using var copy = new MemoryStream();
          stream.CopyTo(copy);
          return copy.ToArray();
        } finally {
          stream.Position = position;
        }
      default:
        return null;
    }
  }

  private static bool IsName(string format, params ReadOnlySpan<string> names) {
    foreach (var name in names)
      if (string.Equals(format, name, StringComparison.OrdinalIgnoreCase))
        return true;
    return false;
  }

  /// <summary>
  /// A backend that places only text and images: the data object's image, else its text, else — for an object that is not
  /// a data object — its text; the clipboard is emptied when there is neither.
  /// </summary>
  private static void PlaceTextOrImage(DataObject dataObject, object original) {
    if (dataObject.GetData(DataFormats.Bitmap) is IImage picture)
      SetImage(picture);
    else if ((dataObject.GetData(DataFormats.UnicodeText) ?? dataObject.GetData(DataFormats.Text)) is string { Length: > 0 } text)
      SetText(text);
    else if (original is not IDataObject && original.ToString() is { Length: > 0 } value)
      SetText(value);
    else
      Clear();
  }

  /// <summary>The running application's backend — the clipboard has no life of its own.</summary>
  private static IPlatformBackend Backend
      => Application.Current ?? throw new InvalidOperationException(
          "The clipboard needs a running message loop — use it while Application.Run is active.");
}
