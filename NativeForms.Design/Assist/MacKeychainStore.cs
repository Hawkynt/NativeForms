using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// Secrets in the macOS Keychain: generic passwords with the service <c>NativeForms Designer</c> and the id as
/// the account (<c>SecItemAdd</c>, <c>SecItemUpdate</c>, <c>SecItemCopyMatching</c>, <c>SecItemDelete</c> of
/// Security.framework).
/// </summary>
[SupportedOSPlatform("macos")]
public sealed unsafe partial class MacKeychainStore : ISecretStore {
  private const string Security = "/System/Library/Frameworks/Security.framework/Security";
  private const string CoreFoundation = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
  private const int ErrSecItemNotFound = -25300;
  private const int ErrSecDuplicateItem = -25299;
  private const uint CFStringEncodingUtf8 = 0x08000100;

  /// <inheritdoc/>
  public string Name => "macOS Keychain";

  /// <inheritdoc/>
  public void Write(string id, string secret) {
    SecretIds.Check(id);
    ArgumentException.ThrowIfNullOrEmpty(secret);
    var bytes = Encoding.UTF8.GetBytes(secret);
    var data = nint.Zero;
    try {
      fixed (byte* pointer = bytes)
        data = CFDataCreate(0, pointer, bytes.Length);

      var status = 0;
      using (var item = Query(id, (Constants.ValueData, data), (Constants.Label, 0)))
        status = SecItemAdd(item.Handle, null);

      if (status == ErrSecDuplicateItem) {
        using var query = Query(id);
        using var update = Dictionary((Constants.ValueData, data));
        status = SecItemUpdate(query.Handle, update.Handle);
      }

      if (status != 0)
        throw Failure("save the key to", status);
    } finally {
      Array.Clear(bytes);
      if (data != 0)
        CFRelease(data);
    }
  }

  /// <inheritdoc/>
  public string? Read(string id) {
    SecretIds.Check(id);
    using var query = Query(id, (Constants.ReturnData, Constants.True), (Constants.MatchLimit, Constants.MatchLimitOne));
    nint data;
    var status = SecItemCopyMatching(query.Handle, &data);
    if (status == ErrSecItemNotFound)
      return null;

    if (status != 0)
      throw Failure("read the key from", status);

    try {
      return Encoding.UTF8.GetString(CFDataGetBytePtr(data), (int)CFDataGetLength(data));
    } finally {
      CFRelease(data);
    }
  }

  /// <inheritdoc/>
  public bool Delete(string id) {
    SecretIds.Check(id);
    using var query = Query(id);
    var status = SecItemDelete(query.Handle);
    return status switch {
      0 => true,
      ErrSecItemNotFound => false,
      _ => throw Failure("delete the key from", status),
    };
  }

  // A generic-password query for the id, plus extra pairs. A pair whose value is 0 stands for the label,
  // which only a new item carries.
  private static CFObject Query(string id, params ReadOnlySpan<(nint Key, nint Value)> extra) {
    using var service = CFObject.String(SecretStores.ServiceName);
    using var account = CFObject.String(id);
    using var label = CFObject.String(SecretStores.ServiceName + ": " + id);
    var pairs = new (nint, nint)[3 + extra.Length];
    pairs[0] = (Constants.Class, Constants.ClassGenericPassword);
    pairs[1] = (Constants.Service, service.Handle);
    pairs[2] = (Constants.Account, account.Handle);
    for (var i = 0; i < extra.Length; ++i)
      pairs[3 + i] = extra[i].Key == Constants.Label ? (Constants.Label, label.Handle) : extra[i];

    return Dictionary(pairs);
  }

  private static CFObject Dictionary(params ReadOnlySpan<(nint Key, nint Value)> pairs) {
    var keys = stackalloc nint[pairs.Length];
    var values = stackalloc nint[pairs.Length];
    for (var i = 0; i < pairs.Length; ++i) {
      keys[i] = pairs[i].Key;
      values[i] = pairs[i].Value;
    }

    return new(CFDictionaryCreate(0, keys, values, pairs.Length, Constants.KeyCallBacks, Constants.ValueCallBacks));
  }

  private static SecretStoreException Failure(string what, int status) {
    var message = $"OSStatus {status}";
    var text = SecCopyErrorMessageString(status, 0);
    if (text != 0) {
      using var owned = new CFObject(text);
      message = owned.ToManagedString() + $" (OSStatus {status})";
    }

    return new($"Could not {what} the macOS Keychain: {message}.") { NativeCode = status };
  }

  /// <summary>An owned CoreFoundation reference, released on dispose.</summary>
  private readonly struct CFObject(nint handle) : IDisposable {
    public nint Handle { get; } = handle;

    public static CFObject String(string text) {
      var bytes = Encoding.UTF8.GetBytes(text);
      fixed (byte* pointer = bytes)
        return new(CFStringCreateWithBytes(0, pointer, bytes.Length, CFStringEncodingUtf8, 0));
    }

    public string ToManagedString() {
      var length = CFStringGetLength(this.Handle);
      var buffer = new char[length];
      fixed (char* pointer = buffer)
        CFStringGetCharacters(this.Handle, new CFRange(0, length), pointer);

      return new(buffer);
    }

    public void Dispose() {
      if (this.Handle != 0)
        CFRelease(this.Handle);
    }
  }

  // The kSec… and kCF… constants are exported data: CFStringRef variables and callback structs.
  private static class Constants {
    private static readonly nint SecurityLibrary = NativeLibrary.Load(Security);
    private static readonly nint CoreFoundationLibrary = NativeLibrary.Load(CoreFoundation);

    public static readonly nint Class = Value(SecurityLibrary, "kSecClass");
    public static readonly nint ClassGenericPassword = Value(SecurityLibrary, "kSecClassGenericPassword");
    public static readonly nint Service = Value(SecurityLibrary, "kSecAttrService");
    public static readonly nint Account = Value(SecurityLibrary, "kSecAttrAccount");
    public static readonly nint Label = Value(SecurityLibrary, "kSecAttrLabel");
    public static readonly nint ValueData = Value(SecurityLibrary, "kSecValueData");
    public static readonly nint ReturnData = Value(SecurityLibrary, "kSecReturnData");
    public static readonly nint MatchLimit = Value(SecurityLibrary, "kSecMatchLimit");
    public static readonly nint MatchLimitOne = Value(SecurityLibrary, "kSecMatchLimitOne");
    public static readonly nint True = Value(CoreFoundationLibrary, "kCFBooleanTrue");
    public static readonly nint KeyCallBacks = NativeLibrary.GetExport(CoreFoundationLibrary, "kCFTypeDictionaryKeyCallBacks");
    public static readonly nint ValueCallBacks = NativeLibrary.GetExport(CoreFoundationLibrary, "kCFTypeDictionaryValueCallBacks");

    private static nint Value(nint library, string name) => *(nint*)NativeLibrary.GetExport(library, name);
  }

  [StructLayout(LayoutKind.Sequential)]
  private readonly struct CFRange(nint location, nint length) {
    public readonly nint Location = location;
    public readonly nint Length = length;
  }

  [LibraryImport(Security)]
  private static partial int SecItemAdd(nint attributes, nint* result);

  [LibraryImport(Security)]
  private static partial int SecItemUpdate(nint query, nint attributesToUpdate);

  [LibraryImport(Security)]
  private static partial int SecItemCopyMatching(nint query, nint* result);

  [LibraryImport(Security)]
  private static partial int SecItemDelete(nint query);

  [LibraryImport(Security)]
  private static partial nint SecCopyErrorMessageString(int status, nint reserved);

  [LibraryImport(CoreFoundation)]
  private static partial nint CFDictionaryCreate(nint allocator, nint* keys, nint* values, nint count, nint keyCallBacks, nint valueCallBacks);

  [LibraryImport(CoreFoundation)]
  private static partial nint CFDataCreate(nint allocator, byte* bytes, nint length);

  [LibraryImport(CoreFoundation)]
  private static partial byte* CFDataGetBytePtr(nint data);

  [LibraryImport(CoreFoundation)]
  private static partial nint CFDataGetLength(nint data);

  [LibraryImport(CoreFoundation)]
  private static partial nint CFStringCreateWithBytes(nint allocator, byte* bytes, nint length, uint encoding, byte isExternalRepresentation);

  [LibraryImport(CoreFoundation)]
  private static partial nint CFStringGetLength(nint text);

  [LibraryImport(CoreFoundation)]
  private static partial void CFStringGetCharacters(nint text, CFRange range, char* buffer);

  [LibraryImport(CoreFoundation)]
  private static partial void CFRelease(nint reference);
}
