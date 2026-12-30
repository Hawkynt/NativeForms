# PictureBox

> An owner-drawn image surface: one `IImage` — set directly or loaded from a path or URL — fitted per `SizeMode` (top-left at native size, stretched, centered, aspect-fit zoomed, fit-to-width / fit-to-height, or the box sized to the image), clipped to the client area, with an optional themed border.

![PictureBox in the NativeForms demo](../screenshots/20-toolbars.png)

`Hawkynt.NativeForms.PictureBox` · strategy: **owner-drawn** · peer: `ICanvasPeer`

## Usage

```csharp
var box = new PictureBox
{
    Bounds = new(20, 20, 100, 80),
    Image = image,                      // any IImage, e.g. from ImageList.GetImage
    SizeMode = PictureBoxSizeMode.Zoom,
    BorderStyle = BorderStyle.FixedSingle,
};
form.Controls.Add(box);

// Or load it: in the background on the first paint, with placeholders and a completion event.
var photo = new PictureBox
{
    ImageLocation = "https://example.com/photo.jpg",   // or a path, or a file: URI
    InitialImage = loadingImage,
    ErrorImage = brokenImage,
    SizeMode = PictureBoxSizeMode.AutoSize,
};
photo.LoadCompleted += (_, e) => status.Text = e.Error?.Message ?? "Loaded";
```

## API

### Properties

| Name | Type | Default | Description |
|---|---|---|---|
| `BorderStyle` | `BorderStyle` | `None` | `None` or `FixedSingle` — a single line in the theme's border color. |
| `ErrorImage` | `IImage?` | `null` | Shown, centered at its own size whatever the `SizeMode`, after loading `ImageLocation` failed. `null` shows nothing. |
| `Image` | `IImage?` | `null` | The static image to display, or `null` for background (and border) only. A picture box shows pictures: a scaled image goes through the platform's smooth filter. (The icon of `MessageBox.Show(…, IImage icon)` is the exception: that box places it as an icon, pixel for pixel or enlarged by whole factors.) An `AnimatedImage` (a decoded still or animated image, itself an `IImage`) is assigned here too: when animated, the shared animation clock repaints the box as the frame advances. A hidden box is not repainted but shows the correct frame when shown again (the frame is a function of elapsed time). **Disabling** the box freezes the animation on its current frame and renders it **grayscale**; re-enabling resumes exactly where it stopped (the paused span is excluded from the clock). |
| `ImageLocation` | `string?` | `null` | A file path (relative to the working directory), a `file:` URI or an `http:`/`https:` URL. Setting it only remembers it; the box loads it on its first paint (or at once when it is on screen and `WaitOnLoad` is set), or on `Load`/`LoadAsync`. Clearing it removes an image it loaded; a new value abandons a running load. |
| `InitialImage` | `IImage?` | `null` | Shown, centered at its own size, while a background load runs. |
| `SizeMode` | `PictureBoxSizeMode` | `Normal` | How the image is fitted into the client area (see the geometries below); `AutoSize` sizes the box to the image. |
| `TransparencyGridColor1` / `TransparencyGridColor2` | `Color` | white / light grey | The two checker colours of the transparency backdrop. |
| `TransparencyGridSize` | `int` | `0` | Checker tile size in pixels of a transparency backdrop drawn behind the image, so translucent regions read against a grid instead of a flat fill. `0` keeps the plain `ControlBackground` fill; any positive value turns the checkerboard on. |
| `WaitOnLoad` | `bool` | `false` | Load `ImageLocation` synchronously instead of in the background. |

Every setter invalidates on change.

### Methods

| Name | Description |
|---|---|
| `Load()` / `Load(string url)` | Loads `ImageLocation` (after setting it to `url`) synchronously and shows it. Throws `InvalidOperationException` without a location, and the read, download or decode error otherwise — `ErrorImage` shows in that case. Raises no events, as in Windows Forms. |
| `LoadAsync()` / `LoadAsync(string url)` | Loads in the background: `InitialImage` shows meanwhile, `LoadProgressChanged` and `LoadCompleted` are raised on the UI thread, a failure shows `ErrorImage`. A call while a load runs does nothing. |
| `CancelAsync()` | Cancels the running background load; `LoadCompleted` reports `Cancelled` and the box keeps what it showed. |

### Events

| Name | Args | Description |
|---|---|---|
| `LoadCompleted` | `System.ComponentModel.AsyncCompletedEventArgs` | A background load finished: `Error` carries the failure, `Cancelled` a `CancelAsync`. |
| `LoadProgressChanged` | `System.ComponentModel.ProgressChangedEventArgs` | The percentage read, when the length is known up front (a file, or a download that declares `Content-Length`). |
| `SizeModeChanged` | `EventArgs` | `SizeMode` changed. |

Inherits the common members of [`Control`](control.md), plus the owner-drawn surface of `OwnerDrawnControl` (`Invalidate`, `Focus`).

## Notes

- **Default size.** A new picture box is 100×50, the Windows Forms `DefaultSize`.
- **SizeMode geometries** (client `C`, image `I`):
  - `Normal` — `I` at native size in the top-left corner, clipped if larger.
  - `StretchImage` — stretched to fill `C`, ignoring the aspect ratio.
  - `CenterImage` — native size at `((C.w − I.w)/2, (C.h − I.h)/2)`, clipped if larger.
  - `Zoom` — scaled to the largest size that fits, keeping the aspect ratio, centered; a wide image letterboxes, a tall one pillarboxes. The scale is computed with a cross product in integer math, so there are no fractions.
  - `FitToWidth` — scaled so `I.w` fills `C.w`, keeping the aspect ratio, centered vertically; the height then over- or under-fills and is clipped to `C`.
  - `FitToHeight` — scaled so `I.h` fills `C.h`, keeping the aspect ratio, centered horizontally; the width then over- or under-fills and is clipped to `C`.
  - `AutoSize` — the box takes the image's size plus 2 px for a `FixedSingle` border, through the ordinary `Size` path, and draws the image at native size inside the border. Every new image or border change resizes it again.
- **Loading** reads files with a `FileStream` and URLs with one shared `HttpClient`, and decodes through `ImageDecoder` (`AnimatedImage.Decode`), so an animated GIF loads animated. No reflection and no codec dependency. The paint path starts a pending load only through a delegate the `ImageLocation` setter stores, so the loader and its HTTP stack are referenced from `ImageLocation`/`Load`/`LoadAsync` alone and the trimmer can drop them from an application that never names a location. The decode runs on the thread pool; the outcome is handed to the UI thread through the `SynchronizationContext` the load started on, or the control's loop.
- The loading state (location, placeholders, running load) lives on one lazily created part and the events on the control's sparse event list, so a box that only shows an `Image` pays one reference for all of it.
- The image always draws inside a pushed clip of the client rectangle, so oversized `Normal`/`CenterImage` content cannot bleed over neighbors; the clip is popped before the border paints.
- The background fills with the theme's `ControlBackground`; an image whose `Width` or `Height` is 0 is treated as absent.
- A `BackgroundImage` (from [`Control`](control.md#background-image)) paints over that fill and under the image, as in WinForms.
- Purely visual — it takes no focus and handles no input.
- `PictureBoxLoadingTests` cover files, `file:` URIs, relative paths and a loopback HTTP server (progress, cancellation), the unreachable-URL and undecodable cases, `WaitOnLoad`, the placeholders and `AutoSize`.
- `PictureBoxTests` pin each geometry with exact destination rectangles (e.g. a 40×30 image in a 100×80 box centers at 30,25; a 50×25 image zooms to 0,15,100,50), the clip bracket around the draw, the `FixedSingle` frame and one invalidation per property change.
- Done per [docs/PRD.md](../PRD.md) §7.7; no open items.

## Differences from System.Windows.Forms.PictureBox

- **`PictureBoxSizeMode` ordinals differ**: `AutoSize` comes last (after `FitToWidth`/`FitToHeight`),
  so `CenterImage` = 2 and `Zoom` = 3 versus WinForms' 3 and 4. Match by name, never by persisted
  numeric value.
- `Image`, `ErrorImage` and `InitialImage` are `IImage` (the toolkit's decoder-free image seam), not
  `System.Drawing.Image`. `ErrorImage` and `InitialImage` default to `null` rather than WinForms'
  built-in broken-picture and loading bitmaps.
- While loading and after a failure `Image` reads `null`; the placeholders are not installed as the
  `Image` the way WinForms does.
- Setting `ImageLocation` on a box that is on screen with `WaitOnLoad` shows `ErrorImage` on failure
  instead of throwing from the setter; `Load()` still throws. `ImageLocation` accepts files and
  http(s) URLs only (no `ftp:`).
- The control is purely visual: no focus, no click events of its own.
