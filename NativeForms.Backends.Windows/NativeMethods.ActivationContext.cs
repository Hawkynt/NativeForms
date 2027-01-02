using System.Runtime.InteropServices;

namespace Hawkynt.NativeForms.Backends.Windows;

/// <summary>The side-by-side activation context API that binds ComCtl32 version 6 (#602).</summary>
internal static unsafe partial class NativeMethods {
  /// <summary><c>lpResourceName</c> names the manifest resource inside <c>lpSource</c>.</summary>
  internal const uint ACTCTX_FLAG_RESOURCE_NAME_VALID = 0x008;

  /// <summary><c>lpAssemblyDirectory</c> is where private assemblies of the manifest are looked for.</summary>
  internal const uint ACTCTX_FLAG_ASSEMBLY_DIRECTORY_VALID = 0x004;

  /// <summary>The argument of <see cref="CreateActCtxW"/>.</summary>
  [StructLayout(LayoutKind.Sequential)]
  internal partial struct ACTCTXW {
    internal uint cbSize;
    internal uint dwFlags;
    internal char* lpSource;
    internal ushort wProcessorArchitecture;
    internal ushort wLangId;
    internal char* lpAssemblyDirectory;
    internal char* lpResourceName;
    internal char* lpApplicationName;
    internal nint hModule;
  }

  /// <summary>Creates an activation context from a manifest; <c>INVALID_HANDLE_VALUE</c> (-1) on failure.</summary>
  [LibraryImport("kernel32.dll", SetLastError = true)]
  internal static partial nint CreateActCtxW(ACTCTXW* actCtx);

  /// <summary>Pushes an activation context onto the calling thread's stack.</summary>
  [LibraryImport("kernel32.dll", SetLastError = true)]
  [return: MarshalAs(UnmanagedType.Bool)]
  internal static partial bool ActivateActCtx(nint actCtx, out nuint cookie);

  /// <summary>Pops the activation context <see cref="ActivateActCtx"/> pushed with <paramref name="cookie"/>.</summary>
  [LibraryImport("kernel32.dll", SetLastError = true)]
  [return: MarshalAs(UnmanagedType.Bool)]
  internal static partial bool DeactivateActCtx(uint flags, nuint cookie);

  /// <summary>Writes the system directory (no trailing separator) and returns its length in characters.</summary>
  [LibraryImport("kernel32.dll", SetLastError = true)]
  internal static partial uint GetSystemDirectoryW(char* buffer, uint size);
}
