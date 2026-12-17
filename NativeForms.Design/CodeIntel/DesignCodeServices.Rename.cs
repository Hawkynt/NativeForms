using Hawkynt.NativeForms.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.FindSymbols;
using Microsoft.CodeAnalysis.Text;

namespace Hawkynt.NativeForms.Design;

// Inline rename: F2 or Ctrl+R, R on a symbol starts a linked edit over its occurrences in this file. While typing,
// names that would clash there are outlined red; Enter with a clash puts the old name back, else Roslyn's Renamer
// computes the change across the project: this file's extra edits are applied, the others reach the host
// through Renamed.
public sealed partial class DesignCodeServices {
  private RenameSession? _rename;
  private bool _renameChord;
  private bool _swallowR;

  // The designer commits the complete project change to its shared history, including this editor.
  private bool _hostedRename;

  internal static DesignCodeServices ForRename(CodeTextBox editor, DesignWorkspace workspace, string path) {
    var services = new DesignCodeServices(editor, workspace, path, CSharpColorScheme.For(editor.BackColor)) { _hostedRename = true };
    editor.LinkedEditChanged += services.OnRenameChanged;
    editor.LinkedEditCommitted += services.OnRenameCommitted;
    return services;
  }

  /// <summary>What a rename started from the editor also changes.</summary>
  public DesignRenameOptions RenameOptions { get; set; } = new();

  /// <summary>
  /// Raised after a committed inline rename was computed: its <see cref="DesignRenameResult.Files"/> hold every file
  /// it changes, this one included (already applied to the editor), its <see cref="DesignRenameResult.FileRenames"/>
  /// the files to offer renaming for a type. A refused rename (<see cref="DesignRenameResult.Succeeded"/> false) has
  /// been reverted in the editor.
  /// </summary>
  public event EventHandler<DesignRenameResult>? Renamed;

  /// <summary>The rename session started by <see cref="StartRenameAsync"/>: the text and symbol it began with.</summary>
  private sealed record RenameSession(TextSnapshot Snapshot, Document Document, SemanticModel Model, ISymbol Symbol, IReadOnlyList<LinkedRange> Ranges);

  private void AttachRename() {
    this.Editor.KeyDown += this.OnRenameKeyDown;
    this.Editor.KeyPress += this.OnRenameKeyPress;
    this.Editor.LinkedEditChanged += this.OnRenameChanged;
    this.Editor.LinkedEditCommitted += this.OnRenameCommitted;
  }

  private void DetachRename() {
    this.Editor.KeyDown -= this.OnRenameKeyDown;
    this.Editor.KeyPress -= this.OnRenameKeyPress;
    this.Editor.LinkedEditChanged -= this.OnRenameChanged;
    this.Editor.LinkedEditCommitted -= this.OnRenameCommitted;
    _rename = null;
  }

  private void OnRenameKeyDown(object? sender, KeyEventArgs e) {
    if (e.KeyCode is Keys.None or Keys.ControlKey or Keys.ShiftKey or Keys.Menu)
      return; // the modifier of the chord's second key

    var chord = _renameChord;
    _renameChord = false;
    _swallowR = false;
    var controlR = e.KeyCode == Keys.R && e.Control && !e.Alt && !e.Shift;
    if (e.KeyCode == Keys.F2 && !e.Control && !e.Alt && !e.Shift || chord && controlR) {
      e.Handled = true;
      _swallowR = controlR;
      _ = this.StartRenameAsync();
    } else if (controlR) {
      _renameChord = true;
      _swallowR = true;
      e.Handled = true;
    }
  }

  // GTK also types the character of a Ctrl chord; the editor drops it only for chords it handled itself.
  private void OnRenameKeyPress(object? sender, KeyPressEventArgs e) {
    if (_swallowR && (char.ToUpperInvariant(e.KeyChar) == 'R' || char.IsControl(e.KeyChar)))
      e.Handled = true;

    _swallowR = false;
  }

  /// <summary>
  /// Starts an inline rename of the symbol at the caret: its occurrences in this file are edited together.
  /// </summary>
  /// <returns>Whether a rename started; <see langword="false"/> where there is no symbol declared in source, or the text changed meanwhile.</returns>
  public async Task<bool> StartRenameAsync(CancellationToken cancellationToken = default) {
    var snapshot = this.Editor.CurrentSnapshot;
    var caret = this.Editor.SelectionStart;
    var session = await Task.Run(() => this.RenameSessionAsync(snapshot, caret, cancellationToken), cancellationToken);
    if (_disposed || session is null || this.Editor.CurrentSnapshot.Version != snapshot.Version)
      return false;

    var primary = 0;
    for (var i = 0; i < session.Ranges.Count; ++i)
      if (session.Ranges[i].Offset <= caret && caret <= session.Ranges[i].Offset + session.Ranges[i].Length)
        primary = i;

    _rename = session;
    this.Editor.BeginLinkedEdit(session.Ranges, primary);
    return true;
  }

  /// <summary>The symbol at the caret and its occurrences in this file, or <see langword="null"/>.</summary>
  private async Task<RenameSession?> RenameSessionAsync(TextSnapshot snapshot, int caret, CancellationToken cancellationToken) {
    if (this.DocumentAt(snapshot) is not { } document
        || await DesignRename.SymbolAtAsync(document, caret, cancellationToken) is not { } symbol
        || await document.GetSemanticModelAsync(cancellationToken) is not { } model
        || await document.GetSyntaxTreeAsync(cancellationToken) is not { } tree)
      return null;

    List<TextSpan> spans = [.. symbol.Locations.Where(l => l.SourceTree == tree).Select(l => l.SourceSpan)];
    if (symbol is INamedTypeSymbol type)
      spans.AddRange(type.Constructors.Concat(type.StaticConstructors).SelectMany(c => c.Locations).Where(l => l.SourceTree == tree).Select(l => l.SourceSpan));

    foreach (var reference in await SymbolFinder.FindReferencesAsync(symbol, document.Project.Solution, cancellationToken))
      foreach (var location in reference.Locations)
        if (location.Document.Id == document.Id && !location.IsImplicit)
          spans.Add(location.Location.SourceSpan);

    // Only the spellings of the name itself (an alias or `this` is no occurrence to edit).
    var text = snapshot.GetText();
    var ranges = spans.Distinct()
      .Where(s => s.End <= text.Length && text.AsSpan(s.Start, s.Length).SequenceEqual(symbol.Name))
      .OrderBy(s => s.Start)
      .Select(s => new LinkedRange(s.Start, s.Length))
      .ToList();
    return ranges.Count == 0 ? null : new RenameSession(snapshot, document, model, symbol, ranges);
  }

  /// <summary>Marks the occurrences where the typed name would mean another symbol, all of them for a name that is no identifier.</summary>
  private void OnRenameChanged(object? sender, LinkedEditChangedEventArgs e) {
    if (e.Ranges.Count != _rename?.Ranges.Count)
      return;

    foreach (var i in this.ConflictingRanges(e.Text))
      e.MarkInvalid(i);
  }

  /// <summary>The indices of the running rename's occurrences where a name would clash.</summary>
  internal IReadOnlyList<int> ConflictingRanges(string name) {
    if (_rename is not { } session || name == session.Symbol.Name)
      return [];

    return [.. Enumerable.Range(0, session.Ranges.Count).Where(i => Clashes(session, session.Ranges[i].Offset, name))];
  }

  /// <summary>The running rename's occurrences, at the offsets of the text it began with.</summary>
  internal IReadOnlyList<LinkedRange>? RenameRanges => _rename?.Ranges;

  /// <summary>Whether the name, at an occurrence's position, already means another symbol or is no identifier.</summary>
  internal static bool Clashes(SemanticModel model, ISymbol symbol, int position, string name) {
    if (DesignRename.Invalid(name) is not null)
      return true;

    var bare = name.TrimStart('@');
    var visible = model.LookupSymbols(position, name: bare);
    if (visible.Any(s => !SymbolEqualityComparer.Default.Equals(s.OriginalDefinition, symbol.OriginalDefinition) && !IsOverloadOf(s, symbol)))
      return true;

    // A member: another member of that name in the type or its bases.
    for (var type = symbol.ContainingType; type is not null && symbol is not ILocalSymbol and not IParameterSymbol; type = type.BaseType)
      if (type.GetMembers(bare).Any(m => !SymbolEqualityComparer.Default.Equals(m, symbol) && !IsOverloadOf(m, symbol)))
        return true;

    return false;
  }

  private static bool Clashes(RenameSession session, int position, string name) => Clashes(session.Model, session.Symbol, position, name);

  private static bool IsOverloadOf(ISymbol other, ISymbol symbol) => other is IMethodSymbol && symbol is IMethodSymbol && other.Name == symbol.Name;

  private void OnRenameCommitted(object? sender, LinkedEditCommittedEventArgs e) => this.CommitRename(new(e.OriginalText, e.Text, e.Ranges, e.HasConflicts));

  /// <summary>A committed linked edit: the old and new name, the occurrences at their offsets now, whether any clashed.</summary>
  internal sealed record RenameCommit(string OriginalText, string Text, IReadOnlyList<LinkedRange> Ranges, bool HasConflicts);

  /// <summary>Ends the running rename: refused (reverted) with a clash, else computed by Roslyn in the background.</summary>
  internal void CommitRename(RenameCommit e) {
    if (Interlocked.Exchange(ref _rename, null) is not { } session || e.Text == e.OriginalText)
      return;

    if (e.HasConflicts) {
      if (!_hostedRename)
        this.Revert(e);
      this.Renamed?.Invoke(this, new(e.OriginalText, e.Text, new Dictionary<string, string>(), [$"'{e.Text}' clashes with another symbol here."], []));
      return;
    }

    this.PendingRename = this.FinishRenameAsync(session, e);
  }

  /// <summary>Puts the old name back into every occurrence, as one undo step.</summary>
  private void Revert(RenameCommit e) => this.Editor.ApplyEdits([.. e.Ranges.Select(r => new TextEdit(r.Offset, r.Length, e.OriginalText))]);

  private async Task FinishRenameAsync(RenameSession session, RenameCommit e) {
    var committed = this.Editor.CurrentSnapshot;
    DesignRenameResult result;
    try {
      result = await Task.Run(() => DesignRename.RenameAsync(session.Document.Project.Solution, session.Symbol, e.Text, this.RenameOptions, CancellationToken.None));
    } catch (Exception error) when (_hostedRename && error is not OutOfMemoryException) {
      result = new(e.OriginalText, e.Text, new Dictionary<string, string>(), [error.Message], []);
    }

    if (_disposed)
      return;
    if (_hostedRename) {
      if (this.Editor.CurrentSnapshot.Version != committed.Version)
        result = new(e.OriginalText, e.Text, new Dictionary<string, string>(), ["The editor changed during the rename."], []);
      this.Renamed?.Invoke(this, result);
      return;
    }
    if (this.Editor.CurrentSnapshot.Version != committed.Version) {
      this.Renamed?.Invoke(this, result);
      return;
    }

    if (!result.Succeeded) {
      this.Revert(e);
      this.Renamed?.Invoke(this, result);
      return;
    }

    if (result.NewSolution?.GetDocument(session.Document.Id) is { } renamed && result.Files.ContainsKey(this.FilePath)) {
      var edits = await RemainingEditsAsync(committed.GetText(), renamed);
      if (edits.Count > 0)
        this.Editor.ApplyEdits(edits);
    }

    this.Renamed?.Invoke(this, result);
  }

  /// <summary>The last rename's background work, for tests to wait on.</summary>
  internal Task PendingRename { get; private set; } = Task.CompletedTask;

  /// <summary>
  /// What Roslyn changed in this file besides the occurrences the linked edit already renamed (comments, strings,
  /// qualifications): the stretch between the first and the last difference from the editor's text, or nothing.
  /// </summary>
  internal static async Task<IReadOnlyList<TextEdit>> RemainingEditsAsync(string current, Document renamed) {
    var target = (await renamed.GetTextAsync()).ToString().ReplaceLineEndings("\n");
    var prefix = 0;
    var limit = Math.Min(current.Length, target.Length);
    while (prefix < limit && current[prefix] == target[prefix])
      ++prefix;

    if (prefix == current.Length && prefix == target.Length)
      return [];

    var suffix = 0;
    while (suffix < limit - prefix && current[^(suffix + 1)] == target[^(suffix + 1)])
      ++suffix;

    return [new TextEdit(prefix, current.Length - prefix - suffix, target[prefix..^suffix])];
  }
}
