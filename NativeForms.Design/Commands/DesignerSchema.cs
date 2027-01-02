using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Hawkynt.NativeForms.Design;

/// <summary>A property of an object schema built with <see cref="DesignerSchema.Object"/>.</summary>
/// <param name="Name">The property name.</param>
/// <param name="Schema">The schema of its value.</param>
/// <param name="IsRequired">Whether the object must have it.</param>
public sealed record DesignerSchemaProperty(string Name, JsonObject Schema, bool IsRequired);

/// <summary>A value that does not match its schema.</summary>
/// <param name="Field">Where: the argument's path (<c>component</c>, <c>moves[1].x</c>); empty for the whole value.</param>
/// <param name="Message">What is wrong.</param>
public sealed record DesignerSchemaError(string Field, string Message) {
  /// <inheritdoc/>
  public override string ToString() => this.Field.Length > 0 ? $"{this.Field}: {this.Message}" : this.Message;
}

/// <summary>
/// Hand-written JSON schemas for command arguments and results, and the validator that checks a value
/// against one. The schemas are plain JSON Schema (draft 2020-12) objects, so a tool host can hand them
/// to a client as they are; the validator covers the subset the builders write.
/// </summary>
/// <remarks>
/// Supported keywords: <c>type</c> (one or a list of <c>object</c>, <c>array</c>, <c>string</c>,
/// <c>integer</c>, <c>number</c>, <c>boolean</c>, <c>null</c>), <c>properties</c>, <c>required</c>,
/// <c>additionalProperties: false</c>, <c>items</c>, <c>minItems</c>, <c>enum</c> (strings),
/// <c>minLength</c>, <c>minimum</c> and <c>maximum</c>. No reflection is involved; the schema is data.
/// </remarks>
/// <example>
/// <code>
/// var schema = DesignerSchema.Object("Sets a property.",
///   DesignerSchema.Required("component", DesignerSchema.String("The component.")),
///   DesignerSchema.Optional("value", DesignerSchema.Scalar("The value as typed.")));
/// var errors = DesignerSchema.Validate(schema, JsonNode.Parse("""{ "value": 1 }"""));
/// // errors[0]: component: is required
/// </code>
/// </example>
public static class DesignerSchema {
  /// <summary>An object with the given properties and no others.</summary>
  public static JsonObject Object(string description, params DesignerSchemaProperty[] properties) {
    ArgumentNullException.ThrowIfNull(description);
    ArgumentNullException.ThrowIfNull(properties);
    var props = new JsonObject();
    var required = new JsonArray();
    foreach (var p in properties) {
      props[p.Name] = p.Schema.DeepClone();
      if (p.IsRequired)
        required.Add(p.Name);
    }

    var schema = new JsonObject {
      ["type"] = "object",
      ["description"] = description,
      ["properties"] = props,
      ["additionalProperties"] = false,
    };
    if (required.Count > 0)
      schema["required"] = required;

    return schema;
  }

  /// <summary>A property the object must have.</summary>
  public static DesignerSchemaProperty Required(string name, JsonObject schema) => new(name, schema, true);

  /// <summary>A property the object may have.</summary>
  public static DesignerSchemaProperty Optional(string name, JsonObject schema) => new(name, schema, false);

  /// <summary>A string, optionally one of a fixed set.</summary>
  public static JsonObject String(string description, params string[] choices) {
    var schema = new JsonObject { ["type"] = "string", ["description"] = description };
    if (choices.Length > 0)
      schema["enum"] = new JsonArray([.. choices.Select(c => (JsonNode)JsonValue.Create(c))]);

    return schema;
  }

  /// <summary>A whole number, optionally bounded.</summary>
  public static JsonObject Integer(string description, int? minimum = null, int? maximum = null) {
    var schema = new JsonObject { ["type"] = "integer", ["description"] = description };
    if (minimum is { } min)
      schema["minimum"] = min;
    if (maximum is { } max)
      schema["maximum"] = max;

    return schema;
  }

  /// <summary>A number, optionally bounded.</summary>
  public static JsonObject Number(string description, double? minimum = null, double? maximum = null) {
    var schema = new JsonObject { ["type"] = "number", ["description"] = description };
    if (minimum is { } min)
      schema["minimum"] = min;
    if (maximum is { } max)
      schema["maximum"] = max;

    return schema;
  }

  /// <summary>A boolean.</summary>
  public static JsonObject Boolean(string description) => new() { ["type"] = "boolean", ["description"] = description };

  /// <summary>A string, number or boolean: a property value as it is typed into the grid.</summary>
  public static JsonObject Scalar(string description) => new() {
    ["type"] = new JsonArray("string", "number", "boolean"),
    ["description"] = description,
  };

  /// <summary>An array of items of one schema.</summary>
  public static JsonObject Array(string description, JsonObject items, int minItems = 0) {
    var schema = new JsonObject { ["type"] = "array", ["description"] = description, ["items"] = items.DeepClone() };
    if (minItems > 0)
      schema["minItems"] = minItems;

    return schema;
  }

  /// <summary>Checks a value against a schema.</summary>
  /// <param name="schema">The schema.</param>
  /// <param name="value">The value; <see langword="null"/> is JSON <c>null</c>.</param>
  /// <returns>Every mismatch, in document order; empty when the value is valid.</returns>
  public static IReadOnlyList<DesignerSchemaError> Validate(JsonObject schema, JsonNode? value) {
    ArgumentNullException.ThrowIfNull(schema);
    List<DesignerSchemaError> errors = [];
    Check(schema, value, "", errors);
    return errors;
  }

  private static void Check(JsonObject schema, JsonNode? value, string path, List<DesignerSchemaError> errors) {
    if (schema["type"] is { } type && !Matches(type, value)) {
      errors.Add(new(path, $"must be {Describe(type)}, not {KindOf(value)}"));
      return;
    }

    switch (value) {
      case JsonObject obj:
        CheckObject(schema, obj, path, errors);
        break;
      case JsonArray array:
        if (schema["minItems"] is { } minItems && array.Count < (int)Num(minItems))
          errors.Add(new(path, $"needs at least {(int)Num(minItems)} item{((int)Num(minItems) == 1 ? "" : "s")}"));
        if (schema["items"] is JsonObject items)
          for (var i = 0; i < array.Count; ++i)
            Check(items, array[i], $"{path}[{i.ToString(CultureInfo.InvariantCulture)}]", errors);
        break;
      case JsonValue scalar when scalar.GetValueKind() == JsonValueKind.String:
        var text = scalar.GetValue<string>();
        if (schema["enum"] is JsonArray choices && !choices.Any(c => c?.GetValue<string>() == text))
          errors.Add(new(path, $"must be one of {string.Join(", ", choices.Select(c => c?.GetValue<string>()))}"));
        if (schema["minLength"] is { } minLength && text.Length < (int)Num(minLength))
          errors.Add(new(path, "must not be empty"));
        break;
      case JsonValue scalar when scalar.GetValueKind() == JsonValueKind.Number:
        var number = Num(scalar);
        if (schema["minimum"] is { } min && number < Num(min))
          errors.Add(new(path, $"must be at least {Num(min).ToString(CultureInfo.InvariantCulture)}"));
        if (schema["maximum"] is { } max && number > Num(max))
          errors.Add(new(path, $"must be at most {Num(max).ToString(CultureInfo.InvariantCulture)}"));
        break;
    }
  }

  private static void CheckObject(JsonObject schema, JsonObject obj, string path, List<DesignerSchemaError> errors) {
    var properties = schema["properties"] as JsonObject;
    if (schema["required"] is JsonArray required)
      foreach (var name in required.Select(r => r!.GetValue<string>()))
        if (!obj.ContainsKey(name))
          errors.Add(new(Join(path, name), "is required"));

    foreach (var (name, child) in obj) {
      if (properties?[name] is JsonObject childSchema)
        Check(childSchema, child, Join(path, name), errors);
      else if (schema["additionalProperties"] is JsonValue additional && additional.GetValueKind() == JsonValueKind.False)
        errors.Add(new(Join(path, name), "is not an argument of this command"));
    }
  }

  /// <summary>A JSON number as a double, whatever CLR type the node was created from.</summary>
  internal static double Num(JsonNode node) => double.Parse(node.ToJsonString(), NumberStyles.Float, CultureInfo.InvariantCulture);

  private static string Join(string path, string name) => path.Length == 0 ? name : path + "." + name;

  private static bool Matches(JsonNode type, JsonNode? value)
    => type is JsonArray types ? types.Any(t => MatchesOne(t!.GetValue<string>(), value)) : MatchesOne(type.GetValue<string>(), value);

  private static bool MatchesOne(string type, JsonNode? value) => type switch {
    "object" => value is JsonObject,
    "array" => value is JsonArray,
    "string" => value is JsonValue v && v.GetValueKind() == JsonValueKind.String,
    "number" => value is JsonValue v && v.GetValueKind() == JsonValueKind.Number,
    "integer" => value is JsonValue v && v.GetValueKind() == JsonValueKind.Number && Num(v) is var d && d == Math.Floor(d) && !double.IsInfinity(d),
    "boolean" => value is JsonValue v && v.GetValueKind() is JsonValueKind.True or JsonValueKind.False,
    "null" => value is null,
    _ => true,
  };

  private static string Describe(JsonNode type)
    => type is JsonArray types ? string.Join(" or ", types.Select(t => Article(t!.GetValue<string>()))) : Article(type.GetValue<string>());

  private static string Article(string type) => type switch {
    "object" or "array" or "integer" => "an " + type,
    "null" => "null",
    _ => "a " + type,
  };

  private static string KindOf(JsonNode? value) => value switch {
    null => "null",
    JsonObject => "an object",
    JsonArray => "an array",
    JsonValue v => v.GetValueKind() switch {
      JsonValueKind.String => "a string",
      JsonValueKind.Number => "a number",
      JsonValueKind.True or JsonValueKind.False => "a boolean",
      _ => "null",
    },
    _ => "unknown",
  };
}
