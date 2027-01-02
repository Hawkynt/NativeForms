using System.Globalization;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// The event-handler rules the events tab and the <c>event.wire</c> and <c>handler.create</c> commands
/// share: which methods of the designed type (both files) can handle an event, which names are taken,
/// and the default handler name.
/// </summary>
internal static class DesignHandlers {
  /// <summary>Every method of the designed type, the designer file's first.</summary>
  public static List<CodeBehindMethod> AllMethods(DesignHistory history) {
    var header = history.Document.Header;
    return [.. CodeBehind.Methods(history.Text, header), .. CodeBehind.Methods(history.CodeBehind, header)];
  }

  /// <summary>Every member name of the designed type, and the type's own name.</summary>
  public static HashSet<string> TakenNames(DesignHistory history) {
    var header = history.Document.Header;
    HashSet<string> taken = [.. CodeBehind.MemberNames(history.Text, header), .. CodeBehind.MemberNames(history.CodeBehind, header)];
    taken.Add(header.Name);
    return taken;
  }

  /// <summary>The methods that can handle an event, in file order.</summary>
  public static List<string> Compatible(List<CodeBehindMethod> methods, DesignerEventInfo info)
    => [.. methods.Where(m => m.IsCompatibleWith(info.ArgumentsTypeName)).Select(m => m.Name).Distinct()];

  /// <summary>
  /// <c>button1_Click</c> (the type's name for the form), reused when a compatible method of that name
  /// exists, else numbered (<c>button1_Click_1</c>) past any member of that name.
  /// </summary>
  public static string SuggestName(DesignDocument document, string component, DesignerEventInfo info, List<CodeBehindMethod> methods, HashSet<string> taken) {
    var stem = (component == DesignDocument.RootName ? document.Header.Name : component) + "_" + info.Name;
    if (methods.Any(m => m.Name == stem && m.IsCompatibleWith(info.ArgumentsTypeName)) || !taken.Contains(stem))
      return stem;

    for (var i = 1; ; ++i) {
      var candidate = stem + "_" + i.ToString(CultureInfo.InvariantCulture);
      if (!taken.Contains(candidate))
        return candidate;
    }
  }

  /// <summary>The catalog type of a component, or <see langword="null"/>.</summary>
  public static DesignerTypeInfo? TypeOf(DesignDocument document, DesignerCatalog catalog, string name)
    => document.FindComponent(name) is { } component ? DesignScene.Resolve(catalog, component.TypeName) : null;
}
