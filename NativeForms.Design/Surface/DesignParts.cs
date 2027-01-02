using System.Collections;
using System.Drawing;
using Hawkynt.NativeForms.ComponentModel;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// Replays what <c>InitializeComponent</c> builds a control from (the areas, series, points and legends of a chart),
/// in local variables or fields, onto the live control.
/// </summary>
/// <remarks>
/// It reads statements, it runs nothing of the project: only the types in <see cref="DesignerCatalog.Parts"/> are
/// created, only their catalogued properties and collections are written, and only constants are values. A method of
/// the project, a data source, a loop or a condition is left out, and <see cref="IsComplete"/> then says so.
/// </remarks>
internal sealed class DesignParts {
  /// <summary>What the arguments of a part's constructors set, in order; the toolkit's public constructors do nothing else.</summary>
  private static readonly Dictionary<string, string[][]> _positional = new(StringComparer.Ordinal) {
    ["ChartSeries"] = [["Name"]],
    ["ChartArea"] = [["Name"]],
    ["ChartLegend"] = [["Name"]],
    ["ChartTitle"] = [["Text"]],
    ["ChartStripLine"] = [["IntervalOffset", "StripWidth", "BackColor", "Text"]],
    ["ChartCustomLabel"] = [["FromPosition", "ToPosition", "Text", "RowIndex", "LabelMark", "GridTicks"]],
    ["LegendItem"] = [["Text", "Color", "SymbolType"]],
    ["LegendCell"] = [["Text"], ["CellType", "Text", "Alignment"]],
    ["LegendCellColumn"] = [["HeaderText", "ColumnType", "Text", "Alignment"]],
    ["AnnotationPathPoint"] = [["X", "Y", "PointType"]],
    ["LegendMargins"] = [["Top", "Bottom", "Left", "Right"]],
  };

  private readonly DesignerCatalog _catalog;
  private readonly DesignComponent _component;
  private readonly Control _control;
  private readonly Dictionary<string, object> _objects = new(StringComparer.Ordinal);
  private readonly HashSet<object> _unread = new(ReferenceEqualityComparer.Instance);

  private DesignParts(DesignerCatalog catalog, DesignComponent component, Control control)
    => (_catalog, _component, _control) = (catalog, component, control);

  /// <summary>Whether everything the document builds the control from could be read.</summary>
  public bool IsComplete { get; private set; } = true;

  /// <summary>The fields of the document that hold a part, not a component of the form.</summary>
  public List<string> Fields { get; } = [];

  /// <summary>Replays the document's statements about a control's parts onto it.</summary>
  /// <returns>What came of it, or <see langword="null"/> for a control without catalogued parts.</returns>
  public static DesignParts? Replay(DesignerCatalog catalog, DesignComponent component, Control control) {
    if (catalog.FindPart(control.GetType()) is null)
      return null;

    var parts = new DesignParts(catalog, component, control);
    foreach (var statement in component.Document.LiveStatements)
      parts.Replay(statement);

    parts.IsComplete = !parts._unread.Any(o => ReferenceEquals(o, control) || o is Charting.ChartElement { Chart: { } chart } && ReferenceEquals(chart, control));
    return parts;
  }

  private void Replay(DesignStatement statement) {
    switch (statement.Kind) {
      case DesignStatementKind.Creation when statement.Target != _component.Name && this.PartOf(statement.TypeName!) is { } part:
        if (this.Construct(part, [.. statement.Arguments.Select(static a => SyntaxFactory.ParseExpression(a))], null) is { } created)
          _objects[statement.Target!] = created;
        this.Fields.Add(statement.Target!);
        break;
      // A property of the control itself was set with its others; here are the paths into its parts.
      case DesignStatementKind.Property when this.Root(statement.Target!) is { } root && (statement.Member!.Contains('.') || !ReferenceEquals(root, _control)):
        this.Assign(root, [.. statement.Member.Split('.').Select(static n => new Segment(n))], SyntaxFactory.ParseExpression(statement.Value!.Plain.Code));
        break;
      // To the document a bare series1.Name may be a member of the form: the variable is the first step of the path.
      case DesignStatementKind.Property when statement.Target == DesignDocument.RootName && statement.Member!.Split('.') is { Length: > 1 } steps && this.Root(steps[0]) is { } local:
        this.Assign(local, [.. steps.Skip(1).Select(static n => new Segment(n))], SyntaxFactory.ParseExpression(statement.Value!.Plain.Code));
        break;
      case DesignStatementKind.Opaque or DesignStatementKind.Foreign when statement.Original is { } original:
        this.Replay(original);
        break;
    }
  }

  private void Replay(StatementSyntax statement) {
    switch (statement) {
      case LocalDeclarationStatementSyntax { Declaration: { } declaration }:
        foreach (var variable in declaration.Variables)
          if (variable.Initializer?.Value is BaseObjectCreationExpressionSyntax creation && this.Create(creation, declaration.Type) is { } created)
            _objects[variable.Identifier.ValueText] = created;
        break;

      case ExpressionStatementSyntax { Expression: AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.SimpleAssignmentExpression } assignment }:
        if (Path(assignment.Left) is { Segments.Count: > 0 } path && this.Root(path.Root) is { } owner)
          this.Assign(owner, path.Segments, assignment.Right);
        break;

      // A handler changes nothing that shows.
      case ExpressionStatementSyntax { Expression: AssignmentExpressionSyntax }:
        break;

      case ExpressionStatementSyntax { Expression: InvocationExpressionSyntax call }:
        this.Call(call);
        break;

      // A loop, a condition, a block: whatever it does to the control happens at run time only.
      default:
        this.LeaveOut(statement);
        break;
    }
  }

  private void Call(InvocationExpressionSyntax call) {
    if (call.Expression is MemberAccessExpressionSyntax callee && Path(callee.Expression) is { } path && this.Root(path.Root) is { } root) {
      var method = callee.Name.Identifier.ValueText;
      if (path.Segments.Count == 0 && method is "BeginInit" or "EndInit" or "SuspendLayout" or "ResumeLayout" or "PerformLayout")
        return;
      if (path.Segments.Count == 0 || path.Segments[^1].Name is not { } name || this.Walk(root, path.Segments, path.Segments.Count - 1) is not { } owner
          || _catalog.FindPart(owner.GetType())?.FindMember(name) is not { Add: not null } member || member.GetValue(owner) is not { } collection
          || !this.Change(member, collection, method, call.ArgumentList.Arguments))
        _unread.Add(root);
      return;
    }

    // this.Fill(this.chart1) and Charts.Fill(series1) build something; this.tips.SetToolTip(this.chart1, "…") does not.
    var builds = call.Expression switch {
      IdentifierNameSyntax or MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax or BaseExpressionSyntax } => true,
      MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax type } => type.Identifier.ValueText is not "Controls" && _component.Document.FindComponent(type.Identifier.ValueText) is null,
      _ => false,
    };
    if (builds)
      this.LeaveOut(call.ArgumentList);
  }

  /// <summary>Notes that the parts a piece of code names are changed by something that is not read.</summary>
  private void LeaveOut(SyntaxNode code) {
    foreach (var name in code.DescendantNodes().OfType<IdentifierNameSyntax>())
      if (this.Root(name.Identifier.ValueText) is { } touched)
        _unread.Add(touched);
  }

  private bool Change(DesignerPartMember member, object collection, string method, SeparatedSyntaxList<ArgumentSyntax> arguments) {
    switch (method) {
      case "Clear" when arguments.Count == 0:
        member.Clear!(collection);
        return true;
      case "Add" when arguments is [var only] && this.Evaluate(only.Expression, member.ElementType!, out var item) && item is not null:
        return Try(() => member.Add!(collection, item));
      case "AddRange" when arguments is [var range] && Elements(range.Expression) is { } elements:
        var read = true;
        foreach (var element in elements)
          read &= this.Evaluate(element, member.ElementType!, out var one) && one is not null && Try(() => member.Add!(collection, one));
        return read;
      // Series.Add("Sales"), Points.AddXY(1, 20): the same as adding an object built from the arguments.
      case "Add" when !arguments.Any(static a => a.Expression.IsKind(SyntaxKind.NullLiteralExpression)) && _catalog.FindPart(member.ElementType!) is { } part && this.Construct(part, part.Name == "ChartPoint" ? [Zero, .. arguments.Select(static a => a.Expression)] : [.. arguments.Select(static a => a.Expression)], null) is { } built:
        return Try(() => member.Add!(collection, built));
      case "AddXY" or "AddY" when arguments.Count > 0 && _catalog.FindPart(member.ElementType!) is { Name: "ChartPoint" } part:
        ExpressionSyntax[] values = [.. arguments.Select(static a => a.Expression)];
        var label = method == "AddXY" && this.Evaluate(values[0], typeof(string), out var text) ? text as string : null;
        if (method == "AddY" || label is not null)
          values = [Zero, .. method == "AddY" ? values : values[1..]];
        if (this.Construct(part, values, null) is not { } point)
          return false;
        if (label is not null)
          part.FindProperty("AxisLabel")?.SetValue(point, label);
        return Try(() => member.Add!(collection, point));
      default:
        return false;
    }
  }

  private static ExpressionSyntax Zero => SyntaxFactory.LiteralExpression(SyntaxKind.NumericLiteralExpression, SyntaxFactory.Literal(0));

  /// <summary>Sets the property a path ends in; what cannot be read or is refused keeps its default.</summary>
  private void Assign(object root, IReadOnlyList<Segment> path, ExpressionSyntax value) {
    if (path[^1].Name is not { } name || this.Walk(root, path, path.Count - 1) is not { } owner || !this.Set(owner, name, value))
      _unread.Add(root);
  }

  private bool Set(object owner, string name, ExpressionSyntax value)
    => _catalog.FindPart(owner.GetType())?.FindProperty(name) is { } property
      && this.Evaluate(value, property.PropertyType, out var evaluated)
      && Try(() => property.SetValue(owner, evaluated));

  private static bool Try(Action change) {
    try {
      change();
      return true;
    } catch (Exception e) when (e is ArgumentException or InvalidOperationException or NotSupportedException or InvalidCastException or FormatException or NullReferenceException) {
      return false;
    }
  }

  private object? Create(BaseObjectCreationExpressionSyntax creation, TypeSyntax? declared) {
    var type = (creation as ObjectCreationExpressionSyntax)?.Type ?? declared;
    return type is null || this.PartOf(type.ToString()) is not { } part
      ? null
      : this.Construct(part, [.. creation.ArgumentList?.Arguments.Select(static a => a.NameColon is null ? a.Expression : SyntaxFactory.ParseExpression("")) ?? []], creation.Initializer);
  }

  private object? Construct(DesignerPartInfo part, ExpressionSyntax[] arguments, InitializerExpressionSyntax? initializer) {
    if (part.Factory is null)
      return null;

    var created = part.Factory();
    if (arguments.Length > 0 && !(part.Name == "ChartPoint" ? this.SetPoint(created, arguments) : this.SetPositional(part, created, arguments)))
      return null;

    foreach (var expression in initializer?.Expressions ?? default)
      if (expression is not AssignmentExpressionSyntax { Left: IdentifierNameSyntax name, Right: var value } || !this.Set(created, name.Identifier.ValueText, value))
        _unread.Add(created);

    return created;
  }

  private bool SetPositional(DesignerPartInfo part, object created, ExpressionSyntax[] arguments) {
    if (!_positional.TryGetValue(part.Name, out var overloads) || System.Array.Find(overloads, o => o.Length >= arguments.Length) is not { } names)
      return false;

    for (var i = 0; i < arguments.Length; ++i)
      if (!this.Set(created, names[i], arguments[i]))
        return false;

    return true;
  }

  /// <summary><c>new ChartPoint(x, y…)</c>, <c>(x, y, "label")</c>, <c>(x, new double[] { … })</c> and <c>(x, "5,3")</c>.</summary>
  private bool SetPoint(object point, ExpressionSyntax[] arguments) {
    if (!this.Set(point, "XValue", arguments[0]))
      return false;
    if (arguments.Length == 1)
      return true;
    if (arguments.Length == 2 && this.Evaluate(arguments[1], typeof(double[]), out var array) && array is double[] all)
      return Try(() => ((Charting.ChartPoint)point).YValues = all);
    if (arguments.Length == 2 && this.Evaluate(arguments[1], typeof(string), out var text) && text is string list)
      return Try(() => ((Charting.ChartPoint)point).YValues = new Charting.ChartPoint(0, list).YValues);

    var labelled = arguments.Length == 3 && this.Evaluate(arguments[2], typeof(string), out var label) && label is string;
    if (labelled && !this.Set(point, "Label", arguments[2]))
      return false;

    var values = new double[labelled ? 1 : arguments.Length - 1];
    for (var i = 0; i < values.Length; ++i)
      if (this.Evaluate(arguments[i + 1], typeof(double), out var value) && value is double number)
        values[i] = number;
      else
        return false;

    ((Charting.ChartPoint)point).YValues = values;
    return true;
  }

  /// <summary>A constant, or one of the parts already read; nothing else is a value.</summary>
  private bool Evaluate(ExpressionSyntax expression, Type type, out object? value) {
    value = null;
    if (expression is BaseObjectCreationExpressionSyntax creation && _catalog.FindPart(type) is not null)
      return (value = this.Create(creation, null)) is not null && type.IsInstanceOfType(value);
    if (Path(expression) is { } path && this.Root(path.Root) is { } root)
      return (value = this.Walk(root, path.Segments, path.Segments.Count)) is not null && type.IsInstanceOfType(value);
    if (type == typeof(double[]))
      return (value = this.Array<double>(expression)) is not null;
    if (type == typeof(Color[]))
      return (value = this.Array<Color>(expression)) is not null;

    // Text is not a number to a chart, although the converter would read "5" as one, nor a number text.
    return DesignValueConverter.TryConvert(expression, type, out value) && (type != typeof(string) || value is null || IsText(expression));

    static bool IsText(ExpressionSyntax e) => e switch {
      LiteralExpressionSyntax literal => literal.Token.Value is string,
      ParenthesizedExpressionSyntax inner => IsText(inner.Expression),
      BinaryExpressionSyntax joined => IsText(joined.Left),
      _ => false,
    };
  }

  private T[]? Array<T>(ExpressionSyntax expression) where T : struct {
    if (Elements(expression) is not { } elements)
      return null;

    var result = new T[elements.Count];
    for (var i = 0; i < result.Length; ++i)
      if (this.Evaluate(elements[i], typeof(T), out var value) && value is T element)
        result[i] = element;
      else
        return null;

    return result;
  }

  private static IReadOnlyList<ExpressionSyntax>? Elements(ExpressionSyntax expression) => expression switch {
    ArrayCreationExpressionSyntax { Initializer: { } explicitly } => explicitly.Expressions,
    ImplicitArrayCreationExpressionSyntax implicitly => implicitly.Initializer.Expressions,
    CollectionExpressionSyntax collection when collection.Elements.All(static e => e is ExpressionElementSyntax) => [.. collection.Elements.Select(static e => ((ExpressionElementSyntax)e).Expression)],
    _ => null,
  };

  /// <summary>The part a written type name stands for: the toolkit's own, not a type of the project with the same last name.</summary>
  private DesignerPartInfo? PartOf(string typeName)
    => _catalog.FindPart(typeName.StartsWith("Charting.", StringComparison.Ordinal) ? "Hawkynt.NativeForms." + typeName : typeName) is { Factory: not null } part && !part.Type.IsAssignableTo(typeof(Control)) ? part : null;

  private object? Root(string name) => name == _component.Name ? _control : _objects.GetValueOrDefault(name);

  /// <summary>Follows the first <paramref name="count"/> steps of a path through properties and collections.</summary>
  private object? Walk(object root, IReadOnlyList<Segment> path, int count) {
    object? at = root;
    for (var i = 0; i < count && at is not null; ++i)
      if (path[i].Name is { } name) {
        var part = _catalog.FindPart(at.GetType());
        at = part?.FindMember(name) is { } member ? member.GetValue(at) : part?.FindProperty(name)?.GetValue(at);
      } else
        at = this.ElementAt(at, path[i].Index!);

    return at;
  }

  private object? ElementAt(object collection, ExpressionSyntax index) {
    if (collection is not IEnumerable elements || !DesignValueConverter.TryConvert(index, typeof(object), out var key))
      return null;

    var i = 0;
    foreach (var element in elements)
      if (key is int wanted ? wanted == i++ : key is string name && element is Charting.ChartNamedElement named && named.Name == name)
        return element;

    return null;
  }

  /// <summary>One step of a path: a member's name, or the index of an element.</summary>
  private readonly record struct Segment(string? Name, ExpressionSyntax? Index = null);

  /// <summary>Splits <c>this.chart1.Series["Sales"].Points</c> into the variable it starts at and the steps from there.</summary>
  private static (string Root, List<Segment> Segments)? Path(ExpressionSyntax expression) {
    List<Segment> segments = [];
    for (var current = expression; ;)
      switch (current) {
        case ParenthesizedExpressionSyntax parenthesized:
          current = parenthesized.Expression;
          break;
        case CastExpressionSyntax cast:
          current = cast.Expression;
          break;
        case ElementAccessExpressionSyntax { ArgumentList.Arguments: [var index] } access:
          segments.Insert(0, new(null, index.Expression));
          current = access.Expression;
          break;
        case MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax } own:
          return (own.Name.Identifier.ValueText, segments);
        case MemberAccessExpressionSyntax { RawKind: (int)SyntaxKind.SimpleMemberAccessExpression } member:
          segments.Insert(0, new(member.Name.Identifier.ValueText));
          current = member.Expression;
          break;
        case IdentifierNameSyntax head:
          return (head.Identifier.ValueText, segments);
        default:
          return null;
      }
  }
}
