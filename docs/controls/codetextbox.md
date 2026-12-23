# CodeTextBox

> An owner-drawn multi-line code surface: a line-number gutter, a current-line highlight, tab/auto-indent handling, a pluggable delegate tokenizer that colours keyword/string/comment/number spans, and an optional completion drop-down. The editor an IDE is built on — [`RichTextBox`](richtextbox.md) only covers flat RTF.

![CodeTextBox in the NativeForms demo](../screenshots/29-editors.png)

`Hawkynt.NativeForms.CodeTextBox` · strategy: **owner-drawn + completion popup** · peer: `ICanvasPeer`

## Usage

```csharp
var editor = new CodeTextBox { Bounds = new(0, 0, 580, 380), TabWidth = 4 };
editor.Tokenizer = line => Tokenize(line);                       // -> IReadOnlyList<CodeToken>
// or, for constructs spanning lines (state 1 = inside /* ... */):
editor.StatefulTokenizer = (line, state) => TokenizeSql(line, state);   // -> (tokens, endState)
editor.CompletionProvider = prefix => Keywords.Where(k => k.StartsWith(prefix)).ToArray();
// or rich items with a kind glyph, a detail, documentation and insert text:
editor.RichCompletionProvider = prefix => [
  new CodeCompletionItem("WriteLine", CodeCompletionKind.Method) {
    Detail = "void WriteLine(string)",
    Documentation = "Writes the string followed by a line terminator.",
    InsertText = "WriteLine()",
  },
  "plain",                                                       // a string is a Text item
];
editor.Text = File.ReadAllText(path);
form.Controls.Add(editor);

// Asynchronous language services (Roslyn, an LSP server, ...): each runs on a TextSnapshot under a
// cancellation token; results arriving for an outdated text are dropped.
editor.CompletionTriggerCharacters = ".";
editor.CompletionSource = async (request, token) =>
    new CompletionResult(await service.CompleteAsync(request.Snapshot.GetText(), request.CaretOffset, token));
editor.SemanticRangesSource = async (request, token) =>          // CodeTokens with document offsets
    await service.ClassifyAsync(request.Snapshot.GetText(), request.StartOffset, request.Length, token);
editor.HoverSource = async (request, token) => await service.QuickInfoAsync(request.Snapshot.GetText(), request.Offset, token);

// Folding: brace blocks by default, or ranges from a language service.
editor.ShowFolding = true;
editor.FoldingProvider = snapshot => [new FoldingRange(start, end, "#region Helpers", IsCollapsedByDefault: true)];

// Diagnostics: a squiggle that follows edits, with a hover tooltip, and a glyph beside its line.
var squiggle = editor.AddMarker(start, length);                  // TextMarkerKind.Squiggle by default
squiggle.ToolTipText = "CS0103: The name 'foo' does not exist";
editor.AddGutterMarker(editor.GetLineFromCharIndex(start), GutterMarkerKind.Error);
editor.AddMarker(hitStart, hitLength, TextMarkerKind.Background);  // a search hit, a reference
editor.GutterMarkerClick += (_, e) => ToggleBreakpoint(e.Line, e.Markers);
editor.MouseHoverOffset += (_, e) => editor.ShowToolTip(QuickInfo(e.Offset));

// Place an own popup (parameter info, rich completion) under the caret:
var caret = editor.CaretBounds;
var screen = editor.PointToScreen(new Point(caret.Left, caret.Bottom));
```

## API

### Properties

| Name | Type | Default | Description |
|---|---|---|---|
| `CanRedo` | `bool` | `false` | Whether an undone edit can be redone. |
| `CanUndo` | `bool` | `false` | Whether there is an edit to undo. |
| `CaretBounds` | `Rectangle` | — | The caret as a 1-px-wide, line-high rectangle in client coordinates; its bottom is where a popup goes. |
| `CaretColumn` | `int` | `0` | The caret's zero-based column. |
| `AutoCloseBrackets` | `bool` | `true` | Typing an opener of `AutoClosingPairs` inserts its partner; the partner is typed over, Backspace between an empty pair deletes both, an opener over a selection wraps it. |
| `AutoClosingPairs` | `string` | `()[]{}""''` | The pairs auto-closing knows, as opening/closing characters. |
| `BracketPairs` | `string` | `()[]{}` | The pairs matching and smart indentation know; add `<>` for markup or generics. |
| `Carets` | `IReadOnlyList<CaretSelection>` | the caret | Every caret with its selection, the primary first. |
| `CaretLine` | `int` | `0` | The caret's zero-based line. |
| `CompletionSource` | `Func<CompletionRequest, CancellationToken, ValueTask<CompletionResult>>?` | `null` | Asynchronous completion; wins over both synchronous providers. A newer request cancels the older one's token; a result shows only while the text version and caret are those it was asked for. A provider that throws or is cancelled shows nothing. |
| `CompletionTriggerCharacters` | `string` | empty | Characters that ask `CompletionSource` for a list when typed (e.g. `.`). |
| `CurrentSnapshot` | `TextSnapshot` | — | An immutable copy of the text at `TextVersion`, shared by every request made at that version. |
| `CompletionProvider` | `Func<string, IReadOnlyList<string>>?` | `null` | Produces candidates for the identifier prefix before the caret. Invoked on Ctrl+Space and as an identifier is typed; return an empty list to close the list. |
| `HoverSource` | `Func<HoverRequest, CancellationToken, ValueTask<string?>>?` | `null` | Asynchronous hover content for the character the pointer rests on, asked after `MouseHoverOffset` unless a handler took the hover; shown above the markers' tips. Moving the pointer cancels it. |
| `ColumnRulers` | `IReadOnlyList<int>` | empty | Columns at which a vertical ruler is drawn, such as `[80, 120]`. |
| `HighlightCurrentLine` | `bool` | `true` | Whether the caret's line is tinted (with word wrap, all its rows). |
| `IndentGuides` | `bool` | `false` | A thin guide at each indent level of the leading whitespace; blank lines carry their neighbours' guides. |
| `ReadOnly` | `bool` | `false` | Refuses every user edit (typing, Enter, Tab, Backspace, Delete, cut, paste, undo, redo, replacing from the find bar, code actions, completion); the caret, selection, copy, find, folding and zoom still work. Setting `Text` from code is not affected. |
| `RichCompletionProvider` | `Func<string, IReadOnlyList<CodeCompletionItem>>?` | `null` | Produces rich completion items for the identifier prefix; wins over `CompletionProvider`. `null` entries are skipped, a `null` list closes the drop-down. |
| `Lines` | `IReadOnlyList<string>` | one empty line | The document lines. |
| `SelectedText` | `string` | empty | The selected text, lines joined with `\n`. Assigning replaces the selection (or inserts at the caret), leaves the caret after it and raises `TextChanged`. |
| `SelectionLength` | `int` | `0` | Selected characters, a line break counting as one. Setting keeps `SelectionStart`. |
| `SelectionStart` | `int` | `0` | Offset of the selection's lower end (the caret when nothing is selected). Setting keeps `SelectionLength`. |
| `FoldingProvider` | `Func<TextSnapshot, IReadOnlyList<FoldingRange>>?` | `null` | Synchronous foldable ranges; wins over `FoldingStrategy`. |
| `FoldingRangesSource` | `Func<FoldingRangesRequest, CancellationToken, ValueTask<IReadOnlyList<FoldingRange>>>?` | `null` | Asynchronous foldable ranges, asked 250 ms after edits; stale results are discarded and asked for again. Wins over `FoldingProvider`. |
| `FoldingStrategy` | `CodeFoldingStrategy` | `Braces` | The built-in fallback: `Braces` (multi-line `{ … }` outside the tokenizer's strings and comments), `Indentation` (runs indented deeper than their header line) or `None`. |
| `FindBarOptions` | `CodeSearchOptions` | empty | The find bar's text and toggles; setting it searches again. |
| `FindBarResult` | `CodeSearchResult` | empty | The find bar's matches, or the error it shows. |
| `FindBarVisible` | `bool` | `false` | Whether the find bar is open. |
| `FindText` / `ReplaceText` | `string` | `""` | The find bar's search and replacement texts. |
| `IndentationStrategy` | `Func<TextSnapshot, int, string?>` | `null` | A language service's indentation for the line Enter starts (text, caret offset); `null` result = built-in rule. |
| `Foldings` | `IReadOnlyCollection<FoldingSection>` | empty | The folding sections, in start order. |
| `GutterMarkers` | `IReadOnlyCollection<GutterMarker>` | empty | The gutter markers, in line order. |
| `MatchBrackets` | `bool` | `true` | Boxes the bracket beside the caret and its partner (an unmatched one in red). |
| `Markers` | `IReadOnlyCollection<TextMarker>` | empty | The text markers, in start order. |
| `SemanticRangesSource` | `Func<SemanticRangesRequest, CancellationToken, ValueTask<IReadOnlyList<CodeToken>>>?` | `null` | Asynchronous coloured ranges (tokens whose `Start` is a document offset) for the visible text and a page around it, painted over the tokenizer's colours. Asked 250 ms after edits and scrolls past the covered range; ranges for an older version are discarded and asked for again. Held ranges follow edits until fresh ones arrive. |
| `ShowFolding` | `bool` | `false` | Turns code folding on: a fold margin right of the line numbers and the Ctrl+M chords. |
| `ShowLineNumbers` | `bool` | `true` | Whether the line numbers are drawn. |
| `CodeActionsSource` | `Func<CodeActionsRequest, CancellationToken, ValueTask<IReadOnlyList<CodeAction>?>>?` | `null` | Quick fixes and refactorings for the caret or selection, asked 300 ms after it settles; any answer shows the lightbulb. Setting it opens the marker margin. |
| `CodeActionsVisible` / `LightbulbVisible` | `bool` | `false` | Whether the code-action menu is open / the lightbulb shows. |
| `LinkedEditActive` | `bool` | `false` | Whether a linked edit or a snippet session is running. |
| `QuickInfoSource` | `Func<QuickInfoRequest, CancellationToken, ValueTask<IReadOnlyList<QuickInfoBlock>?>>` | `null` | Rich hover content, shown after the hover delay or on Ctrl+K,I. |
| `QuickInfoVisible` / `SignatureHelpVisible` | `bool` | `false` | Whether the quick-info / signature-help popup is open. |
| `SignatureHelpSource` | `Func<SignatureHelpRequest, CancellationToken, ValueTask<SignatureHelp?>>` | `null` | Parameter info, asked on `(`, `,`, Ctrl+Shift+Space and as the caret moves while open. |
| `ShowMinimap` | `bool` | `false` | Shows the minimap strip at the right edge. |
| `ShowMarkerMargin` | `bool` | `false` | Keeps the marker margin (the glyph column left of the line numbers) open; it also opens while any gutter marker exists. |
| `SmartIndent` | `bool` | `true` | Enter after an opening bracket indents a level (a closing bracket after the caret moves to its own line); a closing bracket typed first on a line outdents to its partner's line. |
| `StatefulTokenizer` | `Func<string, int, (IReadOnlyList<CodeToken> Tokens, int EndState)>?` | `null` | A tokenizer carrying state across lines (multi-line comments/strings): gets a line and the state entering it (`0` on line one), returns its spans and the state entering the next line. States are cached per line and recomputed from an edited line down. Wins over `Tokenizer`. |
| `ShowLineEndings` | `bool` | `false` | A `CRLF`, `LF` or `CR` box at each line break: the style the text was set with. |
| `ShowWhitespace` | `bool` | `false` | Spaces as centred dots, tabs as arrows across their width. |
| `TabWidth` | `int` | `4` | Tab stop width in spaces; Tab inserts this many, and a tab character advances to the next stop. Clamped to 1–16. |
| `WordWrap` | `bool` | `false` | Soft-wraps long lines onto further rows (see below). |
| `WordWrapColumn` | `int` | `0` | The column to wrap at; 0 wraps at the viewport's width. |
| `ZoomPercent` | `int` | `100` | Text zoom, 10–500 %: font, line height, character width and the gutter scale (`ZoomChanged`). |
| `TextVersion` | `int` | `0` | Incremented by every edit. |
| `Text` | `string` | empty | The whole document. Getting joins lines with `\n`; setting splits on newlines and resets the caret. |
| `Tokenizer` | `Func<string, IReadOnlyList<CodeToken>>?` | `null` | Splits one line into coloured spans. Called per visible line per paint — keep it cheap. |

### Methods

| Name | Description |
|---|---|
| `AddCaret(int offset)` / `AddSelection(CaretSelection)` | Adds a caret (it becomes the primary); the others stay. |
| `AddGutterMarker(int line, GutterMarkerKind)` / `AddGutterMarker(GutterMarker)` | Adds a glyph beside a line (clamped); it stays with that line's text. |
| `AddMarker(int start, int length, TextMarkerKind = Squiggle)` / `AddMarker(TextMarker)` | Adds a marker (clamped to the document) that follows edits. |
| `ApplyEdits(IReadOnlyList<TextEdit>)` | Applies non-overlapping replacements (offsets in the text before the batch) as one edit, one `TextChanged` and one undo step. |
| `ClearGutterMarkers()` / `ClearMarkers()` | Removes every gutter / text marker. |
| `CollapseCarets()` | Drops every caret but the primary — Escape. |
| `CollapseToDefinitions()` | Folds the definition sections (method and type bodies) and unfolds the rest — Ctrl+M,O. |
| `Find(CodeSearchOptions)` | Every match in document order, without moving the selection; an invalid pattern or a timeout gives no matches and an `Error`. |
| `FindNext(CodeSearchOptions, bool backward = false)` | Selects the next (previous) match after (before) the selection, wrapping; `false` when there is none. F3 / Shift+F3. |
| `FoldAll()` / `UnfoldAll()` | Folds / unfolds every section. |
| `ClearUndo()` | Forgets the undo and redo history. |
| `Copy()` | Copies the selection to the clipboard; no-op without a selection. With several carets their selections are copied one per line. |
| `Cut()` | Moves the selection to the clipboard; no-op without a selection. With several carets, as `Copy` then deletes them. |
| `DeselectAll()` | Collapses the selection to a caret at its start (`SelectionLength = 0`). |
| `GetFirstCharIndexFromLine(int)` | Offset of a line's first character, or `-1` for a line that does not exist. |
| `GetCharIndexFromPosition(Point)` | The offset of the character boundary nearest a client point. |
| `GetFoldingAt(int line)` | The outermost folding section starting on a line, or `null`. |
| `GetMatchingBracketOffset()` | The offset of the partner of the bracket beside the caret (before it first), or `-1`. |
| `GetGutterMarkers(int line)` | The gutter markers on a line. |
| `GetMarkersAt(int offset)` | The markers containing an offset (start ≤ offset ≤ end), in start order. |
| `GetLineFromCharIndex(int)` | The line holding an offset, clamped to the document. |
| `GetPositionFromCharIndex(int)` | Client-coordinate top-left of an offset's character cell, after the gutter and the scroll (negative Y above the view). |
| `Paste()` | Replaces the selection with the clipboard text (line breaks normalized); no-op when the clipboard holds no text. With several carets, a text of as many lines as carets gives each its own line. |
| `Paste(string text)` | The same edit with the given text, as one undo step; the program's own write, so it also works while `ReadOnly`. |
| `HideToolTip()` | Closes the hover tooltip. |
| `RemoveGutterMarker(GutterMarker)` / `RemoveGutterMarkers(Predicate)` | Removes one / every matching gutter marker. |
| `RemoveMarker(TextMarker)` / `RemoveMarkers(Predicate)` | Removes one / every matching marker; the predicate form returns the count. |
| `ToggleFolding(int line)` | Folds or unfolds the outermost section starting on a line; `false` when there is none. |
| `UpdateFoldings()` | Asks the provider (or the fallback) for sections now, keeping the folded state of those that survive. |
| `Replace(CodeSearchOptions, string)` | Replaces the selection when it is a match, then selects the next one. |
| `ReplaceAll(CodeSearchOptions, string)` | Replaces every match as one edit and one undo step; on an invalid pattern or a timeout nothing is replaced. |
| `Redo()` | Re-applies the last undone edit, caret after it; no-op when there is nothing to redo. |
| `ScrollToCaret()` | Scrolls the caret's line into view. |
| `Select(int start, int length)` | Selects a run of characters, both arguments clamped to the document; the caret moves to its end. Does not scroll. |
| `SelectAll()` | Selects the whole document. |
| `SelectAllMatches(CodeSearchOptions)` | A caret selecting each match (Alt+Enter in the find bar); returns the count. |
| `SelectRectangle(int anchorLine, int anchorColumn, int caretLine, int caretColumn)` | A rectangular selection: one caret per line, columns may lie past a line's end (virtual space). |
| `SetCarets(IReadOnlyList<CaretSelection>)` | Replaces every caret; the first is the primary. Overlapping ones merge. |
| `ShowFindBar(bool replace = false)` / `HideFindBar()` | Opens (Ctrl+F; with the replace row Ctrl+H) / closes (Escape) the find bar. |
| `BeginLinkedEdit(IReadOnlyList<LinkedRange>, int primary = 0)` | Edits the ranges together (an inline rename), selecting the primary; throws on ranges outside the text or overlapping. |
| `CommitLinkedEdit()` / `CancelLinkedEdit()` | Ends a linked edit keeping the text (Enter, raises `LinkedEditCommitted`) / restoring the originals (Escape). |
| `InsertSnippet(string)` | Inserts a snippet with tab stops at the caret and starts a session on its placeholders. |
| `ShowCodeActions()` / `HideCodeActions()` | Opens the code-action menu at the caret (Ctrl+., Alt+Enter), asking the source first when needed / closes it. |
| `ShowQuickInfo()` / `HideQuickInfo()` | Asks `QuickInfoSource` at the caret (Ctrl+K,I) / closes the popup. |
| `ShowSignatureHelp()` / `HideSignatureHelp()` | Asks `SignatureHelpSource` at the caret (Ctrl+Shift+Space) / closes the popup. |
| `ShowToolTip(string)` | Shows a tooltip under the resting pointer (else under the caret) — call it from `MouseHoverOffset`. Closes when the pointer moves on, leaves, clicks or a key is pressed. |
| `ShowCompletion()` | Opens or refilters the completion list for the identifier before the caret. |
| `Undo()` | Reverts the last edit and restores the selection it replaced; no-op when there is nothing to undo. |

### Events

| Name | Args | Description |
|---|---|---|
| `GutterMarkerClick` | `GutterMarkerClickEventArgs` (`Line`, `Markers`, `Button`) | A line's cell in the marker margin was pressed; the caret does not move. |
| `LinkedEditChanged` | `LinkedEditChangedEventArgs` (`Text`, `Ranges`, `MarkInvalid(int)`, `HasConflicts`) | A linked edit's text changed; mark ranges whose new text conflicts. |
| `LinkedEditCommitted` | `LinkedEditCommittedEventArgs` (`OriginalText`, `Text`, `Ranges`, `HasConflicts`) | Enter or `CommitLinkedEdit` ended a linked edit. |
| `MouseHoverOffset` | `CodeHoverEventArgs` (`Offset`, `Location`, `Handled`) | The pointer rested on a character for the hover delay (500 ms). Call `ShowToolTip` or set `Handled` to replace the markers' own tooltip. |

### `TextMarker`

A decorated range that follows edits: `StartOffset`, `Length`, `EndOffset` (from `TextSegment`), `Kind`
(`Squiggle`, `Background`, `Border`, `Strikethrough`, `Underline`), `Color` (`Color.Empty` = red for a
squiggle, the theme accent for the others), `ToolTipText`, `TrackingMode` (`Collapse` keeps it at zero
length when an edit removes all its text, `Remove` drops it), `Tag` and `Owner`. Changing a property
repaints the editor.

### `GutterMarker`

A glyph beside a line: `Kind` (`Error`, `Warning`, `Information`, `Breakpoint`, `Bookmark`,
`ChangedLine` — a bar at the margin's edge), `Color` (overrides the kind's), `Line` (follows edits),
`ToolTipText`, `Tag`, `Owner`. Several on one line are drawn back to front: change bar, bookmark,
breakpoint, then the diagnostics.

### Folding

A `FoldingSection` (a `TextSegment`) has `IsFolded` (settable), `CollapsedText`, `IsDefinition`, `Tag`
and `Owner`. A provider reports `FoldingRange(StartOffset, EndOffset, CollapsedText, IsCollapsedByDefault,
IsDefinition)`. While a section is folded, the lines after its start line up to its end line are
hidden: its start line shows the text before the fold, a boxed placeholder (`{...}`), then the text after
the fold on its end line. Line numbers stay the real ones; the line after the region is drawn directly
under the header.

- **Rows.** Caret movement, scrolling, clicks, hover and `GetPositionFromCharIndex` all work on rows, so
  Up/Down skip folded lines, Left/Right step over folded text, Home/End go to the row's ends, and the
  wheel's range counts visible rows.
- **Fold margin.** The glyph (⊟/⊞) beside a section's first line toggles it. Hovering the glyph draws the
  section's scope line down the margin. Clicking a placeholder unfolds it; hovering it shows the folded
  text (at most 12 lines) as a tooltip.
- **Keys.** Ctrl+M,M toggles the innermost section at the caret, Ctrl+M,O collapses to definitions, and
  Ctrl+M,L expands all (or collapses all when nothing is folded).
- **Edits.** Editing inside a folded section unfolds it; an edit that destroys a section's start removes
  the section, so its text shows again. Sections follow edits, and the provider is asked again 250 ms
  later; a section whose start and end survive keeps its folded state. `IsCollapsedByDefault` applies
  when `Text` is set.
- **Brace fallback.** A brace alone on its line folds from the end of the header line above it (placeholder
  `...`). A block is a definition when its header is not a statement (`if`, `for`, `=`, `=>`, …) and it
  holds no other definition — method bodies, not the types around them.

### Multiple carets and rectangular selection

`Carets` lists every caret as a `CaretSelection(Anchor, Caret, AnchorVirtual, CaretVirtual)`, the
primary first; `SelectionStart`, `CaretLine` and scrolling follow the primary.

- **Making carets.** Ctrl+click adds one; Ctrl+Alt+Up/Down adds one above the topmost / below the
  bottommost caret at its column. Alt+drag or Alt+Shift+arrows select a rectangle: one caret per line,
  each selecting the rectangle's columns. A plain click, `Select`, `SelectAll`, setting `Text`, Undo/Redo
  of a single edit or Escape return to one caret.
- **Editing.** Typing, Enter (with each line's indent), Tab, Backspace, Delete, cut and paste act at
  every caret, and a command is one undo step that restores every caret. Carets that end up on the same
  spot, or selections that overlap, merge.
- **Virtual space.** A rectangle reaching past a short line's end selects virtual columns there
  (`AnchorVirtual`/`CaretVirtual`, painted as selection); typing or pasting pads the line with spaces
  first, Backspace in virtual space only moves the caret back.
- **Paste.** A clipboard text with as many lines as there are carets goes one line per caret (a trailing
  line break does not count); any other text goes whole to every caret. Copy joins the selections with
  line breaks, so copy and paste between two rectangles of the same height round-trips.

### Brackets and indentation

- **Matching.** The bracket before the caret (else after it) and its partner are boxed; an unmatched
  one is boxed in red. Brackets inside the tokenizer's `String` and `Comment` spans are skipped; the
  search reaches at most 5000 lines either way. Ctrl+] moves the caret to the partner (Shift extends
  the selection), on the same side of it, so a second Ctrl+] comes back.
- **Auto-closing.** An opener gets its partner when the caret is before whitespace, the line's end, a
  closer, `;` or `,`, and not inside a string or comment. A quote is not paired after a word character
  (`don't`) or when it closes a string opened earlier on the line. Typing the closer the caret sits
  before steps over it.
- **Indentation.** Enter keeps the line's indent, one level (`TabWidth` spaces) deeper after an opening
  bracket; `{|}` + Enter leaves the caret on the indented blank line and `}` on the next line, one undo
  step. A closer typed first on its line takes its partner's indent in the same undo step.
  `IndentationStrategy` replaces the rule. With several carets, typing and Enter skip these rules.

### Signature help and quick info

Both popups are passive (`IPopupPeer` without light dismiss), so the editor keeps the keyboard and the
pointer; they are themed, DPI-scaled and word-wrap at 500 px (96 dpi).

- **Signature help.** `SignatureHelpSource` gets a `SignatureHelpRequest` (snapshot, caret, trigger kind
  and character) and answers a `SignatureHelp(Signatures, ActiveSignature, ActiveParameter)` of
  `CodeSignature(Label, Parameters, Documentation)` with `CodeSignatureParameter(Label, Documentation)`.
  The popup sits above the caret line (below it at the screen's top): `1 of 2` (`Strings.SignatureOverloadCount`),
  the label with the current parameter bold (found as the parameter's label in it), then the parameter's
  and the overload's documentation. Up/Down cycle the overloads; an update keeps the cycled overload while
  the set is the same. `)`, Escape, an empty answer, or the caret moving before where the session started
  close it. A newer request cancels the older one and stale answers are dropped.
- **Quick info.** `QuickInfoSource` answers `QuickInfoBlock`s: paragraphs of `QuickInfoRun(Text, Color,
  Bold)` (wrapped at spaces and line breaks), code blocks (unwrapped, tinted) and separators. It replaces
  `HoverSource` and the markers' tooltips while it has content (an empty answer falls back to them),
  shows below the pointer, and closes when the pointer moves on or leaves, on a click or a key.

### Code actions

`CodeActionsSource` gets a `CodeActionsRequest` (snapshot, `Start`, `Length` of the selection or caret)
300 ms after the caret, selection or text stops changing, and answers `CodeAction(Title, Kind)` records:
`Kind` is `QuickFix`, `Refactor` or `Other`; `GetEdits` returns the `TextEdit`s (offsets in the asked-for
text); `Children` makes the entry a submenu; `Preview` is optional preview text (`-`/`+` line prefixes).
With any actions a lightbulb shows in the marker margin on the caret line. Ctrl+., Alt+Enter or a click
on the bulb opens a light-dismiss menu below the caret: grouped by kind with a rule between groups, each
entry with its glyph, `›` for a submenu (Right/Enter opens, Left/Backspace goes back). The selected or
hovered entry's preview shows in a passive panel beside the menu, from `Preview` or else from its edits
(the touched lines as removed and added). Enter or a click applies the edits through `ApplyEdits`, as one
undo step. When the text changed before the edits arrive they are discarded and the actions are asked for
again; Ctrl+. after an edit asks again rather than listing the old actions.

### Linked editing and snippets

`BeginLinkedEdit(ranges, primary)` selects the primary range; what is typed, deleted (Backspace/Delete
stop at the range's edges) or pasted (line breaks become spaces) inside it is written into every range
through `ApplyEdits`, so each keystroke is one undo step across all of them. The ranges are outlined in the
accent colour and `Strings.LinkedEditHint` shows after the primary's line. After each change
`LinkedEditChanged` (`Text`, `Ranges`) lets the host call `MarkInvalid(index)` on conflicting ranges,
outlined red until the next change. Enter commits and raises `LinkedEditCommitted` (`OriginalText`,
`Text`, `Ranges`, `HasConflicts`); Escape restores every range's original text in one undo step. Moving
the caret into another range makes it the primary; moving it out of all of them commits. An edit made
elsewhere (or Undo) ends the session.

`InsertSnippet(text)` replaces the selection with the snippet in one undo step: `$1`, `${1}` and
`${1:default}` are tab stops, a number used twice is a linked mirror (it takes the first default), `$0`
is the final caret (else the snippet's end), and `\$`, `\}`, `\\` escape. Lines after the first take the
caret line's indent. The first placeholder is selected; Tab and Shift+Tab move between them, Tab after the
last or Enter goes to `$0` and ends the session, Escape ends it where it is. Placeholders do not nest.

### View options

- **Word wrap.** `WordWrap` breaks a line into rows at `WordWrapColumn` or, when that is 0, at the
  viewport's width (less the minimap and one column for the caret), after the row's last space where
  there is one (spaces stay at the end of their row) and mid-word otherwise. Rows are cached per line
  text and width, so an unchanged line is not measured again. A wrapped row shows a hook in the gutter
  instead of a line number; markers and the lightbulb stay on the line's first row. Up/Down move by row
  keeping the x, Home and End go to the row's start and end, a click lands in the row under it. While
  wrapping, folded sections show expanded and the fold margin is inert.
- **Whitespace and line endings.** `ShowWhitespace` draws a dot in each space and an arrow across each
  tab; tab characters always advance to the next `TabWidth` stop. `ShowLineEndings` boxes the document's
  line-break style (detected when `Text` is set; lines are kept split, so one style holds) after every
  line but the last.
- **Guides and rulers.** `IndentGuides` draws a line every `TabWidth` columns inside the leading
  whitespace; `ColumnRulers` draws a vertical line at each listed column behind the text.
- **Zoom.** `ZoomPercent` scales the text font (and with it the line height, character width and gutter)
  between 10 and 500 %. Ctrl+wheel and Ctrl+Plus/Minus step it by 10, Ctrl+0 resets it to 100; the caret
  stays on its character and is scrolled into view. Popups keep the normal font; their rows follow the
  zoomed line height.

All sizes come from the measured font and `LogicalToDevice`, so they follow the DPI.

### Minimap

`ShowMinimap` adds a strip at the right edge (90 px at 96 dpi, at most a third of the width) drawing every
line as blocks in its token colours, one pixel per column and two pixels per line, squeezed to fit when
the document is taller than the strip. Folded lines are drawn too.

- **Bitmap.** The blocks live in an off-screen bitmap (`IBitmapSurface`): an edit redraws only the bands of
  the lines it changed; a new line count, size or scale redraws all of them. A repaint without edits draws
  the bitmap and nothing else.
- **Viewport.** The visible lines are outlined over a faint wash. A click outside it centres the clicked
  line; dragging (from inside it, or after such a click) scrolls with the pointer.
- **Ticks.** Each marker puts a tick at the strip's right edge on its line: squiggles in their colour, the
  rest (find hits, highlights) in theirs or the accent.

### Find and replace

`CodeSearchOptions(Pattern)` with `MatchCase`, `WholeWord`, `UseRegex` (.NET `Regex`, multiline, a
replacement may use `$1`, `${name}`, `$$`), `InSelection` and `Timeout` (default 1 s) drives the search
API; a `CodeSearchResult` holds the `Matches` (`CodeSearchMatch(Offset, Length)`), or the `Error` (the
parser's message, or `Strings.FindTimedOut` with `TimedOut` set). Hosts with their own UI (find in
files) use the API; the editor's own UI is the find bar.

- **The bar** sits at the editor's top-right corner: the search box (a native `TextBox`), toggles for
  match case (Alt+C), whole word (Alt+W), regex (Alt+R) and in selection (Alt+L), the position
  (`3 of 17`), previous/next and close; Ctrl+H adds the replace row with Replace and All. An invalid
  pattern or a timeout shows in a row below.
- **Keys in the bar.** Enter / Shift+Enter (and F3 / Shift+F3) go to the next / previous match,
  Alt+Enter puts a caret on every match and closes the bar, Escape closes it. In the replace box Enter
  replaces one, Ctrl+Alt+Enter replaces all.
- **Opening.** A selection on one line becomes the search text; a selection over several lines turns on
  in selection, its range kept as a faint background marker that follows edits. Typing in the search box
  selects the first match after where the bar was opened.
- **Highlights.** Every match is a `Background` marker (at most 5000); they follow edits and are
  searched again 250 ms after the last one. Closing the bar removes them.

### `TextSegment` and `TextSegmentCollection<T>`

`Hawkynt.NativeForms.Text.TextSegment` is the offset-tracking range markers are built on; a
`TextSegmentCollection<T>` holds any number of them, moves them for an edit reported through
`UpdateOffsets(offset, removalLength, insertionLength)`, and finds the ones overlapping a range
(`FindOverlappingSegments`, also into a caller's reused list). Insertion strictly inside a segment
grows it; at its start it pushes it along; at its end it is not taken in. Add, remove and an edit
are O(log n); a query is O(log n + hits). It is converted from AvalonEdit's (MIT) augmented
red-black tree — see `THIRD-PARTY-NOTICE.AvalonEdit.txt`.

### Asynchronous providers

| Type | Members |
|---|---|
| `TextSnapshot` (`Hawkynt.NativeForms.Text`) | `Version`, `LineCount`, `Lines`, `Length`, `GetLine`, `GetText()`, `GetText(offset, length)`, `GetOffset(line, column)`, `GetPosition(offset)` — immutable, safe on any thread. |
| `CompletionRequest` | `Snapshot`, `CaretOffset`, `WordStart`, `Prefix`, `TriggerKind` (`Invoked`, `Typing`, `TriggerCharacter`), `TriggerCharacter`. |
| `CompletionResult` | `Items` (`null` entries skipped, empty closes the list), `Empty`. |
| `SemanticRangesRequest` | `Snapshot`, `StartOffset`, `Length`. |
| `HoverRequest` | `Snapshot`, `Offset`. |

Results come back on the UI thread: an already-finished `ValueTask` is applied at once, anything else
through the backend's message loop (the same path `NativeFormsSynchronizationContext` uses), and only
if its token was not cancelled meanwhile. Every edit cancels the outstanding completion and hover
requests. The synchronous `Tokenizer`, `StatefulTokenizer`, `CompletionProvider` and
`RichCompletionProvider` keep working unchanged.

### `CodeToken`

A span within a single line: `Start`, `Length` and either a `CodeTokenKind` of `Comment`, `Keyword`, `Number`, `Plain`, `String` or `Type`, each mapped to a colour, or — via `new CodeToken(start, length, color)` — an explicit `Color` for any further token class (operators, parameters, functions, …). `Color.Empty` draws the span as plain text. `new CodeToken(start, length, kind, color)` gives both: drawn in the colour, while bracket matching, folding and the minimap still treat a `String` or `Comment` span as one, for a highlighter with its own palette.

### `CodeCompletionItem`

One completion entry. `new CodeCompletionItem(text)` or `new CodeCompletionItem(text, kind)`; a `string` converts implicitly to a `Text` item.

| Name | Type | Description |
|---|---|---|
| `Text` | `string` | The label shown, and what is inserted without `InsertText`. Required. |
| `Kind` | `CodeCompletionKind` | Selects the glyph: `Text`, `Keyword`, `Snippet`, `Variable`, `Field`, `Property`, `Method`, `Function`, `Constructor`, `Event`, `Class`, `Struct`, `Interface`, `Enum`, `EnumMember`, `Constant`, `Namespace`. |
| `Detail` | `string?` | A short annotation (signature, type) drawn right-aligned in the row in the disabled-text colour. |
| `Documentation` | `string?` | Help text shown in a strip under the list while the item is selected; word-wrapped, line breaks kept. |
| `InsertText` | `string?` | Committed instead of `Text`; may span lines. |
| `Image` | `IImage?` | Drawn instead of the kind's glyph in the glyph cell, as an icon: pixel for pixel at the cell's device size, enlarged by whole factors (nearest-neighbour, centred) when smaller, reduced smoothly when larger. |
| `CommitCharacters` | `string?` | Characters that accept the selected item when typed and are then typed themselves (`.`, `(`, `;` after a member name); `null` for none, so typing only refilters. |
| `GetChange` | `Func<CodeCompletionCommitRequest, CancellationToken, ValueTask<CodeCompletionChange?>>?` | Computes what accepting the item changes: `TextEdit`s that may reach outside the word (a `using` at the top, a whole `override` signature), a caret offset and whether the commit character is already in them. Applied with `ApplyEdits` as one undo step if the text is still the one it was asked for; a failure or `null` falls back to `InsertText`. |

## Notes

- **Offsets** (`SelectionStart`, `Select`, `GetFirstCharIndexFromLine`) index into `Text`, so a line break counts as one character.
- **Undo history**: every edit (typing, Enter, Backspace/Delete, cut, paste, `SelectedText`, an accepted completion) is one step; consecutive typed characters merge into one until the caret moves. Setting `Text` clears the history. The history is unbounded.
- Editing keys: arrows/Home/End/PageUp/PageDown (with Shift to extend the selection), Ctrl+A, Ctrl+C/Ctrl+Insert (copy), Ctrl+X/Shift+Delete (cut), Ctrl+V/Shift+Insert (paste), Ctrl+Z (undo), Ctrl+Y/Ctrl+Shift+Z (redo), Enter (splits and copies the leading indent), Tab (inserts spaces), Backspace and Delete (merging lines at the boundaries).
- **Chords are not text.** A Ctrl/Alt chord the editor handled (Ctrl+F, Ctrl+A, …) drops the character GTK reports for it afterwards.
- **Tab and Enter are claimed via `IsInputKey`** (and Escape while there are several carets), so the form's dialog-key chain does not steal Tab for focus navigation or Enter for the accept button.
- **Driving an own popup** (rich completion, parameter info) while the editor keeps focus: handle `KeyDown` and set `Handled` for the keys the popup takes (Up/Down/Enter/Tab); claim Escape — which the form would send to its `CancelButton` — with `PreviewKeyDown` and `IsInputKey = true`, then handle it in `KeyDown` too.
- The caret, selection and coloured spans are positioned by **measured** substring widths, not a monospace estimate, so they stay aligned under a proportional font.
- The completion list is a grabbing popup whose keys are routed back into the editor; Enter or Tab accepts, a commit character accepts and is typed, Escape closes, and typing keeps filtering. It holds up to 200 items and shows 8 rows at a time: a longer list scrolls with the selection (Up/Down, PageUp/PageDown) and the mouse wheel, with a thumb at the right edge.
- **Rich items**: every kind has a built-in glyph drawn through `IGraphics` (no image resources): data members in the theme accent, callables purple, types and literals in the token palette, words in the text colours; on the selected row the glyph takes the selection text colour. A list made only of `Text` items without images has no glyph column, so a plain `CompletionProvider` looks as before.
- **Popup width** is measured from the widest row (glyph cell + text + 16 px gap + detail + padding), clamped to 120–480 px (240 px minimum when an item has documentation), all in 96-dpi pixels scaled to the DPI. A text or detail that does not fit is ellipsized; the text keeps priority over the detail. Refiltering resizes the open popup in place.
- **Documentation** is a strip at the bottom of the same popup, not a second popup: it is as tall as the longest wrapped documentation among the shown items (at most 4 lines, the cut marked with `…`), so moving the selection never resizes or moves anything. Measurement and wrapping happen when the list is built; a repaint neither measures nor allocates. A list that scrolls keeps the strip at 4 lines and wraps an item's documentation the first time it is selected.

- **Markers**: background markers are painted under the selection; squiggles, underlines,
  strikethroughs and borders over the selection and the text, so a selected error stays visible.
  Only markers overlapping the visible lines are looked at during a paint (one O(log n) query per
  paint into a reused list), and the squiggle wave is built in a stack buffer. An empty marker
  shows as a sliver. Setting `Text` is one edit replacing the whole document: `Collapse` markers end
  at offset 0, `Remove` markers go.
- **Hover**: resting the pointer 500 ms on a character raises `MouseHoverOffset`; unless the handler
  showed its own tip (or set `Handled`), the tooltips of the markers there show, joined by line
  breaks. Over the marker margin the line's gutter-marker tooltips show instead.

## Differences from WinForms

No equivalent; `RichTextBox` is the nearest and offers no gutter, tokenizer or completion.

## Not yet implemented

See [docs/PRD.md](../PRD.md) §7.10: bracket matching and word wrap.
