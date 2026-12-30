using System.Runtime.InteropServices;

namespace FastColoredTextBoxNS;

/// <summary>
/// Architecture of the machine, as the original reports it: ARM64 is Unknown
/// </summary>
public static class PlatformType {
  public static Platform GetOperationSystemPlatform() => RuntimeInformation.OSArchitecture switch {
    Architecture.X64 => Platform.X64,
    Architecture.X86 => Platform.X86,
    _ => Platform.Unknown,
  };
}

public enum Platform {
  X86,
  X64,
  Unknown
}
