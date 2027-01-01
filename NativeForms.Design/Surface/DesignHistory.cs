namespace Hawkynt.NativeForms.Design;

/// <summary>
/// Undo and redo for a design document. Every change is a command run against the
/// <see cref="DesignDocument"/>; the history keeps the file text before and after each command, so undo
/// and redo restore the document exactly as it would be written, byte for byte.
/// </summary>
/// <remarks>
/// Undo and redo re-read the stored text, so they replace <see cref="Document"/> with a new instance;
/// listen to <see cref="Changed"/> and read the document from the history each time. A command given a
/// merge key folds into the previous one when that carries the same key and nothing else happened in
/// between, so a run of arrow-key nudges is one undo step.
/// </remarks>
/// <example>
/// <code>
/// var history = new DesignHistory(DesignDocument.Parse(text));
/// history.Execute("Move", d => d.SetProperty("button1", "Location", DesignValue.Point(20, 10)));
/// history.Undo();   // button1 is back where it was
/// </code>
/// </example>
public sealed class DesignHistory {
  private readonly Func<string, bool>? _isEnumType;
  private readonly string _rootType;
  private readonly DesignDocument? _baseDesign;
  private readonly DesignConstants? _constants;
  private readonly List<Entry> _undo = [];
  private readonly List<Entry> _redo = [];
  private string _text;
  private string? _codeBehind;
  private bool _topSealed;

  /// <summary>Starts a history over a document.</summary>
  /// <param name="document">The document to edit; it must be free of errors.</param>
  /// <param name="isEnumType">How undo and redo re-read the text; see <see cref="DesignDocument.Parse"/>.</param>
  /// <param name="codeBehind">The text of the hand-written half (<c>MyForm.cs</c>), or <see langword="null"/> while it does not exist.</param>
  /// <exception cref="ArgumentException">The document has errors, so it cannot be edited.</exception>
  public DesignHistory(DesignDocument document, Func<string, bool>? isEnumType = null, string? codeBehind = null) {
    ArgumentNullException.ThrowIfNull(document);
    if (document.HasErrors)
      throw new ArgumentException("A document with errors cannot be edited: " + document.Diagnostics.First(d => d.IsError), nameof(document));

    this.Document = document;
    _isEnumType = isEnumType;
    _rootType = document.RootType;
    _baseDesign = document.BaseDesign;
    _constants = document.Constants;
    _text = document.Write();
    _codeBehind = codeBehind;
  }

  /// <summary>
  /// The text of the hand-written half of the designed type (<c>MyForm.cs</c>), or <see langword="null"/>
  /// while it does not exist. Handler stubs and renames change it; undo and redo restore it together with
  /// the designer file.
  /// </summary>
  public string? CodeBehind => _codeBehind;

  /// <summary>The current document; undo and redo replace it.</summary>
  public DesignDocument Document { get; private set; }

  /// <summary>The file text of the current document.</summary>
  public string Text => _text;

  /// <summary>Whether there is a command to undo.</summary>
  public bool CanUndo => _undo.Count > 0;

  /// <summary>Whether there is an undone command to redo.</summary>
  public bool CanRedo => _redo.Count > 0;

  /// <summary>The description of the command <see cref="Undo"/> would revert, or <see langword="null"/>.</summary>
  public string? UndoDescription => _undo.Count > 0 ? _undo[^1].Description : null;

  /// <summary>The description of the command <see cref="Redo"/> would repeat, or <see langword="null"/>.</summary>
  public string? RedoDescription => _redo.Count > 0 ? _redo[^1].Description : null;

  /// <summary>Raised after a command, an undo or a redo changed the document.</summary>
  public event EventHandler? Changed;

  internal Action<DesignDocument, string?>? ValidateCultureEdit { get; set; }

  /// <summary>
  /// Runs a command. A command that leaves the text unchanged records nothing; one that throws leaves the
  /// document as it was before it and rethrows.
  /// </summary>
  /// <param name="description">What the command does, for an undo menu (<c>Move</c>).</param>
  /// <param name="edit">The edit, made through the document's API.</param>
  /// <param name="mergeKey">Folds this command into the previous one when that has the same key.</param>
  /// <returns>Whether the document changed.</returns>
  public bool Execute(string description, Action<DesignDocument> edit, string? mergeKey = null) {
    ArgumentNullException.ThrowIfNull(edit);
    return this.Execute(description, (d, code) => {
      edit(d);
      return code;
    }, mergeKey);
  }

  /// <summary>
  /// Runs a command that edits the document and the code-behind together (an event-handler stub and its
  /// wiring); one undo step reverts both.
  /// </summary>
  /// <param name="description">What the command does, for an undo menu.</param>
  /// <param name="edit">Edits the document and returns the new code-behind text, given the current one (<see langword="null"/>: none).</param>
  /// <param name="mergeKey">Folds this command into the previous one when that has the same key.</param>
  /// <returns>Whether anything changed.</returns>
  public bool Execute(string description, Func<DesignDocument, string?, string?> edit, string? mergeKey = null) {
    ArgumentNullException.ThrowIfNull(description);
    ArgumentNullException.ThrowIfNull(edit);
    string? code;
    string after;
    try {
      code = edit(this.Document, _codeBehind);
      after = this.Document.Write();
    } catch {
      this.Document = this.Read(_text);
      throw;
    }

    return this.Commit(description, after, code, mergeKey, null);
  }

  /// <summary>
  /// Replaces both texts at once, for an edit made on the text rather than through the document's API (a
  /// rename across both files). One undo step.
  /// </summary>
  /// <param name="description">What the command does, for an undo menu.</param>
  /// <param name="designerText">The new <c>.Designer.cs</c> text; it must read without errors.</param>
  /// <param name="codeBehind">The new code-behind text, or <see langword="null"/> for none.</param>
  /// <param name="mergeKey">Folds this step into the previous one when that has the same key, as typing in a code view does.</param>
  /// <returns>Whether anything changed.</returns>
  /// <exception cref="ArgumentException">The designer text has errors.</exception>
  public bool Replace(string description, string designerText, string? codeBehind, string? mergeKey = null) {
    return this.ReplaceCore(description, designerText, codeBehind, mergeKey, null);
  }

  // The host can associate a reversible disk change with a step. Refusal leaves both stacks intact.
  internal bool ReplaceFiles(string description, string designerText, string? codeBehind, Func<bool, bool> write)
    => this.ReplaceCore(description, designerText, codeBehind, null, write);

  private bool ReplaceCore(string description, string designerText, string? codeBehind, string? mergeKey, Func<bool, bool>? write) {
    ArgumentNullException.ThrowIfNull(description);
    ArgumentNullException.ThrowIfNull(designerText);
    if (designerText == _text && codeBehind == _codeBehind)
      return false;

    // Only the code-behind changed: the document stays, nothing is parsed again.
    if (designerText == _text)
      return this.Commit(description, designerText, codeBehind, mergeKey, null, write);

    var document = this.Read(designerText);
    if (document.HasErrors)
      throw new ArgumentException("The new text has errors: " + document.Diagnostics.First(d => d.IsError), nameof(designerText));

    return this.Commit(description, designerText, codeBehind, mergeKey, document, write);
  }

  /// <summary>
  /// Moves what is not UI initialization out of the <c>.Designer.cs</c> into the code-behind, as a save does
  /// (<see cref="DesignRelocation"/>). One undo step reverts it in both files; when nothing moves, nothing
  /// is recorded.
  /// </summary>
  /// <param name="description">What the step is called in an undo menu.</param>
  /// <returns>The report of what moved where and what stayed.</returns>
  public DesignRelocationResult Relocate(string description = "Move code to the code-behind") {
    ArgumentNullException.ThrowIfNull(description);
    var result = this.PreviewRelocation();
    if (result.HasMoves) {
      this.EndMerge();
      this.Replace(description, result.DesignerText, result.CodeBehind);
    }

    return result;
  }

  /// <summary>
  /// Runs an edit on a copy of the document and returns both texts as they would be, without changing
  /// the document or recording anything: the dry run behind a command's preview.
  /// </summary>
  /// <param name="edit">The edit, as <see cref="Execute(string, Func{DesignDocument, string?, string?}, string?)"/> takes it.</param>
  /// <returns>The <c>.Designer.cs</c> text and the code-behind text the edit would leave.</returns>
  /// <exception cref="InvalidOperationException">The edit was refused (rethrown from the edit).</exception>
  public (string Text, string? CodeBehind) DryRun(Func<DesignDocument, string?, string?> edit) {
    ArgumentNullException.ThrowIfNull(edit);
    var copy = this.Read(_text);
    var code = edit(copy, _codeBehind);
    return (copy.Write(), code);
  }

  /// <summary>Both texts as <see cref="Undo"/> would leave them, or <see langword="null"/> when there is nothing to undo.</summary>
  public (string Text, string? CodeBehind)? UndoTexts => _undo.Count > 0 ? (_undo[^1].Before, _undo[^1].CodeBefore) : null;

  /// <summary>Both texts as <see cref="Redo"/> would leave them, or <see langword="null"/> when there is nothing to redo.</summary>
  public (string Text, string? CodeBehind)? RedoTexts => _redo.Count > 0 ? (_redo[^1].After, _redo[^1].CodeAfter) : null;

  /// <summary>What <see cref="Relocate"/> would move, without moving it.</summary>
  public DesignRelocationResult PreviewRelocation() => DesignRelocation.Relocate(_text, _codeBehind, _rootType, _isEnumType);

  private bool Commit(string description, string after, string? code, string? mergeKey, DesignDocument? replacement, Func<bool, bool>? write = null) {
    if (after == _text && code == _codeBehind)
      return false;

    if (this.ValidateCultureEdit is { } validate)
      try {
        validate(replacement ?? this.Document, code);
      } catch {
        this.Document = this.Read(_text);
        throw;
      }

    if (write is not null && !write(true))
      return false;

    if (mergeKey is not null && !_topSealed && _undo.Count > 0 && _undo[^1].MergeKey == mergeKey) {
      var top = _undo[^1];
      if (top.Before == after && top.CodeBefore == code)
        _undo.RemoveAt(_undo.Count - 1);
      else
        _undo[^1] = top with { After = after, CodeAfter = code };
    } else
      _undo.Add(new(description, _text, after, _codeBehind, code, mergeKey, write));

    if (replacement is not null)
      this.Document = replacement;

    _topSealed = false;
    _redo.Clear();
    _text = after;
    _codeBehind = code;
    this.Changed?.Invoke(this, EventArgs.Empty);
    return true;
  }

  /// <summary>Stops the next command from merging into the last one, even with the same key.</summary>
  public void EndMerge() => _topSealed = true;

  /// <summary>Reverts the last command.</summary>
  /// <returns>Whether there was one.</returns>
  public bool Undo() => this.Move(_undo, _redo, e => (e.Before, e.CodeBefore));

  /// <summary>Repeats the last undone command.</summary>
  /// <returns>Whether there was one.</returns>
  public bool Redo() => this.Move(_redo, _undo, e => (e.After, e.CodeAfter));

  private bool Move(List<Entry> from, List<Entry> to, Func<Entry, (string Text, string? Code)> texts) {
    if (from.Count == 0)
      return false;

    var entry = from[^1];
    if (entry.Write is not null && !entry.Write(ReferenceEquals(from, _redo)))
      return false;

    from.RemoveAt(from.Count - 1);
    to.Add(entry);
    (_text, _codeBehind) = texts(entry);
    this.Document = this.Read(_text);
    _topSealed = true;
    this.Changed?.Invoke(this, EventArgs.Empty);
    return true;
  }

  /// <summary>Reads the document again from the same text, because a constant it refers to has another value now.</summary>
  internal void ReadAgain() {
    this.Document = this.Read(_text);
    this.Changed?.Invoke(this, EventArgs.Empty);
  }

  private DesignDocument Read(string text) => DesignDocument.Parse(text, _isEnumType, _rootType, _baseDesign, _constants);

  private sealed record Entry(string Description, string Before, string After, string? CodeBefore, string? CodeAfter, string? MergeKey, Func<bool, bool>? Write);
}
