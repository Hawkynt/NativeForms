namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// Members called on an <c>Object</c>, which Visual Basic binds at run time. Every expected text is what the same Visual
/// Basic printed when compiled by <c>vbc</c> and run on the Visual Basic runtime (invariant culture).
/// </summary>
[TestFixture]
internal sealed class VbLateMemberTests {
  [Test]
  public void Members_bind_as_at_run_time() {
    var (cs, report) = VbTestConverter.Convert("""
      Class Shape
        Public Property Name As String = "shape"
        Public Count As Integer = 2
        Public Overridable Function Area(f As Double) As Double
          Return f
        End Function
        Public Sub Grow()
          Count += 1
        End Sub
        Friend Property Hidden As String = "h"
      End Class
      Class Circle
        Inherits Shape
        Public R As Double = 2
        Public Overrides Function Area(f As Double) As Double
          Return R * R * f
        End Function
      End Class
      Class Person
        Public Property Name As String = "person"
        Public Property Age As Integer = 7
        Public Sub Say(n As Integer)
          Name &= n
        End Sub
        Public Shared Function Kind() As String
          Return "kind"
        End Function
      End Class
      Structure Spot
        Public X As Integer
        Public Sub Move()
          X += 10
        End Sub
      End Structure
      Class Store
        Private _any
        Public Tag As Object
        Public Event Changed(sender As Object, e As EventArgs)
        Public Sub Fire()
          RaiseEvent Changed(Me, EventArgs.Empty)
        End Sub
        Public Function Use() As String
          _any = New Circle()
          _any.Grow()
          _any.r = 3
          Return _any.Count & _any.area(2) & _any.name
        End Function
      End Class
      Module M
        Dim log As String = ""
        Sub Handler(sender As Object, e As EventArgs) 
          sender.Tag = "t"
          log &= sender.tag & ";"
        End Sub
        Function Show(o As Object) As String
          Return o.Name
        End Function
        Sub Rename(o As Object, n As Object)
          o.Name = n
          o.Name &= "+"
        End Sub
        Function Pick(i As Integer) As Object
          If i = 0 Then Return New Circle()
          Return New Person()
        End Function
        Function Run() As String
          Dim r = ""
          Dim st As New Store()
          AddHandler st.Changed, AddressOf Handler
          st.Fire()
          r &= log & st.Use() & ";"
          Dim c As New Circle, p As New Person
          r &= Show(c) & Show(p) & ";"
          Rename(c, 5)
          Rename(p, "x")
          r &= Show(c) & Show(p) & ";"
          Dim x
          x = New Person
          x.Say("3")
          x.say(2.5)
          r &= x.Name & x.Kind() & x.Kind & (x.Age + 1) & ";"
          x.Age = "12"
          x.Age += 2
          r &= x.age & ";"
          Dim list As New ArrayList
          list.Add(New Circle)
          list.Add(New Person)
          For Each it In list
            r &= it.Name & ","
          Next
          For Each it As Object In New Circle() {c, New Circle()}
            r &= it.Count & ","
          Next
          r &= Pick(0).Name & Pick(1).Name & ";"
          Dim s As Object = New Spot()
          s.X = 4
          s.Move()
          r &= s.X & ";"
          Dim t As Object = "hello"
          r &= t.Length & t.Substring(1, 2) & t.ToUpper & ";"
          Dim d As Object = 3.14159

          Dim n As Object = Nothing
          Try
            r &= n.Name
          Catch e As Exception
            r &= e.GetType().Name & ";"
          End Try
          Dim q As Object = Pick(1)
          Dim w = q.Age
          w = "text"
          r &= w & ";"
          Try
            q = Pick(0)
            r &= q.Age
          Catch e As MissingMemberException
            r &= e.Message & ";"
          End Try
          Dim arr() = {1, 2, 3}
          Dim oa As Object = arr
          r &= oa.Length & ";"
          With Pick(0)
            .Count = 9
            r &= .Count & .Area(1) & ";"
          End With
          Return r
        End Function
      End Module
      """);

    VbTestConverter.AssertCompiles(cs);
    Assert.That(VbTestConverter.Run(cs, "M", "Run"), Is.EqualTo("t;318shape;shapeperson;5+x+;person32kindkind8;14;shape,person,2,2,shapeperson;14;5elHELLO;NullReferenceException;text;Public member 'Age' on type 'Circle' not found.;3;94;"));
    Assert.That(report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty);
  }

  [Test]
  public void Properties_overloads_and_collections_bind_as_at_run_time() {
    var (cs, report) = VbTestConverter.Convert("""
      Enum Level
        Low = 1
        High = 4
      End Enum
      Class Cell
        Public Property Value As Object = 5
        Public Property Text As String = "c"
        Public Level As Level = Level.Low
      End Class
      Class Sheet
        Private _cells As New Dictionary(Of String, Cell)
        Public Names() As String = {"a", "b", "c"}
        Public ReadOnly Property Cells(r As Integer, c As Integer) As Cell
          Get
            If Not _cells.ContainsKey(r & "," & c) Then _cells(r & "," & c) = New Cell()
            Return _cells(r & "," & c)
          End Get
        End Property
        Default Public Property Item(key As String) As Object
          Get
            Return "item " & key
          End Get
          Set(value As Object)
            _last = key & "=" & value
          End Set
        End Property
        Private _last As String = ""
        Public Property Pairs(n As Integer, s As String) As String
          Get
            Return _last & n & s
          End Get
          Set(value As String)
            _last = value & "!"
          End Set
        End Property
        Public Function Last() As String
          Return _last
        End Function
        Public Function Row(Optional n As Integer = 3, Optional s As String = "r") As String
          Return s & n
        End Function
        Public Function Sum(ParamArray n() As Integer) As Integer
          Return n.Sum()
        End Function
        Public Sub Twice(ByRef n As Integer)
          n *= 2
        End Sub
        Public Function Over(n As Integer) As String
          Return "int"
        End Function
        Public Function Over(n As String) As String
          Return "text"
        End Function
      End Class
      Class Knob
        Public Property Text As String = "knob"
        Public Property Left As Integer = 10
        Public Property Tag As Object
        Public Event Click(sender As Object, e As EventArgs)
        Public Sub Press()
          RaiseEvent Click(Me, EventArgs.Empty)
        End Sub
      End Class
      Class BigKnob
        Inherits Knob
        Public Shadows Property Left As String = "far"
      End Class
      Class Board
        Public WithEvents A As New Knob
        Public WithEvents B As New BigKnob
        Public Log As String = ""
        Private Sub Any_Click(sender As Object, e As EventArgs) Handles A.Click, B.Click
          Log &= sender.Text & sender.Left & ";"
          sender.Text = "!" & sender.text
          sender.Left &= 1
          Log &= sender.Text & sender.Left & ";"
        End Sub
        Private Sub B_Click(sender As Object, e As EventArgs) Handles B.Click
          Log &= "B" & sender.Left & ";"
        End Sub
      End Class
      Module M
        Private items As New Collection
        Private queue As New Queue
        Function Make(kind As String) As Object
          Select Case kind
            Case "sheet" : Return New Sheet
            Case "knob" : Return New Knob
          End Select
          Return Nothing
        End Function
        Function Run() As String
          Dim r = ""
          Dim b As New Board
          b.A.Press()
          b.B.Press()
          r &= b.Log & "|"
          Dim sh As Object = Make("sheet")
          sh.Cells(1, 2).Value = 7
          sh.Cells(1, 2).Value += 3
          sh.Cells(1, 2).Text = 12.5
          r &= sh.Cells(1, 2).Value & sh.Cells(1, 2).Text & sh.cells(3, 3).value & "|"
          r &= sh.Names(1) & sh.Names.Length & "|"
          r &= sh.Row & sh.Row(5) & sh.Row(5, "q") & sh.Sum(1, 2, "3") & "|"
          sh.Names(1) = "z"
          r &= sh.Names(1) & "|"
          r &= sh("k") & sh.Item("m") & "|"
          sh("k") = 4
          r &= sh.Last() & "|"
          Dim n As Integer = 4
          sh.Twice(n)
          r &= n & "|"
          r &= sh.Over(5) & sh.Over("5") & "|"
          sh.Cells(1, 2).Level = 4
          r &= sh.Cells(1, 2).Level & sh.Cells(1, 2).Level.ToString() & "|"
          items.Add(New Knob)
          items.Add(New BigKnob)
          For Each k In items
            r &= k.Text & k.Left & ","
          Next
          r &= items(1).Text & items(2).Left & "|"
          queue.Enqueue(New Cell)
          r &= queue.Peek().Text & queue.Dequeue().Value & "|"
          Dim kn As New Knob
          kn.Tag = New Cell
          r &= kn.Tag.Text & "|"
          kn.Tag.Text = "deep"
          r &= CType(kn.Tag, Cell).Text & "|"
          Dim pick = If(n > 3, CObj(New Knob), New Cell)
          r &= pick.Text & "|"
          Dim days As Object = #1/2/2020#
          r &= days.Year & days.AddDays(1).Day & "|"
          Dim list As Object = New List(Of String) From {"x", "yy"}
          r &= list.Count & list(1).Length & "|"
          sh.Pairs(1, "p") = 8
          r &= sh.Pairs(1, "p") & "|"
          Dim big As Object = New Knob
          big.Left = 2000000000
          r &= (big.Left - 1) & "|"
          Dim s2 As String = big.Left
          Dim t2 As Integer = kn.Tag.Value
          r &= s2 & t2 & "|"
          If big.Left > 5 AndAlso big.Text = "knob" Then r &= "yes|"
          Dim f = Function(o As Object) o.Text
          r &= f(kn) & f(New Cell) & "|"
          Dim sb As Object = New System.Text.StringBuilder()
          sb.Append("a").Append(5)
          r &= sb.ToString() & sb.Length & "|"
          Return r
        End Function
      End Module
      """);

    VbTestConverter.AssertCompiles(cs);
    Assert.That(VbTestConverter.Run(cs, "M", "Run"), Is.EqualTo("knob10;!knob101;knobfar;!knobfar1;Bfar1;|1012.55|b3|r3r5q56|z|item kitem m|k=4|8|inttext|4High|knob10,knobfar,knobfar|c5|c|deep|knob|20203|22|8!1p|1999999999|20000000005|yes|knobc|a52|"));
    Assert.That(report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty);
  }

  [Test]
  public void The_sender_of_a_handler_has_the_type_of_the_controls_it_handles() {
    var (cs, report) = VbTestConverter.Convert("""
      Public Class Form1
        Inherits Form
        Friend WithEvents Ok As New Button
        Friend WithEvents Cancel As New Button
        Friend WithEvents Name1 As New TextBox
        Friend WithEvents Open As New ToolStripMenuItem
        Private Sub Both(sender As Object, e As EventArgs) Handles Ok.Click, Cancel.Click
          sender.Left = "5"
          sender.DialogResult = DialogResult.OK
        End Sub
        Private Sub Mixed(sender As Object, e As EventArgs) Handles Ok.Enter, Name1.Enter
          sender.BackColor = Color.Red
        End Sub
        Private Sub Any(sender As Object, e As EventArgs) Handles Cancel.Click, Open.Click
          Me.Text = sender.Text
          sender.Enabled = False
        End Sub
        Private Sub Closing1(sender As Object, e As FormClosingEventArgs) Handles Me.FormClosing
          sender.Text = "bye"
        End Sub
      End Class
      """);

    VbTestConverter.AssertCompiles(cs);
    Assert.Multiple(() => {
      Assert.That(cs, Does.Contain("((Button)sender).Left = Conversions.ToInteger(\"5\");"));
      Assert.That(cs, Does.Contain("((Button)sender).DialogResult = DialogResult.OK;"));
      Assert.That(cs, Does.Contain("((Control)sender).BackColor = Color.Red;"));
      Assert.That(cs, Does.Contain("this.Text = Conversions.ToString(LateMembers.Text(sender));"));
      Assert.That(cs, Does.Contain("LateMembers.SetEnabled(sender, false);"));
      Assert.That(cs, Does.Contain("((Form1)sender).Text = \"bye\";"));
      Assert.That(report.Items.Where(i => i.Item.StartsWith("Late binding", StringComparison.Ordinal)).Select(i => i.Outcome), Is.All.EqualTo(MigrationOutcome.Adjusted));
    });
  }

  [Test]
  public void An_untyped_local_or_private_field_is_declared_with_the_type_it_holds() {
    var (cs, report) = VbTestConverter.Convert("""
      Class Shape
        Public Name As String = "shape"
      End Class
      Class Circle
        Inherits Shape
      End Class
      Class Other
        Public Name As String = "other"
      End Class
      Class Holder
        Private current
        Private item As Object = New Circle
        Private mixed As Object = New Shape
        Friend seen As Object = New Shape
        Private Sub Fill(ByRef target As Object)
          target = New Other
        End Sub
        Public Function Run() As String
          Dim found
          found = New Shape
          Dim typed As Object = New Circle
          Dim either As Object = New Shape
          Dim handed As Object = New Shape
          current = New Shape
          current = Nothing
          current = New Circle
          Dim text = found.Name & typed.Name & current.Name & item.Name & either.Name & mixed.Name & seen.Name
          either = New Other
          mixed = New Other
          Fill(handed)
          Return text & ";" & either.Name & mixed.Name & handed.Name
        End Function
      End Class
      Module M
        Function Run() As String
          Return New Holder().Run()
        End Function
      End Module
      """);

    Assert.Multiple(() => {
      Assert.That(cs, Does.Match(@"\bShape found\b"), "a local without a type");
      Assert.That(cs, Does.Match(@"\bCircle typed\b"), "a local As Object");
      Assert.That(cs, Does.Match(@"private Shape current\b"), "a field without a type; the values share a base type");
      Assert.That(cs, Does.Match(@"private Circle item\b"), "a field As Object");
      Assert.That(cs, Does.Match(@"\bobject either\b"), "two types");
      Assert.That(cs, Does.Match(@"private object mixed\b"), "two types");
      Assert.That(cs, Does.Match(@"\bobject handed\b"), "a call stores in it by reference");
      Assert.That(cs, Does.Match(@"internal object seen\b"), "other classes can store in it");
      Assert.That(cs, Does.Contain("found.Name").And.Contain("typed.Name").And.Contain("current.Name").And.Contain("item.Name"), "no cast where the type is declared");
      Assert.That(report.Items.Where(i => i.Detail.Contains("declared with this type")).Select(i => i.Item),
        Is.EquivalentTo(new[] { "found", "typed", "current", "item" }.Select(n => "Late binding: " + n)));
    });
    Assert.That(VbTestConverter.Run(cs, "M", "Run"), Is.EqualTo("shapeshapeshapeshapeshapeshapeshape;otherotherother"), cs);
  }

  [Test]
  public void What_stays_undecided_is_reported_with_its_reason() {
    var (_, report) = VbTestConverter.Convert("""
      Class Hider
        Friend Property Secret As Integer
        Public Left As Integer
        Public Sub Take(n As Integer)
        End Sub
        Public Sub Take(n As String)
        End Sub
      End Class
      Module M
        Sub Run(value As Object)
          Dim xl = CreateObject("Excel.Application")
          Dim book = xl.Workbooks.Add()
          book.Sheets(1).Name = "x"
          Dim label = xl.NewLabel("a")
          Dim parts As New List(Of Object)
          parts.Add(label)
          parts(0).Left = 1
          Dim wordType As Type = Type.GetTypeFromProgID("Word.Application")
          Dim word As Object = Activator.CreateInstance(wordType)
          word.Quit()
          Dim h As Object = New Hider
          h.Secret = 1
          h.Take(value)
          value.NobodyHasThis()
          Dim row As Object = New With {.Id = 1}
          Dim other As Object = row
          other.Id.ToString()
        End Sub
      End Module
      """);

    var open = report.Items.Where(i => i.Item.StartsWith("Late binding", StringComparison.Ordinal) && i.Outcome == MigrationOutcome.NeedsAttention).ToDictionary(i => i.Item, i => i.Detail);
    Assert.Multiple(() => {
      Assert.That(open["Late binding: xl.Workbooks"], Does.Contain("COM object (Excel.Application)"));
      Assert.That(open["Late binding: parts[0].Left"], Does.Contain("COM object"), "a value of a COM object's member is one");
      Assert.That(open["Late binding: word.Quit"], Does.Contain("COM object (Word.Application)"));
      Assert.That(open["Late binding: h.Secret"], Does.Contain("Hider.Secret is not public"));
      Assert.That(open["Late binding: h.Take"], Does.Contain("several overloads"));
      Assert.That(open["Late binding: value.NobodyHasThis"], Does.Contain("No type the project declares or uses has a public member"));
      Assert.That(open["Late binding: other.Id"], Does.Contain("anonymous type"));
    });
  }

  [Test]
  public void A_member_the_arguments_cannot_index_is_no_candidate() {
    var (cs, _) = VbTestConverter.Convert("""
      Class Board
        Public Function Cells(at As Point) As Integer
          Return at.X
        End Function
      End Class
      Class Wall
        Public Function Cells(at As Point) As Integer
          Return at.Y
        End Function
      End Class
      Class Row
        Public Cells As New List(Of Integer)
      End Class
      Module M
        Function Read(shape As Object) As Integer
          Return shape.Cells(New Point(1, 2))
        End Function
        Sub Run()
          Read(New Board)
          Read(New Wall)
          Read(New Row)
        End Sub
      End Module
      """);

    VbTestConverter.AssertCompiles(cs);
    Assert.That(cs.Split("static class LateMembers", 2)[1], Does.Contain("is App.Board").And.Contain("is App.Wall").And.Not.Contain("App.Row"));
  }

  [Test]
  public void For_Each_runs_over_what_a_member_of_an_object_returns() {
    var (cs, _) = VbTestConverter.Convert("""
      Module M
        Class Group
          Public ReadOnly Property Items As New List(Of String) From {"a", "b"}
        End Class
        Class Panel
          Public Items As Integer() = {1, 2}
        End Class
        Function Join(o As Object) As String
          Dim s = ""
          For Each item In o.Items
            s &= item & ","
          Next
          For Each item As String In o.Items
            s &= item.Length
          Next
          Return s
        End Function
        Function All(o As Object) As Integer
          Dim n = 0
          For Each item In o
            n += item
          Next
          Return n
        End Function
        Function Run() As String
          Return Join(New Group) & ";" & Join(New Panel) & ";" & All(New Integer() {1, 2, 3}) & ";" & All(New ArrayList From {4, 5})
        End Function
      End Module
      """);

    Assert.That(VbTestConverter.Run(cs, "M", "Run"), Is.EqualTo("a,b,11;1,2,11;6;9"), cs);
  }

  // C# finds an extension method of that name (MemoryExtensions.Contains) and complains about the receiver instead.
  [Test]
  public void A_member_of_what_a_late_call_returned_is_bound_as_well() {
    var (cs, report) = VbTestConverter.Convert("""
      Module M
        Class Label
          Public Name As String = "label"
          Public Tag As Object = "a-b"
        End Class
        Class Holder
          Public Name As Object = "holder"
        End Class
        Function Has(o As Object) As Boolean
          Return o.Name.Contains("l")
        End Function
        Function Run() As String
          Dim groups As New ArrayList From {New ArrayList From {New Label, New Holder}}
          Dim s = ""
          For Each item In groups(0)
            If item.Name.Contains("lab") Then s &= item.Tag.Replace("-", "+")
          Next
          Dim l As New Label
          Return s & "," & Has(New Label) & "," & Has(New Holder) & "," & l.Tag.Replace("a", "c")
        End Function
      End Module
      """);

    Assert.That(VbTestConverter.Run(cs, "M", "Run"), Is.EqualTo("a+b,True,True,c-b"), cs);
    Assert.That(report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty);
  }

  // vbc: Select is an extension method, which late binding does not find; the call throws a MissingMemberException.
  [Test]
  public void A_call_with_a_function_is_not_cast_to_a_type_whose_method_takes_a_text() {
    var (cs, report) = VbTestConverter.Convert("""
      Module M
        Public Table As New System.Data.DataTable
        Function Rows() As Object
          Return Table.Select("a = 1")
        End Function
        Function Doubled(values As Double()) As String
          Dim copy = values.Clone()
          Try
            Return copy.Select(Function(v) v * 2).ToArray().Length
          Catch ex As MissingMemberException
            Return "missing"
          End Try
        End Function
      End Module
      """);

    var entry = report.Items.Single(i => i.Item == "Late binding: copy.Select");
    Assert.That(cs, Does.Not.Contain("DataTable)copy"));
    Assert.That(entry.Outcome, Is.EqualTo(MigrationOutcome.NeedsAttention));
    Assert.That(entry.Detail, Does.Contain("Select").And.Contain("takes a function").Or.Contain("is no member of"));
  }
}
