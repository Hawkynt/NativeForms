using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Hawkynt.NativeForms.Backends;

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>GDI+'s <c>System.Drawing.Text.FontCollection</c>: a set of font families, the installed ones or an application's own.</summary>
public abstract class FontCollection : IDisposable {
  private protected FontCollection() { }

  /// <summary>The families, sorted by name; a new array each time.</summary>
  public abstract FontFamily[] Families { get; }

  /// <summary>Empties a collection of the application's own; the fonts themselves stay, so those made of them are still drawn.</summary>
  public void Dispose() {
    this.Dispose(true);
    GC.SuppressFinalize(this);
  }

  /// <summary>Releases what the collection holds.</summary>
  protected virtual void Dispose(bool disposing) { }

  /// <summary>The family of that name whatever its case, or <see langword="null"/>.</summary>
  internal FontFamily? Find(string name) => Array.Find(this.Families, family => string.Equals(family.Name, name, StringComparison.OrdinalIgnoreCase));

  private protected static FontFamily[] Sorted(IEnumerable<string> names) {
    var families = names.Select(static name => new FontFamily(name)).ToArray();
    Array.Sort(families, static (a, b) => StringComparer.OrdinalIgnoreCase.Compare(a.Name, b.Name));
    return families;
  }
}

/// <summary>GDI+'s <c>System.Drawing.Text.InstalledFontCollection</c>: the outline families installed on the platform.</summary>
public sealed class InstalledFontCollection : FontCollection {
  /// <inheritdoc/>
  /// <remarks>Empty without a registered backend.</remarks>
  public override FontFamily[] Families => Sorted(FontCompat.Backend()?.GetFontFamilies() ?? []);
}

/// <summary>
/// GDI+'s <c>System.Drawing.Text.PrivateFontCollection</c>: fonts an application brings along, from files or memory.
/// </summary>
/// <remarks>
/// The platform lends them to this process, so a font names such a family like any other: <c>new Font(fonts.Families[0], 12f)</c>
/// as well as <c>new Font("Its Name", 12f)</c>, which GDI+ would answer with its default face. They stay until the process ends.
/// </remarks>
public sealed class PrivateFontCollection : FontCollection {
  /// <summary>The fonts lent already, by their bytes: a platform keeps every copy it is given.</summary>
  private static readonly HashSet<string> _lent = [];
  private static IPlatformBackend? _lentTo;

  private readonly HashSet<string> _names = new(StringComparer.OrdinalIgnoreCase);
  private bool _disposed;

  /// <inheritdoc/>
  /// <exception cref="ArgumentException">The collection is disposed.</exception>
  public override FontFamily[] Families => _disposed ? throw new ArgumentException("Parameter is not valid.") : Sorted(_names);

  /// <summary>Adds the fonts of a TrueType or OpenType file; any other file adds none.</summary>
  /// <exception cref="ArgumentNullException"><paramref name="filename"/> is <see langword="null"/>.</exception>
  /// <exception cref="FileNotFoundException">There is no such file.</exception>
  /// <exception cref="ArgumentException">The collection is disposed.</exception>
  public void AddFontFile(string filename) {
    ArgumentNullException.ThrowIfNull(filename);
    this.ThrowIfDisposed();
    if (!File.Exists(filename))
      throw new FileNotFoundException();

    this.Add(File.ReadAllBytes(filename), Path.GetFullPath(filename));
  }

  /// <summary>
  /// Adds the TrueType or OpenType fonts in <paramref name="length"/> bytes at <paramref name="memory"/>, which are
  /// copied; bytes of anything else add none.
  /// </summary>
  /// <exception cref="ArgumentException">There are no bytes, or the collection is disposed.</exception>
  public void AddMemoryFont(nint memory, int length) {
    this.ThrowIfDisposed();
    if (memory == 0 || length <= 0)
      throw new ArgumentException("Parameter is not valid.");

    var file = new byte[length];
    Marshal.Copy(memory, file, 0, length);
    this.Add(file, null);
  }

  /// <inheritdoc/>
  protected override void Dispose(bool disposing) {
    _disposed = true;
    _names.Clear();
  }

  private void ThrowIfDisposed() {
    if (_disposed)
      throw new ArgumentException("Parameter is not valid.");
  }

  private void Add(byte[] file, string? path) {
    var names = FontNames.Families(file);
    if (names.Count == 0)
      return;

    if (FontCompat.Backend() is { } backend)
      lock (_lent) {
        if (!ReferenceEquals(_lentTo, backend)) {
          _lent.Clear();
          _lentTo = backend;
        }

        var key = Convert.ToHexString(SHA256.HashData(file));
        if (!_lent.Contains(key) && backend.AddFont(file, path)) {
          _lent.Add(key);
          OpenTypeFace.Forget();
        }
      }

    _names.UnionWith(names);
  }
}
