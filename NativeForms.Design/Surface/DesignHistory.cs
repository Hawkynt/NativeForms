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
  private readonly List<Entry> _undo = [];
  private readonly List<Entry> _redo = [];
  private string _text;
  private bool _topSealed;

  /// <summary>Starts a history over a document.</summary>
  /// <param name="document">The document to edit; it must be free of errors.</param>
  /// <param name="isEnumType">How undo and redo re-read the text; see <see cref="DesignDocument.Parse"/>.</param>
  /// <exception cref="ArgumentException">The document has errors, so it cannot be edited.</exception>
  public DesignHistory(DesignDocument document, Func<string, bool>? isEnumType = null) {
    ArgumentNullException.ThrowIfNull(document);
    if (document.HasErrors)
      throw new ArgumentException("A document with errors cannot be edited: " + document.Diagnostics.First(d => d.IsError), nameof(document));

    this.Document = document;
    _isEnumType = isEnumType;
    _text = document.Write();
  }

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

  /// <summary>
  /// Runs a command. A command that leaves the text unchanged records nothing; one that throws leaves the
  /// document as it was before it and rethrows.
  /// </summary>
  /// <param name="description">What the command does, for an undo menu (<c>Move</c>).</param>
  /// <param name="edit">The edit, made through the document's API.</param>
  /// <param name="mergeKey">Folds this command into the previous one when that has the same key.</param>
  /// <returns>Whether the document changed.</returns>
  public bool Execute(string description, Action<DesignDocument> edit, string? mergeKey = null) {
    ArgumentNullException.ThrowIfNull(description);
    ArgumentNullException.ThrowIfNull(edit);
    try {
      edit(this.Document);
    } catch {
      this.Document = this.Read(_text);
      throw;
    }

    var after = this.Document.Write();
    if (after == _text)
      return false;

    if (mergeKey is not null && !_topSealed && _undo.Count > 0 && _undo[^1].MergeKey == mergeKey) {
      var top = _undo[^1];
      if (top.Before == after)
        _undo.RemoveAt(_undo.Count - 1);
      else
        _undo[^1] = top with { After = after };
    } else
      _undo.Add(new(description, _text, after, mergeKey));

    _topSealed = false;
    _redo.Clear();
    _text = after;
    this.Changed?.Invoke(this, EventArgs.Empty);
    return true;
  }

  /// <summary>Stops the next command from merging into the last one, even with the same key.</summary>
  public void EndMerge() => _topSealed = true;

  /// <summary>Reverts the last command.</summary>
  /// <returns>Whether there was one.</returns>
  public bool Undo() => this.Move(_undo, _redo, e => e.Before);

  /// <summary>Repeats the last undone command.</summary>
  /// <returns>Whether there was one.</returns>
  public bool Redo() => this.Move(_redo, _undo, e => e.After);

  private bool Move(List<Entry> from, List<Entry> to, Func<Entry, string> text) {
    if (from.Count == 0)
      return false;

    var entry = from[^1];
    from.RemoveAt(from.Count - 1);
    to.Add(entry);
    _text = text(entry);
    this.Document = this.Read(_text);
    _topSealed = true;
    this.Changed?.Invoke(this, EventArgs.Empty);
    return true;
  }

  private DesignDocument Read(string text) => DesignDocument.Parse(text, _isEnumType);

  private sealed record Entry(string Description, string Before, string After, string? MergeKey);
}
