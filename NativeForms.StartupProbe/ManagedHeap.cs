namespace Hawkynt.NativeForms.StartupProbe;

/// <summary>The managed heap as <c>managed_heap_kb</c> means it: the bytes live objects take after a collection.</summary>
internal static class ManagedHeap {
  /// <summary>Collects, waits for the finalizers, collects what they released, and answers what is left.</summary>
  /// <remarks>
  /// The collector's own size of the heap without the free space in it, not <see cref="GC.GetTotalMemory"/>: where the
  /// runtime is built without regions, which is macOS (and the standalone <c>libclrgc</c> anywhere), that adds
  /// generations 1 and 2 to an ephemeral segment that holds them already
  /// (<c>GCHeap::ApproxTotalBytesInUse</c> in .NET 10's <c>gc.cpp</c>) and answers about twice the heap once
  /// something survived a collection (#1087).
  /// </remarks>
  public static long LiveBytes() {
    GC.Collect();
    GC.WaitForPendingFinalizers();
    GC.Collect();
    var info = GC.GetGCMemoryInfo(GCKind.Any);
    return info.HeapSizeBytes - info.FragmentedBytes;
  }
}
