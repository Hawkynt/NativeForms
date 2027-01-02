# Label

> A caption with automatic sizing, text wrapping, alignment, border, mnemonics, optional images and click handling.

![Label in the NativeForms demo](../screenshots/01-basics.png)

`Hawkynt.NativeForms.Label` · strategy: **native, owner-drawn when it carries an `Image`** · peer: `ILabelPeer` or `ICanvasPeer`

## Usage

```csharp
var label = new Label { Text = "&Hello", AutoSize = true, Bounds = new(20, 20, 1, 1) };
form.Controls.Add(label);

label.Text = "Updated"; // forwarded to the native widget, raises TextChanged, re-runs AutoSize
```

## API

### Properties

| Name | Type | Default | Description |
|---|---|---|---|
| `AutoSize` | `bool` | `false` | Measures the displayed caption with the current font on realization and on text changes. Without a width constraint the caption stays on one line and the width grows; docked Top/Bottom/Fill, anchored Left+Right, or with a `MaximumSize.Width`, it word-wraps at that width and the height is the line count times the line height. `MaximumSize` caps the result. |
| `GetPreferredSize(Size)` | `Size` | — | The measured content size. The proposed width wraps the caption while the label is docked Top/Bottom/Fill or anchored Left+Right; `MaximumSize` always applies. Returns the current size before realization. |
| `PreferredHeight` | `int` | Read-only | Measures wrapped text at the current width. Returns the current height before realization and for image or auto-sized labels. |
| `PreferredWidth` | `int` | Read-only | The width of the content on one line, image and margins included. Returns the current width before realization. |
| `AutoEllipsis` | `bool` | `false` | Ends a caption that does not fit in "…" and shows the whole text in a tip while it is cut. The static ellipsizes natively (Win32 `SS_ENDELLIPSIS`, GTK `PANGO_ELLIPSIZE_END`, Cocoa tail truncation); the painted label cuts the last line that fits. |
| `FlatStyle` | `FlatStyle` | `Standard` | Kept for Windows Forms parity and round-tripped by the designer; a label has no face to flatten, so every style looks the same. |
| `ImageList` | `ImageList?` | `null` | The list `ImageIndex` and `ImageKey` pick the image from. An own `Image` wins over it; a list image moves the label to the painter, like an `Image`. |
| `ImageIndex` | `int` | `-1` | The list entry shown; setting it clears `ImageKey`. |
| `ImageKey` | `string` | `""` | The list entry shown, by key (any case); setting it clears `ImageIndex`. |
| `BorderStyle` | `BorderStyle` | `None` | `None` or `FixedSingle`. Rendered natively on Win32 (`WS_BORDER`); GTK has no native label frame, so the value is not rendered there. |
| `Image` | `IImage?` | `null` | The image shown beside the caption. Assigning one moves the label off the platform static and onto the painter (no platform static renders a bitmap and a caption together); clearing it moves the label back. The swap keeps every property. |
| `ImageAlign` | `ContentAlignment` | `MiddleCenter` | Where the image anchors when it is the only content — a caption-less label places its image by this rather than by `TextAlign`, matching Windows Forms. |
| `TextImageRelation` | `TextImageRelation` | `ImageBeforeText` | Which side of the caption the image takes. Mirrored when the label reads right to left. |
| `TextAlign` | `ContentAlignment` | `TopLeft` | Where the text sits within the bounds. Win32 static controls honor the horizontal component plus a coarse vertical centering only; GTK honors all nine anchors. |
| `LiveSetting` | `AutomationLiveSetting` | `Off` | Whether a screen reader announces the new text when it changes, and how urgently (`Polite` waits, `Assertive` interrupts) — a live region: a UI Automation live region on Win32 (`LiveSetting` on the native static and `EVENT_OBJECT_LIVEREGIONCHANGED`; a UIA notification from an owner-drawn canvas), an ATK `notification` (or `announcement`) on GTK, an `NSAccessibility` announcement on macOS. Stored outside the control's fields, so a control that never sets it pays nothing. |
| `UseMnemonic` | `bool` | `true` | Whether `&` in `Text` marks the following character as a mnemonic and renders it underlined (`&&` escapes a literal ampersand). Alt+mnemonic, or the letter alone while a control has the focus that takes no characters, focuses the next tab stop after the label, or the `MnemonicTarget`. |
| `MnemonicTarget` | `Control?` | `null` | The control the mnemonic focuses, wherever it is in the tab order (WPF's `Label.Target`). While it cannot take the focus the key does nothing. |

### Events

| Name | Description |
|---|---|
| `AutoSizeChanged` | Raised after `AutoSize` changed. |
| `TextAlignChanged` | Raised after `TextAlign` changed. |

A new label is 100×23 (`DefaultSize`), so a docked label is visible without a size. The displayed text is the inherited `Text` property; changes raise `TextChanged`. Inherits the common members of [`Control`](control.md).

### For derived labels

`RenderTransparent` (protected) tells whether the container shows through: the `BackColor` is not opaque; as in
WinForms its setter changes nothing. `CalcImageRenderBounds(image, r, align)` places an image at its own size in a
box as WinForms does (two pixels in from a left or top edge, four from a right or bottom one, centred otherwise), and
the label paints its `Image` through the overridable `DrawImage(g, image, r, align)` (`g` is the toolkit's `IGraphics`), so a derived label can draw
the picture its own way.

## Notes

- A plain label uses the native widget. Images, padding, a `Click` subscription or `UseNativeWidget = false` use the painted label. A left press and release inside it fires a click. Removing the last handler restores the native widget when eligible.
- With a fixed width, GTK uses word and character wrapping, Cocoa uses a wrapping text cell and Win32 uses multiline static text. Win32 vertically centers single lines only.
- `ILabelPeer` adds the alignment, border, mnemonic, ellipsis and image setters on top of the base `IControlPeer` surface. All settings are buffered before realization and flushed into the fresh widget; changing them afterwards forwards immediately (Win32 recreates the HWND in place where a creation-time style demands it).
- `Text` is normalized: assigning `null` stores `string.Empty`, and `TextChanged` fires only on actual change.
- With `AutoSize` off, a caption that holds line breaks or is wider than the label word-wraps into it, as in Windows Forms and a native static. The wrapped block is aligned by `TextAlign`, an over-long word is broken by character rather than clipped, and the mnemonic is underlined on the line that holds it. The painted label caches the wrapped lines until the text, width or font changes, so repainting allocates nothing (`LabelWrapTests`).
- An auto-sized label under a width constraint (#428) wraps with the same rule its paint uses, so its height holds every painted line; explicit line breaks count, empty text is one line high. The layout engine measures a docked label at the docked width in the same pass, and re-measures it when the container resizes (`LabelAutoSizeWrapTests`).
- `AutoSize` measures through the canvas-free `IPlatformBackend.MeasureLabelText` (by default `MeasureText`), so it works headlessly — `LabelTests` pin the resizing on realization, on text change, and when enabled late. On Win32 it is the measure Windows Forms' `Label` takes, `TextRenderer` without `NoPadding`: the extent plus glyph-overhang margins of `ceil(tmHeight / 6)` left and `ceil(tmHeight / 6 × 1.5)` right, so a Segoe UI 9 pt `label1` is 38 × 15 as in a Windows Forms designer file (#653, `Win32LabelTextMeasureTests`). The native static still draws its caption at the left edge, where Windows Forms' owner-painted label starts it after the left margin.
- A common MVVM pattern binds a view-model property onto `Text` with a one-way `PropertyBinding<T>` — see `NativeForms.Demo/MainForm.cs`.
- The painted half draws the caption through the shared [`ContentLayout`](../PRD.md) geometry `Button`, `CheckBox` and `GroupBox` use, with the mnemonic underlined and the ampersand removed — mark-up, not a glyph, so it is stripped before measuring as well as before drawing.
- Nothing here is pending; see [docs/PRD.md](../PRD.md) §7.3.
