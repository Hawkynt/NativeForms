namespace Hawkynt.NativeForms.Design;

/// <summary>
/// The versions of the toolkit's packages a converted project references (#1185). A release stamps every package's version
/// into its project file before packing, and the build compiles those of the whole set in (<c>_Build</c>, written by
/// NativeForms.Design.csproj): the importer that ships with a release references the packages of that release. A build from
/// a checkout has no stamped versions and references <see cref="LastReleased"/>.
/// </summary>
internal sealed partial class ToolkitPackages {
  /// <summary>
  /// The last released set (2026-12-30), for builds from a checkout only; the one place that holds it. A package without a line was
  /// never released. <c>dotnet test NativeForms.Design.Tests --filter TestCategory=NuGet</c> compares it with nuget.org.
  /// </summary>
  internal static IReadOnlyDictionary<string, string> LastReleased { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) {
    ["Hawkynt.NativeForms"] = "1.0.0.692",
    ["Hawkynt.NativeForms.Backends.Windows"] = "1.0.0.185",
    ["Hawkynt.NativeForms.Backends.Gtk"] = "1.0.0.185",
    ["Hawkynt.NativeForms.Backends.MacOS"] = "1.0.0.187",
    ["Hawkynt.NativeForms.WinForms"] = "1.0.0.94",
    ["Hawkynt.NativeForms.Charting"] = "1.0.0.20",
    ["Hawkynt.NativeForms.Diagrams"] = "1.0.0.6",
    ["Hawkynt.NativeForms.FastColoredTextBox"] = "1.0.0.3",
  };

  /// <summary>The packages this build was made with.</summary>
  internal static ToolkitPackages Current { get; } = new(_Build);

  private readonly Dictionary<string, string> _built;
  private readonly IReadOnlyDictionary<string, string> _released;
  private readonly bool _stamped;

  /// <param name="built"><c>id=version</c> of every package of the set, separated by spaces.</param>
  /// <param name="released">The last released set; <see cref="LastReleased"/> when left out.</param>
  internal ToolkitPackages(string built, IReadOnlyDictionary<string, string>? released = null) {
    _released = released ?? LastReleased;
    _built = built.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(static p => p.Split('='))
      .ToDictionary(static p => p[0], static p => p[1], StringComparer.OrdinalIgnoreCase);
    // version.pl appends the build number as the fourth part, to all of them or to none.
    _stamped = _built.Count > 0 && _built.Values.All(static v => Version.TryParse(v, out var version) && version.Revision >= 0);
  }

  /// <summary>The versions the project files declared when this importer was built, by package id.</summary>
  internal IReadOnlyDictionary<string, string> Built => _built;

  /// <summary>The version to reference, and whether nuget.org has none of the package yet.</summary>
  /// <exception cref="KeyNotFoundException">The set has no such package.</exception>
  internal (string Version, bool Unreleased) Find(string id) {
    var built = _built[id];
    return _stamped ? (built, false) : _released.TryGetValue(id, out var released) ? (released, false) : (built, true);
  }
}
