namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// Operators, <c>ByRef</c> arguments and <c>Select Case</c> labels with operands of different types. Every expected text
/// is what the same Visual Basic printed when compiled by <c>vbc</c> and run on the Visual Basic runtime (invariant culture).
/// </summary>
[TestFixture]
internal sealed class VbOperatorTests {
  [Test]
  public void Arithmetic_and_joining_convert_their_operands_as_in_Visual_Basic() {
    var (cs, _) = VbTestConverter.Convert("""
      Enum Level
        Low = 1
        High = 4
      End Enum
      Enum Tiny As Byte
        A = 7
      End Enum
      Class Cell
        Public Property Value As Object
        Public Tag As Object
      End Class
      Module M
        Function Get1() As Object
          Return 5
        End Function
        Function Run() As String
          Dim s = ""
          Dim o As Object = 5, d As Object = 2.5, t As Object = "7", n As Object = Nothing, b As Object = True, w As Object = New Date(2020, 1, 2)
          s &= o + 1 & "," & (o - 1) & "," & o * 2 & "," & o / 2 & "," & o \ 2 & "," & (o Mod 3) & "," & (o ^ 2) & ";"
          s &= d + o & "," & t + o & "," & t + "x" & "," & n + 3 & "," & b + 1 & "," & -d & "," & (Not o) & "," & (Not b) & ";"
          s &= (o And 4) & "," & (o Or 8) & "," & (o Xor 1) & "," & (o << 2) & "," & (o >> 1) & ";"
          s &= "[" & n & "|" & DBNull.Value & "|" & w & "|" & d & "|" & b & "]" & ";"
          Dim i As Integer = o + 1.6, x As Double = o * d, u As String = o & d, l As Long = o + 1
          s &= i & "," & x & "," & u & "," & l & ";"
          Dim c As New Cell With {.Value = 3, .Tag = Level.High}
          c.Value += 4
          c.Value *= 2
          c.Value &= "!"
          c.Tag = c.Tag + 1
          s &= c.Value & c.Tag & ";"
          Dim cnt As Object
          cnt += 1
          cnt = cnt + 1
          s &= cnt & ";"
          Dim e = Level.High, y = Tiny.A
          s &= e & "," & "L" & e & "," & y & e & "," & (e + 1) & "," & ("3" + e) & "," & e.ToString() & ";"
          Dim day = New Date(2021, 3, 4), noon = New Date(2021, 3, 4, 12, 0, 0)
          s &= "on " & day & " " & noon & ("at " + day) & ";"
          Dim text = "12", num = 5
          s &= text + num & "," & (num + text) & "," & (text - num) & "," & (text * "2") & "," & (text / 4) & "," & text \ 5 & "," & (text Mod 5) & "," & (text + "1") & ";"
          s &= (text = 12) & (text > 5) & (num < "20") & (12.5 >= text) & ("True" = True) & ("1/2/2020" = New Date(2020, 1, 2)) & ";"
          num += "3"
          num -= 1.4
          num *= 1.5D
          text += 5
          text &= 5
          s &= num & "," & text & ";"
          Dim ch = "a"c, p = "b"c
          s &= (ch & p) & "," & (ch + p) & "," & (ch + "c") & "," & ch & 1 & ";"
          Dim q = New Integer() {1, 2, 3}
          q(1) += 2
          q(2) &= 4
          s &= q(1) & "," & q(2) & ";"
          If o AndAlso b Then s &= "both;"
          If o - 5 OrElse "True" Then s &= "or;"
          If num = 5 = False Then s &= "neq;"
          Dim z = Get1() + Get1() - 3
          s &= z & "," & (1 + 2 & 3 + 4) & ";"
          s &= True + 1 & "," & (True = -1) & "," & (True And 6) & "," & ("6" And 3) & ";"
          Return s
        End Function
      End Module
      """);
    Assert.That(VbTestConverter.Run(cs, "M", "Run"), Is.EqualTo("6,4,10,2.5,2,2,25;7.5,12,7x,3,0,-2.5,-6,False;4,13,4,20,2;[||01/02/2020|2.5|True];7,12.5,52.5,6;14!5;2;4,L4,74,5,7,High;"
      + "on 03/04/2021 03/04/2021 12:00:00at 03/04/2021;17,17,7,24,3,2,2,121;TrueTrueTrueTrueTrueTrue;10,175;ab,ab,ac,a1;"
      + "4,34;both;or;neq;7,37;0,True,6,2;"), cs);
  }

  [Test]
  public void ByRef_arguments_are_copied_back_after_the_call() {
    var (cs, _) = VbTestConverter.Convert("""
      Class Box
        Private _t As String = "t"
        Public Reads As Integer
        Public Property Text As String
          Get
            Reads += 1
            Return _t
          End Get
          Set(value As String)
            _t = "<" & value & ">"
          End Set
        End Property
        Public Property Count As Integer
        Public ReadOnly Property Fixed As Integer
          Get
            Return 9
          End Get
        End Property
        Public Property Any As Object = 3
      End Class
      Module M
        Sub Add(ByRef s As String)
          s &= "!"
        End Sub
        Sub Two(ByRef a As Integer, ByRef b As Integer)
          a += 1
          b += 2
        End Sub
        Function Take(ByRef s As String) As Boolean
          s &= "?"
          Return s.Length < 9
        End Function
        Function Wide(ByRef l As Long) As Long
          l += 10
          Return l * 2
        End Function
        Sub D(ByRef v As Double)
          v += 1.6
        End Sub
        Function Run() As String
          Dim b As New Box, s = ""
          Add(b.Text)
          s &= b.Text & b.Reads & ";"
          Two(b.Count, b.Count)
          s &= b.Count & ";"
          If Take(b.Text) Then s &= "yes;" Else s &= "no;"
          While Take(b.Text)
            s &= "w"
          End While
          s &= b.Text & ";"
          Dim i = 5, sh As Short = 3
          Dim r = Wide(i)
          s &= i & "," & r & ";"
          r = Wide(sh)
          s &= sh & "," & r & "," & (Wide(i) + Wide(i)) & "," & i & ";"
          D(i)
          s &= i & ";"
          D(b.Fixed)
          D(b.Any)
          s &= b.Any & ";"
          For Each w In {"a", "b"}
            Add(w)
            s &= w
            w = "z"
            s &= w
          Next
          For Each n As Integer In {1, 2}
            D(n)
            n += 1
            s &= n
          Next
          Dim list As New List(Of String) From {"x", "y"}
          Add(list(1))
          s &= list(1) & ";"
          Dim f = Function(q As Box) Take(q.Text)
          s &= f(b) & b.Text & ";"
          With b
            Add(.Text)
            s &= .Text
          End With
          b.Count = 5
          b.Count = CInt(Wide(b.Count))
          s &= b.Count
          Dim ok = Integer.TryParse("77", b.Count)
          s &= ok & b.Count
          Return s
        End Function
      End Module
      """);
    Assert.That(VbTestConverter.Run(cs, "M", "Run"), Is.EqualTo("<t!>2;1;yes;w<<<<t!>?>?>?>;15,30;13,26,120,35;37;4.6;a!zb!z45y!;False<<<<<t!>?>?>?>?>;<<<<<<t!>?>?>?>?>!>30True77"), cs);
  }

  [Test]
  public void Select_Case_compares_with_labels_that_are_no_constants() {
    var (cs, _) = VbTestConverter.Convert("""
      Enum K
        A = 1
        B = 2
      End Enum
      Class Lim
        Public Shared Max As Integer = 10
        Public Low As Integer = 2
        Public Shared ReadOnly Name As String = "nm"
      End Class
      Module M
        Private _x As New Lim
        Function G(v As Integer) As String
          Select Case v
            Case Lim.Max
              Return "max"
            Case _x.Low, 3
              Return "low"
            Case _x.Low To Lim.Max
              Return "mid"
            Case 1, 1
              Return "one"
            Case 1
              Return "dup"
            Case "77"
              Return "s77"
            Case Is > Lim.Max
              Return "big"
            Case Else
              Return "none"
          End Select
        End Function
        Function H(v As String) As String
          Select Case v
            Case Lim.Name
              Return "name"
            Case 5
              Return "five"
            Case "a"c
              Return "char"
            Case "x", String.Empty
              Return "x"
          End Select
          Return "-"
        End Function
        Function E(v As K) As String
          Select Case v
            Case 1
              Return "A"
            Case K.B, 7
              Return "B7"
          End Select
          Return "?"
        End Function
        Function C(v As Char) As String
          Select Case v
            Case "a", "b"
              Return "ab"
            Case "0" To "9"
              Return "digit"
          End Select
          Return "?"
        End Function
        Function Run() As String
          Dim s = ""
          For Each v In {10, 2, 3, 5, 1, 77, 99, 0}
            s &= G(v) & ","
          Next
          For Each v In {"nm", "5", "a", "x", "", "q"}
            s &= H(v) & ","
          Next
          s &= E(K.A) & E(K.B) & E(CType(7, K)) & E(CType(9, K)) & C("a"c) & C("7"c) & C("z"c)
          Return s
        End Function
      End Module
      """);
    Assert.That(VbTestConverter.Run(cs, "M", "Run"), Is.EqualTo("max,low,low,mid,one,s77,big,none,name,five,char,x,x,-,AB7B7?abdigit?"), cs);
  }

  [Test]
  public void Select_Case_labels_convert_to_the_type_of_the_selector() {
    var (cs, _) = VbTestConverter.Convert("""
      Module M
        Function T(f As Func(Of String)) As String
          Try
            Return f()
          Catch e As Exception
            Return e.GetType().Name
          End Try
        End Function
        Function A(v As String, n As Integer) As String
          Select Case v
            Case n
              Return "eq"
          End Select
          Return "ne"
        End Function
        Function B(v As String, n As Integer) As String
          Select Case v
            Case Is > n
              Return "gt"
          End Select
          Return "le"
        End Function
        Function C(v As String) As String
          Select Case v
            Case 5
              Return "5"
            Case 7 To 8
              Return "78"
          End Select
          Return "?"
        End Function
        Function D(v As Integer) As String
          Select Case v
            Case 2.6
              Return "2.6"
            Case "4"
              Return "4"
          End Select
          Return "?"
        End Function
        Function E(v As Boolean) As String
          Select Case v
            Case 1
              Return "1"
            Case "False"
              Return "F"
          End Select
          Return "?"
        End Function
        Function Run() As String
          Dim s = T(Function() A("5", 5)) & T(Function() A("05", 5)) & T(Function() A("a", 5)) & ";"
          s &= T(Function() B("5", 4)) & T(Function() B("10", 9)) & T(Function() B("a", 5)) & ";"
          s &= T(Function() C("5")) & T(Function() C("7")) & T(Function() C("75")) & T(Function() C("a")) & T(Function() C("05")) & ";"
          s &= D(3) & D(2) & D(4) & E(True) & E(False)
          Return s
        End Function
      End Module
      """);
    Assert.That(VbTestConverter.Run(cs, "M", "Run"), Is.EqualTo("eqnene;gtlegt;57878??;2.6?41F"), cs);
  }

  [Test]
  public void Joining_to_a_member_of_an_unknown_type_stays_a_compound_assignment() {
    var (cs, _) = VbTestConverter.Convert("""
      Class Form1
        Private box As Vendor.TextBox
        Private Sub Run(name As String, count As Integer)
          box.Text &= name
          box.Text &= count
          box.Text &= name & count
          box.Text &= box.Caption
          name &= box.Text
        End Sub
      End Class
      """);
    Assert.Multiple(() => {
      Assert.That(cs, Does.Not.Contain("__Vb").And.Not.Contain("string.Concat"));
      Assert.That(cs, Does.Contain("box.Text += name;"));
      Assert.That(cs, Does.Contain("box.Text += count;"));
      Assert.That(cs, Does.Contain("box.Text += name + count;"));
      Assert.That(cs, Does.Contain("box.Text += box.Caption;"));
      Assert.That(cs, Does.Contain("name += box.Text;"));
    });
  }
}
