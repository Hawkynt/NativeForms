# Images, animation and custom cursors

NativeForms carries its own small, pure-managed image pipeline — no native codec, no imaging library —
so pictures and icons ship as ordinary bytes and still work under NativeAOT.

## Supported image formats

`Hawkynt.NativeForms.Drawing.ImageDecoder.Decode(ReadOnlySpan<byte>)` sniffs the format from the
leading bytes and returns a `DecodedImage` (one frame for the stills, several for the animated ones):

| Format | Support |
|---|---|
| **PNG** | Every colour type (grayscale, grayscale+alpha, RGB, RGBA, palette) at every bit depth the specification allows (1/2/4/8/16), plain or Adam7-interlaced, all five scanline filters. `tRNS` in full: palette alpha (entries past the chunk stay opaque) and the grey/RGB colour key, compared against the raw samples (16-bit at full precision). Output is 8 bits per channel: 16-bit samples are rounded, 1/2/4-bit grey is stretched to 0-255. `gAMA`, `sBIT` and the other colour chunks are skipped; samples come back as stored, as libpng returns them without gamma handling. Checked pixel-for-pixel against libpng on PngSuite. |
| **BMP** | OS/2 `BITMAPCOREHEADER`, `BITMAPINFOHEADER` and the V2–V5 headers. 1, 4 and 8 bpp palettes (`biClrUsed = 0` means 2^bpp entries); 16 bpp (5-5-5 under `BI_RGB`, any masks under `BI_BITFIELDS`); 24 bpp; 32 bpp (opaque under `BI_RGB`, bit fields with an optional alpha mask). `BI_RLE8` and `BI_RLE4`, whose skipped pixels are transparent, as GDI leaves them. Bottom-up or top-down. Embedded JPEG/PNG (`BI_JPEG`/`BI_PNG`) is rejected; malformed or truncated input throws `FormatException`. |
| **JPEG** | Baseline and progressive DCT at 8-bit precision, grayscale or three components, any sampling factors (4:4:4, 4:2:2, 4:2:0, …), restart intervals, and Adobe's untransformed-RGB flag. Chroma is upsampled by sample replication. (Arithmetic coding, the lossless and hierarchical modes, 12-bit samples and four-component CMYK/YCCK are refused by name rather than approximated.) |
| **PCX** | RLE, 8-bit indexed (VGA trailer palette) or 24-bit (three 8-bit planes). |
| **GIF** (87a/89a) | LZW image data composited onto the logical screen, per-frame delay, disposal and transparency, and the NETSCAPE loop count → a multi-frame animation. |
| **ICO** | Directory of embedded PNG or classic `BI_RGB` bitmap entries (32-bit BGRA, or 1/4/8/16/24-bit pixels + 1-bit AND mask); the best-fit size is chosen. |
| **CUR** | An ICO with directory type 2; the hotspot is read from the entry. |
| **ANI** | RIFF/ACON: the `fram` list of ICO/CUR frames with the `anih` rate and optional `rate`/`seq` chunks; loops forever. |

Every decoder produces row-major **0xAARRGGBB** pixels (straight alpha). The encoders live only in the
test project, so the shipped library carries a decoder alone.

To get pixels *out* of something you drew, paint it on an off-screen surface
(`IPlatformBackend.CreateBitmapSurface`, see
[custom-controls.md](custom-controls.md#api)) and read it back with `CopyPixels`: the same
row-major 0xAARRGGBB layout, every pixel opaque. Since the library ships no encoder, writing a PNG
from those pixels is up to the application's own encoder.

`ImageList.AddPng` / `ImageList.AddIco` are conveniences that decode and store (nearest-neighbor
resampled to the list's `ImageSize`).

## Animated images

Wrap a decoded image in an `AnimatedImage` and hand it to a control that shows one:

```csharp
var image = AnimatedImage.Decode(File.ReadAllBytes("spinner.gif"));
pictureBox.AnimatedImage = image;   // still or animated
```

- **Which frame shows is a pure function of elapsed time** (taken modulo one loop), not of a tick
  counter — so an animation stays in sync whether or not it has been on screen. A control that was
  hidden and comes back paints the exact frame it *would* have shown had it never been hidden.
- One shared **animation clock** (a single `Timer`) repaints only the *visible* animated controls as
  their frame advances; hidden ones neither tick nor repaint.
- **Loop mode** is `AnimatedImage.LoopCount`: `0` loops forever, `1` plays once (no loop), `N` plays
  `N` times and then holds the last frame. It defaults to what the format declared.
- **Disabling** the hosting control **freezes** the animation on its current frame and paints it
  **grayscale**; re-enabling **resumes exactly where it stopped** (the paused span is excluded from the
  clock — distinct from hiding, which keeps the virtual clock running).

## System icons

`Hawkynt.NativeForms.Drawing.SystemIcons` offers the platform's standard icons as `System.Drawing.SystemIcons` does:
`Application`, `Error`, `Question`, `Warning`, `Information`, `WinLogo`, `Shield`, and the older names `Asterisk`
(Information), `Exclamation` (Warning) and `Hand` (Error). Each is an `IImage` of 32 × 32 pixels, loaded once per
backend and shared, so do not dispose it.

| Backend | Source |
|---|---|
| Win32 | `LoadIconW` with the `IDI_*` stock icon, drawn with `DrawIconEx` |
| GTK | the default icon theme by freedesktop name (`dialog-error`, `dialog-warning`, `dialog-information`, `dialog-question`, `application-x-executable`, `start-here`, `security-high`, with fallbacks) |
| Cocoa | the application icon, `NSComputer`, and `-[NSWorkspace iconForFileType:]` with the alert type codes `'stop'`, `'caut'`, `'note'`, `'ques'`, `'lock'` |

A backend that has no such icon (`IPlatformBackend.GetSystemIcon` answers `null`) gets a glyph in the colours of the
owner-drawn message box. An icon is read back by drawing it once over black and once over white, which recovers
each pixel's coverage, so masked and alpha icons both keep their transparent edge. The import maps
`System.Drawing.SystemIcons` onto this class.

## File icons

`IImage.ExtractAssociatedIcon(filePath)` is `System.Drawing.Icon.ExtractAssociatedIcon`: the icon the platform shows
for the file, 32 × 32 pixels — a program's own icon, otherwise its file type's. It throws for a null or empty path
and `FileNotFoundException` for a missing file, and answers `null` when the platform has no icon. Win32 calls
`ExtractAssociatedIconW` as Windows Forms does; GTK looks GIO's `standard::icon` (the content type's themed icon)
up in the icon theme, `text-x-generic` when the theme has none of its names; Cocoa asks
`-[NSWorkspace iconForFile:]`. The import maps `Icon.ExtractAssociatedIcon` onto it.

## Custom cursors from a `.cur` / `.ani` file

`Cursor.FromBytes` turns image bytes into a custom bitmap pointer and honours a `.cur`'s hotspot; assign
it to any control's ambient `Cursor`:

```csharp
using Hawkynt.NativeForms;

// A .cur — its hotspot (the pixel the click aligns to) is read from the file:
control.Cursor = Cursor.FromBytes(File.ReadAllBytes("pointer.cur"));

// An animated .ani uses its first frame; an .ico or any still image pins the hotspot top-left:
form.Cursor = Cursor.FromBytes(File.ReadAllBytes("wait.ani"));
```

`Cursor.FromImage(int[] argb, width, height, hotspotX, hotspotY)` builds one straight from raw pixels
(no file), for a procedurally-drawn pointer.

The backend realizes it natively — `gdk_cursor_new_from_pixbuf` on GTK, `CreateIconIndirect` (with a
zero `fIcon` and the hotspot) on Win32 — so the pointer changes for real while it is over the control.
A cursor is pixel art: on a GTK window with a scale factor of 2 it is built from a surface of twice
its pixels, nearest-neighbour, at a device scale of 2 (`gdk_cursor_new_from_surface`), so it keeps its
size and hotspot and stays sharp; on macOS the `NSImage` carries a doubled representation for Retina.
Animated-cursor frames are not driven by the OS here; the `.ani`'s first frame is used as a still
pointer.
