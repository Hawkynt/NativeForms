using System.Globalization;

namespace Hawkynt.NativeForms.Design;

internal sealed partial class XamlResources {
  /// <summary>The first resource of each kind that no value was made of, by file, and how many there are.</summary>
  private readonly Dictionary<(string File, string Kind), (int Line, int Count)> _left = [];
  private readonly HashSet<XamlObject> _known = new(ReferenceEqualityComparer.Instance);
  private readonly Dictionary<string, (string File, int Line)> _dynamic = new(StringComparer.Ordinal);
  private int _styleTotal;

  /// <summary>The dictionary files something took a resource from or could have.</summary>
  internal bool IsMerged(string file) => _documents.GetValueOrDefault(file.Replace('\\', '/')) is not null;

  /// <summary>The resources of the project that a <c>DynamicResource</c> names, so that code could replace them.</summary>
  internal bool IsDynamic(string key) => _dynamic.ContainsKey(key);

  /// <summary>Counts a resource, once for however many files merge its dictionary.</summary>
  private void Count(XamlObject node, string file) {
    if (!_known.Add(node))
      return;
    if (node.Type.Name == "Style")
      ++_styleTotal;
    else if (!IsValue(node)) {
      var (line, count) = _left.GetValueOrDefault((file, node.Type.Name), (node.Position.Line, 0));
      _left[(file, node.Type.Name)] = (line, count + 1);
    }
  }

  private static bool IsValue(XamlObject node) => node.Type.Name is "ResourceDictionary" or "Color" || SolidColour(node) is not null || PlainText(node) is not null;

  /// <summary>Reports what no element could take, after the last view.</summary>
  /// <param name="isWpf">Whether the table of WPF knows the types and members.</param>
  /// <returns>What became of the styles; <see langword="null"/> without any.</returns>
  internal string? Finish(bool isWpf) {
    foreach (var (own, read) in _reports)
      foreach (var item in own.Items.Skip(read))
        report.Add(item);

    foreach (var ((file, kind), (line, count)) in _left)
      this.Report(file, line, kind, $"{(count > 1 ? string.Create(CultureInfo.InvariantCulture, $"{count} resources of this kind, the first one here. ") : "")}{(isWpf ? WpfMapping.Default.WhyNot(kind) : null) ?? "Not converted."} Review them in the original file.");

    foreach (var setter in _setters.Where(static s => s.Missed.Count > 0)) {
      var kinds = setter.Missed.ToArray();
      var (dot, owner) = (setter.Member.LastIndexOf('.'), kinds[0]);
      var reason = !isWpf ? null : dot > 0 ? WpfMapping.Default.Reason(setter.Member[..dot], setter.Member[(dot + 1)..]) : WpfMapping.Default.ReasonOn(owner, setter.Member);
      var area = isWpf ? $" (#{WpfMapping.Default.AreaOf(owner, setter.Member[(dot + 1)..]).Issue})" : "";
      this.Report(setter.Style.File, setter.Node.Position.Line, "Setter " + setter.Member,
        reason is not null ? $"Left out: {reason}" : $"Not converted for {string.Join(", ", kinds)}{area}. {(setter.Written?.Value switch {
          XamlText text => $"Review the value {text.Text}.",
          XamlObject { Form: XamlForm.Extension } extension => $"Recreate the binding, resource or expression {extension.Source}.",
          _ => "Review it in the original style.",
        })}", reason is not null ? MigrationOutcome.Adjusted : MigrationOutcome.NeedsAttention);
    }

    if (_styleTotal == 0)
      return null;

    var unused = _styleTotal - _styles.Count;
    if (_styles.Count == 0)
      return $"No converted element has {(unused == 1 ? "the style" : $"one of the {Many(unused, "style")}")} of the project. See the original files.";
    return $"{Many(_styles.Count, "style")} became plain values on {Many(this.StyledCount, "element")}: a change to one is a change to each of these elements.{(unused > 0 ? $" {Many(unused, "other style")} no converted element has; {(unused == 1 ? "it stays" : "they stay")} in the original files." : "")}";

    static string Many(int count, string what) => string.Create(CultureInfo.InvariantCulture, $"{count} {what}{(count == 1 ? "" : "s")}");
  }
}
