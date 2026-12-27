using Hawkynt.NativeForms.Design.VisualBasic;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>VB in, C# out: each case checks the converted lines and that the whole result compiles against WinForms.</summary>
[TestFixture]
internal sealed class VbConversionTests {
  /// <summary>Converts a module whose single <c>Sub Run</c> holds <paramref name="body"/>.</summary>
  private static string Method(string body, string members = "", VbOptions? options = null) {
    var (cs, _) = VbTestConverter.Convert("Module Code\n" + members + "\nSub Run()\n" + body + "\nEnd Sub\nEnd Module\n", options);
    VbTestConverter.AssertCompiles(cs);
    return cs;
  }

  private static string Compiled(string vb, VbOptions? options = null) {
    var (cs, _) = VbTestConverter.Convert(vb, options);
    VbTestConverter.AssertCompiles(cs);
    return cs;
  }

  // ---- Declarations -----------------------------------------------------------------------------------

  [Test]
  public void Module_becomes_a_static_class_in_the_root_namespace() {
    var cs = Compiled("Public Module Tools\n    Public Const Limit As Integer = 3\n    Public Function Twice(x As Integer) As Integer\n        Return x * 2\n    End Function\nEnd Module");
    Assert.That(cs, Does.Contain("namespace App"));
    Assert.That(cs, Does.Contain("public static class Tools"));
    Assert.That(cs, Does.Contain("public const int Limit = 3;"));
    Assert.That(cs, Does.Contain("public static int Twice(int x)"));
  }

  [Test]
  public void Module_members_are_reached_through_the_module_from_other_types() {
    var cs = Compiled("Module Tools\n    Public Function Twice(x As Integer) As Integer\n        Return x * 2\n    End Function\nEnd Module\nClass User\n    Function Use() As Integer\n        Return twice(2)\n    End Function\nEnd Class");
    Assert.That(cs, Does.Contain("return Tools.Twice(2);"));
  }

  [Test]
  public void Classes_structures_interfaces_enums_and_access_defaults() {
    var cs = Compiled("""
      Class Plain
          Dim hidden As Integer
          Sub Work()
          End Sub
      End Class
      Structure Pt
          Dim X As Integer
      End Structure
      Interface IShape
          Function Area() As Double
          ReadOnly Property Name As String
      End Interface
      Enum Level As Byte
          Low = 1
          High
      End Enum
      """);
    // VB's defaults: classes Friend, Dim fields of a class Private, of a structure Public, methods Public.
    Assert.That(cs, Does.Contain("internal class Plain"));
    Assert.That(cs, Does.Contain("private int hidden;"));
    Assert.That(cs, Does.Contain("public void Work()"));
    Assert.That(cs, Does.Contain("public int X;"));
    Assert.That(cs, Does.Contain("double Area();"));
    Assert.That(cs, Does.Contain("string Name { get; }"));
    Assert.That(cs, Does.Contain("enum Level : byte"));
  }

  [Test]
  public void Optional_byref_and_paramarray_parameters_and_named_arguments() {
    var cs = Method("Dim a = 1, b = 2\nSwap(a, b)\nScale(2)\nScale(factor:=3, offset:=1)\nSum(1, 2, 3)", """
      Sub Swap(ByRef x As Integer, ByRef y As Integer)
          Dim t = x : x = y : y = t
      End Sub
      Function Scale(factor As Integer, Optional offset As Integer = 0) As Integer
          Return factor + offset
      End Function
      Function Sum(ParamArray values() As Integer) As Integer
          Return values.Sum()
      End Function
      """);
    Assert.That(cs, Does.Contain("public static void Swap(ref int x, ref int y)"));
    Assert.That(cs, Does.Contain("Swap(ref a, ref b);"));
    Assert.That(cs, Does.Contain("public static int Scale(int factor, int offset = 0)"));
    Assert.That(cs, Does.Contain("Scale(factor: 3, offset: 1);"));
    Assert.That(cs, Does.Contain("public static int Sum(params int[] values)"));
  }

  [Test]
  public void Function_name_assignment_becomes_a_result_variable() {
    var cs = Compiled("Module M\nFunction Pick(n As Integer) As String\nIf n > 0 Then\nPick = \"positive\"\nExit Function\nEnd If\nPick = \"other\"\nEnd Function\nEnd Module");
    Assert.That(cs, Does.Contain("string result = default;"));
    Assert.That(cs, Does.Contain("result = \"positive\";"));
    Assert.That(cs, Does.Contain("return result;"));
  }

  [Test]
  public void Properties_auto_full_default_and_parameterized() {
    var cs = Compiled("""
      Class Bag
          Private _items As New List(Of String)
          Public Property Title As String = "bag"
          Public Property Count As Integer
              Get
                  Return _items.Count
              End Get
              Set(v As Integer)
              End Set
          End Property
          Default Public ReadOnly Property Item(i As Integer) As String
              Get
                  Return _items(i)
              End Get
          End Property
          Public Property Tag(key As String) As String
              Get
                  Return key
              End Get
              Set(value As String)
              End Set
          End Property
          Sub Use()
              Dim first = Me(0)
              Tag("a") = "b"
              Dim t = Tag("a")
          End Sub
      End Class
      """);
    Assert.That(cs, Does.Contain("public string Title { get; set; } = \"bag\";"));
    Assert.That(cs, Does.Contain("public string this[int i]"));
    Assert.That(cs, Does.Contain("return _items[i];"));
    Assert.That(cs, Does.Contain("public string GetTag(string key)"));
    Assert.That(cs, Does.Contain("public void SetTag(string key, string value)"));
    Assert.That(cs, Does.Contain("SetTag(\"a\", \"b\");"));
    Assert.That(cs, Does.Contain("var t = GetTag(\"a\");"));
  }

  [Test]
  public void Events_raise_event_and_handlers() {
    var cs = Compiled("""
      Class Source
          Public Event Changed(sender As Object, value As Integer)
          Sub Fire()
              RaiseEvent Changed(Me, 1)
          End Sub
      End Class
      Class Listener
          Sub Attach(s As Source)
              AddHandler s.Changed, AddressOf OnChanged
              RemoveHandler s.Changed, AddressOf OnChanged
          End Sub
          Private Sub OnChanged(sender As Object, value As Integer)
          End Sub
      End Class
      """);
    Assert.That(cs, Does.Contain("public delegate void ChangedEventHandler(object sender, int value);"));
    Assert.That(cs, Does.Contain("public event ChangedEventHandler Changed;"));
    Assert.That(cs, Does.Contain("Changed?.Invoke(this, 1);"));
    Assert.That(cs, Does.Contain("s.Changed += OnChanged;"));
    Assert.That(cs, Does.Contain("s.Changed -= OnChanged;"));
  }

  [Test]
  public void Custom_event_accessors_and_raise_method() {
    var cs = Compiled("""
      Class Source
          Private _handlers As EventHandler
          Public Custom Event Ready As EventHandler
              AddHandler(value As EventHandler)
                  _handlers = CType([Delegate].Combine(_handlers, value), EventHandler)
              End AddHandler
              RemoveHandler(value As EventHandler)
                  _handlers = CType([Delegate].Remove(_handlers, value), EventHandler)
              End RemoveHandler
              RaiseEvent(sender As Object, e As EventArgs)
                  If _handlers IsNot Nothing Then _handlers(sender, e)
              End RaiseEvent
          End Event
          Sub Fire()
              RaiseEvent Ready(Me, EventArgs.Empty)
          End Sub
      End Class
      """);
    Assert.That(cs, Does.Contain("public event EventHandler Ready"));
    Assert.That(cs, Does.Contain("add"));
    Assert.That(cs, Does.Contain("private void RaiseReady(object sender, EventArgs e)"));
    Assert.That(cs, Does.Contain("RaiseReady(this, EventArgs.Empty);"));
  }

  [Test]
  public void With_events_field_with_handles_becomes_a_property_that_moves_subscriptions() {
    var cs = Compiled("""
      Class Clock
          Private WithEvents tmr As New Timer()
          Private Sub Tick(sender As Object, e As EventArgs) Handles tmr.Tick
          End Sub
      End Class
      """);
    Assert.That(cs, Does.Contain("_tmr.Tick -= Tick;"));
    Assert.That(cs, Does.Contain("_tmr.Tick += Tick;"));
    Assert.That(cs, Does.Contain("tmr = new Timer();"));
  }

  [Test]
  public void Handles_me_event_in_a_class_without_designer_is_wired_in_the_constructor() {
    var cs = Compiled("Class Page\n    Inherits Form\n    Private Sub Page_Load() Handles Me.Load\n    End Sub\nEnd Class");
    Assert.That(cs, Does.Contain("this.Load += delegate { this.Page_Load(); };"));
  }

  [Test]
  public void Implements_under_another_name_forwards_explicitly() {
    var cs = Compiled("Interface IShape\nFunction Area() As Double\nEnd Interface\nClass Sq\nImplements IShape\nPublic Function GetArea() As Double Implements IShape.Area\nReturn 1\nEnd Function\nEnd Class");
    Assert.That(cs, Does.Contain("double IShape.Area() => GetArea();"));
  }

  [Test]
  public void Constructor_chains_to_mybase_new() {
    var cs = Compiled("Class Named\nInherits Exception\nSub New(text As String)\nMyBase.New(text)\nEnd Sub\nEnd Class");
    Assert.That(cs, Does.Contain("public Named(string text) : base(text)"));
  }

  [Test]
  public void Shared_overloads_shadows_and_friend() {
    var cs = Compiled("Class Base\nPublic Overridable Sub Run()\nEnd Sub\nPublic Sub Hide()\nEnd Sub\nEnd Class\nClass Child\nInherits Base\nPublic Overrides Sub Run()\nEnd Sub\nPublic Shadows Sub Hide()\nEnd Sub\nFriend Shared Function Make() As Child\nReturn New Child()\nEnd Function\nPublic Overloads Sub Go()\nEnd Sub\nEnd Class");
    Assert.That(cs, Does.Contain("public override void Run()"));
    Assert.That(cs, Does.Contain("public new void Hide()"));
    Assert.That(cs, Does.Contain("internal static Child Make()"));
  }

  [Test]
  public void Static_local_becomes_a_field_and_is_reported() {
    var (cs, report) = VbTestConverter.Convert("Module M\nFunction Next1() As Integer\nStatic count As Integer\ncount += 1\nReturn count\nEnd Function\nEnd Module");
    VbTestConverter.AssertCompiles(cs);
    Assert.That(cs, Does.Contain("private static int _next1_count;"));
    Assert.That(report.Items.Any(i => i.Item == "count" && i.File == "Test.vb" && i.Line == 3));
  }

  // ---- Statements -------------------------------------------------------------------------------------

  [Test]
  public void Upper_bound_arrays_have_one_more_element() {
    var cs = Method("Dim a(5) As Integer\nDim n = 3\nDim b(n - 1) As String\nDim grid(2, 3) As Double\nReDim Preserve a(10)\nReDim b(n)");
    Assert.That(cs, Does.Contain("int[] a = new int[6];"));
    Assert.That(cs, Does.Contain("string[] b = new string[n];"));
    Assert.That(cs, Does.Contain("double[,] grid = new double[3, 4];"));
    Assert.That(cs, Does.Contain("Array.Resize(ref a, 11);"));
    Assert.That(cs, Does.Contain("b = new string[n + 1];"));
  }

  [Test]
  public void Lower_bound_0_converts_and_another_is_reported_as_the_visual_basic_dotnet_error_it_is() {
    var (cs, report) = VbTestConverter.Convert("Module M\nSub Run()\nDim a(0 To 3) As Integer\nDim b(1 To 3) As Integer\nEnd Sub\nEnd Module\n");
    VbTestConverter.AssertCompiles(cs);

    Assert.Multiple(() => {
      Assert.That(cs, Does.Contain("int[] a = new int[4];"));
      Assert.That(report.Items.Single(i => i.Item == "Array bounds").Detail, Does.Contain("BC32059"));
    });
  }

  [Test]
  public void ReDim_Preserve_of_a_multi_dimensional_array_keeps_its_elements_as_Visual_Basic_does() {
    var (cs, report) = VbTestConverter.Convert("""
      Public Module M
          Public Function Run() As String
              Dim grid(2, 3) As Integer
              grid(1, 1) = 5
              grid(2, 3) = 7
              ReDim Preserve grid(2, 6)
              grid(2, 6) = 9
              Dim failed = False
              Try
                  ReDim Preserve grid(4, 6)
              Catch ex As ArrayTypeMismatchException
                  failed = True
              End Try
              Return grid(1, 1) & grid(2, 3) & grid(2, 6) & UBound(grid, 2) & failed
          End Function
      End Module
      """);

    Assert.Multiple(() => {
      Assert.That(cs, Does.Contain("grid = (int[,])Utils.CopyArray(grid, new int[3, 7]);"));
      // Only the last dimension may change, as in Visual Basic: the runtime helper throws for the others.
      Assert.That(VbTestConverter.Run(cs, "M", "Run"), Is.EqualTo("5796True"));
      Assert.That(report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty);
    });
  }

  [Test]
  public void For_loops_with_step_and_bounds_evaluated_once() {
    var cs = Method("Dim items As New List(Of Integer)\nFor i As Integer = 0 To items.Count - 1\nNext\nFor j = 10 To 1 Step -2\nNext\nFor Each x As Integer In items\nNext");
    Assert.That(cs, Does.Contain("for (int i = 0, loopTo = items.Count - 1; i <= loopTo; i++)"));
    Assert.That(cs, Does.Contain("for (int j = 10; j >= 1; j -= 2)"));
    Assert.That(cs, Does.Contain("foreach (int x in items)"));
  }

  [Test]
  public void Do_and_while_loops() {
    var cs = Method("Dim k = 0\nDo While k < 3\nk += 1\nLoop\nDo\nk -= 1\nLoop Until k = 0\nDo Until k > 2\nk += 1\nLoop\nWhile k > 0\nk -= 1\nEnd While");
    Assert.That(cs, Does.Contain("while (k < 3)"));
    Assert.That(cs, Does.Contain("} while (!(k == 0));"));
    Assert.That(cs, Does.Contain("while (!(k > 2))"));
    Assert.That(cs, Does.Contain("while (k > 0)"));
  }

  [Test]
  public void Exit_and_continue_of_an_outer_loop_use_labels() {
    var cs = Method("For i = 1 To 3\nDo\nIf i = 2 Then Continue For\nIf i = 3 Then Exit For\nExit Do\nLoop\nNext");
    Assert.That(cs, Does.Contain("goto continueFor;"));
    Assert.That(cs, Does.Contain("goto exitFor;"));
    Assert.That(cs, Does.Contain("continueFor:;"));
    Assert.That(cs, Does.Contain("exitFor:;"));
  }

  [Test]
  public void Select_case_with_constants_becomes_a_switch() {
    var cs = Method("Dim n = 4, s = \"\"\nSelect Case n\nCase 0\ns = \"zero\"\nCase 1 To 5, 7\ns = \"small\"\nCase Is > 100\ns = \"big\"\nCase Else\ns = \"other\"\nEnd Select");
    Assert.That(cs, Does.Contain("switch (n)"));
    Assert.That(cs, Does.Contain("case >= 1 and <= 5:"));
    Assert.That(cs, Does.Contain("case 7:"));
    Assert.That(cs, Does.Contain("case > 100:"));
    Assert.That(cs, Does.Contain("default:"));
  }

  [Test]
  public void Select_case_with_variables_becomes_an_if_chain() {
    var cs = Method("Dim n = 4, lo = 1, hi = 9\nSelect Case n\nCase lo To hi\nn = 0\nCase Else\nn = 1\nEnd Select");
    Assert.That(cs, Does.Contain("if (n >= lo && n <= hi)"));
    Assert.That(cs, Does.Contain("else"));
  }

  [Test]
  public void Select_case_on_strings_with_option_compare_text_ignores_case() {
    var cs = Method("Dim s = \"A\"\nSelect Case s\nCase \"a\"\ns = \"\"\nEnd Select", options: new() { CompareText = true });
    Assert.That(cs, Does.Contain("string.Equals(s, \"a\", StringComparison.CurrentCultureIgnoreCase)"));
  }

  [Test]
  public void Try_catch_when_finally_using_and_synclock() {
    var cs = Method("Try\nThrow New InvalidOperationException(\"x\")\nCatch ex As InvalidOperationException When ex.Message = \"x\"\nCatch\nFinally\nEnd Try\nUsing w As New IO.StringWriter()\nw.Write(1)\nEnd Using\nDim gate As New Object()\nSyncLock gate\nEnd SyncLock");
    Assert.That(cs, Does.Contain("catch (InvalidOperationException ex) when (ex.Message == \"x\")"));
    Assert.That(cs, Does.Contain("finally"));
    Assert.That(cs, Does.Contain("using (var w = new System.IO.StringWriter())"));
    Assert.That(cs, Does.Contain("lock (gate)"));
  }

  [Test]
  public void With_block_on_a_name_and_on_an_expression() {
    var cs = Method("Dim sb As New Text.StringBuilder()\nWith sb\n.Append(\"a\")\nEnd With\nWith New Text.StringBuilder()\n.Append(\"b\")\nEnd With");
    Assert.That(cs, Does.Contain("sb.Append(\"a\");"));
    Assert.That(cs, Does.Contain("var withObject = new System.Text.StringBuilder();"));
    Assert.That(cs, Does.Contain("withObject.Append(\"b\");"));
  }

  [Test]
  public void On_error_goto_handler_becomes_try_catch() {
    var (cs, report) = VbTestConverter.Convert("Module M\nSub Run()\nOn Error GoTo Failed\nDim x = 1\nExit Sub\nFailed:\nConsole.WriteLine(Err.Description)\nEnd Sub\nEnd Module");
    VbTestConverter.AssertCompiles(cs);
    Assert.That(cs, Does.Contain("catch (Exception ex)"));
    // Err is the Visual Basic runtime's, set from the exception as Visual Basic does.
    Assert.That(cs, Does.Contain("ProjectData.SetProjectError(ex);"));
    Assert.That(cs, Does.Contain("Console.WriteLine(Information.Err().Description);"));
    Assert.That(report.Items.Any(i => i.Item == "On Error GoTo Failed" && i.Line == 3));
  }

  [Test]
  public void On_error_resume_next_wraps_simple_statements() {
    var cs = Method("On Error Resume Next\nConsole.WriteLine(1)\nConsole.WriteLine(2)");
    Assert.That(cs.Split("catch").Length - 1, Is.EqualTo(2));
  }

  // The expected values come from the same Visual Basic compiled by vbc and run on the Visual Basic runtime.

  [Test]
  public void On_error_resume_next_reaches_into_ifs_declarations_and_returns_as_Visual_Basic_does() {
    var (cs, report) = VbTestConverter.Convert("""
      Public Module M
          Function Boom() As Boolean
              Throw New InvalidOperationException("x")
          End Function

          Public Function Run() As String
              Dim log As String = ""
              On Error Resume Next
              If Boom() Then
                  log &= "then;"
              Else
                  log &= "else;"
              End If
              If False Then
                  log &= "x;"
              ElseIf Boom() Then
                  log &= "elseif;"
              End If
              If True Then
                  log &= "a;"
                  Boom()
                  log &= "b;"
              End If
              Dim n As Integer = CInt("zz")
              Dim s As String = "q"
              s = CStr(Boom())
              log &= "n=" & n & ";s=" & s & ";" & Err.Number
              Return log
          End Function

          Public Function Failing() As Boolean
              Return Fails() Is Nothing
          End Function

          Function Fails() As String
              On Error Resume Next
              Return "x" & Mid("abc", 0, 1)
          End Function
      End Module
      """);

    Assert.Multiple(() => {
      // An error in a condition goes on into its block; a failed initializer or assignment leaves the old value.
      Assert.That(VbTestConverter.Run(cs, "M", "Run"), Is.EqualTo("then;elseif;a;b;n=0;s=q;5"));
      // A failed Return goes on to the end of the function, which returns Nothing.
      Assert.That(VbTestConverter.Run(cs, "M", "Failing"), Is.EqualTo(true));
      Assert.That(report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty);
    });
  }

  [Test]
  public void On_error_goto_after_declarations_with_an_exit_label_resumed_by_the_handler() {
    var (cs, report) = VbTestConverter.Convert("""
      Public Module M
          Public Function Run() As String
              Return Count("ab") & " " & Count(Nothing)
          End Function

          Function Count(s As String) As Integer
              Dim n As Integer
              On Error GoTo PROC_ERR
              n = s.Length
              n = n * 2
      PROC_EXIT:
              Count = n + 1
              Exit Function
      PROC_ERR:
              n = -10 - Err.Number
              Resume PROC_EXIT
          End Function
      End Module
      """);

    Assert.Multiple(() => {
      // Err.Number is Visual Basic's own number for the exception: 91 for a NullReferenceException.
      Assert.That(VbTestConverter.Run(cs, "M", "Run"), Is.EqualTo("5 -100"));
      Assert.That(report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty);
    });
  }

  [Test]
  public void Unconvertible_statement_is_kept_and_reported_with_its_line() {
    var (cs, report) = VbTestConverter.Convert("Module M\nSub Run()\nDim x = 1\nDim q = From c In \"ab\" Select c\nEnd Sub\nEnd Module");
    Assert.That(cs, Does.Contain("#if " + VbConverter.OriginalSymbol));
    Assert.That(cs, Does.Contain("Dim q = From c In \"ab\" Select c"));
    var item = report.Items.Single(i => i.Outcome == MigrationOutcome.NeedsAttention);
    Assert.That((item.File, item.Line, item.Item), Is.EqualTo(("Test.vb", 4, "Query expression")));
  }

  [Test]
  public void Xml_literals_build_the_same_LINQ_to_XML_tree_as_Visual_Basic() {
    // Expected output from vbc: whitespace-only text is dropped, other text kept as written, a Nothing attribute
    // value leaves the attribute out, and an element with an end tag but no content stays non-empty.
    var (cs, _) = VbTestConverter.Convert("""
      Option Infer On
      Imports System.Xml.Linq
      Public Module M
        Public Function Run() As String
          Dim n As String = Nothing
          Dim v = 5
          Dim nm = "dyn"
          Dim e = <root a="1 &amp; 2" b=<%= n %> c=<%= v %>>
                    <child>  text <%= v %> more  </child>
                    <!-- note -->
                    <empty/>
                    <![CDATA[ raw ' "q" ]]>
                    <%= New XElement("x", "y") %>
                  </root>
          Dim s As String = <a><![CDATA[ -i "%F%" ]]></a>.Value
          Dim d = <?xml version="1.0" encoding="utf-8"?>
                  <!-- top -->
                  <r/>
          Dim t = <p>a&lt;b &#65;</p>
          Dim w = <p>   </p>
          Dim y = <<%= nm %> <%= New XAttribute("k", "v") %>>  <%= 1 %>  <%= 2 %>  </>
          Dim c2 = <c x='single "q"' y="it's"/>
          Return e.ToString(SaveOptions.DisableFormatting) & "|" & s & "|" & d.Declaration.ToString() & d.ToString(SaveOptions.DisableFormatting) &
            "|" & t.Value & "|" & w.ToString(SaveOptions.DisableFormatting) & w.IsEmpty & "|" & y.ToString(SaveOptions.DisableFormatting) &
            "|" & c2.ToString(SaveOptions.DisableFormatting)
        End Function
      End Module
      """);
    Assert.That(VbTestConverter.Run(cs, "M", "Run"), Is.EqualTo(
      "<root a=\"1 &amp; 2\" c=\"5\"><child>  text 5 more  </child><!-- note --><empty /><![CDATA[ raw ' \"q\" ]]><x>y</x></root>"
      + "| -i \"%F%\" |<?xml version=\"1.0\" encoding=\"utf-8\"?><!-- top --><r />|a<b A|<p></p>False|<dyn k=\"v\">12</dyn>"
      + "|<c x=\"single &quot;q&quot;\" y=\"it's\" />"));
  }

  [Test]
  public void Xml_literal_names_resolve_imported_and_declared_namespaces_as_Visual_Basic_does() {
    // Expected output from vbc: an imported prefix the literal uses is declared on its root element.
    var (cs, _) = VbTestConverter.Convert("""
      Option Infer On
      Imports System.Linq
      Imports System.Xml.Linq
      Imports <xmlns:p="urn:p">
      Public Module M
        Public Function Run() As String
          Dim a = <p:a x="1"><p:b/></p:a>
          Dim b = <r xmlns="urn:d" xmlns:q="urn:q" q:k="v"><c/><q:e xml:lang="de"/></r>
          Dim c As XNode = <!-- just a comment -->
          Dim d As XNode = <?pi some data?>
          Return a.ToString(SaveOptions.DisableFormatting) & "|" & b.ToString(SaveOptions.DisableFormatting) & "|" &
            c.ToString() & "|" & d.ToString() & "|" & b.Elements().First().Name.ToString()
        End Function
      End Module
      """);
    Assert.That(VbTestConverter.Run(cs, "M", "Run"), Is.EqualTo(
      "<p:a x=\"1\" xmlns:p=\"urn:p\"><p:b /></p:a>|<r xmlns=\"urn:d\" xmlns:q=\"urn:q\" q:k=\"v\"><c /><q:e xml:lang=\"de\" /></r>"
      + "|<!-- just a comment -->|<?pi some data?>|{urn:d}c"));
  }

  [Test]
  public void Xml_axis_properties_and_GetXmlNamespace_read_and_write_as_Visual_Basic_does() {
    // Expected output from vbc: the default namespace import applies to element names, not to attribute names; on a
    // sequence .Value, .@a and (i) act on its first element (or give Nothing), and setting .@a to Nothing removes it.
    var (cs, report) = VbTestConverter.Convert("""
      Option Strict On
      Option Infer On
      Imports System.Linq
      Imports System.Xml.Linq
      Imports <xmlns:p="urn:p">
      Imports <xmlns="urn:d">
      Public Module M
        Public Function Run() As String
          Dim doc = <?xml version="1.0"?>
                    <root id="r1"><item k="a">one</item><item k="b">two</item><p:x a="q"><item k="c">deep</item></p:x></root>
          Dim root = doc.<root>.First()
          Dim kids = root.<item>
          Dim s = kids.Count() & "|" & doc...<item>.Count() & "|" & root.@id & "|" & kids.@k & "|" & root.<item>.Value & "|" & kids(1).Value
          s &= "|" & root.<p:x>.@a & "|" & (root.<missing>.Value Is Nothing) & "|" & (root.@nope Is Nothing) & "|" & root...<item>(2).@k
          root.@id = "r2"
          root.<item>.@k = "z"
          root.@extra = "e"
          root.@extra = Nothing
          s &= "|" & root.@id & "|" & kids.First().@k & "|" & (root.Attribute("extra") Is Nothing)
          Dim ns = GetXmlNamespace(p)
          Dim dn = GetXmlNamespace()
          s &= "|" & ns.NamespaceName & "|" & dn.NamespaceName & "|" & root.<item>.First().Name.ToString()
          With root
            s &= "|" & .<item>.Count() & "|" & .@id
          End With
          Return s
        End Function
      End Module
      """);
    Assert.Multiple(() => {
      Assert.That(VbTestConverter.Run(cs, "M", "Run"), Is.EqualTo("2|3|r1|a|one|two|q|True|True|c|r2|z|True|urn:p|urn:d|{urn:d}item|2|r2"), cs);
      Assert.That(report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention).Select(i => i.Item + ": " + i.Detail), Is.Empty);
      Assert.That(cs, Does.Contain("root.Elements(XName.Get(\"item\", \"urn:d\"))"));
      Assert.That(cs, Does.Contain("(string)root.Attribute(\"id\")"));
    });
  }

  [Test]
  public void CallByName_with_a_literal_name_becomes_the_typed_member_access_with_the_results_of_Visual_Basic() {
    // Expected output from vbc on the Visual Basic runtime.
    var (cs, report) = VbTestConverter.Convert("""
      Option Strict On
      Option Infer On
      Imports Microsoft.VisualBasic
      Imports System.Collections.Generic
      Public Class Box
        Public Property Name As String = "box"
        Public Items As New List(Of String)
        Private _cells As New Dictionary(Of Integer, String)
        Public Property Cell(index As Integer) As String
          Get
            Return If(_cells.ContainsKey(index), _cells(index), "-")
          End Get
          Set(value As String)
            _cells(index) = value
          End Set
        End Property
        Public Function Describe(prefix As String, count As Integer) As String
          Return prefix & Name & count
        End Function
        Public Sub Clear()
          Items.Clear()
        End Sub
      End Class
      Public Module M
        Public Function Run() As String
          Dim b As New Box()
          Dim s = CStr(CallByName(b, "Name", CallType.Get))
          CallByName(b, "Name", CallType.Let, "crate")
          s &= "|" & b.Name
          CallByName(b.Items, "Add", CallType.Method, "one")
          CallByName(b.Items, "Add", vbMethod, "two")
          s &= "|" & b.Items.Count & "|" & CStr(CallByName(b, "Describe", CallType.Method, "#", 3))
          CallByName(b, "Cell", CallType.Let, 2, "x")
          s &= "|" & CStr(CallByName(b, "Cell", vbGet, 2)) & CStr(CallByName(b, "Cell", CallType.Get, 5))
          CallByName(b, "Clear", CallType.Method)
          s &= "|" & b.Items.Count
          Return s
        End Function
      End Module
      """);
    Assert.Multiple(() => {
      Assert.That(VbTestConverter.Run(cs, "M", "Run"), Is.EqualTo("box|crate|2|#crate3|x-|0"), cs);
      Assert.That(cs, Does.Not.Contain("CallByName"));
      Assert.That(cs, Does.Contain("b.Name = \"crate\";"));
      Assert.That(report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention).Select(i => i.Item + ": " + i.Detail), Is.Empty);
    });
  }

  [Test]
  public void Late_bound_runtime_helpers_that_stay_are_reported_as_not_AOT_safe() {
    var (cs, report) = VbTestConverter.Convert("""
      Option Strict Off
      Imports Microsoft.VisualBasic
      Public Module M
        Public Sub Run(o As Object, name As String)
          CallByName(o, name, CallType.Method)
          Dim shell = CreateObject("WScript.Shell")
          Dim http = CreateObject("MSXML2.XMLHTTP")
        End Sub
      End Module
      """);
    var items = report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention).ToList();
    Assert.Multiple(() => {
      Assert.That(items.Single(i => i.Item == "CallByName").Detail, Does.Contain("reflection").And.Contain("NativeAOT"));
      Assert.That(items.Where(i => i.Item == "CreateObject").Select(i => i.Detail), Has.All.Contain("COM").And.All.Contain("NativeAOT"));
      Assert.That(items.Single(i => i.Item == "CreateObject" && i.Line == 6).Detail, Does.Contain("Process.Start"));
      Assert.That(items.Single(i => i.Item == "CreateObject" && i.Line == 7).Detail, Does.Contain("HttpClient"));
      Assert.That(cs, Does.Contain("Interaction.CallByName(o, name, CallType.Method)"));
    });
  }

  [Test]
  public void A_type_the_project_declares_in_namespace_My_is_reached_through_My_as_any_type() {
    // My.MyApplication is the project's own partial class, not a member of the My namespace the runtime provides.
    var (cs, report) = VbTestConverter.Convert("""
      Namespace My
        Partial Friend Class MyApplication
          Friend Shared Lines As New System.Collections.Generic.List(Of String)
          Friend Shared Sub Log(text As String)
            Lines.Add(text)
          End Sub
        End Class
        Friend Module Helpers
          Friend Function Twice(text As String) As String
            Return text & text
          End Function
        End Module
      End Namespace
      Public Module M
        Public Function Run() As String
          My.MyApplication.Log("shown")
          My.MyApplication.Log(My.Helpers.Twice("ab"))
          Return String.Join(",", My.MyApplication.Lines) & "|" & My.MyApplication.Lines.Count
        End Function
      End Module
      """);
    Assert.Multiple(() => {
      Assert.That(report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention).Select(i => i.Item + ": " + i.Detail), Is.Empty);
      Assert.That(cs, Does.Not.Contain("VISUALBASIC_ORIGINAL"));
      Assert.That(VbTestConverter.Run(cs, "M", "Run"), Is.EqualTo("shown,abab|2"), cs);
    });
  }

  // ---- Expressions ------------------------------------------------------------------------------------

  [Test]
  public void Arithmetic_operators_keep_vb_semantics() {
    var cs = Method("Dim a = 7, b = 2\nDim d = a / b\nDim q = a \\ b\nDim r = a Mod b\nDim p = a ^ b\nDim x As Double = 7.5\nDim y = x \\ 2");
    Assert.That(cs, Does.Contain("var d = (double)a / b;"));
    Assert.That(cs, Does.Contain("var q = a / b;"));
    Assert.That(cs, Does.Contain("var r = a % b;"));
    Assert.That(cs, Does.Contain("var p = Math.Pow(a, b);"));
    Assert.That(cs, Does.Contain("var y = Conversions.ToLong(x) / Conversions.ToLong(2);"));
  }

  [Test]
  public void Concatenation_and_string_comparisons() {
    var cs = Method("Dim n = 3\nDim s As String = \"a\" & n & \"b\"\nDim t = n & n\nDim empty = s = \"\"\nDim nothing1 = s <> Nothing\nDim lt = s < \"b\"");
    Assert.That(cs, Does.Contain("string s = \"a\" + n + \"b\";"));
    Assert.That(cs, Does.Contain("var t = string.Concat(n, n);"));
    Assert.That(cs, Does.Contain("var empty = string.IsNullOrEmpty(s);"));
    Assert.That(cs, Does.Contain("var nothing1 = !string.IsNullOrEmpty(s);"));
    Assert.That(cs, Does.Contain("string.CompareOrdinal(s, \"b\") < 0"));
  }

  [Test]
  public void Logical_operators_short_circuit_only_where_vb_does() {
    var cs = Method("Dim a = True, b = False, n = 6\nDim x = a And b\nDim y = a AndAlso b\nDim z = a Or Not b\nDim w = a OrElse b\nDim m = n And 3\nDim v = Not n\nDim e = a Xor b");
    Assert.That(cs, Does.Contain("var x = a & b;"));
    Assert.That(cs, Does.Contain("var y = a && b;"));
    Assert.That(cs, Does.Contain("var z = a | !b;"));
    Assert.That(cs, Does.Contain("var w = a || b;"));
    Assert.That(cs, Does.Contain("var m = n & 3;"));
    Assert.That(cs, Does.Contain("var v = ~n;"));
    Assert.That(cs, Does.Contain("var e = a ^ b;"));
  }

  [Test]
  public void Like_and_type_tests_and_nothing() {
    var cs = Method("Dim s = \"abc\"\nDim o As Object = s\nDim l = s Like \"a*\"\nDim t = TypeOf o Is String\nDim u = TypeOf o IsNot Form\nDim n = o Is Nothing\nDim m = o IsNot Nothing\nDim i As Integer = Nothing");
    Assert.That(cs, Does.Contain("LikeOperator.LikeString(s, \"a*\", CompareMethod.Binary)"));
    Assert.That(cs, Does.Contain("o is string"));
    Assert.That(cs, Does.Contain("o is not Form"));
    Assert.That(cs, Does.Contain("o is null"));
    Assert.That(cs, Does.Contain("o is not null"));
    Assert.That(cs, Does.Contain("int i = default;"));
  }

  [Test]
  public void Conversions_round_to_even_and_parse_like_vb() {
    var cs = Method("Dim d As Double = 2.5\nDim o As Object = \"4\"\nDim a = CInt(d)\nDim b = CInt(o)\nDim c = CStr(a)\nDim e = CType(o, String)\nDim f = DirectCast(o, String)\nDim g = TryCast(o, String)\nDim h = CDbl(\"1.5\")\nDim i = CBool(1)");
    Assert.That(cs, Does.Contain("var a = (int)Math.Round(d);"));
    Assert.That(cs, Does.Contain("var b = Conversions.ToInteger(o);"));
    Assert.That(cs, Does.Contain("var c = a.ToString();"));
    Assert.That(cs, Does.Contain("var e = Conversions.ToString(o);"));
    Assert.That(cs, Does.Contain("var f = (string)o;"));
    Assert.That(cs, Does.Contain("var g = o as string;"));
    Assert.That(cs, Does.Contain("var h = Conversions.ToDouble(\"1.5\");"));
    Assert.That(cs, Does.Contain("var i = Conversions.ToBoolean(1);"));
  }

  [Test]
  public void Option_strict_off_narrowing_becomes_explicit() {
    var cs = Method("Dim d As Double = 7.6\nDim i As Integer = d\nDim s As String = i\nDim n As Integer = \"5\"\nDim f As Single = 1.5", options: new() { Strict = false });
    Assert.That(cs, Does.Contain("int i = (int)Math.Round(d);"));
    Assert.That(cs, Does.Contain("string s = i.ToString();"));
    Assert.That(cs, Does.Contain("int n = Conversions.ToInteger(\"5\");"));
    Assert.That(cs, Does.Contain("float f = 1.5f;"));
  }

  [Test]
  public void Late_bound_call_is_reported() {
    var (_, report) = VbTestConverter.Convert("Module M\nSub Run()\nDim o As Object = New Form()\no.Show()\nEnd Sub\nEnd Module", new() { Strict = false });
    var item = report.Items.Single(i => i.Item.StartsWith("Late binding", StringComparison.Ordinal));
    Assert.That((item.Item, item.Outcome), Is.EqualTo(("Late binding: o.Show", MigrationOutcome.NeedsAttention)));
  }

  [Test]
  public void Literals() {
    var cs = Method("Dim h = &HFF\nDim m = &HFFFFFFFF\nDim b = &B101\nDim o = &O17\nDim l = 5L\nDim s = 3S\nDim u = 7UI\nDim dm = 1.5D\nDim c = \"x\"c\nDim q = \"say \"\"hi\"\"\"\nDim dt = #1/2/2000#\nDim tm = #1/2/2000 3:04:05 PM#");
    Assert.That(cs, Does.Contain("var h = 0xFF;"));
    Assert.That(cs, Does.Contain("var m = unchecked((int)0xFFFFFFFF);"));
    Assert.That(cs, Does.Contain("var b = 0b101;"));
    Assert.That(cs, Does.Contain("var o = 15;"));
    Assert.That(cs, Does.Contain("var l = 5L;"));
    Assert.That(cs, Does.Contain("var s = (short)3;"));
    Assert.That(cs, Does.Contain("var u = 7U;"));
    Assert.That(cs, Does.Contain("var dm = 1.5m;"));
    Assert.That(cs, Does.Contain("var c = 'x';"));
    Assert.That(cs, Does.Contain("var q = \"say \\\"hi\\\"\";"));
    Assert.That(cs, Does.Contain("var dt = new DateTime(2000, 1, 2);"));
    Assert.That(cs, Does.Contain("var tm = new DateTime(2000, 1, 2, 15, 4, 5);"));
  }

  [Test]
  public void Runtime_functions_and_constants() {
    var cs = Method("Dim s = \"Hello\"\nDim a = Len(s)\nDim b = Mid(s, 2, 3)\nDim c = UCase(s) & vbCrLf\nDim d = ChrW(65)\nDim e = Chr(66)\nDim arr() As Integer = {1, 2}\nDim f = UBound(arr)\nDim g = IIf(a > 1, \"y\", \"n\")\nDim t = Now\nDim n = ControlChars.Tab");
    Assert.That(cs, Does.Contain("var a = Strings.Len(s);"));
    Assert.That(cs, Does.Contain("var b = Strings.Mid(s, 2, 3);"));
    Assert.That(cs, Does.Contain("var c = Strings.UCase(s) + \"\\r\\n\";"));
    Assert.That(cs, Does.Contain("var d = (char)65;"));
    Assert.That(cs, Does.Contain("var e = 'B';"));
    Assert.That(cs, Does.Contain("var f = arr.GetUpperBound(0);"));
    Assert.That(cs, Does.Contain("var g = a > 1 ? \"y\" : \"n\";"));
    Assert.That(cs, Does.Contain("var t = DateTime.Now;"));
    Assert.That(cs, Does.Contain("var n = '\\t';"));
  }

  [Test]
  public void Exit_try_leaves_the_try_and_runs_finally() {
    var (cs, report) = VbTestConverter.Convert("""
      Public Module M
          Public Function Run() As String
              Dim log = ""
              Try
                  log &= "a"
                  If log.Length > 0 Then Exit Try
                  log &= "b"
              Finally
                  log &= "f"
              End Try
              Try
                  Throw New InvalidOperationException()
              Catch ex As InvalidOperationException
                  log &= "c"
                  Exit Try
                  log &= "x"
              End Try
              Return log & "e"
          End Function
      End Module
      """);

    Assert.Multiple(() => {
      Assert.That(VbTestConverter.Run(cs, "M", "Run"), Is.EqualTo("afce"));
      Assert.That(report.Items.Where(i => i.Item == "Exit Try"), Is.Empty);
    });
  }

  [Test]
  public void Extension_methods_become_this_parameters_and_are_called_as_members() {
    var (cs, report) = VbTestConverter.Convert("""
      Imports System.Runtime.CompilerServices

      Public Module Text
          <Extension()>
          Public Function Twice(s As String, Optional separator As String = "") As String
              Return s & separator & s
          End Function

          <System.Runtime.CompilerServices.Extension>
          Public Sub Grow(ByRef n As Integer)
              n += 1
          End Sub
      End Module

      Public Module M
          Public Function Run() As String
              Dim n = 1
              n.Grow()
              Return "ab".Twice("-") & Twice("c") & n
          End Function
      End Module
      """);

    Assert.Multiple(() => {
      Assert.That(cs, Does.Contain("public static string Twice(this string s, string separator = \"\")"));
      Assert.That(cs, Does.Contain("public static void Grow(this ref int n)"));
      Assert.That(cs, Does.Not.Contain("[Extension"));
      Assert.That(VbTestConverter.Run(cs, "M", "Run"), Is.EqualTo("ab-abcc2"));
      Assert.That(report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty);
    });
  }

  [Test]
  public void Imports_of_a_module_or_class_become_using_static_and_reach_its_members() {
    var (cs, report) = VbTestConverter.Convert("""
      Imports App.Tools
      Imports System.Math

      Public Module Tools
          Public Function Twice(x As Integer) As Integer
              Return x * 2
          End Function
      End Module

      Public Class Calc
          Public Shared Function Run() As String
              Return CStr(Twice(2) + Sqrt(9))
          End Function
      End Class
      """);

    Assert.Multiple(() => {
      // The converter already names the project's module at the call, so its import goes as unused.
      Assert.That(cs, Does.Not.Contain("using App.Tools;"));
      Assert.That(cs, Does.Contain("using static System.Math;"));
      Assert.That(VbTestConverter.Run(cs, "Calc", "Run"), Is.EqualTo("7"));
      Assert.That(report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty);
    });
  }

  [Test]
  public void Project_imports_reach_a_file_that_holds_only_assembly_attributes() {
    var (cs, report) = VbTestConverter.Convert("""
      Imports System.Reflection

      <Assembly: AssemblyTitle("App")>
      <Assembly: CLSCompliant(True)>
      """);

    VbTestConverter.AssertCompiles(cs);
    Assert.Multiple(() => {
      Assert.That(cs, Does.Contain("[assembly: CLSCompliant(true)]"));
      Assert.That(cs.Split('\n').Where(l => l.StartsWith("using ", StringComparison.Ordinal)).Select(l => l.Trim()), Is.EqualTo(new[] { "using System;", "using System.Reflection;" }));
      Assert.That(report.Items, Is.Empty);
    });
  }

  [Test]
  public void Mid_statement_replaces_characters_in_place() {
    var (cs, report) = VbTestConverter.Convert("""
      Public Class Box
          Public Property Text As String = "hello"
      End Class

      Public Module M
          Public Function Run() As String
              Dim s = "abcdef"
              Mid(s, 2, 3) = "XYZW"
              Mid(s, 5) = "123"
              Dim b As New Box()
              Mid(b.Text, 1, 1) = "J"
              Return s & " " & b.Text
          End Function
      End Module
      """);

    Assert.Multiple(() => {
      Assert.That(VbTestConverter.Run(cs, "M", "Run"), Is.EqualTo("aXYZ12 Jello"));
      Assert.That(report.Items.Where(i => i.Item == "Mid statement"), Is.Empty);
    });
  }

  [Test]
  public void Multi_line_string_keeps_its_line_breaks() {
    var (cs, report) = VbTestConverter.Convert("Public Module M\r\n    Public Function Run() As String\r\n        Return \"one\r\ntwo \"\"q\"\"\" & $\"{1}\r\n{2}\"\r\n    End Function\r\nEnd Module\r\n");

    Assert.Multiple(() => {
      Assert.That(VbTestConverter.Run(cs, "M", "Run"), Is.EqualTo("one\r\ntwo \"q\"1\r\n2"));
      Assert.That(report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty);
    });
  }

  [Test]
  public void Error_statement_raises_the_visual_basic_runtime_error() {
    var (cs, report) = VbTestConverter.Convert("""
      Public Module M
          Public Function Run() As String
              Try
                  Error 5
              Catch ex As ArgumentException
                  Return "argument"
              End Try
              Return "none"
          End Function
      End Module
      """);

    Assert.Multiple(() => {
      Assert.That(VbTestConverter.Run(cs, "M", "Run"), Is.EqualTo("argument"));
      Assert.That(report.Items.Where(i => i.Item == "Error"), Is.Empty);
    });
  }

  [Test]
  public void Msg_box_becomes_message_box_show() {
    var cs = Method("If MsgBox(\"Save?\", MsgBoxStyle.YesNo Or MsgBoxStyle.Question, \"App\") = MsgBoxResult.Yes Then\nEnd If");
    Assert.That(cs, Does.Contain("MessageBox.Show(\"Save?\", \"App\", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes"));
  }

  [Test]
  public void End_closes_the_open_forms_before_it_ends_the_process() {
    var (cs, report) = VbTestConverter.Convert("Module M\nSub Quit()\nEnd\nEnd Sub\nEnd Module");
    VbTestConverter.AssertCompiles(cs);
    Assert.That(cs, Does.Match(@"Application\.Exit\(\);\s+Environment\.Exit\(0\);"));
    var item = report.Items.Single(i => i.Item == "End");
    Assert.That(item.Outcome, Is.EqualTo(MigrationOutcome.Adjusted));
    Assert.That(item.Line, Is.EqualTo(3));
    Assert.That(item.Detail, Does.Contain("FormClosing"));
  }

  [Test]
  public void Msg_box_with_the_style_as_a_number_becomes_message_box_show() {
    var (cs, report) = VbTestConverter.Convert("""
      Imports System.Windows.Forms
      Module M
          Sub Run()
              If MsgBox("Save?", 4 + 32, "App") = MsgBoxResult.Yes Then
              End If
              MsgBox("Done", &H40, "App")
              MsgBox("Sure?", MsgBoxStyle.OkCancel + 48)
              MsgBox("Help", 4 + 256)
          End Sub
      End Module
      """);
    VbTestConverter.AssertCompiles(cs);

    Assert.Multiple(() => {
      Assert.That(cs, Does.Contain("MessageBox.Show(\"Save?\", \"App\", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes"));
      Assert.That(cs, Does.Contain("MessageBox.Show(\"Done\", \"App\", MessageBoxButtons.OK, MessageBoxIcon.Information);"));
      Assert.That(cs, Does.Contain("MessageBox.Show(\"Sure?\", \"\", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning);"));
      // A default button MessageBox.Show is not given here stays the Visual Basic call, with the number cast as Visual Basic did.
      Assert.That(cs, Does.Contain("Interaction.MsgBox(\"Help\", (MsgBoxStyle)(4 + 256));"));
      Assert.That(report.Items.Count(i => i.Item == "MsgBox" && i.Outcome == MigrationOutcome.NeedsAttention), Is.EqualTo(1));
    });
  }

  [Test]
  public void Element_access_calls_without_parentheses_and_default_properties() {
    var cs = Method("Dim list As New List(Of String) From {\"a\"}\nDim first = list(0)\nDim n = list.Count\nDim s = list(0).ToUpper\nDim box As New ListBox()\nDim item = box.Items(0)\nDim dict As New Dictionary(Of String, Integer)\nDim v = dict.Item(\"k\")");
    Assert.That(cs, Does.Contain("var first = list[0];"));
    Assert.That(cs, Does.Contain("var s = list[0].ToUpper();"));
    Assert.That(cs, Does.Contain("var item = box.Items[0];"));
    Assert.That(cs, Does.Contain("var v = dict[\"k\"];"));
  }

  [Test]
  public void Names_take_the_declared_case() {
    var cs = Compiled("Class Counter\nPublic Total As Integer\nSub Add()\ntotal = TOTAL + 1\nEnd Sub\nEnd Class\nModule Use\nSub Run()\nDim c As New counter()\nc.add()\nDim s = c.ToString().length\nEnd Sub\nEnd Module");
    Assert.That(cs, Does.Contain("Total = Total + 1;"));
    Assert.That(cs, Does.Contain("var c = new Counter();"));
    Assert.That(cs, Does.Contain("c.Add();"));
    Assert.That(cs, Does.Contain("c.ToString().Length"));
  }

  [Test]
  public void Lambdas_ternaries_and_interpolated_strings() {
    var cs = Method("Dim f = Function(x As Integer) x * 2\nDim g As Action(Of Integer) = Sub(x) Console.WriteLine(x)\nDim h As Func(Of Integer, Integer) = Function(x)\nReturn x + 1\nEnd Function\nDim s As String = Nothing\nDim t = If(s, \"none\")\nDim k = 3\nDim u = If(k > 1, \"many\", \"one\")\nDim i = $\"{k,4:D2} {s}\"");
    Assert.That(cs, Does.Contain("var f = (int x) => x * 2;"));
    Assert.That(cs, Does.Contain("Action<int> g = x => Console.WriteLine(x);"));
    Assert.That(cs, Does.Contain("return x + 1;"));
    Assert.That(cs, Does.Contain("var t = s ?? \"none\";"));
    Assert.That(cs, Does.Contain("var u = k > 1 ? \"many\" : \"one\";"));
    Assert.That(cs, Does.Contain("var i = $\"{k,4:D2} {s}\";"));
  }

  [Test]
  public void Object_collection_and_array_creation() {
    var cs = Method("Dim p As New Point(1, 2)\nDim q = New Point() With {.X = 3}\nDim l = New List(Of Integer) From {1, 2}\nDim d = New Dictionary(Of String, Integer) From {{\"a\", 1}}\nDim a = New Integer() {1, 2}\nDim m = New Integer(,) {{1, 2}, {3, 4}}\nDim z = New Byte(9) {}\nDim anon = New With {.Id = 1}");
    Assert.That(cs, Does.Contain("var p = new Point(1, 2);"));
    Assert.That(cs, Does.Contain("var q = new Point() { X = 3 };"));
    Assert.That(cs, Does.Contain("var l = new List<int>() { 1, 2 };"));
    Assert.That(cs, Does.Contain("var d = new Dictionary<string, int>() { { \"a\", 1 } };"));
    Assert.That(cs, Does.Contain("var a = new int[] { 1, 2 };"));
    Assert.That(cs, Does.Contain("var m = new int[,] { { 1, 2 }, { 3, 4 } };"));
    Assert.That(cs, Does.Contain("var z = new byte[10];"));
    Assert.That(cs, Does.Contain("var anon = new { Id = 1 };"));
  }

  [Test]
  public void Get_type_name_of_and_generic_types() {
    var cs = Method("Dim t = GetType(List(Of ))\nDim n = NameOf(Run)\nDim max = Integer.MaxValue\nDim e = String.Empty");
    Assert.That(cs, Does.Contain("var t = typeof(List<>);"));
    Assert.That(cs, Does.Contain("var n = nameof(Run);"));
    Assert.That(cs, Does.Contain("var max = int.MaxValue;"));
    Assert.That(cs, Does.Contain("var e = string.Empty;"));
  }

  // ---- Forms --------------------------------------------------------------------------------------------

  private const string Designer = """
    <Global.Microsoft.VisualBasic.CompilerServices.DesignerGenerated()>
    Partial Class MainForm
        Inherits System.Windows.Forms.Form

        Private components As System.ComponentModel.IContainer

        <System.Diagnostics.DebuggerStepThrough()>
        Private Sub InitializeComponent()
            btnOk = New Button()
            SuspendLayout()
            '
            'btnOk
            '
            btnOk.Location = New Point(10, 10)
            btnOk.Name = "btnOk"
            btnOk.Text = "OK"
            '
            'MainForm
            '
            ClientSize = New Size(200, 100)
            Controls.Add(btnOk)
            Name = "MainForm"
            ResumeLayout(False)
        End Sub

        Friend WithEvents btnOk As Button
    End Class
    """;

  private const string Code = """
    Public Class MainForm
        Private Sub btnOk_Click(sender As Object, e As EventArgs) Handles btnOk.Click
            Other.Show()
        End Sub

        Private Sub MainForm_Load(sender As Object, e As EventArgs) Handles MyBase.Load
        End Sub
    End Class

    Public Class Other
        Inherits Form
    End Class
    """;

  [Test]
  public void Designer_code_is_qualified_and_handles_join_initialize_component() {
    var (files, report) = VbTestConverter.ConvertProject(new Dictionary<string, string> { ["MainForm.Designer.vb"] = Designer, ["MainForm.vb"] = Code });
    VbTestConverter.AssertCompiles([.. files.Values]);
    var designer = files["MainForm.Designer.vb"];
    Assert.That(designer, Does.Contain("this.btnOk = new Button();"));
    Assert.That(designer, Does.Contain("this.SuspendLayout();"));
    Assert.That(designer, Does.Contain("this.ClientSize = new Size(200, 100);"));
    Assert.That(designer, Does.Contain("this.Controls.Add(this.btnOk);"));
    // A component's subscription follows the statements that set it up, as in C# designer code.
    Assert.That(designer.IndexOf("this.btnOk.Click += this.btnOk_Click;", StringComparison.Ordinal),
      Is.GreaterThan(designer.IndexOf("this.btnOk.Text = \"OK\";", StringComparison.Ordinal)).And.LessThan(designer.IndexOf("this.ClientSize", StringComparison.Ordinal)));
    Assert.That(designer, Does.Contain("this.Load += this.MainForm_Load;"));
    Assert.That(designer, Does.Not.Contain("DesignerGenerated"));
    var code = files["MainForm.vb"];
    Assert.That(code, Does.Contain("public MainForm()"));
    Assert.That(code, Does.Contain("InitializeComponent();"));
    Assert.That(report.Items.Where(i => i.Item == "btnOk.Click").Select(i => (i.File, i.Line)), Is.EqualTo(new[] { ("MainForm.vb", 2) }));
  }

  [Test]
  public void Default_form_instance_becomes_a_static_default_property() {
    var (files, _) = VbTestConverter.ConvertProject(new Dictionary<string, string> { ["MainForm.Designer.vb"] = Designer, ["MainForm.vb"] = Code });
    var code = files["MainForm.vb"];
    Assert.That(code, Does.Contain("Other.Default.Show();"));
    Assert.That(code, Does.Contain("public static Other Default"));
    Assert.That(code, Does.Contain("_defaultInstance.IsDisposed"));
  }

  [Test]
  public void My_namespace_maps_to_the_bcl() {
    var cs = Method("Dim t = My.Computer.FileSystem.FileExists(\"a.txt\")\nDim n = My.Computer.Name\nDim u = My.User.Name\nMy.Application.DoEvents()");
    Assert.That(cs, Does.Contain("var t = File.Exists(\"a.txt\");"));
    Assert.That(cs, Does.Contain("var n = Environment.MachineName;"));
    Assert.That(cs, Does.Contain("var u = Environment.UserName;"));
    Assert.That(cs, Does.Contain("Application.DoEvents();"));
  }

  // ---- Comments and directives ----------------------------------------------------------------------

  [Test]
  public void Comments_doc_comments_regions_and_symbolic_if_are_kept() {
    var cs = Compiled("""
      ' File header
      Module M
          #Region "Helpers"
          ''' <summary>Does it.</summary>
          Sub Run() ' trailing
              ' inside
      #If DEBUG Then
              Console.WriteLine("debug")
      #Else
              Console.WriteLine("release")
      #End If
          End Sub
          #End Region
      End Module
      """);
    Assert.That(cs, Does.StartWith("// File header"));
    Assert.That(cs, Does.Contain("#region Helpers"));
    Assert.That(cs, Does.Contain("/// <summary>Does it.</summary>"));
    Assert.That(cs, Does.Contain("// trailing"));
    Assert.That(cs, Does.Contain("// inside"));
    Assert.That(cs, Does.Contain("#if DEBUG"));
    Assert.That(cs, Does.Contain("#else"));
    Assert.That(cs, Does.Contain("#endregion"));
  }

  [Test]
  public void Evaluated_if_keeps_only_the_taken_branch_and_reports_it() {
    var (cs, report) = VbTestConverter.Convert("Module M\nSub Run()\n#If CONFIG = \"Release\" Then\nConsole.WriteLine(1)\n#Else\nConsole.WriteLine(2)\n#End If\nEnd Sub\nEnd Module");
    Assert.That(cs, Does.Contain("Console.WriteLine(1);"));
    Assert.That(cs, Does.Not.Contain("Console.WriteLine(2)"));
    Assert.That(report.Items.Any(i => i.Item == "#If"));
  }
}
