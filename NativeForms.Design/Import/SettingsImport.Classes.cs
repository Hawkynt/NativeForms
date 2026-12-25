using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Hawkynt.NativeForms.Design;

// A hand-written System.Configuration.ApplicationSettingsBase subclass (#578): the class keeps its own members,
// loses the base class and the settings attributes, and gets a generated part that stores the values its
// this["Name"] accessors read and write, persisted as JSON like the converted Settings.settings class.
internal sealed partial class ProjectConversion {
  private static readonly HashSet<string> SettingAttributes = new(StringComparer.Ordinal) {
    "UserScopedSetting", "ApplicationScopedSetting", "DefaultSettingValue", "SettingsDescription", "SettingsSerializeAs",
    "SettingsProvider", "SpecialSetting", "NoSettingsVersionUpgrade", "SettingsGroupName", "SettingsGroupDescription",
    "SettingsManageability", "SettingsAllowAnonymous",
  };

  // What the generated part declares, and the base-class members it does not serve.
  private static readonly HashSet<string> SettingsBaseMembers = new(StringComparer.Ordinal) {
    "Synchronized", "SettingsKey", "Properties", "PropertyValues", "Context", "Providers", "SettingChanging",
    "SettingsLoaded", "SettingsSaving", "PropertyChanged", "GetPreviousVersion", "Initialize", "IsSynchronized",
  };

  private string[] ConvertSettingsClasses(string[] files) {
    foreach (var file in files.Where(f => f.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) && !f.EndsWith(".Designer.cs", StringComparison.OrdinalIgnoreCase))) {
      if (!File.Exists(file))
        continue;
      var text = File.ReadAllText(file);
      if (!text.Contains("ApplicationSettingsBase", StringComparison.Ordinal))
        continue;
      var root = CSharpSyntaxTree.ParseText(text, path: file).GetCompilationUnitRoot();
      var declaration = root.DescendantNodes().OfType<ClassDeclarationSyntax>()
        .FirstOrDefault(c => c.BaseList?.Types.Any(t => DesignValue.LastIdentifier(t.Type) == "ApplicationSettingsBase") == true);
      if (declaration is null)
        continue;
      if (this.SettingsClass(file, root, declaration) is { } converted)
        files = [.. files, converted];
    }
    return files;
  }

  /// <summary>Rewrites the class in <paramref name="file"/> and writes its generated part; returns that part's path, or <see langword="null"/>.</summary>
  private string? SettingsClass(string file, CompilationUnitSyntax root, ClassDeclarationSyntax declaration) {
    var relative = Path.GetRelativePath(_root, file);
    var name = declaration.Identifier.ValueText;
    var line = declaration.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
    void Keep(string reason) => _report.Add(new(relative, line, name, MigrationOutcome.NeedsAttention, reason + " The class stays as written."));

    if (declaration.Parent is TypeDeclarationSyntax) {
      Keep("A nested settings class is not converted.");
      return null;
    }
    var used = declaration.DescendantNodes().OfType<IdentifierNameSyntax>().Select(i => i.Identifier.ValueText).Where(SettingsBaseMembers.Contains).Distinct().Order(StringComparer.Ordinal).ToList();
    var overrides = declaration.Members.Where(m => m.Modifiers.Any(SyntaxKind.OverrideKeyword)).Select(MemberName).ToList();
    var own = declaration.Members.Select(MemberName).Where(n => n is "Save" or "Reload" or "Reset" or "Upgrade" or "this[]" || n.StartsWith("__", StringComparison.Ordinal)).ToList();
    if (used.Count > 0 || overrides.Count > 0 || own.Count > 0) {
      Keep($"It uses ApplicationSettingsBase beyond its values ({string.Join(", ", used.Concat(overrides).Concat(own).Distinct())}).");
      return null;
    }

    var settings = new List<Setting>();
    var properties = new List<PropertyDeclarationSyntax>();
    foreach (var property in declaration.Members.OfType<PropertyDeclarationSyntax>()) {
      var attributes = property.AttributeLists.SelectMany(l => l.Attributes).ToList();
      var scope = attributes.Select(AttributeName).FirstOrDefault(a => a is "UserScopedSetting" or "ApplicationScopedSetting");
      if (scope is null)
        continue;
      var value = attributes.FirstOrDefault(a => AttributeName(a) == "DefaultSettingValue")?.ArgumentList?.Arguments.FirstOrDefault()?.Expression;
      var text = value is LiteralExpressionSyntax { RawKind: (int)SyntaxKind.StringLiteralExpression } literal ? literal.Token.ValueText : "";
      var setting = new Setting(property.Identifier.ValueText, SettingType(property.Type), scope == "UserScopedSetting", text) { Written = property.Type.ToString() };
      if (!setting.Supported)
        _report.Add(new(relative, property.GetLocation().GetLineSpan().StartLinePosition.Line + 1, setting.Name, MigrationOutcome.NeedsAttention,
          $"Settings of type {setting.Written} keep their default and are not saved; only simple types and colours are persisted."));
      else if (!setting.ValidDefault()) {
        _report.Add(new(relative, property.GetLocation().GetLineSpan().StartLinePosition.Line + 1, setting.Name, MigrationOutcome.NeedsAttention,
          "Invalid setting default. Replaced with the default value of its type."));
        setting = setting with { Value = "" };
      }
      settings.Add(setting);
      properties.Add(property);
    }

    var destination = Path.ChangeExtension(file, ".NativeForms.cs");
    if (File.Exists(destination)) {
      Keep($"{Path.GetFileName(destination)} exists already.");
      return null;
    }

    // The class: no base class, partial, and the settings attributes gone.
    var rewritten = declaration.ReplaceNodes(properties, (original, _) => WithoutSettingAttributes(original));
    rewritten = WithoutSettingAttributes(rewritten);
    var bases = rewritten.BaseList!.Types.Where(t => DesignValue.LastIdentifier(t.Type) != "ApplicationSettingsBase").ToList();
    rewritten = bases.Count == 0
      ? rewritten.WithBaseList(null).WithIdentifier(rewritten.Identifier.WithTrailingTrivia(rewritten.BaseList.GetTrailingTrivia()))
      : rewritten.WithBaseList(rewritten.BaseList.WithTypes(SeparatedList(bases)));
    if (!rewritten.Modifiers.Any(SyntaxKind.PartialKeyword))
      rewritten = rewritten.AddModifiers(Token(SyntaxKind.PartialKeyword).WithTrailingTrivia(Space));
    var unit = root.ReplaceNode(declaration, rewritten);
    var configuration = unit.Usings.Where(u => u.Alias is null && u.Name?.ToString() == "System.Configuration").ToList();
    if (configuration.Count > 0 && !unit.DescendantNodes().OfType<IdentifierNameSyntax>().Any(i => i.Identifier.ValueText.Contains("Configuration", StringComparison.Ordinal) && i.FirstAncestorOrSelf<UsingDirectiveSyntax>() is null))
      unit = unit.RemoveNodes(configuration, SyntaxRemoveOptions.KeepNoTrivia)!;
    File.WriteAllText(file, unit.ToFullString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

    var ns = string.Join(".", declaration.Ancestors().OfType<BaseNamespaceDeclarationSyntax>().Reverse().Select(n => n.Name.ToString()));
    this.WriteSource(destination, SettingsSource.Store(ns, name, settings));
    _report.Add(new(relative, line, name, MigrationOutcome.Adjusted,
      "The settings class keeps its members without ApplicationSettingsBase; its values persist as JSON in the application configuration folder. Existing user profiles are not copied.") {
      MovedTo = Path.GetRelativePath(_root, destination),
    });
    return destination;

    static string MemberName(MemberDeclarationSyntax member) => member switch {
      MethodDeclarationSyntax method => method.Identifier.ValueText,
      PropertyDeclarationSyntax property => property.Identifier.ValueText,
      EventDeclarationSyntax e => e.Identifier.ValueText,
      EventFieldDeclarationSyntax e => e.Declaration.Variables.FirstOrDefault()?.Identifier.ValueText ?? "",
      FieldDeclarationSyntax field => field.Declaration.Variables.FirstOrDefault()?.Identifier.ValueText ?? "",
      IndexerDeclarationSyntax => "this[]",
      _ => "",
    };
  }

  private static string AttributeName(AttributeSyntax attribute) {
    var name = DesignValue.LastIdentifier(attribute.Name);
    return name.EndsWith("Attribute", StringComparison.Ordinal) ? name[..^"Attribute".Length] : name;
  }

  private static T WithoutSettingAttributes<T>(T member) where T : MemberDeclarationSyntax {
    var lists = new List<AttributeListSyntax>();
    foreach (var list in member.AttributeLists) {
      var kept = list.Attributes.Where(a => !SettingAttributes.Contains(AttributeName(a))).ToList();
      if (kept.Count > 0)
        lists.Add(list.WithAttributes(SeparatedList(kept)));
    }
    if (lists.Count == member.AttributeLists.Count)
      return member;
    // The member's comments and indentation were the leading trivia of its first attribute list.
    return ((T)member.WithAttributeLists(List(lists))).WithLeadingTrivia(member.GetLeadingTrivia());
  }

  /// <summary>The CLR name of a setting's written type, as a <c>.settings</c> file names it.</summary>
  private static string SettingType(TypeSyntax type) => type.ToString().Replace("global::", "", StringComparison.Ordinal) switch {
    "string" or "String" => "System.String",
    "bool" or "Boolean" => "System.Boolean",
    "byte" or "Byte" => "System.Byte",
    "sbyte" or "SByte" => "System.SByte",
    "short" or "Int16" => "System.Int16",
    "ushort" or "UInt16" => "System.UInt16",
    "int" or "Int32" => "System.Int32",
    "uint" or "UInt32" => "System.UInt32",
    "long" or "Int64" => "System.Int64",
    "ulong" or "UInt64" => "System.UInt64",
    "float" or "Single" => "System.Single",
    "double" or "Double" => "System.Double",
    "decimal" or "Decimal" => "System.Decimal",
    "char" or "Char" => "System.Char",
    "Guid" or "TimeSpan" or "DateTime" or "DateTimeOffset" or "Color" => (type.ToString() == "Color" ? "System.Drawing." : "System.") + type,
    var written => written,
  };
}
