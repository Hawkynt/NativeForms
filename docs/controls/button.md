# Button

> A push button backed by the platform's native button widget — it looks and behaves exactly like every other button on the user's desktop, and owner-drawn in that platform's own theme for the faces no platform button can express.

![Button in the NativeForms demo](../screenshots/01-basics.png)

`Hawkynt.NativeForms.Button` · strategy: **native, with an owner-drawn half** ([§12](../PRD.md)) · peer: `IButtonPeer`

## Usage

```csharp
var button = new Button { Text = "Click me", Bounds = new(20, 64, 140, 36) };
button.Click += (_, _) => button.Text = "Clicked!";
form.Controls.Add(button);

// A dialog button: clicking sets the owning form's DialogResult, closing it when modal.
var ok = new Button { Text = "OK", DialogResult = DialogResult.OK };
```

## API

### Properties

| Name | Type | Default | Description |
|---|---|---|---|
| `AutoSize` | `bool` | `false` | Fits the button to its caption (beside, above or over the `Image` per `TextImageRelation`) plus its `Padding` and the face margins, 14 × 9 logical pixels scaled for the DPI. The container applies it in its layout pass; a text, font, image or mnemonic change refits it, and a button anchored only Right grows leftwards. `AutoSizeChanged` reports a change. `PreferredSize` answers the fitted size whether or not it is on |
| `AutoSizeMode` | `AutoSizeMode` | `GrowOnly` | `GrowOnly` grows to fit and never shrinks below the current size; `GrowAndShrink` fits exactly |
| `UseMnemonic` | `bool` | `true` | A single `&` marks an access key and `&&` displays one ampersand. Alt plus the marked letter activates the control, and so does the letter alone while a control has the focus that takes no characters (a button, a link, a slider). Set this property to false for literal text. |
| `DialogResult` | `DialogResult` | `None` | The verdict a click reports to the owning [`Form`](form.md). Anything other than `None` makes a click set `Form.DialogResult`, which closes the form when it is shown modally — the WinForms dialog contract. |
| `FlatStyle` | `FlatStyle` | `Standard` | How the face is drawn. `Standard` and `System` are the platform's own button and keep the widget — the same thing here, since this toolkit never draws over a native one. `Flat` and `Popup` are faces no platform button offers, so they are painted: flat carries no frame, popup grows one under the pointer, and a press frames either. |
| `RepeatInterval` | `int` | `0` | The milliseconds between two clicks while the button is held. 0 clicks once, at the release. Any other value clicks at the press, again after `RepeatDelay` and then at every interval; negative throws. See below. |
| `RepeatDelay` | `int` | `500` | The milliseconds the button is held before the click repeats; without effect while `RepeatInterval` is 0. Negative throws. |
| `Image` | `IImage?` | `null` | The image on the button face, or `null` for text-only. An image on its own stays on the widget; an image **beside a caption** is the promotion gate — see below. |
| `ImageAlign` | `ContentAlignment` | `MiddleCenter` | Where the image anchors within the face. Honoured exactly by the painted face; advisory on the widget, which offers no free placement on any backend but is handed the value so a capable one can use it. |
| `TextImageRelation` | `TextImageRelation` | `ImageBeforeText` | How image and text share the face. Honoured exactly by the painted face — the half that draws whenever there is both an image and a caption to arrange: `Overlay` places the image by `ImageAlign` and the caption by `TextAlign`, the other four stack them into one block anchored by `TextAlign`. On the widget it is advisory: GTK maps the four directional values onto the button's image position (`Overlay` renders as `ImageBeforeText`), Win32 offers no placement control at all. |
| `TextAlign` | `ContentAlignment` | `MiddleCenter` | Where the caption sits. The default is where the platform's widget puts it; any other value paints the control (§12). |
| `AutoEllipsis` | `bool` | `false` | A caption wider than the face ends in `…` instead of being clipped. No platform widget ellipsises, so this paints the control. |
| `ImageList` | `ImageList?` | `null` | The list `ImageIndex`/`ImageKey` pick from when `Image` is unset. |
| `ImageIndex` | `int` | `-1` | The list entry to show; setting it clears `ImageKey`, as in WinForms. |
| `ImageKey` | `string?` | `null` | The list entry by key; setting it resets `ImageIndex` to -1. |
| `FlatBorderColor` | `Color` | `Empty` | The frame a `Flat` face wears at all times (`Empty`: none until pressed). WinForms' `FlatAppearance.BorderColor`. |
| `FlatBorderSize` | `int` | `1` | That frame's width; 0 draws none, negative throws. |
| `FlatMouseOverBackColor` | `Color` | `Empty` | The fill of a flat or popup face under the pointer. |
| `FlatMouseDownBackColor` | `Color` | `Empty` | The fill of a flat or popup face while pressed (`Empty`: the theme's pressed fill). |
| `FlatCheckedBackColor` | `Color` | `Empty` | The fill of a flat toggle (`Appearance.Button`) while checked. |
| `Command` | `ICommand?` | `null` | The MVVM command a click executes, passing `CommandParameter`: any `ICommand`, `RelayCommand` included. `Enabled` follows `CanExecute`, re-applied on every `CanExecuteChanged`. |
| `CommandParameter` | `object?` | `null` | The argument passed to `Command.Execute`/`CanExecute`; changing it re-queries the guard. |

### Events

| Name | Description |
|---|---|
| `CommandChanged` | Raised when `Command` changes. |
| `CommandParameterChanged` | Raised when `CommandParameter` changes. |
| `CommandCanExecuteChanged` | Raised when the command reports its guard may have changed, after `Enabled` followed it. |

The members above `DialogResult` and `Image` come from `ButtonBase`, shared with [`CheckBox`](checkbox.md) and [`RadioButton`](radiobutton.md). Inherits the common members of [`Control`](control.md). Native activation — mouse click, Space,
Enter — raises the inherited `Click` event; `PerformClick()` raises it programmatically.

## Notes

- **Default size.** A new button is 75×23, the Windows Forms `DefaultSize`. On GTK the theme's padding would leave a caption less room than its font needs at that size (Adwaita elides "Button" to "But…"), so the backend puts one style on every button: no vertical padding and no minimum size, two pixels of horizontal padding. The frame is the toolkit's bounds either way, and a caption with room to spare stays centred where it was (#621).
On macOS, a native button uses Option as the mnemonic modifier. A default button reserves
its native key equivalent for Return. Removing the default restores the marked shortcut.

- The peer is created via `IPlatformBackend.CreateButton()`; the control wires the peer's `Clicked` event to `Click` on realization.
- `Text`, `Bounds`, `Enabled` and `Visible` set before realization are buffered and flushed into the native widget when it is created; writes afterwards forward immediately. The image triple (`Image`, `ImageAlign`, `TextImageRelation`) is buffered the same way and forwarded to the peer as one `SetImage` call.
- **The promotion gate, and who decides it.** An image *on its own* keeps the widget: every platform centres a bare bitmap on a button (GTK `gtk_button_set_image`, Win32 `BM_SETIMAGE`/`BS_BITMAP`, AppKit's image cell). An image **with a caption beside it** is put to the backend (`IPlatformBackend.ButtonRendersImageWithText`) rather than decided by one rule for all three, because the widget is the faster path wherever it can render the face: GTK places the image beside the label and AppKit has `imagePosition`, so both keep the widget; a classic Win32 `BUTTON` renders the bitmap alone and drops the caption, so only there does the button fall back to the painted face. `FlatStyle.Flat` and `Popup`, a `TextAlign` other than `MiddleCenter`, `AutoEllipsis`, a `BackColor` of its own and a `RepeatInterval` are painted everywhere, since no platform button offers them. An `ImageList` entry counts as an image: on the widget it is handed over at the backend's DPI scale. The swap runs both ways on a live control and is invisible to the application; `IsNativeWidget` is the only way to tell. Either way the image is an icon: the painted face places it pixel for pixel at its box's device size, enlarged by whole factors (nearest-neighbour) when smaller; on a GTK window with a scale factor of 2 the widget is handed a copy of twice the pixels at a device scale of 2 (rebuilt when the window moves to a monitor of another scale), and AppKit gets an `NSImage` with a doubled Retina representation, so neither platform stretches it through its smooth filter. A Win32 `BUTTON` draws its bitmap 1:1.
- **So the same button can take different halves on different desktops** — which is the point, not a wrinkle. Two native buttons already look different on two desktops; making one give up a rendering it has, to match one that does not, would buy a uniformity this toolkit never promised and cost the platform behaviour it does.
- **A `BackColor` of its own is the face** (#1197), in every `FlatStyle` but `System`, which the platform draws, and moves toward `ForeColor` by a tenth under the pointer and a fifth while pressed or, for a toggle, checked; the `Flat…BackColor` members win where they are set. A see-through colour lies on the parent's, so `Color.Transparent` shows what is behind. One inherited from the parent does not count: the button keeps the platform's look, as in Windows Forms with `UseVisualStyleBackColor`.
- **The painted half carries what the widget was doing for it**: focus ring, pressed face, the default-button accent that says which button Enter works, mnemonic underline, Space on the key *release*, before its `KeyUp` (a held key must not auto-repeat) and Enter when it goes down, as the form's default button, a press cancelled by sliding off the face, and the `DialogResult` walk to the owning form. The frame is rounded to `ITheme.ButtonCornerRadius` — read from the desktop, so a painted face does not give itself away beside a real one.
- **A click that repeats (#1195).** With a `RepeatInterval` the button is WPF's `RepeatButton`: it clicks when the mouse button or Space goes down and goes on while it is held, and the release is no click. `Click`, `Command` and `DialogResult` act on every one of these clicks. The repeat rests while the pointer is off the button and goes on when it comes back; it ends when the button is disabled, hidden or removed, loses the mouse or the focus, or when a click opens a dialog. Enter, a mnemonic, `PerformClick()` and a screen reader's press click once.
- **Default/accept styling.** `Form.AcceptButton` (any `IButtonControl`; `Button` is one) tells the button through the overridable `NotifyDefault(bool)`, which sets the protected `IsDefault`; a button that overrides it to pass `false` never shows as the default. `IsDefault` marks the button on its peer (`IButtonPeer.SetDefault`), painted by the platform (Win32 `BS_DEFPUSHBUTTON`, GTK `gtk_widget_grab_default` once the window chain is ready — the emphasis is theme-dependent) and by the painted half as the accent frame.
- Testable headlessly: the test backend's button peer can raise `Clicked` without a display and records the forwarded image triple; the painted half is asserted through the recording canvas.

## Differences from System.Windows.Forms.Button

- **`RepeatInterval` and `RepeatDelay` have no counterpart** in Windows Forms, whose button clicks once for each press.
- **A derived button hooks the command and the face as in WinForms**: `OnRequestCommandExecute(e)` runs `Command` after `Click` (override it to run it another way), and `ResetFlagsandPaint()` forgets a press and the hover and repaints the face at rest.
- **`FlatAppearance` is flat properties** (`FlatBorderColor`, `FlatBorderSize`, `FlatMouseOverBackColor`, `FlatMouseDownBackColor`, `FlatCheckedBackColor`), which the designer edits directly. Imported code that writes `button.FlatAppearance.BorderSize = 0;` keeps compiling through the `Hawkynt.NativeForms.WinForms` package, whose `FlatAppearance` writes through to them.
- **A `Flat` face carries no frame until it is pressed** unless `FlatBorderColor` is set; WinForms draws a 1 px frame in a default colour.
- **`TextImageRelation` defaults to `ImageBeforeText`**, not `Overlay`.
