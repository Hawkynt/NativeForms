using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// Secrets in the desktop's Secret Service (GNOME Keyring, KeePassXC, KWallet) through libsecret: passwords
/// with the schema <c>org.hawkynt.NativeForms.Designer</c> and the id as their <c>id</c> attribute, in the
/// default collection (<c>secret_password_storev_sync</c>, <c>secret_password_lookupv_sync</c>,
/// <c>secret_password_clearv_sync</c>). When no Secret Service runs on the session bus, saving fails with a
/// message that says what to start; there is no fallback to a file.
/// </summary>
[SupportedOSPlatform("linux")]
[SupportedOSPlatform("freebsd")]
public sealed unsafe partial class LibSecretStore : ISecretStore {
  private const string LibSecret = "libsecret-1.so.0";
  private const string GLib = "libglib-2.0.so.0";
  private const string Gio = "libgio-2.0.so.0";

  /// <summary>The schema name of the designer's entries.</summary>
  public const string SchemaName = "org.hawkynt.NativeForms.Designer";

  private const string IdAttribute = "id";

  /// <inheritdoc/>
  public string Name => "Secret Service (libsecret)";

  /// <inheritdoc/>
  public void Write(string id, string secret) {
    SecretIds.Check(id);
    ArgumentException.ThrowIfNullOrEmpty(secret);
    Call("save the key to", id, (schema, attributes) => {
      var label = Marshal.StringToCoTaskMemUTF8(SecretStores.ServiceName + ": " + id);
      var password = Marshal.StringToCoTaskMemUTF8(secret);
      try {
        GError* error = null;
        if (secret_password_storev_sync(schema, attributes, 0, label, password, 0, &error) == 0)
          throw Failure("save the key to", error, saving: true);

        return 0;
      } finally {
        Wipe(password);
        Marshal.FreeCoTaskMem(label);
      }
    });
  }

  /// <inheritdoc/>
  public string? Read(string id) {
    SecretIds.Check(id);
    string? secret = null;
    Call("read the key from", id, (schema, attributes) => {
      GError* error = null;
      var password = secret_password_lookupv_sync(schema, attributes, 0, &error);
      if (error is not null)
        throw Failure("read the key from", error, saving: false);

      if (password != 0) {
        secret = Marshal.PtrToStringUTF8(password);
        secret_password_free(password);
      }

      return 0;
    });
    return secret;
  }

  /// <inheritdoc/>
  public bool Delete(string id) {
    SecretIds.Check(id);
    return Call("delete the key from", id, (schema, attributes) => {
      GError* error = null;
      var removed = secret_password_clearv_sync(schema, attributes, 0, &error);
      if (error is not null)
        throw Failure("delete the key from", error, saving: false);

      return removed;
    }) != 0;
  }

  // Builds the schema and the attribute table { id: <id> }, runs the call, and frees both.
  private static int Call(string what, string id, Func<nint, nint, int> call) {
    nint schema = 0, types = 0, attributes = 0;
    var schemaName = Marshal.StringToCoTaskMemUTF8(SchemaName);
    var attributeName = Marshal.StringToCoTaskMemUTF8(IdAttribute);
    var attributeValue = Marshal.StringToCoTaskMemUTF8(id);
    try {
      var hash = (delegate* unmanaged<nint, uint>)GLibExports.StrHash;
      var equal = (delegate* unmanaged<nint, nint, int>)GLibExports.StrEqual;
      types = g_hash_table_new(hash, equal);
      g_hash_table_insert(types, attributeName, 0); // SECRET_SCHEMA_ATTRIBUTE_STRING
      schema = secret_schema_newv(schemaName, 0, types);
      attributes = g_hash_table_new(hash, equal);
      g_hash_table_insert(attributes, attributeName, attributeValue);
      return call(schema, attributes);
    } catch (DllNotFoundException e) {
      throw new SecretStoreException(
        $"Could not {what} the Secret Service: libsecret is not installed (install the libsecret-1-0 or libsecret package). The key was not saved anywhere else.", e);
    } catch (EntryPointNotFoundException e) {
      throw new SecretStoreException($"Could not {what} the Secret Service: the installed libsecret is too old (0.18 or later is needed).", e);
    } finally {
      if (attributes != 0)
        g_hash_table_unref(attributes);

      if (schema != 0)
        secret_schema_unref(schema);

      if (types != 0)
        g_hash_table_unref(types);

      Marshal.FreeCoTaskMem(attributeValue);
      Marshal.FreeCoTaskMem(attributeName);
      Marshal.FreeCoTaskMem(schemaName);
    }
  }

  private static SecretStoreException Failure(string what, GError* error, bool saving) {
    var detail = error is null ? "unknown error" : Marshal.PtrToStringUTF8(error->Message) ?? "unknown error";
    var code = error is null ? 0 : error->Code;
    var unreachable = error is not null && (error->Domain == g_dbus_error_quark() || error->Domain == g_io_error_quark());
    if (error is not null)
      g_error_free(error);

    var message = unreachable
      ? $"Could not {what} the Secret Service: no Secret Service is running on the session D-Bus. Start one (GNOME Keyring's gnome-keyring-daemon, KeePassXC with Secret Service integration, or KWallet) and try again."
        + (saving ? " The key was not saved; the designer never writes keys to a file." : string.Empty)
        + $" ({detail})"
      : $"Could not {what} the Secret Service: {detail}.";
    return new(message) { NativeCode = code };
  }

  // libsecret's own copy is wiped by secret_password_storev_sync; this wipes ours.
  private static void Wipe(nint text) {
    if (text == 0)
      return;

    var length = 0;
    while (((byte*)text)[length] != 0)
      ++length;

    new Span<byte>((void*)text, length).Clear();
    Marshal.FreeCoTaskMem(text);
  }

  [StructLayout(LayoutKind.Sequential)]
  private struct GError {
    public uint Domain;
    public int Code;
    public nint Message;
  }

  // g_str_hash and g_str_equal, passed as GHashFunc/GEqualFunc.
  private static class GLibExports {
    private static readonly nint Library = NativeLibrary.Load(GLib);
    public static readonly nint StrHash = NativeLibrary.GetExport(Library, "g_str_hash");
    public static readonly nint StrEqual = NativeLibrary.GetExport(Library, "g_str_equal");
  }

  [LibraryImport(LibSecret)]
  private static partial nint secret_schema_newv(nint name, int flags, nint attributeNamesAndTypes);

  [LibraryImport(LibSecret)]
  private static partial void secret_schema_unref(nint schema);

  [LibraryImport(LibSecret)]
  private static partial int secret_password_storev_sync(nint schema, nint attributes, nint collection, nint label, nint password, nint cancellable, GError** error);

  [LibraryImport(LibSecret)]
  private static partial nint secret_password_lookupv_sync(nint schema, nint attributes, nint cancellable, GError** error);

  [LibraryImport(LibSecret)]
  private static partial int secret_password_clearv_sync(nint schema, nint attributes, nint cancellable, GError** error);

  [LibraryImport(LibSecret)]
  private static partial void secret_password_free(nint password);

  [LibraryImport(GLib)]
  private static partial nint g_hash_table_new(delegate* unmanaged<nint, uint> hash, delegate* unmanaged<nint, nint, int> equal);

  [LibraryImport(GLib)]
  private static partial int g_hash_table_insert(nint table, nint key, nint value);

  [LibraryImport(GLib)]
  private static partial void g_hash_table_unref(nint table);

  [LibraryImport(GLib)]
  private static partial void g_error_free(GError* error);

  [LibraryImport(Gio)]
  private static partial uint g_dbus_error_quark();

  [LibraryImport(Gio)]
  private static partial uint g_io_error_quark();
}
