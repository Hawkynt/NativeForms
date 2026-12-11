namespace Hawkynt.NativeForms.Design;

/// <summary>
/// A hosted language model behind one vendor-neutral surface: the models it offers, and one streamed call over a
/// conversation with tools. Implementations wrap a vendor SDK (Anthropic, OpenAI-compatible); the assistant pane,
/// the tool loop (<see cref="AssistantToolLoop"/>) and the tests only see this interface. A provider sends
/// nothing anywhere on its own: only <see cref="ListModelsAsync"/> and <see cref="StreamAsync"/> make requests.
/// </summary>
/// <example>
/// <code>
/// await foreach (var e in provider.StreamAsync(new ChatRequest { Model = "claude-opus-5-5", Messages = [ChatMessage.User("Hi")] }))
///   if (e is ChatTextDelta delta) Console.Write(delta.Text);
/// </code>
/// </example>
public interface IChatProvider {
  /// <summary>The provider's display name, from its settings.</summary>
  string Name { get; }

  /// <summary>The models the endpoint offers (Anthropic <c>GET /v1/models</c>, OpenAI-compatible <c>GET /models</c>).</summary>
  /// <exception cref="ChatProviderException">The endpoint failed; the message says why in plain words.</exception>
  Task<IReadOnlyList<ChatModelInfo>> ListModelsAsync(CancellationToken cancellationToken = default);

  /// <summary>
  /// Sends one request and streams the reply: deltas, then exactly one <see cref="ChatCompleted"/>. A provider
  /// error after the stream started ends it with a <see cref="ChatCompleted"/> of <see cref="ChatStopReason.Error"/>.
  /// </summary>
  /// <exception cref="ChatProviderException">The request failed before anything streamed (bad key, unreachable endpoint).</exception>
  IAsyncEnumerable<ChatStreamEvent> StreamAsync(ChatRequest request, CancellationToken cancellationToken = default);
}

/// <summary>A provider failed; the message is meant for the user (<c>The API key was rejected (401).</c>).</summary>
public sealed class ChatProviderException : Exception {
  /// <summary>Creates the exception.</summary>
  public ChatProviderException(string message, Exception? inner = null) : base(message, inner) { }

  /// <summary>The HTTP status, when there was one.</summary>
  public int? StatusCode { get; init; }

  /// <summary>Plain words for an HTTP status of a provider call.</summary>
  public static string Explain(int status) => status switch {
    400 => "The provider refused the request as malformed (400)",
    401 => "The API key was rejected (401): check the key in the provider settings",
    403 => "The API key may not use this model or endpoint (403)",
    404 => "The endpoint or model was not found (404): check the base URL and the model id",
    408 => "The provider timed out (408)",
    413 => "The request is too large for the provider (413)",
    429 => "Too many requests or no quota left (429): wait, or check the account's limits",
    >= 500 and < 600 => $"The provider had an internal error ({status}); try again later",
    _ => $"The provider answered with status {status}",
  };
}

/// <summary>What a provider entry of the settings holds. The API key is not here, only its id in the OS secret store.</summary>
public sealed record ChatProviderSettings {
  /// <summary>The kind, matching an <see cref="IChatProviderFactory.Kind"/> (<c>anthropic</c>, <c>openai</c>).</summary>
  public required string Kind { get; init; }

  /// <summary>The name shown in pickers (<c>Work account</c>).</summary>
  public required string Name { get; init; }

  /// <summary>The endpoint's base URL, or <see langword="null"/> for the vendor's default.</summary>
  public string? BaseUrl { get; init; }

  /// <summary>The id of the API key in the OS secret store, or <see langword="null"/> for none.</summary>
  public string? ApiKeyId { get; init; }

  /// <summary>The organization, for vendors that have one, or <see langword="null"/>.</summary>
  public string? Organization { get; init; }

  /// <summary>Extra HTTP headers sent with every request.</summary>
  public IReadOnlyDictionary<string, string> Headers { get; init; } = new Dictionary<string, string>();

  /// <summary>The model used unless a conversation picks another, or <see langword="null"/> for the factory's default.</summary>
  public string? DefaultModel { get; init; }

  /// <summary>Provider-specific options (<c>api</c> = <c>chat</c> or <c>responses</c> for OpenAI-compatible endpoints).</summary>
  public IReadOnlyDictionary<string, string> Options { get; init; } = new Dictionary<string, string>();
}

/// <summary>Creates providers of one kind from their settings: the plugin point for vendors.</summary>
public interface IChatProviderFactory {
  /// <summary>The kind the settings name (<c>anthropic</c>).</summary>
  string Kind { get; }

  /// <summary>The kind's name for pickers (<c>Anthropic Messages API</c>).</summary>
  string DisplayName { get; }

  /// <summary>The model a new entry of this kind uses.</summary>
  string DefaultModel { get; }

  /// <summary>Creates a provider; nothing is sent until it is used.</summary>
  /// <param name="settings">The entry.</param>
  /// <param name="apiKey">The key read from the secret store, or <see langword="null"/>.</param>
  /// <param name="http">The HTTP client to send through (tests pass one that never reaches the network), or <see langword="null"/> for the SDK's own.</param>
  IChatProvider Create(ChatProviderSettings settings, string? apiKey, HttpClient? http = null);
}

/// <summary>
/// The provider kinds a host offers: an explicit list of <see cref="IChatProviderFactory"/>s, registered in code.
/// There is no assembly scanning and no reflection; a plugin assembly contributes its factory through the host's
/// registration.
/// </summary>
public sealed class ChatProviderCatalog {
  private readonly List<IChatProviderFactory> _factories = [];

  /// <summary>The registered factories, in registration order.</summary>
  public IReadOnlyList<IChatProviderFactory> Factories => _factories;

  /// <summary>Registers a factory; a later one with the same kind replaces the earlier.</summary>
  public ChatProviderCatalog Add(IChatProviderFactory factory) {
    ArgumentNullException.ThrowIfNull(factory);
    _factories.RemoveAll(f => string.Equals(f.Kind, factory.Kind, StringComparison.OrdinalIgnoreCase));
    _factories.Add(factory);
    return this;
  }

  /// <summary>The factory of a kind, or <see langword="null"/>.</summary>
  public IChatProviderFactory? Find(string kind) => _factories.Find(f => string.Equals(f.Kind, kind, StringComparison.OrdinalIgnoreCase));

  /// <summary>Creates the provider of a settings entry.</summary>
  /// <param name="settings">The entry.</param>
  /// <param name="readKey">Reads a key by its id from the OS secret store, or <see langword="null"/> for no key.</param>
  /// <param name="http">The HTTP client to send through, or <see langword="null"/>.</param>
  /// <exception cref="InvalidOperationException">No factory for the entry's kind.</exception>
  public IChatProvider Create(ChatProviderSettings settings, Func<string, string?>? readKey, HttpClient? http = null) {
    ArgumentNullException.ThrowIfNull(settings);
    var factory = this.Find(settings.Kind) ?? throw new InvalidOperationException($"No provider kind '{settings.Kind}' is installed.");
    var key = settings.ApiKeyId is { } id && readKey is not null ? readKey(id) : null;
    return factory.Create(settings, key, http);
  }
}
