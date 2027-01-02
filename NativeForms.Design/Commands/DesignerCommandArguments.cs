using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// A command's arguments after they passed its schema, with typed getters that name the field in every
/// error (<c>moves[1].component</c>), so a planner never reports a bare "invalid argument".
/// </summary>
public sealed class DesignerCommandArguments {
  private readonly JsonObject _json;
  private readonly string _path;

  /// <summary>Wraps an arguments object.</summary>
  /// <param name="json">The arguments.</param>
  /// <param name="path">Where the object sits in the whole arguments (<c>moves[1]</c>); empty at the top.</param>
  public DesignerCommandArguments(JsonObject json, string path = "") {
    ArgumentNullException.ThrowIfNull(json);
    ArgumentNullException.ThrowIfNull(path);
    _json = json;
    _path = path;
  }

  /// <summary>The arguments as JSON.</summary>
  public JsonObject Json => _json;

  /// <summary>Whether the argument is present (and not JSON <c>null</c>).</summary>
  public bool Has(string name) => _json[name] is not null;

  /// <summary>The path of an argument, for error messages.</summary>
  public string FieldOf(string name) => _path.Length == 0 ? name : _path + "." + name;

  /// <summary>A required string.</summary>
  public string String(string name) => this.OptionalString(name) ?? throw this.Error(name, "is required");

  /// <summary>An optional string, or <see langword="null"/>.</summary>
  public string? OptionalString(string name) => _json[name] is JsonValue v && v.GetValueKind() == JsonValueKind.String ? v.GetValue<string>() : null;

  /// <summary>A required whole number.</summary>
  public int Int(string name) => this.OptionalInt(name) ?? throw this.Error(name, "is required");

  /// <summary>An optional whole number, or <see langword="null"/>.</summary>
  public int? OptionalInt(string name) => _json[name] is JsonValue v && v.GetValueKind() == JsonValueKind.Number ? checked((int)DesignerSchema.Num(v)) : null;

  /// <summary>An optional number, or <see langword="null"/>.</summary>
  public double? OptionalNumber(string name) => _json[name] is JsonValue v && v.GetValueKind() == JsonValueKind.Number ? DesignerSchema.Num(v) : null;

  /// <summary>A scalar (string, number, boolean) as invariant text, as it would be typed into a grid; <see langword="null"/> when absent.</summary>
  public string? Text(string name) => _json[name] is JsonValue v
    ? v.GetValueKind() switch {
      JsonValueKind.String => v.GetValue<string>(),
      JsonValueKind.True => "True",
      JsonValueKind.False => "False",
      JsonValueKind.Number => DesignerSchema.Num(v).ToString(CultureInfo.InvariantCulture),
      _ => null,
    }
    : null;

  /// <summary>A list of strings; empty when absent.</summary>
  public IReadOnlyList<string> Strings(string name)
    => _json[name] is JsonArray array ? [.. array.Select(n => n!.GetValue<string>())] : [];

  /// <summary>A list of objects, each wrapped with its own path; empty when absent.</summary>
  public IReadOnlyList<DesignerCommandArguments> Objects(string name) {
    if (_json[name] is not JsonArray array)
      return [];

    List<DesignerCommandArguments> result = [];
    for (var i = 0; i < array.Count; ++i)
      result.Add(new((JsonObject)array[i]!, $"{this.FieldOf(name)}[{i.ToString(CultureInfo.InvariantCulture)}]"));

    return result;
  }

  /// <summary>An error naming an argument.</summary>
  public DesignerCommandException Error(string name, string message, Exception? inner = null) => new(message, this.FieldOf(name), inner);
}
