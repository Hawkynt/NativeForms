using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// Secrets in Windows Credential Manager: generic credentials named <c>NativeForms Designer/&lt;id&gt;</c>,
/// persisted per user on this machine (<c>CRED_PERSIST_LOCAL_MACHINE</c>) and encrypted by the OS with DPAPI
/// (<c>CredWriteW</c>, <c>CredReadW</c>, <c>CredDeleteW</c>).
/// </summary>
[SupportedOSPlatform("windows")]
public sealed unsafe partial class WindowsCredentialStore : ISecretStore {
  private const uint CredTypeGeneric = 1;
  private const uint CredPersistLocalMachine = 2;
  private const int ErrorNotFound = 1168;
  private const int MaximumBlobSize = 5 * 512;

  /// <inheritdoc/>
  public string Name => "Windows Credential Manager";

  /// <summary>The credential's target name for <paramref name="id"/>.</summary>
  public static string TargetName(string id) => SecretStores.ServiceName + "/" + id;

  /// <inheritdoc/>
  public void Write(string id, string secret) {
    SecretIds.Check(id);
    ArgumentException.ThrowIfNullOrEmpty(secret);
    var blob = Encoding.UTF8.GetBytes(secret);
    if (blob.Length > MaximumBlobSize)
      throw new SecretStoreException($"The key is too long for Windows Credential Manager ({blob.Length} bytes, at most {MaximumBlobSize}).");

    try {
      fixed (char* target = TargetName(id))
      fixed (char* user = id)
      fixed (byte* data = blob) {
        var credential = new Credential {
          Type = CredTypeGeneric,
          TargetName = target,
          CredentialBlobSize = (uint)blob.Length,
          CredentialBlob = data,
          Persist = CredPersistLocalMachine,
          UserName = user,
        };
        if (!CredWriteW(&credential, 0))
          throw Failure("save the key to", Marshal.GetLastPInvokeError());
      }
    } finally {
      Array.Clear(blob);
    }
  }

  /// <inheritdoc/>
  public string? Read(string id) {
    SecretIds.Check(id);
    if (!CredReadW(TargetName(id), CredTypeGeneric, 0, out var credential)) {
      var error = Marshal.GetLastPInvokeError();
      return error == ErrorNotFound ? null : throw Failure("read the key from", error);
    }

    try {
      return Encoding.UTF8.GetString(credential->CredentialBlob, (int)credential->CredentialBlobSize);
    } finally {
      CredFree(credential);
    }
  }

  /// <inheritdoc/>
  public bool Delete(string id) {
    SecretIds.Check(id);
    if (CredDeleteW(TargetName(id), CredTypeGeneric, 0))
      return true;

    var error = Marshal.GetLastPInvokeError();
    return error == ErrorNotFound ? false : throw Failure("delete the key from", error);
  }

  private static SecretStoreException Failure(string what, int error)
    => new($"Could not {what} Windows Credential Manager: {Marshal.GetPInvokeErrorMessage(error)} (error {error}).") { NativeCode = error };

  // CREDENTIALW, laid out as in wincred.h.
  [StructLayout(LayoutKind.Sequential)]
  private struct Credential {
    public uint Flags;
    public uint Type;
    public char* TargetName;
    public char* Comment;
    public uint LastWrittenLow;   // FILETIME: two DWORDs, so 4-byte aligned
    public uint LastWrittenHigh;
    public uint CredentialBlobSize;
    public byte* CredentialBlob;
    public uint Persist;
    public uint AttributeCount;
    public void* Attributes;
    public char* TargetAlias;
    public char* UserName;
  }

  [LibraryImport("advapi32.dll", SetLastError = true)]
  [return: MarshalAs(UnmanagedType.Bool)]
  private static partial bool CredWriteW(Credential* credential, uint flags);

  [LibraryImport("advapi32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
  [return: MarshalAs(UnmanagedType.Bool)]
  private static partial bool CredReadW(string targetName, uint type, uint flags, out Credential* credential);

  [LibraryImport("advapi32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
  [return: MarshalAs(UnmanagedType.Bool)]
  private static partial bool CredDeleteW(string targetName, uint type, uint flags);

  [LibraryImport("advapi32.dll")]
  private static partial void CredFree(void* buffer);
}
