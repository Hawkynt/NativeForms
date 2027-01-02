using System.Globalization;
using System.Text.RegularExpressions;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// One resource base name and its cultures: <c>Strings.resx</c> (neutral), <c>Strings.de.resx</c>,
/// <c>Strings.fr-CA.resx</c>. The SDK compiles each culture file into a satellite assembly
/// (<c>de/App.resources.dll</c>) by itself, since <c>.resx</c> files are <c>EmbeddedResource</c> items and
/// the culture comes from the file name.
/// </summary>
/// <param name="Directory">The folder of the files.</param>
/// <param name="BaseName">The base name (<c>Strings</c>, <c>MainForm</c>).</param>
/// <param name="NeutralPath">The neutral file, or <see langword="null"/> when only culture files exist.</param>
/// <param name="Cultures">Culture name to file, ordered by culture name.</param>
public sealed record ResxCultureSet(string Directory, string BaseName, string? NeutralPath, IReadOnlyDictionary<string, string> Cultures) {
  private static readonly Regex _CultureName = new("^[A-Za-z]{2,3}(-[A-Za-z]{4})?(-([A-Za-z]{2}|[0-9]{3}))?(-([A-Za-z0-9]{5,8}|[0-9][A-Za-z0-9]{3}))*$", RegexOptions.CultureInvariant);

  /// <summary>The path a culture's file has, whether it exists or not (<see langword="null"/> or empty: the neutral file).</summary>
  public string PathOf(string? culture)
    => System.IO.Path.Combine(this.Directory, string.IsNullOrEmpty(culture) ? this.BaseName + ".resx" : $"{this.BaseName}.{culture}.resx");

  /// <summary>
  /// Groups the <c>.resx</c> files of a folder by base name.
  /// </summary>
  /// <param name="directory">The folder; subfolders are not searched.</param>
  public static IReadOnlyList<ResxCultureSet> Discover(string directory) {
    ArgumentNullException.ThrowIfNull(directory);
    var groups = new SortedDictionary<string, (string? Neutral, SortedDictionary<string, string> Cultures)>(StringComparer.OrdinalIgnoreCase);
    foreach (var path in System.IO.Directory.EnumerateFiles(directory, "*.resx")) {
      var (baseName, culture) = Split(System.IO.Path.GetFileName(path));
      if (!groups.TryGetValue(baseName, out var group))
        group = (null, new(StringComparer.OrdinalIgnoreCase));

      if (culture is null)
        group.Neutral = path;
      else
        group.Cultures[culture] = path;

      groups[baseName] = group;
    }

    var sets = new List<ResxCultureSet>(groups.Count);
    foreach (var (baseName, group) in groups)
      sets.Add(new(directory, baseName, group.Neutral, group.Cultures));

    return sets;
  }

  /// <summary>
  /// The set a file belongs to: its base name and every culture file next to it.
  /// </summary>
  /// <param name="path">Any file of the set, neutral or not.</param>
  public static ResxCultureSet Of(string path) {
    ArgumentNullException.ThrowIfNull(path);
    var directory = System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(path))!;
    var (baseName, _) = Split(System.IO.Path.GetFileName(path));
    foreach (var set in Discover(directory))
      if (string.Equals(set.BaseName, baseName, StringComparison.OrdinalIgnoreCase))
        return set;

    return new(directory, baseName, null, new Dictionary<string, string>());
  }

  /// <summary>
  /// Splits a file name into base name and culture as MSBuild's <c>AssignCulture</c> does:
  /// <c>Strings.de.resx</c> is (<c>Strings</c>, <c>de</c>), <c>Main.Designer.resx</c> is (<c>Main.Designer</c>,
  /// <see langword="null"/>).
  /// </summary>
  public static (string BaseName, string? Culture) Split(string fileName) {
    ArgumentNullException.ThrowIfNull(fileName);
    var name = fileName.EndsWith(".resx", StringComparison.OrdinalIgnoreCase) ? fileName[..^5] : fileName;
    var dot = name.LastIndexOf('.');
    if (dot <= 0)
      return (name, null);

    var culture = name[(dot + 1)..];
    return IsCultureName(culture) ? (name[..dot], culture) : (name, null);
  }

  /// <summary>
  /// Whether a name is a culture name. Where the runtime has culture data, the culture has to exist;
  /// under <c>InvariantGlobalization</c> the name has to be a well-formed BCP 47 tag.
  /// </summary>
  public static bool IsCultureName(string name) {
    if (!_CultureName.IsMatch(name))
      return false;

    if (IsInvariantGlobalization)
      return true;

    try {
      return CultureInfo.GetCultureInfo(name, predefinedOnly: true).Name.Length > 0;
    } catch (CultureNotFoundException) {
      return false;
    }
  }

  private static bool IsInvariantGlobalization
    => AppContext.TryGetSwitch("System.Globalization.Invariant", out var invariant) && invariant;
}
