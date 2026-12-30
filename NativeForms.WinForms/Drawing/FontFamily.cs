#if !NETFRAMEWORK // named for every file there
using Font = Hawkynt.NativeForms.Drawing.Font;
using FontStyle = Hawkynt.NativeForms.Drawing.FontStyle;
#endif

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>GDI+'s <c>System.Drawing.Text.GenericFontFamilies</c>: the three generic families.</summary>
public enum GenericFontFamilies {
  /// <summary>A serif face.</summary>
  Serif = 0,
  /// <summary>A sans-serif face.</summary>
  SansSerif = 1,
  /// <summary>A fixed-pitch face.</summary>
  Monospace = 2,
}

/// <summary>
/// GDI+'s <c>System.Drawing.FontFamily</c>: a family name, which is all a NativeForms font holds of it. It converts to
/// its name where the toolkit takes one, so <c>new Font(family, 9f)</c> builds the toolkit's font of that family.
/// </summary>
/// <remarks>
/// The backend resolves the name when it draws, and synthesises a style the face lacks, so every style is
/// available. Metrics are those of the font the running backend draws the family with; where it gives none they are in
/// design units of an em of 2048, the usual TrueType grid, and the line spacing is the line it measures.
/// </remarks>
public sealed class FontFamily : IEquatable<FontFamily>, IDisposable {
  /// <summary>The em height in design units every metric is given in.</summary>
  private const int Em = 2048;

  /// <summary>The family of that name.</summary>
  /// <exception cref="ArgumentException"><paramref name="name"/> is <see langword="null"/> or empty.</exception>
  public FontFamily(string name) {
    ArgumentException.ThrowIfNullOrEmpty(name);
    this.Name = name;
  }

  /// <summary>The family of that name in <paramref name="fontCollection"/>; without one as <see cref="FontFamily(string)"/>.</summary>
  /// <exception cref="ArgumentException"><paramref name="name"/> is <see langword="null"/> or empty, or the collection has no such family.</exception>
  public FontFamily(string name, FontCollection? fontCollection) : this(name) {
    if (fontCollection is not null)
      this.Name = fontCollection.Find(name)?.Name ?? throw new ArgumentException($"Font '{name}' cannot be found.", nameof(name));
  }

  /// <summary>The platform's face of the generic family.</summary>
  public FontFamily(GenericFontFamilies genericFamily) => this.Name = GenericName(genericFamily);

  /// <summary>The family name.</summary>
  public string Name { get; }

  /// <summary>The platform's sans-serif face: Microsoft Sans Serif on Windows, Helvetica on macOS, fontconfig's Sans elsewhere.</summary>
  public static FontFamily GenericSansSerif => new(GenericFontFamilies.SansSerif);

  /// <summary>The platform's serif face: Times New Roman on Windows, Times on macOS, fontconfig's Serif elsewhere.</summary>
  public static FontFamily GenericSerif => new(GenericFontFamilies.Serif);

  /// <summary>The platform's fixed-pitch face: Courier New on Windows, Courier on macOS, fontconfig's Monospace elsewhere.</summary>
  public static FontFamily GenericMonospace => new(GenericFontFamilies.Monospace);

  /// <summary>The installed families, as <see cref="InstalledFontCollection"/> has them.</summary>
  public static FontFamily[] Families => new InstalledFontCollection().Families;

  /// <summary>The installed families, whatever draws.</summary>
  /// <exception cref="ArgumentNullException"><paramref name="graphics"/> is <see langword="null"/>.</exception>
  public static FontFamily[] GetFamilies(Graphics graphics) {
    ArgumentNullException.ThrowIfNull(graphics);
    return Families;
  }

  /// <summary>
  /// The family name in a Windows language (<c>0x0409</c> is English): the font's own, in English where it has none in
  /// that one, or <see cref="Name"/> when the platform gives no names.
  /// </summary>
  public string GetName(int language) {
    // A platform without the family answers with the font it draws instead, whose names are not this family's.
    if (language == 0 || FontCompat.Backend()?.GetFontTable(new(this.Name, 12f), "name") is not { } names || !FontNames.Has(names, this.Name))
      return this.Name;
    return FontNames.Family(names, language) ?? this.Name;
  }

  /// <summary>Whether the style can be drawn: always, as the backend synthesises bold and italic where the face has none.</summary>
  public bool IsStyleAvailable(FontStyle style) => true;

  /// <summary>The em height in design units: the font's own, or 2048.</summary>
  public int GetEmHeight(FontStyle style) => this.Face(style)?.UnitsPerEm ?? Em;

  /// <summary>The height of the cell above the baseline in design units.</summary>
  public int GetCellAscent(FontStyle style) => this.Face(style)?.WinAscent ?? this.GetLineSpacing(style) * 4 / 5;

  /// <summary>The height of the cell below the baseline in design units.</summary>
  public int GetCellDescent(FontStyle style) => this.Face(style)?.WinDescent ?? this.GetLineSpacing(style) / 5;

  private OpenTypeFace? Face(FontStyle style) => OpenTypeFace.Of(this.Name, style);

  /// <summary>
  /// The distance between two baselines in design units: the font's own, or the line the running backend measures for
  /// the style, over its em.
  /// </summary>
  /// <remarks>Without a registered backend it is 1.2 em.</remarks>
  public int GetLineSpacing(FontStyle style) {
    if (this.Face(style) is { } face)
      return face.LineSpacing;

    // A large size keeps the backend's whole-pixel line from rounding the ratio.
    var font = new Font(this.Name, 72f, style);
    var line = font.GetHeight();
    return (int)Math.Round(line / (72f * 96f / 72f) * Em);
  }

  /// <summary>The name, so the toolkit's <c>Font(string, …)</c> constructors take a family.</summary>
  public static implicit operator string(FontFamily family) => family?.Name ?? throw new ArgumentNullException(nameof(family));

  /// <summary>Does nothing: a family holds no native resource.</summary>
  public void Dispose() { }

  /// <inheritdoc/>
  public bool Equals(FontFamily? other) => other is not null && string.Equals(this.Name, other.Name, StringComparison.OrdinalIgnoreCase);

  /// <inheritdoc/>
  public override bool Equals(object? obj) => obj is FontFamily other && this.Equals(other);

  /// <inheritdoc/>
  public override int GetHashCode() => StringComparer.OrdinalIgnoreCase.GetHashCode(this.Name);

  /// <summary>As GDI+ writes it: <c>[FontFamily: Name=…]</c>.</summary>
  public override string ToString() => $"[FontFamily: Name={this.Name}]";

  private static string GenericName(GenericFontFamilies family) => family switch {
    GenericFontFamilies.Serif => OperatingSystem.IsWindows() ? "Times New Roman" : OperatingSystem.IsMacOS() ? "Times" : "Serif",
    GenericFontFamilies.Monospace => OperatingSystem.IsWindows() ? "Courier New" : OperatingSystem.IsMacOS() ? "Courier" : "Monospace",
    _ => OperatingSystem.IsWindows() ? "Microsoft Sans Serif" : OperatingSystem.IsMacOS() ? "Helvetica" : "Sans",
  };
}
