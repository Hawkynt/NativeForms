namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// Tuple types and tuple literals. The expected text is what the same Visual Basic printed when compiled by <c>vbc</c>
/// and run on the Visual Basic runtime (invariant culture).
/// </summary>
[TestFixture]
internal sealed class VbTupleTests {
  [Test]
  public void Tuples_convert_wherever_a_type_or_a_value_stands() {
    var (cs, report) = VbTestConverter.Convert("""
      Enum Side
        Left
        Right
      End Enum
      Class Board
        Private Shared ReadOnly Map As (Bit As ULong, Symbol As Char)() = {
          (1UL, "P"c),
          (2UL, "N"c)}
        Private _client As (X As Integer, Y As Integer)?
        Public Property Current As (Name As String, Side As Side) = ("start", Side.Right)
        Public ReadOnly Property Items As New List(Of (String, Integer))
        Public Function Size(scale As Integer) As (Width As Integer, Height As Integer)
          If scale = 0 Then Return Nothing
          Return (640 * scale, 480 * scale)
        End Function
        Public Function Client() As (X As Integer, Y As Integer)?
          If _client Is Nothing Then
            _client = (3, 4)
            Return Nothing
          End If
          Return _client
        End Function
        Public Function Find(symbol As Char) As ULong
          For Each entry In Map
            If entry.symbol = symbol Then Return entry.Bit
          Next
          Return 0
        End Function
        Public Shared Function Sum(points As (X As Double, Y As Double)(), Optional extra As (Double, Double) = Nothing) As Double
          Return points.Sum(Function(p) p.X * p.Y) + extra.Item1
        End Function
        Public Sub Swap(ByRef pair As (A As Integer, B As Integer))
          pair = (pair.B, pair.A)
        End Sub
      End Class
      Module M
        Function Run() As String
          Dim s = "", b As New Board
          Dim size = b.Size(2)
          s &= size.Width & "x" & size.height & "," & b.Size(0).Width & ";"
          s &= b.Client().HasValue & b.Client().Value.Y & ";"
          s &= b.Find("N"c) & b.Find("Q"c) & b.Current.Name & b.Current.Side.ToString() & ";"
          b.Items.Add(("a", 1))
          b.Items.Add((
            "b",
            2
          ))
          For Each item As (String, Integer) In b.Items
            s &= item.Item1 & item.Item2
          Next
          Dim x = 5, name = "n"
          Dim t = (x, name, Total:=x * 2, "last")
          t.x += 1
          s &= ";" & t.x & t.name & t.Total & t.Item4 & t.ToString() & ";"
          Dim pts(1) As (X As Double, Y As Double)
          pts(0) = (1.5, 2)
          pts(1).X = 3
          pts(1).Y = 4
          s &= Board.Sum(pts) & Board.Sum({(1.0, 2.0), (3.0, 4.0)}, (0.5, 0)) & ";"
          Dim stack As New Stack(Of (Node As Integer, Path As List(Of String)))
          stack.Push((7, New List(Of String) From {"r"}))
          Dim top = stack.Pop()
          s &= top.Node & top.Path(0) & ";"
          Dim both As (A As Integer, B As Integer) = (1, 2)
          b.Swap(both)
          s &= both.A & both.B & ";"
          Dim nested As ((Integer, Integer), Kind As String) = ((1, 2), Nothing)
          s &= nested.Item1.Item2 & (nested.Kind Is Nothing) & ";"
          Dim d As New Dictionary(Of (Integer, Integer), String) From {{(1, 2), "one-two"}}
          s &= d((1, 2)) & d.ContainsKey((2, 1)) & ";"
          s &= String.Join(",", From p In b.Items Select r = (p.Item2, p.Item1) Where r.Item1 > 1 Select r.Item2) & ";"
          s &= String.Join(",", {3, 1, 2}.Select(Function(i) (Value:=i, Square:=i * i)).OrderBy(Function(p) p.Value).Select(Function(p) p.Square)) & ";"
          Dim wide As (Long, Single) = (1, 2)
          s &= wide.Item1.GetType().Name & wide.Item2.GetType().Name & (x) & (x + 1) * 2 & ";"
          Return s
        End Function
      End Module
      """);
    Assert.Multiple(() => {
      Assert.That(VbTestConverter.Run(cs, "M", "Run"), Is.EqualTo("1280x960,0;False4;20startRight;a1b2;6n10last(6, n, 10, last);1514.5;7r;21;2True;one-twoFalse;b;1,4,9;Int64Single512;"), cs);
      Assert.That(cs, Does.Contain("private (int X, int Y)? _client;"));
      Assert.That(report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty);
    });
  }

  [Test]
  public void Values_take_the_types_of_the_tuple_they_are_put_in() {
    var (cs, _) = VbTestConverter.Convert("""
      Module M
        Sub Test(half As Double, text As String)
          Dim a As (Whole As Integer, Items As Dictionary(Of String, Integer), Letter As Char)? = (half, Nothing, "c")
          Dim b As (Decimal, (Integer, String)) = (1.5, (text, 7))
        End Sub
      End Module
      """);
    Assert.Multiple(() => {
      Assert.That(cs, Does.Contain("a = ((int)Math.Round(half), default, 'c');"));
      Assert.That(cs, Does.Contain("b = (1.5m, (Conversions.ToInteger(text), 7.ToString()));"));
    });
    VbTestConverter.AssertCompiles(cs);
  }

  [Test]
  public void A_tuple_declared_without_a_value_starts_with_its_defaults() {
    var (cs, _) = VbTestConverter.Convert("""
      Module M
        Function Run() As String
          Dim a, b As (Kind As String, Value As Double)
          If b.Kind Is Nothing Then a.Value = 2
          Return a.Value & b.Value & a.Kind
        End Function
      End Module
      """);
    Assert.That(VbTestConverter.Run(cs, "M", "Run"), Is.EqualTo("20"), cs);
  }
}
