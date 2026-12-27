using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Backends;

/// <summary>
/// Everything one <see cref="Clipboard.SetDataObject(object, bool, int, int)"/> places on the system clipboard at once
/// (#764): text, an image, a file list, and further formats as bytes under their <see cref="DataFormats"/> names, which
/// a backend maps onto its own (a registered clipboard format on Win32, a MIME target on GTK, a pasteboard type on
/// Cocoa).
/// </summary>
public sealed class ClipboardContent {
  /// <summary>The plain text, or <see langword="null"/>.</summary>
  public string? Text { get; init; }

  /// <summary>The image, as an image of the backend, or <see langword="null"/>.</summary>
  public IImage? Image { get; init; }

  /// <summary>Fully qualified paths of files, or <see langword="null"/>.</summary>
  public string[]? Files { get; init; }

  /// <summary>Further formats: the <see cref="DataFormats"/> name and the bytes (text formats in UTF-8).</summary>
  public IReadOnlyList<KeyValuePair<string, byte[]>> Formats { get; init; } = [];
}
