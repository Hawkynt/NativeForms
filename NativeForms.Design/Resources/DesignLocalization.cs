namespace Hawkynt.NativeForms.Design;

/// <summary>
/// The per-culture property values of a localizable form (#231): <c>MainForm.Designer.cs</c> keeps the
/// neutral values as code literals, and <c>MainForm.de.resx</c> holds only what German changes, under
/// WinForms' names (<c>button1.Text</c>, <c>$this.Text</c>). <c>Localizable</c> is the
/// <c>$this.Localizable</c> metadata row of <c>MainForm.resx</c>, as Visual Studio writes it, and turning
/// it on adds <c>this.ApplyCultureResources();</c> to <c>InitializeComponent</c>. The toolkit's source
/// generator writes that method from the <c>.resx</c> files: typed assignments, no reflection.
/// </summary>
/// <example>
/// <code>
/// var document = DesignDocument.Parse(File.ReadAllText("MainForm.Designer.cs"));
/// var localization = DesignLocalization.Open(document, "MainForm.Designer.cs");
/// localization.SetLocalizable(true);
/// localization.SetValue("okButton", "Text", "de", DesignValue.String("Speichern"));
/// localization.Save();   // MainForm.resx (Localizable) and MainForm.de.resx; the caller writes the .Designer.cs
/// </code>
/// </example>
public sealed class DesignLocalization {
  /// <summary>The metadata row of the neutral <c>.resx</c> that marks a form localizable.</summary>
  public const string LocalizableKey = "$this.Localizable";

  /// <summary>The name the form itself has in a row name (<c>$this.Text</c>).</summary>
  public const string RootKey = "$this";

  /// <summary>
  /// The properties that are stored per culture: what a translation changes (text, layout, font, reading
  /// order, images), as WinForms marks them <c>[Localizable(true)]</c>.
  /// </summary>
  public static IReadOnlySet<string> LocalizableProperties { get; } = new HashSet<string>(StringComparer.Ordinal) {
    "Text", "Size", "ClientSize", "Location", "Font", "RightToLeft", "RightToLeftLayout", "Padding", "Margin",
    "MinimumSize", "MaximumSize", "Anchor", "Dock", "AutoSize", "TextAlign", "ImageAlign", "CheckAlign",
    "TextImageRelation", "Image", "BackgroundImage", "Icon", "AccessibleName", "AccessibleDescription",
    "ToolTipText", "PlaceholderText", "HeaderText", "Width", "SplitterDistance", "ItemSize",
  };

  private DesignLocalization(DesignDocument document, ResourceTable resources) {
    this.Document = document;
    this.Resources = resources;
  }

  /// <summary>The form's code model, which holds the neutral values.</summary>
  public DesignDocument Document { get; }

  /// <summary>The form's <c>.resx</c> files.</summary>
  public ResourceTable Resources { get; }

  /// <summary>Opens the <c>.resx</c> files that belong to a form's <c>.Designer.cs</c> (<c>MainForm.Designer.cs</c> → <c>MainForm.resx</c> and its cultures).</summary>
  /// <exception cref="FormatException">A file is not a resource file.</exception>
  public static DesignLocalization Open(DesignDocument document, string designerPath) {
    ArgumentNullException.ThrowIfNull(document);
    ArgumentException.ThrowIfNullOrEmpty(designerPath);
    return new(document, ResourceTable.Load(ResourcePathOf(designerPath)));
  }

  /// <summary>Uses <c>.resx</c> files already open (the resource editor's, for one).</summary>
  public static DesignLocalization Over(DesignDocument document, ResourceTable resources) {
    ArgumentNullException.ThrowIfNull(document);
    ArgumentNullException.ThrowIfNull(resources);
    return new(document, resources);
  }

  /// <summary>The neutral <c>.resx</c> path of a form: <c>MainForm.Designer.cs</c> and <c>MainForm.cs</c> both give <c>MainForm.resx</c>.</summary>
  public static string ResourcePathOf(string designerPath) {
    ArgumentException.ThrowIfNullOrEmpty(designerPath);
    var directory = Path.GetDirectoryName(Path.GetFullPath(designerPath))!;
    var name = Path.GetFileName(designerPath);
    foreach (var suffix in (string[])[".Designer.cs", ".cs"])
      if (name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)) {
        name = name[..^suffix.Length];
        break;
      }

    return Path.Combine(directory, name + ".resx");
  }

  /// <summary>The row name of a component's property: <c>button1.Text</c>, <c>$this.Text</c> for the form.</summary>
  public static string KeyOf(string component, string property) {
    ArgumentException.ThrowIfNullOrEmpty(component);
    ArgumentException.ThrowIfNullOrEmpty(property);
    return (component == DesignDocument.RootName ? RootKey : component) + "." + property;
  }

  /// <summary>The component and property of a row name, or <see langword="null"/> for any other row (<c>&gt;&gt;button1.Name</c>, a plain key).</summary>
  public static (string Component, string Property)? Parse(string key) {
    ArgumentNullException.ThrowIfNull(key);
    var dot = key.IndexOf('.');
    if (dot <= 0 || dot == key.Length - 1)
      return null;

    var head = key[..dot];
    var path = key[(dot + 1)..];
    var component = head == RootKey ? DesignDocument.RootName : head;
    if ((head != RootKey && !CodeNames.IsValid(head)) || path.Split('.').Any(p => !CodeNames.IsValid(p)))
      return null;

    return (component, path);
  }

  /// <summary>Whether a property path is stored per culture: its last segment is one of <see cref="LocalizableProperties"/>.</summary>
  public static bool IsLocalizableProperty(string property) {
    ArgumentNullException.ThrowIfNull(property);
    return LocalizableProperties.Contains(property[(property.LastIndexOf('.') + 1)..]);
  }

  /// <summary>Whether the form is localizable: the neutral <c>.resx</c> says so.</summary>
  public bool IsLocalizable
    => this.Resources.Neutral.FindMetadata(LocalizableKey)?.Value is { } value && bool.TryParse(value.Trim(), out var on) && on;

  /// <summary>The cultures with a <c>.resx</c> file (or added since the last save), by name.</summary>
  public IReadOnlyList<string> Cultures => this.Resources.Cultures;

  /// <summary>Adds a culture; its file is written once it holds a value.</summary>
  /// <exception cref="ArgumentException">The name is not a culture name.</exception>
  public void AddCulture(string culture) {
    if (!this.Cultures.Contains(culture, StringComparer.OrdinalIgnoreCase))
      this.Resources.AddCulture(culture);
  }

  /// <summary>
  /// Turns <c>Localizable</c> on or off: the <c>$this.Localizable</c> row of the neutral <c>.resx</c> and
  /// the call in <c>InitializeComponent</c>. Neutral values found in the neutral <c>.resx</c> (as WinForms
  /// keeps them) move into the code either way. Turning it off keeps the culture files: the generator
  /// ignores them until the form is localizable again, so nothing a translator did is lost. The row stays,
  /// set to <c>False</c>, so the file still reads as a form's and gets no accessor class.
  /// </summary>
  public void SetLocalizable(bool localizable) {
    this.Resources.Batch(localizable ? "Make localizable" : "Make not localizable", table => {
      this.FoldNeutralValues(table);
      table.Neutral.SetMetadata(LocalizableRow(localizable));
    });
    this.Document.SetAppliesCultureResources(localizable);
  }

  /// <summary>
  /// Brings the <c>.resx</c> files in line with the code before a save: the <c>$this.Localizable</c> row
  /// follows the call in <c>InitializeComponent</c> (which undo and redo may have changed), and the rows of
  /// components the form no longer has go. A form that never was localizable gets no <c>.resx</c>.
  /// </summary>
  /// <returns>The rows removed (<c>de: button1.Text</c>).</returns>
  public IReadOnlyList<string> Synchronize() {
    var applies = this.Document.AppliesCultureResources;
    if (applies != this.IsLocalizable && (applies || this.Resources.Neutral.FindMetadata(LocalizableKey) is not null))
      this.Resources.Batch(applies ? "Make localizable" : "Make not localizable", table => table.Neutral.SetMetadata(LocalizableRow(applies)));

    return this.Prune();
  }

  private static ResxEntry LocalizableRow(bool localizable) => new(LocalizableKey, localizable ? "True" : "False", TypeName: "System.Boolean, mscorlib");

  /// <summary>
  /// A property's value in a culture: the neutral value in the code for <see langword="null"/> or empty,
  /// otherwise the culture's own value, or <see langword="null"/> when the culture does not change it.
  /// </summary>
  public DesignValue? GetValue(string component, string property, string? culture) {
    if (string.IsNullOrEmpty(culture))
      return this.Document.FindComponent(component)?.Properties.LastOrDefault(p => p.Name == property)?.Value;

    return this.Resources.GetEntry(KeyOf(component, property), culture) is { } entry ? DesignResourceValue.FromEntry(entry) : null;
  }

  /// <summary>What a culture shows: its own value, else the next less specific culture's (<c>de-CH</c>, <c>de</c>), else the neutral one.</summary>
  public DesignValue? GetEffectiveValue(string component, string property, string? culture) {
    for (var c = culture ?? ""; c.Length > 0; c = c.Contains('-') ? c[..c.LastIndexOf('-')] : "")
      if (this.Cultures.Contains(c, StringComparer.OrdinalIgnoreCase) && this.GetValue(component, property, c) is { } value)
        return value;

    return this.GetValue(component, property, null);
  }

  /// <summary>
  /// Sets a property's value: in the code for the neutral culture (<see langword="null"/> or empty),
  /// otherwise in that culture's <c>.resx</c> (the culture is added when it is new).
  /// </summary>
  /// <exception cref="InvalidOperationException">A culture value on a form that is not localizable.</exception>
  /// <exception cref="ArgumentException">An unknown component, a property that is not localizable, or a value with no <c>.resx</c> form.</exception>
  public void SetValue(string component, string property, string? culture, DesignValue value) {
    ArgumentNullException.ThrowIfNull(value);
    if (string.IsNullOrEmpty(culture)) {
      this.Document.SetProperty(component, property, value);
      return;
    }

    if (!this.IsLocalizable)
      throw new InvalidOperationException("The form is not localizable; set Localizable first.");
    if (this.Document.FindComponent(component) is null)
      throw new ArgumentException($"There is no component '{component}'.", nameof(component));
    if (!IsLocalizableProperty(property))
      throw new ArgumentException($"'{property}' is not stored per culture.", nameof(property));

    var entry = DesignResourceValue.ToEntry(KeyOf(component, property), value);
    this.Resources.Batch($"{culture}: {component}.{property}", table => {
      if (!table.Cultures.Contains(culture, StringComparer.OrdinalIgnoreCase))
        table.AddCulture(culture);

      table.SetEntry(culture, entry.Name, entry);
    });
  }

  /// <summary>Removes a culture's value, so the culture shows the neutral one again.</summary>
  /// <returns>Whether the culture had one.</returns>
  public bool RemoveValue(string component, string property, string culture) {
    ArgumentException.ThrowIfNullOrEmpty(culture);
    var key = KeyOf(component, property);
    if (this.Resources.GetEntry(key, culture) is null)
      return false;

    this.Resources.SetEntry(culture, key, null);
    return true;
  }

  /// <summary>The values a culture sets, in file order.</summary>
  public IReadOnlyList<(string Component, string Property, DesignValue Value)> Overrides(string culture) {
    ArgumentException.ThrowIfNullOrEmpty(culture);
    List<(string, string, DesignValue)> result = [];
    if (this.Resources.Document(culture) is not { } document)
      return result;

    foreach (var entry in document.Entries)
      if (Parse(entry.Name) is (var component, var property) && DesignResourceValue.FromEntry(entry) is { } value)
        result.Add((component, property, value));

    return result;
  }

  /// <summary>Removes the culture values of components the form no longer has (after a delete or a rename).</summary>
  /// <returns>The rows removed.</returns>
  public IReadOnlyList<string> Prune() {
    List<string> removed = [];
    var stale = this.Resources.Cultures
      .SelectMany(c => this.Resources.Document(c)!.Entries.Select(e => (Culture: c, e.Name)))
      .Where(r => Parse(r.Name) is (var component, _) && this.Document.FindComponent(component) is null)
      .ToList();
    if (stale.Count == 0)
      return removed;

    this.Resources.Batch("Remove values of deleted components", table => {
      foreach (var (culture, name) in stale) {
        table.SetEntry(culture, name, null);
        removed.Add($"{culture}: {name}");
      }
    });
    return removed;
  }

  /// <summary>Renames a component's rows in every culture, after the component was renamed in the code.</summary>
  public void RenameComponent(string oldName, string newName) {
    ArgumentException.ThrowIfNullOrEmpty(oldName);
    ArgumentException.ThrowIfNullOrEmpty(newName);
    var moves = this.Resources.Cultures
      .SelectMany(c => this.Resources.Document(c)!.Entries.Where(e => Parse(e.Name) is (var component, _) && component == oldName).Select(e => (Culture: c, Entry: e)))
      .ToList();
    if (moves.Count == 0)
      return;

    this.Resources.Batch($"Rename {oldName}", table => {
      foreach (var (culture, entry) in moves) {
        var (_, property) = Parse(entry.Name)!.Value;
        table.SetEntry(culture, entry.Name, null);
        table.SetEntry(culture, KeyOf(newName, property), entry);
      }
    });
  }

  /// <summary>Writes the <c>.resx</c> files that changed; the caller writes the <c>.Designer.cs</c>.</summary>
  /// <returns>The files written or deleted.</returns>
  public IReadOnlyList<string> Save() => this.Resources.Save();

  /// <summary>Moves neutral property rows (<c>button1.Text</c> in <c>MainForm.resx</c>) into the code as literals.</summary>
  private void FoldNeutralValues(ResourceTable table) {
    foreach (var entry in table.Neutral.Entries.ToList()) {
      if (Parse(entry.Name) is not (var component, var property) || this.Document.FindComponent(component) is null)
        continue;
      if (DesignResourceValue.FromEntry(entry) is not { } value)
        continue;

      this.Document.SetProperty(component, property, value);
      table.Neutral.Remove(entry.Name);
    }
  }
}
