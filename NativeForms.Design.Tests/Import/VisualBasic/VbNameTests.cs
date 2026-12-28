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
  public void Fields_constants_finalizers_and_conversions_work_as_in_Visual_Basic() {
    var (cs, _) = VbTestConverter.Convert("""
      Imports System.Threading
      Module Data1
        Public grid(,), line1(), big(,) As Integer
      End Module
      Class Node
        Public Vector As Integer() = {1, 2}
        Public Parent As Node
      End Class
      Class Tree
        Public Class Leaf
          Public Vector As Integer = 4
        End Class
        Public Function Total(items As List(Of Leaf)) As Integer
          Dim t = 0
          For Each leaf In items
            t += leaf.Vector
          Next
          Return t
        End Function
      End Class
      Class Scene
        Public ReadOnly Property Current As String
        Public Property Playing As Boolean = True
        Public Property Level As Integer
        Public Sub Go(name As String)
          _Current = name
          _Playing = Not _Playing
          Me._Level += 2
        End Sub
        Private _full As Integer = 5
        Public Property Full As Integer
          Get
            Return _full
          End Get
          Set(value As Integer)
            Static saved As Integer = Me._full
            Static calls As Integer
            calls += 1
            saved += calls
            _full = value + saved
          End Set
        End Property
      End Class
      Class Res
        Public Shared Count As Integer
        Protected Overrides Sub Finalize()
          Count += 1
          MyBase.Finalize()
        End Sub
      End Class
      Class Writer1
        Public Log As String = ""
        Sub Write(n As String, v As Object)
          Log &= "o" & n
        End Sub
        Sub Write(n As String, v As Decimal)
          Log &= "d" & v
        End Sub
        Sub Write(n As String, v As Single)
          Log &= "s" & v
        End Sub
      End Class
      Class Menu1
        Private _items As New Dictionary(Of String, Integer)
        Default Public Property Item(name As String) As Integer
          Get
            Return _items(name)
          End Get
          Set(value As Integer)
            _items(name) = value
          End Set
        End Property
        Public Function Twice(name As String) As Integer
          Item(name) = Me.Item(name) + 1
          Item(name) += 1
          Return Item(name) * 2
        End Function
      End Class
      Enum Piece
        Pawn = 1
        Queen = 5
      End Enum
      Module M
        Const Esc As String = ChrW(65) & "[35m"
        Const Mass As Double = 9.5 * 10 ^ 2
        Function Take(ByRef p As Integer) As Integer
          p += 1
          Return p * 10
        End Function
        Function Kind(Of T)(v As T) As String
          Return If(v Is Nothing, "none", "some")
        End Function
        Function Cast(Of T)(o As Object) As T
          Dim r As T
          r = o
          Return r
        End Function
        Function Run() As String
          Const Local As String = ChrW(66) & "x"
          Dim s = Esc & Mass & Local & ";"
          ReDim grid(1, 1), line1(2)
          grid(1, 0) = 3 : line1(2) = 4
          s &= grid(1, 0) & line1(2) & ";"
          Dim nodes As New List(Of Node) From {New Node}
          For Each node In nodes
            s &= node.Vector(1)
          Next
          s &= New Tree().Total(New List(Of Tree.Leaf) From {New Tree.Leaf, New Tree.Leaf}) & ";"
          Dim c As New Scene
          c.Go("intro")
          c.Full = 1
          c.Full = 2
          s &= c.Current & c.Playing & c.Level & "," & c.Full & ";"
          Dim w As New Writer1
          w.Write("a", 7)
          w.Write("b", "t")
          s &= w.Log & ";"
          s &= Take(Piece.Queen) & Kind(Of String)(Nothing) & Cast(Of Integer)(5) & ";"
          Dim d = New Double?(2.5), n As New Integer?(3), a As Integer?() = {1, Nothing}
          s &= d.Value & n.Value & a.Length & a(1).HasValue & ";"
          Dim p As Piece = "5", q As Piece? = 1, day As String = New Date(2020, 1, 2), text As String = "xy".ToCharArray()
          s &= p.ToString() & q.Value.ToString() & day & text & ";"
          Dim parts As Array = "k,v".Split(",")
          s &= parts(1).ToString.Trim & parts.Length & ";"
          Dim col As New Collection
          col.Add("first", "key")
          s &= col.Count & col("key") & col(1) & ";"
          Dim list As New ArrayList
          list.Add(1)
          s &= list.Count() & ";"
          Dim ptr As IntPtr = 12, num As Integer = ptr
          s &= num & ";"
          Dim menu As New Menu1
          menu("a") = 3
          menu.Item("a") += 1
          s &= menu.Twice("a") & menu.Item("a") & menu("a") & ";"
          Dim held As Object = {1, 2, 3}
          s &= UBound(held) & LBound(held)
          Return s
        End Function
      End Module
      """);
    Assert.That(VbTestConverter.Run(cs, "M", "Run"), Is.EqualTo("A[35m950Bx;34;28;introFalse2,10;d7ob;60none5;2.532False;QueenPawn01/02/2020xy;v2;1firstfirst;1;12;1266;20"), cs);
  }

  [Test]
  public void Two_Char_make_a_String_as_in_Visual_Basic() {
    var (cs, _) = VbTestConverter.Convert("""
      Class Box
        Public C As Char = "p"c
        Public S As String = "s"
        Public Property P As Char = "q"c
        Public O As Object = "o"c
      End Class
      Module M
        Function Pick() As Char
          Return "f"c
        End Function
        Function Join2(x As String, y As Object) As String
          Return x & y
        End Function
        Function Run() As String
          Dim a = "a"c, b As Char = "b"c, s = "x", b2 As New Box, n As Char? = "n"c, r = ""
          Dim cs = "hi".ToCharArray()
          r = a + b & "," & (a + b) & "," & (a & b) & "," & a + s & "," & s + a & "," & (a & s) & ";"
          Dim u = a + b, v = a & b, w As String = a + b + "c"c
          r &= u & v & w & u.Length & ";"
          s += a
          s &= b
          s += a + b
          s += b2.C + b2.P
          r &= s & ";"
          r &= b2.C + b2.C & b2.P + a & Pick() + Pick() & cs(0) + cs(1) & "hey"(0) + "hey"(1) & "hey".Chars(0) + "k"c & ";"
          b2.S += b2.C
          b2.S += "z"c
          r &= b2.S & ";" & b2.O + a & a + b2.O & (a & b2.O) & ";"
          r &= (a = b) & (a < b) & (a + b = "ab") & ("ab" = a + b) & ";"
          Dim t As String = Nothing
          t += a
          r &= t & (t & Nothing) & (ChrW(65) + ChrW(66)) & (Chr(67) + "d") & Convert.ToChar(70) + Convert.ToChar(71) & ";"
          For Each ch In "uv"
            r += ch + ch
          Next
          For Each ch As Char In "uv"
            r += ch
          Next
          r &= ";" & String.Concat(a + b, "!") & If(True, a + b, "no") & New List(Of String) From {a + b}(0).ToUpper()
          Const K As Char = "K"c
          r &= K + K & (K + "L"c)
          Dim x1 = 72, x2 = 73
          r &= ";" & Chr(x1) + Chr(x2) & (Chr(x1) + Chr(x2)) & ChrW(x1) + ChrW(x2) & (Chr(x1) & Chr(x2)) & (Chr(x1) + "z") & ("z" + Chr(x2)) & (Chr(x1) + Chr(x2)).Length
          Dim h As String = Chr(x1) + Chr(x2) + Chr(x1)
          h += Chr(x1) + Chr(x2)
          h &= Chr(x1)
          h += Chr(x2)
          r &= h & GetChar("abc", 2) + GetChar("abc", 3) & CChar("q") + CChar("r") & "ab".ToCharArray()(0) + "ab".First() & Char.ToUpper(a) + Char.ToUpper(b)
          r &= (Chr(x1) + Chr(x2) = "HI") & (UCase(a) + UCase(b)) & (n + a) & (n & a)
          Dim d As New Dictionary(Of Char, Char) From {{"a"c, "z"c}}
          r &= d("a"c) + d("a"c) & Join2(a + b, Chr(x1) + Chr(x2)) & (a + 1.ToString()) & AscW(a) + 1
          r &= ";" & (UCase(a) & 1) & (UCase(a) & UCase(b)) & UCase(s) & (LCase(b2.C) + 2.ToString()) & (LCase(b2.C) & b2.P & 3) & UCase(b2.S)
          Dim hold As Char = "h"c, up = UCase(hold) + LCase(hold)
          hold += "i"c
          r &= hold & up & (b2.C + "!"c + b2.P) & (Pick() & 5) & ("x"c & 2 + 3)
          Dim sel = From z In "ab" Select z + z
          r &= String.Join("|", sel) & String.Join("|", "ab".Select(Function(z) z + z))
          Return r
        End Function
      End Module
      """);
    Assert.That(VbTestConverter.Run(cs, "M", "Run"), Is.EqualTo("ab,ab,ab,ax,xa,ax;abababc2;xababpq;ppqaffhihehk;spz;oaaoao;FalseTrueTrueTrue;aaABCdFG;uuvvuv;ab!abABKKKL;HIHIHIHIHzzI2HIHHIHIbcqraaABTrueABnanazzabHIa198;A1ABXABABPQp2pq3SPZhHhp!qf5x5aa|bbaa|bb"), cs);
  }

  [Test]
  public void Labels_in_parentheses_and_methods_compared_with_Nothing_work_as_in_Visual_Basic() {
    var (cs, _) = VbTestConverter.Convert("""
      Module M
        Enum Script
          None = 0
          Simple = 2
          Classic = 4
        End Enum
        Function Pick(s As Script, n As Integer) As String
          Dim r As String = ""
          Select Case s
            Case (Script.Simple + Script.Classic) : r = "both"
            Case (Script.Simple) : r = "simple"
            Case Else : r = "none"
          End Select
          Select Case n
            Case (1 + 1), (3) : r &= "a"
            Case (4) To (6) : r &= "b"
            Case Is > (7 + 1) : r &= "c"
          End Select
          Return r
        End Function
        Function Run() As String
          Dim empty As New List(Of String), full As New List(Of String) From {"x"}
          Dim s As String = Pick(6, 2) & Pick(2, 5) & Pick(0, 9) & Pick(1, 7) & ";"
          If empty.FirstOrDefault Is Nothing Then s &= "none"
          If full.FirstOrDefault IsNot Nothing Then s &= "some"
          Return s
        End Function
      End Module
      """);
    Assert.That(VbTestConverter.Run(cs, "M", "Run"), Is.EqualTo("bothasimplebnonecnone;nonesome"), cs);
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

  [Test]
  public void A_member_named_like_its_type_is_renamed_where_the_project_names_it() {
    var (cs, report) = VbTestConverter.Convert("""
      Class Offset
        Public Property Offset As Integer
        Public Sub New(offset As Integer)
          Me.Offset = offset
        End Sub
      End Class
      Class Castle
        Public Function Castle(n As Integer) As Integer
          Return n + 1
        End Function
        Public Function Castle(n As String) As String
          Return n & "!"
        End Function
      End Class
      Module M
        Function Run() As String
          Dim o As New Offset(4), c As New Castle
          o.Offset += 1
          Return o.Offset & c.Castle(2) & c.Castle("a")
        End Function
      End Module
      """);
    Assert.That(VbTestConverter.Run(cs, "M", "Run"), Is.EqualTo("53a!"), cs);
    Assert.That(cs, Does.Contain("public int OffsetMember").And.Contain("public Offset(int offset)"));
    Assert.That(report.Items.Select(i => i.Item), Does.Contain("Offset.Offset").And.Contain("Castle.Castle"));
  }

  [Test]
  public void A_type_of_two_imports_is_the_one_of_the_files_own_import() {
    var (cs, _) = VbTestConverter.Convert("""
      Imports System.Threading
      Module M
        Private _timer As Timer
        Function Run() As String
          _timer = New Timer(Sub(x) x = Nothing, Nothing, -1, -1)
          _timer.Dispose()
          Return "done"
        End Function
      End Module
      """);
    Assert.That(cs, Does.Contain("using Timer = global::System.Threading.Timer;"));
    Assert.That(VbTestConverter.Run(cs, "M", "Run"), Is.EqualTo("done"), cs);
  }

  [Test]
  public void Code_an_If_switches_off_is_completed_too() {
    var (cs, _) = VbTestConverter.Convert("""
      Module M
        Function Run() As String
          Dim parts = "a?b".Split("?"c)
      #If VERBOSE Then
          Dim e As New Exception("x")
          Console.WriteLine("Failed: " & e.Message & parts(0).Length & e.Message.Split("?"c)(0))
      #End If
          Return parts(1)
        End Function
      End Module
      """);
    Assert.That(cs, Does.Not.Contain("__Vb").And.Contain("e.Message.Split('?')[0]"));
    Assert.That(VbTestConverter.Run(cs, "M", "Run"), Is.EqualTo("b"), cs);
  }
}
