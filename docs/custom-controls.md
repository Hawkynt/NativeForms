# Custom controls

> Subclass `OwnerDrawnControl`, override `OnPaint` and the input hooks, paint exclusively through `ITheme`, call `Invalidate()` on state changes — and the control runs, looks native, and is headlessly testable on every backend.

`Hawkynt.NativeForms.OwnerDrawnControl` · strategy: **owner** · peer: `ICanvasPeer`

## Usage

A minimal interactive control — a click-to-toggle swatch:

```csharp
using System.Drawing;
using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Drawing;

public class Swatch : OwnerDrawnControl
{
    private bool _active;

    public bool Active
    {
        get => _active;
        set
        {
            if (_active == value)
                return;

            _active = value;
            this.Invalidate();
        }
    }

    protected override bool Focusable => true;

    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
            this.Active = !this.Active;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode is not Keys.Space)
            return;

        this.Active = !this.Active;
        e.Handled = true;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var theme = this.Theme;
        g.FillRectangle(_active ? theme.Accent : theme.ControlBackground, new Rectangle(0, 0, this.Width, this.Height));
        g.DrawRectangle(theme.Border, new Rectangle(0, 0, this.Width, this.Height));
        g.DrawText(this.Text, theme.DefaultFont, theme.ControlText, new Rectangle(0, 0, this.Width, this.Height), ContentAlignment.MiddleCenter);
    }
}
```

Use it like any other control: `form.Controls.Add(new Swatch { Text = "On air", Bounds = new(20, 20, 120, 28) });`.

## How it works

`OwnerDrawnControl` realizes onto a single `ICanvasPeer` — the one paintable, focusable native surface each backend provides (`Win32CanvasPeer`, `GtkCanvasPeer`). On realization it:

- swaps `Theme` from the `DefaultTheme` fallback to `Application.Theme` when the application supplies one, else to the backend's native theme (`IPlatformBackend.Theme`), and follows both as they change;
- pushes `Focusable` into the peer via `SetFocusable`;
- wires every peer event (`Paint`, `MouseDown/Up/Move/Wheel/Leave`, `KeyDown/Up/Press`, `GotFocus`/`LostFocus`) to the matching protected `On*` virtual — keys after the public `KeyDown`/`KeyUp`/`KeyPress` event, and only when no handler set `Handled`.

You never touch the peer. State changes call `Invalidate()` (or `Invalidate(Rectangle)` for a sub-region); the platform schedules a repaint and calls back into `OnPaint` with an `IGraphics` surface and a clip rectangle. `OnTextChanged` already invalidates for you.

Two contracts the base class enforces so subclasses stay lean:

- **Input is gated centrally on the effective `Enabled`.** A disabled control — or one inside a disabled ancestor — receives no mouse or key input at all (the WinForms contract), so your `OnMouse…`/`OnKey…` overrides need no `Enabled` guard of their own. Only `OnMouseLeave` still fires while disabled, so a control disabled mid-hover can clear its hot state. Click-to-focus (a press focuses a `Focusable` control before your handler runs) and the form's dialog-key preview (Tab, Enter/Escape, menu shortcuts, mnemonics — unless `IsInputKey` claims the key) are wired centrally too.
- **`PaintEventArgs` is reused.** Peers rebind one instance to each paint's surface and clip, so never cache `e` or `e.Graphics` beyond the `OnPaint` call — draw and return.

The canvas is also a **container** (`IContainerPeer`): an owner-drawn control can host real native children on top of its painted surface. That is how `Panel`, `GroupBox` and `TabPage` parent buttons and text boxes — you just add to `Controls`, the realization walk does the rest (see [architecture.md](architecture.md)).

## ContextMenuStrip and ToolTip come for free

Two component integrations are wired into the owner-drawn mouse pipeline, so a custom control gets them without writing a line:

- **Context menu.** Assign a [`ContextMenuStrip`](controls/control.md) to `Control.ContextMenuStrip` and a right-click on the control opens it at the cursor — the base class routes `MouseDown` with the right button into `menu.Show(this, e.Location)` after your own `OnMouseDown` ran.
- **Tool tips.** `ToolTip.SetToolTip(control, "…")` observes the control's canvas mouse traffic through internal mirror events (raised *after* your `OnMouseMove`/`OnMouseLeave`/`OnMouseDown`), shows a themed popup near the cursor after `InitialDelay`, and hides it on leave, press or `AutoPopDelay`.

Both integrations are owner-drawn-only today: native-widget controls (Button, TextBox …) need right-click/hover events on their peers first — tracked in [PRD.md](PRD.md).

## Shared paint primitives

Several themed visuals recur across controls, so they live in reusable helpers instead of being re-derived per control. All of them are `internal` — toolkit controls use them freely, external subclasses cannot yet (the public native-style primitive surface is an open box in [PRD.md](PRD.md) §5):

- `Drawing.GlyphRenderer` — the check glyph (`CheckBox` and grid check cells), the progress fill (`ProgressBar` and progress cells), a push-button face, sort arrows and the current-row marker. Stroke/fill only, no allocation, safe on the paint path.
- `Drawing.ContentLayout` — the shared icon+text geometry: image and text sizes are stacked per `TextImageRelation`, anchored per `ContentAlignment`, clipped to the bounds. Pure geometry (the caller measures and draws), so image placement behaves identically in `CheckBox`, `RadioButton`, `GroupBox` captions, `PictureBox` and the native button/label peers.
- **Two scrollbar renderers** — an honest wart. `Drawing.ScrollBarRenderer` speaks extent/viewport/position and paints the minimal track+thumb bars `Panel.AutoScroll` uses; `Hawkynt.NativeForms.ScrollBarRenderer` (next to the `ScrollBar` control) speaks minimum/maximum/value/largeChange and adds arrow buttons, channel paging and hit-testing. Unifying them into one implementation is an explicit debt box in [PRD.md](PRD.md) §7.5.

## Painting `ImageList` images

`ImageList` stores raw ARGB pixels backend-free; the native `IImage` for an entry is materialized lazily against a concrete backend. A realized control reaches its backend through the internal `Control.Backend` property and calls `imageList.GetImage(index, backend)` inside `OnPaint` — first use creates and caches the native bitmap, later frames are lookups. `ComboBox`, `TreeView`, `TabControl` and the tool-strip items all paint through this seam; before realization (no backend yet) controls simply skip the image.

## Worked example: CheckBox

`NativeForms.Core/Controls/CheckBox.cs` is the pattern in ~110 lines. The essentials:

- **State + invalidate + event.** `Checked` compares, stores, calls `this.Invalidate()`, then raises `CheckedChanged`. Never paint directly from a setter — invalidate and let the platform drive `OnPaint`.
- **Focus.** `protected override bool Focusable => true;` — interactive controls opt in; purely visual ones (`ProgressBar`) keep the `false` default.
- **Input.** A left-button release inside the bounds and Space on key-up both route into `OnClick`, whose override flips `Checked` before raising `Click` — which is also what makes `PerformClick()` toggle like a real click. No `Enabled` guard needed anywhere: the base class gates input centrally (see above).
- **Paint, entirely through the theme and the shared primitives:**

```csharp
protected override void OnPaint(PaintEventArgs e)
{
    var g = e.Graphics;
    var theme = this.Theme;
    g.FillRectangle(theme.ControlBackground, new Rectangle(0, 0, this.Width, this.Height));

    var boxTop = Math.Max(0, (this.Height - GlyphRenderer.CheckBoxSize) / 2);
    var box = new Rectangle(0, boxTop, GlyphRenderer.CheckBoxSize, GlyphRenderer.CheckBoxSize);
    GlyphRenderer.DrawCheckBox(g, theme, box, this.Checked);

    var content = new Rectangle(GlyphRenderer.CheckBoxSize + _TextGap, 0, this.Width - GlyphRenderer.CheckBoxSize - _TextGap, this.Height);
    var textColor = this.Enabled ? theme.ControlText : theme.DisabledText;
    // … optional Image via ContentLayout.Arrange, then …
    g.DrawText(this.Text, theme.DefaultFont, textColor, content, ContentAlignment.MiddleLeft);
}
```

## Animating state

For a hover fade, a check-mark transition or a smooth scroll, subscribe to `FrameClock.Frame`
(`Hawkynt.NativeForms.Drawing`) when something starts to move, advance the state by
`FrameEventArgs.Elapsed` — frames are not evenly spaced, so animate by time, not by frame count —
call `Invalidate` for what moved, and unsubscribe as soon as it settles. One shared ~60 fps timer
serves every subscriber and exists only while somebody is subscribed, so an app at rest wakes up for
nothing. The event is static, so unsubscribe on `Dispose` too. The `FrameClock` class documentation
has a complete hover-fade example.

## Theming rules

Paint with `ITheme`, never with hard-coded colors — that is the whole trick that makes an owner-drawn control look native.

For the standard parts, go one step further: offer them to the platform first with `g.TryDrawThemePart(part, state, bounds)`, and draw your own only when it answers `false`. It answers `false` too while `Application.Theme` holds a theme other than the backend's own: the platform part would stay in the desktop's style while your caption takes the application's colours, so the part is painted from `ITheme` instead (#425). The parts are push button, group box, text field, check box, radio, scroll-bar arrows/track/thumb/gripper/size box, tree glyph, header item, combo button, spin buttons, progress track/fill (horizontal and vertical), track-bar track and thumbs (plain and pointed), tab item and pane. On Windows the visual style the desktop runs draws them: XP, 7 or 10/11, or the classic 2000 faces when styles are off. Your painted check box is then the stock one, pixel for pixel. The shared `GlyphRenderer` helpers already do this, and size the check glyph from `ITheme.CheckBoxSize`.

```csharp
var state = (Checked ? ThemePartState.Checked : 0) | (Enabled ? 0 : ThemePartState.Disabled);
if (!g.TryDrawThemePart(ThemePart.CheckBox, state, box))
    DrawMyOwnCheckBox(g, box); // no renderer (GTK, Cocoa, headless) or an application theme
```

When the toolkit's own rendering will do, `g.Draw(theme, part, state, bounds)` makes both steps one call: the platform part where there is one, else the part painted from `ITheme` (an accent ring on the default push button, the field colour in an editable text field, the page colour behind the selected tab). The backend populates the theme from the OS (system colors and non-client metrics on Win32, `GtkStyleContext` and `gtk-font-name` on GTK); `DefaultTheme.Instance` is the neutral light fallback used headlessly and before realization. An application can replace the OS theme with its own by assigning `Application.Theme` (see [Application](controls/application.md#application-theme)); your control then paints with that one, unchanged. Use `Accent` for checkmarks/fills/focus, `ControlBackground`/`FieldBackground` for surfaces, `ControlText`/`DisabledText` for captions, `Border`/`GridLine` for outlines, `DefaultFont` for text, and `RowHeight`/`ScrollBarSize` for metrics.

## Testing headlessly

`NativeForms.Tests/Fakes/HeadlessBackend.cs` is an `IPlatformBackend` whose `Run` returns immediately and whose `HeadlessCanvasPeer` lets a test raise the native events itself; `RaisePaint()` returns a `RecordingGraphics` that logs every draw call. The pattern from `NativeForms.Tests/OwnerDrawnControlTests.cs`:

```csharp
private static HeadlessCanvasPeer Realize(OwnerDrawnControl control)
{
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(control);
    Application.Run(form, backend);            // returns immediately — no display needed
    return backend.Created.OfType<HeadlessCanvasPeer>().Single();
}

[Test]
public void CheckBox_toggles_on_click_and_raises_events()
{
    var check = new CheckBox { Text = "Enable", Bounds = new(0, 0, 120, 20) };
    var canvas = Realize(check);

    canvas.RaiseMouseUp(5, 10);
    Assert.That(check.Checked, Is.True);
}

[Test]
public void CheckBox_paints_label_text()
{
    var check = new CheckBox { Text = "Remember me", Bounds = new(0, 0, 160, 20) };
    var canvas = Realize(check);

    var g = canvas.RaisePaint();
    Assert.That(g.DrewText("Remember me"), Is.True);
}
```

Input goes in through `RaiseMouseDown/Up/Move/Wheel` (with optional button and modifier arguments), `RaiseKeyDown/Up`, `RaiseKeyPress`, `RaiseMouseLeave`, `RaiseGotFocus/LostFocus`; output comes back as `RecordingGraphics.Operations` strings (`"fill …"`, `"rect …"`, `"text …"`).

## API

`OwnerDrawnControl` (on top of [`Control`](controls/control.md)):

| Member | Kind | Description |
|---|---|---|
| `Focus()` | method | Move keyboard focus to this control |
| `Focusable` | `protected virtual bool` (default `false`) | Override to `true` so the surface takes keyboard focus |
| `Invalidate()` / `Invalidate(Rectangle)` | method | Request a repaint of the whole surface or a sub-region; safe no-ops before realization |
| `OnGotFocus/OnLostFocus(EventArgs)` | `protected virtual` | Focus transitions |
| `OnKeyDown/Up(KeyEventArgs)`, `OnKeyPress(KeyPressEventArgs)` | `protected virtual` (on `Control`) | Keyboard input while focused, after the public event left it unhandled; set `Handled` to consume |
| `OnMouseDown/Up/Move/Wheel(MouseEventArgs)`, `OnMouseLeave(EventArgs)` | `protected virtual` | Pointer input in client coordinates; `MouseEventArgs` carries the modifier keys |
| `OnPaintBackground(PaintEventArgs)` | `protected virtual` | The background: the base fills `BackColor` and paints `BackgroundImage` over the client rectangle. A `Panel` (and what derives from it: `UserControl`, `TabPage`, the layout panels) paints it and the border before `OnPaint`, and its scroll bars after, whether or not an override calls its base; `Label`, `LinkLabel`, `CheckBox`, `RadioButton`, `GroupBox` and `ListView` call it at the start of their `OnPaint`, so a subclass overrides it for a background of its own, or none; a direct `OwnerDrawnControl` subclass calls it first in its own `OnPaint` when it wants one. Pure managed painting, so every backend honours it |
| `OnPaint(PaintEventArgs)` | `protected virtual` | Draw through `e.Graphics`, clipped to `e.ClipRectangle` — drawing outside it is discarded cheaply, so painting full-width chrome on a small invalidation does not cost a full repaint |
| `WndProc(ref Message)` | `protected virtual` | The control's own input as window messages, on every backend: `WM_KEYDOWN`/`WM_KEYUP` (`WM_SYSKEY…` with Alt), `WM_CHAR`, `WM_MOUSEMOVE`, the button down/up/double-click messages and `WM_MOUSEWHEEL`, packed as the message filters see them ([backends.md](backends.md#message-filters)). They arrive after the form's dialog keys and a drag in flight, before the control's own handling, which `base.WndProc(ref m)` runs there and then; not calling it, or calling `DefWndProc(ref m)` instead, swallows the input. No other message arrives. A form or native control (`TextBox`, `Button`, …) has the same override with every window message on Win32 ([backends.md](backends.md#wndproc-on-forms-and-native-controls)) |
| `ProcessKeyMessage(ref Message)` | `protected virtual bool` | A key message `base.WndProc` hands on (`WM_KEYDOWN`, `WM_KEYUP`, `WM_CHAR` and their `WM_SYS…` forms): the base raises `KeyDown`, `KeyUp` or `KeyPress`. An override that returns `true` without its base takes the key |
| `Events` | `protected EventHandlerList` | The handlers of events a control declares itself (`add { Events.AddHandler(_key, value); }`), as in Windows Forms; made on first use and emptied on disposal. The toolkit's own events are not in it |
| `DesignMode` | `protected bool` | Always `false`: the NativeForms designer reads a control's source and does not run it |
| `Theme` | `protected ITheme` | The theme to paint with; `DefaultTheme.Instance` until realized, then `Application.Theme` or else the backend's native theme |

`IGraphics` — the immediate-mode surface passed to `OnPaint` (GDI on Win32, Cairo/Pango on GTK). Ellipses, rounded rectangles, slanted lines, polygons and curves are anti-aliased on every backend (GDI+ on Win32); rectangles and horizontal/vertical lines stay pixel-exact. The path members take a `ReadOnlySpan<Point>`, so a `stackalloc` or collection-expression point list costs no allocation; they are default interface members, so an `IGraphics` of your own draws them from its lines and rectangles without implementing them:

| Method | Description |
|---|---|
| `DrawImage(IImage, Rectangle)` | Image scaled into bounds |
| `DrawImage(IImage, Rectangle, ImageScaling, Matrix3x2)` | Image scaled into bounds, then mapped through the matrix: rotated or sheared pictures |
| `DrawLine(Color, int, int, int, int, int)` | Straight line with thickness |
| `DrawLine(…, int thickness, DashStyle)` | Straight line in a dash pattern (`Solid`, `Dash`, `Dot`, `DashDot`, `DashDotDot`; lengths in multiples of the thickness) |
| `DrawPolyline(Color, ReadOnlySpan<Point>, int = 1, DashStyle = Solid)` | Open path through the points; a dash pattern runs on around the corners |
| `DrawPolygon(Color, ReadOnlySpan<Point>, int = 1, DashStyle = Solid)` / `FillPolygon(Color, ReadOnlySpan<Point>)` | Closed outline / fill (nonzero winding; vertices are pixel corners, as for `FillRectangle`) |
| `FillPath(Color, ReadOnlySpan<Point>, ReadOnlySpan<int> figureLengths, FillMode = Alternate)` | Fills several closed figures as one shape; `Alternate` (even-odd) makes an inner figure a hole, `Winding` fills it (nonzero) |
| `FillPath(in PixelPattern, ReadOnlySpan<Point>, ReadOnlySpan<int> figureLengths, FillMode = Alternate)` | Fills the path with a picture: ARGB pixels placed by a `Matrix3x2` and repeated by a `PatternWrap` (`Tile`, `TileFlipX`, `TileFlipY`, `TileFlipXY`, `Clamp`) |
| `DrawBezier(Color, Point, Point, Point, Point, int = 1, DashStyle = Solid)` | Cubic Bezier curve from start to end through two control points |
| `DrawText(string, Font, Color, Rectangle, ContentAlignment)` | Aligned text in the native font, clipped to the rectangle on every backend |
| `DrawText(…, ContentAlignment, TextTrimming)` | As above; `TextTrimming.Ellipsis` shortens overflowing text to the longest prefix + "…" |
| `DrawText(…, TextTrimming, Matrix3x2)` | As above, laid out in the rectangle and mapped to the surface through the matrix: rotated or sheared text |
| `Ellipsize(string, Font, int)` | The string that `TextTrimming.Ellipsis` would draw in that width (same string if it fits; empty if not even "…" fits) |
| `FillEllipse(Color, Rectangle)` / `DrawEllipse(Color, Rectangle, int)` | Ellipse inscribed in bounds |
| `FillRectangle(Color, Rectangle)` / `DrawRectangle(Color, Rectangle, int)` | Solid fill / outline. The outline lies inside the rectangle at every thickness, so a frame is `(0, 0, Width, Height)`, without the `- 1` of GDI+ |
| `MeasureText(string, Font)` | Pixel size of a string, wide enough for its advances and its ink (also on `IPlatformBackend` for measuring between paints) |
| `FillGradient(Color, Color, Rectangle, GradientDirection, int radius = 0)` | Linear gradient fill, vertical or horizontal, optionally rounded; first row/column is the start colour, last the end colour |
| `DrawShadow(Rectangle, int radius, Point offset, int blur, Color)` | Soft drop shadow for a (rounded) shape, fading out over `blur` px; paint it before the shape |
| `PushClip(Rectangle)` / `PopClip()` | Clip-region stack |
| `PushClip(ReadOnlySpan<Point>, ReadOnlySpan<int> figureLengths, FillMode = Alternate)` | Clips to a path of closed figures on the same stack; with `Alternate` an inner figure is a hole (the default clips to the path's box) |
| `DrawThemePart(ThemePart, ThemePartState, Rectangle)` | Lets the platform's visual style draw a standard part; `false` when the backend has no renderer for it, so the caller draws its own |
| `TryDrawThemePart(ThemePart, ThemePartState, Rectangle)` | Extension (`ThemeParts`): `DrawThemePart` unless an application theme other than the backend's own is set, in which case `false`; the call owner-drawn controls use |
| `Draw(ITheme, ThemePart, ThemePartState, Rectangle)` | Extension (`ThemeParts`): `TryDrawThemePart`, else the toolkit's rendering of the part in the theme's colours; allocates nothing |

`DrawText` and `MeasureText` handle colour emoji on both platforms without you doing anything: GTK's
Pango draws colour glyphs natively, and on Win32 a string carrying one is diverted to Direct2D, because
GDI can only rasterize a monochrome mask per glyph and would render your `🐣` in black. The check that
decides is a single allocation-free pass over the string, so text without emoji — nearly all of it — is
unaffected, and both paths measure with whichever renderer will paint them. See
[PRD §13](../docs/PRD.md#13-colour-emoji-in-text-on-win32).

`ITheme` — colors: `WindowBackground`, `ControlBackground`, `ControlText`, `DisabledText`, `FieldBackground`, `Accent`, `SelectionBackground`, `SelectionText`, `Border`, `GridLine`, `HeaderBackground`, `HeaderText`; plus `DefaultFont` (`Font` struct), `RowHeight`, `ScrollBarSize`, `CheckBoxSize` (the platform's check/radio glyph edge at the current DPI).

`IImage` — an opaque backend-owned bitmap (`Width`, `Height`, `IDisposable`), created decoder-free from 32-bit ARGB pixels via `IPlatformBackend.CreateImage(width, height, argb)`.

`IBitmapSurface` — an off-screen `IImage` you draw on yourself: a chart rendered for export, a thumbnail, a picture composed once and blitted on every paint. `IPlatformBackend.CreateBitmapSurface(width, height, background)` creates one filled with an opaque background; draw through its `Graphics` (the same `IGraphics` a paint handler gets, in pixels from the top-left corner), hand the surface to `DrawImage` like any image, and read it back with `CopyPixels(Span<int>)` as row-major 0xAARRGGBB. Dispose it when done.

```csharp
var backend = BackendRegistry.Resolve();
using var chart = backend.CreateBitmapSurface(400, 300, Color.White);
chart.Graphics.DrawPolyline(Color.SteelBlue, points, 2);
chart.Graphics.DrawText("Sales", font, Color.Black, new Rectangle(8, 8, 200, 24));

var pixels = new int[400 * 300];
chart.CopyPixels(pixels);          // hand these to an encoder
```

| Backend | Surface |
|---|---|
| Win32 | 32 bpp top-down DIB section in a memory DC, drawn by `Win32Graphics` (GDI + GDI+) |
| GTK | Cairo ARGB32 image surface with its own `cairo_t`, drawn by `GtkGraphics` (Cairo + Pango) |
| Cocoa | `CGBitmapContextCreate` context flipped to a top-left origin, drawn by `CocoaGraphics` |
| Headless (tests) | A `RecordingGraphics` clipped to the bitmap; reads back as the background |

Decisions, the same on every backend:

- **A surface is always opaque.** It starts filled with `background`, which must have an alpha of 255 (anything else throws `ArgumentException`), and every pixel stays opaque: translucent paint is composited over what is already there, and `CopyPixels` reads every alpha as 255. There are no transparent surfaces. GDI writes alpha 0 into every DIB pixel it touches and GDI+ on a DC ignores the bitmap's alpha, so on Win32 the alpha channel cannot be trusted; promising transparency on two backends and not the third would make portable code wrong on one of them.
- **`DrawText` works on every surface**, ClearType on Win32 included, because there is always an opaque colour under the glyphs to blend with. Text is drawn by the screen's engine at the screen's scale, so it measures as `MeasureText` says.
- **Drawn as an image, a surface shows what is on it now.** Draw on it again and the next `DrawImage` shows the change; a disposed surface draws nothing.
- A non-positive or unaddressably large size throws `ArgumentOutOfRangeException`; a `CopyPixels` buffer shorter than `Width × Height` throws `ArgumentException`; `Graphics` and `CopyPixels` throw `ObjectDisposedException` after `Dispose`. `DisabledImage` is `null`.
- A backend that predates the member throws `NotSupportedException` (the default interface member).

## Notes

**Allocation rules.** No per-frame allocation on the paint path: `OnPaint` runs on every repaint, so no string building, no LINQ, no captured closures, no `new` of reference types there — `Rectangle`/`Point`/`Size`/`Font` are value types and cost nothing. Construction is budgeted too: `AllocationBudgetTests` asserts an owner-drawn control allocates under 768 bytes.

**Realization.** Like every control, state set before `Application.Run` is buffered and flushed at realization; `Invalidate()`/`Focus()` before realization are safe no-ops. Owner-drawn containers realize their children too — see [controls/control.md](controls/control.md).

**Designer.** A public control with a public parameterless constructor can appear in the visual designer's toolbox: opt the library in with `[GenerateDesignerCatalog]` and shape its members with `[DesignerCategory]`, `[DesignerDefault]`, `[DesignerDefaultEvent]` and `[DesignerBrowsable]` — see [designer.md](designer.md#custom-controls-in-the-designer).

**Theming.** A control that only touches `Theme` members inherits native looks — and will inherit dark mode when theme-change notifications land.

**Not yet implemented.** Double buffering, per-monitor DPI, light/dark change notifications, rounded rects, and a *public* native-style primitive surface (button/radio/arrow/header/scrollbar helpers) are open boxes in [PRD.md](PRD.md) §5; unifying the two internal scrollbar renderers is a debt box in §7.5; mnemonic-aware layout and item-cell adoption of `ContentLayout` are pending in §5.
