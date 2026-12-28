using System.Xml.Linq;

namespace Hawkynt.NativeForms.Design;

// Pre- and post-build events (#1030). An SDK project evaluates the PostBuildEvent property before $(TargetDir) has a
// value, and the commands are the Windows command prompt's: a target runs them, on Windows.
internal sealed partial class ProjectConversion {
  private void ConvertBuildEvents() {
    foreach (var element in _xml.Descendants().Where(e => e.Name.LocalName is "PreBuildEvent" or "PostBuildEvent" && e.Parent?.Name.LocalName == "PropertyGroup").ToList()) {
      var command = element.Value.Trim();
      if (command.Length == 0)
        continue;

      var hook = element.Name.LocalName;
      var name = hook[..^"Event".Length];
      for (var i = 2; _xml.Elements("Target").Any(t => string.Equals((string?)t.Attribute("Name"), name, StringComparison.OrdinalIgnoreCase)); ++i)
        name = FormattableString.Invariant($"{hook[..^"Event".Length]}{i}");

      var condition = "'$(OS)' == 'Windows_NT'" + string.Concat(new[] { element.Parent, element }
        .Select(e => (string?)e!.Attribute("Condition")).Where(c => !string.IsNullOrWhiteSpace(c)).Select(c => $" And ({c})"));
      this.Change(element, hook, "Its commands are written for the Windows command prompt: a build target runs them on Windows only. Add the commands of the other systems' shell if their build needs them.",
        MigrationOutcome.NeedsAttention);
      _xml.Add(new XElement("Target", new XAttribute("Name", name), new XAttribute(hook == "PreBuildEvent" ? "BeforeTargets" : "AfterTargets", hook),
        new XAttribute("Condition", condition), new XElement("Exec", new XAttribute("Command", command))));
      element.Remove();
    }
  }
}
