using System.Text;

namespace Hawkynt.NativeForms.Demo;

/// <summary>
/// One element of an accessibility tree as a platform's assistive-technology API reports it: the role in
/// the platform's own words, the name, a small set of stable states and the children in order.
/// </summary>
/// <remarks>
/// The readers (AT-SPI, UI Automation and an AXUIElement client, all in the test project) fill this from the platform side,
/// never from the toolkit's own objects, so a snapshot shows what a screen reader meets. States are limited to the ones
/// that do not depend on timing or window focus.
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
