using System.Text.RegularExpressions;

namespace Hawkynt.NativeForms.Design.VisualBasic;

// Query expressions (VB spec 11.21) become C# query expressions. Where C# has no clause (Distinct, Skip, Take,
// Aggregate, the functions of Into), the operator Visual Basic calls is called on the query so far, and the clauses
// after it go on with a new "from".
internal sealed partial class VbConverter {
  /// <summary>Words C# reserves inside a query expression.</summary>
  private static readonly HashSet<string> QueryKeywords = new(StringComparer.Ordinal) {
    "ascending", "by", "descending", "equals", "from", "group", "into", "join", "let", "on", "orderby", "select", "where",
  };

  /// <summary>The query operators <c>Into</c> usually names, in their .NET spelling; others are spelled as written.</summary>
  private static readonly Dictionary<string, string> AggregateFunctions = new[] {
    "All", "Any", "Average", "Count", "First", "FirstOrDefault", "Last", "LastOrDefault", "LongCount", "Max", "Min", "Single", "SingleOrDefault", "Sum", "ToArray", "ToList",
  }.ToDictionary(n => n, StringComparer.OrdinalIgnoreCase);

  // How many query expressions enclose the place being converted.
  private int _queries;

  /// <summary>A C# identifier as it is written here: <c>@group</c> inside a query expression.</summary>
  private string InQuery(string name) => _queries > 0 && QueryKeywords.Contains(name) ? "@" + name : name;

  private HashSet<string>? _identifiers;

  /// <summary>A name for a variable Visual Basic does not have, that nothing in the file uses, further down included.</summary>
  private string FreshVariable(string stem) {
    _identifiers ??= _tree.Tokens.Where(t => t.Identifier is not null).Select(t => t.Identifier!).ToHashSet(StringComparer.Ordinal);
    string name;
    do
      name = this.Fresh(stem);
    while (_identifiers.Contains(name));
    return name;
  }

  private CsExpr Query(VbQuery query) {
    this.Using("System.Linq");
    var builder = new QueryBuilder(this, query.Clauses);
    this.PushScope();
    ++_queries;
    try {
      return builder.Build();
    } finally {
      --_queries;
      this.PopScope();
    }
  }

  /// <summary>
  /// The name Visual Basic gives an unnamed member of <c>Select</c>, <c>Group By</c> or <c>New With</c> (VB spec 11.10.4):
  /// the last name of a member access or of a call without arguments; for an XML axis the element's or attribute's name.
  /// </summary>
  private static string? InferredName(VbExpression expression) => expression switch {
    VbName name => name.Identifier,
    VbMemberAccess { Target: VbXmlMemberAccess { Axis: not VbXmlAxis.Attribute } axis } => InferredName(axis),
    VbMemberAccess access => access.Identifier,
    VbXmlMemberAccess axis => IdentifierPattern().IsMatch(axis.Name.Local) ? axis.Name.Local : null,
    VbInvocation { Arguments.Count: 0 } call => InferredName(call.Target),
    VbInvocation { Arguments.Count: 1, Target: VbXmlMemberAccess { Axis: not VbXmlAxis.Attribute } axis } => InferredName(axis),
    _ => null,
  };

  [GeneratedRegex(@"^[\p{L}_][\p{L}\p{Nd}_]*$")]
  private static partial Regex IdentifierPattern();

  // The type argument of a sequence type as this converter writes it.
  [GeneratedRegex(@"^(?:System\.Collections\.(?:Generic|ObjectModel)\.)?(?:IEnumerable|IOrderedEnumerable|IQueryable|IList|ICollection|IReadOnlyList|IReadOnlyCollection|List|HashSet|SortedSet|Queue|Stack|LinkedList|Collection|ObservableCollection|BindingList)<(.+)>$")]
  private static partial Regex SequencePattern();

  /// <summary>The element type of a sequence type; null when the name does not tell.</summary>
  private static string? ElementTypeOf(string? type) {
    if (type is null)
      return null;
    if (type == "string")
      return "char";
    if (type.EndsWith(']'))
      return type[..type.LastIndexOf('[')];
    return SequencePattern().Match(type) is { Success: true } match ? match.Groups[1].Value : null;
  }

  /// <summary>The type of a query where its clauses tell it: <c>IEnumerable&lt;T&gt;</c>, or the value of an <c>Aggregate</c>.</summary>
  private string? InferType(VbQuery query) {
    if (query.Clauses[0] is VbAggregateClause { Into: [{ Function: var function }] })
      return function.Identifier!.ToUpperInvariant() switch { "COUNT" => "int", "LONGCOUNT" => "long", "ANY" or "ALL" => "bool", _ => null };
    this.PushScope();
    try {
      // The element is the one range variable in scope at the end, unless a Select computes it.
      string? element = null;
      var single = false;
      foreach (var clause in query.Clauses)
        switch (clause) {
          case VbFromClause from:
            single = from.Ranges.Count == 1 && clause == query.Clauses[0];
            foreach (var range in from.Ranges)
              Add(range.Name, element = range.Type is null ? ElementTypeOf(this.InferType(range.Source)) : this.TypeName(range.Type));
            break;
          case VbLetClause let:
            single = false;
            foreach (var item in let.Items)
              Add(item.Name, item.Type is null ? this.InferType(item.Value) : this.TypeName(item.Type));
            break;
          case VbSelectClause { Items: [var item] }:
            single = true;
            element = item.Type is null ? this.InferType(item.Value) : this.TypeName(item.Type);
            Add(item.Name, element);
            break;
          case VbWhereClause or VbOrderByClause or VbDistinctClause or VbPartitionClause:
            break;
          default:
            return null;
        }
      return single && element is not null ? "IEnumerable<" + element + ">" : null;
    } finally {
      this.PopScope();
    }

    void Add(VbToken? name, string? type) {
      if (name is not null)
        _scopes[^1][VbProjectModel.Identifier(name)] = new(VbProjectModel.Identifier(name), type, type?.EndsWith(']') == true);
    }
  }

  /// <summary>A range variable: its name, and the C# that reads it where the query is now.</summary>
  private sealed record RangeVariable(string Name, string Text, string? Type) {
    internal string Member => CSharpWriter.Name(this.Name);
  }

  /// <summary>Writes the clauses of one query expression.</summary>
  private sealed class QueryBuilder(VbConverter converter, IReadOnlyList<VbQueryClause> clauses) {
    // The C# clauses so far, "from" first. _closed: the last one is a "select", so a clause after it needs "into".
    private readonly List<string> _lines = [];
    private bool _closed;
    // The query so far as a primary expression, after an operator C# has no clause for; _lines is empty then.
    private string? _sequence;
    // The source of a query that is nothing but "from x in source".
    private string? _source;
    private List<RangeVariable> _variables = [];
    // The variable that holds all of _variables as its members, if one does.
    private string? _row;

    internal CsExpr Build() {
      if (clauses[0] is VbAggregateClause aggregate)
        return this.Aggregate(aggregate);
      this.Clauses(clauses);
      this.Close();
      return _sequence is not null ? new(_sequence) : new(this.Text(), CsExpr.Lambda);
    }

    private void Clauses(IReadOnlyList<VbQueryClause> all) {
      for (var i = 0; i < all.Count; ++i) {
        var last = i == all.Count - 1;
        switch (all[i]) {
          case VbFromClause from:
            foreach (var range in from.Ranges)
              this.From(range);
            break;
          case VbWhereClause where:
            this.Open();
            this.Add("where " + Clause(converter.Expr(where.Condition)));
            break;
          case VbLetClause let:
            this.Open();
            foreach (var item in let.Items)
              this.Let(VbProjectModel.Identifier(item.Name ?? throw Malformed("Let")), Clause(this.Value(item)), item.Type is null ? converter.InferType(item.Value) : converter.TypeName(item.Type));
            break;
          case VbSelectClause select:
            this.Select(select.Items);
            break;
          case VbDistinctClause:
            this.Call(".Distinct()");
            break;
          case VbPartitionClause { IsWhile: false } partition:
            this.Call("." + partition.Operator + "(" + converter.Expr(partition.Value).Text + ")");
            break;
          case VbPartitionClause partition: {
            var sequence = this.Sequence();
            _sequence = sequence + "." + partition.Operator + "While(" + this.Lambda(partition.Value) + ")";
            break;
          }
          case VbOrderByClause order:
            this.Open();
            this.Add("orderby " + string.Join(", ", order.Keys.Select(k => Clause(converter.Expr(k.Key)) + (k.Descending ? " descending" : ""))));
            break;
          case VbJoinClause join:
            this.Join(join, last);
            break;
          case VbGroupByClause group:
            this.GroupBy(group, last);
            break;
          case VbAggregateClause aggregate:
            this.LetAggregate(aggregate, last);
            break;
        }
      }
    }

    private static Exception Malformed(string clause) => NotConverted("Query expression", $"A variable of the {clause} clause has no name.");

    // ---- The state of the query --------------------------------------------------------------------------

    // An expression inside a clause; a query there takes parentheses, or it would swallow the clauses after it.
    private static string Clause(CsExpr expression) => expression.At(CsExpr.Conditional);

    private void Add(string line) {
      _lines.Add(line);
      _source = null;
    }

    private void Variables(IEnumerable<RangeVariable> variables) {
      _variables = [.. variables];
      this.Scope(_variables);
    }

    // The names a clause sees: the range variables, over the locals around the query.
    private void Scope(IEnumerable<RangeVariable> variables) {
      var scope = converter._scopes[^1];
      scope.Clear();
      foreach (var variable in variables) {
        scope[variable.Name] = new(variable.Text, variable.Type, variable.Type?.EndsWith(']') == true, ElementTypeOf(variable.Type));
        converter._usedNames.Add(variable.Name);
      }
    }

    private void Declare(string name, string? type) {
      _row = null;
      this.Variables(_variables.Append(new(name, converter.InQuery(CSharpWriter.Name(name)), type)));
    }

    /// <summary>Makes the query ready for another clause: names the elements of a finished one.</summary>
    private void Open() {
      if (_lines.Count > 0 && !_closed)
        return;
      var (name, variables) = this.Element(_variables);
      if (_sequence is not null) {
        this.Add("from " + name + " in " + _sequence);
        _sequence = null;
      } else
        _lines[^1] += " into " + name;
      _closed = false;
      _row = variables.Count == 1 ? null : name;
      this.Variables(variables);
    }

    /// <summary>A variable for the elements of a finished query, and how the range variables read from it.</summary>
    private (string Name, List<RangeVariable> Variables) Element(IReadOnlyList<RangeVariable> variables) {
      if (variables.Count == 1) {
        var name = converter.InQuery(variables[0].Member);
        return (name, [variables[0] with { Text = name }]);
      }
      var row = converter.FreshVariable(variables.Count == 0 ? "item" : "row");
      return (row, [.. variables.Select(v => v with { Text = row + "." + converter.InQuery(v.Member) })]);
    }

    /// <summary>Ends the query with the <c>select</c> Visual Basic implies: the range variables in scope.</summary>
    private void Close() {
      if (_sequence is not null || _closed)
        return;
      _lines.Add("select " + this.Elements());
      _closed = true;
    }

    private string Elements() => _row ?? (_variables.Count == 1 ? _variables[0].Text : Anonymous(_variables.Select(v => (converter.InQuery(v.Member), v.Text))));

    private string Text() {
      var first = converter._tree.Tokens[clauses[0].First].Line;
      if (clauses.All(c => converter._tree.Tokens[c.First].Line == first))
        return string.Join(' ', _lines);
      return string.Join(converter._w.NewLine + new string(' ', (converter._w.Indent + converter._queries) * 4), _lines);
    }

    /// <summary>The query so far as the receiver of a call.</summary>
    private string Sequence() {
      this.Close();
      var text = _sequence ?? _source ?? "(" + this.Text() + ")";
      _lines.Clear();
      _closed = false;
      _source = null;
      _row = null;
      return text;
    }

    private void Call(string call) => _sequence = this.Sequence() + call;

    /// <summary><c>x => value</c> over the elements of the finished query so far.</summary>
    private string Lambda(VbExpression value) => this.Lambda(_variables, value);

    private string Lambda(IReadOnlyList<RangeVariable> elements, VbExpression value) {
      var (name, variables) = this.Element(elements);
      this.Scope(variables);
      var text = name + " => " + converter.Expr(value).At(CsExpr.Conditional);
      this.Scope(_variables);
      return text;
    }

    private static string Anonymous(IEnumerable<(string Name, string Text)> members) => "new { " + string.Join(", ", members.Select(m => Member(m.Name, m.Text))) + " }";

    // C# takes the member's name from a variable or member access, as Visual Basic does; otherwise it is written.
    private static string Member(string name, string text)
      => (text == name || text.EndsWith("." + name, StringComparison.Ordinal)) && text.All(c => char.IsLetterOrDigit(c) || c is '_' or '.' or '@') ? text : name + " = " + text;

    // ---- Clauses -------------------------------------------------------------------------------------------

    private CsExpr Value(VbExpressionRange item) => item switch {
      { Type: { } type } => this.Typed(item.Value, converter.TypeName(type)),
      // C# takes the element's type from the lambda itself, so the result type Visual Basic declares is written out.
      { Value: VbLambda lambda } => converter.Lambda(lambda, declareResult: true),
      _ => converter.Expr(item.Value),
    };

    private CsExpr Typed(VbExpression value, string type)
      => IntrinsicTypes.ContainsValue(type) ? converter.Convert(value, type, explicitly: false)
        : converter.InferType(value) == type ? converter.Expr(value)
        : new("(" + type + ")" + converter.Converted(value, type).At(CsExpr.Unary), CsExpr.Unary);

    // "T x in source", and the source and element type on their own.
    private (string Text, string Source, string? Type) Range(VbCollectionRange range, string name) {
      var source = converter.Expr(range.Source);
      var element = ElementTypeOf(converter.InferType(range.Source));
      var type = range.Type is null ? null : converter.TypeName(range.Type);
      // C# writes Cast<T>() for a declared type; Visual Basic does nothing when the elements have it.
      return ((type is null || type == element ? "" : type + " ") + name + " in " + Clause(source), type is null || type == element ? source.AsPrimary : "", type ?? element);
    }

    private void From(VbCollectionRange range) {
      var name = VbProjectModel.Identifier(range.Name);
      var first = _lines.Count == 0 && _sequence is null;
      if (!first)
        this.Open();
      var (text, source, type) = this.Range(range, converter.InQuery(CSharpWriter.Name(name)));
      this.Add("from " + text);
      if (first && source.Length > 0)
        _source = source;
      this.Declare(name, type);
    }

    private void Let(string name, string value, string? type) {
      this.Add("let " + converter.InQuery(CSharpWriter.Name(name)) + " = " + value);
      this.Declare(name, type);
    }

    private List<(string? Name, string Text, string? Type)> Items(IReadOnlyList<VbExpressionRange> items) => [.. items.Select(i => {
      var text = Clause(this.Value(i));
      var type = i.Type is null ? converter.InferType(i.Value) : converter.TypeName(i.Type);
      // A null has no type to infer the member or element from.
      return (i.Name is null ? InferredName(i.Value) : VbProjectModel.Identifier(i.Name), text == "null" ? "(" + (type ?? "object") + ")null" : text, type);
    })];

    private string Row(List<(string? Name, string Text, string? Type)> items, string clause)
      => items.Count == 1 ? items[0].Text : Anonymous(items.Select(i => (converter.InQuery(CSharpWriter.Name(i.Name ?? throw Malformed(clause))), i.Text)));

    private void Select(IReadOnlyList<VbExpressionRange> values) {
      this.Open();
      var items = this.Items(values);
      this.Add("select " + this.Row(items, "Select"));
      _closed = true;
      _row = null;
      _variables = [.. items.Where(i => i.Name is not null).Select(i => new RangeVariable(i.Name!, "", i.Type))];
    }

    private void GroupBy(VbGroupByClause group, bool last) {
      this.Open();
      var elements = _variables;
      var element = this.Elements();
      if (group.Items.Count > 0) {
        var items = this.Items(group.Items);
        element = this.Row(items, "Group");
        elements = [.. items.Where(i => i.Name is not null).Select(i => new RangeVariable(i.Name!, "", i.Type))];
      }
      var keys = this.Items(group.Keys);
      var name = this.GroupName(group.Into);
      this.Add("group " + element + " by " + this.Row(keys, "Group By") + " into " + name);
      _row = null;
      this.Variables(keys.Where(k => k.Name is not null).Select(k => new RangeVariable(k.Name!, name + ".Key" + (keys.Count == 1 ? "" : "." + converter.InQuery(CSharpWriter.Name(k.Name!))), k.Type)));
      this.Into(group.Into, name, elements, last);
    }

    // The variable of a group: the name Into gives it, or one of our own when it only aggregates.
    private string GroupName(IReadOnlyList<VbAggregation> into)
      => into.FirstOrDefault(a => a.IsGroup) is { } named ? converter.InQuery(CSharpWriter.Name(VbProjectModel.Identifier(named.Name))) : converter.FreshVariable("grouped");

    /// <summary>The variables <c>Into</c> adds: the group itself, and the value of each function called on it.</summary>
    private void Into(IReadOnlyList<VbAggregation> into, string group, IReadOnlyList<RangeVariable> elements, bool last) {
      foreach (var aggregation in into) {
        var name = VbProjectModel.Identifier(aggregation.Name);
        if (aggregation.IsGroup) {
          _row = null;
          this.Variables(_variables.Append(new(name, group, elements is [{ Type: { } type }] ? "IEnumerable<" + type + ">" : null)));
          continue;
        }
        var value = group + this.Function(aggregation, elements);
        if (last) {
          // The implied select reads each value once: no variable needed.
          _row = null;
          this.Variables(_variables.Append(new(name, value, null)));
        } else
          this.Let(name, value, null);
      }
    }

    private string Function(VbAggregation aggregation, IReadOnlyList<RangeVariable> elements) {
      var name = VbProjectModel.Identifier(aggregation.Function);
      return "." + AggregateFunctions.GetValueOrDefault(name, name) + "(" + (aggregation.Argument is { } argument ? this.Lambda(elements, argument) : "") + ")";
    }

    // ---- Joins ---------------------------------------------------------------------------------------------

    private void Join(VbJoinClause join, bool last) {
      this.Open();
      var name = converter.InQuery(CSharpWriter.Name(VbProjectModel.Identifier(join.Range.Name)));
      string range;
      List<RangeVariable> joined;
      if (join.Range.Joins.Count == 0) {
        (range, _, var type) = this.Range(join.Range, name);
        joined = [new(VbProjectModel.Identifier(join.Range.Name), name, type)];
      } else {
        // Join y In ys Join z In zs On … On …: the inner join is a query of its own.
        var inner = new QueryBuilder(converter, [join.Range.Joins[0]]);
        converter.PushScope();
        try {
          inner.From(join.Range with { Joins = [] });
          foreach (var nested in join.Range.Joins)
            inner.Join(nested, last: false);
          var sequence = inner.Sequence();
          (name, joined) = inner.Element(inner._variables);
          range = name + " in " + sequence;
        } finally {
          converter.PopScope();
        }
      }

      var outer = _variables;
      var pairs = join.Conditions.Select(c => {
        var swapped = Reads(c.Left, joined) && !Reads(c.Right, joined);
        if (!swapped && !Reads(c.Right, joined))
          throw NotConverted("Query expression", "A Join condition that does not compare the joined collection with the query is not converted.");
        return swapped ? (Outer: c.Right, Inner: c.Left) : (Outer: c.Left, Inner: c.Right);
      }).ToList();
      var outerKeys = pairs.Select(p => Clause(converter.Expr(p.Outer))).ToList();
      this.Scope(joined);
      var innerKeys = pairs.Select(p => Clause(converter.Expr(p.Inner))).ToList();
      this.Scope(outer);

      var line = "join " + range + " on " + Keys(outerKeys) + " equals " + Keys(innerKeys);
      if (join.Into is not { } into) {
        this.Add(line);
        _row = null;
        this.Variables(outer.Concat(joined));
        return;
      }
      var group = this.GroupName(into);
      this.Add(line + " into " + group);
      this.Into(into, group, joined, last);

      static string Keys(List<string> keys) => keys.Count == 1 ? keys[0] : "new { " + string.Join(", ", keys.Select((k, i) => "Key" + (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture) + " = " + k)) + " }";
    }

    private static bool Reads(VbExpression expression, List<RangeVariable> variables)
      => VbWalker.DescendantsAndSelf(expression).OfType<VbName>().Any(n => variables.Any(v => v.Name.Equals(n.Identifier, StringComparison.OrdinalIgnoreCase)));

    // ---- Aggregate -----------------------------------------------------------------------------------------

    /// <summary><c>Aggregate x In xs … Into Sum(x.P)</c>: the function called on the query; several give an object with one member each.</summary>
    private CsExpr Aggregate(VbAggregateClause aggregate) {
      this.Clauses(aggregate.Clauses);
      var elements = _variables;
      var sequence = this.Sequence();
      if (aggregate.Into is [var only])
        return new(sequence + this.Function(only, elements));
      // The query is evaluated by each function, its source only once.
      var all = converter.FreshVariable("all");
      return new("new[] { " + sequence + " }.Select(" + all + " => " + Anonymous(aggregate.Into.Select(a =>
        (CSharpWriter.Name(VbProjectModel.Identifier(a.Name)), all + this.Function(a, elements)))) + ").First()");
    }

    /// <summary><c>Aggregate</c> inside a query: a <c>let</c> for each value.</summary>
    private void LetAggregate(VbAggregateClause aggregate, bool last) {
      this.Open();
      var inner = new QueryBuilder(converter, aggregate.Clauses);
      List<RangeVariable> elements;
      string sequence;
      converter.PushScope();
      try {
        inner.Clauses(aggregate.Clauses);
        elements = inner._variables;
        sequence = inner.Sequence();
      } finally {
        converter.PopScope();
      }
      if (aggregate.Into.Count > 1) {
        var all = converter.FreshVariable("all");
        this.Add("let " + all + " = " + sequence);
        sequence = all;
      }
      this.Into(aggregate.Into, sequence, elements, last);
    }
  }
}
