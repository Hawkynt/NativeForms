namespace Hawkynt.NativeForms.Drawing;

/// <summary>
/// An opaque, backend-owned bitmap — the handle a control holds for an icon it draws (list items,
/// combo entries, tree nodes, toolbar buttons). Created decoder-free from 32-bit ARGB pixels via
/// <c>IPlatformBackend.CreateImage</c>, so the core needs no image-loading dependency.
/// </summary>
public interface IImage : IDisposable {
  /// <summary>The bitmap width in pixels.</summary>
  int Width { get; }

  /// <summary>The bitmap height in pixels.</summary>
  int Height { get; }

  /// <summary>
  /// A greyed-out copy of this image for a disabled control, or <see langword="null"/> when there is
  /// none. A control draws this instead of computing the grey itself, so the disabled look lives with
  /// the image. Rendering backends realise it lazily from their own pixels; the headless and
  /// benchmark fakes have no pixels and return <see langword="null"/>.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  IImage? DisabledImage => null;
#else
  IImage? DisabledImage { get; }
#endif

  /// <summary>
  /// Copies the image's pixels into <paramref name="argb"/> as row-major, straight-alpha 0xAARRGGBB — the
  /// layout <c>IPlatformBackend.CreateImage</c> takes — and answers <see langword="true"/>; or answers
  /// <see langword="false"/> and leaves it alone when the image has no pixels to give. The shipped backends'
  /// images and bitmap surfaces give them; the default gives none.
  /// </summary>
  /// <param name="argb">At least <see cref="Width"/> × <see cref="Height"/> long.</param>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  bool TryCopyPixels(Span<int> argb) => false;
#else
  bool TryCopyPixels(Span<int> argb);
#endif

  /// <summary>
  /// The icon the platform shows for the file at <paramref name="filePath"/>, at the system icon size, as
  /// <c>System.Drawing.Icon.ExtractAssociatedIcon</c> returns it: the file's own icon for a program, else the icon
  /// of its file type. <see langword="null"/> when the platform has none or no backend is available.
  /// </summary>
  /// <exception cref="ArgumentNullException"><paramref name="filePath"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentException"><paramref name="filePath"/> is empty.</exception>
  /// <exception cref="FileNotFoundException">There is no file at <paramref name="filePath"/>.</exception>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  static IImage? ExtractAssociatedIcon(string filePath) {
    ArgumentNullException.ThrowIfNull(filePath);
    if (filePath.Length == 0)
      throw new ArgumentException("The path is empty.", nameof(filePath));

    filePath = Path.GetFullPath(filePath);
    if (!File.Exists(filePath))
      throw new FileNotFoundException(message: null, fileName: filePath);

    var backend = Application.Current ?? Backends.BackendRegistry.TryResolve();
    return backend?.GetFileIcon(filePath, SystemIcons.Size);
  }
#endif
}
