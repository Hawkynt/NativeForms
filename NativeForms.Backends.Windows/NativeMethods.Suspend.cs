using System.Runtime.InteropServices;

namespace Hawkynt.NativeForms.Backends.Windows;

/// <summary>The power-management entry point behind <c>Application.SetSuspendState</c>.</summary>
internal static partial class NativeMethods {
  /// <summary>Puts the machine to sleep or into hibernation; nonzero when the request was taken.</summary>
  [LibraryImport("powrprof.dll")]
  internal static partial byte SetSuspendState(byte bHibernate, byte bForce, byte bWakeupEventsDisabled);
}
