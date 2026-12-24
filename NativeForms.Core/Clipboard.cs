using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// The system clipboard: text everywhere, images where the backend offers them — the moral
/// equivalent of <c>System.Windows.Forms.Clipboard</c>. Calls go through the running application's
/// backend (<c>OpenClipboard</c>/<c>SetClipboardData</c> on Win32, <c>GtkClipboard</c> on GTK), so a
/// message loop must be active. Formats other than text and images are not part of the contract.
/// </summary>
public static class Clipboard {
  /// <summary>Places <paramref name="text"/> on the clipboard, replacing its current content.</summary>
  /// <exception cref="ArgumentException"><paramref name="text"/> is null or empty — matching the
  /// Windows Forms contract, which refuses to clear the clipboard through <c>SetText</c>.</exception>
  /// <exception cref="InvalidOperationException">No application message loop is running.</exception>
  public static void SetText(string text) {
    ArgumentException.ThrowIfNullOrEmpty(text);
    Backend.SetClipboardText(text);
  }

  /// <summary>The clipboard's plain-text content, or the empty string while it holds no text.</summary>
  /// <exception cref="InvalidOperationException">No application message loop is running.</exception>
  public static string GetText() => Backend.GetClipboardText() ?? string.Empty;

  /// <summary>Whether the clipboard currently holds text.</summary>
  /// <exception cref="InvalidOperationException">No application message loop is running.</exception>
  public static bool ContainsText() => Backend.GetClipboardText() is { Length: > 0 };

  /// <summary>Empties the clipboard.</summary>
  /// <exception cref="InvalidOperationException">No application message loop is running.</exception>
  public static void Clear() => Backend.ClearClipboard();

  /// <summary>Places <paramref name="image"/> on the clipboard, replacing its current content.</summary>
  /// <exception cref="NotSupportedException">The platform's clipboard cannot hold images through this backend.</exception>
  /// <exception cref="InvalidOperationException">No application message loop is running.</exception>
  public static void SetImage(IImage image) {
    ArgumentNullException.ThrowIfNull(image);
    if (!Backend.SetClipboardImage(image))
      throw new NotSupportedException("This backend cannot put images on the clipboard.");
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

  /// <summary>
  /// Places <paramref name="data"/> on the clipboard: an <see cref="IDataObject"/>'s text (and image), a string as
  /// text, an image as an image, anything else as its text.
  /// </summary>
  /// <exception cref="InvalidOperationException">No application message loop is running.</exception>
  public static void SetDataObject(object data) => SetDataObject(data, copy: true);

  /// <summary>
  /// Places <paramref name="data"/> on the clipboard like <see cref="SetDataObject(object)"/>. The content always stays
  /// on the clipboard after the application exits where the platform keeps it, so <paramref name="copy"/> changes nothing.
  /// </summary>
  /// <exception cref="InvalidOperationException">No application message loop is running.</exception>
  public static void SetDataObject(object data, bool copy) {
    ArgumentNullException.ThrowIfNull(data);
    switch (data) {
      case IDataObject dataObject:
        if (dataObject.GetData(DataFormats.Bitmap) is IImage picture)
          SetImage(picture);
        else if ((dataObject.GetData(DataFormats.UnicodeText) ?? dataObject.GetData(DataFormats.Text)) is string { Length: > 0 } text)
          SetText(text);
        else
          Clear();
        break;
      case IImage image:
        SetImage(image);
        break;
      default:
        if (data.ToString() is { Length: > 0 } value)
          SetText(value);
        else
          Clear();
        break;
    }
  }

  /// <summary>What the clipboard holds now, as a <see cref="DataObject"/> with its text and image formats.</summary>
  /// <exception cref="InvalidOperationException">No application message loop is running.</exception>
  public static IDataObject GetDataObject() {
    var data = new DataObject();
    if (Backend.GetClipboardText() is { Length: > 0 } text) {
      data.SetData(DataFormats.UnicodeText, text);
      data.SetData(DataFormats.Text, text);
    }
    if (Backend.GetClipboardImage() is { } image)
      data.SetData(DataFormats.Bitmap, image);
    return data;
  }

  /// <summary>The running application's backend — the clipboard has no life of its own.</summary>
  private static IPlatformBackend Backend
      => Application.Current ?? throw new InvalidOperationException(
          "The clipboard needs a running message loop — use it while Application.Run is active.");
}
