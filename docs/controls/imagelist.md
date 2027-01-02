# ImageList

> Backend-independent icon storage shared by list, tree, combo and toolbar controls: images are added as raw 32-bit ARGB pixels long before any backend exists and are materialized into native bitmaps lazily, the first time a realized control paints them.

![ImageList in the NativeForms demo](../screenshots/03-lists.png)

`Hawkynt.NativeForms.ImageList` · not a control — a `sealed class : Component` holding pixel data, so a form's `components` container can own and dispose it

## Usage

```csharp
var icons = new ImageList(16);            // 16×16; or new ImageList(new Size(w, h)), or new ImageList() for the 16×16 default
int document = icons.Add(documentPixels); // int[256] of row-major ARGB — no backend needed yet
int modified = icons.AddBadged(document, dotPixels, 6, 6); // bottom-right badge overlay

listView.SmallImageList = icons;          // controls materialize entries on first paint
```

## API

### Constructors

| Signature | Description |
|---|---|
| `ImageList()` | Creates a list of `DefaultImageSize` (16 × 16) images, as Windows Forms does. |
| `ImageList(IContainer container)` | Creates a 16 × 16 list and adds it to `container`, which disposes it with itself — what the Windows Forms designer writes (`new ImageList(this.components)`). Throws `ArgumentNullException` for `null`. |
| `ImageList(Size imageSize)` | Creates a list whose images are all `imageSize` pixels. Throws `ArgumentOutOfRangeException` when a dimension is ≤ 0. |
| `ImageList(int edgeLength)` | Creates a list of square `edgeLength`-pixel images. |

### Properties

| Name | Type | Description |
|---|---|---|
| `ColorDepth` | `ColorDepth` | The depth entries are realized in. `Depth32Bit` (default) keeps colour and alpha; below that alpha becomes a mask (under half is transparent), `Depth16Bit` keeps 5 bits per channel, `Depth8Bit` snaps to the six-level colour cube, `Depth4Bit` to the 16 standard colours. The stored pixels stay as added. |
| `Count` | `int` (read-only) | The number of images stored. |
| `Images` | `ImageList.ImageCollection` (read-only) | The entries as WinForms' `ImageList.Images`; see below. Created on first access. |
| `HasVariants` | `bool` (read-only) | Whether any entry carries per-DPI variants. |
| `Container` | `IContainer?` (read-only) | The container that owns and disposes the list (from `Component`). |
| `DefaultImageSize` | `Size` (static) | 16 × 16, the size of a list created without one. |
| `ImageSize` | `Size` | The pixel size every image in this list has. Set it before adding images; changing it later resamples the stored entries (nearest neighbour) and drops what was realized. Throws `ArgumentOutOfRangeException` when a dimension is ≤ 0. |
| `Tag` | `object?` | Arbitrary caller data (from `Component`); the toolkit never reads it. |
| `TransparentColor` | `Color` | An opaque pixel of exactly this colour is realized fully transparent, as WinForms masks a bitmap with it. Applies to entries already in the list too; the stored pixels stay as added. `Color.Transparent` (the default) keys nothing. |
| `Tint` | `Color?` | The colour template images are painted in at rest; `null` (default) = the theme's text colour. |
| `TintCacheCapacity` | `int` | How many tinted images are kept (default 64); the oldest is dropped first. |

### Methods

| Name | Description |
|---|---|
| `Add(ReadOnlySpan<int> argb)` | Adds an image from row-major 32-bit ARGB pixels and returns its index. Throws `ArgumentException` when the pixel count is not `ImageSize.Width * ImageSize.Height`. |
| `AddBadged(int baseIndex, ReadOnlySpan<int> badgeArgb, int badgeWidth, int badgeHeight, ContentAlignment corner = BottomRight)` | Adds a **copy** of the base image with a badge composed onto it (status overlays like "modified" or "locked") and returns the new entry's index; the base entry stays untouched. Throws `ArgumentOutOfRangeException` for a bad index or a badge that is empty or larger than `ImageSize`, `ArgumentException` for a pixel-count mismatch. |
| `AddIco(ReadOnlySpan<byte> ico)` | Decodes the ICO entry closest to `ImageSize` and adds it, resampled the same way, returning its index. |
| `AddPng(ReadOnlySpan<byte> png)` | Decodes a PNG (any colour type and bit depth, interlaced or not, `tRNS` transparency included) and adds it, returning its index; a size other than `ImageSize` is nearest-neighbor-resampled to fit. Throws `FormatException` on malformed data. |
| `AddPng(string key, ReadOnlySpan<byte> png, double scale)` | Adds one resolution of the image under `key`: scale 1 is the `ImageSize` original, 1.25/1.5/2 the variants. The first call for a key creates the entry; later calls add variants. Returns the entry's index. |
| `AddVariant(int index, ReadOnlySpan<int> argb, int width, int height, double scale)` | Adds (or replaces) the variant of an entry at `scale`; pixels of another size are resampled to `ImageSize × scale`. |
| `AddRange(ImageList images)` | Appends a copy of every entry of another list in order, with its key, template flag and variants; pixels of another `ImageSize` are resampled. Adding a list to itself copies the entries it had. The import writes `a.ImageStream = b.ImageStream` as `a.Clear(); a.AddRange(b);`. |
| `SetKeyName(int index, string? name)` | Names an entry so `IndexOfKey` and a control's `ImageKey` find it, as WinForms' `Images.SetKeyName`; a later name replaces an earlier one. Throws `ArgumentOutOfRangeException` for an index out of range. |
| `Draw(IGraphics g, Point pt, int index)` / `Draw(g, int x, int y, int index)` / `Draw(g, int x, int y, int width, int height, int index)` | Paints an entry at a point in `ImageSize`, or into a rectangle, as WinForms: the variant that suits the size, a template in the theme's text colour. Throws `ArgumentOutOfRangeException` for an index out of range, `InvalidOperationException` when no backend is running or registered. Converted GDI+ drawing code passes its `Graphics`' `Surface`. |
| `GetScales(int index)` | The scales stored for an entry, 1 first. |
| `IsTemplate(int index)` / `SetTemplate(int index, bool isTemplate = true)` | Reads or sets whether an entry is a template image (alpha mask painted in the state's colour). |
| `Clear()` | Removes all images and disposes any realized native bitmaps. |
| `Dispose()` | Disposes all realized native bitmaps, detaches the list from its `Container` and raises `Disposed` (once, as every `Component`); the pixel data stays usable, so the list can re-materialize later. |

### Images

`ImageList.ImageCollection`, WinForms' `ImageList.ImageCollection` over the same entries, keys matched without
case: `Add(IImage)`, `Add(string key, IImage)`, `Add(IImage, Color transparentColor)` (that colour made
transparent in this image only; returns the index), `AddRange(params IImage[])`, `AddStrip(IImage)` (tiles side by
side at `ImageSize`; returns the first index), `this[int]` (a new image the caller owns; assigning replaces the
entry's pixels and keeps its key), `this[string]` (`null` for an unknown key), `Count`, `Empty`, `IsReadOnly`,
`Keys` (a copy, `""` for an unnamed entry), `IndexOfKey`, `ContainsKey`, `RemoveAt`, `RemoveByKey` (an unknown key
does nothing), `SetKeyName`, `Clear` and enumeration. An `AnimatedImage` is added as an animated entry and read
back as itself. Removing or replacing an entry raises `FrameChanged`, so the controls drawing from the list repaint.

## Notes

- **Pre-realization storage**: `Add` works with no backend present — typically while a form is still being constructed — because only raw pixels are stored. The native `IImage` for an entry is created against the running backend on first use (internal `GetImage`) and cached per index; a backend swap (possible only in tests) drops the foreign cache and rebuilds.
- **AddBadged blending**: a straight-alpha Porter-Duff "over" in integer math — opaque badge pixels overwrite, fully transparent ones preserve the base, semi-transparent ones mix (e.g. 50 % red over opaque blue yields `FF80007F`). `corner` anchors the badge at one of the nine `ContentAlignment` points, bottom-right by default.
- **Per-DPI variants**: a control asks for the size it draws at, and the list hands over the variant whose width is closest — an exact match is drawn unscaled, a tie goes to the larger one. Controls that draw at `ImageSize` (tabs, the navigation rail, dock captions, accordion panes) draw at `ImageSize × display scale` once the list carries variants, so a 16-pixel list with a 24-pixel variant is crisp at 150 %. A list without variants keeps drawing at `ImageSize`.

  ```csharp
  var icons = new ImageList(16);
  icons.AddPng("save", save16Png, 1);
  icons.AddPng("save", save24Png, 1.5);
  icons.AddPng("save", save32Png, 2);
  ```
- **Template images**: `icons.SetTemplate(index)` turns an entry into an alpha mask. It is filled with `Tint` (or the theme's text colour) at rest, `SelectionText` on a selected row, hovered menu item or pressed button, and `DisabledText` when the item or control is disabled. Tinted bitmaps are cached per (index, colour, size) up to `TintCacheCapacity`; a theme change drops them, so a live light/dark switch repaints in the new colours, and a warm cache repaints without allocating. Animated entries are never tinted.
- **Native peers**: no native widget takes an `ImageList` today (the list-like controls are owner-drawn), so variants reach the screen only through owner-drawn painting.
- `Dispose` differs from `Clear`: `Clear` drops the pixels too, `Dispose` only the native bitmaps.
- `ImageListTests` pin the backend-free adds, the WinForms constructors (16 × 16, owned by a container that disposes it), setting and changing `ImageSize`, the size validation, lazy materialization with per-index caching, the backend-swap rebuild and pixels-survive-dispose; `ImageListBadgeTests` pin the overwrite/preserve/blend cases, all corner anchors, base immutability and the argument validation.
- Consumed via `ImageList` + `ImageIndex` pairs across the toolkit — [`ListView`](listview.md), [`TreeView`](treeview.md), [`ComboBox`](combobox.md), [`TabControl`](tabcontrol.md) and the strips.

## Differences from System.Windows.Forms.ImageList

- **No `Handle`, `HandleCreated` or `RecreateHandle`**: there is no Win32 image list (HIMAGELIST); the list keeps its images and draws them through the backend.
- **Changing `ImageSize` after adding images keeps them.** Windows Forms keeps its entries only until the list is first drawn and loses them after; NativeForms always resamples the stored entries to the new size. Per-DPI variants keep their own pixels. Code that sets `ImageSize` first, as designer code does, behaves the same.
- **`Images` takes and hands out `IImage`s, not GDI+ bitmaps.** An image is copied in from its pixels (`IImage.TryCopyPixels`), so one without pixels is refused; reading an entry makes a new image of the running backend (none running or registered throws). Resampling to `ImageSize` is nearest-neighbour where WinForms filters. `Contains`, `IndexOf` and `Remove` of an image throw `NotSupportedException`, as in WinForms.
- **No `ImageStream`.** The importer reads a `.resx` `ImageListStreamer` into one PNG per image and an `AddPng(key, …)` call each (`docs/designer.md`, Imported resources); in code the stream is the list itself. There is no `ImageListStreamer`: the designer's `(ImageListStreamer)` cast goes with the assignment, and a streamer's `Dispose` has nothing to free.
- **`ColorDepth` and `TransparentColor` act when an entry is realized**, not when it is stored, so changing them later is not lossy. `Depth8Bit` uses the six-level colour cube rather than the Windows halftone palette, and `TransparentColor` keys icons added with `AddIco` too (WinForms keys only bitmaps). Animated entries are left as they are.
- `AddBadged` (compose a status badge onto a copy of an entry) is a NativeForms extension.
