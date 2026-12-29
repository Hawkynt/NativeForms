using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Hawkynt.NativeForms.Design;

// The type a new() creates, read from where it stands (#1124).
internal static partial class WinFormsLegacy {
  /// <summary>A type as the project writes it, and whether the file it is written in uses the WinForms namespace.</summary>
  private readonly record struct Written(TypeSyntax Type, bool UsesForms) {
    /// <summary>The type of a nullable reference or value.</summary>
    public Written Bare => this.Type is NullableTypeSyntax nullable ? this with { Type = nullable.ElementType } : this;

    /// <summary>The generic arguments of <c>List&lt;T&gt;</c>, or none.</summary>
    public IReadOnlyList<TypeSyntax> Arguments => (this.Bare.Type switch {
      GenericNameSyntax generic => generic,
      QualifiedNameSyntax { Right: GenericNameSyntax generic } => generic,
      AliasQualifiedNameSyntax { Name: GenericNameSyntax generic } => generic,
      _ => null,
    })?.TypeArgumentList.Arguments.ToList() ?? [];

    /// <summary>What an array or a generic collection holds; of a dictionary, its values.</summary>
    public Written? Element => this.Bare.Type is ArrayTypeSyntax array
      ? this with { Type = array.RankSpecifiers.Count > 1 ? array.WithRankSpecifiers(array.RankSpecifiers.RemoveAt(0)) : array.ElementType }
      : this.Arguments is [.., var last] ? this with { Type = last } : null;
  }

  private sealed partial class Project {
    /// <summary>The members of a name a class or its bases in the project declare, each with its file's use of the namespace.</summary>
    public IEnumerable<(MemberDeclarationSyntax Member, bool UsesForms)> MembersNamed(ClassModel? model, string name) {
      HashSet<ClassModel> seen = [];
      for (; model is not null && seen.Add(model); model = model.BaseType is { } type ? this.ClassNamed(type) : null) {
        var found = model.Parts.SelectMany(p => p.Type.Members.Where(m => Names(m, name)).Select(m => (m, this.UsesForms(p.Tree)))).ToList();
        if (found.Count > 0)
          return found;
      }
      return [];

      static bool Names(MemberDeclarationSyntax member, string name) => member switch {
        BaseFieldDeclarationSyntax field => field.Declaration.Variables.Any(v => v.Identifier.ValueText == name),
        PropertyDeclarationSyntax property => property.Identifier.ValueText == name,
        MethodDeclarationSyntax method => method.Identifier.ValueText == name,
        _ => false,
      };
    }

    /// <summary>The type a field, property or method of a class gives, or <see langword="null"/>.</summary>
    public Written? TypeOfMember(ClassModel? model, string name) {
      foreach (var (member, usesForms) in this.MembersNamed(model, name))
        return member switch {
          BaseFieldDeclarationSyntax field => new(field.Declaration.Type, usesForms),
          PropertyDeclarationSyntax property => new(property.Type, usesForms),
          MethodDeclarationSyntax method => new(method.ReturnType, usesForms),
          _ => null,
        };
      return null;
    }
  }

  private sealed partial class Speller {
    /// <summary>
    /// The type a target-typed <c>new()</c> creates: that of the declaration, the variable or member it is assigned to, the
    /// parameter it is passed for, what the collection around it holds or what the member returns. <see langword="null"/>
    /// where the project's own declarations do not tell.
    /// </summary>
    private Written? Target(ExpressionSyntax value) {
      switch (value.Parent) {
        case ParenthesizedExpressionSyntax or PostfixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.SuppressNullableWarningExpression }:
          return this.Target((ExpressionSyntax)value.Parent);
        case ConditionalExpressionSyntax conditional when conditional.Condition != value:
          return this.Target(conditional) ?? this.TypeOf(conditional.WhenTrue == value ? conditional.WhenFalse : conditional.WhenTrue);
        case SwitchExpressionArmSyntax { Parent: SwitchExpressionSyntax choice } arm when arm.Expression == value:
          return this.Target(choice);
        case BinaryExpressionSyntax { RawKind: (int)SyntaxKind.CoalesceExpression } either when either.Right == value:
          return this.TypeOf(either.Left);
        case CastExpressionSyntax cast:
          return this.Own(cast.Type);
        case EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax { Parent: VariableDeclarationSyntax { Type.IsVar: false } declaration } }:
          return this.Own(declaration.Type);
        case EqualsValueClauseSyntax { Parent: PropertyDeclarationSyntax property }:
          return this.Own(property.Type);
        case ArrowExpressionClauseSyntax or ReturnStatementSyntax or YieldStatementSyntax:
          return this.Returned(value.Parent);
        case AnonymousFunctionExpressionSyntax lambda:
          return this.ResultOf(lambda);
        case AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.SimpleAssignmentExpression or (int)SyntaxKind.CoalesceAssignmentExpression } assignment when assignment.Right == value:
          return assignment.Parent is InitializerExpressionSyntax initializer ? this.Initialized(assignment, initializer) : this.TypeOf(assignment.Left);
        case InitializerExpressionSyntax items:
          return this.Listed(value, items);
        case ExpressionElementSyntax { Parent: CollectionExpressionSyntax list }:
          return this.Target(list)?.Element;
        case ArgumentSyntax argument:
          return this.Passed(argument);
        default:
          return null;
      }
    }

    private Written Own(TypeSyntax type) => new(type, _usesForms);

    /// <summary>
    /// A removed control, or a class deriving from one, as this file can name it; <see langword="null"/> for any other type.
    /// </summary>
    private TypeSyntax? Spelled(Written target) {
      var type = target.Bare.Type.WithoutTrivia();
      if (project.KindOrStrip(type, target.UsesForms) == Kind.None)
        return null;
      if (project.LegacyName(type, target.UsesForms) is { } removed)
        return type is IdentifierNameSyntax && !_usesForms ? ParseTypeName(Forms + removed) : type;
      return project.ClassNamed(type) is { } own && !own.Parts.Any(p => p.Tree.FilePath == tree.FilePath) ? ParseTypeName("global::" + own.Name) : type;
    }

    /// <summary>Whether an initializer sets members only a removed control has, all of them members of the same one.</summary>
    private static bool LooksRemoved(InitializerExpressionSyntax? initializer) {
      if (initializer?.IsKind(SyntaxKind.ObjectInitializerExpression) != true)
        return false;
      var names = initializer.Expressions.OfType<AssignmentExpressionSyntax>().Select(a => a.Left).OfType<IdentifierNameSyntax>().Select(n => n.Identifier.ValueText).ToList();
      return names.Count > 0 && Kinds.Values.Where(IsStrip).Any(k => names.TrueForAll(n => IsInherited(k, n) || Mapping.FindProperty(Source(k), n) is not null)
        && names.Exists(n => Mapping.FindProperty(Source(k), n) is { Kind: not (WinFormsMemberKind.Same or WinFormsMemberKind.Drop) } || n is "MenuItems"));
    }

    /// <summary>What the method, function, lambda or property around a result returns.</summary>
    private Written? Returned(SyntaxNode node) {
      var elements = node is YieldStatementSyntax;
      for (var outer = node.Parent; outer is not null; outer = outer.Parent) {
        TypeSyntax? type = null;
        switch (outer) {
          case AnonymousFunctionExpressionSyntax lambda:
            return this.ResultOf(lambda);
          case LocalFunctionStatementSyntax function:
            type = Awaited(function.ReturnType, function.Modifiers);
            break;
          case MethodDeclarationSyntax method:
            type = Awaited(method.ReturnType, method.Modifiers);
            break;
          case BasePropertyDeclarationSyntax property:
            type = property.Type;
            break;
          case MemberDeclarationSyntax:
            return null;
        }
        if (type is not null)
          return elements ? this.Own(type).Element : this.Own(type);
      }
      return null;
    }

    /// <summary>What an <c>async</c> function returns to its <c>await</c>, or the type itself.</summary>
    private static TypeSyntax Awaited(TypeSyntax type, SyntaxTokenList modifiers)
      => modifiers.Any(SyntaxKind.AsyncKeyword) && new Written(type, false).Arguments is [var result] ? result : type;

    /// <summary>What a lambda or anonymous method returns, as its delegate says.</summary>
    private Written? ResultOf(AnonymousFunctionExpressionSyntax lambda)
      => lambda is ParenthesizedLambdaExpressionSyntax { ReturnType: { } stated } ? this.Own(Awaited(stated, lambda.Modifiers))
        : this.SignatureOf(lambda).Result is { } result ? result with { Type = Awaited(result.Type, lambda.Modifiers) } : null;

    /// <summary>
    /// The parameters and the result of the delegate a lambda becomes: one the project declares, <c>Func</c>, <c>Action</c>,
    /// <c>Predicate</c>, <c>Converter</c>, <c>Comparison</c> or <c>EventHandler</c>, or what a collection's or a <c>Lazy</c>'s
    /// own methods take one for. Empty where it is not known.
    /// </summary>
    private (IReadOnlyList<Written> Parameters, Written? Result) SignatureOf(AnonymousFunctionExpressionSyntax lambda) {
      if (lambda.Parent is ArgumentSyntax { Parent: BaseArgumentListSyntax { Arguments: var arguments, Parent: { } call } } argument) {
        // new Lazy<MenuItem>(() => …), new Handler((s, e) => …).
        if (call is BaseObjectCreationExpressionSyntax creation && this.TypeOf(creation) is { } created) {
          if (Name(created) is "Lazy" or "ThreadLocal" && created.Arguments is [var made])
            return ([], created with { Type = made });
          if (arguments.Count == 1 && this.Signature(created) is { } wrapped)
            return wrapped;
        }
        if (call is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name: IdentifierNameSyntax { Identifier.ValueText: var method } } access } && this.TypeOf(access.Expression) is { } receiver && this.ClassOf(receiver) is null)
          return (method, receiver.Arguments) switch {
            // items.ForEach(i => …), items.Find(i => …).
            (_, [var item]) => ([receiver with { Type = item }], null),
            ("GetOrAdd" or "AddOrUpdate", [var key, var held]) => arguments.IndexOf(argument) == 2 ? ([receiver with { Type = key }, receiver with { Type = held }], receiver with { Type = held }) : ([receiver with { Type = key }], receiver with { Type = held }),
            _ => ([], null),
          };
      }
      var type = lambda.Parent is AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.AddAssignmentExpression or (int)SyntaxKind.SubtractAssignmentExpression } subscription
        ? this.TypeOf(subscription.Left) : this.Target(lambda);
      return type is { } known && this.Signature(known) is { } signature ? signature : ([], null);

      static string Name(Written type) => Simple(type.Bare.Type.ToString().Split('<')[0]);
    }

    /// <summary>The parameters and the result of a delegate type, or <see langword="null"/> for any other type.</summary>
    private (IReadOnlyList<Written> Parameters, Written? Result)? Signature(Written type) {
      var arguments = type.Arguments;
      var name = Simple(type.Bare.Type.ToString().Split('<')[0]);
      if (project.Delegates.TryGetValue((name, arguments.Count), out var declared)) {
        var (syntax, usesForms) = declared;
        var names = syntax.TypeParameterList?.Parameters.Select(p => p.Identifier.ValueText).ToList() ?? [];
        return ([.. syntax.ParameterList.Parameters.Where(p => p.Type is not null).Select(p => Filled(p.Type!))], Filled(syntax.ReturnType));

        Written Filled(TypeSyntax written) {
          if (written is IdentifierNameSyntax { Identifier.ValueText: var parameter } && names.IndexOf(parameter) is var index and >= 0)
            return type with { Type = arguments[index] };
          return new(names.Count == 0 ? written : written.ReplaceNodes(written.DescendantNodes().OfType<IdentifierNameSyntax>().Where(i => names.Contains(i.Identifier.ValueText)),
            (i, _) => arguments[names.IndexOf(i.Identifier.ValueText)].WithTriviaFrom(i)), usesForms);
        }
      }

      List<Written> given = [.. arguments.Select(a => type with { Type = a })];
      return (name, given) switch {
        ("Expression", [var tree]) => this.Signature(tree),
        ("Func", [.., var result]) => (given[..^1], result),
        ("Converter", [var from, var to]) => ([from], to),
        ("Action" or "Predicate", _) => (given, null),
        ("Comparison", [var compared]) => ([compared, compared], null),
        ("EventHandler", [var raised]) => ([this.Own(ParseTypeName("object")), raised], null),
        _ => null,
      };
    }

    /// <summary>The type of a member an object initializer sets: <c>new Tab { Menu = new() }</c>.</summary>
    private Written? Initialized(AssignmentExpressionSyntax assignment, InitializerExpressionSyntax initializer) => (assignment.Left, initializer.Parent) switch {
      // { [key] = new() } of a dictionary.
      (ImplicitElementAccessSyntax, BaseObjectCreationExpressionSyntax creation) => this.TypeOf(creation)?.Element,
      (IdentifierNameSyntax name, BaseObjectCreationExpressionSyntax creation) => this.TypeOfMember(this.TypeOf(creation), name.Identifier.ValueText),
      _ => null,
    };

    /// <summary>What the array or the collection an initializer fills holds.</summary>
    private Written? Listed(ExpressionSyntax value, InitializerExpressionSyntax initializer) {
      // { key, new() } of a dictionary: an argument of its Add.
      if (initializer is { RawKind: (int)SyntaxKind.ComplexElementInitializerExpression, Parent: InitializerExpressionSyntax { Parent: BaseObjectCreationExpressionSyntax pairs } })
        return this.TypeOf(pairs) is { } map && map.Arguments.Count == initializer.Expressions.Count ? map with { Type = map.Arguments[initializer.Expressions.IndexOf(value)] } : null;
      return initializer.Parent switch {
        ArrayCreationExpressionSyntax array => this.Own(array.Type).Element,
        ImplicitArrayCreationExpressionSyntax array => array.Initializer.Expressions.Select(this.TypeOf).FirstOrDefault(t => t is not null),
        EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax { Parent: VariableDeclarationSyntax { Type: ArrayTypeSyntax array } } } => this.Own(array).Element,
        BaseObjectCreationExpressionSyntax creation when initializer.IsKind(SyntaxKind.CollectionInitializerExpression) => this.TypeOf(creation)?.Element,
        AssignmentExpressionSyntax { Left: IdentifierNameSyntax name, Parent: InitializerExpressionSyntax { Parent: BaseObjectCreationExpressionSyntax creation } }
          => this.TypeOf(creation) is { } owner ? this.ItemsOf(owner, name.Identifier.ValueText) ?? this.TypeOfMember(owner, name.Identifier.ValueText)?.Element : null,
        _ => null,
      };
    }

    /// <summary>The parameter an argument is for, where every method of the project it can call agrees, or what a collection takes.</summary>
    private Written? Passed(ArgumentSyntax argument) {
      if (argument.Parent is not BaseArgumentListSyntax { Parent: { } call } list)
        return null;
      var index = list.Arguments.IndexOf(argument);
      IEnumerable<(ParameterListSyntax? Parameters, bool UsesForms)> called;
      switch (call) {
        case InvocationExpressionSyntax { Expression: IdentifierNameSyntax name }:
          var functions = call.Ancestors().SelectMany(a => a is BlockSyntax block ? block.Statements.OfType<LocalFunctionStatementSyntax>() : []).Where(f => f.Identifier.ValueText == name.Identifier.ValueText).ToList();
          called = functions.Count > 0 ? functions.Select(f => ((ParameterListSyntax?)f.ParameterList, _usesForms)) : Methods(_class, name.Identifier.ValueText);
          break;
        case InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name: IdentifierNameSyntax name } access }:
          // bar.Panels.Insert(0, new()), items.Add(new()).
          if (access.Expression is MemberAccessExpressionSyntax collection && this.TypeOf(collection.Expression) is { } owner && this.ItemsOf(owner, collection.Name.Identifier.ValueText) is { } item)
            return item;
          var receiver = this.TypeOf(access.Expression);
          if (receiver is { } generic && this.ClassOf(generic) is null)
            return generic.Arguments switch {
              [var only] => generic with { Type = only },
              [var key, var held] => generic with { Type = index == 0 ? key : held },
              _ => null,
            };
          // The type itself, for a static method.
          called = Methods(receiver is { } known ? this.ClassOf(known) : access.Expression is TypeSyntax or MemberAccessExpressionSyntax ? project.ClassNamed(ParseTypeName(access.Expression.ToString())) : null, name.Identifier.ValueText);
          break;
        case BaseObjectCreationExpressionSyntax creation:
          called = Constructors(this.TypeOf(creation) is { } created ? this.ClassOf(created) : null);
          break;
        case ConstructorInitializerSyntax initializer:
          called = Constructors(initializer.IsKind(SyntaxKind.ThisConstructorInitializer) ? _class : _class?.BaseType is { } parent ? project.ClassNamed(parent) : null);
          break;
        default:
          return null;
      }

      Written? found = null;
      foreach (var (parameters, usesForms) in called) {
        if (parameters is null || parameters.Parameters.Count(p => p.Default is null && !p.Modifiers.Any(SyntaxKind.ParamsKeyword)) > list.Arguments.Count)
          continue;
        var parameter = argument.NameColon is { Name.Identifier.ValueText: var named } ? parameters.Parameters.FirstOrDefault(p => p.Identifier.ValueText == named)
          : index < parameters.Parameters.Count ? parameters.Parameters[index] : parameters.Parameters.LastOrDefault(p => p.Modifiers.Any(SyntaxKind.ParamsKeyword));
        if (parameter?.Type is not { } type)
          continue;
        var taken = new Written(type, usesForms);
        if (parameter.Modifiers.Any(SyntaxKind.ParamsKeyword) && taken.Element is { } each)
          taken = each;
        if (found is { } other && other.Bare.Type.ToString() != taken.Bare.Type.ToString())
          return null;
        found = taken;
      }
      return found;

      IEnumerable<(ParameterListSyntax?, bool)> Methods(ClassModel? model, string name)
        => project.MembersNamed(model, name).Select(m => ((m.Member as MethodDeclarationSyntax)?.ParameterList, m.UsesForms));

      IEnumerable<(ParameterListSyntax?, bool)> Constructors(ClassModel? model)
        => model is null ? [] : model.Parts.SelectMany(p => p.Type.Members.OfType<ConstructorDeclarationSyntax>().Where(c => !c.Modifiers.Any(SyntaxKind.StaticKeyword)).Select(c => (ParameterListSyntax?)c.ParameterList).Append(p.Type.ParameterList)
          .Select(l => (l, project.UsesForms(p.Tree))));
    }

    private ClassModel? ClassOf(Written type) => type.Bare.Type is ArrayTypeSyntax || type.Arguments.Count > 0 ? null : project.ClassNamed(type.Bare.Type);

    /// <summary>The items <c>MenuItems</c>, <c>Buttons</c>, <c>Panels</c> or <c>TableStyles</c> of a removed control hold, or <see langword="null"/>.</summary>
    private Written? ItemsOf(Written owner, string collection)
      => (project.KindOrStrip(owner.Bare.Type, owner.UsesForms) is var kind && (kind, collection) == (Kind.DataGrid, "TableStyles") ? Kind.TableStyle : Rewriter.ElementKind(collection, kind))
        is not Kind.None and var element ? Removed(Source(element)) : null;

    private static Written Removed(string name) => new(ParseTypeName(Forms + name), false);

    /// <summary>The type of a member: the project's, or the menu every WinForms control has.</summary>
    private Written? TypeOfMember(Written? owner, string name)
      => owner is { } type && project.TypeOfMember(this.ClassOf(type), name) is { } declared ? declared : MenuOf(name);

    private static Written? MenuOf(string name) => name switch {
      "ContextMenu" => Removed("ContextMenu"),
      "Menu" => Removed("MainMenu"),
      _ => null,
    };

    /// <summary>The declared type of an expression, as far as the project's own declarations tell.</summary>
    private Written? TypeOf(ExpressionSyntax expression) {
      switch (expression) {
        case ParenthesizedExpressionSyntax inner:
          return this.TypeOf(inner.Expression);
        case PostfixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.SuppressNullableWarningExpression } sure:
          return this.TypeOf(sure.Operand);
        case CastExpressionSyntax cast:
          return this.Own(cast.Type);
        case BinaryExpressionSyntax { RawKind: (int)SyntaxKind.AsExpression, Right: TypeSyntax type }:
          return this.Own(type);
        case ObjectCreationExpressionSyntax creation:
          return this.Own(creation.Type);
        case ImplicitObjectCreationExpressionSyntax creation:
          return this.Target(creation);
        case ArrayCreationExpressionSyntax array:
          return this.Own(array.Type);
        case ThisExpressionSyntax when _class is not null:
          return this.Own(ParseTypeName(_class.Name));
        case BaseExpressionSyntax when _class?.BaseType is { } parent:
          return new(parent, _class.BaseUsesForms);
        case IdentifierNameSyntax name:
          var text = name.Identifier.ValueText;
          return this.TypeOfLocal(name) is var (known, local) && known ? local : project.TypeOfMember(_class, text) ?? MenuOf(text);
        case MemberAccessExpressionSyntax { Name: IdentifierNameSyntax name } access:
          return this.TypeOfMember(this.TypeOf(access.Expression) ?? (project.ClassNamed(ParseTypeName(access.Expression.ToString())) is not null ? this.Own(ParseTypeName(access.Expression.ToString())) : null), name.Identifier.ValueText);
        case ElementAccessExpressionSyntax element:
          return element.Expression is MemberAccessExpressionSyntax collection && this.TypeOf(collection.Expression) is { } owner && this.ItemsOf(owner, collection.Name.Identifier.ValueText) is { } item ? item
            : this.TypeOf(element.Expression)?.Element;
        case InvocationExpressionSyntax call:
          return this.TypeOf(call.Expression);
        default:
          return null;
      }
    }

    /// <summary>The type of a lambda's parameter that states none, read from its delegate; <see langword="null"/> for any other name.</summary>
    public Written? LambdaParameter(IdentifierNameSyntax name, ClassModel? model) {
      if (!name.Ancestors().TakeWhile(a => a is not MemberDeclarationSyntax).Any(a => a is SimpleLambdaExpressionSyntax { Parameter: var only } && only.Identifier.ValueText == name.Identifier.ValueText
          || a is ParenthesizedLambdaExpressionSyntax { ParameterList.Parameters: var several } && several.Any(p => p.Type is null && p.Identifier.ValueText == name.Identifier.ValueText)))
        return null;
      _class = model;
      return this.TypeOfLocal(name).Type;
    }

    /// <summary>The type of a property, a method's result or another object's member; <see langword="null"/> for a local and where it is not known.</summary>
    public Written? TypeOfMember(ExpressionSyntax expression, ClassModel model) {
      _class = model;
      return expression is IdentifierNameSyntax name && this.TypeOfLocal(name).Known ? null : this.TypeOf(expression);
    }

    /// <summary>The type of an expression in a class; <see langword="null"/> where the project's own declarations do not tell.</summary>
    public Written? TypeOf(ExpressionSyntax expression, ClassModel model) {
      _class = model;
      return this.TypeOf(expression);
    }

    /// <summary>Whether a name is a local, a parameter or a loop's variable, and its type.</summary>
    private (bool Known, Written? Type) TypeOfLocal(IdentifierNameSyntax name) {
      var text = name.Identifier.ValueText;
      for (var scope = name.Parent; scope is not null and not TypeDeclarationSyntax; scope = scope.Parent)
        foreach (var node in scope switch {
            BlockSyntax block => block.Statements.SelectMany(s => s is LocalDeclarationStatementSyntax local ? local.Declaration.Variables.Cast<SyntaxNode>() : []),
            SwitchSectionSyntax section => section.Statements.SelectMany(s => s is LocalDeclarationStatementSyntax local ? local.Declaration.Variables.Cast<SyntaxNode>() : []),
            ForStatementSyntax { Declaration: { } counter } => counter.Variables,
            UsingStatementSyntax { Declaration: { } used } => used.Variables,
            ForEachStatementSyntax loop => [loop],
            BaseMethodDeclarationSyntax method => method.ParameterList.Parameters,
            LocalFunctionStatementSyntax function => function.ParameterList.Parameters,
            ParenthesizedLambdaExpressionSyntax lambda => lambda.ParameterList.Parameters,
            SimpleLambdaExpressionSyntax lambda => [lambda.Parameter],
            AnonymousMethodExpressionSyntax { ParameterList: { } list } => list.Parameters,
            _ => (IEnumerable<SyntaxNode>)[],
          })
          switch (node) {
            case VariableDeclaratorSyntax variable when variable.Identifier.ValueText == text:
              var type = ((VariableDeclarationSyntax)variable.Parent!).Type;
              return (true, !type.IsVar ? this.Own(type) : variable.Initializer is { Value: var value } && !value.Contains(name) ? this.TypeOf(value) : null);
            case ForEachStatementSyntax loop when loop.Identifier.ValueText == text:
              return (true, !loop.Type.IsVar ? this.Own(loop.Type) : this.TypeOf(loop.Expression)?.Element);
            case ParameterSyntax parameter when parameter.Identifier.ValueText == text:
              return (true, parameter.Type is { } declared ? this.Own(declared) : scope is AnonymousFunctionExpressionSyntax lambda
                && this.SignatureOf(lambda).Parameters is var given && Position(lambda, parameter) is var at && at < given.Count ? given[at] : null);
          }
      return default;

      static int Position(AnonymousFunctionExpressionSyntax lambda, ParameterSyntax parameter)
        => lambda is ParenthesizedLambdaExpressionSyntax several ? several.ParameterList.Parameters.IndexOf(parameter) : 0;
    }
  }
}
