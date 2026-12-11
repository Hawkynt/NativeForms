using System.Text.Json.Nodes;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// One designer operation as data: a dotted name (<c>property.set</c>), a JSON schema for its arguments,
/// a JSON schema for its result, and the planner that turns valid arguments into a
/// <see cref="DesignerCommandPlan"/>. Commands are stateless; <see cref="DesignerCommands"/> runs them
/// against a document, so the ribbon, menus, keyboard, the surface, a tool server and automation all
/// drive the same code path.
/// </summary>
/// <example>
/// <code>
/// var bold = new DesignerCommand("font.bold", "Bold", "Makes the selection's font bold.",
///   DesignerSchema.Object("No arguments."), DesignerSchema.Object("Nothing."),
///   (context, args) => DesignerCommandPlan.Edit(context.History, "Bold", (d, code) => { ... return code; }));
/// commands.Register(bold);
/// </code>
/// </example>
public sealed class DesignerCommand {
  private readonly Func<DesignerCommands, DesignerCommandArguments, DesignerCommandPlan> _plan;

  /// <summary>Defines a command.</summary>
  /// <param name="name">The dotted name, unique in a registry (<c>component.add</c>).</param>
  /// <param name="title">A short title for menus and tooltips (<c>Add component</c>).</param>
  /// <param name="description">What it does, for help and tool listings.</param>
  /// <param name="arguments">The JSON schema of its arguments: an object schema (<see cref="DesignerSchema.Object"/>).</param>
  /// <param name="result">The JSON schema of its result object.</param>
  /// <param name="plan">
  /// Turns arguments that passed the schema into a plan. It throws <see cref="DesignerCommandException"/>
  /// (or an <see cref="ArgumentException"/>, <see cref="FormatException"/> or
  /// <see cref="InvalidOperationException"/>, which the registry wraps) for arguments the schema cannot
  /// rule out, such as an unknown component, and changes nothing itself.
  /// </param>
  public DesignerCommand(string name, string title, string description, JsonObject arguments, JsonObject result, Func<DesignerCommands, DesignerCommandArguments, DesignerCommandPlan> plan) {
    ArgumentException.ThrowIfNullOrEmpty(name);
    ArgumentNullException.ThrowIfNull(title);
    ArgumentNullException.ThrowIfNull(description);
    ArgumentNullException.ThrowIfNull(arguments);
    ArgumentNullException.ThrowIfNull(result);
    ArgumentNullException.ThrowIfNull(plan);
    this.Name = name;
    this.Title = title;
    this.Description = description;
    this.Arguments = arguments;
    this.Result = result;
    _plan = plan;
  }

  /// <summary>The dotted name.</summary>
  public string Name { get; }

  /// <summary>The short title.</summary>
  public string Title { get; }

  /// <summary>What it does.</summary>
  public string Description { get; }

  /// <summary>The JSON schema of the arguments.</summary>
  public JsonObject Arguments { get; }

  /// <summary>The JSON schema of the result.</summary>
  public JsonObject Result { get; }

  internal DesignerCommandPlan Plan(DesignerCommands context, DesignerCommandArguments arguments) => _plan(context, arguments);

  /// <summary>The command as a tool listing has it: <c>name</c>, <c>title</c>, <c>description</c>, <c>arguments</c> and <c>result</c> schemas.</summary>
  public JsonObject Describe() => new() {
    ["name"] = this.Name,
    ["title"] = this.Title,
    ["description"] = this.Description,
    ["arguments"] = this.Arguments.DeepClone(),
    ["result"] = this.Result.DeepClone(),
  };

  /// <inheritdoc/>
  public override string ToString() => this.Name;
}

/// <summary>
/// What a command will do once its arguments are known: how to preview it (the texts both files would
/// have) and how to execute it (one <see cref="DesignHistory"/> step, or nothing for a query), plus its
/// result. Built by a command's planner through the factories below.
/// </summary>
public sealed class DesignerCommandPlan {
  private readonly Func<(string Text, string? CodeBehind)> _preview;
  private readonly Func<string?, bool> _execute;

  private DesignerCommandPlan(string description, Func<(string, string?)> preview, Func<string?, bool> execute) {
    this.Description = description;
    _preview = preview;
    _execute = execute;
  }

  /// <summary>The undo-menu description of the step (<c>Set Text</c>).</summary>
  public string Description { get; }

  internal Func<JsonObject>? ResultFactory { get; private set; }

  internal Func<object?>? ValueFactory { get; private set; }

  internal Action? AfterExecute { get; private set; }

  /// <summary>An edit through the document's API that may also change the code-behind; previewed on a copy (<see cref="DesignHistory.DryRun"/>).</summary>
  /// <param name="history">The history the edit runs on.</param>
  /// <param name="description">The undo-menu description.</param>
  /// <param name="edit">Edits the document and returns the new code-behind text, given the current one.</param>
  public static DesignerCommandPlan Edit(DesignHistory history, string description, Func<DesignDocument, string?, string?> edit) {
    ArgumentNullException.ThrowIfNull(history);
    ArgumentNullException.ThrowIfNull(description);
    ArgumentNullException.ThrowIfNull(edit);
    return new(description, () => history.DryRun(edit), mergeKey => history.Execute(description, edit, mergeKey));
  }

  /// <summary>An edit through the document's API only.</summary>
  public static DesignerCommandPlan Edit(DesignHistory history, string description, Action<DesignDocument> edit) {
    ArgumentNullException.ThrowIfNull(edit);
    return Edit(history, description, (d, code) => {
      edit(d);
      return code;
    });
  }

  /// <summary>An edit made on the texts (a rename across both files): both new texts, given at once.</summary>
  public static DesignerCommandPlan Replace(DesignHistory history, string description, string designerText, string? codeBehind) {
    ArgumentNullException.ThrowIfNull(history);
    ArgumentNullException.ThrowIfNull(description);
    ArgumentNullException.ThrowIfNull(designerText);
    return new(description, () => (designerText, codeBehind), _ => history.Replace(description, designerText, codeBehind));
  }

  /// <summary>A command that reads and changes nothing in the files (a render, a query); its work happens in <paramref name="run"/>.</summary>
  public static DesignerCommandPlan Query(DesignHistory history, string description, Action run) {
    ArgumentNullException.ThrowIfNull(history);
    ArgumentNullException.ThrowIfNull(run);
    return new(description, () => (history.Text, history.CodeBehind), _ => {
      run();
      return false;
    });
  }

  /// <summary>Any other step: the texts it would leave, and how to take it (returning whether anything changed).</summary>
  public static DesignerCommandPlan Custom(string description, Func<(string Text, string? CodeBehind)> preview, Func<string?, bool> execute) {
    ArgumentNullException.ThrowIfNull(description);
    ArgumentNullException.ThrowIfNull(preview);
    ArgumentNullException.ThrowIfNull(execute);
    return new(description, preview, execute);
  }

  /// <summary>Sets the result object, computed after the step ran.</summary>
  public DesignerCommandPlan Returning(Func<JsonObject> result, Func<object?>? value = null) {
    this.ResultFactory = result;
    this.ValueFactory = value;
    return this;
  }

  /// <summary>Sets what happens after the step changed the document (selecting a new component).</summary>
  public DesignerCommandPlan Then(Action after) {
    this.AfterExecute = after;
    return this;
  }

  internal (string Text, string? CodeBehind) Preview() => _preview();

  internal bool Execute(string? mergeKey) => _execute(mergeKey);
}

/// <summary>The outcome of <see cref="DesignerCommands.Execute(string, JsonObject?, string?)"/>.</summary>
/// <param name="Command">The command's name.</param>
/// <param name="Changed">Whether the document changed (one undo step was recorded or merged).</param>
/// <param name="Result">The result object, shaped as the command's result schema says.</param>
/// <param name="Error">Why the step was refused (a property written by code the designer cannot model), or <see langword="null"/>.</param>
/// <param name="Value">The result as a .NET object for in-process callers (the PNG bytes of <c>form.render</c>), or <see langword="null"/>.</param>
public sealed record DesignerCommandResult(string Command, bool Changed, JsonObject Result, string? Error, object? Value) {
  /// <summary>Whether the step ran (changed something, or was a query) rather than being refused.</summary>
  public bool Succeeded => this.Error is null;
}

/// <summary>The outcome of <see cref="DesignerCommands.Preview(string, JsonObject?)"/>: what would change, file by file.</summary>
/// <param name="Command">The command's name.</param>
/// <param name="Description">The undo-menu description the step would get.</param>
/// <param name="Files">The files that would change, each with its diff; empty when nothing would.</param>
/// <param name="Error">Why the step would be refused, or <see langword="null"/>.</param>
public sealed record DesignerCommandPreview(string Command, string Description, IReadOnlyList<DesignerFileDiff> Files, string? Error) {
  /// <summary>Whether executing would change any file.</summary>
  public bool HasChanges => this.Files.Count > 0;

  /// <summary>The diffs of every file, one after another.</summary>
  public string Diff => string.Concat(this.Files.Select(f => f.Diff));

  /// <summary>The preview as JSON: <c>command</c>, <c>description</c>, <c>files</c> (<c>file</c>, <c>diff</c>) and <c>error</c>.</summary>
  public JsonObject ToJson() {
    var files = new JsonArray();
    foreach (var f in this.Files)
      files.Add(new JsonObject { ["file"] = f.File, ["diff"] = f.Diff, ["removed"] = f.RemovedLines, ["added"] = f.AddedLines });

    var json = new JsonObject { ["command"] = this.Command, ["description"] = this.Description, ["files"] = files };
    if (this.Error is not null)
      json["error"] = this.Error;

    return json;
  }
}

/// <summary>
/// Arguments a command cannot run with: they do not match its schema, name something that does not exist,
/// or hold a value of the wrong form. Nothing changed. <see cref="Field"/> names the argument
/// (<c>moves[1].x</c>); the original exception, if any, is the inner one.
/// </summary>
public sealed class DesignerCommandException : ArgumentException {
  /// <summary>Creates the exception.</summary>
  /// <param name="message">What is wrong.</param>
  /// <param name="field">The argument's path, or <see langword="null"/> when no single one is to blame.</param>
  /// <param name="innerException">The exception the planner threw, or <see langword="null"/>.</param>
  public DesignerCommandException(string message, string? field = null, Exception? innerException = null)
    : base(field is null ? message : $"{field}: {message}", innerException) {
    this.Field = field;
    this.Reason = message;
  }

  /// <summary>The argument's path, or <see langword="null"/>.</summary>
  public string? Field { get; }

  /// <summary>What is wrong, without the field (<see cref="Exception.Message"/> starts with the field).</summary>
  public string Reason { get; }

  /// <summary>Every schema mismatch when the arguments failed validation; empty otherwise.</summary>
  public IReadOnlyList<DesignerSchemaError> Errors { get; init; } = [];
}
