using System.Collections.Immutable;
using Hawkynt.NativeForms.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Completion;
using Microsoft.CodeAnalysis.Tags;
using Microsoft.CodeAnalysis.Text;
using RoslynCompletionTriggerKind = Microsoft.CodeAnalysis.Completion.CompletionTriggerKind;

namespace Hawkynt.NativeForms.Design;

public sealed partial class DesignCodeServices {
  /// <summary>The characters that ask Roslyn for a list: member access, a space (after <c>new</c>, <c>override</c>), directives, attributes, generics and XML docs.</summary>
  internal const string CompletionTriggers = ". #<[:";

  private const int MaxItems = 200;

  // The list of the word being typed: asked once when the word starts (or on Ctrl+Space and trigger
  // characters), then only refiltered as the word grows.
  private CompletionCache? _completion;

  // The Roslyn item behind each shown one, for committing it outside the editor (tests, commands).
  private readonly System.Runtime.CompilerServices.ConditionalWeakTable<CodeCompletionItem, RoslynItem> _roslynItems = [];

  private sealed record RoslynItem(CompletionCache Cache, CompletionItem Item);

  private sealed record CompletionCache(Document Document, CompletionList List) {
    // Signature and documentation per item, asked once per list however often it is refiltered.
    public Dictionary<CompletionItem, Task<CompletionDescription?>> Descriptions { get; } = [];
  }

  private void AttachCompletion() {
    this.Editor.CompletionTriggerCharacters = CompletionTriggers + " ";
    this.Editor.CompletionSource = (request, token) =>
      new(Task.Run(() => this.CompleteAsync(request.Snapshot, request.CaretOffset, request.WordStart, request.TriggerKind, request.TriggerCharacter, token), token));
  }

  private void DetachCompletion() {
    this.Editor.CompletionSource = null;
    this.Editor.CompletionTriggerCharacters = "";
  }

  /// <summary>
  /// The completion list at the caret: Roslyn's items for the word being typed (members after <c>.</c>, types,
  /// keywords, <c>override</c> and <c>partial</c> members, types of namespaces not imported yet), filtered by the
  /// typed prefix and the best eight shown with their signature and documentation.
  /// </summary>
  internal async Task<CompletionResult> CompleteAsync(TextSnapshot snapshot, int caret, int wordStart, NativeForms.CompletionTriggerKind kind, char trigger, CancellationToken cancellationToken) {
    if (this.DocumentAt(snapshot) is not { } document || CompletionService.GetService(document) is not { } service)
      return CompletionResult.Empty;

    var text = await document.GetTextAsync(cancellationToken).ConfigureAwait(false);
    caret = Math.Clamp(caret, 0, text.Length);
    var cache = _completion;
    var refilter = kind == NativeForms.CompletionTriggerKind.Typing && cache is not null && cache.List.Span.Start == wordStart && wordStart < caret;
    if (!refilter) {
      // A word being typed is asked about as its first letter would have been (typing fast, the request for
      // that letter may have been superseded); a trigger character as itself.
      var roslynTrigger = kind switch {
        NativeForms.CompletionTriggerKind.Invoked => CompletionTrigger.Invoke,
        NativeForms.CompletionTriggerKind.Typing when wordStart < caret => CompletionTrigger.CreateInsertionTrigger(text[wordStart]),
        _ => CompletionTrigger.CreateInsertionTrigger(trigger),
      };
      var at = kind == NativeForms.CompletionTriggerKind.Typing && wordStart < caret ? wordStart + 1 : caret;
      if (kind != NativeForms.CompletionTriggerKind.Invoked && !service.ShouldTriggerCompletion(text, at, roslynTrigger)) {
        _completion = null;
        return CompletionResult.Empty;
      }

      var list = await service.GetCompletionsAsync(document, caret, kind == NativeForms.CompletionTriggerKind.Typing ? CompletionTrigger.Invoke : roslynTrigger,
        cancellationToken: cancellationToken).ConfigureAwait(false);
      _completion = cache = new CompletionCache(document, list);
    }

    var span = cache!.List.Span;
    var filter = span.Start <= caret ? text.ToString(TextSpan.FromBounds(span.Start, caret)) : "";
    var best = filter.Length == 0 ? [] : service.FilterItems(document, [.. cache.List.ItemsList], filter);
    var matches = CompletionMatcher.Rank(cache.List.ItemsList, filter, best, MaxItems);
    var soft = cache.List.SuggestionModeItem is not null;
    var commitDefaults = service.GetRules().DefaultCommitCharacters;

    var items = new CodeCompletionItem?[matches.Count];
    var descriptions = new Task<CompletionDescription?>[matches.Count];
    lock (cache.Descriptions)
      for (var i = 0; i < matches.Count; ++i) {
        var item = matches[i].Item;
        if (!cache.Descriptions.TryGetValue(item, out var description) || description.IsCanceled || description.IsFaulted)
          cache.Descriptions[item] = description = service.GetDescriptionAsync(cache.Document, item, CancellationToken.None);
        descriptions[i] = description;
      }

    for (var i = 0; i < matches.Count; ++i) {
      var (item, strong) = matches[i];
      var description = await descriptions[i].WaitAsync(cancellationToken).ConfigureAwait(false);
      var (signature, documentation) = SplitDescription(description);
      var shown = new CodeCompletionItem(item.DisplayTextPrefix + item.DisplayText + item.DisplayTextSuffix, KindOf(item.Tags)) {
        Detail = string.IsNullOrEmpty(item.InlineDescription) ? signature : $"{signature}  ({item.InlineDescription})",
        Documentation = documentation,
        InsertText = item.DisplayText,
        CommitCharacters = soft || !strong ? null : CommitCharacters(commitDefaults, item.Rules),
        GetChange = (request, token) =>
          new(Task.Run(() => this.ChangeAsync(cache, item, request.Snapshot, request.CaretOffset, request.CommitCharacter, token), token)),
      };
      _roslynItems.AddOrUpdate(shown, new RoslynItem(cache, item));
      items[i] = shown;
    }

    return new CompletionResult(items);
  }

  /// <summary>
  /// What accepting an item changes: Roslyn's change for it (which may add a <c>using</c> or expand a signature),
  /// computed on the text the list was made for and carried over the letters typed since, which its main edit
  /// replaces. <see langword="null"/> (insert the plain name) when the text changed elsewhere meanwhile.
  /// </summary>
  private async Task<CodeCompletionChange?> ChangeAsync(CompletionCache cache, CompletionItem item, TextSnapshot snapshot, int caretOffset, char commitCharacter, CancellationToken cancellationToken) {
    if (CompletionService.GetService(cache.Document) is not { } service)
      return null;

    var listed = await cache.Document.GetTextAsync(cancellationToken).ConfigureAwait(false);
    var now = snapshot.GetText();
    var end = cache.List.Span.End;
    var typed = caretOffset - end;
    if (typed < 0 || now.Length != listed.Length + typed || end > listed.Length || caretOffset > now.Length
        || !string.Equals(listed.ToString(new TextSpan(0, end)), now[..end], StringComparison.Ordinal)
        || !string.Equals(listed.ToString(TextSpan.FromBounds(end, listed.Length)), now[caretOffset..], StringComparison.Ordinal))
      return null;

    char? commit = commitCharacter == '\0' ? null : commitCharacter;
    var change = await service.GetChangeAsync(cache.Document, item, commit, cancellationToken).ConfigureAwait(false);

    // The edit at the end of the list's span also replaces what was typed after it; later ones shift by it.
    // The editor keeps \n line breaks: \r\n in the new text becomes \n, and the caret moves back by one per \r before it.
    List<TextEdit> edits = [];
    foreach (var textChange in change.TextChanges) {
      var start = textChange.Span.Start;
      var length = textChange.Span.Length;
      if (textChange.Span.Start <= end && textChange.Span.End >= end)
        length += typed;
      else if (start > end)
        start += typed;

      edits.Add(new TextEdit(start, length, (textChange.NewText ?? "").Replace("\r\n", "\n")));
    }

    int? caret = null;
    if (change.NewPosition is { } position) {
      var after = listed.WithChanges(change.TextChanges).ToString();
      var removed = 0;
      for (var i = 0; i + 1 < after.Length && i < position; ++i)
        if (after[i] == '\r' && after[i + 1] == '\n')
          ++removed;

      caret = position - removed;
    }

    return new CodeCompletionChange(edits, caret, change.IncludesCommitCharacter);
  }

  /// <summary>What accepting a shown item changes at a snapshot and caret, as the editor's commit asks it.</summary>
  internal Task<CodeCompletionChange?> CommitAsync(CodeCompletionItem shown, TextSnapshot snapshot, int caretOffset, char commitCharacter = '\0', CancellationToken cancellationToken = default) =>
    _roslynItems.TryGetValue(shown, out var source)
      ? this.ChangeAsync(source.Cache, source.Item, snapshot, caretOffset, commitCharacter, cancellationToken)
      : Task.FromResult<CodeCompletionChange?>(null);

  // Roslyn's description: the signature on the first line, the documentation after it.
  private static (string? Signature, string? Documentation) SplitDescription(CompletionDescription? description) {
    var text = description?.Text.Replace("\r\n", "\n").Trim();
    if (string.IsNullOrEmpty(text))
      return (null, null);

    var newline = text.IndexOf('\n');
    return newline < 0 ? (text, null) : (text[..newline].Trim(), text[(newline + 1)..].Trim() is { Length: > 0 } rest ? rest : null);
  }

  private static string CommitCharacters(ImmutableArray<char> defaults, CompletionItemRules rules) {
    var characters = new HashSet<char>(defaults);
    foreach (var rule in rules.CommitCharacterRules)
      switch (rule.Kind) {
        case CharacterSetModificationKind.Add:
          characters.UnionWith(rule.Characters);
          break;
        case CharacterSetModificationKind.Remove:
          characters.ExceptWith(rule.Characters);
          break;
        case CharacterSetModificationKind.Replace:
          characters = [.. rule.Characters];
          break;
      }

    // A space commits only by choice in this editor: Tab and Enter accept, a space types a space.
    characters.Remove(' ');
    return string.Concat(characters.Order());
  }

  /// <summary>The editor's glyph for Roslyn's item tags.</summary>
  internal static CodeCompletionKind KindOf(ImmutableArray<string> tags) {
    foreach (var tag in tags)
      switch (tag) {
        case WellKnownTags.Class:
          return CodeCompletionKind.Class;
        case WellKnownTags.Structure:
          return CodeCompletionKind.Struct;
        case WellKnownTags.Interface:
          return CodeCompletionKind.Interface;
        case WellKnownTags.Enum:
          return CodeCompletionKind.Enum;
        case WellKnownTags.EnumMember:
          return CodeCompletionKind.EnumMember;
        case WellKnownTags.Delegate:
          return CodeCompletionKind.Class;
        case WellKnownTags.Method:
          return CodeCompletionKind.Method;
        case WellKnownTags.ExtensionMethod:
          return CodeCompletionKind.Function;
        case WellKnownTags.Property:
          return CodeCompletionKind.Property;
        case WellKnownTags.Event:
          return CodeCompletionKind.Event;
        case WellKnownTags.Field:
          return CodeCompletionKind.Field;
        case WellKnownTags.Constant:
          return CodeCompletionKind.Constant;
        case WellKnownTags.Local or WellKnownTags.Parameter or WellKnownTags.RangeVariable:
          return CodeCompletionKind.Variable;
        case WellKnownTags.Namespace:
          return CodeCompletionKind.Namespace;
        case WellKnownTags.Keyword:
          return CodeCompletionKind.Keyword;
        case WellKnownTags.Snippet:
          return CodeCompletionKind.Snippet;
      }

    return CodeCompletionKind.Text;
  }
}

/// <summary>
/// Ranks completion items against the typed prefix: an exact name, then a prefix (case first), then camel-case
/// humps (<c>AL</c> → <c>AppendLine</c>, <c>sb</c> → <c>StringBuilder</c>), then a substring; Roslyn's own best match
/// leads its group, and an empty prefix lists by Roslyn's priority and sort text.
/// </summary>
internal static class CompletionMatcher {
  /// <summary>The best items, each with whether it matched strongly (by prefix or humps) enough to commit on a character.</summary>
  public static List<(CompletionItem Item, bool Strong)> Rank(IReadOnlyList<CompletionItem> items, string filter, ImmutableArray<CompletionItem> best, int count) {
    List<(CompletionItem Item, int Score)> scored = [];
    foreach (var item in items)
      if (Score(item.FilterText, filter) is { } score)
        scored.Add((item, score));

    var preferred = new HashSet<CompletionItem>(best);
    scored.Sort((a, b) => {
      var byScore = a.Score.CompareTo(b.Score);
      if (byScore != 0)
        return byScore;

      var byBest = preferred.Contains(b.Item).CompareTo(preferred.Contains(a.Item));
      if (byBest != 0)
        return byBest;

      var byPriority = b.Item.Rules.MatchPriority.CompareTo(a.Item.Rules.MatchPriority);
      return byPriority != 0 ? byPriority : string.Compare(a.Item.SortText, b.Item.SortText, StringComparison.OrdinalIgnoreCase);
    });

    List<(CompletionItem, bool)> result = [];
    foreach (var (item, score) in scored) {
      if (result.Count == count)
        break;

      result.Add((item, filter.Length > 0 && score <= HumpsScore));
    }

    return result;
  }

  private const int HumpsScore = 4;

  /// <summary>Lower is better; <see langword="null"/> is no match.</summary>
  internal static int? Score(string candidate, string filter) {
    if (filter.Length == 0)
      return 0;
    if (candidate == filter)
      return 0;
    if (candidate.Equals(filter, StringComparison.OrdinalIgnoreCase))
      return 1;
    if (candidate.StartsWith(filter, StringComparison.Ordinal))
      return 2;
    if (candidate.StartsWith(filter, StringComparison.OrdinalIgnoreCase))
      return 3;
    if (MatchesHumps(candidate, filter))
      return HumpsScore;
    if (candidate.Contains(filter, StringComparison.OrdinalIgnoreCase))
      return 5;

    return null;
  }

  // Each filter character starts a hump of the candidate in order (an upper-case letter, or a letter after '_'),
  // or continues the current one: "AL" and "ApLi" match "AppendLine", "sb" matches "StringBuilder".
  private static bool MatchesHumps(string candidate, string filter) {
    var c = 0;
    var f = 0;
    if (char.ToUpperInvariant(candidate[0]) != char.ToUpperInvariant(filter[0]))
      return false;

    ++c;
    ++f;
    while (f < filter.Length) {
      var wanted = filter[f];
      if (c < candidate.Length && char.ToUpperInvariant(candidate[c]) == char.ToUpperInvariant(wanted) && (char.IsLower(wanted) || IsHumpStart(candidate, c))) {
        ++c;
        ++f;
        continue;
      }

      // Jump to the next hump that starts with the wanted character.
      var next = c;
      while (next < candidate.Length && !(IsHumpStart(candidate, next) && char.ToUpperInvariant(candidate[next]) == char.ToUpperInvariant(wanted)))
        ++next;

      if (next >= candidate.Length)
        return false;

      c = next + 1;
      ++f;
    }

    return true;
  }

  private static bool IsHumpStart(string candidate, int index) =>
    index == 0 || char.IsUpper(candidate[index]) && !char.IsUpper(candidate[index - 1]) || candidate[index - 1] == '_' && char.IsLetter(candidate[index]);
}
