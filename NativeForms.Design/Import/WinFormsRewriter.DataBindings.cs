using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Hawkynt.NativeForms.Design;

// Control.DataBindings and Binding (#469): Windows Forms finds the bound members by name through reflection,
// NativeForms through BindableMember. Where Roslyn knows the data source's item type and every member of the
// path, the binding gets its members compiled (Binding.MemberPath), and a control property the toolkit does not
// bind by name gets a compiled Binding.PropertyMember; otherwise the names resolve at run time through the
// items' [Bindable] lookup, so the project's classes on the path are marked [Bindable] partial; whatever stays
// unknown is reported with its file and line.
internal sealed partial class WinFormsRewriter {
  private const string CreateMember = "global::" + Toolkit + ".BindableMember.Create";

  /// <summary>One member of a binding's path, as Roslyn resolved it.</summary>
  /// <remarks>Without a <see cref="Property"/> the step is a <c>DataRowView</c> column, or with <see cref="Table"/> a <c>DataSet</c> table.</remarks>
  private readonly record struct BindingStep(ITypeSymbol Owner, string Name, IPropertySymbol? Property, ISymbol? Changed, bool Table = false);

  /// <summary>How far Roslyn resolved a binding's path: every step, or the owner it stopped at (<see langword="null"/> when the item type itself is unknown).</summary>
  private sealed record BindingPath(IReadOnlyList<BindingStep>? Steps, ITypeSymbol? StoppedAt, string? Missing);

  /// <summary>A <c>DataBindings.Add(name, source, member, …)</c> call, or <see langword="null"/>.</summary>
  private static (ExpressionSyntax Control, SeparatedSyntaxList<ArgumentSyntax> Arguments)? DataBindingsAdd(InvocationExpressionSyntax invocation, SemanticModel model)
    => invocation is { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Add", Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "DataBindings" } bindings } }
       && invocation.ArgumentList.Arguments.Count >= 3
       && model.GetTypeInfo(invocation.ArgumentList.Arguments[0].Expression).Type?.SpecialType is SpecialType.System_String or null
        ? (bindings.Expression, invocation.ArgumentList.Arguments)
        : null;

  /// <summary>Whether <paramref name="creation"/> makes a Windows Forms <c>Binding</c>.</summary>
  private static bool IsBindingCreation(ObjectCreationExpressionSyntax creation, SemanticModel model) {
    var type = model.GetTypeInfo(creation).Type;
    return type is { TypeKind: not TypeKind.Error }
      ? type.Name == "Binding" && type.ContainingNamespace?.ToDisplayString() == Forms
      : creation.Type.ToString() is "Binding" or "System.Windows.Forms.Binding" or "global::System.Windows.Forms.Binding";
  }

  /// <summary>The control a <c>new Binding(…)</c> is added to: <c>x.DataBindings.Add(new Binding(…))</c>.</summary>
  private static ExpressionSyntax? BindingTarget(ObjectCreationExpressionSyntax creation)
    => creation.Parent is ArgumentSyntax { Parent: ArgumentListSyntax { Arguments.Count: 1, Parent: InvocationExpressionSyntax invocation } }
       && invocation.Expression is MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Add", Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "DataBindings" } bindings }
        ? bindings.Expression
        : null;

  /// <summary>
  /// The pre-pass (#469): the project's classes a binding names members of at run time, collected for
  /// <c>[Bindable]</c> — where the path stops resolving at compile time, or the member name is not a constant —
  /// and the project's controls whose own property is bound.
  /// </summary>
  private static void CollectDataBindings(CSharpCompilation compilation, IEnumerable<SyntaxTree> trees, WinFormsListBindings result) {
    foreach (var tree in trees) {
      var model = compilation.GetSemanticModel(tree);
      foreach (var node in tree.GetRoot().DescendantNodes()) {
        (ExpressionSyntax? Control, SeparatedSyntaxList<ArgumentSyntax> Arguments)? binding = node switch {
          InvocationExpressionSyntax invocation when DataBindingsAdd(invocation, model) is var (owner, arguments) => (owner, arguments),
          ObjectCreationExpressionSyntax { ArgumentList.Arguments.Count: >= 3 } creation when IsBindingCreation(creation, model) => (BindingTarget(creation), creation.ArgumentList!.Arguments),
          _ => ((ExpressionSyntax?, SeparatedSyntaxList<ArgumentSyntax>)?)null,
        };
        if (binding is not { } found)
          continue;

        var (target, args) = found;

        var item = BoundItem(args[1].Expression, model, compilation, result);
        if (model.GetConstantValue(args[2].Expression).Value is not string member) {
          if (BindableClass(item) is { } named)
            result.Bindable.Add(named);
        } else if (member.Length > 0 && Path(item, member, compilation) is { Steps: null, StoppedAt: var stop } && BindableClass(stop) is { } name) {
          result.Bindable.Add(name);
        }

        if (target is not null && model.GetConstantValue(args[0].Expression).Value is string property
            && model.GetTypeInfo(target).Type is { } control && OwnProperty(control, property) is { ContainingType: var declaring }
            && BindableClass(declaring) is { } own)
          result.Bindable.Add(own);
      }
    }
  }

  /// <summary>
  /// The item a binding to <paramref name="source"/> reads its path from: a binding source's or list's item
  /// type, a <c>DataRowView</c> for a <c>DataTable</c> or <c>DataView</c>, or the object itself (a
  /// <c>DataSet</c>, whose path starts with a table name); <see langword="null"/> when not known here.
  /// </summary>
  private static ITypeSymbol? BoundItem(ExpressionSyntax source, SemanticModel model, CSharpCompilation compilation, WinFormsListBindings? lists) {
    if (model.GetSymbolInfo(source).Symbol is { } symbol && lists?.ItemTypes.GetValueOrDefault(symbol) is { } known)
      return known;

    var type = model.GetTypeInfo(source).Type;
    if (type is null or { TypeKind: TypeKind.Error } || type.SpecialType == SpecialType.System_Object || ListKind(model, source) == "BindingSource")
      return null;
    if (IsData(type, "DataSet"))
      return type;

    return ElementType(type, compilation) ?? (IsList(type) ? null : type);
  }

  private static bool IsList(ITypeSymbol type)
    => type.SpecialType != SpecialType.System_String && type.AllInterfaces.Any(static i => i.ToDisplayString() is "System.Collections.IEnumerable");

  /// <summary>Follows <paramref name="member"/> from <paramref name="item"/>, through a list-valued member to its item, as the binding does at run time.</summary>
  private static BindingPath Path(ITypeSymbol? item, string member, CSharpCompilation compilation) {
    if (item is null)
      return new(null, null, null);

    var segments = member.Split('.');
    var steps = new List<BindingStep>();
    var owner = item;
    for (var i = 0; i < segments.Length; ++i) {
      var name = segments[i];
      if (owner.ToDisplayString() == "System.Data.DataRowView") {
        if (i != segments.Length - 1)
          return new(null, null, name); // a column's value has no members known here

        steps.Add(new(owner, name, null, null));
        break;
      }

      if (IsData(owner, "DataSet")) {
        if (i == segments.Length - 1)
          return new(null, null, name); // the table itself: bound through its list
        steps.Add(new(owner, name, null, null, Table: true));
        owner = compilation.GetTypeByMetadataName("System.Data.DataRowView")!;
        continue;
      }

      if (owner.ContainingNamespace?.ToDisplayString() == Forms)
        return new(null, null, name); // a control's property: the toolkit control resolves it by name
      if (FindPropertyIgnoringCase(owner, name) is not { } property)
        return new(null, owner, name);

      steps.Add(new(owner, property.Name, property, ChangedEvent(owner, property.Name)));
      owner = ElementType(property.Type, compilation) ?? property.Type;
    }

    return steps.Count == 0 ? new(null, null, null) : new(steps, null, null);
  }

  private static IPropertySymbol? FindPropertyIgnoringCase(ITypeSymbol type, string name) {
    if (FindProperty(type, name) is { } exact)
      return exact;

    for (var t = (ITypeSymbol?)type; t is not null; t = t.BaseType)
      foreach (var member in t.GetMembers())
        if (member is IPropertySymbol { IsStatic: false, IsIndexer: false, GetMethod.DeclaredAccessibility: Accessibility.Public } p
            && string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase))
          return FindProperty(type, p.Name);

    return null;
  }

  /// <summary>The property's <c>NameChanged</c> event (or public delegate field) of type <see cref="EventHandler"/>, which a binding listens to.</summary>
  private static ISymbol? ChangedEvent(ITypeSymbol owner, string property) {
    for (var t = (ITypeSymbol?)owner; t is not null; t = t.BaseType)
      foreach (var member in t.GetMembers(property + "Changed"))
        switch (member) {
          case IEventSymbol { IsStatic: false, DeclaredAccessibility: Accessibility.Public, Type: var type } when type.ToDisplayString() == "System.EventHandler":
          case IFieldSymbol { IsStatic: false, DeclaredAccessibility: Accessibility.Public, Type: var fieldType } when fieldType.ToDisplayString() == "System.EventHandler":
            return member;
        }

    return null;
  }

  /// <summary>A property the project declares on <paramref name="control"/> (a user control's own), or <see langword="null"/>.</summary>
  private static IPropertySymbol? OwnProperty(ITypeSymbol control, string name)
    => FindPropertyIgnoringCase(control, name) is { ContainingType: var declaring } property
       && declaring.ContainingNamespace?.ToDisplayString() != Forms && declaring.DeclaringSyntaxReferences.Length > 0
        ? property
        : null;

  /// <summary>
  /// <c>x.DataBindings.Add("Text", source, "Member", …)</c> as one statement that adds a <c>Binding</c> with
  /// its compiled members, or <see langword="null"/> to keep the call (its names resolve at run time).
  /// </summary>
  private string? DataBindingStatement(InvocationExpressionSyntax invocation, ExpressionSyntax control, SeparatedSyntaxList<ArgumentSyntax> arguments) {
    var members = this.CompiledBinding(invocation, control, arguments);
    if (members.Count == 0)
      return null;

    var args = string.Join(", ", arguments.Select(a => a.NameColon?.Name.Identifier.ValueText == "updateMode"
      ? "dataSourceUpdateMode: " + this.Visit(a.Expression)
      : this.Visit(a)!.ToString()));
    return $"{this.Visit(control)}.DataBindings.Add(new global::{Toolkit}.Binding({args}) {{ {string.Join(", ", members)} }});";
  }

  /// <summary>
  /// A <c>DataBindings.Add(name, source, member, …)</c> whose result is used (an expression body, a local, a
  /// return): it stays the call that returns the binding, with its compiled members as the <c>memberPath</c> and
  /// <c>propertyMember</c> arguments; <see langword="null"/> when there are none to pass, or it is a statement.
  /// </summary>
  private InvocationExpressionSyntax? DataBindingValue(InvocationExpressionSyntax invocation) {
    if (invocation.Parent is ExpressionStatementSyntax || DataBindingsAdd(invocation, model) is not var (control, arguments))
      return null;

    var members = this.CompiledBinding(invocation, control, arguments);
    if (members.Count == 0)
      return null;

    var visited = (InvocationExpressionSyntax)base.VisitInvocationExpression(invocation)!;
    // MemberPath = […] and PropertyMember = … as the named arguments memberPath: […] and propertyMember: ….
    var passed = members.Select(static m => {
      var split = m.IndexOf(" = ", StringComparison.Ordinal);
      return $"{char.ToLowerInvariant(m[0])}{m[1..split]}: {m[(split + 3)..]}";
    });
    var list = visited.ArgumentList.ToString();
    return visited.WithArgumentList(ParseArgumentList($"{list[..^1]}, {string.Join(", ", passed)})").WithTriviaFrom(visited.ArgumentList));
  }

  /// <summary><c>new Binding(…)</c> with its compiled members as an initializer, or <see langword="null"/> to keep it as it is.</summary>
  private ObjectCreationExpressionSyntax? BindingCreation(ObjectCreationExpressionSyntax node, ObjectCreationExpressionSyntax visited) {
    if (node.ArgumentList is not { Arguments.Count: >= 3 } list || !IsBindingCreation(node, model))
      return null;

    var members = this.CompiledBinding(node, BindingTarget(node), list.Arguments);
    if (members.Count == 0)
      return null;

    var existing = visited.Initializer?.Expressions.Select(static e => e.ToString()) ?? [];
    var text = $"{visited.WithInitializer(null).WithoutTrivia()} {{ {string.Join(", ", [.. existing, .. members])} }}";
    return ((ObjectCreationExpressionSyntax)ParseExpression(text)).WithTriviaFrom(node);
  }

  /// <summary>The <c>MemberPath</c> and <c>PropertyMember</c> initializers a binding gets; what stays to the run-time lookup is recorded.</summary>
  private List<string> CompiledBinding(SyntaxNode node, ExpressionSyntax? control, SeparatedSyntaxList<ArgumentSyntax> arguments) {
    List<string> members = [];
    var where = node is InvocationExpressionSyntax ? "DataBindings.Add" : "Binding";
    var compilation = (CSharpCompilation)model.Compilation;

    var memberText = model.GetConstantValue(arguments[2].Expression).Value as string;
    var item = BoundItem(arguments[1].Expression, model, compilation, this.Lists);
    if (memberText is null) {
      this.Record(node, where, BindableClass(item) is null
        ? $"The member is named at run time through the items' [Bindable] lookup; the item type ({item?.ToDisplayString() ?? "not known here"}) is not a class of this project the importer can mark, so implement IBindableItem on it or bind with compiled members (MemberPath)."
        : $"The member is named at run time, through the [Bindable] lookup of {item!.Name}.",
        BindableClass(item) is null ? MigrationOutcome.NeedsAttention : MigrationOutcome.Adjusted);
    } else if (memberText.Length > 0) {
      var path = Path(item, memberText, compilation);
      if (path.Steps is { } steps)
        members.Add("MemberPath = [" + string.Join(", ", steps.Select(Render)) + "]");
      else if (path.StoppedAt is { } stop && BindableClass(stop) is null)
        this.Record(node, where, $"{stop.ToDisplayString()} has no public readable property \"{path.Missing}\" known here, and it is not a class of this project the importer can mark [Bindable]; check the member name, or bind with compiled members (MemberPath).", MigrationOutcome.NeedsAttention);
      else if (path.StoppedAt is { } marked)
        this.Record(node, where, $"\"{path.Missing}\" is looked up by name at run time, through the [Bindable] lookup of {marked.Name}.");
      else if (path.StoppedAt is null && path.Missing is null && item is null)
        this.Record(node, where, $"The data source's item type is not known here, so \"{memberText}\" is looked up by name at run time through the items' [Bindable] lookup; mark the item class [Bindable] (and partial), or bind with compiled members (MemberPath).", MigrationOutcome.NeedsAttention);
    }

    if (model.GetConstantValue(arguments[0].Expression).Value is string property && control is not null
        && model.GetTypeInfo(control).Type is { TypeKind: not TypeKind.Error } controlType
        && OwnProperty(controlType, property) is null
        && !ControlBindingMembers.Names.Contains(property, StringComparer.OrdinalIgnoreCase)) {
      if (this.PropertyMember(controlType, property) is { } compiled)
        members.Add("PropertyMember = " + compiled);
      else
        this.Record(node, where, $"{controlType.Name}.{property} is not a property the toolkit binds by name, nor one the mapping carries over as it is; bind it with a compiled PropertyMember.", MigrationOutcome.NeedsAttention);
    }

    if (members.Count > 0)
      this.Record(node, where, "Bound through compiled members, with no lookup at run time.");
    return members;
  }

  /// <summary>A compiled member for a toolkit control property the mapping carries over as it is.</summary>
  private string? PropertyMember(ITypeSymbol control, string name) {
    INamedTypeSymbol? forms = null;
    for (var t = control as INamedTypeSymbol; t is not null; t = t.BaseType)
      if (t.ContainingNamespace?.ToDisplayString() == Forms && Mapping.FindType(t.ToDisplayString()) is { Target: not null }) {
        forms = t;
        break;
      }

    if (forms is null || FindPropertyIgnoringCase(forms, name) is not { } property
        || Mapping.FindProperty(forms.ToDisplayString(), property.Name) is not { Kind: WinFormsMemberKind.Same }
        || this.TargetType(forms.ToDisplayString()) is not { } target)
      return null;

    var text = $"{CreateMember}({Literal(property.Name)}, static (global::{target} c) => c.{CodeNames.Escape(property.Name)}";
    if (property.SetMethod is { DeclaredAccessibility: Accessibility.Public, IsInitOnly: false })
      text += $", static (c, v) => c.{CodeNames.Escape(property.Name)} = v";
    if (Mapping.FindEvent(forms.ToDisplayString(), property.Name + "Changed") is { Kind: WinFormsMemberKind.Same })
      text += (property.SetMethod is null ? ", null" : "") + $", static (c, h) => c.{property.Name}Changed += h, static (c, h) => c.{property.Name}Changed -= h";
    return text + ")";
  }

  private static string Render(BindingStep step) {
    var name = Literal(step.Name);
    var owner = step.Owner.WithNullableAnnotation(NullableAnnotation.NotAnnotated).ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
    if (step.Table)
      return $"{CreateMember}({name}, static ({owner} o) => o.Tables[{name}])";
    if (step.Property is null)
      return $"{CreateMember}({name}, static ({owner} o) => o[{name}], static (o, v) => o[{name}] = v)";

    var escaped = CodeNames.Escape(step.Name);
    var text = $"{CreateMember}({name}, static ({owner} o) => o.{escaped}";
    var writes = step.Property.SetMethod is { DeclaredAccessibility: Accessibility.Public, IsInitOnly: false } && step.Owner.IsReferenceType;
    if (writes)
      text += $", static (o, v) => o.{escaped} = v";
    if (step.Changed is { } changed && step.Owner.IsReferenceType)
      text += (writes ? "" : ", null") + $", static (o, h) => o.{CodeNames.Escape(changed.Name)} += h, static (o, h) => o.{CodeNames.Escape(changed.Name)} -= h";
    return text + ")";
  }

  private static string Literal(string text) => SymbolDisplay.FormatLiteral(text, quote: true);
}
