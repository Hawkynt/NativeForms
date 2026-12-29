# GroupBox

> An owner-drawn container that frames its children with a themed border and paints its `Text` as a caption over the top-left of that frame, optionally preceded by a small icon.

![GroupBox in the NativeForms demo](../screenshots/01-basics.png)

`Hawkynt.NativeForms.GroupBox` · strategy: **owner-drawn** · peer: `ICanvasPeer`

## Usage

```csharp
var group = new GroupBox { Text = "Settings", Bounds = new(10, 10, 200, 120) };
group.Controls.Add(new CheckBox { Text = "Enable", Bounds = new(12, 28, 160, 20) });
form.Controls.Add(group);
```

## API

### Properties

| Name | Type | Default | Description |
|---|---|---|---|
| `AutoSize` | `bool` | `false` | Fits the group box to its children plus its frame lines, its caption band and its `Padding`, the same rules as [`Panel.AutoSize`](panel.md). `AutoSizeChanged` reports a change |
| `AutoSizeMode` | `AutoSizeMode` | `GrowOnly` | `GrowOnly` grows to fit and never shrinks; `GrowAndShrink` fits exactly |
| `ChildSpacing` | `ContainerSpacing` | `None` | With `WindowsForms`, children without an assigned `Margin` have the one of Windows Forms (it counts for `AutoSize`), the frame line lies within the `Padding`, a box without a `Text` keeps the height of a text line above them, and `AutoSize` leaves the caption's height free below the children; otherwise the frame takes a pixel beside the padding and the box ends at its children. A derived class overrides `DefaultChildSpacing` |
| `ChildOrder` | `ContainerChildOrder` | `LastOnTop` | As on [`Panel`](panel.md): how the children stack, and whether a filling one docks last or at its turn as in Windows Forms. By default the last child is on top, but on Windows the first one, unlike GTK and macOS (#1174) |
| `FlatStyle` | `FlatStyle` | `Standard` | `Standard` and `System` take the platform's frame where the backend offers one (see below); `Flat` and `Popup` always paint the toolkit's single-line frame in the theme's colours. Changing it on a live control swaps the peer, keeping the children. |
| `Image` | `IImage?` | `null` | An optional icon rendered with the caption in the frame gap; `TextImageRelation` places it before or after the text. Changing it invalidates the control. |
| `TextImageRelation` | `TextImageRelation` | `ImageBeforeText` | Where the `Image` sits relative to the caption; `TextBeforeImage` puts the icon after the text. The header is one horizontal strip, so the before/after values are the meaningful ones. |

The caption itself is the inherited `Text` property. An `&` marks the letter after it as the mnemonic (`&&` shows an
ampersand): Alt with the letter, or the letter alone while a control has the focus that takes no characters, focuses the
first tab stop inside the group, nested containers included, as in Windows Forms. A group with no tab stop inside takes the
letter and leaves the focus where it is. The painted frame underlines the letter, Windows and GTK as their settings say,
macOS shows it plain.

Inherits the common members of [`Control`](control.md), plus the owner-drawn surface of `OwnerDrawnControl` (`Invalidate`, `Focus`).

## Native widget promotion

| Name | Type | Default | Description |
|---|---|---|---|
| `IsNativeWidget` | `bool` (get) | — | Whether the control is currently backed by a real platform frame. |
| `UseNativeWidget` | `bool?` | `null` | Overrides [`Application.PreferNativeWidgets`](application.md) for this control. |

Promotion happens only when the caption is text and `FlatStyle` is `Standard` or `System`. An `Image`
beside the caption is the one thing neither a `BS_GROUPBOX` button nor a `GtkFrame` renders, so a frame
with one stays owner-drawn; `Flat` and `Popup` ask for the painted frame by name.

**The children are unaffected.** The peer is a plain container carrying this control's own coordinate
system, with the real frame widget behind everything else, filling it — so a child at `(12, 34)` lands in
the same place on both rendering paths. `DisplayRectangle` still reserves the caption strip.

**Setting or clearing `Image`, or changing `FlatStyle` across the gate, on a live control swaps the peer**, keeping the children and the rest of the
state. Keyboard focus survives the swap — the promotion is state-transparent.
`UseNativeWidget` itself is read at realization only — a form that is already
showing should not change its rendering out from under the user. See [PRD §12](../PRD.md#12-native-peer-promotion-opt-into-real-widgets-where-the-platform-has-one).

## Notes

- **Default size.** A new group box is 200×100, the Windows Forms `DefaultSize`.
- Painted with the platform `ITheme` (`ControlBackground`, `Border`, `ControlText`, `DefaultFont`), so it matches the host desktop; testable headlessly through the test backend's recording canvas.
- The frame's top edge runs through the caption strip's vertical middle; a gap is punched into the top border and icon + caption painted over it, fieldset-style through the shared image + text content layout. The gap widens to fit both; an `Image` without a caption still punches it, and with neither only the frame is drawn.
- It takes no focus itself. Children are real nested children: added to `Controls` as usual, they realize as native peers inside the group's canvas peer.
- Not yet implemented (see [docs/PRD.md](../PRD.md) §7.2): child inset/layout convenience (children position against the group's top-left corner, not inside the frame).

## Differences from System.Windows.Forms.GroupBox

- **Spacing**: `Padding` starts at 0 (WinForms: 3) and the frame line takes a pixel beside it. Converted forms set
  `ChildSpacing = ContainerSpacing.WindowsForms` and a `Padding` of 3, so docked children cover the same rectangle, also
  in a box without a `Text`, where the toolkit otherwise takes only the frame line's pixel.
- **`AutoSize`** fits the content; WinForms, and `ContainerSpacing.WindowsForms`, add the caption's height once more below it.
- **`FlatStyle`**: WinForms draws `Standard`, `Flat` and `Popup` the same (themed) and hands only `System`
  to the OS. NativeForms treats `Standard` like `System` — the platform frame where the backend has one,
  the same promotion every native-capable control uses — and paints `Flat` and `Popup` itself.
