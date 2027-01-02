# ProgressBar

> An owner-drawn progress bar: a themed track filled with the accent color, either in proportion to `Value` (`Blocks`) or as an animated segment sweeping the track (`Marquee`).

![ProgressBar in the NativeForms demo](../screenshots/01-basics.png)

`Hawkynt.NativeForms.ProgressBar` · strategy: **owner-drawn** · peer: `ICanvasPeer`

## Usage

```csharp
var bar = new ProgressBar { Bounds = new(20, 20, 200, 20), Minimum = 0, Maximum = 100, Value = 40 };
form.Controls.Add(bar);

bar.PerformStep();                      // Value += Step (default 10), clamped at Maximum
bar.Style = ProgressBarStyle.Marquee;   // indeterminate sweep, timer-driven
```

## API

### Properties

| Name | Type | Default | Description |
|---|---|---|---|
| `MarqueeAnimationSpeed` | `int` | `100` | The marquee tick period in milliseconds (the WinForms default); 0 pauses the animation. Throws `ArgumentOutOfRangeException` when negative. |
| `Maximum` | `int` | `100` | The highest value the bar can represent. Lowering it below `Minimum` pulls `Minimum` down; `Value` is re-clamped. |
| `Minimum` | `int` | `0` | The lowest value the bar can represent. Raising it above `Maximum` pulls `Maximum` up; `Value` is re-clamped. |
| `Orientation` | `Orientation` | `Horizontal` | The axis the bar fills along. Horizontal bars fill left to right, vertical ones bottom to top. |
| `RightToLeftLayout` | `bool` | `false` | With `RightToLeft` resolving to `Yes`, the bar fills from the right; a promoted native bar is mirrored by the platform (`WS_EX_LAYOUTRTL`, `gtk_widget_set_direction`, `userInterfaceLayoutDirection`). See [right-to-left layout](control.md#right-to-left). |
| `Step` | `int` | `10` | The amount `PerformStep` advances `Value` by. |
| `Style` | `ProgressBarStyle` | `Blocks` | How the bar presents progress. Switching to `Marquee` starts the animation timer; switching away stops it. |
| `Value` | `int` | `0` | The current progress, clamped to [`Minimum`, `Maximum`] on assignment. |

### Methods

| Name | Description |
|---|---|
| `PerformStep()` | Advances `Value` by `Step`, clamped at `Maximum`. |
| `Increment(value)` | Moves `Value` by `value` (back for a negative one), clamped into the range. |

### Events

| Name | Description |
|---|---|
| `RightToLeftLayoutChanged` | Raised after `RightToLeftLayout` changed. |
| `ValueChanged` | Raised when `Value` changes (after clamping; assignments that clamp to the current value raise nothing). |

Inherits the common members of [`Control`](control.md), plus the owner-drawn surface of `OwnerDrawnControl` (`Invalidate`, `Focus`).

## Native widget promotion

On a backend that offers one — Win32 and GTK both do — a **horizontal** bar realizes onto a real
`GtkProgressBar`, so the desktop's own trough, fill and marquee animation are used. The public surface is
identical either way; `IsNativeWidget` reports which path was taken, and `UseNativeWidget` overrides
[`Application.PreferNativeWidgets`](application.md) per control.

A **vertical** bar stays owner-drawn: GTK needs the orientation fixed at construction and Win32 needs a
distinct window style, so that case waits until the peers carry it. Turning a live bar vertical therefore
**swaps the peer back to the canvas** (and turning it horizontal again promotes it, re-seeded with the
current `Value`) rather than leaving a horizontal widget drawn sideways. `MarqueeAnimationSpeed` still drives
the animation on both paths — the same timer either advances our phase or pulses the widget. See
[PRD §12](../PRD.md#12-native-peer-promotion-opt-into-real-widgets-where-the-platform-has-one).

## Notes

- **Default size.** A new progress bar is 100×23, the Windows Forms `DefaultSize`.
- Painted with the platform `ITheme` (`FieldBackground` track, `Accent` fill, `Border` outline), so it matches the host desktop; testable headlessly through the test backend's recording canvas.
- The fill is inset 1 px on every side; in `Blocks` its length is the track scaled by `(Value − Minimum) / (Maximum − Minimum)`.
- **Marquee**: an accent segment a quarter of the track long slides in from before the track and out past its end, then wraps — driven by a [`Timer`](timer.md) ticking every `MarqueeAnimationSpeed` ms. Each tick advances an integer phase and invalidates; nothing on the tick or paint path allocates (pinned by an allocation test). The timer starts on realization or style switch and stops when the style leaves `Marquee`, the speed drops to 0 or the control unrealizes.
- Purely visual — it takes no focus and handles no input.
- `ProgressBarTests` pin the defaults, `PerformStep` clamping, the bottom-up vertical fill, marquee timer start/stop, segment movement per tick, the zero-speed pause and the vertical sweep; `RadioGroupTests` pin the value clamping and proportional fill.
- Done per [docs/PRD.md](../PRD.md) §7.5; no open items.

## Differences from System.Windows.Forms.ProgressBar

- **`ValueChanged` and `Orientation` are NativeForms additions** — WinForms has neither (vertical bars there need a style hack).
- `ProgressBarStyle` offers `Blocks` and `Marquee` only; there is no `Continuous` (on modern themed Windows, `Blocks` renders continuously anyway).
- No `Increment(int)` — use `PerformStep` or assign `Value`.
