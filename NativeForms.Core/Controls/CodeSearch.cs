namespace Hawkynt.NativeForms;

/// <summary>
/// What <see cref="CodeTextBox.Find"/>, <see cref="CodeTextBox.FindNext"/>,
/// <see cref="CodeTextBox.ReplaceAll"/> and the editor's find bar look for.
/// </summary>
/// <param name="Pattern">The text to find, or a .NET regular expression when <see cref="UseRegex"/> is set.</param>
public sealed record CodeSearchOptions(string Pattern) {
  /// <summary>Whether upper and lower case differ.</summary>
  public bool MatchCase { get; init; }

  /// <summary>Whether a match must start and end at word borders.</summary>
  public bool WholeWord { get; init; }

  /// <summary>Whether <see cref="Pattern"/> is a regular expression (multiline: <c>^</c> and <c>$</c> match at
  /// line breaks) and a replacement may use <c>$1</c>, <c>${name}</c> and <c>$$</c>.</summary>
  public bool UseRegex { get; init; }

  /// <summary>Whether only matches inside the selection count — the scope the find bar captured when the
  /// option was turned on, else the primary selection.</summary>
  public bool InSelection { get; init; }

  /// <summary>How long a regular expression may run before the search stops and reports
  /// <see cref="CodeSearchResult.TimedOut"/>. Default one second.</summary>
  public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(1);
}

/// <summary>One match: <see cref="Length"/> characters at <see cref="Offset"/>, a line break counting as one.</summary>
/// <param name="Offset">Where the match starts.</param>
/// <param name="Length">How many characters it covers; a regular expression can match nothing.</param>
public readonly record struct CodeSearchMatch(int Offset, int Length);

/// <summary>The outcome of a search or a replace-all: the matches in document order, or why there are none.</summary>
public sealed class CodeSearchResult {
  internal static readonly CodeSearchResult Empty = new([], null, false);

  internal CodeSearchResult(IReadOnlyList<CodeSearchMatch> matches, string? error, bool timedOut) {
    this.Matches = matches;
    this.Error = error;
    this.TimedOut = timedOut;
  }

  /// <summary>The matches (for a replace-all: the replaced ranges, in the text before it), in document order.</summary>
  public IReadOnlyList<CodeSearchMatch> Matches { get; }

  /// <summary>Why the search failed — the regular expression parser's message, or the timeout — else <see langword="null"/>.</summary>
  public string? Error { get; }

  /// <summary>Whether the regular expression ran longer than <see cref="CodeSearchOptions.Timeout"/>; nothing is reported or replaced then.</summary>
  public bool TimedOut { get; }

  /// <summary>Whether the search ran (it may still have found nothing).</summary>
  public bool Succeeded => this.Error is null;
}
