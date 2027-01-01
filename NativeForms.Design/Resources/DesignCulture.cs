namespace Hawkynt.NativeForms.Design;

/// <summary>A translated surface has an isolated undo history. Only explicit changes to localizable
/// properties flow back to the resource table. Inherited values and mirrored positions stay in the preview.</summary>
internal static class DesignCulture {
  /// <summary>Creates a surface history over the effective values of a form in an existing culture.</summary>
  public static DesignHistory Create(DesignHistory neutral, ResourceTable resources, string culture) {
    ArgumentNullException.ThrowIfNull(neutral);
    ArgumentNullException.ThrowIfNull(resources);
    ArgumentException.ThrowIfNullOrEmpty(culture);
    var document = DesignDocument.Parse(neutral.Text, rootType: neutral.Document.RootType, constants: neutral.Document.Constants);
    var localization = DesignLocalization.Over(document, resources);
    var own = resources.Document(culture) ?? throw new ArgumentException("Unknown form culture.", nameof(culture));
    var entries = own.Entries.DistinctBy(e => e.Name).ToDictionary(e => e.Name);
    var fallback = new Stack<string>();
    for (var c = culture; c.Length > 0; c = c.Contains('-') ? c[..c.LastIndexOf('-')] : "")
      fallback.Push(c);
    foreach (var name in fallback)
      foreach (var (component, property, value) in localization.Overrides(name))
        if (document.FindComponent(component) is not null && DesignLocalization.IsLocalizableProperty(property))
          document.SetProperty(component, property, value);

    // The designer can ship with invariant globalization. Use the same fallback as CulturePicker.
    var language = culture.Split('-')[0];
    var rtl = CultureEntry.GetCultures().Any(c => c.IsRightToLeft &&
      (c.Name.Equals(culture, StringComparison.OrdinalIgnoreCase) || c.Name.Equals(language, StringComparison.OrdinalIgnoreCase)));
    if (rtl && localization.GetEffectiveValue(DesignDocument.RootName, "RightToLeft", culture)?.Code is not "RightToLeft.No") {
      document.SetProperty(DesignDocument.RootName, "RightToLeft", DesignValue.Enum("RightToLeft", "Yes"));

      // A form previews the right-to-left culture mirrored, as RightToLeftLayout shows it (#456),
      // unless the form or the culture turned that off.
      if (document.RootType is "Form" && localization.GetEffectiveValue(DesignDocument.RootName, "RightToLeftLayout", culture)?.Code is not "false")
        document.SetProperty(DesignDocument.RootName, "RightToLeftLayout", DesignValue.Bool(true));
    }
    var history = new DesignHistory(document, codeBehind: neutral.CodeBehind);
    var baseline = Values(document);
    var structure = Structure(document).ToArray();
    history.ValidateCultureEdit = (next, code) => {
      if (code != neutral.CodeBehind || !structure.SequenceEqual(Structure(next)))
        throw new InvalidOperationException("Switch to Default to change code, components or non-localizable properties.");

      foreach (var (key, value) in Values(next))
        if (baseline.GetValueOrDefault(key) != value && !DesignResourceValue.CanStore(value))
          throw new InvalidOperationException($"'{key}' cannot be stored in a culture resource.");
    };

    var previous = baseline;
    history.Changed += (_, _) => {
      var current = Values(history.Document);
      var changes = previous.Keys.Union(current.Keys).Where(k => previous.GetValueOrDefault(k) != current.GetValueOrDefault(k)).ToArray();
      resources.Batch($"Edit {culture}", table => {
        foreach (var key in changes) {
          var original = entries.GetValueOrDefault(key);
          var value = current.GetValueOrDefault(key);
          var entry = original;
          if (value != baseline.GetValueOrDefault(key)) {
            entry = value is null ? null : DesignResourceValue.ToEntry(key, value) with { Comment = original?.Comment };
          }
          table.SetEntry(culture, key, entry);
        }
      });
      previous = current;
    };
    return history;
  }

  private static bool Translatable(DesignStatement s)
    => s is { Kind: DesignStatementKind.Property, Target: not null, Member: not null, Value: not null }
       && DesignLocalization.IsLocalizableProperty(s.Member);

  private static Dictionary<string, DesignValue> Values(DesignDocument document) {
    Dictionary<string, DesignValue> result = [];
    foreach (var statement in document.LiveStatements.Where(Translatable))
      result[DesignLocalization.KeyOf(statement.Target!, statement.Member!)] = statement.Value!;
    return result;
  }

  private static IEnumerable<string> Structure(DesignDocument document)
    => document.LiveStatements.Where(s => !Translatable(s)).Select(s => s.Text);
}
