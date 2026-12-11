using System.Text;

namespace Hawkynt.NativeForms.Demo;

/// <summary>
/// One element of an accessibility tree as a platform's assistive-technology API reports it: the role in
/// the platform's own words, the name, a small set of stable states and the children in order.
/// </summary>
/// <remarks>
/// The readers (AT-SPI and UI Automation in the test project, NSAccessibility in
/// <see cref="AccessibilityTree"/>) fill this from the platform side, never from the toolkit's own
/// objects, so a snapshot shows what a screen reader meets. States are limited to the ones that do not
/// depend on timing or window focus. It lives here because macOS reads its trees in this process (see
/// <see cref="AccessibilityTree"/>), and the tests read the text back with <see cref="Parse"/>.
/// </remarks>
internal sealed record AccessibleNode(string Role, string? Name, IReadOnlyList<string> States, IReadOnlyList<AccessibleNode> Children) {
  /// <summary>The snapshot text: one line per element, two spaces of indent per level.</summary>
  public string Format() {
    var builder = new StringBuilder();
    this.Append(builder, 0);
    return builder.ToString();
  }

  private void Append(StringBuilder builder, int depth) {
    builder.Append(' ', depth * 2).Append(this.Role);
    if (!string.IsNullOrEmpty(this.Name))
      builder.Append(" \"").Append(this.Name.Replace("\r", "\\r").Replace("\n", "\\n")).Append('"');

    if (this.States.Count > 0)
      builder.Append(" [").Append(string.Join(", ", this.States)).Append(']');

    builder.Append('\n');
    foreach (var child in this.Children)
      child.Append(builder, depth + 1);
  }

  /// <summary>Reads back what <see cref="Format"/> wrote.</summary>
  public static AccessibleNode? Parse(string text) {
    var stack = new List<(int Depth, AccessibleNode Node)>();
    AccessibleNode? root = null;
    foreach (var raw in text.Replace("\r\n", "\n").Split('\n')) {
      if (raw.Trim().Length == 0)
        continue;

      var depth = (raw.Length - raw.TrimStart(' ').Length) / 2;
      var line = raw.Trim();
      var states = new List<string>();
      var open = line.LastIndexOf(" [", StringComparison.Ordinal);
      if (line.EndsWith(']') && open >= 0 && !line[open..].Contains('"')) {
        states.AddRange(line[(open + 2)..^1].Split(", "));
        line = line[..open];
      }

      string? name = null;
      var quote = line.IndexOf(" \"", StringComparison.Ordinal);
      if (quote >= 0 && line.EndsWith('"')) {
        name = line[(quote + 2)..^1].Replace("\\n", "\n").Replace("\\r", "\r");
        line = line[..quote];
      }

      var node = new AccessibleNode(line, name, states, new List<AccessibleNode>());
      while (stack.Count > 0 && stack[^1].Depth >= depth)
        stack.RemoveAt(stack.Count - 1);

      if (stack.Count == 0)
        root ??= node;
      else
        ((List<AccessibleNode>)stack[^1].Node.Children).Add(node);

      stack.Add((depth, node));
    }

    return root;
  }

  /// <summary>The first element, in document order, whose name is <paramref name="name"/>.</summary>
  public AccessibleNode? Find(string name) {
    if (this.Name == name)
      return this;

    foreach (var child in this.Children)
      if (child.Find(name) is { } found)
        return found;

    return null;
  }

  /// <summary>The element whose direct child is the first element named <paramref name="name"/>.</summary>
  public AccessibleNode? ParentOf(string name) {
    foreach (var child in this.Children)
      if (child.Name == name)
        return this;

    foreach (var child in this.Children)
      if (child.ParentOf(name) is { } found)
        return found;

    return null;
  }

  /// <summary>Every element of the subtree, this one first.</summary>
  public IEnumerable<AccessibleNode> Descendants() {
    yield return this;
    foreach (var child in this.Children)
      foreach (var node in child.Descendants())
        yield return node;
  }
}
