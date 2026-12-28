using Hawkynt.NativeForms.Design.VisualBasic;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>The syntactic grammar of the Visual Basic Language Specification (chapters 6 to 11), area by area.</summary>
[TestFixture]
internal sealed class VbParserTests {
  private static VbSyntaxTree Parse(string text) {
    var tree = VbSyntaxTree.Parse(text);
    Assert.That(tree.Diagnostics.Select(d => d.Line + ": " + d.Message), Is.Empty);
    Assert.That(VbLexer.FullText(text, tree.Tokens), Is.EqualTo(text));
    return tree;
  }

  private static IReadOnlyList<VbStatement> Body(string statements) {
    var tree = Parse("Module M\nSub S()\n" + statements + "\nEnd Sub\nEnd Module");
    var module = (VbTypeBlock)tree.Root.Members[0];
    return ((VbMethod)module.Members[0]).Body!;
  }

  private static VbExpression Expression(string expression) => ((VbLocalDeclaration)Body("Dim r = " + expression)[0]).Declarators[0].Value!;

  // ---- Declarations -----------------------------------------------------------------------------------

  [Test]
  public void File_level_options_imports_and_attributes() {
    var tree = Parse("Option Strict On\nOption Compare Text\nImports System.Text\nImports IO = System.IO\n<Assembly: CLSCompliant(True)>\n");
    var members = tree.Root.Members;
    Assert.That(members.OfType<VbOption>().Select(o => o.Name + "=" + o.Value), Is.EqualTo(new[] { "Strict=On", "Compare=Text" }));
    var imports = members.OfType<VbImports>().SelectMany(i => i.Clauses).ToList();
    Assert.That(imports.Select(c => c.Alias), Is.EqualTo(new[] { null, "IO" }));
    Assert.That(members.OfType<VbAttributesStatement>().Single().Attributes.Single().Target, Is.EqualTo("Assembly"));
  }

  [Test]
  public void Namespaces_and_every_kind_of_type() {
    var tree = Parse("""
      Namespace A.B
          Public Class C(Of T As {Class, New})
              Inherits Base
              Implements IDisposable
          End Class
          Friend Module M
          End Module
          Structure S
          End Structure
          Interface I
          End Interface
          Enum E As Byte
              One = 1
              Two
          End Enum
          Delegate Function D(x As Integer) As Boolean
      End Namespace
      """);
    var ns = (VbNamespace)tree.Root.Members[0];
    Assert.That(ns.Name.Dotted, Is.EqualTo("A.B"));
    var types = ns.Members.OfType<VbTypeBlock>().ToList();
    Assert.That(types.Select(t => t.Kind), Is.EqualTo(new[] { "Class", "Module", "Structure", "Interface" }));
    Assert.That(types[0].TypeParameters.Single().SpecialConstraints, Is.EquivalentTo(new[] { "Class", "New" }));
    Assert.That((types[0].Inherits.Count, types[0].Implements.Count), Is.EqualTo((1, 1)));
    var @enum = ns.Members.OfType<VbEnumBlock>().Single();
    Assert.That(@enum.Members.Select(m => m.Name.Identifier), Is.EqualTo(new[] { "One", "Two" }));
    Assert.That(ns.Members.OfType<VbDelegate>().Single().IsFunction);
  }

  [Test]
  public void Methods_with_handles_implements_and_parameters() {
    var tree = Parse("""
      Class F
          Private Sub Click(sender As Object, e As EventArgs) Handles btnA.Click, btnB.Click, MyBase.Load
          End Sub
          Public Function Area(Optional ByVal scale As Double = 1.0, ByRef count As Integer = 0, ParamArray rest() As Object) As Double Implements IShape.Area
              Return 0
          End Function
          Declare Auto Function GetTickCount Lib "kernel32" Alias "GetTickCount" () As Integer
      End Class
      """);
    var methods = ((VbTypeBlock)tree.Root.Members[0]).Members.OfType<VbMethod>().ToList();
    Assert.That(methods[0].Handles.Select(h => h.Container + "." + h.Event), Is.EqualTo(new[] { "btnA.Click", "btnB.Click", "MyBase.Load" }));
    Assert.That(methods[1].Parameters.Select(p => string.Join(" ", p.Modifiers)), Is.EqualTo(new[] { "Optional ByVal", "ByRef", "ParamArray" }));
    Assert.That(methods[1].Implements.Single().Dotted, Is.EqualTo("IShape.Area"));
    Assert.That((methods[2].Kind, methods[2].Library, methods[2].Alias), Is.EqualTo((VbMethodKind.Declare, "kernel32", "GetTickCount")));
  }

  [Test]
  public void Properties_events_and_custom_accessors() {
    var tree = Parse("""
      Class C
          Public Property Auto As Integer = 5
          Default Public ReadOnly Property Item(i As Integer) As String
              Get
                  Return ""
              End Get
          End Property
          Public Event Changed(sender As Object, value As Integer)
          Public Custom Event Ready As EventHandler
              AddHandler(value As EventHandler)
              End AddHandler
              RemoveHandler(value As EventHandler)
              End RemoveHandler
              RaiseEvent(sender As Object, e As EventArgs)
              End RaiseEvent
          End Event
      End Class
      """);
    var members = ((VbTypeBlock)tree.Root.Members[0]).Members;
    var properties = members.OfType<VbProperty>().ToList();
    Assert.That(properties[0].Initializer, Is.Not.Null);
    Assert.That(properties[1].Has("Default") && properties[1].Parameters.Count == 1);
    var events = members.OfType<VbEvent>().ToList();
    Assert.That(events[0].Parameters, Has.Count.EqualTo(2));
    Assert.That(events[1].Accessors!.Select(a => a.Kind), Is.EqualTo(new[] { "AddHandler", "RemoveHandler", "RaiseEvent" }));
  }

  [Test]
  public void Fields_with_with_events_arrays_and_as_new() {
    var tree = Parse("Class C\nPrivate WithEvents tmr As New Timer()\nDim grid(8, 8) As Integer, names() As String\nConst Max As Integer = 3\nEnd Class");
    var fields = ((VbTypeBlock)tree.Root.Members[0]).Members.OfType<VbField>().ToList();
    Assert.That(fields[0].Has("WithEvents") && fields[0].Declarators[0].AsNew);
    Assert.That(fields[1].Declarators.SelectMany(d => d.Names).Select(n => n.Arrays.Single().Rank), Is.EqualTo(new[] { 2, 1 }));
    Assert.That(fields[2].Has("Const"));
  }

  // ---- Statements -------------------------------------------------------------------------------------

  [Test]
  public void Single_and_multi_line_if() {
    var body = Body("If a Then b() Else c()\nIf x > 1 Then\nfoo()\nElseIf x < 0 Then\nbar()\nElse\nbaz()\nEnd If");
    var single = (VbIf)body[0];
    Assert.That((single.SingleLine, single.Then.Count, single.Else!.Count), Is.EqualTo((true, 1, 1)));
    var block = (VbIf)body[1];
    Assert.That((block.SingleLine, block.ElseIfs.Count, block.Else!.Count), Is.EqualTo((false, 1, 1)));
  }

  [Test]
  public void Select_case_with_values_ranges_and_is() {
    var select = (VbSelect)Body("Select Case n\nCase 1, 2\nCase 3 To 5\nCase Is >= 10\nCase Else\nEnd Select")[0];
    Assert.That(select.Cases.Select(c => string.Join(",", c.Clauses.Select(k => k.Kind))), Is.EqualTo(new[] { "Value,Value", "Range", "Relational", "" }));
    Assert.That(select.Cases[2].Clauses[0].Operator, Is.EqualTo(">="));
    Assert.That(select.Cases[3].IsElse);
  }

  [Test]
  public void Loops() {
    var body = Body("For i As Integer = 1 To 10 Step 2\nNext\nFor Each x In xs\nNext x\nFor a = 1 To 2\nFor b = 1 To 2\nNext b, a\nDo While c\nLoop\nDo\nLoop Until d\nWhile e\nEnd While");
    Assert.That(body.Select(s => s.GetType().Name), Is.EqualTo(new[] { "VbFor", "VbForEach", "VbFor", "VbDo", "VbDo", "VbWhile" }));
    var @for = (VbFor)body[0];
    Assert.That((@for.Variable.Declared?.Identifier, @for.Step is not null), Is.EqualTo(("i", true)));
    Assert.That(((VbFor)body[2]).Block.Single(), Is.InstanceOf<VbFor>());
    Assert.That((((VbDo)body[3]).Top is not null, ((VbDo)body[4]).BottomUntil), Is.EqualTo((true, true)));
  }

  [Test]
  public void Try_catch_when_finally_using_synclock_with() {
    var body = Body("Try\nCatch ex As IOException When ex.HResult = 1\nCatch\nFinally\nEnd Try\nUsing r As New StreamReader(p), w = Open()\nEnd Using\nSyncLock gate\nEnd SyncLock\nWith box\n.Text = \"x\"\nEnd With");
    var @try = (VbTry)body[0];
    Assert.That((@try.Catches.Count, @try.Catches[0].When is not null, @try.Finally is not null), Is.EqualTo((2, true, true)));
    Assert.That(((VbUsing)body[1]).Declarators, Has.Count.EqualTo(2));
    Assert.That(body[2], Is.InstanceOf<VbSyncLock>());
    var assignment = (VbAssignment)((VbWith)body[3]).Block.Single();
    Assert.That(((VbMemberAccess)assignment.Target).Target, Is.Null);
  }

  [Test]
  public void Jumps_events_and_arrays() {
    var body = Body("Exit For\nContinue Do\nReturn\nThrow New Exception()\nRaiseEvent Changed(Me, 1)\nAddHandler b.Click, AddressOf OnClick\nRemoveHandler b.Click, AddressOf OnClick\nReDim Preserve a(10), b(2, 3)\nErase a\nGoTo done\ndone:\nStop\nEnd");
    Assert.That(body.Select(s => s.GetType().Name), Is.EqualTo(new[] {
      "VbExit", "VbContinue", "VbReturn", "VbThrow", "VbRaiseEvent", "VbHandlerStatement", "VbHandlerStatement", "VbReDim", "VbErase", "VbGoTo", "VbLabel",
      "VbSimpleStatement", "VbSimpleStatement" }));
    var reDim = (VbReDim)body[7];
    Assert.That((reDim.Preserve, reDim.Clauses.Count), Is.EqualTo((true, 2)));
  }

  [Test]
  public void Unstructured_error_handling() {
    var body = Body("On Error GoTo Handler\nx = 1\nExit Sub\nHandler:\nResume Next");
    Assert.That(((VbOnError)body[0]).Label?.Text, Is.EqualTo("Handler"));
    Assert.That(((VbResume)body[^1]).Next);
    Assert.That(((VbOnError)Body("On Error Resume Next")[0]).ResumeNext);
  }

  [Test]
  public void Assignments_and_calls() {
    var body = Body("x += 1\ns &= \"a\"\nn \\= 2\np ^= 2\nCall Foo(1)\nBar\nMe.Close()\nCInt(1).ToString()");
    Assert.That(body.Take(4).Cast<VbAssignment>().Select(a => a.Operator), Is.EqualTo(new[] { "+=", "&=", "\\=", "^=" }));
    Assert.That(body.Skip(4).All(s => s is VbExpressionStatement));
  }

  [Test]
  public void Colon_separates_statements_and_static_locals_parse() {
    var body = Body("Dim a = 1 : Dim b = 2\nStatic calls As Integer");
    Assert.That(body, Has.Count.EqualTo(3));
    Assert.That(((VbLocalDeclaration)body[2]).Modifiers, Does.Contain("Static"));
  }

  // ---- Expressions ------------------------------------------------------------------------------------

  [Test]
  public void Precedence_follows_the_specification() {
    // Comparison binds tighter than Not, which binds tighter than And; & is looser than +.
    var not = (VbBinary)Expression("Not a = b And c");
    Assert.That((not.Operator, ((VbUnary)not.Left).Operator, ((VbBinary)((VbUnary)not.Left).Operand).Operator), Is.EqualTo(("And", "Not", "=")));
    var concat = (VbBinary)Expression("1 + 2 & \"x\"");
    Assert.That((concat.Operator, ((VbBinary)concat.Left).Operator), Is.EqualTo(("&", "+")));
    var power = (VbUnary)Expression("-2 ^ 2");
    Assert.That(((VbBinary)power.Operand).Operator, Is.EqualTo("^"));
    var division = (VbBinary)Expression("a \\ b * c");
    Assert.That((division.Operator, ((VbBinary)division.Right).Operator), Is.EqualTo(("\\", "*")));
  }

  [Test]
  public void Conversions_casts_and_type_tests() {
    Assert.That(((VbCast)Expression("CInt(x)")).Keyword, Is.EqualTo("CInt"));
    Assert.That(((VbCast)Expression("DirectCast(o, String)")).Type, Is.InstanceOf<VbPredefinedType>());
    Assert.That(((VbTypeOf)Expression("TypeOf o IsNot Form")).Negated);
    Assert.That(Expression("GetType(List(Of ))"), Is.InstanceOf<VbGetType>());
    Assert.That(((VbTernary)Expression("If(a, b)")).Condition, Is.Null);
  }

  [Test]
  public void Object_and_array_creation() {
    Assert.That(((VbNew)Expression("New Point(1, 2) With {.X = 3}")).Members, Has.Count.EqualTo(1));
    Assert.That(((VbNew)Expression("New List(Of Integer) From {1, 2}")).Collection!.Items, Has.Count.EqualTo(2));
    var array = (VbArrayCreation)Expression("New Integer(,) {{1, 2}, {3, 4}}");
    Assert.That(array.Ranks.Single(), Is.EqualTo(2));
    Assert.That(((VbArrayCreation)Expression("New Byte(9) {}")).Bounds, Has.Count.EqualTo(1));
    Assert.That(Expression("New With {Key .Id = 1, .Name = \"a\"}"), Is.InstanceOf<VbAnonymousNew>());
  }

  [Test]
  public void Lambdas_single_and_multi_line() {
    Assert.That(((VbLambda)Expression("Function(x) x * 2")).Body, Is.Not.Null);
    var sub = (VbLambda)Expression("Sub(x)\nConsole.WriteLine(x)\nEnd Sub");
    Assert.That(sub.Block, Has.Count.EqualTo(1));
  }

  [Test]
  public void Named_omitted_and_bound_arguments() {
    var call = (VbInvocation)((VbExpressionStatement)Body("Foo(1, , c:=3)")[0]).Expression;
    Assert.That(call.Arguments.Select(a => a.Name?.Text), Is.EqualTo(new[] { null, null, "c" }));
    Assert.That(call.Arguments[1].Value, Is.Null);
  }

  [Test]
  public void Member_access_forms() {
    Assert.That(((VbMemberAccess)Expression("dict!key")).Operator, Is.EqualTo("!"));
    Assert.That(((VbMemberAccess)Expression("a?.b")).Operator, Is.EqualTo("?."));
    Assert.That(((VbMemberAccess)Expression("Global.System.Math.PI")), Is.Not.Null);
  }

  [Test]
  public void Implicit_line_continuation_after_operators_commas_and_parentheses() {
    var body = Body("Dim total = a +\n    b\nFoo(1,\n    2\n)\nDim q = From x In xs\nDim s = $\"{a}\"");
    Assert.That(body, Has.Count.EqualTo(4));
  }

  [Test]
  public void Xml_axis_properties_parse_as_member_accesses_of_their_kind() {
    var attribute = (VbXmlMemberAccess)Expression("doc...<p:item>.<first-name>.@<k-1>");
    var child = (VbXmlMemberAccess)attribute.Target!;
    var descendant = (VbXmlMemberAccess)child.Target!;
    Assert.Multiple(() => {
      Assert.That((attribute.Axis, attribute.Name), Is.EqualTo((VbXmlAxis.Attribute, new VbXmlName(null, "k-1"))));
      Assert.That((child.Axis, child.Name), Is.EqualTo((VbXmlAxis.Child, new VbXmlName(null, "first-name"))));
      Assert.That((descendant.Axis, descendant.Name), Is.EqualTo((VbXmlAxis.Descendant, new VbXmlName("p", "item"))));
      Assert.That(descendant.Target, Is.TypeOf<VbName>());
      Assert.That(((VbXmlMemberAccess)Expression("e.@id")).Name, Is.EqualTo(new VbXmlName(null, "id")));
      Assert.That(((VbGetXmlNamespace)Expression("GetXmlNamespace(p)")).Prefix, Is.EqualTo("p"));
      Assert.That(((VbGetXmlNamespace)Expression("GetXmlNamespace()")).Prefix, Is.EqualTo(""));
    });
  }

  [Test]
  public void Xml_axis_in_a_With_block_has_no_target() {
    var with = (VbWith)Body("With e\nDim r = .<a>.@b\nEnd With")[0];
    var value = (VbXmlMemberAccess)((VbLocalDeclaration)with.Block[0]).Declarators[0].Value!;
    Assert.That(((VbXmlMemberAccess)value.Target!).Target, Is.Null);
  }

  [Test]
  public void Xml_literal_parses_its_embedded_expressions() {
    var xml = (VbXmlLiteral)Expression("<a b=<%= x %>><%= y + 1 %></a>");
    Assert.That(xml.Embedded.Select(e => e.GetType()), Is.EqualTo(new[] { typeof(VbName), typeof(VbBinary) }));
  }

  [Test]
  public void Query_expression_parses_into_its_clauses() {
    var query = (VbQuery)Expression("""
      From x As Integer In xs, y In ys
      Let z = x, w As Long = y
      Join a In b Join c In d On a.K Equals c.K On x.Id Equals a.Id And a.J Equals y
      Group Join e In f On e.K Equals x Into Group, Total = Sum(e.P)
      Where x > 1
      Skip While x < 2 Take 3
      Order By x Descending, y Ascending
      Group x, n = y By k = x Into Count(), items = Group
      Aggregate t In x.Tags Where t = 1 Into Max(t)
      Select k, Count
      Distinct
      """);
    var clauses = query.Clauses;
    var join = (VbJoinClause)clauses[2];
    var groupJoin = (VbJoinClause)clauses[3];
    var group = (VbGroupByClause)clauses[8];
    Assert.Multiple(() => {
      Assert.That(clauses.Select(c => c.GetType()), Is.EqualTo(new[] {
        typeof(VbFromClause), typeof(VbLetClause), typeof(VbJoinClause), typeof(VbJoinClause), typeof(VbWhereClause), typeof(VbPartitionClause), typeof(VbPartitionClause),
        typeof(VbOrderByClause), typeof(VbGroupByClause), typeof(VbAggregateClause), typeof(VbSelectClause), typeof(VbDistinctClause) }));
      Assert.That(((VbFromClause)clauses[0]).Ranges.Select(r => (r.Name.Text, r.Type is not null)), Is.EqualTo(new[] { ("x", true), ("y", false) }));
      Assert.That((join.Range.Joins.Count, join.Conditions.Count, join.Into), Is.EqualTo((1, 2, (IReadOnlyList<VbAggregation>?)null)));
      Assert.That(groupJoin.Into!.Select(a => (a.Name.Text, a.IsGroup, a.Argument is not null)), Is.EqualTo(new[] { ("Group", true, false), ("Total", false, true) }));
      Assert.That(((VbPartitionClause)clauses[5]).IsWhile, Is.True);
      Assert.That(((VbOrderByClause)clauses[7]).Keys.Select(k => k.Descending), Is.EqualTo(new[] { true, false }));
      Assert.That((group.Items.Count, group.Keys.Count, group.Into.Count), Is.EqualTo((2, 1, 2)));
    });
  }

  [Test]
  public void Query_ends_before_a_Select_Case_statement_on_the_next_line() {
    var statements = Body("Dim q = From x In xs\nSelect Case a\nCase 1\nEnd Select");
    Assert.That(statements.Select(s => s.GetType()), Is.EqualTo(new[] { typeof(VbLocalDeclaration), typeof(VbSelect) }));
  }

  [Test]
  public void Query_ends_at_a_blank_line() {
    var statements = Body("Dim q = From x In xs\n\ntake = 5\ngroup.Add(1)");
    Assert.That(statements.Select(s => s.GetType()), Is.EqualTo(new[] { typeof(VbLocalDeclaration), typeof(VbAssignment), typeof(VbExpressionStatement) }));
  }

  [TestCase("From")]
  [TestCase("From.Length")]
  [TestCase("Aggregate(1)")]
  public void From_and_Aggregate_are_names_without_a_range_variable(string text) => Assert.That(Expression(text), Is.Not.TypeOf<VbQuery>());

  // ---- Line continuation ------------------------------------------------------------------------------

  [Test]
  public void A_type_name_continues_on_the_next_line_after_a_dot() {
    var statements = Body("Dim a As New System.Text.\n  StringBuilder\nDim b As System.\n  Collections.\n  ArrayList\nx = 1");
    Assert.That(statements.Select(s => s.GetType()), Is.EqualTo(new[] { typeof(VbLocalDeclaration), typeof(VbLocalDeclaration), typeof(VbAssignment) }));
  }

  [Test]
  public void A_null_conditional_access_continues_between_its_two_signs() {
    var access = (VbMemberAccess)Expression("a.First(1)? _\n  .Name");
    Assert.That((access.Operator, access.Name.Text), Is.EqualTo(("?.", "Name")));
  }

  // ---- Recovery ---------------------------------------------------------------------------------------

  [Test]
  public void Syntax_error_is_reported_with_its_line_and_parsing_goes_on() {
    var tree = VbSyntaxTree.Parse("Module M\nSub A()\nDim = 5\nEnd Sub\nSub B()\nEnd Sub\nEnd Module");
    Assert.That(tree.Diagnostics.Select(d => d.Line), Is.EqualTo(new[] { 3 }));
    var module = (VbTypeBlock)tree.Root.Members[0];
    Assert.That(module.Members.OfType<VbMethod>().Select(m => m.Identifier), Is.EqualTo(new[] { "A", "B" }));
  }
}
