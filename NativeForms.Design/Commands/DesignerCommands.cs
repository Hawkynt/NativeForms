using System.Drawing;
using System.Text.Json.Nodes;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.ComponentModel;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Design;

/// <summary>Raised after a command ran.</summary>
/// <param name="command">The command.</param>
/// <param name="arguments">Its arguments.</param>
/// <param name="result">What it did.</param>
public sealed class DesignerCommandExecutedEventArgs(DesignerCommand command, JsonObject arguments, DesignerCommandResult result) : EventArgs {
  /// <summary>The command.</summary>
  public DesignerCommand Command { get; } = command;

  /// <summary>Its arguments.</summary>
  public JsonObject Arguments { get; } = arguments;

  /// <summary>What it did.</summary>
  public DesignerCommandResult Result { get; } = result;
}

/// <summary>
/// The command layer: the registry of every designer operation and the one way to run them against a
/// document. Each command is validated against its schema, planned, and then either previewed (the
/// unified diff of every file it would touch, nothing changes) or executed (one
/// <see cref="DesignHistory"/> step). The surface, the property grid, the outline, save, menus and tool
/// servers all go through here, so every change is undoable and previewable whoever made it.
/// </summary>
/// <remarks>
/// The built-in commands (<see cref="BuiltinNames"/>) are registered by the constructor; features add
/// their own with <see cref="Register"/>. A <see cref="DesignSurface"/> owns one over its history
/// (<see cref="DesignSurface.Commands"/>), and <see cref="DesignSession"/> is the windowless host around it.
/// </remarks>
/// <example>
/// <code>
/// var commands = session.Commands;
/// var args = JsonNode.Parse("""{ "component": "button1", "property": "Text", "value": "OK" }""")!.AsObject();
/// Console.WriteLine(commands.Preview("property.set", args).Diff);   // -  this.button1.Text = "Cancel"; / +  ... "OK";
/// commands.Execute("property.set", args);                             // one undo step
/// </code>
/// </example>
public sealed class DesignerCommands {
  private readonly Dictionary<string, DesignerCommand> _commands = new(StringComparer.Ordinal);
  private DesignScene? _scene;
  private string? _sceneText;

  /// <summary>Opens the command layer over a history, with the built-in commands registered.</summary>
  /// <param name="history">The document and its undo stack.</param>
  /// <param name="catalog">The design-time catalog that resolves component types.</param>
  public DesignerCommands(DesignHistory history, DesignerCatalog catalog) {
    ArgumentNullException.ThrowIfNull(history);
    ArgumentNullException.ThrowIfNull(catalog);
    this.History = history;
    this.Catalog = catalog;
    foreach (var command in BuiltinCommands.Create())
      this.Register(command);
  }

  /// <summary>The names of the built-in commands, in registration order.</summary>
  public static IReadOnlyList<string> BuiltinNames { get; } = [.. BuiltinCommands.Create().Select(c => c.Name)];

  /// <summary>The document and its undo stack.</summary>
  public DesignHistory History { get; }

  /// <summary>The design-time catalog.</summary>
  public DesignerCatalog Catalog { get; }

  /// <summary>The selection that commands which create or rename a component update; <see langword="null"/> for none.</summary>
  public DesignSelection? Selection { get; init; }

  /// <summary>
  /// Where the live scene comes from (the surface's); <see langword="null"/> builds one from the current
  /// document when a command needs it, cached until the text changes.
  /// </summary>
  public Func<DesignScene>? SceneSource { get; init; }

  /// <summary>The designer file's name in previews.</summary>
  public string DesignerFileName { get; set; } = "Form.Designer.cs";

  /// <summary>The code-behind's name in previews.</summary>
  public string CodeFileName { get; set; } = "Form.cs";

  /// <summary>
  /// Creates the off-screen bitmap <c>form.render</c> draws on; <see langword="null"/> uses the first
  /// supported registered backend, or the managed <see cref="SoftwareBitmapSurface"/> when there is none
  /// (a headless host).
  /// </summary>
  public Func<int, int, Color, IBitmapSurface>? BitmapFactory { get; set; }

  /// <summary>
  /// The project's <c>.editorconfig</c> settings for the code-behind (<see cref="Design.CodeStyle.ForFile"/>), which
  /// the handler stubs of <c>event.wire</c> and <c>handler.create</c> follow; <see langword="null"/> follows the
  /// file alone.
  /// </summary>
  public CodeStyle? CodeStyle { get; set; }

  /// <summary>
  /// Renames components semantically for <c>component.rename</c> (the <c>(Name)</c> row): Roslyn renames the field
  /// across the project and refuses a name that clashes. <see langword="null"/>, or a field the workspace does not
  /// find, renames syntactically in the two files.
  /// </summary>
  public DesignComponentRenamer? Renamer { get; set; }

  /// <summary>
  /// The breakpoint being designed (<c>breakpoint.activate</c>), or <see langword="null"/> for the base values.
  /// While one is active, <c>property.set</c> and <c>property.reset</c> write and remove its overrides.
  /// </summary>
  public string? ActiveBreakpoint { get; set; }

  /// <summary>Every registered command, in registration order.</summary>
  public IReadOnlyCollection<DesignerCommand> All => _commands.Values;

  /// <summary>Raised after a command was executed, refused or not.</summary>
  public event EventHandler<DesignerCommandExecutedEventArgs>? Executed;

  /// <summary>The live scene of the current document.</summary>
  public DesignScene Scene {
    get {
      if (this.SceneSource is { } source)
        return source();

      if (_scene is null || !ReferenceEquals(_sceneText, this.History.Text)) {
        _scene = DesignScene.Build(this.History.Document, this.Catalog);
        _sceneText = this.History.Text;
      }

      return _scene;
    }
  }

  /// <summary>Adds a command.</summary>
  /// <exception cref="ArgumentException">A command of that name is registered already.</exception>
  public void Register(DesignerCommand command) {
    ArgumentNullException.ThrowIfNull(command);
    if (!_commands.TryAdd(command.Name, command))
      throw new ArgumentException($"A command named '{command.Name}' is registered already.", nameof(command));
  }

  /// <summary>The command of a name, or <see langword="null"/>.</summary>
  public DesignerCommand? Find(string name) {
    ArgumentNullException.ThrowIfNull(name);
    return _commands.GetValueOrDefault(name);
  }

  /// <summary>Every command as a tool listing has it (<see cref="DesignerCommand.Describe"/>).</summary>
  public JsonArray Describe() => [.. _commands.Values.Select(c => (JsonNode)c.Describe())];

  /// <summary>Validates and plans a command, then reports what it would change without changing anything.</summary>
  /// <param name="name">The command's name.</param>
  /// <param name="arguments">Its arguments; <see langword="null"/> for none.</param>
  /// <exception cref="DesignerCommandException">An unknown command, or arguments it cannot run with.</exception>
  public DesignerCommandPreview Preview(string name, JsonObject? arguments = null) {
    var (_, plan, _) = this.Prepare(name, arguments);
    (string Text, string? CodeBehind) after;
    try {
      after = plan.Preview();
    } catch (Exception e) when (e is InvalidOperationException or ArgumentException) {
      return new(name, plan.Description, [], e.Message);
    }

    List<DesignerFileDiff> files = [];
    if (!string.Equals(after.Text, this.History.Text, StringComparison.Ordinal))
      files.Add(TextDiff.Compare(this.DesignerFileName, this.History.Text, after.Text));
    if (!string.Equals(after.CodeBehind, this.History.CodeBehind, StringComparison.Ordinal))
      files.Add(TextDiff.Compare(this.CodeFileName, this.History.CodeBehind, after.CodeBehind));

    return new(name, plan.Description, files, null);
  }

  /// <summary>Validates, plans and executes a command as one undo step.</summary>
  /// <param name="name">The command's name.</param>
  /// <param name="arguments">Its arguments; <see langword="null"/> for none.</param>
  /// <param name="mergeKey">Folds the step into the previous one when that has the same key (a run of nudges).</param>
  /// <returns>What it did; a step the document refused has <see cref="DesignerCommandResult.Error"/> set and changed nothing.</returns>
  /// <exception cref="DesignerCommandException">An unknown command, or arguments it cannot run with; nothing changed.</exception>
  public DesignerCommandResult Execute(string name, JsonObject? arguments = null, string? mergeKey = null) {
    var (command, plan, json) = this.Prepare(name, arguments);
    DesignerCommandResult result;
    try {
      var changed = plan.Execute(mergeKey);
      if (changed)
        plan.AfterExecute?.Invoke();

      result = new(name, changed, plan.ResultFactory?.Invoke() ?? [], null, plan.ValueFactory?.Invoke());
    } catch (Exception e) when (e is InvalidOperationException or ArgumentException) {
      result = new(name, false, [], e.Message, null);
    }

    this.Executed?.Invoke(this, new(command, json, result));
    return result;
  }

  /// <summary>Parses JSON arguments and executes a command (the form a tool server receives).</summary>
  /// <exception cref="DesignerCommandException">The text is not a JSON object, or <see cref="Execute(string, JsonObject?, string?)"/> refuses it.</exception>
  public DesignerCommandResult Execute(string name, string argumentsJson) => this.Execute(name, ParseObject(argumentsJson));

  /// <summary>Parses JSON arguments and previews a command.</summary>
  /// <exception cref="DesignerCommandException">The text is not a JSON object, or <see cref="Preview(string, JsonObject?)"/> refuses it.</exception>
  public DesignerCommandPreview Preview(string name, string argumentsJson) => this.Preview(name, ParseObject(argumentsJson));

  private static JsonObject ParseObject(string json) {
    ArgumentNullException.ThrowIfNull(json);
    try {
      return JsonNode.Parse(json) as JsonObject ?? throw new DesignerCommandException("The arguments must be a JSON object.");
    } catch (System.Text.Json.JsonException e) {
      throw new DesignerCommandException("The arguments are not valid JSON: " + e.Message, null, e);
    }
  }

  private (DesignerCommand Command, DesignerCommandPlan Plan, JsonObject Json) Prepare(string name, JsonObject? arguments) {
    ArgumentNullException.ThrowIfNull(name);
    var command = this.Find(name) ?? throw new DesignerCommandException($"There is no command '{name}'.");
    var json = arguments ?? [];
    var errors = DesignerSchema.Validate(command.Arguments, json);
    if (errors.Count > 0)
      throw new DesignerCommandException(string.Join("; ", errors.Skip(1).Select(e => e.ToString()).Prepend(errors[0].Message)), errors[0].Field.Length > 0 ? errors[0].Field : null) { Errors = errors };

    try {
      return (command, command.Plan(this, new(json)), json);
    } catch (DesignerCommandException) {
      throw;
    } catch (Exception e) when (e is ArgumentException or FormatException or InvalidOperationException or KeyNotFoundException) {
      throw new DesignerCommandException(e.Message, (e as ArgumentException)?.ParamName is { Length: > 0 } param && json.ContainsKey(param) ? param : null, e);
    }
  }

  /// <summary>Creates a bitmap surface as <see cref="BitmapFactory"/> says.</summary>
  internal IBitmapSurface CreateBitmap(int width, int height, Color background) {
    if (this.BitmapFactory is { } factory)
      return factory(width, height, background);

    foreach (var backend in BackendRegistry.Registered)
      if (backend.IsSupported)
        try {
          return backend.CreateBitmapSurface(width, height, background);
        } catch (Exception e) when (e is NotSupportedException or InvalidOperationException or DllNotFoundException or EntryPointNotFoundException) {
          // Not initialized or without bitmap support: fall back to the managed surface.
        }

    return new SoftwareBitmapSurface(width, height, background);
  }
}
