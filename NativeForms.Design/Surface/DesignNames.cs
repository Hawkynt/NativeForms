using System.Globalization;

namespace Hawkynt.NativeForms.Design;

/// <summary>Names for new components, the way the Windows Forms designer picks them.</summary>
public static class DesignNames {
  /// <summary>
  /// The first free name of the form <c>button1</c>, <c>button2</c>, … for a type: its simple name with a
  /// lower-case first letter, numbered from 1, skipping every name the document already declares.
  /// </summary>
  /// <param name="document">The document the name must be free in.</param>
  /// <param name="typeName">The type, simple or full (<c>Hawkynt.NativeForms.Button</c>); generic arguments are ignored.</param>
  public static string Unique(DesignDocument document, string typeName) {
    ArgumentNullException.ThrowIfNull(document);
    ArgumentException.ThrowIfNullOrWhiteSpace(typeName);

    var simple = typeName;
    var generic = simple.IndexOf('<');
    if (generic >= 0)
      simple = simple[..generic];

    simple = simple[(simple.LastIndexOf('.') + 1)..];
    if (simple.Length == 0)
      throw new ArgumentException($"'{typeName}' is not a type name.", nameof(typeName));

    var stem = char.ToLower(simple[0], CultureInfo.InvariantCulture) + simple[1..];
    for (var i = 1; ; ++i) {
      var name = stem + i.ToString(CultureInfo.InvariantCulture);
      if (!document.IsNameInUse(name))
        return name;
    }
  }
}
