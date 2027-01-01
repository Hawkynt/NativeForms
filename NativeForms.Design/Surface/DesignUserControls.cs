namespace Hawkynt.NativeForms.Design;

/// <summary>
/// The designer files of a project's user controls, so a <see cref="DesignScene"/> shows a user control
/// on another form as its own design (its <c>InitializeComponent</c> replayed inside its bounds) instead
/// of an empty box. Each file is read when a scene first needs it and read again once it changed on disk.
/// Nothing of the user's code runs.
/// </summary>
/// <example>
/// <code>
/// var project = ProjectCatalog.Read("App/App.csproj");
/// var surface = new DesignSurface(history, DesignerCatalog.Combine(ToolkitCatalog.Catalog, project.Catalog)) {
///   UserControls = new DesignUserControls(project.UserControlFiles),
/// };
/// </code>
/// </example>
/// <param name="files">The full type name of each user control and the path of its <c>.Designer.cs</c>.</param>
public sealed class DesignUserControls(IReadOnlyDictionary<string, string> files) {
  private readonly Dictionary<string, (DateTime Written, long Length, (DesignConstants? Read, int Version) Values, DesignDocument? Document)> _read = new(StringComparer.OrdinalIgnoreCase);

  /// <summary>The full type name of each user control and the path of its <c>.Designer.cs</c>.</summary>
  public IReadOnlyDictionary<string, string> Files { get; } = files ?? throw new ArgumentNullException(nameof(files));

  /// <summary>The project's named constants the designs refer to, or <see langword="null"/>; a surface shows them with those of its own document.</summary>
  public DesignConstants? Constants { get; set; }

  /// <summary>The design of a user control by its full type name; <see langword="null"/> when it has none or the file does not parse.</summary>
  public DesignDocument? Find(string typeName) {
    ArgumentNullException.ThrowIfNull(typeName);
    if (!this.Files.TryGetValue(typeName, out var path))
      return null;

    var (written, length) = Stamp(path);
    var values = (this.Constants, this.Constants?.Version ?? 0);
    if (_read.TryGetValue(path, out var known) && known.Written == written && known.Length == length && known.Values == values)
      return known.Document;

    DesignDocument? document = null;
    try {
      var parsed = DesignDocument.Parse(File.ReadAllText(path), rootType: "UserControl", constants: this.Constants);
      if (!parsed.HasErrors)
        document = parsed;
    } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
      // A file being written or gone shows as the plain user control until it can be read.
    }

    _read[path] = (written, length, values, document);
    return document;
  }

  /// <summary>The size a user control is designed at (its <c>ClientSize</c>, else <c>Size</c>); <see langword="null"/> when it has no design or states none.</summary>
  public System.Drawing.Size? SizeOf(string typeName) {
    if (this.Find(typeName) is not { } document)
      return null;

    foreach (var name in (ReadOnlySpan<string>)["ClientSize", "Size"])
      if (document.RootComponent.Properties.FirstOrDefault(p => p.Name == name) is { } property
          && DesignValueConverter.TryConvert(property.Value, typeof(System.Drawing.Size), null, out var value) && value is System.Drawing.Size size)
        return size;

    return null;
  }

  /// <summary>Whether a file read before changed on disk since: the scenes showing it are out of date.</summary>
  public bool HasChanges()
    => _read.Any(pair => Stamp(pair.Key) is var (written, length) && (written != pair.Value.Written || length != pair.Value.Length));

  /// <summary>The full name of a designed type: its namespace and name.</summary>
  internal static string FullName(DesignDocument document)
    => document.Header.Namespace.Length == 0 ? document.Header.Name : document.Header.Namespace + "." + document.Header.Name;

  private static (DateTime Written, long Length) Stamp(string path) {
    var info = new FileInfo(path);
    return info.Exists ? (info.LastWriteTimeUtc, info.Length) : (DateTime.MinValue, -1);
  }
}
