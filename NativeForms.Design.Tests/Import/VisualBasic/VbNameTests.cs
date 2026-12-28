namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// How names, calls, initializers and default properties resolve. Every expected text is what the same Visual Basic
/// printed when compiled by <c>vbc</c> and run on the Visual Basic runtime (invariant culture).
/// </summary>
[TestFixture]
internal sealed class VbNameTests {
  [Test]
  public void Names_and_optional_arguments_resolve_as_in_Visual_Basic() {
    var (cs, _) = VbTestConverter.Convert("""
      Module Enums
        Public Enum Shade
          Dark = 1
          Light
        End Enum
        Public Class Pen
          Public Enum Style
            Thin = 7
          End Enum
          Public Shared Function Name() As String
            Return "pen"
          End Function
        End Class
        Private Function Near(a As Integer) As String
          Return "private"
        End Function
        Friend Function Own() As Shade
          Return Shade.Dark
        End Function
      End Module
      Module Other
        Function Near(a As Integer) As String
          Return "public"
        End Function
      End Module
      Module game
        Sub Game()
        End Sub
        Function Items(i As Integer) As Integer
          Return i * 2
        End Function
      End Module
      Class Base1
        Public Property Context As String
        Public Sub New(context As String)
          Me.Context = context & "!"
        End Sub
      End Class
      Class Derived1
        Inherits Base1
        Public Event Changed(text As String)
        Public Sub New(CONTEXT As String)
          MyBase.New(context)
        End Sub
        Public Function HasHandlers() As Boolean
          Return Not (Me.ChangedEvent Is Nothing) AndAlso ChangedEvent IsNot Nothing
        End Function
      End Class
      Module M
        Function Fill(ByRef a As Integer, Optional b As Integer = 3, Optional ByRef c As Integer = 4, Optional d As String = "d") As String
          a += b
          c += 1
          Return a & "/" & b & "/" & c & "/" & d
        End Function
        Function Flag(b As Boolean) As String
          Return b.ToString()
        End Function
        Private _done As String = ""
        Sub Work()
          _done = "worked"
        End Sub
        Function Label(t As TypeCode) As String
          Const k As Integer = 100
          Select Case CInt(t) + k
            Case TypeCode.Int32 + 100
              Return "int"
            Case TypeCode.Boolean + k, TypeCode.Char * 1 + k
              Return "bool"
          End Select
          Return "-"
        End Function
        Class Item
          Public Name As String = "i"
          Function Full() As String
            Return Show(Me)
          End Function
        End Class
        Function Show(ByRef o As Item) As String
          o = New Item With {.Name = "x"}
          Return o.Name
        End Function
        Function Run() As String
          Dim c As Shade = Shade.Light, p As New Pen, y = Pen.Style.Thin
          Dim s = c.ToString() & Pen.Name() & y.ToString() & CInt(Own()) & ";"
          s &= Near(1) & Game.Items(4) & ";"
          Dim d As New Derived1("c")
          s &= d.Context & d.HasHandlers()
          AddHandler d.Changed, Sub(z) s &= z
          s &= d.HasHandlers() & ";"
          Dim map As New Dictionary(Of String, String()) From {{"a", {"x", "y"}}, {"b", {}}}
          Dim nums As New List(Of Double) From {1, 2.5, "3"}
          Dim texts As New List(Of String) From {1, "b", "c"c}
          s &= map("a")(1) & map("a").Length & map("b").Length & nums(2) / 2 & String.Join("|", texts) & ";"
          Dim mixed = {1, "a", True}
          s &= mixed.Length & mixed(1) & ";"
          s &= "hello".Chars(1) & s.Chars(0) & New System.Text.StringBuilder("xyz").Chars(2) & ";"
          Dim n = 1, k = 10
          s &= Fill(n) & "," & Fill(n, , k) & "," & Fill(n, d:="q") & "," & Fill(n, 5, k, "z") & k & ";"
          Dim i = 2, f As Boolean = i, g As Boolean = c
          s &= f & g & Flag(i - 2) & CBool(i) & ";"
          If i Then s &= "if"
          s &= Math.Floor(i - 1) / 4 & "," & Math.Round(i / 4) & "," & Math.Floor(i / 4) & ";"
          Dim t As New System.Threading.Thread(AddressOf Work)
          t.Start()
          t.Join()
          s &= _done & Label(TypeCode.Int32) & Label(TypeCode.Char) & Label(TypeCode.Byte)
          Dim it As New Item
          s &= it.Full() & it.Name
          Dim bag As Object = 3.5
          Dim list As New List(Of String)
          list.Add(i + 1.5)
          s &= list(0)
          Return s
        End Function
      End Module
      """);
    Assert.That(VbTestConverter.Run(cs, "M", "Run"), Is.EqualTo("LightpenThin1;public8;c!FalseTrue;y201.51|b|c;3a;eLz;4/3/5/d,7/3/11/d,10/3/5/q,15/5/12/z12;TrueTrueFalseTrue;if0.25,0,0;workedintbool-xi3.5"), cs);
  }

  [Test]
  public void Objects_index_events_relax_and_initializers_read_the_instance_as_in_Visual_Basic() {
    var (cs, _) = VbTestConverter.Convert("""
      Imports System.Threading.Tasks
      Class Source1
        Public Event Tick As EventHandler
        Public Event Pressed(sender As Object, e As KeyEventArgs)
        Sub Fire()
          RaiseEvent Tick(Me, EventArgs.Empty)
          RaiseEvent Pressed("s", New KeyEventArgs(Keys.A))
        End Sub
      End Class
      Enum Keys
        A = 65
      End Enum
      Class KeyEventArgs
        Inherits EventArgs
        Public KeyCode As Keys
        Sub New(k As Keys)
          KeyCode = k
        End Sub
      End Class
      Class Grid1
        Private _width As Integer = 3
        Private _cells(_width, 1) As Integer
        Private ReadOnly _action As Action = AddressOf Bump
        Public Total As Integer = _width * 2
        Public Count As Integer
        Sub Bump()
          Count += _cells.Length
        End Sub
        Sub Go()
          _action()
          _action.Invoke()
        End Sub
      End Class
      Module M
        Public stack = New Integer(,) {{1, 2}, {3, 4}}
        Public days = New Dictionary(Of String, String) From {{"a", "x"}}
        Private _log As String = ""
        <System.Runtime.CompilerServices.Extension>
        Function Twice(ByRef t As String) As String
          Return t & t
        End Function
        Sub OnTick(sender As Source1, e As Object)
          _log &= "tick" & (sender IsNot Nothing)
        End Sub
        Sub OnPressed(sender As String, e As EventArgs)
          _log &= sender & DirectCast(e, KeyEventArgs).KeyCode.ToString
        End Sub
        Async Function Slow() As Task
          Await Task.Yield()
          _log &= "slow"
        End Function
        Async Function SlowValue(n As Integer) As Task(Of Integer)
          Await Task.Yield()
          If n > 3 Then Return "7"
          _log &= "v"
        End Function
        Function Pick(a As String, b As String) As String
          Return a & b
        End Function
        Function Pick(a As Char, b As Char) As String
          Return "char"
        End Function
        Function Boxed(items As Object()) As Integer
          Return items.Length
        End Function
        Function Run() As String
          Dim s = "", o As Object = {10, 20, 30}, t As Object = "text", l As Object = New List(Of Integer) From {4, 5}
          s &= stack(1, 0) & stack(0, 1) + 1 & days("a") & o(2) & t(1) & l(0) & ";"
          stack(1, 1) = "9"
          stack(0, 0) += 5
          o(0) = 2.6
          o(1) *= 2
          l(1) = 8
          days("b") = 3
          s &= stack(1, 1) & stack(0, 0) & o(0) & o(1) & l(1) & days("b") & (o(2) = 30) & ";"
          If o(1) > 39 Then s &= "gt;"
          Dim src As New Source1
          AddHandler src.Tick, AddressOf OnTick
          AddHandler src.Pressed, AddressOf OnPressed
          src.Fire()
          s &= _log & ";"
          Dim g As New Grid1
          g.Go()
          s &= g.Total & "," & g.Count & ";"
          _log = ""
          Slow().Wait()
          s &= SlowValue(5).Result & SlowValue(1).Result & _log & ";"
          s &= Pick("ab", 5.5) & Pick("a"c, "b"c) & "ab".Twice & ";"
          Dim n As String = Nothing, i = 5
          s &= If(n, DBNull.Value).ToString & "|" & (If(n, DBNull.Value) Is DBNull.Value) & IsNothing(i) & (Not IsNothing(i)) & ";"
          s &= -(i = 5) & "," & 3 - -(i > 7) & ";"
          s &= Boxed({"a", 1, Nothing}) & Boxed({New Grid1, New Source1}) & ";"
          s &= If(i > 3, i.ToString, "none") & i.ToString.Length & "Ab".ToUpper & "Ab".ToLower.Length & ";"
          Dim c As Char = Nothing
          c = Nothing
          s &= AscW(c)
          Return s
        End Function
      End Module
      """);
    Assert.That(VbTestConverter.Run(cs, "M", "Run"), Is.EqualTo("33x30e4;9634083True;gt;tickTruesA;6,16;70slowv;ab5.5charabab;|TrueFalseTrue;1,3;32;51AB2;0"), cs);
  }

  [Test]
  public void A_value_per_thread_is_a_ThreadLocal() {
    var (cs, _) = VbTestConverter.Convert("""
      Module M
        Class Holder
          Public Count As Integer
        End Class
        Private ReadOnly _holders As New MyProject.ThreadSafeObjectProvider(Of Holder)
        Function Run() As String
          _holders.GetInstance.Count += 2
          Return _holders.GetInstance.Count
        End Function
      End Module
      """);
    Assert.That(cs, Does.Contain("ThreadLocal<Holder>").And.Contain("_holders.Value.Count += 2"));
    Assert.That(VbTestConverter.Run(cs, "M", "Run"), Is.EqualTo("2"), cs);
  }
}
