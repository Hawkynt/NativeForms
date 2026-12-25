using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Hawkynt.NativeForms.Design;

/// <summary>What became of one item of a WinForms project in the migration.</summary>
public enum MigrationOutcome {
  /// <summary>Carried over as it was.</summary>
  Mapped,

  /// <summary>Carried over with a change (a renamed member, a converted value, a dropped setting); the detail says what.</summary>
  Adjusted,

  /// <summary>Replaced by a fallback (a placeholder panel, code kept under <c>#if WINFORMS_ORIGINAL</c>); the detail says which.</summary>
  Fallback,

  /// <summary>Not carried over in a way that keeps its behaviour; the detail says why and what to do.</summary>
  NeedsAttention,
}

/// <summary>One entry of a <see cref="MigrationReport"/>.</summary>
/// <param name="File">The file the item is in, as the migration saw it (relative to the project, or a full path).</param>
/// <param name="Line">The 1-based line in that file; 0 when the item is the file itself.</param>
/// <param name="Item">What it is (<c>chart1 (Chart)</c>, <c>button1.FlatStyle</c>).</param>
/// <param name="Outcome">What became of it.</param>
/// <param name="Detail">What was done, or why it needs attention.</param>
public sealed record MigrationItem(string File, int Line, string Item, MigrationOutcome Outcome, string Detail) {
  /// <summary>The original code, when the item was moved or replaced.</summary>
  public string? Original { get; init; }

  /// <summary>Where the item went (<c>MainForm.cs:42</c>), when it moved.</summary>
  public string? MovedTo { get; init; }

  /// <summary>
  /// Where the item is after a conversion to C# (<c>MainForm.cs:42</c>), for an item of a file in another language that the
  /// import replaced (a <c>.vb</c> file, #620).
  /// </summary>
  public string? ConvertedTo { get; init; }

  /// <summary>Where the item was before a conversion to C# (<c>MainForm.vb:12</c>), for an item of a converted file.</summary>
  public string? ConvertedFrom { get; init; }

  /// <summary>The detail with where the item moved or was converted to or from.</summary>
  public string FullDetail => this.Detail + (this.MovedTo is null ? "" : $" Moved to {this.MovedTo}.")
    + (this.ConvertedTo is null ? "" : $" Converted to {this.ConvertedTo}.") + (this.ConvertedFrom is null ? "" : $" Converted from {this.ConvertedFrom}.");
}

/// <summary>
/// The migration report (#236): every file and item of a WinForms migration with what became of it, so
/// nothing is dropped silently. It lists what changed behaviour, not only what failed. It is written as
/// Markdown for people and as JSON (<see cref="JsonSchema"/>) for tools and the designer's report grid.
/// </summary>
public sealed class MigrationReport {
  /// <summary>The version of the JSON layout; <see cref="JsonSchema"/> describes it.</summary>
  public const int FormatVersion = 1;

  private readonly List<MigrationItem> _items = [];

  /// <summary>The entries, in the order they were added.</summary>
  public IReadOnlyList<MigrationItem> Items => _items;

  /// <summary>Adds an entry.</summary>
  public void Add(MigrationItem item) {
    ArgumentNullException.ThrowIfNull(item);
    _items.Add(item);
  }

  /// <summary>Replaces each entry from the <paramref name="first"/> on with what <paramref name="change"/> makes of it.</summary>
  internal void Revise(int first, Func<MigrationItem, MigrationItem> change) {
    for (var i = Math.Max(0, first); i < _items.Count; ++i)
      _items[i] = change(_items[i]);
  }

  /// <summary>Takes back entries about code that ended up kept under <c>#if WINFORMS_ORIGINAL</c> after all.</summary>
  internal void Remove(IEnumerable<MigrationItem> items) {
    foreach (var item in items)
      _items.Remove(item);
  }

  /// <summary>How many entries have an outcome.</summary>
  public int Count(MigrationOutcome outcome) => _items.Count(i => i.Outcome == outcome);

  /// <summary>The report as Markdown: a summary, then a table per file, the entries needing attention first.</summary>
  public string ToMarkdown() {
    var sb = new StringBuilder();
    sb.Append("# Migration report\n\n");
    sb.Append(CultureInfo.InvariantCulture, $"{this.Count(MigrationOutcome.Mapped)} mapped, {this.Count(MigrationOutcome.Adjusted)} adjusted, ")
      .Append(CultureInfo.InvariantCulture, $"{this.Count(MigrationOutcome.Fallback)} fallbacks, {this.Count(MigrationOutcome.NeedsAttention)} need attention.\n");
    foreach (var file in _items.GroupBy(i => i.File, StringComparer.Ordinal)) {
      sb.Append("\n## ").Append(Cell(file.Key)).Append("\n\n");
      sb.Append("| Line | Item | Outcome | Detail |\n|---:|---|---|---|\n");
      foreach (var item in file.OrderByDescending(i => i.Outcome).ThenBy(i => i.Line)) {
        sb.Append(CultureInfo.InvariantCulture, $"| {item.Line} | {Cell(item.Item)} | {Label(item.Outcome)} | {Cell(item.FullDetail)} |\n");
      }
    }

    return sb.ToString();

    static string Cell(string text) => text.Replace("\\", "\\\\").Replace("|", "\\|").Replace("\r", "").Replace("\n", " ");
  }

  /// <summary>The words an outcome is shown with.</summary>
  public static string Label(MigrationOutcome outcome) => outcome switch {
    MigrationOutcome.Mapped => "mapped",
    MigrationOutcome.Adjusted => "adjusted",
    MigrationOutcome.Fallback => "fallback",
    _ => "needs attention",
  };

  /// <summary>The report as JSON, in the layout <see cref="JsonSchema"/> describes.</summary>
  public string ToJson() {
    using var stream = new MemoryStream();
    using (var writer = new Utf8JsonWriter(stream, new() { Indented = true })) {
      writer.WriteStartObject();
      writer.WriteNumber("version", FormatVersion);
      writer.WriteStartObject("summary");
      foreach (var outcome in Enum.GetValues<MigrationOutcome>())
        writer.WriteNumber(JsonName(outcome), this.Count(outcome));
      writer.WriteEndObject();
      writer.WriteStartArray("items");
      foreach (var item in _items) {
        writer.WriteStartObject();
        writer.WriteString("file", item.File);
        writer.WriteNumber("line", item.Line);
        writer.WriteString("item", item.Item);
        writer.WriteString("outcome", JsonName(item.Outcome));
        writer.WriteString("detail", item.Detail);
        if (item.Original is not null)
          writer.WriteString("original", item.Original);
        if (item.MovedTo is not null)
          writer.WriteString("movedTo", item.MovedTo);
        if (item.ConvertedTo is not null)
          writer.WriteString("convertedTo", item.ConvertedTo);
        if (item.ConvertedFrom is not null)
          writer.WriteString("convertedFrom", item.ConvertedFrom);
        writer.WriteEndObject();
      }

      writer.WriteEndArray();
      writer.WriteEndObject();
    }

    return Encoding.UTF8.GetString(stream.ToArray());
  }

  /// <summary>Reads a report written by <see cref="ToJson"/>.</summary>
  /// <exception cref="FormatException">The text is not a migration report.</exception>
  public static MigrationReport FromJson(string json) {
    ArgumentNullException.ThrowIfNull(json);
    try {
      using var document = JsonDocument.Parse(json);
      var root = document.RootElement;
      if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("version", out var version) || version.GetInt32() != FormatVersion
          || !root.TryGetProperty("items", out var items) || items.ValueKind != JsonValueKind.Array)
        throw new FormatException("This is not a migration report of version " + FormatVersion + ".");

      var report = new MigrationReport();
      foreach (var item in items.EnumerateArray())
        report.Add(new(
          item.GetProperty("file").GetString() ?? "",
          item.GetProperty("line").GetInt32(),
          item.GetProperty("item").GetString() ?? "",
          ParseOutcome(item.GetProperty("outcome").GetString()),
          item.GetProperty("detail").GetString() ?? "") {
          Original = item.TryGetProperty("original", out var original) ? original.GetString() : null,
          MovedTo = item.TryGetProperty("movedTo", out var moved) ? moved.GetString() : null,
          ConvertedTo = item.TryGetProperty("convertedTo", out var to) ? to.GetString() : null,
          ConvertedFrom = item.TryGetProperty("convertedFrom", out var from) ? from.GetString() : null,
        });

      return report;
    } catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException) {
      throw new FormatException("This is not a migration report: " + e.Message, e);
    }
  }

  /// <summary>The name of an outcome in the JSON (<c>needsAttention</c>).</summary>
  public static string JsonName(MigrationOutcome outcome) => outcome switch {
    MigrationOutcome.Mapped => "mapped",
    MigrationOutcome.Adjusted => "adjusted",
    MigrationOutcome.Fallback => "fallback",
    _ => "needsAttention",
  };

  private static MigrationOutcome ParseOutcome(string? name) => name switch {
    "mapped" => MigrationOutcome.Mapped,
    "adjusted" => MigrationOutcome.Adjusted,
    "fallback" => MigrationOutcome.Fallback,
    "needsAttention" => MigrationOutcome.NeedsAttention,
    _ => throw new FormatException($"'{name}' is not an outcome."),
  };

  /// <summary>The JSON Schema (draft 2020-12) of <see cref="ToJson"/>.</summary>
  public const string JsonSchema = """
    {
      "$schema": "https://json-schema.org/draft/2020-12/schema",
      "title": "NativeForms WinForms migration report",
      "type": "object",
      "required": ["version", "summary", "items"],
      "additionalProperties": false,
      "properties": {
        "version": { "type": "integer", "const": 1 },
        "summary": {
          "type": "object",
          "required": ["mapped", "adjusted", "fallback", "needsAttention"],
          "additionalProperties": false,
          "properties": {
            "mapped": { "type": "integer", "minimum": 0 },
            "adjusted": { "type": "integer", "minimum": 0 },
            "fallback": { "type": "integer", "minimum": 0 },
            "needsAttention": { "type": "integer", "minimum": 0 }
          }
        },
        "items": {
          "type": "array",
          "items": {
            "type": "object",
            "required": ["file", "line", "item", "outcome", "detail"],
            "additionalProperties": false,
            "properties": {
              "file": { "type": "string" },
              "line": { "type": "integer", "minimum": 0 },
              "item": { "type": "string" },
              "outcome": { "type": "string", "enum": ["mapped", "adjusted", "fallback", "needsAttention"] },
              "detail": { "type": "string" },
              "original": { "type": "string" },
              "movedTo": { "type": "string" },
              "convertedTo": { "type": "string" },
              "convertedFrom": { "type": "string" }
            }
          }
        }
      }
    }
    """;
}
