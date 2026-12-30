using System.Runtime.InteropServices;

namespace Hawkynt.NativeForms.Backends.Gtk;

public sealed unsafe partial class GtkBackend {
  private const string FontConfig = "libfontconfig.so.1";
  private const int SystemFonts = 0; // FcSetSystem

  /// <inheritdoc />
  /// <remarks>Fontconfig's own fonts with outlines, under the first of their names; the application's are kept apart.</remarks>
  public IReadOnlyList<string> GetFontFamilies() {
    var names = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
    EnsureInitialized();
    var fonts = FcConfigGetFonts(FcConfigGetCurrent(), SystemFonts);
    if (fonts is null)
      return [];

    for (var i = 0; i < fonts->Count; ++i)
      if (FcPatternGetBool(fonts->Patterns[i], "outline", 0, out var outline) == 0 && outline != 0
          && FcPatternGetString(fonts->Patterns[i], "family", 0, out var family) == 0 && Marshal.PtrToStringUTF8(family) is { Length: > 0 } name)
        names.Add(name);
    return [.. names];
  }

  /// <inheritdoc />
  /// <remarks>
  /// Fontconfig reads a font from a file only, so one from memory is written to a temporary folder of its own, which
  /// goes when the process ends.
  /// </remarks>
  public bool AddFont(byte[] file, string? path) {
    EnsureInitialized();
    if (path is null) {
      var folder = Directory.CreateTempSubdirectory("nativeforms-font-").FullName;
      path = Path.Combine(folder, "font");
      File.WriteAllBytes(path, file);
      AppDomain.CurrentDomain.ProcessExit += (_, _) => {
        try {
          Directory.Delete(folder, recursive: true);
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
          // The system clears its temporary folder itself.
        }
      };
    }

    if (FcConfigAppFontAddFile(FcConfigGetCurrent(), Path.GetFullPath(path)) == 0)
      return false;

    // Pango keeps what it looked up until it is told.
    pango_fc_font_map_config_changed(NativeMethods.pango_cairo_font_map_get_default());
    return true;
  }

  /// <summary><c>FcFontSet</c>: how many patterns there are, how many fit, and the patterns.</summary>
  [StructLayout(LayoutKind.Sequential)]
  private partial struct FontSet {
    public int Count;
    public int Capacity;
    public nint* Patterns;
  }

  /// <summary>The configuration in use, read when there is none yet (owned by fontconfig).</summary>
  [LibraryImport(FontConfig)]
  private static partial nint FcConfigGetCurrent();

  /// <summary>The fonts of the system or of the application (owned by the configuration).</summary>
  [LibraryImport(FontConfig)]
  private static partial FontSet* FcConfigGetFonts(nint config, int set);

  [LibraryImport(FontConfig, StringMarshalling = StringMarshalling.Utf8)]
  private static partial int FcPatternGetString(nint pattern, string name, int index, out nint value);

  [LibraryImport(FontConfig, StringMarshalling = StringMarshalling.Utf8)]
  private static partial int FcPatternGetBool(nint pattern, string name, int index, out int value);

  [LibraryImport(FontConfig, StringMarshalling = StringMarshalling.Utf8)]
  private static partial int FcConfigAppFontAddFile(nint config, string file);

  [LibraryImport("libpangoft2-1.0.so.0")]
  private static partial void pango_fc_font_map_config_changed(nint fontMap);
}
