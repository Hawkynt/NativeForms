using System.Globalization;
using System.Text;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// How often the sample projects of Microsoft use each element, extension and member: which gaps of the import count most.
/// <c>WpfSamples.txt</c> has the counts and the commits they are of; nothing of the samples themselves is here.
/// </summary>
internal sealed record WpfSamples(IReadOnlyList<WpfSamples.Source> Sources, IReadOnlyList<WpfSamples.Row> Rows) {
  /// <summary>A repository.</summary>
  internal sealed record Source(string Dialect, string Repository, string Commit, int Files);

  /// <summary>What is used, how often and in how many files.</summary>
  /// <param name="Kind"><c>element</c>, <c>extension</c> or <c>member</c>.</param>
  internal sealed record Row(string Dialect, string Kind, string Name, int Uses, int Files);

  private static readonly (string Folder, string Repository, XamlDialect Dialect)[] _repositories = [
    ("wpf", "microsoft/WPF-Samples", XamlDialect.Wpf),
    ("winui", "microsoft/WinUI-Gallery", XamlDialect.WinUI),
    ("uwp", "microsoft/Windows-universal-samples", XamlDialect.WinUI),
    ("maui", "dotnet/maui-samples", XamlDialect.Maui),
    ("xf", "xamarin/xamarin-forms-samples", XamlDialect.Maui),
  ];

  /// <summary>Counts the clones in a folder, each in a subfolder: <c>wpf</c>, <c>winui</c>, <c>uwp</c>, <c>maui</c> and <c>xf</c>.</summary>
  internal static WpfSamples Count(string folder, Func<string, string> commitOf) {
    var sources = new List<Source>();
    var uses = new Dictionary<(string Dialect, string Kind, string Name), (int Uses, int Files)>();
    foreach (var (name, repository, dialect) in _repositories) {
      var root = Path.Combine(folder, name);
      var files = Directory.EnumerateFiles(root, "*.xaml", SearchOption.AllDirectories).ToArray();
      sources.Add(new(dialect.Name, repository, commitOf(root), files.Length));
      foreach (var file in files) {
        var seen = new HashSet<(string, string, string)>();
        if (XamlDocument.Read(new StringReader(SourceEncoding.Decode(File.ReadAllBytes(file), 1252, xml: true).Text), file, new(), dialect) is { Root: { } start } document && document.Dialect == dialect)
          Walk(start);

        void Walk(XamlObject target) {
          var isLanguage = XamlDialect.IsLanguage(target.Type.Namespace);
          if (target.Form != XamlForm.Implicit && (isLanguage || dialect.Find(target.Type) is not null))
            Add(target.Form == XamlForm.Extension ? "extension" : "element", (isLanguage ? "x:" : "") + target.Type.Name);
          foreach (var member in target.Members) {
            if (dialect == XamlDialect.Wpf && target.Form == XamlForm.Element && !member.IsContent && OwnerOf(target, member) is { } owner)
              Add("member", $"{owner}.{member.Name}");
            foreach (var value in member.Values.OfType<XamlObject>())
              Walk(value);
          }
        }

        void Add(string kind, string item) {
          var key = (dialect.Name, kind, item);
          var (count, among) = uses.GetValueOrDefault(key);
          uses[key] = (count + 1, among + (seen.Add(key) ? 1 : 0));
        }
      }
    }

    return new(sources, [.. uses.Select(static u => new Row(u.Key.Dialect, u.Key.Kind, u.Key.Name, u.Value.Uses, u.Value.Files))
      .OrderBy(static r => r.Dialect, StringComparer.Ordinal).ThenBy(static r => r.Kind, StringComparer.Ordinal).ThenByDescending(static r => r.Files).ThenByDescending(static r => r.Uses).ThenBy(static r => r.Name, StringComparer.Ordinal)]);
  }

  /// <summary>The type that declares a member, as the document lists it.</summary>
  private static string? OwnerOf(XamlObject target, XamlMember member) => member.Kind switch {
    XamlMemberKind.Directive => null,
    XamlMemberKind.Attached => WpfReference.Instance.Find(member.Owner!.Name) is { } owner ? Declaring(owner, member.Name) : null,
    _ => WpfReference.Instance.Find(target.Type.Name) is { } type ? Declaring(type, member.Name) : null,
  };

  private static string? Declaring(WpfReference.Type type, string member)
    => type.Bases.Select(WpfReference.Instance.Find).FirstOrDefault(t => t?.Members.Any(m => m.Name == member) == true)?.Name;

  internal string Write() {
    var text = new StringBuilder("""
      # What the XAML of these repositories uses, for the ranking in docs/wpf-import.md (#480).
      # Counted by WpfMappingTests with NATIVEFORMS_XAML_SAMPLES=<folder of the clones>.
      # source <dialect> <repository> <commit> <files>, then <dialect> <kind> <name> <uses> <files>

      """);
    foreach (var source in this.Sources)
      text.Append(CultureInfo.InvariantCulture, $"source {source.Dialect} {source.Repository} {source.Commit} {source.Files}\n");
    foreach (var row in this.Rows)
      text.Append(CultureInfo.InvariantCulture, $"{row.Dialect} {row.Kind} {row.Name} {row.Uses} {row.Files}\n");
    return text.ToString();
  }

  internal static WpfSamples Read(string text) {
    var parts = text.ReplaceLineEndings("\n").Split('\n').Where(static l => l.Length > 0 && l[0] != '#').Select(static l => l.Split(' ')).ToLookup(static p => p[0] == "source");
    return new([.. parts[true].Select(static p => new Source(p[1], p[2], p[3], int.Parse(p[4], CultureInfo.InvariantCulture)))],
      [.. parts[false].Select(static p => new Row(p[0], p[1], p[2], int.Parse(p[3], CultureInfo.InvariantCulture), int.Parse(p[4], CultureInfo.InvariantCulture)))]);
  }
}
