using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Hawkynt.NativeForms.Design.Tests;

internal static partial class WinFormsMappingValidator {
  /// <summary>
  /// The WinForms defaults the importer writes out (#546): each on a mapped member, each compiling as WinForms
  /// code, each agreeing with the member's <c>[DefaultValue]</c> where WinForms states one, and each condition a
  /// WinForms property of the type.
  /// </summary>
  private static void ValidateDefaults(WinFormsTypeMap type, WinFormsReference reference, List<string> problems) {
    var source = reference.Source(type.Source);
    foreach (var p in type.Properties.Where(p => p.WinFormsDefault is not null)) {
      var where = $"{type.Name}.{p.Source}";
      if (!p.IsMapped)
        problems.Add($"{where}: a WinForms default is written out only for a mapped member.");
      if (source is null || WinFormsReference.Property(source, p.Source) is not { } property)
        continue;

      foreach (var condition in p.WinFormsDefaultWhen.Where(w => WinFormsReference.Property(source, w) is null))
        problems.Add($"{where}: the condition {condition} is no WinForms property of {type.Name}.");

      var code = $"static class __Check {{ static void M(global::{type.Source} target) {{ target.{p.Source} = {p.WinFormsDefault}; }} }}";
      var tree = CSharpSyntaxTree.ParseText(code);
      var compilation = reference.WinForms.AddSyntaxTrees(tree).WithOptions(new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
      var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
      foreach (var error in errors)
        problems.Add($"{where} (WinForms default): {error.GetMessage(CultureInfo.InvariantCulture)}");
      if (errors.Count > 0 || Stated(property) is not { } stated)
        continue;

      var value = tree.GetRoot().DescendantNodes().OfType<AssignmentExpressionSyntax>().Single().Right;
      var written = compilation.GetSemanticModel(tree).GetConstantValue(value);
      if (written.HasValue && !Equals(written.Value, stated.Value))
        problems.Add($"{where}: WinForms' default is {Describe(stated)}, not {p.WinFormsDefault}.");
    }
  }

  /// <summary>The <c>[DefaultValue]</c> of a property or the one it overrides, when it states a single constant.</summary>
  private static TypedConstant? Stated(IPropertySymbol property) {
    for (var p = property; p is not null; p = p.OverriddenProperty)
      if (p.GetAttributes().FirstOrDefault(a => a.AttributeClass?.ToDisplayString() == "System.ComponentModel.DefaultValueAttribute") is { ConstructorArguments: [var value] })
        return value;

    return null;
  }

  private static string Describe(TypedConstant value)
    => value.Kind == TypedConstantKind.Enum && value.Type is INamedTypeSymbol e
      && e.GetMembers().OfType<IFieldSymbol>().FirstOrDefault(f => f.HasConstantValue && Equals(f.ConstantValue, value.Value)) is { } member
      ? member.Name : string.Format(CultureInfo.InvariantCulture, "{0}", value.Value);
}
