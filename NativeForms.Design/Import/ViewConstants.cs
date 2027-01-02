using System.Globalization;
using System.Text;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// The named resources of a converted project as one class of constants (#1192), so that a colour many elements have stays
/// one place to edit. A constant has the value as the views need it: a font size in points, a caption with its mnemonic.
/// </summary>
/// <param name="ns">The namespace of the class.</param>
/// <param name="name">Its name.</param>
internal sealed class ViewConstants(string ns, string name) {
  /// <param name="Name">Its name in the class.</param>
  /// <param name="Type">Its type.</param>
  /// <param name="Value">Its value as code, without the names of others.</param>
  /// <param name="Code">The value as it is written: another constant where the resource refers to one.</param>
  /// <param name="Origin">The resource.</param>
  private sealed record Constant(string Name, string Type, string Value, string Code, XamlResource Origin);

  /// <summary>Names that would hide a type the class uses or a member every class has.</summary>
  private static readonly string[] _taken = ["Color", "Padding", "System", "Hawkynt", "Equals", "ReferenceEquals", "GetHashCode", "GetType", "ToString", "MemberwiseClone", "Finalize"];

  private readonly List<Constant> _constants = [];
  private readonly Dictionary<XamlObject, (XamlResource Origin, string Where, int Count)> _plain = new(ReferenceEqualityComparer.Instance);

  internal string Name => name;
  internal string Namespace => ns;
  internal bool Any => _constants.Count > 0;

  /// <summary>How many resources have a constant.</summary>
  internal int Count => _constants.Select(static c => c.Origin.Node).Distinct(ReferenceEqualityComparer.Instance).Count();

  /// <summary>The key of a resource, when it is a name.</summary>
  internal static string? KeyOf(XamlResource resource) => resource.Node.Directive("Key")?.Text is { } key && key.Any(char.IsLetterOrDigit) ? key : null;

  /// <summary>The constant for a value an element takes from a resource.</summary>
  /// <param name="from">The resource it names, and those this one refers to in turn.</param>
  /// <param name="type">The type of the value.</param>
  /// <param name="value">The value as code.</param>
  /// <param name="view">The namespace of the view it is for.</param>
  /// <returns>How the view writes it.</returns>
  internal string Use(IReadOnlyList<XamlResource> from, string type, string value, string view) {
    Constant? constant = null;
    for (var i = from.Count; --i >= 0;)
      constant = this.Declare(from[i], type, value, constant?.Name ?? value);

    var isInside = view == ns || view.StartsWith(ns + ".", StringComparison.Ordinal);
    return $"{(isInside ? "" : $"global::{ns}.")}{name}.{constant!.Name}";
  }

  private Constant Declare(XamlResource origin, string type, string value, string code) {
    if (_constants.Find(c => ReferenceEquals(c.Origin.Node, origin.Node) && c.Type == type && c.Value == value) is { } known)
      return known;

    var own = NameOf(KeyOf(origin)!);
    var unique = own;
    for (var i = 2; unique == name || _taken.Contains(unique) || _constants.Exists(c => c.Name == unique); ++i)
      unique = own + i.ToString(CultureInfo.InvariantCulture);
    var constant = new Constant(unique, type, value, code, origin);
    _constants.Add(constant);
    return constant;
  }

  /// <summary><c>AccentBrush</c> for <c>accent.brush</c>.</summary>
  internal static string NameOf(string key) {
    var result = new StringBuilder(key.Length);
    var starts = true;
    foreach (var c in key)
      if (!char.IsLetterOrDigit(c) && c != '_')
        starts = true;
      else {
        result.Append(starts ? char.ToUpperInvariant(c) : c);
        starts = false;
      }

    return char.IsDigit(result[0]) ? "_" + result : result.ToString();
  }

  /// <summary>Notes that a view has the value of a resource and not its constant.</summary>
  internal void WrittenOut(XamlResource origin, string member, string file, int line) {
    var (_, where, count) = _plain.GetValueOrDefault(origin.Node, (origin, $"{member} in {file}:{line.ToString(CultureInfo.InvariantCulture)}", 0));
    _plain[origin.Node] = (origin, where, count + 1);
  }

  /// <summary>The constant of the resource with a key, for the report; <see langword="null"/> without one.</summary>
  internal string? Find(string key) => _constants.Find(c => KeyOf(c.Origin) == key) is { } constant ? $"{name}.{constant.Name}" : null;

  /// <summary>Reports the resources whose value is somewhere without its name.</summary>
  internal void Report(MigrationReport report) {
    foreach (var (origin, where, count) in _plain.Values)
      report.Add(new(origin.File.Replace('/', Path.DirectorySeparatorChar), origin.Node.Position.Line, KeyOf(origin)!, MigrationOutcome.Adjusted,
        $"{(count == 1 ? $"{where} has" : string.Create(CultureInfo.InvariantCulture, $"{count} members, {where} first, have"))} the value of this resource written out, as it is converted or computed there. Change it there as well."));
  }

  internal string Source() {
    var fields = new StringBuilder();
    foreach (var constant in _constants) {
      var origin = constant.Origin;
      fields.AppendLine($"  /// <summary><c>{System.Security.SecurityElement.Escape(KeyOf(origin)!.ReplaceLineEndings(" "))}</c> of {origin.File.Replace('\\', '/')}{(constant.Type == "float" ? ", a length" : "")}{(constant.Type == ViewConstants.Points ? ", in points" : "")}.</summary>");
      fields.AppendLine($"  internal {(constant.Type is "Color" or "Padding" ? "static readonly " + constant.Type : "const " + (constant.Type == Points ? "float" : constant.Type))} {constant.Name} = {constant.Code};");
      fields.AppendLine();
    }

    return $$"""
      using System.Drawing;
      using Hawkynt.NativeForms;

      namespace {{ns}};

      /// <summary>The named values the views share. A change here is one for every control that has the value, in the running application and in the design view.</summary>
      internal static class {{name}} {
      {{fields.ToString().TrimEnd()}}
      }

      """;
  }

  /// <summary>The type of a font size: a <c>float</c>, in points where XAML has pixels.</summary>
  internal const string Points = "points";
}
