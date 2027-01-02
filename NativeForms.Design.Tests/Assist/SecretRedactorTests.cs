namespace Hawkynt.NativeForms.Design.Tests;

[TestFixture]
public sealed class SecretRedactorTests {
  private const string Key = "my-very-private-key-1234";

  [Test]
  public void Given_ALogLineContainingAStoredKey_Then_TheKeyIsMasked() {
    var redactor = new SecretRedactor();
    var vault = new ApiKeyVault(new MemorySecretStore(), redactor);
    vault.Save(Key);
    var log = new StringWriter();
    using (var writer = new RedactingTextWriter(log, redactor))
      writer.WriteLine($"request to https://api.example.com failed with key {Key} (401)");

    Assert.Multiple(() => {
      Assert.That(log.ToString(), Does.Not.Contain(Key));
      Assert.That(log.ToString(), Does.Contain($"failed with key {SecretRedactor.Mask} (401)"));
    });
  }

  [Test]
  public void Given_AKeyWrittenInPieces_Then_TheLineIsMaskedWhole() {
    var redactor = new SecretRedactor();
    redactor.Add(Key);
    var log = new StringWriter();
    var writer = new RedactingTextWriter(log, redactor);
    writer.Write("key=");
    writer.Write(Key[..5]);
    writer.Write(Key[5..]);
    Assert.That(log.ToString(), Is.Empty, "nothing passes before the line ends");
    writer.Write('\n');
    writer.Write("tail without newline " + Key);
    writer.Flush();
    Assert.Multiple(() => {
      Assert.That(log.ToString(), Does.Not.Contain(Key));
      Assert.That(log.ToString(), Is.EqualTo($"key={SecretRedactor.Mask}\ntail without newline {SecretRedactor.Mask}"));
    });
  }

  [Test]
  public void Given_AKeyAReadReturns_Then_ItIsMaskedFromThenOn() {
    var store = new MemorySecretStore();
    var id = SecretIds.New();
    store.Write(id, Key);
    var redactor = new SecretRedactor();
    Assert.That(redactor.Redact(Key), Is.EqualTo(Key), "not registered yet, and not key-shaped");
    new ApiKeyVault(store, redactor).Read(id);
    Assert.That(redactor.Redact("x " + Key + " y"), Is.EqualTo($"x {SecretRedactor.Mask} y"));
  }

  [TestCase("using sk-ant-api03-AbCdEfGhIjKlMnOpQrStUv_wx-yz now", "using [redacted] now")]
  [TestCase("OPENAI sk-proj-0123456789abcdefABCDEF.", "OPENAI [redacted].")]
  [TestCase("Authorization: Bearer abc.def.ghi", "Authorization: Bearer [redacted]")]
  [TestCase("authorization=basic dXNlcjpwYXNz", "authorization=basic [redacted]")]
  [TestCase("x-api-key: 0123456789", "x-api-key: [redacted]")]
  [TestCase("""{"apiKey": "abcdef123456", "model": "m"}""", """{"apiKey": "[redacted]", "model": "m"}""")]
  [TestCase("api_key=abc123&x=1", "api_key=[redacted]&x=1")]
  [TestCase("a task-list skeleton", "a task-list skeleton")]
  [TestCase("sk-short", "sk-short")]
  public void Given_AKeyShapedToken_Then_ItIsMaskedWithoutBeingRegistered(string line, string expected)
    => Assert.That(new SecretRedactor().Redact(line), Is.EqualTo(expected));

  [Test]
  public void Given_SecretsThatContainEachOther_Then_TheLongerIsMaskedWhole() {
    var redactor = new SecretRedactor();
    redactor.Add("abcdef");
    redactor.Add("abcdef-and-more");
    Assert.That(redactor.Redact("abcdef-and-more abcdef"), Is.EqualTo("[redacted] [redacted]"));
  }

  [Test]
  public void Given_AShortOrRemovedSecret_Then_ItIsNotMasked() {
    var redactor = new SecretRedactor();
    redactor.Add("abc");
    redactor.Add("abcdefgh");
    redactor.Remove("abcdefgh");
    Assert.Multiple(() => {
      Assert.That(redactor.Count, Is.Zero);
      Assert.That(redactor.Redact("abc abcdefgh"), Is.EqualTo("abc abcdefgh"));
    });
  }
}

[TestFixture]
public sealed class ApiKeyVaultTests {
  [Test]
  public void Given_AKeyStoredAndTheDesignerRestarted_Then_TheKeyIsReadBackAndTheSettingsHoldOnlyItsId() {
    var store = new MemorySecretStore();
    const string key = "sk-ant-api03-not-a-real-key-0000";
    var id = new ApiKeyVault(store, new SecretRedactor()).Save(key);
    var settings = new System.Text.Json.Nodes.JsonObject { ["apiKeyId"] = id }.ToJsonString();

    var restarted = new ApiKeyVault(store, new SecretRedactor());
    var read = restarted.Read((string)System.Text.Json.Nodes.JsonNode.Parse(settings)!["apiKeyId"]!);
    Assert.Multiple(() => {
      Assert.That(read, Is.EqualTo(key));
      Assert.That(settings, Does.Not.Contain(key));
      Assert.That(SecretIds.IsValid(id));
    });
  }

  [Test]
  public void Given_AnExistingId_Then_SaveReplacesTheKeyUnderIt() {
    var vault = new ApiKeyVault(new MemorySecretStore(), new SecretRedactor());
    var id = vault.Save("first-key-123");
    Assert.Multiple(() => {
      Assert.That(vault.Save("second-key-456", id), Is.EqualTo(id));
      Assert.That(vault.Read(id), Is.EqualTo("second-key-456"));
      Assert.That(vault.Delete(id), Is.True);
      Assert.That(vault.Read(id), Is.Null);
      Assert.That(vault.Delete(id), Is.False);
    });
  }

  [TestCase(null)]
  [TestCase("")]
  [TestCase("nf-key-")]
  [TestCase("other-123")]
  [TestCase("nf-key-a/b")]
  [TestCase("nf-key-a b")]
  public void Given_AMalformedId_Then_TheVaultRefusesIt(string? id) {
    Assert.That(SecretIds.IsValid(id), Is.False);
    var vault = new ApiKeyVault(new MemorySecretStore(), new SecretRedactor());
    Assert.Throws<ArgumentException>(() => vault.Read(id!));
  }

  [Test]
  public void Given_AStoreThatRefuses_Then_SaveFailsAndTheMessageNamesNoKey() {
    var vault = new ApiKeyVault(new RefusingSecretStore(), new SecretRedactor());
    var error = Assert.Throws<SecretStoreException>(() => vault.Save("refused-key-789"))!;
    Assert.That(error.Message, Does.Not.Contain("refused-key-789"));
  }

  private sealed class RefusingSecretStore : ISecretStore {
    public string Name => "refusing";
    public void Write(string id, string secret) => throw new SecretStoreException("No store here.");
    public string? Read(string id) => throw new SecretStoreException("No store here.");
    public bool Delete(string id) => throw new SecretStoreException("No store here.");
  }
}

/// <summary>A secret store in memory, for tests that are not about the OS store.</summary>
internal sealed class MemorySecretStore : ISecretStore {
  private readonly Dictionary<string, string> _secrets = new(StringComparer.Ordinal);
  public string Name => "memory";
  public void Write(string id, string secret) => _secrets[id] = secret;
  public string? Read(string id) => _secrets.GetValueOrDefault(id);
  public bool Delete(string id) => _secrets.Remove(id);
}
