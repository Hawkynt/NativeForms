using Microsoft.CodeAnalysis;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// A third-party control the toolkit ships as a port of its own (#755, docs/PRD.md §7.11): a mapping file names its
/// package in <c>port</c>. The application keeps every name it wrote; its code is bound against the original's public
/// API, which says where WinForms types go in and come out, and checked against the port.
/// </summary>
/// <param name="Package">The port's package id.</param>
/// <param name="Control">The full name of its main type: sources that declare it bring the original themselves (#1018).</param>
/// <param name="ApiResource">The embedded declarations of the original's public API.</param>
/// <param name="Reference">The port's assembly.</param>
internal sealed record WinFormsPort(string Package, string Control, string ApiResource, MetadataReference Reference) {
  /// <summary>The ports the toolkit ships.</summary>
  internal static readonly IReadOnlyList<WinFormsPort> All = [
    new("Hawkynt.NativeForms.FastColoredTextBox", "FastColoredTextBoxNS.FastColoredTextBox", "FastColoredTextBox.api.txt",
      MetadataReference.CreateFromFile(typeof(FastColoredTextBoxNS.FastColoredTextBox).Assembly.Location)),
  ];

  private readonly Lazy<string> _api = new(() => Read(ApiResource));

  /// <summary>The namespace of the port's types, the original's.</summary>
  internal string Namespace => this.Control[..this.Control.LastIndexOf('.')];

  /// <summary>The original's public API as C# declarations without bodies, over WinForms types.</summary>
  internal string Api => _api.Value;

  /// <summary>The port with this package id, or <see langword="null"/>.</summary>
  internal static WinFormsPort? Find(string? package) => All.FirstOrDefault(p => p.Package == package);

  /// <summary>
  /// The ports of the suites that apply to these sources: the sources name the suite's namespace and do not declare its
  /// control themselves.
  /// </summary>
  internal static List<WinFormsPort> Used(WinFormsMapping mapping, IReadOnlySet<string> declared, IReadOnlyCollection<string> sources)
    => [.. mapping.Suites.Select(s => s.Port is { } package && Find(package) is { } port && mapping.FindSuite(port.Namespace) == s ? port : null).OfType<WinFormsPort>()
      .Where(p => p.IsUsed(declared, sources))];

  /// <summary>Whether the sources name the port's namespace and take the control from a package.</summary>
  internal bool IsUsed(IReadOnlySet<string> declared, IEnumerable<string> sources)
    => !declared.Contains(this.Control) && sources.Any(s => s.Contains(this.Namespace, StringComparison.Ordinal));

  private static string Read(string resource) {
    using var stream = typeof(WinFormsPort).Assembly.GetManifestResourceStream(resource) ?? throw new InvalidOperationException($"The embedded declarations '{resource}' are missing.");
    using var reader = new StreamReader(stream);
    return reader.ReadToEnd();
  }
}
