namespace Hawkynt.NativeForms.Design;

/// <summary>Picks the operating system's secret store.</summary>
public static class SecretStores {
  /// <summary>The service name the designer's entries carry in every store (<c>NativeForms Designer</c>).</summary>
  public const string ServiceName = "NativeForms Designer";

  /// <summary>
  /// The store of the running OS: <see cref="WindowsCredentialStore"/>, <see cref="MacKeychainStore"/> or
  /// <see cref="LibSecretStore"/>. There is deliberately no fallback to a file.
  /// </summary>
  /// <exception cref="PlatformNotSupportedException">The OS has none of them.</exception>
  public static ISecretStore ForCurrentPlatform() {
    if (OperatingSystem.IsWindows())
      return new WindowsCredentialStore();

    if (OperatingSystem.IsMacOS())
      return new MacKeychainStore();

    if (OperatingSystem.IsLinux() || OperatingSystem.IsFreeBSD())
      return new LibSecretStore();

    throw new PlatformNotSupportedException("This OS has no secret store the designer can use, so API keys cannot be saved.");
  }
}

/// <summary>
/// The assistant's API keys: saved to and read from an <see cref="ISecretStore"/> by id, and registered with a
/// <see cref="SecretRedactor"/> on the way, so a key that was saved or read is masked in every log line after.
/// </summary>
/// <example>
/// <code>
/// var keys = new ApiKeyVault(SecretStores.ForCurrentPlatform(), SecretRedactor.Shared);
/// provider.ApiKeyId = keys.Save(typedKey, provider.ApiKeyId);   // settings keep the id only
/// var key = keys.Read(provider.ApiKeyId);
/// </code>
/// </example>
public sealed class ApiKeyVault {
  private readonly ISecretStore _store;
  private readonly SecretRedactor _redactor;

  /// <summary>Creates a vault over <paramref name="store"/> that registers keys with <paramref name="redactor"/>.</summary>
  public ApiKeyVault(ISecretStore store, SecretRedactor redactor) {
    ArgumentNullException.ThrowIfNull(store);
    ArgumentNullException.ThrowIfNull(redactor);
    _store = store;
    _redactor = redactor;
  }

  /// <summary>The store underneath.</summary>
  public ISecretStore Store => _store;

  /// <summary>Saves <paramref name="key"/> under <paramref name="id"/>, or under a new id when that is <see langword="null"/>.</summary>
  /// <returns>The id to keep in the settings.</returns>
  /// <exception cref="SecretStoreException">The store refused; nothing was written anywhere.</exception>
  public string Save(string key, string? id = null) {
    ArgumentException.ThrowIfNullOrEmpty(key);
    id ??= SecretIds.New();
    SecretIds.Check(id);
    _redactor.Add(key);
    _store.Write(id, key);
    return id;
  }

  /// <summary>Reads the key saved under <paramref name="id"/>, or <see langword="null"/>.</summary>
  public string? Read(string id) {
    SecretIds.Check(id);
    var key = _store.Read(id);
    if (key is not null)
      _redactor.Add(key);

    return key;
  }

  /// <summary>Removes the key saved under <paramref name="id"/>; whether there was one.</summary>
  public bool Delete(string id) {
    SecretIds.Check(id);
    return _store.Delete(id);
  }
}
