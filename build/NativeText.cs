#if !NET6_0_OR_GREATER
using System.Runtime.InteropServices;

namespace Hawkynt.NativeForms.Backends;

/// <summary>Reading native text before .NET 6.</summary>
internal static class NativeText {
  extension(MemoryMarshal) {
    /// <summary>The bytes at <paramref name="value"/> up to the terminating zero, empty for a null pointer.</summary>
    public static unsafe ReadOnlySpan<byte> CreateReadOnlySpanFromNullTerminated(byte* value) {
      if (value is null)
        return default;

      var length = 0;
      while (value[length] != 0)
        ++length;

      return new(value, length);
    }

    /// <summary>The characters at <paramref name="value"/> up to the terminating zero, empty for a null pointer.</summary>
    public static unsafe ReadOnlySpan<char> CreateReadOnlySpanFromNullTerminated(char* value) {
      if (value is null)
        return default;

      var length = 0;
      while (value[length] != 0)
        ++length;

      return new(value, length);
    }
  }
}
#endif
