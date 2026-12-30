namespace Hawkynt.NativeForms.Design.VisualBasic;

/// <summary>
/// A node of the VB.NET syntax tree. It spans the tokens <see cref="First"/> to <see cref="Last"/> of its
/// <see cref="VbSyntaxTree"/>; the tokens keep every character of the source, comments included.
/// </summary>
internal abstract class VbNode {
  internal int First { get; set; }
  internal int Last { get; set; }
}

// ---- Types ------------------------------------------------------------------------------------------------

internal abstract class VbType : VbNode;

/// <summary><c>Integer</c>, <c>String</c>, <c>Object</c>, …; <see cref="Keyword"/> is canonical.</summary>
internal sealed class VbPredefinedType(string keyword) : VbType {
  internal string Keyword { get; } = keyword;
}

/// <summary>One segment of a qualified name: <c>List(Of T)</c>. An empty argument list is an open generic, <c>List(Of )</c>.</summary>
internal sealed record VbNamePart(VbToken Name, IReadOnlyList<VbType?>? TypeArguments);

/// <summary><c>Global.System.Collections.Generic.List(Of Integer)</c>.</summary>
internal sealed class VbNamedType(IReadOnlyList<VbNamePart> parts, bool global) : VbType {
  internal IReadOnlyList<VbNamePart> Parts { get; } = parts;
  internal bool Global { get; } = global;
  internal string Dotted => string.Join('.', this.Parts.Select(p => p.Name.Identifier ?? p.Name.Text));
}

/// <summary><c>T()</c>, <c>T(,)</c>, <c>T()()</c>; each entry of <see cref="Ranks"/> is the rank of one array level, outermost first.</summary>
internal sealed class VbArrayType(VbType element, IReadOnlyList<int> ranks) : VbType {
  internal VbType Element { get; } = element;
  internal IReadOnlyList<int> Ranks { get; } = ranks;
}

/// <summary>One element of a tuple type: <c>Integer</c> or <c>X As Integer</c>.</summary>
internal sealed record VbTupleElement(VbToken? Name, VbType Type);

/// <summary><c>(Integer, String)</c>, <c>(X As Integer, Y As Integer)</c>.</summary>
internal sealed class VbTupleType(IReadOnlyList<VbTupleElement> elements) : VbType {
  internal IReadOnlyList<VbTupleElement> Elements { get; } = elements;
}

/// <summary><c>Integer?</c>.</summary>
internal sealed class VbNullableType(VbType element) : VbType {
  internal VbType Element { get; } = element;
}

// ---- Expressions ------------------------------------------------------------------------------------------

internal abstract class VbExpression : VbNode;

internal sealed class VbLiteral(VbToken token) : VbExpression {
  internal VbToken Token { get; } = token;
}

/// <summary>A simple name, with type arguments if written <c>Foo(Of T)</c>.</summary>
internal sealed class VbName(VbToken token, IReadOnlyList<VbType?>? typeArguments = null) : VbExpression {
  internal VbToken Token { get; } = token;
  internal string Identifier => this.Token.Identifier ?? this.Token.Text;
  internal IReadOnlyList<VbType?>? TypeArguments { get; } = typeArguments;
}

/// <summary><c>Me</c>, <c>MyBase</c>, <c>MyClass</c>, <c>Global</c>.</summary>
internal sealed class VbKeywordExpression(string keyword) : VbExpression {
  internal string Keyword { get; } = keyword;
}

/// <summary>A predefined type used as an expression: <c>Integer.MaxValue</c>, <c>String.Empty</c>.</summary>
internal sealed class VbTypeExpression(VbType type) : VbExpression {
  internal VbType Type { get; } = type;
}

/// <summary><c>a.b</c>, <c>a!b</c> (dictionary access), <c>a?.b</c>; a null <see cref="Target"/> is the <c>With</c> object.</summary>
internal sealed class VbMemberAccess(VbExpression? target, string @operator, VbToken name, IReadOnlyList<VbType?>? typeArguments) : VbExpression {
  internal VbExpression? Target { get; } = target;
  internal string Operator { get; } = @operator;
  internal VbToken Name { get; } = name;
  internal string Identifier => this.Name.Identifier ?? this.Name.Text;
  internal IReadOnlyList<VbType?>? TypeArguments { get; } = typeArguments;
}

/// <summary>An argument: positional, named (<c>x:=1</c>), omitted (<c>f(1,,3)</c>), or an array bound <c>0 To 5</c>.</summary>
internal sealed class VbArgument(VbToken? name, VbExpression? value, VbExpression? lowerBound = null) : VbNode {
  internal VbToken? Name { get; } = name;
  internal VbExpression? Value { get; } = value;
  /// <summary>The lower bound of <c>lower To upper</c>; <see cref="Value"/> is then the upper bound.</summary>
  internal VbExpression? LowerBound { get; } = lowerBound;
}

/// <summary><c>target(arguments)</c>: a call, an element access or a default property; VB's syntax does not say which.</summary>
internal sealed class VbInvocation(VbExpression target, IReadOnlyList<VbArgument> arguments, bool nullConditional = false) : VbExpression {
  internal VbExpression Target { get; } = target;
  internal IReadOnlyList<VbArgument> Arguments { get; } = arguments;
  internal bool NullConditional { get; } = nullConditional;
}

/// <summary><c>Not</c>, <c>-</c>, <c>+</c>, <c>AddressOf</c>, <c>Await</c>.</summary>
internal sealed class VbUnary(string @operator, VbExpression operand) : VbExpression {
  internal string Operator { get; } = @operator;
  internal VbExpression Operand { get; } = operand;
}

/// <summary>A binary operator; <see cref="Operator"/> is its canonical spelling (<c>AndAlso</c>, <c>&lt;&gt;</c>, <c>\</c>, <c>Mod</c>, …).</summary>
internal sealed class VbBinary(string @operator, VbExpression left, VbExpression right) : VbExpression {
  internal string Operator { get; } = @operator;
  internal VbExpression Left { get; } = left;
  internal VbExpression Right { get; } = right;
}

/// <summary><c>TypeOf x Is T</c> or <c>TypeOf x IsNot T</c>.</summary>
internal sealed class VbTypeOf(VbExpression operand, VbType type, bool negated) : VbExpression {
  internal VbExpression Operand { get; } = operand;
  internal VbType Type { get; } = type;
  internal bool Negated { get; } = negated;
}

/// <summary><c>(1, "a")</c>, <c>(X:=1, Y:=2)</c>.</summary>
internal sealed class VbTuple(IReadOnlyList<VbArgument> elements) : VbExpression {
  internal IReadOnlyList<VbArgument> Elements { get; } = elements;
}

internal sealed class VbParenthesized(VbExpression inner) : VbExpression {
  internal VbExpression Inner { get; } = inner;
}

/// <summary><c>CType(x, T)</c>, <c>DirectCast</c>, <c>TryCast</c>, or an intrinsic conversion <c>CInt(x)</c> (no <see cref="Type"/>).</summary>
internal sealed class VbCast(string keyword, VbExpression operand, VbType? type) : VbExpression {
  internal string Keyword { get; } = keyword;
  internal VbExpression Operand { get; } = operand;
  internal VbType? Type { get; } = type;
}

internal sealed class VbGetType(VbType type) : VbExpression {
  internal VbType Type { get; } = type;
}

internal sealed class VbNameOf(VbExpression operand) : VbExpression {
  internal VbExpression Operand { get; } = operand;
}

/// <summary>A field initializer of <c>With {.Name = value}</c>; <see cref="Key"/> for anonymous types.</summary>
internal sealed record VbFieldInitializer(VbToken? Name, VbExpression Value, bool Key);

/// <summary><c>New T(arguments) [With {…} | From {…}]</c>.</summary>
internal sealed class VbNew(VbType type, IReadOnlyList<VbArgument>? arguments) : VbExpression {
  internal VbType Type { get; } = type;
  internal IReadOnlyList<VbArgument>? Arguments { get; } = arguments;
  internal IReadOnlyList<VbFieldInitializer>? Members { get; init; }
  internal VbCollectionLiteral? Collection { get; init; }
}

/// <summary><c>New With {.A = 1}</c>.</summary>
internal sealed class VbAnonymousNew(IReadOnlyList<VbFieldInitializer> members) : VbExpression {
  internal IReadOnlyList<VbFieldInitializer> Members { get; } = members;
}

/// <summary><c>New T(bounds)…() {items}</c>: <see cref="Bounds"/> are upper bounds of the first level, <see cref="Ranks"/> every level's rank.</summary>
internal sealed class VbArrayCreation(VbType element, IReadOnlyList<VbArgument>? bounds, IReadOnlyList<int> ranks, VbCollectionLiteral initializer) : VbExpression {
  internal VbType Element { get; } = element;
  internal IReadOnlyList<VbArgument>? Bounds { get; } = bounds;
  internal IReadOnlyList<int> Ranks { get; } = ranks;
  internal VbCollectionLiteral Initializer { get; } = initializer;
}

/// <summary><c>{a, b, {c, d}}</c>.</summary>
internal sealed class VbCollectionLiteral(IReadOnlyList<VbExpression> items) : VbExpression {
  internal IReadOnlyList<VbExpression> Items { get; } = items;
}

/// <summary><c>If(condition, a, b)</c>, or <c>If(a, b)</c> when <see cref="Condition"/> is null.</summary>
internal sealed class VbTernary(VbExpression? condition, VbExpression whenTrue, VbExpression whenFalse) : VbExpression {
  internal VbExpression? Condition { get; } = condition;
  internal VbExpression WhenTrue { get; } = whenTrue;
  internal VbExpression WhenFalse { get; } = whenFalse;
}

/// <summary><c>Function(x) x * 2</c>, <c>Sub(x) Foo(x)</c>, or the multi-line forms with a <see cref="Block"/>.</summary>
internal sealed class VbLambda(bool isFunction, IReadOnlyList<string> modifiers, IReadOnlyList<VbParameter> parameters, VbType? returnType) : VbExpression {
  internal bool IsFunction { get; } = isFunction;
  internal IReadOnlyList<string> Modifiers { get; } = modifiers;
  internal IReadOnlyList<VbParameter> Parameters { get; } = parameters;
  internal VbType? ReturnType { get; } = returnType;
  internal VbExpression? Body { get; init; }
  internal VbStatement? Statement { get; init; }
  internal IReadOnlyList<VbStatement>? Block { get; init; }
}

/// <summary>One piece of <c>$"…"</c>: text, or an expression with alignment and format.</summary>
internal sealed record VbInterpolation(string? Text, VbExpression? Expression, string? Alignment, string? Format);

internal sealed class VbInterpolatedString(IReadOnlyList<VbInterpolation> parts) : VbExpression {
  internal IReadOnlyList<VbInterpolation> Parts { get; } = parts;
}

/// <summary>An XML literal; <see cref="Embedded"/> holds its holes' expressions by <see cref="VbXmlEmbedded.Index"/>.</summary>
internal sealed class VbXmlLiteral(VbXmlNode root, IReadOnlyList<VbExpression> embedded) : VbExpression {
  internal VbXmlNode Root { get; } = root;
  internal IReadOnlyList<VbExpression> Embedded { get; } = embedded;
}

/// <summary>Which XML axis property: <c>.&lt;a&gt;</c>, <c>...&lt;a&gt;</c> or <c>.@a</c>.</summary>
internal enum VbXmlAxis { Child, Descendant, Attribute }

/// <summary>An XML axis property (VB spec 11.24); a null <see cref="Target"/> is the <c>With</c> object.</summary>
internal sealed class VbXmlMemberAccess(VbExpression? target, VbXmlAxis axis, VbXmlName name) : VbExpression {
  internal VbExpression? Target { get; } = target;
  internal VbXmlAxis Axis { get; } = axis;
  internal VbXmlName Name { get; } = name;
}

/// <summary><c>GetXmlNamespace(p)</c>; <see cref="Prefix"/> is empty for the default namespace.</summary>
internal sealed class VbGetXmlNamespace(string prefix) : VbExpression {
  internal string Prefix { get; } = prefix;
}

/// <summary>An expression the converter does not translate (malformed XML literals); <see cref="What"/> names it.</summary>
internal sealed class VbUnsupportedExpression(string what) : VbExpression {
  internal string What { get; } = what;
}

// ---- Query expressions (VB spec 11.21) --------------------------------------------------------------------

/// <summary><c>From x In xs Where … Select …</c>, or a query that starts with <c>Aggregate</c> and gives one value.</summary>
internal sealed class VbQuery(IReadOnlyList<VbQueryClause> clauses) : VbExpression {
  internal IReadOnlyList<VbQueryClause> Clauses { get; } = clauses;
}

internal abstract class VbQueryClause : VbNode;

/// <summary><c>x As T In source</c>. In a <c>Join</c>, <see cref="Joins"/> are the joins nested between it and its <c>On</c>.</summary>
internal sealed record VbCollectionRange(VbToken Name, VbType? Type, VbExpression Source) {
  internal IReadOnlyList<VbJoinClause> Joins { get; init; } = [];
}

/// <summary>An item of <c>Select</c>, <c>Let</c> or <c>Group By</c>: <c>x.Name</c>, or <c>n As T = x.Name</c>.</summary>
internal sealed record VbExpressionRange(VbToken? Name, VbType? Type, VbExpression Value);

/// <summary>An item of <c>Into</c>: <c>n = Sum(x.Price)</c>, <c>Count()</c>, or <c>Group</c> (<see cref="IsGroup"/>).</summary>
internal sealed record VbAggregation(VbToken? Alias, VbToken Function, VbExpression? Argument, bool IsGroup) {
  internal VbToken Name => this.Alias ?? this.Function;
}

internal sealed class VbFromClause(IReadOnlyList<VbCollectionRange> ranges) : VbQueryClause {
  internal IReadOnlyList<VbCollectionRange> Ranges { get; } = ranges;
}

internal sealed class VbWhereClause(VbExpression condition) : VbQueryClause {
  internal VbExpression Condition { get; } = condition;
}

internal sealed class VbLetClause(IReadOnlyList<VbExpressionRange> items) : VbQueryClause {
  internal IReadOnlyList<VbExpressionRange> Items { get; } = items;
}

internal sealed class VbSelectClause(IReadOnlyList<VbExpressionRange> items) : VbQueryClause {
  internal IReadOnlyList<VbExpressionRange> Items { get; } = items;
}

internal sealed class VbDistinctClause : VbQueryClause;

/// <summary><c>Skip n</c>, <c>Take n</c>, or with <see cref="IsWhile"/> <c>Skip While c</c>, <c>Take While c</c>.</summary>
internal sealed class VbPartitionClause(string @operator, bool isWhile, VbExpression value) : VbQueryClause {
  internal string Operator { get; } = @operator;
  internal bool IsWhile { get; } = isWhile;
  internal VbExpression Value { get; } = value;
}

internal sealed class VbOrderByClause(IReadOnlyList<(VbExpression Key, bool Descending)> keys) : VbQueryClause {
  internal IReadOnlyList<(VbExpression Key, bool Descending)> Keys { get; } = keys;
}

/// <summary><c>Join y In ys On x.Id Equals y.Id</c>; <c>Group Join</c> also has <see cref="Into"/>.</summary>
internal sealed class VbJoinClause(VbCollectionRange range, IReadOnlyList<(VbExpression Left, VbExpression Right)> conditions, IReadOnlyList<VbAggregation>? into) : VbQueryClause {
  internal VbCollectionRange Range { get; } = range;
  internal IReadOnlyList<(VbExpression Left, VbExpression Right)> Conditions { get; } = conditions;
  internal IReadOnlyList<VbAggregation>? Into { get; } = into;
}

/// <summary><c>Group items By keys Into …</c>; no items means every range variable.</summary>
internal sealed class VbGroupByClause(IReadOnlyList<VbExpressionRange> items, IReadOnlyList<VbExpressionRange> keys, IReadOnlyList<VbAggregation> into) : VbQueryClause {
  internal IReadOnlyList<VbExpressionRange> Items { get; } = items;
  internal IReadOnlyList<VbExpressionRange> Keys { get; } = keys;
  internal IReadOnlyList<VbAggregation> Into { get; } = into;
}

/// <summary><c>Aggregate y In ys … Into …</c>; <see cref="Clauses"/> starts with its collections as a <c>From</c>.</summary>
internal sealed class VbAggregateClause(IReadOnlyList<VbQueryClause> clauses, IReadOnlyList<VbAggregation> into) : VbQueryClause {
  internal IReadOnlyList<VbQueryClause> Clauses { get; } = clauses;
  internal IReadOnlyList<VbAggregation> Into { get; } = into;
}

// ---- Declarators and parameters ---------------------------------------------------------------------------

/// <summary>An array level of a declared name: <c>(5)</c>, <c>()</c>, <c>(,)</c>, <c>(2, 3)</c>.</summary>
internal sealed record VbArraySuffix(int Rank, IReadOnlyList<VbArgument>? Bounds);

/// <summary>A declared name with its type character, nullable mark and array levels: <c>grid(8)()</c>, <c>x?</c>, <c>s$</c>.</summary>
internal sealed class VbModifiedName(VbToken name, bool nullable, IReadOnlyList<VbArraySuffix> arrays) : VbNode {
  internal VbToken Name { get; } = name;
  internal string Identifier => this.Name.Identifier ?? this.Name.Text;
  internal bool Nullable { get; } = nullable;
  internal IReadOnlyList<VbArraySuffix> Arrays { get; } = arrays;
}

/// <summary><c>a, b As Integer = 5</c>, or <c>x As New T(args)</c> (<see cref="AsNew"/>, with the creation in <see cref="Value"/>).</summary>
internal sealed class VbDeclarator(IReadOnlyList<VbModifiedName> names, VbType? type, VbExpression? value, bool asNew) : VbNode {
  internal IReadOnlyList<VbModifiedName> Names { get; } = names;
  internal VbType? Type { get; } = type;
  internal VbExpression? Value { get; } = value;
  internal bool AsNew { get; } = asNew;
}

internal sealed class VbParameter(IReadOnlyList<VbAttributeList> attributes, IReadOnlyList<string> modifiers, VbModifiedName name, VbType? type, VbExpression? @default) : VbNode {
  internal IReadOnlyList<VbAttributeList> Attributes { get; } = attributes;
  internal IReadOnlyList<string> Modifiers { get; } = modifiers;
  internal VbModifiedName Name { get; } = name;
  internal VbType? Type { get; } = type;
  internal VbExpression? Default { get; } = @default;
  internal bool Has(string modifier) => this.Modifiers.Contains(modifier, StringComparer.OrdinalIgnoreCase);
}

internal sealed class VbAttribute(VbType name, IReadOnlyList<VbArgument> arguments) : VbNode {
  internal VbType Name { get; } = name;
  internal IReadOnlyList<VbArgument> Arguments { get; } = arguments;
}

/// <summary><c>&lt;Target: A, B(1)&gt;</c>.</summary>
internal sealed class VbAttributeList(string? target, IReadOnlyList<VbAttribute> attributes) : VbNode {
  internal string? Target { get; } = target;
  internal IReadOnlyList<VbAttribute> Attributes { get; } = attributes;
}

// ---- Statements -------------------------------------------------------------------------------------------

internal abstract class VbStatement : VbNode;

internal sealed class VbLocalDeclaration(IReadOnlyList<string> modifiers, IReadOnlyList<VbDeclarator> declarators) : VbStatement {
  internal IReadOnlyList<string> Modifiers { get; } = modifiers;
  internal IReadOnlyList<VbDeclarator> Declarators { get; } = declarators;
}

/// <summary><c>target = value</c> or a compound assignment (<c>+=</c>, <c>&amp;=</c>, <c>\=</c>, <c>^=</c>, …).</summary>
internal sealed class VbAssignment(VbExpression target, string @operator, VbExpression value) : VbStatement {
  internal VbExpression Target { get; } = target;
  internal string Operator { get; } = @operator;
  internal VbExpression Value { get; } = value;
}

internal sealed class VbExpressionStatement(VbExpression expression) : VbStatement {
  internal VbExpression Expression { get; } = expression;
}

internal sealed record VbElseIf(VbExpression Condition, IReadOnlyList<VbStatement> Block, int Line);

internal sealed class VbIf(VbExpression condition, IReadOnlyList<VbStatement> then, IReadOnlyList<VbElseIf> elseIfs, IReadOnlyList<VbStatement>? @else, bool singleLine) : VbStatement {
  internal VbExpression Condition { get; } = condition;
  internal IReadOnlyList<VbStatement> Then { get; } = then;
  internal IReadOnlyList<VbElseIf> ElseIfs { get; } = elseIfs;
  internal IReadOnlyList<VbStatement>? Else { get; } = @else;
  internal bool SingleLine { get; } = singleLine;
}

internal enum VbCaseClauseKind { Value, Range, Relational }

/// <summary><c>5</c>, <c>1 To 5</c>, or <c>Is &gt; 5</c> (<see cref="Operator"/>).</summary>
internal sealed record VbCaseClause(VbCaseClauseKind Kind, VbExpression Value, VbExpression? Upper = null, string? Operator = null);

/// <summary>One <c>Case</c>; no clauses means <c>Case Else</c>.</summary>
internal sealed record VbCase(IReadOnlyList<VbCaseClause> Clauses, IReadOnlyList<VbStatement> Block, int Line) {
  internal bool IsElse => this.Clauses.Count == 0;
}

internal sealed class VbSelect(VbExpression expression, IReadOnlyList<VbCase> cases) : VbStatement {
  internal VbExpression Expression { get; } = expression;
  internal IReadOnlyList<VbCase> Cases { get; } = cases;
}

/// <summary>The control variable of a <c>For</c>: an existing variable, or one declared with <c>As</c> (<see cref="Type"/>).</summary>
internal sealed record VbLoopVariable(VbExpression Variable, VbType? Type, VbModifiedName? Declared);

internal sealed class VbFor(VbLoopVariable variable, VbExpression from, VbExpression to, VbExpression? step, IReadOnlyList<VbStatement> block) : VbStatement {
  internal VbLoopVariable Variable { get; } = variable;
  internal VbExpression From { get; } = from;
  internal VbExpression To { get; } = to;
  internal VbExpression? Step { get; } = step;
  internal IReadOnlyList<VbStatement> Block { get; } = block;
}

internal sealed class VbForEach(VbLoopVariable variable, VbExpression collection, IReadOnlyList<VbStatement> block) : VbStatement {
  internal VbLoopVariable Variable { get; } = variable;
  internal VbExpression Collection { get; } = collection;
  internal IReadOnlyList<VbStatement> Block { get; } = block;
}

internal sealed class VbWhile(VbExpression condition, IReadOnlyList<VbStatement> block) : VbStatement {
  internal VbExpression Condition { get; } = condition;
  internal IReadOnlyList<VbStatement> Block { get; } = block;
}

/// <summary><c>Do [While|Until c] … Loop [While|Until c]</c>; <c>Until</c> conditions are marked so the converter negates them.</summary>
internal sealed class VbDo(VbExpression? top, bool topUntil, VbExpression? bottom, bool bottomUntil, IReadOnlyList<VbStatement> block) : VbStatement {
  internal VbExpression? Top { get; } = top;
  internal bool TopUntil { get; } = topUntil;
  internal VbExpression? Bottom { get; } = bottom;
  internal bool BottomUntil { get; } = bottomUntil;
  internal IReadOnlyList<VbStatement> Block { get; } = block;
}

internal sealed record VbCatch(VbToken? Name, VbType? Type, VbExpression? When, IReadOnlyList<VbStatement> Block, int Line);

internal sealed class VbTry(IReadOnlyList<VbStatement> block, IReadOnlyList<VbCatch> catches, IReadOnlyList<VbStatement>? @finally) : VbStatement {
  internal IReadOnlyList<VbStatement> Block { get; } = block;
  internal IReadOnlyList<VbCatch> Catches { get; } = catches;
  internal IReadOnlyList<VbStatement>? Finally { get; } = @finally;
}

internal sealed class VbUsing(VbExpression? resource, IReadOnlyList<VbDeclarator>? declarators, IReadOnlyList<VbStatement> block) : VbStatement {
  internal VbExpression? Resource { get; } = resource;
  internal IReadOnlyList<VbDeclarator>? Declarators { get; } = declarators;
  internal IReadOnlyList<VbStatement> Block { get; } = block;
}

internal sealed class VbSyncLock(VbExpression expression, IReadOnlyList<VbStatement> block) : VbStatement {
  internal VbExpression Expression { get; } = expression;
  internal IReadOnlyList<VbStatement> Block { get; } = block;
}

internal sealed class VbWith(VbExpression expression, IReadOnlyList<VbStatement> block) : VbStatement {
  internal VbExpression Expression { get; } = expression;
  internal IReadOnlyList<VbStatement> Block { get; } = block;
}

/// <summary><c>Exit Sub</c>, <c>Exit For</c>, …; <see cref="What"/> is the canonical keyword.</summary>
internal sealed class VbExit(string what) : VbStatement {
  internal string What { get; } = what;
}

internal sealed class VbContinue(string what) : VbStatement {
  internal string What { get; } = what;
}

internal sealed class VbReturn(VbExpression? value) : VbStatement {
  internal VbExpression? Value { get; } = value;
}

internal sealed class VbThrow(VbExpression? value) : VbStatement {
  internal VbExpression? Value { get; } = value;
}

internal sealed class VbRaiseEvent(VbToken name, IReadOnlyList<VbArgument> arguments) : VbStatement {
  internal VbToken Name { get; } = name;
  internal IReadOnlyList<VbArgument> Arguments { get; } = arguments;
}

/// <summary><c>AddHandler e, h</c> or <c>RemoveHandler e, h</c>.</summary>
internal sealed class VbHandlerStatement(bool add, VbExpression @event, VbExpression handler) : VbStatement {
  internal bool Add { get; } = add;
  internal VbExpression Event { get; } = @event;
  internal VbExpression Handler { get; } = handler;
}

/// <summary><c>ReDim [Preserve] a(bounds), …</c>; each clause is an invocation whose arguments are the new upper bounds.</summary>
internal sealed class VbReDim(bool preserve, IReadOnlyList<VbInvocation> clauses) : VbStatement {
  internal bool Preserve { get; } = preserve;
  internal IReadOnlyList<VbInvocation> Clauses { get; } = clauses;
}

internal sealed class VbErase(IReadOnlyList<VbExpression> targets) : VbStatement {
  internal IReadOnlyList<VbExpression> Targets { get; } = targets;
}

internal sealed class VbGoTo(VbToken label) : VbStatement {
  internal VbToken Label { get; } = label;
}

internal sealed class VbLabel(VbToken label) : VbStatement {
  internal VbToken Label { get; } = label;
}

/// <summary><c>On Error GoTo label</c>, <c>On Error GoTo 0</c>, <c>On Error GoTo -1</c> or <c>On Error Resume Next</c> (<see cref="ResumeNext"/>).</summary>
internal sealed class VbOnError(VbToken? label, bool resumeNext) : VbStatement {
  internal VbToken? Label { get; } = label;
  internal bool ResumeNext { get; } = resumeNext;
}

internal sealed class VbResume(VbToken? label, bool next) : VbStatement {
  internal VbToken? Label { get; } = label;
  internal bool Next { get; } = next;
}

/// <summary><c>Stop</c>, <c>End</c>, <c>Error n</c>, <c>Yield x</c>: <see cref="Keyword"/> says which.</summary>
internal sealed class VbSimpleStatement(string keyword, VbExpression? value) : VbStatement {
  internal string Keyword { get; } = keyword;
  internal VbExpression? Value { get; } = value;
}

/// <summary>A statement the parser could not read or the converter does not translate; <see cref="What"/> names it.</summary>
internal sealed class VbUnsupportedStatement(string what) : VbStatement {
  internal string What { get; } = what;
}

// ---- Declarations -----------------------------------------------------------------------------------------

/// <summary>A member or type declaration with its attributes and modifiers (canonical keywords).</summary>
internal abstract class VbDeclaration : VbStatement {
  internal IReadOnlyList<VbAttributeList> Attributes { get; set; } = [];
  internal IReadOnlyList<string> Modifiers { get; set; } = [];
  internal bool Has(string modifier) => this.Modifiers.Contains(modifier, StringComparer.OrdinalIgnoreCase);
}

internal sealed class VbOption(string name, string? value) : VbDeclaration {
  internal string Name { get; } = name;
  internal string? Value { get; } = value;
}

/// <summary>One <c>Imports</c> clause: a namespace or type, an alias (<c>Imports A = B</c>), or an XML namespace (<see cref="Xml"/>).</summary>
internal sealed record VbImportsClause(string? Alias, VbType? Target, string? Xml);

internal sealed class VbImports(IReadOnlyList<VbImportsClause> clauses) : VbDeclaration {
  internal IReadOnlyList<VbImportsClause> Clauses { get; } = clauses;
}

/// <summary>An <c>&lt;Assembly: …&gt;</c> or <c>&lt;Module: …&gt;</c> attribute statement.</summary>
internal sealed class VbAttributesStatement : VbDeclaration;

internal sealed class VbNamespace(VbNamedType name, IReadOnlyList<VbDeclaration> members) : VbDeclaration {
  internal VbNamedType Name { get; } = name;
  internal IReadOnlyList<VbDeclaration> Members { get; } = members;
}

internal sealed record VbTypeParameter(VbToken Name, string? Variance, IReadOnlyList<VbType?> Constraints, IReadOnlyList<string> SpecialConstraints) {
  internal string Identifier => this.Name.Identifier ?? this.Name.Text;
}

/// <summary><c>Class</c>, <c>Structure</c>, <c>Module</c> or <c>Interface</c> (<see cref="Kind"/>).</summary>
internal sealed class VbTypeBlock(string kind, VbToken name, IReadOnlyList<VbTypeParameter> typeParameters) : VbDeclaration {
  internal string Kind { get; } = kind;
  internal VbToken Name { get; } = name;
  internal string Identifier => this.Name.Identifier ?? this.Name.Text;
  internal IReadOnlyList<VbTypeParameter> TypeParameters { get; } = typeParameters;
  internal List<VbType> Inherits { get; } = [];
  internal List<VbType> Implements { get; } = [];
  internal List<VbDeclaration> Members { get; } = [];
}

internal sealed record VbEnumMember(IReadOnlyList<VbAttributeList> Attributes, VbToken Name, VbExpression? Value, int Line);

internal sealed class VbEnumBlock(VbToken name, VbType? underlying, IReadOnlyList<VbEnumMember> members) : VbDeclaration {
  internal VbToken Name { get; } = name;
  internal VbType? Underlying { get; } = underlying;
  internal IReadOnlyList<VbEnumMember> Members { get; } = members;
}

internal sealed class VbDelegate(bool isFunction, VbToken name, IReadOnlyList<VbTypeParameter> typeParameters, IReadOnlyList<VbParameter> parameters, VbType? returnType) : VbDeclaration {
  internal bool IsFunction { get; } = isFunction;
  internal VbToken Name { get; } = name;
  internal IReadOnlyList<VbTypeParameter> TypeParameters { get; } = typeParameters;
  internal IReadOnlyList<VbParameter> Parameters { get; } = parameters;
  internal VbType? ReturnType { get; } = returnType;
}

/// <summary>A field, <c>Const</c> or <c>WithEvents</c> declaration of a type.</summary>
internal sealed class VbField(IReadOnlyList<VbDeclarator> declarators) : VbDeclaration {
  internal IReadOnlyList<VbDeclarator> Declarators { get; } = declarators;
}

/// <summary>One entry of a <c>Handles</c> clause: <c>Me.Load</c>, <c>MyBase.Load</c>, <c>button1.Click</c>, <c>field.Property.Event</c>.</summary>
internal sealed record VbHandlesItem(IReadOnlyList<VbToken> Path) {
  internal string Container => this.Path[0].Keyword ?? this.Path[0].Identifier ?? this.Path[0].Text;
  internal string Event => this.Path[^1].Identifier ?? this.Path[^1].Text;
}

internal enum VbMethodKind { Sub, Function, Constructor, Operator, Declare }

/// <summary>A <c>Sub</c>, <c>Function</c>, <c>Sub New</c>, <c>Operator</c> or <c>Declare</c>; <see cref="Body"/> is null where none is allowed.</summary>
internal sealed class VbMethod(VbMethodKind kind, VbToken name, IReadOnlyList<VbTypeParameter> typeParameters, IReadOnlyList<VbParameter> parameters, VbType? returnType) : VbDeclaration {
  internal VbMethodKind Kind { get; } = kind;
  internal VbToken Name { get; } = name;
  internal string Identifier => this.Name.Identifier ?? this.Name.Keyword ?? this.Name.Text;
  internal IReadOnlyList<VbTypeParameter> TypeParameters { get; } = typeParameters;
  internal IReadOnlyList<VbParameter> Parameters { get; } = parameters;
  internal VbType? ReturnType { get; } = returnType;
  internal IReadOnlyList<VbAttributeList> ReturnAttributes { get; init; } = [];
  internal IReadOnlyList<VbHandlesItem> Handles { get; init; } = [];
  internal IReadOnlyList<VbNamedType> Implements { get; init; } = [];
  internal IReadOnlyList<VbStatement>? Body { get; init; }
  /// <summary>The <c>Lib</c> of a <c>Declare</c>.</summary>
  internal string? Library { get; init; }
  /// <summary>The <c>Alias</c> of a <c>Declare</c>.</summary>
  internal string? Alias { get; init; }
  /// <summary>The <c>Ansi</c>, <c>Unicode</c> or <c>Auto</c> of a <c>Declare</c>.</summary>
  internal string? CharSet { get; init; }
}

/// <summary>A <c>Get</c>, <c>Set</c>, <c>AddHandler</c>, <c>RemoveHandler</c> or <c>RaiseEvent</c> accessor.</summary>
internal sealed class VbAccessor(string kind, IReadOnlyList<VbParameter> parameters, IReadOnlyList<VbStatement> body) : VbDeclaration {
  internal string Kind { get; } = kind;
  internal IReadOnlyList<VbParameter> Parameters { get; } = parameters;
  internal IReadOnlyList<VbStatement> Body { get; } = body;
}

internal sealed class VbProperty(VbToken name, IReadOnlyList<VbParameter> parameters, VbType? type) : VbDeclaration {
  internal VbToken Name { get; } = name;
  internal string Identifier => this.Name.Identifier ?? this.Name.Text;
  internal IReadOnlyList<VbParameter> Parameters { get; } = parameters;
  internal VbType? Type { get; } = type;
  /// <summary>The initializer of an auto-implemented property; <see cref="AsNew"/> when written <c>As New T()</c>.</summary>
  internal VbExpression? Initializer { get; init; }
  internal bool AsNew { get; init; }
  internal IReadOnlyList<VbNamedType> Implements { get; init; } = [];
  /// <summary>The accessors; null for an auto-implemented or abstract property.</summary>
  internal IReadOnlyList<VbAccessor>? Accessors { get; init; }
}

internal sealed class VbEvent(VbToken name, IReadOnlyList<VbParameter>? parameters, VbType? type) : VbDeclaration {
  internal VbToken Name { get; } = name;
  internal string Identifier => this.Name.Identifier ?? this.Name.Text;
  internal IReadOnlyList<VbParameter>? Parameters { get; } = parameters;
  internal VbType? Type { get; } = type;
  internal IReadOnlyList<VbNamedType> Implements { get; init; } = [];
  /// <summary>The accessors of a <c>Custom Event</c>.</summary>
  internal IReadOnlyList<VbAccessor>? Accessors { get; init; }
}

/// <summary>A declaration the parser could not read; <see cref="What"/> names it.</summary>
internal sealed class VbUnsupportedDeclaration(string what) : VbDeclaration {
  internal string What { get; } = what;
}

/// <summary>A file: its options, imports, assembly attributes and declarations, in source order.</summary>
internal sealed class VbCompilationUnit(IReadOnlyList<VbDeclaration> members) : VbNode {
  internal IReadOnlyList<VbDeclaration> Members { get; } = members;
}

/// <summary>A syntax error with its 1-based line.</summary>
internal sealed record VbDiagnostic(int Line, string Message);

/// <summary>A parsed file: the source, every token, the tree and the syntax errors.</summary>
internal sealed class VbSyntaxTree(string text, IReadOnlyList<VbToken> tokens, VbCompilationUnit root, IReadOnlyList<VbDiagnostic> diagnostics) {
  internal string Text { get; } = text;
  internal IReadOnlyList<VbToken> Tokens { get; } = tokens;
  internal VbCompilationUnit Root { get; } = root;
  internal IReadOnlyList<VbDiagnostic> Diagnostics { get; } = diagnostics;

  /// <summary>The 1-based line a node starts on.</summary>
  internal int LineOf(VbNode node) => this.Tokens[Math.Clamp(node.First, 0, this.Tokens.Count - 1)].Line;

  /// <summary>The source text of a node, without its leading trivia.</summary>
  internal string TextOf(VbNode node) {
    var first = this.Tokens[Math.Clamp(node.First, 0, this.Tokens.Count - 1)];
    var last = this.Tokens[Math.Clamp(node.Last, node.First, this.Tokens.Count - 1)];
    return this.Text[first.Start..Math.Max(first.Start, last.Start + last.Length)];
  }

  internal static VbSyntaxTree Parse(string text, VbLexerOptions? options = null) => VbParser.Parse(text, options);
}
