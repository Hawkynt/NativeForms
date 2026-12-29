# Timer

> A recurring timer whose `Tick` fires on the UI thread, driven by the platform message loop — the moral equivalent of `System.Windows.Forms.Timer`. Marquee progress, caret blink, tooltip delays and key autorepeat are all built on it.

![Timer in the NativeForms demo](../screenshots/01-basics.png)

`Hawkynt.NativeForms.Timer` · not a control — a `class : Component` over an `ITimerPeer` (`WM_TIMER` on Win32, `g_timeout` on GTK, a pool-thread timer handed to the loop on macOS)

## Usage

```csharp
var timer = new Timer { Interval = 250 };
timer.Tick += (_, _) => label.Text = DateTime.Now.ToString("HH:mm:ss");
timer.Start(); // == Enabled = true
```

## API

### Properties

| Name | Type | Default | Description |
|---|---|---|---|
| `Enabled` | `bool` | `false` | Whether the timer is ticking. Setting the same value again is a no-op (no peer restart). |
| `Interval` | `int` | `100` | The tick period in milliseconds. Throws `ArgumentOutOfRangeException` below 1. Setting it while the timer runs restarts the period at the new value. |
| `Tag` | `object?` | `null` | Arbitrary caller data; the toolkit never reads it (every `Component` has it). |

### Methods

| Name | Description |
|---|---|
| `Dispose()` | Stops the timer and releases the native timer source. |
| `Start()` | Identical to `Enabled = true`. |
| `Stop()` | Identical to `Enabled = false`. |

### Events

| Name | Description |
|---|---|
| `Tick` | Raised on the UI thread every `Interval` milliseconds while `Enabled`. Sender is the timer, args is `EventArgs.Empty` — the forwarding path allocates nothing. |
| `OnTick(EventArgs)` | Protected virtual: raises `Tick`. A derived timer overrides it; `Enabled` is virtual too, and `Start` and `Stop` set it. |

## Notes

- **Pending arm**: the native timer source comes from the backend the application runs on, so a timer enabled before `Application.Run` has started cannot tick yet — it registers as *pending*, and `Application.Run` arms every pending enabled timer right before the loop starts pumping. Starting a timer in a form's constructor therefore just works; no touch after `Run` is needed.
- **Interval restart**: assigning `Interval` while enabled re-starts the peer at the new period immediately; while stopped it only stores the value and creates nothing.
- The native peer is created once on first arm and reused across `Start`/`Stop` cycles; `Dispose` unhooks and releases it.
- **A busy loop**: while the UI thread is busy at most one tick of a timer waits, and the ones missed are not made up for. On Win32 and macOS a waiting key or mouse button goes before the tick, so a `Tick` that moves the focus does not redirect a key pressed before it; GTK takes ticks and input in turn.
- `TimerTests` pin the default and validation, start/stop mirroring `Enabled`, tick forwarding, the running restart vs. the stopped no-op, idempotent enabling, peer reuse, dispose, the deferred arm through a real `Application.Run` and a zero-allocation tick path. `CocoaTimerTests` and the runtime check of `CocoaRuntimeServicesTests` pin the busy loop on macOS.
- Done per [docs/PRD.md](../PRD.md) §7.1 (fireable headless fake included for tests); no open items.
