namespace Hawkynt.NativeForms.Design;

internal sealed partial class ProjectConversion {
  private const string BehaviorFile = "WindowsFormsBehavior.cs";

  /// <summary>The last released toolkit without <c>Application.SetDefaultControlBehavior</c>.</summary>
  private static readonly Version _withoutBehavior = new(1, 0, 0, 692);

  /// <summary>
  /// Asks for the event behaviour of Windows Forms (#1177). A module initializer runs before the first type of its
  /// assembly is used, so it covers a class library and a user control without a <c>Main</c>, too.
  /// </summary>
  private const string Behavior = """
    using System.Runtime.CompilerServices;

    internal static class WindowsFormsBehavior {
      /// <summary>Lets the controls raise their events as in Windows Forms, unless the application sets Application.ControlBehavior itself.</summary>
    #pragma warning disable CA2255 // a class library needs it as well: its controls can be the first ones used
      [ModuleInitializer]
    #pragma warning restore CA2255
      internal static void Apply()
        => global::Hawkynt.NativeForms.Application.SetDefaultControlBehavior(global::Hawkynt.NativeForms.ControlBehavior.WindowsForms);
    }

    """;

  /// <summary>Adds <see cref="Behavior"/> to a project whose converted sources use the toolkit.</summary>
  private void AddBehavior(IEnumerable<string> converted) {
    if (!converted.Any(c => c.Contains("Hawkynt.NativeForms", StringComparison.Ordinal)))
      return;

    var toolkit = this.ToolkitVersion("Hawkynt.NativeForms");
    if (Version.TryParse(toolkit, out var version) && version <= _withoutBehavior) {
      this.Change(_xml, BehaviorFile, "Left out: Hawkynt.NativeForms " + toolkit + " has no Application.ControlBehavior, so the controls raise the events of changes made in code as the toolkit does, not as Windows Forms does. Import with a later toolkit version, or call Application.SetDefaultControlBehavior once the project references one.");
      return;
    }

    var path = Path.Combine(_folder, BehaviorFile);
    if (!File.Exists(path))
      this.WriteSource(path, Behavior);
    else if (File.ReadAllText(path) != Behavior) {
      this.Review(_xml, BehaviorFile, "Left out: the project has a file of that name. Call Application.SetDefaultControlBehavior(ControlBehavior.WindowsForms) from a module initializer for the events of Windows Forms.");
      return;
    } else if (this.ExplicitSources) // written for another project of the folder
      _items.Add(new System.Xml.Linq.XElement("Compile", new System.Xml.Linq.XAttribute("Include", BehaviorFile)));
    this.Change(_xml, BehaviorFile, "Added: Application.ControlBehavior = WindowsForms, so that the controls raise their events as in Windows Forms, for the whole application. Remove the file for the toolkit's own behaviour.");
  }
}
