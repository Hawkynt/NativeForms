# Importing Visual Basic projects

The importer accepts a `.vbproj`, or a solution that contains one, next to C# projects (#474),
including the `<VisualStudioProject>` format of Visual Studio .NET 2002 and 2003 (#590). It converts
each Visual Basic project to a C# project first and then runs the WinForms import on the result, exactly as
for a project written in C#. The conversion needs no Visual Basic compiler and no third-party converter:
`NativeForms.Design/Import/VisualBasic` holds a lexer and parser for Visual Basic 16.9 (following the
[Visual Basic Language Specification](https://learn.microsoft.com/dotnet/visual-basic/reference/language-specification/)),
a converter that writes C# text, and a repair pass that compiles the result with the C# compiler and
completes what depends on types the Visual Basic syntax does not show.

Everything the conversion changes in meaning, or leaves for you, is in the migration report with the
Visual Basic file and line. A statement or declaration it cannot convert stays in the file as Visual Basic
under `#if VISUALBASIC_ORIGINAL`, so nothing is lost and the rest of the file still compiles.

## The pipeline

1. **Lexing** keeps every comment, blank line and directive as trivia with its line, joins explicit and
   implicit line continuations, and evaluates `#If` with the project's constants (`CONFIG` is `Release`,
   `TARGET`, `_MyType`, `VBC_VER`, `TRACE` and the project's `DefineConstants`). A `#If` that only names
   symbols stays a C# `#if`; any other keeps only the branch it takes, and the report says so.
2. **Parsing** builds a syntax tree with positions for every declaration, statement and expression. A line
   it cannot read becomes an error node, reported as `Syntax`, and parsing goes on with the next line.
3. **Binding** collects the project's namespaces, types, modules and members, with `Imports`, the project's
   imports and the root namespace, so names take their declared spelling (Visual Basic ignores case, C# does
   not) and module members are qualified where C# needs it.
4. **Conversion** writes the C# for each file, two passes over the project: the first records what other
   files need (a form used through its default instance), the second writes and reports.
5. **Repair** compiles the converted project against the .NET desktop reference assemblies and the
   project's references, and fixes what the errors point at, repeating until nothing changes: calls that are
   element accesses, methods called without parentheses, names in another case, partially qualified
   namespaces (`IO.File` under `Imports System`), the sources, join keys and lambdas of queries, enums beside numbers, and implicit
   conversions, which become Visual Basic's explicit ones. Integer and floating division, `\` and `Not` on
   operands of unknown type are settled here.
6. **Project conversion** turns the `.vbproj` into a `.csproj` (Visual Basic properties, imports and
   generated items removed, `My Project` designer files replaced), renames project references and solution
   entries, and writes `Program.cs` when Visual Basic generated the entry point.

## What converts

| Visual Basic | C# |
|---|---|
| `Module` | `static class`; members reached from other types through the module name |
| `Shared`, `Friend`, `Overloads`, `Shadows`, `Overridable`, `NotInheritable`, `MustInherit` | `static`, `internal`, (dropped), `new`, `virtual`, `sealed`, `abstract` |
| Default access (`Dim` fields private, structure fields and methods public, types internal) | the same access written out |
| `Sub New`, `MyBase.New(…)`, `Me.New(…)` | constructor with `: base(…)` / `: this(…)` |
| Designer form without `Sub New` | constructor that calls `InitializeComponent` |
| `Handles x.Event` on a designer field | `+=` in `InitializeComponent`, after the statements that set the component up |
| `Handles Me.Event`, `MyBase.Event` | `+=` in `InitializeComponent`, or in the constructor |
| `WithEvents` field with `Handles` | property that moves the subscriptions when the field changes |
| `AddHandler`, `RemoveHandler`, `AddressOf` | `+=`, `-=`, method group (a lambda for a handler without parameters) |
| `Event E(args)` | delegate `EEventHandler` and an `event` |
| `RaiseEvent E(…)` | `E?.Invoke(…)` |
| `Custom Event` | `event` with `add`/`remove`, the `RaiseEvent` accessor as method `RaiseE` |
| `Implements I.M` under another name | explicit implementation that calls the method |
| `Property P(i)` with parameters | `GetP(i)` / `SetP(i, value)` |
| `Default Property Item(i)` | indexer `this[i]` |
| `Optional x = 1`, `ByRef`, `ParamArray`, named arguments `x:=1` | default value, `ref` (at every call), `params`, `x: 1` |
| Function name assigned as result | local `result`, returned at the end and by `Exit Function` |
| `Static` local | private field named after the method (reported) |
| `Dim a(5)` (upper bound) | `new T[6]` |
| `ReDim`, `ReDim Preserve` | new array, `Array.Resize`; a multi-dimensional `ReDim Preserve` calls `Utils.CopyArray` as the Visual Basic compiler does (only the last dimension may change) |
| `For … Step`, `For Each`, `Do While/Until … Loop`, `Do … Loop While/Until`, `While` | `for` (bounds and step evaluated once), `foreach`, `while`, `do … while` |
| `Exit For/Do/While/Select`, `Continue For/Do/While` | `break`, `continue`, or `goto` to a label for an outer loop |
| `If c Then : a : Else : b : End If`, `If c Then SyncLock x : … : End SyncLock` | the block `if` the colons make, and blocks inside a single-line `If` |
| `Select Case` with constants, ranges `1 To 5`, `Is > 100` | `switch` with patterns; otherwise an `if` chain. A label that is no C# constant or repeats another becomes `case var value when value == limit:`; a label of another type converts to the selector's type (`Case 5` beside a string is `"5"`), as in Visual Basic |
| `With` | the target named once (a local `withObject` for an expression) |
| `Using`, `SyncLock`, `Try … Catch … When … Finally` | `using`, `lock`, `try … catch … when … finally` |
| `On Error GoTo handler` before the method's `Exit`, after any statements | `try` around the rest of the body, `catch (Exception ex)` that sets `Err` as the runtime does (`ProjectData.SetProjectError`), so `Err.Number` and `Err.Description` are Visual Basic's; a handler ending in `Resume exitLabel` runs the statements at that label after the `try`/`catch` |
| `On Error Resume Next` before simple statements, declarations, `Return` and `If` blocks | each statement in its own `try`/`catch`; a failing `If` or `ElseIf` condition enters its block, a failed initializer or assignment leaves the old value, a failed `Return` returns the function's current value (as in Visual Basic) |
| `/` on integers, `\`, `Mod`, `^` | `(double)a / b`, integer `/` (`Conversions.ToLong` for other types), `%`, `Math.Pow` |
| `&`, `&=` | `+` with a string operand, otherwise `string.Concat`; an enum joins as its number, a date through `Conversions.ToString` (no time at midnight), an `Object` through `LateBound.Text` |
| `+`, `-`, `*`, `/`, `<`, `=` with a string and a number: `"3" + 4`, `text > 5` | the number the string holds, `Conversions.ToDouble(text) > 5`; `+` joins only two strings |
| Arithmetic on an `Object`: `o + 1`, `cell.Value -= 1`, `Not o` | `LateBound.Add(o, 1)`, … of the compatibility package, which computes in the type Visual Basic picks at run time (reported as adjusted) |
| `Chr(a) + Chr(b)`, `ch & "b"c`, `ch += "b"c` on `Char` | text as in Visual Basic, `Strings.Chr(a).ToString() + Strings.Chr(b)`, `string.Concat(…)`: C# would add the character codes |
| `x -= 1.4` where the result does not fit `x` | `x = (int)Math.Round(x - 1.4)` |
| `And`, `Or`, `Xor`, `Not` | `&`, `\|`, `^`, `!` or `~` (by operand type) |
| `AndAlso`, `OrElse` | `&&`, `\|\|` |
| `s = ""`, `s <> Nothing` on strings | `string.IsNullOrEmpty(s)`, `!string.IsNullOrEmpty(s)` (Visual Basic treats `Nothing` as `""`) |
| `<`, `>` on strings | `string.CompareOrdinal`; with `Option Compare Text` culture comparisons ignoring case |
| An enum compared or computed with a number, a string or another enum: `level = 2`, `(flags And 2) = 2` | the enum's number, `(int)level == 2`, `((int)flags & 2) == 2` |
| An `Object` compared with anything: `o = True`, `o1 < o2`, `list.SelectedItem = "a"`, `Select Case o` | `LateBound.Equal(o, true)`, `case var value when LateBound.Equal(value, 1):` of the compatibility package, which compares by the types the values have at run time (reported as adjusted); a type of the project with its own operator is cast to |
| `Like` | `LikeOperator.LikeString` |
| `Is`, `IsNot`, `TypeOf … Is` | `is null`, `is not null`, `==`, or `ReferenceEquals` beside an `Object`, `is T` |
| `CInt`, `CLng`, `CShort`, `CByte` on floating values | `(int)Math.Round(x)`: rounding to even, as Visual Basic does |
| `CInt(o)`, `CStr(o)`, `CDbl(s)`, `CType` on strings and objects | `Conversions.ToInteger`, `ToString`, `ToDouble` (Visual Basic's parsing rules) |
| Integer arithmetic and conversions, which Visual Basic checks: `i + 1`, `CInt(someLong)` | the same operators and casts; the project gets `CheckForOverflowUnderflow`, so they throw the `OverflowException` they threw before. A configuration with `RemoveIntegerChecks` stays unchecked and wraps (see [Integer checks](#integer-checks)) |
| Arithmetic on `Byte`, `SByte`, `Short`, `UShort`: `b1 + b2` | `(byte)(b1 + b2)`: the result has the operands' type in Visual Basic, `int` in C# |
| `Not b`, `b << 1`, `b << n` on these types | `unchecked((byte)~b)`, `unchecked((byte)(b << 1))`, `unchecked((byte)(b << (n & 7)))`: they drop bits without a check, and the count is taken modulo the width |
| `DirectCast`, `TryCast` | cast, `as` |
| Implicit narrowing under `Option Strict Off` | the explicit Visual Basic conversion |
| `Nothing` for a value type | `default` |
| `If(a, b)`, `If(c, a, b)`, `IIf` | `a ?? b`, `c ? a : b` |
| Lambdas, `Function(x) …`, multi-line `Sub(x) … End Sub` | lambdas |
| `New T With {.X = 1}`, `From {…}`, `New With {.Id = 1}`, array literals | object, collection and anonymous initializers, `new T[] {…}` |
| Tuples: `(X As Integer, Y As Integer)`, `(1, "a")`, `(Value:=i, Square:=i * i)` | `(int X, int Y)`, `(1, "a")`, `(Value: i, Square: i * i)`; a value converts to the type its element has |
| `#1/2/2000#`, `&HFF`, `&B101`, `&O17`, `"x"c`, type suffixes | `new DateTime(…)`, hex, binary and decimal literals, `'x'`, C# suffixes or casts |
| String functions (`Len`, `Mid`, `Left`, `UCase`, `InStr`, …), `vbCrLf`, `ControlChars` | `Microsoft.VisualBasic.Strings` calls, character and string literals |
| String literal spanning lines (Visual Basic 14) | string literal with the same line breaks |
| `MsgBox`, `MsgBoxStyle` (named or as a number such as `4 + 32`, `&H40`), `MsgBoxResult` | `MessageBox.Show` with buttons and icon, `DialogResult`; a style `MessageBox` lacks (a default button, system modality) keeps `Interaction.MsgBox`, reported |
| `My.Settings` | the imported settings class (`My Project/Settings.settings`) |
| `My.Resources` | the generated resource accessor (`My Project/Resources.resx`) |
| `My.Forms.F`, `F.Show()` on a form type (default instance) | static `F.Default` property, created on first use and again after the form is disposed |
| `My.MyApplication.Log(…)`, `My.Helpers.F()`: a type the project declares in `Namespace My` | that type, like any other: the runtime's `My` members are only those the project does not declare |
| `My.Computer.FileSystem`, `My.Computer.Clipboard`, `My.Computer.Name`, `My.User.Name`, `My.Application.Info`, … | `File`, `Directory`, `Clipboard`, `Environment` and `Application` calls |
| `Declare Function`, `Declare Sub` | `[LibraryImport]` `static partial` method with the marshalling Visual Basic gave it: `SetLastError`, the exact name for `Ansi` and `Unicode`, the `W` export of a Windows library for `Auto`, ANSI or UTF-16 strings, `[MarshalAs(UnmanagedType.Bool)]` booleans; the project gets `AllowUnsafeBlocks`. A `StringBuilder`, `Object`, delegate, `ByRef String` or a structure with references keeps a `static extern` `[DllImport]`, reported |
| `<DllImport>` method with an empty body | the same `[LibraryImport]` with the attribute's `EntryPoint`, `CharSet` and `SetLastError`; `CallingConvention` and other settings a `LibraryImport` lacks keep a `static extern` `[DllImport]` |
| `<Extension>` method in a module | `this` parameter (`this ref` for `ByRef`), called as a member as before |
| The project's own `Imports` | a `using` in each file that uses it, a file of assembly attributes included |
| `Imports` of a module or class (`Imports System.Math`) | `using static`, reaching its shared members and nested types |
| `Exit Try` | `goto` to a label after the `try` statement, which runs `finally` on the way |
| `Mid(text, start, length) = value` | `StringType.MidStmtStr(ref text, start, length, value)`, the runtime helper the Visual Basic compiler calls; a property goes through a local |
| `Error number` | `throw ProjectData.CreateProjectError(number)`, the exception the runtime maps the number to, with `Err` set |
| XML literal `<a b=<%= x %>>text<%= y %></a>`, `<?xml …?>` document, `<!-- -->`, `<![CDATA[…]]>`, `<?pi …?>` | `new XElement("a", …)`, `XDocument`, `XComment`, `XCData`, `XProcessingInstruction`, built as Visual Basic builds them: whitespace-only text dropped, an attribute whose value is `Nothing` left out, `<a></a>` non-empty, prefixes resolved from the literal's `xmlns` attributes and `Imports <xmlns:p="…">` (declared on the root element) |
| XML axis properties `x.<a>`, `x...<a>`, `x.@a`, `x.@a = v`; `GetXmlNamespace(p)` | `x.Elements(name)`, `x.Descendants(name)`, `(string)x.Attribute(name)`, `x.SetAttributeValue(name, v)` (removes the attribute for `Nothing`); `XNamespace.Get("…")`. Element names take the imported default namespace, attribute names only an explicit prefix. On a sequence of elements `.Value` and `.@a` act on its first element (`FirstOrDefault()?.Value`) and `(i)` is `ElementAtOrDefault(i)`, as in Visual Basic |
| Query expressions, on one line or several: `From x In xs`, `Where`, `Order By`, `Let`, `Join`, `Select`, several range variables | the C# query expression; the `select` Visual Basic implies is written out, `new { x, y }` for several range variables. A declared type (`x As Long`) converts the elements as Visual Basic does |
| `Group x By k = x.Cat Into Group, Count(), Total = Sum(x.Price)`, `Group Join … Into` | `group x by x.Cat into Group`, `join … into Group`, with `let Count = Group.Count()` for each function that a later clause reads |
| `Distinct`, `Skip`, `Take`, `Skip While`, `Take While` | the operator called on the query so far, `(from … select …).Distinct()`; clauses after it go on with a new `from` |
| `Aggregate x In xs Into Sum(x.Price)`; as a clause inside a query | `xs.Sum(x => x.Price)`, several functions `new { Sum = …, Max = … }`; a `let` |
| A lambda as the result of a query, a `Let` or another lambda: `From x In xs Select Function(y As Integer) x * y` | the lambda cast to its delegate type, `select (Func<int, int>)((int y) => x * y)`; a parameter without a type is `object` |
| A range variable or another value without a place passed `ByRef`: `Select F(x)`, `F(7)` | a copy, as in Visual Basic: `F(ref new[] { x }[0])` |
| A property, or a variable of another type, passed `ByRef`: `F(box.Text)`, `If F(box.Text) Then` | a local that is written back after the call: `var text = box.Text; F(ref text); box.Text = text;`, inside an expression `(text = box.Text, F(ref text), box.Text = text).Item2` |
| A `For Each` variable that the loop assigns or passes `ByRef` | a variable of its own in the loop, `foreach (var wItem in words) { var w = wItem; …` |
| `q(i)` on a query result or another `IEnumerable(Of T)` | `q.ElementAtOrDefault(i)` |
| `o(i)`, `o(i) = v` on an `Object` | `LateBound.Index(o, i)`, `LateBound.SetIndex(o, [i], v)` of the compatibility package: arrays, strings, lists, dictionaries, name-value collections, data rows and records; the value converts to the element's type (reported as adjusted) |
| A member of an `Object` whose values all have one type: `sender.Left`, `o.Count` | that type: a local or private field is declared with it, otherwise the object is cast, `((Button)sender).Left` (reported as adjusted). The type comes from what the project assigns, passes, returns or puts into a collection, and for `sender` from the controls the handler is attached to. |
| Arithmetic on integers of such a member: `o.Count * 2` | `(long)((Box)o).Count * 2`, and `LateBound.Multiply(…)` where an `Object` takes the result or it can leave a `Long`: Visual Basic takes the next larger type. Where a small type takes it, `Dim n As Integer = o.Count * 2`, it overflows, with and without integer checks (`checked(…)`). A sum that always fits stays as it is. A shift of a sum that can widen is `LateBound.ShiftLeft(…)`, which drops the bits of the type the sum has then |
| `For Each item In o.Items`, `For Each s As String In o` on an `Object` | `foreach (var item in (IEnumerable)…)`; with a type, each element is converted, `.Cast<object>().Select(s => Conversions.ToString(s))` |
| A member that several types have, or of an object from outside the project | `LateMembers.Text(o)`, `LateMembers.SetText(o, v)`: a method at the end of the file that tests each type of the project, and of the projects it references, that has the member; another object throws the `MissingMemberException` of the Visual Basic runtime |
| A type nested in a module, named without the module | `Module.Type` |
| Optional `ByRef` parameters a call leaves out | a local with the parameter's default, as the Visual Basic compiler passes it |
| A field initializer that reads the instance: `Private _cells(_width) As Integer`, `= AddressOf Bump` | an assignment at the start of the constructor, in the order of the declarations |
| `AddHandler x.Tick, AddressOf OnTick` where the handler's parameters differ but convert | a lambda that converts them, as in Visual Basic |
| `_X`, the field behind an auto-implemented property `X` | the property; a `ReadOnly` one the code assigns this way gets a `private set` |
| A member named like its type: `Property Offset` in `Class Offset` | `OffsetMember`, wherever the project names it (reported): C# keeps the name for constructors |
| `Protected Overrides Sub Finalize()` | the finalizer `~T()`, without the call of `MyBase.Finalize()`, which C# makes itself |
| `Const` with `ChrW(27) & "x"` or `10 ^ -19` | `static readonly`, a local a variable: C# does not count these as constants |
| A type that a file's own `Imports` and the project's both name (`Timer`) | the file's own, through `using Timer = global::System.Threading.Timer;` |
| `XEvent` (the delegate behind an event) | the event itself, `X is not null` |
| `MyProject.ThreadSafeObjectProvider(Of T)`, `.GetInstance` | `ThreadLocal<T>`, `.Value` |
| `CallByName(o, "Name", CallType.Get / Let / Set / Method, args…)` with a literal name | the member access itself: `o.Name`, `o.Name = value;`, `o.Name(args)`, converted as if written so (an indexed property becomes its accessor call or indexer) |
| Comments, `'''` documentation comments, `#Region` | `//`, `///`, `#region` |

### Integer checks

`RemoveIntegerChecks` becomes `CheckForOverflowUnderflow` with the opposite value, in the configuration it was set for; a
project without it gets `CheckForOverflowUnderflow` `true`, because Visual Basic checks by default and C# does not. The
switch counts for the whole project: C# code you add later that relies on wrapping, such as a hash function, needs
`unchecked`. C# projects of the same solution keep their own setting.

A `Boolean` in arithmetic is a `Short` as in Visual Basic, `(short)(Conversions.ToShort(ok) + level)`, and an `SByte` beside an
`SByte`; beside a larger integer the result has that one's type.

### The application framework

The application framework (`MyType` `WindowsForms`, `My Project/Application.myapp` with `MySubMain`)
becomes `Program.cs`: visual styles, the main form (or its default instance), the splash screen, a
single-instance mutex and saving `My.Settings` on exit, as the framework did. When `ApplicationEvents.vb` handles an
event of `My.MyApplication`, or the application is single-instance, `Program.cs` also gets the part of
`MyApplication` that `WindowsFormsApplicationBase` provided: `Startup` before the main form is created
(`e.CommandLine`, `e.Cancel` ends the application), `Shutdown` after the main form closed,
`UnhandledException` for an exception the message loop or the start did not handle (`e.ExitApplication`;
not while a debugger is attached), `StartupNextInstance` in the running instance when the application
is started again (the second start hands over its command line through a named pipe; `e.BringToForeground`
restores and activates the main form) and `NetworkAvailabilityChanged` on the UI thread, with
`CommandLineArgs` and `MainForm`. Their event arguments, which only the Windows `Microsoft.VisualBasic.Forms`
assembly has, are declared in `My` beside it. `ShutdownMode` `AfterAllFormsClose` becomes an `ApplicationContext`
in `Program.cs` that, when the main form closes, makes another open form the main form, so the application ends
with its last form as the framework's own context did. A project whose
`StartupObject` names a form gets the `Main` Visual Basic generated for it. The start form is the one `Application.Designer.vb`
assigns to `Me.MainForm`, as the compiler reads that file and not `Application.myapp`; without it, the name in
`Application.myapp` counts below the root namespace (`App.MainForm` in the project `App` is `App.App.MainForm` where that exists). `My Project/AssemblyInfo.vb`
converts like any other file.

## What is reported and left for you

Each entry names the `.vb` file and line it is about and, as `convertedTo`, the line of the converted `.cs`
file. The report window opens that line. Entries the C# check and the C# import report in a converted file
name the `.vb` line it came from as `convertedFrom`.

- **Late binding** of members the project does not decide: the statement is kept aside, and the report names the reason.
  - *The object is a COM object*, from `CreateObject`, `GetObject`, `Type.GetTypeFromProgID` or a member of such an object: only `IDispatch` finds its
    members, and NativeAOT has no counterpart. The entry names the ProgID and what replaces it.
  - *The member is not public*: Visual Basic finds only public members at run time, so the original throws here.
  - *Several overloads*, one of which takes a type derived from the argument's: Visual Basic picks it by the value.
  - *An anonymous type*, *a type of a missing package*, or *no type with such a member*: cast the object to its type.
  - *A call with a lambda*, `o.Select(Function(x) …)`, that no method of a known type takes: Visual Basic finds no extension
    methods at run time, so the original throws here.
- **A library that calls a member of an `Object`**, for the types of a project that references it: the library cannot name them,
  so the converted call throws for one. The entry names the member, the types and their project; an interface in the library solves it.
  Comparisons, arithmetic and `o(i)` always convert; `o(i)` throws a `MissingMemberException` for a type with a default
  property that the import could not find out.
- **Unstructured error handling** other than the shapes above (loops or `Select Case` after `On Error Resume
  Next`, `Resume` and `Resume Next` in a handler, several handlers): the statement stays as Visual Basic.
- **XML literals that are not well-formed**: kept as Visual Basic.
- **A query `Join` whose `On` does not compare the joined collection with the query**: Visual Basic rejects it too; kept
  as Visual Basic.
- **Arrays with a lower bound** other than 0 (`Dim a(1 To 3)`): Visual Basic .NET rejects them (BC32059), so
  such a line is Visual Basic 6 code that never compiled; it is kept as Visual Basic and reported. `0 To n`
  converts.
- **`End`** becomes `Application.Exit()` then `Environment.Exit(0)`: the open forms close first, so their `FormClosing` and `FormClosed` handlers run; the process then ends even when a form cancelled, and as in Visual Basic the `Finally` blocks of the methods still running do not run.
- **`Option Explicit Off`**: undeclared variables need declarations.
- **`My` members** with no counterpart (`My.Computer.Network.DownloadFile`, `My.Computer.Audio`, …) stay as
  Visual Basic. `My.Computer.Registry` becomes `Microsoft.Win32.Registry`, reported as Windows only.
- **Runtime functions that rely on Windows or late binding** (`CreateObject`, `GetObject`, `CallByName`,
  `Shell`, `InputBox`, `GetSetting`, …) still call `Microsoft.VisualBasic.Interaction`, and are reported.
  `CallByName` with a member name that is not a literal finds the member through reflection, and `CreateObject` /
  `GetObject` make COM objects called through `IDispatch`: neither survives trimming or NativeAOT, and the report
  says so, with the BCL replacement for common ProgIDs (`WScript.Shell`, `Scripting.FileSystemObject`, the XMLHTTP
  objects, ADO).
- Optional `Date` parameters default to `DateTime.MinValue`: C# has no date constants.
- **`ByVal String` of a `Declare`**: Visual Basic hands it over as a buffer and copies what the function wrote
  back into the string; the `LibraryImport` passes it in only. A function that fills the string needs a
  `char[]` buffer.
- **A P/Invoke that keeps a `[DllImport]`** needs the runtime marshalling, which NativeAOT does not have for
  every type: give it blittable parameters (`IntPtr`, numbers, blittable structures) and a `LibraryImport`.

The converted project references `Microsoft.VisualBasic` only through the .NET runtime itself
(`Microsoft.VisualBasic.Core`): `Strings`, `Conversions` and `LikeOperator` ship with every .NET.
