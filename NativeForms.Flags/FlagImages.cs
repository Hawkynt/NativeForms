namespace Hawkynt.NativeForms.Flags;

/// <summary>
/// Country and region flags as pre-rendered PNG images at 16, 24 and 32 pixels, keyed by lower-case
/// region code (<c>de</c>, <c>us</c>, <c>gb-sct</c>, <c>eu</c>). Each image is square: the 4:3 flag is centred
/// with transparent bands above and below, so it lines up with square icons in lists and menus.
/// </summary>
/// <remarks>
/// The images are rendered from <see href="https://github.com/lipis/flag-icons">flag-icons</see> (MIT; the
/// licence ships in the package as <c>LICENSE-flag-icons.txt</c>). They are embedded resources read by
/// name, so the package needs no reflection and survives trimming and NativeAOT.
/// </remarks>
/// <example>
/// <code>
/// var picker = new CulturePicker { Flags = FlagImages.CreateImageList() };
/// </code>
/// </example>
public static class FlagImages {
  private const string _Prefix = "flags.";

  /// <summary>The pixel sizes each flag is rendered at.</summary>
  public static IReadOnlyList<int> Sizes { get; } = [16, 24, 32];

  /// <summary>Every region with a flag, lower-case and sorted.</summary>
  public static IReadOnlyList<string> Regions => _regions ??= LoadRegions();

  private static string[]? _regions;

  private static string[] LoadRegions() {
    var names = typeof(FlagImages).Assembly.GetManifestResourceNames();
    var prefix = _Prefix + "16.";
    var regions = new List<string>();
    foreach (var name in names)
      if (name.StartsWith(prefix, StringComparison.Ordinal) && name.EndsWith(".png", StringComparison.Ordinal))
        regions.Add(name[prefix.Length..^4]);

    regions.Sort(StringComparer.Ordinal);
    return [.. regions];
  }

  /// <summary>The PNG bytes of one flag, or <see langword="null"/> when there is no flag for the region or size.</summary>
  /// <param name="region">The region code, any case (<c>DE</c> and <c>de</c> alike).</param>
  /// <param name="size">16, 24 or 32.</param>
  public static byte[]? GetPng(string region, int size) {
    ArgumentNullException.ThrowIfNull(region);
    using var stream = typeof(FlagImages).Assembly.GetManifestResourceStream($"{_Prefix}{size}.{region.ToLowerInvariant()}.png");
    if (stream is null)
      return null;

    var bytes = new byte[stream.Length];
    stream.ReadExactly(bytes);
    return bytes;
  }

  /// <summary>
  /// An <see cref="ImageList"/> of 16-pixel flags for every region, keyed by region code, with the 24 and
  /// 32-pixel renderings attached as the 150 % and 200 % variants, so a control at those scales draws a
  /// sharp flag instead of a stretched one.
  /// </summary>
  public static ImageList CreateImageList() => CreateImageList(Regions);

  /// <summary>An <see cref="ImageList"/> as <see cref="CreateImageList()"/>, holding only the given regions;
  /// codes without a flag are skipped.</summary>
  public static ImageList CreateImageList(IEnumerable<string> regions) {
    ArgumentNullException.ThrowIfNull(regions);
    var list = new ImageList(16);
    foreach (var region in regions) {
      var key = region.ToLowerInvariant();
      if (list.IndexOfKey(key) >= 0 || GetPng(key, 16) is not { } base16)
        continue;

      list.AddPng(key, base16, 1.0);
      if (GetPng(key, 24) is { } png24)
        list.AddPng(key, png24, 1.5);

      if (GetPng(key, 32) is { } png32)
        list.AddPng(key, png32, 2.0);
    }

    return list;
  }
}
