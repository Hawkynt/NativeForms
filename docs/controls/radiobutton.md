# RadioButton

> An owner-drawn radio button painted in the native theme — themed ring, accent dot, themed text — with mutual exclusion among siblings in the same parent.

![RadioButton in the NativeForms demo](../screenshots/01-basics.png)

`Hawkynt.NativeForms.RadioButton` · strategy: **owner-drawn** · peer: `ICanvasPeer`

## Usage

```csharp
var small = new RadioButton { Text = "Small", Bounds = new(20, 20, 120, 20), Checked = true };
var large = new RadioButton { Text = "Large", Bounds = new(20, 44, 120, 20) };
large.CheckedChanged += (_, _) => Console.WriteLine($"Large: {large.Checked}");
form.Controls.AddRange(small, large);
```

## API

### Properties

| Name | Type | Default | Description |
|---|---|---|---|
| `AutoSize` | `bool` | `false` | As on [`CheckBox`](checkbox.md): the ring, the text gap, image and caption plus `Padding`, growing and shrinking with them. `AutoSizeChanged` reports a change |
| `UseMnemonic` | `bool` | `true` | A single `&` marks an access key and `&&` displays one ampersand. Alt plus the marked letter activates the control and focuses it, and so does the letter alone while a control has the focus that takes no characters (a button, a link, a slider). Set this property to false for literal text. |
| `Checked` | `bool` | `false` | Whether this button is the selected one in its group. Setting it `true` unchecks its siblings; setting it invalidates the control and raises `CheckedChanged`. |
| `Image` | `IImage?` | `null` | An optional icon rendered between the ring and the caption through the shared `ContentLayout`; the text shifts right to make room. |
| `Appearance` | `Appearance` | `Normal` | `Normal` is the glyph beside the caption; `Button` draws a toggle button in the platform's button style, pressed while checked (painted, §12). |
| `AutoCheck` | `bool` | `true` | Whether a click changes the state. Off, a click only raises `Click` and runs `Command`. |
| `TabStop` | `bool` | `false` | Whether Tab stops here. An automatic button's follows `Checked`, so the checked button is its group's stop; a group with none is entered on its first button (see [Keyboard](#keyboard)). |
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
| `CheckedChanged` | Raised when `Checked` changes — including when a sibling's selection unchecks this button. |
| `AppearanceChanged` | Raised when `Appearance` changes. |
| `CommandChanged` | Raised when `Command` changes. |
| `CommandParameterChanged` | Raised when `CommandParameter` changes. |
| `CommandCanExecuteChanged` | Raised when the command reports its guard may have changed, after `Enabled` followed it. |

The image, alignment, flat and command members come from `ButtonBase`, shared with [`Button`](button.md). Inherits the common members of [`Control`](control.md), plus the owner-drawn surface of `OwnerDrawnControl` (`Invalidate`, `Focus`).

## Keyboard

The radio buttons sharing a parent are one group to the keyboard, as in Windows Forms:

- **Arrow keys** — Down/Right move the focus to the next radio button of the group in tab order
  (`TabIndex`, then position), Up/Left to the previous one, wrapping at either end; disabled and hidden
  buttons are skipped, and the walk never leaves the parent. Arriving this way clicks the button, which
  selects it — or, with `AutoCheck` off, only raises `Click`. With Ctrl or Alt held the arrows are not
  navigation, and a `PreviewKeyDown` handler setting `IsInputKey` keeps them for the control.
- **Tab** — `TabStop` defaults to `false` and follows `Checked` on an automatic button, so only the
  checked button is a stop: Tab and Shift+Tab enter the group there and leave it on the next press. A
  group with nothing checked is entered on its first button. Arriving by Tab selects nothing; focus that
  arrives any other way (an arrow, a label's mnemonic, `Focus()`, the form's first focus) selects the
  button, as Windows Forms does.

The painted button and the platform widget take the same path: a promoted button, like every widget, offers its keys to
the core before the widget or the platform's focus handling acts on them (a subclassed `BUTTON` on
Windows, the widget's `key-press-event` on GTK, the event loop on macOS), so a mixed group walks the
same way in both directions. `RadioButtonKeyboardTests` pins each case.

## Native widget promotion

| Name | Type | Default | Description |
|---|---|---|---|
| `IsNativeWidget` | `bool` (get) | — | Whether the control is currently backed by a real platform radio button. |
| `UseNativeWidget` | `bool?` | `null` | Overrides [`Application.PreferNativeWidgets`](application.md) for this control. |

Promotion happens only when the configured properties stay inside what the platform widget can express. An
image (`Image` or an `ImageList` entry) is not: neither a stock `BUTTON` radio nor a `GtkRadioButton` renders
one beside the caption the way this control does. Nor are `Appearance.Button`, a `CheckAlign` or `TextAlign`
other than `MiddleLeft`, `FlatStyle.Flat`/`Popup` and `AutoEllipsis`. `AutoCheck` needs no gate: the widgets
are non-automatic, so the click comes back through the same path.

**A group may be half promoted and half painted**, because the gate is per control: one button carrying
an `Image` keeps the painter while its siblings are real widgets. Grouping reaches across that split in
both directions — whichever member takes the selection, every other member loses it, and a promoted
loser's *widget* is cleared, not just its flag. `MixedRadioButtonGroupTests` pins each case.

**Grouping stays here either way.** Both platforms are asked for a *non-automatic* radio — one that reports
the click and leaves the state alone — because an automatic one defines its own group, and on Windows that
group comes from the `WS_GROUP` runs of the tab order rather than from the parent. Clearing `Checked`
outright keeps working too, which GTK would otherwise refuse: a promoted button carries a private,
never-parented group partner that stands for "none selected".

**Setting or clearing any of them on a live control swaps the peer**: the button falls back to the canvas when
it gains one and returns to the widget when it loses one, keeping `Checked` and the rest of its state.
Keyboard focus survives the swap — the promotion is state-transparent.
`UseNativeWidget` itself is read at realization only — a form that is already
showing should not change its rendering out from under the user. See [PRD §12](../PRD.md#12-native-peer-promotion-opt-into-real-widgets-where-the-platform-has-one).

## Notes

- **Default size.** A new radio button is 104×24, the Windows Forms `DefaultSize`.
- Painted with the platform `ITheme` (`FieldBackground` ring fill, `Accent` dot and checked ring, `ControlText`/`DisabledText` label), so it matches the host desktop; testable headlessly through the test backend's recording canvas.
- **Grouping**: the group is the parent container — setting `Checked = true` clears `Checked` on every other automatic (`AutoCheck`) `RadioButton` in `Parent.Controls` (direct siblings only, not nested containers). Put each group in its own `Panel` or `GroupBox` to separate them. Clearing `Checked` directly in code is permitted, leaving the group with no selection.
- A left mouse-button release inside the bounds selects the button; so does the Space key when focused (the control is focusable). Selection raises `CheckedChanged` and the inherited `Click`, a click on the checked button `Click` alone; the unchecked sibling raises only `CheckedChanged`.
- With an `Image`, the icon and text lay out via the shared `ContentLayout` (`ImageBeforeText`, middle-left) in the area right of the 14 px ring; without one, the classic text placement stays untouched.
- `RadioGroupTests` pin the exclusivity: selecting the second of two siblings unchecks the first. `RadioButtonImageTests` pin the icon placement, the text shift and the invalidation on image change.
- **Focus checks**: receiving focus other than by Tab or the mouse (an arrow key, a mnemonic, `Focus()`) checks an unchecked button; a focus gained by the mouse press itself does not double-fire (the press is detected and the click does the checking).
- Done per [docs/PRD.md](../PRD.md) §7.3 (image + text via `ContentLayout` included).

## Differences from System.Windows.Forms.RadioButton

- **The arrows walk radio buttons only** — Windows Forms moves them through every selectable sibling of the focused control; here they move from a radio button to the next radio button of its parent, and elsewhere stay the controls' own.
- **A group with nothing checked is reachable by Tab** — Windows Forms leaves it out of the tab order (every button's `TabStop` is `false`) unless the designer wrote `TabStop = true` out; here its first button stands in for the group.
- **`PerformClick()` checks the button** like a real click (gated by effective `Enabled`/`Visible`); Space checks on key-up.
- Grouping is strictly by direct parent (as in WinForms); with `AutoCheck` off a button is left out of the group's automatic unchecking, as in WinForms.
- **`FlatAppearance` is flat properties** (`FlatBorderColor`, …), as on [`Button`](button.md); imported code keeps `FlatAppearance` through the `Hawkynt.NativeForms.WinForms` package.
