using Hawkynt.NativeForms.Design.VisualBasic;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// Visual Basic query expressions, converted, compiled and run. Every expected text is what the same Visual Basic
/// printed when compiled by <c>vbc</c> and run on the Visual Basic runtime (invariant culture).
/// </summary>
[TestFixture]
internal sealed class VbQueryTests {
  /// <summary>The types and data every case reads; <c>Show</c> prints a sequence on one line.</summary>
  private const string Source = """
    Public Class Item
      Public Property Id As Integer
      Public Property Name As String
      Public Property Price As Double
      Public Property Cat As String
      Public Property Tags As New List(Of String)
      Public Function Label() As String
        Return Name & Id
      End Function
    End Class
    Public Class Kind
      Public Property Code As String
      Public Property Title As String
      Public Property Rank As Long
    End Class
    Public Module M
      Function Items() As List(Of Item)
        Return New List(Of Item) From {
          New Item With {.Id = 1, .Name = "Pear", .Price = 2.5, .Cat = "F", .Tags = New List(Of String) From {"x", "y"}},
          New Item With {.Id = 2, .Name = "apple", .Price = 1.5, .Cat = "F", .Tags = New List(Of String) From {"y"}},
          New Item With {.Id = 3, .Name = "Saw", .Price = 20, .Cat = "T"},
          New Item With {.Id = 4, .Name = "Nut", .Price = 0.5, .Cat = Nothing, .Tags = New List(Of String) From {"z"}}}
      End Function
      Function Kinds() As Kind()
        Return {New Kind With {.Code = "F", .Title = "Fruit", .Rank = 1}, New Kind With {.Code = "T", .Title = "Tool", .Rank = 3}, New Kind With {.Code = "Q", .Title = "None", .Rank = 9}}
      End Function
      Function Doc() As XDocument
        Return <?xml version="1.0"?><root><item id="1" k="a"><name>one</name><price>10</price></item><item id="2" k="b"><name>two</name><name>zwei</name><price>5</price></item><item id="3" k="a"><price>7</price></item></root>
      End Function
      Function Show(values As IEnumerable) As String
        Dim s = ""
        For Each v In values
          If v Is Nothing Then
            s &= "<null>;"
          ElseIf TypeOf v Is Item Then
            s &= DirectCast(v, Item).Name & ";"
          ElseIf TypeOf v Is XElement Then
            s &= DirectCast(v, XElement).ToString(SaveOptions.DisableFormatting) & ";"
          Else
            s &= Convert.ToString(v, CultureInfo.InvariantCulture) & ";"
          End If
        Next
        Return s & vbLf
      End Function
    """;

  private static (string CSharp, MigrationReport Report) Convert(string body, string header = "")
    => VbTestConverter.Convert(header + "Imports System.Xml.Linq\nImports System.Globalization\n" + Source + "\nPublic Function Run() As String\nDim s = \"\"\n" + body + "\nReturn s\nEnd Function\nEnd Module\n",
      new() { Infer = true });

  /// <summary>Asserts that nothing is left for the user and that the C# gives what the Visual Basic gave.</summary>
  private static string Agrees(string body, string expected, string header = "") {
    var (cs, report) = Convert(body, header);
    Assert.Multiple(() => {
      Assert.That(report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention).Select(i => i.Item + ": " + i.Detail), Is.Empty);
      Assert.That(((string)VbTestConverter.Run(cs, "M", "Run")!).ReplaceLineEndings("\n").TrimEnd(), Is.EqualTo(expected.ReplaceLineEndings("\n")), cs);
    });
    return cs;
  }

  [Test]
  public void Queries_with_xml_axis_properties_read_the_elements_Visual_Basic_reads() => Agrees("""
    Dim doc = M.Doc()
    s &= Show(From x In doc...<item> Where x.@id = "1" Select x.<name>.Value)
    s &= Show(From x In doc...<item> Select x.@id, x.<name>.Value, x.<price>(0).Value)
    s &= Show(From x In doc.<root>.<item> Order By x.@k Descending, Integer.Parse(x.<price>.Value) Select x.@id)
    s &= Show(From x In doc...<item> Group x By x.@k Into Group, Count() Select k, Count, First = Group.@id)
    s &= Show(From x In doc...<item>, n In x.<name> Select n.Value & x.@id)
    s &= Show(From x In doc...<item> Let n = x.<name> Where n.Count() > 1 Select n.Value)
    Dim q = From x In doc...<item> Where x.@k = "a"
    s &= q(1).@id & q.@id & q.Value & (q(5) Is Nothing) & vbLf
    s &= Aggregate x In doc...<item> Into Sum(CInt(x.<price>.Value))
    s &= vbLf & Show(From x In doc...<item> Select New XElement("n", New XAttribute("i", x.@id)))
    s &= Show(From x In doc...<item> Select <n i=<%= x.@id %> o=<%= x.@nope %>><%= x.<name>.Value %></n>)
    s &= Show(From x In doc...<item> Let e As XElement = <MD cat=<%= x.@k %> no=<%= x.@none %> n=<%= 5 %>/> Select e)
    s &= Show(From x In doc...<item> Select New With {x.@id, .P = x.<price>.Value})
    """, """
    one;
    { id = 1, name = one, Value = 10 };{ id = 2, name = two, Value = 5 };{ id = 3, name = , Value = 7 };
    2;3;1;
    { k = a, Count = 2, First = 1 };{ k = b, Count = 1, First = 2 };
    one1;two2;zwei2;
    two;
    31one10True
    22
    <n i="1" />;<n i="2" />;<n i="3" />;
    <n i="1">one</n>;<n i="2">two</n>;<n i="3" />;
    <MD cat="a" n="5" />;<MD cat="b" n="5" />;<MD cat="a" n="5" />;
    { id = 1, P = 10 };{ id = 2, P = 5 };{ id = 3, P = 7 };
    """);

  [Test]
  public void Queries_with_xml_axis_properties_use_the_imported_namespaces() => Agrees("""
    Dim d = <r xmlns="urn:d" xmlns:p="urn:p"><a i="1" p:j="2">x</a><p:a i="3">y</p:a></r>
    s &= Show(From e In d.<a> Select e.@i & e.@p:j & e.Value)
    s &= Show(From e In d.<p:a> Select e.@i, e.Value)
    s &= Show(From e In d.Elements Where e.@i = "3" Select CStr(e.@i))
    """, """
    12x;
    { i = 3, Value = y };
    3;
    """, "Imports <xmlns=\"urn:d\">\nImports <xmlns:p=\"urn:p\">\n");

  [Test]
  public void Joins_and_aggregates_over_xml_elements() => Agrees("""
    Dim doc = M.Doc()
    Dim o = <o><r ref="1" q="7"/><r ref="3" q="8"/><r ref="1" q="9"/></o>
    s &= Show(From x In doc...<item> Join r In o.<r> On x.@id Equals r.@ref Select x.@id, r.@q)
    s &= Show(From x In doc...<item> Group Join r In o.<r> On x.@id Equals r.@ref Into Group Select x.@id, N = Group.Count(), F = Group.@q)
    s &= Show(From x In doc...<item>
              Group Join r In o.<r> On r.@ref Equals x.@id Into rs = Group, Total = Sum(CInt(r.@q))
              Where Total > 0
              Select x.@id, Total, rs.Count)
    s &= Show(From x In doc...<item> Aggregate r In o.<r> Where r.@ref = x.@id Into C = Count(), T = Sum(CInt(r.@q)) Select x.@id, C, T)
    """, """
    { id = 1, q = 7 };{ id = 1, q = 9 };{ id = 3, q = 8 };
    { id = 1, N = 2, F = 7 };{ id = 2, N = 0, F =  };{ id = 3, N = 1, F = 8 };
    { id = 1, Total = 16, Count = 2 };{ id = 3, Total = 8, Count = 1 };
    { id = 1, C = 2, T = 16 };{ id = 2, C = 0, T = 0 };{ id = 3, C = 1, T = 8 };
    """);

  [Test]
  public void Select_names_its_members_and_starts_a_new_scope() => Agrees("""
    Dim all = Items()
    s &= Show(From i In all)
    s &= Show(From i In all Select i.Name)
    s &= Show(From i In all Select i.Name, i.Id)
    s &= Show(From i In all Select n = i.Name, i.Id, Twice = i.Price * 2)
    s &= Show(From i In all Select i.Label())
    s &= Show(From i In all Select i.Label(), i.Id)
    s &= Show(From i In all Select i.Name.Length)
    s &= Show(From i In all Select i.Id Where Id > 2)
    s &= Show(From i In all Select i.Id, i.Name Where Id > 2 Order By Name Select Name & Id)
    s &= Show(From i In all Select x = i.Id * 2 Where x > 2 Select x, y = x + 1 Where y < 9)
    s &= Show(From i In all Select i.Id * 2 Skip 1 Take 2)
    s &= Show(From i In all Where i.Name.Contains("a"c) AndAlso Not i.Id = 3 OrElse i.Id = 4)
    s &= Show(From i In all Where i.Cat = "" Select i.Name)
    s &= Show(From i In all Where i.Cat Is Nothing Select If(i.Cat, "none"))
    s &= Show(From i In all Select Not i.Id > 2)
    s &= Show(From i In all Select (From t In i.Tags Select t & i.Id).Count())
    s &= Show(From i In all Select D = i.Id / 2, H = i.Id \ 2)
    """, """
    Pear;apple;Saw;Nut;
    Pear;apple;Saw;Nut;
    { Name = Pear, Id = 1 };{ Name = apple, Id = 2 };{ Name = Saw, Id = 3 };{ Name = Nut, Id = 4 };
    { n = Pear, Id = 1, Twice = 5 };{ n = apple, Id = 2, Twice = 3 };{ n = Saw, Id = 3, Twice = 40 };{ n = Nut, Id = 4, Twice = 1 };
    Pear1;apple2;Saw3;Nut4;
    { Label = Pear1, Id = 1 };{ Label = apple2, Id = 2 };{ Label = Saw3, Id = 3 };{ Label = Nut4, Id = 4 };
    4;5;3;3;
    3;4;
    Nut4;Saw3;
    { x = 4, y = 5 };{ x = 6, y = 7 };
    4;6;
    Pear;apple;Nut;
    Nut;
    none;
    True;True;False;False;
    2;1;0;1;
    { D = 0.5, H = 0 };{ D = 1, H = 1 };{ D = 1.5, H = 1 };{ D = 2, H = 2 };
    """);

  [Test]
  public void Order_by_distinct_skip_and_take_apply_in_the_order_written() => Agrees("""
    Dim all = Items()
    s &= Show(From i In all Order By i.Cat, i.Price Descending)
    s &= Show(From i In all Order By i.Cat Descending, i.Price Ascending Select i.Id)
    s &= Show(From i In all Order By i.Name)
    Dim sorted As IOrderedEnumerable(Of Item) = From i In all Order By i.Id Descending
    s &= Show(sorted.ThenBy(Function(i) i.Name))
    s &= Show(From i In all
              Order By i.Id Descending
              Select i.Id
              Skip 1
              Take 2)
    s &= Show(From i In all Distinct)
    s &= Show(From i In all Select i.Cat Distinct)
    s &= Show(From i In all Select i.Cat Distinct Order By Cat Descending)
    s &= Show(From i In all, t In i.Tags Distinct Select i.Id, t)
    s &= Show(From i In all, t In i.Tags Skip 1 Where t <> "z")
    s &= Show(From i In all Skip While i.Id < 3)
    s &= Show(From i In all Take While i.Id < 3 Select i.Name)
    s &= Show(From i In all, t In i.Tags Take While i.Id < 2 AndAlso t <> "y" Select i.Name, t)
    s &= Show(From i In all Skip 1 Take 2 Where i.Id <> 2 Select i.Name)
    """, """
    Nut;Pear;apple;Saw;
    3;2;1;4;
    Nut;Pear;Saw;apple;
    Nut;Saw;apple;Pear;
    3;2;
    Pear;apple;Saw;Nut;
    F;T;<null>;
    T;F;<null>;
    { Id = 1, t = x };{ Id = 1, t = y };{ Id = 2, t = y };{ Id = 4, t = z };
    { i = App.Item, t = y };{ i = App.Item, t = y };
    Saw;Nut;
    Pear;apple;
    { Name = Pear, t = x };
    Saw;
    """);

  [Test]
  public void Let_and_several_collections_add_range_variables() => Agrees("""
    Dim all = Items()
    s &= Show(From i In all Let p = i.Price * 2, q = p + 1 Where q > 4 Select i.Name, p, q)
    s &= Show(From i In all Let n = i.Name.ToUpper() Order By n Select n)
    s &= Show(From i In all Let n = i.Id Select n)
    s &= Show(From i In all Let n = i.Id Where n > 3 Select i.Name)
    s &= Show(From i In all Let l As Long = i.Price Select l)
    s &= Show(From i In all Let l As Integer = i.Price, o As Object = i.Id Select l, o)
    s &= Show(From i In all Let t As String = i.Id Select t & "!")
    s &= Show(From i In {1, 2} Let j = i + 1)
    s &= Show(From i In {1, 2}, j In {3, 4})
    s &= Show(From i In {1, 2} From j In {3, 4} Where i + j > 4)
    s &= Show(From i In {1, 2} Let group = i, by = i Where group > 1 Select group, by)
    s &= Show(From i In {1, 2} Let where_ = i Select orderby = where_ + 1, x = 2)
    """, """
    { Name = Pear, p = 5, q = 6 };{ Name = Saw, p = 40, q = 41 };
    APPLE;NUT;PEAR;SAW;
    1;2;3;4;
    Nut;
    2;2;20;0;
    { l = 2, o = 1 };{ l = 2, o = 2 };{ l = 20, o = 3 };{ l = 0, o = 4 };
    1!;2!;3!;4!;
    { i = 1, j = 2 };{ i = 2, j = 3 };
    { i = 1, j = 3 };{ i = 1, j = 4 };{ i = 2, j = 3 };{ i = 2, j = 4 };
    { i = 1, j = 4 };{ i = 2, j = 3 };{ i = 2, j = 4 };
    { group = 2, by = 2 };
    { orderby = 2, x = 2 };{ orderby = 3, x = 2 };
    """);

  [Test]
  public void A_declared_range_variable_type_converts_the_elements() => Agrees("""
    Dim nums = {1, 2, 3}
    Dim al As New ArrayList From {3, 4}
    Dim objs As New List(Of Object) From {"a", Items()(0), 5}
    s &= Show(From n As Long In nums Select n * 2)
    s &= Show(From n As Integer In nums Select n)
    s &= Show(From n As Double In nums Select n / 2)
    s &= Show(From n As String In nums Select n & "-")
    s &= Show(From n As Integer In New Double() {1.5, 2.5, 3.5} Select n)
    s &= Show(From n As Integer In al Select n + 1)
    s &= Show(From n In al Select n)
    s &= Show(From n As Object In nums Select n)
    s &= Show(From o In objs Where TypeOf o Is Item Select CType(o, Item).Name)
    s &= Show(From o As Integer In New List(Of Object) From {"4", 5} Select o)
    s &= Show(From c In "abc" Select AscW(c))
    s &= Show(From c In "abc" Where c <> "b" Select c)
    s &= Show(From r As Kind In New ArrayList(Kinds()) Where r.Rank > 1 Select r.Title)
    Try
      s &= Show(From n As Integer In New ArrayList From {3L} Select n)
    Catch e As InvalidCastException
      s &= "cast" & vbLf
    End Try
    """, """
    2;4;6;
    1;2;3;
    0.5;1;1.5;
    1-;2-;3-;
    2;2;4;
    4;5;
    3;4;
    1;2;3;
    Pear;
    4;5;
    97;98;99;
    a;c;
    Tool;None;
    3;
    """);

  [Test]
  public void Group_by_gives_keys_groups_and_aggregates() => Agrees("""
    Dim all = Items()
    For Each g In From i In all Group By i.Cat Into Group
      s &= g.Cat & ":" & g.Group.Count() & Show(g.Group)
    Next
    s &= Show(From i In all Group By i.Cat Into Count(), Sum(i.Price), Hi = Max(i.Price), Average(i.Id))
    s &= Show(From i In all Group By Cat = If(i.Cat, "-") Into Count() Order By Count Descending, Cat Select Cat & Count)
    s &= Show(From i In all Group i.Name By i.Cat Into names = Group Select String.Join(",", names))
    s &= Show(From i In all Group i.Name, i.Id By i.Cat Into Group, Max(Id) Select Cat, Max, F = Group.First().Name)
    s &= Show(From i In all Group By i.Cat, L = i.Name.Length > 3 Into N = Count() Select Cat, L, N)
    s &= Show(From i In all Group By i.Cat, L = i.Name.Length > 3 Into N = Count())
    s &= Show(From i In all, t In i.Tags Group By t Into Sum(i.Price), Count())
    s &= Show(From i In all, t In i.Tags Group By t Into Group Select t, Ids = String.Join("/", From x In Group Select x.i.Id))
    s &= Show(From i In all, t In i.Tags Group i By t Into Group Select t, Ids = String.Join("/", From x In Group Select x.Id))
    s &= Show(From i In all Group By i.Cat Into Any(i.Price > 10), Every = All(i.Id > 0), LongCount(i.Price > 2), First())
    s &= Show(From i In all Group By i.Cat Into Group, Count() Where Count > 1 Select Cat, Count, Group.First().Label)
    Dim gs = (From i In all Group By key = i.Cat Into Group).ToList()
    s &= gs(0).key & gs(0).Group(1).Name & vbLf
    """, """
    F:2Pear;apple;
    T:1Saw;
    :1Nut;
    { Cat = F, Count = 2, Sum = 4, Hi = 2.5, Average = 1.5 };{ Cat = T, Count = 1, Sum = 20, Hi = 20, Average = 3 };{ Cat = , Count = 1, Sum = 0.5, Hi = 0.5, Average = 4 };
    F2;-1;T1;
    Pear,apple;Saw;Nut;
    { Cat = F, Max = 2, F = Pear };{ Cat = T, Max = 3, F = Saw };{ Cat = , Max = 4, F = Nut };
    { Cat = F, L = True, N = 2 };{ Cat = T, L = False, N = 1 };{ Cat = , L = False, N = 1 };
    { Cat = F, L = True, N = 2 };{ Cat = T, L = False, N = 1 };{ Cat = , L = False, N = 1 };
    { t = x, Sum = 2.5, Count = 1 };{ t = y, Sum = 4, Count = 2 };{ t = z, Sum = 0.5, Count = 1 };
    { t = x, Ids = 1 };{ t = y, Ids = 1/2 };{ t = z, Ids = 4 };
    { t = x, Ids = 1 };{ t = y, Ids = 1/2 };{ t = z, Ids = 4 };
    { Cat = F, Any = False, Every = True, LongCount = 1, First = App.Item };{ Cat = T, Any = True, Every = True, LongCount = 1, First = App.Item };{ Cat = , Any = False, Every = True, LongCount = 0, First = App.Item };
    { Cat = F, Count = 2, Label = Pear1 };
    Fapple
    """);

  [Test]
  public void Joins_and_group_joins() => Agrees("""
    Dim all = Items(), ks = Kinds()
    s &= Show(From i In all Join k In ks On i.Cat Equals k.Code Select i.Name, k.Title)
    s &= Show(From i In all Join k In ks On k.Code Equals i.Cat Select i.Name & k.Title)
    s &= Show(From i In all Join k In ks On i.Id Equals k.Rank Select i.Name, k.Title)
    s &= Show(From i In all Join k In ks On i.Cat Equals k.Code And k.Rank Equals i.Id Select i.Name, k.Title)
    s &= Show(From i In all Join k As Kind In ks On i.Cat Equals k.Code Join j In all On j.Id Equals k.Rank Select i.Id, k.Rank, J2 = j.Id)
    s &= Show(From k In ks Group Join i In all On k.Code Equals i.Cat Into Group Select k.Title, N = Group.Count())
    s &= Show(From k In ks Group Join i In all On k.Code Equals i.Cat Into its = Group, Count(), Total = Sum(i.Price) Select k.Title, C2 = its.Count, C3 = Count, Total)
    s &= Show(From k In ks Group Join i In all On k.Code Equals i.Cat Into its = Group From i In its.DefaultIfEmpty() Select k.Title, N = If(i Is Nothing, "-", i.Name))
    s &= Show(From k In ks Group Join i In all On k.Code Equals i.Cat Into Count() Select k.Title & Count)
    s &= Show(From k In ks Join i In all Join j In all On i.Id Equals j.Id On k.Code Equals i.Cat Select k.Title, i.Name, J2 = j.Id)
    s &= Show(From k In ks Group Join i In all On k.Code Equals i.Cat Into Count() Select Count)
    For Each r In From k In ks Group Join i In all On k.Code Equals i.Cat Into C = Count()
      s &= r.k.Title & r.C
    Next
    """, """
    { Name = Pear, Title = Fruit };{ Name = apple, Title = Fruit };{ Name = Saw, Title = Tool };
    PearFruit;appleFruit;SawTool;
    { Name = Pear, Title = Fruit };{ Name = Saw, Title = Tool };
    { Name = Pear, Title = Fruit };{ Name = Saw, Title = Tool };
    { Id = 1, Rank = 1, J2 = 1 };{ Id = 2, Rank = 1, J2 = 1 };{ Id = 3, Rank = 3, J2 = 3 };
    { Title = Fruit, N = 2 };{ Title = Tool, N = 1 };{ Title = None, N = 0 };
    { Title = Fruit, C2 = 2, C3 = 2, Total = 4 };{ Title = Tool, C2 = 1, C3 = 1, Total = 20 };{ Title = None, C2 = 0, C3 = 0, Total = 0 };
    { Title = Fruit, N = Pear };{ Title = Fruit, N = apple };{ Title = Tool, N = Saw };{ Title = None, N = - };
    Fruit2;Tool1;None0;
    { Title = Fruit, Name = Pear, J2 = 1 };{ Title = Fruit, Name = apple, J2 = 2 };{ Title = Tool, Name = Saw, J2 = 3 };
    2;1;0;
    Fruit2Tool1None0
    """);

  [Test]
  public void Aggregate_gives_values_and_inside_a_query_variables() => Agrees("""
    Dim all = Items()
    s &= Aggregate i In all Into Sum(i.Id)
    s &= "," & (Aggregate i In all Into Count())
    s &= "," & (Aggregate i In all Where i.Id > 1 Into Count)
    s &= "," & (Aggregate i In all Where i.Id > 1 Into Max(i.Id))
    s &= "," & (Aggregate i In all Select i.Id * 2 Into Max())
    s &= "," & (Aggregate i In all, t In i.Tags Into Max(i.Id + t.Length))
    s &= "," & (Aggregate i In all Into Any(i.Id = 9))
    s &= "," & (Aggregate i In all Where i.Name = "Saw" Into FirstOrDefault()).Name
    Dim r = Aggregate i In all Into Low = Min(i.Id), High = Max(i.Id), Count(i.Cat = "F")
    s &= "," & r.Low & r.High & r.Count & r.ToString() & vbLf
    s &= Show(From i In all Aggregate t In i.Tags Into Count())
    s &= Show(From i In all Aggregate t In i.Tags Into Count() Where Count > 0 Select i.Name, Count)
    s &= Show(From i In all Aggregate t In i.Tags Where t <> "x" Into L = ToList(), N = Count() Select i.Name, N, J = String.Join("+", L))
    s &= Show(From i In all Let m = Aggregate t In i.Tags Into Count() Select i.Id, m)
    s &= Show(From i In all Aggregate t In i.Tags Into Max(t.Length + i.Id + 0D), Min(1) Take 0)
    """, """
    10,4,3,4,8,5,False,Saw,142{ Low = 1, High = 4, Count = 2 }
    { i = App.Item, Count = 2 };{ i = App.Item, Count = 1 };{ i = App.Item, Count = 0 };{ i = App.Item, Count = 1 };
    { Name = Pear, Count = 2 };{ Name = apple, Count = 1 };{ Name = Nut, Count = 1 };
    { Name = Pear, N = 1, J = y };{ Name = apple, N = 1, J = y };{ Name = Saw, N = 0, J =  };{ Name = Nut, N = 1, J = z };
    { Id = 1, m = 2 };{ Id = 2, m = 1 };{ Id = 3, m = 0 };{ Id = 4, m = 1 };
    """);

  [Test]
  public void Clauses_on_their_own_lines_continue_the_query_until_the_next_statement() => Agrees("""
    Dim all = Items()
    Dim q = From i In all
            Where (i.Id Mod 2) = 0 ' even ones
            Let n = i.Name,
                m = n.Length
            Order By m Descending,
                     n
            Select n,
                   m
    s &= Show(q)
    Dim q2 =
      From
        i In all
      Group
        i By
        i.Cat
      Into
        Group
      Select
        Cat
    s &= Show(q2)
    Dim t = (From i In all
             Join k In Kinds()
               On i.Cat Equals k.Code
             Select k.Title Distinct).ToList()
    s &= Show(t)
    For Each x In From i In all Where i.Id > 2
      Select Case x.Id
        Case 3
          s &= "three"
        Case Else
          s &= "other"
      End Select
    Next
    Dim take = 1, groups = New List(Of Integer), skip = 0
    Dim z = From i In all
    Dim z2 = From i In all
    s &= take
    groups.Add(z.Count + z2.Count + take)
    Dim ex = From i In New List(Of Integer) From {1, 2} From j In New List(Of Integer) From k In {7} Select i
    s &= groups(0) & skip & ex.Count()
    Dim row = 3, item = 4
    s &= Show(From i In all, w In i.Tags Skip 2 Select r = i.Id * row * item, w)
    Dim from = 5
    s &= from + 1
    """, """
    { n = apple, m = 5 };{ n = Nut, m = 3 };
    F;T;<null>;
    Fruit;Tool;
    threeother1900{ r = 24, w = y };{ r = 48, w = z };
    6
    """);

  [Test]
  public void Queries_are_called_indexed_and_run_as_expression_trees() => Agrees("""
    Dim all = Items()
    s &= Show((From i In all Where i.Id > 1).ToList)
    s &= (From i In all Where i.Id > 1).Count & (From i In all Select i.Id).Max & (From i In all).First.Name & vbLf
    s &= (From i In all Select i.Id)(1) & (From i In all Where i.Id > 2)(1).Name & ((From i In all)(9) Is Nothing) & vbLf
    s &= Show(From p In all(0).GetType.GetProperties Order By p.Name Select p.Name)
    s &= Show(From i In all Select i.Name.ToUpper)
    s &= Show(From i In all Select i.Name.ToUpper, i.Id)
    s &= Show(From i In all Let u = i.Name.ToUpper Where u.StartsWith("S") Select u)
    s &= Show(From i In all Order By i.Label Select i.label)
    s &= Show(From I In all Where i.id = 2 Select I.NAME)
    s &= Show(all.Where(Function(a) (From t In a.Tags Where t = "y").Any()))
    Dim q As IQueryable(Of Item) = all.AsQueryable()
    s &= Show(From i In q Where i.Cat Is Nothing OrElse i.Cat = "T" Select i.Name)
    s &= Show(From i In q Where i.Cat IsNot Nothing Order By i.Id Descending Select i.Name, i.Id)
    s &= Show(From i In q Group By i.Cat Into Count() Select Cat, Count)
    Dim cnt = Aggregate a In all.ToArray Into Average(a.Price)
    s &= cnt.ToString(CultureInfo.InvariantCulture)
    With all(0)
      s &= Show(From t In .Tags
                Where .Id = 1 Select t & .Name)
    End With
    """, """
    apple;Saw;Nut;
    34Pear
    2NutTrue
    Cat;Id;Name;Price;Tags;
    PEAR;APPLE;SAW;NUT;
    { ToUpper = PEAR, Id = 1 };{ ToUpper = APPLE, Id = 2 };{ ToUpper = SAW, Id = 3 };{ ToUpper = NUT, Id = 4 };
    SAW;
    Nut4;Pear1;Saw3;apple2;
    apple;
    Pear;apple;
    Saw;Nut;
    { Name = Saw, Id = 3 };{ Name = apple, Id = 2 };{ Name = Pear, Id = 1 };
    { Cat = F, Count = 2 };{ Cat = T, Count = 1 };{ Cat = , Count = 1 };
    6.125xPear;yPear;
    """);

  [Test]
  public void Option_compare_text_applies_to_comparisons_only() => Agrees("""
    s &= Show(From x In {"a", "B", "A"} Where x = "a" Select x)
    s &= Show(From x In {"a", "B", "A"} Group By x Into Count())
    s &= Show(From x In {"a", "B", "A"} Select x Distinct)
    s &= Show(From x In {"b", "B", "A"} Order By x)
    s &= Show(From x In {"b", "B", "A"} Join y In {"B"} On x Equals y Select x)
    """, """
    a;A;
    { x = a, Count = 1 };{ x = B, Count = 1 };{ x = A, Count = 1 };
    a;B;A;
    A;B;b;
    B;
    """, "Option Compare Text\n");

  [Test]
  public void Clauses_combine_and_queries_nest() => Agrees("""
    s &= Show(From i In Items() Where (From j In Items() Where j.Cat = i.Cat Select j.Id, j.Name Distinct).Count() > 1 Select i.Name)
    s &= Show(From i In Items() Let c = (From tg In i.Tags Where tg <> "x" Order By tg Descending).ToArray() Where c.Length > 0 AndAlso c(0) = "y" Select c(0) & i.Name)
    Dim lim As Integer? = 2
    s &= Show(From i In Items() Where i.Id > lim Select i.Id)
    s &= Show(From i In Items() Take 1 + 1 Select i.Id)
    s &= Show(From i In Items() Group By P = i.Price > 2 Into G = Group From x In G Select P, x.Id)
    s &= Show(From i In Items(), j In Items() Where i.Id = j.Id Group i.Name, j.Id By i.Cat, j.Price Into All = Group, Sum(Id) Select Cat, Price, Sum, N = All.First().Name)
    s &= Show(From i In Items() Order By i.Id Where i.Id > 1 Order By i.Name.Length, i.Id Descending Select i.Name)
    s &= Show(From i In Items() Select i.Id, i.Name Skip 1 Take While Id < 4 Order By Name Descending)
    s &= Show(From i In Items() Select i.Name, i.Cat Distinct Group By Cat Into Count() Where Count = 2)
    s &= Show(From i In Items() _
              Where i.Id = 1 _
              Select i.Name)
    s &= Show(From i In Items()
              Where i.Id = 2
              Select i.Name)
    s &= Show(From i In Items() Aggregate tg In i.Tags Into C = Count() Let d = C + 1 Select i.Id, d)
    s &= Show(From i In Items() Select x = CType(Nothing, String), i.Id)
    s &= Show(From i In Items() Group Join k In Kinds() On i.Cat Equals k.Code Into Any() Where Any Select i.Name)
    s &= Show(From i In Items() Where i.Name Like "*a*" Select UCase(i.Name))
    s &= Show(From i In Items() Select Mid(i.Name, 1, 1) Distinct Take 2)
    s &= (From i In Items() Select i.Price).Sum() & "|" & $"{(From i In Items() Select i.Id).Max()}" & vbLf
    s &= Show(From m In [Enum].GetValues(GetType(DayOfWeek)) Where CInt(m) > 4 Select n = m.ToString())
    s &= Show(From d As DayOfWeek In [Enum].GetValues(GetType(DayOfWeek)) Select CInt(d))
    s &= Show(From kv In New Dictionary(Of String, Integer) From {{"a", 1}, {"b", 2}} Where kv.Value > 1 Select kv.Key)
    """, """
    Pear;apple;
    yPear;yapple;
    3;4;
    1;2;
    { P = True, Id = 1 };{ P = True, Id = 3 };{ P = False, Id = 2 };{ P = False, Id = 4 };
    { Cat = F, Price = 2.5, Sum = 1, N = Pear };{ Cat = F, Price = 1.5, Sum = 2, N = apple };{ Cat = T, Price = 20, Sum = 3, N = Saw };{ Cat = , Price = 0.5, Sum = 4, N = Nut };
    Nut;Saw;apple;
    { Id = 2, Name = apple };{ Id = 3, Name = Saw };
    { Cat = F, Count = 2 };
    Pear;
    apple;
    { Id = 1, d = 3 };{ Id = 2, d = 2 };{ Id = 3, d = 1 };{ Id = 4, d = 2 };
    { x = , Id = 1 };{ x = , Id = 2 };{ x = , Id = 3 };{ x = , Id = 4 };
    Pear;apple;Saw;
    PEAR;APPLE;SAW;
    P;a;
    24.5|4
    Friday;Saturday;
    0;1;2;3;4;5;6;
    b;
    """);

  [Test]
  public void A_method_that_returns_a_sequence_takes_its_arguments_and_only_its_result_is_indexed() {
    var (cs, _) = VbTestConverter.Convert("""
      Module M
        Private Field As IEnumerable(Of Integer) = From i In {1, 2, 3} Where i > 1 Select i
        Private Function Above(n As Integer) As IEnumerable(Of Integer)
          Return From i In {1, 2, 3} Where i > n
        End Function
        Private Function All() As IEnumerable(Of Integer)
          Return From i In {1, 2, 3}
        End Function
        Public Function Run() As String
          Return Above(1).Count() & "|" & Above(1)(1) & "|" & All()(0) & "|" & Field(1)
        End Function
      End Module
      """);
    Assert.That(VbTestConverter.Run(cs, "M", "Run"), Is.EqualTo("2|3|1|3"), cs);
  }

  [Test]
  public void Clauses_become_the_clauses_of_a_csharp_query() {
    var (cs, _) = Convert("""
      Dim a = From x In Doc()...<item> Where x.@id = "1" Select x.<name>.Value
      Dim b = From i In Items() Join k In Kinds() On k.Code Equals i.Cat Order By i.Price Descending Select i.Name, k.Title
      Dim c = From i In Items() Group By i.Cat Into Total = Sum(i.Price), Count()
      Dim d = From i In Items() Select i.Name Distinct
      Dim e = Aggregate i In Items() Where i.Id > 1 Into Max(i.Price)
      Dim f = From i In Items()
              Where i.Id > 1
              Select i.Name
      """);
    Assert.Multiple(() => {
      Assert.That(cs, Does.Contain("var a = from x in Doc().Descendants(\"item\") where (string)x.Attribute(\"id\") == \"1\" select x.Elements(\"name\").FirstOrDefault()?.Value;"));
      Assert.That(cs, Does.Contain("var b = from i in Items() join k in Kinds() on i.Cat equals k.Code orderby i.Price descending select new { i.Name, k.Title };"));
      Assert.That(cs, Does.Contain("var c = from i in Items() group i by i.Cat into grouped select new { Cat = grouped.Key, Total = grouped.Sum(i => i.Price), Count = grouped.Count() };"));
      Assert.That(cs, Does.Contain("var d = (from i in Items() select i.Name).Distinct();"));
      Assert.That(cs, Does.Contain("var e = (from i in Items() where i.Id > 1 select i).Max(i => i.Price);"));
      Assert.That(cs.ReplaceLineEndings("\n"), Does.Contain("var f = from i in Items()\n                where i.Id > 1\n                select i.Name;"));
    });
  }

  [Test]
  public void Sources_of_every_kind_are_queried_as_Visual_Basic_queries_them() {
    // Expected output from vbc: a DataTable is read through AsEnumerable, a method or property as if called.
    var (cs, _) = Convert("""
      Dim t As New System.Data.DataTable
      t.Columns.Add("n", GetType(Integer))
      t.Rows.Add(1)
      t.Rows.Add(2)
      s &= Show(From r In t Where CInt(r("n")) > 1 Select CInt(r("n")))
      s &= Show(From i In Items() Select i.Tags().Count)
      For Each n In
          From i In Items()
          Select i.Name
        s &= n & ","
      Next
      For Each n In (From i In Items() Select i.Id).ToList
        s &= n
      Next
      s &= Items()(1).Name
      """, "Imports System.Data\n");
    Assert.That(VbTestConverter.Run(cs, "M", "Run"), Is.EqualTo("2;\n2;1;0;1;\nPear,apple,Saw,Nut,1234apple"), cs);
  }

  [Test]
  public void Lambdas_a_query_or_another_lambda_returns_get_their_delegate_type() {
    var (cs, _) = VbTestConverter.Convert("""
      Module M
        Function Run() As String
          Dim s = "", xs = {1, 2, 3}, total = 0
          For Each f In From x In xs Select Function(y As Integer) x * y
            s &= f(10) & ","
          Next
          Dim gs = (From x In xs Where x > 1 Select Function() x & "!").ToList()
          s &= gs(0)() & gs(1)() & ";"
          For Each h In From x In xs Take 2 Select F2 = Function(y As Integer) x + y, x
            s &= h.F2(5) & "/" & h.x & ","
          Next
          For Each u In From x In xs Take 2 Select Function(y) y & x
            s &= u("a") & ","
          Next
          Dim ks = xs.Select(Function(x) Function(y As Integer) x - y).ToList()
          s &= ks(1)(5) & ";"
          For Each g In From x In xs Let f = Function(y As Integer) As Long
                                               If y > x Then Return y
                                               Return x
                                             End Function Select f(2)
            s &= g & ","
          Next
          For Each a In (From x In xs Select Sub(y As Integer) total += x * y).ToList()
            a(2)
          Next
          Return s & total
        End Function
      End Module
      """);
    Assert.Multiple(() => {
      Assert.That(VbTestConverter.Run(cs, "M", "Run"), Is.EqualTo("10,20,30,2!3!;6/1,7/2,a1,a2,-3;2,2,3,12"), cs);
      Assert.That(cs, Does.Contain("select (Func<int, int>)((int y) => x * y)"));
      Assert.That(cs, Does.Contain("(Func<int, long>)(long (int y) =>"), "the declared result type");
    });
  }

  [Test]
  public void Range_variables_and_values_passed_by_reference_are_passed_as_copies() {
    var (cs, _) = VbTestConverter.Convert("""
      Module M
        Function Bump(ByRef n As Integer) As Integer
          n += 1
          Return n * 10
        End Function
        Function Wide(ByRef n As Long) As Long
          n += 1
          Return n
        End Function
        Function Last(Of T)(ByRef value As T, ByRef count As Double) As String
          count += 1
          Return value.ToString() & count
        End Function
        Function Run() As String
          Dim s = "", xs = {1, 2, 3}, total = 12
          s &= String.Join(",", From x In xs Select Bump(x)) & ";"
          s &= String.Join(",", From x In xs Where Bump(x) > 20 Select x) & ";"
          s &= String.Join(",", From x In xs Let y = x * 2 Select Bump(y) + y) & ";"
          s &= String.Join(",", From x In xs Select Wide(x) + x) & ";"
          s &= String.Join(",", From x In xs From y In xs Where x = y Order By Bump(y) Descending Select Bump(x) + Bump(y)) & ";"
          s &= String.Join(",", From x In xs Select Last(x, x)) & ";"
          s &= String.Join(",", From x In xs Group x By k = x Mod 2 Into Group Select Bump(k) + Group.Count()) & ";"
          s &= Bump(7) & "," & Bump(xs(0)) & "," & xs(0) & "," & Bump(total + 1) & "," & total & "," & Bump(Nothing) & "," & Wide(CInt(7.5))
          Return s
        End Function
      End Module
      """);
    Assert.Multiple(() => {
      Assert.That(VbTestConverter.Run(cs, "M", "Run"), Is.EqualTo("20,30,40;2,3;32,54,76;3,5,7;80,60,40;12,23,34;22,11;80,20,2,140,12,10,9"), cs);
      Assert.That(cs, Does.Contain("select Bump(ref new[] { x }[0])").And.Contain("Wide(ref new long[] { x }[0])"));
    });
  }

  [Test]
  public void A_variable_of_the_conversion_avoids_every_name_the_file_uses() {
    var (cs, _) = Convert("Dim q = From i In Items(), t In i.Tags Skip 1 Where t <> \"\"\nDim row = 1\ns = q.Count() & row");
    Assert.That(cs, Does.Contain("from row1 in"));
    VbTestConverter.AssertCompiles(cs);
  }

  [Test]
  public void A_join_that_does_not_compare_both_sides_is_kept_and_reported_with_its_reason() {
    var (cs, report) = Convert("Dim q = From i In Items() Join k In Kinds() On i.Id Equals i.Cat Select i");
    var item = report.Items.Single(i => i.Outcome == MigrationOutcome.NeedsAttention);
    Assert.Multiple(() => {
      Assert.That(item.Item, Is.EqualTo("Query expression"));
      Assert.That(item.Detail, Does.StartWith("A Join condition that does not compare the joined collection with the query is not converted."));
      Assert.That(cs, Does.Contain("Dim q = From i In Items() Join k In Kinds()"));
    });
  }
}
