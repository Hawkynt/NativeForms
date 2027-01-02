using System.Collections;
using System.Globalization;

namespace Hawkynt.NativeForms;

/// <summary>One entry of a <see cref="RecentItems"/> list: a path, whether it is pinned, and when it was
/// last used.</summary>
public sealed partial class RecentItem {
  internal RecentItem(string path, bool pinned, DateTime lastUsed) {
    this.Path = path;
    this.Pinned = pinned;
    this.LastUsed = lastUsed;
  }

  /// <summary>The full path (or any other key) of the item.</summary>
  public string Path { get; }

  /// <summary>Whether the item is pinned: pinned items sort above the others and are never trimmed.</summary>
  public bool Pinned { get; internal set; }

  /// <summary>When the item was last used, in UTC.</summary>
  public DateTime LastUsed { get; internal set; }

  /// <summary>The caption to show: the file name of <see cref="Path"/>, or the path itself when it has none.</summary>
  public string DisplayName {
    get {
      var name = System.IO.Path.GetFileName(this.Path);
      return name.Length == 0 ? this.Path : name;
    }
  }

  /// <inheritdoc/>
  public override string ToString() => this.Path;
}

/// <summary>
/// The "recent files" list of an application menu or backstage: pinned items first, then the rest by
/// most recent use, trimmed to <see cref="MaxCount"/> unpinned entries. It is plain data — any
/// application can persist it with <see cref="Save"/> and <see cref="Load"/> (one line per item, no
/// reflection), and an <see cref="ApplicationMenu"/> or a <see cref="Backstage"/> page shows it.
/// </summary>
/// <remarks>Paths compare ordinally ignoring case, the way file systems on Windows and macOS do.</remarks>
public sealed partial class RecentItems : IReadOnlyList<RecentItem> {
  private readonly List<RecentItem> _items = [];

  /// <summary>How many unpinned items are kept; older ones fall off the end. Defaults to 20.</summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
  public int MaxCount {
    get => field;
    set {
      ArgumentOutOfRangeException.ThrowIfNegative(value);
      field = value;
      if (this.Trim())
        this.OnChanged();
    }
  } = 20;

  /// <summary>Raised after any change to the list or to an item's pin or time.</summary>
  public event EventHandler? Changed;

  /// <inheritdoc/>
  public int Count => _items.Count;

  /// <inheritdoc/>
  public RecentItem this[int index] => _items[index];

  /// <summary>
  /// Records a use of <paramref name="path"/>: adds it, or moves an existing entry up with the new time.
  /// The pin of an existing entry is kept.
  /// </summary>
  /// <param name="path">The path that was used.</param>
  /// <param name="when">The time of use; defaults to now.</param>
  /// <returns>The entry.</returns>
  /// <exception cref="ArgumentException"><paramref name="path"/> is null or empty.</exception>
  public RecentItem Add(string path, DateTime? when = null) {
    ArgumentException.ThrowIfNullOrEmpty(path);
    var time = (when ?? DateTime.UtcNow).ToUniversalTime();
    var item = this.Find(path);
    if (item is null) {
      item = new RecentItem(path, false, time);
      _items.Add(item);
    } else
      item.LastUsed = time;

    this.Sort();
    this.Trim();
    this.OnChanged();
    return item;
  }

  /// <summary>Pins or unpins the entry for <paramref name="path"/>.</summary>
  /// <returns>Whether an entry was found.</returns>
  public bool SetPinned(string path, bool pinned) {
    if (this.Find(path) is not { } item)
      return false;

    if (item.Pinned == pinned)
      return true;

    item.Pinned = pinned;
    this.Sort();
    this.Trim();
    this.OnChanged();
    return true;
  }

  /// <summary>Removes the entry for <paramref name="path"/>, pinned or not.</summary>
  /// <returns>Whether an entry was removed.</returns>
  public bool Remove(string path) {
    if (this.Find(path) is not { } item)
      return false;

    _items.Remove(item);
    this.OnChanged();
    return true;
  }

  /// <summary>Removes every entry.</summary>
  public void Clear() {
    if (_items.Count == 0)
      return;

    _items.Clear();
    this.OnChanged();
  }

  /// <summary>The entry for <paramref name="path"/>, or <see langword="null"/>.</summary>
  public RecentItem? Find(string path) {
    for (var i = 0; i < _items.Count; ++i)
      if (string.Equals(_items[i].Path, path, StringComparison.OrdinalIgnoreCase))
        return _items[i];

    return null;
  }

  /// <summary>
  /// Writes the list, one item per line: <c>pinned</c> (0 or 1), the UTC time in round-trip format,
  /// and the path, separated by tabs.
  /// </summary>
  public void Save(TextWriter writer) {
    ArgumentNullException.ThrowIfNull(writer);
    for (var i = 0; i < _items.Count; ++i) {
      var item = _items[i];
      writer.Write(item.Pinned ? '1' : '0');
      writer.Write('\t');
      writer.Write(item.LastUsed.ToString("O", CultureInfo.InvariantCulture));
      writer.Write('\t');
      writer.WriteLine(item.Path);
    }
  }

  /// <summary>
  /// Replaces the list with what <see cref="Save"/> wrote. Lines that do not parse are skipped, so a
  /// damaged file costs the damaged entries only.
  /// </summary>
  public void Load(TextReader reader) {
    ArgumentNullException.ThrowIfNull(reader);
    _items.Clear();
    while (reader.ReadLine() is { } line) {
      var first = line.IndexOf('\t');
      var second = first < 0 ? -1 : line.IndexOf('\t', first + 1);
      if (second < 0 || second == line.Length - 1)
        continue;

      var flag = line.AsSpan(0, first);
      if (flag is not ("0" or "1"))
        continue;

      if (!DateTime.TryParse(line.AsSpan(first + 1, second - first - 1), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var time))
        continue;

      var path = line[(second + 1)..];
      if (this.Find(path) is not null)
        continue;

      _items.Add(new RecentItem(path, flag[0] == '1', time.ToUniversalTime()));
    }

    this.Sort();
    this.Trim();
    this.OnChanged();
  }

  /// <inheritdoc/>
  public IEnumerator<RecentItem> GetEnumerator() => _items.GetEnumerator();

  IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();

  private void Sort() => _items.Sort(static (a, b) => a.Pinned != b.Pinned ? (a.Pinned ? -1 : 1) : b.LastUsed.CompareTo(a.LastUsed));

  /// <summary>Drops the oldest unpinned entries beyond <see cref="MaxCount"/>; reports whether any went.</summary>
  private bool Trim() {
    var unpinned = 0;
    var removed = false;
    for (var i = 0; i < _items.Count; ++i) {
      if (_items[i].Pinned || ++unpinned <= this.MaxCount)
        continue;

      _items.RemoveAt(i--);
      removed = true;
    }

    return removed;
  }

  private void OnChanged() => this.Changed?.Invoke(this, EventArgs.Empty);
}
