using System.Runtime.InteropServices;

namespace Hawkynt.NativeForms.Designer;

/// <summary>
/// Lets the designer print to the console it was started from. On Windows it is a GUI program, which
/// gets no console of its own, so <c>--help</c> and argument errors would vanish without this.
/// </summary>
internal static partial class ConsoleOutput {
  private const int AttachParentProcess = -1;

  /// <summary>Attaches to the parent's console on Windows; elsewhere the console is already there.</summary>
  public static void AttachToParent() {
    if (OperatingSystem.IsWindows())
      AttachConsole(AttachParentProcess);
  }

  [LibraryImport("kernel32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  private static partial bool AttachConsole(int processId);
}
