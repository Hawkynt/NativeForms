using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Hawkynt.NativeForms.Design.Tests;

internal static partial class WinFormsMappingValidator {
  private const string Toolkit = "Hawkynt.NativeForms";

  /// <summary>
  /// The translate and compat tiers (#512), checked by compiling them: each part of a translation rule with
  /// its placeholders as typed parameters, and each compat member used through <c>Hawkynt.NativeForms.WinForms</c>,
  /// against the toolkit and the compatibility package.
  /// </summary>
  private static void ValidateTiers(WinFormsMapping mapping, WinFormsTypeMap type, INamedTypeSymbol target, WinFormsReference reference, List<string> problems) {
    var source = IsOutsideReferencePack(type) ? null : reference.Source(type.Source);
    var self = "global::" + target.ToDisplayString();
    foreach (var p in mapping.Effective(type.Source, static t => t.Properties).Where(p => p.Tier is WinFormsTier.Translate or WinFormsTier.Compat)) {
      var where = $"{type.Name}.{p.Source}";
      var declaring = Declaring(mapping, reference, type, p, static t => t.Properties) ?? source;
      var property = declaring is null ? null : WinFormsReference.Property(declaring, p.Source);
      var valueType = property is null ? Stated(mapping, reference, p.SourceType) : Converted(mapping, reference, property.Type);
      if (p.Kind == WinFormsMemberKind.Compat) {
        var body = $"var __read = target.{p.Target};" + (property?.SetMethod is { DeclaredAccessibility: Accessibility.Public } && valueType is not null ? $" target.{p.Target} = default({valueType});" : "");
        Check(reference, where + $" (compat {p.Target})", body, [(self, "target")], problems);
        continue;
      }

      var rule = p.Translation!;
      if (rule.Structure is not null) {
        if (rule.Set is not null || rule.Get is not null || rule.Event is not null || rule.Args is not null || rule.Call is not null)
          problems.Add($"{where}: a structural rule has no template.");
        continue;
      }

      if (rule.Set is null && rule.Get is null)
        problems.Add($"{where}: a property rule needs Set or Get.");
      if (rule.Event is not null || rule.Args is not null || rule.Call is not null)
        problems.Add($"{where}: a property rule has only Set and Get.");

      if (rule.Set is { } set) {
        List<(string Type, string Name)> parameters = [(self, "target")];
        if (set.Contains("{value}", StringComparison.Ordinal))
          parameters.Add((valueType ?? "object", "value"));
        // {value.N} are the arguments of the constructor the designer writes: the one with exactly as many.
        var indices = Regex.Matches(set, @"\{value\.(\d+)\}").Select(m => int.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture)).Distinct().ToList();
        var constructor = indices.Count == 0 ? null
          : (property?.Type as INamedTypeSymbol)?.InstanceConstructors.FirstOrDefault(c => c.Parameters.Length == indices.Max() + 1);
        foreach (var index in indices)
          parameters.Add((constructor is null ? "object" : Converted(mapping, reference, constructor.Parameters[index].Type) ?? "object", $"value{index}"));

        Check(reference, where + " (Set)", Fill(set), parameters.DistinctBy(x => x.Name).ToList(), problems);
      }

      if (rule.Get is { } get)
        Check(reference, where + " (Get)", $"{valueType ?? "var"} __read = {Fill(get)};", [(self, "target")], problems);
    }

    foreach (var e in mapping.Effective(type.Source, static t => t.Events).Where(e => e.Tier is WinFormsTier.Translate or WinFormsTier.Compat)) {
      var where = $"{type.Name}.{e.Source}";
      var original = source is null ? null : WinFormsReference.Event(source, e.Source);
      var handlerArgs = original is null ? "global::System.EventArgs" : ConvertedArgs(reference, original);
      if (e.Kind == WinFormsMemberKind.Compat) {
        Check(reference, where + $" (compat {e.Target})", $"global::System.EventHandler<{handlerArgs}> handler = null!; target.{e.Target} += handler;", [(self, "target")], problems);
        continue;
      }

      var rule = e.Translation!;
      if (rule.Structure is not null) {
        if (rule.Set is not null || rule.Get is not null || rule.Event is not null || rule.Args is not null || rule.Call is not null)
          problems.Add($"{where}: a structural rule has no template.");
        continue;
      }

      if (rule.Event is null || rule.Set is not null || rule.Get is not null || rule.Call is not null) {
        problems.Add($"{where}: an event rule has Event and, optionally, Args.");
        continue;
      }

      var args = rule.Args is null ? "__e" : Fill(rule.Args);
      Check(reference, where + " (Event)", $"global::System.EventHandler<{handlerArgs}> handler = null!; target.{rule.Event} += (__sender, __e) => handler(__sender, {args});", [(self, "target")], problems);
    }

    foreach (var m in mapping.Effective(type.Source, static t => t.Methods).Where(m => m.Tier is WinFormsTier.Translate or WinFormsTier.Compat)) {
      var where = $"{type.Name}.{m.Source}";
      var method = source?.GetMembers(m.Source).OfType<IMethodSymbol>().FirstOrDefault(x => x.DeclaredAccessibility == Accessibility.Public);
      // A compat row inherited from Control's map names a method Control declares, also for a type outside the reference pack.
      if (method is null && m.Kind == WinFormsMemberKind.Compat && m.SourceType is null)
        for (var declaring = source?.BaseType ?? reference.Source("System.Windows.Forms.Control"); declaring is not null && method is null; declaring = declaring.BaseType)
          method = declaring.GetMembers(m.Source).OfType<IMethodSymbol>().FirstOrDefault(x => x.DeclaredAccessibility == Accessibility.Public);
      List<(string Type, string Name)> parameters = [(self, "target")];
      if (method is not null)
        for (var i = 0; i < method.Parameters.Length; ++i)
          parameters.Add((Converted(mapping, reference, method.Parameters[i].Type) ?? "object", $"argument{i}"));
      else if (m.SourceType is { } stated)
        foreach (var (written, i) in stated.Split(',').Select((t, i) => (t.Trim(), i)))
          parameters.Add((Stated(mapping, reference, written) ?? "object", $"argument{i}"));

      if (m.Kind == WinFormsMemberKind.Compat) {
        Check(reference, where + $" (compat {m.Target})", $"target.{m.Target}({string.Join(", ", parameters.Skip(1).Select(p => p.Name))});", parameters, problems);
        continue;
      }

      if (m.Translation!.Structure is not null)
        continue;
      if (m.Translation!.Call is not { } call || m.Translation is { Set: not null } or { Get: not null } or { Event: not null } or { Args: not null })
        problems.Add($"{where}: a method rule has only Call.");
      else
        Check(reference, where + " (Call)", Fill(call), parameters, problems);
    }
  }

  /// <summary>
  /// The WinForms type a row <paramref name="type"/> inherits comes from, when that type is in the reference
  /// pack: a third-party form's Menu row is Form's, and its value is typed as Form's Menu is.
  /// </summary>
  private static INamedTypeSymbol? Declaring(WinFormsMapping mapping, WinFormsReference reference, WinFormsTypeMap type, WinFormsMemberMap member,
      Func<WinFormsTypeMap, IReadOnlyList<WinFormsMemberMap>> members) {
    if (!IsOutsideReferencePack(type))
      return null;
    var owner = mapping.Lineage(type.Source).FirstOrDefault(t => members(t).Any(m => m.Source == member.Source));
    return owner is null || owner == type || IsOutsideReferencePack(owner) ? null : reference.Source(owner.Source);
  }

  /// <summary>A template with its placeholders as the names of the check's parameters.</summary>
  private static string Fill(string template) => Regex.Replace(template, @"\{(target|value|value\.(\d+)|(\d+)|sender|e)\}", static m => m.Groups[1].Value switch {
    "target" => "target",
    "value" => "value",
    "sender" => "__sender",
    "e" => "__e",
    _ when m.Groups[2].Success => "value" + m.Groups[2].Value,
    _ => "argument" + m.Groups[3].Value,
  });

  private static void Check(WinFormsReference reference, string where, string body, IReadOnlyList<(string Type, string Name)> parameters, List<string> problems) {
    var code = $$"""
      #nullable enable
      using {{WinFormsMapping.CompatNamespace}};
      static class __Check {
        static void M({{string.Join(", ", parameters.Select(p => $"{p.Type} {p.Name}"))}}) {
          {{body}}
        }
      }
      """;
    var compilation = reference.Toolkit.AddSyntaxTrees(CSharpSyntaxTree.ParseText(code, new CSharpParseOptions(LanguageVersion.Preview)))
      .WithOptions(new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
    foreach (var error in compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error))
      problems.Add($"{where}: {error.GetMessage(System.Globalization.CultureInfo.InvariantCulture)}");
  }

  /// <summary>The toolkit type a WinForms value's type becomes in converted code, or <see langword="null"/>.</summary>
  private static string? Converted(WinFormsMapping mapping, WinFormsReference reference, ITypeSymbol type) {
    var plain = Plain(type);
    var name = plain.ToDisplayString();
    if (plain.TypeKind == TypeKind.Enum)
      return mapping.FindEnum(name) is { } map ? "global::" + map.Target : null;

    return name switch {
      "System.Drawing.Font" => $"global::{Toolkit}.Drawing.Font",
      "System.Drawing.Image" or "System.Drawing.Bitmap" or "System.Drawing.Icon" => $"global::{Toolkit}.Drawing.IImage",
      // ImageList.ImageStream reads as the list itself (its translate rule), so a stream is an ImageList.
      "System.Windows.Forms.ImageListStreamer" => $"global::{Toolkit}.ImageList",
      // A GDI+ region is the compatibility package's shim (GdiPlusMapping).
      "System.Drawing.Region" => $"global::{GdiPlusMapping.ShimNamespace}.Region",
      // A type the conversion names otherwise (DataGridCell, the compatibility package's, #762) as FormsTarget does.
      _ when plain.ContainingNamespace?.ToDisplayString() == "System.Windows.Forms" => (reference.Target(mapping.FindType(name)?.Target ?? plain.Name)
          ?? (WinFormsRewriter.FormsTarget(mapping, name) is { } named ? reference.Target(named) : null)) is { } t ? "global::" + t.ToDisplayString() : null,
      _ => plain.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
    };
  }

  /// <summary>
  /// A type a mapping file states for a third-party member (#473), as converted code sees it: a mapped
  /// third-party enum or type as its toolkit counterpart, anything else as written.
  /// </summary>
  private static string? Stated(WinFormsMapping mapping, WinFormsReference reference, string? type) {
    if (type is null)
      return null;
    if (mapping.FindEnum(type) is { } e && !WinFormsMapping.IsFramework(type))
      return "global::" + e.Target;
    if (mapping.FindType(type) is { IsThirdParty: true, FullTarget: { } target })
      return "global::" + target;
    if (reference.Source(type) is { } winForms)
      return Converted(mapping, reference, winForms);
    return type;
  }

  /// <summary>The arguments the original handler of a WinForms event takes once converted.</summary>
  private static string ConvertedArgs(WinFormsReference reference, IEventSymbol e)
    => WinFormsReference.ArgsOf(e) is { } args && reference.Target(args) is { } t ? "global::" + t.ToDisplayString() : "global::System.EventArgs";
}
