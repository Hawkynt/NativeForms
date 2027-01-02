using System.Text;

namespace Hawkynt.NativeForms.Design;

/// <summary>One text to translate.</summary>
/// <param name="Key">The resource key.</param>
/// <param name="Source">The neutral text.</param>
/// <param name="Comment">The developer's comment, as context for the translator.</param>
public sealed record TranslationRequest(string Key, string Source, string? Comment = null);

/// <summary>
/// Suggests translations (#234). The designer ships no network service: a provider is the user's choice,
/// registered explicitly by the host (<see cref="TranslationSuggestionProviders"/>) and named in the
/// designer settings, and nothing is called until the user asks for suggestions.
/// </summary>
public interface ITranslationSuggestionProvider {
  /// <summary>The name the settings select the provider by (<c>pseudo</c>).</summary>
  string Name { get; }

  /// <summary>Suggests translations for a batch of texts.</summary>
  /// <param name="items">The texts.</param>
  /// <param name="sourceCulture">The neutral file's language (<c>en</c>).</param>
  /// <param name="targetCulture">The language to translate into.</param>
  /// <param name="glossary">Terms with a fixed translation (source term → target term); may be empty.</param>
  /// <param name="cancellationToken">Cancels the request.</param>
  /// <returns>One suggestion per item, in order; <see langword="null"/> where the provider has none.</returns>
  Task<IReadOnlyList<string?>> SuggestAsync(IReadOnlyList<TranslationRequest> items, string sourceCulture, string targetCulture, IReadOnlyDictionary<string, string> glossary, CancellationToken cancellationToken = default);
}

/// <summary>
/// Pseudo-localization (#234): every letter becomes an accented look-alike, the text is padded with
/// <c>!</c> by about the growth a real translation brings, and brackets mark both ends:
/// <c>Save</c> → <c>[Šåvé !!!]</c>. Text that clips or text that was never localized shows at a glance.
/// Format items (<c>{0}</c>, <c>{name}</c>) are kept as they are. No network, no randomness.
/// </summary>
public sealed class PseudoLocalizationProvider : ITranslationSuggestionProvider {
  private const string Plain = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ";
  private const string Accented = "åƀçđéƒĝĥîĵķļɱñöþǫŕšţûvŵẋýžÅƁÇĐÉƑĜĤÎĴĶĻṀÑÖÞǪŔŠŢÛṼŴẊÝŽ";

  /// <summary>The settings name: <c>pseudo</c>.</summary>
  public const string ProviderName = "pseudo";

  /// <inheritdoc/>
  public string Name => ProviderName;

  /// <summary>The pseudo-localized form of a text.</summary>
  public static string Localize(string text) {
    ArgumentNullException.ThrowIfNull(text);
    var result = new StringBuilder(text.Length * 2 + 2).Append('[');
    var letters = 0;
    for (var i = 0; i < text.Length; ++i) {
      var c = text[i];
      if (c == '{' && text.IndexOf('}', i) is var close and > 0) {
        result.Append(text, i, close - i + 1);
        i = close;
        continue;
      }

      var index = Plain.IndexOf(c);
      result.Append(index >= 0 ? Accented[index] : c);
      if (!char.IsWhiteSpace(c))
        ++letters;
    }

    // Short texts grow most in translation: three quarters for up to ten characters, else two fifths.
    var growth = letters == 0 ? 0 : Math.Max(1, (int)Math.Ceiling(letters * (letters <= 10 ? 0.75 : 0.4)));
    if (growth > 0)
      result.Append(' ').Append('!', growth);

    return result.Append(']').ToString();
  }

  /// <inheritdoc/>
  public Task<IReadOnlyList<string?>> SuggestAsync(IReadOnlyList<TranslationRequest> items, string sourceCulture, string targetCulture, IReadOnlyDictionary<string, string> glossary, CancellationToken cancellationToken = default) {
    ArgumentNullException.ThrowIfNull(items);
    cancellationToken.ThrowIfCancellationRequested();
    return Task.FromResult<IReadOnlyList<string?>>([.. items.Select(i => (string?)Localize(i.Source))]);
  }
}

/// <summary>
/// The providers a host offers, as an explicit list: nothing is discovered or loaded by name, so the
/// designer stays reflection-free. The designer registers <see cref="PseudoLocalizationProvider"/>; a
/// host that bundles a service registers its own factory.
/// </summary>
public sealed class TranslationSuggestionProviders {
  private readonly Dictionary<string, Func<ITranslationSuggestionProvider>> _factories = new(StringComparer.OrdinalIgnoreCase);

  /// <summary>The registered names.</summary>
  public IReadOnlyCollection<string> Names => _factories.Keys;

  /// <summary>Registers a provider factory under its name; the factory runs only when the provider is selected.</summary>
  public void Register(string name, Func<ITranslationSuggestionProvider> factory) {
    ArgumentException.ThrowIfNullOrEmpty(name);
    ArgumentNullException.ThrowIfNull(factory);
    _factories[name] = factory;
  }

  /// <summary>The provider the settings name, or <see langword="null"/> when none is named or the name is unknown.</summary>
  public ITranslationSuggestionProvider? Create(string? name)
    => string.IsNullOrWhiteSpace(name) || !_factories.TryGetValue(name.Trim(), out var factory) ? null : factory();
}

/// <summary>
/// Puts suggestions into a <see cref="ResourceTable"/>: every suggested value is marked as needing review
/// (<see cref="ReviewMarker"/> as the comment of its row in the culture file, and <c>needs-review</c> states
/// in XLIFF exports) until <see cref="Accept"/> clears the mark.
/// </summary>
public static class TranslationSuggestions {
  /// <summary>The comment of a culture row whose value is a suggestion nobody reviewed yet.</summary>
  public const string ReviewMarker = "needs review";

  /// <summary>Whether a culture's value is an unreviewed suggestion.</summary>
  public static bool NeedsReview(ResourceTable table, string key, string culture)
    => table.GetEntry(key, culture)?.Comment == ReviewMarker;

  /// <summary>Accepts a suggestion: the review mark goes, the value stays (one undo step).</summary>
  /// <returns>Whether there was a mark.</returns>
  public static bool Accept(ResourceTable table, string key, string culture) {
    ArgumentNullException.ThrowIfNull(table);
    if (!NeedsReview(table, key, culture))
      return false;

    table.SetEntry(culture, key, table.GetEntry(key, culture)! with { Comment = null });
    return true;
  }

  /// <summary>
  /// Asks a provider for the given keys of one culture and writes the suggestions as one undo step, each
  /// marked for review. Keys that are not text, or that have no neutral value, are not sent.
  /// </summary>
  /// <returns>How many values were suggested.</returns>
  public static async Task<int> SuggestAsync(ResourceTable table, ITranslationSuggestionProvider provider, string culture, IEnumerable<string> keys, string sourceCulture = "en", IReadOnlyDictionary<string, string>? glossary = null, CancellationToken cancellationToken = default) {
    ArgumentNullException.ThrowIfNull(table);
    ArgumentNullException.ThrowIfNull(provider);
    ArgumentException.ThrowIfNullOrEmpty(culture);
    ArgumentNullException.ThrowIfNull(keys);
    if (table.Document(culture) is null)
      throw new KeyNotFoundException($"'{culture}' is not a culture of {table.Set.BaseName}.");

    var requests = keys.Distinct(StringComparer.Ordinal)
      .Select(k => (Key: k, Entry: table.GetEntry(k)))
      .Where(x => x.Entry is { Kind: ResxValueKind.String, Value: { Length: > 0 } })
      .Select(x => new TranslationRequest(x.Key, x.Entry!.Value!, x.Entry.Comment))
      .ToList();
    if (requests.Count == 0)
      return 0;

    var suggestions = await provider.SuggestAsync(requests, sourceCulture, culture, glossary ?? new Dictionary<string, string>(), cancellationToken).ConfigureAwait(true);
    if (suggestions.Count != requests.Count)
      throw new InvalidOperationException($"{provider.Name} answered {suggestions.Count} suggestions for {requests.Count} texts.");

    var count = 0;
    table.Batch($"Suggest {culture} ({provider.Name})", t => {
      for (var i = 0; i < requests.Count; ++i)
        if (suggestions[i] is { Length: > 0 } suggestion) {
          var template = t.GetEntry(requests[i].Key)!;
          t.SetEntry(culture, requests[i].Key, template with { Value = suggestion, Comment = ReviewMarker });
          ++count;
        }
    });
    return count;
  }
}
