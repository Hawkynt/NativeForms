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
}
