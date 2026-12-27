# WinForms runtime API coverage

<!-- Generated from the WinForms reference assemblies, WinFormsMapping, GdiPlusMapping and the import corpus
     baselines by WinFormsMappingTests; do not edit. Regenerate with NATIVEFORMS_REGENERATE_DOCS=1. -->

What becomes of every public and protected member of `System.Windows.Forms` and of the `System.Drawing` types
WinForms code uses (#435), beyond what the designer sets ([the mapping](winforms-import.md)). The members are read
from `Microsoft.WindowsDesktop.App.Ref` 10.0.14 (`System.Windows.Forms`, `System.Windows.Forms.Primitives`,
`System.Drawing.Common`, `System.Drawing.Primitives`); an override counts for the member it overrides.

- **mapped**: converted code uses the member as it is, renamed or with a converted value, on the NativeForms
  counterpart of its type, from the compatibility package `Hawkynt.NativeForms.WinForms` or on its GDI+ shim. The
  counterpart has a member of the same kind and staticness and a fitting number of parameters; a property WinForms
  sets needs a setter, so a read-only one has a second row for its assignments;
- **rewritten**: the importer writes other code for it: a translation rule, a rewritten call, an override that
  runs from the event, or nothing where nothing is lost;
- **out of scope**: deliberately not carried over, for the reason given;
- **missing**: not carried over yet; converted code keeps it under `#if WINFORMS_ORIGINAL`. Each missing member
  belongs to a group, and each group to the issue that closes it.

*Uses* are call sites in the import corpus (`tests/import-corpus`): every name, constructor, indexer, operator,
override and interface implementation in a converted sample's sources that binds to the member, counted per sample
in its baseline (48 samples counted). A test keeps the statuses from getting worse
(`WinFormsApiCoverage.baseline`).

## Summary

| Status | Types | Members | Uses |
| --- | ---: | ---: | ---: |
| mapped | 695 | 7,273 | 114,340 |
| rewritten | 4 | 494 | 2,425 |
| out of scope | 48 | 423 | 112 |
| missing | 540 | 4,694 | 687 |
| **all** | 1,287 | 12,884 | 117,564 |

The mapped uses include 154 of members missing on their declaring type's counterpart, used through a derived type whose counterpart has them (`Control.ClientSize` on a `UserControl`).

The rewritten uses include 18 of properties that are not mapped, read to call a method a mapping row rewrites (`ToolBar.Buttons.Add`).

## Build first

Up to 50 missing members (or types), the ones the corpus uses most first.

| Member | Uses | Samples | Group | Why |
| --- | ---: | ---: | --- | --- |
| `DragEventArgs.DropImageType` | 18 | 1 | Drag and drop and the clipboard (#764) |  |
| `DropImageType` | 16 | 1 | Drag and drop and the clipboard (#764) | no `DropImageType` in NativeForms |
| `RichTextBoxStreamType` | 16 | 3 | Text editing (TextBoxBase, RichTextBox, MaskedTextBox, IME) (#766) | no `RichTextBoxStreamType` in NativeForms |
| `VisualStyles.VisualStyleElement` | 16 | 1 | Visual styles and control renderers (#763) | no `VisualStyleElement` in NativeForms |
| `DragEventArgs.Message` | 15 | 1 | Drag and drop and the clipboard (#764) |  |
| `TextBoxBase.GetFirstCharIndexFromLine(int)` | 13 | 1 | Text editing (TextBoxBase, RichTextBox, MaskedTextBox, IME) (#766) |  |
| `DragEventArgs.MessageReplacementToken` | 12 | 1 | Drag and drop and the clipboard (#764) |  |
| `MessageBoxIcon.Exclamation` | 12 | 2 | Application, input and system services (#769) |  |
| `TextBoxBase.GetPositionFromCharIndex(int)` | 12 | 1 | Text editing (TextBoxBase, RichTextBox, MaskedTextBox, IME) (#766) |  |
| `Graphics.FromHwnd(nint)` | 11 | 2 | GDI+ drawing, imaging and fonts (#768) | A window handle has no counterpart; paint in a Paint handler. |
| `RichTextBoxStreamType.RichText` | 10 | 3 | Text editing (TextBoxBase, RichTextBox, MaskedTextBox, IME) (#766) |  |
| `Icon.ToBitmap()` | 9 | 2 | GDI+ drawing, imaging and fonts (#768) | `Drawing.IImage` has no such member |
| `CommonDialog.Reset()` | 9 | 1 | Application, input and system services (#769) | NativeForms has it only on `PageSetupDialog`, `PrintDialog` |
| `KeyEventArgs.SuppressKeyPress` | 9 | 2 | Application, input and system services (#769) |  |
| `VisualStyles.VisualStyleRenderer` | 9 | 1 | Visual styles and control renderers (#763) | no `VisualStyleRenderer` in NativeForms |
| `BufferedGraphics.Render()` | 8 | 1 | GDI+ drawing, imaging and fonts (#768) | Every NativeForms surface is double-buffered already. |
| `IDeviceContext` | 8 | 1 | GDI+ drawing, imaging and fonts (#768) | A Win32 GDI handle (HDC, HFONT, LOGFONT, HBITMAP, HICON, HRGN, HBRUSH) has no counterpart: each backend owns its native objects. |
| `Imaging.PixelFormat` | 8 | 1 | GDI+ drawing, imaging and fonts (#768) | not in the GDI+ table |
| `Imaging.PixelFormat.Format32bppArgb` | 8 | 1 | GDI+ drawing, imaging and fonts (#768) |  |
| `ImeMode` | 8 | 3 | Text editing (TextBoxBase, RichTextBox, MaskedTextBox, IME) (#766) | no `ImeMode` in NativeForms |
| `KeysConverter` | 8 | 1 | Application, input and system services (#769) | no `KeysConverter` in NativeForms |
| `Imaging.ImageFormat` | 7 | 2 | GDI+ drawing, imaging and fonts (#768) | not in the GDI+ table |
| `SystemFonts` | 7 | 3 | GDI+ drawing, imaging and fonts (#768) | not in the GDI+ table |
| `DropImageType.None` | 7 | 1 | Drag and drop and the clipboard (#764) |  |
| `TextBoxBase.TextLength` | 7 | 3 | Text editing (TextBoxBase, RichTextBox, MaskedTextBox, IME) (#766) |  |
| `Bitmap.LockBits(Rectangle, ImageLockMode, PixelFormat)` | 6 | 1 | GDI+ drawing, imaging and fonts (#768) | `Drawing.IImage` has no such member |
| `Bitmap.UnlockBits(BitmapData)` | 6 | 1 | GDI+ drawing, imaging and fonts (#768) | `Drawing.IImage` has no such member |
| `Image.Size` | 6 | 2 | GDI+ drawing, imaging and fonts (#768) | `Drawing.IImage` has no such member |
| `Imaging.BitmapData` | 6 | 1 | GDI+ drawing, imaging and fonts (#768) | not in the GDI+ table |
| `Imaging.BitmapData.Scan0` | 6 | 1 | GDI+ drawing, imaging and fonts (#768) |  |
| `Imaging.BitmapData.Stride` | 6 | 1 | GDI+ drawing, imaging and fonts (#768) |  |
| `Imaging.ImageLockMode` | 6 | 1 | GDI+ drawing, imaging and fonts (#768) | not in the GDI+ table |
| `TextBoxBase.GetLineFromCharIndex(int)` | 6 | 1 | Text editing (TextBoxBase, RichTextBox, MaskedTextBox, IME) (#766) |  |
| `FontFamily.Families` | 5 | 2 | GDI+ drawing, imaging and fonts (#768) | The backends do not list the installed families. |
| `Cursor..ctor(Stream)` | 5 | 1 | Application, input and system services (#769) |  |
| `FlatButtonAppearance.BorderColor` | 5 | 2 | Remaining controls and types (#771) |  |
| `FlatButtonAppearance.MouseOverBackColor` | 5 | 2 | Remaining controls and types (#771) |  |
| `KeyPressEventArgs.KeyChar (set)` | 5 | 1 | Application, input and system services (#769) | an assignment: NativeForms has no setter |
| `ToolStripRenderer.OnRenderMenuItemBackground(ToolStripItemRenderEventArgs)` | 5 | 3 | ToolStrip, menus and their renderers (#761) |  |
| `Image.RotateFlip(RotateFlipType)` | 4 | 1 | GDI+ drawing, imaging and fonts (#768) | `Drawing.IImage` has no such member |
| `Imaging.ImageFormat.Bmp` | 4 | 2 | GDI+ drawing, imaging and fonts (#768) |  |
| `Imaging.ImageLockMode.ReadOnly` | 4 | 1 | GDI+ drawing, imaging and fonts (#768) |  |
| `RotateFlipType` | 4 | 1 | GDI+ drawing, imaging and fonts (#768) | not in the GDI+ table |
| `Button.NotifyDefault(bool)` | 4 | 2 | Remaining controls and types (#771) |  |
| `Control.ScaleControl(SizeF, BoundsSpecified)` | 4 | 1 | Control, form and layout members (#770) | NativeForms has it with other parameters or not overridable |
| `DropImageType.Copy` | 4 | 1 | Drag and drop and the clipboard (#764) |  |
| `DropImageType.Link` | 4 | 1 | Drag and drop and the clipboard (#764) |  |
| `KeysConverter..ctor()` | 4 | 1 | Application, input and system services (#769) |  |
| `LinkClickedEventArgs.LinkStart` | 4 | 1 | Text editing (TextBoxBase, RichTextBox, MaskedTextBox, IME) (#766) |  |
| `RichTextBox.SaveFile(string, RichTextBoxStreamType)` | 4 | 1 | Text editing (TextBoxBase, RichTextBox, MaskedTextBox, IME) (#766) |  |

## Missing groups

| Group | Issue | Types | Members | Uses |
| --- | --- | ---: | ---: | ---: |
| GDI+ drawing, imaging and fonts | #768 | 103 | 1,076 | 195 |
| Text editing (TextBoxBase, RichTextBox, MaskedTextBox, IME) | #766 | 14 | 99 | 111 |
| Drag and drop and the clipboard | #764 | 13 | 96 | 94 |
| Application, input and system services | #769 | 36 | 245 | 88 |
| ToolStrip, menus and their renderers | #761 | 29 | 223 | 47 |
| Visual styles and control renderers | #763 | 239 | 902 | 45 |
| Control, form and layout members | #770 | 27 | 235 | 32 |
| Remaining controls and types | #771 | 83 | 333 | 26 |
| WebBrowser and the HTML document | #544 | 17 | 234 | 20 |
| Accessibility objects | #269 | 21 | 146 | 7 |
| Removed .NET Framework controls (Menu, DataGrid, StatusBar, ToolBar) | #762 | 42 | 418 | 7 |
| Printing | #767 | 21 | 202 | 6 |
| DataGridView | #715 | 56 | 328 | 4 |
| Data binding | #716 | 11 | 67 | 3 |
| Lists, trees and image lists | #765 | 7 | 17 | 2 |
| ToolStripContainer and its panels | #349 | 9 | 73 | 0 |

## Out of scope

| Reason | Types | Members | Uses |
| --- | ---: | ---: | ---: |
| design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md) | 23 | 134 | 58 |
| ActiveX hosting through COM, Windows only; NativeForms hosts no ActiveX controls | 11 | 110 | 2 |
| Win32 GDI handles (HDC, HFONT, LOGFONT, HBITMAP, HICON, HRGN, HBRUSH); each backend owns its native objects | 0 | 34 | 20 |
| hidden from code in WinForms (`[EditorBrowsable(Never)]`): an inherited member re-declared only to retire it on strips, drop-downs and items, where it does not apply | 0 | 25 | 0 |
| a grid cell's kind settings are its column's, which all its cells share: a NativeForms cell is a view that reads them from its `DataGridViewColumn`, where code sets them | 0 | 18 | 0 |
| Win32 interop structures for P/Invoke | 2 | 15 | 0 |
| Win32 window class and style bits; each backend creates its own native widgets | 1 | 14 | 16 |
| Win32 window subclassing; a NativeForms control has no window procedure of its own to replace | 1 | 13 | 16 |
| a TypeConverter for the Visual Studio property grid and CodeDOM serializer; the NativeForms designer reads and writes columns, items, nodes and image indexes itself, without TypeDescriptor | 6 | 6 | 0 |
| a control's own child collection class; a NativeForms control creates its `Controls` itself, so add, move and remove children through it | 4 | 7 | 0 |
| CMYK output channels, ICC profiles and indexed palettes; every backend draws 32-bit ARGB | 0 | 9 | 0 |
| binary serialization, obsolete in .NET (SYSLIB0051) | 0 | 7 | 0 |
| a subclass's own item collection; a NativeForms list box owns one observable `Items` list, which a subclass follows through its `ListChanged` | 0 | 3 | 0 |
| the Win32 image list handle (HIMAGELIST); a NativeForms image list keeps its images and draws them through the backend | 0 | 3 | 0 |
| the experimental asynchronous show (WFO5002); NativeForms shows through Show and ShowDialog | 0 | 3 | 0 |
| the native menu of the removed MainMenu; the import turns it into a MenuStrip, which merges through ToolStripManager and raises MenuActivate and MenuDeactivate | 0 | 3 | 0 |
| copies the list's settings into its Win32 list-view window; a NativeForms list paints itself from its properties | 0 | 2 | 0 |
| obsolete in WinForms since .NET Framework 2.0, with no replacement; `Items.AddRange` adds items | 0 | 2 | 0 |
| the .NET 1.x font scaling; the import translates AutoScaleBaseSize to AutoScaleDimensions | 0 | 2 | 0 |
| the Win32 tree item handle (HTREEITEM); a NativeForms tree paints its nodes itself and has none | 0 | 2 | 0 |
| COM OLE initialization of the UI thread; no backend needs it | 0 | 1 | 0 |
| a NativeForms image list has no stream object: the designer's `ImageStream` resource becomes the list's images | 0 | 1 | 0 |
| a NativeForms list control is a ListBox or a ComboBox, whose selection and painting it shares; derive a custom list from one of them | 0 | 1 | 0 |
| an array of an element type known only at run time, which NativeAOT cannot create; override `GetItems()` | 0 | 1 | 0 |
| partial-trust (Code Access Security) windows; .NET runs no partially trusted code | 0 | 1 | 0 |
| the Win32 WM_COMMAND notification reflected to the list box; a NativeForms list box raises its events itself | 0 | 1 | 0 |
| the Win32 WM_GETDPISCALEDSIZE hook; each backend sizes the window for a new display scale itself | 0 | 1 | 0 |
| the Win32 custom-draw hook (NM_CUSTOMDRAW) for a node's colours and font; set the node's ForeColor, BackColor and NodeFont, or draw it in DrawNode | 0 | 1 | 0 |
| the designer's serialized grid of a localizable form; NativeForms keeps the grid in `ColumnCount`, `RowCount` and the styles, which the import writes out | 0 | 1 | 0 |
| the disposer a derived arguments class overrides; NativeForms' PaintEventArgs is sealed and borrows its graphics, so `Dispose()` is all there is | 0 | 1 | 0 |
| the tab control creates its `TabPages` itself, so add, insert and remove pages through it | 0 | 1 | 0 |

## By type

Each type with its status and counterpart; under it the members that are not mapped, grouped by what becomes of
them, then the mapped ones. A number in parentheses is the uses; where every member shares one status, only the
used ones are named.

### System.Drawing

#### `Bitmap` (652)

mapped: → `Drawing.IImage`; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (15):

- `.ctor(Type, string)`, `.ctor(int, int, Graphics)` (1), `.ctor(int, int, PixelFormat)` (2), `.ctor(int, int, int, PixelFormat, nint)`, `ApplyEffect(Effect, Rectangle)`, `Clone(Rectangle, PixelFormat)`, `Clone(RectangleF, PixelFormat)`, `ConvertFormat(PixelFormat)`, `ConvertFormat(PixelFormat, DitherType, PaletteType, ColorPalette, float)`, `LockBits(Rectangle, ImageLockMode, PixelFormat)` (6), `LockBits(Rectangle, ImageLockMode, PixelFormat, BitmapData)`, `MakeTransparent()`, `MakeTransparent(Color)`, `SetResolution(float, float)`, `UnlockBits(BitmapData)` (6): `Drawing.IImage` has no such member

Out of scope (5):

- `FromHicon(nint)`, `FromResource(nint, string)`, `GetHbitmap()`, `GetHbitmap(Color)`, `GetHicon()` (1): Win32 GDI handles (HDC, HFONT, LOGFONT, HBITMAP, HICON, HRGN, HBRUSH); each backend owns its native objects

Rewritten (8):

- `.ctor(int, int)` (23): in drawing code: the compatibility package's off-screen `Bitmaps.Create(width, height)`
- `.ctor(string)` (12): the compatibility package's `Bitmaps.FromFile`: the loaded image
- `.ctor(string, bool)`: the compatibility package's `Bitmaps.FromFile`; colour management is not applied
- `.ctor(Stream)` (2): the compatibility package's `Bitmaps.FromStream`: the loaded image
- `.ctor(Stream, bool)`: the compatibility package's `Bitmaps.FromStream`; colour management is not applied
- `.ctor(Image)` (8): the compatibility package's off-screen `Bitmaps.Create(image)`
- `.ctor(Image, Size)` (1): the compatibility package's off-screen `Bitmaps.Create(image, size)`, the image scaled
- `.ctor(Image, int, int)`: the compatibility package's off-screen `Bitmaps.Create(image, width, height)`, the image scaled

Mapped (2): `GetPixel(int, int)` (23), `SetPixel(int, int, Color)` (4)

#### `BitmapSuffixInSameAssemblyAttribute`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (1): every member

#### `BitmapSuffixInSatelliteAssemblyAttribute`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (1): every member

#### `Brush` (90)

mapped: → `WinForms.Drawing.Brush`

Out of scope (1):

- `SetNativeBrush(nint)`: Win32 GDI handles (HDC, HFONT, LOGFONT, HBITMAP, HICON, HRGN, HBRUSH); each backend owns its native objects

Mapped (4): `.ctor()`, `Clone()`, `Dispose()` (24), `Dispose(bool)`

#### `Brushes` (60)

mapped: → `WinForms.Drawing.Brushes`

Mapped (141): every member; used: `Black` (13), `Blue` (7), `Brown` (4), `BurlyWood` (1), `Crimson` (1), `DodgerBlue` (1), `ForestGreen` (1), `Gray` (4), `Green` (5), `Magenta` (2), `Maroon` (3), `Navy` (1), `Orange` (1), `Pink` (1), `Purple` (1), `Red` (8), `RoyalBlue` (1), `White` (4), `Yellow` (1)

#### `BufferedGraphics` (1)

missing: Every NativeForms surface is double-buffered already.; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (5):

- `Dispose()` (2), `Graphics` (1), `Render()` (8), `Render(Graphics)`, `Render(nint)`: Every NativeForms surface is double-buffered already.

#### `BufferedGraphicsContext` (1)

missing: Every NativeForms surface is double-buffered already.; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (6):

- `.ctor()`, `Allocate(Graphics, Rectangle)` (1), `Allocate(nint, Rectangle)`, `Dispose()`, `Invalidate()`, `MaximumBuffer` (1): Every NativeForms surface is double-buffered already.

#### `BufferedGraphicsManager` (2)

missing: Every NativeForms surface is double-buffered already.; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (1):

- `Current` (2): Every NativeForms surface is double-buffered already.

#### `CharacterRange`

mapped: → `WinForms.Drawing.CharacterRange`

Mapped (6): every member

#### `Color` (4,498)

mapped

Mapped (166): every member; used: `A` (16), `AliceBlue` (7), `Aqua` (1), `B` (26), `Black` (195), `Blue` (14), `CornflowerBlue` (1), `DarkBlue` (1), `DarkGray` (11), `DarkGreen` (9), `DarkKhaki` (4), `DarkOrange` (1), `DarkRed` (4), `DarkSeaGreen` (1), `DarkTurquoise` (1), `DimGray` (3), `DodgerBlue` (10), `Empty` (35), `Equals(Color)` (3), `Firebrick` (1), `ForestGreen` (7), `FromArgb(int)` (13), `FromArgb(int, Color)` (55), `FromArgb(int, int, int)` (621), `FromArgb(int, int, int, int)` (1,416), `FromKnownColor(KnownColor)` (1), `FromName(string)` (76), `Fuchsia` (3), `G` (26), `Gainsboro` (26), `Gold` (14), `Goldenrod` (1), `Gray` (39), `Green` (7), `IndianRed` (3), `Indigo` (1), `IsEmpty` (9), `IsKnownColor` (1), `IsSystemColor` (1), `Khaki` (2), `LightBlue` (3), `LightGray` (4), `LightPink` (1), `LightSkyBlue` (3), `LightSteelBlue` (3), `Lime` (3), `LimeGreen` (6), `Magenta` (55), `Maroon` (5), `MediumPurple` (2), `MidnightBlue` (1), `Name` (2), `Navy` (3), `OldLace` (50), `Orange` (4), `OrangeRed` (10), `PaleGoldenrod` (4), `PaleGreen` (1), `PaleTurquoise` (1), `PaleVioletRed` (1), `Pink` (1), `PowderBlue` (1), `Purple` (1), `R` (26), `Red` (44), `SeaGreen` (1), `Silver` (18), `SkyBlue` (1), `SlateGray` (1), `Tan` (1), `Teal` (9), `ToArgb()` (46), `Tomato` (1), `Transparent` (514), `White` (426), `WhiteSmoke` (67), `Yellow` (2), `op_Equality(Color, Color)` (17), `op_Inequality(Color, Color)` (13)

#### `ColorTranslator` (499)

mapped

Mapped (6): every member; used: `FromHtml(string)` (493), `ToHtml(Color)` (2), `ToWin32(Color)` (4)

#### `ContentAlignment` (992)

mapped: → `Drawing.ContentAlignment`

Mapped (9): every member; used: `BottomCenter` (2), `BottomLeft` (6), `BottomRight` (1), `MiddleCenter` (30), `MiddleLeft` (242), `MiddleRight` (638), `TopCenter` (8), `TopLeft` (15), `TopRight` (44)

#### `CopyPixelOperation`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (17): every member

#### `Font` (1,337)

mapped: → `Drawing.Font`

Out of scope (11):

- `FromHdc(nint)`, `FromHfont(nint)`, `FromLogFont(in LOGFONT)`, `FromLogFont(in LOGFONT, nint)`, `FromLogFont(object)` (1), `FromLogFont(object, nint)`, `ToHfont()` (2), `ToLogFont(object)` (1), `ToLogFont(object, Graphics)`, `ToLogFont(out LOGFONT)`, `ToLogFont(out LOGFONT, Graphics)`: Win32 GDI handles (HDC, HFONT, LOGFONT, HBITMAP, HICON, HRGN, HBRUSH); each backend owns its native objects

Rewritten (7):

- `.ctor(Font, FontStyle)` (26): `WithStyle`: a NativeForms font is immutable and derives a styled copy
- `.ctor(FontFamily, float, FontStyle, GraphicsUnit, byte)`, `.ctor(FontFamily, float, FontStyle, GraphicsUnit, byte, bool)`, `.ctor(string, float, FontStyle, GraphicsUnit, byte)` (510), `.ctor(string, float, FontStyle, GraphicsUnit, byte, bool)` (1): family, point size and style kept; the unit and character set are dropped
- `.ctor(FontFamily, float, FontStyle, GraphicsUnit)` (1), `.ctor(string, float, FontStyle, GraphicsUnit)` (12): family, point size and style kept; the unit is dropped

Mapped (27): `.ctor(FontFamily, float)` (21), `.ctor(FontFamily, float, FontStyle)` (3), `.ctor(FontFamily, float, GraphicsUnit)`, `.ctor(string, float)` (130), `.ctor(string, float, FontStyle)` (538), `.ctor(string, float, GraphicsUnit)`, `Bold` (3), `Clone()` (1), `Dispose()` (9), `FontFamily` (13), `GdiCharSet` (1), `GdiVerticalFont` (1), `GetHeight()`, `GetHeight(Graphics)`, `GetHeight(float)`, `Height` (54), `IsSystemFont`, `Italic` (3), `Name` (6), `OriginalFontName`, `Size` (6), `SizeInPoints` (6), `Strikeout` (3), `Style` (4), `SystemFontName`, `Underline` (3), `Unit` (1)

#### `FontConverter`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (1): every member

#### `FontConverter.FontNameConverter`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (1): every member

#### `FontConverter.FontUnitConverter`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (1): every member

#### `FontFamily` (21)

mapped: → `WinForms.Drawing.FontFamily`; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (5):

- `Families` (5), `GetFamilies(Graphics)`: The backends do not list the installed families.
- `GetCellAscent(FontStyle)`, `GetCellDescent(FontStyle)`: The backends measure a line, not the ascent and descent of a face.
- `.ctor(string, FontCollection)`: `WinForms.Drawing.FontFamily` has no such member

Mapped (11): `.ctor(GenericFontFamilies)`, `.ctor(string)`, `Dispose()`, `GenericMonospace` (6), `GenericSansSerif` (3), `GenericSerif`, `GetEmHeight(FontStyle)`, `GetLineSpacing(FontStyle)`, `GetName(int)`, `IsStyleAvailable(FontStyle)` (1), `Name` (6)

#### `FontStyle` (1,185)

mapped: → `Drawing.FontStyle`

Mapped (5): every member; used: `Bold` (603), `Italic` (18), `Regular` (519), `Strikeout` (5), `Underline` (12)

#### `Graphics` (276)

mapped: → `WinForms.Drawing.Graphics`; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (54):

- `FromHwnd(nint)` (11): A window handle has no counterpart; paint in a Paint handler.
- `TransformPoints(CoordinateSpace, CoordinateSpace, params PointF[])`, `TransformPoints(CoordinateSpace, CoordinateSpace, params Point[])`, `TransformPoints(CoordinateSpace, CoordinateSpace, params ReadOnlySpan<Point>)`, `TransformPoints(CoordinateSpace, CoordinateSpace, params ReadOnlySpan<PointF>)`: Coordinate spaces have no counterpart.
- `PageScale`: Drawing is in pixels; a page scale has no counterpart.
- `DrawCachedBitmap(CachedBitmap, int, int)`: No cached device bitmaps.
- `GetContextInfo()`, `GetContextInfo(out PointF)`, `GetContextInfo(out PointF, out Region)`: No device context.
- `AddMetafileComment(byte[])`, `EnumerateMetafile(Metafile, Point, Graphics.EnumerateMetafileProc)`, `EnumerateMetafile(Metafile, Point, Graphics.EnumerateMetafileProc, nint)`, `EnumerateMetafile(Metafile, Point, Graphics.EnumerateMetafileProc, nint, ImageAttributes)`, `EnumerateMetafile(Metafile, Point, Rectangle, GraphicsUnit, Graphics.EnumerateMetafileProc)`, `EnumerateMetafile(Metafile, Point, Rectangle, GraphicsUnit, Graphics.EnumerateMetafileProc, nint)`, `EnumerateMetafile(Metafile, Point, Rectangle, GraphicsUnit, Graphics.EnumerateMetafileProc, nint, ImageAttributes)`, `EnumerateMetafile(Metafile, PointF, Graphics.EnumerateMetafileProc)`, `EnumerateMetafile(Metafile, PointF, Graphics.EnumerateMetafileProc, nint)`, `EnumerateMetafile(Metafile, PointF, Graphics.EnumerateMetafileProc, nint, ImageAttributes)`, `EnumerateMetafile(Metafile, PointF, RectangleF, GraphicsUnit, Graphics.EnumerateMetafileProc)`, `EnumerateMetafile(Metafile, PointF, RectangleF, GraphicsUnit, Graphics.EnumerateMetafileProc, nint)`, `EnumerateMetafile(Metafile, PointF, RectangleF, GraphicsUnit, Graphics.EnumerateMetafileProc, nint, ImageAttributes)`, `EnumerateMetafile(Metafile, PointF[], Graphics.EnumerateMetafileProc)`, `EnumerateMetafile(Metafile, PointF[], Graphics.EnumerateMetafileProc, nint)`, `EnumerateMetafile(Metafile, PointF[], Graphics.EnumerateMetafileProc, nint, ImageAttributes)`, `EnumerateMetafile(Metafile, PointF[], RectangleF, GraphicsUnit, Graphics.EnumerateMetafileProc)`, `EnumerateMetafile(Metafile, PointF[], RectangleF, GraphicsUnit, Graphics.EnumerateMetafileProc, nint)`, `EnumerateMetafile(Metafile, PointF[], RectangleF, GraphicsUnit, Graphics.EnumerateMetafileProc, nint, ImageAttributes)`, `EnumerateMetafile(Metafile, Point[], Graphics.EnumerateMetafileProc)`, `EnumerateMetafile(Metafile, Point[], Graphics.EnumerateMetafileProc, nint)`, `EnumerateMetafile(Metafile, Point[], Graphics.EnumerateMetafileProc, nint, ImageAttributes)`, `EnumerateMetafile(Metafile, Point[], Rectangle, GraphicsUnit, Graphics.EnumerateMetafileProc)`, `EnumerateMetafile(Metafile, Point[], Rectangle, GraphicsUnit, Graphics.EnumerateMetafileProc, nint)`, `EnumerateMetafile(Metafile, Point[], Rectangle, GraphicsUnit, Graphics.EnumerateMetafileProc, nint, ImageAttributes)`, `EnumerateMetafile(Metafile, Rectangle, Graphics.EnumerateMetafileProc)`, `EnumerateMetafile(Metafile, Rectangle, Graphics.EnumerateMetafileProc, nint)`, `EnumerateMetafile(Metafile, Rectangle, Graphics.EnumerateMetafileProc, nint, ImageAttributes)`, `EnumerateMetafile(Metafile, Rectangle, Rectangle, GraphicsUnit, Graphics.EnumerateMetafileProc)`, `EnumerateMetafile(Metafile, Rectangle, Rectangle, GraphicsUnit, Graphics.EnumerateMetafileProc, nint)`, `EnumerateMetafile(Metafile, Rectangle, Rectangle, GraphicsUnit, Graphics.EnumerateMetafileProc, nint, ImageAttributes)`, `EnumerateMetafile(Metafile, RectangleF, Graphics.EnumerateMetafileProc)`, `EnumerateMetafile(Metafile, RectangleF, Graphics.EnumerateMetafileProc, nint)`, `EnumerateMetafile(Metafile, RectangleF, Graphics.EnumerateMetafileProc, nint, ImageAttributes)`, `EnumerateMetafile(Metafile, RectangleF, RectangleF, GraphicsUnit, Graphics.EnumerateMetafileProc)`, `EnumerateMetafile(Metafile, RectangleF, RectangleF, GraphicsUnit, Graphics.EnumerateMetafileProc, nint)`, `EnumerateMetafile(Metafile, RectangleF, RectangleF, GraphicsUnit, Graphics.EnumerateMetafileProc, nint, ImageAttributes)`: No metafiles.
- `GetHalftonePalette()`: No palettes.
- `CopyFromScreen(Point, Point, Size)`, `CopyFromScreen(Point, Point, Size, CopyPixelOperation)`, `CopyFromScreen(int, int, int, int, Size)` (1), `CopyFromScreen(int, int, int, int, Size, CopyPixelOperation)`: No screen capture.
- `TransformElements`: Use Transform.
- `MeasureStringInternal(ReadOnlySpan<char>, Font, RectangleF, StringFormat, out int, out int)`: not in the GDI+ table

Out of scope (8):

- `FromHdc(nint)`, `FromHdc(nint, nint)`, `FromHdcInternal(nint)`, `FromHwndInternal(nint)`, `GetHdc()` (3), `ReleaseHdc()`, `ReleaseHdc(nint)` (3), `ReleaseHdcInternal(nint)`: Win32 GDI handles (HDC, HFONT, LOGFONT, HBITMAP, HICON, HRGN, HBRUSH); each backend owns its native objects

Mapped (235): `BeginContainer()`, `BeginContainer(Rectangle, Rectangle, GraphicsUnit)`, `BeginContainer(RectangleF, RectangleF, GraphicsUnit)`, `Clear(Color)` (22), `Clip` (1), `ClipBounds` (2), `CompositingMode`, `CompositingQuality`, `Dispose()` (8), `DpiX` (13), `DpiY` (6), `DrawArc(Pen, Rectangle, float, float)` (2), `DrawArc(Pen, RectangleF, float, float)` (1), `DrawArc(Pen, float, float, float, float, float, float)`, `DrawArc(Pen, int, int, int, int, int, int)`, `DrawBezier(Pen, Point, Point, Point, Point)`, `DrawBezier(Pen, PointF, PointF, PointF, PointF)`, `DrawBezier(Pen, float, float, float, float, float, float, float, float)`, `DrawBeziers(Pen, params PointF[])`, `DrawBeziers(Pen, params Point[])`, `DrawBeziers(Pen, params ReadOnlySpan<Point>)`, `DrawBeziers(Pen, params ReadOnlySpan<PointF>)`, `DrawClosedCurve(Pen, PointF[], float, FillMode)`, `DrawClosedCurve(Pen, Point[], float, FillMode)`, `DrawClosedCurve(Pen, ReadOnlySpan<Point>, float, FillMode)`, `DrawClosedCurve(Pen, ReadOnlySpan<PointF>, float, FillMode)`, `DrawClosedCurve(Pen, params PointF[])`, `DrawClosedCurve(Pen, params Point[])`, `DrawClosedCurve(Pen, params ReadOnlySpan<Point>)`, `DrawClosedCurve(Pen, params ReadOnlySpan<PointF>)`, `DrawCurve(Pen, PointF[], float)`, `DrawCurve(Pen, PointF[], int, int)`, `DrawCurve(Pen, PointF[], int, int, float)`, `DrawCurve(Pen, Point[], float)`, `DrawCurve(Pen, Point[], int, int, float)`, `DrawCurve(Pen, ReadOnlySpan<Point>, float)`, `DrawCurve(Pen, ReadOnlySpan<Point>, int, int, float)`, `DrawCurve(Pen, ReadOnlySpan<PointF>, float)`, `DrawCurve(Pen, ReadOnlySpan<PointF>, int, int)`, `DrawCurve(Pen, ReadOnlySpan<PointF>, int, int, float)`, `DrawCurve(Pen, params PointF[])`, `DrawCurve(Pen, params Point[])` (2), `DrawCurve(Pen, params ReadOnlySpan<Point>)`, `DrawCurve(Pen, params ReadOnlySpan<PointF>)`, `DrawEllipse(Pen, Rectangle)` (2), `DrawEllipse(Pen, RectangleF)`, `DrawEllipse(Pen, float, float, float, float)`, `DrawEllipse(Pen, int, int, int, int)` (1), `DrawIcon(Icon, Rectangle)` (14), `DrawIcon(Icon, int, int)`, `DrawIconUnstretched(Icon, Rectangle)`, `DrawImage(Image, Effect)`, `DrawImage(Image, Effect, RectangleF, Matrix, GraphicsUnit, ImageAttributes)`, `DrawImage(Image, Point)` (1), `DrawImage(Image, PointF)`, `DrawImage(Image, PointF[])`, `DrawImage(Image, PointF[], RectangleF, GraphicsUnit)`, `DrawImage(Image, PointF[], RectangleF, GraphicsUnit, ImageAttributes)`, `DrawImage(Image, PointF[], RectangleF, GraphicsUnit, ImageAttributes, Graphics.DrawImageAbort)`, `DrawImage(Image, PointF[], RectangleF, GraphicsUnit, ImageAttributes, Graphics.DrawImageAbort, int)`, `DrawImage(Image, Point[])` (2), `DrawImage(Image, Point[], Rectangle, GraphicsUnit)` (1), `DrawImage(Image, Point[], Rectangle, GraphicsUnit, ImageAttributes)` (2), `DrawImage(Image, Point[], Rectangle, GraphicsUnit, ImageAttributes, Graphics.DrawImageAbort)`, `DrawImage(Image, Point[], Rectangle, GraphicsUnit, ImageAttributes, Graphics.DrawImageAbort, int)`, `DrawImage(Image, Rectangle)` (6), `DrawImage(Image, Rectangle, Rectangle, GraphicsUnit)`, `DrawImage(Image, Rectangle, float, float, float, float, GraphicsUnit)`, `DrawImage(Image, Rectangle, float, float, float, float, GraphicsUnit, ImageAttributes)`, `DrawImage(Image, Rectangle, float, float, float, float, GraphicsUnit, ImageAttributes, Graphics.DrawImageAbort)`, `DrawImage(Image, Rectangle, float, float, float, float, GraphicsUnit, ImageAttributes, Graphics.DrawImageAbort, nint)`, `DrawImage(Image, Rectangle, int, int, int, int, GraphicsUnit)`, `DrawImage(Image, Rectangle, int, int, int, int, GraphicsUnit, ImageAttributes)` (18), `DrawImage(Image, Rectangle, int, int, int, int, GraphicsUnit, ImageAttributes, Graphics.DrawImageAbort)`, `DrawImage(Image, Rectangle, int, int, int, int, GraphicsUnit, ImageAttributes, Graphics.DrawImageAbort, nint)`, `DrawImage(Image, RectangleF)` (1), `DrawImage(Image, RectangleF, RectangleF, GraphicsUnit)`, `DrawImage(Image, float, float)`, `DrawImage(Image, float, float, RectangleF, GraphicsUnit)`, `DrawImage(Image, float, float, float, float)`, `DrawImage(Image, int, int)` (6), `DrawImage(Image, int, int, Rectangle, GraphicsUnit)`, `DrawImage(Image, int, int, int, int)`, `DrawImageUnscaled(Image, Point)` (9), `DrawImageUnscaled(Image, Rectangle)`, `DrawImageUnscaled(Image, int, int)` (21), `DrawImageUnscaled(Image, int, int, int, int)`, `DrawImageUnscaledAndClipped(Image, Rectangle)` (1), `DrawLine(Pen, Point, Point)` (23), `DrawLine(Pen, PointF, PointF)` (16), `DrawLine(Pen, float, float, float, float)` (2), `DrawLine(Pen, int, int, int, int)` (100), `DrawLines(Pen, params PointF[])` (14), `DrawLines(Pen, params Point[])` (9), `DrawLines(Pen, params ReadOnlySpan<Point>)`, `DrawLines(Pen, params ReadOnlySpan<PointF>)`, `DrawPath(Pen, GraphicsPath)` (16), `DrawPie(Pen, Rectangle, float, float)`, `DrawPie(Pen, RectangleF, float, float)`, `DrawPie(Pen, float, float, float, float, float, float)`, `DrawPie(Pen, int, int, int, int, int, int)`, `DrawPolygon(Pen, params PointF[])` (2), `DrawPolygon(Pen, params Point[])`, `DrawPolygon(Pen, params ReadOnlySpan<Point>)`, `DrawPolygon(Pen, params ReadOnlySpan<PointF>)`, `DrawRectangle(Pen, Rectangle)` (38), `DrawRectangle(Pen, RectangleF)`, `DrawRectangle(Pen, float, float, float, float)` (1), `DrawRectangle(Pen, int, int, int, int)` (9), `DrawRectangles(Pen, params ReadOnlySpan<Rectangle>)`, `DrawRectangles(Pen, params ReadOnlySpan<RectangleF>)`, `DrawRectangles(Pen, params RectangleF[])`, `DrawRectangles(Pen, params Rectangle[])`, `DrawRoundedRectangle(Pen, Rectangle, Size)`, `DrawRoundedRectangle(Pen, RectangleF, SizeF)`, `DrawString(ReadOnlySpan<char>, Font, Brush, PointF)`, `DrawString(ReadOnlySpan<char>, Font, Brush, PointF, StringFormat)`, `DrawString(ReadOnlySpan<char>, Font, Brush, RectangleF)`, `DrawString(ReadOnlySpan<char>, Font, Brush, RectangleF, StringFormat)`, `DrawString(ReadOnlySpan<char>, Font, Brush, float, float)`, `DrawString(ReadOnlySpan<char>, Font, Brush, float, float, StringFormat)`, `DrawString(string, Font, Brush, PointF)` (24), `DrawString(string, Font, Brush, PointF, StringFormat)`, `DrawString(string, Font, Brush, RectangleF)` (3), `DrawString(string, Font, Brush, RectangleF, StringFormat)` (42), `DrawString(string, Font, Brush, float, float)` (8), `DrawString(string, Font, Brush, float, float, StringFormat)` (4), `EndContainer(GraphicsContainer)`, `ExcludeClip(Rectangle)`, `ExcludeClip(Region)`, `FillClosedCurve(Brush, PointF[], FillMode)`, `FillClosedCurve(Brush, PointF[], FillMode, float)`, `FillClosedCurve(Brush, Point[], FillMode)`, `FillClosedCurve(Brush, Point[], FillMode, float)`, `FillClosedCurve(Brush, ReadOnlySpan<Point>, FillMode)`, `FillClosedCurve(Brush, ReadOnlySpan<Point>, FillMode, float)`, `FillClosedCurve(Brush, ReadOnlySpan<PointF>, FillMode)`, `FillClosedCurve(Brush, ReadOnlySpan<PointF>, FillMode, float)`, `FillClosedCurve(Brush, params PointF[])`, `FillClosedCurve(Brush, params Point[])`, `FillClosedCurve(Brush, params ReadOnlySpan<Point>)`, `FillClosedCurve(Brush, params ReadOnlySpan<PointF>)`, `FillEllipse(Brush, Rectangle)` (7), `FillEllipse(Brush, RectangleF)` (1), `FillEllipse(Brush, float, float, float, float)`, `FillEllipse(Brush, int, int, int, int)` (4), `FillPath(Brush, GraphicsPath)` (28), `FillPie(Brush, Rectangle, float, float)`, `FillPie(Brush, RectangleF, float, float)`, `FillPie(Brush, float, float, float, float, float, float)`, `FillPie(Brush, int, int, int, int, int, int)`, `FillPolygon(Brush, PointF[], FillMode)` (1), `FillPolygon(Brush, Point[])` (1), `FillPolygon(Brush, Point[], FillMode)`, `FillPolygon(Brush, ReadOnlySpan<Point>, FillMode)`, `FillPolygon(Brush, ReadOnlySpan<PointF>, FillMode)`, `FillPolygon(Brush, params PointF[])` (5), `FillPolygon(Brush, params ReadOnlySpan<Point>)`, `FillPolygon(Brush, params ReadOnlySpan<PointF>)`, `FillRectangle(Brush, Rectangle)` (127), `FillRectangle(Brush, RectangleF)` (7), `FillRectangle(Brush, float, float, float, float)`, `FillRectangle(Brush, int, int, int, int)` (33), `FillRectangles(Brush, params ReadOnlySpan<Rectangle>)`, `FillRectangles(Brush, params ReadOnlySpan<RectangleF>)`, `FillRectangles(Brush, params RectangleF[])`, `FillRectangles(Brush, params Rectangle[])` (4), `FillRegion(Brush, Region)`, `FillRoundedRectangle(Brush, Rectangle, Size)`, `FillRoundedRectangle(Brush, RectangleF, SizeF)`, `Flush()` (1), `Flush(FlushIntention)`, `FromImage(Image)` (25), `GetNearestColor(Color)`, `InterpolationMode`, `IntersectClip(Rectangle)`, `IntersectClip(RectangleF)`, `IntersectClip(Region)`, `IsClipEmpty`, `IsVisible(Point)`, `IsVisible(PointF)`, `IsVisible(Rectangle)`, `IsVisible(RectangleF)`, `IsVisible(float, float)`, `IsVisible(float, float, float, float)`, `IsVisible(int, int)`, `IsVisible(int, int, int, int)`, `IsVisibleClipEmpty`, `MeasureCharacterRanges(ReadOnlySpan<char>, Font, RectangleF, StringFormat)`, `MeasureCharacterRanges(string, Font, RectangleF, StringFormat)`, `MeasureString(ReadOnlySpan<char>, Font)`, `MeasureString(ReadOnlySpan<char>, Font, PointF, StringFormat)`, `MeasureString(ReadOnlySpan<char>, Font, SizeF)`, `MeasureString(ReadOnlySpan<char>, Font, SizeF, StringFormat)`, `MeasureString(ReadOnlySpan<char>, Font, SizeF, StringFormat, out int, out int)`, `MeasureString(ReadOnlySpan<char>, Font, int)`, `MeasureString(ReadOnlySpan<char>, Font, int, StringFormat)`, `MeasureString(string, Font)` (32), `MeasureString(string, Font, PointF, StringFormat)`, `MeasureString(string, Font, SizeF)` (1), `MeasureString(string, Font, SizeF, StringFormat)`, `MeasureString(string, Font, SizeF, StringFormat, out int, out int)` (2), `MeasureString(string, Font, int)`, `MeasureString(string, Font, int, StringFormat)`, `MultiplyTransform(Matrix)` (6), `MultiplyTransform(Matrix, MatrixOrder)`, `PageUnit` (6), `PixelOffsetMode`, `RenderingOrigin`, `ResetClip()` (1), `ResetTransform()` (9), `Restore(GraphicsState)` (3), `RotateTransform(float)` (5), `RotateTransform(float, MatrixOrder)`, `Save()` (3), `ScaleTransform(float, float)` (5), `ScaleTransform(float, float, MatrixOrder)`, `SetClip(Graphics)`, `SetClip(Graphics, CombineMode)`, `SetClip(GraphicsPath)`, `SetClip(GraphicsPath, CombineMode)`, `SetClip(Rectangle)` (14), `SetClip(Rectangle, CombineMode)`, `SetClip(RectangleF)`, `SetClip(RectangleF, CombineMode)`, `SetClip(Region, CombineMode)`, `SmoothingMode` (42), `TextContrast`, `TextRenderingHint` (15), `Transform` (25), `TranslateClip(float, float)`, `TranslateClip(int, int)`, `TranslateTransform(float, float)` (5), `TranslateTransform(float, float, MatrixOrder)`, `VisibleClipBounds` (2)

#### `Graphics.DrawImageAbort`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

#### `Graphics.EnumerateMetafileProc`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

#### `GraphicsUnit` (555)

mapped: → `WinForms.Drawing.GraphicsUnit`

Mapped (7): every member; used: `Inch` (6), `Millimeter` (1), `Pixel` (24), `Point` (520), `World` (2)

#### `IDeviceContext` (8)

missing: A Win32 GDI handle (HDC, HFONT, LOGFONT, HBITMAP, HICON, HRGN, HBRUSH) has no counterpart: each backend owns its native objects.; missing ones: GDI+ drawing, imaging and fonts (#768)

Out of scope (2):

- `GetHdc()` (2), `ReleaseHdc()` (2): Win32 GDI handles (HDC, HFONT, LOGFONT, HBITMAP, HICON, HRGN, HBRUSH); each backend owns its native objects

#### `Icon` (55)

mapped: → `Drawing.IImage`; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (14):

- `.ctor(Icon, Size)`, `.ctor(Icon, int, int)` (2), `.ctor(Stream)` (1), `.ctor(Stream, Size)`, `.ctor(Stream, int, int)`, `.ctor(Type, string)`, `.ctor(string)` (2), `.ctor(string, Size)`, `.ctor(string, int, int)`, `ExtractIcon(string, int, bool)`, `ExtractIcon(string, int, int)` (1), `Save(Stream)`, `Size`, `ToBitmap()` (9): `Drawing.IImage` has no such member

Out of scope (2):

- `FromHandle(nint)` (2), `Handle` (3): Win32 GDI handles (HDC, HFONT, LOGFONT, HBITMAP, HICON, HRGN, HBRUSH); each backend owns its native objects

Mapped (5): `Clone()` (1), `Dispose()`, `ExtractAssociatedIcon(string)` (2), `Height`, `Width`

#### `IconConverter`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (1): every member

#### `Image` (192)

mapped: → `Drawing.IImage`; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (33):

- `Dispose(bool)`, `Flags`, `FrameDimensionsList`, `GetBounds(ref GraphicsUnit)`, `GetEncoderParameterList(Guid)`, `GetFrameCount(FrameDimension)`, `GetPixelFormatSize(PixelFormat)`, `GetPropertyItem(int)`, `GetThumbnailImage(int, int, Image.GetThumbnailImageAbort, nint)`, `HorizontalResolution`, `IsAlphaPixelFormat(PixelFormat)`, `IsCanonicalPixelFormat(PixelFormat)`, `IsExtendedPixelFormat(PixelFormat)`, `Palette`, `PhysicalDimension`, `PixelFormat`, `PropertyIdList`, `PropertyItems`, `RawFormat`, `RemovePropertyItem(int)`, `RotateFlip(RotateFlipType)` (4), `Save(Stream, ImageCodecInfo, EncoderParameters)`, `Save(Stream, ImageFormat)`, `Save(string)` (1), `Save(string, ImageCodecInfo, EncoderParameters)`, `Save(string, ImageFormat)` (3), `SaveAdd(EncoderParameters)`, `SaveAdd(Image, EncoderParameters)`, `SelectActiveFrame(FrameDimension, int)`, `SetPropertyItem(PropertyItem)`, `Size` (6), `Tag`, `VerticalResolution`: `Drawing.IImage` has no such member

Out of scope (2):

- `FromHbitmap(nint)`, `FromHbitmap(nint, nint)`: Win32 GDI handles (HDC, HFONT, LOGFONT, HBITMAP, HICON, HRGN, HBRUSH); each backend owns its native objects

Mapped (9): `Clone()` (30), `Dispose()` (21), `FromFile(string)` (22), `FromFile(string, bool)`, `FromStream(Stream)`, `FromStream(Stream, bool)`, `FromStream(Stream, bool, bool)`, `Height` (88), `Width` (119)

#### `Image.GetThumbnailImageAbort`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

#### `ImageAnimator` (3)

mapped: → `WinForms.Drawing.ImageAnimator`

Mapped (5): every member; used: `Animate(Image, EventHandler)` (1), `CanAnimate(Image)` (1), `UpdateFrames()` (1)

#### `ImageConverter`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (1): every member

#### `ImageFormatConverter`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (1): every member

#### `KnownColor` (23)

mapped

Mapped (175): every member; used: `Highlight` (1)

#### `Pen` (240)

mapped: → `WinForms.Drawing.Pen`; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (16):

- `MiterLimit`: Corners join as the backend joins them.
- `PenType`: Every pen is a solid colour.
- `CompoundArray`: No compound lines.
- `CustomEndCap`, `CustomStartCap`: No custom caps.
- `MultiplyTransform(Matrix)`, `MultiplyTransform(Matrix, MatrixOrder)`, `ResetTransform()`, `RotateTransform(float)`, `RotateTransform(float, MatrixOrder)`, `ScaleTransform(float, float)`, `ScaleTransform(float, float, MatrixOrder)`, `Transform`, `TranslateTransform(float, float)`, `TranslateTransform(float, float, MatrixOrder)`: No pen transforms.
- `Alignment`: Strokes are centred.

Mapped (17): `.ctor(Brush)`, `.ctor(Brush, float)` (2), `.ctor(Color)` (76), `.ctor(Color, float)` (39), `Brush`, `Clone()`, `Color` (31), `DashCap`, `DashOffset` (1), `DashPattern` (9), `DashStyle` (29), `Dispose()` (8), `EndCap` (9), `LineJoin`, `SetLineCap(LineCap, LineCap, DashCap)`, `StartCap` (2), `Width` (20)

#### `Pens` (8)

mapped: → `WinForms.Drawing.Pens`

Mapped (141): every member; used: `Black` (3), `Gray` (1), `Maroon` (1), `Red` (3)

#### `Point` (3,609)

mapped

Mapped (21): every member; used: `.ctor(int)` (1), `.ctor(int, int)` (3,274), `Empty` (23), `IsEmpty` (1), `Offset(int, int)` (39), `X` (297), `Y` (298), `op_Addition(Point, Size)` (2), `op_Equality(Point, Point)` (1), `op_Inequality(Point, Point)` (2)

#### `PointF` (189)

mapped

Mapped (20): every member; used: `.ctor(float, float)` (55), `Empty` (8), `X` (162), `Y` (159), `op_Subtraction(PointF, SizeF)` (1)

#### `Rectangle` (1,281)

mapped

Mapped (33): every member; used: `.ctor(Point, Size)` (63), `.ctor(int, int, int, int)` (315), `Bottom` (214), `Contains(Point)` (113), `Contains(Rectangle)` (16), `Contains(int, int)` (6), `Empty` (83), `FromLTRB(int, int, int, int)` (3), `Height` (601), `Inflate(Rectangle, int, int)` (1), `Inflate(int, int)` (11), `Intersect(Rectangle)` (24), `IntersectsWith(Rectangle)` (15), `IsEmpty` (18), `Left` (290), `Location` (68), `Offset(int, int)` (7), `Right` (291), `Round(RectangleF)` (1), `Size` (26), `Top` (313), `Width` (562), `X` (354), `Y` (301), `op_Equality(Rectangle, Rectangle)` (14), `op_Inequality(Rectangle, Rectangle)` (4)

#### `RectangleF` (76)

mapped

Mapped (35): every member; used: `.ctor(PointF, SizeF)` (8), `.ctor(float, float, float, float)` (14), `Bottom` (2), `Empty` (1), `Height` (68), `Inflate(float, float)` (2), `Left` (8), `Location` (3), `Right` (2), `Top` (7), `Width` (76), `X` (36), `Y` (37)

#### `Region` (21)

mapped: → `WinForms.Drawing.Region`; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (16):

- `GetRegionData()`, `GetRegionScans(Matrix)`: No native regions.
- `Complement(GraphicsPath)`, `Complement(Rectangle)`, `Complement(RectangleF)`, `Complement(Region)`, `Exclude(GraphicsPath)`, `Exclude(Rectangle)` (1), `Exclude(RectangleF)`, `Exclude(Region)`, `Xor(GraphicsPath)`, `Xor(Rectangle)`, `Xor(RectangleF)`, `Xor(Region)`: The region is a rectangle.
- `Transform(Matrix)`: Use Translate.
- `Equals(Region, Graphics)`: not in the GDI+ table

Out of scope (3):

- `FromHrgn(nint)`, `GetHrgn(Graphics)`, `ReleaseHrgn(nint)`: Win32 GDI handles (HDC, HFONT, LOGFONT, HBITMAP, HICON, HRGN, HBRUSH); each backend owns its native objects

Mapped (37): `.ctor()`, `.ctor(GraphicsPath)` (6), `.ctor(Rectangle)` (8), `.ctor(RectangleF)`, `.ctor(RegionData)`, `Clone()`, `Dispose()` (7), `GetBounds(Graphics)`, `Intersect(GraphicsPath)`, `Intersect(Rectangle)`, `Intersect(RectangleF)`, `Intersect(Region)`, `IsEmpty(Graphics)`, `IsInfinite(Graphics)`, `IsVisible(Point)`, `IsVisible(Point, Graphics)`, `IsVisible(PointF)`, `IsVisible(PointF, Graphics)`, `IsVisible(Rectangle)`, `IsVisible(Rectangle, Graphics)`, `IsVisible(RectangleF)`, `IsVisible(RectangleF, Graphics)`, `IsVisible(float, float)`, `IsVisible(float, float, Graphics)`, `IsVisible(float, float, float, float)`, `IsVisible(float, float, float, float, Graphics)`, `IsVisible(int, int, Graphics)`, `IsVisible(int, int, int, int)`, `IsVisible(int, int, int, int, Graphics)`, `MakeEmpty()`, `MakeInfinite()`, `Translate(float, float)`, `Translate(int, int)`, `Union(GraphicsPath)` (1), `Union(Rectangle)` (5), `Union(RectangleF)`, `Union(Region)`

#### `RotateFlipType` (4)

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (16): every member; used: `Rotate270FlipNone` (1), `Rotate90FlipNone` (1), `RotateNoneFlipY` (2)

#### `Size` (4,009)

mapped

Mapped (24): every member; used: `.ctor(int, int)` (3,923), `Height` (103), `Width` (137), `op_Inequality(Size, Size)` (1)

#### `SizeF` (201)

mapped

Mapped (24): every member; used: `.ctor(float, float)` (164), `Height` (35), `ToSize()` (1), `Width` (41), `op_Inequality(SizeF, SizeF)` (1)

#### `SolidBrush` (373)

mapped: → `WinForms.Drawing.SolidBrush`

Mapped (2): every member; used: `.ctor(Color)` (217), `Color` (17)

#### `StockIconId` (3)

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (93): every member; used: `DesktopPC` (2), `Shield` (1)

#### `StockIconOptions` (1)

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (5): every member; used: `SmallIcon` (1)

#### `StringAlignment` (145)

mapped: → `WinForms.Drawing.StringAlignment`

Mapped (3): every member; used: `Center` (79), `Far` (15), `Near` (34)

#### `StringDigitSubstitute`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (4): every member

#### `StringFormat` (94)

mapped: → `WinForms.Drawing.StringFormat`; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (5):

- `DigitSubstitutionLanguage`, `DigitSubstitutionMethod`, `SetDigitSubstitution(int, StringDigitSubstitute)`: Digits are drawn as the platform draws them.
- `GetTabStops(out float)`, `SetTabStops(float, float[])`: Tabs are drawn as the platform draws them.

Mapped (14): `.ctor()` (42), `.ctor(StringFormat)` (1), `.ctor(StringFormatFlags)` (2), `.ctor(StringFormatFlags, int)`, `Alignment` (45), `Clone()`, `Dispose()` (4), `FormatFlags` (33), `GenericDefault` (1), `GenericTypographic` (4), `HotkeyPrefix`, `LineAlignment` (48), `SetMeasurableCharacterRanges(CharacterRange[])`, `Trimming` (19)

#### `StringFormatFlags` (39)

mapped: → `WinForms.Drawing.StringFormatFlags`

Mapped (9): every member; used: `DirectionRightToLeft` (13), `DirectionVertical` (5), `LineLimit` (5), `MeasureTrailingSpaces` (1), `NoWrap` (15)

#### `StringTrimming` (19)

mapped: → `WinForms.Drawing.StringTrimming`

Mapped (6): every member; used: `EllipsisCharacter` (13), `None` (6)

#### `StringUnit`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (8): every member

#### `SystemBrushes` (3)

mapped: → `WinForms.Drawing.SystemBrushes`

Mapped (34): every member; used: `Control` (2), `FromSystemColor(Color)` (1)

#### `SystemColors` (284)

mapped: → `WinForms.Drawing.SystemColors`; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (1):

- `UseAlternativeColorSet`: Dark mode follows the NativeForms theme.

Mapped (33): `ActiveBorder`, `ActiveCaption` (5), `ActiveCaptionText` (4), `AppWorkspace`, `ButtonFace` (1), `ButtonHighlight`, `ButtonShadow`, `Control` (69), `ControlDark`, `ControlDarkDark` (11), `ControlLight` (22), `ControlLightLight` (7), `ControlText` (8), `Desktop`, `GradientActiveCaption` (3), `GradientInactiveCaption` (3), `GrayText` (1), `Highlight` (8), `HighlightText` (3), `HotTrack`, `InactiveBorder` (1), `InactiveCaption` (3), `InactiveCaptionText` (3), `Info` (2), `InfoText` (1), `Menu`, `MenuBar`, `MenuHighlight`, `MenuText`, `ScrollBar` (1), `Window` (64), `WindowFrame`, `WindowText` (59)

#### `SystemFonts` (7)

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (9): every member; used: `IconTitleFont` (2), `MenuFont` (2), `MessageBoxFont` (1)

#### `SystemIcons` (6)

mapped: → `Drawing.SystemIcons`; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (2):

- `GetStockIcon(StockIconId, StockIconOptions)` (3), `GetStockIcon(StockIconId, int)`: The stock icon catalogue of Windows; the ten SystemIcons properties cover the standard ones.

Mapped (10): `Application` (2), `Asterisk`, `Error`, `Exclamation`, `Hand`, `Information`, `Question`, `Shield` (1), `Warning`, `WinLogo`

#### `SystemPens` (22)

mapped: → `WinForms.Drawing.SystemPens`

Mapped (34): every member; used: `ActiveCaptionText` (1), `ControlDark` (4), `ControlDarkDark` (5), `ControlLightLight` (2), `ControlText` (2), `GrayText` (8)

#### `TextureBrush` (3)

mapped: → `WinForms.Drawing.TextureBrush`

Mapped (20): every member; used: `.ctor(Image)` (2)

#### `ToolboxBitmapAttribute`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (10): every member; used: `.ctor(Type)` (2), `.ctor(Type, string)` (3)

### System.Drawing.Design

#### `CategoryNameCollection`

out of scope: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

Out of scope (6):

- `.ctor(CategoryNameCollection)`, `.ctor(string[])`, `Contains(string)`, `CopyTo(string[], int)`, `IndexOf(string)`, `this[int]`: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

#### `IPropertyValueUIService`

out of scope: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

Out of scope (5):

- `AddPropertyValueUIHandler(PropertyValueUIHandler)`, `GetPropertyUIValueItems(ITypeDescriptorContext, PropertyDescriptor)`, `NotifyPropertyValueUIItemsChanged()`, `PropertyUIValueItemsChanged`, `RemovePropertyValueUIHandler(PropertyValueUIHandler)`: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

#### `PaintValueEventArgs`

out of scope: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

Out of scope (5):

- `.ctor(ITypeDescriptorContext, object, Graphics, Rectangle)`, `Bounds`, `Context`, `Graphics`, `Value`: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

#### `PropertyValueUIHandler`

out of scope: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

#### `PropertyValueUIItem`

out of scope: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

Out of scope (5):

- `.ctor(Image, PropertyValueUIItemInvokeHandler, string)`, `Image`, `InvokeHandler`, `Reset()`, `ToolTip`: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

#### `PropertyValueUIItemInvokeHandler`

out of scope: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

#### `UITypeEditor` (28)

out of scope: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

Out of scope (10):

- `.ctor()`, `EditValue(IServiceProvider, object)`, `EditValue(ITypeDescriptorContext, IServiceProvider, object)` (3), `GetEditStyle()`, `GetEditStyle(ITypeDescriptorContext)` (4), `GetPaintValueSupported()`, `GetPaintValueSupported(ITypeDescriptorContext)`, `IsDropDownResizable`, `PaintValue(PaintValueEventArgs)`, `PaintValue(object, Graphics, Rectangle)`: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

#### `UITypeEditorEditStyle` (6)

out of scope: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

Out of scope (3):

- `DropDown` (2), `Modal` (1), `None`: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

### System.Drawing.Drawing2D

#### `AdjustableArrowCap`

missing: No custom caps.; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (6):

- `.ctor(float, float)`, `.ctor(float, float, bool)`, `Filled`, `Height`, `MiddleInset`, `Width`: No custom caps.

#### `Blend` (11)

mapped: → `WinForms.Drawing.Blend`

Mapped (4): every member; used: `.ctor(int)` (4), `Factors` (8), `Positions` (8)

#### `ColorBlend`

mapped: → `WinForms.Drawing.ColorBlend`

Mapped (4): every member

#### `CombineMode`

mapped: → `WinForms.Drawing.CombineMode`

Mapped (6): every member

#### `CompositingMode`

mapped: → `WinForms.Drawing.CompositingMode`

Mapped (2): every member

#### `CompositingQuality`

mapped: → `WinForms.Drawing.CompositingQuality`

Mapped (6): every member

#### `CoordinateSpace`

missing: Coordinate spaces have no counterpart.; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (3):

- `Device`, `Page`, `World`: Coordinate spaces have no counterpart.

#### `CustomLineCap`

missing: No custom caps.; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (12):

- `.ctor(GraphicsPath, GraphicsPath)`, `.ctor(GraphicsPath, GraphicsPath, LineCap)`, `.ctor(GraphicsPath, GraphicsPath, LineCap, float)`, `BaseCap`, `BaseInset`, `Clone()`, `Dispose()`, `Dispose(bool)`, `GetStrokeCaps(out LineCap, out LineCap)`, `SetStrokeCaps(LineCap, LineCap)`, `StrokeJoin`, `WidthScale`: No custom caps.

#### `DashCap`

mapped: → `WinForms.Drawing.DashCap`

Mapped (3): every member

#### `DashStyle` (70)

mapped: → `Drawing.DashStyle`

Mapped (6): every member; used: `Custom` (9), `Dash` (8), `Dot` (6), `Solid` (41)

#### `FillMode` (1)

mapped: → `Drawing.FillMode`

Mapped (2): every member; used: `Winding` (1)

#### `FlushIntention`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (2): every member

#### `GraphicsContainer`

mapped: → `WinForms.Drawing.GraphicsContainer`

#### `GraphicsPath` (158)

mapped: → `WinForms.Drawing.GraphicsPath`; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (33):

- `IsOutlineVisible(Point, Pen)`, `IsOutlineVisible(Point, Pen, Graphics)`, `IsOutlineVisible(PointF, Pen)`, `IsOutlineVisible(PointF, Pen, Graphics)`, `IsOutlineVisible(float, float, Pen)`, `IsOutlineVisible(float, float, Pen, Graphics)`, `IsOutlineVisible(int, int, Pen)`, `IsOutlineVisible(int, int, Pen, Graphics)`: No hit test against a widened outline.
- `ClearMarkers()`, `SetMarkers()`: No markers.
- `Reverse()`: No reversal.
- `Warp(PointF[], RectangleF)`, `Warp(PointF[], RectangleF, Matrix)`, `Warp(PointF[], RectangleF, Matrix, WarpMode)`, `Warp(PointF[], RectangleF, Matrix, WarpMode, float)`, `Warp(ReadOnlySpan<PointF>, RectangleF, Matrix, WarpMode, float)`: No warping.
- `Widen(Pen)`, `Widen(Pen, Matrix)`, `Widen(Pen, Matrix, float)`: No widening.
- `GetPathTypes(Span<byte>)`, `PathData`, `PathTypes`: Points carry no types once flattened.
- `AddString(string, FontFamily, int, float, Point, StringFormat)`, `AddString(string, FontFamily, int, float, PointF, StringFormat)`, `AddString(string, FontFamily, int, float, Rectangle, StringFormat)`, `AddString(string, FontFamily, int, float, RectangleF, StringFormat)`: Text outlines have no counterpart.
- `GetPathPoints(Span<PointF>)`: Use PathPoints.
- `.ctor(PointF[], byte[])`, `.ctor(PointF[], byte[], FillMode)`, `.ctor(Point[], byte[])`, `.ctor(Point[], byte[], FillMode)`, `.ctor(ReadOnlySpan<Point>, ReadOnlySpan<byte>, FillMode)`, `.ctor(ReadOnlySpan<PointF>, ReadOnlySpan<byte>, FillMode)`: `WinForms.Drawing.GraphicsPath` has no such member

Mapped (85): `.ctor()` (32), `.ctor(FillMode)`, `AddArc(Rectangle, float, float)` (13), `AddArc(RectangleF, float, float)` (8), `AddArc(float, float, float, float, float, float)` (8), `AddArc(int, int, int, int, float, float)` (8), `AddBezier(Point, Point, Point, Point)`, `AddBezier(PointF, PointF, PointF, PointF)`, `AddBezier(float, float, float, float, float, float, float, float)`, `AddBezier(int, int, int, int, int, int, int, int)`, `AddBeziers(params PointF[])`, `AddBeziers(params Point[])`, `AddBeziers(params ReadOnlySpan<Point>)`, `AddBeziers(params ReadOnlySpan<PointF>)`, `AddClosedCurve(PointF[], float)`, `AddClosedCurve(Point[], float)`, `AddClosedCurve(ReadOnlySpan<Point>, float)`, `AddClosedCurve(ReadOnlySpan<PointF>, float)`, `AddClosedCurve(params PointF[])`, `AddClosedCurve(params Point[])`, `AddClosedCurve(params ReadOnlySpan<Point>)`, `AddClosedCurve(params ReadOnlySpan<PointF>)`, `AddCurve(PointF[], float)`, `AddCurve(PointF[], int, int, float)`, `AddCurve(Point[], float)`, `AddCurve(Point[], int, int, float)`, `AddCurve(ReadOnlySpan<Point>)`, `AddCurve(ReadOnlySpan<Point>, float)`, `AddCurve(ReadOnlySpan<PointF>, float)`, `AddCurve(params PointF[])`, `AddCurve(params Point[])`, `AddCurve(params ReadOnlySpan<PointF>)`, `AddEllipse(Rectangle)`, `AddEllipse(RectangleF)` (2), `AddEllipse(float, float, float, float)`, `AddEllipse(int, int, int, int)`, `AddLine(Point, Point)`, `AddLine(PointF, PointF)`, `AddLine(float, float, float, float)` (8), `AddLine(int, int, int, int)` (137), `AddLines(params PointF[])`, `AddLines(params Point[])` (3), `AddLines(params ReadOnlySpan<Point>)`, `AddLines(params ReadOnlySpan<PointF>)`, `AddPath(GraphicsPath, bool)` (8), `AddPie(Rectangle, float, float)`, `AddPie(float, float, float, float, float, float)`, `AddPie(int, int, int, int, float, float)`, `AddPolygon(params PointF[])` (2), `AddPolygon(params Point[])`, `AddPolygon(params ReadOnlySpan<Point>)`, `AddPolygon(params ReadOnlySpan<PointF>)`, `AddRectangle(Rectangle)` (14), `AddRectangle(RectangleF)` (1), `AddRectangles(params ReadOnlySpan<Rectangle>)`, `AddRectangles(params ReadOnlySpan<RectangleF>)`, `AddRectangles(params RectangleF[])`, `AddRectangles(params Rectangle[])`, `AddRoundedRectangle(Rectangle, Size)`, `AddRoundedRectangle(RectangleF, SizeF)`, `Clone()` (1), `CloseAllFigures()`, `CloseFigure()` (8), `Dispose()` (1), `FillMode`, `Flatten()`, `Flatten(Matrix)`, `Flatten(Matrix, float)`, `GetBounds()` (9), `GetBounds(Matrix)`, `GetBounds(Matrix, Pen)`, `GetLastPoint()`, `IsVisible(Point)` (7), `IsVisible(Point, Graphics)`, `IsVisible(PointF)` (1), `IsVisible(PointF, Graphics)`, `IsVisible(float, float)`, `IsVisible(float, float, Graphics)`, `IsVisible(int, int)`, `IsVisible(int, int, Graphics)`, `PathPoints`, `PointCount`, `Reset()` (8), `StartFigure()`, `Transform(Matrix)` (3)

#### `GraphicsPathIterator`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (15): every member

#### `GraphicsState` (3)

mapped: → `WinForms.Drawing.GraphicsState`

#### `HatchBrush` (3)

mapped: → `WinForms.Drawing.HatchBrush`

Mapped (5): every member; used: `.ctor(HatchStyle, Color, Color)` (2)

#### `HatchStyle` (2)

mapped: → `WinForms.Drawing.HatchStyle`

Mapped (56): every member; used: `DiagonalCross` (1), `OutlinedDiamond` (1)

#### `InterpolationMode`

mapped: → `WinForms.Drawing.InterpolationMode`

Mapped (9): every member

#### `LineCap` (8)

mapped: → `WinForms.Drawing.LineCap`

Mapped (11): every member; used: `ArrowAnchor` (5), `NoAnchor` (3)

#### `LineJoin`

mapped: → `WinForms.Drawing.LineJoin`

Mapped (4): every member

#### `LinearGradientBrush` (42)

mapped: → `WinForms.Drawing.LinearGradientBrush`; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (17):

- `MultiplyTransform(Matrix)`, `MultiplyTransform(Matrix, MatrixOrder)`, `ResetTransform()`, `RotateTransform(float)`, `RotateTransform(float, MatrixOrder)`, `ScaleTransform(float, float)`, `ScaleTransform(float, float, MatrixOrder)`, `Transform`, `TranslateTransform(float, float)`, `TranslateTransform(float, float, MatrixOrder)`: No brush transforms.
- `SetBlendTriangularShape(float)`, `SetBlendTriangularShape(float, float)`, `SetSigmaBellShape(float)`, `SetSigmaBellShape(float, float)`: Only linear blends.
- `InterpolationColors`: Only two colours.
- `Blend` (3): Only two-colour linear blends.
- `WrapMode`: The gradient is clamped at the brush's rectangle.

Mapped (11): `.ctor(Point, Point, Color, Color)` (2), `.ctor(PointF, PointF, Color, Color)`, `.ctor(Rectangle, Color, Color, LinearGradientMode)` (14), `.ctor(Rectangle, Color, Color, float)` (6), `.ctor(Rectangle, Color, Color, float, bool)`, `.ctor(RectangleF, Color, Color, LinearGradientMode)` (1), `.ctor(RectangleF, Color, Color, float)`, `.ctor(RectangleF, Color, Color, float, bool)`, `GammaCorrection`, `LinearColors`, `Rectangle`

#### `LinearGradientMode` (36)

mapped: → `WinForms.Drawing.LinearGradientMode`

Mapped (4): every member; used: `Horizontal` (3), `Vertical` (11)

#### `Matrix` (52)

mapped: → `WinForms.Drawing.Matrix`; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (6):

- `MatrixElements`: Use Elements.
- `VectorTransformPoints(params Point[])`, `VectorTransformPoints(params ReadOnlySpan<Point>)`: Use TransformVectors.
- `.ctor(Matrix3x2)`, `.ctor(Rectangle, params Point[])` (3), `.ctor(RectangleF, params PointF[])`: `WinForms.Drawing.Matrix` has no such member

Mapped (31): `.ctor()` (17), `.ctor(float, float, float, float, float, float)`, `Clone()`, `Dispose()` (2), `Elements`, `Invert()` (1), `IsIdentity`, `IsInvertible`, `Multiply(Matrix)` (2), `Multiply(Matrix, MatrixOrder)`, `OffsetX`, `OffsetY`, `Reset()` (5), `Rotate(float)`, `Rotate(float, MatrixOrder)`, `RotateAt(float, PointF)` (8), `RotateAt(float, PointF, MatrixOrder)`, `Scale(float, float)` (7), `Scale(float, float, MatrixOrder)`, `Shear(float, float)`, `Shear(float, float, MatrixOrder)`, `TransformPoints(params PointF[])` (5), `TransformPoints(params Point[])`, `TransformPoints(params ReadOnlySpan<Point>)`, `TransformPoints(params ReadOnlySpan<PointF>)`, `TransformVectors(params PointF[])`, `TransformVectors(params Point[])`, `TransformVectors(params ReadOnlySpan<Point>)`, `TransformVectors(params ReadOnlySpan<PointF>)`, `Translate(float, float)` (9), `Translate(float, float, MatrixOrder)`

#### `MatrixOrder`

mapped: → `WinForms.Drawing.MatrixOrder`

Mapped (2): every member

#### `PathData`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (3): every member

#### `PathGradientBrush` (4)

mapped: → `WinForms.Drawing.PathGradientBrush`

Mapped (31): every member; used: `.ctor(GraphicsPath)` (2), `CenterColor` (2), `SurroundColors` (2)

#### `PathPointType`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (8): every member

#### `PenAlignment`

missing: Strokes are centred.; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (5):

- `Center`, `Inset`, `Left`, `Outset`, `Right`: Strokes are centred.

#### `PenType`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (5): every member

#### `PixelOffsetMode`

mapped: → `WinForms.Drawing.PixelOffsetMode`

Mapped (6): every member

#### `QualityMode`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (4): every member

#### `RegionData`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (1): every member

#### `SmoothingMode` (40)

mapped: → `WinForms.Drawing.SmoothingMode`

Mapped (6): every member; used: `AntiAlias` (16), `Default` (1), `HighQuality` (8), `HighSpeed` (1), `None` (12)

#### `WarpMode`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (2): every member

#### `WrapMode`

mapped: → `WinForms.Drawing.WrapMode`

Mapped (5): every member

### System.Drawing.Imaging

#### `BitmapData` (6)

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (7): every member; used: `Scan0` (6), `Stride` (6)

#### `CachedBitmap`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (2): every member

#### `ColorAdjustType` (3)

mapped: → `WinForms.Drawing.ColorAdjustType`

Mapped (7): every member; used: `Bitmap` (2), `Default` (1)

#### `ColorChannelFlag`

mapped: → `WinForms.Drawing.ColorChannelFlag`

Mapped (5): every member

#### `ColorMap` (19)

mapped: → `WinForms.Drawing.ColorMap`

Mapped (3): every member; used: `.ctor()` (8), `NewColor` (8), `OldColor` (8)

#### `ColorMapType`

mapped: → `WinForms.Drawing.ColorMapType`

Mapped (2): every member

#### `ColorMatrix`

mapped: → `WinForms.Drawing.ColorMatrix`

Mapped (29): every member

#### `ColorMatrixFlag`

mapped: → `WinForms.Drawing.ColorMatrixFlag`

Mapped (3): every member

#### `ColorMode`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (2): every member

#### `ColorPalette`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (5): every member

#### `DitherType`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (10): every member

#### `EmfPlusRecordType`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (253): every member

#### `EmfType`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (3): every member

#### `Encoder`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (15): every member

#### `EncoderParameter`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (22): every member

#### `EncoderParameterValueType`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (9): every member

#### `EncoderParameters`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (4): every member

#### `EncoderValue`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (24): every member

#### `FrameDimension`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (5): every member

#### `ImageAttributes` (36)

mapped: → `WinForms.Drawing.ImageAttributes`

Out of scope (9):

- `ClearOutputChannel()`, `ClearOutputChannel(ColorAdjustType)`, `ClearOutputChannelColorProfile()`, `ClearOutputChannelColorProfile(ColorAdjustType)`, `GetAdjustedPalette(ColorPalette, ColorAdjustType)`, `SetOutputChannel(ColorChannelFlag)`, `SetOutputChannel(ColorChannelFlag, ColorAdjustType)`, `SetOutputChannelColorProfile(string)`, `SetOutputChannelColorProfile(string, ColorAdjustType)`: CMYK output channels, ICC profiles and indexed palettes; every backend draws 32-bit ARGB

Mapped (42): `.ctor()` (17), `ClearBrushRemapTable()`, `ClearColorKey()`, `ClearColorKey(ColorAdjustType)`, `ClearColorMatrix()`, `ClearColorMatrix(ColorAdjustType)`, `ClearGamma()`, `ClearGamma(ColorAdjustType)`, `ClearNoOp()`, `ClearNoOp(ColorAdjustType)`, `ClearRemapTable()`, `ClearRemapTable(ColorAdjustType)`, `ClearThreshold()`, `ClearThreshold(ColorAdjustType)`, `Clone()`, `Dispose()` (2), `SetBrushRemapTable(params ColorMap[])`, `SetBrushRemapTable(params ReadOnlySpan<(Color OldColor, Color NewColor)>)`, `SetBrushRemapTable(params ReadOnlySpan<ColorMap>)`, `SetColorKey(Color, Color)`, `SetColorKey(Color, Color, ColorAdjustType)` (3), `SetColorMatrices(ColorMatrix, ColorMatrix)`, `SetColorMatrices(ColorMatrix, ColorMatrix, ColorMatrixFlag)`, `SetColorMatrices(ColorMatrix, ColorMatrix, ColorMatrixFlag, ColorAdjustType)`, `SetColorMatrix(ColorMatrix)`, `SetColorMatrix(ColorMatrix, ColorMatrixFlag)`, `SetColorMatrix(ColorMatrix, ColorMatrixFlag, ColorAdjustType)`, `SetGamma(float)`, `SetGamma(float, ColorAdjustType)`, `SetNoOp()`, `SetNoOp(ColorAdjustType)`, `SetRemapTable(ColorAdjustType, params ReadOnlySpan<(Color OldColor, Color NewColor)>)`, `SetRemapTable(ColorAdjustType, params ReadOnlySpan<ColorMap>)`, `SetRemapTable(ColorMap[], ColorAdjustType)`, `SetRemapTable(params ColorMap[])` (6), `SetRemapTable(params ReadOnlySpan<(Color OldColor, Color NewColor)>)`, `SetRemapTable(params ReadOnlySpan<ColorMap>)`, `SetThreshold(float)`, `SetThreshold(float, ColorAdjustType)`, `SetWrapMode(WrapMode)`, `SetWrapMode(WrapMode, Color)`, `SetWrapMode(WrapMode, Color, bool)`

#### `ImageCodecFlags`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (9): every member

#### `ImageCodecInfo`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (13): every member

#### `ImageFlags`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (14): every member

#### `ImageFormat` (7)

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (14): every member; used: `Bmp` (4), `Png` (1), `Tiff` (1)

#### `ImageLockMode` (6)

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (4): every member; used: `ReadOnly` (4), `WriteOnly` (2)

#### `MetaHeader`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (8): every member

#### `Metafile`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (46): every member

#### `MetafileFrameUnit`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (6): every member

#### `MetafileHeader`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (18): every member

#### `MetafileType`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (6): every member

#### `PaletteFlags`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (3): every member

#### `PaletteType`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (9): every member

#### `PixelFormat` (8)

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (23): every member; used: `Format32bppArgb` (8)

#### `PlayRecordCallback`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

#### `PropertyItem`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (4): every member

#### `WmfPlaceableFileHeader`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (10): every member

### System.Drawing.Imaging.Effects

#### `BlackSaturationCurveEffect`

missing: no NativeForms counterpart; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (2): every member

#### `BlurEffect`

missing: no NativeForms counterpart; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (3): every member

#### `BrightnessContrastEffect`

missing: no NativeForms counterpart; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (3): every member

#### `ColorBalanceEffect`

missing: no NativeForms counterpart; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (4): every member

#### `ColorCurveEffect`

missing: no NativeForms counterpart; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (1): every member

#### `ColorLookupTableEffect`

missing: no NativeForms counterpart; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (6): every member

#### `ColorMatrixEffect`

missing: no NativeForms counterpart; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (2): every member

#### `ContrastCurveEffect`

missing: no NativeForms counterpart; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (2): every member

#### `CurveChannel`

missing: no NativeForms counterpart; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (4): every member

#### `DensityCurveEffect`

missing: no NativeForms counterpart; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (2): every member

#### `Effect`

missing: no NativeForms counterpart; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (2): every member

#### `ExposureCurveEffect`

missing: no NativeForms counterpart; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (2): every member

#### `GrayScaleEffect`

missing: no NativeForms counterpart; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (1): every member

#### `HighlightCurveEffect`

missing: no NativeForms counterpart; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (2): every member

#### `InvertEffect`

missing: no NativeForms counterpart; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (1): every member

#### `LevelsEffect`

missing: no NativeForms counterpart; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (4): every member

#### `MidtoneCurveEffect`

missing: no NativeForms counterpart; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (2): every member

#### `SepiaEffect`

missing: no NativeForms counterpart; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (1): every member

#### `ShadowCurveEffect`

missing: no NativeForms counterpart; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (2): every member

#### `SharpenEffect`

missing: no NativeForms counterpart; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (3): every member

#### `TintEffect`

missing: no NativeForms counterpart; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (4): every member

#### `VividEffect`

missing: no NativeForms counterpart; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (1): every member

#### `WhiteSaturationCurveEffect`

missing: no NativeForms counterpart; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (2): every member

### System.Drawing.Interop

#### `LOGFONT`

out of scope: Win32 interop structures for P/Invoke

Out of scope (14):

- `lfCharSet`, `lfClipPrecision`, `lfEscapement`, `lfFaceName`, `lfHeight`, `lfItalic`, `lfOrientation`, `lfOutPrecision`, `lfPitchAndFamily`, `lfQuality`, `lfStrikeOut`, `lfUnderline`, `lfWeight`, `lfWidth`: Win32 interop structures for P/Invoke

#### `LOGFONT.<_lfFaceName>e__FixedBuffer`

out of scope: Win32 interop structures for P/Invoke

Out of scope (1):

- `FixedElementField`: Win32 interop structures for P/Invoke

### System.Drawing.Printing

#### `Duplex`

mapped: → `Printing.Duplex`

Mapped (4): every member

#### `InvalidPrinterException`

mapped: → `Printing.InvalidPrinterException`

Mapped (2): every member

#### `Margins` (1)

mapped: → `Printing.Margins`

Mapped (9): every member; used: `.ctor(int, int, int, int)` (1)

#### `MarginsConverter`

missing: no NativeForms counterpart; missing ones: Printing (#767)

Missing (1): every member

#### `PageSettings`

mapped: → `Printing.PageSettings`; missing ones: Printing (#767)

Missing (4):

- `CopyToHdevmode(nint)`, `PaperSource`, `PrinterResolution`, `SetHdevmode(nint)`

Mapped (12): `.ctor()`, `.ctor(PrinterSettings)`, `Bounds`, `Clone()`, `Color`, `HardMarginX`, `HardMarginY`, `Landscape`, `Margins`, `PaperSize`, `PrintableArea`, `PrinterSettings`

#### `PaperKind`

mapped: → `Printing.PaperKind`; missing ones: Printing (#767)

Missing (100):

- `A2`, `A3Extra`, `A3ExtraTransverse`, `A3Rotated`, `A3Transverse`, `A4Extra`, `A4Plus`, `A4Rotated`, `A4Small`, `A4Transverse`, `A5Extra`, `A5Rotated`, `A5Transverse`, `A6Rotated`, `APlus`, `B4Envelope`, `B4JisRotated`, `B5Envelope`, `B5Extra`, `B5JisRotated`, `B5Transverse`, `B6Envelope`, `B6Jis`, `B6JisRotated`, `BPlus`, `C3Envelope`, `C4Envelope`, `C65Envelope`, `C6Envelope`, `CSheet`, `DSheet`, `ESheet`, `GermanLegalFanfold`, `GermanStandardFanfold`, `InviteEnvelope`, `IsoB4`, `ItalyEnvelope`, `JapaneseDoublePostcard`, `JapaneseDoublePostcardRotated`, `JapaneseEnvelopeChouNumber3`, `JapaneseEnvelopeChouNumber3Rotated`, `JapaneseEnvelopeChouNumber4`, `JapaneseEnvelopeChouNumber4Rotated`, `JapaneseEnvelopeKakuNumber2`, `JapaneseEnvelopeKakuNumber2Rotated`, `JapaneseEnvelopeKakuNumber3`, `JapaneseEnvelopeKakuNumber3Rotated`, `JapaneseEnvelopeYouNumber4`, `JapaneseEnvelopeYouNumber4Rotated`, `JapanesePostcard`, `JapanesePostcardRotated`, `LegalExtra`, `LetterExtra`, `LetterExtraTransverse`, `LetterPlus`, `LetterRotated`, `LetterSmall`, `LetterTransverse`, `MonarchEnvelope`, `Note`, `Number11Envelope`, `Number12Envelope`, `Number14Envelope`, `Number9Envelope`, `PersonalEnvelope`, `Prc16K`, `Prc16KRotated`, `Prc32K`, `Prc32KBig`, `Prc32KBigRotated`, `Prc32KRotated`, `PrcEnvelopeNumber1`, `PrcEnvelopeNumber10`, `PrcEnvelopeNumber10Rotated`, `PrcEnvelopeNumber1Rotated`, `PrcEnvelopeNumber2`, `PrcEnvelopeNumber2Rotated`, `PrcEnvelopeNumber3`, `PrcEnvelopeNumber3Rotated`, `PrcEnvelopeNumber4`, `PrcEnvelopeNumber4Rotated`, `PrcEnvelopeNumber5`, `PrcEnvelopeNumber5Rotated`, `PrcEnvelopeNumber6`, `PrcEnvelopeNumber6Rotated`, `PrcEnvelopeNumber7`, `PrcEnvelopeNumber7Rotated`, `PrcEnvelopeNumber8`, `PrcEnvelopeNumber8Rotated`, `PrcEnvelopeNumber9`, `PrcEnvelopeNumber9Rotated`, `Quarto`, `Standard10x11`, `Standard10x14`, `Standard11x17`, `Standard12x11`, `Standard15x11`, `Standard9x11`, `TabloidExtra`, `USStandardFanfold`

Mapped (17): `A3`, `A4`, `A5`, `A6`, `B4`, `B5`, `C5Envelope`, `Custom`, `DLEnvelope`, `Executive`, `Folio`, `Ledger`, `Legal`, `Letter`, `Number10Envelope`, `Statement`, `Tabloid`

#### `PaperSize`

mapped: → `Printing.PaperSize`

Mapped (7): every member

#### `PaperSource`

missing: no NativeForms counterpart; missing ones: Printing (#767)

Missing (4): every member

#### `PaperSourceKind`

missing: no NativeForms counterpart; missing ones: Printing (#767)

Missing (14): every member

#### `PreviewPageInfo`

missing: no NativeForms counterpart; missing ones: Printing (#767)

Missing (3): every member

#### `PreviewPrintController`

missing: no NativeForms counterpart; missing ones: Printing (#767)

Missing (3): every member

#### `PrintAction`

mapped: → `Printing.PrintAction`

Mapped (3): every member

#### `PrintController`

missing: no NativeForms counterpart; missing ones: Printing (#767)

Missing (6): every member

#### `PrintDocument` (13)

mapped: → `Printing.PrintDocument`; missing ones: Printing (#767)

Missing (1):

- `PrintController`

Mapped (14): `.ctor()` (8), `BeginPrint`, `DefaultPageSettings`, `DocumentName` (4), `EndPrint` (1), `OnBeginPrint(PrintEventArgs)`, `OnEndPrint(PrintEventArgs)`, `OnPrintPage(PrintPageEventArgs)`, `OnQueryPageSettings(QueryPageSettingsEventArgs)`, `OriginAtMargins`, `Print()` (4), `PrintPage` (4), `PrinterSettings`, `QueryPageSettings`

#### `PrintEventArgs` (1)

mapped: → `Printing.PrintEventArgs`

Mapped (2): every member

#### `PrintEventHandler` (1)

mapped: → `System.EventHandler<Printing.PrintEventArgs>`

#### `PrintPageEventArgs` (6)

mapped: → `Printing.PrintPageEventArgs`

Mapped (7): every member; used: `Graphics` (11), `HasMorePages` (5), `MarginBounds` (15)

#### `PrintPageEventHandler` (7)

mapped: → `System.EventHandler<Printing.PrintPageEventArgs>`

#### `PrintRange`

mapped: → `Printing.PrintRange`

Mapped (4): every member

#### `PrinterResolution` (2)

missing: no NativeForms counterpart; missing ones: Printing (#767)

Missing (4): every member; used: `Kind` (2)

#### `PrinterResolutionKind` (1)

missing: no NativeForms counterpart; missing ones: Printing (#767)

Missing (5): every member; used: `Low` (1)

#### `PrinterSettings`

mapped: → `Printing.PrinterSettings`; missing ones: Printing (#767)

Missing (19):

- `CanDuplex`, `CreateMeasurementGraphics()`, `CreateMeasurementGraphics(PageSettings)`, `CreateMeasurementGraphics(PageSettings, bool)`, `CreateMeasurementGraphics(bool)`, `GetHdevmode()`, `GetHdevmode(PageSettings)`, `GetHdevnames()`, `IsDirectPrintingSupported(Image)`, `IsDirectPrintingSupported(ImageFormat)`, `IsPlotter`, `LandscapeAngle`, `MaximumCopies`, `PaperSizes`, `PaperSources`, `PrinterResolutions`, `SetHdevmode(nint)`, `SetHdevnames(nint)`, `SupportsColor`

Mapped (17): `.ctor()`, `Clone()`, `Collate`, `Copies`, `DefaultPageSettings`, `Duplex`, `FromPage`, `InstalledPrinters`, `IsDefaultPrinter`, `IsValid`, `MaximumPage`, `MinimumPage`, `PrintFileName`, `PrintRange`, `PrintToFile`, `PrinterName`, `ToPage`

#### `PrinterSettings.PaperSizeCollection`

missing: no NativeForms counterpart; missing ones: Printing (#767)

Missing (6): every member

#### `PrinterSettings.PaperSourceCollection`

missing: no NativeForms counterpart; missing ones: Printing (#767)

Missing (6): every member

#### `PrinterSettings.PrinterResolutionCollection`

missing: no NativeForms counterpart; missing ones: Printing (#767)

Missing (6): every member

#### `PrinterSettings.StringCollection`

missing: no NativeForms counterpart; missing ones: Printing (#767)

Missing (6): every member

#### `PrinterUnit`

missing: no NativeForms counterpart; missing ones: Printing (#767)

Missing (4): every member

#### `PrinterUnitConvert`

missing: no NativeForms counterpart; missing ones: Printing (#767)

Missing (6): every member

#### `QueryPageSettingsEventArgs`

mapped: → `Printing.QueryPageSettingsEventArgs`

Mapped (2): every member

#### `QueryPageSettingsEventHandler`

mapped: → `System.EventHandler<Printing.QueryPageSettingsEventArgs>`

#### `StandardPrintController`

missing: no NativeForms counterpart; missing ones: Printing (#767)

Missing (1): every member

### System.Drawing.Text

#### `FontCollection`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (3): every member; used: `Families` (1)

#### `GenericFontFamilies`

mapped: → `WinForms.Drawing.GenericFontFamilies`

Mapped (3): every member

#### `HotkeyPrefix`

mapped: → `WinForms.Drawing.HotkeyPrefix`

Mapped (3): every member

#### `InstalledFontCollection`

missing: Fonts come from the platform.; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (1):

- `.ctor()`: Fonts come from the platform.

#### `PrivateFontCollection` (2)

missing: Fonts come from the platform.; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (3):

- `.ctor()` (1), `AddFontFile(string)`, `AddMemoryFont(nint, int)` (1): Fonts come from the platform.

#### `TextRenderingHint` (15)

mapped: → `WinForms.Drawing.TextRenderingHint`

Mapped (6): every member; used: `AntiAlias` (8), `AntiAliasGridFit` (3), `ClearTypeGridFit` (4)

### System.Resources

#### `ResXDataNode`

missing: no NativeForms counterpart; missing ones: Remaining controls and types (#771)

Missing (12): every member

#### `ResXFileRef`

missing: no NativeForms counterpart; missing ones: Remaining controls and types (#771)

Missing (5): every member

#### `ResXFileRef.Converter`

missing: no NativeForms counterpart; missing ones: Remaining controls and types (#771)

Missing (1): every member

#### `ResXResourceReader`

missing: no NativeForms counterpart; missing ones: Remaining controls and types (#771)

Missing (18): every member

#### `ResXResourceSet`

missing: no NativeForms counterpart; missing ones: Remaining controls and types (#771)

Missing (2): every member

#### `ResXResourceWriter`

missing: no NativeForms counterpart; missing ones: Remaining controls and types (#771)

Missing (26): every member

### System.Windows.Forms

#### `AccessibleEvents`

missing: no `AccessibleEvents` in NativeForms; missing ones: Accessibility objects (#269)

Missing (42): every member

#### `AccessibleNavigation`

missing: no `AccessibleNavigation` in NativeForms; missing ones: Accessibility objects (#269)

Missing (8): every member

#### `AccessibleObject` (19)

mapped: → `AccessibleObject`; missing ones: Accessibility objects (#269)

Missing (11):

- `GetSelected()`, `HitTest(int, int)` (2), `KeyboardShortcut`, `Navigate(AccessibleNavigation)`, `RaiseAutomationNotification(AutomationNotificationKind, AutomationNotificationProcessing, string)`, `RaiseLiveRegionChanged()`, `Select(AccessibleSelection)`, `UseStdAccessibleObjects(nint)`, `UseStdAccessibleObjects(nint, int)`
- `Name (set)`, `Value (set)`: an assignment: NativeForms has no setter

Mapped (15): `.ctor()`, `Bounds` (3), `DefaultAction`, `Description`, `DoDefaultAction()`, `GetChild(int)` (3), `GetChildCount()` (3), `GetFocused()`, `GetHelpTopic(out string)`, `Help`, `Name` (2), `Parent` (3), `Role` (5), `State`, `Value`

#### `AccessibleRole` (13)

mapped: → `AccessibleRole`; missing ones: Accessibility objects (#269)

Missing (37):

- `Alert`, `Animation`, `Application`, `Border`, `Caret`, `Cell`, `Character`, `Chart`, `Client`, `Clock`, `Column`, `ColumnHeader`, `Cursor`, `Diagram`, `Dial`, `Dialog`, `Document`, `Equation`, `Grip`, `HelpBalloon`, `HotkeyField`, `Indicator` (1), `IpAddress`, `MenuPopup`, `None`, `OutlineButton`, `OutlineItem`, `PropertyPage`, `Row`, `RowHeader`, `Separator`, `Sound`, `SpinButton`, `StatusBar`, `TitleBar`, `ToolTip`, `WhiteSpace`: no NativeForms value

Mapped (29): `ButtonDropDown`, `ButtonDropDownGrid`, `ButtonMenu`, `CheckButton` (1), `ComboBox`, `Default`, `DropList`, `Graphic`, `Grouping`, `Link`, `List`, `ListItem`, `MenuBar`, `MenuItem`, `Outline`, `PageTab` (2), `PageTabList` (2), `Pane`, `ProgressBar`, `PushButton`, `RadioButton`, `ScrollBar`, `Slider`, `SplitButton`, `StaticText`, `Table` (1), `Text`, `ToolBar`, `Window` (1)

#### `AccessibleSelection`

missing: no `AccessibleSelection` in NativeForms; missing ones: Accessibility objects (#269)

Missing (6): every member

#### `AccessibleStates`

mapped: → `AccessibleStates`; missing ones: Accessibility objects (#269)

Missing (19):

- `AlertHigh`, `AlertLow`, `AlertMedium`, `Animated`, `Busy`, `Default`, `ExtSelectable`, `Floating`, `HasPopup`, `HotTracked`, `Indeterminate`, `Linked`, `Marqueed`, `Moveable`, `Protected`, `SelfVoicing`, `Sizeable`, `Traversed`, `Valid`

Mapped (15): `Checked`, `Collapsed`, `Expanded`, `Focusable`, `Focused`, `Invisible`, `Mixed`, `MultiSelectable`, `None`, `Offscreen`, `Pressed`, `ReadOnly`, `Selectable`, `Selected`, `Unavailable`

#### `AmbientProperties`

missing: no `AmbientProperties` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (5): every member

#### `AnchorStyles` (741)

mapped: → `AnchorStyles`

Mapped (5): every member; used: `Bottom` (66), `Left` (161), `None` (3), `Right` (170), `Top` (160)

#### `Appearance` (15)

mapped: → `Appearance`

Mapped (2): every member; used: `Button` (11)

#### `Application` (168)

mapped: → `Application`; missing ones: Application, input and system services (#769)

Missing (25):

- `AllowQuit`, `ColorMode`, `CommonAppDataPath`, `CommonAppDataRegistry`, `CurrentCulture`, `CurrentInputLanguage`, `EnterThreadModal`, `FilterMessage(ref Message)`, `HighDpiMode`, `IsDarkModeEnabled`, `LeaveThreadModal`, `LocalUserAppDataPath`, `RaiseIdle(EventArgs)`, `RegisterMessageLoop(Application.MessageLoopCallback)`, `Restart()`, `SafeTopLevelCaptionFormat`, `SetColorMode(SystemColorMode)` (1), `SetDefaultFont(Font)`, `SetSuspendState(PowerState, bool, bool)`, `SystemColorMode`, `UnregisterMessageLoop()`, `UseVisualStyles`, `UserAppDataPath`, `UserAppDataRegistry`, `VisualStyleState`

Out of scope (1):

- `OleRequired()`: COM OLE initialization of the UI thread; no backend needs it

Rewritten (6):

- `SetCompatibleTextRenderingDefault(bool)` (28): dropped: the backend renders text
- `SetHighDpiMode(HighDpiMode)` (7): dropped: the backend supplies high DPI
- `EnableVisualStyles()` (30): dropped: the backend supplies the theme
- `Run()`, `Run(ApplicationContext)` (3), `Run(Form)` (38): the Win32, GTK and Cocoa backends are registered before the form runs

Mapped (22): `AddMessageFilter(IMessageFilter)` (5), `ApplicationExit` (1), `CompanyName`, `DoEvents()` (5), `ExecutablePath` (9), `Exit()` (12), `Exit(CancelEventArgs)`, `ExitThread()`, `Idle` (2), `MessageLoop` (1), `OnThreadException(Exception)`, `OpenForms` (1), `ProductName` (4), `ProductVersion` (1), `RemoveMessageFilter(IMessageFilter)` (1), `RenderWithVisualStyles` (3), `SetUnhandledExceptionMode(UnhandledExceptionMode)` (1), `SetUnhandledExceptionMode(UnhandledExceptionMode, bool)`, `StartupPath` (11), `ThreadException` (2), `ThreadExit`, `UseWaitCursor`

#### `Application.MessageLoopCallback`

missing: no `MessageLoopCallback` in NativeForms; missing ones: Application, input and system services (#769)

#### `ApplicationContext` (3)

mapped: → `ApplicationContext`

Mapped (10): every member; used: `.ctor(Form)` (1), `ExitThread()` (1), `ExitThreadCore()` (2), `MainForm` (1), `OnMainFormClosed(object, EventArgs)` (2)

#### `ArrangeDirection`

missing: no `ArrangeDirection` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (4): every member

#### `ArrangeStartingPosition`

missing: no `ArrangeStartingPosition` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (5): every member

#### `ArrowDirection`

mapped: → `ArrowDirection`

Mapped (4): every member

#### `AutoCompleteMode`

mapped: → `AutoCompleteMode`

Mapped (4): every member

#### `AutoCompleteSource`

mapped: → `AutoCompleteSource`

Mapped (9): every member

#### `AutoCompleteStringCollection`

mapped: → `AutoCompleteStringCollection`; missing ones: Text editing (TextBoxBase, RichTextBox, MaskedTextBox, IME) (#766)

Missing (2):

- `CollectionChanged`, `OnCollectionChanged(CollectionChangeEventArgs)`

Mapped (16): `.ctor()`, `Add(string)`, `AddRange(params string[])`, `Clear()`, `Contains(string)`, `CopyTo(string[], int)`, `Count`, `GetEnumerator()`, `IndexOf(string)`, `Insert(int, string)`, `IsReadOnly`, `IsSynchronized`, `Remove(string)`, `RemoveAt(int)`, `SyncRoot`, `this[int]`

#### `AutoScaleMode` (173)

mapped: → `AutoScaleMode`

Mapped (4): every member; used: `Dpi` (18), `Font` (154), `None` (1)

#### `AutoSizeMode` (15)

mapped: → `AutoSizeMode`

Mapped (2): every member; used: `GrowAndShrink` (15)

#### `AutoValidate`

mapped: → `AutoValidate`

Mapped (4): every member

#### `AxHost` (1)

out of scope: ActiveX hosting through COM, Windows only; NativeForms hosts no ActiveX controls

Out of scope (86):

- `.ctor(string)`, `.ctor(string, int)`, `AttachInterfaces()`, `BackColorChanged`, `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `BeginInit()`, `BindingContextChanged`, `ChangeUICues`, `Click`, `ContainingControl`, `CreateInstanceCore(Guid)`, `CreateSink()`, `CursorChanged`, `DetachSink()`, `DoVerb(int)`, `DoubleClick`, `DragDrop`, `DragEnter`, `DragLeave`, `DragOver`, `DrawToBitmap(Bitmap, Rectangle)`, `EditMode`, `Enabled`, `EnabledChanged`, `EndInit()`, `FontChanged`, `ForeColorChanged`, `GetColorFromOleColor(uint)`, `GetFontFromIFont(object)`, `GetFontFromIFontDisp(object)`, `GetIFontDispFromFont(Font)`, `GetIFontFromFont(Font)`, `GetIPictureDispFromPicture(Image)`, `GetIPictureFromCursor(Cursor)`, `GetIPictureFromPicture(Image)`, `GetOADateFromTime(DateTime)`, `GetOcx()`, `GetOleColorFromColor(Color)`, `GetPictureFromIPicture(object)`, `GetPictureFromIPictureDisp(object)`, `GetTimeFromOADate(double)`, `GiveFeedback`, `HasAboutBox`, `HasPropertyPages()`, `HelpRequested`, `ImeMode`, `ImeModeChanged`, `InvokeEditMode()`, `KeyDown`, `KeyPress`, `KeyUp`, `Layout`, `MakeDirty()`, `MouseClick`, `MouseDoubleClick`, `MouseDown`, `MouseEnter`, `MouseHover`, `MouseLeave`, `MouseMove`, `MouseUp`, `MouseWheel`, `OcxState`, `OnInPlaceActive()`, `Paint`, `PropsValid()`, `QueryAccessibilityHelp`, `QueryContinueDrag`, `RaiseOnMouseDown(object, object, object, object)`, `RaiseOnMouseDown(short, short, float, float)`, `RaiseOnMouseDown(short, short, int, int)`, `RaiseOnMouseMove(object, object, object, object)`, `RaiseOnMouseMove(short, short, float, float)`, `RaiseOnMouseMove(short, short, int, int)`, `RaiseOnMouseUp(object, object, object, object)`, `RaiseOnMouseUp(short, short, float, float)`, `RaiseOnMouseUp(short, short, int, int)`, `RightToLeft`, `RightToLeftChanged`, `SetAboutBoxDelegate(AxHost.AboutBoxDelegate)`, `ShowAboutBox()`, `ShowPropertyPages()`, `ShowPropertyPages(Control)`, `StyleChanged`, `TextChanged`: ActiveX hosting through COM, Windows only; NativeForms hosts no ActiveX controls

#### `AxHost.AboutBoxDelegate`

out of scope: ActiveX hosting through COM, Windows only; NativeForms hosts no ActiveX controls

#### `AxHost.ActiveXInvokeKind`

out of scope: ActiveX hosting through COM, Windows only; NativeForms hosts no ActiveX controls

Out of scope (3):

- `MethodInvoke`, `PropertyGet`, `PropertySet`: ActiveX hosting through COM, Windows only; NativeForms hosts no ActiveX controls

#### `AxHost.AxComponentEditor`

out of scope: ActiveX hosting through COM, Windows only; NativeForms hosts no ActiveX controls

Out of scope (1):

- `.ctor()`: ActiveX hosting through COM, Windows only; NativeForms hosts no ActiveX controls

#### `AxHost.ClsidAttribute`

out of scope: ActiveX hosting through COM, Windows only; NativeForms hosts no ActiveX controls

Out of scope (2):

- `.ctor(string)`, `Value`: ActiveX hosting through COM, Windows only; NativeForms hosts no ActiveX controls

#### `AxHost.ConnectionPointCookie`

out of scope: ActiveX hosting through COM, Windows only; NativeForms hosts no ActiveX controls

Out of scope (2):

- `.ctor(object, object, Type)`, `Disconnect()`: ActiveX hosting through COM, Windows only; NativeForms hosts no ActiveX controls

#### `AxHost.InvalidActiveXStateException`

out of scope: ActiveX hosting through COM, Windows only; NativeForms hosts no ActiveX controls

Out of scope (2):

- `.ctor()`, `.ctor(string, AxHost.ActiveXInvokeKind)`: ActiveX hosting through COM, Windows only; NativeForms hosts no ActiveX controls

#### `AxHost.State` (1)

out of scope: ActiveX hosting through COM, Windows only; NativeForms hosts no ActiveX controls

Out of scope (4):

- `.ctor(Stream, int, bool, string)`, `Dispose()`, `Dispose(bool)`: ActiveX hosting through COM, Windows only; NativeForms hosts no ActiveX controls
- `.ctor(SerializationInfo, StreamingContext)`: binary serialization, obsolete in .NET (SYSLIB0051)

#### `AxHost.StateConverter`

out of scope: ActiveX hosting through COM, Windows only; NativeForms hosts no ActiveX controls

Out of scope (1):

- `.ctor()`: ActiveX hosting through COM, Windows only; NativeForms hosts no ActiveX controls

#### `AxHost.TypeLibraryTimeStampAttribute`

out of scope: ActiveX hosting through COM, Windows only; NativeForms hosts no ActiveX controls

Out of scope (2):

- `.ctor(string)`, `Value`: ActiveX hosting through COM, Windows only; NativeForms hosts no ActiveX controls

#### `BaseCollection`

missing: no `BaseCollection` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (6):

- `.ctor()`, `IsSynchronized`, `List`, `SyncRoot`
- `IsReadOnly`: NativeForms has it only on `DataGridViewColumnCollection`
- `CopyTo(Array, int)`: NativeForms has it only on `DataGridViewColumnCollection`, `DataGridViewSelectedCellCollection`, `DataGridViewSelectedColumnCollection`, `DataGridViewSelectedRowCollection`

Mapped (2): `Count` (5), `GetEnumerator()`

#### `BatteryChargeStatus`

missing: no `BatteryChargeStatus` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (6): every member

#### `BindableComponent`

missing: no `BindableComponent` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (2):

- `.ctor()`, `OnBindingContextChanged(EventArgs)`

Mapped (3): `BindingContext`, `BindingContextChanged`, `DataBindings`

#### `Binding` (3)

mapped: → `Binding`

Mapped (28): every member; used: `.ctor(string, object, string)` (1), `BindingManagerBase` (2)

#### `BindingCompleteContext` (2)

mapped: → `BindingCompleteContext`

Mapped (2): every member; used: `DataSourceUpdate` (2)

#### `BindingCompleteEventArgs` (2)

mapped: → `BindingCompleteEventArgs`

Mapped (9): every member; used: `Binding` (2), `BindingCompleteContext` (2), `Exception` (2)

#### `BindingCompleteEventHandler` (4)

mapped: → `System.EventHandler<BindingCompleteEventArgs>`

#### `BindingCompleteState`

mapped: → `BindingCompleteState`

Mapped (3): every member

#### `BindingContext` (3)

mapped: → `BindingContext`; missing ones: Data binding (#716)

Missing (9):

- `Add(object, BindingManagerBase)`, `AddCore(object, BindingManagerBase)`, `Clear()`, `ClearCore()`, `CollectionChanged`, `OnCollectionChanged(CollectionChangeEventArgs)`, `Remove(object)`, `RemoveCore(object)`, `UpdateBinding(BindingContext, Binding)`

Mapped (6): `.ctor()` (1), `Contains(object)`, `Contains(object, string)`, `IsReadOnly`, `this[object, string]`, `this[object]`

#### `BindingManagerBase`

mapped: → `BindingManagerBase`; missing ones: Data binding (#716)

Missing (8):

- `GetItemProperties()`, `GetItemProperties(ArrayList, ArrayList)`, `GetItemProperties(Type, int, ArrayList, ArrayList)`, `GetListName(ArrayList)`, `UpdateIsBinding()`, `onCurrentChangedHandler`, `onPositionChangedHandler`
- `.ctor()`: NativeForms' constructors are protected

Mapped (22): `AddNew()`, `BindingComplete`, `Bindings`, `CancelCurrentEdit()`, `Count` (1), `Current`, `CurrentChanged`, `CurrentItemChanged`, `DataError`, `EndCurrentEdit()` (2), `IsBindingSuspended`, `OnBindingComplete(BindingCompleteEventArgs)`, `OnCurrentChanged(EventArgs)`, `OnCurrentItemChanged(EventArgs)`, `OnDataError(Exception)`, `Position` (5), `PositionChanged` (1), `PullData()`, `PushData()`, `RemoveAt(int)`, `ResumeBinding()`, `SuspendBinding()`

#### `BindingManagerDataErrorEventArgs`

mapped: → `BindingManagerDataErrorEventArgs`

Mapped (2): every member

#### `BindingManagerDataErrorEventHandler`

mapped: → `System.EventHandler<BindingManagerDataErrorEventArgs>`

#### `BindingMemberInfo`

mapped: → `BindingMemberInfo`

Mapped (7): every member

#### `BindingNavigator`

mapped: → `BindingNavigator`; missing ones: Data binding (#716)

Missing (3):

- `BeginInit()`, `EndInit()`
- `OnRefreshItems()`: NativeForms has it with other parameters or not overridable

Mapped (18): `.ctor()`, `.ctor(BindingSource)`, `.ctor(IContainer)`, `.ctor(bool)`, `AddNewItem`, `AddStandardItems()`, `BindingSource`, `CountItem`, `CountItemFormat`, `DeleteItem`, `MoveFirstItem`, `MoveLastItem`, `MoveNextItem`, `MovePreviousItem`, `PositionItem`, `RefreshItems`, `RefreshItemsCore()`, `Validate()`

#### `BindingSource` (12)

mapped: → `BindingSource`; missing ones: Data binding (#716)

Missing (14):

- `ApplySort(ListSortDescriptionCollection)`, `ApplySort(PropertyDescriptor, ListSortDirection)`, `GetItemProperties(PropertyDescriptor[])`, `GetListName(PropertyDescriptor[])`, `GetRelatedCurrencyManager(string)` (1), `ResetAllowNew()`, `SortDescriptions`, `SortDirection`, `SortProperty`, `SupportsAdvancedSorting`, `SupportsChangeNotification`, `SupportsFiltering`, `SupportsSearching`, `SupportsSorting`

Rewritten (10):

- `OnAddingNew(AddingNewEventArgs)`: an override runs from the `AddingNew` event
- `OnBindingComplete(BindingCompleteEventArgs)`: an override runs from the `BindingComplete` event
- `OnCurrentChanged(EventArgs)`: an override runs from the `CurrentChanged` event
- `OnCurrentItemChanged(EventArgs)`: an override runs from the `CurrentItemChanged` event
- `OnDataError(BindingManagerDataErrorEventArgs)`: an override runs from the `DataError` event
- `OnDataMemberChanged(EventArgs)`: an override runs from the `DataMemberChanged` event
- `OnDataSourceChanged(EventArgs)`: an override runs from the `DataSourceChanged` event
- `OnListChanged(ListChangedEventArgs)`: an override runs from the `ListChanged` event
- `OnPositionChanged(EventArgs)`: an override runs from the `PositionChanged` event
- `ListChanged`: translated: The source reports NativeForms' ListChangedEventArgs; the handler receives the System.ComponentModel arguments made from them (schema changes are never reported).

Mapped (57): `.ctor()` (4), `.ctor(IContainer)` (2), `.ctor(object, string)`, `Add(object)`, `AddNew()`, `AddingNew`, `AllowEdit`, `AllowNew`, `AllowRemove`, `BindingComplete` (4), `CancelEdit()`, `Clear()`, `Contains(object)`, `CopyTo(Array, int)`, `Count` (1), `CurrencyManager`, `Current`, `CurrentChanged` (1), `CurrentItemChanged`, `DataError`, `DataMember` (3), `DataMemberChanged`, `DataSource` (8), `DataSourceChanged`, `EndEdit()`, `Filter`, `Find(PropertyDescriptor, object)`, `Find(string, object)` (1), `GetEnumerator()`, `IndexOf(object)`, `Insert(int, object)`, `IsBindingSuspended`, `IsFixedSize`, `IsReadOnly`, `IsSorted`, `IsSynchronized`, `List`, `MoveFirst()`, `MoveLast()`, `MoveNext()` (1), `MovePrevious()`, `Position` (2), `PositionChanged` (1), `RaiseListChangedEvents`, `Remove(object)`, `RemoveAt(int)`, `RemoveCurrent()`, `RemoveFilter()`, `RemoveSort()`, `ResetBindings(bool)`, `ResetCurrentItem()`, `ResetItem(int)`, `ResumeBinding()`, `Sort`, `SuspendBinding()`, `SyncRoot`, `this[int]`

#### `BindingsCollection`

mapped: → `BindingsCollection`; missing ones: Data binding (#716)

Missing (12):

- `Add(Binding)`, `Clear()`, `ClearCore()`, `CollectionChanged`, `CollectionChanging`, `OnCollectionChanged(CollectionChangeEventArgs)`, `OnCollectionChanging(CollectionChangeEventArgs)`, `Remove(Binding)`, `RemoveAt(int)`, `ShouldSerializeMyAll()`
- `AddCore(Binding)`, `RemoveCore(Binding)`: NativeForms has a method of that name

Mapped (1): `this[int]`

#### `BootMode`

missing: no `BootMode` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (3): every member

#### `Border3DSide`

missing: no `Border3DSide` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (6): every member

#### `Border3DStyle`

mapped: → `Border3DStyle`

Mapped (10): every member

#### `BorderStyle` (64)

mapped: → `BorderStyle`

Mapped (3): every member; used: `Fixed3D` (12), `FixedSingle` (39), `None` (10)

#### `BoundsSpecified` (4)

mapped: → `BoundsSpecified`

Mapped (8): every member

#### `Button` (619)

mapped: → `Button`; missing ones: Remaining controls and types (#771)

Missing (1):

- `NotifyDefault(bool)` (4)

Mapped (6): `.ctor()` (299), `AutoSizeMode` (12), `DialogResult` (41), `DoubleClick`, `MouseDoubleClick`, `PerformClick()` (3)

#### `ButtonBase` (2)

mapped: → `ButtonBase`; missing ones: Remaining controls and types (#771)

Missing (4):

- `ImeModeChanged`, `IsDefault`, `OnRequestCommandExecute(EventArgs)`, `ResetFlagsandPaint()`

Rewritten (3):

- `UseVisualStyleBackColor` (359): dropped: NativeForms always draws in the current theme; there is no classic look to opt out of.
- `UseCompatibleTextRendering` (1): dropped: NativeForms has one text renderer; there is no GDI+ compatibility mode to choose.
- `ImeMode`: dropped: The platform's input method handles text entry; NativeForms has no per-control IME mode.

Mapped (21): `.ctor()`, `AutoEllipsis` (4), `AutoSizeChanged`, `Command`, `CommandCanExecuteChanged`, `CommandChanged`, `CommandParameter`, `CommandParameterChanged`, `FlatAppearance` (14), `FlatStyle` (32), `Image` (48), `ImageAlign` (10), `ImageIndex` (6), `ImageKey` (2), `ImageList` (12), `OnCommandCanExecuteChanged(EventArgs)`, `OnCommandChanged(EventArgs)`, `OnCommandParameterChanged(EventArgs)`, `TextAlign` (123), `TextImageRelation` (4), `UseMnemonic`

#### `ButtonBase.ButtonBaseAccessibleObject`

missing: no `ButtonBase.ButtonBaseAccessibleObject` in NativeForms; missing ones: Accessibility objects (#269)

Missing (1): every member

#### `ButtonBorderStyle` (8)

mapped: → `WinForms.Drawing.ButtonBorderStyle`

Mapped (6): every member; used: `Inset` (1), `Outset` (3), `Solid` (3)

#### `ButtonRenderer`

missing: no `ButtonRenderer` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (10): every member

#### `ButtonState` (6)

mapped: → `WinForms.Drawing.ButtonState`

Mapped (6): every member; used: `Normal` (2), `Pushed` (2)

#### `CacheVirtualItemsEventArgs`

mapped: → `CacheVirtualItemsEventArgs`

Mapped (3): every member

#### `CacheVirtualItemsEventHandler`

mapped: → `System.EventHandler<CacheVirtualItemsEventArgs>`

#### `CaptionButton`

missing: no `CaptionButton` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (5): every member

#### `CharacterCasing` (2)

mapped: → `CharacterCasing`

Mapped (3): every member; used: `Lower` (1), `Upper` (1)

#### `CheckBox` (504)

mapped: → `CheckBox`

Mapped (15): every member; used: `.ctor()` (250), `Appearance` (12), `CheckAlign` (98), `CheckState` (71), `CheckStateChanged` (14), `Checked` (533), `CheckedChanged` (171), `ThreeState` (2)

#### `CheckBox.CheckBoxAccessibleObject`

missing: no `CheckBox.CheckBoxAccessibleObject` in NativeForms; missing ones: Accessibility objects (#269)

Missing (1): every member

#### `CheckBoxRenderer`

missing: no `CheckBoxRenderer` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (9): every member

#### `CheckState` (120)

mapped: → `CheckState`

Mapped (3): every member; used: `Checked` (93), `Indeterminate` (14), `Unchecked` (9)

#### `CheckedListBox` (14)

mapped: → `CheckedListBox`

Rewritten (1):

- `UseCompatibleTextRendering`: dropped: NativeForms has one text renderer; there is no GDI+ compatibility mode to choose.

Mapped (23): `.ctor()` (7), `CheckOnClick`, `CheckedIndices`, `CheckedItems`, `Click` (1), `DataSource`, `DataSourceChanged`, `DisplayMember`, `DisplayMemberChanged`, `DrawItem`, `GetItemCheckState(int)` (1), `GetItemChecked(int)` (3), `ItemCheck` (4), `Items` (15), `MeasureItem`, `MouseClick`, `OnItemCheck(ItemCheckEventArgs)`, `Padding`, `SetItemCheckState(int, CheckState)` (5), `SetItemChecked(int, bool)` (2), `ThreeDCheckBoxes`, `ValueMember`, `ValueMemberChanged`

#### `CheckedListBox.CheckedIndexCollection`

mapped: → `CheckedListBox.CheckedIndexCollection`

Mapped (7): every member

#### `CheckedListBox.CheckedItemCollection`

mapped: → `CheckedListBox.CheckedItemCollection`

Mapped (7): every member

#### `CheckedListBox.ObjectCollection`

mapped: → `ComponentModel.ObservableList<object?>` (through `CheckedListBox.Items`)

Mapped (3): every member; used: `Add(object, CheckState)` (3), `Add(object, bool)` (1)

#### `Clipboard` (24)

mapped: → `Clipboard`; missing ones: Drag and drop and the clipboard (#764)

Missing (18):

- `ContainsAudio()`, `ContainsData(string)`, `ContainsFileDropList()`, `GetAudioStream()`, `GetData(string)`, `GetFileDropList()`, `SetAudio(Stream)`, `SetAudio(byte[])`, `SetData(string, object)`, `SetDataAsJson<T>(string, T)`, `SetFileDropList(StringCollection)`, `TryGetData<T>(out T)`, `TryGetData<T>(string, Func<TypeName, Type>, out T)`, `TryGetData<T>(string, out T)`
- `ContainsText(TextDataFormat)`, `GetText(TextDataFormat)` (1), `SetDataObject(object, bool, int, int)` (1), `SetText(string, TextDataFormat)` (1): NativeForms has it with other parameters

Mapped (10): `Clear()` (2), `ContainsImage()`, `ContainsText()` (4), `GetDataObject()` (3), `GetImage()`, `GetText()` (4), `SetDataObject(object)` (6), `SetDataObject(object, bool)`, `SetImage(Image)`, `SetText(string)` (2)

#### `CloseReason` (2)

mapped: → `CloseReason`; missing ones: Remaining controls and types (#771)

Missing (3):

- `FormOwnerClosing`, `TaskManagerClosing`, `WindowsShutDown`

Mapped (4): `ApplicationExitCall`, `MdiFormClosing`, `None`, `UserClosing` (2)

#### `ColorDepth` (2)

mapped: → `ColorDepth`

Mapped (5): every member; used: `Depth24Bit` (1), `Depth8Bit` (1)

#### `ColorDialog` (10)

mapped: → `ColorDialog`; missing ones: Application, input and system services (#769)

Missing (3):

- `CustomColors` (1), `Instance`, `Options`

Mapped (7): `.ctor()` (4), `AllowFullOpen` (1), `AnyColor`, `Color` (18), `FullOpen`, `ShowHelp`, `SolidColorOnly` (1)

#### `ColumnClickEventArgs`

mapped: → `ColumnClickEventArgs`

Mapped (2): every member

#### `ColumnClickEventHandler`

mapped: → `System.EventHandler<ColumnClickEventArgs>`

#### `ColumnHeader` (48)

mapped: → `ColumnHeader`

Mapped (16): every member; used: `.ctor()` (19), `ImageIndex` (3), `Text` (19), `Width` (14)

#### `ColumnHeaderAutoResizeStyle` (2)

mapped: → `ColumnHeaderAutoResizeStyle`

Mapped (3): every member; used: `HeaderSize` (2)

#### `ColumnHeaderConverter`

out of scope: a TypeConverter for the Visual Studio property grid and CodeDOM serializer; the NativeForms designer reads and writes columns, items, nodes and image indexes itself, without TypeDescriptor

Out of scope (1):

- `.ctor()`: a TypeConverter for the Visual Studio property grid and CodeDOM serializer; the NativeForms designer reads and writes columns, items, nodes and image indexes itself, without TypeDescriptor

#### `ColumnHeaderStyle` (3)

mapped: → `ColumnHeaderStyle`

Mapped (3): every member; used: `Nonclickable` (3)

#### `ColumnReorderedEventArgs`

mapped: → `ColumnReorderedEventArgs`

Mapped (4): every member

#### `ColumnReorderedEventHandler`

mapped: → `System.EventHandler<ColumnReorderedEventArgs>`

#### `ColumnStyle` (28)

mapped: → `ColumnStyle`

Mapped (4): every member; used: `.ctor(SizeType)` (3), `.ctor(SizeType, float)` (25), `Width` (3)

#### `ColumnWidthChangedEventArgs`

mapped: → `ColumnWidthChangedEventArgs`

Mapped (2): every member

#### `ColumnWidthChangedEventHandler`

mapped: → `System.EventHandler<ColumnWidthChangedEventArgs>`

#### `ColumnWidthChangingEventArgs`

mapped: → `ColumnWidthChangingEventArgs`

Mapped (4): every member

#### `ColumnWidthChangingEventHandler`

mapped: → `System.EventHandler<ColumnWidthChangingEventArgs>`

#### `ComboBox` (672)

mapped: → `ComboBox`

Out of scope (1):

- `AddItemsCore(object[])`: obsolete in WinForms since .NET Framework 2.0, with no replacement; `Items.AddRange` adds items

Mapped (53): `.ctor()` (335), `AutoCompleteCustomSource`, `AutoCompleteMode`, `AutoCompleteSource`, `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `BeginUpdate()` (1), `DataSource` (4), `DoubleClick`, `DrawItem` (3), `DrawMode` (17), `DropDown`, `DropDownClosed`, `DropDownHeight` (6), `DropDownStyle` (329), `DropDownStyleChanged`, `DropDownWidth`, `DroppedDown`, `EndUpdate()` (1), `FindString(string)` (1), `FindString(string, int)`, `FindStringExact(string)` (7), `FindStringExact(string, int)`, `FlatStyle` (12), `GetItemHeight(int)`, `IntegralHeight` (9), `ItemHeight` (3), `Items` (427), `MaxDropDownItems` (6), `MaxLength`, `MeasureItem` (6), `OnDrawItem(DrawItemEventArgs)` (3), `OnDropDown(EventArgs)`, `OnDropDownClosed(EventArgs)`, `OnDropDownStyleChanged(EventArgs)`, `OnMeasureItem(MeasureItemEventArgs)` (2), `OnSelectedItemChanged(EventArgs)`, `OnSelectionChangeCommitted(EventArgs)` (2), `OnTextUpdate(EventArgs)` (2), `Padding` (1), `PaddingChanged`, `Paint`, `PreferredHeight`, `Select(int, int)`, `SelectAll()`, `SelectedIndexChanged` (289), `SelectedItem` (375), `SelectedText` (4), `SelectionChangeCommitted` (2), `SelectionLength`, `SelectionStart`, `Sorted`, `TextUpdate`

#### `ComboBox.ChildAccessibleObject`

missing: no `ComboBox.ChildAccessibleObject` in NativeForms; missing ones: Accessibility objects (#269)

Missing (1): every member

#### `ComboBox.ObjectCollection`

mapped: → `ComponentModel.ObservableList<object?>` (through `ComboBox.Items`)

Mapped (14): every member; used: `Add(object)` (126), `AddRange(params object[])` (268), `Clear()` (16), `Count` (5), `IndexOf(object)` (19), `RemoveAt(int)` (3), `this[int]` (3)

#### `ComboBoxRenderer`

missing: no `ComboBoxRenderer` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (7): every member

#### `ComboBoxStyle` (337)

mapped: → `ComboBoxStyle`

Mapped (3): every member; used: `DropDown` (1), `DropDownList` (326), `Simple` (8)

#### `CommonDialog` (3)

mapped: → `CommonDialog`; missing ones: Application, input and system services (#769)

Missing (5):

- `HookProc(nint, int, nint, nint)`, `OwnerWndProc(nint, int, nint, nint)`
- `RunDialog(nint)` (3): NativeForms has a method of that name
- `Reset()` (9): NativeForms has it only on `PageSetupDialog`, `PrintDialog`
- `.ctor()`: NativeForms' constructors are protected

Mapped (5): `HelpRequest` (3), `OnHelpRequest(EventArgs)` (2), `ShowDialog()` (54), `ShowDialog(IWin32Window)` (10), `Tag`

#### `ContainerControl`

missing: no `ContainerControl` in NativeForms; missing ones: Control, form and layout members (#770)

Missing (15):

- `AutoScaleFactor`, `OnAutoValidateChanged(EventArgs)`, `ProcessTabKey(bool)`, `ScaleMinMaxSize(float, float, bool)`, `UpdateDefaultButton()`
- `.ctor()`: NativeForms has it only on `DomainUpDown`, `Form`, `NumericUpDown`, `PrintPreviewDialog` and 3 more
- `ActiveControl` (3), `CurrentAutoScaleDimensions`, `PerformAutoScale()`: NativeForms has it only on `Form`, `PrintPreviewDialog`, `ThreadExceptionDialog`
- `AutoValidate`, `AutoValidateChanged`, `Validate()`, `Validate(bool)`, `ValidateChildren()`, `ValidateChildren(ValidationConstraints)`: NativeForms has it only on `Form`, `PrintPreviewDialog`, `ThreadExceptionDialog`, `UserControl`

Rewritten (2):

- `AutoScaleDimensions` (151), `AutoScaleMode` (171): dropped: NativeForms scales at the form: only Form has AutoScaleMode and AutoScaleDimensions.

Mapped (1): `ParentForm` (14)

#### `ContentsResizedEventArgs`

mapped: → `ContentsResizedEventArgs`

Mapped (2): every member

#### `ContentsResizedEventHandler`

mapped: → `System.EventHandler<ContentsResizedEventArgs>`

#### `ContextMenu` (4)

mapped: → `ContextMenuStrip`; missing ones: Removed .NET Framework controls (Menu, DataGrid, StatusBar, ToolBar) (#762)

Missing (6):

- `OnCollapse(EventArgs)`, `OnPopup(EventArgs)`, `ProcessCmdKey(ref Message, Keys, Control)`, `SourceControl`
- `.ctor(MenuItem[])`: NativeForms' constructors take other arguments
- `RightToLeft`: unsupported in the mapping: NativeForms drop-downs lay their items out left to right.

Mapped (5): `.ctor()` (2), `Collapse`, `Popup` (2), `Show(Control, Point)`, `Show(Control, Point, LeftRightAlignment)`

#### `ContextMenuStrip` (49)

mapped: → `ContextMenuStrip`; missing ones: ToolStrip, menus and their renderers (#761)

Missing (1):

- `SourceControl`

Rewritten (1):

- `.ctor(IContainer)` (11): in `InitializeComponent`: created, then added to the form's component container

Mapped (1): `.ctor()` (7)

#### `Control` (226)

mapped: → `Control`; missing ones: Control, form and layout members (#770)

Missing (113):

- `AccessibilityNotifyClients(AccessibleEvents, int)`, `AccessibilityNotifyClients(AccessibleEvents, int, int)`, `AccessibleDefaultActionDescription`, `CanEnableIme`, `CanSelect`, `CheckForIllegalCrossThreadCalls` (2), `CompanyName`, `ContextMenuChanged` (2), `CreateControl()`, `DefaultBackColor`, `DefaultCursor`, `DefaultForeColor`, `DefaultImeMode`, `DefaultMargin`, `DefaultMaximumSize`, `DefaultMinimumSize`, `DefaultPadding`, `DoDragDropAsJson<T>(T, DragDropEffects)`, `DoDragDropAsJson<T>(T, DragDropEffects, Bitmap, Point, bool)`, `DrawToBitmap(Bitmap, Rectangle)`, `FontHeight` (1), `GetAccessibilityObjectById(int)`, `GetContainerControl()`, `GetScaledBounds(Rectangle, SizeF, BoundsSpecified)`, `GetTopLevel()`, `ImeModeBase`, `ImeModeChanged` (2), `InitLayout()`, `InvokeGotFocus(Control, EventArgs)`, `InvokeLostFocus(Control, EventArgs)`, `InvokeOnClick(Control, EventArgs)`, `InvokePaint(Control, PaintEventArgs)`, `InvokePaintBackground(Control, PaintEventArgs)`, `IsAccessible`, `IsAncestorSiteInDesignMode`, `IsInputChar(char)`, `IsKeyLocked(Keys)`, `IsMirrored`, `IsMnemonic(char, string)`, `LayoutEngine`, `NotifyInvalidate(Rectangle)`, `OnContextMenuChanged(EventArgs)`, `OnImeModeChanged(EventArgs)`, `OnParentBackColorChanged(EventArgs)`, `OnParentBackgroundImageChanged(EventArgs)`, `OnParentBindingContextChanged(EventArgs)`, `OnParentCursorChanged(EventArgs)`, `OnParentDataContextChanged(EventArgs)`, `OnParentEnabledChanged(EventArgs)`, `OnParentFontChanged(EventArgs)`, `OnParentForeColorChanged(EventArgs)`, `OnParentRightToLeftChanged(EventArgs)`, `OnParentVisibleChanged(EventArgs)`, `OnPrint(PaintEventArgs)`, `OnRegionChanged(EventArgs)`, `OnStyleChanged(EventArgs)`, `PreProcessControlMessage(ref Message)`, `PreProcessMessage(ref Message)`, `ProcessDialogChar(char)`, `ProcessKeyEventArgs(ref Message)`, `ProcessKeyMessage(ref Message)` (2), `ProcessMnemonic(char)` (3), `ProductName`, `ProductVersion`, `PropagatingImeMode`, `RaiseDragEvent(object, DragEventArgs)`, `RaiseKeyEvent(object, KeyEventArgs)`, `RaiseMouseEvent(object, MouseEventArgs)`, `RaisePaintEvent(object, PaintEventArgs)`, `RecreateHandle()`, `RecreatingHandle`, `ReflectMessage(nint, ref Message)`, `RenderRightToLeft`, `RescaleConstantsForDpi(int, int)`, `ResetBindings()`, `ResetImeMode()`, `ResetMouseEventArgs()` (3), `ResetRightToLeft()`, `RtlTranslateAlignment(ContentAlignment)`, `RtlTranslateAlignment(HorizontalAlignment)`, `RtlTranslateAlignment(LeftRightAlignment)`, `RtlTranslateContent(ContentAlignment)`, `RtlTranslateHorizontal(HorizontalAlignment)`, `RtlTranslateLeftRight(LeftRightAlignment)`, `ScaleBitmapLogicalToDevice(ref Bitmap)`, `ScaleChildren`, `ScaleCore(float, float)`, `SetClientSizeCore(int, int)`, `SetTopLevel(bool)`, `SetVisibleCore(bool)`, `SizeFromClientSize(Size)`, `TopLevelControl`, `UpdateBounds()`, `UpdateBounds(int, int, int, int)`, `UpdateBounds(int, int, int, int, int, int)`, `UpdateZOrder()`, `WindowTarget`
- `OnNotifyMessage(Message)`: NativeForms controls have no window messages.
- `SelectNextControl(Control, bool, bool, bool, bool)`: NativeForms has it only on `Form`, `PrintPreviewDialog`, `ThreadExceptionDialog`
- `DoDragDrop(object, DragDropEffects, Bitmap, Point, bool)` (1), `Invalidate(Rectangle, bool)` (1), `Invalidate(Region, bool)`, `Scale(float, float)` (1): NativeForms has it with other parameters
- `ScaleControl(SizeF, BoundsSpecified)` (4), `Select(bool, bool)`: NativeForms has it with other parameters or not overridable
- `ProcessKeyPreview(ref Message)`: NativeForms has no message-based key preprocessing; handle KeyDown (with KeyPreview on the form).
- `.ctor()`, `.ctor(Control, string)`, `.ctor(Control, string, int, int, int, int)`, `.ctor(string)`, `.ctor(string, int, int, int, int)`: NativeForms' constructors are protected
- `CreateHandle()`, `DestroyHandle()`: The toolkit creates and destroys the native peer; use OnHandleCreated and OnHandleDestroyed.

Out of scope (2):

- `CreateParams` (6): Win32 window class and style bits; each backend creates its own native widgets
- `CreateControlsInstance()`: a control's own child collection class; a NativeForms control creates its `Controls` itself, so add, move and remove children through it

Rewritten (16):

- `GetStyle(ControlStyles)` (1): `true` for the styles the canvas always has; any other is reported
- `OnDoubleClick(EventArgs)` (1): an override runs from the `DoubleClick` event
- `OnLayout(LayoutEventArgs)` (46): an override runs from the `Layout` event
- `OnMouseDoubleClick(MouseEventArgs)` (7): an override runs from the `MouseDoubleClick` event
- `OnMouseEnter(EventArgs)` (8): an override runs from the `MouseEnter` event
- `OnPreviewKeyDown(PreviewKeyDownEventArgs)` (2): an override runs from the `PreviewKeyDown` event
- `StyleChanged` (2): dropped: NativeForms has no ControlStyles (SetStyle, UpdateStyles), so nothing raises the event.
- `RegionChanged` (2): dropped: The compatibility package's Region raises no change event, so a handler never runs.
- `ImeMode` (8): dropped: The platform's input method handles text entry; NativeForms has no per-control IME mode.
- `UpdateStyles()`: dropped: the canvas has no styles to apply
- `DoubleBuffered` (5): dropped: the canvas is always double-buffered
- `SetStyle(ControlStyles, bool)` (80): dropped: the canvas paints through OnPaint, double-buffered, and repaints when resized
- `ResizeRedraw` (2): dropped: the canvas repaints when resized
- `CreateGraphics()` (32): the compatibility package's `Graphics` around the control's `ControlGraphics`
- `BeginInvoke(Delegate, params object[])` (2), `Invoke(Delegate, params object[])`: the generic overload, each argument cast to its parameter's type

Mapped (259): `AccessibilityObject`, `AccessibleDescription` (6), `AccessibleName` (6), `AccessibleRole` (2), `AllowDrop` (25), `Anchor` (212), `AutoScrollOffset`, `AutoSize` (412), `AutoSizeChanged`, `BackColor` (486), `BackColorChanged` (4), `BackgroundImage` (33), `BackgroundImageChanged`, `BackgroundImageLayout` (5), `BackgroundImageLayoutChanged`, `BeginInvoke(Action)` (4), `BeginInvoke(Delegate)` (6), `BindingContext`, `BindingContextChanged` (2), `Bottom` (13), `Bounds` (68), `BringToFront()` (13), `CanFocus`, `Capture` (14), `CausesValidation` (1), `CausesValidationChanged` (2), `ChangeUICues` (2), `Click` (327), `ClientRectangle` (357), `ClientSize` (86), `ClientSizeChanged` (3), `Contains(Control)` (9), `ContainsFocus` (11), `ContextMenu` (2), `ContextMenuStrip` (19), `ContextMenuStripChanged` (2), `ControlAdded` (3), `ControlRemoved` (3), `Controls` (3,017), `CreateAccessibilityInstance()` (2), `Created` (1), `Cursor` (311), `CursorChanged` (2), `DataBindings` (7), `DataContext`, `DataContextChanged`, `DefWndProc(ref Message)` (1), `DefaultFont` (3), `DefaultSize` (3), `DeviceDpi` (6), `DisplayRectangle` (1), `Disposing` (2), `DoDragDrop(object, DragDropEffects)` (2), `Dock` (338), `DockChanged` (2), `DoubleClick` (5), `DpiChangedAfterParent` (1), `DpiChangedBeforeParent`, `DragDrop` (10), `DragEnter` (11), `DragLeave` (2), `DragOver` (5), `Enabled` (414), `EnabledChanged` (2), `EndInvoke(IAsyncResult)`, `Enter` (7), `FindForm()` (7), `Focus()` (38), `Focused` (16), `Font` (720), `FontChanged` (2), `ForeColor` (247), `ForeColorChanged` (2), `FromChildHandle(nint)` (3), `FromHandle(nint)` (1), `GetAutoSizeMode()`, `GetChildAtPoint(Point)` (1), `GetChildAtPoint(Point, GetChildAtPointSkip)`, `GetNextControl(Control, bool)`, `GetPreferredSize(Size)` (7), `GiveFeedback` (7), `GotFocus` (5), `Handle` (76), `HandleCreated` (6), `HandleDestroyed` (5), `HasChildren`, `Height` (200), `HelpRequested` (2), `Hide()` (11), `Invalidate()` (229), `Invalidate(Rectangle)` (9), `Invalidate(Region)`, `Invalidate(bool)` (1), `Invalidated` (2), `Invoke(Action)` (2), `Invoke(Delegate)`, `Invoke<T>(Func<T>)`, `InvokeAsync(Action, CancellationToken)` (2), `InvokeAsync(Func<CancellationToken, ValueTask>, CancellationToken)` (2), `InvokeAsync<T>(Func<CancellationToken, ValueTask<T>>, CancellationToken)`, `InvokeAsync<T>(Func<T>, CancellationToken)`, `InvokeRequired` (4), `IsDisposed` (37), `IsHandleCreated` (5), `IsInputKey(Keys)` (2), `KeyDown` (17), `KeyPress` (80), `KeyUp` (5), `Layout` (4), `Leave` (4), `Left` (71), `Location` (2,863), `LocationChanged` (3), `LogicalToDeviceUnits(Size)`, `LogicalToDeviceUnits(int)`, `LostFocus` (7), `Margin` (231), `MarginChanged` (2), `MaximumSize` (11), `MinimumSize` (30), `ModifierKeys` (29), `MouseButtons` (3), `MouseCaptureChanged` (2), `MouseClick`, `MouseDoubleClick` (4), `MouseDown` (27), `MouseEnter` (8), `MouseHover` (2), `MouseLeave` (7), `MouseMove` (12), `MousePosition` (40), `MouseUp` (13), `MouseWheel` (4), `Move` (2), `Name` (3,191), `OnAutoSizeChanged(EventArgs)`, `OnBackColorChanged(EventArgs)` (2), `OnBackgroundImageChanged(EventArgs)` (1), `OnBackgroundImageLayoutChanged(EventArgs)`, `OnBindingContextChanged(EventArgs)`, `OnCausesValidationChanged(EventArgs)`, `OnChangeUICues(UICuesEventArgs)`, `OnClick(EventArgs)` (8), `OnClientSizeChanged(EventArgs)` (2), `OnContextMenuStripChanged(EventArgs)`, `OnControlAdded(ControlEventArgs)`, `OnControlRemoved(ControlEventArgs)`, `OnCreateControl()` (20), `OnCursorChanged(EventArgs)`, `OnDataContextChanged(EventArgs)`, `OnDockChanged(EventArgs)`, `OnDpiChangedAfterParent(EventArgs)`, `OnDpiChangedBeforeParent(EventArgs)`, `OnDragDrop(DragEventArgs)` (2), `OnDragEnter(DragEventArgs)` (2), `OnDragLeave(EventArgs)` (2), `OnDragOver(DragEventArgs)` (4), `OnEnabledChanged(EventArgs)` (2), `OnEnter(EventArgs)` (6), `OnFontChanged(EventArgs)` (2), `OnForeColorChanged(EventArgs)`, `OnGiveFeedback(GiveFeedbackEventArgs)`, `OnGotFocus(EventArgs)` (16), `OnHandleCreated(EventArgs)` (9), `OnHandleDestroyed(EventArgs)`, `OnHelpRequested(HelpEventArgs)`, `OnInvalidated(InvalidateEventArgs)` (2), `OnKeyDown(KeyEventArgs)` (14), `OnKeyPress(KeyPressEventArgs)` (4), `OnKeyUp(KeyEventArgs)` (6), `OnLeave(EventArgs)` (2), `OnLocationChanged(EventArgs)`, `OnLostFocus(EventArgs)` (16), `OnMarginChanged(EventArgs)`, `OnMouseCaptureChanged(EventArgs)` (8), `OnMouseClick(MouseEventArgs)` (6), `OnMouseDown(MouseEventArgs)` (56), `OnMouseHover(EventArgs)` (6), `OnMouseLeave(EventArgs)` (34), `OnMouseMove(MouseEventArgs)` (52), `OnMouseUp(MouseEventArgs)` (45), `OnMouseWheel(MouseEventArgs)` (5), `OnMove(EventArgs)`, `OnPaddingChanged(EventArgs)`, `OnPaint(PaintEventArgs)` (107), `OnPaintBackground(PaintEventArgs)` (23), `OnParentChanged(EventArgs)` (4), `OnQueryContinueDrag(QueryContinueDragEventArgs)`, `OnResize(EventArgs)` (32), `OnRightToLeftChanged(EventArgs)` (18), `OnSizeChanged(EventArgs)` (11), `OnSystemColorsChanged(EventArgs)`, `OnTabIndexChanged(EventArgs)` (2), `OnTabStopChanged(EventArgs)` (2), `OnTextChanged(EventArgs)` (19), `OnValidated(EventArgs)`, `OnValidating(CancelEventArgs)`, `OnVisibleChanged(EventArgs)` (2), `Padding` (101), `PaddingChanged`, `Paint` (23), `Parent` (69), `ParentChanged` (3), `PerformLayout()` (214), `PerformLayout(Control, string)`, `PointToClient(Point)` (62), `PointToScreen(Point)` (65), `PreferredSize`, `PreviewKeyDown` (2), `ProcessCmdKey(ref Message, Keys)` (6), `ProcessDialogKey(Keys)` (6), `QueryAccessibilityHelp` (2), `QueryContinueDrag` (2), `RectangleToClient(Rectangle)` (7), `RectangleToScreen(Rectangle)` (40), `Refresh()` (19), `Region` (31), `ResetBackColor()` (3), `ResetCursor()`, `ResetFont()`, `ResetForeColor()`, `ResetText()`, `Resize` (13), `ResumeLayout()` (30), `ResumeLayout(bool)` (644), `Right` (25), `RightToLeft` (230), `RightToLeftChanged` (2), `Scale(SizeF)` (2), `Scale(float)`, `Select()` (10), `SendToBack()` (11), `SetAutoSizeMode(AutoSizeMode)`, `SetBounds(int, int, int, int)`, `SetBounds(int, int, int, int, BoundsSpecified)`, `SetBoundsCore(int, int, int, int, BoundsSpecified)` (4), `Show()` (55), `ShowFocusCues`, `ShowKeyboardCues`, `Size` (3,014), `SizeChanged` (9), `SuspendLayout()` (670), `SystemColorsChanged` (2), `TabIndex` (2,758), `TabIndexChanged` (2), `TabStop` (11), `TabStopChanged` (2), `Tag` (113), `Text` (3,127), `TextChanged` (110), `Top` (49), `Update()` (10), `UseWaitCursor`, `Validated` (2), `Validating` (2), `Visible` (181), `VisibleChanged` (4), `Width` (244), `WndProc(ref Message)` (37)

#### `Control.ControlAccessibleObject` (2)

missing: no `Control.ControlAccessibleObject` in NativeForms; missing ones: Accessibility objects (#269)

Missing (6): every member; used: `.ctor(Control)` (2)

#### `Control.ControlCollection`

mapped: → `ControlCollection` (through `Control.Controls`)

Out of scope (1):

- `.ctor(Control)`: a control's own child collection class; a NativeForms control creates its `Controls` itself, so add, move and remove children through it

Mapped (17): `Add(Control)` (2,847), `AddRange(params Control[])` (50), `Clear()` (1), `Contains(Control)` (1), `ContainsKey(string)`, `Find(string, bool)`, `GetChildIndex(Control)`, `GetChildIndex(Control, bool)`, `IndexOf(Control)` (1), `IndexOfKey(string)`, `Owner`, `Remove(Control)` (10), `RemoveAt(int)` (4), `RemoveByKey(string)`, `SetChildIndex(Control, int)` (10), `this[int]` (67), `this[string]` (2)

#### `ControlBindingsCollection` (3)

mapped: → `ControlBindingsCollection`; missing ones: Data binding (#716)

Missing (1):

- `.ctor(IBindableComponent)` (1)

Mapped (14): `Add(Binding)` (3), `Add(string, object, string)`, `Add(string, object, string, bool)`, `Add(string, object, string, bool, DataSourceUpdateMode)` (4), `Add(string, object, string, bool, DataSourceUpdateMode, object)`, `Add(string, object, string, bool, DataSourceUpdateMode, object, string)`, `Add(string, object, string, bool, DataSourceUpdateMode, object, string, IFormatProvider)`, `BindableComponent`, `Clear()`, `Control`, `DefaultDataSourceUpdateMode`, `Remove(Binding)`, `RemoveAt(int)`, `this[string]`

#### `ControlEventArgs`

mapped: → `ControlEventArgs`

Mapped (2): every member

#### `ControlEventHandler` (2)

mapped: → `System.EventHandler<ControlEventArgs>`

#### `ControlPaint` (5)

mapped: → `WinForms.Drawing.ControlPaint`; missing ones: Control, form and layout members (#770)

Missing (26):

- `DrawCaptionButton(Graphics, Rectangle, CaptionButton, ButtonState)`, `DrawCaptionButton(Graphics, int, int, int, int, CaptionButton, ButtonState)`: Caption buttons belong to the window frame.
- `DrawContainerGrabHandle(Graphics, Rectangle)`, `DrawGrabHandle(Graphics, Rectangle, bool, bool)`, `DrawGrid(Graphics, Rectangle, Size, Color)`, `DrawLockedFrame(Graphics, Rectangle, bool)`, `DrawSelectionFrame(Graphics, bool, Rectangle, Rectangle, Color)`: Designer adornments have no counterpart.
- `DrawImageDisabled(Graphics, Image, int, int, Color)` (2): Images have no disabled rendering here yet.
- `DrawReversibleFrame(Rectangle, Color, FrameStyle)`, `DrawReversibleLine(Point, Point, Color)`, `FillReversibleRectangle(Rectangle, Color)`: No drawing on the screen.
- `ContrastControlDark`: No high-contrast special case.
- `CreateHBitmap16Bit(Bitmap, Color)`, `CreateHBitmapColorMask(Bitmap, nint)`, `CreateHBitmapTransparencyMask(Bitmap)`: No native bitmaps.
- `DrawComboButton(Graphics, Rectangle, ButtonState)`, `DrawComboButton(Graphics, int, int, int, int, ButtonState)`, `DrawMenuGlyph(Graphics, Rectangle, MenuGlyph)`, `DrawMenuGlyph(Graphics, Rectangle, MenuGlyph, Color, Color)`, `DrawMenuGlyph(Graphics, int, int, int, int, MenuGlyph)`, `DrawMenuGlyph(Graphics, int, int, int, int, MenuGlyph, Color, Color)`, `DrawMixedCheckBox(Graphics, Rectangle, ButtonState)`, `DrawMixedCheckBox(Graphics, int, int, int, int, ButtonState)`, `DrawScrollButton(Graphics, Rectangle, ScrollButton, ButtonState)`, `DrawScrollButton(Graphics, int, int, int, int, ScrollButton, ButtonState)`, `DrawVisualStyleBorder(Graphics, Rectangle)`: Not drawn yet.

Mapped (26): `Dark(Color)`, `Dark(Color, float)`, `DarkDark(Color)`, `DrawBorder(Graphics, Rectangle, Color, ButtonBorderStyle)`, `DrawBorder(Graphics, Rectangle, Color, int, ButtonBorderStyle, Color, int, ButtonBorderStyle, Color, int, ButtonBorderStyle, Color, int, ButtonBorderStyle)` (1), `DrawBorder3D(Graphics, Rectangle)`, `DrawBorder3D(Graphics, Rectangle, Border3DStyle)`, `DrawBorder3D(Graphics, Rectangle, Border3DStyle, Border3DSide)`, `DrawBorder3D(Graphics, int, int, int, int)`, `DrawBorder3D(Graphics, int, int, int, int, Border3DStyle)`, `DrawBorder3D(Graphics, int, int, int, int, Border3DStyle, Border3DSide)`, `DrawButton(Graphics, Rectangle, ButtonState)` (2), `DrawButton(Graphics, int, int, int, int, ButtonState)`, `DrawCheckBox(Graphics, Rectangle, ButtonState)`, `DrawCheckBox(Graphics, int, int, int, int, ButtonState)`, `DrawFocusRectangle(Graphics, Rectangle)`, `DrawFocusRectangle(Graphics, Rectangle, Color, Color)`, `DrawRadioButton(Graphics, Rectangle, ButtonState)`, `DrawRadioButton(Graphics, int, int, int, int, ButtonState)`, `DrawSizeGrip(Graphics, Color, Rectangle)`, `DrawSizeGrip(Graphics, Color, int, int, int, int)`, `DrawStringDisabled(Graphics, string, Font, Color, RectangleF, StringFormat)`, `DrawStringDisabled(IDeviceContext, string, Font, Color, Rectangle, TextFormatFlags)`, `Light(Color)`, `Light(Color, float)`, `LightLight(Color)`

#### `ControlStyles` (159)

rewritten: goes with the `SetStyle` or `GetStyle` call it is an argument of

Rewritten (18):

- `AllPaintingInWmPaint` (22), `ApplyThemingImplicitly`, `CacheText`, `ContainerControl`, `DoubleBuffer` (7), `EnableNotifyMessage`, `FixedHeight`, `FixedWidth`, `Opaque` (1), `OptimizedDoubleBuffer` (36), `ResizeRedraw` (37), `Selectable` (14), `StandardClick`, `StandardDoubleClick`, `SupportsTransparentBackColor` (5), `UseTextForAccessibility`, `UserMouse` (2), `UserPaint` (35): goes with the `SetStyle` or `GetStyle` call it is an argument of

#### `ControlUpdateMode`

mapped: → `ControlUpdateMode`

Mapped (2): every member

#### `ConvertEventArgs`

mapped: → `ConvertEventArgs`

Mapped (3): every member

#### `ConvertEventHandler`

mapped: → `System.EventHandler<ConvertEventArgs>`

#### `CreateParams` (6)

out of scope: Win32 window class and style bits; each backend creates its own native widgets

Out of scope (12):

- `.ctor()`, `Caption`, `ClassName`, `ClassStyle`, `ExStyle` (1), `Height`, `Param`, `Parent`, `Style` (3), `Width`, `X`, `Y`: Win32 window class and style bits; each backend creates its own native widgets

#### `CurrencyManager` (5)

mapped: → `CurrencyManager`; missing ones: Data binding (#716)

Missing (8):

- `CheckEmpty()`, `ItemChanged`, `ListChanged` (1), `MetaDataChanged`, `OnItemChanged(ItemChangedEventArgs)`, `OnMetaDataChanged(EventArgs)`, `finalType`, `listposition`

Mapped (3): `List`, `OnPositionChanged(EventArgs)`, `Refresh()`

#### `Cursor` (79)

mapped: → `Cursor`; missing ones: Application, input and system services (#769)

Missing (18):

- `.ctor(Stream)` (5), `.ctor(Type, string)`, `.ctor(nint)`, `.ctor(string)`, `Clip`, `CopyHandle()`, `Dispose()`, `Draw(Graphics, Rectangle)`, `DrawStretched(Graphics, Rectangle)`, `Handle`, `Hide()` (1), `HotSpot`, `Show()` (1), `Size`, `Tag`, `op_Equality(Cursor, Cursor)` (1), `op_Inequality(Cursor, Cursor)` (3)
- `Position (set)` (2): an assignment: NativeForms has no setter

Mapped (2): `Current` (9), `Position` (50)

#### `CursorConverter`

missing: no `CursorConverter` in NativeForms; missing ones: Application, input and system services (#769)

Missing (1): every member

#### `Cursors` (312)

mapped: → `Cursors`; missing ones: Application, input and system services (#769)

Missing (12):

- `NoMove2D` (1), `NoMoveHoriz`, `NoMoveVert`, `PanEast` (1), `PanNE` (1), `PanNW` (1), `PanNorth` (1), `PanSE` (1), `PanSW` (1), `PanSouth` (1), `PanWest` (1), `UpArrow`

Rewritten (2):

- `Default` (140): `Cursors.Arrow`
- `WaitCursor` (7): `Cursors.Wait`

Mapped (14): `AppStarting`, `Arrow` (3), `Cross` (1), `HSplit` (2), `Hand` (16), `Help`, `IBeam` (104), `No` (6), `SizeAll` (5), `SizeNESW` (5), `SizeNS` (5), `SizeNWSE` (2), `SizeWE` (5), `VSplit` (2)

#### `DataFormats` (27)

mapped: → `DataFormats`; missing ones: Drag and drop and the clipboard (#764)

Missing (15):

- `Dib`, `Dif`, `EnhancedMetafile`, `GetFormat(int)`, `GetFormat(string)`, `Locale`, `MetafilePict`, `OemText` (1), `Palette`, `PenData`, `Riff`, `StringFormat`, `SymbolicLink`, `Tiff`, `WaveAudio`

Mapped (8): `Bitmap`, `CommaSeparatedValue`, `FileDrop` (15), `Html` (1), `Rtf` (3), `Serializable`, `Text` (5), `UnicodeText` (2)

#### `DataFormats.Format`

missing: no `Format` in NativeForms; missing ones: Drag and drop and the clipboard (#764)

Missing (3): every member

#### `DataGrid`

mapped: → `DataGridView`; missing ones: Removed .NET Framework controls (Menu, DataGrid, StatusBar, ToolBar) (#762)

Missing (87):

- `BeginInit()`, `CancelEditing()`, `Collapse(int)`, `ColumnStartedEditing(Control)`, `ColumnStartedEditing(Rectangle)`, `CreateGridColumn(PropertyDescriptor)`, `CreateGridColumn(PropertyDescriptor, bool)`, `EndInit()`, `Expand(int)`, `FirstVisibleColumn`, `GetCurrentCellBounds()`, `GetOutputTextDelimiter()`, `GridHScrolled(object, ScrollEventArgs)`, `GridVScrolled(object, ScrollEventArgs)`, `HorizScrollBar`, `IsExpanded(int)`, `IsSelected(int)`, `LinkHoverColor`, `ListManager`, `NavigateBack()`, `NavigateTo(int, string)`, `OnAllowNavigationChanged(EventArgs)`, `OnBackButtonClicked(object, EventArgs)`, `OnCaptionVisibleChanged(EventArgs)`, `OnFlatModeChanged(EventArgs)`, `OnNavigate(NavigateEventArgs)`, `OnParentRowsLabelStyleChanged(EventArgs)`, `OnParentRowsVisibleChanged(EventArgs)`, `OnRowHeaderClick(EventArgs)`, `OnScroll(EventArgs)`, `OnShowParentDetailsButtonClicked(object, EventArgs)`, `ProcessGridKey(KeyEventArgs)`, `ProcessTabKey(Keys)`, `ResetAlternatingBackColor()`, `ResetGridLineColor()`, `ResetHeaderBackColor()`, `ResetHeaderFont()`, `ResetHeaderForeColor()`, `ResetLinkColor()`, `ResetLinkHoverColor()`, `ResetSelection()`, `ResetSelectionBackColor()`, `ResetSelectionForeColor()`, `RowHeaderClick`, `ShouldSerializeAlternatingBackColor()`, `ShouldSerializeBackgroundColor()`, `ShouldSerializeCaptionBackColor()`, `ShouldSerializeCaptionForeColor()`, `ShouldSerializeGridLineColor()`, `ShouldSerializeHeaderBackColor()`, `ShouldSerializeHeaderFont()`, `ShouldSerializeHeaderForeColor()`, `ShouldSerializeLinkHoverColor()`, `ShouldSerializeParentRowsBackColor()`, `ShouldSerializeParentRowsForeColor()`, `ShouldSerializePreferredRowHeight()`, `ShouldSerializeSelectionBackColor()`, `ShouldSerializeSelectionForeColor()`, `SubObjectsSiteChange(bool)`, `UnSelect(int)`, `VertScrollBar`, `VisibleColumnCount`
- `VisibleRowCount`: NativeForms has a property of that name
- `EndEdit(DataGridColumnStyle, int, bool)`, `GetCellBounds(DataGridCell)`, `HitTest(Point)`, `this[DataGridCell]`: NativeForms has it with other parameters
- `this[int, int] (set)`: an assignment: NativeForms has no setter
- `AllowNavigationChanged`, `BackgroundColorChanged`, `BorderStyleChanged`, `CaptionVisibleChanged`, `FlatModeChanged`, `ParentRowsLabelStyleChanged`, `ParentRowsVisibleChanged`: unsupported in the mapping: DataGridView raises no event when this setting changes.
- `BackButtonClick`, `Navigate`, `ShowParentDetailsButtonClick`: unsupported in the mapping: DataGridView shows one table and never navigates to related rows.
- `Scroll`: unsupported in the mapping: DataGridView's Scroll passes ScrollEventArgs where DataGrid's passes EventArgs; subscribe the handler to it by hand.
- `GridLineColor`, `HeaderBackColor`, `HeaderFont`, `HeaderForeColor`, `SelectionBackColor`, `SelectionForeColor`: unsupported in the mapping: Grid colours and fonts follow the theme (DataGridView cell styles, #448).
- `BackgroundColor`: unsupported in the mapping: The area below the rows has the theme's colour (DataGridView.BackgroundColor, #448).
- `BorderStyle`: unsupported in the mapping: The grid draws the theme's border.

Rewritten (25):

- `OnBackgroundColorChanged(EventArgs)`: an override runs from the `BackgroundColorChanged` event
- `OnBorderStyleChanged(EventArgs)`: an override runs from the `BorderStyleChanged` event
- `OnDataSourceChanged(EventArgs)`: an override runs from the `DataSourceChanged` event
- `OnReadOnlyChanged(EventArgs)`: an override runs from the `ReadOnlyChanged` event
- `AllowNavigation`: dropped: DataGridView shows one table and offers no links to related rows, which is what AllowNavigation = false asks for.
- `LinkColor`: dropped: No links to related rows are shown.
- `ParentRowsBackColor`, `ParentRowsForeColor`, `ParentRowsLabelStyle`, `ParentRowsVisible`: dropped: Parent rows only show after navigating to related rows, which DataGridView does not do.
- `FlatMode`: dropped: The grid is drawn flat, in the theme.
- `AllowSorting`, `AlternatingBackColor`, `CaptionBackColor`, `CaptionFont`, `CaptionForeColor`, `CaptionText`, `CaptionVisible`, `CurrentRowIndex`, `DataMember`, `GridLineStyle`, `PreferredColumnWidth`, `Select(int)`, `SetDataBinding(object, string)`, `TableStyles`: translated

Mapped (20): `.ctor()`, `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `BeginEdit(DataGridColumnStyle, int)`, `ColumnHeadersVisible`, `CurrentCell`, `CurrentCellChanged`, `CursorChanged`, `DataSource`, `DataSourceChanged`, `GetCellBounds(int, int)`, `HitTest(int, int)`, `OnCurrentCellChanged(EventArgs)`, `PreferredRowHeight`, `ReadOnly`, `ReadOnlyChanged`, `RowHeaderWidth`, `RowHeadersVisible`, `TextChanged`, `this[int, int]`

#### `DataGrid.HitTestInfo`

mapped: → `DataGridView.HitTestInfo`; missing ones: Removed .NET Framework controls (Menu, DataGrid, StatusBar, ToolBar) (#762)

Missing (2):

- `Column`, `Row`

Mapped (2): `Nowhere`, `Type`

#### `DataGrid.HitTestType`

missing: no `DataGridView.HitTestType` in NativeForms; missing ones: Removed .NET Framework controls (Menu, DataGrid, StatusBar, ToolBar) (#762)

Missing (8): every member

#### `DataGridBoolColumn`

mapped: → `DataGridViewColumn`; missing ones: Removed .NET Framework controls (Menu, DataGrid, StatusBar, ToolBar) (#762)

Missing (4):

- `.ctor()`: NativeForms' constructors take other arguments
- `AllowNullChanged`, `FalseValueChanged`, `TrueValueChanged`: unsupported in the mapping: Grid columns raise no change events.

Rewritten (4):

- `AllowNull`: dropped: A check column has two states, which is what AllowNull = false asks for; a DBNull cell shows unchecked.
- `FalseValue`, `NullValue`, `TrueValue`: translated

Mapped (2): `.ctor(PropertyDescriptor)`, `.ctor(PropertyDescriptor, bool)`

#### `DataGridCell`

mapped: → `DataGridViewCell?` (through `DataGrid.CurrentCell`); missing ones: Removed .NET Framework controls (Menu, DataGrid, StatusBar, ToolBar) (#762)

Missing (3):

- `.ctor(int, int)`, `ColumnNumber`, `RowNumber`

#### `DataGridColumnStyle`

mapped: → `DataGridViewColumn`; missing ones: Removed .NET Framework controls (Menu, DataGrid, StatusBar, ToolBar) (#762)

Missing (39):

- `Abort(int)`, `BeginUpdate()`, `CheckValidDataSource(CurrencyManager)`, `ColumnStartedEditing(Control)`, `Commit(CurrencyManager, int)`, `ConcedeFocus()`, `CreateHeaderAccessibleObject()`, `DataGridTableStyle`, `Edit(CurrencyManager, int, Rectangle, bool)`, `Edit(CurrencyManager, int, Rectangle, bool, string)`, `Edit(CurrencyManager, int, Rectangle, bool, string, bool)`, `EndUpdate()`, `EnterNullValue()`, `FontHeight`, `GetColumnValueAtRow(CurrencyManager, int)`, `GetMinimumHeight()`, `GetPreferredHeight(Graphics, object)`, `GetPreferredSize(Graphics, object)`, `HeaderAccessibleObject`, `Invalidate()`, `Paint(Graphics, Rectangle, CurrencyManager, int)`, `Paint(Graphics, Rectangle, CurrencyManager, int, Brush, Brush, bool)`, `Paint(Graphics, Rectangle, CurrencyManager, int, bool)`, `PropertyDescriptor`, `PropertyDescriptorChanged`, `ReleaseHostedControl()`, `ResetHeaderText()`, `SetColumnValueAtRow(CurrencyManager, int, object)`, `SetDataGrid(DataGrid)`, `SetDataGridInColumn(DataGrid)`, `UpdateUI(CurrencyManager, int, string)`
- `.ctor()`: NativeForms' constructors take other arguments
- `AlignmentChanged`, `FontChanged`, `HeaderTextChanged`, `MappingNameChanged`, `NullTextChanged`, `ReadOnlyChanged`, `WidthChanged`: unsupported in the mapping: Grid columns raise no change events.

Rewritten (2):

- `MappingName`, `NullText`: translated

Mapped (5): `.ctor(PropertyDescriptor)`, `Alignment`, `HeaderText`, `ReadOnly`, `Width`

#### `DataGridColumnStyle.CompModSwitches`

missing: no `DataGridViewColumn.CompModSwitches` in NativeForms; missing ones: Removed .NET Framework controls (Menu, DataGrid, StatusBar, ToolBar) (#762)

Missing (2): every member

#### `DataGridColumnStyle.DataGridColumnHeaderAccessibleObject`

missing: no `DataGridViewColumn.DataGridColumnHeaderAccessibleObject` in NativeForms; missing ones: Accessibility objects (#269)

Missing (3): every member

#### `DataGridLineStyle`

missing: no `DataGridLineStyle` in NativeForms; missing ones: Removed .NET Framework controls (Menu, DataGrid, StatusBar, ToolBar) (#762)

Missing (2): every member

#### `DataGridParentRowsLabelStyle`

missing: no `DataGridParentRowsLabelStyle` in NativeForms; missing ones: Removed .NET Framework controls (Menu, DataGrid, StatusBar, ToolBar) (#762)

Missing (4): every member

#### `DataGridPreferredColumnWidthTypeConverter`

missing: no `DataGridPreferredColumnWidthTypeConverter` in NativeForms; missing ones: Removed .NET Framework controls (Menu, DataGrid, StatusBar, ToolBar) (#762)

Missing (1): every member

#### `DataGridTableStyle`

mapped: → `DataGridView`; missing ones: Removed .NET Framework controls (Menu, DataGrid, StatusBar, ToolBar) (#762)

Missing (71):

- `CreateGridColumn(PropertyDescriptor)`, `CreateGridColumn(PropertyDescriptor, bool)`, `DefaultTableStyle`, `LinkHoverColor`, `OnAllowSortingChanged(EventArgs)`, `OnAlternatingBackColorChanged(EventArgs)`, `OnColumnHeadersVisibleChanged(EventArgs)`, `OnGridLineColorChanged(EventArgs)`, `OnGridLineStyleChanged(EventArgs)`, `OnHeaderBackColorChanged(EventArgs)`, `OnHeaderFontChanged(EventArgs)`, `OnHeaderForeColorChanged(EventArgs)`, `OnLinkColorChanged(EventArgs)`, `OnLinkHoverColorChanged(EventArgs)`, `OnMappingNameChanged(EventArgs)`, `OnPreferredColumnWidthChanged(EventArgs)`, `OnPreferredRowHeightChanged(EventArgs)`, `OnRowHeadersVisibleChanged(EventArgs)`, `OnSelectionBackColorChanged(EventArgs)`, `OnSelectionForeColorChanged(EventArgs)`, `ResetAlternatingBackColor()`, `ResetGridLineColor()`, `ResetHeaderBackColor()`, `ResetHeaderFont()`, `ResetHeaderForeColor()`, `ResetLinkColor()`, `ResetLinkHoverColor()`, `ResetSelectionBackColor()`, `ResetSelectionForeColor()`, `ShouldSerializeAlternatingBackColor()`, `ShouldSerializeBackColor()`, `ShouldSerializeForeColor()`, `ShouldSerializeGridLineColor()`, `ShouldSerializeHeaderBackColor()`, `ShouldSerializeHeaderForeColor()`, `ShouldSerializeLinkColor()`, `ShouldSerializeLinkHoverColor()`, `ShouldSerializePreferredRowHeight()`, `ShouldSerializeSelectionBackColor()`, `ShouldSerializeSelectionForeColor()`
- `EndEdit(DataGridColumnStyle, int, bool)`: NativeForms has it with other parameters
- `.ctor(CurrencyManager)`, `.ctor(bool)`: NativeForms' constructors take other arguments
- `BackColor`, `ForeColor`, `GridLineColor`, `HeaderBackColor`, `HeaderFont`, `HeaderForeColor`, `SelectionBackColor`, `SelectionForeColor`: unsupported in the mapping: Grid colours and fonts follow the theme (DataGridView cell styles, #448).
- `AllowSortingChanged`, `AlternatingBackColorChanged`, `BackColorChanged`, `ColumnHeadersVisibleChanged`, `ForeColorChanged`, `GridLineColorChanged`, `GridLineStyleChanged`, `HeaderBackColorChanged`, `HeaderFontChanged`, `HeaderForeColorChanged`, `LinkColorChanged`, `LinkHoverColorChanged`, `MappingNameChanged`, `PreferredColumnWidthChanged`, `PreferredRowHeightChanged`, `ReadOnlyChanged`, `RowHeaderWidthChanged`, `RowHeadersVisibleChanged`, `SelectionBackColorChanged`, `SelectionForeColorChanged`: unsupported in the mapping: The table style is folded into the grid at import; nothing raises its change events.

Rewritten (10):

- `OnReadOnlyChanged(EventArgs)`: an override runs from the `ReadOnlyChanged` event
- `OnRowHeaderWidthChanged(EventArgs)`: an override runs from the `RowHeaderWidthChanged` event
- `LinkColor`: dropped: No links to related rows are shown.
- `AllowSorting`, `AlternatingBackColor`, `DataGrid`, `GridColumnStyles`, `GridLineStyle`, `MappingName`, `PreferredColumnWidth`: translated

Mapped (11): `.ctor()`, `BeginEdit(DataGridColumnStyle, int)`, `ColumnHeadersVisible`, `OnBackColorChanged(EventArgs)`, `OnForeColorChanged(EventArgs)`, `PreferredRowHeight`, `ReadOnly`, `ResetBackColor()`, `ResetForeColor()`, `RowHeaderWidth`, `RowHeadersVisible`

#### `DataGridTextBox`

missing: no `DataGridTextBox` in NativeForms; missing ones: Removed .NET Framework controls (Menu, DataGrid, StatusBar, ToolBar) (#762)

Missing (3): every member

#### `DataGridTextBoxColumn`

mapped: → `DataGridViewColumn`; missing ones: Removed .NET Framework controls (Menu, DataGrid, StatusBar, ToolBar) (#762)

Missing (7):

- `EndEdit()`, `HideEditBox()`, `PaintText(Graphics, Rectangle, string, Brush, Brush, bool)`, `PaintText(Graphics, Rectangle, string, bool)`, `TextBox`
- `.ctor()`, `.ctor(PropertyDescriptor, string, bool)`: NativeForms' constructors take other arguments

Rewritten (2):

- `Format`, `FormatInfo`: translated

Mapped (3): `.ctor(PropertyDescriptor)`, `.ctor(PropertyDescriptor, bool)`, `.ctor(PropertyDescriptor, string)`

#### `DataGridView` (38)

mapped: → `DataGridView`; missing ones: DataGridView (#715)

Missing (54):

- `AccessibilityNotifyCurrentCellChanged(Point)`, `AdjustColumnHeaderBorderStyle(DataGridViewAdvancedBorderStyle, DataGridViewAdvancedBorderStyle, bool, bool)`, `AdjustedTopLeftHeaderBorderStyle`, `AdvancedCellBorderStyle`, `AdvancedColumnHeadersBorderStyle`, `AdvancedRowHeadersBorderStyle`, `CreateColumnsInstance()`, `CreateRowsInstance()`, `EditingPanel`, `HorizontalScrollBar`, `OnCellStyleContentChanged(DataGridViewCellStyleContentChangedEventArgs)`, `OnColumnDividerWidthChanged(DataGridViewColumnEventArgs)`, `OnColumnHeadersBorderStyleChanged(EventArgs)`, `OnColumnHeadersDefaultCellStyleChanged(EventArgs)`, `OnColumnHeadersHeightChanged(EventArgs)`, `OnColumnHeadersHeightSizeModeChanged(DataGridViewAutoSizeModeEventArgs)`, `OnRowDividerHeightChanged(DataGridViewRowEventArgs)`, `OnRowHeadersBorderStyleChanged(EventArgs)`, `OnRowHeadersDefaultCellStyleChanged(EventArgs)`, `OnRowHeadersWidthChanged(EventArgs)`, `OnRowHeadersWidthSizeModeChanged(DataGridViewAutoSizeModeEventArgs)`, `OnRowStateChanged(int, DataGridViewRowStateChangedEventArgs)`, `OnRowUnshared(DataGridViewRowEventArgs)`, `ProcessAKey(Keys)`, `ProcessControlShiftF10Keys(Keys)`, `ProcessDataGridViewKey(KeyEventArgs)`, `ProcessDeleteKey(Keys)`, `ProcessDownKey(Keys)`, `ProcessEndKey(Keys)`, `ProcessEnterKey(Keys)`, `ProcessEscapeKey(Keys)`, `ProcessF2Key(Keys)`, `ProcessF3Key(Keys)`, `ProcessHomeKey(Keys)`, `ProcessInsertKey(Keys)`, `ProcessLeftKey(Keys)`, `ProcessNextKey(Keys)`, `ProcessPriorKey(Keys)`, `ProcessRightKey(Keys)`, `ProcessSpaceKey(Keys)`, `ProcessTabKey(Keys)`, `ProcessUpKey(Keys)`, `ProcessZeroKey(Keys)`, `SetCurrentCellAddressCore(int, int, bool, bool, bool)`, `SetSelectedCellCore(int, int, bool)`, `SetSelectedColumnCore(int, bool)`, `SetSelectedRowCore(int, bool)`, `TopLeftHeaderCell`, `UserSetCursor`, `VerticalScrollBar`
- `OnDataError(bool, DataGridViewDataErrorEventArgs)`, `PaintBackground(Graphics, Rectangle, Rectangle)`: NativeForms has it with other parameters or not overridable
- `this[int, int] (set)`, `this[string, int] (set)`: an assignment: NativeForms has no setter

Rewritten (61):

- `OnAllowUserToAddRowsChanged(EventArgs)`: an override runs from the `AllowUserToAddRowsChanged` event
- `OnAllowUserToDeleteRowsChanged(EventArgs)`: an override runs from the `AllowUserToDeleteRowsChanged` event
- `OnAllowUserToOrderColumnsChanged(EventArgs)`: an override runs from the `AllowUserToOrderColumnsChanged` event
- `OnAllowUserToResizeColumnsChanged(EventArgs)`: an override runs from the `AllowUserToResizeColumnsChanged` event
- `OnAllowUserToResizeRowsChanged(EventArgs)`: an override runs from the `AllowUserToResizeRowsChanged` event
- `OnAlternatingRowsDefaultCellStyleChanged(EventArgs)`: an override runs from the `AlternatingRowsDefaultCellStyleChanged` event
- `OnAutoGenerateColumnsChanged(EventArgs)`: an override runs from the `AutoGenerateColumnsChanged` event
- `OnAutoSizeColumnModeChanged(DataGridViewAutoSizeColumnModeEventArgs)`: an override runs from the `AutoSizeColumnModeChanged` event
- `OnAutoSizeColumnsModeChanged(DataGridViewAutoSizeColumnsModeEventArgs)`: an override runs from the `AutoSizeColumnsModeChanged` event
- `OnAutoSizeRowsModeChanged(DataGridViewAutoSizeModeEventArgs)`: an override runs from the `AutoSizeRowsModeChanged` event
- `OnBackgroundColorChanged(EventArgs)`: an override runs from the `BackgroundColorChanged` event
- `OnBorderStyleChanged(EventArgs)`: an override runs from the `BorderStyleChanged` event
- `OnCellBorderStyleChanged(EventArgs)`: an override runs from the `CellBorderStyleChanged` event
- `OnCellContextMenuStripChanged(DataGridViewCellEventArgs)`: an override runs from the `CellContextMenuStripChanged` event
- `OnCellContextMenuStripNeeded(DataGridViewCellContextMenuStripNeededEventArgs)`: an override runs from the `CellContextMenuStripNeeded` event
- `OnCellEnter(DataGridViewCellEventArgs)`: an override runs from the `CellEnter` event
- `OnCellErrorTextChanged(DataGridViewCellEventArgs)`: an override runs from the `CellErrorTextChanged` event
- `OnCellLeave(DataGridViewCellEventArgs)`: an override runs from the `CellLeave` event
- `OnCellStateChanged(DataGridViewCellStateChangedEventArgs)`: an override runs from the `CellStateChanged` event
- `OnCellStyleChanged(DataGridViewCellEventArgs)`: an override runs from the `CellStyleChanged` event
- `OnCellToolTipTextChanged(DataGridViewCellEventArgs)`: an override runs from the `CellToolTipTextChanged` event
- `OnCellToolTipTextNeeded(DataGridViewCellToolTipTextNeededEventArgs)`: an override runs from the `CellToolTipTextNeeded` event
- `OnColumnAdded(DataGridViewColumnEventArgs)`: an override runs from the `ColumnAdded` event
- `OnColumnContextMenuStripChanged(DataGridViewColumnEventArgs)`: an override runs from the `ColumnContextMenuStripChanged` event
- `OnColumnDataPropertyNameChanged(DataGridViewColumnEventArgs)`: an override runs from the `ColumnDataPropertyNameChanged` event
- `OnColumnDefaultCellStyleChanged(DataGridViewColumnEventArgs)`: an override runs from the `ColumnDefaultCellStyleChanged` event
- `OnColumnDisplayIndexChanged(DataGridViewColumnEventArgs)`: an override runs from the `ColumnDisplayIndexChanged` event
- `OnColumnHeaderCellChanged(DataGridViewColumnEventArgs)`: an override runs from the `ColumnHeaderCellChanged` event
- `OnColumnMinimumWidthChanged(DataGridViewColumnEventArgs)`: an override runs from the `ColumnMinimumWidthChanged` event
- `OnColumnNameChanged(DataGridViewColumnEventArgs)`: an override runs from the `ColumnNameChanged` event
- `OnColumnRemoved(DataGridViewColumnEventArgs)`: an override runs from the `ColumnRemoved` event
- `OnColumnSortModeChanged(DataGridViewColumnEventArgs)`: an override runs from the `ColumnSortModeChanged` event
- `OnColumnStateChanged(DataGridViewColumnStateChangedEventArgs)`: an override runs from the `ColumnStateChanged` event
- `OnColumnToolTipTextChanged(DataGridViewColumnEventArgs)`: an override runs from the `ColumnToolTipTextChanged` event
- `OnColumnWidthChanged(DataGridViewColumnEventArgs)`: an override runs from the `ColumnWidthChanged` event
- `OnDataSourceChanged(EventArgs)`: an override runs from the `DataSourceChanged` event
- `OnDefaultCellStyleChanged(EventArgs)`: an override runs from the `DefaultCellStyleChanged` event
- `OnEditModeChanged(EventArgs)`: an override runs from the `EditModeChanged` event
- `OnGridColorChanged(EventArgs)`: an override runs from the `GridColorChanged` event
- `OnMultiSelectChanged(EventArgs)`: an override runs from the `MultiSelectChanged` event
- `OnReadOnlyChanged(EventArgs)`: an override runs from the `ReadOnlyChanged` event
- `OnRowContextMenuStripChanged(DataGridViewRowEventArgs)`: an override runs from the `RowContextMenuStripChanged` event
- `OnRowContextMenuStripNeeded(DataGridViewRowContextMenuStripNeededEventArgs)`: an override runs from the `RowContextMenuStripNeeded` event
- `OnRowDefaultCellStyleChanged(DataGridViewRowEventArgs)`: an override runs from the `RowDefaultCellStyleChanged` event
- `OnRowDirtyStateNeeded(QuestionEventArgs)`: an override runs from the `RowDirtyStateNeeded` event
- `OnRowEnter(DataGridViewCellEventArgs)`: an override runs from the `RowEnter` event
- `OnRowErrorTextChanged(DataGridViewRowEventArgs)`: an override runs from the `RowErrorTextChanged` event
- `OnRowHeaderCellChanged(DataGridViewRowEventArgs)`: an override runs from the `RowHeaderCellChanged` event
- `OnRowHeightChanged(DataGridViewRowEventArgs)`: an override runs from the `RowHeightChanged` event
- `OnRowHeightInfoNeeded(DataGridViewRowHeightInfoNeededEventArgs)`: an override runs from the `RowHeightInfoNeeded` event
- `OnRowHeightInfoPushed(DataGridViewRowHeightInfoPushedEventArgs)`: an override runs from the `RowHeightInfoPushed` event
- `OnRowLeave(DataGridViewCellEventArgs)`: an override runs from the `RowLeave` event
- `OnRowMinimumHeightChanged(DataGridViewRowEventArgs)`: an override runs from the `RowMinimumHeightChanged` event
- `OnRowsDefaultCellStyleChanged(EventArgs)`: an override runs from the `RowsDefaultCellStyleChanged` event
- `OnScroll(ScrollEventArgs)`: an override runs from the `Scroll` event
- `CellStyleContentChanged`: dropped: A DataGridViewCellStyle is a value, so no style changes in place; a changed one is assigned whole and raises that level's style-changed event.
- `ColumnDividerWidthChanged`: dropped: Columns have no divider of their own, so it never changes.
- `StyleChanged`: dropped: NativeForms has no ControlStyles (SetStyle, UpdateStyles), so nothing raises the event.
- `RowDividerHeightChanged`: dropped: Rows have no divider of their own, so it never changes.
- `RowUnshared`: dropped: The grid keeps no row objects, so no row is shared or ever unshared.
- `ColumnCount` (16): read: `Columns.Count`

Mapped (288): `.ctor()` (18), `AllowUserToAddRows` (4), `AllowUserToAddRowsChanged`, `AllowUserToDeleteRows` (4), `AllowUserToDeleteRowsChanged`, `AllowUserToOrderColumns` (1), `AllowUserToOrderColumnsChanged`, `AllowUserToResizeColumns` (3), `AllowUserToResizeColumnsChanged`, `AllowUserToResizeRows` (3), `AllowUserToResizeRowsChanged`, `AlternatingRowsDefaultCellStyle`, `AlternatingRowsDefaultCellStyleChanged`, `AreAllCellsSelected(bool)`, `AutoGenerateColumns`, `AutoGenerateColumnsChanged`, `AutoResizeColumn(int)`, `AutoResizeColumn(int, DataGridViewAutoSizeColumnMode)`, `AutoResizeColumn(int, DataGridViewAutoSizeColumnMode, bool)`, `AutoResizeColumnHeadersHeight()`, `AutoResizeColumnHeadersHeight(bool, bool)`, `AutoResizeColumnHeadersHeight(int)`, `AutoResizeColumnHeadersHeight(int, bool, bool)`, `AutoResizeColumns()`, `AutoResizeColumns(DataGridViewAutoSizeColumnsMode)`, `AutoResizeColumns(DataGridViewAutoSizeColumnsMode, bool)`, `AutoResizeRow(int)`, `AutoResizeRow(int, DataGridViewAutoSizeRowMode)`, `AutoResizeRow(int, DataGridViewAutoSizeRowMode, bool)`, `AutoResizeRowHeadersWidth(DataGridViewRowHeadersWidthSizeMode)` (2), `AutoResizeRowHeadersWidth(DataGridViewRowHeadersWidthSizeMode, bool, bool)`, `AutoResizeRowHeadersWidth(int, DataGridViewRowHeadersWidthSizeMode)`, `AutoResizeRowHeadersWidth(int, DataGridViewRowHeadersWidthSizeMode, bool, bool)`, `AutoResizeRows()`, `AutoResizeRows(DataGridViewAutoSizeRowsMode)`, `AutoResizeRows(DataGridViewAutoSizeRowsMode, bool)`, `AutoResizeRows(int, int, DataGridViewAutoSizeRowMode, bool)`, `AutoSizeColumnModeChanged`, `AutoSizeColumnsMode`, `AutoSizeColumnsModeChanged`, `AutoSizeRowsMode` (1), `AutoSizeRowsModeChanged`, `BackColorChanged`, `BackgroundColor` (2), `BackgroundColorChanged`, `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `BeginEdit(bool)`, `BorderStyle` (1), `BorderStyleChanged`, `CancelEdit()`, `CancelRowEdit` (1), `CellBeginEdit` (1), `CellBorderStyle`, `CellBorderStyleChanged`, `CellClick`, `CellContentClick`, `CellContentDoubleClick`, `CellContextMenuStripChanged`, `CellContextMenuStripNeeded`, `CellDoubleClick`, `CellEndEdit` (1), `CellEnter`, `CellErrorTextChanged`, `CellErrorTextNeeded`, `CellFormatting`, `CellLeave`, `CellMouseClick` (1), `CellMouseDoubleClick`, `CellMouseDown`, `CellMouseEnter`, `CellMouseLeave`, `CellMouseMove`, `CellMouseUp`, `CellPainting` (1), `CellParsing`, `CellStateChanged`, `CellStyleChanged`, `CellToolTipTextChanged`, `CellToolTipTextNeeded`, `CellValidated`, `CellValidating`, `CellValueChanged`, `CellValueNeeded` (3), `CellValuePushed` (1), `ClearSelection()`, `ClearSelection(int, int, bool)`, `ClipboardCopyMode`, `ColumnAdded`, `ColumnContextMenuStripChanged`, `ColumnDataPropertyNameChanged`, `ColumnDefaultCellStyleChanged`, `ColumnDisplayIndexChanged`, `ColumnDividerDoubleClick`, `ColumnHeaderCellChanged`, `ColumnHeaderMouseClick`, `ColumnHeaderMouseDoubleClick`, `ColumnHeadersBorderStyle`, `ColumnHeadersBorderStyleChanged`, `ColumnHeadersDefaultCellStyle` (8), `ColumnHeadersDefaultCellStyleChanged`, `ColumnHeadersHeight` (2), `ColumnHeadersHeightChanged`, `ColumnHeadersHeightSizeMode` (14), `ColumnHeadersHeightSizeModeChanged`, `ColumnHeadersVisible` (2), `ColumnMinimumWidthChanged`, `ColumnNameChanged`, `ColumnRemoved`, `ColumnSortModeChanged`, `ColumnStateChanged`, `ColumnToolTipTextChanged`, `ColumnWidthChanged`, `Columns` (38), `CommitEdit(DataGridViewDataErrorContexts)`, `CurrentCell` (7), `CurrentCellAddress` (1), `CurrentCellChanged`, `CurrentCellDirtyStateChanged`, `CurrentRow`, `DataBindingComplete`, `DataError`, `DataMember` (3), `DataMemberChanged`, `DataSource` (16), `DataSourceChanged`, `DefaultCellStyle` (5), `DefaultCellStyleChanged`, `DefaultValuesNeeded`, `DisplayedColumnCount(bool)`, `DisplayedRowCount(bool)`, `EditMode`, `EditModeChanged`, `EditingControl` (1), `EditingControlShowing` (1), `EnableHeadersVisualStyles`, `EndEdit()`, `EndEdit(DataGridViewDataErrorContexts)`, `FirstDisplayedCell`, `FirstDisplayedScrollingColumnHiddenWidth`, `FirstDisplayedScrollingColumnIndex`, `FirstDisplayedScrollingRowIndex`, `FontChanged`, `ForeColorChanged`, `GetCellCount(DataGridViewElementStates)`, `GetCellDisplayRectangle(int, int, bool)` (3), `GetClipboardContent()`, `GetColumnDisplayRectangle(int, bool)`, `GetRowDisplayRectangle(int, bool)`, `GridColor` (2), `GridColorChanged`, `HitTest(int, int)`, `HorizontalScrollingOffset`, `InvalidateCell(DataGridViewCell)`, `InvalidateCell(int, int)`, `InvalidateColumn(int)`, `InvalidateRow(int)`, `IsCurrentCellDirty` (1), `IsCurrentCellInEditMode` (1), `IsCurrentRowDirty`, `MultiSelect` (2), `MultiSelectChanged`, `NewRowIndex`, `NewRowNeeded` (1), `NotifyCurrentCellDirty(bool)` (1), `OnCancelRowEdit(QuestionEventArgs)`, `OnCellBeginEdit(DataGridViewCellCancelEventArgs)`, `OnCellClick(DataGridViewCellEventArgs)`, `OnCellContentClick(DataGridViewCellEventArgs)`, `OnCellContentDoubleClick(DataGridViewCellEventArgs)`, `OnCellDoubleClick(DataGridViewCellEventArgs)`, `OnCellEndEdit(DataGridViewCellEventArgs)`, `OnCellErrorTextNeeded(DataGridViewCellErrorTextNeededEventArgs)`, `OnCellFormatting(DataGridViewCellFormattingEventArgs)`, `OnCellMouseClick(DataGridViewCellMouseEventArgs)`, `OnCellMouseDoubleClick(DataGridViewCellMouseEventArgs)`, `OnCellMouseDown(DataGridViewCellMouseEventArgs)`, `OnCellMouseEnter(DataGridViewCellEventArgs)`, `OnCellMouseLeave(DataGridViewCellEventArgs)`, `OnCellMouseMove(DataGridViewCellMouseEventArgs)`, `OnCellMouseUp(DataGridViewCellMouseEventArgs)`, `OnCellPainting(DataGridViewCellPaintingEventArgs)`, `OnCellParsing(DataGridViewCellParsingEventArgs)`, `OnCellValidated(DataGridViewCellEventArgs)`, `OnCellValidating(DataGridViewCellValidatingEventArgs)`, `OnCellValueChanged(DataGridViewCellEventArgs)`, `OnCellValueNeeded(DataGridViewCellValueEventArgs)`, `OnCellValuePushed(DataGridViewCellValueEventArgs)`, `OnColumnDividerDoubleClick(DataGridViewColumnDividerDoubleClickEventArgs)`, `OnColumnHeaderMouseClick(DataGridViewCellMouseEventArgs)`, `OnColumnHeaderMouseDoubleClick(DataGridViewCellMouseEventArgs)`, `OnCurrentCellChanged(EventArgs)`, `OnCurrentCellDirtyStateChanged(EventArgs)`, `OnDataBindingComplete(DataGridViewBindingCompleteEventArgs)`, `OnDataMemberChanged(EventArgs)`, `OnDefaultValuesNeeded(DataGridViewRowEventArgs)`, `OnEditingControlShowing(DataGridViewEditingControlShowingEventArgs)`, `OnNewRowNeeded(DataGridViewRowEventArgs)`, `OnRowDividerDoubleClick(DataGridViewRowDividerDoubleClickEventArgs)`, `OnRowErrorTextNeeded(DataGridViewRowErrorTextNeededEventArgs)`, `OnRowHeaderMouseClick(DataGridViewCellMouseEventArgs)`, `OnRowHeaderMouseDoubleClick(DataGridViewCellMouseEventArgs)`, `OnRowPostPaint(DataGridViewRowPostPaintEventArgs)`, `OnRowPrePaint(DataGridViewRowPrePaintEventArgs)`, `OnRowValidated(DataGridViewCellEventArgs)`, `OnRowValidating(DataGridViewCellCancelEventArgs)`, `OnRowsAdded(DataGridViewRowsAddedEventArgs)`, `OnRowsRemoved(DataGridViewRowsRemovedEventArgs)`, `OnSelectionChanged(EventArgs)`, `OnSortCompare(DataGridViewSortCompareEventArgs)`, `OnSorted(EventArgs)`, `OnUserAddedRow(DataGridViewRowEventArgs)`, `OnUserDeletedRow(DataGridViewRowEventArgs)`, `OnUserDeletingRow(DataGridViewRowCancelEventArgs)`, `Padding`, `PaddingChanged`, `ReadOnly` (2), `ReadOnlyChanged`, `RefreshEdit()`, `RowContextMenuStripChanged`, `RowContextMenuStripNeeded`, `RowCount` (13), `RowDefaultCellStyleChanged`, `RowDirtyStateNeeded` (1), `RowDividerDoubleClick`, `RowEnter`, `RowErrorTextChanged`, `RowErrorTextNeeded`, `RowHeaderCellChanged`, `RowHeaderMouseClick`, `RowHeaderMouseDoubleClick`, `RowHeadersBorderStyle` (1), `RowHeadersBorderStyleChanged`, `RowHeadersDefaultCellStyle` (3), `RowHeadersDefaultCellStyleChanged`, `RowHeadersVisible` (3), `RowHeadersWidth` (2), `RowHeadersWidthChanged`, `RowHeadersWidthSizeMode` (1), `RowHeadersWidthSizeModeChanged`, `RowHeightChanged`, `RowHeightInfoNeeded`, `RowHeightInfoPushed`, `RowLeave`, `RowMinimumHeightChanged`, `RowPostPaint`, `RowPrePaint`, `RowStateChanged`, `RowTemplate` (6), `RowValidated` (1), `RowValidating`, `Rows` (51), `RowsAdded` (1), `RowsDefaultCellStyle`, `RowsDefaultCellStyleChanged`, `RowsRemoved`, `Scroll` (1), `ScrollBars` (2), `SelectAll()`, `SelectedCells` (7), `SelectedColumns`, `SelectedRows`, `SelectionChanged`, `SelectionMode` (2), `ShowCellErrors`, `ShowCellToolTips`, `ShowEditingIcon`, `ShowRowErrors`, `Sort(DataGridViewColumn, ListSortDirection)`, `Sort(IComparer)`, `SortCompare`, `SortOrder`, `Sorted`, `SortedColumn`, `StandardTab`, `TextChanged`, `UpdateCellErrorText(int, int)`, `UpdateCellValue(int, int)`, `UpdateRowErrorText(int)`, `UpdateRowErrorText(int, int)`, `UpdateRowHeightInfo(int, bool)`, `UserAddedRow`, `UserDeletedRow`, `UserDeletingRow` (1), `VerticalScrollingOffset`, `VirtualMode` (3), `this[int, int]` (5), `this[string, int]`

#### `DataGridView.DataGridViewAccessibleObject`

missing: no `DataGridView.DataGridViewAccessibleObject` in NativeForms; missing ones: DataGridView (#715)

Missing (1): every member

#### `DataGridView.DataGridViewControlCollection`

missing: no `DataGridView.DataGridViewControlCollection` in NativeForms; missing ones: DataGridView (#715)

Missing (3): every member

#### `DataGridView.DataGridViewTopRowAccessibleObject`

missing: no `DataGridView.DataGridViewTopRowAccessibleObject` in NativeForms; missing ones: DataGridView (#715)

Missing (3): every member

#### `DataGridView.HitTestInfo`

mapped: → `DataGridView.HitTestInfo`

Mapped (6): every member

#### `DataGridViewAdvancedBorderStyle`

missing: no `DataGridViewAdvancedBorderStyle` in NativeForms; missing ones: DataGridView (#715)

Missing (6): every member

#### `DataGridViewAdvancedCellBorderStyle`

missing: no `DataGridViewAdvancedCellBorderStyle` in NativeForms; missing ones: DataGridView (#715)

Missing (8): every member

#### `DataGridViewAutoSizeColumnMode` (2)

mapped: → `DataGridViewAutoSizeColumnMode`

Mapped (8): every member; used: `Fill` (2)

#### `DataGridViewAutoSizeColumnModeEventArgs`

mapped: → `DataGridViewAutoSizeColumnModeEventArgs`

Mapped (3): every member

#### `DataGridViewAutoSizeColumnModeEventHandler`

mapped: → `System.EventHandler<DataGridViewAutoSizeColumnModeEventArgs>`

#### `DataGridViewAutoSizeColumnsMode`

mapped: → `DataGridViewAutoSizeColumnMode`

Mapped (7): every member

#### `DataGridViewAutoSizeColumnsModeEventArgs`

mapped: → `System.EventArgs`; missing ones: DataGridView (#715)

Missing (2):

- `PreviousModes`
- `.ctor(DataGridViewAutoSizeColumnMode[])`: NativeForms' constructors take other arguments

#### `DataGridViewAutoSizeColumnsModeEventHandler`

mapped: → `System.EventHandler<System.EventArgs>`

#### `DataGridViewAutoSizeModeEventArgs`

mapped: → `System.EventArgs`; missing ones: DataGridView (#715)

Missing (2):

- `PreviousModeAutoSized`
- `.ctor(bool)`: NativeForms' constructors take other arguments

#### `DataGridViewAutoSizeModeEventHandler`

mapped: → `System.EventHandler<System.EventArgs>`

#### `DataGridViewAutoSizeRowMode`

mapped: → `DataGridViewAutoSizeRowMode`

Mapped (3): every member

#### `DataGridViewAutoSizeRowsMode` (1)

mapped: → `DataGridViewAutoSizeRowsMode`

Mapped (7): every member; used: `AllCells` (1)

#### `DataGridViewBand`

missing: no `DataGridViewBand` in NativeForms; missing ones: DataGridView (#715)

Missing (10):

- `Clone()`, `DefaultHeaderCellType`, `Displayed`, `Dispose()`, `Dispose(bool)`, `HasDefaultCellStyle`, `HeaderCellCore`, `IsRow`
- `InheritedStyle`, `Selected`: NativeForms has it only on `DataGridViewRow`

Mapped (8): `ContextMenuStrip`, `DefaultCellStyle` (3), `Frozen`, `Index` (7), `ReadOnly` (2), `Resizable` (1), `Tag`, `Visible` (3)

#### `DataGridViewBindingCompleteEventArgs`

mapped: → `DataGridViewBindingCompleteEventArgs`

Mapped (2): every member

#### `DataGridViewBindingCompleteEventHandler`

mapped: → `System.EventHandler<DataGridViewBindingCompleteEventArgs>`

#### `DataGridViewButtonCell`

mapped: → `DataGridViewButtonCell`; missing ones: DataGridView (#715)

Missing (2):

- `.ctor()`, `FlatStyle`

Out of scope (1):

- `UseColumnTextForButtonValue (set)`: a grid cell's kind settings are its column's, which all its cells share: a NativeForms cell is a view that reads them from its `DataGridViewColumn`, where code sets them

Mapped (1): `UseColumnTextForButtonValue`

#### `DataGridViewButtonCell.DataGridViewButtonCellAccessibleObject`

missing: no `DataGridViewButtonCellAccessibleObject` in NativeForms; missing ones: DataGridView (#715)

Missing (1): every member

#### `DataGridViewButtonColumn` (2)

mapped: → `DataGridViewColumn`

Rewritten (2):

- `FlatStyle`: dropped: The button is painted in the platform's own theme.
- `.ctor()` (1): in `InitializeComponent`: a `DataGridViewColumn` of `Kind` Button

Mapped (2): `Text` (1), `UseColumnTextForButtonValue` (1)

#### `DataGridViewCell` (6)

mapped: → `DataGridViewCell`; missing ones: DataGridView (#715)

Missing (83):

- `.ctor()`, `AccessibilityObject`, `AdjustCellBorderStyle(DataGridViewAdvancedBorderStyle, DataGridViewAdvancedBorderStyle, bool, bool, bool, bool)`, `BorderWidths(DataGridViewAdvancedBorderStyle)`, `ClickUnsharesRow(DataGridViewCellEventArgs)`, `Clone()`, `ContentBounds`, `ContentClickUnsharesRow(DataGridViewCellEventArgs)`, `ContentDoubleClickUnsharesRow(DataGridViewCellEventArgs)`, `CreateAccessibilityInstance()`, `DefaultNewRowValue`, `DetachEditingControl()`, `Displayed`, `Dispose()`, `Dispose(bool)`, `DoubleClickUnsharesRow(DataGridViewCellEventArgs)`, `EditedFormattedValue`, `EnterUnsharesRow(int, bool)`, `ErrorIconBounds`, `FormattedValueType`, `Frozen`, `GetClipboardContent(int, bool, bool, bool, bool, string)`, `GetContentBounds(Graphics, DataGridViewCellStyle, int)`, `GetContentBounds(int)`, `GetEditedFormattedValue(int, DataGridViewDataErrorContexts)`, `GetErrorIconBounds(Graphics, DataGridViewCellStyle, int)`, `GetErrorText(int)`, `GetFormattedValue(object, int, ref DataGridViewCellStyle, TypeConverter, TypeConverter, DataGridViewDataErrorContexts)`, `GetInheritedContextMenuStrip(int)`, `GetInheritedState(int)`, `GetInheritedStyle(DataGridViewCellStyle, int, bool)`, `GetPreferredSize(Graphics, DataGridViewCellStyle, int, Size)`, `GetSize(int)`, `GetValue(int)`, `HasStyle`, `InheritedState`, `InitializeEditingControl(int, object, DataGridViewCellStyle)` (2), `KeyDownUnsharesRow(KeyEventArgs, int)`, `KeyEntersEditMode(KeyEventArgs)`, `KeyPressUnsharesRow(KeyPressEventArgs, int)`, `KeyUpUnsharesRow(KeyEventArgs, int)`, `LeaveUnsharesRow(int, bool)`, `MeasureTextHeight(Graphics, string, Font, int, TextFormatFlags)`, `MeasureTextHeight(Graphics, string, Font, int, TextFormatFlags, out bool)`, `MeasureTextPreferredSize(Graphics, string, Font, float, TextFormatFlags)`, `MeasureTextSize(Graphics, string, Font, TextFormatFlags)`, `MeasureTextWidth(Graphics, string, Font, int, TextFormatFlags)`, `MouseClickUnsharesRow(DataGridViewCellMouseEventArgs)`, `MouseDoubleClickUnsharesRow(DataGridViewCellMouseEventArgs)`, `MouseDownUnsharesRow(DataGridViewCellMouseEventArgs)`, `MouseEnterUnsharesRow(int)`, `MouseLeaveUnsharesRow(int)`, `MouseMoveUnsharesRow(DataGridViewCellMouseEventArgs)`, `MouseUpUnsharesRow(DataGridViewCellMouseEventArgs)`, `OnClick(DataGridViewCellEventArgs)`, `OnContentClick(DataGridViewCellEventArgs)`, `OnContentDoubleClick(DataGridViewCellEventArgs)`, `OnDoubleClick(DataGridViewCellEventArgs)`, `OnEnter(int, bool)`, `OnKeyDown(KeyEventArgs, int)`, `OnKeyPress(KeyPressEventArgs, int)`, `OnKeyUp(KeyEventArgs, int)`, `OnLeave(int, bool)`, `OnMouseClick(DataGridViewCellMouseEventArgs)`, `OnMouseDoubleClick(DataGridViewCellMouseEventArgs)`, `OnMouseDown(DataGridViewCellMouseEventArgs)`, `OnMouseEnter(int)`, `OnMouseLeave(int)`, `OnMouseMove(DataGridViewCellMouseEventArgs)`, `OnMouseUp(DataGridViewCellMouseEventArgs)`, `Paint(Graphics, Rectangle, Rectangle, int, DataGridViewElementStates, object, object, string, DataGridViewCellStyle, DataGridViewAdvancedBorderStyle, DataGridViewPaintParts)`, `PaintBorder(Graphics, Rectangle, Rectangle, DataGridViewCellStyle, DataGridViewAdvancedBorderStyle)`, `PaintErrorIcon(Graphics, Rectangle, Rectangle, string)`, `ParseFormattedValue(object, DataGridViewCellStyle, TypeConverter, TypeConverter)`, `PositionEditingControl(bool, bool, Rectangle, Rectangle, DataGridViewCellStyle, bool, bool, bool, bool)`, `PositionEditingPanel(Rectangle, Rectangle, DataGridViewCellStyle, bool, bool, bool, bool)`, `PreferredSize`, `Resizable`, `SetValue(int, object)`, `Size`, `ValueType`, `Visible`
- `Selected (set)`: an assignment: NativeForms has no setter

Mapped (16): `ColumnIndex` (4), `ContextMenuStrip`, `EditType` (1), `ErrorText`, `FormattedValue`, `InheritedStyle`, `IsInEditMode`, `OwningColumn` (1), `OwningRow`, `ReadOnly` (2), `RowIndex` (2), `Selected`, `Style` (5), `Tag`, `ToolTipText`, `Value` (31)

#### `DataGridViewCell.DataGridViewCellAccessibleObject`

missing: no `DataGridViewCell.DataGridViewCellAccessibleObject` in NativeForms; missing ones: DataGridView (#715)

Missing (3): every member

#### `DataGridViewCellBorderStyle`

mapped: → `DataGridViewCellBorderStyle`

Mapped (11): every member

#### `DataGridViewCellCancelEventArgs` (1)

mapped: → `DataGridViewCellCancelEventArgs`

Mapped (3): every member; used: `ColumnIndex` (2), `RowIndex` (1)

#### `DataGridViewCellCancelEventHandler` (1)

mapped: → `System.EventHandler<DataGridViewCellCancelEventArgs>`

#### `DataGridViewCellCollection`

mapped: → `DataGridViewCellCollection`; missing ones: DataGridView (#715)

Missing (13):

- `.ctor(DataGridViewRow)`, `Add(DataGridViewCell)`, `AddRange(params DataGridViewCell[])`, `Clear()`, `Contains(DataGridViewCell)`, `CopyTo(DataGridViewCell[], int)`, `IndexOf(DataGridViewCell)`, `Insert(int, DataGridViewCell)`, `OnCollectionChanged(CollectionChangeEventArgs)`, `Remove(DataGridViewCell)`, `RemoveAt(int)`
- `this[int] (set)`, `this[string] (set)`: an assignment: NativeForms has no setter

Rewritten (1):

- `CollectionChanged`: dropped: A row's cells follow the grid's columns; Columns raises no change events.

Mapped (2): `this[int]` (24), `this[string]`

#### `DataGridViewCellContextMenuStripNeededEventArgs`

mapped: → `DataGridViewCellContextMenuStripNeededEventArgs`

Mapped (2): every member

#### `DataGridViewCellContextMenuStripNeededEventHandler`

mapped: → `System.EventHandler<DataGridViewCellContextMenuStripNeededEventArgs>`

#### `DataGridViewCellErrorTextNeededEventArgs`

mapped: → `DataGridViewCellErrorTextNeededEventArgs`

Mapped (1): every member

#### `DataGridViewCellErrorTextNeededEventHandler`

mapped: → `System.EventHandler<DataGridViewCellErrorTextNeededEventArgs>`

#### `DataGridViewCellEventArgs` (2)

mapped: → `DataGridViewCellEventArgs`

Mapped (3): every member; used: `ColumnIndex` (1), `RowIndex` (4)

#### `DataGridViewCellEventHandler` (1)

mapped: → `System.EventHandler<DataGridViewCellEventArgs>`

#### `DataGridViewCellFormattingEventArgs`

mapped: → `DataGridViewCellFormattingEventArgs`; missing ones: DataGridView (#715)

Missing (2):

- `.ctor(int, int, object, Type, DataGridViewCellStyle)`: NativeForms' constructors take other arguments
- `CellStyle (set)`: an assignment: NativeForms has no setter

Mapped (4): `CellStyle`, `ColumnIndex`, `FormattingApplied`, `RowIndex`

#### `DataGridViewCellFormattingEventHandler`

mapped: → `System.EventHandler<DataGridViewCellFormattingEventArgs>`

#### `DataGridViewCellMouseEventArgs` (1)

mapped: → `DataGridViewCellMouseEventArgs`; missing ones: DataGridView (#715)

Missing (1):

- `.ctor(int, int, int, int, MouseEventArgs)`: NativeForms' constructors take other arguments

Mapped (2): `ColumnIndex`, `RowIndex` (1)

#### `DataGridViewCellMouseEventHandler` (1)

mapped: → `System.EventHandler<DataGridViewCellMouseEventArgs>`

#### `DataGridViewCellPaintingEventArgs` (1)

mapped: → `DataGridViewCellPaintingEventArgs`; missing ones: DataGridView (#715)

Missing (2):

- `.ctor(DataGridView, Graphics, Rectangle, Rectangle, int, int, DataGridViewElementStates, object, object, string, DataGridViewCellStyle, DataGridViewAdvancedBorderStyle, DataGridViewPaintParts)`, `AdvancedBorderStyle`

Mapped (14): `CellBounds` (4), `CellStyle`, `ClipBounds`, `ColumnIndex` (1), `ErrorText`, `FormattedValue`, `Graphics`, `Paint(Rectangle, DataGridViewPaintParts)`, `PaintBackground(Rectangle, bool)` (1), `PaintContent(Rectangle)` (1), `PaintParts`, `RowIndex` (1), `State`, `Value`

#### `DataGridViewCellPaintingEventHandler` (1)

mapped: → `System.EventHandler<DataGridViewCellPaintingEventArgs>`

#### `DataGridViewCellParsingEventArgs`

mapped: → `DataGridViewCellParsingEventArgs`; missing ones: DataGridView (#715)

Missing (1):

- `InheritedCellStyle (set)`: an assignment: NativeForms has no setter

Mapped (5): `.ctor(int, int, object, Type, DataGridViewCellStyle)`, `ColumnIndex`, `InheritedCellStyle`, `ParsingApplied`, `RowIndex`

#### `DataGridViewCellParsingEventHandler`

mapped: → `System.EventHandler<DataGridViewCellParsingEventArgs>`

#### `DataGridViewCellStateChangedEventArgs`

mapped: → `DataGridViewCellStateChangedEventArgs`

Mapped (3): every member

#### `DataGridViewCellStateChangedEventHandler`

mapped: → `System.EventHandler<DataGridViewCellStateChangedEventArgs>`

#### `DataGridViewCellStyle` (6)

mapped: → `DataGridViewCellStyle`; missing ones: DataGridView (#715)

Missing (1):

- `IsFormatProviderDefault`

Rewritten (2):

- `Clone()`: translated: Reading a value copies it; new DataGridViewCellStyle(other) becomes (other), or (other) with { … } with an initializer.
- `ApplyStyle(DataGridViewCellStyle)`: translated: The style takes every member the other one sets; the changed value is written back to the property, or to every property a local was read from or given to, as WinForms' shared style would change there. A field or parameter it cannot write back is reported.

Mapped (17): `.ctor()` (3), `.ctor(DataGridViewCellStyle)`, `Alignment` (5), `BackColor` (5), `DataSourceNullValue`, `Font` (14), `ForeColor` (11), `Format`, `FormatProvider`, `IsDataSourceNullValueDefault`, `IsNullValueDefault`, `NullValue`, `Padding`, `SelectionBackColor` (4), `SelectionForeColor` (4), `Tag`, `WrapMode` (3)

#### `DataGridViewCellStyleContentChangedEventArgs`

missing: no `DataGridViewCellStyleContentChangedEventArgs` in NativeForms; missing ones: DataGridView (#715)

Missing (2): every member

#### `DataGridViewCellStyleContentChangedEventHandler`

missing: no `System.EventHandler<DataGridViewCellStyleContentChangedEventArgs>` in NativeForms; missing ones: DataGridView (#715)

#### `DataGridViewCellStyleConverter`

missing: no `DataGridViewCellStyleConverter` in NativeForms; missing ones: DataGridView (#715)

Missing (1): every member

#### `DataGridViewCellStyleScopes`

missing: no `DataGridViewCellStyleScopes` in NativeForms; missing ones: DataGridView (#715)

Missing (9): every member

#### `DataGridViewCellToolTipTextNeededEventArgs`

mapped: → `DataGridViewCellToolTipTextNeededEventArgs`

Mapped (1): every member

#### `DataGridViewCellToolTipTextNeededEventHandler`

mapped: → `System.EventHandler<DataGridViewCellToolTipTextNeededEventArgs>`

#### `DataGridViewCellValidatingEventArgs`

mapped: → `DataGridViewCellValidatingEventArgs`; missing ones: DataGridView (#715)

Missing (1):

- `FormattedValue`

Mapped (2): `ColumnIndex`, `RowIndex`

#### `DataGridViewCellValidatingEventHandler`

mapped: → `System.EventHandler<DataGridViewCellValidatingEventArgs>`

#### `DataGridViewCellValueEventArgs` (4)

mapped: → `DataGridViewCellValueEventArgs`

Mapped (4): every member; used: `ColumnIndex` (4), `RowIndex` (8), `Value` (11)

#### `DataGridViewCellValueEventHandler` (2)

mapped: → `System.EventHandler<DataGridViewCellValueEventArgs>`

#### `DataGridViewCheckBoxCell`

mapped: → `DataGridViewCheckBoxCell`; missing ones: DataGridView (#715)

Missing (7):

- `.ctor()`, `.ctor(bool)`, `EditingCellFormattedValue`, `EditingCellValueChanged`, `FlatStyle`, `GetEditingCellFormattedValue(DataGridViewDataErrorContexts)`, `PrepareEditingCellForEdit(bool)`

Out of scope (4):

- `FalseValue (set)`, `IndeterminateValue (set)`, `ThreeState (set)`, `TrueValue (set)`: a grid cell's kind settings are its column's, which all its cells share: a NativeForms cell is a view that reads them from its `DataGridViewColumn`, where code sets them

Mapped (4): `FalseValue`, `IndeterminateValue`, `ThreeState`, `TrueValue`

#### `DataGridViewCheckBoxCell.DataGridViewCheckBoxCellAccessibleObject`

missing: no `DataGridViewCheckBoxCellAccessibleObject` in NativeForms; missing ones: DataGridView (#715)

Missing (1): every member

#### `DataGridViewCheckBoxColumn` (6)

mapped: → `DataGridViewColumn`

Rewritten (2):

- `FlatStyle`: dropped: The check box is painted in the platform's own theme.
- `.ctor()` (3): in `InitializeComponent`: a `DataGridViewColumn` of `Kind` Check

Mapped (5): `.ctor(bool)`, `FalseValue`, `IndeterminateValue`, `ThreeState` (1), `TrueValue`

#### `DataGridViewClipboardCopyMode`

mapped: → `DataGridViewClipboardCopyMode`

Mapped (4): every member

#### `DataGridViewColumn` (7)

mapped: → `DataGridViewColumn`; missing ones: DataGridView (#715)

Missing (6):

- `CellType`, `Disposed`, `GetPreferredWidth(DataGridViewAutoSizeColumnMode, bool)`, `InheritedAutoSizeMode`, `IsDataBound`, `Site`

Rewritten (3):

- `DividerWidth`: dropped: Columns have no divider of their own; the grid lines separate them.
- `CellTemplate` (8): dropped: The grid keeps no cell objects: the column's Kind, which the column type gives, and its selectors stand for the template.
- `.ctor()`: in `InitializeComponent`: a `DataGridViewColumn` of `Kind` Text

Mapped (13): `.ctor(DataGridViewCell)` (1), `AutoSizeMode` (2), `DataPropertyName` (3), `DisplayIndex`, `FillWeight`, `HeaderCell` (6), `HeaderText` (37), `MinimumWidth` (1), `Name` (29), `SortMode`, `ToolTipText`, `ValueType` (1), `Width` (20)

#### `DataGridViewColumnCollection`

mapped: → `DataGridViewColumnCollection`; missing ones: DataGridView (#715)

Missing (10):

- `.ctor(DataGridView)`, `DataGridView`, `GetColumnCount(DataGridViewElementStates)`, `GetColumnsWidth(DataGridViewElementStates)`, `GetFirstColumn(DataGridViewElementStates)`, `GetFirstColumn(DataGridViewElementStates, DataGridViewElementStates)`, `GetLastColumn(DataGridViewElementStates, DataGridViewElementStates)`, `GetNextColumn(DataGridViewColumn, DataGridViewElementStates, DataGridViewElementStates)`, `GetPreviousColumn(DataGridViewColumn, DataGridViewElementStates, DataGridViewElementStates)`, `OnCollectionChanged(CollectionChangeEventArgs)`

Rewritten (1):

- `CollectionChanged`: dropped: ColumnAdded and ColumnRemoved report the same changes on the grid.

Mapped (14): `Add(DataGridViewColumn)` (9), `Add(string, string)` (7), `AddRange(params DataGridViewColumn[])` (5), `Clear()`, `Contains(DataGridViewColumn)`, `Contains(string)`, `CopyTo(DataGridViewColumn[], int)`, `IndexOf(DataGridViewColumn)`, `Insert(int, DataGridViewColumn)`, `Remove(DataGridViewColumn)`, `Remove(string)`, `RemoveAt(int)`, `this[int]` (11), `this[string]` (4)

#### `DataGridViewColumnDesignTimeVisibleAttribute`

missing: no `DataGridViewColumnDesignTimeVisibleAttribute` in NativeForms; missing ones: DataGridView (#715)

Missing (6): every member

#### `DataGridViewColumnDividerDoubleClickEventArgs`

mapped: → `DataGridViewColumnDividerDoubleClickEventArgs`; missing ones: DataGridView (#715)

Missing (1):

- `.ctor(int, HandledMouseEventArgs)`: NativeForms' constructors take other arguments

Mapped (1): `ColumnIndex`

#### `DataGridViewColumnDividerDoubleClickEventHandler`

mapped: → `System.EventHandler<DataGridViewColumnDividerDoubleClickEventArgs>`

#### `DataGridViewColumnEventArgs`

mapped: → `DataGridViewColumnEventArgs`

Mapped (2): every member

#### `DataGridViewColumnEventHandler`

mapped: → `System.EventHandler<DataGridViewColumnEventArgs>`

#### `DataGridViewColumnHeaderCell`

mapped: → `DataGridViewColumnHeaderCell`

Mapped (2): every member

#### `DataGridViewColumnHeaderCell.DataGridViewColumnHeaderCellAccessibleObject`

missing: no `DataGridViewColumnHeaderCell.DataGridViewColumnHeaderCellAccessibleObject` in NativeForms; missing ones: DataGridView (#715)

Missing (1): every member

#### `DataGridViewColumnHeadersHeightSizeMode` (14)

mapped: → `DataGridViewColumnHeadersHeightSizeMode`

Mapped (3): every member; used: `AutoSize` (13), `EnableResizing` (1)

#### `DataGridViewColumnSortMode`

mapped: → `DataGridViewColumnSortMode`

Mapped (3): every member

#### `DataGridViewColumnStateChangedEventArgs`

mapped: → `DataGridViewColumnStateChangedEventArgs`

Mapped (3): every member

#### `DataGridViewColumnStateChangedEventHandler`

mapped: → `System.EventHandler<DataGridViewColumnStateChangedEventArgs>`

#### `DataGridViewComboBoxCell` (4)

mapped: → `DataGridViewComboBoxCell`; missing ones: DataGridView (#715)

Missing (2):

- `.ctor()`, `FlatStyle`

Out of scope (9):

- `AutoComplete (set)`, `DataSource (set)`, `DisplayMember (set)`, `DisplayStyle (set)`, `DisplayStyleForCurrentCellOnly (set)`, `DropDownWidth (set)`, `MaxDropDownItems (set)`, `Sorted (set)`, `ValueMember (set)`: a grid cell's kind settings are its column's, which all its cells share: a NativeForms cell is a view that reads them from its `DataGridViewColumn`, where code sets them

Mapped (10): `AutoComplete`, `DataSource`, `DisplayMember`, `DisplayStyle`, `DisplayStyleForCurrentCellOnly`, `DropDownWidth`, `Items` (6), `MaxDropDownItems`, `Sorted`, `ValueMember`

#### `DataGridViewComboBoxCell.DataGridViewComboBoxCellAccessibleObject`

missing: no `DataGridViewComboBoxCellAccessibleObject` in NativeForms; missing ones: DataGridView (#715)

Missing (1): every member

#### `DataGridViewComboBoxCell.ObjectCollection`

mapped: → `ComponentModel.ObservableList<object?>` (through `DataGridViewComboBoxCell.Items`)

Mapped (15): every member; used: `Add(object)` (5), `AddRange(params object[])` (1), `Count` (3)

#### `DataGridViewComboBoxColumn` (12)

mapped: → `DataGridViewColumn`

Rewritten (2):

- `FlatStyle` (3): dropped: The cell is painted in the platform's own theme.
- `.ctor()` (6): in `InitializeComponent`: a `DataGridViewColumn` of `Kind` ComboBox

Mapped (10): `AutoComplete` (1), `DataSource`, `DisplayMember`, `DisplayStyle` (3), `DisplayStyleForCurrentCellOnly`, `DropDownWidth`, `Items` (3), `MaxDropDownItems`, `Sorted`, `ValueMember`

#### `DataGridViewComboBoxDisplayStyle` (3)

mapped: → `DataGridViewComboBoxDisplayStyle`

Mapped (3): every member; used: `ComboBox` (3)

#### `DataGridViewComboBoxEditingControl`

mapped: → `DataGridViewComboBoxEditingControl`

Mapped (11): every member

#### `DataGridViewContentAlignment` (14)

mapped: → `Drawing.ContentAlignment`; missing ones: DataGridView (#715)

Missing (1):

- `NotSet`: no NativeForms value

Mapped (9): `BottomCenter` (2), `BottomLeft` (1), `BottomRight` (1), `MiddleCenter` (1), `MiddleLeft` (4), `MiddleRight` (1), `TopCenter` (1), `TopLeft` (1), `TopRight` (1)

#### `DataGridViewDataErrorContexts` (1)

mapped: → `DataGridViewDataErrorContexts`

Mapped (11): every member

#### `DataGridViewDataErrorEventArgs`

mapped: → `DataGridViewDataErrorEventArgs`

Mapped (4): every member

#### `DataGridViewDataErrorEventHandler`

mapped: → `System.EventHandler<DataGridViewDataErrorEventArgs>`

#### `DataGridViewEditMode`

mapped: → `DataGridViewEditMode`

Mapped (5): every member

#### `DataGridViewEditingControlShowingEventArgs` (1)

mapped: → `DataGridViewEditingControlShowingEventArgs`; missing ones: DataGridView (#715)

Missing (1):

- `CellStyle (set)`: an assignment: NativeForms has no setter

Mapped (3): `.ctor(Control, DataGridViewCellStyle)`, `CellStyle`, `Control` (1)

#### `DataGridViewEditingControlShowingEventHandler` (1)

mapped: → `System.EventHandler<DataGridViewEditingControlShowingEventArgs>`

#### `DataGridViewElement`

missing: no `DataGridViewElement` in NativeForms; missing ones: DataGridView (#715)

Missing (9):

- `OnDataGridViewChanged()`, `RaiseCellClick(DataGridViewCellEventArgs)`, `RaiseCellContentClick(DataGridViewCellEventArgs)`, `RaiseCellContentDoubleClick(DataGridViewCellEventArgs)`, `RaiseCellValueChanged(DataGridViewCellEventArgs)`, `RaiseDataError(DataGridViewDataErrorEventArgs)`, `RaiseMouseWheel(MouseEventArgs)`, `State`
- `.ctor()`: NativeForms has it only on `DataGridViewColumnHeaderCell`, `DataGridViewRowHeaderCell`

Mapped (1): `DataGridView` (21)

#### `DataGridViewElementStates`

mapped: → `DataGridViewElementStates`

Mapped (8): every member

#### `DataGridViewHeaderBorderStyle` (1)

mapped: → `DataGridViewHeaderBorderStyle`

Mapped (5): every member; used: `None` (1)

#### `DataGridViewHeaderCell`

missing: no `DataGridViewHeaderCell` in NativeForms; missing ones: DataGridView (#715)

Missing (1):

- `ButtonState`

Mapped (1): `.ctor()`

#### `DataGridViewHitTestType`

mapped: → `DataGridViewHitTestType`

Mapped (7): every member

#### `DataGridViewImageCell`

mapped: → `DataGridViewImageCell`; missing ones: DataGridView (#715)

Missing (3):

- `.ctor()`, `.ctor(bool)`, `ValueIsIcon`

Out of scope (2):

- `Description (set)`, `ImageLayout (set)`: a grid cell's kind settings are its column's, which all its cells share: a NativeForms cell is a view that reads them from its `DataGridViewColumn`, where code sets them

Mapped (2): `Description`, `ImageLayout`

#### `DataGridViewImageCell.DataGridViewImageCellAccessibleObject`

missing: no `DataGridViewImageCellAccessibleObject` in NativeForms; missing ones: DataGridView (#715)

Missing (1): every member

#### `DataGridViewImageCellLayout`

mapped: → `DataGridViewImageCellLayout`

Mapped (4): every member

#### `DataGridViewImageColumn` (4)

mapped: → `DataGridViewColumn`

Rewritten (2):

- `ValuesAreIcons`: dropped: Icons and images are both IImage values, so the cells need not be told which.
- `.ctor()` (2): in `InitializeComponent`: a `DataGridViewColumn` of `Kind` Image

Mapped (5): `.ctor(bool)`, `Description`, `Icon`, `Image` (1), `ImageLayout`

#### `DataGridViewLinkCell`

mapped: → `DataGridViewLinkCell`; missing ones: DataGridView (#715)

Missing (7):

- `.ctor()`, `ActiveLinkColor`, `LinkBehavior`, `LinkColor`, `LinkVisited`, `TrackVisitedState`, `VisitedLinkColor`

Out of scope (1):

- `UseColumnTextForLinkValue (set)`: a grid cell's kind settings are its column's, which all its cells share: a NativeForms cell is a view that reads them from its `DataGridViewColumn`, where code sets them

Mapped (1): `UseColumnTextForLinkValue`

#### `DataGridViewLinkCell.DataGridViewLinkCellAccessibleObject`

missing: no `DataGridViewLinkCellAccessibleObject` in NativeForms; missing ones: DataGridView (#715)

Missing (1): every member

#### `DataGridViewLinkColumn`

mapped: → `DataGridViewColumn`

Rewritten (6):

- `LinkBehavior`: dropped: Links are painted the platform's way.
- `TrackVisitedState`: dropped: Links keep no visited state.
- `ActiveLinkColor`, `LinkColor`, `VisitedLinkColor`: dropped: Links take the theme's link colour.
- `.ctor()`: in `InitializeComponent`: a `DataGridViewColumn` of `Kind` Link

Mapped (2): `Text`, `UseColumnTextForLinkValue`

#### `DataGridViewPaintParts`

mapped: → `DataGridViewPaintParts`

Mapped (9): every member

#### `DataGridViewRow` (2)

mapped: → `DataGridViewRow`; missing ones: DataGridView (#715)

Missing (16):

- `.ctor()` (1), `AccessibilityObject`, `AdjustRowHeaderBorderStyle(DataGridViewAdvancedBorderStyle, DataGridViewAdvancedBorderStyle, bool, bool, bool, bool)`, `CreateAccessibilityInstance()`, `CreateCells(DataGridView)`, `CreateCells(DataGridView, params object[])`, `CreateCellsInstance()`, `DrawFocus(Graphics, Rectangle, Rectangle, int, DataGridViewElementStates, DataGridViewCellStyle, bool)`, `GetContextMenuStrip(int)`, `GetErrorText(int)`, `GetPreferredHeight(int, DataGridViewAutoSizeRowMode, bool)`, `GetState(int)`, `Paint(Graphics, Rectangle, Rectangle, int, DataGridViewElementStates, bool, bool)`, `PaintCells(Graphics, Rectangle, Rectangle, int, DataGridViewElementStates, bool, bool, DataGridViewPaintParts)`, `PaintHeader(Graphics, Rectangle, Rectangle, int, DataGridViewElementStates, bool, bool, DataGridViewPaintParts)`, `SetValues(params object[])`

Rewritten (1):

- `DividerHeight`: dropped: Rows have no divider of their own; the grid lines separate them.

Mapped (7): `Cells` (24), `DataBoundItem`, `ErrorText`, `HeaderCell` (5), `Height` (3), `IsNewRow`, `MinimumHeight`

#### `DataGridViewRow.DataGridViewRowAccessibleObject`

missing: no `DataGridViewRow.DataGridViewRowAccessibleObject` in NativeForms; missing ones: DataGridView (#715)

Missing (3): every member

#### `DataGridViewRowCancelEventArgs` (1)

mapped: → `DataGridViewRowCancelEventArgs`

Mapped (2): every member; used: `Row` (3)

#### `DataGridViewRowCancelEventHandler`

mapped: → `System.EventHandler<DataGridViewRowCancelEventArgs>`

#### `DataGridViewRowCollection`

mapped: → `DataGridViewRowCollection`; missing ones: DataGridView (#715)

Missing (21):

- `.ctor(DataGridView)`, `AddCopies(int, int)`, `AddCopy(int)`, `AddRange(params DataGridViewRow[])`, `CopyTo(DataGridViewRow[], int)`, `DataGridView`, `GetFirstRow(DataGridViewElementStates)`, `GetFirstRow(DataGridViewElementStates, DataGridViewElementStates)`, `GetLastRow(DataGridViewElementStates)`, `GetNextRow(int, DataGridViewElementStates)`, `GetNextRow(int, DataGridViewElementStates, DataGridViewElementStates)`, `GetPreviousRow(int, DataGridViewElementStates)`, `GetPreviousRow(int, DataGridViewElementStates, DataGridViewElementStates)`, `GetRowCount(DataGridViewElementStates)`, `GetRowState(int)`, `GetRowsHeight(DataGridViewElementStates)`, `InsertCopies(int, int, int)`, `InsertCopy(int, int)`, `InsertRange(int, params DataGridViewRow[])`, `List`, `OnCollectionChanged(CollectionChangeEventArgs)`

Rewritten (1):

- `CollectionChanged`: dropped: RowsAdded and RowsRemoved report the same changes on the grid.

Mapped (15): `Add()` (1), `Add(DataGridViewRow)` (1), `Add(int)` (1), `Add(params object[])` (3), `Clear()`, `Contains(DataGridViewRow)`, `Count` (9), `IndexOf(DataGridViewRow)`, `Insert(int, DataGridViewRow)`, `Insert(int, int)`, `Insert(int, params object[])`, `Remove(DataGridViewRow)`, `RemoveAt(int)` (1), `SharedRow(int)` (5), `this[int]` (24)

#### `DataGridViewRowContextMenuStripNeededEventArgs`

mapped: → `DataGridViewRowContextMenuStripNeededEventArgs`

Mapped (3): every member

#### `DataGridViewRowContextMenuStripNeededEventHandler`

mapped: → `System.EventHandler<DataGridViewRowContextMenuStripNeededEventArgs>`

#### `DataGridViewRowDividerDoubleClickEventArgs`

mapped: → `DataGridViewRowDividerDoubleClickEventArgs`; missing ones: DataGridView (#715)

Missing (1):

- `.ctor(int, HandledMouseEventArgs)`: NativeForms' constructors take other arguments

Mapped (1): `RowIndex`

#### `DataGridViewRowDividerDoubleClickEventHandler`

mapped: → `System.EventHandler<DataGridViewRowDividerDoubleClickEventArgs>`

#### `DataGridViewRowErrorTextNeededEventArgs`

mapped: → `DataGridViewRowErrorTextNeededEventArgs`

Mapped (2): every member

#### `DataGridViewRowErrorTextNeededEventHandler`

mapped: → `System.EventHandler<DataGridViewRowErrorTextNeededEventArgs>`

#### `DataGridViewRowEventArgs` (1)

mapped: → `DataGridViewRowEventArgs`; missing ones: DataGridView (#715)

Missing (2):

- `Row`
- `.ctor(DataGridViewRow)`: NativeForms' constructors take other arguments

#### `DataGridViewRowEventHandler`

mapped: → `System.EventHandler<DataGridViewRowEventArgs>`

#### `DataGridViewRowHeaderCell`

mapped: → `DataGridViewRowHeaderCell`

Mapped (1): every member

#### `DataGridViewRowHeaderCell.DataGridViewRowHeaderCellAccessibleObject`

missing: no `DataGridViewRowHeaderCell.DataGridViewRowHeaderCellAccessibleObject` in NativeForms; missing ones: DataGridView (#715)

Missing (1): every member

#### `DataGridViewRowHeadersWidthSizeMode` (3)

mapped: → `DataGridViewRowHeadersWidthSizeMode`

Mapped (5): every member; used: `AutoSizeToAllHeaders` (2), `DisableResizing` (1)

#### `DataGridViewRowHeightInfoNeededEventArgs`

mapped: → `DataGridViewRowHeightInfoNeededEventArgs`

Mapped (3): every member

#### `DataGridViewRowHeightInfoNeededEventHandler`

mapped: → `System.EventHandler<DataGridViewRowHeightInfoNeededEventArgs>`

#### `DataGridViewRowHeightInfoPushedEventArgs`

mapped: → `DataGridViewRowHeightInfoPushedEventArgs`

Mapped (3): every member

#### `DataGridViewRowHeightInfoPushedEventHandler`

mapped: → `System.EventHandler<DataGridViewRowHeightInfoPushedEventArgs>`

#### `DataGridViewRowPostPaintEventArgs`

mapped: → `DataGridViewRowPostPaintEventArgs`; missing ones: DataGridView (#715)

Missing (2):

- `.ctor(DataGridView, Graphics, Rectangle, Rectangle, int, DataGridViewElementStates, string, DataGridViewCellStyle, bool, bool)`
- `ClipBounds (set)`: an assignment: NativeForms has no setter

Mapped (15): `ClipBounds`, `DrawFocus(Rectangle, bool)`, `ErrorText`, `Graphics`, `InheritedRowStyle`, `IsFirstDisplayedRow`, `IsLastVisibleRow`, `PaintCells(Rectangle, DataGridViewPaintParts)`, `PaintCellsBackground(Rectangle, bool)`, `PaintCellsContent(Rectangle)`, `PaintHeader(DataGridViewPaintParts)`, `PaintHeader(bool)`, `RowBounds`, `RowIndex`, `State`

#### `DataGridViewRowPostPaintEventHandler`

mapped: → `System.EventHandler<DataGridViewRowPostPaintEventArgs>`

#### `DataGridViewRowPrePaintEventArgs`

mapped: → `DataGridViewRowPrePaintEventArgs`; missing ones: DataGridView (#715)

Missing (2):

- `.ctor(DataGridView, Graphics, Rectangle, Rectangle, int, DataGridViewElementStates, string, DataGridViewCellStyle, bool, bool)`
- `ClipBounds (set)`: an assignment: NativeForms has no setter

Mapped (16): `ClipBounds`, `DrawFocus(Rectangle, bool)`, `ErrorText`, `Graphics`, `InheritedRowStyle`, `IsFirstDisplayedRow`, `IsLastVisibleRow`, `PaintCells(Rectangle, DataGridViewPaintParts)`, `PaintCellsBackground(Rectangle, bool)`, `PaintCellsContent(Rectangle)`, `PaintHeader(DataGridViewPaintParts)`, `PaintHeader(bool)`, `PaintParts`, `RowBounds`, `RowIndex`, `State`

#### `DataGridViewRowPrePaintEventHandler`

mapped: → `System.EventHandler<DataGridViewRowPrePaintEventArgs>`

#### `DataGridViewRowStateChangedEventArgs`

mapped: → `DataGridViewRowStateChangedEventArgs`

Mapped (3): every member

#### `DataGridViewRowStateChangedEventHandler`

mapped: → `System.EventHandler<DataGridViewRowStateChangedEventArgs>`

#### `DataGridViewRowsAddedEventArgs` (1)

mapped: → `DataGridViewRowsAddedEventArgs`

Mapped (3): every member; used: `RowIndex` (3)

#### `DataGridViewRowsAddedEventHandler` (1)

mapped: → `System.EventHandler<DataGridViewRowsAddedEventArgs>`

#### `DataGridViewRowsRemovedEventArgs`

mapped: → `DataGridViewRowsRemovedEventArgs`

Mapped (3): every member

#### `DataGridViewRowsRemovedEventHandler`

mapped: → `System.EventHandler<DataGridViewRowsRemovedEventArgs>`

#### `DataGridViewSelectedCellCollection`

mapped: → `DataGridViewSelectedCellCollection`; missing ones: DataGridView (#715)

Missing (2):

- `Clear()`, `Insert(int, DataGridViewCell)`

Mapped (3): `Contains(DataGridViewCell)`, `CopyTo(DataGridViewCell[], int)`, `this[int]` (4)

#### `DataGridViewSelectedColumnCollection`

mapped: → `DataGridViewSelectedColumnCollection`; missing ones: DataGridView (#715)

Missing (2):

- `Clear()`, `Insert(int, DataGridViewColumn)`

Mapped (3): `Contains(DataGridViewColumn)`, `CopyTo(DataGridViewColumn[], int)`, `this[int]`

#### `DataGridViewSelectedRowCollection`

mapped: → `DataGridViewSelectedRowCollection`; missing ones: DataGridView (#715)

Missing (2):

- `Clear()`, `Insert(int, DataGridViewRow)`

Mapped (3): `Contains(DataGridViewRow)`, `CopyTo(DataGridViewRow[], int)`, `this[int]`

#### `DataGridViewSelectionMode` (2)

mapped: → `DataGridViewSelectionMode`

Mapped (5): every member; used: `FullRowSelect` (2)

#### `DataGridViewSortCompareEventArgs`

mapped: → `DataGridViewSortCompareEventArgs`

Mapped (7): every member

#### `DataGridViewSortCompareEventHandler`

mapped: → `System.EventHandler<DataGridViewSortCompareEventArgs>`

#### `DataGridViewTextBoxCell` (1)

mapped: → `DataGridViewTextBoxCell`; missing ones: DataGridView (#715)

Missing (1):

- `.ctor()` (1)

Out of scope (1):

- `MaxInputLength (set)`: a grid cell's kind settings are its column's, which all its cells share: a NativeForms cell is a view that reads them from its `DataGridViewColumn`, where code sets them

Mapped (1): `MaxInputLength`

#### `DataGridViewTextBoxCell.DataGridViewTextBoxCellAccessibleObject`

missing: no `DataGridViewTextBoxCellAccessibleObject` in NativeForms; missing ones: DataGridView (#715)

Missing (1): every member

#### `DataGridViewTextBoxColumn` (35)

mapped: → `DataGridViewColumn`

Rewritten (1):

- `.ctor()` (19): in `InitializeComponent`: a `DataGridViewColumn` of `Kind` Text

Mapped (2): `MaxInputLength`, `SortMode`

#### `DataGridViewTextBoxEditingControl`

mapped: → `DataGridViewTextBoxEditingControl`

Mapped (11): every member

#### `DataGridViewTopLeftHeaderCell`

missing: no `DataGridViewTopLeftHeaderCell` in NativeForms; missing ones: DataGridView (#715)

Missing (1): every member

#### `DataGridViewTopLeftHeaderCell.DataGridViewTopLeftHeaderCellAccessibleObject`

missing: no `DataGridViewTopLeftHeaderCellAccessibleObject` in NativeForms; missing ones: DataGridView (#715)

Missing (1): every member

#### `DataGridViewTriState` (17)

mapped: → `DataGridViewTriState`

Mapped (3): every member; used: `False` (3), `NotSet` (4), `True` (4)

#### `DataObject` (12)

mapped: → `DataObject`; missing ones: Drag and drop and the clipboard (#764)

Missing (22):

- `ContainsAudio()`, `ContainsFileDropList()`, `GetAudioStream()`, `GetFileDropList()`, `SetAudio(Stream)`, `SetAudio(byte[])`, `SetDataAsJson<T>(T)`, `SetDataAsJson<T>(string, T)`, `SetFileDropList(StringCollection)`, `TryGetData<T>(out T)`, `TryGetData<T>(string, Func<TypeName, Type>, bool, out T)`, `TryGetData<T>(string, bool, out T)`, `TryGetData<T>(string, out T)`, `TryGetDataCore<T>(string, Func<TypeName, Type>, bool, out T)`
- `ContainsText(TextDataFormat)`, `GetData(string, bool)`, `GetDataPresent(string, bool)`, `GetFormats(bool)`, `GetText(TextDataFormat)`, `SetData(object)`, `SetData(string, bool, object)` (1), `SetText(string, TextDataFormat)`: NativeForms has it with other parameters or not overridable

Mapped (16): `.ctor()` (2), `.ctor(object)`, `.ctor(string, object)` (5), `ContainsImage()`, `ContainsText()`, `GetData(Type)`, `GetData(string)`, `GetDataPresent(Type)`, `GetDataPresent(string)`, `GetFormats()`, `GetImage()`, `GetText()`, `SetData(Type, object)`, `SetData(string, object)` (2), `SetImage(Image)`, `SetText(string)`

#### `DataObjectExtensions`

missing: no `DataObjectExtensions` in NativeForms; missing ones: Drag and drop and the clipboard (#764)

Missing (4): every member

#### `DataSourceUpdateMode` (6)

mapped: → `DataSourceUpdateMode`

Mapped (3): every member; used: `OnPropertyChanged` (6)

#### `DateBoldEventArgs`

missing: no `DateBoldEventArgs` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (3): every member

#### `DateBoldEventHandler`

missing: no `System.EventHandler<DateBoldEventArgs>` in NativeForms; missing ones: Remaining controls and types (#771)

#### `DateRangeEventArgs` (1)

mapped: → `DateRangeEventArgs`

Mapped (3): every member; used: `Start` (3)

#### `DateRangeEventHandler`

mapped: → `System.EventHandler<DateRangeEventArgs>`

#### `DateTimePicker` (15)

mapped: → `DateTimePicker`; missing ones: Remaining controls and types (#771)

Missing (9):

- `DefaultMonthBackColor`, `DefaultTitleBackColor`, `DefaultTitleForeColor`, `DefaultTrailingForeColor`, `MaxDateTime`, `MaximumDateTime` (1), `MinDateTime`, `MinimumDateTime` (1), `PreferredHeight`

Mapped (39): `.ctor()` (7), `BackColorChanged`, `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `CalendarFont`, `CalendarForeColor`, `CalendarMonthBackground`, `CalendarTitleBackColor`, `CalendarTitleForeColor`, `CalendarTrailingForeColor`, `Checked`, `Click`, `CloseUp`, `CustomFormat` (1), `DoubleClick`, `DropDown`, `DropDownAlign`, `ForeColorChanged`, `Format` (4), `FormatChanged`, `MaxDate`, `MinDate`, `MouseClick`, `MouseDoubleClick`, `OnCloseUp(EventArgs)`, `OnDropDown(EventArgs)`, `OnFormatChanged(EventArgs)`, `OnRightToLeftLayoutChanged(EventArgs)`, `OnValueChanged(EventArgs)`, `Padding`, `PaddingChanged`, `Paint`, `RightToLeftLayout`, `RightToLeftLayoutChanged`, `ShowCheckBox` (5), `ShowUpDown` (1), `TextChanged`, `Value` (4), `ValueChanged`

#### `DateTimePicker.DateTimePickerAccessibleObject`

missing: no `DateTimePicker.DateTimePickerAccessibleObject` in NativeForms; missing ones: Accessibility objects (#269)

Missing (1): every member

#### `DateTimePickerFormat` (4)

mapped: → `DateTimePickerFormat`

Mapped (4): every member; used: `Custom` (1), `Long` (1), `Short` (1), `Time` (1)

#### `Day` (1)

mapped: → `System.DayOfWeek`; missing ones: Remaining controls and types (#771)

Missing (1):

- `Default`: no NativeForms value

Mapped (7): `Friday`, `Monday`, `Saturday`, `Sunday`, `Thursday`, `Tuesday`, `Wednesday`

#### `DialogResult` (192)

mapped: → `DialogResult`; missing ones: Remaining controls and types (#771)

Missing (1):

- `Continue`: no NativeForms value

Mapped (9): `Abort` (5), `Cancel` (37), `Ignore` (1), `No` (4), `None` (1), `OK` (95), `Retry` (3), `TryAgain`, `Yes` (17)

#### `DockStyle` (580)

mapped: → `DockStyle`

Mapped (6): every member; used: `Bottom` (57), `Fill` (192), `Left` (43), `None` (43), `Right` (46), `Top` (130)

#### `DockingAttribute`

missing: no `DockingAttribute` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (4): every member

#### `DockingBehavior`

missing: no `DockingBehavior` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (3): every member

#### `DomainUpDown` (5)

mapped: → `DomainUpDown`

Mapped (10): every member; used: `.ctor()` (3), `Items` (6), `SelectedIndex` (1)

#### `DomainUpDown.DomainItemAccessibleObject`

missing: no `DomainUpDown.DomainItemAccessibleObject` in NativeForms; missing ones: Accessibility objects (#269)

Missing (1): every member

#### `DomainUpDown.DomainUpDownAccessibleObject`

missing: no `DomainUpDown.DomainUpDownAccessibleObject` in NativeForms; missing ones: Accessibility objects (#269)

Missing (1): every member

#### `DomainUpDown.DomainUpDownItemCollection`

mapped: → `ComponentModel.ObservableList<string>` (through `DomainUpDown.Items`)

#### `DpiChangedEventArgs` (2)

mapped: → `DpiChangedEventArgs`

Mapped (3): every member; used: `DeviceDpiNew` (1), `DeviceDpiOld` (1)

#### `DpiChangedEventHandler`

mapped: → `System.EventHandler<DpiChangedEventArgs>`

#### `DragAction`

mapped: → `DragAction`

Mapped (3): every member

#### `DragDropEffects` (37)

mapped: → `DragDropEffects`; missing ones: Drag and drop and the clipboard (#764)

Missing (1):

- `Scroll`

Mapped (5): `All` (4), `Copy` (12), `Link` (4), `Move` (2), `None` (14)

#### `DragEventArgs` (24)

mapped: → `DragEventArgs`; missing ones: Drag and drop and the clipboard (#764)

Missing (6):

- `DropImageType` (18), `KeyState`, `Message` (15), `MessageReplacementToken` (12)
- `.ctor(IDataObject, int, int, int, DragDropEffects, DragDropEffects)`, `.ctor(IDataObject, int, int, int, DragDropEffects, DragDropEffects, DropImageType, string, string)`: NativeForms' constructors take other arguments

Mapped (5): `AllowedEffect` (3), `Data` (41), `Effect` (29), `X` (3), `Y` (3)

#### `DragEventHandler` (5)

mapped: → `System.EventHandler<DragEventArgs>`

#### `DrawItemEventArgs` (5)

mapped: → `DrawItemEventArgs`

Mapped (13): every member; used: `Bounds` (10), `DrawBackground()` (3), `DrawFocusRectangle()` (3), `Font` (3), `ForeColor` (3), `Graphics` (6), `Index` (12), `State` (4)

#### `DrawItemEventHandler` (1)

mapped: → `System.EventHandler<DrawItemEventArgs>`

#### `DrawItemState` (7)

mapped: → `DrawItemState`

Mapped (12): every member; used: `Focus` (2), `NoFocusRect` (2), `Selected` (3)

#### `DrawListViewColumnHeaderEventArgs` (1)

mapped: → `DrawListViewColumnHeaderEventArgs`; missing ones: Lists, trees and image lists (#765)

Missing (1):

- `DrawText(TextFormatFlags)`: NativeForms has it with other parameters

Mapped (12): `.ctor(Graphics, Rectangle, int, ColumnHeader, ListViewItemStates, Color, Color, Font)`, `BackColor`, `Bounds` (7), `ColumnIndex`, `DrawBackground()`, `DrawDefault`, `DrawText()`, `Font`, `ForeColor`, `Graphics` (2), `Header` (1), `State`

#### `DrawListViewColumnHeaderEventHandler`

mapped: → `System.EventHandler<DrawListViewColumnHeaderEventArgs>`

#### `DrawListViewItemEventArgs` (1)

mapped: → `DrawListViewItemEventArgs`; missing ones: Lists, trees and image lists (#765)

Missing (1):

- `DrawText(TextFormatFlags)`: NativeForms has it with other parameters

Mapped (10): `.ctor(Graphics, ListViewItem, Rectangle, int, ListViewItemStates)`, `Bounds` (9), `DrawBackground()`, `DrawDefault`, `DrawFocusRectangle()`, `DrawText()`, `Graphics` (1), `Item` (4), `ItemIndex`, `State` (1)

#### `DrawListViewItemEventHandler`

mapped: → `System.EventHandler<DrawListViewItemEventArgs>`

#### `DrawListViewSubItemEventArgs`

mapped: → `DrawListViewSubItemEventArgs`; missing ones: Lists, trees and image lists (#765)

Missing (2):

- `SubItem`
- `DrawText(TextFormatFlags)`: NativeForms has it with other parameters

Mapped (12): `.ctor(Graphics, Rectangle, ListViewItem, ListViewItem.ListViewSubItem, int, int, ColumnHeader, ListViewItemStates)`, `Bounds`, `ColumnIndex`, `DrawBackground()`, `DrawDefault`, `DrawFocusRectangle(Rectangle)`, `DrawText()`, `Graphics`, `Header`, `Item`, `ItemIndex`, `ItemState`

#### `DrawListViewSubItemEventHandler`

mapped: → `System.EventHandler<DrawListViewSubItemEventArgs>`

#### `DrawMode` (20)

mapped: → `DrawMode`

Mapped (3): every member; used: `Normal` (1), `OwnerDrawFixed` (9), `OwnerDrawVariable` (10)

#### `DrawToolTipEventArgs`

mapped: → `DrawToolTipEventArgs`; missing ones: Remaining controls and types (#771)

Missing (4):

- `.ctor(Graphics, IWin32Window, Control, Rectangle, string, Color, Color, Font)`, `AssociatedWindow`, `Font`
- `DrawText(TextFormatFlags)`: NativeForms has it with other parameters

Mapped (7): `AssociatedControl`, `Bounds`, `DrawBackground()`, `DrawBorder()`, `DrawText()`, `Graphics`, `ToolTipText`

#### `DrawToolTipEventHandler`

mapped: → `System.EventHandler<DrawToolTipEventArgs>`

#### `DrawTreeNodeEventArgs`

mapped: → `DrawTreeNodeEventArgs`

Mapped (6): every member

#### `DrawTreeNodeEventHandler`

mapped: → `System.EventHandler<DrawTreeNodeEventArgs>`

#### `DropImageType` (16)

missing: no `DropImageType` in NativeForms; missing ones: Drag and drop and the clipboard (#764)

Missing (8): every member; used: `Copy` (4), `Link` (4), `None` (7), `Warning` (1)

#### `ErrorBlinkStyle`

mapped: → `ErrorBlinkStyle`

Mapped (3): every member

#### `ErrorIconAlignment`

mapped: → `ErrorIconAlignment`

Mapped (6): every member

#### `ErrorProvider` (4)

mapped: → `ErrorProvider`; missing ones: Application, input and system services (#769)

Missing (7):

- `BindToDataAndErrors(object, string)`, `CanExtend(object)`, `HasErrors`, `UpdateBinding()`
- `.ctor(ContainerControl)`: NativeForms' constructors take other arguments
- `DataMember`, `DataSource`: unsupported in the mapping: No currency manager; set the messages from the view model's validation with SetError.

Rewritten (3):

- `OnRightToLeftChanged(EventArgs)`: an override runs from the `RightToLeftChanged` event
- `ContainerControl` (2): dropped: Each icon goes into the parent of the control it marks; there is no container to name.
- `.ctor(IContainer)` (2): in `InitializeComponent`: created, then added to the form's component container

Mapped (14): `.ctor()`, `BlinkRate`, `BlinkStyle`, `Clear()` (2), `GetError(Control)`, `GetIconAlignment(Control)`, `GetIconPadding(Control)`, `Icon` (1), `RightToLeft`, `RightToLeftChanged`, `SetError(Control, string)` (2), `SetIconAlignment(Control, ErrorIconAlignment)`, `SetIconPadding(Control, int)`, `Tag`

#### `FeatureSupport`

missing: no `FeatureSupport` in NativeForms; missing ones: Application, input and system services (#769)

Missing (7): every member

#### `FileDialog` (2)

mapped: → `FileDialog`; missing ones: Application, input and system services (#769)

Missing (6):

- `ClientGuid`, `CustomPlaces`, `EventFileOk`, `Instance`, `Options`
- `FileNames` (1): NativeForms has it only on `OpenFileDialog`

Mapped (21): `AddExtension` (2), `AddToRecent`, `AutoUpgradeEnabled`, `CheckFileExists` (4), `CheckPathExists` (3), `DefaultExt` (7), `DereferenceLinks` (2), `FileName` (96), `FileOk` (5), `Filter` (40), `FilterIndex` (12), `InitialDirectory` (9), `OkRequiresInteraction`, `OnFileOk(CancelEventArgs)`, `RestoreDirectory` (5), `ShowHelp` (2), `ShowHiddenFiles`, `ShowPinnedPlaces`, `SupportMultiDottedExtensions` (3), `Title` (13), `ValidateNames` (2)

#### `FileDialogCustomPlace`

missing: no `FileDialogCustomPlace` in NativeForms; missing ones: Application, input and system services (#769)

Missing (4): every member

#### `FileDialogCustomPlacesCollection`

missing: no `FileDialogCustomPlacesCollection` in NativeForms; missing ones: Application, input and system services (#769)

Missing (3): every member

#### `FixedPanel`

mapped: → `FixedPanel`

Mapped (3): every member

#### `FlatButtonAppearance`

missing: no `FlatButtonAppearance` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (5): every member; used: `BorderColor` (5), `BorderSize` (1), `MouseDownBackColor` (3), `MouseOverBackColor` (5)

#### `FlatStyle` (63)

mapped: → `FlatStyle`

Mapped (4): every member; used: `Flat` (17), `Popup` (9), `Standard` (9), `System` (16)

#### `FlowDirection` (8)

mapped: → `FlowDirection`

Mapped (4): every member; used: `LeftToRight` (2), `RightToLeft` (1), `TopDown` (5)

#### `FlowLayoutPanel` (22)

mapped: → `FlowLayoutPanel`

Mapped (5): every member; used: `.ctor()` (13), `FlowDirection` (8), `WrapContents` (2)

#### `FlowLayoutSettings`

missing: no `FlowLayoutSettings` in NativeForms; missing ones: Control, form and layout members (#770)

Missing (4): every member

#### `FolderBrowserDialog` (8)

mapped: → `FolderBrowserDialog`; missing ones: Application, input and system services (#769)

Missing (1):

- `ClientGuid`

Mapped (15): `.ctor()` (4), `AddToRecent`, `AutoUpgradeEnabled`, `Description` (4), `HelpRequest`, `InitialDirectory` (1), `Multiselect`, `OkRequiresInteraction`, `RootFolder` (2), `SelectedPath` (6), `SelectedPaths`, `ShowHiddenFiles`, `ShowNewFolderButton` (3), `ShowPinnedPlaces`, `UseDescriptionForTitle` (1)

#### `FontDialog`

mapped: → `FontDialog`; missing ones: Application, input and system services (#769)

Missing (2):

- `EventApply`, `Options`

Rewritten (1):

- `OnApply(EventArgs)`: an override runs from the `Apply` event

Mapped (17): `.ctor()`, `AllowScriptChange`, `AllowSimulations`, `AllowVectorFonts`, `AllowVerticalFonts`, `Apply`, `Color`, `FixedPitchOnly`, `Font`, `FontMustExist`, `MaxSize`, `MinSize`, `ScriptsOnly`, `ShowApply`, `ShowColor`, `ShowEffects`, `ShowHelp`

#### `Form` (225)

mapped: → `Form`; missing ones: Control, form and layout members (#770)

Missing (2):

- `RestoreBounds` (1), `TopLevel` (3)

Out of scope (10):

- `IsRestrictedWindow`: partial-trust (Code Access Security) windows; .NET runs no partially trusted code
- `ApplyAutoScaling()`, `GetAutoScaleSize(Font)`: the .NET 1.x font scaling; the import translates AutoScaleBaseSize to AutoScaleDimensions
- `OnGetDpiScaledSize(int, int, ref Size)`: the Win32 WM_GETDPISCALEDSIZE hook; each backend sizes the window for a new display scale itself
- `ShowAsync(IWin32Window)`, `ShowDialogAsync()`, `ShowDialogAsync(IWin32Window)`: the experimental asynchronous show (WFO5002); NativeForms shows through Show and ShowDialog
- `MergedMenu`, `OnMenuComplete(EventArgs)`, `OnMenuStart(EventArgs)`: the native menu of the removed MainMenu; the import turns it into a MenuStrip, which merges through ToolStripManager and raises MenuActivate and MenuDeactivate

Rewritten (6):

- `AllowTransparency` (1): dropped: Each backend makes the window translucent when Opacity or TransparencyKey asks for it; there is nothing to allow first.
- `MenuStart`: dropped: Raised for the native menu loop of the removed MainMenu; a MenuStrip raises MenuActivate on itself instead, so the handler never runs.
- `MenuComplete`: dropped: Raised for the native menu loop of the removed MainMenu; a MenuStrip raises MenuDeactivate on itself instead, so the handler never runs.
- `AutoScaleBaseSize` (13): translated: The .NET 1.x font measure becomes AutoScaleDimensions with AutoScaleMode.Font, the width scaled by 6/5 from the pangram measure to the average character width (5 × 13, MS Sans Serif 8.25, becomes 6 × 13); in InitializeComponent the import writes the literal values.
- `AutoScale`: translated: The .NET 1.x scaling switch: false turns scaling off (AutoScaleMode.None).
- `Menu` (2): translated: The MainMenu becomes a MenuStrip docked at the top of the client area. In InitializeComponent the form grows by the strip's height and its other controls move down, so the layout keeps its place (#468).

Mapped (111): `.ctor()` (13), `AcceptButton` (26), `Activate()` (9), `ActivateMdiChild(Form)`, `Activated`, `ActiveForm`, `ActiveMdiChild` (4), `AddOwnedForm(Form)`, `AutoSizeChanged`, `AutoSizeMode` (1), `AutoValidateChanged`, `CancelButton` (20), `CenterToParent()`, `CenterToScreen()` (1), `ClientSize` (193), `Close()` (52), `Closed`, `Closing` (4), `ControlBox` (23), `Deactivate`, `DesktopBounds`, `DesktopLocation`, `DialogResult` (21), `DpiChanged` (1), `FormBorderColor`, `FormBorderColorChanged`, `FormBorderStyle` (51), `FormCaptionBackColor`, `FormCaptionBackColorChanged`, `FormCaptionTextColor`, `FormCaptionTextColorChanged`, `FormClosed` (3), `FormClosing` (17), `FormCornerPreference`, `FormCornerPreferenceChanged`, `FormScreenCaptureMode`, `HelpButton` (1), `HelpButtonClicked`, `Icon` (48), `InputLanguageChanged`, `InputLanguageChanging`, `IsMdiChild`, `IsMdiContainer` (2), `KeyPreview` (3), `LayoutMdi(MdiLayout)`, `Load` (49), `Location` (26), `MainMenuStrip` (17), `Margin` (18), `MarginChanged`, `MaximizeBox` (35), `MaximizedBounds`, `MaximizedBoundsChanged`, `MaximumSizeChanged`, `MdiChildActivate` (2), `MdiChildren` (3), `MdiChildrenMinimizedAnchorBottom` (1), `MdiParent` (12), `MinimizeBox` (27), `MinimumSizeChanged`, `Modal`, `OnActivated(EventArgs)` (5), `OnClosed(EventArgs)`, `OnClosing(CancelEventArgs)` (2), `OnDeactivate(EventArgs)` (3), `OnDpiChanged(DpiChangedEventArgs)`, `OnFormBorderColorChanged(EventArgs)`, `OnFormCaptionBackColorChanged(EventArgs)`, `OnFormCaptionTextColorChanged(EventArgs)`, `OnFormClosed(FormClosedEventArgs)` (2), `OnFormClosing(FormClosingEventArgs)`, `OnFormCornerPreferenceChanged(EventArgs)`, `OnHelpButtonClicked(CancelEventArgs)`, `OnInputLanguageChanged(InputLanguageChangedEventArgs)`, `OnInputLanguageChanging(InputLanguageChangingEventArgs)`, `OnLoad(EventArgs)` (15), `OnMaximizedBoundsChanged(EventArgs)`, `OnMaximumSizeChanged(EventArgs)`, `OnMdiChildActivate(EventArgs)`, `OnMinimumSizeChanged(EventArgs)`, `OnResizeBegin(EventArgs)`, `OnResizeEnd(EventArgs)`, `OnRightToLeftLayoutChanged(EventArgs)` (1), `OnShown(EventArgs)` (5), `Opacity` (7), `OwnedForms`, `Owner` (2), `RemoveOwnedForm(Form)`, `ResizeBegin` (1), `ResizeEnd` (1), `RightToLeftLayout` (12), `RightToLeftLayoutChanged`, `SetDesktopBounds(int, int, int, int)`, `SetDesktopLocation(int, int)`, `Show(IWin32Window)` (44), `ShowDialog()` (27), `ShowDialog(IWin32Window)` (11), `ShowIcon` (10), `ShowInTaskbar` (27), `ShowWithoutActivation` (2), `Shown` (4), `Size` (27), `SizeGripStyle` (7), `StartPosition` (42), `TabIndex`, `TabIndexChanged`, `TabStop`, `TabStopChanged`, `TopMost` (23), `TransparencyKey`, `WindowState` (32)

#### `Form.ControlCollection`

out of scope: a control's own child collection class; a NativeForms control creates its `Controls` itself, so add, move and remove children through it

Out of scope (1):

- `.ctor(Form)`: a control's own child collection class; a NativeForms control creates its `Controls` itself, so add, move and remove children through it

#### `FormBorderStyle` (49)

mapped: → `FormBorderStyle`

Mapped (7): every member; used: `Fixed3D` (8), `FixedDialog` (15), `FixedSingle` (9), `FixedToolWindow` (6), `None` (5), `SizableToolWindow` (4)

#### `FormClosedEventArgs` (2)

mapped: → `FormClosedEventArgs`

Mapped (2): every member

#### `FormClosedEventHandler`

mapped: → `System.EventHandler<FormClosedEventArgs>`

#### `FormClosingEventArgs` (14)

mapped: → `FormClosingEventArgs`

Mapped (2): every member; used: `CloseReason` (2)

#### `FormClosingEventHandler` (8)

mapped: → `System.EventHandler<FormClosingEventArgs>`

#### `FormCollection`

mapped: → `FormCollection`; missing ones: Control, form and layout members (#770)

Missing (1):

- `.ctor()`

Mapped (2): `this[int]`, `this[string]`

#### `FormCornerPreference`

mapped: → `FormCornerPreference`

Mapped (4): every member

#### `FormStartPosition` (43)

mapped: → `FormStartPosition`; missing ones: Control, form and layout members (#770)

Missing (2):

- `WindowsDefaultBounds`, `WindowsDefaultLocation` (1): no NativeForms value

Mapped (3): `CenterParent` (15), `CenterScreen` (20), `Manual` (7)

#### `FormWindowState` (28)

mapped: → `FormWindowState`

Mapped (3): every member; used: `Maximized` (6), `Minimized` (10), `Normal` (10)

#### `FrameStyle`

missing: no `FrameStyle` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (2): every member

#### `GetChildAtPointSkip`

mapped: → `GetChildAtPointSkip`

Mapped (4): every member

#### `GiveFeedbackEventArgs` (1)

mapped: → `GiveFeedbackEventArgs`; missing ones: Drag and drop and the clipboard (#764)

Missing (4):

- `CursorOffset` (2), `DragImage` (2), `UseDefaultDragImage` (2)
- `.ctor(DragDropEffects, bool, Bitmap, Point, bool)`: NativeForms' constructors take other arguments

Mapped (3): `.ctor(DragDropEffects, bool)`, `Effect` (1), `UseDefaultCursors`

#### `GiveFeedbackEventHandler` (1)

mapped: → `System.EventHandler<GiveFeedbackEventArgs>`

#### `GridColumnStylesCollection`

missing: no `GridColumnStylesCollection` in NativeForms; missing ones: Removed .NET Framework controls (Menu, DataGrid, StatusBar, ToolBar) (#762)

Missing (15): every member

#### `GridItem`

mapped: → `PropertyGridRow?` (through `SelectedGridItemChangedEventArgs.OldSelection`); missing ones: Remaining controls and types (#771)

Missing (11):

- `Expandable`, `Expanded`, `GridItemType`, `GridItems`, `Label`, `Parent`, `PropertyDescriptor`, `Select()`, `Tag`, `Value`
- `.ctor()`: NativeForms' constructors take other arguments

#### `GridItemCollection`

missing: no `GridItemCollection` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (5): every member

#### `GridItemType`

missing: no `GridItemType` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (4): every member

#### `GridTableStylesCollection`

missing: no `GridTableStylesCollection` in NativeForms; missing ones: Removed .NET Framework controls (Menu, DataGrid, StatusBar, ToolBar) (#762)

Missing (11): every member

#### `GridTablesFactory`

missing: no `GridTablesFactory` in NativeForms; missing ones: Removed .NET Framework controls (Menu, DataGrid, StatusBar, ToolBar) (#762)

Missing (1): every member

#### `GroupBox` (65)

mapped: → `GroupBox`

Rewritten (1):

- `UseCompatibleTextRendering`: dropped: NativeForms has one text renderer; there is no GDI+ compatibility mode to choose.

Mapped (18): `.ctor()` (32), `AutoSizeChanged`, `AutoSizeMode`, `Click`, `DoubleClick`, `FlatStyle` (1), `KeyDown`, `KeyPress`, `KeyUp`, `MouseClick`, `MouseDoubleClick`, `MouseDown`, `MouseEnter`, `MouseLeave`, `MouseMove`, `MouseUp`, `TabStop` (32), `TabStopChanged`

#### `GroupBoxRenderer`

missing: no `GroupBoxRenderer` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (8): every member

#### `HScrollBar` (6)

mapped: → `HScrollBar`

Mapped (1): every member; used: `.ctor()` (4)

#### `HScrollProperties`

mapped: → `HScrollProperties`; missing ones: Control, form and layout members (#770)

Missing (1):

- `.ctor(ScrollableControl)`

#### `HandledMouseEventArgs` (2)

missing: no `HandledMouseEventArgs` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (2):

- `.ctor(MouseButtons, int, int, int, int)`, `.ctor(MouseButtons, int, int, int, int, bool)`

Mapped (1): `Handled` (2)

#### `Help`

mapped: → `Help`

Mapped (6): every member

#### `HelpEventArgs` (1)

mapped: → `HelpEventArgs`

Mapped (3): every member; used: `.ctor(Point)` (1)

#### `HelpEventHandler` (1)

mapped: → `System.EventHandler<HelpEventArgs>`

#### `HelpNavigator` (1)

mapped: → `HelpNavigator`

Mapped (7): every member; used: `KeywordIndex` (1)

#### `HelpProvider`

mapped: → `HelpProvider`

Mapped (13): every member

#### `HighDpiMode` (7)

rewritten: goes with the `Application.SetHighDpiMode` call it is an argument of

Rewritten (5):

- `DpiUnaware`, `DpiUnawareGdiScaled`, `PerMonitor`, `PerMonitorV2` (1), `SystemAware` (6): goes with the `Application.SetHighDpiMode` call it is an argument of

#### `HorizontalAlignment` (14)

mapped: → `Drawing.ContentAlignment`

Mapped (3): every member; used: `Center` (4), `Left` (7), `Right` (2)

#### `HtmlDocument`

missing: no `HtmlDocument` in NativeForms; missing ones: WebBrowser and the HTML document (#544)

Missing (45): every member

#### `HtmlElement`

missing: no `HtmlElement` in NativeForms; missing ones: WebBrowser and the HTML document (#544)

Missing (58): every member

#### `HtmlElementCollection`

missing: no `HtmlElementCollection` in NativeForms; missing ones: WebBrowser and the HTML document (#544)

Missing (5): every member

#### `HtmlElementErrorEventArgs`

missing: no `HtmlElementErrorEventArgs` in NativeForms; missing ones: WebBrowser and the HTML document (#544)

Missing (4): every member

#### `HtmlElementErrorEventHandler`

missing: no `System.EventHandler<HtmlElementErrorEventArgs>` in NativeForms; missing ones: WebBrowser and the HTML document (#544)

#### `HtmlElementEventArgs`

missing: no `HtmlElementEventArgs` in NativeForms; missing ones: WebBrowser and the HTML document (#544)

Missing (13): every member

#### `HtmlElementEventHandler`

missing: no `System.EventHandler<HtmlElementEventArgs>` in NativeForms; missing ones: WebBrowser and the HTML document (#544)

#### `HtmlElementInsertionOrientation`

missing: no `HtmlElementInsertionOrientation` in NativeForms; missing ones: WebBrowser and the HTML document (#544)

Missing (4): every member

#### `HtmlHistory`

missing: no `HtmlHistory` in NativeForms; missing ones: WebBrowser and the HTML document (#544)

Missing (8): every member

#### `HtmlWindow`

missing: no `HtmlWindow` in NativeForms; missing ones: WebBrowser and the HTML document (#544)

Missing (42): every member

#### `HtmlWindowCollection`

missing: no `HtmlWindowCollection` in NativeForms; missing ones: WebBrowser and the HTML document (#544)

Missing (4): every member

#### `IAsyncDropTarget`

missing: no `IAsyncDropTarget` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (1): every member

#### `IBindableComponent` (1)

mapped: → `IBindableComponent`

Mapped (2): every member; used: `BindingContext` (2), `DataBindings` (2)

#### `IButtonControl` (2)

missing: no `IButtonControl` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (3): every member

#### `ICommandExecutor`

missing: no `ICommandExecutor` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (1): every member

#### `IComponentEditorPageSite`

missing: no `IComponentEditorPageSite` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (2): every member

#### `IContainerControl`

missing: no `IContainerControl` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (2): every member

#### `ICurrencyManagerProvider`

missing: no `ICurrencyManagerProvider` in NativeForms; missing ones: Data binding (#716)

Missing (2): every member

#### `IDataGridColumnStyleEditingNotificationService`

missing: no `IDataGridColumnStyleEditingNotificationService` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (1): every member

#### `IDataGridEditingService`

missing: no `IDataGridEditingService` in NativeForms; missing ones: Removed .NET Framework controls (Menu, DataGrid, StatusBar, ToolBar) (#762)

Missing (2): every member

#### `IDataGridViewEditingCell`

missing: no `IDataGridViewEditingCell` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (4): every member

#### `IDataGridViewEditingControl` (1)

mapped: → `IDataGridViewEditingControl`

Mapped (10): every member; used: `ApplyCellStyleToEditingControl(DataGridViewCellStyle)` (1), `EditingControlDataGridView` (1), `EditingControlFormattedValue` (1), `EditingControlRowIndex` (1), `EditingControlValueChanged` (1), `EditingControlWantsInputKey(Keys, bool)` (1), `EditingPanelCursor` (1), `GetEditingControlFormattedValue(DataGridViewDataErrorContexts)` (1), `PrepareEditingControlForEdit(bool)` (1), `RepositionEditingControlOnValueChange` (1)

#### `IDataObject`

mapped: → `IDataObject`; missing ones: Drag and drop and the clipboard (#764)

Missing (5):

- `GetData(string, bool)`, `GetDataPresent(string, bool)` (2), `GetFormats(bool)`, `SetData(object)`, `SetData(string, bool, object)`: NativeForms has it with other parameters or not overridable

Mapped (7): `GetData(Type)`, `GetData(string)` (11), `GetDataPresent(Type)`, `GetDataPresent(string)` (21), `GetFormats()`, `SetData(Type, object)`, `SetData(string, object)`

#### `IDropTarget`

missing: no `IDropTarget` in NativeForms; missing ones: Drag and drop and the clipboard (#764)

Missing (4): every member

#### `IFeatureSupport`

missing: no `IFeatureSupport` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (3): every member

#### `IFileReaderService`

missing: no `IFileReaderService` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (1): every member

#### `IMessageFilter` (6)

mapped: → `IMessageFilter`

Mapped (1): every member; used: `PreFilterMessage(ref Message)` (5)

#### `ITypedDataObject`

missing: no `ITypedDataObject` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (4): every member

#### `IWin32Window` (20)

mapped: → `IWin32Window`

Mapped (1): every member; used: `Handle` (9)

#### `IWindowTarget`

missing: no `IWindowTarget` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (2): every member

#### `ImageIndexConverter`

missing: no `ImageIndexConverter` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (2): every member

#### `ImageKeyConverter`

missing: no `ImageKeyConverter` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (2): every member

#### `ImageLayout` (5)

mapped: → `ImageLayout`

Mapped (5): every member; used: `Center` (2), `Zoom` (1)

#### `ImageList` (37)

mapped: → `ImageList`; missing ones: Lists, trees and image lists (#765)

Missing (3):

- `Draw(Graphics, Point, int)`, `Draw(Graphics, int, int, int)`, `Draw(Graphics, int, int, int, int, int)`

Out of scope (3):

- `Handle`, `HandleCreated`, `RecreateHandle`: the Win32 image list handle (HIMAGELIST); a NativeForms image list keeps its images and draws them through the backend

Rewritten (1):

- `ImageStream` (11): translated: A stream from the .resx becomes one AddPng per image, keyed by Images.SetKeyName; in code the stream is the list itself, and assigning one copies its images.

Mapped (7): `.ctor()` (3), `.ctor(IContainer)` (14), `ColorDepth` (2), `ImageSize` (1), `Images` (63), `Tag`, `TransparentColor` (12)

#### `ImageList.ImageCollection`

mapped: → `ImageList.ImageCollection`

Mapped (23): every member; used: `Add(Image)` (10), `Add(string, Image)` (3), `Clear()` (1), `SetKeyName(int, string)` (45), `this[int]` (4)

#### `ImageListStreamer` (11)

rewritten: the cast of the `ImageStream` resource in `InitializeComponent`, which goes with the stream the resource rewriter makes the list's images

Out of scope (2):

- `Dispose()`: a NativeForms image list has no stream object: the designer's `ImageStream` resource becomes the list's images
- `GetObjectData(SerializationInfo, StreamingContext)`: binary serialization, obsolete in .NET (SYSLIB0051)

#### `ImeContext`

missing: no `ImeContext` in NativeForms; missing ones: Text editing (TextBoxBase, RichTextBox, MaskedTextBox, IME) (#766)

Missing (6): every member

#### `ImeMode` (8)

missing: no `ImeMode` in NativeForms; missing ones: Text editing (TextBoxBase, RichTextBox, MaskedTextBox, IME) (#766)

Missing (14): every member; used: `Disable` (3), `Hiragana` (1), `NoControl` (1), `Off` (2), `On` (1)

#### `ImeModeConversion`

missing: no `ImeModeConversion` in NativeForms; missing ones: Text editing (TextBoxBase, RichTextBox, MaskedTextBox, IME) (#766)

Missing (2): every member

#### `InputLanguage`

mapped: → `InputLanguage`

Mapped (7): every member

#### `InputLanguageChangedEventArgs`

mapped: → `InputLanguageChangedEventArgs`

Mapped (5): every member

#### `InputLanguageChangedEventHandler`

mapped: → `System.EventHandler<InputLanguageChangedEventArgs>`

#### `InputLanguageChangingEventArgs`

mapped: → `InputLanguageChangingEventArgs`

Mapped (5): every member

#### `InputLanguageChangingEventHandler`

mapped: → `System.EventHandler<InputLanguageChangingEventArgs>`

#### `InputLanguageCollection`

missing: no `InputLanguageCollection` in NativeForms; missing ones: Application, input and system services (#769)

Missing (4): every member

#### `InsertKeyMode`

mapped: → `InsertKeyMode`

Mapped (3): every member

#### `InvalidateEventArgs` (5)

mapped: → `InvalidateEventArgs`

Mapped (2): every member; used: `.ctor(Rectangle)` (1), `InvalidRect` (2)

#### `InvalidateEventHandler` (1)

mapped: → `System.EventHandler<InvalidateEventArgs>`

#### `ItemActivation`

mapped: → `ItemActivation`

Mapped (3): every member

#### `ItemBoundsPortion`

mapped: → `ItemBoundsPortion`

Mapped (4): every member

#### `ItemChangedEventArgs`

missing: no `ItemChangedEventArgs` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (1): every member

#### `ItemChangedEventHandler`

missing: no `System.EventHandler<ItemChangedEventArgs>` in NativeForms; missing ones: Remaining controls and types (#771)

#### `ItemCheckEventArgs` (4)

mapped: → `ItemCheckEventArgs`

Mapped (4): every member; used: `Index` (2), `NewValue` (5)

#### `ItemCheckEventHandler` (4)

mapped: → `System.EventHandler<ItemCheckEventArgs>`

#### `ItemCheckedEventArgs` (2)

mapped: → `ItemCheckedEventArgs`

Mapped (2): every member; used: `.ctor(ListViewItem)` (1)

#### `ItemCheckedEventHandler`

mapped: → `System.EventHandler<ItemCheckedEventArgs>`

#### `ItemDragEventArgs`

mapped: → `ItemDragEventArgs`; missing ones: Drag and drop and the clipboard (#764)

Missing (1):

- `.ctor(MouseButtons)`: NativeForms' constructors take other arguments

Mapped (3): `.ctor(MouseButtons, object)`, `Button`, `Item`

#### `ItemDragEventHandler`

mapped: → `System.EventHandler<ItemDragEventArgs>`

#### `KeyEventArgs` (35)

mapped: → `KeyEventArgs`; missing ones: Application, input and system services (#769)

Missing (2):

- `SuppressKeyPress` (9)
- `.ctor(Keys)` (2): NativeForms' constructors take other arguments

Rewritten (2):

- `KeyValue` (1): `(int)KeyCode`
- `Modifiers` (7): the modifier bits of `KeyData`

Mapped (6): `Alt` (2), `Control` (5), `Handled` (8), `KeyCode` (64), `KeyData` (5), `Shift` (3)

#### `KeyEventHandler` (9)

mapped: → `System.EventHandler<KeyEventArgs>`

#### `KeyPressEventArgs` (26)

mapped: → `KeyPressEventArgs`; missing ones: Application, input and system services (#769)

Missing (1):

- `KeyChar (set)` (5): an assignment: NativeForms has no setter

Mapped (3): `.ctor(char)` (2), `Handled` (39), `KeyChar` (43)

#### `KeyPressEventHandler` (13)

mapped: → `System.EventHandler<KeyPressEventArgs>`

#### `Keys` (503)

mapped: → `Keys`

Mapped (194): every member; used: `A` (2), `Add` (1), `Alt` (28), `B` (3), `Back` (8), `C` (4), `Control` (95), `ControlKey` (2), `D0` (1), `Delete` (8), `Down` (15), `E` (1), `End` (7), `Enter` (5), `Escape` (12), `F` (7), `F3` (1), `F4` (4), `G` (1), `H` (1), `Home` (7), `I` (4), `Insert` (4), `K` (2), `KeyCode` (3), `L` (1), `Left` (17), `M` (1), `N` (5), `Next` (2), `None` (13), `O` (4), `OemMinus` (4), `P` (4), `PageDown` (4), `PageUp` (4), `Prior` (2), `Q` (1), `R` (6), `Return` (3), `Right` (17), `S` (3), `Shift` (56), `ShiftKey` (3), `Space` (6), `Subtract` (1), `T` (4), `Tab` (9), `U` (3), `Up` (15), `V` (1), `W` (2), `X` (2), `Y` (2), `Z` (4)

#### `KeysConverter` (8)

missing: no `KeysConverter` in NativeForms; missing ones: Application, input and system services (#769)

Missing (2): every member; used: `.ctor()` (4)

#### `Label` (2,271)

mapped: → `Label`; missing ones: Remaining controls and types (#771)

Missing (5):

- `CalcImageRenderBounds(Image, Rectangle, ContentAlignment)`, `DrawImage(Graphics, Image, Rectangle, ContentAlignment)`, `ImeModeChanged`, `PreferredWidth`, `RenderTransparent`

Rewritten (2):

- `UseCompatibleTextRendering`: dropped: NativeForms has one text renderer; there is no GDI+ compatibility mode to choose.
- `ImeMode`: dropped: The platform's input method handles text entry; NativeForms has no per-control IME mode.

Mapped (23): `.ctor()` (1,137), `AutoEllipsis`, `AutoSizeChanged`, `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `BorderStyle` (5), `FlatStyle` (2), `Image` (1), `ImageAlign` (10), `ImageIndex` (1), `ImageKey`, `ImageList` (1), `KeyDown`, `KeyPress`, `KeyUp`, `LiveSetting`, `OnTextAlignChanged(EventArgs)`, `PreferredHeight`, `TabStop`, `TabStopChanged`, `TextAlign` (679), `TextAlignChanged`, `UseMnemonic` (2)

#### `LabelEditEventArgs`

mapped: → `LabelEditEventArgs`

Mapped (5): every member

#### `LabelEditEventHandler`

mapped: → `System.EventHandler<LabelEditEventArgs>`

#### `LayoutEventArgs` (26)

mapped: → `LayoutEventArgs`

Mapped (5): every member

#### `LayoutEventHandler` (6)

mapped: → `System.EventHandler<LayoutEventArgs>`

#### `LayoutSettings`

missing: no `LayoutSettings` in NativeForms; missing ones: Control, form and layout members (#770)

Missing (2): every member

#### `LeftRightAlignment`

mapped: → `LeftRightAlignment`

Mapped (2): every member

#### `LinkArea` (1)

mapped: → `LinkArea`

Mapped (7): every member; used: `.ctor(int, int)` (1)

#### `LinkArea.LinkAreaConverter`

missing: no `LinkAreaConverter` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (1): every member

#### `LinkBehavior` (2)

mapped: → `LinkBehavior`

Mapped (4): every member; used: `AlwaysUnderline` (1), `HoverUnderline` (1)

#### `LinkClickedEventArgs` (2)

mapped: → `LinkClickedEventArgs`; missing ones: Text editing (TextBoxBase, RichTextBox, MaskedTextBox, IME) (#766)

Missing (3):

- `LinkLength` (3), `LinkStart` (4)
- `.ctor(string, int, int)`: NativeForms' constructors take other arguments

Mapped (2): `.ctor(string)`, `LinkText` (1)

#### `LinkClickedEventHandler`

mapped: → `System.EventHandler<LinkClickedEventArgs>`

#### `LinkConverter`

missing: no `LinkConverter` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (1): every member

#### `LinkLabel` (13)

mapped: → `LinkLabel`; missing ones: Remaining controls and types (#771)

Missing (2):

- `OverrideCursor`, `PointInLink(int, int)`

Rewritten (1):

- `UseCompatibleTextRendering` (1): dropped: NativeForms has one text renderer; there is no GDI+ compatibility mode to choose.

Mapped (15): `.ctor()` (7), `ActiveLinkColor` (1), `DisabledLinkColor`, `FlatStyle`, `LinkArea` (1), `LinkBehavior` (2), `LinkClicked` (4), `LinkColor` (1), `LinkVisited`, `Links`, `OnLinkClicked(LinkLabelLinkClickedEventArgs)`, `Padding`, `TabStop` (6), `TabStopChanged`, `VisitedLinkColor`

#### `LinkLabel.Link`

mapped: → `LinkLabel.Link`

Mapped (11): every member; used: `LinkData` (2)

#### `LinkLabel.LinkCollection`

mapped: → `LinkLabel.LinkCollection`; missing ones: Remaining controls and types (#771)

Missing (1):

- `.ctor(LinkLabel)`

Mapped (17): `Add(LinkLabel.Link)`, `Add(int, int)`, `Add(int, int, object)`, `Clear()`, `Contains(LinkLabel.Link)`, `ContainsKey(string)`, `Count`, `GetEnumerator()`, `IndexOf(LinkLabel.Link)`, `IndexOfKey(string)`, `IsReadOnly`, `LinksAdded`, `Remove(LinkLabel.Link)`, `RemoveAt(int)`, `RemoveByKey(string)`, `this[int]`, `this[string]`

#### `LinkLabelLinkClickedEventArgs` (5)

mapped: → `LinkLabelLinkClickedEventArgs`

Mapped (4): every member; used: `Link` (2)

#### `LinkLabelLinkClickedEventHandler` (1)

mapped: → `System.EventHandler<LinkLabelLinkClickedEventArgs>`

#### `LinkState`

missing: no `LinkState` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (4): every member

#### `ListBindingConverter`

missing: no `ListBindingConverter` in NativeForms; missing ones: Data binding (#716)

Missing (1): every member

#### `ListBindingHelper`

missing: no `ListBindingHelper` in NativeForms; missing ones: Data binding (#716)

Missing (8): every member

#### `ListBox` (32)

mapped: → `ListBox`

Out of scope (3):

- `CreateItemCollection()`: a subclass's own item collection; a NativeForms list box owns one observable `Items` list, which a subclass follows through its `ListChanged`
- `AddItemsCore(object[])`: obsolete in WinForms since .NET Framework 2.0, with no replacement; `Items.AddRange` adds items
- `WmReflectCommand(ref Message)`: the Win32 WM_COMMAND notification reflected to the list box; a NativeForms list box raises its events itself

Mapped (50): `.ctor()` (12), `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `BeginUpdate()` (3), `BorderStyle`, `ClearSelected()`, `Click` (3), `ColumnWidth`, `CustomTabOffsets`, `DefaultItemHeight`, `DrawItem` (2), `DrawMode` (3), `EndUpdate()` (3), `FindString(string)` (2), `FindString(string, int)`, `FindStringExact(string)`, `FindStringExact(string, int)`, `GetItemHeight(int)`, `GetItemRectangle(int)`, `GetSelected(int)`, `HorizontalExtent`, `HorizontalScrollbar` (1), `IndexFromPoint(Point)`, `IndexFromPoint(int, int)`, `IntegralHeight` (2), `ItemHeight` (5), `Items` (21), `MeasureItem` (1), `MouseClick`, `MultiColumn` (2), `NoMatches` (2), `OnDrawItem(DrawItemEventArgs)`, `OnMeasureItem(MeasureItemEventArgs)`, `Padding`, `PaddingChanged`, `Paint`, `PreferredHeight`, `ScrollAlwaysVisible`, `SelectedIndexChanged` (7), `SelectedIndices`, `SelectedItem` (11), `SelectedItems`, `SelectionMode` (1), `SetSelected(int, bool)`, `Sort()`, `Sorted`, `TextChanged`, `TopIndex` (2), `UseCustomTabOffsets`, `UseTabStops`

#### `ListBox.IntegerCollection`

mapped: → `ListBox.IntegerCollection`

Mapped (12): every member

#### `ListBox.ObjectCollection`

mapped: → `ComponentModel.ObservableList<object?>` (through `ListBox.Items`)

Out of scope (2):

- `.ctor(ListBox, ListBox.ObjectCollection)`, `.ctor(ListBox, object[])`: a subclass's own item collection; a NativeForms list box owns one observable `Items` list, which a subclass follows through its `ListChanged`

Mapped (15): `.ctor(ListBox)`, `Add(object)` (9), `AddRange(ListBox.ObjectCollection)`, `AddRange(params object[])` (7), `Clear()` (3), `Contains(object)` (1), `CopyTo(object[], int)`, `Count` (4), `GetEnumerator()`, `IndexOf(object)`, `Insert(int, object)`, `IsReadOnly`, `Remove(object)`, `RemoveAt(int)`, `this[int]` (8)

#### `ListBox.SelectedIndexCollection`

mapped: → `ListBox.SelectedIndexCollection`

Mapped (11): every member

#### `ListBox.SelectedObjectCollection`

mapped: → `ListBox.SelectedObjectCollection`

Mapped (11): every member

#### `ListControl`

mapped: → `ListControl`

Out of scope (1):

- `.ctor()`: a NativeForms list control is a ListBox or a ComboBox, whose selection and painting it shares; derive a custom list from one of them

Rewritten (8):

- `OnDataSourceChanged(EventArgs)`: an override runs from the `DataSourceChanged` event
- `OnDisplayMemberChanged(EventArgs)`: an override runs from the `DisplayMemberChanged` event
- `OnFormatInfoChanged(EventArgs)`: an override runs from the `FormatInfoChanged` event
- `OnFormatStringChanged(EventArgs)`: an override runs from the `FormatStringChanged` event
- `OnFormat(ListControlConvertEventArgs)`: an override runs from the `Format` event
- `OnFormattingEnabledChanged(EventArgs)`: an override runs from the `FormattingEnabledChanged` event
- `OnSelectedValueChanged(EventArgs)` (2): an override runs from the `SelectedValueChanged` event
- `OnValueMemberChanged(EventArgs)`: an override runs from the `ValueMemberChanged` event

Mapped (26): `AllowSelection`, `DataManager`, `DataSource`, `DataSourceChanged`, `DisplayMember` (8), `DisplayMemberChanged`, `FilterItemOnProperty(object)`, `FilterItemOnProperty(object, string)`, `Format`, `FormatInfo`, `FormatInfoChanged`, `FormatString`, `FormatStringChanged`, `FormattingEnabled` (53), `FormattingEnabledChanged`, `GetItemText(object)` (74), `OnSelectedIndexChanged(EventArgs)` (2), `RefreshItem(int)`, `RefreshItems()`, `SelectedIndex` (507), `SelectedValue`, `SelectedValueChanged`, `SetItemCore(int, object)`, `SetItemsCore(IList)`, `ValueMember`, `ValueMemberChanged`

#### `ListControlConvertEventArgs`

mapped: → `ListControlConvertEventArgs`

Mapped (2): every member

#### `ListControlConvertEventHandler`

mapped: → `System.EventHandler<ListControlConvertEventArgs>`

#### `ListView` (18)

mapped: → `ListView`; missing ones: Lists, trees and image lists (#765)

Missing (4):

- `InsertionMark` (1), `ListViewItemSorter`, `RedrawItems(int, int, bool)`
- `ArrangeIcons(ListViewAlignment)`: NativeForms has it with other parameters

Out of scope (2):

- `RealizeProperties()`, `UpdateExtendedStyles()`: copies the list's settings into its Win32 list-view window; a NativeForms list paints itself from its properties

Rewritten (2):

- `OnRetrieveVirtualItem(RetrieveVirtualItemEventArgs)`: an override runs from the `RetrieveVirtualItem` event
- `UseCompatibleStateImageBehavior` (6): dropped: NativeForms has one state image behaviour, WinForms' with this off (what its designer writes): StateImageList images sit before the icon, and with CheckBoxes on images 0 and 1 stand for the check box.

Mapped (108): `.ctor()` (6), `Activation`, `AfterLabelEdit`, `Alignment`, `AllowColumnReorder` (3), `ArrangeIcons()`, `AutoArrange` (1), `AutoResizeColumn(int, ColumnHeaderAutoResizeStyle)`, `AutoResizeColumns(ColumnHeaderAutoResizeStyle)` (2), `BackgroundImageLayoutChanged`, `BackgroundImageTiled`, `BeforeLabelEdit`, `BeginUpdate()` (1), `BorderStyle` (2), `CacheVirtualItems`, `CheckBoxes` (4), `CheckedIndices`, `CheckedItems`, `Clear()` (1), `ColumnClick`, `ColumnReordered`, `ColumnWidthChanged`, `ColumnWidthChanging`, `Columns` (16), `DrawColumnHeader`, `DrawItem`, `DrawSubItem`, `EndUpdate()` (1), `EnsureVisible(int)` (1), `FindItemWithText(string)`, `FindItemWithText(string, bool, int)`, `FindItemWithText(string, bool, int, bool)`, `FindNearestItem(SearchDirectionHint, Point)`, `FindNearestItem(SearchDirectionHint, int, int)`, `FocusedItem` (1), `FullRowSelect` (6), `GetItemAt(int, int)` (1), `GetItemRect(int)`, `GetItemRect(int, ItemBoundsPortion)`, `GridLines` (4), `GroupCollapsedStateChanged` (1), `GroupImageList`, `GroupTaskLinkClick` (1), `Groups` (6), `HeaderStyle` (3), `HideSelection` (4), `HitTest(Point)`, `HitTest(int, int)`, `HotTracking`, `HoverSelection`, `ItemActivate` (1), `ItemCheck`, `ItemChecked`, `ItemDrag`, `ItemMouseHover`, `ItemSelectionChanged`, `Items` (20), `LabelEdit` (3), `LabelWrap`, `LargeImageList` (5), `MultiSelect` (2), `OnAfterLabelEdit(LabelEditEventArgs)`, `OnBeforeLabelEdit(LabelEditEventArgs)`, `OnCacheVirtualItems(CacheVirtualItemsEventArgs)`, `OnColumnClick(ColumnClickEventArgs)`, `OnColumnReordered(ColumnReorderedEventArgs)`, `OnColumnWidthChanged(ColumnWidthChangedEventArgs)`, `OnColumnWidthChanging(ColumnWidthChangingEventArgs)`, `OnDrawColumnHeader(DrawListViewColumnHeaderEventArgs)` (1), `OnDrawItem(DrawListViewItemEventArgs)` (1), `OnDrawSubItem(DrawListViewSubItemEventArgs)`, `OnGroupCollapsedStateChanged(ListViewGroupEventArgs)`, `OnGroupTaskLinkClick(ListViewGroupEventArgs)`, `OnItemActivate(EventArgs)`, `OnItemCheck(ItemCheckEventArgs)`, `OnItemChecked(ItemCheckedEventArgs)` (1), `OnItemDrag(ItemDragEventArgs)`, `OnItemMouseHover(ListViewItemMouseHoverEventArgs)`, `OnItemSelectionChanged(ListViewItemSelectionChangedEventArgs)`, `OnRightToLeftLayoutChanged(EventArgs)`, `OnSearchForVirtualItem(SearchForVirtualItemEventArgs)`, `OnSelectedIndexChanged(EventArgs)`, `OnVirtualItemsSelectionRangeChanged(ListViewVirtualItemsSelectionRangeChangedEventArgs)`, `OwnerDraw` (2), `Padding`, `PaddingChanged`, `Paint`, `RetrieveVirtualItem` (3), `RightToLeftLayout`, `RightToLeftLayoutChanged`, `Scrollable`, `SearchForVirtualItem`, `SelectedIndexChanged` (2), `SelectedIndices` (4), `SelectedItems` (7), `ShowGroups`, `ShowItemToolTips`, `SmallImageList` (3), `Sort()`, `Sorting` (2), `StateImageList`, `TextChanged`, `TileSize` (2), `TopItem`, `View` (8), `VirtualItemsSelectionRangeChanged`, `VirtualListSize` (3), `VirtualMode` (3)

#### `ListView.CheckedIndexCollection`

mapped: → `ListView.CheckedIndexCollection`

Mapped (7): every member

#### `ListView.CheckedListViewItemCollection`

mapped: → `ListView.CheckedListViewItemCollection`

Mapped (11): every member

#### `ListView.ColumnHeaderCollection`

mapped: → `ComponentModel.ObservableList<ColumnHeader>` (through `ListView.Columns`)

Rewritten (1):

- `this[string]`: `Columns.ColumnByKey(key)`: NativeForms' `Columns` is indexed by position only

Mapped (30): `.ctor(ListView)`, `Add(ColumnHeader)`, `Add(string)`, `Add(string, int)`, `Add(string, int, HorizontalAlignment)` (6), `Add(string, string)`, `Add(string, string, int)`, `Add(string, string, int, HorizontalAlignment, int)` (2), `Add(string, string, int, HorizontalAlignment, string)`, `AddRange(params ColumnHeader[])` (4), `Clear()`, `Contains(ColumnHeader)`, `ContainsKey(string)`, `Count` (2), `GetEnumerator()`, `IndexOf(ColumnHeader)`, `IndexOfKey(string)`, `Insert(int, ColumnHeader)`, `Insert(int, string)`, `Insert(int, string, int)`, `Insert(int, string, int, HorizontalAlignment)`, `Insert(int, string, string)`, `Insert(int, string, string, int)`, `Insert(int, string, string, int, HorizontalAlignment, int)`, `Insert(int, string, string, int, HorizontalAlignment, string)`, `IsReadOnly`, `Remove(ColumnHeader)`, `RemoveAt(int)`, `RemoveByKey(string)`, `this[int]` (1)

#### `ListView.ListViewItemCollection`

mapped: → `ComponentModel.ObservableList<ListViewItem>` (through `ListView.Items`)

Rewritten (1):

- `this[string]`: `Items.ItemByKey(key)`: NativeForms' `Items` is indexed by position only

Mapped (29): `.ctor(ListView)`, `Add(ListViewItem)` (6), `Add(string)`, `Add(string, int)`, `Add(string, string)`, `Add(string, string, int)`, `Add(string, string, string)`, `AddRange(ListView.ListViewItemCollection)`, `AddRange(params ListViewItem[])` (1), `Clear()` (1), `Contains(ListViewItem)`, `ContainsKey(string)`, `CopyTo(Array, int)`, `Count` (2), `Find(string, bool)`, `GetEnumerator()`, `IndexOf(ListViewItem)`, `IndexOfKey(string)`, `Insert(int, ListViewItem)`, `Insert(int, string)`, `Insert(int, string, int)`, `Insert(int, string, string)`, `Insert(int, string, string, int)`, `Insert(int, string, string, string)`, `IsReadOnly`, `Remove(ListViewItem)`, `RemoveAt(int)` (1), `RemoveByKey(string)`, `this[int]` (5)

#### `ListView.SelectedIndexCollection`

mapped: → `ListView.SelectedIndexCollection`

Mapped (11): every member; used: `Count` (2), `this[int]` (2)

#### `ListView.SelectedListViewItemCollection` (2)

mapped: → `ListView.SelectedListViewItemCollection`

Mapped (12): every member; used: `Count` (3), `this[int]` (6)

#### `ListViewAlignment`

mapped: → `ListViewAlignment`

Mapped (4): every member

#### `ListViewGroup` (5)

mapped: → `ListViewGroup`

Mapped (17): every member; used: `.ctor()` (3), `CollapsedState` (2), `Header` (3), `Subtitle` (1), `TaskLink` (2)

#### `ListViewGroupCollapsedState` (2)

mapped: → `ListViewGroupCollapsedState`

Mapped (3): every member; used: `Collapsed` (1), `Expanded` (1)

#### `ListViewGroupCollection`

mapped: → `ComponentModel.ObservableList<ListViewGroup>` (through `ListView.Groups`)

Mapped (15): every member; used: `Add(ListViewGroup)` (3), `AddRange(params ListViewGroup[])` (1), `this[int]` (2)

#### `ListViewGroupEventArgs` (2)

mapped: → `ListViewGroupEventArgs`

Mapped (2): every member; used: `GroupIndex` (2)

#### `ListViewHitTestInfo`

mapped: → `ListViewHitTestInfo`

Mapped (4): every member

#### `ListViewHitTestLocations`

mapped: → `ListViewHitTestLocations`

Mapped (8): every member

#### `ListViewInsertionMark`

missing: no `ListViewInsertionMark` in NativeForms; missing ones: Lists, trees and image lists (#765)

Missing (5): every member; used: `NearestIndex(Point)` (1)

#### `ListViewItem` (28)

mapped: → `ListViewItem`; missing ones: Lists, trees and image lists (#765)

Missing (1):

- `Position`

Out of scope (2):

- `Deserialize(SerializationInfo, StreamingContext)`, `Serialize(SerializationInfo, StreamingContext)`: binary serialization, obsolete in .NET (SYSLIB0051)

Rewritten (3):

- `SubItems` (29): `Cells`: the item's cells, its own text first, as WinForms' `SubItems` (NativeForms' `SubItems` are the texts after the first)
- `.ctor(string, string, ListViewGroup)`: the label, with `ImageKey` and `Group` set
- `.ctor(string, string)`: the label, with `ImageKey` set: NativeForms' two-string constructor takes the second column's text

Mapped (48): `.ctor()` (4), `.ctor(ListViewGroup)`, `.ctor(ListViewItem.ListViewSubItem[], int)`, `.ctor(ListViewItem.ListViewSubItem[], int, ListViewGroup)`, `.ctor(ListViewItem.ListViewSubItem[], string)`, `.ctor(ListViewItem.ListViewSubItem[], string, ListViewGroup)`, `.ctor(SerializationInfo, StreamingContext)`, `.ctor(string)` (5), `.ctor(string, ListViewGroup)`, `.ctor(string, int)` (5), `.ctor(string, int, ListViewGroup)`, `.ctor(string[])` (1), `.ctor(string[], ListViewGroup)`, `.ctor(string[], int)`, `.ctor(string[], int, Color, Color, Font)`, `.ctor(string[], int, Color, Color, Font, ListViewGroup)`, `.ctor(string[], int, ListViewGroup)`, `.ctor(string[], string)`, `.ctor(string[], string, Color, Color, Font)`, `.ctor(string[], string, Color, Color, Font, ListViewGroup)`, `.ctor(string[], string, ListViewGroup)`, `BackColor`, `BeginEdit()`, `Bounds` (3), `Checked` (6), `Clone()` (1), `EnsureVisible()`, `FindNearestItem(SearchDirectionHint)`, `Focused`, `Font`, `ForeColor`, `GetBounds(ItemBoundsPortion)`, `GetSubItemAt(int, int)`, `Group` (3), `ImageIndex` (3), `ImageKey` (1), `ImageList`, `IndentCount`, `Index`, `ListView`, `Name` (1), `Remove()`, `Selected`, `StateImageIndex`, `Tag`, `Text` (5), `ToolTipText`, `UseItemStyleForSubItems`

#### `ListViewItem.ListViewSubItem` (1)

mapped: → `ListViewItem.ListViewSubItem`

Mapped (11): every member; used: `Bounds` (3), `Text` (4)

#### `ListViewItem.ListViewSubItemCollection`

mapped: → `ListViewItem.ListViewSubItemCollection`

Mapped (21): every member; used: `Add(string)` (25), `this[int]` (3)

#### `ListViewItemConverter`

out of scope: a TypeConverter for the Visual Studio property grid and CodeDOM serializer; the NativeForms designer reads and writes columns, items, nodes and image indexes itself, without TypeDescriptor

Out of scope (1):

- `.ctor()`: a TypeConverter for the Visual Studio property grid and CodeDOM serializer; the NativeForms designer reads and writes columns, items, nodes and image indexes itself, without TypeDescriptor

#### `ListViewItemMouseHoverEventArgs`

mapped: → `ListViewItemMouseHoverEventArgs`

Mapped (2): every member

#### `ListViewItemMouseHoverEventHandler`

mapped: → `System.EventHandler<ListViewItemMouseHoverEventArgs>`

#### `ListViewItemSelectionChangedEventArgs`

mapped: → `ListViewItemSelectionChangedEventArgs`

Mapped (4): every member

#### `ListViewItemSelectionChangedEventHandler`

mapped: → `System.EventHandler<ListViewItemSelectionChangedEventArgs>`

#### `ListViewItemStateImageIndexConverter`

out of scope: a TypeConverter for the Visual Studio property grid and CodeDOM serializer; the NativeForms designer reads and writes columns, items, nodes and image indexes itself, without TypeDescriptor

Out of scope (1):

- `.ctor()`: a TypeConverter for the Visual Studio property grid and CodeDOM serializer; the NativeForms designer reads and writes columns, items, nodes and image indexes itself, without TypeDescriptor

#### `ListViewItemStates` (1)

mapped: → `ListViewItemStates`

Mapped (9): every member; used: `Selected` (1)

#### `ListViewVirtualItemsSelectionRangeChangedEventArgs`

mapped: → `ListViewVirtualItemsSelectionRangeChangedEventArgs`

Mapped (4): every member

#### `ListViewVirtualItemsSelectionRangeChangedEventHandler`

mapped: → `System.EventHandler<ListViewVirtualItemsSelectionRangeChangedEventArgs>`

#### `MainMenu` (4)

mapped: → `MenuStrip`; missing ones: Removed .NET Framework controls (Menu, DataGrid, StatusBar, ToolBar) (#762)

Missing (5):

- `CloneMenu()`, `GetForm()`, `OnCollapse(EventArgs)`
- `.ctor(IContainer)` (1), `.ctor(MenuItem[])`: NativeForms' constructors take other arguments

Mapped (3): `.ctor()` (1), `Collapse`, `RightToLeft`

#### `MaskFormat`

mapped: → `MaskFormat`

Mapped (4): every member

#### `MaskInputRejectedEventArgs`

mapped: → `MaskInputRejectedEventArgs`

Mapped (3): every member

#### `MaskInputRejectedEventHandler`

mapped: → `System.EventHandler<MaskInputRejectedEventArgs>`

#### `MaskedTextBox` (14)

mapped: → `MaskedTextBox`; missing ones: Text editing (TextBoxBase, RichTextBox, MaskedTextBox, IME) (#766)

Missing (4):

- `FormatProvider`, `GetFirstCharIndexFromLine(int)`, `GetFirstCharIndexOfCurrentLine()`, `MaskedTextProvider`

Rewritten (3):

- `OnIsOverwriteModeChanged(EventArgs)`: an override runs from the `IsOverwriteModeChanged` event
- `OnMaskChanged(EventArgs)`: an override runs from the `MaskChanged` event
- `OnTextAlignChanged(EventArgs)`: an override runs from the `TextAlignChanged` event

Mapped (40): `.ctor()` (7), `.ctor(MaskedTextProvider)`, `.ctor(string)`, `AcceptsTab`, `AcceptsTabChanged`, `AllowPromptAsInput`, `AsciiOnly`, `BeepOnError`, `CanUndo`, `ClearUndo()`, `Culture`, `CutCopyMaskFormat`, `HidePromptOnLeave`, `InsertKeyMode`, `IsOverwriteMode`, `IsOverwriteModeChanged`, `Lines`, `Mask` (5), `MaskChanged`, `MaskCompleted`, `MaskFull`, `MaskInputRejected`, `MultilineChanged`, `PasswordChar` (2), `PromptChar` (1), `ReadOnly`, `RejectInputOnFirstFailure`, `ResetOnPrompt`, `ResetOnSpace`, `ScrollToCaret()`, `SkipLiterals`, `TextAlign` (1), `TextAlignChanged`, `TextMaskFormat`, `TypeValidationCompleted`, `Undo()`, `UseSystemPasswordChar` (1), `ValidateText()`, `ValidatingType` (3), `WordWrap`

#### `MdiClient` (3)

mapped: → `MdiClient`

Mapped (3): every member

#### `MdiClient.ControlCollection`

out of scope: a control's own child collection class; a NativeForms control creates its `Controls` itself, so add, move and remove children through it

Out of scope (1):

- `.ctor(MdiClient)`: a control's own child collection class; a NativeForms control creates its `Controls` itself, so add, move and remove children through it

#### `MdiLayout`

mapped: → `MdiLayout`

Mapped (4): every member

#### `MeasureItemEventArgs` (3)

mapped: → `MeasureItemEventArgs`

Mapped (6): every member; used: `Index` (2), `ItemHeight` (4)

#### `MeasureItemEventHandler`

mapped: → `System.EventHandler<MeasureItemEventArgs>`

#### `Menu`

missing: no `Menu` in NativeForms; missing ones: Removed .NET Framework controls (Menu, DataGrid, StatusBar, ToolBar) (#762)

Missing (15):

- `.ctor(MenuItem[])`, `CloneMenu(Menu)`, `CreateMenuHandle()`, `FindHandle`, `FindMenuItem(int, nint)`, `FindMergePosition(int)`, `FindShortcut`, `GetContextMenu()`, `GetMainMenu()`, `IsParent` (1), `MdiListItem`, `MergeMenu(Menu)`, `ProcessCmdKey(ref Message, Keys)`
- `Handle`: NativeForms has it only on `MenuStrip`
- `Name`: NativeForms has it only on `MenuStrip`, `ToolStripMenuItem`

Rewritten (1):

- `MenuItems` (3): with `Add` or `AddRange` on a main menu, context menu or menu item: the `Items` or `DropDownItems` of its tool strip successor (#468)

Mapped (1): `Tag`

#### `Menu.MenuItemCollection`

missing: no `MenuItemCollection` in NativeForms; missing ones: Removed .NET Framework controls (Menu, DataGrid, StatusBar, ToolBar) (#762)

Missing (17):

- `.ctor(Menu)`, `Add(string, MenuItem[])`, `Clear()`, `Contains(MenuItem)`, `ContainsKey(string)`, `CopyTo(Array, int)`, `Count`, `Find(string, bool)`, `GetEnumerator()`, `IndexOf(MenuItem)`, `IndexOfKey(string)`, `IsReadOnly`, `Remove(MenuItem)`, `RemoveAt(int)`, `RemoveByKey(string)`, `this[int]` (3), `this[string]`

Rewritten (5):

- `AddRange(MenuItem[])` (17): `AddRange` on the tool strip successor's items (#468)
- `Add(string, EventHandler)`: `Add` of a new `ToolStripMenuItem` with the handler (#468)
- `Add(string)`: `Add` of a new `ToolStripMenuItem`, or of a `ToolStripSeparator` for "-" (#468)
- `Add(MenuItem)` (1): `Add` on the tool strip successor's items (#468)
- `Add(int, MenuItem)`: `Insert` on the tool strip successor's items (#468)

#### `MenuGlyph`

missing: no `MenuGlyph` in NativeForms; missing ones: Removed .NET Framework controls (Menu, DataGrid, StatusBar, ToolBar) (#762)

Missing (5): every member

#### `MenuItem` (168)

mapped: → `ToolStripMenuItem`; missing ones: Removed .NET Framework controls (Menu, DataGrid, StatusBar, ToolBar) (#762)

Missing (23):

- `BarBreak`, `Break`, `CloneMenu()`, `CloneMenu(MenuItem)`, `MenuID`, `MergeMenu()`, `MergeMenu(MenuItem)`, `Mnemonic` (1), `OnDrawItem(DrawItemEventArgs)`, `OnInitMenuPopup(EventArgs)`, `OnMeasureItem(MeasureItemEventArgs)`, `OnPopup(EventArgs)`, `OnSelect(EventArgs)`, `Parent` (1), `PerformSelect()`
- `DefaultItem`: unsupported in the mapping: Menu items have no font of their own yet (ToolStripItem.Font, #552), so the default item is not shown in bold.
- `Select`: unsupported in the mapping: Menu items raise no event when the pointer or the keyboard highlights them.
- `MergeType`: unsupported in the mapping: Menu merging waits on ToolStripItem.MergeAction (#552).
- `MergeOrder`: unsupported in the mapping: Menu merging waits on ToolStripItem.MergeIndex (#552).
- `DrawItem`, `OwnerDraw`: unsupported in the mapping: The menu draws its items in the theme; there is no owner draw.
- `MeasureItem`: unsupported in the mapping: The menu measures its items itself; there is no owner draw.
- `MdiList`: unsupported in the mapping: Waits on MDI and MenuStrip.MdiWindowListItem (#550).

Rewritten (2):

- `Index` (68): translated
- `RadioCheck`: translated: The item shows a bullet in a CheckedGroup. In InitializeComponent each run of radio items between separators is a group of its own; checking one unchecks the others, which WinForms left to the handler.

Mapped (16): `.ctor()` (69), `.ctor(MenuMerge, int, Shortcut, string, EventHandler, EventHandler, EventHandler, MenuItem[])`, `.ctor(string)`, `.ctor(string, EventHandler)`, `.ctor(string, EventHandler, Shortcut)`, `.ctor(string, MenuItem[])`, `Checked` (7), `Click` (45), `Enabled` (49), `OnClick(EventArgs)`, `PerformClick()`, `Popup`, `Shortcut` (10), `ShowShortcut`, `Text` (74), `Visible`

#### `MenuMerge`

missing: no `MenuMerge` in NativeForms; missing ones: Removed .NET Framework controls (Menu, DataGrid, StatusBar, ToolBar) (#762)

Missing (4): every member

#### `MenuStrip` (33)

mapped: → `MenuStrip`

Mapped (10): every member; used: `.ctor()` (11), `GripStyle` (1), `MdiWindowListItem` (1)

#### `MergeAction` (1)

mapped: → `MergeAction`

Mapped (5): every member; used: `Insert` (1)

#### `Message` (32)

mapped: → `Message`; missing ones: Application, input and system services (#769)

Missing (1):

- `GetLParam(Type)`

Mapped (9): `Create(nint, int, nint, nint)` (1), `Equals(Message)`, `HWnd` (3), `LParam` (11), `Msg` (58), `Result` (11), `WParam` (13), `op_Equality(Message, Message)`, `op_Inequality(Message, Message)`

#### `MessageBox` (163)

mapped: → `MessageBox`; missing ones: Application, input and system services (#769)

Missing (7):

- `Show(IWin32Window, string, string, MessageBoxButtons, MessageBoxIcon, MessageBoxDefaultButton, MessageBoxOptions, string)`, `Show(IWin32Window, string, string, MessageBoxButtons, MessageBoxIcon, MessageBoxDefaultButton, MessageBoxOptions, string, HelpNavigator)`, `Show(IWin32Window, string, string, MessageBoxButtons, MessageBoxIcon, MessageBoxDefaultButton, MessageBoxOptions, string, HelpNavigator, object)` (1), `Show(IWin32Window, string, string, MessageBoxButtons, MessageBoxIcon, MessageBoxDefaultButton, MessageBoxOptions, string, string)`, `Show(string, string, MessageBoxButtons, MessageBoxIcon, MessageBoxDefaultButton, MessageBoxOptions, string, HelpNavigator)`, `Show(string, string, MessageBoxButtons, MessageBoxIcon, MessageBoxDefaultButton, MessageBoxOptions, string, HelpNavigator, object)`, `Show(string, string, MessageBoxButtons, MessageBoxIcon, MessageBoxDefaultButton, MessageBoxOptions, string, string)`: NativeForms has it with other parameters

Mapped (14): `Show(IWin32Window, string)` (1), `Show(IWin32Window, string, string)` (18), `Show(IWin32Window, string, string, MessageBoxButtons)`, `Show(IWin32Window, string, string, MessageBoxButtons, MessageBoxIcon)` (18), `Show(IWin32Window, string, string, MessageBoxButtons, MessageBoxIcon, MessageBoxDefaultButton)` (2), `Show(IWin32Window, string, string, MessageBoxButtons, MessageBoxIcon, MessageBoxDefaultButton, MessageBoxOptions)` (1), `Show(string)` (35), `Show(string, string)` (3), `Show(string, string, MessageBoxButtons)` (5), `Show(string, string, MessageBoxButtons, MessageBoxIcon)` (47), `Show(string, string, MessageBoxButtons, MessageBoxIcon, MessageBoxDefaultButton)`, `Show(string, string, MessageBoxButtons, MessageBoxIcon, MessageBoxDefaultButton, MessageBoxOptions)` (1), `Show(string, string, MessageBoxButtons, MessageBoxIcon, MessageBoxDefaultButton, MessageBoxOptions, bool)`, `Show(string, string, MessageBoxButtons, MessageBoxIcon, MessageBoxDefaultButton, MessageBoxOptions, string)`

#### `MessageBoxButtons` (93)

mapped: → `MessageBoxButtons`; missing ones: Application, input and system services (#769)

Missing (1):

- `CancelTryContinue`

Mapped (6): `AbortRetryIgnore`, `OK` (69), `OKCancel` (1), `RetryCancel` (2), `YesNo` (12), `YesNoCancel` (6)

#### `MessageBoxDefaultButton` (4)

mapped: → `MessageBoxDefaultButton`

Mapped (4): every member; used: `Button1` (1), `Button2` (2)

#### `MessageBoxIcon` (84)

mapped: → `MessageBoxIcon`; missing ones: Application, input and system services (#769)

Missing (4):

- `Asterisk`, `Exclamation` (12), `Hand`, `Stop`

Mapped (5): `Error` (38), `Information` (17), `None`, `Question`, `Warning` (15)

#### `MessageBoxOptions` (6)

mapped: → `MessageBoxOptions`

Mapped (4): every member; used: `DefaultDesktopOnly` (1), `RightAlign` (1), `RtlReading` (1), `ServiceNotification` (1)

#### `MethodInvoker` (7)

mapped: → `System.Action`

#### `MonthCalendar` (2)

mapped: → `MonthCalendar`; missing ones: Remaining controls and types (#771)

Missing (7):

- `GetDisplayRange(bool)`, `HitTest(Point)`, `HitTest(int, int)`, `ImeModeChanged`, `SetCalendarDimensions(int, int)`, `SingleMonthSize`, `TodayDateSet`

Rewritten (2):

- `ImeMode`: dropped: The platform's input method handles text entry; NativeForms has no per-control IME mode.
- `SetDate(DateTime)`: translated

Mapped (49): `.ctor()` (1), `AddAnnuallyBoldedDate(DateTime)`, `AddBoldedDate(DateTime)` (1), `AddMonthlyBoldedDate(DateTime)`, `AnnuallyBoldedDates` (1), `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `BoldedDates` (2), `CalendarDimensions`, `Click`, `DateChanged`, `DateSelected` (1), `DoubleClick`, `FirstDayOfWeek` (2), `MaxDate` (3), `MaxSelectionCount`, `MinDate` (3), `MonthlyBoldedDates` (1), `MouseClick`, `MouseDoubleClick`, `OnDateChanged(DateRangeEventArgs)`, `OnDateSelected(DateRangeEventArgs)`, `OnRightToLeftLayoutChanged(EventArgs)`, `Padding`, `PaddingChanged`, `Paint`, `RemoveAllAnnuallyBoldedDates()`, `RemoveAllBoldedDates()`, `RemoveAllMonthlyBoldedDates()`, `RemoveAnnuallyBoldedDate(DateTime)`, `RemoveBoldedDate(DateTime)` (1), `RemoveMonthlyBoldedDate(DateTime)`, `RightToLeftLayout`, `RightToLeftLayoutChanged`, `ScrollChange`, `SelectionEnd`, `SelectionRange`, `SelectionStart`, `SetSelectionRange(DateTime, DateTime)`, `ShowToday` (2), `ShowTodayCircle`, `ShowWeekNumbers` (2), `Size`, `TextChanged`, `TitleBackColor`, `TitleForeColor`, `TodayDate`, `TrailingForeColor`, `UpdateBoldedDates()` (1)

#### `MonthCalendar.HitArea`

missing: no `MonthCalendar.HitArea` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (13): every member

#### `MonthCalendar.HitTestInfo`

missing: no `MonthCalendar.HitTestInfo` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (3): every member

#### `MouseButtons` (74)

mapped: → `MouseButtons`

Mapped (6): every member; used: `Left` (53), `Middle` (7), `None` (3), `Right` (8)

#### `MouseEventArgs` (156)

mapped: → `MouseEventArgs`

Mapped (7): every member; used: `.ctor(MouseButtons, int, int, int, int)` (3), `Button` (62), `Clicks` (2), `Delta` (9), `Location` (93), `X` (42), `Y` (46)

#### `MouseEventHandler` (36)

mapped: → `System.EventHandler<MouseEventArgs>`

#### `NativeWindow` (4)

out of scope: Win32 window subclassing; a NativeForms control has no window procedure of its own to replace

Out of scope (13):

- `.ctor()` (1), `AssignHandle(nint)` (3), `CreateHandle(CreateParams)`, `DefWndProc(ref Message)`, `DestroyHandle()`, `FromHandle(nint)`, `Handle`, `OnHandleChange()`, `OnThreadException(Exception)`, `ReleaseHandle()` (4), `WmDpiChangedAfterParent(ref Message)`, `WmDpiChangedBeforeParent(ref Message)`, `WndProc(ref Message)` (4): Win32 window subclassing; a NativeForms control has no window procedure of its own to replace

#### `NavigateEventArgs`

missing: no `NavigateEventArgs` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (2): every member

#### `NavigateEventHandler`

missing: no `System.EventHandler<NavigateEventArgs>` in NativeForms; missing ones: Remaining controls and types (#771)

#### `NodeLabelEditEventArgs`

mapped: → `NodeLabelEditEventArgs`

Mapped (5): every member

#### `NodeLabelEditEventHandler`

mapped: → `System.EventHandler<NodeLabelEditEventArgs>`

#### `NotifyIcon` (4)

mapped: → `NotifyIcon`

Rewritten (3):

- `.ctor(IContainer)`: in `InitializeComponent`: created, then added to the form's component container
- `MouseClick`, `MouseDoubleClick`: translated: Raised for the primary button only; the position is 0, 0, as in WinForms.

Mapped (19): `.ctor()` (2), `BalloonTipClicked`, `BalloonTipClosed`, `BalloonTipIcon`, `BalloonTipShown`, `BalloonTipText`, `BalloonTipTitle`, `Click`, `ContextMenuStrip` (2), `DoubleClick` (2), `Icon` (2), `MouseDown`, `MouseMove`, `MouseUp`, `ShowBalloonTip(int)`, `ShowBalloonTip(int, string, string, ToolTipIcon)` (1), `Tag`, `Text` (3), `Visible` (4)

#### `NumericUpDown` (128)

mapped: → `NumericUpDown`; missing ones: Remaining controls and types (#771)

Missing (3):

- `BeginInit()`, `EndInit()`, `ParseEditText()`

Mapped (14): `.ctor()` (64), `Accelerations`, `DecimalPlaces`, `Hexadecimal`, `Increment` (22), `Maximum` (53), `Minimum` (32), `OnValueChanged(EventArgs)`, `Padding`, `PaddingChanged`, `TextChanged`, `ThousandsSeparator`, `Value` (182), `ValueChanged` (53)

#### `NumericUpDownAcceleration`

mapped: → `NumericUpDownAcceleration`

Mapped (3): every member

#### `NumericUpDownAccelerationCollection`

mapped: → `NumericUpDownAccelerationCollection`

Mapped (10): every member

#### `OSFeature`

missing: no `OSFeature` in NativeForms; missing ones: Application, input and system services (#769)

Missing (5): every member

#### `OpacityConverter`

missing: no `OpacityConverter` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (1): every member

#### `OpenFileDialog` (50)

mapped: → `OpenFileDialog`; missing ones: Application, input and system services (#769)

Missing (3):

- `OpenFile()` (1), `SafeFileName`, `SafeFileNames`

Mapped (6): `.ctor()` (21), `Multiselect` (6), `ReadOnlyChecked` (2), `SelectReadOnly`, `ShowPreview`, `ShowReadOnly` (2)

#### `Orientation` (6)

mapped: → `Orientation`

Mapped (2): every member; used: `Horizontal` (5), `Vertical` (1)

#### `OwnerDrawPropertyBag`

missing: no `OwnerDrawPropertyBag` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (5):

- `BackColor`, `Copy(OwnerDrawPropertyBag)`, `Font`, `ForeColor`, `IsEmpty()`

Out of scope (1):

- `.ctor(SerializationInfo, StreamingContext)`: binary serialization, obsolete in .NET (SYSLIB0051)

#### `Padding` (405)

mapped: → `Padding`

Mapped (18): every member; used: `.ctor(int)` (141), `.ctor(int, int, int, int)` (251), `All` (4), `Bottom` (13), `Empty` (3), `Horizontal` (6), `Left` (38), `Right` (20), `Top` (19), `Vertical` (2), `op_Inequality(Padding, Padding)` (1)

#### `PaddingConverter`

missing: no `PaddingConverter` in NativeForms; missing ones: Control, form and layout members (#770)

Missing (1): every member

#### `PageSetupDialog`

mapped: → `PageSetupDialog`

Mapped (12): every member

#### `PaintEventArgs` (111)

mapped: → `PaintEventArgs`

Out of scope (1):

- `Dispose(bool)`: the disposer a derived arguments class overrides; NativeForms' PaintEventArgs is sealed and borrows its graphics, so `Dispose()` is all there is

Mapped (4): `.ctor(Graphics, Rectangle)` (1), `ClipRectangle` (28), `Dispose()`, `Graphics` (209)

#### `PaintEventHandler` (14)

mapped: → `System.EventHandler<PaintEventArgs>`

#### `Panel` (363)

mapped: → `Panel`

Mapped (9): every member; used: `.ctor()` (177), `AutoSizeMode` (2), `BorderStyle` (7), `TabStop` (1)

#### `PictureBox` (66)

mapped: → `PictureBox`; missing ones: Remaining controls and types (#771)

Missing (1):

- `ImeModeChanged`

Rewritten (1):

- `ImeMode`: dropped: The platform's input method handles text entry; NativeForms has no per-control IME mode.

Mapped (34): `.ctor()` (24), `BorderStyle` (7), `CancelAsync()` (1), `CausesValidation`, `CausesValidationChanged`, `Enter`, `ErrorImage` (1), `FontChanged`, `ForeColorChanged`, `Image` (75), `ImageLocation`, `InitialImage` (5), `KeyDown`, `KeyPress`, `KeyUp`, `Leave`, `Load()`, `Load(string)`, `LoadAsync()`, `LoadAsync(string)` (1), `LoadCompleted` (1), `LoadProgressChanged` (1), `OnLoadCompleted(AsyncCompletedEventArgs)`, `OnLoadProgressChanged(ProgressChangedEventArgs)`, `OnSizeModeChanged(EventArgs)`, `RightToLeftChanged`, `SizeMode` (10), `SizeModeChanged`, `TabIndex` (23), `TabIndexChanged`, `TabStop` (26), `TabStopChanged`, `TextChanged`, `WaitOnLoad` (1)

#### `PictureBoxSizeMode` (10)

mapped: → `PictureBoxSizeMode`

Mapped (5): every member; used: `AutoSize` (8), `StretchImage` (1), `Zoom` (1)

#### `PopupEventArgs` (1)

mapped: → `PopupEventArgs`; missing ones: Remaining controls and types (#771)

Missing (3):

- `.ctor(IWin32Window, Control, bool, Size)`, `AssociatedWindow`, `IsBalloon`

Mapped (2): `AssociatedControl`, `ToolTipSize` (1)

#### `PopupEventHandler`

mapped: → `System.EventHandler<PopupEventArgs>`

#### `PowerLineStatus`

missing: no `PowerLineStatus` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (3): every member

#### `PowerState`

missing: no `PowerState` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (2): every member

#### `PowerStatus`

missing: no `PowerStatus` in NativeForms; missing ones: Application, input and system services (#769)

Missing (5): every member

#### `PreProcessControlState`

missing: no `PreProcessControlState` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (3): every member

#### `PreviewKeyDownEventArgs` (1)

mapped: → `PreviewKeyDownEventArgs`; missing ones: Application, input and system services (#769)

Missing (1):

- `KeyValue`

Mapped (8): `.ctor(Keys)`, `Alt`, `Control`, `IsInputKey` (1), `KeyCode` (1), `KeyData`, `Modifiers`, `Shift`

#### `PreviewKeyDownEventHandler` (1)

mapped: → `System.EventHandler<PreviewKeyDownEventArgs>`

#### `PrintControllerWithStatusDialog`

missing: no `PrintControllerWithStatusDialog` in NativeForms; missing ones: Printing (#767)

Missing (2): every member

#### `PrintDialog` (6)

mapped: → `PrintDialog`

Mapped (11): every member; used: `.ctor()` (3), `Document` (3), `UseEXDialog` (1)

#### `PrintPreviewControl`

mapped: → `PrintPreviewControl`

Rewritten (1):

- `UseAntiAlias`: dropped: The preview always draws pages anti-aliased, as every backend draws text and curves; there is no aliased mode to choose.

Mapped (12): `.ctor()`, `AutoZoom`, `Columns`, `Document`, `InvalidatePreview()`, `OnStartPageChanged(EventArgs)`, `Rows`, `StartPage`, `StartPageChanged`, `TabStop`, `TextChanged`, `Zoom`

#### `PrintPreviewDialog` (2)

mapped: → `PrintPreviewDialog`; missing ones: Printing (#767)

Missing (1):

- `ImeModeChanged`

Rewritten (3):

- `ImeMode`: dropped: The platform's input method handles text entry; NativeForms has no per-control IME mode.
- `UseAntiAlias`: dropped: The preview always draws pages anti-aliased, as every backend draws text and curves; there is no aliased mode to choose.
- `AutoScale`: translated: The .NET 1.x scaling switch: false turns scaling off (AutoScaleMode.None).

Mapped (62): `.ctor()` (1), `AcceptButton`, `AccessibleDescription`, `AccessibleName`, `AccessibleRole`, `AutoScrollMargin` (1), `AutoScrollMinSize` (1), `AutoSizeChanged`, `AutoValidateChanged`, `BackColorChanged`, `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `CancelButton`, `CausesValidation`, `CausesValidationChanged`, `ContextMenuStripChanged`, `ControlBox`, `CursorChanged`, `DataBindings`, `DockChanged`, `DockPadding`, `Document` (2), `Enabled` (1), `EnabledChanged`, `FontChanged`, `ForeColorChanged`, `FormBorderStyle`, `HelpButton`, `Icon` (1), `IsMdiContainer`, `KeyPreview`, `Location`, `LocationChanged`, `Margin`, `MarginChanged`, `MaximizeBox`, `MaximumSize`, `MaximumSizeChanged`, `MinimizeBox`, `MinimumSize`, `MinimumSizeChanged`, `Opacity`, `Padding`, `PaddingChanged`, `PrintPreviewControl`, `RightToLeftChanged`, `RightToLeftLayoutChanged`, `ShowInTaskbar`, `Size`, `SizeChanged`, `SizeGripStyle`, `StartPosition`, `TabStop`, `TabStopChanged`, `Tag`, `TextChanged`, `TopMost`, `TransparencyKey`, `UseWaitCursor`, `Visible` (1), `VisibleChanged`, `WindowState`

#### `ProfessionalColorTable` (1)

mapped: → `ProfessionalColorTable`

Mapped (59): every member; used: `ButtonCheckedGradientBegin` (2), `ButtonCheckedGradientEnd` (2), `ButtonCheckedGradientMiddle` (2), `ButtonPressedBorder` (2), `ButtonPressedGradientBegin` (2), `ButtonPressedGradientEnd` (2), `ButtonPressedGradientMiddle` (2), `ButtonSelectedBorder` (2), `ButtonSelectedGradientBegin` (2), `ButtonSelectedGradientEnd` (2), `ButtonSelectedGradientMiddle` (2), `CheckBackground` (1), `CheckPressedBackground` (1), `CheckSelectedBackground` (1), `GripDark` (1), `GripLight` (1), `ImageMarginGradientBegin` (1), `ImageMarginGradientEnd` (1), `ImageMarginGradientMiddle` (1), `MenuBorder` (1), `MenuItemBorder` (2), `MenuItemPressedGradientBegin` (1), `MenuItemPressedGradientEnd` (1), `MenuItemPressedGradientMiddle` (1), `MenuItemSelected` (2), `MenuItemSelectedGradientBegin` (2), `MenuItemSelectedGradientEnd` (2), `MenuStripGradientBegin` (1), `MenuStripGradientEnd` (1), `OverflowButtonGradientBegin` (1), `OverflowButtonGradientEnd` (1), `OverflowButtonGradientMiddle` (1), `SeparatorDark` (1), `SeparatorLight` (1), `StatusStripGradientBegin` (1), `StatusStripGradientEnd` (1), `ToolStripBorder` (1), `ToolStripContentPanelGradientBegin` (1), `ToolStripContentPanelGradientEnd` (1), `ToolStripDropDownBackground` (1), `ToolStripGradientBegin` (1), `ToolStripGradientEnd` (1), `ToolStripGradientMiddle` (1), `ToolStripPanelGradientBegin` (1), `ToolStripPanelGradientEnd` (1)

#### `ProfessionalColors`

mapped: → `ProfessionalColors`

Mapped (57): every member

#### `ProgressBar` (11)

mapped: → `ProgressBar`; missing ones: Remaining controls and types (#771)

Missing (2):

- `ImeModeChanged`, `Increment(int)`

Rewritten (1):

- `ImeMode`: dropped: The platform's input method handles text entry; NativeForms has no per-control IME mode.

Mapped (29): `.ctor()` (5), `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `CausesValidation`, `CausesValidationChanged`, `DoubleClick`, `Enter`, `FontChanged`, `KeyDown`, `KeyPress`, `KeyUp`, `Leave`, `MarqueeAnimationSpeed`, `Maximum` (3), `Minimum`, `MouseDoubleClick`, `OnRightToLeftLayoutChanged(EventArgs)`, `Padding`, `PaddingChanged`, `Paint`, `PerformStep()`, `RightToLeftLayout`, `RightToLeftLayoutChanged`, `Step`, `Style` (1), `TabStop`, `TabStopChanged`, `TextChanged`, `Value` (22)

#### `ProgressBarRenderer`

missing: no `ProgressBarRenderer` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (7): every member

#### `ProgressBarStyle` (1)

mapped: → `ProgressBarStyle`

Mapped (3): every member; used: `Marquee` (1)

#### `PropertyGrid` (14)

mapped: → `PropertyGrid`; missing ones: Remaining controls and types (#771)

Missing (20):

- `BrowsableAttributes`, `CanShowCommands`, `ContextMenuDefaultLocation`, `CreatePropertyTab(Type)`, `DefaultTabType`, `DrawFlatToolbar`, `OnComComponentNameChanged(ComponentRenameEventArgs)`, `OnNotifyPropertyValueUIItemsChanged(object, EventArgs)`, `OnPropertyTabChanged(PropertyTabChangedEventArgs)`, `OnSelectedGridItemChanged(SelectedGridItemChangedEventArgs)`, `PropertyTabs`, `RefreshTabs(PropertyTabScope)`, `ResetSelectedProperty()`, `SelectedGridItem`, `SelectedTab`, `ShowEventsButton(bool)`, `ShowPropertyPageImage`, `SortByCategoryImage`, `SortByPropertyImage`, `ToolStripRenderer`

Rewritten (2):

- `PropertyTabChanged`: dropped: A NativeForms grid has the one Properties tab, so no tab change can happen; WinForms adds other tabs only through PropertyTabs, which does not carry over.
- `UseCompatibleTextRendering`: dropped: NativeForms has one text renderer; there is no GDI+ compatibility mode to choose.

Mapped (52): `.ctor()` (7), `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `CanShowVisualStyleGlyphs`, `CategoryForeColor`, `CategorySplitterColor`, `CollapseAllGridItems()`, `CommandsActiveLinkColor`, `CommandsBackColor`, `CommandsBorderColor` (3), `CommandsDisabledLinkColor`, `CommandsForeColor`, `CommandsLinkColor`, `CommandsVisible`, `CommandsVisibleIfAvailable`, `Controls` (3), `DisabledItemForeColor`, `ExpandAllGridItems()`, `ForeColorChanged`, `HelpBackColor`, `HelpBorderColor`, `HelpForeColor`, `HelpVisible`, `KeyDown`, `KeyPress`, `KeyUp`, `LargeButtons`, `LineColor` (1), `MouseDown`, `MouseEnter`, `MouseLeave`, `MouseMove`, `MouseUp`, `OnPropertySortChanged(EventArgs)`, `OnPropertyValueChanged(PropertyValueChangedEventArgs)`, `OnSelectedObjectsChanged(EventArgs)`, `Padding`, `PaddingChanged`, `PropertySort` (1), `PropertySortChanged`, `PropertyValueChanged`, `SelectedGridItemChanged`, `SelectedItemWithFocusBackColor`, `SelectedItemWithFocusForeColor`, `SelectedObject` (19), `SelectedObjects`, `SelectedObjectsChanged` (2), `TextChanged`, `ToolbarVisible`, `ViewBackColor`, `ViewBorderColor`, `ViewForeColor`

#### `PropertyGrid.PropertyTabCollection`

missing: no `PropertyGrid.PropertyTabCollection` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (7): every member

#### `PropertyManager`

mapped: → `PropertyManager`; missing ones: Data binding (#716)

Missing (1):

- `.ctor()`

#### `PropertySort` (1)

mapped: → `PropertySort`

Mapped (4): every member; used: `Categorized` (1)

#### `PropertyTabChangedEventArgs`

mapped: → `System.EventArgs`; missing ones: Remaining controls and types (#771)

Missing (3):

- `NewTab`, `OldTab`
- `.ctor(PropertyTab, PropertyTab)`: NativeForms' constructors take other arguments

#### `PropertyTabChangedEventHandler`

mapped: → `System.EventHandler<System.EventArgs>`

#### `PropertyValueChangedEventArgs` (1)

mapped: → `PropertyValueChangedEventArgs`; missing ones: Remaining controls and types (#771)

Missing (2):

- `ChangedItem`
- `.ctor(GridItem, object)`: NativeForms' constructors take other arguments

Mapped (1): `OldValue`

#### `PropertyValueChangedEventHandler`

mapped: → `System.EventHandler<PropertyValueChangedEventArgs>`

#### `QueryAccessibilityHelpEventArgs`

mapped: → `QueryAccessibilityHelpEventArgs`

Mapped (5): every member

#### `QueryAccessibilityHelpEventHandler` (1)

mapped: → `System.EventHandler<QueryAccessibilityHelpEventArgs>`

#### `QueryContinueDragEventArgs`

mapped: → `QueryContinueDragEventArgs`

Mapped (4): every member

#### `QueryContinueDragEventHandler` (1)

mapped: → `System.EventHandler<QueryContinueDragEventArgs>`

#### `QuestionEventArgs` (2)

mapped: → `QuestionEventArgs`

Mapped (3): every member; used: `Response` (1)

#### `QuestionEventHandler`

mapped: → `System.EventHandler<QuestionEventArgs>`

#### `RadioButton` (94)

mapped: → `RadioButton`

Mapped (12): every member; used: `.ctor()` (47), `Appearance` (3), `CheckAlign` (8), `Checked` (82), `CheckedChanged` (30), `TabStop` (34)

#### `RadioButton.RadioButtonAccessibleObject`

missing: no `RadioButton.RadioButtonAccessibleObject` in NativeForms; missing ones: Accessibility objects (#269)

Missing (1): every member

#### `RadioButtonRenderer`

missing: no `RadioButtonRenderer` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (9): every member

#### `RelatedImageListAttribute`

missing: no `RelatedImageListAttribute` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (2): every member

#### `RetrieveVirtualItemEventArgs`

mapped: → `RetrieveVirtualItemEventArgs`

Mapped (3): every member; used: `Item` (3), `ItemIndex` (3)

#### `RetrieveVirtualItemEventHandler`

mapped: → `System.EventHandler<RetrieveVirtualItemEventArgs>`

#### `RichTextBox` (36)

mapped: → `RichTextBox`; missing ones: Text editing (TextBoxBase, RichTextBox, MaskedTextBox, IME) (#766)

Missing (30):

- `CanPaste(DataFormats.Format)`, `CanRedo`, `CreateRichEditOleCallback()`, `DrawToBitmap(Bitmap, Rectangle)`, `Find(char[])`, `Find(char[], int)`, `Find(char[], int, int)`, `Find(string)` (1), `Find(string, RichTextBoxFinds)`, `Find(string, int, RichTextBoxFinds)`, `Find(string, int, int, RichTextBoxFinds)`, `LoadFile(Stream, RichTextBoxStreamType)` (2), `LoadFile(string)`, `LoadFile(string, RichTextBoxStreamType)` (2), `OnImeChange(EventArgs)`, `Redo()`, `RedoActionName`, `RichTextShortcutsEnabled`, `SaveFile(Stream, RichTextBoxStreamType)`, `SaveFile(string)`, `SaveFile(string, RichTextBoxStreamType)` (4), `SelectionBackColor`, `SelectionCharOffset`, `SelectionFont` (2), `SelectionHangingIndent`, `SelectionIndent` (3), `SelectionRightIndent`, `SelectionTabs`, `SelectionType`, `UndoActionName`

Rewritten (1):

- `ImeChange`: dropped: Raised only by Rich Edit 1.0 for an IME change; the Rich Edit control NativeForms hosts never sends it, so a handler would never run.

Mapped (37): `.ctor()` (12), `AutoWordSelection`, `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `BulletIndent`, `ContentsResized`, `DetectUrls` (2), `DragDrop` (2), `DragEnter` (2), `DragLeave`, `DragOver` (1), `EnableAutoDragDrop` (1), `GiveFeedback`, `HScroll`, `LanguageOption`, `LinkClicked` (2), `OnContentsResized(ContentsResizedEventArgs)`, `OnHScroll(EventArgs)`, `OnLinkClicked(LinkClickedEventArgs)`, `OnProtected(EventArgs)`, `OnSelectionChanged(EventArgs)` (2), `OnVScroll(EventArgs)` (2), `Paste(DataFormats.Format)`, `Protected`, `QueryContinueDrag`, `RightMargin`, `Rtf` (7), `ScrollBars` (1), `SelectedRtf` (19), `SelectionAlignment`, `SelectionBullet`, `SelectionChanged` (1), `SelectionColor`, `SelectionProtected`, `ShowSelectionMargin`, `VScroll` (1), `ZoomFactor` (12)

#### `RichTextBoxFinds`

missing: no `RichTextBoxFinds` in NativeForms; missing ones: Text editing (TextBoxBase, RichTextBox, MaskedTextBox, IME) (#766)

Missing (5): every member

#### `RichTextBoxLanguageOptions`

mapped: → `RichTextBoxLanguageOptions`

Mapped (7): every member

#### `RichTextBoxScrollBars` (1)

mapped: → `RichTextBoxScrollBars`

Mapped (7): every member; used: `Vertical` (1)

#### `RichTextBoxSelectionAttribute`

missing: no `RichTextBoxSelectionAttribute` in NativeForms; missing ones: Text editing (TextBoxBase, RichTextBox, MaskedTextBox, IME) (#766)

Missing (3): every member

#### `RichTextBoxSelectionTypes`

missing: no `RichTextBoxSelectionTypes` in NativeForms; missing ones: Text editing (TextBoxBase, RichTextBox, MaskedTextBox, IME) (#766)

Missing (5): every member

#### `RichTextBoxStreamType` (16)

missing: no `RichTextBoxStreamType` in NativeForms; missing ones: Text editing (TextBoxBase, RichTextBox, MaskedTextBox, IME) (#766)

Missing (5): every member; used: `PlainText` (3), `RichNoOleObjs` (1), `RichText` (10)

#### `RichTextBoxWordPunctuations`

missing: no `RichTextBoxWordPunctuations` in NativeForms; missing ones: Text editing (TextBoxBase, RichTextBox, MaskedTextBox, IME) (#766)

Missing (4): every member

#### `RightToLeft` (227)

mapped: → `RightToLeft`

Mapped (3): every member; used: `Inherit` (2), `No` (178), `Yes` (47)

#### `RowStyle` (23)

mapped: → `RowStyle`

Mapped (4): every member; used: `.ctor(SizeType)` (4), `.ctor(SizeType, float)` (19), `Height` (3)

#### `SaveFileDialog` (55)

mapped: → `SaveFileDialog`; missing ones: Application, input and system services (#769)

Missing (1):

- `OpenFile()` (1)

Mapped (5): `.ctor()` (25), `CheckWriteAccess`, `CreatePrompt` (2), `ExpandedMode`, `OverwritePrompt` (2)

#### `Screen` (16)

mapped: → `Screen`

Mapped (17): every member; used: `AllScreens` (3), `Bounds` (5), `FromControl(Control)` (2), `GetWorkingArea(Point)` (4), `PrimaryScreen` (3), `WorkingArea` (4)

#### `ScreenCaptureMode`

mapped: → `ScreenCaptureMode`

Mapped (3): every member

#### `ScreenOrientation`

missing: no `ScreenOrientation` in NativeForms; missing ones: Application, input and system services (#769)

Missing (4): every member

#### `ScrollBar` (1)

mapped: → `ScrollBar`; missing ones: Control, form and layout members (#770)

Missing (4):

- `ImeModeChanged`, `ScaleScrollBarForDpiChange`, `UpdateScrollInfo()`
- `.ctor()`: NativeForms' constructors are protected

Rewritten (1):

- `ImeMode`: dropped: The platform's input method handles text entry; NativeForms has no per-control IME mode.

Mapped (25): `AutoSizeChanged`, `BackColorChanged`, `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `Click`, `DoubleClick`, `FontChanged`, `ForeColorChanged`, `LargeChange` (3), `Maximum` (5), `Minimum` (2), `MouseClick`, `MouseDoubleClick`, `MouseDown`, `MouseMove`, `MouseUp`, `OnScroll(ScrollEventArgs)`, `OnValueChanged(EventArgs)`, `Paint`, `Scroll` (4), `SmallChange` (1), `TabStop` (1), `TextChanged`, `Value` (8), `ValueChanged` (1)

#### `ScrollBarRenderer`

missing: no `ScrollBarRenderer` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (13): every member

#### `ScrollBars` (11)

mapped: → `ScrollBars`

Mapped (4): every member; used: `Both` (3), `None` (1), `Vertical` (7)

#### `ScrollButton`

missing: no `ScrollButton` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (6): every member

#### `ScrollEventArgs` (20)

mapped: → `ScrollEventArgs`

Mapped (8): every member; used: `.ctor(ScrollEventType, int, ScrollOrientation)` (1), `.ctor(ScrollEventType, int, int, ScrollOrientation)` (5), `NewValue` (2), `ScrollOrientation` (2), `Type` (2)

#### `ScrollEventHandler` (10)

mapped: → `System.EventHandler<ScrollEventArgs>`

#### `ScrollEventType` (12)

mapped: → `ScrollEventType`

Mapped (9): every member; used: `SmallDecrement` (3), `SmallIncrement` (3), `ThumbPosition` (4), `ThumbTrack` (1)

#### `ScrollOrientation` (15)

mapped: → `ScrollOrientation`

Mapped (2): every member; used: `HorizontalScroll` (6), `VerticalScroll` (7)

#### `ScrollProperties`

mapped: → `ScrollProperties`; missing ones: Control, form and layout members (#770)

Missing (1):

- `.ctor(ScrollableControl)`: NativeForms' constructors are protected

Mapped (8): `Enabled`, `LargeChange` (1), `Maximum` (13), `Minimum` (4), `ParentControl`, `SmallChange` (3), `Value` (81), `Visible` (13)

#### `ScrollableControl`

missing: no `ScrollableControl` in NativeForms; missing ones: Control, form and layout members (#770)

Missing (15):

- `AdjustFormScrollbars(bool)`, `GetScrollState(int)`, `ScrollStateAutoScrolling`, `ScrollStateFullDrag`, `ScrollStateHScrollVisible`, `ScrollStateUserHasScrolled`, `ScrollStateVScrollVisible`, `SetScrollState(int, bool)`
- `.ctor()`: NativeForms has it only on `BindingNavigator`, `ContextMenuStrip`, `DomainUpDown`, `FlowLayoutPanel` and 14 more
- `AutoScrollPosition`, `DockPadding`, `HorizontalScroll`, `ScrollControlIntoView(Control)`, `SetAutoScrollMargin(int, int)`, `VerticalScroll`: NativeForms has it only on `FlowLayoutPanel`, `Form`, `Panel`, `PrintPreviewDialog` and 4 more

Mapped (9): `AutoScroll` (20), `AutoScrollMargin`, `AutoScrollMinSize` (10), `HScroll`, `OnScroll(ScrollEventArgs)` (8), `Scroll` (5), `ScrollToControl(Control)`, `SetDisplayRectLocation(int, int)`, `VScroll`

#### `ScrollableControl.DockPaddingEdges`

mapped: → `DockPaddingEdges`

Mapped (5): every member; used: `All` (3), `Bottom` (6), `Left` (9), `Right` (6), `Top` (9)

#### `ScrollableControl.DockPaddingEdgesConverter`

missing: no `DockPaddingEdgesConverter` in NativeForms; missing ones: Control, form and layout members (#770)

Missing (1): every member

#### `SearchDirectionHint`

mapped: → `SearchDirectionHint`

Mapped (4): every member

#### `SearchForVirtualItemEventArgs`

mapped: → `SearchForVirtualItemEventArgs`

Mapped (9): every member

#### `SearchForVirtualItemEventHandler`

mapped: → `System.EventHandler<SearchForVirtualItemEventArgs>`

#### `SecurityIDType`

missing: no `SecurityIDType` in NativeForms; missing ones: Application, input and system services (#769)

Missing (9): every member

#### `SelectedGridItemChangedEventArgs`

mapped: → `SelectedRowChangedEventArgs`

Mapped (3): every member

#### `SelectedGridItemChangedEventHandler`

mapped: → `System.EventHandler<SelectedRowChangedEventArgs>`

#### `SelectionMode` (1)

mapped: → `SelectionMode`

Mapped (4): every member; used: `MultiSimple` (1)

#### `SelectionRange`

mapped: → `SelectionRange`

Mapped (5): every member

#### `SelectionRangeConverter`

missing: no `SelectionRangeConverter` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (1): every member

#### `SendKeys` (1)

mapped: → `SendKeys`

Mapped (3): every member; used: `Send(string)` (1)

#### `Shortcut` (10)

rewritten: converted to `Keys` where a menu item takes it (#468)

Rewritten (154):

- `Alt0`, `Alt1`, `Alt2`, `Alt3`, `Alt4`, `Alt5`, `Alt6`, `Alt7`, `Alt8`, `Alt9`, `AltBksp`, `AltDownArrow`, `AltF1`, `AltF10`, `AltF11`, `AltF12`, `AltF2`, `AltF3`, `AltF4`, `AltF5`, `AltF6`, `AltF7`, `AltF8`, `AltF9`, `AltLeftArrow`, `AltRightArrow`, `AltUpArrow`, `Ctrl0`, `Ctrl1`, `Ctrl2`, `Ctrl3`, `Ctrl4`, `Ctrl5`, `Ctrl6`, `Ctrl7`, `Ctrl8`, `Ctrl9`, `CtrlA` (1), `CtrlB`, `CtrlC`, `CtrlD`, `CtrlDel`, `CtrlE`, `CtrlF`, `CtrlF1`, `CtrlF10`, `CtrlF11`, `CtrlF12`, `CtrlF2`, `CtrlF3`, `CtrlF4`, `CtrlF5`, `CtrlF6`, `CtrlF7`, `CtrlF8`, `CtrlF9`, `CtrlG`, `CtrlH`, `CtrlI`, `CtrlIns`, `CtrlJ`, `CtrlK`, `CtrlL`, `CtrlM`, `CtrlN` (2), `CtrlO` (1), `CtrlP` (1), `CtrlQ`, `CtrlR`, `CtrlS` (2), `CtrlShift0`, `CtrlShift1`, `CtrlShift2`, `CtrlShift3`, `CtrlShift4`, `CtrlShift5`, `CtrlShift6`, `CtrlShift7`, `CtrlShift8`, `CtrlShift9`, `CtrlShiftA`, `CtrlShiftB`, `CtrlShiftC`, `CtrlShiftD`, `CtrlShiftE`, `CtrlShiftF`, `CtrlShiftF1`, `CtrlShiftF10`, `CtrlShiftF11`, `CtrlShiftF12`, `CtrlShiftF2`, `CtrlShiftF3`, `CtrlShiftF4`, `CtrlShiftF5`, `CtrlShiftF6`, `CtrlShiftF7`, `CtrlShiftF8`, `CtrlShiftF9`, `CtrlShiftG`, `CtrlShiftH`, `CtrlShiftI`, `CtrlShiftJ`, `CtrlShiftK`, `CtrlShiftL`, `CtrlShiftM`, `CtrlShiftN`, `CtrlShiftO`, `CtrlShiftP`, `CtrlShiftQ`, `CtrlShiftR`, `CtrlShiftS` (1), `CtrlShiftT`, `CtrlShiftU`, `CtrlShiftV`, `CtrlShiftW`, `CtrlShiftX`, `CtrlShiftY`, `CtrlShiftZ`, `CtrlT`, `CtrlU`, `CtrlV`, `CtrlW` (1), `CtrlX`, `CtrlY`, `CtrlZ`, `Del` (1), `F1`, `F10`, `F11`, `F12`, `F2`, `F3`, `F4`, `F5`, `F6`, `F7`, `F8`, `F9`, `Ins`, `None`, `ShiftDel`, `ShiftF1`, `ShiftF10`, `ShiftF11`, `ShiftF12`, `ShiftF2`, `ShiftF3`, `ShiftF4`, `ShiftF5`, `ShiftF6`, `ShiftF7`, `ShiftF8`, `ShiftF9`, `ShiftIns`: converted to `Keys` where a menu item takes it (#468)

#### `SizeGripStyle` (7)

mapped: → `SizeGripStyle`

Mapped (3): every member; used: `Hide` (5), `Show` (2)

#### `SizeType` (51)

mapped: → `SizeType`

Mapped (3): every member; used: `Absolute` (8), `AutoSize` (7), `Percent` (36)

#### `SortOrder` (2)

mapped: → `SortOrder`

Mapped (3): every member; used: `Ascending` (2)

#### `SplitContainer` (8)

mapped: → `SplitContainer`; missing ones: Control, form and layout members (#770)

Missing (6):

- `AutoScrollPosition`, `BeginInit()`, `EndInit()`, `SplitterRectangle`
- `OnSplitterMoved(SplitterEventArgs)`, `OnSplitterMoving(SplitterCancelEventArgs)`: NativeForms has a method of that name

Rewritten (2):

- `AutoScrollMargin`, `AutoScrollMinSize`: dropped: Only counts while AutoScroll is on, which WinForms hides on a split container: it does not scroll its own content.

Mapped (27): `.ctor()` (4), `AutoSizeChanged`, `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `BorderStyle` (1), `ControlAdded`, `ControlRemoved`, `Controls`, `Dock` (2), `FixedPanel`, `IsSplitterFixed`, `Orientation`, `Padding`, `PaddingChanged`, `Panel1` (17), `Panel1Collapsed` (3), `Panel1MinSize`, `Panel2` (15), `Panel2Collapsed`, `Panel2MinSize`, `SplitterDistance` (7), `SplitterIncrement`, `SplitterMoved`, `SplitterMoving`, `SplitterWidth` (2), `TabStop`, `TextChanged`

#### `Splitter` (12)

mapped: → `Splitter`; missing ones: Control, form and layout members (#770)

Missing (1):

- `ImeModeChanged`

Rewritten (1):

- `ImeMode`: dropped: The platform's input method handles text entry; NativeForms has no per-control IME mode.

Mapped (21): `.ctor()` (6), `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `BorderStyle` (1), `Enter`, `FontChanged`, `ForeColorChanged`, `KeyDown`, `KeyPress`, `KeyUp`, `Leave`, `MinExtra`, `MinSize` (3), `OnSplitterMoved(SplitterEventArgs)`, `OnSplitterMoving(SplitterEventArgs)`, `SplitPosition`, `SplitterMoved` (2), `SplitterMoving` (2), `TabStop` (6), `TabStopChanged`, `TextChanged`

#### `SplitterCancelEventArgs`

mapped: → `SplitterCancelEventArgs`

Mapped (5): every member

#### `SplitterCancelEventHandler`

mapped: → `System.EventHandler<SplitterCancelEventArgs>`

#### `SplitterEventArgs` (4)

mapped: → `SplitterEventArgs`

Mapped (5): every member; used: `SplitX` (4)

#### `SplitterEventHandler` (4)

mapped: → `System.EventHandler<SplitterEventArgs>`

#### `SplitterPanel`

mapped: → `Panel`; missing ones: Control, form and layout members (#770)

Missing (1):

- `.ctor(SplitContainer)`: NativeForms' constructors take other arguments

Mapped (22): `Anchor`, `AutoSize`, `AutoSizeChanged`, `BorderStyle`, `Dock`, `DockChanged`, `DockPadding`, `Height`, `Location`, `LocationChanged`, `MaximumSize`, `MinimumSize`, `Name`, `Parent`, `Size`, `TabIndex`, `TabIndexChanged`, `TabStop`, `TabStopChanged`, `Visible`, `VisibleChanged`, `Width` (1)

#### `StatusBar` (2)

mapped: → `StatusStrip`; missing ones: Removed .NET Framework controls (Menu, DataGrid, StatusBar, ToolBar) (#762)

Missing (5):

- `ImeModeChanged`, `OnDrawItem(StatusBarDrawItemEventArgs)`, `OnPanelClick(StatusBarPanelClickEventArgs)`, `Panels`
- `DrawItem`: unsupported in the mapping: Owner-drawn panels have no counterpart; the label shows its text.

Rewritten (3):

- `ImeMode`: dropped: The platform's input method handles text entry; NativeForms has no per-control IME mode.
- `PanelClick`, `ShowPanels`: translated

Mapped (8): `.ctor()` (1), `BackColorChanged`, `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `ForeColorChanged`, `Paint`, `SizingGrip`, `TabStop`

#### `StatusBar.StatusBarPanelCollection`

missing: no `StatusStrip.StatusBarPanelCollection` in NativeForms; missing ones: Removed .NET Framework controls (Menu, DataGrid, StatusBar, ToolBar) (#762)

Missing (18): every member

#### `StatusBarDrawItemEventArgs`

missing: no `StatusBarDrawItemEventArgs` in NativeForms; missing ones: Removed .NET Framework controls (Menu, DataGrid, StatusBar, ToolBar) (#762)

Missing (3): every member

#### `StatusBarDrawItemEventHandler`

missing: no `System.EventHandler<StatusBarDrawItemEventArgs>` in NativeForms; missing ones: Removed .NET Framework controls (Menu, DataGrid, StatusBar, ToolBar) (#762)

#### `StatusBarPanel`

mapped: → `ToolStripStatusLabel`; missing ones: Removed .NET Framework controls (Menu, DataGrid, StatusBar, ToolBar) (#762)

Missing (7):

- `BeginInit()`, `EndInit()`, `Parent`
- `Style`: unsupported in the mapping: Owner-drawn panels have no counterpart; the label shows its text.
- `MinWidth`: unsupported in the mapping: Status labels have no minimum width.
- `Alignment`: unsupported in the mapping: Status labels place their text themselves (ToolStripItem.TextAlign, #552).
- `Width`: unsupported in the mapping: Status labels size themselves to their text unless they spring (ToolStripItem.Width, #552).

Rewritten (3):

- `Name`: dropped: NativeForms tool strip items have no Name; the field identifies the item.
- `AutoSize`, `BorderStyle`: translated

Mapped (5): `.ctor()`, `Icon`, `Tag`, `Text`, `ToolTipText`

#### `StatusBarPanelAutoSize`

missing: no `StatusBarPanelAutoSize` in NativeForms; missing ones: Removed .NET Framework controls (Menu, DataGrid, StatusBar, ToolBar) (#762)

Missing (3): every member

#### `StatusBarPanelBorderStyle`

missing: no `StatusBarPanelBorderStyle` in NativeForms; missing ones: Removed .NET Framework controls (Menu, DataGrid, StatusBar, ToolBar) (#762)

Missing (3): every member

#### `StatusBarPanelClickEventArgs`

missing: no `StatusBarPanelClickEventArgs` in NativeForms; missing ones: Removed .NET Framework controls (Menu, DataGrid, StatusBar, ToolBar) (#762)

Missing (2): every member

#### `StatusBarPanelClickEventHandler`

missing: no `System.EventHandler<StatusBarPanelClickEventArgs>` in NativeForms; missing ones: Removed .NET Framework controls (Menu, DataGrid, StatusBar, ToolBar) (#762)

#### `StatusBarPanelStyle`

missing: no `StatusBarPanelStyle` in NativeForms; missing ones: Removed .NET Framework controls (Menu, DataGrid, StatusBar, ToolBar) (#762)

Missing (2): every member

#### `StatusStrip` (28)

mapped: → `StatusStrip`; missing ones: ToolStrip, menus and their renderers (#761)

Missing (2):

- `OnSpringTableLayoutCore()`, `SizeGripBounds` (1)

Mapped (9): `.ctor()` (10), `CanOverflow`, `GripStyle`, `LayoutStyle`, `Padding` (4), `PaddingChanged`, `ShowItemToolTips`, `SizingGrip` (3), `Stretch`

#### `StructFormat`

missing: no `StructFormat` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (3): every member

#### `SystemColorMode` (1)

missing: no `SystemColorMode` in NativeForms; missing ones: Application, input and system services (#769)

Missing (3): every member; used: `Classic` (1)

#### `SystemInformation` (13)

mapped: → `SystemInformation`; missing ones: Application, input and system services (#769)

Missing (68):

- `ActiveWindowTrackingDelay`, `ArrangeDirection`, `ArrangeStartingPosition`, `BootMode`, `BorderMultiplierFactor`, `CaptionButtonSize`, `CaretWidth`, `DbcsEnabled`, `DebugOS`, `FontSmoothingContrast`, `FontSmoothingType`, `GetBorderSizeForDpi(int)`, `GetHorizontalScrollBarArrowWidthForDpi(int)`, `GetHorizontalScrollBarHeightForDpi(int)`, `GetMenuFontForDpi(int)`, `GetVerticalScrollBarWidthForDpi(int)`, `HorizontalFocusThickness`, `HorizontalResizeBorderThickness`, `HorizontalScrollBarThumbWidth`, `IconHorizontalSpacing`, `IconSpacingSize`, `IconVerticalSpacing`, `IsActiveWindowTrackingEnabled`, `IsComboBoxAnimationEnabled`, `IsDropShadowEnabled`, `IsFlatMenuEnabled`, `IsFontSmoothingEnabled`, `IsHotTrackingEnabled`, `IsIconTitleWrappingEnabled`, `IsKeyboardPreferred`, `IsListBoxSmoothScrollingEnabled`, `IsMenuAnimationEnabled`, `IsMenuFadeEnabled`, `IsMinimizeRestoreAnimationEnabled`, `IsSelectionFadeEnabled`, `IsSnapToDefaultEnabled`, `IsTitleBarGradientEnabled`, `IsToolTipAnimationEnabled`, `KanjiWindowHeight`, `MaxWindowTrackSize`, `MenuAccessKeysUnderlined`, `MenuBarButtonSize`, `MenuButtonSize`, `MenuCheckSize`, `MidEastEnabled`, `MinWindowTrackSize`, `MinimizedWindowSize`, `MinimizedWindowSpacingSize`, `MinimumWindowSize`, `MouseSpeed`, `MouseWheelScrollDelta`, `NativeMouseWheelSupport`, `Network`, `PenWindows`, `PopupMenuAlignment`, `PowerStatus`, `ScreenOrientation`, `Secure`, `ShowSounds`, `SizingBorderWidth`, `SmallCaptionButtonSize`, `ToolWindowCaptionButtonSize`, `UIEffectsEnabled`, `UserInteractive`, `VerticalFocusThickness`, `VerticalResizeBorderThickness`, `VerticalScrollBarArrowHeightForDpi(int)`, `VerticalScrollBarThumbHeight`

Mapped (42): `Border3DSize`, `BorderSize`, `CaptionHeight`, `CaretBlinkTime`, `ComputerName`, `CursorSize`, `DoubleClickSize` (3), `DoubleClickTime` (3), `DragFullWindows`, `DragSize` (1), `FixedFrameBorderSize`, `FrameBorderSize`, `HighContrast` (1), `HorizontalScrollBarArrowWidth`, `HorizontalScrollBarHeight`, `IconSize`, `KeyboardDelay`, `KeyboardSpeed`, `MenuFont` (2), `MenuHeight`, `MenuShowDelay`, `MonitorCount`, `MonitorsSameDisplayFormat`, `MouseButtons`, `MouseButtonsSwapped`, `MouseHoverSize`, `MouseHoverTime` (1), `MousePresent`, `MouseWheelPresent`, `MouseWheelScrollLines`, `PrimaryMonitorMaximizedWindowSize`, `PrimaryMonitorSize`, `RightAlignedMenus`, `SmallIconSize`, `TerminalServerSession`, `ToolWindowCaptionHeight`, `UserDomainName`, `UserName`, `VerticalScrollBarArrowHeight`, `VerticalScrollBarWidth`, `VirtualScreen` (2), `WorkingArea`

#### `SystemParameter`

missing: no `SystemParameter` in NativeForms; missing ones: Application, input and system services (#769)

Missing (11): every member

#### `TabAlignment` (1)

mapped: → `TabAlignment`

Mapped (4): every member; used: `Right` (1)

#### `TabAppearance`

mapped: → `TabAppearance`

Mapped (3): every member

#### `TabControl` (15)

mapped: → `TabControl`

Out of scope (1):

- `GetItems(Type)`: an array of an element type known only at run time, which NativeAOT cannot create; override `GetItems()`

Mapped (49): `.ctor()` (7), `Alignment` (1), `Appearance`, `BackColorChanged`, `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `DeselectTab(TabPage)`, `DeselectTab(int)`, `DeselectTab(string)`, `Deselected` (1), `Deselecting`, `DrawItem` (1), `DrawMode` (1), `ForeColorChanged`, `GetControl(int)`, `GetItems()`, `GetTabRect(int)` (1), `GetToolTipText(object)`, `HotTrack`, `ImageList`, `ItemSize` (3), `Multiline` (2), `OnDeselected(TabControlEventArgs)`, `OnDeselecting(TabControlCancelEventArgs)`, `OnDrawItem(DrawItemEventArgs)`, `OnRightToLeftLayoutChanged(EventArgs)`, `OnSelected(TabControlEventArgs)`, `OnSelectedIndexChanged(EventArgs)`, `OnSelecting(TabControlCancelEventArgs)`, `Padding`, `Paint`, `RemoveAll()`, `RightToLeftLayout`, `RightToLeftLayoutChanged`, `RowCount`, `SelectTab(TabPage)`, `SelectTab(int)` (4), `SelectTab(string)`, `Selected`, `SelectedIndex` (23), `SelectedIndexChanged` (1), `SelectedTab` (33), `Selecting`, `ShowToolTips` (1), `SizeMode` (1), `TabCount` (13), `TabPages` (19), `TextChanged`, `UpdateTabSelection(bool)`

#### `TabControl.ControlCollection`

out of scope: a control's own child collection class; a NativeForms control creates its `Controls` itself, so add, move and remove children through it

Out of scope (1):

- `.ctor(TabControl)`: a control's own child collection class; a NativeForms control creates its `Controls` itself, so add, move and remove children through it

#### `TabControl.TabPageCollection`

mapped: → `TabPageCollection` (through `TabControl.TabPages`)

Out of scope (1):

- `.ctor(TabControl)`: the tab control creates its `TabPages` itself, so add, insert and remove pages through it

Mapped (24): `Add(TabPage)` (1), `Add(string)`, `Add(string, string)`, `Add(string, string, int)`, `Add(string, string, string)`, `AddRange(params TabPage[])`, `Clear()`, `Contains(TabPage)`, `ContainsKey(string)`, `Count` (1), `GetEnumerator()`, `IndexOf(TabPage)` (1), `IndexOfKey(string)`, `Insert(int, TabPage)`, `Insert(int, string)`, `Insert(int, string, string)`, `Insert(int, string, string, int)`, `Insert(int, string, string, string)`, `IsReadOnly`, `Remove(TabPage)`, `RemoveAt(int)` (2), `RemoveByKey(string)`, `this[int]` (11), `this[string]`

#### `TabControlAction`

mapped: → `TabControlAction`

Mapped (4): every member

#### `TabControlCancelEventArgs`

mapped: → `TabControlCancelEventArgs`

Mapped (4): every member

#### `TabControlCancelEventHandler`

mapped: → `System.EventHandler<TabControlCancelEventArgs>`

#### `TabControlEventArgs`

mapped: → `TabControlEventArgs`

Mapped (4): every member

#### `TabControlEventHandler`

mapped: → `System.EventHandler<TabControlEventArgs>`

#### `TabDrawMode` (1)

mapped: → `TabDrawMode`

Mapped (2): every member; used: `OwnerDrawFixed` (1)

#### `TabPage` (73)

mapped: → `TabPage`

Rewritten (1):

- `UseVisualStyleBackColor` (30): dropped: NativeForms always draws in the current theme; there is no classic look to opt out of.

Mapped (20): `.ctor()` (34), `.ctor(string)`, `AutoSizeChanged`, `DockChanged`, `Enabled`, `EnabledChanged`, `GetTabPageOfComponent(object)`, `ImageIndex`, `ImageKey`, `Location` (33), `LocationChanged`, `PreferredSize`, `TabIndex` (33), `TabIndexChanged`, `TabStop`, `TabStopChanged`, `TextChanged`, `ToolTipText` (2), `Visible`, `VisibleChanged`

#### `TabPage.TabPageControlCollection`

out of scope: a control's own child collection class; a NativeForms control creates its `Controls` itself, so add, move and remove children through it

Out of scope (1):

- `.ctor(TabPage)`: a control's own child collection class; a NativeForms control creates its `Controls` itself, so add, move and remove children through it

#### `TabRenderer`

missing: no `TabRenderer` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (10): every member

#### `TabSizeMode` (1)

mapped: → `TabSizeMode`

Mapped (3): every member; used: `Fixed` (1)

#### `TableLayoutCellPaintEventArgs`

mapped: → `TableLayoutCellPaintEventArgs`; missing ones: Control, form and layout members (#770)

Missing (1):

- `.ctor(Graphics, Rectangle, Rectangle, int, int)`: NativeForms' constructors take other arguments

Mapped (3): `CellBounds`, `Column`, `Row`

#### `TableLayoutCellPaintEventHandler`

mapped: → `System.EventHandler<TableLayoutCellPaintEventArgs>`

#### `TableLayoutColumnStyleCollection`

mapped: → `TableLayoutStyleCollection<ColumnStyle>` (through `TableLayoutPanel.ColumnStyles`); missing ones: Control, form and layout members (#770)

Missing (5):

- `Contains(ColumnStyle)`, `IndexOf(ColumnStyle)`, `Insert(int, ColumnStyle)`, `Remove(ColumnStyle)`
- `this[int] (set)`: an assignment: NativeForms has no setter

Mapped (2): `Add(ColumnStyle)` (28), `this[int]` (3)

#### `TableLayoutControlCollection`

mapped: → `TableLayoutControlCollection`

Out of scope (1):

- `.ctor(TableLayoutPanel)`: a control's own child collection class; a NativeForms control creates its `Controls` itself, so add, move and remove children through it

Mapped (2): `Add(Control, int, int)` (82), `Container`

#### `TableLayoutPanel` (30)

mapped: → `TableLayoutPanel`

Out of scope (1):

- `LayoutSettings`: the designer's serialized grid of a localizable form; NativeForms keeps the grid in `ColumnCount`, `RowCount` and the styles, which the import writes out

Mapped (25): `.ctor()` (17), `BorderStyle`, `CellBorderStyle` (2), `CellPaint`, `ColumnCount` (13), `ColumnStyles` (31), `Controls` (84), `GetCellPosition(Control)`, `GetColumn(Control)` (2), `GetColumnSpan(Control)`, `GetColumnWidths()`, `GetControlFromPosition(int, int)` (1), `GetPositionFromControl(Control)`, `GetRow(Control)` (2), `GetRowHeights()`, `GetRowSpan(Control)`, `GrowStyle` (1), `OnCellPaint(TableLayoutCellPaintEventArgs)`, `RowCount` (12), `RowStyles` (26), `SetCellPosition(Control, TableLayoutPanelCellPosition)`, `SetColumn(Control, int)`, `SetColumnSpan(Control, int)` (7), `SetRow(Control, int)`, `SetRowSpan(Control, int)` (3)

#### `TableLayoutPanelCellBorderStyle` (2)

mapped: → `TableLayoutPanelCellBorderStyle`

Mapped (7): every member; used: `Inset` (1), `Single` (1)

#### `TableLayoutPanelCellPosition`

mapped: → `TableLayoutPanelCellPosition`

Mapped (6): every member

#### `TableLayoutPanelGrowStyle` (1)

mapped: → `TableLayoutPanelGrowStyle`

Mapped (3): every member; used: `FixedSize` (1)

#### `TableLayoutRowStyleCollection`

mapped: → `TableLayoutStyleCollection<RowStyle>` (through `TableLayoutPanel.RowStyles`); missing ones: Control, form and layout members (#770)

Missing (5):

- `Contains(RowStyle)`, `IndexOf(RowStyle)`, `Insert(int, RowStyle)`, `Remove(RowStyle)`
- `this[int] (set)`: an assignment: NativeForms has no setter

Mapped (2): `Add(RowStyle)` (23), `this[int]` (3)

#### `TableLayoutSettings`

missing: no `TableLayoutSettings` in NativeForms; missing ones: Control, form and layout members (#770)

Missing (15): every member

#### `TableLayoutStyle`

mapped: → `TableLayoutStyle`; missing ones: Control, form and layout members (#770)

Missing (1):

- `.ctor()`: NativeForms' constructors are protected

Mapped (1): `SizeType`

#### `TableLayoutStyleCollection`

missing: no `TableLayoutStyleCollection` in NativeForms; missing ones: Control, form and layout members (#770)

Missing (5): every member

#### `TaskDialog` (19)

mapped: → `TaskDialog`; missing ones: Application, input and system services (#769)

Missing (4):

- `Handle`, `ShowDialogAsync(IWin32Window, TaskDialogPage, TaskDialogStartupLocation)`, `ShowDialogAsync(TaskDialogPage, TaskDialogStartupLocation)`, `ShowDialogAsync(nint, TaskDialogPage, TaskDialogStartupLocation)`

Mapped (4): `Close()`, `ShowDialog(IWin32Window, TaskDialogPage, TaskDialogStartupLocation)` (12), `ShowDialog(TaskDialogPage, TaskDialogStartupLocation)` (7), `ShowDialog(nint, TaskDialogPage, TaskDialogStartupLocation)`

#### `TaskDialogButton` (79)

mapped: → `TaskDialogButton`

Mapped (22): every member; used: `.ctor(string, bool, bool)` (6), `AllowCloseDialog` (8), `Cancel` (6), `Click` (14), `Close` (8), `Enabled` (10), `Help` (2), `No` (12), `OK` (2), `PerformClick()` (2), `ShowShieldIcon` (2), `Visible` (2), `Yes` (10), `op_Equality(TaskDialogButton, TaskDialogButton)` (12)

#### `TaskDialogButtonCollection`

mapped: → `TaskDialogButtonCollection`

Mapped (2): every member

#### `TaskDialogCommandLinkButton` (20)

mapped: → `TaskDialogCommandLinkButton`

Mapped (3): every member; used: `.ctor(string, string, bool, bool)` (16)

#### `TaskDialogControl`

mapped: → `TaskDialogControl`

Mapped (2): every member; used: `Tag` (8)

#### `TaskDialogExpander` (4)

mapped: → `TaskDialogExpander`

Mapped (8): every member; used: `.ctor()` (3), `.ctor(string)` (2), `Expanded` (2), `ExpandedChanged` (2), `Position` (4), `Text` (5)

#### `TaskDialogExpanderPosition` (4)

mapped: → `TaskDialogExpanderPosition`

Mapped (2): every member; used: `AfterFootnote` (4)

#### `TaskDialogFootnote` (2)

mapped: → `TaskDialogFootnote`

Mapped (5): every member; used: `.ctor()` (3), `Text` (3)

#### `TaskDialogIcon` (14)

mapped: → `TaskDialogIcon`; missing ones: Application, input and system services (#769)

Missing (1):

- `IconHandle`

Mapped (14): `.ctor(Bitmap)`, `.ctor(Icon)` (2), `.ctor(nint)`, `Dispose()`, `Error`, `Information` (2), `None`, `Shield`, `ShieldBlueBar`, `ShieldErrorRedBar`, `ShieldGrayBar`, `ShieldSuccessGreenBar` (4), `ShieldWarningYellowBar` (2), `Warning` (4)

#### `TaskDialogLinkClickedEventArgs`

mapped: → `TaskDialogLinkClickedEventArgs`

Mapped (2): every member; used: `LinkHref` (1)

#### `TaskDialogPage` (35)

mapped: → `TaskDialogPage`

Mapped (27): every member; used: `.ctor()` (25), `AllowCancel` (6), `AllowMinimize` (6), `Buttons` (36), `Caption` (17), `Created` (6), `DefaultButton` (6), `Destroyed` (4), `EnableLinks` (1), `Expander` (11), `Footnote` (3), `Heading` (23), `HelpRequest` (2), `Icon` (14), `LinkClicked` (1), `Navigate(TaskDialogPage)` (6), `ProgressBar` (8), `RadioButtons` (4), `Text` (21), `Verification` (14)

#### `TaskDialogProgressBar` (6)

mapped: → `TaskDialogProgressBar`

Mapped (7): every member; used: `.ctor()` (4), `State` (8), `Value` (4)

#### `TaskDialogProgressBarState` (8)

mapped: → `TaskDialogProgressBarState`

Mapped (6): every member; used: `Marquee` (4), `Normal` (2), `Paused` (2)

#### `TaskDialogRadioButton` (4)

mapped: → `TaskDialogRadioButton`

Mapped (6): every member; used: `Checked` (4), `CheckedChanged` (4)

#### `TaskDialogRadioButtonCollection`

mapped: → `TaskDialogRadioButtonCollection`

Mapped (2): every member; used: `Add(string)` (4)

#### `TaskDialogStartupLocation`

mapped: → `TaskDialogStartupLocation`

Mapped (2): every member

#### `TaskDialogVerificationCheckBox` (8)

mapped: → `TaskDialogVerificationCheckBox`

Mapped (6): every member; used: `.ctor()` (4), `.ctor(string, bool)` (2), `Checked` (6), `CheckedChanged` (4), `Text` (4)

#### `TextBox` (453)

mapped: → `TextBox`; missing ones: Text editing (TextBoxBase, RichTextBox, MaskedTextBox, IME) (#766)

Missing (1):

- `AutoCompleteCustomSource (set)`: an assignment: NativeForms has no setter

Rewritten (1):

- `OnTextAlignChanged(EventArgs)`: an override runs from the `TextAlignChanged` event

Mapped (13): `.ctor()` (218), `AcceptsReturn` (40), `AutoCompleteCustomSource`, `AutoCompleteMode`, `AutoCompleteSource`, `CharacterCasing` (2), `PasswordChar` (4), `Paste(string)`, `PlaceholderText` (1), `ScrollBars` (9), `TextAlign` (1), `TextAlignChanged` (2), `UseSystemPasswordChar` (7)

#### `TextBoxBase`

missing: no `TextBoxBase` in NativeForms; missing ones: Text editing (TextBoxBase, RichTextBox, MaskedTextBox, IME) (#766)

Missing (15):

- `ContainsNavigationKeyCode(Keys)`, `GetCharFromPosition(Point)`, `GetCharIndexFromPosition(Point)` (3), `GetFirstCharIndexFromLine(int)` (13), `GetFirstCharIndexOfCurrentLine()` (3), `GetLineFromCharIndex(int)` (6), `GetPositionFromCharIndex(int)` (12), `OnAcceptsTabChanged(EventArgs)`, `OnBorderStyleChanged(EventArgs)`, `OnHideSelectionChanged(EventArgs)`, `OnModifiedChanged(EventArgs)`, `OnMultilineChanged(EventArgs)`, `OnReadOnlyChanged(EventArgs)`, `PreferredHeight`, `TextLength` (7)

Mapped (39): `AcceptsTab` (2), `AcceptsTabChanged` (2), `AppendText(string)`, `AutoSizeChanged` (2), `BackgroundImageChanged` (2), `BackgroundImageLayoutChanged` (2), `BorderStyle` (10), `BorderStyleChanged` (2), `CanUndo` (1), `Clear()` (5), `ClearUndo()`, `Click` (6), `Copy()` (1), `Cut()` (1), `DeselectAll()`, `HideSelection` (1), `HideSelectionChanged` (2), `Lines` (3), `MaxLength` (102), `Modified`, `ModifiedChanged` (2), `MouseClick` (2), `Multiline` (23), `MultilineChanged` (2), `Padding` (1), `PaddingChanged` (2), `Paint` (2), `Paste()` (1), `ReadOnly` (17), `ReadOnlyChanged` (2), `ScrollToCaret()`, `Select(int, int)` (2), `SelectAll()` (8), `SelectedText` (45), `SelectionLength` (71), `SelectionStart` (82), `ShortcutsEnabled`, `Undo()` (1), `WordWrap` (7)

#### `TextBoxRenderer`

missing: no `TextBoxRenderer` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (6): every member

#### `TextDataFormat` (2)

missing: no `TextDataFormat` in NativeForms; missing ones: Drag and drop and the clipboard (#764)

Missing (5): every member; used: `Text` (2)

#### `TextFormatFlags` (113)

mapped: → `WinForms.Drawing.TextFormatFlags`

Mapped (28): every member; used: `EndEllipsis` (14), `HorizontalCenter` (9), `NoPadding` (1), `PathEllipsis` (1), `Right` (8), `RightToLeft` (12), `SingleLine` (15), `VerticalCenter` (16), `WordBreak` (3)

#### `TextImageRelation` (7)

mapped: → `Drawing.TextImageRelation`

Mapped (5): every member; used: `ImageAboveText` (1), `ImageBeforeText` (2), `TextAboveImage` (1), `TextBeforeImage` (1)

#### `TextRenderer` (51)

mapped: → `WinForms.Drawing.TextRenderer`

Mapped (28): every member; used: `DrawText(IDeviceContext, string, Font, Rectangle, Color, Color, TextFormatFlags)` (1), `DrawText(IDeviceContext, string, Font, Rectangle, Color, TextFormatFlags)` (28), `MeasureText(IDeviceContext, string, Font)` (1), `MeasureText(IDeviceContext, string, Font, Size, TextFormatFlags)` (2), `MeasureText(string, Font)` (11), `MeasureText(string, Font, Size, TextFormatFlags)` (7)

#### `ThreadExceptionDialog` (1)

mapped: → `ThreadExceptionDialog`

Mapped (2): every member; used: `.ctor(Exception)` (1)

#### `TickStyle` (6)

mapped: → `TickStyle`

Mapped (4): every member; used: `BottomRight` (3), `None` (3)

#### `Timer` (73)

mapped: → `Timer`

Rewritten (2):

- `OnTick(EventArgs)`: an override runs from the `Tick` event
- `.ctor(IContainer)` (13): in `InitializeComponent`: created, then added to the form's component container

Mapped (7): `.ctor()` (18), `Enabled` (54), `Interval` (41), `Start()` (10), `Stop()` (14), `Tag`, `Tick` (32)

#### `ToolBar`

mapped: → `ToolStrip`; missing ones: Removed .NET Framework controls (Menu, DataGrid, StatusBar, ToolBar) (#762)

Missing (8):

- `Buttons`, `ImageSize`, `ImeModeChanged`, `OnButtonClick(ToolBarButtonClickEventArgs)`, `OnButtonDropDown(ToolBarButtonClickEventArgs)`
- `AutoSizeChanged`: unsupported in the mapping: A tool strip sizes itself; it raises no AutoSizeChanged.
- `BorderStyle`: unsupported in the mapping: NativeForms tool strips have no border.
- `ButtonSize`: unsupported in the mapping: Tool strip items size themselves to their image and text.

Rewritten (10):

- `Appearance`: dropped: Every NativeForms tool strip draws its buttons flat, in the theme, which is what Flat asks for; the designer does not write the raised default.
- `Wrappable`: dropped: Items that do not fit go to the overflow button; with Wrappable = false WinForms cuts them off.
- `Divider`: dropped: NativeForms draws no line above a tool strip, which is what Divider = false asks for; the designer does not write the default.
- `ImeMode`: dropped: The platform's input method handles text entry; NativeForms has no per-control IME mode.
- `TextAlign`: dropped: Tool strip items put their text beside the image, which is what Right asks for; the designer does not write Underneath, the default (ToolStripItem.TextImageRelation, #552).
- `ButtonClick`, `ButtonDropDown`, `DropDownArrows`, `ImageList`, `ShowToolTips`: translated

Mapped (9): `.ctor()`, `BackColorChanged`, `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `ForeColorChanged`, `Paint`, `RightToLeftChanged`, `TabStop`, `TextChanged`

#### `ToolBar.ToolBarButtonCollection`

missing: no `ToolStrip.ToolBarButtonCollection` in NativeForms; missing ones: Removed .NET Framework controls (Menu, DataGrid, StatusBar, ToolBar) (#762)

Missing (18): every member

#### `ToolBarAppearance`

missing: no `ToolBarAppearance` in NativeForms; missing ones: Removed .NET Framework controls (Menu, DataGrid, StatusBar, ToolBar) (#762)

Missing (2): every member

#### `ToolBarButton`

mapped: → `ToolStripButton`; missing ones: Removed .NET Framework controls (Menu, DataGrid, StatusBar, ToolBar) (#762)

Missing (2):

- `Parent`, `Rectangle`

Rewritten (4):

- `Name`: dropped: NativeForms tool strip items have no Name; the field identifies the item.
- `DropDownMenu`, `Style`: translated
- `PartialPush`: translated: Shown as the mixed check state.

Mapped (10): `.ctor()`, `.ctor(string)`, `Enabled`, `ImageIndex`, `ImageKey`, `Pushed`, `Tag`, `Text`, `ToolTipText`, `Visible`

#### `ToolBarButtonClickEventArgs`

missing: no `ToolBarButtonClickEventArgs` in NativeForms; missing ones: Removed .NET Framework controls (Menu, DataGrid, StatusBar, ToolBar) (#762)

Missing (2): every member

#### `ToolBarButtonClickEventHandler`

missing: no `System.EventHandler<ToolBarButtonClickEventArgs>` in NativeForms; missing ones: Removed .NET Framework controls (Menu, DataGrid, StatusBar, ToolBar) (#762)

#### `ToolBarButtonStyle`

missing: no `ToolBarButtonStyle` in NativeForms; missing ones: Removed .NET Framework controls (Menu, DataGrid, StatusBar, ToolBar) (#762)

Missing (4): every member

#### `ToolBarTextAlign`

missing: no `ToolBarTextAlign` in NativeForms; missing ones: Removed .NET Framework controls (Menu, DataGrid, StatusBar, ToolBar) (#762)

Missing (2): every member

#### `ToolStrip` (59)

mapped: → `ToolStrip`; missing ones: ToolStrip, menus and their renderers (#761)

Missing (21):

- `CreateLayoutSettings(ToolStripLayoutStyle)`, `DefaultDock`, `DefaultGripMargin`, `DisplayedItems`, `GetItemAt(Point)`, `GetItemAt(int, int)`, `GetNextItem(ToolStripItem, ArrowDirection)`, `GripDisplayStyle`, `IsCurrentlyDragging`, `IsDropDown`, `LayoutSettings`, `MaxItemSize`, `OverflowButton`, `ResetMinimumSize()`, `RestoreFocus()`, `SetDisplayedItems()`, `SetItemLocation(ToolStripItem, Point)`, `SetItemParent(ToolStripItem, ToolStrip)`
- `DefaultShowItemToolTips`: NativeForms has a property of that name
- `DefaultDropDownDirection`: NativeForms has it only on `ContextMenuStrip`, `ToolStripDropDownMenu`, `ToolStripDropDown`
- `.ctor(params ToolStripItem[])`: NativeForms' constructors take other arguments

Out of scope (4):

- `AutoScrollPosition`, `HorizontalScroll`, `SetAutoScrollMargin(int, int)`, `VerticalScroll`: hidden from code in WinForms (`[EditorBrowsable(Never)]`): an inherited member re-declared only to retire it on strips, drop-downs and items, where it does not apply

Rewritten (3):

- `AllowClickThrough`: dropped: NativeForms strips always act on the click that activates their window, which is what AllowClickThrough = true asks for; the designer writes it only then.
- `AutoScrollMargin`, `AutoScrollMinSize`: dropped: Only counts while AutoScroll is on, which WinForms hides on a tool strip: it does not scroll its own content.

Mapped (50): `.ctor()` (15), `AllowItemReorder` (2), `AllowMerge`, `AutoSizeChanged`, `BackColor` (14), `BeginDrag`, `CanOverflow` (2), `CausesValidation`, `CausesValidationChanged`, `ControlAdded`, `ControlRemoved`, `Controls`, `CreateDefaultItem(string, Image, EventHandler)`, `CursorChanged`, `EndDrag`, `ForeColor` (6), `ForeColorChanged`, `GetChildAtPoint(Point)`, `GetChildAtPoint(Point, GetChildAtPointSkip)`, `GripMargin` (3), `GripRectangle`, `GripStyle` (6), `HasChildren`, `ImageList` (1), `ImageScalingSize` (10), `ItemAdded`, `ItemClicked` (1), `ItemRemoved`, `Items` (108), `LayoutCompleted`, `LayoutStyle` (5), `LayoutStyleChanged`, `OnBeginDrag(EventArgs)`, `OnEndDrag(EventArgs)`, `OnItemAdded(ToolStripItemEventArgs)`, `OnItemClicked(ToolStripItemClickedEventArgs)` (3), `OnItemRemoved(ToolStripItemEventArgs)`, `OnLayoutCompleted(EventArgs)`, `OnLayoutStyleChanged(EventArgs)`, `OnPaintGrip(PaintEventArgs)`, `OnRendererChanged(EventArgs)`, `Orientation` (3), `PaintGrip`, `RenderMode` (18), `Renderer` (12), `RendererChanged`, `ShowItemToolTips` (1), `Stretch` (1), `TabStop` (7), `TextDirection`

#### `ToolStrip.ToolStripAccessibleObject`

missing: no `ToolStrip.ToolStripAccessibleObject` in NativeForms; missing ones: Accessibility objects (#269)

Missing (1): every member

#### `ToolStripArrowRenderEventArgs` (4)

mapped: → `ToolStripArrowRenderEventArgs`; missing ones: ToolStrip, menus and their renderers (#761)

Missing (3):

- `.ctor(Graphics, ToolStripItem, Rectangle, Color, ArrowDirection)`
- `ArrowRectangle (set)` (1), `Direction (set)`: an assignment: NativeForms has no setter

Mapped (5): `ArrowColor` (2), `ArrowRectangle` (12), `Direction`, `Graphics` (2), `Item` (3)

#### `ToolStripArrowRenderEventHandler`

mapped: → `System.EventHandler<ToolStripArrowRenderEventArgs>`

#### `ToolStripButton` (179)

mapped: → `ToolStripButton`; missing ones: ToolStrip, menus and their renderers (#761)

Missing (2):

- `.ctor(string, Image)`, `.ctor(string, Image, EventHandler, string)`: NativeForms' constructors take other arguments

Rewritten (2):

- `OnCheckStateChanged(EventArgs)`: an override runs from the `CheckStateChanged` event
- `OnCheckedChanged(EventArgs)`: an override runs from the `CheckedChanged` event

Mapped (10): `.ctor()` (82), `.ctor(Image)`, `.ctor(string)` (3), `.ctor(string, Image, EventHandler)`, `AutoToolTip`, `CheckOnClick` (16), `CheckState` (8), `CheckStateChanged`, `Checked` (86), `CheckedChanged` (3)

#### `ToolStripComboBox` (14)

mapped: → `ToolStripComboBox`; missing ones: ToolStrip, menus and their renderers (#761)

Missing (2):

- `.ctor(string)`: NativeForms' constructors take other arguments
- `AutoCompleteCustomSource (set)`: an assignment: NativeForms has no setter

Out of scope (1):

- `.ctor(Control)`: hidden from code in WinForms (`[EditorBrowsable(Never)]`): an inherited member re-declared only to retire it on strips, drop-downs and items, where it does not apply

Rewritten (6):

- `OnDropDownClosed(EventArgs)`: an override runs from the `DropDownClosed` event
- `OnDropDownStyleChanged(EventArgs)`: an override runs from the `DropDownStyleChanged` event
- `OnDropDown(EventArgs)`: an override runs from the `DropDown` event
- `OnSelectedIndexChanged(EventArgs)`: an override runs from the `SelectedIndexChanged` event
- `OnSelectionChangeCommitted(EventArgs)`: an override runs from the `SelectionChangeCommitted` event
- `OnTextUpdate(EventArgs)`: an override runs from the `TextUpdate` event

Mapped (35): `.ctor()` (6), `AutoCompleteCustomSource`, `AutoCompleteMode`, `AutoCompleteSource`, `BeginUpdate()` (1), `ComboBox`, `DoubleClick`, `DropDown`, `DropDownClosed`, `DropDownHeight`, `DropDownStyle` (3), `DropDownStyleChanged`, `DropDownWidth`, `DroppedDown`, `EndUpdate()` (1), `FindString(string)` (1), `FindString(string, int)`, `FindStringExact(string)` (3), `FindStringExact(string, int)`, `FlatStyle`, `GetItemHeight(int)`, `IntegralHeight`, `Items` (15), `MaxDropDownItems` (1), `MaxLength`, `Select(int, int)`, `SelectAll()` (1), `SelectedIndex` (5), `SelectedIndexChanged` (3), `SelectedItem` (5), `SelectedText`, `SelectionLength`, `SelectionStart`, `Sorted`, `TextUpdate`

#### `ToolStripContainer`

missing: no `ToolStripContainer` in NativeForms; missing ones: ToolStripContainer and its panels (#349)

Missing (11):

- `.ctor()`, `BottomToolStripPanel`, `BottomToolStripPanelVisible`, `ContentPanel`, `Controls`, `LeftToolStripPanel`, `LeftToolStripPanelVisible`, `RightToolStripPanel`, `RightToolStripPanelVisible`, `TopToolStripPanel`, `TopToolStripPanelVisible`

Mapped (14): `AutoScrollMargin`, `AutoScrollMinSize`, `BackColor`, `BackColorChanged`, `BackgroundImage`, `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `CausesValidation`, `CausesValidationChanged`, `ContextMenuStrip`, `ContextMenuStripChanged`, `CursorChanged`, `ForeColor`, `ForeColorChanged`

#### `ToolStripContentPanel`

missing: no `ToolStripContentPanel` in NativeForms; missing ones: ToolStripContainer and its panels (#349)

Missing (7):

- `.ctor()`, `Load`, `OnLoad(EventArgs)`, `OnRendererChanged(EventArgs)`, `RenderMode`, `Renderer`, `RendererChanged`

Mapped (13): `AutoScrollMargin`, `AutoScrollMinSize`, `AutoSizeChanged`, `CausesValidation`, `CausesValidationChanged`, `DockChanged`, `Location`, `LocationChanged`, `Name`, `TabIndex`, `TabIndexChanged`, `TabStop`, `TabStopChanged`

#### `ToolStripContentPanelRenderEventArgs`

missing: no `ToolStripContentPanelRenderEventArgs` in NativeForms; missing ones: ToolStripContainer and its panels (#349)

Missing (4): every member

#### `ToolStripContentPanelRenderEventHandler`

missing: no `System.EventHandler<ToolStripContentPanelRenderEventArgs>` in NativeForms; missing ones: ToolStripContainer and its panels (#349)

#### `ToolStripControlHost` (8)

mapped: → `ToolStripControlHost`; missing ones: ToolStrip, menus and their renderers (#761)

Missing (6):

- `ControlAlign`, `Focused` (2), `OnHostedControlResize(EventArgs)`, `OnSubscribeControlEvents(Control)` (2), `OnUnsubscribeControlEvents(Control)` (2)
- `.ctor(Control, string)`: NativeForms' constructors take other arguments

Rewritten (9):

- `OnEnter(EventArgs)`: an override runs from the `Enter` event
- `OnGotFocus(EventArgs)`: an override runs from the `GotFocus` event
- `OnKeyDown(KeyEventArgs)`: an override runs from the `KeyDown` event
- `OnKeyPress(KeyPressEventArgs)`: an override runs from the `KeyPress` event
- `OnKeyUp(KeyEventArgs)`: an override runs from the `KeyUp` event
- `OnLeave(EventArgs)`: an override runs from the `Leave` event
- `OnLostFocus(EventArgs)`: an override runs from the `LostFocus` event
- `OnValidated(EventArgs)`: an override runs from the `Validated` event
- `OnValidating(CancelEventArgs)`: an override runs from the `Validating` event

Mapped (22): `.ctor(Control)` (6), `CausesValidation`, `Control` (1), `DisplayStyle`, `DisplayStyleChanged`, `DoubleClickEnabled`, `Enter`, `Focus()` (2), `GotFocus` (1), `ImageAlign`, `ImageScaling`, `ImageTransparentColor`, `KeyDown` (1), `KeyPress` (1), `KeyUp`, `Leave`, `LostFocus`, `RightToLeftAutoMirrorImage`, `TextAlign`, `TextImageRelation`, `Validated`, `Validating`

#### `ToolStripControlHost.ToolStripHostedControlAccessibleObject`

missing: no `ToolStripControlHost.ToolStripHostedControlAccessibleObject` in NativeForms; missing ones: Accessibility objects (#269)

Missing (1): every member

#### `ToolStripDropDown` (8)

mapped: → `ToolStripDropDown`; missing ones: ToolStrip, menus and their renderers (#761)

Missing (23):

- `AllowTransparency`, `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `BindingContextChanged`, `ChangeUICues`, `ContextMenuStripChanged`, `DockChanged`, `Enter`, `FontChanged`, `HelpRequested`, `ImeModeChanged`, `IsAutoGenerated`, `KeyDown`, `KeyPress`, `KeyUp`, `Leave`, `Opacity`, `Region`, `RegionChanged`, `StyleChanged`, `TopLevel`, `TopMost`
- `OwnerItem (set)` (2): an assignment: NativeForms has no setter

Out of scope (19):

- `AllowItemReorder`, `CanOverflow`, `ContextMenuStrip`, `ForeColorChanged`, `GiveFeedback`, `GripDisplayStyle`, `GripMargin`, `GripRectangle`, `GripStyle`, `Location`, `OverflowButton`, `Scroll`, `Stretch`, `TabIndex`, `TabIndexChanged`, `TabStopChanged`, `TextChanged`, `Validated`, `Validating`: hidden from code in WinForms (`[EditorBrowsable(Never)]`): an inherited member re-declared only to retire it on strips, drop-downs and items, where it does not apply

Mapped (22): `.ctor()`, `AutoClose` (1), `Close()` (1), `Close(ToolStripDropDownCloseReason)`, `Closed` (2), `Closing`, `DropShadowEnabled`, `OnClosed(ToolStripDropDownClosedEventArgs)`, `OnClosing(ToolStripDropDownClosingEventArgs)`, `OnOpened(EventArgs)`, `OnOpening(CancelEventArgs)`, `Opened`, `Opening` (5), `OwnerItem` (3), `Show()`, `Show(Control, Point)` (3), `Show(Control, Point, ToolStripDropDownDirection)` (1), `Show(Control, int, int)`, `Show(Point)` (9), `Show(Point, ToolStripDropDownDirection)` (4), `Show(int, int)`, `Visible` (7)

#### `ToolStripDropDown.ToolStripDropDownAccessibleObject`

missing: no `ToolStripDropDown.ToolStripDropDownAccessibleObject` in NativeForms; missing ones: Accessibility objects (#269)

Missing (1): every member

#### `ToolStripDropDownButton` (21)

mapped: → `ToolStripDropDownButton`; missing ones: ToolStrip, menus and their renderers (#761)

Missing (4):

- `.ctor(string, Image)`, `.ctor(string, Image, EventHandler)`, `.ctor(string, Image, EventHandler, string)`, `.ctor(string, Image, params ToolStripItem[])`: NativeForms' constructors take other arguments

Mapped (5): `.ctor()` (9), `.ctor(Image)`, `.ctor(string)`, `AutoToolTip`, `ShowDropDownArrow`

#### `ToolStripDropDownCloseReason`

mapped: → `ToolStripDropDownCloseReason`

Mapped (5): every member

#### `ToolStripDropDownClosedEventArgs` (2)

mapped: → `ToolStripDropDownClosedEventArgs`

Mapped (2): every member

#### `ToolStripDropDownClosedEventHandler`

mapped: → `System.EventHandler<ToolStripDropDownClosedEventArgs>`

#### `ToolStripDropDownClosingEventArgs`

mapped: → `ToolStripDropDownClosingEventArgs`

Mapped (2): every member

#### `ToolStripDropDownClosingEventHandler`

mapped: → `System.EventHandler<ToolStripDropDownClosingEventArgs>`

#### `ToolStripDropDownDirection` (11)

mapped: → `ToolStripDropDownDirection`

Mapped (7): every member; used: `AboveLeft` (1), `AboveRight` (6), `Default` (2)

#### `ToolStripDropDownItem` (5)

mapped: → `ToolStripDropDownItem`; missing ones: ToolStrip, menus and their renderers (#761)

Missing (5):

- `CreateDefaultDropDown()` (2), `HasDropDown` (1)
- `.ctor(string, Image, EventHandler)`, `.ctor(string, Image, EventHandler, string)`, `.ctor(string, Image, params ToolStripItem[])`: NativeForms' constructors are protected

Mapped (17): `.ctor()`, `DropDown` (6), `DropDownClosed`, `DropDownDirection`, `DropDownItemClicked` (3), `DropDownItems` (58), `DropDownLocation`, `DropDownOpened`, `DropDownOpening` (5), `HasDropDownItems`, `HideDropDown()`, `OnDropDownClosed(EventArgs)`, `OnDropDownHide(EventArgs)`, `OnDropDownItemClicked(ToolStripItemClickedEventArgs)`, `OnDropDownOpened(EventArgs)`, `OnDropDownShow(EventArgs)`, `ShowDropDown()`

#### `ToolStripDropDownItemAccessibleObject`

missing: no `ToolStripDropDownItemAccessibleObject` in NativeForms; missing ones: Accessibility objects (#269)

Missing (1): every member

#### `ToolStripDropDownMenu` (2)

mapped: → `ToolStripDropDownMenu`; missing ones: ToolStrip, menus and their renderers (#761)

Missing (1):

- `LayoutStyle`

Mapped (3): `.ctor()`, `ShowCheckMargin` (1), `ShowImageMargin` (1)

#### `ToolStripGripDisplayStyle`

mapped: → `ToolStripGripDisplayStyle`

Mapped (2): every member

#### `ToolStripGripRenderEventArgs` (2)

mapped: → `ToolStripGripRenderEventArgs`; missing ones: ToolStrip, menus and their renderers (#761)

Missing (1):

- `.ctor(Graphics, ToolStrip)`

Mapped (3): `GripBounds` (1), `GripDisplayStyle`, `GripStyle` (1)

#### `ToolStripGripRenderEventHandler`

mapped: → `System.EventHandler<ToolStripGripRenderEventArgs>`

#### `ToolStripGripStyle` (8)

mapped: → `ToolStripGripStyle`

Mapped (2): every member; used: `Hidden` (7), `Visible` (1)

#### `ToolStripItem` (119)

mapped: → `ToolStripItem`; missing ones: ToolStrip, menus and their renderers (#761)

Missing (65):

- `AccessibilityObject`, `AccessibleDefaultActionDescription`, `AllowDrop` (3), `Anchor`, `CanSelect`, `CreateAccessibilityInstance()`, `DefaultMargin`, `DefaultPadding`, `DefaultSize` (1), `DismissWhenClicked`, `DoDragDrop(object, DragDropEffects)`, `DoDragDrop(object, DragDropEffects, Bitmap, Point, bool)` (3), `Dock`, `DragDrop`, `DragEnter` (3), `DragLeave`, `DragOver`, `GetCurrentParent()`, `GetPreferredSize(Size)` (1), `GiveFeedback`, `Invalidate()` (1), `Invalidate(Rectangle)`, `IsDisposed`, `IsInputChar(char)`, `IsInputKey(Keys)`, `OnBoundsChanged()`, `OnDragDrop(DragEventArgs)`, `OnDragEnter(DragEventArgs)`, `OnDragLeave(EventArgs)`, `OnDragOver(DragEventArgs)`, `OnFontChanged(EventArgs)`, `OnGiveFeedback(GiveFeedbackEventArgs)`, `OnLayout(LayoutEventArgs)`, `OnOwnerFontChanged(EventArgs)`, `OnParentBackColorChanged(EventArgs)`, `OnParentChanged(ToolStrip, ToolStrip)`, `OnParentEnabledChanged(EventArgs)`, `OnParentForeColorChanged(EventArgs)`, `OnParentRightToLeftChanged(EventArgs)`, `OnQueryContinueDrag(QueryContinueDragEventArgs)`, `OnRequestCommandExecute(EventArgs)`, `Parent`, `ProcessCmdKey(ref Message, Keys)`, `ProcessDialogKey(Keys)`, `ProcessMnemonic(char)`, `QueryContinueDrag`, `Renderer`, `ResetBackColor()`, `ResetDisplayStyle()`, `ResetFont()`, `ResetForeColor()`, `ResetImage()`, `ResetMargin()`, `ResetPadding()`, `ResetRightToLeft()`, `ResetTextDirection()`, `Select()` (1), `SetBounds(Rectangle)`, `SetVisibleCore(bool)`, `ShowKeyboardCues`
- `DefaultAutoToolTip`, `DefaultDisplayStyle`: NativeForms has a property of that name
- `.ctor(string, Image, EventHandler)`, `.ctor(string, Image, EventHandler, string)`: NativeForms' constructors are protected
- `Owner (set)`: an assignment: NativeForms has no setter

Mapped (99): `.ctor()`, `AccessibleDescription`, `AccessibleName`, `AccessibleRole` (1), `Alignment` (19), `AutoSize` (17), `AutoToolTip` (9), `Available`, `AvailableChanged`, `BackColor` (5), `BackColorChanged`, `BackgroundImage`, `BackgroundImageLayout`, `Bounds` (16), `Click` (241), `Command`, `CommandCanExecuteChanged`, `CommandChanged`, `CommandParameter`, `CommandParameterChanged`, `ContentRectangle` (8), `DisplayStyle` (75), `DisplayStyleChanged`, `DoubleClick`, `DoubleClickEnabled`, `Enabled` (123), `EnabledChanged`, `Font` (7), `ForeColor` (24), `ForeColorChanged`, `Height` (7), `Image` (164), `ImageAlign`, `ImageIndex` (10), `ImageKey` (1), `ImageScaling` (20), `ImageTransparentColor` (89), `IsOnDropDown` (5), `IsOnOverflow`, `LocationChanged`, `Margin` (12), `MergeAction` (1), `MergeIndex` (5), `MouseDown` (3), `MouseEnter`, `MouseHover`, `MouseLeave`, `MouseMove`, `MouseUp` (3), `Name` (445), `OnAvailableChanged(EventArgs)`, `OnBackColorChanged(EventArgs)`, `OnClick(EventArgs)`, `OnCommandCanExecuteChanged(EventArgs)`, `OnCommandChanged(EventArgs)`, `OnCommandParameterChanged(EventArgs)`, `OnDisplayStyleChanged(EventArgs)`, `OnDoubleClick(EventArgs)`, `OnEnabledChanged(EventArgs)`, `OnForeColorChanged(EventArgs)`, `OnLocationChanged(EventArgs)`, `OnMouseDown(MouseEventArgs)`, `OnMouseEnter(EventArgs)`, `OnMouseHover(EventArgs)`, `OnMouseLeave(EventArgs)`, `OnMouseMove(MouseEventArgs)`, `OnMouseUp(MouseEventArgs)`, `OnOwnerChanged(EventArgs)`, `OnPaint(PaintEventArgs)`, `OnRightToLeftChanged(EventArgs)`, `OnSelectedChanged(EventArgs)`, `OnTextChanged(EventArgs)`, `OnVisibleChanged(EventArgs)`, `Overflow`, `Owner` (1), `OwnerChanged`, `OwnerItem`, `Padding` (1), `Paint`, `PerformClick()` (6), `Placement`, `Pressed` (8), `QueryAccessibilityHelp`, `RightToLeft`, `RightToLeftAutoMirrorImage`, `RightToLeftChanged`, `Selected` (18), `SelectedChanged`, `Size` (448), `Tag` (114), `Text` (432), `TextAlign` (6), `TextChanged` (1), `TextDirection`, `TextImageRelation`, `ToolTipText` (30), `Visible` (7), `VisibleChanged`, `Width` (6)

#### `ToolStripItem.ToolStripItemAccessibleObject`

missing: no `ToolStripItem.ToolStripItemAccessibleObject` in NativeForms; missing ones: Accessibility objects (#269)

Missing (2): every member

#### `ToolStripItemAlignment` (20)

mapped: → `ToolStripItemAlignment`

Mapped (2): every member; used: `Left` (1), `Right` (19)

#### `ToolStripItemClickedEventArgs` (8)

mapped: → `ToolStripItemClickedEventArgs`

Mapped (2): every member; used: `ClickedItem` (17)

#### `ToolStripItemClickedEventHandler` (1)

mapped: → `System.EventHandler<ToolStripItemClickedEventArgs>`

#### `ToolStripItemCollection` (2)

mapped: → `ToolStripItemCollection`; missing ones: ToolStrip, menus and their renderers (#761)

Missing (1):

- `.ctor(ToolStrip, ToolStripItem[])`: NativeForms' constructors take other arguments

Mapped (20): `Add(Image)`, `Add(ToolStripItem)` (34), `Add(string)` (2), `Add(string, Image)` (4), `Add(string, Image, EventHandler)` (5), `AddRange(ToolStripItemCollection)` (1), `AddRange(params ToolStripItem[])` (87), `Clear()` (12), `Contains(ToolStripItem)`, `ContainsKey(string)`, `CopyTo(ToolStripItem[], int)`, `Find(string, bool)`, `IndexOf(ToolStripItem)`, `IndexOfKey(string)`, `Insert(int, ToolStripItem)`, `Remove(ToolStripItem)` (1), `RemoveAt(int)`, `RemoveByKey(string)` (1), `this[int]` (1), `this[string]`

#### `ToolStripItemDisplayStyle` (75)

mapped: → `ToolStripItemDisplayStyle`

Mapped (4): every member; used: `Image` (61), `ImageAndText` (1), `Text` (13)

#### `ToolStripItemEventArgs`

mapped: → `ToolStripItemEventArgs`

Mapped (2): every member

#### `ToolStripItemEventHandler`

mapped: → `System.EventHandler<ToolStripItemEventArgs>`

#### `ToolStripItemImageRenderEventArgs` (3)

mapped: → `ToolStripItemImageRenderEventArgs`; missing ones: ToolStrip, menus and their renderers (#761)

Missing (2):

- `.ctor(Graphics, ToolStripItem, Image, Rectangle)`, `.ctor(Graphics, ToolStripItem, Rectangle)`

Mapped (2): `Image` (6), `ImageRectangle` (13)

#### `ToolStripItemImageRenderEventHandler`

mapped: → `System.EventHandler<ToolStripItemImageRenderEventArgs>`

#### `ToolStripItemImageScaling` (20)

mapped: → `ToolStripItemImageScaling`

Mapped (2): every member; used: `None` (17), `SizeToFit` (3)

#### `ToolStripItemOverflow`

mapped: → `ToolStripItemOverflow`

Mapped (3): every member

#### `ToolStripItemPlacement`

mapped: → `ToolStripItemPlacement`

Mapped (3): every member

#### `ToolStripItemRenderEventArgs` (9)

mapped: → `ToolStripItemRenderEventArgs`; missing ones: ToolStrip, menus and their renderers (#761)

Missing (1):

- `.ctor(Graphics, ToolStripItem)`

Mapped (3): `Graphics` (23), `Item` (73), `ToolStrip` (4)

#### `ToolStripItemRenderEventHandler`

mapped: → `System.EventHandler<ToolStripItemRenderEventArgs>`

#### `ToolStripItemTextRenderEventArgs` (3)

mapped: → `ToolStripItemTextRenderEventArgs`; missing ones: ToolStrip, menus and their renderers (#761)

Missing (7):

- `.ctor(Graphics, ToolStripItem, string, Rectangle, Color, Font, ContentAlignment)`, `.ctor(Graphics, ToolStripItem, string, Rectangle, Color, Font, TextFormatFlags)`, `TextFormat` (1)
- `Text (set)`, `TextDirection (set)`, `TextFont (set)`, `TextRectangle (set)`: an assignment: NativeForms has no setter

Mapped (5): `Text` (4), `TextColor`, `TextDirection`, `TextFont` (1), `TextRectangle` (2)

#### `ToolStripItemTextRenderEventHandler`

mapped: → `System.EventHandler<ToolStripItemTextRenderEventArgs>`

#### `ToolStripLabel` (10)

mapped: → `ToolStripLabel`; missing ones: ToolStrip, menus and their renderers (#761)

Missing (4):

- `.ctor(string, Image)`, `.ctor(string, Image, bool)`, `.ctor(string, Image, bool, EventHandler)`, `.ctor(string, Image, bool, EventHandler, string)`: NativeForms' constructors take other arguments

Mapped (9): `.ctor()` (5), `.ctor(Image)`, `.ctor(string)`, `ActiveLinkColor`, `IsLink` (1), `LinkBehavior`, `LinkColor`, `LinkVisited`, `VisitedLinkColor`

#### `ToolStripLayoutStyle` (5)

mapped: → `ToolStripLayoutStyle`

Mapped (5): every member; used: `HorizontalStackWithOverflow` (3), `VerticalStackWithOverflow` (2)

#### `ToolStripManager` (4)

mapped: → `ToolStripManager`; missing ones: ToolStrip, menus and their renderers (#761)

Missing (4):

- `LoadSettings(Form)`, `LoadSettings(Form, string)`, `SaveSettings(Form)`, `SaveSettings(Form, string)`

Mapped (12): `FindToolStrip(string)`, `IsShortcutDefined(Keys)`, `IsValidShortcut(Keys)`, `Merge(ToolStrip, ToolStrip)`, `Merge(ToolStrip, string)`, `RenderMode` (2), `Renderer` (2), `RendererChanged`, `RevertMerge(ToolStrip)`, `RevertMerge(ToolStrip, ToolStrip)`, `RevertMerge(string)`, `VisualStylesEnabled`

#### `ToolStripManagerRenderMode` (3)

mapped: → `ToolStripRenderMode`

Mapped (3): every member; used: `Custom` (1)

#### `ToolStripMenuItem` (583)

mapped: → `ToolStripMenuItem`; missing ones: ToolStrip, menus and their renderers (#761)

Missing (1):

- `IsMdiWindowListEntry`

Rewritten (2):

- `OnCheckStateChanged(EventArgs)`: an override runs from the `CheckStateChanged` event
- `OnCheckedChanged(EventArgs)`: an override runs from the `CheckedChanged` event

Mapped (17): `.ctor()` (264), `.ctor(Image)`, `.ctor(string)` (3), `.ctor(string, Image)`, `.ctor(string, Image, EventHandler)` (6), `.ctor(string, Image, EventHandler, Keys)`, `.ctor(string, Image, EventHandler, string)`, `.ctor(string, Image, params ToolStripItem[])`, `CheckOnClick` (18), `CheckState` (23), `CheckStateChanged`, `Checked` (73), `CheckedChanged` (6), `Overflow`, `ShortcutKeyDisplayString`, `ShortcutKeys` (35), `ShowShortcutKeys`

#### `ToolStripOverflow` (1)

missing: no `ToolStripOverflow` in NativeForms; missing ones: ToolStrip, menus and their renderers (#761)

Missing (1): every member

#### `ToolStripOverflowButton`

missing: no `ToolStripOverflowButton` in NativeForms; missing ones: ToolStrip, menus and their renderers (#761)

Mapped (1): every member

#### `ToolStripPanel`

missing: no `ToolStripPanel` in NativeForms; missing ones: ToolStripContainer and its panels (#349)

Missing (17):

- `.ctor()`, `AutoSizeChanged`, `BeginInit()`, `EndInit()`, `Join(ToolStrip)`, `Join(ToolStrip, Point)`, `Join(ToolStrip, int)`, `Join(ToolStrip, int, int)`, `Locked`, `OnRendererChanged(EventArgs)`, `Orientation`, `PointToRow(Point)`, `RenderMode`, `Renderer`, `RendererChanged`, `RowMargin`, `Rows`

Mapped (7): `AutoScrollMargin`, `AutoScrollMinSize`, `TabIndex`, `TabIndexChanged`, `TabStop`, `TabStopChanged`, `TextChanged`

#### `ToolStripPanel.ToolStripPanelRowCollection`

missing: no `ToolStripPanelRowCollection` in NativeForms; missing ones: ToolStripContainer and its panels (#349)

Missing (13): every member

#### `ToolStripPanelRenderEventArgs`

missing: no `ToolStripPanelRenderEventArgs` in NativeForms; missing ones: ToolStripContainer and its panels (#349)

Missing (4): every member

#### `ToolStripPanelRenderEventHandler`

missing: no `System.EventHandler<ToolStripPanelRenderEventArgs>` in NativeForms; missing ones: ToolStripContainer and its panels (#349)

#### `ToolStripPanelRow`

missing: no `ToolStripPanelRow` in NativeForms; missing ones: ToolStripContainer and its panels (#349)

Missing (17): every member

#### `ToolStripProfessionalRenderer` (5)

mapped: → `ToolStripProfessionalRenderer`

Mapped (4): every member; used: `.ctor()` (1), `.ctor(ProfessionalColorTable)` (1), `ColorTable` (16), `RoundedEdges` (1)

#### `ToolStripProgressBar` (8)

mapped: → `ToolStripProgressBarItem`; missing ones: ToolStrip, menus and their renderers (#761)

Missing (2):

- `ProgressBar`
- `.ctor(string)`: NativeForms' constructors take other arguments

Rewritten (5):

- `KeyDown`, `KeyPress`, `KeyUp`, `Validated`, `Validating`: dropped: A progress bar takes no focus or keys; WinForms hides the event too.

Mapped (15): `.ctor()` (4), `Increment(int)`, `LocationChanged`, `MarqueeAnimationSpeed`, `Maximum` (1), `Minimum`, `OnRightToLeftLayoutChanged(EventArgs)`, `OwnerChanged`, `PerformStep()`, `RightToLeftLayout`, `RightToLeftLayoutChanged`, `Step`, `Style`, `TextChanged`, `Value` (6)

#### `ToolStripRenderEventArgs` (11)

mapped: → `ToolStripRenderEventArgs`; missing ones: ToolStrip, menus and their renderers (#761)

Missing (3):

- `.ctor(Graphics, ToolStrip)`, `.ctor(Graphics, ToolStrip, Rectangle, Color)`, `ConnectedArea`

Mapped (4): `AffectedBounds` (11), `BackColor`, `Graphics` (9), `ToolStrip` (15)

#### `ToolStripRenderEventHandler`

mapped: → `System.EventHandler<ToolStripRenderEventArgs>`

#### `ToolStripRenderMode` (20)

mapped: → `ToolStripRenderMode`

Mapped (4): every member; used: `Custom` (7), `ManagerRenderMode` (3), `Professional` (4), `System` (3)

#### `ToolStripRenderer` (9)

mapped: → `ToolStripRenderer`; missing ones: ToolStrip, menus and their renderers (#761)

Missing (45):

- `CreateDisabledImage(Image)`, `DrawImageMargin(ToolStripRenderEventArgs)`, `DrawItemCheck(ToolStripItemImageRenderEventArgs)`, `DrawLabelBackground(ToolStripItemRenderEventArgs)`, `DrawMenuItemBackground(ToolStripItemRenderEventArgs)`, `DrawStatusStripSizingGrip(ToolStripRenderEventArgs)`, `DrawToolStripContentPanelBackground(ToolStripContentPanelRenderEventArgs)`, `DrawToolStripPanelBackground(ToolStripPanelRenderEventArgs)`, `DrawToolStripStatusLabelBackground(ToolStripItemRenderEventArgs)`, `Initialize(ToolStrip)` (4), `InitializeContentPanel(ToolStripContentPanel)`, `InitializeItem(ToolStripItem)` (4), `InitializePanel(ToolStripPanel)`, `Offset2X`, `Offset2Y`, `OnRenderImageMargin(ToolStripRenderEventArgs)` (3), `OnRenderItemCheck(ToolStripItemImageRenderEventArgs)` (2), `OnRenderLabelBackground(ToolStripItemRenderEventArgs)`, `OnRenderMenuItemBackground(ToolStripItemRenderEventArgs)` (5), `OnRenderStatusStripSizingGrip(ToolStripRenderEventArgs)` (1), `OnRenderToolStripContentPanelBackground(ToolStripContentPanelRenderEventArgs)`, `OnRenderToolStripPanelBackground(ToolStripPanelRenderEventArgs)`, `OnRenderToolStripStatusLabelBackground(ToolStripItemRenderEventArgs)`, `RenderArrow`, `RenderButtonBackground`, `RenderDropDownButtonBackground`, `RenderGrip`, `RenderImageMargin`, `RenderItemBackground`, `RenderItemCheck`, `RenderItemImage`, `RenderItemText`, `RenderLabelBackground`, `RenderMenuItemBackground`, `RenderOverflowButtonBackground`, `RenderSeparator`, `RenderSplitButtonBackground`, `RenderStatusStripSizingGrip`, `RenderToolStripBackground`, `RenderToolStripBorder`, `RenderToolStripContentPanelBackground`, `RenderToolStripPanelBackground`, `RenderToolStripStatusLabelBackground`, `ScaleArrowOffsetsIfNeeded()`, `ScaleArrowOffsetsIfNeeded(int)`

Mapped (25): `.ctor()`, `DrawArrow(ToolStripArrowRenderEventArgs)`, `DrawButtonBackground(ToolStripItemRenderEventArgs)`, `DrawDropDownButtonBackground(ToolStripItemRenderEventArgs)`, `DrawGrip(ToolStripGripRenderEventArgs)`, `DrawItemBackground(ToolStripItemRenderEventArgs)`, `DrawItemImage(ToolStripItemImageRenderEventArgs)`, `DrawItemText(ToolStripItemTextRenderEventArgs)`, `DrawOverflowButtonBackground(ToolStripItemRenderEventArgs)`, `DrawSeparator(ToolStripSeparatorRenderEventArgs)`, `DrawSplitButton(ToolStripItemRenderEventArgs)`, `DrawToolStripBackground(ToolStripRenderEventArgs)`, `DrawToolStripBorder(ToolStripRenderEventArgs)`, `OnRenderArrow(ToolStripArrowRenderEventArgs)` (6), `OnRenderButtonBackground(ToolStripItemRenderEventArgs)` (3), `OnRenderDropDownButtonBackground(ToolStripItemRenderEventArgs)` (1), `OnRenderGrip(ToolStripGripRenderEventArgs)` (2), `OnRenderItemBackground(ToolStripItemRenderEventArgs)`, `OnRenderItemImage(ToolStripItemImageRenderEventArgs)` (1), `OnRenderItemText(ToolStripItemTextRenderEventArgs)` (3), `OnRenderOverflowButtonBackground(ToolStripItemRenderEventArgs)` (3), `OnRenderSeparator(ToolStripSeparatorRenderEventArgs)` (6), `OnRenderSplitButtonBackground(ToolStripItemRenderEventArgs)`, `OnRenderToolStripBackground(ToolStripRenderEventArgs)` (7), `OnRenderToolStripBorder(ToolStripRenderEventArgs)` (7)

#### `ToolStripSeparator` (121)

mapped: → `ToolStripSeparator`

Mapped (16): every member; used: `.ctor()` (62)

#### `ToolStripSeparatorRenderEventArgs` (5)

mapped: → `ToolStripSeparatorRenderEventArgs`; missing ones: ToolStrip, menus and their renderers (#761)

Missing (1):

- `.ctor(Graphics, ToolStripSeparator, bool)`

Mapped (1): `Vertical` (1)

#### `ToolStripSeparatorRenderEventHandler`

mapped: → `System.EventHandler<ToolStripSeparatorRenderEventArgs>`

#### `ToolStripSplitButton` (10)

mapped: → `ToolStripSplitButton`; missing ones: ToolStrip, menus and their renderers (#761)

Missing (5):

- `OnButtonDoubleClick(EventArgs)`: NativeForms has a method of that name
- `.ctor(string, Image)`, `.ctor(string, Image, EventHandler)`, `.ctor(string, Image, EventHandler, string)`, `.ctor(string, Image, params ToolStripItem[])`: NativeForms' constructors take other arguments

Rewritten (1):

- `OnDefaultItemChanged(EventArgs)`: an override runs from the `DefaultItemChanged` event

Mapped (19): `.ctor()` (5), `.ctor(Image)`, `.ctor(string)`, `AutoToolTip`, `ButtonBounds`, `ButtonClick` (2), `ButtonDoubleClick`, `ButtonPressed`, `ButtonSelected`, `DefaultItem`, `DefaultItemChanged`, `DropDownButtonBounds`, `DropDownButtonPressed`, `DropDownButtonSelected`, `DropDownButtonWidth`, `OnButtonClick(EventArgs)`, `PerformButtonClick()`, `ResetDropDownButtonWidth()`, `SplitterBounds`

#### `ToolStripSplitButton.ToolStripSplitButtonAccessibleObject`

missing: no `ToolStripSplitButton.ToolStripSplitButtonAccessibleObject` in NativeForms; missing ones: Accessibility objects (#269)

Missing (1): every member

#### `ToolStripStatusLabel` (28)

mapped: → `ToolStripStatusLabel`; missing ones: ToolStrip, menus and their renderers (#761)

Missing (2):

- `.ctor(string, Image)`, `.ctor(string, Image, EventHandler, string)`: NativeForms' constructors take other arguments

Mapped (9): `.ctor()` (14), `.ctor(Image)`, `.ctor(string)`, `.ctor(string, Image, EventHandler)`, `Alignment`, `BorderSides`, `BorderStyle`, `LiveSetting`, `Spring` (3)

#### `ToolStripStatusLabelBorderSides`

mapped: → `ToolStripStatusLabelBorderSides`

Mapped (6): every member

#### `ToolStripSystemRenderer`

mapped: → `ToolStripSystemRenderer`

Mapped (1): every member

#### `ToolStripTextBox` (6)

mapped: → `ToolStripTextBox`; missing ones: ToolStrip, menus and their renderers (#761)

Missing (8):

- `GetCharFromPosition(Point)`, `GetCharIndexFromPosition(Point)`, `GetFirstCharIndexFromLine(int)`, `GetFirstCharIndexOfCurrentLine()`, `GetLineFromCharIndex(int)`, `GetPositionFromCharIndex(int)`
- `.ctor(string)`: NativeForms' constructors take other arguments
- `AutoCompleteCustomSource (set)`: an assignment: NativeForms has no setter

Out of scope (1):

- `.ctor(Control)`: hidden from code in WinForms (`[EditorBrowsable(Never)]`): an inherited member re-declared only to retire it on strips, drop-downs and items, where it does not apply

Rewritten (7):

- `OnAcceptsTabChanged(EventArgs)`: an override runs from the `AcceptsTabChanged` event
- `OnBorderStyleChanged(EventArgs)`: an override runs from the `BorderStyleChanged` event
- `OnHideSelectionChanged(EventArgs)`: an override runs from the `HideSelectionChanged` event
- `OnModifiedChanged(EventArgs)`: an override runs from the `ModifiedChanged` event
- `OnMultilineChanged(EventArgs)`: an override runs from the `MultilineChanged` event
- `OnReadOnlyChanged(EventArgs)`: an override runs from the `ReadOnlyChanged` event
- `Lines`: translated: The lines are the text split at its line breaks, and joined with Environment.NewLine, as in WinForms.

Mapped (40): `.ctor()` (3), `AcceptsReturn` (1), `AcceptsTab`, `AcceptsTabChanged`, `AppendText(string)`, `AutoCompleteCustomSource`, `AutoCompleteMode`, `AutoCompleteSource`, `BorderStyle`, `BorderStyleChanged`, `CanUndo`, `CharacterCasing`, `Clear()`, `ClearUndo()`, `Copy()`, `Cut()`, `DeselectAll()`, `HideSelection`, `HideSelectionChanged`, `MaxLength`, `Modified`, `ModifiedChanged`, `Multiline`, `MultilineChanged`, `Paste()`, `ReadOnly`, `ReadOnlyChanged`, `ScrollToCaret()`, `Select(int, int)`, `SelectAll()`, `SelectedText`, `SelectionLength`, `SelectionStart`, `ShortcutsEnabled`, `TextBox`, `TextBoxTextAlign`, `TextBoxTextAlignChanged`, `TextLength`, `Undo()`, `WordWrap`

#### `ToolStripTextDirection`

mapped: → `ToolStripTextDirection`

Mapped (4): every member

#### `ToolTip` (51)

mapped: → `ToolTip`; missing ones: Application, input and system services (#769)

Missing (10):

- `CanExtend(object)`, `RemoveAll()`, `Show(string, IWin32Window)`, `Show(string, IWin32Window, Point)` (2), `Show(string, IWin32Window, Point, int)`, `Show(string, IWin32Window, int)`, `Show(string, IWin32Window, int, int)`, `Show(string, IWin32Window, int, int, int)` (2), `StopTimer()`
- `Hide(IWin32Window)` (2): NativeForms has it with other parameters

Out of scope (1):

- `CreateParams`: Win32 window class and style bits; each backend creates its own native widgets

Rewritten (2):

- `ShowAlways` (4): dropped: Tips always show, over an inactive form too, which is what ShowAlways = true asks for; the designer writes nothing for the default.
- `.ctor(IContainer)` (23): in `InitializeComponent`: created, then added to the form's component container

Mapped (20): `.ctor()` (2), `Active` (10), `AutoPopDelay` (4), `AutomaticDelay` (2), `BackColor`, `Draw`, `ForeColor`, `GetToolTip(Control)` (6), `InitialDelay` (3), `IsBalloon` (2), `OwnerDraw`, `Popup` (2), `ReshowDelay` (3), `SetToolTip(Control, string)` (48), `StripAmpersands`, `Tag`, `ToolTipIcon` (1), `ToolTipTitle` (4), `UseAnimation` (1), `UseFading` (1)

#### `ToolTipIcon` (9)

mapped: → `ToolTipIcon`

Mapped (4): every member; used: `Error` (1), `Info` (4), `Warning` (1)

#### `TrackBar` (8)

mapped: → `TrackBar`; missing ones: Remaining controls and types (#771)

Missing (4):

- `BeginInit()`, `EndInit()`, `ImeModeChanged`, `SetRange(int, int)`

Rewritten (1):

- `ImeMode`: dropped: The platform's input method handles text entry; NativeForms has no per-control IME mode.

Mapped (29): `.ctor()` (3), `AutoSizeChanged`, `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `Click`, `DoubleClick`, `FontChanged`, `ForeColorChanged`, `LargeChange`, `Maximum` (9), `Minimum` (8), `MouseClick`, `MouseDoubleClick`, `OnRightToLeftLayoutChanged(EventArgs)`, `OnScroll(EventArgs)`, `OnValueChanged(EventArgs)`, `Orientation` (3), `Padding`, `PaddingChanged`, `Paint`, `RightToLeftLayout` (1), `RightToLeftLayoutChanged`, `Scroll` (1), `SmallChange`, `TextChanged`, `TickFrequency` (2), `TickStyle` (6), `Value` (13), `ValueChanged` (4)

#### `TrackBarRenderer`

missing: no `TrackBarRenderer` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (15): every member

#### `TreeNode` (204)

mapped: → `TreeNode`

Out of scope (4):

- `Deserialize(SerializationInfo, StreamingContext)`, `Serialize(SerializationInfo, StreamingContext)`: binary serialization, obsolete in .NET (SYSLIB0051)
- `FromHandle(TreeView, nint)`, `Handle`: the Win32 tree item handle (HTREEITEM); a NativeForms tree paints its nodes itself and has none

Mapped (49): `.ctor()`, `.ctor(SerializationInfo, StreamingContext)`, `.ctor(string)` (6), `.ctor(string, TreeNode[])` (8), `.ctor(string, int, int)` (55), `.ctor(string, int, int, TreeNode[])` (7), `BackColor`, `BeginEdit()`, `Bounds`, `Checked` (4), `Clone()`, `Collapse()`, `Collapse(bool)`, `ContextMenuStrip`, `EndEdit(bool)`, `EnsureVisible()`, `Expand()`, `ExpandAll()`, `FirstNode`, `ForeColor` (5), `FullPath`, `GetNodeCount(bool)`, `ImageIndex` (68), `ImageKey`, `Index` (1), `IsEditing`, `IsExpanded`, `IsSelected`, `IsVisible`, `LastNode`, `Level`, `Name` (72), `NextNode`, `NextVisibleNode`, `NodeFont`, `Nodes` (6), `Parent`, `PrevNode`, `PrevVisibleNode`, `Remove()`, `SelectedImageIndex` (68), `SelectedImageKey`, `StateImageIndex`, `StateImageKey`, `Tag` (31), `Text` (72), `Toggle()`, `ToolTipText`, `TreeView`

#### `TreeNodeCollection` (2)

mapped: → `TreeNodeCollection`

Mapped (30): every member; used: `Add(TreeNode)` (4), `Add(string)` (1), `AddRange(params TreeNode[])` (3), `Clear()` (1), `Count` (2), `this[int]` (14)

#### `TreeNodeConverter`

out of scope: a TypeConverter for the Visual Studio property grid and CodeDOM serializer; the NativeForms designer reads and writes columns, items, nodes and image indexes itself, without TypeDescriptor

Out of scope (1):

- `.ctor()`: a TypeConverter for the Visual Studio property grid and CodeDOM serializer; the NativeForms designer reads and writes columns, items, nodes and image indexes itself, without TypeDescriptor

#### `TreeNodeMouseClickEventArgs`

mapped: → `TreeNodeMouseClickEventArgs`

Mapped (2): every member

#### `TreeNodeMouseClickEventHandler`

mapped: → `System.EventHandler<TreeNodeMouseClickEventArgs>`

#### `TreeNodeMouseHoverEventArgs`

mapped: → `TreeNodeMouseHoverEventArgs`

Mapped (2): every member

#### `TreeNodeMouseHoverEventHandler`

mapped: → `System.EventHandler<TreeNodeMouseHoverEventArgs>`

#### `TreeNodeStates`

mapped: → `TreeNodeStates`

Mapped (9): every member

#### `TreeView` (14)

mapped: → `TreeView`

Out of scope (1):

- `GetItemRenderStyles(TreeNode, int)`: the Win32 custom-draw hook (NM_CUSTOMDRAW) for a node's colours and font; set the node's ForeColor, BackColor and NodeFont, or draw it in DrawNode

Mapped (78): `.ctor()` (6), `AfterCheck` (1), `AfterCollapse` (2), `AfterExpand` (2), `AfterLabelEdit`, `AfterSelect` (2), `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `BeforeCheck`, `BeforeCollapse`, `BeforeExpand`, `BeforeLabelEdit`, `BeforeSelect`, `BeginUpdate()` (2), `BorderStyle` (2), `CheckBoxes` (2), `CollapseAll()`, `DrawMode`, `DrawNode`, `EndUpdate()` (2), `ExpandAll()` (1), `FullRowSelect`, `GetNodeAt(Point)`, `GetNodeAt(int, int)`, `GetNodeCount(bool)`, `HideSelection` (3), `HitTest(Point)`, `HitTest(int, int)`, `HotTracking` (2), `ImageIndex` (3), `ImageKey`, `ImageList` (4), `Indent` (3), `ItemDrag`, `ItemHeight`, `LabelEdit`, `LineColor`, `NodeMouseClick`, `NodeMouseDoubleClick`, `NodeMouseHover`, `Nodes` (23), `OnAfterCheck(TreeViewEventArgs)`, `OnAfterCollapse(TreeViewEventArgs)`, `OnAfterExpand(TreeViewEventArgs)`, `OnAfterLabelEdit(NodeLabelEditEventArgs)`, `OnAfterSelect(TreeViewEventArgs)`, `OnBeforeCheck(TreeViewCancelEventArgs)`, `OnBeforeCollapse(TreeViewCancelEventArgs)`, `OnBeforeExpand(TreeViewCancelEventArgs)`, `OnBeforeLabelEdit(NodeLabelEditEventArgs)`, `OnBeforeSelect(TreeViewCancelEventArgs)`, `OnDrawNode(DrawTreeNodeEventArgs)`, `OnItemDrag(ItemDragEventArgs)`, `OnNodeMouseClick(TreeNodeMouseClickEventArgs)`, `OnNodeMouseDoubleClick(TreeNodeMouseClickEventArgs)`, `OnNodeMouseHover(TreeNodeMouseHoverEventArgs)`, `OnRightToLeftLayoutChanged(EventArgs)`, `Padding`, `PaddingChanged`, `Paint`, `PathSeparator`, `RightToLeftLayout` (1), `RightToLeftLayoutChanged`, `Scrollable`, `SelectedImageIndex` (3), `SelectedImageKey`, `SelectedNode` (18), `ShowLines` (3), `ShowNodeToolTips` (1), `ShowPlusMinus` (1), `ShowRootLines` (1), `Sort()`, `Sorted`, `StateImageList`, `TextChanged`, `TopNode`, `TreeViewNodeSorter`, `VisibleCount`

#### `TreeViewAction` (1)

mapped: → `TreeViewAction`

Mapped (5): every member; used: `Unknown` (1)

#### `TreeViewCancelEventArgs`

mapped: → `TreeViewCancelEventArgs`

Mapped (3): every member

#### `TreeViewCancelEventHandler`

mapped: → `System.EventHandler<TreeViewCancelEventArgs>`

#### `TreeViewDrawMode`

mapped: → `TreeViewDrawMode`

Mapped (3): every member

#### `TreeViewEventArgs` (7)

mapped: → `TreeViewEventArgs`

Mapped (4): every member; used: `Action` (1), `Node` (18)

#### `TreeViewEventHandler` (6)

mapped: → `System.EventHandler<TreeViewEventArgs>`

#### `TreeViewHitTestInfo`

mapped: → `TreeViewHitTestInfo`

Mapped (3): every member

#### `TreeViewHitTestLocations`

mapped: → `TreeViewHitTestLocations`

Mapped (11): every member

#### `TreeViewImageIndexConverter`

out of scope: a TypeConverter for the Visual Studio property grid and CodeDOM serializer; the NativeForms designer reads and writes columns, items, nodes and image indexes itself, without TypeDescriptor

Out of scope (1):

- `.ctor()`: a TypeConverter for the Visual Studio property grid and CodeDOM serializer; the NativeForms designer reads and writes columns, items, nodes and image indexes itself, without TypeDescriptor

#### `TreeViewImageKeyConverter`

out of scope: a TypeConverter for the Visual Studio property grid and CodeDOM serializer; the NativeForms designer reads and writes columns, items, nodes and image indexes itself, without TypeDescriptor

Out of scope (1):

- `.ctor()`: a TypeConverter for the Visual Studio property grid and CodeDOM serializer; the NativeForms designer reads and writes columns, items, nodes and image indexes itself, without TypeDescriptor

#### `TypeValidationEventArgs`

mapped: → `TypeValidationEventArgs`

Mapped (6): every member

#### `TypeValidationEventHandler`

mapped: → `System.EventHandler<TypeValidationEventArgs>`

#### `UICues`

mapped: → `UICues`

Mapped (7): every member

#### `UICuesEventArgs`

mapped: → `UICuesEventArgs`

Mapped (6): every member

#### `UICuesEventHandler` (1)

mapped: → `System.EventHandler<UICuesEventArgs>`

#### `UnhandledExceptionMode` (1)

mapped: → `UnhandledExceptionMode`

Mapped (3): every member; used: `ThrowException` (1)

#### `UpDownBase`

mapped: → `UpDownBase`; missing ones: Remaining controls and types (#771)

Missing (11):

- `ChangingText`, `DockPadding`, `OnChanged(object, EventArgs)`, `OnTextBoxKeyDown(object, KeyEventArgs)`, `OnTextBoxKeyPress(object, KeyPressEventArgs)`, `OnTextBoxLostFocus(object, EventArgs)` (2), `OnTextBoxResize(object, EventArgs)`, `OnTextBoxTextChanged(object, EventArgs)`
- `Select(int, int)`: NativeForms has it with other parameters
- `.ctor()`: NativeForms' constructors are protected
- `UserEdit (set)`: an assignment: NativeForms has no setter

Rewritten (2):

- `AutoScrollMargin`, `AutoScrollMinSize`: dropped: Only counts while AutoScroll is on, which WinForms hides on an up-down control: it does not scroll its own content.

Mapped (18): `AutoSizeChanged`, `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `BorderStyle`, `DownButton()`, `InterceptArrowKeys`, `MouseEnter`, `MouseHover`, `MouseLeave`, `MouseMove`, `PreferredHeight`, `ReadOnly`, `TextAlign` (1), `UpButton()`, `UpDownAlign`, `UpdateEditText()`, `UserEdit`, `ValidateEditText()`

#### `UpDownEventArgs`

missing: no `UpDownEventArgs` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (2): every member

#### `UpDownEventHandler`

missing: no `System.EventHandler<UpDownEventArgs>` in NativeForms; missing ones: Remaining controls and types (#771)

#### `UserControl` (165)

mapped: → `UserControl`

Mapped (8): every member; used: `BorderStyle` (18), `Load` (98), `OnLoad(EventArgs)` (2)

#### `VScrollBar` (6)

mapped: → `VScrollBar`

Mapped (2): every member; used: `.ctor()` (3)

#### `VScrollProperties`

mapped: → `VScrollProperties`; missing ones: Control, form and layout members (#770)

Missing (1):

- `.ctor(ScrollableControl)`

#### `ValidationConstraints`

mapped: → `ValidationConstraints`

Mapped (6): every member

#### `View` (8)

mapped: → `ListViewView`

Mapped (5): every member; used: `Details` (6), `LargeIcon` (1), `Tile` (1)

#### `WebBrowser` (52)

mapped: → `WebView`; missing ones: WebBrowser and the HTML document (#544)

Missing (32):

- `CanGoBackChanged` (1), `CanGoForwardChanged` (1), `Document`, `DocumentStream`, `DocumentType`, `EncryptionLevel`, `EncryptionLevelChanged`, `GoHome()` (2), `GoSearch()`, `IsBusy` (1), `IsOffline`, `ObjectForScripting`, `OnCanGoBackChanged(EventArgs)`, `OnCanGoForwardChanged(EventArgs)`, `OnEncryptionLevelChanged(EventArgs)`, `OnFileDownload(EventArgs)`, `OnStatusTextChanged(EventArgs)`, `ReadyState`, `ShowPageSetupDialog()` (2), `ShowPrintDialog()` (2), `ShowPrintPreviewDialog()` (2), `ShowPropertiesDialog()` (1), `ShowSaveAsDialog()` (1), `StatusText` (3), `StatusTextChanged` (2), `Version` (1)
- `Navigate(Uri, bool)`, `Navigate(Uri, string)`, `Navigate(Uri, string, byte[], string)`, `Navigate(string, bool)`, `Navigate(string, string)`, `Navigate(string, string, byte[], string)` (1): NativeForms has it with other parameters

Rewritten (3):

- `ScriptErrorsSuppressed` (3): translated: As in Windows Forms it silences every dialog the page opens (alert, confirm, prompt); script errors themselves never show a dialog in these engines.
- `Refresh(WebBrowserRefreshOption)`: translated: Reloads the page; the refresh options are not passed.
- `DocumentText` (2): translated: Setting it shows the HTML; the engines hand a document's text out only asynchronously (ExecuteScriptAsync).

Mapped (31): `.ctor()` (7), `AllowNavigation`, `AllowWebBrowserDrop` (1), `CanGoBack` (1), `CanGoForward` (1), `DocumentCompleted` (1), `DocumentTitle` (4), `DocumentTitleChanged` (1), `FileDownload`, `GoBack()` (1), `GoForward()` (1), `IsWebBrowserContextMenuEnabled` (1), `Navigate(Uri)`, `Navigate(string)` (10), `Navigated` (1), `Navigating` (2), `NewWindow` (1), `OnDocumentCompleted(WebBrowserDocumentCompletedEventArgs)`, `OnDocumentTitleChanged(EventArgs)`, `OnNavigated(WebBrowserNavigatedEventArgs)`, `OnNavigating(WebBrowserNavigatingEventArgs)`, `OnNewWindow(CancelEventArgs)`, `OnProgressChanged(WebBrowserProgressChangedEventArgs)`, `Padding`, `PaddingChanged`, `Print()` (1), `ProgressChanged` (1), `ScrollBarsEnabled` (1), `Stop()` (1), `Url` (10), `WebBrowserShortcutsEnabled` (1)

#### `WebBrowser.WebBrowserSite`

missing: no `WebView.WebBrowserSite` in NativeForms; missing ones: WebBrowser and the HTML document (#544)

Missing (1): every member

#### `WebBrowserBase`

missing: no `WebBrowserBase` in NativeForms; missing ones: WebBrowser and the HTML document (#544)

Missing (2):

- `DrawToBitmap(Bitmap, Rectangle)`, `ImeModeChanged`

Out of scope (6):

- `ActiveXInstance`, `AttachInterfaces(object)`, `CreateSink()`, `CreateWebBrowserSiteBase()`, `DetachInterfaces()`, `DetachSink()`: ActiveX hosting through COM, Windows only; NativeForms hosts no ActiveX controls

Rewritten (2):

- `StyleChanged`: dropped: NativeForms has no ControlStyles (SetStyle, UpdateStyles), so nothing raises the event.
- `ImeMode`: dropped: The platform's input method handles text entry; NativeForms has no per-control IME mode.

Mapped (40): `BackColorChanged`, `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `BindingContextChanged`, `ChangeUICues`, `Click`, `CursorChanged`, `DoubleClick`, `DragDrop`, `DragEnter`, `DragLeave`, `DragOver`, `Enabled`, `EnabledChanged`, `Enter`, `FontChanged`, `ForeColorChanged`, `GiveFeedback`, `HelpRequested`, `KeyDown`, `KeyPress`, `KeyUp`, `Layout`, `Leave`, `MouseCaptureChanged`, `MouseClick`, `MouseDoubleClick`, `MouseDown`, `MouseEnter`, `MouseHover`, `MouseLeave`, `MouseMove`, `MouseUp`, `MouseWheel`, `Paint`, `QueryAccessibilityHelp`, `QueryContinueDrag`, `RightToLeftChanged`, `TextChanged`, `UseWaitCursor`

#### `WebBrowserDocumentCompletedEventArgs`

mapped: → `WebViewNavigatedEventArgs`

Rewritten (1):

- `Url`: a `Uri` of the address `WebView` passes

Mapped (1): `.ctor(Uri)`

#### `WebBrowserDocumentCompletedEventHandler`

mapped: → `System.EventHandler<WebViewNavigatedEventArgs>`

#### `WebBrowserEncryptionLevel`

missing: no `WebBrowserEncryptionLevel` in NativeForms; missing ones: WebBrowser and the HTML document (#544)

Missing (7): every member

#### `WebBrowserNavigatedEventArgs`

mapped: → `WebViewNavigatedEventArgs`

Rewritten (1):

- `Url`: a `Uri` of the address `WebView` passes

Mapped (1): `.ctor(Uri)`

#### `WebBrowserNavigatedEventHandler`

mapped: → `System.EventHandler<WebViewNavigatedEventArgs>`

#### `WebBrowserNavigatingEventArgs` (2)

mapped: → `WebViewNavigatingEventArgs`

Rewritten (1):

- `Url` (5): a `Uri` of the address `WebView` passes

Mapped (2): `.ctor(Uri, string)`, `TargetFrameName`

#### `WebBrowserNavigatingEventHandler`

mapped: → `System.EventHandler<WebViewNavigatingEventArgs>`

#### `WebBrowserProgressChangedEventArgs`

mapped: → `WebViewProgressChangedEventArgs`

Mapped (3): every member

#### `WebBrowserProgressChangedEventHandler`

mapped: → `System.EventHandler<WebViewProgressChangedEventArgs>`

#### `WebBrowserReadyState`

missing: no `WebBrowserReadyState` in NativeForms; missing ones: WebBrowser and the HTML document (#544)

Missing (5): every member

#### `WebBrowserRefreshOption`

missing: no `WebBrowserRefreshOption` in NativeForms; missing ones: WebBrowser and the HTML document (#544)

Missing (4): every member

#### `WebBrowserSiteBase`

out of scope: ActiveX hosting through COM, Windows only; NativeForms hosts no ActiveX controls

Out of scope (2):

- `Dispose()`, `Dispose(bool)`: ActiveX hosting through COM, Windows only; NativeForms hosts no ActiveX controls

#### `WindowsFormsSection`

missing: no `WindowsFormsSection` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (2): every member

#### `WindowsFormsSynchronizationContext`

missing: no `WindowsFormsSynchronizationContext` in NativeForms; missing ones: Application, input and system services (#769)

Missing (4): every member

### System.Windows.Forms.Automation

#### `AutomationLiveSetting`

mapped: → `AutomationLiveSetting`

Mapped (3): every member

#### `AutomationNotificationKind`

missing: no `AutomationNotificationKind` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (5): every member

#### `AutomationNotificationProcessing`

missing: no `AutomationNotificationProcessing` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (5): every member

#### `IAutomationLiveRegion`

missing: no `IAutomationLiveRegion` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (1): every member

### System.Windows.Forms.ComponentModel.Com2Interop

#### `Com2Variant`

out of scope: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

Out of scope (1):

- `.ctor()`: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

#### `ICom2PropertyPageDisplayService`

out of scope: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

Out of scope (1):

- `ShowPropertyPage(string, object, int, Guid, nint)`: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

#### `IComPropertyBrowser`

out of scope: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

Out of scope (7):

- `ComComponentNameChanged`, `DropDownDone()`, `EnsurePendingChangesCommitted()`, `HandleF4()`, `InPropertySet`, `LoadState(RegistryKey)`, `SaveState(RegistryKey)`: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

### System.Windows.Forms.Design

#### `ComponentEditorForm`

out of scope: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

Out of scope (7):

- `.ctor(object, Type[])`, `AutoSizeChanged`, `OnSelChangeSelector(object, TreeViewEventArgs)`, `ShowForm()`, `ShowForm(IWin32Window)`, `ShowForm(IWin32Window, int)`, `ShowForm(int)`: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

#### `ComponentEditorPage`

out of scope: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

Out of scope (29):

- `.ctor()`, `Activate()`, `ApplyChanges()`, `AutoSizeChanged`, `CommitOnDeactivate`, `Component`, `Deactivate()`, `EnterLoadingMode()`, `ExitLoadingMode()`, `FirstActivate`, `GetControl()`, `GetSelectedComponent()`, `Icon`, `IsFirstActivate()`, `IsLoading()`, `IsPageMessage(ref Message)`, `LoadComponent()`, `LoadRequired`, `Loading`, `OnApplyComplete()`, `PageSite`, `ReloadComponent()`, `SaveComponent()`, `SetComponent(IComponent)`, `SetDirty()`, `SetSite(IComponentEditorPageSite)`, `ShowHelp()`, `SupportsHelp()`, `Title`: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

#### `EventsTab`

out of scope: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

Out of scope (1):

- `.ctor(IServiceProvider)`: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

#### `IUIService`

out of scope: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

Out of scope (13):

- `CanShowComponentEditor(object)`, `GetDialogOwnerWindow()`, `SetUIDirty()`, `ShowComponentEditor(object, IWin32Window)`, `ShowDialog(Form)`, `ShowError(Exception)`, `ShowError(Exception, string)`, `ShowError(string)`, `ShowMessage(string)`, `ShowMessage(string, string)`, `ShowMessage(string, string, MessageBoxButtons)`, `ShowToolWindow(Guid)`, `Styles`: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

#### `IWindowsFormsEditorService` (8)

out of scope: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

Out of scope (3):

- `CloseDropDown()` (1), `DropDownControl(Control)` (2), `ShowDialog(Form)`: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

#### `PropertyTab`

out of scope: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

Out of scope (12):

- `.ctor()`, `Bitmap`, `CanExtend(object)`, `Components`, `Dispose()`, `Dispose(bool)`, `GetDefaultProperty(object)`, `GetProperties(ITypeDescriptorContext, object, Attribute[])`, `GetProperties(object)`, `GetProperties(object, Attribute[])`, `HelpKeyword`, `TabName`: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

#### `ToolStripItemDesignerAvailability` (1)

out of scope: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

Out of scope (6):

- `All`, `ContextMenuStrip`, `MenuStrip`, `None`, `StatusStrip`, `ToolStrip` (1): design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

#### `ToolStripItemDesignerAvailabilityAttribute`

out of scope: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

Out of scope (4):

- `.ctor()`, `.ctor(ToolStripItemDesignerAvailability)` (1), `Default`, `ItemAdditionVisibility`: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

#### `WindowsFormsComponentEditor`

out of scope: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

Out of scope (5):

- `.ctor()`, `EditComponent(ITypeDescriptorContext, object, IWin32Window)`, `EditComponent(object, IWin32Window)`, `GetComponentEditorPages()`, `GetInitialComponentEditorPageIndex()`: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

### System.Windows.Forms.Layout

#### `ArrangedElementCollection`

missing: no `ArrangedElementCollection` in NativeForms; missing ones: Control, form and layout members (#770)

Missing (2):

- `IsReadOnly`
- `CopyTo(Array, int)`: NativeForms has it only on `ToolStripItemCollection`

Mapped (2): `Count` (16), `GetEnumerator()`

#### `LayoutEngine`

missing: no `LayoutEngine` in NativeForms; missing ones: Control, form and layout members (#770)

Missing (3): every member

#### `TableLayoutSettingsTypeConverter`

missing: no `TableLayoutSettingsTypeConverter` in NativeForms; missing ones: Control, form and layout members (#770)

Missing (1): every member

### System.Windows.Forms.PropertyGridInternal

#### `IRootGridEntry`

out of scope: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

Out of scope (3):

- `BrowsableAttributes`, `ResetBrowsableAttributes()`, `ShowCategories(bool)`: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

#### `PropertiesTab`

out of scope: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

Out of scope (1):

- `.ctor()`: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

#### `PropertyGridCommands`

out of scope: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

Out of scope (7):

- `.ctor()`, `Commands`, `Description`, `Hide`, `Reset`, `wfcMenuCommand`, `wfcMenuGroup`: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

### System.Windows.Forms.VisualStyles

#### `BackgroundType`

missing: no `BackgroundType` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (3): every member

#### `BooleanProperty`

missing: no `BooleanProperty` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (13): every member

#### `BorderType`

missing: no `BorderType` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (3): every member

#### `CheckBoxState`

missing: no `CheckBoxState` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (12): every member

#### `ColorProperty`

missing: no `ColorProperty` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (23): every member

#### `ComboBoxState`

missing: no `ComboBoxState` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (5): every member

#### `ContentAlignment`

missing: no `ContentAlignment` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (3): every member

#### `EdgeEffects`

missing: no `EdgeEffects` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (5): every member

#### `EdgeStyle`

missing: no `EdgeStyle` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (4): every member

#### `Edges`

missing: no `Edges` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (5): every member

#### `EnumProperty`

missing: no `EnumProperty` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (15): every member

#### `FilenameProperty`

missing: no `FilenameProperty` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (8): every member

#### `FillType`

missing: no `FillType` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (5): every member

#### `FontProperty`

missing: no `FontProperty` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (2): every member

#### `GlyphFontSizingType`

missing: no `GlyphFontSizingType` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (3): every member

#### `GlyphType`

missing: no `GlyphType` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (3): every member

#### `GroupBoxState`

missing: no `GroupBoxState` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (2): every member

#### `HitTestCode`

missing: no `HitTestCode` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (10): every member

#### `HitTestOptions`

missing: no `HitTestOptions` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (10): every member

#### `HorizontalAlign`

missing: no `HorizontalAlign` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (3): every member

#### `IconEffect`

missing: no `IconEffect` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (5): every member

#### `ImageOrientation`

missing: no `ImageOrientation` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (2): every member

#### `ImageSelectType`

missing: no `ImageSelectType` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (3): every member

#### `IntegerProperty`

missing: no `IntegerProperty` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (24): every member

#### `MarginProperty`

missing: no `MarginProperty` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (3): every member

#### `OffsetType`

missing: no `OffsetType` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (14): every member

#### `PointProperty`

missing: no `PointProperty` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (8): every member

#### `PushButtonState`

missing: no `PushButtonState` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (5): every member

#### `RadioButtonState`

missing: no `RadioButtonState` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (8): every member

#### `ScrollBarArrowButtonState`

missing: no `ScrollBarArrowButtonState` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (16): every member

#### `ScrollBarSizeBoxState`

missing: no `ScrollBarSizeBoxState` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (2): every member

#### `ScrollBarState`

missing: no `ScrollBarState` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (4): every member

#### `SizingType`

missing: no `SizingType` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (3): every member

#### `StringProperty`

missing: no `StringProperty` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `TabItemState`

missing: no `TabItemState` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (4): every member

#### `TextBoxState`

missing: no `TextBoxState` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (6): every member

#### `TextMetrics`

missing: no `TextMetrics` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (20): every member

#### `TextMetricsCharacterSet`

missing: no `TextMetricsCharacterSet` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (19): every member

#### `TextMetricsPitchAndFamilyValues`

missing: no `TextMetricsPitchAndFamilyValues` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (4): every member

#### `TextShadowType`

missing: no `TextShadowType` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (3): every member

#### `ThemeSizeType`

missing: no `ThemeSizeType` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (3): every member

#### `ToolBarState`

missing: no `ToolBarState` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (6): every member

#### `TrackBarThumbState`

missing: no `TrackBarThumbState` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (4): every member

#### `TrueSizeScalingType`

missing: no `TrueSizeScalingType` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (3): every member

#### `VerticalAlignment`

missing: no `VerticalAlignment` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (3): every member

#### `VisualStyleElement` (16)

missing: no `VisualStyleElement` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (4): every member; used: `CreateElement(string, int, int)` (4)

#### `VisualStyleElement.Button`

mapped: → `Button`

#### `VisualStyleElement.Button.CheckBox`

mapped: → `CheckBox`; missing ones: Visual styles and control renderers (#763)

Missing (12):

- `CheckedDisabled`, `CheckedHot`, `CheckedNormal`, `CheckedPressed`, `MixedDisabled`, `MixedHot`, `MixedNormal`, `MixedPressed`, `UncheckedDisabled`, `UncheckedHot`, `UncheckedNormal`, `UncheckedPressed`

#### `VisualStyleElement.Button.GroupBox`

mapped: → `GroupBox`; missing ones: Visual styles and control renderers (#763)

Missing (2):

- `Disabled`, `Normal`

#### `VisualStyleElement.Button.PushButton`

missing: no `PushButton` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (5): every member

#### `VisualStyleElement.Button.RadioButton`

mapped: → `RadioButton`; missing ones: Visual styles and control renderers (#763)

Missing (8):

- `CheckedDisabled`, `CheckedHot`, `CheckedNormal`, `CheckedPressed`, `UncheckedDisabled`, `UncheckedHot`, `UncheckedNormal`, `UncheckedPressed`

#### `VisualStyleElement.Button.UserButton`

missing: no `UserButton` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.ComboBox`

mapped: → `ComboBox`

#### `VisualStyleElement.ComboBox.DropDownButton`

mapped: → `DropDownButton`; missing ones: Visual styles and control renderers (#763)

Missing (4):

- `Disabled`, `Hot`, `Normal`, `Pressed`

#### `VisualStyleElement.ExplorerBar`

missing: no `ExplorerBar` in NativeForms; missing ones: Visual styles and control renderers (#763)

#### `VisualStyleElement.ExplorerBar.HeaderBackground`

missing: no `HeaderBackground` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.ExplorerBar.HeaderClose`

missing: no `HeaderClose` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (3): every member

#### `VisualStyleElement.ExplorerBar.HeaderPin`

missing: no `HeaderPin` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (6): every member

#### `VisualStyleElement.ExplorerBar.IEBarMenu`

missing: no `IEBarMenu` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (3): every member

#### `VisualStyleElement.ExplorerBar.NormalGroupBackground`

missing: no `NormalGroupBackground` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.ExplorerBar.NormalGroupCollapse`

missing: no `NormalGroupCollapse` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (3): every member

#### `VisualStyleElement.ExplorerBar.NormalGroupExpand`

missing: no `NormalGroupExpand` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (3): every member

#### `VisualStyleElement.ExplorerBar.NormalGroupHead`

missing: no `NormalGroupHead` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.ExplorerBar.SpecialGroupBackground`

missing: no `SpecialGroupBackground` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.ExplorerBar.SpecialGroupCollapse`

missing: no `SpecialGroupCollapse` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (3): every member

#### `VisualStyleElement.ExplorerBar.SpecialGroupExpand`

missing: no `SpecialGroupExpand` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (3): every member

#### `VisualStyleElement.ExplorerBar.SpecialGroupHead`

missing: no `SpecialGroupHead` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.Header`

missing: no `Header` in NativeForms; missing ones: Visual styles and control renderers (#763)

#### `VisualStyleElement.Header.Item`

missing: no `Item` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (3): every member

#### `VisualStyleElement.Header.ItemLeft`

missing: no `ItemLeft` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (3): every member

#### `VisualStyleElement.Header.ItemRight`

missing: no `ItemRight` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (3): every member

#### `VisualStyleElement.Header.SortArrow`

missing: no `SortArrow` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (2): every member

#### `VisualStyleElement.ListView`

mapped: → `ListView`

#### `VisualStyleElement.ListView.Detail`

missing: no `Detail` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.ListView.EmptyText`

missing: no `EmptyText` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.ListView.Group`

missing: no `Group` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.ListView.Item`

missing: no `Item` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (5): every member

#### `VisualStyleElement.ListView.SortedDetail`

missing: no `SortedDetail` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.Menu`

missing: no `Menu` in NativeForms; missing ones: Visual styles and control renderers (#763)

#### `VisualStyleElement.Menu.BarDropDown`

missing: no `BarDropDown` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.Menu.BarItem`

missing: no `BarItem` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.Menu.Chevron`

missing: no `Chevron` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.Menu.DropDown`

missing: no `DropDown` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.Menu.Item`

missing: no `Item` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (3): every member

#### `VisualStyleElement.Menu.Separator`

missing: no `Separator` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.MenuBand`

missing: no `MenuBand` in NativeForms; missing ones: Visual styles and control renderers (#763)

#### `VisualStyleElement.MenuBand.NewApplicationButton`

missing: no `NewApplicationButton` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (6): every member

#### `VisualStyleElement.MenuBand.Separator`

missing: no `Separator` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.Page`

missing: no `Page` in NativeForms; missing ones: Visual styles and control renderers (#763)

#### `VisualStyleElement.Page.Down`

missing: no `Down` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (4): every member

#### `VisualStyleElement.Page.DownHorizontal`

missing: no `DownHorizontal` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (4): every member

#### `VisualStyleElement.Page.Up`

missing: no `Up` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (4): every member

#### `VisualStyleElement.Page.UpHorizontal`

missing: no `UpHorizontal` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (4): every member

#### `VisualStyleElement.ProgressBar`

mapped: → `ProgressBar`

#### `VisualStyleElement.ProgressBar.Bar`

missing: no `Bar` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.ProgressBar.BarVertical`

missing: no `BarVertical` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.ProgressBar.Chunk`

missing: no `Chunk` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.ProgressBar.ChunkVertical`

missing: no `ChunkVertical` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.Rebar`

missing: no `Rebar` in NativeForms; missing ones: Visual styles and control renderers (#763)

#### `VisualStyleElement.Rebar.Band`

missing: no `Band` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.Rebar.Chevron`

missing: no `Chevron` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (3): every member

#### `VisualStyleElement.Rebar.ChevronVertical`

missing: no `ChevronVertical` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (3): every member

#### `VisualStyleElement.Rebar.Gripper`

missing: no `Gripper` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.Rebar.GripperVertical`

missing: no `GripperVertical` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.ScrollBar`

mapped: → `ScrollBar`

#### `VisualStyleElement.ScrollBar.ArrowButton`

missing: no `ArrowButton` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (16): every member

#### `VisualStyleElement.ScrollBar.GripperHorizontal`

missing: no `GripperHorizontal` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.ScrollBar.GripperVertical`

missing: no `GripperVertical` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.ScrollBar.LeftTrackHorizontal`

missing: no `LeftTrackHorizontal` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (4): every member

#### `VisualStyleElement.ScrollBar.LowerTrackVertical`

missing: no `LowerTrackVertical` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (4): every member

#### `VisualStyleElement.ScrollBar.RightTrackHorizontal`

missing: no `RightTrackHorizontal` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (4): every member

#### `VisualStyleElement.ScrollBar.SizeBox`

missing: no `SizeBox` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (2): every member

#### `VisualStyleElement.ScrollBar.ThumbButtonHorizontal`

missing: no `ThumbButtonHorizontal` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (4): every member

#### `VisualStyleElement.ScrollBar.ThumbButtonVertical`

missing: no `ThumbButtonVertical` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (4): every member

#### `VisualStyleElement.ScrollBar.UpperTrackVertical`

missing: no `UpperTrackVertical` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (4): every member

#### `VisualStyleElement.Spin`

missing: no `Spin` in NativeForms; missing ones: Visual styles and control renderers (#763)

#### `VisualStyleElement.Spin.Down`

missing: no `Down` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (4): every member

#### `VisualStyleElement.Spin.DownHorizontal`

missing: no `DownHorizontal` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (4): every member

#### `VisualStyleElement.Spin.Up`

missing: no `Up` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (4): every member

#### `VisualStyleElement.Spin.UpHorizontal`

missing: no `UpHorizontal` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (4): every member

#### `VisualStyleElement.StartPanel`

missing: no `StartPanel` in NativeForms; missing ones: Visual styles and control renderers (#763)

#### `VisualStyleElement.StartPanel.LogOff`

missing: no `LogOff` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.StartPanel.LogOffButtons`

missing: no `LogOffButtons` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (3): every member

#### `VisualStyleElement.StartPanel.MorePrograms`

missing: no `MorePrograms` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.StartPanel.MoreProgramsArrow`

missing: no `MoreProgramsArrow` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (3): every member

#### `VisualStyleElement.StartPanel.PlaceList`

missing: no `PlaceList` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.StartPanel.PlaceListSeparator`

missing: no `PlaceListSeparator` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.StartPanel.Preview`

missing: no `Preview` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.StartPanel.ProgList`

missing: no `ProgList` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.StartPanel.ProgListSeparator`

missing: no `ProgListSeparator` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.StartPanel.UserPane`

missing: no `UserPane` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.StartPanel.UserPicture`

missing: no `UserPicture` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.Status`

missing: no `Status` in NativeForms; missing ones: Visual styles and control renderers (#763)

#### `VisualStyleElement.Status.Bar`

missing: no `Bar` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.Status.Gripper`

missing: no `Gripper` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.Status.GripperPane`

missing: no `GripperPane` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.Status.Pane`

missing: no `Pane` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.Tab`

missing: no `Tab` in NativeForms; missing ones: Visual styles and control renderers (#763)

#### `VisualStyleElement.Tab.Body`

missing: no `Body` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.Tab.Pane`

missing: no `Pane` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.Tab.TabItem`

missing: no `TabItem` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (4): every member

#### `VisualStyleElement.Tab.TabItemBothEdges`

missing: no `TabItemBothEdges` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.Tab.TabItemLeftEdge`

missing: no `TabItemLeftEdge` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (4): every member

#### `VisualStyleElement.Tab.TabItemRightEdge`

missing: no `TabItemRightEdge` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (4): every member

#### `VisualStyleElement.Tab.TopTabItem`

missing: no `TopTabItem` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (4): every member

#### `VisualStyleElement.Tab.TopTabItemBothEdges`

missing: no `TopTabItemBothEdges` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.Tab.TopTabItemLeftEdge`

missing: no `TopTabItemLeftEdge` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (4): every member

#### `VisualStyleElement.Tab.TopTabItemRightEdge`

missing: no `TopTabItemRightEdge` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (4): every member

#### `VisualStyleElement.TaskBand`

missing: no `TaskBand` in NativeForms; missing ones: Visual styles and control renderers (#763)

#### `VisualStyleElement.TaskBand.FlashButton`

missing: no `FlashButton` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.TaskBand.FlashButtonGroupMenu`

missing: no `FlashButtonGroupMenu` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.TaskBand.GroupCount`

missing: no `GroupCount` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.Taskbar`

missing: no `Taskbar` in NativeForms; missing ones: Visual styles and control renderers (#763)

#### `VisualStyleElement.Taskbar.BackgroundBottom`

missing: no `BackgroundBottom` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.Taskbar.BackgroundLeft`

missing: no `BackgroundLeft` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.Taskbar.BackgroundRight`

missing: no `BackgroundRight` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.Taskbar.BackgroundTop`

missing: no `BackgroundTop` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.Taskbar.SizingBarBottom`

missing: no `SizingBarBottom` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.Taskbar.SizingBarLeft`

missing: no `SizingBarLeft` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.Taskbar.SizingBarRight`

missing: no `SizingBarRight` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.Taskbar.SizingBarTop`

missing: no `SizingBarTop` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.TaskbarClock`

missing: no `TaskbarClock` in NativeForms; missing ones: Visual styles and control renderers (#763)

#### `VisualStyleElement.TaskbarClock.Time`

missing: no `Time` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.TextBox`

mapped: → `TextBox`

#### `VisualStyleElement.TextBox.Caret`

missing: no `Caret` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.TextBox.TextEdit`

mapped: → `TextEdit`; missing ones: Visual styles and control renderers (#763)

Missing (7):

- `Assist`, `Disabled`, `Focused`, `Hot`, `Normal`, `ReadOnly`, `Selected`

#### `VisualStyleElement.ToolBar`

missing: no `ToolBar` in NativeForms; missing ones: Visual styles and control renderers (#763)

#### `VisualStyleElement.ToolBar.Button`

mapped: → `Button`; missing ones: Visual styles and control renderers (#763)

Missing (6):

- `Checked`, `Disabled`, `Hot`, `HotChecked`, `Normal`, `Pressed`

#### `VisualStyleElement.ToolBar.DropDownButton`

mapped: → `DropDownButton`; missing ones: Visual styles and control renderers (#763)

Missing (6):

- `Checked`, `Disabled`, `Hot`, `HotChecked`, `Normal`, `Pressed`

#### `VisualStyleElement.ToolBar.SeparatorHorizontal`

missing: no `SeparatorHorizontal` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.ToolBar.SeparatorVertical`

missing: no `SeparatorVertical` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.ToolBar.SplitButton`

mapped: → `SplitButton`; missing ones: Visual styles and control renderers (#763)

Missing (6):

- `Checked`, `Disabled`, `Hot`, `HotChecked`, `Normal`, `Pressed`

#### `VisualStyleElement.ToolBar.SplitButtonDropDown`

missing: no `SplitButtonDropDown` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (6): every member

#### `VisualStyleElement.ToolTip`

mapped: → `ToolTip`

#### `VisualStyleElement.ToolTip.Balloon`

missing: no `Balloon` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (2): every member

#### `VisualStyleElement.ToolTip.BalloonTitle`

missing: no `BalloonTitle` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.ToolTip.Close`

missing: no `Close` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (3): every member

#### `VisualStyleElement.ToolTip.Standard`

missing: no `Standard` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (2): every member

#### `VisualStyleElement.ToolTip.StandardTitle`

missing: no `StandardTitle` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.TrackBar`

mapped: → `TrackBar`

#### `VisualStyleElement.TrackBar.Thumb`

missing: no `Thumb` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (5): every member

#### `VisualStyleElement.TrackBar.ThumbBottom`

missing: no `ThumbBottom` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (5): every member

#### `VisualStyleElement.TrackBar.ThumbLeft`

missing: no `ThumbLeft` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (5): every member

#### `VisualStyleElement.TrackBar.ThumbRight`

missing: no `ThumbRight` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (5): every member

#### `VisualStyleElement.TrackBar.ThumbTop`

missing: no `ThumbTop` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (5): every member

#### `VisualStyleElement.TrackBar.ThumbVertical`

missing: no `ThumbVertical` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (5): every member

#### `VisualStyleElement.TrackBar.Ticks`

missing: no `Ticks` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.TrackBar.TicksVertical`

missing: no `TicksVertical` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.TrackBar.Track`

missing: no `Track` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.TrackBar.TrackVertical`

missing: no `TrackVertical` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.TrayNotify`

missing: no `TrayNotify` in NativeForms; missing ones: Visual styles and control renderers (#763)

#### `VisualStyleElement.TrayNotify.AnimateBackground`

missing: no `AnimateBackground` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.TrayNotify.Background`

missing: no `Background` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.TreeView`

mapped: → `TreeView`

#### `VisualStyleElement.TreeView.Branch`

missing: no `Branch` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.TreeView.Glyph`

missing: no `Glyph` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (2): every member

#### `VisualStyleElement.TreeView.Item`

missing: no `Item` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (5): every member

#### `VisualStyleElement.Window` (2)

missing: no `Window` in NativeForms; missing ones: Visual styles and control renderers (#763)

#### `VisualStyleElement.Window.Caption` (2)

missing: no `Caption` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (3): every member; used: `Active` (2)

#### `VisualStyleElement.Window.CaptionSizingTemplate`

missing: no `CaptionSizingTemplate` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.Window.CloseButton`

missing: no `CloseButton` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (4): every member

#### `VisualStyleElement.Window.Dialog`

missing: no `Dialog` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.Window.FrameBottom`

missing: no `FrameBottom` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (2): every member

#### `VisualStyleElement.Window.FrameBottomSizingTemplate`

missing: no `FrameBottomSizingTemplate` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.Window.FrameLeft`

missing: no `FrameLeft` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (2): every member

#### `VisualStyleElement.Window.FrameLeftSizingTemplate`

missing: no `FrameLeftSizingTemplate` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.Window.FrameRight`

missing: no `FrameRight` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (2): every member

#### `VisualStyleElement.Window.FrameRightSizingTemplate`

missing: no `FrameRightSizingTemplate` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.Window.HelpButton`

missing: no `HelpButton` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (4): every member

#### `VisualStyleElement.Window.HorizontalScroll`

missing: no `HorizontalScroll` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (4): every member

#### `VisualStyleElement.Window.HorizontalThumb`

missing: no `HorizontalThumb` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (4): every member

#### `VisualStyleElement.Window.MaxButton`

missing: no `MaxButton` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (4): every member

#### `VisualStyleElement.Window.MaxCaption`

missing: no `MaxCaption` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (3): every member

#### `VisualStyleElement.Window.MdiCloseButton`

missing: no `MdiCloseButton` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (4): every member

#### `VisualStyleElement.Window.MdiHelpButton`

missing: no `MdiHelpButton` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (4): every member

#### `VisualStyleElement.Window.MdiMinButton`

missing: no `MdiMinButton` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (4): every member

#### `VisualStyleElement.Window.MdiRestoreButton`

missing: no `MdiRestoreButton` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (4): every member

#### `VisualStyleElement.Window.MdiSysButton`

missing: no `MdiSysButton` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (4): every member

#### `VisualStyleElement.Window.MinButton`

missing: no `MinButton` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (4): every member

#### `VisualStyleElement.Window.MinCaption`

missing: no `MinCaption` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (3): every member

#### `VisualStyleElement.Window.RestoreButton`

missing: no `RestoreButton` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (4): every member

#### `VisualStyleElement.Window.SmallCaption`

missing: no `SmallCaption` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (3): every member

#### `VisualStyleElement.Window.SmallCaptionSizingTemplate`

missing: no `SmallCaptionSizingTemplate` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.Window.SmallCloseButton`

missing: no `SmallCloseButton` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (4): every member

#### `VisualStyleElement.Window.SmallFrameBottom`

missing: no `SmallFrameBottom` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (2): every member

#### `VisualStyleElement.Window.SmallFrameBottomSizingTemplate`

missing: no `SmallFrameBottomSizingTemplate` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.Window.SmallFrameLeft`

missing: no `SmallFrameLeft` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (2): every member

#### `VisualStyleElement.Window.SmallFrameLeftSizingTemplate`

missing: no `SmallFrameLeftSizingTemplate` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.Window.SmallFrameRight`

missing: no `SmallFrameRight` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (2): every member

#### `VisualStyleElement.Window.SmallFrameRightSizingTemplate`

missing: no `SmallFrameRightSizingTemplate` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (1): every member

#### `VisualStyleElement.Window.SmallMaxCaption`

missing: no `SmallMaxCaption` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (3): every member

#### `VisualStyleElement.Window.SmallMinCaption`

missing: no `SmallMinCaption` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (3): every member

#### `VisualStyleElement.Window.SysButton`

missing: no `SysButton` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (4): every member

#### `VisualStyleElement.Window.VerticalScroll`

missing: no `VerticalScroll` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (4): every member

#### `VisualStyleElement.Window.VerticalThumb`

missing: no `VerticalThumb` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (4): every member

#### `VisualStyleInformation`

missing: no `VisualStyleInformation` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (15): every member

#### `VisualStyleRenderer` (9)

missing: no `VisualStyleRenderer` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (41): every member; used: `.ctor(VisualStyleElement)` (4), `DrawBackground(IDeviceContext, Rectangle, Rectangle)` (1), `DrawText(IDeviceContext, Rectangle, string, bool, TextFormatFlags)` (1), `GetTextExtent(IDeviceContext, Rectangle, string, TextFormatFlags)` (1), `Handle` (2), `IsSupported` (1)

#### `VisualStyleState`

missing: no `VisualStyleState` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (4): every member
