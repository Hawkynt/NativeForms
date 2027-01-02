# RichTextBox

> A rich-text editor: a [`TextBox`](textbox.md) (always multiline) whose selection can carry character styles, color and size, whose paragraphs can be aligned and bulleted, and whose whole document round-trips as RTF — backed by the platform's rich editor so editing, caret and clipboard behave natively.

![RichTextBox in the NativeForms demo](../screenshots/02-input.png)

`Hawkynt.NativeForms.RichTextBox` · strategy: **native** (Win32 `RICHEDIT50W`, GTK tagged `GtkTextView`) · peer: `IRichTextBoxPeer`

## Usage

```csharp
var editor = new RichTextBox { Bounds = new(20, 20, 400, 240) };
editor.LinkClicked += (_, e) => Console.WriteLine(e.LinkText);
form.Controls.Add(editor);

editor.Text = "hello world";
editor.SelectionStart = 6;
editor.SelectionLength = 5;
editor.SelectionBold = true;                 // formats "world" in the live widget
editor.SelectionColor = Color.FromArgb(255, 32, 64, 128);

var rtf = editor.Rtf;                        // the whole document as RTF
```

## API

### Properties

| Name | Type | Default | Description |
|---|---|---|---|
| `AutoWordSelection` | `bool` | `false` | Whether a drag selection extends by whole words (Win32 `ECO_AUTOWORDSELECTION`; GTK and Cocoa have no counterpart and ignore it). |
| `BulletIndent` | `int` | `0` | Extra indent of bulleted text after its bullet, in pixels. |
| `DetectUrls` | `bool` | `true` | Whether URLs in the text are detected, rendered as links and raise `LinkClicked`. |
| `EnableAutoDragDrop` | `bool` | `false` | Whether text can be dragged within, into and out of the box. Off by default, as in WinForms. |
| `RightMargin` | `int` | `0` | The width lines wrap at, in pixels from the left edge; 0 wraps at the box's width. |
| `LanguageOption` | `RichTextBoxLanguageOptions` | `AutoFont \| DualFont` | How the editor switches fonts and keyboards for the script being typed. Win32 hands it to the rich edit (`EM_SETLANGOPTIONS`) and reads it back; GTK and Cocoa keep the value, as Pango and Core Text pick fallback fonts on their own. |
| `Rtf` | `string` | — | The whole document as RTF (the NativeForms subset). Buffered before realization; afterwards both directions go straight through the native widget. |
| `SelectedRtf` | `string` | — | The selection as RTF; an empty document when nothing is selected. Assigning replaces the selection with the document, or with the value as plain text where it does not open with `{\rtf`, and parks the caret after it; `null` or `""` deletes the selection. Before realization it reads and edits the buffered `Rtf`. |
| `SelectionAlignment` | `ContentAlignment` | `TopLeft` | Alignment of the paragraphs the selection touches. Only the horizontal component (left/center/right) is meaningful. |
| `SelectionBold` / `SelectionItalic` / `SelectionUnderline` / `SelectionStrikeout` | `bool` | `false` | Whether the current selection carries the style. Writing formats the selection. |
| `SelectionBullet` | `bool` | `false` | Whether the paragraphs the selection touches are bulleted list items. |
| `SelectionColor` | `Color` | `Color.Empty` | Text color of the current selection; `Color.Empty` restores the default. |
| `SelectionFontSize` | `float` | `0` | Font size of the current selection, in points; 0 means the default. |
| `SelectionFont` | `Font` | the box's `Font` | Family, size and the styles every selected character shares; over several families or sizes the first character's. Writing sets all of them on the selection. |
| `SelectionBackColor` | `Color` | the box's `BackColor` | The highlight behind the selection: the box's `BackColor` where there is none, `Color.Empty` when the selection has several. Writing `Color.Empty` removes the highlight. |
| `SelectionCharOffset` | `int` | `0` | Pixels the selection sits above the baseline (negative: below); 0 when mixed; beyond ±2000 throws. |
| `SelectionIndent` | `int` | `0` | Pixels from the left edge to the first line of the paragraphs the selection touches; reading answers for the paragraph the selection starts in. |
| `SelectionHangingIndent` | `int` | `0` | Pixels the lines after the first start to the right of it (negative: to the left). |
| `SelectionRightIndent` | `int` | `0` | Pixels from the right edge to where the lines end; negative throws. |
| `SelectionType` | `RichTextBoxSelectionTypes` | `Empty` | Read-only: `Empty` while nothing is selected, `Text` for one character, `Text \| MultiChar` for more. The object kinds never appear: the text embeds no objects. |
| `SelectionTabs` | `int[]` | `[]` | Tab stops in pixels of the paragraphs the selection touches, kept sorted; more than 32 throws, `null` clears. |
| `SelectionProtected` | `bool` | `false` | Whether the selected text is protected: the user cannot change it, and trying raises `Protected`. Write-through like the other `Selection…` properties. |
| `RichTextShortcutsEnabled` | `bool` | `true` | Whether Ctrl+L/E/R/J reach the editor (the Win32 rich edit aligns the paragraph with them). Off, they are swallowed before the editor and `KeyDown`. |
| `ScrollBars` | `RichTextBoxScrollBars` | `Both` | The bars shown when the content needs them; the `Forced…` kinds show them always. |
| `ShowSelectionMargin` | `bool` | `false` | Whether a gutter on the left lets a click select a whole line (a plain gutter on GTK and Cocoa). |
| `ZoomFactor` | `float` | `1.0` | Display scale of the text — a pure view setting, not part of the document. Buffered before realization. |

### Methods

| Name | Description |
|---|---|
| `CanRedo` / `Redo()` | Whether there is an undone edit to repeat, and repeating it. Win32 uses the rich edit's history; GTK and Cocoa the core's one level: the edit `Undo` took back can be redone until the next edit. |
| `UndoActionName` / `RedoActionName` | What `Undo` would take back / `Redo` would repeat: "Typing", "Delete", "Drag and Drop", "Cut", "Paste" or "Unknown"; empty while there is none. |
| `Find(string)` / `Find(string, RichTextBoxFinds)` / `Find(string, int, RichTextBoxFinds)` / `Find(string, int, int, RichTextBoxFinds)` | Searches the text, or `start` up to `end` (-1: the end; an empty range: everything), and returns the match's index or -1. Case is ignored unless `MatchCase`; `WholeWord` wants non-word characters around it; `Reverse` finds the last match; the match is selected unless `NoHighlight`. Searched in the core over `Text`, identical on every backend. |
| `Find(char[])` / `Find(char[], int)` / `Find(char[], int, int)` | The index of the first character from the set, or -1; the selection stays. |
| `LoadFile(path)` / `LoadFile(path, fileType)` / `LoadFile(stream, fileType)` | Replaces the content with a file or the rest of a stream (left open), read as a `RichTextBoxStreamType`; the one-argument form reads RTF. Rich kinds that are not RTF throw `ArgumentException`; an undefined kind throws `InvalidEnumArgumentException`. |
| `SaveFile(path)` / `SaveFile(path, fileType)` / `SaveFile(stream, fileType)` | Writes the content as a `RichTextBoxStreamType`, replacing a file there; the one-argument form writes RTF. |

### Events

| Name | Description |
|---|---|
| `LinkClicked` | Raised when the user activates an auto-detected link; `LinkClickedEventArgs.LinkText` carries the URL as it appears in the document, `LinkStart`/`LinkLength` where it sits in `Text` (Win32 from the `ENLINK` range, GTK from the link tag, Cocoa from the link attribute's effective range). |
| `ContentsResized` | The content's extent changed; `ContentsResizedEventArgs.NewRectangle` is the size it needs. Win32 and GTK. |
| `HScroll` / `VScroll` | The user scrolled the view horizontally / vertically. Win32 and GTK. |
| `Protected` | The user tried to change protected text. |
| `SelectionChanged` | The selection or caret moved. |

### Methods

| Method | Description |
|--------|-------------|
| `CanPaste(string format)` | Whether `Paste()` would put something in for the format: `DataFormats.Text`, `UnicodeText` or `Rtf` while the clipboard holds text; `false` for pictures, files and objects and in a read-only box. |

Inherits the members of [`TextBox`](textbox.md) and the common members of [`Control`](control.md). The constructor sets `Multiline = true`; assigning `Text` discards any RTF buffered for realization — last writer wins.

## Notes

- **Default size.** A new rich text box is 100×96, the Windows Forms `DefaultSize`.
- **`Selection…` properties are write-through commands, not state.** Setting one formats whatever the widget has selected *right now*; the getters return the last value written, not the format under the caret (reading mixed-selection state back is not part of the peer contract). They only take effect while the control is realized — there is no meaningful selection formatting to buffer into a widget that does not exist yet. `Rtf` *is* buffered: assigned before realization it is pushed into the fresh widget after the plain `Text`, so the richer of the two wins.
- **The RTF subset** (`Hawkynt.NativeForms.Text.RtfSerializer` over the platform-neutral `RichDocument` model): character styles (bold/italic/underline/strikeout), text color, font size, paragraph alignment and bullets over plain text runs. The writer emits plain standard RTF (WordPad and Word open it); the reader is a tolerant subset parser that skips unknown control words, so it also digests the richer documents a native Win32 rich edit produces. Text without a family or size of its own takes the box's `Font`; on Win32 the rich edit is told that font with the document. `RtfSerializerTests` pin the round trip, escaping and merging.
- Setting `Rtf` on a realized control hands the string to the widget, which reports the resulting plain text back like a user edit — `Text` and `TextChanged` follow. On unrealization the peer's last RTF is captured so a re-realized box keeps its formatting instead of flattening to plain text.
- **GTK limitations, all documented in the peer.** GTK has no native RTF, so both directions round-trip through the core serializer; bullets are a literal `"• "` paragraph prefix (GTK text views have no list model), so they are part of the reported text; paragraph alignment is a text tag over the paragraph's characters, which an empty paragraph cannot hold; URL detection re-tags `http(s)://…` and `www.…` tokens after every change. Placeholder, password masking and max length remain single-line-entry features and are no-ops here.
- **Per-backend notes for the view members.** Win32 maps them onto the Rich Edit control: `ES_DISABLENOSCROLL` for forced bars, `EM_SETTARGETDEVICE` for `RightMargin`, `ES_SELECTIONBAR`, `ES_NOOLEDRAGDROP`, `CFE_PROTECTED` with `EN_PROTECTED`, and `EN_SELCHANGE`/`EN_HSCROLL`/`EN_VSCROLL`/`EN_REQUESTRESIZE`. GTK uses the scrolled window's policy and adjustments, right padding computed from the box width, a left gutter, a non-editable tag for protected text (the key that hit it raises `Protected`) and refuses drops from its drag handlers. Cocoa uses the scroll view's scrollers, the text container's width, a container inset, a delegate-guarded attribute for protected text and unregisters the view's drag types; it does not raise `HScroll`, `VScroll` or `ContentsResized` yet.
- **`SelectedRtf` per backend.** Win32 writes the selection with the rich edit's own `EM_STREAMOUT` (`SFF_SELECTION`) and pastes over it with `EM_SETTEXTEX` (`ST_SELECTION`, undoable), fonts and all. Cocoa uses AppKit's `RTFFromRange:documentAttributes:` and `replaceCharactersInRange:withAttributedString:`. GTK reads the selected stretch of the buffer back through its tags and inserts the parsed subset at the selection with its own tags, leaving the rest of the buffer alone. The headless peer, and any peer without an RTF engine, splices the subset document (`RichDocument.Slice`/`Replace`): the fragment's first paragraph continues the paragraph the selection starts in, its last runs on into the rest of the one it ends in, which keeps its paragraph properties — as a rich editor pastes.
- **Files and streams.** `LoadFile`/`SaveFile` go through `Rtf` and `Text`, so every backend reads and writes with its own engine (the rich edit and AppKit for RTF, the core subset on GTK and headless). `RichText` and `RichNoOleObjs` are the RTF document (no NativeForms document embeds objects, so both are the same), stored as its 7-bit bytes. `PlainText` and `TextTextOleObjs` write UTF-8 without a byte order mark where WinForms writes the ANSI code page, which a cross-platform toolkit does not have; reading honours a byte order mark, then takes valid UTF-8, else Latin-1. `UnicodePlainText` is UTF-16 little-endian, written without a mark and read with or without one. Plain text loads with its line breaks as `\n`, as the rich editor keeps them, and saves them so.
- **Clipboard and undo** are the [`TextBox`](textbox.md) methods. Win32 pastes and cuts with `EM_REPLACESEL` and undoes through the rich edit's own buffer; GTK deletes the selection and inserts at the cursor, so the formatting around the edit stays, and undo is the core's one level, which restores plain text. Cocoa has no native replacement wired yet: a paste or an undo there rewrites the whole text, which drops its formatting.
- **Paragraph indents read the paragraph, not the last write.** Unlike the other `Selection…` getters, `SelectionIndent`, `SelectionHangingIndent` and `SelectionRightIndent` answer for the paragraph the selection starts in, so `SelectionIndent += 20` steps from where that paragraph is. They also work before realization, on the buffered document. Win32 uses `PARAFORMAT2`; GTK keeps them as `left-margin`/`indent`/`right-margin` tags over the paragraph's characters (an empty paragraph cannot hold them, as with the alignment, and a negative left margin is drawn at the edge); Cocoa sets the paragraph style's first-line, head and tail indents (a head indent left of the edge is drawn at the edge).
- **Tab stops are left stops.** `SelectionTabs` reads the paragraph the selection starts in, like the indents, and works before realization. Every backend sets left-aligned stops: Win32 `PARAFORMAT2` `rgxTabs` (the kind and leader bits a document brings are dropped on reading), GTK a `tabs` tag holding a pixel `PangoTabArray`, Cocoa `NSTextTab`s in the paragraph style. RTF right, centre and decimal stops read as plain stops at their position.
- **Character formats read the selection.** `SelectionFont`, `SelectionBackColor` and `SelectionCharOffset` answer for the selected characters (an empty selection: the one before the caret) and work before realization on the buffered document. Over several families or sizes `SelectionFont` reports the first character's (Win32: the box's, as `EM_GETCHARFORMAT` reports no face or size for a mix). Win32 uses `CHARFORMAT2` (`CFM_FACE`, `CFM_BACKCOLOR`, `CFM_OFFSET`), which also formats the insertion point of an empty selection; GTK keeps `family`/`background`/`rise` tags and Cocoa converts the font at the selection's start with `NSFontManager` and sets `NSBackgroundColorAttributeName`/`NSBaselineOffsetAttributeName`. On GTK, Cocoa and the headless peer an empty selection formats nothing. Families read back as the platform's RTF names them (Cocoa writes PostScript names such as `Menlo-Regular`).
- Not yet implemented (see [docs/PRD.md](../PRD.md) §7.3): `PlaceholderText` rendering (multiline) and `LoadFile`/`SaveFile`.
- Not yet implemented (see [docs/PRD.md](../PRD.md) §7.3): `PlaceholderText` rendering (multiline), a per-selection font family (`SelectionFont`) and `LoadFile`/`SaveFile`.
- Not yet implemented (see [docs/PRD.md](../PRD.md) §7.3): `PlaceholderText` rendering (multiline), a per-selection font family (`SelectionFont`) and paragraph indent.

## Differences from System.Windows.Forms.RichTextBox

- **`SelectionFont` is the toolkit's `Font` value** (family, size in points, style), not a GDI+ `System.Drawing.Font`, and never `null`: where WinForms answers `null` for a selection in several families it reports one of them, so the usual `if (box.SelectionFont != null) box.SelectionFont = new Font(box.SelectionFont, style)` imports as is and formats the whole selection. Besides it the individual `SelectionBold`/`SelectionItalic`/`SelectionUnderline`/`SelectionStrikeout`/`SelectionFontSize` properties format piecewise.
- **`SelectionBackColor = Color.Empty` removes the highlight**; WinForms sends it without a mask, which changes nothing.
- **`CanPaste` takes the format's name**, a `DataFormats` string, where WinForms takes a `DataFormats.Format`; the box pastes the clipboard's text, so it answers for the text formats only.

- **No `SelectionFont`.** WinForms formats the selection by assigning a whole `Font`; here the individual `SelectionBold`/`SelectionItalic`/`SelectionUnderline`/`SelectionStrikeout`/`SelectionFontSize` properties do it piecewise — a font *family* per selection is not part of the RTF subset yet.
- **`SelectionAlignment` is a `ContentAlignment`**, not WinForms' `HorizontalAlignment`; only its horizontal component is meaningful.
- **The style, color and size `Selection…` getters return the last value written**, not the state under the caret (`SelectionFont`, `SelectionBackColor`, `SelectionCharOffset` and the indents read the selection) — they are write-through commands, effective only while realized (see Notes).
- `LinkClicked` matches WinForms; no `Find`, no `LoadFile`/`SaveFile` yet.
- `LinkClicked` matches WinForms; there is no `SelectionIndent`/`SelectionHangingIndent`, no `LoadFile`/`SaveFile` yet.
- **`Find` with `WholeWord`** counts letters, digits and `_` as word characters; Rich Edit's own word-break table is not documented in that detail.
- `LinkClicked` matches WinForms; there is no `SelectionIndent`/`SelectionHangingIndent`, no `Find` yet.
- **No `ImeChange`**: only Rich Edit 1.0 ever raised it, and the importer drops it.
- `LinkClicked` matches WinForms; there is no `SelectionIndent`/`SelectionHangingIndent`, no `Find`, no `LoadFile`/`SaveFile` yet.
- **No `ImeChange`** and no `OnImeChange`: only Rich Edit 1.0 ever raised it, and the importer drops it.
- **Out of scope for the import**, with the reason in the coverage report: `CreateRichEditOleCallback` (OLE objects in the text), `DrawToBitmap` (hidden in WinForms; Rich Edit never painted into a bitmap), the `RichTextBoxSelectionAttribute` and `RichTextBoxWordPunctuations` enums (no public member uses them) and the IMM32 helpers `ImeContext` and `ImeModeConversion`.
