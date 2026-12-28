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
}
