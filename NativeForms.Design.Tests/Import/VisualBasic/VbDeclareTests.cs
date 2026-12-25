namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// <c>Declare</c> to source-generated P/Invoke (#620). The marshalling the Visual Basic compiler gives a
/// <c>Declare</c> (read from its output): <c>SetLastError</c> always, the exact name for <c>Ansi</c> and
/// <c>Unicode</c>, A/W probing only for <c>Auto</c>, Win32 <c>BOOL</c> for <c>Boolean</c>, <c>VBByRefStr</c>
/// for <c>ByVal String</c> and a BSTR for <c>ByRef String</c>.
/// </summary>
[TestFixture]
internal sealed class VbDeclareTests {
  private static (string CSharp, MigrationReport Report) Converted(string vb) {
    var (cs, report) = VbTestConverter.Convert(vb);
    VbTestConverter.AssertCompiles(libraryImports: true, cs);
    return (cs, report);
  }

  private static MigrationItem Item(MigrationReport report, string name) => report.Items.Single(i => i.Item == (name.Contains(' ') ? name : "Declare " + name));

  [Test]
  public void Ansi_declare_becomes_a_library_import_with_the_exact_name_and_ansi_strings() {
    var (cs, report) = Converted("""
      Module Native
          Declare Function FindWindow Lib "user32" Alias "FindWindowA" (ByVal className As String, ByVal title As String) As IntPtr
          Private Declare Function IsWindowVisible Lib "user32.dll" (ByVal hWnd As IntPtr) As Boolean
          Declare Sub Sleep Lib "kernel32" (ByVal ms As Integer)
      End Module
      """);
    Assert.That(cs, Does.Contain("static partial class Native"));
    Assert.That(cs, Does.Contain("[LibraryImport(\"user32\", EntryPoint = \"FindWindowA\", SetLastError = true, StringMarshalling = StringMarshalling.Custom, StringMarshallingCustomType = typeof(AnsiStringMarshaller))]"));
    Assert.That(cs, Does.Contain("public static partial IntPtr FindWindow(string className, string title);"));
    Assert.That(cs, Does.Contain("[LibraryImport(\"user32.dll\", SetLastError = true)]"));
    Assert.That(cs, Does.Contain("[return: MarshalAs(UnmanagedType.Bool)]"));
    Assert.That(cs, Does.Contain("private static partial bool IsWindowVisible(IntPtr hWnd);"));
    Assert.That(cs, Does.Contain("public static partial void Sleep(int ms);"));
    Assert.That(cs, Does.Not.Contain("DllImport"));
    Assert.That(Item(report, "Sleep").Outcome, Is.EqualTo(MigrationOutcome.Mapped));
    // Visual Basic hands a ByVal String over as a buffer and copies it back; the LibraryImport does not.
    Assert.That(Item(report, "FindWindow"), Has.Property("Outcome").EqualTo(MigrationOutcome.Adjusted).And.Property("Detail").Contains("copied"));
  }

  [Test]
  public void Unicode_declare_marshals_utf16_and_boolean_parameters_as_win32_bool() {
    var (cs, _) = Converted("""
      Module Native
          Declare Unicode Function SetWindowText Lib "user32" Alias "SetWindowTextW" (ByVal hWnd As IntPtr, ByVal text As String) As Boolean
          Declare Unicode Function EnableWindow Lib "user32" (ByVal hWnd As IntPtr, ByVal enable As Boolean) As Boolean
      End Module
      """);
    Assert.That(cs, Does.Contain("[LibraryImport(\"user32\", EntryPoint = \"SetWindowTextW\", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]"));
    Assert.That(cs, Does.Contain("public static partial bool EnableWindow(IntPtr hWnd, [MarshalAs(UnmanagedType.Bool)] bool enable);"));
  }

  [Test]
  public void Auto_declare_names_the_wide_export_the_runtime_looked_up() {
    var (cs, report) = Converted("""
      Module Native
          Declare Auto Function MessageBox Lib "user32.dll" (ByVal hWnd As IntPtr, ByVal text As String, ByVal caption As String, ByVal type As UInteger) As Integer
          Declare Auto Function GetTickCount Lib "kernel32" () As Integer
      End Module
      """);
    Assert.That(cs, Does.Contain("[LibraryImport(\"user32.dll\", EntryPoint = \"MessageBoxW\", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]"));
    Assert.That(cs, Does.Contain("[LibraryImport(\"kernel32\", SetLastError = true)]"));
    Assert.That(Item(report, "MessageBox").Detail, Does.Contain("MessageBoxW"));
  }

  [Test]
  public void ByRef_values_arrays_and_blittable_structures_stay_library_imports() {
    var (cs, _) = Converted("""
      Imports System.Runtime.InteropServices
      Structure POINT
          Public X As Integer
          Public Y As Integer
      End Structure
      Structure RECT
          Public TopLeft As POINT
          Public BottomRight As POINT
      End Structure
      Enum Show
          Hide = 0
          Normal = 1
      End Enum
      Class Native
          Declare Function GetWindowRect Lib "user32" (ByVal hWnd As IntPtr, ByRef r As RECT) As Boolean
          Declare Function GetCursorPos Lib "user32" (<Out> ByRef x As Long) As Boolean
          Declare Function ShowWindow Lib "user32" (ByVal hWnd As IntPtr, ByVal how As Show) As Boolean
          Declare Sub Fill Lib "native" (ByVal values() As Integer, ByVal count As Integer)
      End Class
      """);
    Assert.That(cs, Does.Contain("internal partial class Native"));
    Assert.That(cs, Does.Contain("public static partial bool GetWindowRect(IntPtr hWnd, ref RECT r);"));
    Assert.That(cs, Does.Contain("public static partial bool GetCursorPos(out long x);"));
    Assert.That(cs, Does.Contain("public static partial bool ShowWindow(IntPtr hWnd, Show how);"));
    Assert.That(cs, Does.Contain("public static partial void Fill(int[] values, int count);"));
    Assert.That(cs, Does.Not.Contain("DllImport"));
  }

  [Test]
  public void What_a_library_import_cannot_marshal_stays_a_dll_import_reported_as_not_aot_safe() {
    var (cs, report) = Converted("""
      Imports System.Text
      Structure Named
          Public Id As Integer
          Public Name As String
      End Structure
      Delegate Function EnumProc(ByVal hWnd As IntPtr, ByVal lParam As IntPtr) As Boolean
      Module Native
          Declare Auto Function GetWindowText Lib "user32" (ByVal hWnd As IntPtr, ByVal text As StringBuilder, ByVal max As Integer) As Integer
          Declare Function EnumWindows Lib "user32" (ByVal callback As EnumProc, ByVal lParam As IntPtr) As Boolean
          Declare Sub Describe Lib "native" (ByRef item As Named)
          Declare Unicode Sub Rename Lib "native" (ByRef name As String)
      End Module
      """);
    Assert.That(cs, Does.Contain("[DllImport(\"user32\", SetLastError = true, CharSet = CharSet.Auto)]"));
    Assert.That(cs, Does.Contain("public static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int max);"));
    Assert.That(cs, Does.Contain("[DllImport(\"user32\", SetLastError = true, CharSet = CharSet.Ansi, ExactSpelling = true)]"));
    Assert.That(cs, Does.Contain("public static extern void Describe(ref Named item);"));
    // ByRef String: Visual Basic passes a BSTR for Unicode, a C# ref string would pass a char**.
    Assert.That(cs, Does.Contain("public static extern void Rename([MarshalAs(UnmanagedType.BStr)] ref string name);"));
    Assert.That(cs, Does.Contain("partial class Native"));
    foreach (var name in new[] { "GetWindowText", "EnumWindows", "Describe", "Rename" })
      Assert.That(Item(report, name), Has.Property("Outcome").EqualTo(MigrationOutcome.NeedsAttention).And.Property("Detail").Contains("NativeAOT"), name);
  }

  [Test]
  public void Dll_import_method_becomes_a_library_import_with_the_settings_it_names() {
    // PassByCode (MIT), ExtraBlackUI.Helper.vb: the empty body is never run, the runtime calls the library.
    var (cs, report) = Converted("""
      Imports System.Runtime.InteropServices
      Module ExtraBlackNativeHelper
          <DllImport("user32.dll", CharSet:=CharSet.Auto, SetLastError:=False)>
          Private Function SendMessage(ByVal hWnd As IntPtr,
                                       ByVal Msg As UInteger,
                                       ByVal wParam As UInteger,
                                       <MarshalAs(UnmanagedType.LPWStr)> ByVal lParam As String) As IntPtr
          End Function
      End Module
      Class Shell
          <DllImport("native", CallingConvention:=CallingConvention.Cdecl)>
          Shared Function Twice(ByVal x As Integer) As Integer
          End Function
          <DllImport("native")>
          Shared Function Find(ByVal name As String, ByRef found As String) As Integer
          End Function
      End Class
      """);
    Assert.That(cs, Does.Contain("[LibraryImport(\"user32.dll\", EntryPoint = \"SendMessageW\", StringMarshalling = StringMarshalling.Utf16)]"));
    Assert.That(cs, Does.Contain("private static partial IntPtr SendMessage(IntPtr hWnd, uint Msg, uint wParam, [MarshalAs(UnmanagedType.LPWStr)] string lParam);"));
    Assert.That(cs, Does.Not.Contain("return default"));
    // A DllImport passes a ByRef String as it is, which a LibraryImport does too; the runtime also tried FindA.
    Assert.That(cs, Does.Contain("public static partial int Find(string name, ref string found);"));
    Assert.That(Item(report, "DllImport Find").Detail, Does.Contain("FindA"));
    Assert.That(cs, Does.Contain("[DllImport(\"native\", CallingConvention = CallingConvention.Cdecl)]"));
    Assert.That(cs, Does.Contain("public static extern int Twice(int x);"));
    Assert.That(Item(report, "DllImport Twice").Outcome, Is.EqualTo(MigrationOutcome.NeedsAttention));
  }
}
