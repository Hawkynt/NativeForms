using System.Globalization;

namespace Hawkynt.NativeForms;

/// <summary>
/// One culture a <see cref="CulturePicker"/> lists: its code, English and native names, text direction
/// and the region whose flag it shows. Plain data, so the list also works where the runtime has no
/// culture data (<c>InvariantGlobalization</c>), and an application can hand the picker its own list.
/// </summary>
public sealed class CultureEntry {
  /// <summary>Creates an entry from explicit values.</summary>
  /// <param name="name">The culture code, such as <c>de-DE</c> or <c>de</c>.</param>
  /// <param name="englishName">The English display name; the code when empty.</param>
  /// <param name="nativeName">The name in the language itself; the code when empty.</param>
  /// <param name="isRightToLeft">Whether the language is written right to left.</param>
  /// <exception cref="ArgumentException"><paramref name="name"/> is null or empty.</exception>
  public CultureEntry(string name, string? englishName = null, string? nativeName = null, bool isRightToLeft = false) {
    ArgumentException.ThrowIfNullOrEmpty(name);
    this.Name = name;
    this.EnglishName = string.IsNullOrEmpty(englishName) ? name : englishName;
    this.NativeName = string.IsNullOrEmpty(nativeName) ? name : nativeName;
    this.IsRightToLeft = isRightToLeft;
    this.Region = RegionOf(name);
  }

  /// <summary>The culture code (BCP 47), such as <c>de-DE</c>.</summary>
  public string Name { get; }

  /// <summary>The English display name, such as <c>German (Germany)</c>.</summary>
  public string EnglishName { get; }

  /// <summary>The name in the language itself, such as <c>Deutsch (Deutschland)</c>.</summary>
  public string NativeName { get; }

  /// <summary>Whether the language is written right to left.</summary>
  public bool IsRightToLeft { get; }

  /// <summary>Whether the entry names a language without a region (<c>de</c> rather than <c>de-DE</c>).</summary>
  public bool IsNeutral => this.Region is null;

  /// <summary>The lower-case region code the flag is keyed by (<c>de</c> for <c>de-DE</c>), or
  /// <see langword="null"/> for a neutral culture.</summary>
  public string? Region { get; }

  /// <summary>
  /// The runtime culture, or <see langword="null"/> where the runtime cannot create it, as under
  /// <c>InvariantGlobalization</c>.
  /// </summary>
  public CultureInfo? Culture {
    get {
      if (_cultureResolved)
        return _culture;

      _cultureResolved = true;
      try {
        _culture = CultureInfo.GetCultureInfo(this.Name);
      } catch (CultureNotFoundException) {
        _culture = null;
      }

      return _culture;
    }
  }

  private CultureInfo? _culture;
  private bool _cultureResolved;

  /// <summary>Whether <paramref name="search"/> occurs in the English name, the native name or the code,
  /// ignoring case. An empty search matches everything.</summary>
  public bool Matches(string search)
      => search.Length == 0
         || this.EnglishName.Contains(search, StringComparison.OrdinalIgnoreCase)
         || this.NativeName.Contains(search, StringComparison.OrdinalIgnoreCase)
         || this.Name.Contains(search, StringComparison.OrdinalIgnoreCase);

  /// <inheritdoc/>
  public override string ToString() => this.Name;

  /// <summary>Creates the entry for a runtime culture.</summary>
  public static CultureEntry FromCulture(CultureInfo culture) {
    ArgumentNullException.ThrowIfNull(culture);
    var entry = new CultureEntry(culture.Name, culture.EnglishName, culture.NativeName, culture.TextInfo.IsRightToLeft) {
      _culture = culture,
      _cultureResolved = true,
    };
    return entry;
  }

  /// <summary>
  /// The cultures the runtime knows, as entries sorted by English name, the invariant culture left out.
  /// Under <c>InvariantGlobalization</c>, where the runtime has no culture data, the list degrades to
  /// code-only entries for the common cultures instead of failing.
  /// </summary>
  /// <param name="types">Which cultures to list; neutral and specific by default.</param>
  public static IReadOnlyList<CultureEntry> GetCultures(CultureTypes types = CultureTypes.NeutralCultures | CultureTypes.SpecificCultures)
      => GetCultures(types, IsInvariantGlobalization());

  /// <summary>The list for an explicit globalization mode, so both paths can be exercised.</summary>
  internal static IReadOnlyList<CultureEntry> GetCultures(CultureTypes types, bool invariant) {
    var result = new List<CultureEntry>();
    if (!invariant)
      try {
        foreach (var culture in CultureInfo.GetCultures(types))
          if (culture.Name.Length > 0)
            result.Add(FromCulture(culture));
      } catch (CultureNotFoundException) {
        result.Clear();
      }

    if (result.Count == 0)
      foreach (var code in _CommonCodes.Split(' ', StringSplitOptions.RemoveEmptyEntries)) {
        var neutral = code.IndexOf('-') < 0;
        if (neutral ? (types & CultureTypes.NeutralCultures) != 0 : (types & CultureTypes.SpecificCultures) != 0)
          result.Add(new CultureEntry(code, isRightToLeft: IsRightToLeftCode(code)));
      }

    result.Sort(static (a, b) => {
      var byName = string.Compare(a.EnglishName, b.EnglishName, StringComparison.OrdinalIgnoreCase);
      return byName != 0 ? byName : string.CompareOrdinal(a.Name, b.Name);
    });
    return result;
  }

  private static bool IsInvariantGlobalization() {
#if !NETFRAMEWORK || NET46_OR_GREATER
    if (AppContext.TryGetSwitch("System.Globalization.Invariant", out var invariant))
      return invariant;
#endif

    var variable = Environment.GetEnvironmentVariable("DOTNET_SYSTEM_GLOBALIZATION_INVARIANT");
    return variable is "1" || string.Equals(variable, "true", StringComparison.OrdinalIgnoreCase);
  }

  /// <summary>The region subtag of a culture code, lower-cased: the last subtag when it is two letters or
  /// three digits (<c>sr-Latn-RS</c> → <c>rs</c>, <c>es-419</c> → <c>419</c>), else none.</summary>
  internal static string? RegionOf(string name) {
    var dash = name.LastIndexOf('-');
    if (dash <= 0)
      return null;

    var tag = name.AsSpan(dash + 1);
    var isLetters = tag.Length == 2 && char.IsAsciiLetter(tag[0]) && char.IsAsciiLetter(tag[1]);
    var isDigits = tag.Length == 3 && char.IsAsciiDigit(tag[0]) && char.IsAsciiDigit(tag[1]) && char.IsAsciiDigit(tag[2]);
    return isLetters || isDigits ? tag.ToString().ToLowerInvariant() : null;
  }

  /// <summary>Right-to-left languages by code, for the code-only fallback that has no text info.</summary>
  private static bool IsRightToLeftCode(string code) {
    var dash = code.IndexOf('-');
    var language = dash < 0 ? code : code[..dash];
    return language is "ar" or "he" or "fa" or "ur" or "ps" or "sd" or "ug" or "yi" or "dv" or "ckb" or "syr";
  }

  /// <summary>The cultures the code-only fallback lists: the common languages and their main regions.</summary>
  private const string _CommonCodes =
      "af af-ZA am am-ET ar ar-AE ar-EG ar-SA az az-Latn-AZ be be-BY bg bg-BG bn bn-BD bn-IN bs bs-Latn-BA "
      + "ca ca-ES cs cs-CZ cy cy-GB da da-DK de de-AT de-CH de-DE el el-GR en en-AU en-CA en-GB en-IE en-IN "
      + "en-NZ en-US en-ZA es es-419 es-AR es-ES es-MX et et-EE eu eu-ES fa fa-IR fi fi-FI fil fil-PH fr fr-BE "
      + "fr-CA fr-CH fr-FR ga ga-IE gl gl-ES gu gu-IN he he-IL hi hi-IN hr hr-HR hu hu-HU hy hy-AM id id-ID is "
      + "is-IS it it-CH it-IT ja ja-JP ka ka-GE kk kk-KZ km km-KH kn kn-IN ko ko-KR lt lt-LT lv lv-LV mk mk-MK "
      + "ml ml-IN mn mn-MN mr mr-IN ms ms-MY mt mt-MT nb nb-NO ne ne-NP nl nl-BE nl-NL pa pa-IN pl pl-PL ps "
      + "ps-AF pt pt-BR pt-PT ro ro-RO ru ru-RU sk sk-SK sl sl-SI sq sq-AL sr sr-Latn-RS sv sv-SE sw sw-KE ta "
      + "ta-IN te te-IN th th-TH tr tr-TR uk uk-UA ur ur-PK uz uz-Latn-UZ vi vi-VN zh zh-CN zh-HK zh-TW zu zu-ZA";
}
