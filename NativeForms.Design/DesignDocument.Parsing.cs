using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Hawkynt.NativeForms.Design;

public sealed partial class DesignDocument {
  private static readonly HashSet<string> _LayoutMethods = ["SuspendLayout", "ResumeLayout", "PerformLayout"];

  private readonly string _text;
  private readonly string _newLine;
  private readonly bool _isNew;
  private ClassDeclarationSyntax? _class;
  private MethodDeclarationSyntax? _method;
  private bool _qualify = true;
  private Func<string, bool> _isEnumType = ToolkitCatalog.IsEnumType;

  /// <summary>The parsed text.</summary>
  internal string SourceText => _text;

  /// <summary>The file's line ending.</summary>
  internal string NewLine => _newLine;

  /// <summary>The designed class, or <see langword="null"/> for a new or class-less document.</summary>
  internal ClassDeclarationSyntax? ClassSyntax => _class;

  /// <summary><c>InitializeComponent</c>, or <see langword="null"/>.</summary>
  internal MethodDeclarationSyntax? MethodSyntax => _method;

  /// <summary>Whether the file writes <c>this.</c> before its members.</summary>
  internal bool QualifiesMembers => _qualify;

  /// <summary>Whether a field is the <c>components</c> container or a component the file creates.</summary>
  internal bool IsDesignerField(string name) => name == ContainerField || _fields.Exists(f => f.IsComponent && f.Name == name);

  private DesignDocument(string text, string newLine, bool isNew) {
    _text = text;
    _newLine = newLine;
    _isNew = isNew;
  }

  /// <summary>Reads a <c>.Designer.cs</c>. Malformed input yields <see cref="Diagnostics"/>, never an exception.</summary>
  /// <param name="text">The file's text.</param>
  /// <param name="isEnumType">Tells enum types from other types by simple name, so <c>DockStyle.Fill</c> is a value
  /// and <c>Strings.Ok</c> is opaque; <see langword="null"/> asks the generated <see cref="ToolkitCatalog"/>.</param>
  /// <param name="rootType">The toolkit base to use when the class has no base list here, because it lives in the
  /// code-behind (<see cref="CodeBehind.RootType"/>): <c>UserControl</c> or <c>Form</c>. <see langword="null"/> means
  /// <c>Form</c>. A base list in the file always wins.</param>
  /// <param name="baseDesign">For a form or user control that derives from another designed one of its project
  /// (<c>EditForm : BaseForm</c>): the base's document. Its controls are then <see cref="InheritedComponents"/>,
  /// which this file only changes, and its root type wins over <paramref name="rootType"/>. <see langword="null"/> for none.</param>
  /// <param name="constants">The project's named constants, so that <c>AppResources.Accent</c> is a value; without them such an
  /// assignment is opaque.</param>
  /// <exception cref="ArgumentNullException"><paramref name="text"/> is <see langword="null"/>.</exception>
  public static DesignDocument Parse(string text, Func<string, bool>? isEnumType = null, string? rootType = null, DesignDocument? baseDesign = null, DesignConstants? constants = null) {
    ArgumentNullException.ThrowIfNull(text);
    var newLine = text.IndexOf('\n') is var lf and > 0 && text[lf - 1] == '\r' ? "\r\n" : "\n";
    var doc = new DesignDocument(text, newLine, isNew: false) {
      _isEnumType = isEnumType ?? ToolkitCatalog.IsEnumType,
      RootType = (baseDesign?.RootType ?? rootType) == "UserControl" ? "UserControl" : "Form",
      BaseDesign = baseDesign,
      Constants = constants,
    };
    doc.Read();
    return doc;
  }

  /// <summary>Starts a new, empty document; <see cref="Write"/> then emits the whole file in canonical form.</summary>
  /// <param name="className">The designed type.</param>
  /// <param name="rootType">The toolkit base: <c>Form</c> or <c>UserControl</c>.</param>
  /// <param name="namespaceName">The file-scoped namespace, or <see langword="null"/> for none.</param>
  /// <param name="newLine">The line ending to write.</param>
  public static DesignDocument Create(string className, string rootType = "Form", string? namespaceName = null, string newLine = "\n") {
    CodeNames.ThrowIfInvalid(className, nameof(className));
    CodeNames.ThrowIfInvalid(rootType, nameof(rootType));
    ArgumentNullException.ThrowIfNull(newLine);

    var doc = new DesignDocument(string.Empty, newLine, isNew: true) {
      Header = new(className, "", "", "partial", "", "", namespaceName ?? "", []),
      RootType = rootType,
      HasInitializeComponent = true,
    };
    doc.RootComponent = new(doc, RootName, rootType);
    doc.AddLayoutPair();
    return doc;
  }

  private void Read() {
    this.RootComponent = new(this, RootName, this.RootType);
    var tree = CSharpSyntaxTree.ParseText(_text, new CSharpParseOptions(LanguageVersion.Preview));
    foreach (var d in tree.GetDiagnostics())
      if (d.Severity >= DiagnosticSeverity.Warning)
        this.Report(d.Id, d.GetMessage(System.Globalization.CultureInfo.InvariantCulture), d.Location, d.Severity == DiagnosticSeverity.Error);

    var classes = tree.GetCompilationUnitRoot().DescendantNodes().OfType<ClassDeclarationSyntax>().ToList();
    _class = classes.FirstOrDefault(c => FindInitializeComponent(c) is not null)
      ?? classes.FirstOrDefault(c => c.Modifiers.Any(SyntaxKind.PartialKeyword))
      ?? classes.FirstOrDefault();
    if (_class is null) {
      _diagnostics.Add(new("NFD001", "The file declares no class to design.", 1, 1, true));
      return;
    }

    this.Header = ReadHeader(_class);
    if (_class.BaseList?.Types.FirstOrDefault()?.Type is { } baseType)
      this.RootType = DesignValue.LastIdentifier(baseType) == "UserControl" ? "UserControl" : "Form";
    this.RootComponent = new(this, RootName, this.RootType);

    foreach (var declaration in _class.Members.OfType<FieldDeclarationSyntax>())
      foreach (var variable in declaration.Declaration.Variables)
        _fields.Add(new(variable.Identifier.ValueText, declaration.Declaration.Type.ToString(), variable, declaration));

    _method = FindInitializeComponent(_class);
    this.HasInitializeComponent = _method is not null;
    if (_method is null)
      return;

    if (_method.Body is not { } body) {
      this.Report("NFD002", "InitializeComponent must have a block body.", _method.GetLocation(), true);
      return;
    }

    var componentNames = new HashSet<string>();
    int qualified = 0, unqualified = 0;
    foreach (var statement in body.Statements)
      if (this.AsCreation(statement) is var (name, _, isQualified) && name != ContainerField) {
        componentNames.Add(name);
        if (isQualified)
          ++qualified;
        else
          ++unqualified;
      }

    _qualify = unqualified == 0 || qualified >= unqualified;
    foreach (var field in _fields)
      field.IsComponent = componentNames.Contains(field.Name);

    // The base's controls are this file's to change, not to create; a field of its own of the same name hides one.
    if (this.BaseDesign is { } design)
      foreach (var (name, typeName, locked) in Inheritable(design))
        if (!_fields.Exists(f => f.Name == name) && !componentNames.Contains(name) && !_inherited.ContainsKey(name)) {
          _inherited[name] = new(this, name, typeName) { IsInherited = true, IsLocked = locked };
          componentNames.Add(name);
        }

    foreach (var statement in body.Statements) {
      var classified = this.Classify(statement, componentNames);
      _statements.Add(classified);
      if (classified.Kind == DesignStatementKind.Creation && !_components.ContainsKey(classified.Target!))
        _components[classified.Target!] = new(this, classified.Target!, classified.TypeName!);
    }

    this.KeepLocalObjects();
  }

  /// <summary>
  /// An object built in a local variable for a component is initialization of that component, not foreign code:
  /// <c>var series1 = new ChartSeries();</c>, <c>series1.Points.Add(point1);</c> and in turn <c>point1</c>, down from
  /// <c>this.chart1.Series.Add(series1);</c>. A local that holds anything but a new object stays foreign.
  /// </summary>
  private void KeepLocalObjects() {
    var declarations = new Dictionary<string, int>(StringComparer.Ordinal);
    for (var i = 0; i < _statements.Count; ++i)
      if (_statements[i] is { Kind: DesignStatementKind.Foreign, Original: LocalDeclarationStatementSyntax { Declaration.Variables: [{ Initializer.Value: BaseObjectCreationExpressionSyntax } variable] } })
        declarations[variable.Identifier.ValueText] = i;
    if (declarations.Count == 0)
      return;

    var kept = new HashSet<string>(StringComparer.Ordinal);
    var pending = new Stack<StatementSyntax>(_statements.Where(s => s.Kind != DesignStatementKind.Foreign && s.Original is not null).Select(s => s.Original!)
      .Where(s => LocalOf(s) is not { } local || !declarations.ContainsKey(local)));
    while (pending.TryPop(out var statement))
      foreach (var name in statement.DescendantNodes().OfType<IdentifierNameSyntax>()) {
        if (!declarations.TryGetValue(name.Identifier.ValueText, out var declared) || !kept.Add(name.Identifier.ValueText))
          continue;
        Keep(declared);
        for (var i = declared + 1; i < _statements.Count; ++i)
          if (_statements[i].Original is { } later && LocalOf(later) == name.Identifier.ValueText)
            Keep(i);
      }

    void Keep(int index) {
      var statement = _statements[index];
      if (statement.Kind == DesignStatementKind.Foreign)
        _statements[index] = new(DesignStatementKind.Opaque, null, null) { Original = statement.Original };
      pending.Push(statement.Original!);
    }

    // The variable a call or an assignment is made on: series1 in series1.Points.Add(point1) and in series1.Name = "x".
    static string? LocalOf(StatementSyntax statement) {
      ExpressionSyntax? current = statement is ExpressionStatementSyntax { Expression: var expression } ? expression switch {
        AssignmentExpressionSyntax { Left: MemberAccessExpressionSyntax left } => left,
        InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax callee } => callee,
        _ => null,
      } : null;
      while (current is MemberAccessExpressionSyntax or ElementAccessExpressionSyntax)
        current = current is MemberAccessExpressionSyntax member ? member.Expression : ((ElementAccessExpressionSyntax)current).Expression;
      return (current as IdentifierNameSyntax)?.Identifier.ValueText;
    }
  }

  private void Report(string id, string message, Location location, bool isError) {
    var position = location.GetLineSpan().StartLinePosition;
    _diagnostics.Add(new(id, message, position.Line + 1, position.Character + 1, isError));
  }

  private static MethodDeclarationSyntax? FindInitializeComponent(ClassDeclarationSyntax c)
    => c.Members.OfType<MethodDeclarationSyntax>().FirstOrDefault(m => m.Identifier.ValueText == "InitializeComponent" && m.ParameterList.Parameters.Count == 0);

  private static DesignTypeHeader ReadHeader(ClassDeclarationSyntax c) {
    var namespaces = c.Ancestors().OfType<BaseNamespaceDeclarationSyntax>().Reverse().Select(n => n.Name.ToString());
    var containing = c.Ancestors().OfType<TypeDeclarationSyntax>().Reverse()
      .Select(t => $"{t.Modifiers} {t.Keyword.ValueText} {t.Identifier.Text}{t.TypeParameterList}".Trim())
      .ToList();

    return new(
      c.Identifier.ValueText,
      c.TypeParameterList?.ToString() ?? "",
      string.Join(" ", c.ConstraintClauses.Select(x => x.ToString())),
      c.Modifiers.ToString(),
      string.Join(" ", c.AttributeLists.Select(a => a.ToString())),
      c.BaseList?.Types.FirstOrDefault()?.Type.ToString() ?? "",
      string.Join(".", namespaces),
      containing);
  }

  /// <summary><c>this.x = new T(args);</c> or <c>x = new T(args);</c> on a declared field, with an explicit, non-generic type and no initializer.</summary>
  private (string Name, ObjectCreationExpressionSyntax Creation, bool Qualified)? AsCreation(StatementSyntax statement)
    => statement is ExpressionStatementSyntax { Expression: AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.SimpleAssignmentExpression } assignment }
      && assignment.Right is ObjectCreationExpressionSyntax { Initializer: null } creation
      && creation.Type.DescendantNodesAndSelf().OfType<GenericNameSyntax>().FirstOrDefault() is null
      && FieldName(assignment.Left) is var (name, qualified)
      && _fields.Exists(f => f.Name == name)
        ? (name, creation, qualified)
        : null;

  /// <summary>The field an expression names: <c>this.x</c> or a bare <c>x</c> that is a declared field.</summary>
  private (string Name, bool Qualified)? FieldName(ExpressionSyntax expression) => expression switch {
    MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax, Name: IdentifierNameSyntax n } => (n.Identifier.ValueText, true),
    IdentifierNameSyntax n when _fields.Exists(f => f.Name == n.Identifier.ValueText) => (n.Identifier.ValueText, false),
    _ => null,
  };

  private enum Owner { None, Component, Root, Field }

  /// <summary>
  /// Splits a member chain (<c>this.button1.FlatAppearance.BorderSize</c>) into whom it belongs to and the
  /// path below that: a component, the form (<c>this.X</c> or a bare name that is no field), or a plain field.
  /// </summary>
  private (Owner Owner, string Target, string Path, bool Qualified) Resolve(ExpressionSyntax expression, HashSet<string> components) {
    List<string> segments = [];
    var current = expression;
    while (current is MemberAccessExpressionSyntax { RawKind: (int)SyntaxKind.SimpleMemberAccessExpression, Name: IdentifierNameSyntax name } member) {
      segments.Insert(0, name.Identifier.ValueText);
      current = member.Expression;
    }

    var qualified = current is ThisExpressionSyntax;
    if (current is IdentifierNameSyntax head)
      segments.Insert(0, head.Identifier.ValueText);
    else if (!qualified)
      return (Owner.None, "", "", false);

    if (segments.Count > 0 && components.Contains(segments[0]))
      return (Owner.Component, segments[0], string.Join('.', segments.Skip(1)), qualified);
    if (segments.Count > 0 && _fields.Exists(f => f.Name == segments[0]))
      return (Owner.Field, segments[0], string.Join('.', segments.Skip(1)), qualified);

    return (Owner.Root, RootName, string.Join('.', segments), qualified);
  }

  private DesignStatement Classify(StatementSyntax statement, HashSet<string> components) {
    if (IsInitializedHook(statement))
      return new(DesignStatementKind.ComponentsInitialized, RootName, DesignRelocation.HookName) { Original = statement };
    if (IsCall(statement, CultureResourcesMethod))
      return new(DesignStatementKind.CultureResources, RootName, CultureResourcesMethod) { Original = statement };

    var result = statement is ExpressionStatementSyntax { Expression: var expression }
      ? expression switch {
        AssignmentExpressionSyntax assignment => this.ClassifyAssignment(statement, assignment, components),
        InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax callee } invocation => this.ClassifyCall(statement, invocation, callee, components),
        InvocationExpressionSyntax { Expression: IdentifierNameSyntax { Identifier.ValueText: "AddBreakpointOverride" } } invocation => this.ClassifyOverride(statement, invocation, components),
        // SuspendLayout(); as the .NET 8 designer and hand-written forms write it, without this.
        InvocationExpressionSyntax { Expression: IdentifierNameSyntax { Identifier.ValueText: var bare } } invocation when _LayoutMethods.Contains(bare)
          => new(DesignStatementKind.Layout, RootName, bare) { Original = statement, Arguments = [.. invocation.ArgumentList.Arguments.Select(a => a.ToString())] },
        _ => null,
      }
      : null;

    return result ?? Fallback(statement, components);
  }

  /// <summary><c>this.OnComponentsInitialized();</c> or <c>OnComponentsInitialized();</c>.</summary>
  internal static bool IsInitializedHook(StatementSyntax statement) => IsCall(statement, DesignRelocation.HookName);

  /// <summary><c>this.Method();</c> or <c>Method();</c>, without arguments.</summary>
  private static bool IsCall(StatementSyntax statement, string method)
    => statement is ExpressionStatementSyntax { Expression: InvocationExpressionSyntax { ArgumentList.Arguments.Count: 0 } invocation }
      && invocation.Expression switch {
        MemberAccessExpressionSyntax { RawKind: (int)SyntaxKind.SimpleMemberAccessExpression, Expression: ThisExpressionSyntax, Name: IdentifierNameSyntax n } => n.Identifier.ValueText == method,
        IdentifierNameSyntax n => n.Identifier.ValueText == method,
        _ => false,
      };

  /// <summary>Whatever the subset does not cover: opaque when it touches a component, foreign otherwise.</summary>
  private static DesignStatement Fallback(StatementSyntax statement, HashSet<string> components, string? target = null, string? member = null) {
    var touchesComponent = target is not null
      || statement.DescendantNodes().OfType<IdentifierNameSyntax>().Any(i => components.Contains(i.Identifier.ValueText));
    return new(touchesComponent ? DesignStatementKind.Opaque : DesignStatementKind.Foreign, target, member) { Original = statement };
  }

  private DesignStatement? ClassifyAssignment(StatementSyntax statement, AssignmentExpressionSyntax assignment, HashSet<string> components) {
    if (assignment.IsKind(SyntaxKind.SimpleAssignmentExpression) && this.AsCreation(statement) is var (name, creation, _)) {
      if (name == ContainerField)
        return new(DesignStatementKind.ContainerCreation, ContainerField, null) { Original = statement, TypeName = creation.Type.ToString() };
      return new(DesignStatementKind.Creation, name, null) {
        Original = statement,
        TypeName = creation.Type.ToString(),
        Arguments = [.. creation.ArgumentList?.Arguments.Select(a => a.ToString()) ?? []],
      };
    }

    var (owner, target, path, _) = this.Resolve(assignment.Left, components);
    switch (owner) {
      case Owner.Field:
        return new(DesignStatementKind.Foreign, null, null) { Original = statement };
      case Owner.Component or Owner.Root when path.Length > 0:
        break;
      case Owner.Component:
        return Fallback(statement, components, target);
      default:
        return null;
    }

    if (assignment.IsKind(SyntaxKind.SimpleAssignmentExpression)
        && DesignValue.Classify(assignment.Right, new(components.Contains, _isEnumType, this.Constants)) is { } value)
      return new(DesignStatementKind.Property, target, path) { Original = statement, Value = value, ValueNode = assignment.Right };

    if (assignment.IsKind(SyntaxKind.AddAssignmentExpression) && this.HandlerOf(assignment.Right, components) is { } handler)
      return new(DesignStatementKind.Event, target, path) { Original = statement, Handler = handler };

    return Fallback(statement, components, target, path);
  }

  /// <summary>A method group <c>this.H</c> / <c>H</c>, or <c>new EventHandler(this.H)</c>.</summary>
  private string? HandlerOf(ExpressionSyntax expression, HashSet<string> components) {
    if (expression is ObjectCreationExpressionSyntax { Initializer: null, ArgumentList.Arguments: [{ NameColon: null } only] })
      expression = only.Expression;

    return expression switch {
      MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax, Name: IdentifierNameSyntax n } when !components.Contains(n.Identifier.ValueText) => n.Identifier.ValueText,
      IdentifierNameSyntax n when !components.Contains(n.Identifier.ValueText) && !_fields.Exists(f => f.Name == n.Identifier.ValueText) => n.Identifier.ValueText,
      _ => null,
    };
  }

  private DesignStatement? ClassifyCall(StatementSyntax statement, InvocationExpressionSyntax invocation, MemberAccessExpressionSyntax callee, HashSet<string> components) {
    var method = callee.Name.Identifier.ValueText;
    var arguments = invocation.ArgumentList.Arguments;
    var (owner, target, path, qualified) = this.Resolve(callee.Expression, components);

    if (owner is Owner.Component or Owner.Root && path.Length == 0 && _LayoutMethods.Contains(method) && (owner == Owner.Component || qualified))
      return new(DesignStatementKind.Layout, target, method) { Original = statement, Arguments = [.. arguments.Select(a => a.ToString())] };

    if (owner is Owner.Component or Owner.Root && path.Length == 0 && method == "Bind" && (owner == Owner.Component || qualified)
        && DesignBinding.TryParse(invocation, target, e => this.MemberOfType(e, components)) is { } binding)
      return new(DesignStatementKind.Binding, target, binding.TargetProperty) { Original = statement, Binding = binding };

    if (owner == Owner.Root && path == "Breakpoints" && method == "Add" && ClassifyBreakpoint(statement, invocation) is { } breakpoint)
      return breakpoint;

    if (owner == Owner.Root && path.Length == 0 && qualified && method == "AddBreakpointOverride" && this.ClassifyOverride(statement, invocation, components) is { } overridden)
      return overridden;

    if (owner == Owner.Field && target == ContainerField && path.Length == 0 && method == "Add"
        && arguments is [var added] && ComponentName(added.Expression, components) is { } addedName)
      return new(DesignStatementKind.ComponentsAdd, null, ContainerField) { Original = statement, Arguments = [addedName] };

    if (owner == Owner.Component && (path == "Controls" && method == "Add" || path.Length == 0 && method == "SetCellPosition")
        && arguments is [var placed, var column, var row]
        && placed.NameColon?.Name.Identifier.ValueText is null or "control"
        && column.NameColon?.Name.Identifier.ValueText is null or "column"
        && row.NameColon?.Name.Identifier.ValueText is null or "row"
        && ComponentName(placed.Expression, components) is { } placedName
        && Integer(column.Expression) is int x and >= -1 && Integer(row.Expression) is int y and >= -1) {
      var add = method == "Add";
      return new(add ? DesignStatementKind.ControlsAdd : DesignStatementKind.Layout, target, add ? path : method) {
        Original = statement, Arguments = [placedName], Cell = new(x, y),
      };
    }

    if (owner == Owner.Component && path.Length == 0 && method is "SetColumnSpan" or "SetRowSpan"
        && arguments is [var item, var count] && ComponentName(item.Expression, components) is { } spanned
        && Integer(count.Expression) is > 0)
      return new(DesignStatementKind.Layout, target, method) { Original = statement, Arguments = [spanned, count.Expression.ToString()] };

    var isControls = path is "Controls" or "TabPages" or "Panel1.Controls" or "Panel2.Controls"
      or "ContentPanel.Controls" or "TopToolStripPanel.Controls" or "BottomToolStripPanel.Controls" or "LeftToolStripPanel.Controls" or "RightToolStripPanel.Controls";
    if (owner is Owner.Component or Owner.Root && (isControls || path is "Items" or "AutoCompleteCustomSource" or "Columns" or "DropDownItems" or "ColumnStyles" or "RowStyles")
        && arguments is [var single]) {
      if (method == "Add") {
        if (path is "Columns" or "DropDownItems" && ComponentName(single.Expression, components) is null)
          return Fallback(statement, components, target);
        if (!isControls)
          return new(DesignStatementKind.ItemsAdd, target, path) { Original = statement, Arguments = [single.Expression.ToString()] };
        if (ComponentName(single.Expression, components) is { } child)
          return new(DesignStatementKind.ControlsAdd, target, path) { Original = statement, Arguments = [child] };
      } else if (method == "AddRange" && RangeOf(single.Expression) is { } elements) {
        if (path is "Columns" or "DropDownItems" && elements.Any(e => ComponentName(e, components) is null))
          return Fallback(statement, components, target);
        if (!isControls)
          return new(DesignStatementKind.ItemsAddRange, target, path) {
            Original = statement,
            Arguments = [.. elements.Select(e => e.ToString())],
            RangeElements = elements,
          };

        var children = elements.Select(e => ComponentName(e, components)).ToList();
        if (children.TrueForAll(c => c is not null))
          return new(DesignStatementKind.ControlsAddRange, target, path) { Original = statement, Arguments = [.. children.Select(c => c!)], RangeElements = elements };
      }
    }

    if (owner == Owner.Component && path.Length == 0 && method.StartsWith("Set", StringComparison.Ordinal)
        && this.ClassifyExtender(statement, target, method, arguments, components) is { } extender)
      return extender;

    // A call on a component, or on a member of the form, is UI initialization; a method of the form
    // itself (this.LoadSettings()) or a static call is not, unless its arguments touch a component.
    if (owner == Owner.Component || (owner == Owner.Root && qualified && path.Length > 0))
      return Fallback(statement, components, target);

    return null;
  }

  private static int? Integer(ExpressionSyntax expression) => expression switch {
    LiteralExpressionSyntax { Token.Value: int n } => n,
    PrefixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.UnaryMinusExpression, Operand: LiteralExpressionSyntax { Token.Value: int n } } => -n,
    _ => null,
  };

  /// <summary>A member of the designed type that is neither a component nor a designer field: <c>this.ViewModel</c> or <c>ViewModel</c>.</summary>
  private string? MemberOfType(ExpressionSyntax expression, HashSet<string> components) {
    var name = expression switch {
      MemberAccessExpressionSyntax { RawKind: (int)SyntaxKind.SimpleMemberAccessExpression, Expression: ThisExpressionSyntax, Name: IdentifierNameSyntax n } => n.Identifier.ValueText,
      IdentifierNameSyntax n => n.Identifier.ValueText,
      _ => null,
    };
    return name is null || components.Contains(name) || name == ContainerField ? null : name;
  }

  private static string? ComponentName(ExpressionSyntax expression, HashSet<string> components) => expression switch {
    MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax, Name: IdentifierNameSyntax n } when components.Contains(n.Identifier.ValueText) => n.Identifier.ValueText,
    IdentifierNameSyntax n when components.Contains(n.Identifier.ValueText) => n.Identifier.ValueText,
    _ => null,
  };

  /// <summary>The elements of <c>new T[] { ... }</c>, <c>new[] { ... }</c> or <c>[ ... ]</c>.</summary>
  private static IReadOnlyList<ExpressionSyntax>? RangeOf(ExpressionSyntax expression) => expression switch {
    ArrayCreationExpressionSyntax { Initializer: { } init } => [.. init.Expressions],
    ImplicitArrayCreationExpressionSyntax { Initializer: var init } => [.. init.Expressions],
    CollectionExpressionSyntax collection when collection.Elements.All(e => e is ExpressionElementSyntax)
      => [.. collection.Elements.Cast<ExpressionElementSyntax>().Select(e => e.Expression)],
    _ => null,
  };
}
