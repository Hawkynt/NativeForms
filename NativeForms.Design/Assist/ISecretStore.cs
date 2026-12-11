namespace Hawkynt.NativeForms.Design;

/// <summary>
/// A store for the assistant's API keys that keeps them in the operating system's secret store, never in a
/// file of ours: Windows Credential Manager (protected by DPAPI), the macOS Keychain, or a Secret Service on
/// Linux (GNOME Keyring, KeePassXC, KWallet) through libsecret. Settings refer to a key by an opaque id
/// (<see cref="SecretIds"/>); the key itself never reaches the settings file, a project file or a log.
/// </summary>
/// <example>
/// <code>
/// var store = SecretStores.ForCurrentPlatform();
/// var id = SecretIds.New();                 // goes into the settings file
/// store.Write(id, apiKey);                  // goes into the OS store
/// var key = store.Read(id);                 // after a restart; null when it is gone
/// </code>
/// </example>
public interface ISecretStore {
  /// <summary>Where the secrets go, for messages (<c>Windows Credential Manager</c>).</summary>
  string Name { get; }

  /// <summary>Stores <paramref name="secret"/> under <paramref name="id"/>, replacing what was there.</summary>
  /// <param name="id">An id from <see cref="SecretIds.New"/>.</param>
  /// <param name="secret">The secret; not empty.</param>
  /// <exception cref="SecretStoreException">The OS store refused or is not available; nothing was written.</exception>
  void Write(string id, string secret);

  /// <summary>Reads the secret stored under <paramref name="id"/>.</summary>
  /// <returns>The secret, or <see langword="null"/> when there is none.</returns>
  /// <exception cref="SecretStoreException">The OS store refused or is not available.</exception>
  string? Read(string id);

  /// <summary>Removes the secret stored under <paramref name="id"/>.</summary>
  /// <returns>Whether there was one.</returns>
  /// <exception cref="SecretStoreException">The OS store refused or is not available.</exception>
  bool Delete(string id);
}

/// <summary>
/// An OS secret store refused an operation or is not there. The message says what to do about it; it never
/// contains the secret.
/// </summary>
public sealed class SecretStoreException : Exception {
  /// <summary>Creates the exception.</summary>
  public SecretStoreException(string message) : base(message) { }

  /// <summary>Creates the exception with the native error that caused it.</summary>
  public SecretStoreException(string message, Exception inner) : base(message, inner) { }

  /// <summary>The platform's error code, when it gave one (a Win32 error, an <c>OSStatus</c>, a <c>GError</c> code).</summary>
  public int? NativeCode { get; init; }
}

/// <summary>The opaque ids that settings keep in place of a secret.</summary>
public static class SecretIds {
  /// <summary>The prefix of every id: <c>nf-key-</c>.</summary>
  public const string Prefix = "nf-key-";

  /// <summary>A new random id: the prefix and 32 hex digits. It says nothing about the secret.</summary>
  public static string New() => Prefix + Guid.NewGuid().ToString("N");

  /// <summary>Whether <paramref name="id"/> is a well-formed id: the prefix, then letters, digits, <c>-</c> or <c>_</c>, at most 128 characters.</summary>
  public static bool IsValid(string? id) {
    if (id is null || id.Length <= Prefix.Length || id.Length > 128 || !id.StartsWith(Prefix, StringComparison.Ordinal))
      return false;

    foreach (var c in id.AsSpan(Prefix.Length))
      if (!char.IsAsciiLetterOrDigit(c) && c is not '-' and not '_')
        return false;

    return true;
  }

  /// <summary>Throws an <see cref="ArgumentException"/> unless <paramref name="id"/> <see cref="IsValid"/>.</summary>
  public static void Check(string? id) {
    if (!IsValid(id))
      throw new ArgumentException($"Not a secret id: expected '{Prefix}' followed by letters, digits, '-' or '_'.", nameof(id));
  }
}
