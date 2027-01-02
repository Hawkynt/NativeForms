using System.Globalization;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Hawkynt.NativeForms.Design;

/// <summary>A statement of the designer code that stands for a binding, or that one needs.</summary>
/// <param name="Code">The statement.</param>
/// <param name="Line">The binding's line in the view.</param>
/// <param name="Item">The member it was on.</param>
/// <param name="Source">The binding as written.</param>
/// <param name="Result">What it reads, for the report; <see langword="null"/> for a statement that only helps another one.</param>
internal sealed record BindingStatement(string Code, int Line, string Item, string Source, string? Result = null);

/// <summary>
/// Turns the bindings of WPF views into compiled ones (#484): finds the type of each data context in the markup and in the code,
/// and every name of a path in that type. <c>docs/designer.md</c> ("WPF data bindings") has the rules.
/// </summary>
/// <param name="root">The folder the report's paths start from.</param>
/// <param name="resources">The project's resources.</param>
internal sealed partial class ViewBindings(string root, XamlResources resources) {
  /// <summary>The class the converted views share their converters, their common objects and the culture in.</summary>
  internal const string SharedClass = "NativeFormsBindings";

  /// <summary>The types of WPF that converters and view models use, where the project has one that does.</summary>
  internal const string WpfTypes = """
    // Types of WPF that value converters and view models are written against.
    namespace System.Windows {
      public enum Visibility : byte { Visible, Hidden, Collapsed }

      public sealed class DependencyProperty {
        private DependencyProperty() { }

        /// <summary>A converter's answer for "no value". It shows as an empty text.</summary>
        public static readonly object UnsetValue = new DependencyProperty();
        public override string ToString() => "";
      }
    }

    namespace System.Windows.Data {
      public interface IValueConverter {
        object Convert(object value, System.Type targetType, object parameter, System.Globalization.CultureInfo culture);
        object ConvertBack(object value, System.Type targetType, object parameter, System.Globalization.CultureInfo culture);
      }

      public interface IMultiValueConverter {
        object Convert(object[] values, System.Type targetType, object parameter, System.Globalization.CultureInfo culture);
        object[] ConvertBack(object value, System.Type[] targetTypes, object parameter, System.Globalization.CultureInfo culture);
      }

      public sealed class Binding {
        private Binding() { }

        /// <summary>A converter's answer for "leave the source as it is".</summary>
        public static readonly object DoNothing = new Binding();
        public override string ToString() => "";
      }

      [System.AttributeUsage(System.AttributeTargets.Class, AllowMultiple = true)]
      public sealed class ValueConversionAttribute(System.Type sourceType, System.Type targetType) : System.Attribute {
        public System.Type SourceType => sourceType;
        public System.Type TargetType => targetType;
        public System.Type ParameterType { get; set; }
      }
    }

    namespace System.Windows.Markup {
      public abstract class MarkupExtension {
        public abstract object ProvideValue(System.IServiceProvider serviceProvider);
      }
    }
    """;

  private const string Culture = SharedClass + ".Culture";
  private static readonly SymbolDisplayFormat _full = SymbolDisplayFormat.FullyQualifiedFormat;

  /// <summary>What a binding can say that the import reads; the rest is reported by name.</summary>
  private static readonly string[] _read = [
    "Path", "Mode", "UpdateSourceTrigger", "Converter", "ConverterParameter", "ConverterCulture", "StringFormat", "FallbackValue", "TargetNullValue", "ElementName", "RelativeSource", "Source",
  ];

  /// <summary>The type of a data context, or why it is not known.</summary>
  private sealed record ContextType(ITypeSymbol? Type, string Why);

  /// <summary>Where a path starts.</summary>
  /// <param name="Type">The type there.</param>
  /// <param name="Arguments">The arguments of <c>BindPath</c> that name it.</param>
  /// <param name="Names">What is left of the path.</param>
  private sealed record Start(ITypeSymbol Type, string[] Arguments, string[] Names) {
    /// <summary>The control it is, and its member, when it is one.</summary>
    internal MarkupScope? Control { get; init; }
    internal BoundMember? Member { get; init; }
  }

  /// <summary>A path that was found.</summary>
  private sealed record Found(string SourceType, string Path, string[] Owners, string Value, ITypeSymbol Type, bool CanWrite, string[] Arguments);

  private sealed class UnresolvedException(string why) : Exception(why);

  private readonly Dictionary<MarkupScope, ContextType> _contexts = new(ReferenceEqualityComparer.Instance);
  private readonly Dictionary<(string View, string Element), List<ITypeSymbol>> _assigned = [];
  private readonly Dictionary<XamlObject, string> _objects = new(ReferenceEqualityComparer.Instance);
  private readonly HashSet<MarkupScope> _bridged = new(ReferenceEqualityComparer.Instance);
  private readonly HashSet<string> _sharedNames = new(StringComparer.Ordinal) { "Culture", "CultureOf", SharedClass };
  private CSharpCompilation _compilation = null!;
  private MarkupView _view = null!;
  private bool _followsUser;
  private bool _isUsed;

  /// <summary>The fields of <see cref="SharedClass"/>.</summary>
  internal List<(string Name, string Type, string Value)> Shared { get; } = [];

  /// <summary>The code of <see cref="SharedClass"/>; <see langword="null"/> when no binding needs it.</summary>
  internal string? SharedSource => !_isUsed ? null : $$"""
    /// <summary>What the bindings of the converted views share.</summary>
    internal static class {{SharedClass}} {
      /// <summary>The culture bindings read and write numbers and dates in. {{(_followsUser ? "The project sets WPF's to that of the user." : "WPF takes en-US unless it is told otherwise; set CultureInfo.CurrentCulture to follow the user.")}}</summary>
      internal static readonly System.Globalization.CultureInfo Culture = {{(_followsUser ? "System.Globalization.CultureInfo.CurrentCulture" : "CultureOf(\"en-US\")")}};

      /// <summary>A culture by its name; the invariant one where the application runs without the data of the others.</summary>
      internal static System.Globalization.CultureInfo CultureOf(string name) {
        try {
          return System.Globalization.CultureInfo.GetCultureInfo(name);
        } catch (System.Globalization.CultureNotFoundException) {
          return System.Globalization.CultureInfo.InvariantCulture;
        }
      }

    {{string.Concat(this.Shared.Select(static f => $"  internal static readonly {f.Type} {f.Name} = {f.Value};\n"))}}}
    """;

  /// <summary>Whether code lets WPF write numbers and dates as the user has them.</summary>
  internal static bool FollowsUser(string code) => code.Contains("LanguageProperty.OverrideMetadata", StringComparison.Ordinal);

  /// <summary>Gives each view the statements for its bindings, and the report what there is to do by hand.</summary>
  /// <param name="views">The views.</param>
  /// <param name="files">The project's C# files.</param>
  /// <param name="token">Ends the work.</param>
  internal void Resolve(List<MarkupView> views, IEnumerable<string> files, CancellationToken token) {
    if (!views.Exists(static v => v.Bindings.Count > 0 || v.Commands.Count > 0 || v.Scopes.Any(static s => s.Context is not null)))
      return;

    var texts = files.Select(f => File.ReadAllText(Path.Combine(root, f))).ToArray();
    _followsUser = Array.Exists(texts, FollowsUser);
    var trees = texts.Append(ViewCode.Imports).Append(WpfTypes).Append(WpfCommands.Types).Select(t => CSharpSyntaxTree.ParseText(t, cancellationToken: token)).ToArray();
    _compilation = CSharpCompilation.Create("ViewBindings", trees, [.. WinFormsConverter.Platform.Value, MetadataReference.CreateFromFile(typeof(Control).Assembly.Location)], new(OutputKind.DynamicallyLinkedLibrary));
    this.ReadAssignments(trees, token);

    foreach (var view in views.Where(static v => v.IsWpf)) {
      token.ThrowIfCancellationRequested();
      _view = view;
      foreach (var scope in view.Scopes.Where(static s => s.Context is not null))
        this.SetContext(scope);
      foreach (var binding in view.Bindings)
        if (!this.Attempt(binding.Node, binding.Line, binding.Member.Name, () => this.Convert(binding)))
          if (binding.Member.Value == BoundValue.Command)
            _lost.Add(binding.Scope);
          else if (binding.Member.Value == BoundValue.Items)
            foreach (var name in MarkupView.ItemPaths)
              if (binding.Scope.Element.Get(name) is { } path)
                view.Record(binding.Scope.Element.LineOf(name), name, $"Review {binding.Scope.Element.Kind}.{name} = {path} in the original view.");
      this.ResolveCommands();
    }
  }

  private void Emit(XamlObject node, int line, string item, string code, string? result = null) => this.Emit(SourceOf(node), line, item, code, result);

  private void Emit(string source, int line, string item, string code, string? result = null) => _view.BindingStatements.Add(new(code, line, item, source, result));

  internal static string SourceOf(XamlObject node) => node.Source ?? $"<{node.Type.Name}>";

  /// <summary>Converts one binding, or says what is in the way. What it emitted until then goes.</summary>
  private bool Attempt(XamlObject node, int line, string item, Action convert) => this.Attempt(SourceOf(node), line, item, convert);

  private bool Attempt(string source, int line, string item, Action convert) {
    var before = _view.BindingStatements.Count;
    try {
      convert();
      return true;
    } catch (UnresolvedException e) {
      _view.BindingStatements.RemoveRange(before, _view.BindingStatements.Count - before);
      _view.Record(line, item, $"Recreate the binding, resource or expression {source}. {e.Message}");
      return false;
    }
  }

  // --- Data contexts -------------------------------------------------------------------------------

  /// <summary>Notes the types of what the code assigns to <c>DataContext</c>, for the view or for one of its elements.</summary>
  private void ReadAssignments(SyntaxTree[] trees, CancellationToken token) {
    foreach (var tree in trees) {
      SemanticModel? model = null;
      foreach (var assignment in tree.GetRoot(token).DescendantNodes().OfType<AssignmentExpressionSyntax>().Where(static a => a.IsKind(SyntaxKind.SimpleAssignmentExpression))) {
        var receiver = assignment.Left switch {
          IdentifierNameSyntax { Identifier.ValueText: "DataContext" } => null,
          MemberAccessExpressionSyntax { Name.Identifier.ValueText: "DataContext" } access => access.Expression,
          _ => assignment,
        };
        if (receiver == assignment)
          continue;

        model ??= _compilation.GetSemanticModel(tree);
        var within = assignment.Ancestors().OfType<TypeDeclarationSyntax>().FirstOrDefault();
        var around = within is null ? "" : model.GetDeclaredSymbol(within, token)?.ToDisplayString() ?? "";
        var (view, element) = receiver switch {
          null when assignment.Parent is InitializerExpressionSyntax { Parent: ExpressionSyntax created } => (model.GetTypeInfo(created, token).Type?.ToDisplayString() ?? "", ""),
          null or ThisExpressionSyntax => (around, ""),
          _ when model.GetTypeInfo(receiver, token).Type is { TypeKind: not TypeKind.Error } type => (type.ToDisplayString(), ""),
          IdentifierNameSyntax name => (around, name.Identifier.ValueText),
          MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax, Name: var name } => (around, name.Identifier.ValueText),
          _ => ("", ""),
        };
        if (view.Length > 0 && this.TypeOf(model, assignment.Right, token) is { } value) {
          if (!_assigned.TryGetValue((view, element), out var types))
            _assigned[(view, element)] = types = [];
          if (!types.Contains(value, SymbolEqualityComparer.Default))
            types.Add(value);
        }
      }
    }
  }

  /// <summary>The type of what is assigned. A call the project has from a package, such as <c>services.GetRequiredService&lt;T>()</c>, gives its type argument.</summary>
  private ITypeSymbol? TypeOf(SemanticModel model, ExpressionSyntax value, CancellationToken token) {
    if (model.GetTypeInfo(value, token).Type is { TypeKind: not TypeKind.Error, SpecialType: not SpecialType.System_Object } type)
      return type;

    var called = (value as InvocationExpressionSyntax)?.Expression;
    return (called is MemberAccessExpressionSyntax access ? access.Name : called) is GenericNameSyntax { TypeArgumentList.Arguments: [var only] } && model.GetTypeInfo(only, token).Type is { TypeKind: not TypeKind.Error } named ? named : null;
  }

  /// <summary>The type of an element's data context: what it sets itself, what the code does, what the designer was told, else that around it.</summary>
  private ContextType ContextOf(MarkupScope scope) {
    if (_contexts.TryGetValue(scope, out var known))
      return known;

    _contexts[scope] = new(null, "The data context refers to itself.");
    return _contexts[scope] = Find();

    ContextType Find() {
      if (scope.Context is { } written)
        try {
          return new(this.ContextValue(scope, written).Type, "");
        } catch (UnresolvedException e) {
          return Hint() ?? new(null, e.Message);
        }

      var name = $"{_view.Namespace}.{_view.ClassName}";
      if (_assigned.GetValueOrDefault((name, scope.Outer is null ? "" : scope.Element.Get("Name") ?? "-")) is [var first, .. var others]) {
        if (others.Count > 0)
          _view.Record(scope.Element.Line, "DataContext", $"The code sets data contexts of several types. The bindings are for {first.ToDisplayString()}; recreate them for {string.Join(", ", others.Select(static o => o.ToDisplayString()))}.");
        return new(first, "");
      }

      if (Hint() is { } hint)
        return hint;
      if (scope.Outer is { } outer)
        return this.ContextOf(outer);
      return _compilation.GetTypeByMetadataName(name) is { } type && Members(type, "ViewModel").FirstOrDefault() is { } member
        ? new(member is IPropertySymbol property ? property.Type : ((IFieldSymbol)member).Type, "")
        : new(null, "The type of its data context is not known: neither the view nor the code sets one.");
    }

    ContextType? Hint()
      => scope.DesignContext is { } design && design.Type.Name == "DesignInstance" && (design["Type"] ?? design.Arguments.FirstOrDefault())?.Value is { } value
        && (value is XamlObject { Type.Name: "Type" } type ? type.Text("TypeName") : (value as XamlText)?.Text) is { } text && design.TypeNamed(text) is { } named && this.Type(named) is { } found
        ? new(found, "") : null;
  }

  /// <summary>The value a data context is set to, for one that is no binding along the context around it.</summary>
  private (ITypeSymbol Type, string? Code, Found? Binding) ContextValue(MarkupScope scope, XamlObject written) {
    if (written.Type.Name == "Binding") {
      if (written["Converter"] is not null)
        throw new UnresolvedException("The type its converter gives is not known.");

      var found = this.Find(scope, written, isContext: true);
      return (found.Type, null, found);
    }

    return this.ObjectOf(scope, written, isOwn: true) is var (type, code) ? (type, code, null) : default;
  }

  private void SetContext(MarkupScope scope)
    => this.Attempt(scope.Context!, scope.Element.LineOf("DataContext"), "DataContext", () => {
      var node = scope.Context!;
      var (type, code, found) = this.ContextValue(scope, node);
      var line = scope.Element.LineOf("DataContext");
      if (found is null)
        this.Emit(node, line, "DataContext", $"{scope.Target}.DataContext = {code};", type.ToDisplayString());
      else {
        this.Bridge(scope.Outer ?? scope);
        this.Emit(node, line, "DataContext", Call(scope, found, "object", found.Value, "DataContext", []), type.ToDisplayString());
      }
    });

  /// <summary>Hands the data context to what is in no other control, such as the content of a pop-up.</summary>
  private void Bridge(MarkupScope? scope) {
    for (; scope is not null && scope.Context is null; scope = scope.Outer)
      if (scope is { IsDetached: true, Outer: { } outer } && _bridged.Add(scope))
        _view.BindingStatements.Insert(0, new($"{scope.Target}.BindPath<{scope.Type}, object, object>(\".\", [], s => s, (c, v) => c.DataContext = v, context: {outer.Target});", scope.Element.Line, "DataContext", "of the pop-up"));
  }

  // --- Objects -------------------------------------------------------------------------------------

  /// <summary>A type of the project by its name in XAML.</summary>
  private INamedTypeSymbol? Type(XamlTypeName name)
    => name.ClrNamespace is { } space ? _compilation.GetTypeByMetadataName(space.Length == 0 ? name.Name : $"{space}.{name.Name}")
      : _compilation.GetSymbolsWithName(name.Name, SymbolFilter.Type).OfType<INamedTypeSymbol>().ToArray() is [var only] ? only
      : name.Name is "RoutedCommand" or "RoutedUICommand" ? _compilation.GetTypeByMetadataName($"{WpfCommands.Space}.{name.Name}") : null;

  /// <summary>An object a view names: one it makes, a resource, a static member, or itself.</summary>
  /// <param name="scope">The element that names it.</param>
  /// <param name="written">How.</param>
  /// <param name="isOwn">Whether an element written in place is made there and not shared.</param>
  private (ITypeSymbol Type, string Code) ObjectOf(MarkupScope scope, XamlObject written, bool isOwn = false) {
    var value = scope.Element.Follow(written) as XamlObject ?? throw new UnresolvedException("The resource is not there, or is a plain value.");
    if (value is { Form: XamlForm.Extension, Type.Name: "Static" }) {
      var name = (value["Member"] ?? value.Arguments.FirstOrDefault())?.Text ?? "";
      var dot = name.LastIndexOf('.');
      if (dot > 0 && value.TypeNamed(name[..dot]) is { } owner && this.Type(owner) is { } type && Members(type, name[(dot + 1)..], isStatic: true).FirstOrDefault() is { } member)
        return (member is IPropertySymbol property ? property.Type : ((IFieldSymbol)member).Type, $"{type.ToDisplayString(_full)}.{CodeNames.Escape(member.Name)}");
      throw new UnresolvedException($"The project has no {name}.");
    }

    if (this.Type(value.Type) is not { } made)
      throw new UnresolvedException(value.Form == XamlForm.Extension ? "The import does not evaluate this expression." : $"The project has no type {value.Type}.");

    resources.Take(value);
    if (isOwn && value == written && value.Form == XamlForm.Element)
      return (made, this.New(value, made));
    if (_objects.TryGetValue(value, out var known))
      return (made, known);

    // A converter is the same for everybody; what else a view has among its resources is its own.
    var label = value.Directive("Key")?.Text ?? value.Type.Name;
    label = CodeNames.IsValid(label) ? char.ToLowerInvariant(label[0]) + label[1..] : char.ToLowerInvariant(made.Name[0]) + made.Name[1..];
    if (CodeNames.Escape(label) != label)
      label += "Object";
    var code = this.New(value, made);
    if (Is(made, "System.Windows.Data.IValueConverter") || resources.IsShared(value)) {
      var unique = label;
      for (var i = 2; !_sharedNames.Add(unique); ++i)
        unique = label + i.ToString(CultureInfo.InvariantCulture);
      this.Shared.Add((unique, made.ToDisplayString(_full), code));
      _isUsed = true;
      return (made, _objects[value] = $"{SharedClass}.{unique}");
    }

    var field = _view.FieldName(label);
    _view.ResourceFields.Add((field, made.ToDisplayString(_full), code));
    return (made, _objects[value] = "this." + field);
  }

  /// <summary>Makes an object with the members that are written on it.</summary>
  private string New(XamlObject node, INamedTypeSymbol type) {
    if (type.IsAbstract || !type.InstanceConstructors.Any(static c => c.Parameters.All(static p => p.IsOptional || p.IsParams) && c.DeclaredAccessibility is Accessibility.Public or Accessibility.Internal))
      throw new UnresolvedException($"{type.ToDisplayString()} has no constructor without parameters.");

    var members = node.Members.Where(static m => m.Kind != XamlMemberKind.Directive).Select(m
      => m.Text is { } text && Members(type, m.Name).OfType<IPropertySymbol>().FirstOrDefault() is { SetMethod: not null } property && Literal(property.Type, text) is { } value
        ? $"{CodeNames.Escape(m.Name)} = {value}"
        : throw new UnresolvedException($"Set {m.Name} of {type.ToDisplayString()} by hand.")).ToArray();
    return $"new {type.ToDisplayString(_full)}{(members.Length == 0 ? "()" : $" {{ {string.Join(", ", members)} }}")}";
  }

  /// <summary>A text of the markup as a value of a type; <see langword="null"/> when it is none.</summary>
  private static string? Literal(ITypeSymbol type, string text) {
    type = Bare(type);
    if (type.TypeKind == TypeKind.Enum)
      return type.GetMembers(text.Trim()).OfType<IFieldSymbol>().Any() ? $"{type.ToDisplayString(_full)}.{CodeNames.Escape(text.Trim())}" : null;
    return type.SpecialType switch {
      SpecialType.System_String or SpecialType.System_Object => SymbolDisplay.FormatLiteral(text, true),
      SpecialType.System_Boolean => bool.TryParse(text, out var flag) ? flag ? "true" : "false" : null,
      SpecialType.System_Int32 or SpecialType.System_Int64 or SpecialType.System_Int16 or SpecialType.System_Byte => long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var whole) ? whole.ToString(CultureInfo.InvariantCulture) : null,
      SpecialType.System_Double or SpecialType.System_Single or SpecialType.System_Decimal => decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
        ? number.ToString(CultureInfo.InvariantCulture) + type.SpecialType switch { SpecialType.System_Single => "F", SpecialType.System_Decimal => "M", _ => "D" } : null,
      _ => null,
    };
  }

  // --- Types ---------------------------------------------------------------------------------------

  private static ITypeSymbol Bare(ITypeSymbol type) => type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T, TypeArguments: [var inner] } ? inner : type;
  private static bool CanBeNull(ITypeSymbol type) => type.IsReferenceType || !SymbolEqualityComparer.Default.Equals(Bare(type), type);
  private static bool Is(ITypeSymbol type, string name) => type.ToDisplayString() == name || type.AllInterfaces.Any(i => i.ToDisplayString() == name);

  /// <summary>The fields and properties of a name, those of the base types and interfaces too, the nearest first.</summary>
  private static IEnumerable<ISymbol> Members(ITypeSymbol type, string name, bool isStatic = false) {
    for (var at = type; at is not null; at = at.BaseType)
      foreach (var member in at.GetMembers(name))
        if (member.IsStatic == isStatic && member is IPropertySymbol { GetMethod: not null, IsIndexer: false } or IFieldSymbol)
          yield return member;
    if (type.TypeKind == TypeKind.Interface)
      foreach (var inherited in type.AllInterfaces.SelectMany(i => i.GetMembers(name)).OfType<IPropertySymbol>().Where(static p => p.GetMethod is not null))
        yield return inherited;
  }

  /// <summary>The type of the items of a sequence.</summary>
  private static ITypeSymbol? ItemOf(ITypeSymbol type) => type is IArrayTypeSymbol array ? array.ElementType
    : type.AllInterfaces.Append(type).OfType<INamedTypeSymbol>().FirstOrDefault(static i => i.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_IEnumerable_T)?.TypeArguments[0];
}
