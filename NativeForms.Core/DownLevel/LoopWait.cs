namespace Hawkynt.NativeForms;

/// <summary>How a task is created that one thread completes on the message loop while another waits for it.</summary>
internal static class LoopWait {
  /// <summary>Continuations never run inside the loop's own call; .NET Framework 4.5 cannot promise that.</summary>
  public const TaskCreationOptions Options =
#if NETFRAMEWORK && !NET46_OR_GREATER
    TaskCreationOptions.None;
#else
    TaskCreationOptions.RunContinuationsAsynchronously;
#endif
}
