namespace Hawkynt.NativeForms.Design.VisualBasic;

/// <summary>Enumerates the nodes of a VB syntax tree, for the scans the converter makes before it writes a member.</summary>
internal static class VbWalker {
  /// <summary>Every node below the statements, depth first, lambdas included.</summary>
  internal static IEnumerable<VbNode> DescendantsOf(IEnumerable<VbStatement> statements) {
    var stack = new Stack<VbNode>(statements.Reverse());
    while (stack.TryPop(out var node)) {
      yield return node;
      var children = Children(node).ToList();
      for (var i = children.Count - 1; i >= 0; --i)
        stack.Push(children[i]);
    }
  }

  internal static IEnumerable<VbNode> DescendantsAndSelf(VbNode node) {
    var stack = new Stack<VbNode>();
    stack.Push(node);
    while (stack.TryPop(out var current)) {
      yield return current;
      var children = Children(current).ToList();
      for (var i = children.Count - 1; i >= 0; --i)
        stack.Push(children[i]);
    }
  }

  private static IEnumerable<VbNode> Of(params VbNode?[] nodes) => nodes.OfType<VbNode>();

  private static IEnumerable<VbNode> Arguments(IEnumerable<VbArgument> arguments) => arguments.SelectMany(a => Of(a.LowerBound, a.Value));

  private static IEnumerable<VbNode> Range(VbCollectionRange range) => range.Joins.Prepend<VbNode>(range.Source);

  private static IEnumerable<VbNode> Into(IEnumerable<VbAggregation>? aggregations) => (aggregations ?? []).SelectMany(a => Of(a.Argument));

  internal static IEnumerable<VbNode> Children(VbNode node) => node switch {
    VbMemberAccess n => Of(n.Target),
    VbInvocation n => Of(n.Target).Concat(Arguments(n.Arguments)),
    VbUnary n => Of(n.Operand),
    VbBinary n => Of(n.Left, n.Right),
    VbTypeOf n => Of(n.Operand),
    VbParenthesized n => Of(n.Inner),
    VbTuple n => Arguments(n.Elements),
    VbCast n => Of(n.Operand),
    VbNameOf n => Of(n.Operand),
    VbNew n => Arguments(n.Arguments ?? []).Concat(n.Members?.Select(m => m.Value) ?? []).Concat(Of(n.Collection)),
    VbAnonymousNew n => n.Members.Select(m => m.Value),
    VbArrayCreation n => Arguments(n.Bounds ?? []).Append(n.Initializer),
    VbCollectionLiteral n => n.Items,
    VbTernary n => Of(n.Condition, n.WhenTrue, n.WhenFalse),
    VbLambda n => Of(n.Body, n.Statement).Concat(n.Block ?? []),
    VbInterpolatedString n => n.Parts.Select(p => p.Expression).OfType<VbNode>(),
    VbXmlLiteral n => n.Embedded,
    VbXmlMemberAccess n => Of(n.Target),
    VbQuery n => n.Clauses,
    VbFromClause n => n.Ranges.SelectMany(Range),
    VbWhereClause n => Of(n.Condition),
    VbLetClause n => n.Items.Select(i => i.Value),
    VbSelectClause n => n.Items.Select(i => i.Value),
    VbPartitionClause n => Of(n.Value),
    VbOrderByClause n => n.Keys.Select(k => k.Key),
    VbJoinClause n => Range(n.Range).Concat(n.Conditions.SelectMany(c => Of(c.Left, c.Right))).Concat(Into(n.Into)),
    VbGroupByClause n => n.Items.Concat(n.Keys).Select(i => i.Value).Concat(Into(n.Into)),
    VbAggregateClause n => n.Clauses.Concat(Into(n.Into)),
    VbLocalDeclaration n => n.Declarators.SelectMany(d => Of(d.Value).Concat(d.Names.SelectMany(m => m.Arrays.SelectMany(a => Arguments(a.Bounds ?? []))))),
    VbAssignment n => Of(n.Target, n.Value),
    VbExpressionStatement n => Of(n.Expression),
    VbIf n => Of(n.Condition).Concat(n.Then).Concat(n.ElseIfs.SelectMany(e => Of(e.Condition).Concat(e.Block))).Concat(n.Else ?? []),
    VbSelect n => Of(n.Expression).Concat(n.Cases.SelectMany(c => c.Clauses.SelectMany(k => Of(k.Value, k.Upper)).Concat(c.Block))),
    VbFor n => Of(n.Variable.Variable, n.From, n.To, n.Step).Concat(n.Block),
    VbForEach n => Of(n.Variable.Variable, n.Collection).Concat(n.Block),
    VbWhile n => Of(n.Condition).Concat(n.Block),
    VbDo n => Of(n.Top, n.Bottom).Concat(n.Block),
    VbTry n => n.Block.Concat(n.Catches.SelectMany(c => Of(c.When).Concat(c.Block))).Concat(n.Finally ?? []),
    VbUsing n => Of(n.Resource).Concat(n.Declarators?.SelectMany(d => Of(d.Value)) ?? []).Concat(n.Block),
    VbSyncLock n => Of(n.Expression).Concat(n.Block),
    VbWith n => Of(n.Expression).Concat(n.Block),
    VbReturn n => Of(n.Value),
    VbThrow n => Of(n.Value),
    VbRaiseEvent n => Arguments(n.Arguments),
    VbHandlerStatement n => Of(n.Event, n.Handler),
    VbReDim n => n.Clauses,
    VbErase n => n.Targets,
    VbSimpleStatement n => Of(n.Value),
    VbTypeBlock n => n.Members,
    VbNamespace n => n.Members,
    VbMethod n => n.Body ?? [],
    VbProperty n => Of(n.Initializer).Concat(n.Accessors ?? []),
    VbAccessor n => n.Body,
    VbEvent n => n.Accessors ?? [],
    VbField n => n.Declarators.SelectMany(d => Of(d.Value).Concat(d.Names.SelectMany(m => m.Arrays.SelectMany(a => Arguments(a.Bounds ?? []))))),
    VbCompilationUnit n => n.Members,
    _ => [],
  };
}
