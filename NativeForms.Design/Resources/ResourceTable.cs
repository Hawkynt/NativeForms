using System.Globalization;
using System.Text.RegularExpressions;

namespace Hawkynt.NativeForms.Design;

/// <summary>The state of one culture's value of a key in a <see cref="ResourceTable"/>.</summary>
public enum ResourceCellState {
  /// <summary>The culture has its own value.</summary>
  Translated,

  /// <summary>The culture has a value, but it is the neutral one.</summary>
  Untranslated,

  /// <summary>The culture has no value; the neutral one shows at run time.</summary>
  Missing,

  /// <summary>The key is not in the neutral file (only in culture files), or this is the neutral column.</summary>
  NotApplicable,
}

/// <summary>Which rows a <see cref="ResourceFilter"/> keeps by translation state.</summary>
public enum ResourceMissingFilter {
  /// <summary>Every row.</summary>
  All,

  /// <summary>Rows missing (or untranslated) in at least one culture.</summary>
  AnyCulture,

  /// <summary>Rows missing (or untranslated) in <see cref="ResourceFilter.Culture"/>.</summary>
  SelectedCulture,
}

/// <summary>What a <see cref="ResourceTable"/> view shows.</summary>
/// <param name="Missing">Rows by translation state.</param>
/// <param name="Culture">The culture of <see cref="ResourceMissingFilter.SelectedCulture"/>.</param>
/// <param name="ChangedOnly">Only rows changed since the last save.</param>
/// <param name="Search">Text in a key, a value of any culture or a comment; empty for all.</param>
/// <param name="UseRegex">Whether <paramref name="Search"/> is a regular expression.</param>
/// <param name="Kind">Only rows whose neutral value is of this kind, or <see langword="null"/>.</param>
/// <param name="IncludeUntranslated">Whether a value equal to the neutral one counts as missing.</param>
public sealed record ResourceFilter(
  ResourceMissingFilter Missing = ResourceMissingFilter.All,
  string? Culture = null,
  bool ChangedOnly = false,
  string Search = "",
  bool UseRegex = false,
  ResxValueKind? Kind = null,
  bool IncludeUntranslated = true) {
  /// <summary>Shows everything.</summary>
  public static ResourceFilter None { get; } = new();
}

/// <summary>Where a search matched: the key, a culture's value (<see cref="Culture"/>, empty for neutral) or the comment.</summary>
/// <param name="Key">The row.</param>
/// <param name="Culture">The culture of a value match, <c>""</c> for the neutral value, or <see langword="null"/>.</param>
/// <param name="InKey">Whether the key matched.</param>
/// <param name="InComment">Whether the comment matched.</param>
public sealed record ResourceMatch(string Key, string? Culture, bool InKey, bool InComment);

/// <summary>
/// The resource editor's model (#228): one base name with all its culture files as a table, key by key,
/// with per-culture states, filters, search, statistics, undo and redo, and a save that writes only the
/// files that changed. Every edit goes through <see cref="ResxDocument"/>, so the files keep their layout
/// and an edit that is undone writes nothing.
/// </summary>
/// <example>
/// <code>
/// var table = ResourceTable.Load("Strings.resx");
/// table.AddCulture("de");
/// table.SetValue("Save", "de", "Speichern");
/// table.Save();   // writes Strings.de.resx with that one entry
/// </code>
/// </example>
public sealed class ResourceTable {
  private readonly Dictionary<string, ResxDocument> _cultures = new(StringComparer.OrdinalIgnoreCase);
  private readonly Dictionary<string, byte[]?> _saved = new(StringComparer.OrdinalIgnoreCase);
  private readonly HashSet<string> _removed = new(StringComparer.OrdinalIgnoreCase);
  private readonly List<Step> _undo = [];
  private readonly List<Step> _redo = [];
  private ResxDocument _neutral;
  private byte[]? _savedNeutral;

  private sealed record Snapshot(byte[] Neutral, Dictionary<string, byte[]> Cultures, string[] Removed);

  private sealed record Step(string Description, Snapshot Before, Snapshot After);

  private ResourceTable(ResxCultureSet set, ResxDocument neutral) {
    this.Set = set;
    _neutral = neutral;
  }

  /// <summary>The files: base name, folder and cultures.</summary>
  public ResxCultureSet Set { get; }

  /// <summary>Opens the set a file belongs to (neutral or culture file).</summary>
  /// <exception cref="FormatException">A file is not a resource file.</exception>
  public static ResourceTable Load(string path) => Load(ResxCultureSet.Of(path));

  /// <summary>Opens a set. A set without a neutral file starts with an empty one, written on the first save that needs it.</summary>
  /// <exception cref="FormatException">A file is not a resource file.</exception>
  public static ResourceTable Load(ResxCultureSet set) {
    ArgumentNullException.ThrowIfNull(set);
    var neutralBytes = set.NeutralPath is { } path ? File.ReadAllBytes(path) : null;
    var table = new ResourceTable(set, neutralBytes is null ? ResxDocument.CreateEmpty() : ResxDocument.Parse(neutralBytes)) { _savedNeutral = neutralBytes };
    foreach (var (culture, file) in set.Cultures) {
      var bytes = File.ReadAllBytes(file);
      table._cultures[culture] = ResxDocument.Parse(bytes);
      table._saved[culture] = bytes;
    }

    return table;
  }

  /// <summary>Raised after every edit, undo, redo and save.</summary>
  public event EventHandler? Changed;

  /// <summary>The culture columns, ordered by name.</summary>
  public IReadOnlyList<string> Cultures => [.. _cultures.Keys.Order(StringComparer.OrdinalIgnoreCase)];

  /// <summary>The neutral file's document.</summary>
  public ResxDocument Neutral => _neutral;

  /// <summary>A culture's document, or <see langword="null"/> for a culture the table does not have.</summary>
  public ResxDocument? Document(string? culture) => string.IsNullOrEmpty(culture) ? _neutral : _cultures.GetValueOrDefault(culture);

  /// <summary>The keys: the neutral file's in file order, then keys only culture files have, by name.</summary>
  public IReadOnlyList<string> Keys {
    get {
      var keys = _neutral.Entries.Select(e => e.Name).ToList();
      var seen = keys.ToHashSet(StringComparer.Ordinal);
      foreach (var extra in _cultures.Values.SelectMany(d => d.Entries).Select(e => e.Name).Where(seen.Add).Order(StringComparer.Ordinal).ToList())
        keys.Add(extra);

      return keys;
    }
  }

  /// <summary>A key's entry in a culture (<see langword="null"/> or empty: neutral), or <see langword="null"/>.</summary>
  public ResxEntry? GetEntry(string key, string? culture = null) => this.Document(culture)?.Find(key);

  /// <summary>A key's value text in a culture (<see langword="null"/> or empty: neutral), or <see langword="null"/>.</summary>
  public string? GetValue(string key, string? culture = null) => this.GetEntry(key, culture)?.Value;

  /// <summary>A key's comment: the neutral file's, else the first culture's that has one.</summary>
  public string? GetComment(string key)
    => _neutral.Find(key)?.Comment ?? this.Cultures.Select(c => _cultures[c].Find(key)?.Comment).FirstOrDefault(c => c is not null);

  /// <summary>The kind of a key's value (neutral, else the first culture that has it).</summary>
  public ResxValueKind KindOf(string key)
    => (_neutral.Find(key) ?? this.Cultures.Select(c => _cultures[c].Find(key)).FirstOrDefault(e => e is not null))?.Kind ?? ResxValueKind.String;

  /// <summary>The state of a culture's value.</summary>
  public ResourceCellState GetState(string key, string culture) {
    ArgumentException.ThrowIfNullOrEmpty(culture);
    var neutral = _neutral.Find(key);
    if (neutral is null)
      return ResourceCellState.NotApplicable;

    var entry = this.GetEntry(key, culture);
    if (entry is null)
      return ResourceCellState.Missing;

    return entry.Value == neutral.Value && neutral.Kind == ResxValueKind.String && !string.IsNullOrEmpty(neutral.Value)
      ? ResourceCellState.Untranslated
      : ResourceCellState.Translated;
  }

  /// <summary>Whether a culture's value (or the neutral one, culture empty) differs from the last save.</summary>
  public bool IsChanged(string key, string? culture = null) {
    var saved = string.IsNullOrEmpty(culture) ? _savedNeutral : _saved.GetValueOrDefault(culture!);
    var before = saved is null ? null : SavedEntry(saved, key);
    return before != this.GetEntry(key, culture);
  }

  private readonly Dictionary<byte[], ResxDocument> _savedDocuments = new(ReferenceEqualityComparer.Instance);

  private ResxEntry? SavedEntry(byte[] saved, string key) {
    if (!_savedDocuments.TryGetValue(saved, out var document))
      _savedDocuments[saved] = document = ResxDocument.Parse(saved);

    return document.Find(key);
  }

  /// <summary>Whether a key is changed since the last save in any column.</summary>
  public bool IsRowChanged(string key) => this.IsChanged(key) || _cultures.Keys.Any(c => this.IsChanged(key, c));

  /// <summary>Whether anything differs from the files on disk.</summary>
  public bool IsDirty
    => _removed.Count > 0 || !Same(_neutral, _savedNeutral) || _cultures.Any(c => !Same(c.Value, _saved.GetValueOrDefault(c.Key)));

  private static bool Same(ResxDocument document, byte[]? saved)
    => saved is null ? document.Entries.Count == 0 && document.Metadata.Count == 0 : document.ToBytes().AsSpan().SequenceEqual(saved);

  // A designer may keep a translation open while the standalone resource editor changes the file.
  internal void CheckBeforeSave() {
    Check(null, _neutral, _savedNeutral);
    foreach (var (culture, document) in _cultures)
      Check(culture, document, _saved.GetValueOrDefault(culture));

    void Check(string? culture, ResxDocument document, byte[]? saved) {
      if (Same(document, saved))
        return;
      var file = this.Set.PathOf(culture);
      if (File.Exists(file) ? saved is null || !File.ReadAllBytes(file).AsSpan().SequenceEqual(saved) : saved is not null)
        throw new IOException($"'{file}' changed on disk. Reload the form or save a copy under another name.");
    }
  }

  /// <summary>The share of the neutral string keys a culture translates (present and different, or with an empty neutral value), 0 to 1.</summary>
  public double TranslatedRatio(string culture) {
    var keys = _neutral.Entries.Where(e => e.Kind == ResxValueKind.String).Select(e => e.Name).ToList();
    if (keys.Count == 0)
      return 1;

    return keys.Count(k => this.GetState(k, culture) == ResourceCellState.Translated) / (double)keys.Count;
  }

  /// <summary>The group of a key: its prefix up to the last dot (<c>Menu.File.Open</c> → <c>Menu.File</c>), or empty.</summary>
  public static string GroupOf(string key) {
    var dot = key.LastIndexOf('.');
    return dot <= 0 ? "" : key[..dot];
  }

  /// <summary>The keys the filter keeps, in <see cref="Keys"/> order.</summary>
  /// <exception cref="ArgumentException">The search is not a valid regular expression.</exception>
  public IReadOnlyList<string> Filter(ResourceFilter filter) {
    ArgumentNullException.ThrowIfNull(filter);
    var regex = SearchRegex(filter);
    return [.. this.Keys.Where(k => this.Keeps(k, filter, regex))];
  }

  /// <summary>Every place the search text occurs, row by row.</summary>
  /// <exception cref="ArgumentException">The search is not a valid regular expression.</exception>
  public IReadOnlyList<ResourceMatch> Search(string text, bool useRegex = false) {
    var regex = SearchRegex(new(Search: text, UseRegex: useRegex));
    if (regex is null)
      return [];

    List<ResourceMatch> matches = [];
    foreach (var key in this.Keys) {
      var inKey = regex.IsMatch(key);
      var inComment = this.GetComment(key) is { } comment && regex.IsMatch(comment);
      string? culture = null;
      foreach (var c in this.Cultures.Prepend(""))
        if (this.GetEntry(key, c) is { Kind: not ResxValueKind.ByteArray and not ResxValueKind.Serialized, Value: { } value } && regex.IsMatch(value)) {
          culture = c;
          break;
        }

      if (inKey || inComment || culture is not null)
        matches.Add(new(key, culture, inKey, inComment));
    }

    return matches;
  }

  private static Regex? SearchRegex(ResourceFilter filter) {
    if (string.IsNullOrEmpty(filter.Search))
      return null;

    try {
      return new Regex(filter.UseRegex ? filter.Search : Regex.Escape(filter.Search), RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
    } catch (ArgumentException e) {
      throw new ArgumentException($"'{filter.Search}' is not a valid regular expression: {e.Message}", nameof(filter), e);
    }
  }

  private bool Keeps(string key, ResourceFilter filter, Regex? regex) {
    if (filter.Kind is { } kind && this.KindOf(key) != kind)
      return false;

    if (filter.ChangedOnly && !this.IsRowChanged(key))
      return false;

    bool Lacks(string culture) => this.GetState(key, culture) switch {
      ResourceCellState.Missing => true,
      ResourceCellState.Untranslated => filter.IncludeUntranslated,
      _ => false,
    };

    switch (filter.Missing) {
      case ResourceMissingFilter.AnyCulture when !_cultures.Keys.Any(Lacks):
        return false;
      case ResourceMissingFilter.SelectedCulture when string.IsNullOrEmpty(filter.Culture) || !_cultures.ContainsKey(filter.Culture) || !Lacks(filter.Culture):
        return false;
    }

    if (regex is null)
      return true;

    if (regex.IsMatch(key) || (this.GetComment(key) is { } comment && regex.IsMatch(comment)))
      return true;

    return this.Cultures.Prepend("").Any(c => this.GetEntry(key, c) is { Kind: not ResxValueKind.ByteArray and not ResxValueKind.Serialized, Value: { } value } && regex.IsMatch(value));
  }

  #region Edits

  /// <summary>Whether there is an edit to undo.</summary>
  public bool CanUndo => _undo.Count > 0;

  /// <summary>Whether there is an undone edit to redo.</summary>
  public bool CanRedo => _redo.Count > 0;

  /// <summary>The number of steps <see cref="Undo"/> can take; a host ties its own changes to a step by it (#230).</summary>
  public int UndoDepth => _undo.Count;

  /// <summary>What <see cref="Undo"/> would revert, or <see langword="null"/>.</summary>
  public string? UndoDescription => _undo.Count > 0 ? _undo[^1].Description : null;

  /// <summary>What <see cref="Redo"/> would repeat, or <see langword="null"/>.</summary>
  public string? RedoDescription => _redo.Count > 0 ? _redo[^1].Description : null;

  /// <summary>
  /// Sets a key's value in a culture (<see langword="null"/> or empty: neutral). A culture value of
  /// <see langword="null"/> removes the culture's row, so the neutral value shows; a key the culture lacks
  /// gets a row of the neutral row's type.
  /// </summary>
  /// <exception cref="KeyNotFoundException">The culture is not a column.</exception>
  /// <exception cref="InvalidOperationException">The row cannot be edited (a serialized object).</exception>
  public void SetValue(string key, string? culture, string? value) {
    ArgumentException.ThrowIfNullOrEmpty(key);
    var document = this.DocumentOrThrow(culture);
    this.Edit(value is null ? "Clear " + key : "Edit " + key, () => {
      if (value is null) {
        if (document == _neutral)
          throw new InvalidOperationException("The neutral value cannot be cleared; remove the key instead.");

        document.Remove(key);
        return;
      }

      if (document.Find(key) is { } existing)
        document.Set(existing.IsEditable ? existing with { Value = value } : throw new InvalidOperationException($"'{key}' cannot be edited. {existing.ReadOnlyReason}"));
      else if (_neutral.Find(key) is { } template && document != _neutral)
        document.Set(template with { Value = value, Comment = null });
      else
        document.Set(ResxEntry.String(key, value));
    });
  }

  /// <summary>Sets a key's entry in a culture as a whole (an image, a typed value); <see langword="null"/> removes it.</summary>
  /// <exception cref="KeyNotFoundException">The culture is not a column.</exception>
  public void SetEntry(string? culture, string key, ResxEntry? entry) {
    var document = this.DocumentOrThrow(culture);
    this.Edit("Edit " + key, () => {
      if (entry is null)
        document.Remove(key);
      else
        document.Set(entry with { Name = key });
    });
  }

  /// <summary>Sets a key's comment in the neutral file; <see langword="null"/> or empty removes it.</summary>
  /// <exception cref="KeyNotFoundException">The key is not in the neutral file.</exception>
  public void SetComment(string key, string? comment)
    => this.Edit("Comment " + key, () => _neutral.SetComment(key, comment));

  /// <summary>Adds a string key to the neutral file.</summary>
  /// <exception cref="ArgumentException">The key is empty.</exception>
  /// <exception cref="InvalidOperationException">The key exists.</exception>
  public void AddKey(string key, string value = "", string? comment = null) {
    ArgumentException.ThrowIfNullOrEmpty(key);
    if (this.Keys.Contains(key))
      throw new InvalidOperationException($"A resource '{key}' already exists.");

    this.Edit("Add " + key, () => _neutral.Set(ResxEntry.String(key, value, string.IsNullOrEmpty(comment) ? null : comment)));
  }

  /// <summary>Removes a key from every file.</summary>
  /// <returns>Whether any file had it.</returns>
  public bool RemoveKey(string key) {
    if (!this.Keys.Contains(key))
      return false;

    this.Edit("Remove " + key, () => {
      _neutral.Remove(key);
      foreach (var document in _cultures.Values)
        document.Remove(key);
    });
    return true;
  }

  /// <summary>Copies a key with all its culture values under a new key.</summary>
  /// <exception cref="InvalidOperationException">The new key exists or the old one does not.</exception>
  public void DuplicateKey(string key, string newKey) {
    ArgumentException.ThrowIfNullOrEmpty(newKey);
    if (!this.Keys.Contains(key))
      throw new InvalidOperationException($"There is no resource '{key}'.");
    if (this.Keys.Contains(newKey))
      throw new InvalidOperationException($"A resource '{newKey}' already exists.");

    this.Edit("Duplicate " + key, () => {
      foreach (var document in _cultures.Values.Prepend(_neutral))
        if (document.Find(key) is { } entry)
          document.Set(entry with { Name = newKey });
    });
  }

  /// <summary>Renames a key in every file, in place.</summary>
  /// <exception cref="InvalidOperationException">The new key exists or the old one does not.</exception>
  public void RenameKey(string key, string newKey) {
    ArgumentException.ThrowIfNullOrEmpty(newKey);
    if (key == newKey)
      return;
    if (!this.Keys.Contains(key))
      throw new InvalidOperationException($"There is no resource '{key}'.");
    if (this.Keys.Contains(newKey))
      throw new InvalidOperationException($"A resource '{newKey}' already exists.");

    this.Edit($"Rename {key} to {newKey}", () => {
      foreach (var document in _cultures.Values.Prepend(_neutral))
        if (document.Contains(key))
          document.Rename(key, newKey);
    });
  }

  /// <summary>Adds a culture column; its file is written by the first save after it gets a value.</summary>
  /// <exception cref="ArgumentException">The name is not a culture name.</exception>
  /// <exception cref="InvalidOperationException">The culture is a column already.</exception>
  public void AddCulture(string culture) {
    ArgumentException.ThrowIfNullOrEmpty(culture);
    if (!ResxCultureSet.IsCultureName(culture))
      throw new ArgumentException($"'{culture}' is not a culture name.", nameof(culture));
    if (_cultures.ContainsKey(culture))
      throw new InvalidOperationException($"'{culture}' is a column already.");

    this.Edit("Add culture " + culture, () => {
      _removed.Remove(culture);
      _cultures[culture] = ResxDocument.CreateEmpty(_neutral.NewLine);
    });
  }

  /// <summary>Removes a culture column; the save deletes its file.</summary>
  /// <returns>Whether it was a column.</returns>
  public bool RemoveCulture(string culture) {
    if (!_cultures.ContainsKey(culture))
      return false;

    this.Edit("Remove culture " + culture, () => {
      _cultures.Remove(culture);
      if (_saved.ContainsKey(culture))
        _removed.Add(culture);
    });
    return true;
  }

  /// <summary>What a key's value is in a culture (<see langword="null"/> or empty: neutral), falling back to the neutral value.</summary>
  /// <returns>The description, or <see langword="null"/> when neither has the key.</returns>
  public ResourceValueInfo? Describe(string key, string? culture = null)
    => (this.GetEntry(key, culture) ?? this.GetEntry(key)) is { } entry ? ResourceValues.Describe(entry, this.Set.Directory) : null;

  /// <summary>
  /// Adds files as new keys in one undo step (#229): each key is the file name made an identifier, made
  /// unique with a number. Linked files become <c>ResXFileRef</c> entries relative to the <c>.resx</c>;
  /// embedded ones carry their bytes.
  /// </summary>
  /// <returns>The new keys, in the order of the files.</returns>
  /// <exception cref="IOException">An embedded file cannot be read.</exception>
  public IReadOnlyList<string> AddFiles(IEnumerable<string> files, bool embed) {
    ArgumentNullException.ThrowIfNull(files);
    var list = files.ToList();
    var keys = new List<string>(list.Count);
    if (list.Count == 0)
      return keys;

    this.Batch(list.Count == 1 ? "Add " + Path.GetFileName(list[0]) : $"Add {list.Count} files", t => {
      var taken = t.Keys.ToHashSet(StringComparer.Ordinal);
      foreach (var file in list) {
        var key = ResourceValues.KeyFor(file);
        for (var n = 2; taken.Contains(key); ++n)
          key = ResourceValues.KeyFor(file) + "_" + n.ToString(CultureInfo.InvariantCulture);

        taken.Add(key);
        keys.Add(key);
        t.SetEntry(null, key, ResourceValues.FromFile(key, file, t.Set.Directory, embed));
      }
    });
    return keys;
  }

  /// <summary>
  /// Replaces a key's value in a culture (<see langword="null"/> or empty: neutral) with a file, linked or
  /// embedded; a culture gets its own image this way. The neutral comment stays.
  /// </summary>
  /// <exception cref="KeyNotFoundException">The culture is not a column.</exception>
  /// <exception cref="IOException">An embedded file cannot be read.</exception>
  public void ReplaceFromFile(string key, string? culture, string file, bool embed) {
    ArgumentException.ThrowIfNullOrEmpty(key);
    var comment = string.IsNullOrEmpty(culture) ? this.GetEntry(key)?.Comment : null;
    this.SetEntry(culture, key, ResourceValues.FromFile(key, file, this.Set.Directory, embed, comment));
  }

  /// <summary>Points a linked value at another file (a moved or renamed one).</summary>
  /// <exception cref="InvalidOperationException">The value is not a linked file.</exception>
  public void Relink(string key, string? culture, string file) {
    var entry = this.GetEntry(key, culture) ?? throw new InvalidOperationException($"'{key}' has no value in {(string.IsNullOrEmpty(culture) ? "the neutral file" : culture)}.");
    this.SetEntry(culture, key, ResourceValues.Relink(entry, file, this.Set.Directory));
  }

  /// <summary>Writes a value's bytes (or text) to a file: an embedded image, a linked file's content, a string.</summary>
  /// <exception cref="InvalidOperationException">The value has no bytes to write (a missing linked file, a typed value).</exception>
  public void ExportValue(string key, string? culture, string file) {
    var entry = this.GetEntry(key, culture) ?? this.GetEntry(key) ?? throw new InvalidOperationException($"There is no resource '{key}'.");
    if (entry.Kind == ResxValueKind.String) {
      File.WriteAllText(file, entry.Value ?? "");
      return;
    }

    var bytes = ResourceValues.ReadBytes(entry, this.Set.Directory)
      ?? throw new InvalidOperationException(entry.FileReference is { } link ? $"The linked file {link.Path} is missing." : $"'{key}' is not a file or image.");
    File.WriteAllBytes(file, bytes);
  }

  /// <summary>
  /// Runs several edits as one undo step (an import, a batch of suggestions). Nothing is recorded when
  /// nothing changed; an edit that throws leaves the table as it was and rethrows.
  /// </summary>
  public void Batch(string description, Action<ResourceTable> edits) {
    ArgumentNullException.ThrowIfNull(edits);
    if (_batch is not null) {
      edits(this);
      return;
    }

    var before = this.Capture();
    _batch = description;
    try {
      edits(this);
    } catch {
      this.Restore(before);
      throw;
    } finally {
      _batch = null;
    }

    this.Commit(description, before);
  }

  private string? _batch;

  /// <summary>Reverts the last edit.</summary>
  public void Undo() {
    if (_undo.Count == 0)
      return;

    var step = _undo[^1];
    _undo.RemoveAt(_undo.Count - 1);
    _redo.Add(step);
    this.Restore(step.Before);
    this.Changed?.Invoke(this, EventArgs.Empty);
  }

  /// <summary>Repeats the last undone edit.</summary>
  public void Redo() {
    if (_redo.Count == 0)
      return;

    var step = _redo[^1];
    _redo.RemoveAt(_redo.Count - 1);
    _undo.Add(step);
    this.Restore(step.After);
    this.Changed?.Invoke(this, EventArgs.Empty);
  }

  private ResxDocument DocumentOrThrow(string? culture)
    => this.Document(culture) ?? throw new KeyNotFoundException($"'{culture}' is not a culture of {this.Set.BaseName}.");

  private void Edit(string description, Action edit) {
    if (_batch is not null) {
      edit();
      return;
    }

    var before = this.Capture();
    try {
      edit();
    } catch {
      this.Restore(before);
      throw;
    }

    this.Commit(description, before);
  }

  private void Commit(string description, Snapshot before) {
    var after = this.Capture();
    if (Equal(before, after))
      return;

    _undo.Add(new(description, before, after));
    _redo.Clear();
    this.Changed?.Invoke(this, EventArgs.Empty);
  }

  private Snapshot Capture()
    => new(_neutral.ToBytes(), _cultures.ToDictionary(c => c.Key, c => c.Value.ToBytes(), StringComparer.OrdinalIgnoreCase), [.. _removed]);

  private void Restore(Snapshot snapshot) {
    _neutral = ResxDocument.Parse(snapshot.Neutral);
    _cultures.Clear();
    foreach (var (culture, bytes) in snapshot.Cultures)
      _cultures[culture] = ResxDocument.Parse(bytes);

    _removed.Clear();
    _removed.UnionWith(snapshot.Removed);
  }

  private static bool Equal(Snapshot a, Snapshot b)
    => a.Neutral.AsSpan().SequenceEqual(b.Neutral)
       && a.Cultures.Count == b.Cultures.Count
       && a.Cultures.All(c => b.Cultures.TryGetValue(c.Key, out var other) && c.Value.AsSpan().SequenceEqual(other))
       && a.Removed.Order().SequenceEqual(b.Removed.Order());

  #endregion

  /// <summary>
  /// Writes the files that differ from disk: changed files, new culture files that have at least one row,
  /// and the neutral file once it has rows; a removed culture's file is deleted. Undo stays available.
  /// </summary>
  /// <returns>The files written or deleted.</returns>
  public IReadOnlyList<string> Save() {
    List<string> touched = [];
    if (!Same(_neutral, _savedNeutral)) {
      var path = this.Set.PathOf(null);
      var bytes = _neutral.ToBytes();
      File.WriteAllBytes(path, bytes);
      _savedNeutral = bytes;
      touched.Add(path);
    }

    foreach (var (culture, document) in _cultures) {
      var saved = _saved.GetValueOrDefault(culture);
      if (saved is null && document.Entries.Count == 0 && document.Metadata.Count == 0)
        continue;

      var bytes = document.ToBytes();
      if (saved is not null && bytes.AsSpan().SequenceEqual(saved))
        continue;

      var path = this.Set.PathOf(culture);
      File.WriteAllBytes(path, bytes);
      _saved[culture] = bytes;
      touched.Add(path);
    }

    foreach (var culture in _removed) {
      var path = this.Set.PathOf(culture);
      if (File.Exists(path)) {
        File.Delete(path);
        touched.Add(path);
      }

      _saved.Remove(culture);
    }

    _removed.Clear();
    this.Changed?.Invoke(this, EventArgs.Empty);
    return touched;
  }
}
