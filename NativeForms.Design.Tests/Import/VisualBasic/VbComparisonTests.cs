namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// Comparisons Visual Basic makes between operands C# does not compare. Every expected text is what the same Visual
/// Basic printed when compiled by <c>vbc</c> and run on the Visual Basic runtime (invariant culture).
/// </summary>
[TestFixture]
internal sealed class VbComparisonTests {
  [Test]
  public void An_enum_compares_and_computes_with_numbers_strings_and_other_enums() {
    var (cs, _) = VbTestConverter.Convert("""
      Enum Level
        None = 0
        Low = 1
        Mid = 2
        High = 4
      End Enum
      Enum Tiny As Byte
        A = 1
        B = 200
      End Enum
      Enum Big As Long
        Huge = 5000000000
      End Enum
      Module M
        Function Grade(l As Level) As String
          Select Case l
            Case 1
              Return "one"
            Case 2 To 3
              Return "two-three"
            Case Level.High
              Return "high"
            Case Is > 4
              Return "more"
            Case Else
              Return "none"
          End Select
        End Function
        Function Run() As String
          Dim s = ""
          Dim l = Level.Mid, t = Tiny.B, b = Big.Huge, n = 2, d = 2.0, g As Long = 5000000000
          s &= (l = 2) & (l <> 2) & (2 = l) & (l < 3) & (l >= n) & (l = d) & (l = 0) & ";"
          s &= (t = 200) & (t > n) & (b = g) & (b > n) & (b = 5) & ";"
          s &= ((l And 2) = 2) & ((l Or 1) = 3) & ((l Xor 2) = 0) & (l = Tiny.A) & (l * 2 = 4) & (l + 1 = 3) & ";"
          s &= (l = DayOfWeek.Tuesday) & (DayOfWeek.Friday > 4) & (l = "2") & ";"
          s &= Grade(Level.Low) & Grade(CType(3, Level)) & Grade(Level.High) & Grade(CType(9, Level)) & Grade(Level.None) & ";"
          Dim ls = {Level.Low, Level.High}
          s &= (From x In ls Where x = 4).Count() & (From x In ls Where x > 0 AndAlso n <> x).Count() & ";"
          Dim f As DayOfWeek? = DayOfWeek.Friday
          s &= If(f = 5, "Fri", "?") & If(f > 5, "?", "le") & ";"
          Dim m As Integer? = 5
          s &= If(DayOfWeek.Friday = m, "Fri", "?") & ";"
          Return s
        End Function
      End Module
      """);
    Assert.Multiple(() => {
      Assert.That(VbTestConverter.Run(cs, "M", "Run"), Is.EqualTo("TrueFalseTrueTrueTrueTrueFalse;TrueTrueTrueTrueFalse;TrueTrueTrueFalseTrueTrue;TrueTrueTrue;"
        + "onetwo-threehighmorenone;12;Frile;Fri;"), cs);
      Assert.That(cs, Does.Contain("((int)l == 2)").And.Contain("((byte)t == 200)").And.Contain("((long)b == g)"));
    });
  }

  [Test]
  public void Arguments_choose_their_overload_and_come_back_from_a_ByRef_parameter() {
    var (cs, _) = VbTestConverter.Convert("""
      Module M
        Function P(v As Integer) As String
          Return "i" & v
        End Function
        Function P(v As String) As String
          Return "s" & v
        End Function
        Sub R(ByRef v As Integer)
          v = 7
        End Sub
        Sub R(ByRef v As Decimal)
          v = 8
        End Sub
        Sub R(ByRef v As String)
          v = "nine"
        End Sub
        Sub Inc(ByRef v As Integer)
          v += 1
        End Sub
        Function Run() As String
          Dim d As Decimal = 1, t = "x", x = 1
          R(d)
          R(t)
          Inc((x))
          Dim s = x & ","
          Inc(x)
          Inc(CInt(d))
          Return s & P("x") & P(3) & d & t & x
        End Function
      End Module
      """);
    Assert.That(VbTestConverter.Run(cs, "M", "Run"), Is.EqualTo("1,sxi38nine2"), cs);
  }

  [Test]
  public void Values_passed_ByRef_to_generic_types_constructors_and_overloads_are_copies() {
    var (cs, _) = VbTestConverter.Convert("""
      Class Box(Of T)
        Public Last As T
        Sub Take(ByRef v As T)
          Last = v
          v = Nothing
        End Sub
      End Class
      Class Holder
        Public Property N As Integer = 4
        Sub New()
        End Sub
        Sub New(ByRef a As Integer)
          a += 1
        End Sub
        Sub New(ByRef a As String)
          a &= "!"
        End Sub
      End Class
      Module M
        Sub Two(a As Integer, Optional b As String = "o")
          log &= "I" & a & b
        End Sub
        Sub Two(a As String, Optional b As String = "o")
          log &= "S" & a & b
        End Sub
        Sub Two(a As Object, b As Integer)
          log &= "O" & b
        End Sub
        Sub Add(ByRef v As Integer)
          v += 1
        End Sub
        Sub Drop(ByRef list As List(Of Integer))
          log &= (list Is Nothing)
        End Sub
        Dim log As String = ""
        Function Run() As String
          Dim b As New Box(Of Integer)
          Dim x = 5
          b.Take((x))
          b.Take(3 + x)
          b.Take(x)
          Dim s = "t", h As New Holder(s), h2 As New Holder(x)
          Two(1)
          Two("a", "b")
          Two(b:="q", a:=2)
          Dim arr() As Integer = {1, 2}
          Add(arr(0))
          Add(-x)
          Drop(Nothing)
          Return log & x & b.Last & s & arr(0) & h.N
        End Function
      End Module
      """);
    Assert.That(VbTestConverter.Run(cs, "M", "Run"), Is.EqualTo("I1oSabI2qTrue15t!24"), cs);
  }

  [Test]
  public void An_object_compares_by_the_type_it_has_at_run_time() {
    var (cs, report) = VbTestConverter.Convert("""
      Enum Level
        Low = 1
        High = 2
      End Enum
      Structure Money
        Public V As Integer
        Shared Operator =(a As Money, b As Money) As Boolean
          Return a.V = b.V
        End Operator
        Shared Operator <>(a As Money, b As Money) As Boolean
          Return a.V <> b.V
        End Operator
      End Structure
      Class Tagged
        Private _tag As Object
        Public Changes As Integer
        Public Property Tag As Object
          Get
            Return _tag
          End Get
          Set(v As Object)
            Select Case v
              Case 5
                Changes += 1
            End Select
            _tag = v
          End Set
        End Property
      End Class
      Module M
        Function Kind(o As Object) As String
          Select Case o
            Case 1, 2
              Return "small"
            Case 3 To 5
              Return "mid"
            Case Is > 100
              Return "big"
            Case "7"
              Return "seven"
            Case Else
              Return "other"
          End Select
        End Function
        Function Nested(o As Object, p As Object) As String
          Select Case o
            Case True
              Select Case p
                Case Nothing
                  Return "yes-empty"
                Case Is <> 4
                  Return "yes-not4"
              End Select
              Return "yes"
            Case Else
              Return "no"
          End Select
        End Function
        Function Run() As String
          Dim s = "", x As Object = True, one As Object = 1, two As Object = 2.0, t As Object = "abc", n As Object = Nothing
          s &= (x = True) & (True = x) & (x <> False) & (x = -1) & (one = 1.0) & (one = "1") & (one < two) & (two >= 2) & (two <= 1) & (one > 0) & ";"
          s &= (t = "abc") & (t = "ABC") & (t <> "") & (n = "") & (n = Nothing) & (n = 0) & (one = Nothing) & (t = one.ToString()) & ";"
          Dim a As Object = "ab", b As Object = "a" & CStr("b")
          s &= (a = b) & (a Is b) & (a IsNot b) & (a Is a) & (n Is Nothing) & (b IsNot Nothing) & ";"
          s &= Kind(1L) & Kind(2.0) & Kind("4") & Kind(4.5D) & Kind(101) & Kind(7) & Kind(50) & Kind(Nothing) & ";"
          s &= Nested(True, 0) & Nested(-1, 3) & Nested(True, 4) & Nested(0, 4) & ";"
          Dim l As Object = Level.High, m As Object = New Money With {.V = 3}
          s &= (l = 2) & (l = Level.High) & (Level.Low < l) & (m = New Money With {.V = 3}) & ";"
          Dim g As New Tagged With {.Tag = 5}
          If g.Tag = 5 AndAlso Not g.Tag = 6 Then s &= "tag"
          While g.Tag > 3
            g.Tag = CInt(g.Tag) - 1
            s &= "."
          End While
          Dim list = New ArrayList From {1, "x", 2.5, Nothing}
          s &= (From i In list Where Not i Is Nothing AndAlso i.ToString() <> "x" AndAlso i > 1).Count() & ";"
          s &= If(one = 1, "1", "0") & If(DateTime.MinValue = n, "min", "") & ";"
          Dim q As Integer? = 1
          s &= If(one = q, "q", "-") & g.Changes & (CObj("5") = 5D) & (CObj("a"c) = "a") & ";"
          Return s
        End Function
      End Module
      """);
    Assert.Multiple(() => {
      Assert.That(VbTestConverter.Run(cs, "M", "Run"), Is.EqualTo("TrueTrueTrueTrueTrueTrueTrueTrueFalseTrue;TrueFalseTrueTrueTrueTrueFalseFalse;TrueTrueFalseTrueTrueTrue;"
        + "smallsmallmidmidbigsevenotherother;yes-emptyyes-not4yesno;TrueTrueTrueTrue;tag..1;1min;q1TrueTrue;"), cs);
      Assert.That(cs, Does.Contain("case var value when LateBound.Equal(value, 1) || LateBound.Equal(value, 2):"));
      Assert.That(cs, Does.Contain("ReferenceEquals(a, b)"));
      Assert.That(cs, Does.Contain("(Money)m == new Money()"), "A type of the project brings its own operator.");
      Assert.That(report.Items.Where(i => i.Item == "Late binding: LateBound.Equal(g.Tag, 5), LateBound.Equal(g.Tag, 6)").Select(i => i.Outcome), Is.EqualTo(new[] { MigrationOutcome.Adjusted }));
    });
  }

  [Test]
  public void Option_Compare_Text_ignores_the_case_whatever_type_the_text_has() {
    var (cs, _) = VbTestConverter.Convert("""
      Option Compare Text
      Class Row
        Public Name As String = "Abc"
        Public Value As Object = "Xy"
        Public Size As Integer = 3
      End Class
      Module M
        Function Pick(o As Object) As String
          Select Case o
            Case "ABC", "D" To "f"
              Return "text"
            Case Is > "x"
              Return "late"
            Case Else
              Return "none"
          End Select
        End Function
        Function Run() As String
          Dim s = "", r As New Row, o As Object = "HELLO", c = "A"c
          Dim rows = {r}
          s &= (o = "hello") & (o <> "hello") & (o < "HELLP") & (r.Value = "xY") & (r.Name = "aBC") & (r.Name <> "aBC") & (r.Name < "abd") & (c = "a") & (o = 1.ToString()) & ";"
          s &= (From x In rows Where x.Name = "ABC" AndAlso x.Value = "XY" AndAlso x.Size = 3).Count() & ";"
          s &= Pick("abc") & Pick("E") & Pick("Z") & Pick("g") & ";"
          Dim p = rows(0)
          Select Case p.Name
            Case "abc"
              s &= "hit"
          End Select
          s &= (o = "") & (r.Name = "") & ";"
          Return s
        End Function
      End Module
      """);
    Assert.That(VbTestConverter.Run(cs, "M", "Run"), Is.EqualTo("TrueFalseTrueTrueTrueFalseTrueTrueFalse;1;texttextlatenone;hitFalseFalse;"), cs);
  }

  [Test]
  public void A_comparison_of_known_types_needs_no_run_time_help() {
    var (cs, _) = VbTestConverter.Convert("""
      Class Node
        Public Property Parent As Node
        Public Property Text As String
        Public Property Element As Xml.Linq.XElement
      End Class
      Module M
        Function Test(n As Node, other As Node, i As Integer) As Boolean
          Return n Is other OrElse n.Parent IsNot other.Parent OrElse n.Text = "" OrElse i = 1 OrElse n.Element.Element("x") = ""
        End Function
      End Module
      """);
    Assert.Multiple(() => {
      Assert.That(cs, Does.Contain("return n == other || n.Parent != other.Parent || string.IsNullOrEmpty(n.Text) || i == 1 || string.IsNullOrEmpty((string)n.Element.Element(\"x\"));"));
      Assert.That(cs, Does.Not.Contain("LateBound"));
    });
    VbTestConverter.AssertCompiles(cs);
  }

  [TestCase("Text", "textnumberdoubleother")]
  [TestCase("Binary", "otherotherotherother")]
  public void Select_Case_calls_a_method_written_without_parentheses(string comparison, string expected) {
    var (cs, _) = VbTestConverter.Convert("Option Compare " + comparison + "\n" + """
      Module M
        Function Kind(o As Object) As String
          Select Case o.GetType().Name.ToString
            Case "STRING"
              Return "text"
            Case "int32", "INT64"
              Return "number"
          End Select
          Dim name = CObj(o).GetType().Name.ToUpper
          Select Case name.Trim
            Case "Double"
              Return "double"
          End Select
          Return "other"
        End Function
        Function Run() As String
          Return Kind("a") & Kind(1) & Kind(2.5) & Kind("c"c)
        End Function
      End Module
      """);
    Assert.That(VbTestConverter.Run(cs, "M", "Run"), Is.EqualTo(expected), cs);
  }

  [Test]
  public void A_file_gets_every_namespace_its_comparisons_and_conversions_need() {
    var (cs, _) = VbTestConverter.Convert("""
      Module M
        Function Run() As String
          Dim q As New Queue({"6"})
          Dim o As Object = 1
          Dim n As Integer = q.Dequeue()
          Return If(o = 1 And n = 6, "six", "none")
        End Function
      End Module
      """);
    Assert.That(VbTestConverter.Run(cs, "M", "Run"), Is.EqualTo("six"), cs);
  }
}
