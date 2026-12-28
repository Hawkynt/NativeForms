using System.Runtime.InteropServices;
using System.Text;

namespace Hawkynt.NativeForms.Backends.MacOS;

public sealed partial class CocoaBackend {
  private const string CoreFoundation = CocoaNative.CoreFoundationFramework;
  private const string CoreGraphics = "/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics";
  private const string CoreText = CocoaNative.CoreTextFramework;
  private const int ProcessScope = 1; // kCTFontManagerScopeProcess

  /// <summary>The installed families, read before the application adds one of its own, which Core Text lists among them.</summary>
  private static string[]? _families;

  /// <inheritdoc/>
  /// <remarks>Core Text's families without the system's hidden ones, whose names start with a dot.</remarks>
  public IReadOnlyList<string> GetFontFamilies() => _families ?? ReadFamilies();

  /// <inheritdoc/>
  /// <remarks>Of a collection of faces in memory Core Text takes the first.</remarks>
  public bool AddFont(byte[] file, string? path) {
    _families ??= ReadFamilies();
    return path is null ? AddFromMemory(file) : AddFromFile(path);
  }

  private static string[] ReadFamilies() {
    var names = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
    var families = CTFontManagerCopyAvailableFontFamilyNames();
    if (families == 0)
      return [];

    for (nint i = 0, count = CFArrayGetCount(families); i < count; ++i)
      if (CocoaNative.ReadString(CFArrayGetValueAtIndex(families, i)) is { Length: > 0 } name && name[0] != '.')
        names.Add(name);
    CocoaNative.CFRelease(families);
    return [.. names];
  }

  private static bool AddFromFile(string path) {
    var bytes = Encoding.UTF8.GetBytes(Path.GetFullPath(path));
    var url = CFURLCreateFromFileSystemRepresentation(0, bytes, bytes.Length, false);
    if (url == 0)
      return false;

    var added = CTFontManagerRegisterFontsForURL(url, ProcessScope, 0);
    CocoaNative.CFRelease(url);
    return added;
  }

  private static bool AddFromMemory(byte[] file) {
    var data = CFDataCreate(0, file, file.Length);
    if (data == 0)
      return false;

    var provider = CGDataProviderCreateWithCFData(data);
    CocoaNative.CFRelease(data);
    if (provider == 0)
      return false;

    var font = CGFontCreateWithDataProvider(provider);
    CocoaNative.CFRelease(provider);
    if (font == 0)
      return false;

    var added = CTFontManagerRegisterGraphicsFont(font, 0);
    CocoaNative.CFRelease(font);
    return added;
  }

  [LibraryImport(CoreText)]
  private static partial nint CTFontManagerCopyAvailableFontFamilyNames();

  [LibraryImport(CoreText)]
  [return: MarshalAs(UnmanagedType.U1)]
  private static partial bool CTFontManagerRegisterFontsForURL(nint url, int scope, nint error);

  [LibraryImport(CoreText)]
  [return: MarshalAs(UnmanagedType.U1)]
  private static partial bool CTFontManagerRegisterGraphicsFont(nint font, nint error);

  [LibraryImport(CoreFoundation)]
  private static partial nint CFArrayGetCount(nint array);

  [LibraryImport(CoreFoundation)]
  private static partial nint CFArrayGetValueAtIndex(nint array, nint index);

  [LibraryImport(CoreFoundation)]
  private static partial nint CFDataCreate(nint allocator, byte[] bytes, nint length);

  [LibraryImport(CoreFoundation)]
  private static partial nint CFURLCreateFromFileSystemRepresentation(nint allocator, byte[] path, nint length, [MarshalAs(UnmanagedType.U1)] bool isDirectory);

  [LibraryImport(CoreGraphics)]
  private static partial nint CGDataProviderCreateWithCFData(nint data);

  [LibraryImport(CoreGraphics)]
  private static partial nint CGFontCreateWithDataProvider(nint provider);
}
