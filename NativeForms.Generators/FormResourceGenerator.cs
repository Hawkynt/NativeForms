using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace NativeForms.Generators;

/// <summary>
/// Writes <c>ApplyCultureResources</c> for localizable forms (#231): <c>MainForm.resx</c> with the
/// <c>$this.Localizable</c> metadata row and its culture files <c>MainForm.de.resx</c> become typed
/// assignments in <c>partial class MainForm</c>, one method per culture, picked by
/// <c>Application.UICulture</c>. No <c>ResourceManager</c>, no <c>ComponentResourceManager.ApplyResources</c>
/// and no reflection: every row is checked against the form's members at compile time.
/// </summary>
/// <remarks>
/// <c>InitializeComponent</c> assigns the neutral values as literals and calls
/// <c>this.ApplyCultureResources();</c> last. The first call records the neutral value of every property a
/// culture changes, so switching back (or to another culture) restores them; after that the culture's
/// values apply from the least specific culture to the most specific one (<c>de</c>, then <c>de-CH</c>).
/// The method subscribes to <c>Application.UICultureChanged</c> through a weak reference and unsubscribes
/// when a form closes.
/// </remarks>
[Generator]
public sealed class FormResourceGenerator : IIncrementalGenerator {
  private const string ApplicationType = "global::Hawkynt.NativeForms.Application";
  private const string LocalizableKey = "$this.Localizable";

  private static readonly DiagnosticDescriptor _NoForm = new(
      "NFG023",
      "Localizable resources without a form",
      "'{0}' marks a localizable form, but no partial class '{1}' is declared in that folder",
      "NativeForms",
      DiagnosticSeverity.Warning,
      isEnabledByDefault: true);

  private static readonly DiagnosticDescriptor _NotApplied = new(
      "NFG024",
      "Localized value cannot be applied",
      "'{0}' in '{1}' is not applied: {2}",
      "NativeForms",
      DiagnosticSeverity.Warning,
      isEnabledByDefault: true);

  /// <summary>One row resolved against the form: the member chain to assign and the value's code.</summary>
  private sealed class Assignment {
    public string Target = "";
    public string Code = "";
    public string TypeName = "";
  }

  /// <inheritdoc/>
  public void Initialize(IncrementalGeneratorInitializationContext context) {
    var files = context.AdditionalTextsProvider
        .Where(static t => t.Path.EndsWith(".resx", StringComparison.OrdinalIgnoreCase))
        .Select(static (t, ct) => ResxAccessorGenerator.Read(t.Path, t.GetText(ct)?.ToString()))
        .Collect();

    context.RegisterSourceOutput(files.Combine(context.CompilationProvider), static (spc, input) => {
      var (all, compilation) = input;
      if (compilation.GetTypeByMetadataName("Hawkynt.NativeForms.Application") is null)
        return;

      var groups = all.Where(f => f.Error is null)
          .GroupBy(f => (Dir: Normalize(f.Directory), Name: f.BaseName.ToLowerInvariant()))
          .OrderBy(g => g.Key.Dir, StringComparer.Ordinal).ThenBy(g => g.Key.Name, StringComparer.Ordinal);
      var used = new HashSet<string>(StringComparer.Ordinal);
      foreach (var group in groups) {
        var neutral = group.FirstOrDefault(f => f.Culture is null);
        if (neutral is null || !IsLocalizable(neutral))
          continue;

        var form = FindForm(compilation, group.Key.Dir, neutral.BaseName);
        if (form is null) {
          spc.ReportDiagnostic(Diagnostic.Create(_NoForm, Location.None, neutral.Path, neutral.BaseName));
          continue;
        }

        var hint = form.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat).Replace("global::", "").Replace('<', '{').Replace('>', '}') + ".CultureResources.g.cs";
        if (!used.Add(hint))
          continue;

        var cultures = group.Where(f => f.Culture is not null).OrderBy(f => f.Culture, StringComparer.OrdinalIgnoreCase).ToList();
        spc.AddSource(hint, SourceText.From(Emit(spc, compilation, form, cultures), Encoding.UTF8));
      }
    });
  }

  private static bool IsLocalizable(ResxAccessorGenerator.ResxFile file)
    => file.Metadata.Concat(file.Entries).FirstOrDefault(e => e.Name == LocalizableKey)?.Value?.Trim() is { } value
       && string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);

  private static string Normalize(string directory) => directory.Replace('\\', '/').TrimEnd('/');

  /// <summary>The partial class named like the file, declared in a source file of the same folder.</summary>
  private static INamedTypeSymbol? FindForm(Compilation compilation, string directory, string name) {
    foreach (var tree in compilation.SyntaxTrees) {
      var path = Normalize(tree.FilePath);
      var slash = path.LastIndexOf('/');
      if (slash < 0 || !string.Equals(path.Substring(0, slash), directory, StringComparison.OrdinalIgnoreCase))
        continue;

      foreach (var declaration in tree.GetRoot().DescendantNodes().OfType<ClassDeclarationSyntax>())
        if (declaration.Identifier.ValueText == name && declaration.Modifiers.Any(SyntaxKind.PartialKeyword)
            && compilation.GetSemanticModel(tree).GetDeclaredSymbol(declaration) is { IsStatic: false } symbol)
          return symbol;
    }

    return null;
  }

  private static string Emit(SourceProductionContext spc, Compilation compilation, INamedTypeSymbol form, List<ResxAccessorGenerator.ResxFile> cultures) {
    // Resolve every row first: the neutral snapshot covers each target any culture sets.
    var perCulture = new List<(string Culture, List<Assignment> Rows)>();
    var targets = new List<Assignment>();
    var seen = new HashSet<string>(StringComparer.Ordinal);
    foreach (var file in cultures) {
      var rows = new List<Assignment>();
      foreach (var entry in file.Entries) {
        if (entry.Name.StartsWith(">>", StringComparison.Ordinal) || entry.Name.IndexOf('.') <= 0)
          continue;

        var assignment = Resolve(compilation, form, entry, out var reason);
        if (assignment is null) {
          spc.ReportDiagnostic(Diagnostic.Create(_NotApplied, Location.None, entry.Name, file.Path, reason));
          continue;
        }

        rows.Add(assignment);
        if (seen.Add(assignment.Target))
          targets.Add(assignment);
      }

      perCulture.Add((file.Culture!.ToLowerInvariant(), rows));
    }

    var self = form.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);
    var isControl = HasMember(form, "SuspendLayout", SymbolKind.Method) && HasMember(form, "ResumeLayout", SymbolKind.Method);
    var closes = HasMember(form, "FormClosed", SymbolKind.Event);

    var body = new StringBuilder();
    var indent = "";
    void Line(string text) => body.Append(text.Length == 0 ? "" : indent + text).Append('\n');

    var containers = new List<INamedTypeSymbol>();
    for (var t = form.ContainingType; t is not null; t = t.ContainingType)
      containers.Insert(0, t);

    Line("// <auto-generated/>");
    Line("#nullable disable");
    Line("");
    var ns = form.ContainingNamespace is { IsGlobalNamespace: false } n ? n.ToDisplayString() : null;
    if (ns is not null) {
      Line($"namespace {ns} {{");
      indent += "  ";
    }

    foreach (var container in containers.Append(form)) {
      Line($"partial {(container.IsRecord ? "record " : "")}{(container.TypeKind == TypeKind.Struct ? "struct" : "class")} {container.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)} {{");
      indent += "  ";
    }

    Line("private __CultureValues __neutralCultureValues;");
    Line("private bool __cultureResourcesHooked;");
    Line("");
    Line("/// <summary>Applies the values of <c>Application.UICulture</c>, now and whenever it changes.</summary>");
    Line("private void ApplyCultureResources() {");
    Line($"  this.ApplyCultureResources({ApplicationType}.UICulture);");
    Line("  if (this.__cultureResourcesHooked)");
    Line("    return;");
    Line("");
    Line("  this.__cultureResourcesHooked = true;");
    Line("  var reference = new global::System.WeakReference(this);");
    Line("  global::System.EventHandler handler = null;");
    Line("  handler = (sender, e) => {");
    Line($"    if (reference.Target is {self} target)");
    Line($"      target.ApplyCultureResources({ApplicationType}.UICulture);");
    Line("    else");
    Line($"      {ApplicationType}.UICultureChanged -= handler;");
    Line("  };");
    Line($"  {ApplicationType}.UICultureChanged += handler;");
    if (closes)
      Line($"  this.FormClosed += (sender, e) => {ApplicationType}.UICultureChanged -= handler;");
    Line("}");
    Line("");
    Line("/// <summary>Applies a culture's values (empty: the neutral ones), from the least specific culture to the most specific one.</summary>");
    Line("private void ApplyCultureResources(string culture) {");
    Line("  if (this.__neutralCultureValues == null)");
    Line("    this.__neutralCultureValues = new __CultureValues(this);");
    Line("");
    if (isControl)
      Line("  this.SuspendLayout();");
    Line("  this.__neutralCultureValues.Apply(this);");
    if (perCulture.Any(c => c.Rows.Count > 0)) {
      Line("  var chain = new global::System.Collections.Generic.List<string>();");
      Line("  for (var name = (culture ?? \"\").ToLowerInvariant(); name.Length > 0; name = name.LastIndexOf('-') < 0 ? \"\" : name.Substring(0, name.LastIndexOf('-')))");
      Line("    chain.Insert(0, name);");
      Line("");
      Line("  foreach (var name in chain)");
      Line("    switch (name) {");
      foreach (var (culture, rows) in perCulture.Where(c => c.Rows.Count > 0))
        Line($"      case {Literal(culture)}: this.__ApplyCulture_{Identifier(culture)}(); break;");
      Line("    }");
    } else
      Line("  _ = culture; // no culture file has values yet");
    if (isControl) {
      Line("");
      Line("  this.ResumeLayout(true);");
    }

    Line("}");
    foreach (var (culture, rows) in perCulture.Where(c => c.Rows.Count > 0)) {
      Line("");
      Line($"private void __ApplyCulture_{Identifier(culture)}() {{");
      foreach (var row in rows)
        Line($"  this.{row.Target} = {row.Code};");
      Line("}");
    }

    Line("");
    Line("/// <summary>The neutral values of the properties a culture changes, recorded before the first culture applies.</summary>");
    Line("private sealed class __CultureValues {");
    for (var i = 0; i < targets.Count; ++i)
      Line($"  private readonly {targets[i].TypeName} _{i};");
    Line("");
    Line($"  public __CultureValues({self} form) {{");
    for (var i = 0; i < targets.Count; ++i)
      Line($"    this._{i} = form.{targets[i].Target};");
    Line("  }");
    Line("");
    Line($"  public void Apply({self} form) {{");
    for (var i = 0; i < targets.Count; ++i)
      Line($"    form.{targets[i].Target} = this._{i};");
    Line("  }");
    Line("}");

    foreach (var _ in containers.Append(form)) {
      indent = indent.Substring(2);
      Line("}");
    }

    if (ns is not null) {
      indent = indent.Substring(2);
      Line("}");
    }

    return body.ToString();
  }

  private static bool HasMember(INamedTypeSymbol type, string name, SymbolKind kind) {
    for (var t = type; t is not null; t = t.BaseType)
      if (t.GetMembers(name).Any(m => m.Kind == kind && !m.IsStatic))
        return true;

    return false;
  }

  private static ISymbol? FindMember(ITypeSymbol type, string name) {
    for (var t = type; t is not null; t = t.BaseType)
      foreach (var member in t.GetMembers(name))
        if (!member.IsStatic && member is IFieldSymbol or IPropertySymbol)
          return member;

    return null;
  }

  /// <summary>Resolves <c>button1.Text</c> or <c>$this.Font</c> to the member chain and its value's code, or says why not.</summary>
  private static Assignment? Resolve(Compilation compilation, INamedTypeSymbol form, ResxAccessorGenerator.Entry entry, out string reason) {
    reason = "";
    var segments = entry.Name.Split('.');
    ITypeSymbol type = form;
    var path = new List<string>();
    var start = 0;
    if (segments[0] == "$this")
      start = 1;

    IPropertySymbol? property = null;
    for (var i = start; i < segments.Length; ++i) {
      var member = FindMember(type, segments[i]);
      var last = i == segments.Length - 1;
      if (member is null) {
        reason = $"'{type.Name}' has no member '{segments[i]}'";
        return null;
      }

      if (i > start && type.IsValueType) {
        reason = $"'{segments[i - 1]}' is a value type, so '{segments[i]}' cannot be assigned through it";
        return null;
      }

      path.Add(Escape(segments[i]));
      if (last) {
        if (member is not IPropertySymbol { GetMethod: not null, SetMethod: not null } p) {
          reason = $"'{segments[i]}' is not a property that can be read and written";
          return null;
        }

        property = p;
      }

      type = member switch {
        IFieldSymbol f => f.Type,
        IPropertySymbol p => p.Type,
        _ => type,
      };
    }

    if (property is null) {
      reason = "the row names no property";
      return null;
    }

    var code = Convert(compilation, property.Type, entry.Value ?? "", out reason);
    if (code is null)
      return null;

    return new() {
      Target = string.Join(".", path),
      Code = code,
      TypeName = property.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
    };
  }

  private static readonly CultureInfo _Invariant = CultureInfo.InvariantCulture;

  /// <summary>The code of a value written as WinForms' type converters write it, for the property's type.</summary>
  private static string? Convert(Compilation compilation, ITypeSymbol type, string text, out string reason) {
    reason = "";
    var trimmed = text.Trim();
    switch (type.SpecialType) {
      case SpecialType.System_String:
        return Literal(text);
      case SpecialType.System_Boolean:
        if (bool.TryParse(trimmed, out var b))
          return b ? "true" : "false";

        reason = $"'{text}' is not True or False";
        return null;
      case SpecialType.System_Char:
        if (text.Length == 1)
          return SymbolDisplay.FormatLiteral(text[0], quote: true);

        reason = $"'{text}' is not one character";
        return null;
      case SpecialType.System_Int32 or SpecialType.System_Int16 or SpecialType.System_Byte or SpecialType.System_SByte or SpecialType.System_UInt16:
      case SpecialType.System_Int64 or SpecialType.System_UInt32 or SpecialType.System_UInt64:
        if (long.TryParse(trimmed, NumberStyles.Integer, _Invariant, out var integer)) {
          var digits = integer.ToString(_Invariant);
          return type.SpecialType switch {
            SpecialType.System_Int32 => digits,
            SpecialType.System_Int64 => digits + "L",
            SpecialType.System_UInt32 => digits + "U",
            SpecialType.System_UInt64 => digits + "UL",
            _ => $"({type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)})({digits})",
          };
        }

        reason = $"'{text}' is not a whole number";
        return null;
      case SpecialType.System_Single or SpecialType.System_Double or SpecialType.System_Decimal:
        if (decimal.TryParse(trimmed, NumberStyles.Float, _Invariant, out _) || double.TryParse(trimmed, NumberStyles.Float, _Invariant, out _))
          return trimmed + (type.SpecialType == SpecialType.System_Single ? "F" : type.SpecialType == SpecialType.System_Double ? "D" : "M");

        reason = $"'{text}' is not a number";
        return null;
    }

    var full = type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
    if (type.TypeKind == TypeKind.Enum)
      return EnumCode((INamedTypeSymbol)type, full, trimmed, out reason);

    var parts = trimmed.Split(',').Select(p => p.Trim()).ToArray();
    switch (type.ContainingNamespace?.ToDisplayString() + "." + type.Name) {
      case "System.Drawing.Point" or "System.Drawing.Size":
        return Numbers(full, parts, 2, integer: true, out reason);
      case "System.Drawing.Rectangle":
        return Numbers(full, parts, 4, integer: true, out reason);
      case "System.Drawing.PointF" or "System.Drawing.SizeF":
        return Numbers(full, parts, 2, integer: false, out reason);
      case "System.Drawing.RectangleF":
        return Numbers(full, parts, 4, integer: false, out reason);
      case "System.Drawing.Color":
        return ColorCode(compilation, full, parts, out reason);
    }

    if (type.Name == "Padding")
      return parts.Length == 1 ? Numbers(full, parts, 1, integer: true, out reason) : Numbers(full, parts, 4, integer: true, out reason);
    if (type.Name == "Font")
      return FontCode((INamedTypeSymbol)type, full, trimmed, out reason);

    reason = $"values of type '{type.ToDisplayString()}' cannot be localized yet";
    return null;
  }

  private static string? Numbers(string type, string[] parts, int count, bool integer, out string reason) {
    reason = "";
    if (parts.Length != count) {
      reason = $"'{string.Join(", ", parts)}' is not {count} numbers";
      return null;
    }

    var code = new List<string>();
    foreach (var part in parts)
      if (integer && int.TryParse(part, NumberStyles.Integer, _Invariant, out var i))
        code.Add(i.ToString(_Invariant));
      else if (!integer && float.TryParse(part, NumberStyles.Float, _Invariant, out var f))
        code.Add(f.ToString("R", _Invariant) + "F");
      else {
        reason = $"'{part}' is not a number";
        return null;
      }

    return $"new {type}({string.Join(", ", code)})";
  }

  private static string? EnumCode(INamedTypeSymbol type, string full, string text, out string reason) {
    reason = "";
    if (long.TryParse(text, NumberStyles.Integer, _Invariant, out var number))
      return $"({full})({number.ToString(_Invariant)})";

    var members = new List<string>();
    foreach (var name in text.Split(',').Select(p => p.Trim()).Where(p => p.Length > 0)) {
      if (!type.GetMembers(name).OfType<IFieldSymbol>().Any(f => f.HasConstantValue)) {
        reason = $"'{name}' is not a member of '{type.Name}'";
        return null;
      }

      members.Add($"{full}.{Escape(name)}");
    }

    if (members.Count == 0) {
      reason = "the value is empty";
      return null;
    }

    return string.Join(" | ", members);
  }

  private static string? ColorCode(Compilation compilation, string full, string[] parts, out string reason) {
    reason = "";
    if (parts.Length is 3 or 4) {
      var numbers = new List<string>();
      foreach (var part in parts)
        if (int.TryParse(part, NumberStyles.Integer, _Invariant, out var n) && n is >= 0 and <= 255)
          numbers.Add(n.ToString(_Invariant));
        else {
          reason = $"'{part}' is not a colour component";
          return null;
        }

      return $"{full}.FromArgb({string.Join(", ", numbers)})";
    }

    if (parts.Length == 1 && parts[0].Length > 0) {
      foreach (var holder in new[] { "System.Drawing.Color", "System.Drawing.SystemColors" })
        if (compilation.GetTypeByMetadataName(holder) is { } colors && colors.GetMembers(parts[0]).Any(m => m.IsStatic && m is IPropertySymbol))
          return $"global::{holder}.{parts[0]}";

      if (parts[0].StartsWith("#", StringComparison.Ordinal) && parts[0].Length is 7 or 9
          && uint.TryParse(parts[0].Substring(1), NumberStyles.HexNumber, _Invariant, out var argb))
        return $"{full}.FromArgb(unchecked((int)0x{(parts[0].Length == 7 ? 0xFF000000u | argb : argb).ToString("X8", _Invariant)}))";
    }

    reason = $"'{string.Join(", ", parts)}' is not a colour";
    return null;
  }

  /// <summary><c>Segoe UI, 9pt</c> or <c>Segoe UI, 9.75pt, style=Bold, Italic</c> as <c>new Font(family, size, style)</c>.</summary>
  private static string? FontCode(INamedTypeSymbol type, string full, string text, out string reason) {
    reason = "";
    var constructor = type.InstanceConstructors.FirstOrDefault(c => c.Parameters.Length >= 2
        && c.Parameters[0].Type.SpecialType == SpecialType.System_String && c.Parameters[1].Type.SpecialType == SpecialType.System_Single);
    if (constructor is null) {
      reason = $"'{type.Name}' has no (family, size) constructor";
      return null;
    }

    var style = text.IndexOf("style=", StringComparison.OrdinalIgnoreCase);
    var head = (style < 0 ? text : text.Substring(0, style).TrimEnd().TrimEnd(',')).Split(',').Select(p => p.Trim()).ToArray();
    var size = head.Length > 1 && head[1].EndsWith("pt", StringComparison.OrdinalIgnoreCase) ? head[1].Substring(0, head[1].Length - 2) : head.Length > 1 ? head[1] : "";
    if (head[0].Length == 0 || !float.TryParse(size, NumberStyles.Float, _Invariant, out var points)) {
      reason = $"'{text}' is not a font (family, size)";
      return null;
    }

    var code = $"new {full}({Literal(head[0])}, {points.ToString("R", _Invariant)}F";
    if (style >= 0) {
      var styleType = constructor.Parameters.Length > 2 ? constructor.Parameters[2].Type as INamedTypeSymbol : null;
      if (styleType is not { TypeKind: TypeKind.Enum }) {
        reason = $"'{type.Name}' takes no style";
        return null;
      }

      var styles = EnumCode(styleType, styleType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat), text.Substring(style + 6), out reason);
      if (styles is null)
        return null;

      code += ", " + styles;
    }

    return code + ")";
  }

  private static string Literal(string value) => SymbolDisplay.FormatLiteral(value, quote: true);

  private static string Escape(string name) => SyntaxFacts.GetKeywordKind(name) != SyntaxKind.None ? "@" + name : name;

  private static string Identifier(string culture) {
    var builder = new StringBuilder(culture.Length);
    foreach (var c in culture)
      builder.Append(char.IsLetterOrDigit(c) ? c : '_');

    return builder.ToString();
  }
}
