# HScrollBar / VScrollBar

> Owner-drawn standalone scrollbars: themed arrows with press-and-hold autorepeat, a thumb sized proportionally to `LargeChange` over the range, channel-click paging and thumb-drag scrubbing — with the Win32 value-range semantics.

![HScrollBar / VScrollBar in the NativeForms demo](../screenshots/02-input.png)

`Hawkynt.NativeForms.HScrollBar` / `VScrollBar` (base: `ScrollBar`) · strategy: **owner-drawn** · peer: `ICanvasPeer`

## Usage

```csharp
var bar = new VScrollBar { Bounds = new(300, 20, 16, 132), Maximum = 99, LargeChange = 20 };
bar.Scroll += (_, e) => Console.WriteLine($"{e.Type}: {e.NewValue}"); // user gestures only
bar.ValueChanged += (_, _) => Console.WriteLine(bar.Value);          // every change
form.Controls.Add(bar);
```

## API

`HScrollBar` and `VScrollBar` only fix the axis; every member lives on the abstract `ScrollBar` base.

### Properties

| Name | Type | Default | Description |
|---|---|---|---|
| `Size` | `Size` | `VScrollBar` 17×80, `HScrollBar` 80×17 | The Windows Forms `DefaultSize`; a docked bar keeps its 17 px thickness. |
| `LargeChange` | `int` | `10` | The page a channel click scrolls by; also the thumb's share of the range. Coerced to at least 1; changing it re-clamps `Value`. |
| `Maximum` | `int` | `100` | The value at the end of the track. Lowering it below `Minimum` pulls `Minimum` down; `Value` is re-clamped. |
| `Minimum` | `int` | `0` | The value at the start of the track. Raising it above `Maximum` pulls `Maximum` up; `Value` is re-clamped. |
| `SmallChange` | `int` | `1` | The step an arrow click (and each autorepeat tick) scrolls by. Coerced to at least 1; assigning the current value does nothing (a native bar is not redrawn). |
| `Value` | `int` | `0` | The current scroll position, clamped to [`Minimum`, `Maximum − LargeChange + 1`]. |

### Events

| Name | Description |
|---|---|
| `Scroll` | Raised for **user gestures only**, carrying a `ScrollEventArgs` with the gesture `Type` (`SmallDecrement`/`SmallIncrement` for arrows, `LargeDecrement`/`LargeIncrement` for channel pages, `ThumbTrack` per drag step, `EndScroll` on release), the `OldValue` and `NewValue` and the `ScrollOrientation` (`HorizontalScroll` for an `HScrollBar`, `VerticalScroll` for a `VScrollBar`). |
| `ValueChanged` | Raised for **every** value change, by user gesture or assignment. |

A subclass calls the protected `UpdateScrollInfo()` to hand the range and position to the bar again and repaint it.

`Focus()` gives a bar the focus, and Tab passes it by unless `TabStop` is set, as in Windows Forms. The arrows, Page Up,
Page Down, Home and End then scroll it. The native bars of GTK and macOS take no focus.

Inherits the common members of [`Control`](control.md), plus the owner-drawn surface of `OwnerDrawnControl` (`Invalidate`, `Focus`).

## Native widget promotion

| Name | Type | Default | Description |
|---|---|---|---|
| `IsNativeWidget` | `bool` (get) | — | Whether the control is currently backed by a real platform scroll bar. |
| `UseNativeWidget` | `bool?` | `null` | Overrides [`Application.PreferNativeWidgets`](application.md) for this control. |

Nothing gates it: everything this control models — the range, the page, the step, and which gesture moved
the thumb — is carried by both platforms' scroll bars.

**The anatomy becomes the platform's.** GTK 3 has no stepper arrows at all and warps the thumb to a primary
click in the trough, so a promoted bar looks and responds like the desktop's own rather than like the
owner-drawn one. `Value`, `Scroll` and `ValueChanged` are unaffected, including the `ScrollEventType` the
gesture carries.

`UseNativeWidget` itself is read at realization only — a form that is already
showing should not change its rendering out from under the user. See [PRD §12](../PRD.md#12-native-peer-promotion-opt-into-real-widgets-where-the-platform-has-one).

## Notes

- **Win32 range semantics**: like its namesake, the highest value the user can scroll to is `Maximum − LargeChange + 1`, not `Maximum` — `Value` assignments clamp to that scrollable range too. With the defaults (`Maximum` 100, `LargeChange` 10) the reachable maximum is 91.
- **Scroll vs ValueChanged**: `Scroll` describes the gesture (it fires `EndScroll` even though the value did not move); `ValueChanged` reports the state. A programmatic `Value = 30` raises `ValueChanged` and no `Scroll`. Both fire only when the clamped value actually moved (except `EndScroll`), and the `Scroll` args allocate nothing when nobody listens.
- **Thumb**: sized `track × LargeChange / (Maximum − Minimum)` pixels — the visible-page share of the range. Dragging scrubs with one `ThumbTrack` per position change; release raises `EndScroll`.
- **Arrows**: a press steps once by `SmallChange` and arms an autorepeat (500 ms initial delay, then every 50 ms via the shared `AutoRepeat` engine); release or leaving the control stops it.
- Geometry and painting live in the internal `ScrollBarRenderer`, shared with future scrolling hosts; colors come from the platform `ITheme`.
- `ScrollBarTests` pin the defaults, the `Maximum − LargeChange + 1` clamp, the proportional thumb, arrow autorepeat timing, channel paging, drag scrubbing with `EndScroll`, the horizontal layout and the programmatic-`Value` event split.
- Done per [docs/PRD.md](../PRD.md) §7.5; unifying this renderer with the `Panel.AutoScroll` one is a tracked follow-up there.

## Differences from System.Windows.Forms.ScrollBar

- **`Scroll` steers the value after the fact.** As in WinForms a handler can rewrite `e.NewValue` (snap it, or veto with `e.OldValue`) and the bar takes it, clamped, on the owner-drawn and the native path; but WinForms raises `Scroll` *before* committing, here `Value` already reads the gesture's value inside the handler, and `ValueChanged` fires once with the final value (not at all when the handler restored the old one).
- The Win32 range semantics (`Maximum − LargeChange + 1`) and the `Scroll`-vs-`ValueChanged` split match WinForms.
