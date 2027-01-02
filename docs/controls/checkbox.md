# CheckBox

> An owner-drawn check box painted in the native theme — themed box, accent checkmark, themed text — that toggles on click or Space.

![CheckBox in the NativeForms demo](../screenshots/01-basics.png)

`Hawkynt.NativeForms.CheckBox` · strategy: **owner-drawn** · peer: `ICanvasPeer`

## Usage

```csharp
var check = new CheckBox { Text = "Remember me", Bounds = new(20, 20, 160, 20) };
check.CheckedChanged += (_, _) => Console.WriteLine(check.Checked);
form.Controls.Add(check);
```

## API

### Properties

| Name | Type | Default | Description |
|---|---|---|---|
| `AutoSize` | `bool` | `false` | Fits the box to the theme's glyph square, the text gap, its image and its caption plus its `Padding`, growing and shrinking with them (`GrowAndShrink`, as in Windows Forms). The container applies it in its layout pass. `AutoSizeChanged` reports a change |
| `UseMnemonic` | `bool` | `true` | A single `&` marks an access key and `&&` displays one ampersand. Alt plus the marked letter activates the control and focuses it, and so does the letter alone while a control has the focus that takes no characters (a button, a link, a slider). Set this property to false for literal text. |
| `Checked` | `bool` | `false` | Whether the box is checked. `Indeterminate` reads as `true` — the Windows Forms rule, so code asking only the boolean question never mistakes mixed for off. Assigning projects back onto the two plain states; with [`Application.ControlBehavior`](application.md#events-of-changes-made-in-code) = `WindowsForms` `true` leaves an indeterminate box as it is. |
| `CheckState` | `CheckState` | `Unchecked` | The three-valued state: `Unchecked`, `Checked`, `Indeterminate`. |
| `ThreeState` | `bool` | `false` | Whether clicking cycles through `Indeterminate` as well. The third state can still be *assigned* without this, which is how a box that summarises a set shows the set disagreeing without inviting the user to pick "mixed" by hand. |
| `Image` | `IImage?` | `null` | An optional icon rendered between the check square and the caption through the shared `ContentLayout`; the text shifts right to make room. |
| `Appearance` | `Appearance` | `Normal` | `Normal` is the glyph beside the caption; `Button` draws a toggle button in the platform's button style, pressed while checked (painted, §12). |
| `AutoCheck` | `bool` | `true` | Whether a click changes the state. Off, a click only raises `Click` and runs `Command`. |
| `CheckAlign` | `ContentAlignment` | `MiddleLeft` | Where the glyph sits; the caption takes the rest of the face (a centred glyph has the caption laid over it). |
| `FlatStyle` | `FlatStyle` | `Standard` | `Flat` and `Popup` paint a flat glyph (popup: the theme's glyph under the pointer) in the `Flat…` colours, or a flat toggle face. |
| `ImageAlign` | `ContentAlignment` | `MiddleCenter` | Where the image anchors when it is alone or laid over the caption. |
| `TextImageRelation` | `TextImageRelation` | `ImageBeforeText` | How image and caption share the area beside the glyph; `Overlay` places each by its own alignment. |
| `TextAlign` | `ContentAlignment` | `MiddleLeft` | Where the caption sits. The default is where the platform's widget puts it; any other value paints the control (§12). |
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
| `CheckedChanged` | Raised when `Checked` changes — whether toggled by the user or set in code. |
| `CheckStateChanged` | Raised when `CheckState` changes, after `CheckedChanged`, **including** the moves between checked and indeterminate that leave `Checked` alone. |
| `AppearanceChanged` | Raised when `Appearance` changes. |
| `CommandChanged` | Raised when `Command` changes. |
| `CommandParameterChanged` | Raised when `CommandParameter` changes. |
| `CommandCanExecuteChanged` | Raised when the command reports its guard may have changed, after `Enabled` followed it. |

The image, alignment, flat and command members come from `ButtonBase`, shared with [`Button`](button.md). Inherits the common members of [`Control`](control.md), plus the owner-drawn surface of `OwnerDrawnControl` (`Invalidate`, `Focus`).

## Native widget promotion

On a backend that offers one — Win32 and GTK both do — a check box realizes onto a **real platform
widget** (a `BS_AUTOCHECKBOX` button, a `GtkCheckButton`) instead of the owner-drawn canvas, so the desktop draws the indicator, animates
the hover and press, and exposes the control to assistive technology. The public surface is identical
either way; `IsNativeWidget` reports which path was taken.

| Name | Type | Default | Description |
|---|---|---|---|
| `IsNativeWidget` | `bool` (get) | — | Whether the control is currently backed by a real platform check box. |
| `UseNativeWidget` | `bool?` | `null` | Overrides [`Application.PreferNativeWidgets`](application.md) for this control. |

Promotion happens only when the configured properties stay inside what the platform widget can express. An
image (`Image` or an `ImageList` entry) is not: neither `BS_AUTOCHECKBOX` nor `GtkCheckButton` renders one
beside the caption the way this control does. Nor are `Appearance.Button`, a `CheckAlign` or `TextAlign`
other than `MiddleLeft`, `FlatStyle.Flat`/`Popup` and `AutoEllipsis`; and since both widgets check themselves
on a click, `AutoCheck = false` keeps the box painted too. Each of these is painted in the platform's theme.

**Setting or clearing any of them on a live control swaps the peer** rather than silently dropping the image:
the box falls back to the canvas when it gains one and returns to the widget when it loses one, keeping
`Checked` and the rest of its state. Keyboard focus survives the swap — the promotion is state-transparent.
`UseNativeWidget` itself is read at realization only — a form that is already showing
should not change its rendering out from under the user. See
[PRD §12](../PRD.md#12-native-peer-promotion-opt-into-real-widgets-where-the-platform-has-one).

## Notes

- **Default size.** A new check box is 104×24, the Windows Forms `DefaultSize`.
- Painted with the platform `ITheme` (`FieldBackground` box, `Accent` checkmark and checked border, `ControlText`/`DisabledText` label), so it matches the host desktop; testable headlessly through the test backend's recording canvas. The 14 px check square itself is drawn by the shared `GlyphRenderer` (`DrawCheckBox`), the same glyph `DateTimePicker`'s check box uses.
- A left mouse-button release inside the bounds toggles `Checked` (unless `AutoCheck` is off); so does the Space key when focused (the control is focusable). Each user toggle, on the painted box or the platform widget, raises `CheckedChanged`, `CheckStateChanged` and then the inherited `Click`, the WinForms order. Setting `Checked` from code raises no `Click`, and Enter goes to the form's `AcceptButton`.
- With an `Image`, the icon and text lay out via the shared `ContentLayout` (`ImageBeforeText`, middle-left) in the area right of the glyph; without one, the classic text placement stays untouched.
- **The third state.** The click cycle is unchecked → checked → indeterminate → unchecked under `ThreeState`; a box left indeterminate *without* it clears on the next click rather than sticking, since an application that assigned the state directly otherwise leaves the user no way out. The painted mixed mark is a filled square, not a dimmed check — at fourteen pixels a dimmed check reads as a disabled *checked* box. Each backend keeps its own indicator: `BS_AUTO3STATE`, `gtk_toggle_button_set_inconsistent`, `allowsMixedState`. Their own click cycles differ — AppKit clears a checked box before it shows the mixed mark, GTK treats inconsistent as presentation only — so the core takes the step and puts the widget right where the two disagree.
- `OwnerDrawnControlTests` pin the behavior: two clicks toggle on then off with two `CheckedChanged` events, Space toggles, and the label text is painted. `CheckBoxImageTests` pin the icon placement, the text shift and the invalidation on image change. `CheckBoxThreeStateTests` pin the cycle, the two events and how they differ, and the same behaviour on the promoted native path.

## Differences from System.Windows.Forms.CheckBox

- **`FlatAppearance` is flat properties** (`FlatBorderColor`, …), as on [`Button`](button.md); imported code keeps `FlatAppearance` through the `Hawkynt.NativeForms.WinForms` package.
- **`TextImageRelation` defaults to `ImageBeforeText`**, not `Overlay`. The WinForms importer writes `Overlay` out for a check box with an image that leaves it unset (#546).
- **`PerformClick()` toggles**: the `Click` pipeline flips `Checked` first, so a programmatic click behaves exactly like a user click (gated by effective `Enabled`/`Visible`).
- **Space toggles on key-up**, matching the native press-then-release feel.
