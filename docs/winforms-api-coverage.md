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
in its baseline (6 samples counted). A test keeps the statuses from getting worse
(`WinFormsApiCoverage.baseline`).

## Summary

| Status | Types | Members | Uses |
| --- | ---: | ---: | ---: |
| mapped | 655 | 6,446 | 1,667 |
| rewritten | 3 | 471 | 78 |
| out of scope | 38 | 291 | 5 |
| missing | 591 | 5,668 | 35 |
| **all** | 1,287 | 12,876 | 1,785 |

The mapped uses include 1 of members missing on their declaring type's counterpart, used through a derived type whose counterpart has them (`Control.ClientSize` on a `UserControl`).

## Build first

Up to 50 missing members (or types), the ones the corpus uses most first.

| Member | Uses | Samples | Group | Why |
| --- | ---: | ---: | --- | --- |
| `DataGridViewColumn.CellTemplate` | 8 | 1 | DataGridView (#715) | unsupported in the mapping: The grid keeps no cell objects; the column's Kind and selectors stand for the template. |
| `DataGridViewRowCollection.SharedRow(int)` | 5 | 1 | DataGridView (#715) |  |
| `DataGridView.GetCellDisplayRectangle(int, int, bool)` | 3 | 1 | DataGridView (#715) |  |
| `Control.ControlCollection.SetChildIndex(Control, int)` | 2 | 1 | Control, form and layout members (#770) |  |
| `DataGridViewCell.InitializeEditingControl(int, object, DataGridViewCellStyle)` | 2 | 1 | DataGridView (#715) |  |
| `TableLayoutPanel.GetColumn(Control)` | 2 | 1 | Control, form and layout members (#770) |  |
| `TableLayoutPanel.GetRow(Control)` | 2 | 1 | Control, form and layout members (#770) |  |
| `ToolboxBitmapAttribute..ctor(Type)` | 1 | 1 | GDI+ drawing, imaging and fonts (#768) |  |
| `DataGridView.IsCurrentCellInEditMode` | 1 | 1 | DataGridView (#715) |  |
| `DataGridView.NotifyCurrentCellDirty(bool)` | 1 | 1 | DataGridView (#715) |  |
| `DataGridViewCell.EditType` | 1 | 1 | DataGridView (#715) |  |
| `DataGridViewTextBoxCell` | 1 | 1 | DataGridView (#715) | no `DataGridViewTextBoxCell` in NativeForms |
| `DataGridViewTextBoxCell..ctor()` | 1 | 1 | DataGridView (#715) |  |
| `IDataGridViewEditingControl.ApplyCellStyleToEditingControl(DataGridViewCellStyle)` | 1 | 1 | DataGridView (#715) |  |
| `IDataGridViewEditingControl.EditingControlWantsInputKey(Keys, bool)` | 1 | 1 | DataGridView (#715) |  |
| `IDataGridViewEditingControl.EditingPanelCursor` | 1 | 1 | DataGridView (#715) |  |
| `IDataGridViewEditingControl.RepositionEditingControlOnValueChange` | 1 | 1 | DataGridView (#715) |  |
| `TableLayoutPanel.GetControlFromPosition(int, int)` | 1 | 1 | Control, form and layout members (#770) |  |

## Missing groups

| Group | Issue | Types | Members | Uses |
| --- | --- | ---: | ---: | ---: |
| DataGridView | #715 | 67 | 449 | 27 |
| Control, form and layout members | #770 | 45 | 364 | 7 |
| GDI+ drawing, imaging and fonts | #768 | 115 | 1,271 | 1 |
| Accessibility objects | #269 | 21 | 146 | 0 |
| Application, input and system services | #769 | 36 | 245 | 0 |
| Data binding | #716 | 11 | 67 | 0 |
| Drag and drop and the clipboard | #764 | 13 | 96 | 0 |
| Lists, trees and image lists | #765 | 54 | 347 | 0 |
| Printing | #767 | 21 | 202 | 0 |
| Remaining controls and types | #771 | 85 | 337 | 0 |
| Removed .NET Framework controls (Menu, DataGrid, StatusBar, ToolBar) | #762 | 42 | 421 | 0 |
| Text editing (TextBoxBase, RichTextBox, MaskedTextBox, IME) | #766 | 15 | 108 | 0 |
| ToolStrip, menus and their renderers | #761 | 42 | 479 | 0 |
| Visual styles and control renderers | #763 | 239 | 902 | 0 |
| WebBrowser and the HTML document | #544 | 17 | 234 | 0 |

## Out of scope

| Reason | Types | Members | Uses |
| --- | ---: | ---: | ---: |
| design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md) | 23 | 134 | 0 |
| ActiveX hosting through COM, Windows only; NativeForms hosts no ActiveX controls | 11 | 110 | 0 |
| Win32 interop structures for P/Invoke | 2 | 15 | 0 |
| Win32 window class and style bits; each backend creates its own native widgets | 1 | 14 | 5 |
| Win32 window subclassing; a NativeForms control has no window procedure of its own to replace | 1 | 13 | 0 |
| binary serialization, obsolete in .NET (SYSLIB0051) | 0 | 4 | 0 |
| COM OLE initialization of the UI thread; no backend needs it | 0 | 1 | 0 |

## By type

Each type with its status and counterpart; under it the members that are not mapped, grouped by what becomes of
them, then the mapped ones. A number in parentheses is the uses; where every member shares one status, only the
used ones are named.

### System.Drawing

#### `Bitmap` (4)

mapped: → `Drawing.IImage`; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (29):

- `.ctor(Image)`, `.ctor(Image, Size)`, `.ctor(Image, int, int)`, `.ctor(Stream)`, `.ctor(Stream, bool)`, `.ctor(Type, string)`, `.ctor(int, int, Graphics)`, `.ctor(int, int, PixelFormat)`, `.ctor(int, int, int, PixelFormat, nint)`, `.ctor(string)`, `.ctor(string, bool)`, `ApplyEffect(Effect, Rectangle)`, `Clone(Rectangle, PixelFormat)`, `Clone(RectangleF, PixelFormat)`, `ConvertFormat(PixelFormat)`, `ConvertFormat(PixelFormat, DitherType, PaletteType, ColorPalette, float)`, `FromHicon(nint)`, `FromResource(nint, string)`, `GetHbitmap()`, `GetHbitmap(Color)`, `GetHicon()`, `GetPixel(int, int)`, `LockBits(Rectangle, ImageLockMode, PixelFormat)`, `LockBits(Rectangle, ImageLockMode, PixelFormat, BitmapData)`, `MakeTransparent()`, `MakeTransparent(Color)`, `SetPixel(int, int, Color)`, `SetResolution(float, float)`, `UnlockBits(BitmapData)`: `Drawing.IImage` has no such member

Rewritten (1):

- `.ctor(int, int)`: in drawing code: the compatibility package's off-screen `Bitmaps.Create(width, height)`

#### `BitmapSuffixInSameAssemblyAttribute`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (1): every member

#### `BitmapSuffixInSatelliteAssemblyAttribute`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (1): every member

#### `Brush`

mapped: → `WinForms.Drawing.Brush`; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (1):

- `SetNativeBrush(nint)`: not in the GDI+ table

Mapped (4): `.ctor()`, `Clone()`, `Dispose()`, `Dispose(bool)`

#### `Brushes`

mapped: → `WinForms.Drawing.Brushes`

Mapped (141): every member

#### `BufferedGraphics`

missing: Every NativeForms surface is double-buffered already.; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (5):

- `Dispose()`, `Graphics`, `Render()`, `Render(Graphics)`, `Render(nint)`: Every NativeForms surface is double-buffered already.

#### `BufferedGraphicsContext`

missing: Every NativeForms surface is double-buffered already.; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (6):

- `.ctor()`, `Allocate(Graphics, Rectangle)`, `Allocate(nint, Rectangle)`, `Dispose()`, `Invalidate()`, `MaximumBuffer`: Every NativeForms surface is double-buffered already.

#### `BufferedGraphicsManager`

missing: Every NativeForms surface is double-buffered already.; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (1):

- `Current`: Every NativeForms surface is double-buffered already.

#### `CharacterRange`

mapped: → `WinForms.Drawing.CharacterRange`

Mapped (6): every member

#### `Color` (9)

mapped

Mapped (166): every member; used: `Black` (1), `CornflowerBlue` (1), `LightSkyBlue` (1), `Magenta` (4)

#### `ColorTranslator`

mapped

Mapped (6): every member

#### `ContentAlignment` (16)

mapped: → `Drawing.ContentAlignment`

Mapped (9): every member; used: `MiddleCenter` (16)

#### `CopyPixelOperation`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (17): every member

#### `Font` (22)

mapped: → `Drawing.Font`; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (33):

- `.ctor(FontFamily, float, FontStyle, GraphicsUnit)`, `.ctor(FontFamily, float, FontStyle, GraphicsUnit, byte)`, `.ctor(FontFamily, float, FontStyle, GraphicsUnit, byte, bool)`, `Bold`, `Clone()`, `Dispose()`, `FontFamily`, `FromHdc(nint)`, `FromHfont(nint)`, `FromLogFont(in LOGFONT)`, `FromLogFont(in LOGFONT, nint)`, `FromLogFont(object)`, `FromLogFont(object, nint)`, `GdiCharSet`, `GdiVerticalFont`, `GetHeight()`, `GetHeight(Graphics)`, `GetHeight(float)`, `Height`, `IsSystemFont`, `Italic`, `Name`, `OriginalFontName`, `Size`, `Strikeout`, `SystemFontName`, `ToHfont()`, `ToLogFont(object)`, `ToLogFont(object, Graphics)`, `ToLogFont(out LOGFONT)`, `ToLogFont(out LOGFONT, Graphics)`, `Underline`, `Unit`: `Drawing.Font` has no such member

Rewritten (4):

- `.ctor(Font, FontStyle)` (1): `WithStyle`: a NativeForms font is immutable and derives a styled copy
- `.ctor(string, float, FontStyle, GraphicsUnit, byte)` (21), `.ctor(string, float, FontStyle, GraphicsUnit, byte, bool)`: family, point size and style kept; the unit and character set are dropped
- `.ctor(string, float, FontStyle, GraphicsUnit)`: family, point size and style kept; the unit is dropped

Mapped (8): `.ctor(FontFamily, float)`, `.ctor(FontFamily, float, FontStyle)`, `.ctor(FontFamily, float, GraphicsUnit)`, `.ctor(string, float)`, `.ctor(string, float, FontStyle)`, `.ctor(string, float, GraphicsUnit)`, `SizeInPoints`, `Style`

#### `FontConverter`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (1): every member

#### `FontConverter.FontNameConverter`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (1): every member

#### `FontConverter.FontUnitConverter`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (1): every member

#### `FontFamily`

missing: Fonts are a family name, a size and a style; use the family's name.; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (16):

- `.ctor(GenericFontFamilies)`, `.ctor(string)`, `.ctor(string, FontCollection)`, `Dispose()`, `Families`, `GenericMonospace`, `GenericSansSerif`, `GenericSerif`, `GetCellAscent(FontStyle)`, `GetCellDescent(FontStyle)`, `GetEmHeight(FontStyle)`, `GetFamilies(Graphics)`, `GetLineSpacing(FontStyle)`, `GetName(int)`, `IsStyleAvailable(FontStyle)`, `Name`: Fonts are a family name, a size and a style; use the family's name.

#### `FontStyle` (23)

mapped: → `Drawing.FontStyle`

Mapped (5): every member; used: `Bold` (1), `Regular` (22)

#### `Graphics`

mapped: → `WinForms.Drawing.Graphics`; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (62):

- `FromHdc(nint)`, `FromHdc(nint, nint)`: A device context has no counterpart; paint in a Paint handler.
- `FromHwnd(nint)`: A window handle has no counterpart; paint in a Paint handler.
- `TransformPoints(CoordinateSpace, CoordinateSpace, params PointF[])`, `TransformPoints(CoordinateSpace, CoordinateSpace, params Point[])`, `TransformPoints(CoordinateSpace, CoordinateSpace, params ReadOnlySpan<Point>)`, `TransformPoints(CoordinateSpace, CoordinateSpace, params ReadOnlySpan<PointF>)`: Coordinate spaces have no counterpart.
- `PageScale`: Drawing is in pixels; a page scale has no counterpart.
- `DrawCachedBitmap(CachedBitmap, int, int)`: No cached device bitmaps.
- `GetContextInfo()`, `GetContextInfo(out PointF)`, `GetContextInfo(out PointF, out Region)`, `GetHdc()`, `ReleaseHdc()`, `ReleaseHdc(nint)`: No device context.
- `AddMetafileComment(byte[])`, `EnumerateMetafile(Metafile, Point, Graphics.EnumerateMetafileProc)`, `EnumerateMetafile(Metafile, Point, Graphics.EnumerateMetafileProc, nint)`, `EnumerateMetafile(Metafile, Point, Graphics.EnumerateMetafileProc, nint, ImageAttributes)`, `EnumerateMetafile(Metafile, Point, Rectangle, GraphicsUnit, Graphics.EnumerateMetafileProc)`, `EnumerateMetafile(Metafile, Point, Rectangle, GraphicsUnit, Graphics.EnumerateMetafileProc, nint)`, `EnumerateMetafile(Metafile, Point, Rectangle, GraphicsUnit, Graphics.EnumerateMetafileProc, nint, ImageAttributes)`, `EnumerateMetafile(Metafile, PointF, Graphics.EnumerateMetafileProc)`, `EnumerateMetafile(Metafile, PointF, Graphics.EnumerateMetafileProc, nint)`, `EnumerateMetafile(Metafile, PointF, Graphics.EnumerateMetafileProc, nint, ImageAttributes)`, `EnumerateMetafile(Metafile, PointF, RectangleF, GraphicsUnit, Graphics.EnumerateMetafileProc)`, `EnumerateMetafile(Metafile, PointF, RectangleF, GraphicsUnit, Graphics.EnumerateMetafileProc, nint)`, `EnumerateMetafile(Metafile, PointF, RectangleF, GraphicsUnit, Graphics.EnumerateMetafileProc, nint, ImageAttributes)`, `EnumerateMetafile(Metafile, PointF[], Graphics.EnumerateMetafileProc)`, `EnumerateMetafile(Metafile, PointF[], Graphics.EnumerateMetafileProc, nint)`, `EnumerateMetafile(Metafile, PointF[], Graphics.EnumerateMetafileProc, nint, ImageAttributes)`, `EnumerateMetafile(Metafile, PointF[], RectangleF, GraphicsUnit, Graphics.EnumerateMetafileProc)`, `EnumerateMetafile(Metafile, PointF[], RectangleF, GraphicsUnit, Graphics.EnumerateMetafileProc, nint)`, `EnumerateMetafile(Metafile, PointF[], RectangleF, GraphicsUnit, Graphics.EnumerateMetafileProc, nint, ImageAttributes)`, `EnumerateMetafile(Metafile, Point[], Graphics.EnumerateMetafileProc)`, `EnumerateMetafile(Metafile, Point[], Graphics.EnumerateMetafileProc, nint)`, `EnumerateMetafile(Metafile, Point[], Graphics.EnumerateMetafileProc, nint, ImageAttributes)`, `EnumerateMetafile(Metafile, Point[], Rectangle, GraphicsUnit, Graphics.EnumerateMetafileProc)`, `EnumerateMetafile(Metafile, Point[], Rectangle, GraphicsUnit, Graphics.EnumerateMetafileProc, nint)`, `EnumerateMetafile(Metafile, Point[], Rectangle, GraphicsUnit, Graphics.EnumerateMetafileProc, nint, ImageAttributes)`, `EnumerateMetafile(Metafile, Rectangle, Graphics.EnumerateMetafileProc)`, `EnumerateMetafile(Metafile, Rectangle, Graphics.EnumerateMetafileProc, nint)`, `EnumerateMetafile(Metafile, Rectangle, Graphics.EnumerateMetafileProc, nint, ImageAttributes)`, `EnumerateMetafile(Metafile, Rectangle, Rectangle, GraphicsUnit, Graphics.EnumerateMetafileProc)`, `EnumerateMetafile(Metafile, Rectangle, Rectangle, GraphicsUnit, Graphics.EnumerateMetafileProc, nint)`, `EnumerateMetafile(Metafile, Rectangle, Rectangle, GraphicsUnit, Graphics.EnumerateMetafileProc, nint, ImageAttributes)`, `EnumerateMetafile(Metafile, RectangleF, Graphics.EnumerateMetafileProc)`, `EnumerateMetafile(Metafile, RectangleF, Graphics.EnumerateMetafileProc, nint)`, `EnumerateMetafile(Metafile, RectangleF, Graphics.EnumerateMetafileProc, nint, ImageAttributes)`, `EnumerateMetafile(Metafile, RectangleF, RectangleF, GraphicsUnit, Graphics.EnumerateMetafileProc)`, `EnumerateMetafile(Metafile, RectangleF, RectangleF, GraphicsUnit, Graphics.EnumerateMetafileProc, nint)`, `EnumerateMetafile(Metafile, RectangleF, RectangleF, GraphicsUnit, Graphics.EnumerateMetafileProc, nint, ImageAttributes)`: No metafiles.
- `GetHalftonePalette()`: No palettes.
- `CopyFromScreen(Point, Point, Size)`, `CopyFromScreen(Point, Point, Size, CopyPixelOperation)`, `CopyFromScreen(int, int, int, int, Size)`, `CopyFromScreen(int, int, int, int, Size, CopyPixelOperation)`: No screen capture.
- `TransformElements`: Use Transform.
- `FromHdcInternal(nint)`, `FromHwndInternal(nint)`, `MeasureStringInternal(ReadOnlySpan<char>, Font, RectangleF, StringFormat, out int, out int)`, `ReleaseHdcInternal(nint)`: not in the GDI+ table

Mapped (235): `BeginContainer()`, `BeginContainer(Rectangle, Rectangle, GraphicsUnit)`, `BeginContainer(RectangleF, RectangleF, GraphicsUnit)`, `Clear(Color)`, `Clip`, `ClipBounds`, `CompositingMode`, `CompositingQuality`, `Dispose()`, `DpiX`, `DpiY`, `DrawArc(Pen, Rectangle, float, float)`, `DrawArc(Pen, RectangleF, float, float)`, `DrawArc(Pen, float, float, float, float, float, float)`, `DrawArc(Pen, int, int, int, int, int, int)`, `DrawBezier(Pen, Point, Point, Point, Point)`, `DrawBezier(Pen, PointF, PointF, PointF, PointF)`, `DrawBezier(Pen, float, float, float, float, float, float, float, float)`, `DrawBeziers(Pen, params PointF[])`, `DrawBeziers(Pen, params Point[])`, `DrawBeziers(Pen, params ReadOnlySpan<Point>)`, `DrawBeziers(Pen, params ReadOnlySpan<PointF>)`, `DrawClosedCurve(Pen, PointF[], float, FillMode)`, `DrawClosedCurve(Pen, Point[], float, FillMode)`, `DrawClosedCurve(Pen, ReadOnlySpan<Point>, float, FillMode)`, `DrawClosedCurve(Pen, ReadOnlySpan<PointF>, float, FillMode)`, `DrawClosedCurve(Pen, params PointF[])`, `DrawClosedCurve(Pen, params Point[])`, `DrawClosedCurve(Pen, params ReadOnlySpan<Point>)`, `DrawClosedCurve(Pen, params ReadOnlySpan<PointF>)`, `DrawCurve(Pen, PointF[], float)`, `DrawCurve(Pen, PointF[], int, int)`, `DrawCurve(Pen, PointF[], int, int, float)`, `DrawCurve(Pen, Point[], float)`, `DrawCurve(Pen, Point[], int, int, float)`, `DrawCurve(Pen, ReadOnlySpan<Point>, float)`, `DrawCurve(Pen, ReadOnlySpan<Point>, int, int, float)`, `DrawCurve(Pen, ReadOnlySpan<PointF>, float)`, `DrawCurve(Pen, ReadOnlySpan<PointF>, int, int)`, `DrawCurve(Pen, ReadOnlySpan<PointF>, int, int, float)`, `DrawCurve(Pen, params PointF[])`, `DrawCurve(Pen, params Point[])`, `DrawCurve(Pen, params ReadOnlySpan<Point>)`, `DrawCurve(Pen, params ReadOnlySpan<PointF>)`, `DrawEllipse(Pen, Rectangle)`, `DrawEllipse(Pen, RectangleF)`, `DrawEllipse(Pen, float, float, float, float)`, `DrawEllipse(Pen, int, int, int, int)`, `DrawIcon(Icon, Rectangle)`, `DrawIcon(Icon, int, int)`, `DrawIconUnstretched(Icon, Rectangle)`, `DrawImage(Image, Effect)`, `DrawImage(Image, Effect, RectangleF, Matrix, GraphicsUnit, ImageAttributes)`, `DrawImage(Image, Point)`, `DrawImage(Image, PointF)`, `DrawImage(Image, PointF[])`, `DrawImage(Image, PointF[], RectangleF, GraphicsUnit)`, `DrawImage(Image, PointF[], RectangleF, GraphicsUnit, ImageAttributes)`, `DrawImage(Image, PointF[], RectangleF, GraphicsUnit, ImageAttributes, Graphics.DrawImageAbort)`, `DrawImage(Image, PointF[], RectangleF, GraphicsUnit, ImageAttributes, Graphics.DrawImageAbort, int)`, `DrawImage(Image, Point[])`, `DrawImage(Image, Point[], Rectangle, GraphicsUnit)`, `DrawImage(Image, Point[], Rectangle, GraphicsUnit, ImageAttributes)`, `DrawImage(Image, Point[], Rectangle, GraphicsUnit, ImageAttributes, Graphics.DrawImageAbort)`, `DrawImage(Image, Point[], Rectangle, GraphicsUnit, ImageAttributes, Graphics.DrawImageAbort, int)`, `DrawImage(Image, Rectangle)`, `DrawImage(Image, Rectangle, Rectangle, GraphicsUnit)`, `DrawImage(Image, Rectangle, float, float, float, float, GraphicsUnit)`, `DrawImage(Image, Rectangle, float, float, float, float, GraphicsUnit, ImageAttributes)`, `DrawImage(Image, Rectangle, float, float, float, float, GraphicsUnit, ImageAttributes, Graphics.DrawImageAbort)`, `DrawImage(Image, Rectangle, float, float, float, float, GraphicsUnit, ImageAttributes, Graphics.DrawImageAbort, nint)`, `DrawImage(Image, Rectangle, int, int, int, int, GraphicsUnit)`, `DrawImage(Image, Rectangle, int, int, int, int, GraphicsUnit, ImageAttributes)`, `DrawImage(Image, Rectangle, int, int, int, int, GraphicsUnit, ImageAttributes, Graphics.DrawImageAbort)`, `DrawImage(Image, Rectangle, int, int, int, int, GraphicsUnit, ImageAttributes, Graphics.DrawImageAbort, nint)`, `DrawImage(Image, RectangleF)`, `DrawImage(Image, RectangleF, RectangleF, GraphicsUnit)`, `DrawImage(Image, float, float)`, `DrawImage(Image, float, float, RectangleF, GraphicsUnit)`, `DrawImage(Image, float, float, float, float)`, `DrawImage(Image, int, int)`, `DrawImage(Image, int, int, Rectangle, GraphicsUnit)`, `DrawImage(Image, int, int, int, int)`, `DrawImageUnscaled(Image, Point)`, `DrawImageUnscaled(Image, Rectangle)`, `DrawImageUnscaled(Image, int, int)`, `DrawImageUnscaled(Image, int, int, int, int)`, `DrawImageUnscaledAndClipped(Image, Rectangle)`, `DrawLine(Pen, Point, Point)`, `DrawLine(Pen, PointF, PointF)`, `DrawLine(Pen, float, float, float, float)`, `DrawLine(Pen, int, int, int, int)` (1), `DrawLines(Pen, params PointF[])`, `DrawLines(Pen, params Point[])`, `DrawLines(Pen, params ReadOnlySpan<Point>)`, `DrawLines(Pen, params ReadOnlySpan<PointF>)`, `DrawPath(Pen, GraphicsPath)`, `DrawPie(Pen, Rectangle, float, float)`, `DrawPie(Pen, RectangleF, float, float)`, `DrawPie(Pen, float, float, float, float, float, float)`, `DrawPie(Pen, int, int, int, int, int, int)`, `DrawPolygon(Pen, params PointF[])`, `DrawPolygon(Pen, params Point[])`, `DrawPolygon(Pen, params ReadOnlySpan<Point>)`, `DrawPolygon(Pen, params ReadOnlySpan<PointF>)`, `DrawRectangle(Pen, Rectangle)` (1), `DrawRectangle(Pen, RectangleF)`, `DrawRectangle(Pen, float, float, float, float)`, `DrawRectangle(Pen, int, int, int, int)`, `DrawRectangles(Pen, params ReadOnlySpan<Rectangle>)`, `DrawRectangles(Pen, params ReadOnlySpan<RectangleF>)`, `DrawRectangles(Pen, params RectangleF[])`, `DrawRectangles(Pen, params Rectangle[])`, `DrawRoundedRectangle(Pen, Rectangle, Size)`, `DrawRoundedRectangle(Pen, RectangleF, SizeF)`, `DrawString(ReadOnlySpan<char>, Font, Brush, PointF)`, `DrawString(ReadOnlySpan<char>, Font, Brush, PointF, StringFormat)`, `DrawString(ReadOnlySpan<char>, Font, Brush, RectangleF)`, `DrawString(ReadOnlySpan<char>, Font, Brush, RectangleF, StringFormat)`, `DrawString(ReadOnlySpan<char>, Font, Brush, float, float)`, `DrawString(ReadOnlySpan<char>, Font, Brush, float, float, StringFormat)`, `DrawString(string, Font, Brush, PointF)`, `DrawString(string, Font, Brush, PointF, StringFormat)`, `DrawString(string, Font, Brush, RectangleF)`, `DrawString(string, Font, Brush, RectangleF, StringFormat)` (1), `DrawString(string, Font, Brush, float, float)`, `DrawString(string, Font, Brush, float, float, StringFormat)`, `EndContainer(GraphicsContainer)`, `ExcludeClip(Rectangle)`, `ExcludeClip(Region)`, `FillClosedCurve(Brush, PointF[], FillMode)`, `FillClosedCurve(Brush, PointF[], FillMode, float)`, `FillClosedCurve(Brush, Point[], FillMode)`, `FillClosedCurve(Brush, Point[], FillMode, float)`, `FillClosedCurve(Brush, ReadOnlySpan<Point>, FillMode)`, `FillClosedCurve(Brush, ReadOnlySpan<Point>, FillMode, float)`, `FillClosedCurve(Brush, ReadOnlySpan<PointF>, FillMode)`, `FillClosedCurve(Brush, ReadOnlySpan<PointF>, FillMode, float)`, `FillClosedCurve(Brush, params PointF[])`, `FillClosedCurve(Brush, params Point[])`, `FillClosedCurve(Brush, params ReadOnlySpan<Point>)`, `FillClosedCurve(Brush, params ReadOnlySpan<PointF>)`, `FillEllipse(Brush, Rectangle)`, `FillEllipse(Brush, RectangleF)`, `FillEllipse(Brush, float, float, float, float)`, `FillEllipse(Brush, int, int, int, int)`, `FillPath(Brush, GraphicsPath)`, `FillPie(Brush, Rectangle, float, float)`, `FillPie(Brush, RectangleF, float, float)`, `FillPie(Brush, float, float, float, float, float, float)`, `FillPie(Brush, int, int, int, int, int, int)`, `FillPolygon(Brush, PointF[], FillMode)`, `FillPolygon(Brush, Point[])`, `FillPolygon(Brush, Point[], FillMode)`, `FillPolygon(Brush, ReadOnlySpan<Point>, FillMode)`, `FillPolygon(Brush, ReadOnlySpan<PointF>, FillMode)`, `FillPolygon(Brush, params PointF[])`, `FillPolygon(Brush, params ReadOnlySpan<Point>)`, `FillPolygon(Brush, params ReadOnlySpan<PointF>)`, `FillRectangle(Brush, Rectangle)` (3), `FillRectangle(Brush, RectangleF)`, `FillRectangle(Brush, float, float, float, float)`, `FillRectangle(Brush, int, int, int, int)`, `FillRectangles(Brush, params ReadOnlySpan<Rectangle>)`, `FillRectangles(Brush, params ReadOnlySpan<RectangleF>)`, `FillRectangles(Brush, params RectangleF[])`, `FillRectangles(Brush, params Rectangle[])`, `FillRegion(Brush, Region)`, `FillRoundedRectangle(Brush, Rectangle, Size)`, `FillRoundedRectangle(Brush, RectangleF, SizeF)`, `Flush()`, `Flush(FlushIntention)`, `FromImage(Image)`, `GetNearestColor(Color)`, `InterpolationMode`, `IntersectClip(Rectangle)`, `IntersectClip(RectangleF)`, `IntersectClip(Region)`, `IsClipEmpty`, `IsVisible(Point)`, `IsVisible(PointF)`, `IsVisible(Rectangle)`, `IsVisible(RectangleF)`, `IsVisible(float, float)`, `IsVisible(float, float, float, float)`, `IsVisible(int, int)`, `IsVisible(int, int, int, int)`, `IsVisibleClipEmpty`, `MeasureCharacterRanges(ReadOnlySpan<char>, Font, RectangleF, StringFormat)`, `MeasureCharacterRanges(string, Font, RectangleF, StringFormat)`, `MeasureString(ReadOnlySpan<char>, Font)`, `MeasureString(ReadOnlySpan<char>, Font, PointF, StringFormat)`, `MeasureString(ReadOnlySpan<char>, Font, SizeF)`, `MeasureString(ReadOnlySpan<char>, Font, SizeF, StringFormat)`, `MeasureString(ReadOnlySpan<char>, Font, SizeF, StringFormat, out int, out int)`, `MeasureString(ReadOnlySpan<char>, Font, int)`, `MeasureString(ReadOnlySpan<char>, Font, int, StringFormat)`, `MeasureString(string, Font)`, `MeasureString(string, Font, PointF, StringFormat)`, `MeasureString(string, Font, SizeF)`, `MeasureString(string, Font, SizeF, StringFormat)`, `MeasureString(string, Font, SizeF, StringFormat, out int, out int)`, `MeasureString(string, Font, int)`, `MeasureString(string, Font, int, StringFormat)`, `MultiplyTransform(Matrix)`, `MultiplyTransform(Matrix, MatrixOrder)`, `PageUnit`, `PixelOffsetMode`, `RenderingOrigin`, `ResetClip()`, `ResetTransform()`, `Restore(GraphicsState)`, `RotateTransform(float)`, `RotateTransform(float, MatrixOrder)`, `Save()`, `ScaleTransform(float, float)`, `ScaleTransform(float, float, MatrixOrder)`, `SetClip(Graphics)`, `SetClip(Graphics, CombineMode)`, `SetClip(GraphicsPath)`, `SetClip(GraphicsPath, CombineMode)`, `SetClip(Rectangle)`, `SetClip(Rectangle, CombineMode)`, `SetClip(RectangleF)`, `SetClip(RectangleF, CombineMode)`, `SetClip(Region, CombineMode)`, `SmoothingMode`, `TextContrast`, `TextRenderingHint`, `Transform`, `TranslateClip(float, float)`, `TranslateClip(int, int)`, `TranslateTransform(float, float)`, `TranslateTransform(float, float, MatrixOrder)`, `VisibleClipBounds`

#### `Graphics.DrawImageAbort`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

#### `Graphics.EnumerateMetafileProc`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

#### `GraphicsUnit` (21)

mapped: → `WinForms.Drawing.GraphicsUnit`

Mapped (7): every member; used: `Point` (21)

#### `IDeviceContext`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (2): every member

#### `Icon`

mapped: → `Drawing.IImage`; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (17):

- `.ctor(Icon, Size)`, `.ctor(Icon, int, int)`, `.ctor(Stream)`, `.ctor(Stream, Size)`, `.ctor(Stream, int, int)`, `.ctor(Type, string)`, `.ctor(string)`, `.ctor(string, Size)`, `.ctor(string, int, int)`, `Clone()`, `ExtractIcon(string, int, bool)`, `ExtractIcon(string, int, int)`, `FromHandle(nint)`, `Handle`, `Save(Stream)`, `Size`, `ToBitmap()`: `Drawing.IImage` has no such member

Mapped (4): `Dispose()`, `ExtractAssociatedIcon(string)`, `Height`, `Width`

#### `IconConverter`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (1): every member

#### `Image`

mapped: → `Drawing.IImage`; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (41):

- `Clone()`, `Dispose(bool)`, `Flags`, `FrameDimensionsList`, `FromFile(string)`, `FromFile(string, bool)`, `FromHbitmap(nint)`, `FromHbitmap(nint, nint)`, `FromStream(Stream)`, `FromStream(Stream, bool)`, `FromStream(Stream, bool, bool)`, `GetBounds(ref GraphicsUnit)`, `GetEncoderParameterList(Guid)`, `GetFrameCount(FrameDimension)`, `GetPixelFormatSize(PixelFormat)`, `GetPropertyItem(int)`, `GetThumbnailImage(int, int, Image.GetThumbnailImageAbort, nint)`, `HorizontalResolution`, `IsAlphaPixelFormat(PixelFormat)`, `IsCanonicalPixelFormat(PixelFormat)`, `IsExtendedPixelFormat(PixelFormat)`, `Palette`, `PhysicalDimension`, `PixelFormat`, `PropertyIdList`, `PropertyItems`, `RawFormat`, `RemovePropertyItem(int)`, `RotateFlip(RotateFlipType)`, `Save(Stream, ImageCodecInfo, EncoderParameters)`, `Save(Stream, ImageFormat)`, `Save(string)`, `Save(string, ImageCodecInfo, EncoderParameters)`, `Save(string, ImageFormat)`, `SaveAdd(EncoderParameters)`, `SaveAdd(Image, EncoderParameters)`, `SelectActiveFrame(FrameDimension, int)`, `SetPropertyItem(PropertyItem)`, `Size`, `Tag`, `VerticalResolution`: `Drawing.IImage` has no such member

Mapped (3): `Dispose()`, `Height`, `Width`

#### `Image.GetThumbnailImageAbort`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

#### `ImageAnimator`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (5): every member

#### `ImageConverter`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (1): every member

#### `ImageFormatConverter`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (1): every member

#### `KnownColor`

mapped

Mapped (175): every member

#### `Pen` (4)

mapped: → `WinForms.Drawing.Pen`; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (19):

- `MiterLimit`: Corners join as the backend joins them.
- `DashOffset`: Dash patterns start at the line's start.
- `DashCap`: Dashes end as the backend ends them.
- `PenType`: Every pen is a solid colour.
- `CompoundArray`: No compound lines.
- `CustomEndCap`, `CustomStartCap`: No custom caps.
- `MultiplyTransform(Matrix)`, `MultiplyTransform(Matrix, MatrixOrder)`, `ResetTransform()`, `RotateTransform(float)`, `RotateTransform(float, MatrixOrder)`, `ScaleTransform(float, float)`, `ScaleTransform(float, float, MatrixOrder)`, `Transform`, `TranslateTransform(float, float)`, `TranslateTransform(float, float, MatrixOrder)`: No pen transforms.
- `DashPattern`: Only the five dash styles.
- `Alignment`: Strokes are centred.

Mapped (14): `.ctor(Brush)`, `.ctor(Brush, float)`, `.ctor(Color)` (2), `.ctor(Color, float)`, `Brush`, `Clone()`, `Color`, `DashStyle`, `Dispose()`, `EndCap`, `LineJoin`, `SetLineCap(LineCap, LineCap, DashCap)`, `StartCap`, `Width`

#### `Pens`

mapped: → `WinForms.Drawing.Pens`

Mapped (141): every member

#### `Point` (41)

mapped

Mapped (21): every member; used: `.ctor(int, int)` (41)

#### `PointF`

mapped

Mapped (20): every member

#### `Rectangle` (8)

mapped

Mapped (33): every member; used: `.ctor(int, int, int, int)` (2), `Bottom` (2), `Height` (5), `Location` (2), `Right` (1), `Size` (1), `Width` (2), `X` (3), `Y` (3)

#### `RectangleF`

mapped

Mapped (35): every member

#### `Region`

mapped: → `WinForms.Drawing.Region`; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (19):

- `FromHrgn(nint)`, `GetHrgn(Graphics)`, `GetRegionData()`, `GetRegionScans(Matrix)`, `ReleaseHrgn(nint)`: No native regions.
- `Complement(GraphicsPath)`, `Complement(Rectangle)`, `Complement(RectangleF)`, `Complement(Region)`, `Exclude(GraphicsPath)`, `Exclude(Rectangle)`, `Exclude(RectangleF)`, `Exclude(Region)`, `Xor(GraphicsPath)`, `Xor(Rectangle)`, `Xor(RectangleF)`, `Xor(Region)`: The region is a rectangle.
- `Transform(Matrix)`: Use Translate.
- `Equals(Region, Graphics)`: not in the GDI+ table

Mapped (37): `.ctor()`, `.ctor(GraphicsPath)`, `.ctor(Rectangle)`, `.ctor(RectangleF)`, `.ctor(RegionData)`, `Clone()`, `Dispose()`, `GetBounds(Graphics)`, `Intersect(GraphicsPath)`, `Intersect(Rectangle)`, `Intersect(RectangleF)`, `Intersect(Region)`, `IsEmpty(Graphics)`, `IsInfinite(Graphics)`, `IsVisible(Point)`, `IsVisible(Point, Graphics)`, `IsVisible(PointF)`, `IsVisible(PointF, Graphics)`, `IsVisible(Rectangle)`, `IsVisible(Rectangle, Graphics)`, `IsVisible(RectangleF)`, `IsVisible(RectangleF, Graphics)`, `IsVisible(float, float)`, `IsVisible(float, float, Graphics)`, `IsVisible(float, float, float, float)`, `IsVisible(float, float, float, float, Graphics)`, `IsVisible(int, int, Graphics)`, `IsVisible(int, int, int, int)`, `IsVisible(int, int, int, int, Graphics)`, `MakeEmpty()`, `MakeInfinite()`, `Translate(float, float)`, `Translate(int, int)`, `Union(GraphicsPath)`, `Union(Rectangle)`, `Union(RectangleF)`, `Union(Region)`

#### `RotateFlipType`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (16): every member

#### `Size` (58)

mapped

Mapped (24): every member; used: `.ctor(int, int)` (57)

#### `SizeF` (10)

mapped

Mapped (24): every member; used: `.ctor(float, float)` (10)

#### `SolidBrush` (8)

mapped: → `WinForms.Drawing.SolidBrush`

Mapped (2): every member; used: `.ctor(Color)` (4)

#### `StockIconId`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (93): every member

#### `StockIconOptions`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (5): every member

#### `StringAlignment` (2)

mapped: → `WinForms.Drawing.StringAlignment`

Mapped (3): every member; used: `Center` (2)

#### `StringDigitSubstitute`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (4): every member

#### `StringFormat` (2)

mapped: → `WinForms.Drawing.StringFormat`; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (5):

- `DigitSubstitutionLanguage`, `DigitSubstitutionMethod`, `SetDigitSubstitution(int, StringDigitSubstitute)`: Digits are drawn as the platform draws them.
- `GetTabStops(out float)`, `SetTabStops(float, float[])`: Tabs are drawn as the platform draws them.

Mapped (14): `.ctor()` (1), `.ctor(StringFormat)`, `.ctor(StringFormatFlags)`, `.ctor(StringFormatFlags, int)`, `Alignment` (1), `Clone()`, `Dispose()`, `FormatFlags`, `GenericDefault`, `GenericTypographic`, `HotkeyPrefix`, `LineAlignment` (1), `SetMeasurableCharacterRanges(CharacterRange[])`, `Trimming`

#### `StringFormatFlags`

mapped: → `WinForms.Drawing.StringFormatFlags`

Mapped (9): every member

#### `StringTrimming`

mapped: → `WinForms.Drawing.StringTrimming`

Mapped (6): every member

#### `StringUnit`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (8): every member

#### `SystemBrushes`

mapped: → `WinForms.Drawing.SystemBrushes`

Mapped (34): every member

#### `SystemColors` (1)

mapped: → `WinForms.Drawing.SystemColors`; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (1):

- `UseAlternativeColorSet`: Dark mode follows the NativeForms theme.

Mapped (33): `ActiveBorder`, `ActiveCaption`, `ActiveCaptionText`, `AppWorkspace`, `ButtonFace`, `ButtonHighlight`, `ButtonShadow`, `Control`, `ControlDark`, `ControlDarkDark`, `ControlLight`, `ControlLightLight`, `ControlText`, `Desktop`, `GradientActiveCaption`, `GradientInactiveCaption`, `GrayText`, `Highlight`, `HighlightText`, `HotTrack`, `InactiveBorder` (1), `InactiveCaption`, `InactiveCaptionText`, `Info`, `InfoText`, `Menu`, `MenuBar`, `MenuHighlight`, `MenuText`, `ScrollBar`, `Window`, `WindowFrame`, `WindowText`

#### `SystemFonts`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (9): every member

#### `SystemIcons`

mapped: → `Drawing.SystemIcons`; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (2):

- `GetStockIcon(StockIconId, StockIconOptions)`, `GetStockIcon(StockIconId, int)`: The stock icon catalogue of Windows; the ten SystemIcons properties cover the standard ones.

Mapped (10): `Application`, `Asterisk`, `Error`, `Exclamation`, `Hand`, `Information`, `Question`, `Shield`, `Warning`, `WinLogo`

#### `SystemPens`

mapped: → `WinForms.Drawing.SystemPens`

Mapped (34): every member

#### `TextureBrush`

mapped: → `WinForms.Drawing.TextureBrush`

Mapped (20): every member

#### `ToolboxBitmapAttribute`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (10): every member; used: `.ctor(Type)` (1)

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

#### `UITypeEditor`

out of scope: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

Out of scope (10):

- `.ctor()`, `EditValue(IServiceProvider, object)`, `EditValue(ITypeDescriptorContext, IServiceProvider, object)`, `GetEditStyle()`, `GetEditStyle(ITypeDescriptorContext)`, `GetPaintValueSupported()`, `GetPaintValueSupported(ITypeDescriptorContext)`, `IsDropDownResizable`, `PaintValue(PaintValueEventArgs)`, `PaintValue(object, Graphics, Rectangle)`: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

#### `UITypeEditorEditStyle`

out of scope: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

Out of scope (3):

- `DropDown`, `Modal`, `None`: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

### System.Drawing.Drawing2D

#### `AdjustableArrowCap`

missing: No custom caps.; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (6):

- `.ctor(float, float)`, `.ctor(float, float, bool)`, `Filled`, `Height`, `MiddleInset`, `Width`: No custom caps.

#### `Blend`

mapped: → `WinForms.Drawing.Blend`

Mapped (4): every member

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

#### `DashStyle`

mapped: → `Drawing.DashStyle`; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (1):

- `Custom`: Only the five dash styles.

Mapped (5): `Dash`, `DashDot`, `DashDotDot`, `Dot`, `Solid`

#### `FillMode`

mapped: → `Drawing.FillMode`

Mapped (2): every member

#### `FlushIntention`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (2): every member

#### `GraphicsContainer`

mapped: → `WinForms.Drawing.GraphicsContainer`

#### `GraphicsPath`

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

Mapped (85): `.ctor()`, `.ctor(FillMode)`, `AddArc(Rectangle, float, float)`, `AddArc(RectangleF, float, float)`, `AddArc(float, float, float, float, float, float)`, `AddArc(int, int, int, int, float, float)`, `AddBezier(Point, Point, Point, Point)`, `AddBezier(PointF, PointF, PointF, PointF)`, `AddBezier(float, float, float, float, float, float, float, float)`, `AddBezier(int, int, int, int, int, int, int, int)`, `AddBeziers(params PointF[])`, `AddBeziers(params Point[])`, `AddBeziers(params ReadOnlySpan<Point>)`, `AddBeziers(params ReadOnlySpan<PointF>)`, `AddClosedCurve(PointF[], float)`, `AddClosedCurve(Point[], float)`, `AddClosedCurve(ReadOnlySpan<Point>, float)`, `AddClosedCurve(ReadOnlySpan<PointF>, float)`, `AddClosedCurve(params PointF[])`, `AddClosedCurve(params Point[])`, `AddClosedCurve(params ReadOnlySpan<Point>)`, `AddClosedCurve(params ReadOnlySpan<PointF>)`, `AddCurve(PointF[], float)`, `AddCurve(PointF[], int, int, float)`, `AddCurve(Point[], float)`, `AddCurve(Point[], int, int, float)`, `AddCurve(ReadOnlySpan<Point>)`, `AddCurve(ReadOnlySpan<Point>, float)`, `AddCurve(ReadOnlySpan<PointF>, float)`, `AddCurve(params PointF[])`, `AddCurve(params Point[])`, `AddCurve(params ReadOnlySpan<PointF>)`, `AddEllipse(Rectangle)`, `AddEllipse(RectangleF)`, `AddEllipse(float, float, float, float)`, `AddEllipse(int, int, int, int)`, `AddLine(Point, Point)`, `AddLine(PointF, PointF)`, `AddLine(float, float, float, float)`, `AddLine(int, int, int, int)`, `AddLines(params PointF[])`, `AddLines(params Point[])`, `AddLines(params ReadOnlySpan<Point>)`, `AddLines(params ReadOnlySpan<PointF>)`, `AddPath(GraphicsPath, bool)`, `AddPie(Rectangle, float, float)`, `AddPie(float, float, float, float, float, float)`, `AddPie(int, int, int, int, float, float)`, `AddPolygon(params PointF[])`, `AddPolygon(params Point[])`, `AddPolygon(params ReadOnlySpan<Point>)`, `AddPolygon(params ReadOnlySpan<PointF>)`, `AddRectangle(Rectangle)`, `AddRectangle(RectangleF)`, `AddRectangles(params ReadOnlySpan<Rectangle>)`, `AddRectangles(params ReadOnlySpan<RectangleF>)`, `AddRectangles(params RectangleF[])`, `AddRectangles(params Rectangle[])`, `AddRoundedRectangle(Rectangle, Size)`, `AddRoundedRectangle(RectangleF, SizeF)`, `Clone()`, `CloseAllFigures()`, `CloseFigure()`, `Dispose()`, `FillMode`, `Flatten()`, `Flatten(Matrix)`, `Flatten(Matrix, float)`, `GetBounds()`, `GetBounds(Matrix)`, `GetBounds(Matrix, Pen)`, `GetLastPoint()`, `IsVisible(Point)`, `IsVisible(Point, Graphics)`, `IsVisible(PointF)`, `IsVisible(PointF, Graphics)`, `IsVisible(float, float)`, `IsVisible(float, float, Graphics)`, `IsVisible(int, int)`, `IsVisible(int, int, Graphics)`, `PathPoints`, `PointCount`, `Reset()`, `StartFigure()`, `Transform(Matrix)`

#### `GraphicsPathIterator`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (15): every member

#### `GraphicsState`

mapped: → `WinForms.Drawing.GraphicsState`

#### `HatchBrush`

mapped: → `WinForms.Drawing.HatchBrush`

Mapped (5): every member

#### `HatchStyle`

mapped: → `WinForms.Drawing.HatchStyle`

Mapped (56): every member

#### `InterpolationMode`

mapped: → `WinForms.Drawing.InterpolationMode`

Mapped (9): every member

#### `LineCap`

mapped: → `WinForms.Drawing.LineCap`

Mapped (11): every member

#### `LineJoin`

mapped: → `WinForms.Drawing.LineJoin`

Mapped (4): every member

#### `LinearGradientBrush`

mapped: → `WinForms.Drawing.LinearGradientBrush`; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (17):

- `MultiplyTransform(Matrix)`, `MultiplyTransform(Matrix, MatrixOrder)`, `ResetTransform()`, `RotateTransform(float)`, `RotateTransform(float, MatrixOrder)`, `ScaleTransform(float, float)`, `ScaleTransform(float, float, MatrixOrder)`, `Transform`, `TranslateTransform(float, float)`, `TranslateTransform(float, float, MatrixOrder)`: No brush transforms.
- `SetBlendTriangularShape(float)`, `SetBlendTriangularShape(float, float)`, `SetSigmaBellShape(float)`, `SetSigmaBellShape(float, float)`: Only linear blends.
- `InterpolationColors`: Only two colours.
- `Blend`: Only two-colour linear blends.
- `WrapMode`: The gradient is clamped at the brush's rectangle.

Mapped (11): `.ctor(Point, Point, Color, Color)`, `.ctor(PointF, PointF, Color, Color)`, `.ctor(Rectangle, Color, Color, LinearGradientMode)`, `.ctor(Rectangle, Color, Color, float)`, `.ctor(Rectangle, Color, Color, float, bool)`, `.ctor(RectangleF, Color, Color, LinearGradientMode)`, `.ctor(RectangleF, Color, Color, float)`, `.ctor(RectangleF, Color, Color, float, bool)`, `GammaCorrection`, `LinearColors`, `Rectangle`

#### `LinearGradientMode`

mapped: → `WinForms.Drawing.LinearGradientMode`

Mapped (4): every member

#### `Matrix`

mapped: → `WinForms.Drawing.Matrix`; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (6):

- `MatrixElements`: Use Elements.
- `VectorTransformPoints(params Point[])`, `VectorTransformPoints(params ReadOnlySpan<Point>)`: Use TransformVectors.
- `.ctor(Matrix3x2)`, `.ctor(Rectangle, params Point[])`, `.ctor(RectangleF, params PointF[])`: `WinForms.Drawing.Matrix` has no such member

Mapped (31): `.ctor()`, `.ctor(float, float, float, float, float, float)`, `Clone()`, `Dispose()`, `Elements`, `Invert()`, `IsIdentity`, `IsInvertible`, `Multiply(Matrix)`, `Multiply(Matrix, MatrixOrder)`, `OffsetX`, `OffsetY`, `Reset()`, `Rotate(float)`, `Rotate(float, MatrixOrder)`, `RotateAt(float, PointF)`, `RotateAt(float, PointF, MatrixOrder)`, `Scale(float, float)`, `Scale(float, float, MatrixOrder)`, `Shear(float, float)`, `Shear(float, float, MatrixOrder)`, `TransformPoints(params PointF[])`, `TransformPoints(params Point[])`, `TransformPoints(params ReadOnlySpan<Point>)`, `TransformPoints(params ReadOnlySpan<PointF>)`, `TransformVectors(params PointF[])`, `TransformVectors(params Point[])`, `TransformVectors(params ReadOnlySpan<Point>)`, `TransformVectors(params ReadOnlySpan<PointF>)`, `Translate(float, float)`, `Translate(float, float, MatrixOrder)`

#### `MatrixOrder`

mapped: → `WinForms.Drawing.MatrixOrder`

Mapped (2): every member

#### `PathData`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (3): every member

#### `PathGradientBrush`

mapped: → `WinForms.Drawing.PathGradientBrush`

Mapped (31): every member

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

#### `SmoothingMode`

mapped: → `WinForms.Drawing.SmoothingMode`

Mapped (6): every member

#### `WarpMode`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (2): every member

#### `WrapMode`

mapped: → `WinForms.Drawing.WrapMode`

Mapped (5): every member

### System.Drawing.Imaging

#### `BitmapData`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (7): every member

#### `CachedBitmap`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (2): every member

#### `ColorAdjustType`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (7): every member

#### `ColorChannelFlag`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (5): every member

#### `ColorMap`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (3): every member

#### `ColorMapType`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (2): every member

#### `ColorMatrix`

missing: Colour matrices have no counterpart.; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (29):

- `.ctor()`, `.ctor(float[][])`, `.ctor(params ReadOnlySpan<float>)`, `Matrix00`, `Matrix01`, `Matrix02`, `Matrix03`, `Matrix04`, `Matrix10`, `Matrix11`, `Matrix12`, `Matrix13`, `Matrix14`, `Matrix20`, `Matrix21`, `Matrix22`, `Matrix23`, `Matrix24`, `Matrix30`, `Matrix31`, `Matrix32`, `Matrix33`, `Matrix34`, `Matrix40`, `Matrix41`, `Matrix42`, `Matrix43`, `Matrix44`, `this[int, int]`: Colour matrices have no counterpart.

#### `ColorMatrixFlag`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (3): every member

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

#### `ImageAttributes`

missing: Colour matrices and remapping have no counterpart.; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (51):

- `.ctor()`, `ClearBrushRemapTable()`, `ClearColorKey()`, `ClearColorKey(ColorAdjustType)`, `ClearColorMatrix()`, `ClearColorMatrix(ColorAdjustType)`, `ClearGamma()`, `ClearGamma(ColorAdjustType)`, `ClearNoOp()`, `ClearNoOp(ColorAdjustType)`, `ClearOutputChannel()`, `ClearOutputChannel(ColorAdjustType)`, `ClearOutputChannelColorProfile()`, `ClearOutputChannelColorProfile(ColorAdjustType)`, `ClearRemapTable()`, `ClearRemapTable(ColorAdjustType)`, `ClearThreshold()`, `ClearThreshold(ColorAdjustType)`, `Clone()`, `Dispose()`, `GetAdjustedPalette(ColorPalette, ColorAdjustType)`, `SetBrushRemapTable(params ColorMap[])`, `SetBrushRemapTable(params ReadOnlySpan<(Color OldColor, Color NewColor)>)`, `SetBrushRemapTable(params ReadOnlySpan<ColorMap>)`, `SetColorKey(Color, Color)`, `SetColorKey(Color, Color, ColorAdjustType)`, `SetColorMatrices(ColorMatrix, ColorMatrix)`, `SetColorMatrices(ColorMatrix, ColorMatrix, ColorMatrixFlag)`, `SetColorMatrices(ColorMatrix, ColorMatrix, ColorMatrixFlag, ColorAdjustType)`, `SetColorMatrix(ColorMatrix)`, `SetColorMatrix(ColorMatrix, ColorMatrixFlag)`, `SetColorMatrix(ColorMatrix, ColorMatrixFlag, ColorAdjustType)`, `SetGamma(float)`, `SetGamma(float, ColorAdjustType)`, `SetNoOp()`, `SetNoOp(ColorAdjustType)`, `SetOutputChannel(ColorChannelFlag)`, `SetOutputChannel(ColorChannelFlag, ColorAdjustType)`, `SetOutputChannelColorProfile(string)`, `SetOutputChannelColorProfile(string, ColorAdjustType)`, `SetRemapTable(ColorAdjustType, params ReadOnlySpan<(Color OldColor, Color NewColor)>)`, `SetRemapTable(ColorAdjustType, params ReadOnlySpan<ColorMap>)`, `SetRemapTable(ColorMap[], ColorAdjustType)`, `SetRemapTable(params ColorMap[])`, `SetRemapTable(params ReadOnlySpan<(Color OldColor, Color NewColor)>)`, `SetRemapTable(params ReadOnlySpan<ColorMap>)`, `SetThreshold(float)`, `SetThreshold(float, ColorAdjustType)`, `SetWrapMode(WrapMode)`, `SetWrapMode(WrapMode, Color)`, `SetWrapMode(WrapMode, Color, bool)`: Colour matrices and remapping have no counterpart.

#### `ImageCodecFlags`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (9): every member

#### `ImageCodecInfo`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (13): every member

#### `ImageFlags`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (14): every member

#### `ImageFormat`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (14): every member

#### `ImageLockMode`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (4): every member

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

#### `PixelFormat`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (23): every member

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

#### `Margins`

mapped: → `Printing.Margins`

Mapped (9): every member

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

#### `PrintDocument`

mapped: → `Printing.PrintDocument`; missing ones: Printing (#767)

Missing (1):

- `PrintController`

Mapped (14): `.ctor()`, `BeginPrint`, `DefaultPageSettings`, `DocumentName`, `EndPrint`, `OnBeginPrint(PrintEventArgs)`, `OnEndPrint(PrintEventArgs)`, `OnPrintPage(PrintPageEventArgs)`, `OnQueryPageSettings(QueryPageSettingsEventArgs)`, `OriginAtMargins`, `Print()`, `PrintPage`, `PrinterSettings`, `QueryPageSettings`

#### `PrintEventArgs`

mapped: → `Printing.PrintEventArgs`

Mapped (2): every member

#### `PrintEventHandler`

mapped: → `System.EventHandler<Printing.PrintEventArgs>`

#### `PrintPageEventArgs`

mapped: → `Printing.PrintPageEventArgs`

Mapped (7): every member

#### `PrintPageEventHandler`

mapped: → `System.EventHandler<Printing.PrintPageEventArgs>`

#### `PrintRange`

mapped: → `Printing.PrintRange`

Mapped (4): every member

#### `PrinterResolution`

missing: no NativeForms counterpart; missing ones: Printing (#767)

Missing (4): every member

#### `PrinterResolutionKind`

missing: no NativeForms counterpart; missing ones: Printing (#767)

Missing (5): every member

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

Missing (3): every member

#### `GenericFontFamilies`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (3): every member

#### `HotkeyPrefix`

mapped: → `WinForms.Drawing.HotkeyPrefix`

Mapped (3): every member

#### `InstalledFontCollection`

missing: Fonts come from the platform.; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (1):

- `.ctor()`: Fonts come from the platform.

#### `PrivateFontCollection`

missing: Fonts come from the platform.; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (3):

- `.ctor()`, `AddFontFile(string)`, `AddMemoryFont(nint, int)`: Fonts come from the platform.

#### `TextRenderingHint`

mapped: → `WinForms.Drawing.TextRenderingHint`

Mapped (6): every member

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

#### `AccessibleObject`

mapped: → `AccessibleObject`; missing ones: Accessibility objects (#269)

Missing (11):

- `GetSelected()`, `HitTest(int, int)`, `KeyboardShortcut`, `Navigate(AccessibleNavigation)`, `RaiseAutomationNotification(AutomationNotificationKind, AutomationNotificationProcessing, string)`, `RaiseLiveRegionChanged()`, `Select(AccessibleSelection)`, `UseStdAccessibleObjects(nint)`, `UseStdAccessibleObjects(nint, int)`
- `Name (set)`, `Value (set)`: an assignment: NativeForms has no setter

Mapped (15): `.ctor()`, `Bounds`, `DefaultAction`, `Description`, `DoDefaultAction()`, `GetChild(int)`, `GetChildCount()`, `GetFocused()`, `GetHelpTopic(out string)`, `Help`, `Name`, `Parent`, `Role`, `State`, `Value`

#### `AccessibleRole`

mapped: → `AccessibleRole`; missing ones: Accessibility objects (#269)

Missing (37):

- `Alert`, `Animation`, `Application`, `Border`, `Caret`, `Cell`, `Character`, `Chart`, `Client`, `Clock`, `Column`, `ColumnHeader`, `Cursor`, `Diagram`, `Dial`, `Dialog`, `Document`, `Equation`, `Grip`, `HelpBalloon`, `HotkeyField`, `Indicator`, `IpAddress`, `MenuPopup`, `None`, `OutlineButton`, `OutlineItem`, `PropertyPage`, `Row`, `RowHeader`, `Separator`, `Sound`, `SpinButton`, `StatusBar`, `TitleBar`, `ToolTip`, `WhiteSpace`: no NativeForms value

Mapped (29): `ButtonDropDown`, `ButtonDropDownGrid`, `ButtonMenu`, `CheckButton`, `ComboBox`, `Default`, `DropList`, `Graphic`, `Grouping`, `Link`, `List`, `ListItem`, `MenuBar`, `MenuItem`, `Outline`, `PageTab`, `PageTabList`, `Pane`, `ProgressBar`, `PushButton`, `RadioButton`, `ScrollBar`, `Slider`, `SplitButton`, `StaticText`, `Table`, `Text`, `ToolBar`, `Window`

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

#### `AnchorStyles` (19)

mapped: → `AnchorStyles`

Mapped (5): every member; used: `Bottom` (1), `Left` (3), `Right` (5), `Top` (5)

#### `Appearance`

mapped: → `Appearance`

Mapped (2): every member

#### `Application` (13)

mapped: → `Application`; missing ones: Application, input and system services (#769)

Missing (25):

- `AllowQuit`, `ColorMode`, `CommonAppDataPath`, `CommonAppDataRegistry`, `CurrentCulture`, `CurrentInputLanguage`, `EnterThreadModal`, `FilterMessage(ref Message)`, `HighDpiMode`, `IsDarkModeEnabled`, `LeaveThreadModal`, `LocalUserAppDataPath`, `RaiseIdle(EventArgs)`, `RegisterMessageLoop(Application.MessageLoopCallback)`, `Restart()`, `SafeTopLevelCaptionFormat`, `SetColorMode(SystemColorMode)`, `SetDefaultFont(Font)`, `SetSuspendState(PowerState, bool, bool)`, `SystemColorMode`, `UnregisterMessageLoop()`, `UseVisualStyles`, `UserAppDataPath`, `UserAppDataRegistry`, `VisualStyleState`

Out of scope (1):

- `OleRequired()`: COM OLE initialization of the UI thread; no backend needs it

Rewritten (6):

- `SetCompatibleTextRenderingDefault(bool)` (3): dropped: the backend renders text
- `SetHighDpiMode(HighDpiMode)` (1): dropped: the backend supplies high DPI
- `EnableVisualStyles()` (4): dropped: the backend supplies the theme
- `Run()`, `Run(ApplicationContext)`, `Run(Form)` (3): the Win32, GTK and Cocoa backends are registered before the form runs

Mapped (22): `AddMessageFilter(IMessageFilter)`, `ApplicationExit`, `CompanyName`, `DoEvents()`, `ExecutablePath`, `Exit()` (1), `Exit(CancelEventArgs)`, `ExitThread()`, `Idle`, `MessageLoop`, `OnThreadException(Exception)`, `OpenForms`, `ProductName`, `ProductVersion`, `RemoveMessageFilter(IMessageFilter)`, `RenderWithVisualStyles`, `SetUnhandledExceptionMode(UnhandledExceptionMode)`, `SetUnhandledExceptionMode(UnhandledExceptionMode, bool)`, `StartupPath`, `ThreadException`, `ThreadExit`, `UseWaitCursor`

#### `Application.MessageLoopCallback`

missing: no `MessageLoopCallback` in NativeForms; missing ones: Application, input and system services (#769)

#### `ApplicationContext`

mapped: → `ApplicationContext`

Mapped (10): every member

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

#### `AutoScaleMode` (10)

mapped: → `AutoScaleMode`

Mapped (4): every member; used: `Font` (10)

#### `AutoSizeMode`

mapped: → `AutoSizeMode`

Mapped (2): every member

#### `AutoValidate`

mapped: → `AutoValidate`

Mapped (4): every member

#### `AxHost`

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

#### `AxHost.State`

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

Mapped (2): `Count`, `GetEnumerator()`

#### `BatteryChargeStatus`

missing: no `BatteryChargeStatus` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (6): every member

#### `BindableComponent`

missing: no `BindableComponent` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (2):

- `.ctor()`, `OnBindingContextChanged(EventArgs)`

Mapped (3): `BindingContext`, `BindingContextChanged`, `DataBindings`

#### `Binding`

mapped: → `Binding`

Mapped (28): every member

#### `BindingCompleteContext`

mapped: → `BindingCompleteContext`

Mapped (2): every member

#### `BindingCompleteEventArgs`

mapped: → `BindingCompleteEventArgs`

Mapped (9): every member

#### `BindingCompleteEventHandler`

mapped: → `System.EventHandler<BindingCompleteEventArgs>`

#### `BindingCompleteState`

mapped: → `BindingCompleteState`

Mapped (3): every member

#### `BindingContext`

mapped: → `BindingContext`; missing ones: Data binding (#716)

Missing (9):

- `Add(object, BindingManagerBase)`, `AddCore(object, BindingManagerBase)`, `Clear()`, `ClearCore()`, `CollectionChanged`, `OnCollectionChanged(CollectionChangeEventArgs)`, `Remove(object)`, `RemoveCore(object)`, `UpdateBinding(BindingContext, Binding)`

Mapped (6): `.ctor()`, `Contains(object)`, `Contains(object, string)`, `IsReadOnly`, `this[object, string]`, `this[object]`

#### `BindingManagerBase`

mapped: → `BindingManagerBase`; missing ones: Data binding (#716)

Missing (8):

- `GetItemProperties()`, `GetItemProperties(ArrayList, ArrayList)`, `GetItemProperties(Type, int, ArrayList, ArrayList)`, `GetListName(ArrayList)`, `UpdateIsBinding()`, `onCurrentChangedHandler`, `onPositionChangedHandler`
- `.ctor()`: NativeForms' constructors are protected

Mapped (22): `AddNew()`, `BindingComplete`, `Bindings`, `CancelCurrentEdit()`, `Count`, `Current`, `CurrentChanged`, `CurrentItemChanged`, `DataError`, `EndCurrentEdit()`, `IsBindingSuspended`, `OnBindingComplete(BindingCompleteEventArgs)`, `OnCurrentChanged(EventArgs)`, `OnCurrentItemChanged(EventArgs)`, `OnDataError(Exception)`, `Position`, `PositionChanged`, `PullData()`, `PushData()`, `RemoveAt(int)`, `ResumeBinding()`, `SuspendBinding()`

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

#### `BindingSource`

mapped: → `BindingSource`; missing ones: Data binding (#716)

Missing (14):

- `ApplySort(ListSortDescriptionCollection)`, `ApplySort(PropertyDescriptor, ListSortDirection)`, `GetItemProperties(PropertyDescriptor[])`, `GetListName(PropertyDescriptor[])`, `GetRelatedCurrencyManager(string)`, `ResetAllowNew()`, `SortDescriptions`, `SortDirection`, `SortProperty`, `SupportsAdvancedSorting`, `SupportsChangeNotification`, `SupportsFiltering`, `SupportsSearching`, `SupportsSorting`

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

Mapped (57): `.ctor()`, `.ctor(IContainer)`, `.ctor(object, string)`, `Add(object)`, `AddNew()`, `AddingNew`, `AllowEdit`, `AllowNew`, `AllowRemove`, `BindingComplete`, `CancelEdit()`, `Clear()`, `Contains(object)`, `CopyTo(Array, int)`, `Count`, `CurrencyManager`, `Current`, `CurrentChanged`, `CurrentItemChanged`, `DataError`, `DataMember`, `DataMemberChanged`, `DataSource`, `DataSourceChanged`, `EndEdit()`, `Filter`, `Find(PropertyDescriptor, object)`, `Find(string, object)`, `GetEnumerator()`, `IndexOf(object)`, `Insert(int, object)`, `IsBindingSuspended`, `IsFixedSize`, `IsReadOnly`, `IsSorted`, `IsSynchronized`, `List`, `MoveFirst()`, `MoveLast()`, `MoveNext()`, `MovePrevious()`, `Position`, `PositionChanged`, `RaiseListChangedEvents`, `Remove(object)`, `RemoveAt(int)`, `RemoveCurrent()`, `RemoveFilter()`, `RemoveSort()`, `ResetBindings(bool)`, `ResetCurrentItem()`, `ResetItem(int)`, `ResumeBinding()`, `Sort`, `SuspendBinding()`, `SyncRoot`, `this[int]`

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

#### `BorderStyle`

mapped: → `BorderStyle`

Mapped (3): every member

#### `BoundsSpecified`

missing: no `BoundsSpecified` in NativeForms; missing ones: Control, form and layout members (#770)

Missing (8): every member

#### `Button` (8)

mapped: → `Button`; missing ones: Remaining controls and types (#771)

Missing (1):

- `NotifyDefault(bool)`

Mapped (6): `.ctor()` (3), `AutoSizeMode`, `DialogResult` (2), `DoubleClick`, `MouseDoubleClick`, `PerformClick()`

#### `ButtonBase`

mapped: → `ButtonBase`; missing ones: Remaining controls and types (#771)

Missing (4):

- `ImeModeChanged`, `IsDefault`, `OnRequestCommandExecute(EventArgs)`, `ResetFlagsandPaint()`

Rewritten (3):

- `UseVisualStyleBackColor` (3): dropped: NativeForms always draws in the current theme; there is no classic look to opt out of.
- `UseCompatibleTextRendering`: dropped: NativeForms has one text renderer; there is no GDI+ compatibility mode to choose.
- `ImeMode`: dropped: The platform's input method handles text entry; NativeForms has no per-control IME mode.

Mapped (21): `.ctor()`, `AutoEllipsis`, `AutoSizeChanged`, `Command`, `CommandCanExecuteChanged`, `CommandChanged`, `CommandParameter`, `CommandParameterChanged`, `FlatAppearance`, `FlatStyle`, `Image`, `ImageAlign`, `ImageIndex`, `ImageKey`, `ImageList`, `OnCommandCanExecuteChanged(EventArgs)`, `OnCommandChanged(EventArgs)`, `OnCommandParameterChanged(EventArgs)`, `TextAlign`, `TextImageRelation`, `UseMnemonic`

#### `ButtonBase.ButtonBaseAccessibleObject`

missing: no `ButtonBase.ButtonBaseAccessibleObject` in NativeForms; missing ones: Accessibility objects (#269)

Missing (1): every member

#### `ButtonBorderStyle`

mapped: → `WinForms.Drawing.ButtonBorderStyle`

Mapped (6): every member

#### `ButtonRenderer`

missing: no `ButtonRenderer` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (10): every member

#### `ButtonState`

mapped: → `WinForms.Drawing.ButtonState`

Mapped (6): every member

#### `CacheVirtualItemsEventArgs`

mapped: → `CacheVirtualItemsEventArgs`

Mapped (3): every member

#### `CacheVirtualItemsEventHandler`

mapped: → `System.EventHandler<CacheVirtualItemsEventArgs>`

#### `CaptionButton`

missing: no `CaptionButton` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (5): every member

#### `CharacterCasing`

mapped: → `CharacterCasing`

Mapped (3): every member

#### `CheckBox`

mapped: → `CheckBox`

Mapped (15): every member

#### `CheckBox.CheckBoxAccessibleObject`

missing: no `CheckBox.CheckBoxAccessibleObject` in NativeForms; missing ones: Accessibility objects (#269)

Missing (1): every member

#### `CheckBoxRenderer`

missing: no `CheckBoxRenderer` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (9): every member

#### `CheckState`

mapped: → `CheckState`

Mapped (3): every member

#### `CheckedListBox`

mapped: → `CheckedListBox`; missing ones: Lists, trees and image lists (#765)

Missing (2):

- `GetItemCheckState(int)`, `SetItemCheckState(int, CheckState)`

Rewritten (1):

- `UseCompatibleTextRendering`: dropped: NativeForms has one text renderer; there is no GDI+ compatibility mode to choose.

Mapped (21): `.ctor()`, `CheckOnClick`, `CheckedIndices`, `CheckedItems`, `Click`, `DataSource`, `DataSourceChanged`, `DisplayMember`, `DisplayMemberChanged`, `DrawItem`, `GetItemChecked(int)`, `ItemCheck`, `Items`, `MeasureItem`, `MouseClick`, `OnItemCheck(ItemCheckEventArgs)`, `Padding`, `SetItemChecked(int, bool)`, `ThreeDCheckBoxes`, `ValueMember`, `ValueMemberChanged`

#### `CheckedListBox.CheckedIndexCollection`

mapped: → `System.Collections.Generic.IReadOnlyList<int>` (through `CheckedListBox.CheckedIndices`); missing ones: Lists, trees and image lists (#765)

Missing (4):

- `Contains(int)`, `CopyTo(Array, int)`, `IndexOf(int)`, `IsReadOnly`

Mapped (3): `Count`, `GetEnumerator()`, `this[int]`

#### `CheckedListBox.CheckedItemCollection`

mapped: → `System.Collections.Generic.IReadOnlyList<object?>` (through `CheckedListBox.CheckedItems`); missing ones: Lists, trees and image lists (#765)

Missing (5):

- `Contains(object)`, `CopyTo(Array, int)`, `IndexOf(object)`, `IsReadOnly`
- `this[int] (set)`: an assignment: NativeForms has no setter

Mapped (3): `Count`, `GetEnumerator()`, `this[int]`

#### `CheckedListBox.ObjectCollection`

mapped: → `ComponentModel.ObservableList<object?>` (through `CheckedListBox.Items`); missing ones: Lists, trees and image lists (#765)

Missing (2):

- `Add(object, CheckState)`, `Add(object, bool)`: NativeForms has it with other parameters

Mapped (1): `.ctor(CheckedListBox)`

#### `Clipboard`

mapped: → `Clipboard`; missing ones: Drag and drop and the clipboard (#764)

Missing (18):

- `ContainsAudio()`, `ContainsData(string)`, `ContainsFileDropList()`, `GetAudioStream()`, `GetData(string)`, `GetFileDropList()`, `SetAudio(Stream)`, `SetAudio(byte[])`, `SetData(string, object)`, `SetDataAsJson<T>(string, T)`, `SetFileDropList(StringCollection)`, `TryGetData<T>(out T)`, `TryGetData<T>(string, Func<TypeName, Type>, out T)`, `TryGetData<T>(string, out T)`
- `ContainsText(TextDataFormat)`, `GetText(TextDataFormat)`, `SetDataObject(object, bool, int, int)`, `SetText(string, TextDataFormat)`: NativeForms has it with other parameters

Mapped (10): `Clear()`, `ContainsImage()`, `ContainsText()`, `GetDataObject()`, `GetImage()`, `GetText()`, `SetDataObject(object)`, `SetDataObject(object, bool)`, `SetImage(Image)`, `SetText(string)`

#### `CloseReason`

mapped: → `CloseReason`; missing ones: Remaining controls and types (#771)

Missing (3):

- `FormOwnerClosing`, `TaskManagerClosing`, `WindowsShutDown`

Mapped (4): `ApplicationExitCall`, `MdiFormClosing`, `None`, `UserClosing`

#### `ColorDepth`

mapped: → `ColorDepth`

Mapped (5): every member

#### `ColorDialog`

mapped: → `ColorDialog`; missing ones: Application, input and system services (#769)

Missing (3):

- `CustomColors`, `Instance`, `Options`

Mapped (7): `.ctor()`, `AllowFullOpen`, `AnyColor`, `Color`, `FullOpen`, `ShowHelp`, `SolidColorOnly`

#### `ColumnClickEventArgs`

mapped: → `ColumnClickEventArgs`

Mapped (2): every member

#### `ColumnClickEventHandler`

mapped: → `System.EventHandler<ColumnClickEventArgs>`

#### `ColumnHeader`

mapped: → `ColumnHeader`; missing ones: Lists, trees and image lists (#765)

Missing (6):

- `AutoResize(ColumnHeaderAutoResizeStyle)`, `Clone()`, `ImageList`, `Index`, `ListView`, `Name`

Mapped (10): `.ctor()`, `.ctor(int)`, `.ctor(string)`, `DisplayIndex`, `ImageIndex`, `ImageKey`, `Tag`, `Text`, `TextAlign`, `Width`

#### `ColumnHeaderAutoResizeStyle`

missing: no `ColumnHeaderAutoResizeStyle` in NativeForms; missing ones: Lists, trees and image lists (#765)

Missing (3): every member

#### `ColumnHeaderConverter`

missing: no `ColumnHeaderConverter` in NativeForms; missing ones: Lists, trees and image lists (#765)

Missing (1): every member

#### `ColumnHeaderStyle`

mapped: → `ColumnHeaderStyle`

Mapped (3): every member

#### `ColumnReorderedEventArgs`

mapped: → `ColumnReorderedEventArgs`

Mapped (4): every member

#### `ColumnReorderedEventHandler`

mapped: → `System.EventHandler<ColumnReorderedEventArgs>`

#### `ColumnStyle` (4)

mapped: → `ColumnStyle`

Mapped (4): every member; used: `.ctor(SizeType, float)` (4)

#### `ColumnWidthChangedEventArgs`

mapped: → `ColumnWidthChangedEventArgs`

Mapped (2): every member

#### `ColumnWidthChangedEventHandler`

mapped: → `System.EventHandler<ColumnWidthChangedEventArgs>`

#### `ColumnWidthChangingEventArgs`

mapped: → `ColumnWidthChangingEventArgs`; missing ones: Lists, trees and image lists (#765)

Missing (1):

- `.ctor(int, int, bool)`: NativeForms' constructors take other arguments

Mapped (3): `.ctor(int, int)`, `ColumnIndex`, `NewWidth`

#### `ColumnWidthChangingEventHandler`

mapped: → `System.EventHandler<ColumnWidthChangingEventArgs>`

#### `ComboBox`

mapped: → `ComboBox`; missing ones: Lists, trees and image lists (#765)

Missing (4):

- `AddItemsCore(object[])`, `OnSelectedItemChanged(EventArgs)`, `PreferredHeight`
- `AutoCompleteCustomSource (set)`: an assignment: NativeForms has no setter

Mapped (51): `.ctor()`, `AutoCompleteCustomSource`, `AutoCompleteMode`, `AutoCompleteSource`, `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `BeginUpdate()`, `DataSource`, `DoubleClick`, `DrawItem`, `DrawMode`, `DropDown`, `DropDownClosed`, `DropDownHeight`, `DropDownStyle`, `DropDownStyleChanged`, `DropDownWidth`, `DroppedDown`, `EndUpdate()`, `FindString(string)`, `FindString(string, int)`, `FindStringExact(string)`, `FindStringExact(string, int)`, `FlatStyle`, `GetItemHeight(int)`, `IntegralHeight`, `ItemHeight`, `Items`, `MaxDropDownItems`, `MaxLength`, `MeasureItem`, `OnDrawItem(DrawItemEventArgs)`, `OnDropDown(EventArgs)`, `OnDropDownClosed(EventArgs)`, `OnDropDownStyleChanged(EventArgs)`, `OnMeasureItem(MeasureItemEventArgs)`, `OnSelectionChangeCommitted(EventArgs)`, `OnTextUpdate(EventArgs)`, `Padding`, `PaddingChanged`, `Paint`, `Select(int, int)`, `SelectAll()`, `SelectedIndexChanged`, `SelectedItem`, `SelectedText`, `SelectionChangeCommitted`, `SelectionLength`, `SelectionStart`, `Sorted`, `TextUpdate`

#### `ComboBox.ChildAccessibleObject`

missing: no `ComboBox.ChildAccessibleObject` in NativeForms; missing ones: Accessibility objects (#269)

Missing (1): every member

#### `ComboBox.ObjectCollection`

mapped: → `ComponentModel.ObservableList<object?>` (through `ComboBox.Items`)

Mapped (14): every member

#### `ComboBoxRenderer`

missing: no `ComboBoxRenderer` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (7): every member

#### `ComboBoxStyle`

mapped: → `ComboBoxStyle`

Mapped (3): every member

#### `CommonDialog`

mapped: → `CommonDialog`; missing ones: Application, input and system services (#769)

Missing (5):

- `HookProc(nint, int, nint, nint)`, `OwnerWndProc(nint, int, nint, nint)`
- `RunDialog(nint)`: NativeForms has a method of that name
- `Reset()`: NativeForms has it only on `PageSetupDialog`, `PrintDialog`
- `.ctor()`: NativeForms' constructors are protected

Mapped (5): `HelpRequest`, `OnHelpRequest(EventArgs)`, `ShowDialog()`, `ShowDialog(IWin32Window)`, `Tag`

#### `ContainerControl`

missing: no `ContainerControl` in NativeForms; missing ones: Control, form and layout members (#770)

Missing (16):

- `AutoScaleFactor`, `OnAutoValidateChanged(EventArgs)`, `ParentForm`, `ProcessTabKey(bool)`, `ScaleMinMaxSize(float, float, bool)`, `UpdateDefaultButton()`
- `.ctor()`: NativeForms has it only on `DomainUpDown`, `Form`, `NumericUpDown`, `PrintPreviewDialog` and 3 more
- `ActiveControl`, `CurrentAutoScaleDimensions`, `PerformAutoScale()`: NativeForms has it only on `Form`, `PrintPreviewDialog`, `ThreadExceptionDialog`
- `AutoValidate`, `AutoValidateChanged`, `Validate()`, `Validate(bool)`, `ValidateChildren()`, `ValidateChildren(ValidationConstraints)`: NativeForms has it only on `Form`, `PrintPreviewDialog`, `ThreadExceptionDialog`, `UserControl`

Rewritten (2):

- `AutoScaleDimensions` (9), `AutoScaleMode` (9): dropped: NativeForms scales at the form: only Form has AutoScaleMode and AutoScaleDimensions.

#### `ContentsResizedEventArgs`

mapped: → `ContentsResizedEventArgs`

Mapped (2): every member

#### `ContentsResizedEventHandler`

mapped: → `System.EventHandler<ContentsResizedEventArgs>`

#### `ContextMenu`

mapped: → `ContextMenuStrip`; missing ones: Removed .NET Framework controls (Menu, DataGrid, StatusBar, ToolBar) (#762)

Missing (6):

- `OnCollapse(EventArgs)`, `OnPopup(EventArgs)`, `SourceControl`
- `ProcessCmdKey(ref Message, Keys, Control)`: NativeForms has no message-based key preprocessing; handle KeyDown (with KeyPreview on the form).
- `.ctor(MenuItem[])`: NativeForms' constructors take other arguments
- `RightToLeft`: unsupported in the mapping: NativeForms drop-downs lay their items out left to right.

Mapped (5): `.ctor()`, `Collapse`, `Popup`, `Show(Control, Point)`, `Show(Control, Point, LeftRightAlignment)`

#### `ContextMenuStrip`

mapped: → `ContextMenuStrip`; missing ones: ToolStrip, menus and their renderers (#761)

Missing (1):

- `SourceControl`

Rewritten (1):

- `.ctor(IContainer)`: in `InitializeComponent`: created, then added to the form's component container

Mapped (1): `.ctor()`

#### `Control` (2)

mapped: → `Control`; missing ones: Control, form and layout members (#770)

Missing (135):

- `AccessibilityNotifyClients(AccessibleEvents, int)`, `AccessibilityNotifyClients(AccessibleEvents, int, int)`, `AccessibleDefaultActionDescription`, `CanEnableIme`, `CanSelect`, `Capture`, `CheckForIllegalCrossThreadCalls`, `CompanyName`, `Contains(Control)`, `ContainsFocus`, `ContextMenuChanged`, `CreateControl()`, `Created`, `DefaultBackColor`, `DefaultCursor`, `DefaultForeColor`, `DefaultImeMode`, `DefaultMargin`, `DefaultMaximumSize`, `DefaultMinimumSize`, `DefaultPadding`, `DeviceDpi`, `DoDragDropAsJson<T>(T, DragDropEffects)`, `DoDragDropAsJson<T>(T, DragDropEffects, Bitmap, Point, bool)`, `DrawToBitmap(Bitmap, Rectangle)`, `FontHeight`, `GetAccessibilityObjectById(int)`, `GetContainerControl()`, `GetNextControl(Control, bool)`, `GetScaledBounds(Rectangle, SizeF, BoundsSpecified)`, `GetTopLevel()`, `ImeModeBase`, `ImeModeChanged`, `InitLayout()`, `Invalidated`, `InvokeGotFocus(Control, EventArgs)`, `InvokeLostFocus(Control, EventArgs)`, `InvokeOnClick(Control, EventArgs)`, `InvokePaint(Control, PaintEventArgs)`, `InvokePaintBackground(Control, PaintEventArgs)`, `IsAccessible`, `IsAncestorSiteInDesignMode`, `IsInputChar(char)`, `IsKeyLocked(Keys)`, `IsMirrored`, `IsMnemonic(char, string)`, `LayoutEngine`, `LogicalToDeviceUnits(Size)`, `LogicalToDeviceUnits(int)`, `NotifyInvalidate(Rectangle)`, `OnContextMenuChanged(EventArgs)`, `OnCreateControl()`, `OnImeModeChanged(EventArgs)`, `OnInvalidated(InvalidateEventArgs)`, `OnParentBackColorChanged(EventArgs)`, `OnParentBackgroundImageChanged(EventArgs)`, `OnParentBindingContextChanged(EventArgs)`, `OnParentCursorChanged(EventArgs)`, `OnParentDataContextChanged(EventArgs)`, `OnParentEnabledChanged(EventArgs)`, `OnParentFontChanged(EventArgs)`, `OnParentForeColorChanged(EventArgs)`, `OnParentRightToLeftChanged(EventArgs)`, `OnParentVisibleChanged(EventArgs)`, `OnPrint(PaintEventArgs)`, `OnRegionChanged(EventArgs)`, `OnStyleChanged(EventArgs)`, `PreProcessControlMessage(ref Message)`, `PreProcessMessage(ref Message)`, `ProcessDialogChar(char)`, `ProcessKeyEventArgs(ref Message)`, `ProcessKeyMessage(ref Message)`, `ProcessMnemonic(char)`, `ProductName`, `ProductVersion`, `PropagatingImeMode`, `RaiseDragEvent(object, DragEventArgs)`, `RaiseKeyEvent(object, KeyEventArgs)`, `RaiseMouseEvent(object, MouseEventArgs)`, `RaisePaintEvent(object, PaintEventArgs)`, `RecreateHandle()`, `RecreatingHandle`, `ReflectMessage(nint, ref Message)`, `Region`, `RenderRightToLeft`, `RescaleConstantsForDpi(int, int)`, `ResetBindings()`, `ResetImeMode()`, `ResetMouseEventArgs()`, `ResetRightToLeft()`, `ResetText()`, `RtlTranslateAlignment(ContentAlignment)`, `RtlTranslateAlignment(HorizontalAlignment)`, `RtlTranslateAlignment(LeftRightAlignment)`, `RtlTranslateContent(ContentAlignment)`, `RtlTranslateHorizontal(HorizontalAlignment)`, `RtlTranslateLeftRight(LeftRightAlignment)`, `ScaleBitmapLogicalToDevice(ref Bitmap)`, `ScaleChildren`, `ScaleCore(float, float)`, `SetBounds(int, int, int, int)`, `SetBounds(int, int, int, int, BoundsSpecified)`, `SetBoundsCore(int, int, int, int, BoundsSpecified)`, `SetClientSizeCore(int, int)`, `SetTopLevel(bool)`, `SetVisibleCore(bool)`, `SizeFromClientSize(Size)`, `TopLevelControl`, `UpdateBounds()`, `UpdateBounds(int, int, int, int)`, `UpdateBounds(int, int, int, int, int, int)`, `UpdateZOrder()`, `WindowTarget`
- `OnNotifyMessage(Message)`: NativeForms controls have no window messages.
- `CreateControlsInstance()`: NativeForms has a method of that name
- `SelectNextControl(Control, bool, bool, bool, bool)`: NativeForms has it only on `Form`, `PrintPreviewDialog`, `ThreadExceptionDialog`
- `ClientSize`: NativeForms has it only on `Form`, `PrintPreviewDialog`, `ThreadExceptionDialog`, `UserControl`
- `DoDragDrop(object, DragDropEffects, Bitmap, Point, bool)`, `Invalidate(Rectangle, bool)`, `Invalidate(Region, bool)`, `Scale(float, float)`: NativeForms has it with other parameters
- `ScaleControl(SizeF, BoundsSpecified)`, `Select(bool, bool)`: NativeForms has it with other parameters or not overridable
- `ProcessCmdKey(ref Message, Keys)`, `ProcessDialogKey(Keys)`, `ProcessKeyPreview(ref Message)`: NativeForms has no message-based key preprocessing; handle KeyDown (with KeyPreview on the form).
- `OnPaintBackground(PaintEventArgs)`: NativeForms paints the background before OnPaint; draw it at the start of OnPaint.
- `.ctor()`, `.ctor(Control, string)`, `.ctor(Control, string, int, int, int, int)`, `.ctor(string)`, `.ctor(string, int, int, int, int)`: NativeForms' constructors are protected
- `CreateHandle()`, `DestroyHandle()`: The toolkit creates and destroys the native peer; use OnHandleCreated and OnHandleDestroyed.
- `Parent (set)`: an assignment: NativeForms has no setter

Out of scope (1):

- `CreateParams` (2): Win32 window class and style bits; each backend creates its own native widgets

Rewritten (16):

- `GetStyle(ControlStyles)`: `true` for the styles the canvas always has; any other is reported
- `OnDoubleClick(EventArgs)`: an override runs from the `DoubleClick` event
- `OnLayout(LayoutEventArgs)` (2): an override runs from the `Layout` event
- `OnMouseDoubleClick(MouseEventArgs)`: an override runs from the `MouseDoubleClick` event
- `OnMouseEnter(EventArgs)` (2): an override runs from the `MouseEnter` event
- `OnPreviewKeyDown(PreviewKeyDownEventArgs)`: an override runs from the `PreviewKeyDown` event
- `RegionChanged`: dropped: NativeForms controls have no Region, so nothing can change it and the event never fires.
- `StyleChanged`: dropped: NativeForms has no ControlStyles (SetStyle, UpdateStyles), so nothing raises the event.
- `ImeMode`: dropped: The platform's input method handles text entry; NativeForms has no per-control IME mode.
- `UpdateStyles()`: dropped: the canvas has no styles to apply
- `DoubleBuffered` (1): dropped: the canvas is always double-buffered
- `SetStyle(ControlStyles, bool)` (1): dropped: the canvas paints through OnPaint, double-buffered, and repaints when resized
- `ResizeRedraw`: dropped: the canvas repaints when resized
- `CreateGraphics()`: the compatibility package's `Graphics` around the control's `ControlGraphics`
- `BeginInvoke(Delegate, params object[])`, `Invoke(Delegate, params object[])`: the generic overload, each argument cast to its parameter's type

Mapped (239): `AccessibilityObject`, `AccessibleDescription`, `AccessibleName`, `AccessibleRole`, `AllowDrop`, `Anchor` (5), `AutoScrollOffset`, `AutoSize` (7), `AutoSizeChanged`, `BackColor` (5), `BackColorChanged`, `BackgroundImage`, `BackgroundImageChanged`, `BackgroundImageLayout`, `BackgroundImageLayoutChanged`, `BeginInvoke(Action)`, `BeginInvoke(Delegate)`, `BindingContext`, `BindingContextChanged`, `Bottom`, `Bounds`, `BringToFront()`, `CanFocus`, `CausesValidation`, `CausesValidationChanged`, `ChangeUICues`, `Click` (17), `ClientRectangle`, `ClientSizeChanged`, `ContextMenu`, `ContextMenuStrip`, `ContextMenuStripChanged`, `ControlAdded`, `ControlRemoved`, `Controls` (27), `CreateAccessibilityInstance()`, `Cursor`, `CursorChanged`, `DataBindings`, `DataContext`, `DataContextChanged`, `DefWndProc(ref Message)`, `DefaultFont`, `DefaultSize` (1), `DisplayRectangle`, `Disposing`, `DoDragDrop(object, DragDropEffects)`, `Dock` (18), `DockChanged`, `DoubleClick`, `DpiChangedAfterParent`, `DpiChangedBeforeParent`, `DragDrop`, `DragEnter`, `DragLeave`, `DragOver`, `Enabled` (2), `EnabledChanged`, `EndInvoke(IAsyncResult)`, `Enter`, `FindForm()`, `Focus()` (3), `Focused`, `Font` (24), `FontChanged`, `ForeColor` (5), `ForeColorChanged`, `FromChildHandle(nint)`, `FromHandle(nint)`, `GetAutoSizeMode()`, `GetChildAtPoint(Point)`, `GetChildAtPoint(Point, GetChildAtPointSkip)`, `GetPreferredSize(Size)`, `GiveFeedback`, `GotFocus`, `Handle`, `HandleCreated`, `HandleDestroyed`, `HasChildren`, `Height` (2), `HelpRequested`, `Hide()`, `Invalidate()` (5), `Invalidate(Rectangle)`, `Invalidate(Region)`, `Invalidate(bool)`, `Invoke(Action)`, `Invoke(Delegate)`, `Invoke<T>(Func<T>)`, `InvokeAsync(Action, CancellationToken)`, `InvokeAsync(Func<CancellationToken, ValueTask>, CancellationToken)`, `InvokeAsync<T>(Func<CancellationToken, ValueTask<T>>, CancellationToken)`, `InvokeAsync<T>(Func<T>, CancellationToken)`, `InvokeRequired`, `IsDisposed`, `IsHandleCreated`, `IsInputKey(Keys)`, `KeyDown`, `KeyPress` (1), `KeyUp`, `Layout`, `Leave`, `Left`, `Location` (43), `LocationChanged`, `LostFocus`, `Margin`, `MarginChanged`, `MaximumSize`, `MinimumSize`, `ModifierKeys`, `MouseButtons`, `MouseCaptureChanged`, `MouseClick`, `MouseDoubleClick`, `MouseDown`, `MouseEnter`, `MouseHover`, `MouseLeave`, `MouseMove`, `MousePosition`, `MouseUp`, `MouseWheel`, `Move`, `Name` (50), `OnAutoSizeChanged(EventArgs)`, `OnBackColorChanged(EventArgs)`, `OnBackgroundImageChanged(EventArgs)`, `OnBackgroundImageLayoutChanged(EventArgs)`, `OnBindingContextChanged(EventArgs)`, `OnCausesValidationChanged(EventArgs)`, `OnChangeUICues(UICuesEventArgs)`, `OnClick(EventArgs)` (2), `OnClientSizeChanged(EventArgs)`, `OnContextMenuStripChanged(EventArgs)`, `OnControlAdded(ControlEventArgs)`, `OnControlRemoved(ControlEventArgs)`, `OnCursorChanged(EventArgs)`, `OnDataContextChanged(EventArgs)`, `OnDockChanged(EventArgs)`, `OnDpiChangedAfterParent(EventArgs)`, `OnDpiChangedBeforeParent(EventArgs)`, `OnDragDrop(DragEventArgs)`, `OnDragEnter(DragEventArgs)`, `OnDragLeave(EventArgs)`, `OnDragOver(DragEventArgs)`, `OnEnabledChanged(EventArgs)`, `OnEnter(EventArgs)`, `OnFontChanged(EventArgs)`, `OnForeColorChanged(EventArgs)`, `OnGiveFeedback(GiveFeedbackEventArgs)`, `OnGotFocus(EventArgs)`, `OnHandleCreated(EventArgs)` (2), `OnHandleDestroyed(EventArgs)`, `OnHelpRequested(HelpEventArgs)`, `OnKeyDown(KeyEventArgs)`, `OnKeyPress(KeyPressEventArgs)` (2), `OnKeyUp(KeyEventArgs)`, `OnLeave(EventArgs)`, `OnLocationChanged(EventArgs)`, `OnLostFocus(EventArgs)`, `OnMarginChanged(EventArgs)`, `OnMouseCaptureChanged(EventArgs)`, `OnMouseClick(MouseEventArgs)`, `OnMouseDown(MouseEventArgs)`, `OnMouseHover(EventArgs)`, `OnMouseLeave(EventArgs)` (2), `OnMouseMove(MouseEventArgs)`, `OnMouseUp(MouseEventArgs)`, `OnMouseWheel(MouseEventArgs)`, `OnMove(EventArgs)`, `OnPaddingChanged(EventArgs)`, `OnPaint(PaintEventArgs)` (4), `OnParentChanged(EventArgs)`, `OnQueryContinueDrag(QueryContinueDragEventArgs)`, `OnResize(EventArgs)` (2), `OnRightToLeftChanged(EventArgs)`, `OnSizeChanged(EventArgs)`, `OnSystemColorsChanged(EventArgs)`, `OnTabIndexChanged(EventArgs)`, `OnTabStopChanged(EventArgs)`, `OnTextChanged(EventArgs)` (4), `OnValidated(EventArgs)`, `OnValidating(CancelEventArgs)`, `OnVisibleChanged(EventArgs)`, `Padding`, `PaddingChanged`, `Paint` (1), `Parent`, `ParentChanged`, `PerformLayout()` (8), `PerformLayout(Control, string)`, `PointToClient(Point)`, `PointToScreen(Point)`, `PreferredSize`, `PreviewKeyDown`, `QueryAccessibilityHelp`, `QueryContinueDrag`, `RectangleToClient(Rectangle)`, `RectangleToScreen(Rectangle)`, `Refresh()`, `ResetBackColor()`, `ResetCursor()`, `ResetFont()`, `ResetForeColor()`, `Resize`, `ResumeLayout()`, `ResumeLayout(bool)` (13), `Right`, `RightToLeft`, `RightToLeftChanged`, `Scale(SizeF)`, `Scale(float)`, `Select()`, `SendToBack()`, `SetAutoSizeMode(AutoSizeMode)`, `Show()`, `ShowFocusCues`, `ShowKeyboardCues`, `Size` (43), `SizeChanged`, `SuspendLayout()` (13), `SystemColorsChanged`, `TabIndex` (41), `TabIndexChanged`, `TabStop`, `TabStopChanged`, `Tag`, `Text` (55), `TextChanged` (3), `Top`, `Update()`, `UseWaitCursor`, `Validated`, `Validating`, `Visible` (4), `VisibleChanged`, `Width` (2), `WndProc(ref Message)` (2)

#### `Control.ControlAccessibleObject`

missing: no `Control.ControlAccessibleObject` in NativeForms; missing ones: Accessibility objects (#269)

Missing (6): every member

#### `Control.ControlCollection`

mapped: → `ControlCollection` (through `Control.Controls`); missing ones: Control, form and layout members (#770)

Missing (10):

- `.ctor(Control)`, `ContainsKey(string)`, `GetChildIndex(Control)`, `GetChildIndex(Control, bool)`, `IndexOf(Control)`, `IndexOfKey(string)`, `Owner`, `RemoveAt(int)`, `RemoveByKey(string)`, `SetChildIndex(Control, int)` (2)

Mapped (8): `Add(Control)` (25), `AddRange(params Control[])`, `Clear()`, `Contains(Control)`, `Find(string, bool)`, `Remove(Control)`, `this[int]` (1), `this[string]`

#### `ControlBindingsCollection`

mapped: → `ControlBindingsCollection`; missing ones: Data binding (#716)

Missing (1):

- `.ctor(IBindableComponent)`

Mapped (14): `Add(Binding)`, `Add(string, object, string)`, `Add(string, object, string, bool)`, `Add(string, object, string, bool, DataSourceUpdateMode)`, `Add(string, object, string, bool, DataSourceUpdateMode, object)`, `Add(string, object, string, bool, DataSourceUpdateMode, object, string)`, `Add(string, object, string, bool, DataSourceUpdateMode, object, string, IFormatProvider)`, `BindableComponent`, `Clear()`, `Control`, `DefaultDataSourceUpdateMode`, `Remove(Binding)`, `RemoveAt(int)`, `this[string]`

#### `ControlEventArgs`

mapped: → `ControlEventArgs`

Mapped (2): every member

#### `ControlEventHandler`

mapped: → `System.EventHandler<ControlEventArgs>`

#### `ControlPaint`

mapped: → `WinForms.Drawing.ControlPaint`; missing ones: Control, form and layout members (#770)

Missing (26):

- `DrawCaptionButton(Graphics, Rectangle, CaptionButton, ButtonState)`, `DrawCaptionButton(Graphics, int, int, int, int, CaptionButton, ButtonState)`: Caption buttons belong to the window frame.
- `DrawContainerGrabHandle(Graphics, Rectangle)`, `DrawGrabHandle(Graphics, Rectangle, bool, bool)`, `DrawGrid(Graphics, Rectangle, Size, Color)`, `DrawLockedFrame(Graphics, Rectangle, bool)`, `DrawSelectionFrame(Graphics, bool, Rectangle, Rectangle, Color)`: Designer adornments have no counterpart.
- `DrawImageDisabled(Graphics, Image, int, int, Color)`: Images have no disabled rendering here yet.
- `DrawReversibleFrame(Rectangle, Color, FrameStyle)`, `DrawReversibleLine(Point, Point, Color)`, `FillReversibleRectangle(Rectangle, Color)`: No drawing on the screen.
- `ContrastControlDark`: No high-contrast special case.
- `CreateHBitmap16Bit(Bitmap, Color)`, `CreateHBitmapColorMask(Bitmap, nint)`, `CreateHBitmapTransparencyMask(Bitmap)`: No native bitmaps.
- `DrawComboButton(Graphics, Rectangle, ButtonState)`, `DrawComboButton(Graphics, int, int, int, int, ButtonState)`, `DrawMenuGlyph(Graphics, Rectangle, MenuGlyph)`, `DrawMenuGlyph(Graphics, Rectangle, MenuGlyph, Color, Color)`, `DrawMenuGlyph(Graphics, int, int, int, int, MenuGlyph)`, `DrawMenuGlyph(Graphics, int, int, int, int, MenuGlyph, Color, Color)`, `DrawMixedCheckBox(Graphics, Rectangle, ButtonState)`, `DrawMixedCheckBox(Graphics, int, int, int, int, ButtonState)`, `DrawScrollButton(Graphics, Rectangle, ScrollButton, ButtonState)`, `DrawScrollButton(Graphics, int, int, int, int, ScrollButton, ButtonState)`, `DrawVisualStyleBorder(Graphics, Rectangle)`: Not drawn yet.

Mapped (26): `Dark(Color)`, `Dark(Color, float)`, `DarkDark(Color)`, `DrawBorder(Graphics, Rectangle, Color, ButtonBorderStyle)`, `DrawBorder(Graphics, Rectangle, Color, int, ButtonBorderStyle, Color, int, ButtonBorderStyle, Color, int, ButtonBorderStyle, Color, int, ButtonBorderStyle)`, `DrawBorder3D(Graphics, Rectangle)`, `DrawBorder3D(Graphics, Rectangle, Border3DStyle)`, `DrawBorder3D(Graphics, Rectangle, Border3DStyle, Border3DSide)`, `DrawBorder3D(Graphics, int, int, int, int)`, `DrawBorder3D(Graphics, int, int, int, int, Border3DStyle)`, `DrawBorder3D(Graphics, int, int, int, int, Border3DStyle, Border3DSide)`, `DrawButton(Graphics, Rectangle, ButtonState)`, `DrawButton(Graphics, int, int, int, int, ButtonState)`, `DrawCheckBox(Graphics, Rectangle, ButtonState)`, `DrawCheckBox(Graphics, int, int, int, int, ButtonState)`, `DrawFocusRectangle(Graphics, Rectangle)`, `DrawFocusRectangle(Graphics, Rectangle, Color, Color)`, `DrawRadioButton(Graphics, Rectangle, ButtonState)`, `DrawRadioButton(Graphics, int, int, int, int, ButtonState)`, `DrawSizeGrip(Graphics, Color, Rectangle)`, `DrawSizeGrip(Graphics, Color, int, int, int, int)`, `DrawStringDisabled(Graphics, string, Font, Color, RectangleF, StringFormat)`, `DrawStringDisabled(IDeviceContext, string, Font, Color, Rectangle, TextFormatFlags)`, `Light(Color)`, `Light(Color, float)`, `LightLight(Color)`

#### `ControlStyles` (4)

rewritten: goes with the `SetStyle` or `GetStyle` call it is an argument of

Rewritten (18):

- `AllPaintingInWmPaint` (1), `ApplyThemingImplicitly`, `CacheText`, `ContainerControl`, `DoubleBuffer`, `EnableNotifyMessage`, `FixedHeight`, `FixedWidth`, `Opaque`, `OptimizedDoubleBuffer` (1), `ResizeRedraw` (1), `Selectable`, `StandardClick`, `StandardDoubleClick`, `SupportsTransparentBackColor`, `UseTextForAccessibility`, `UserMouse`, `UserPaint` (1): goes with the `SetStyle` or `GetStyle` call it is an argument of

#### `ControlUpdateMode`

mapped: → `ControlUpdateMode`

Mapped (2): every member

#### `ConvertEventArgs`

mapped: → `ConvertEventArgs`

Mapped (3): every member

#### `ConvertEventHandler`

mapped: → `System.EventHandler<ConvertEventArgs>`

#### `CreateParams` (2)

out of scope: Win32 window class and style bits; each backend creates its own native widgets

Out of scope (12):

- `.ctor()`, `Caption`, `ClassName`, `ClassStyle`, `ExStyle`, `Height`, `Param`, `Parent`, `Style` (1), `Width`, `X`, `Y`: Win32 window class and style bits; each backend creates its own native widgets

#### `CurrencyManager`

mapped: → `CurrencyManager`; missing ones: Data binding (#716)

Missing (8):

- `CheckEmpty()`, `ItemChanged`, `ListChanged`, `MetaDataChanged`, `OnItemChanged(ItemChangedEventArgs)`, `OnMetaDataChanged(EventArgs)`, `finalType`, `listposition`

Mapped (3): `List`, `OnPositionChanged(EventArgs)`, `Refresh()`

#### `Cursor` (1)

mapped: → `Cursor`; missing ones: Application, input and system services (#769)

Missing (18):

- `.ctor(Stream)`, `.ctor(Type, string)`, `.ctor(nint)`, `.ctor(string)`, `Clip`, `CopyHandle()`, `Dispose()`, `Draw(Graphics, Rectangle)`, `DrawStretched(Graphics, Rectangle)`, `Handle`, `Hide()`, `HotSpot`, `Show()`, `Size`, `Tag`, `op_Equality(Cursor, Cursor)`, `op_Inequality(Cursor, Cursor)`
- `Position (set)`: an assignment: NativeForms has no setter

Mapped (2): `Current`, `Position`

#### `CursorConverter`

missing: no `CursorConverter` in NativeForms; missing ones: Application, input and system services (#769)

Missing (1): every member

#### `Cursors` (1)

mapped: → `Cursors`; missing ones: Application, input and system services (#769)

Missing (12):

- `NoMove2D`, `NoMoveHoriz`, `NoMoveVert`, `PanEast`, `PanNE`, `PanNW`, `PanNorth`, `PanSE`, `PanSW`, `PanSouth`, `PanWest`, `UpArrow`

Rewritten (2):

- `Default`: `Cursors.Arrow`
- `WaitCursor`: `Cursors.Wait`

Mapped (14): `AppStarting`, `Arrow`, `Cross`, `HSplit`, `Hand`, `Help`, `IBeam` (1), `No`, `SizeAll`, `SizeNESW`, `SizeNS`, `SizeNWSE`, `SizeWE`, `VSplit`

#### `DataFormats`

mapped: → `DataFormats`; missing ones: Drag and drop and the clipboard (#764)

Missing (15):

- `Dib`, `Dif`, `EnhancedMetafile`, `GetFormat(int)`, `GetFormat(string)`, `Locale`, `MetafilePict`, `OemText`, `Palette`, `PenData`, `Riff`, `StringFormat`, `SymbolicLink`, `Tiff`, `WaveAudio`

Mapped (8): `Bitmap`, `CommaSeparatedValue`, `FileDrop`, `Html`, `Rtf`, `Serializable`, `Text`, `UnicodeText`

#### `DataFormats.Format`

missing: no `Format` in NativeForms; missing ones: Drag and drop and the clipboard (#764)

Missing (3): every member

#### `DataGrid`

mapped: → `DataGridView`; missing ones: Removed .NET Framework controls (Menu, DataGrid, StatusBar, ToolBar) (#762)

Missing (88):

- `BeginInit()`, `CancelEditing()`, `Collapse(int)`, `ColumnStartedEditing(Control)`, `ColumnStartedEditing(Rectangle)`, `CreateGridColumn(PropertyDescriptor)`, `CreateGridColumn(PropertyDescriptor, bool)`, `EndEdit(DataGridColumnStyle, int, bool)`, `EndInit()`, `Expand(int)`, `FirstVisibleColumn`, `GetCurrentCellBounds()`, `GetOutputTextDelimiter()`, `GridHScrolled(object, ScrollEventArgs)`, `GridVScrolled(object, ScrollEventArgs)`, `HitTest(Point)`, `HitTest(int, int)`, `HorizScrollBar`, `IsExpanded(int)`, `IsSelected(int)`, `LinkHoverColor`, `ListManager`, `NavigateBack()`, `NavigateTo(int, string)`, `OnAllowNavigationChanged(EventArgs)`, `OnBackButtonClicked(object, EventArgs)`, `OnCaptionVisibleChanged(EventArgs)`, `OnFlatModeChanged(EventArgs)`, `OnNavigate(NavigateEventArgs)`, `OnParentRowsLabelStyleChanged(EventArgs)`, `OnParentRowsVisibleChanged(EventArgs)`, `OnRowHeaderClick(EventArgs)`, `OnScroll(EventArgs)`, `OnShowParentDetailsButtonClicked(object, EventArgs)`, `ProcessGridKey(KeyEventArgs)`, `ProcessTabKey(Keys)`, `ResetAlternatingBackColor()`, `ResetGridLineColor()`, `ResetHeaderBackColor()`, `ResetHeaderFont()`, `ResetHeaderForeColor()`, `ResetLinkColor()`, `ResetLinkHoverColor()`, `ResetSelection()`, `ResetSelectionBackColor()`, `ResetSelectionForeColor()`, `RowHeaderClick`, `ShouldSerializeAlternatingBackColor()`, `ShouldSerializeBackgroundColor()`, `ShouldSerializeCaptionBackColor()`, `ShouldSerializeCaptionForeColor()`, `ShouldSerializeGridLineColor()`, `ShouldSerializeHeaderBackColor()`, `ShouldSerializeHeaderFont()`, `ShouldSerializeHeaderForeColor()`, `ShouldSerializeLinkHoverColor()`, `ShouldSerializeParentRowsBackColor()`, `ShouldSerializeParentRowsForeColor()`, `ShouldSerializePreferredRowHeight()`, `ShouldSerializeSelectionBackColor()`, `ShouldSerializeSelectionForeColor()`, `SubObjectsSiteChange(bool)`, `UnSelect(int)`, `VertScrollBar`, `VisibleColumnCount`
- `VisibleRowCount`: NativeForms has a property of that name
- `GetCellBounds(DataGridCell)`, `this[DataGridCell]`: NativeForms has it with other parameters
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

Mapped (19): `.ctor()`, `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `BeginEdit(DataGridColumnStyle, int)`, `ColumnHeadersVisible`, `CurrentCell`, `CurrentCellChanged`, `CursorChanged`, `DataSource`, `DataSourceChanged`, `GetCellBounds(int, int)`, `OnCurrentCellChanged(EventArgs)`, `PreferredRowHeight`, `ReadOnly`, `ReadOnlyChanged`, `RowHeaderWidth`, `RowHeadersVisible`, `TextChanged`, `this[int, int]`

#### `DataGrid.HitTestInfo`

missing: no `DataGridView.HitTestInfo` in NativeForms; missing ones: Removed .NET Framework controls (Menu, DataGrid, StatusBar, ToolBar) (#762)

Missing (4): every member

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

- `CreateGridColumn(PropertyDescriptor)`, `CreateGridColumn(PropertyDescriptor, bool)`, `DefaultTableStyle`, `EndEdit(DataGridColumnStyle, int, bool)`, `LinkHoverColor`, `OnAllowSortingChanged(EventArgs)`, `OnAlternatingBackColorChanged(EventArgs)`, `OnColumnHeadersVisibleChanged(EventArgs)`, `OnGridLineColorChanged(EventArgs)`, `OnGridLineStyleChanged(EventArgs)`, `OnHeaderBackColorChanged(EventArgs)`, `OnHeaderFontChanged(EventArgs)`, `OnHeaderForeColorChanged(EventArgs)`, `OnLinkColorChanged(EventArgs)`, `OnLinkHoverColorChanged(EventArgs)`, `OnMappingNameChanged(EventArgs)`, `OnPreferredColumnWidthChanged(EventArgs)`, `OnPreferredRowHeightChanged(EventArgs)`, `OnRowHeadersVisibleChanged(EventArgs)`, `OnSelectionBackColorChanged(EventArgs)`, `OnSelectionForeColorChanged(EventArgs)`, `ResetAlternatingBackColor()`, `ResetGridLineColor()`, `ResetHeaderBackColor()`, `ResetHeaderFont()`, `ResetHeaderForeColor()`, `ResetLinkColor()`, `ResetLinkHoverColor()`, `ResetSelectionBackColor()`, `ResetSelectionForeColor()`, `ShouldSerializeAlternatingBackColor()`, `ShouldSerializeBackColor()`, `ShouldSerializeForeColor()`, `ShouldSerializeGridLineColor()`, `ShouldSerializeHeaderBackColor()`, `ShouldSerializeHeaderForeColor()`, `ShouldSerializeLinkColor()`, `ShouldSerializeLinkHoverColor()`, `ShouldSerializePreferredRowHeight()`, `ShouldSerializeSelectionBackColor()`, `ShouldSerializeSelectionForeColor()`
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

#### `DataGridView` (12)

mapped: → `DataGridView`; missing ones: DataGridView (#715)

Missing (106):

- `AccessibilityNotifyCurrentCellChanged(Point)`, `AdjustColumnHeaderBorderStyle(DataGridViewAdvancedBorderStyle, DataGridViewAdvancedBorderStyle, bool, bool)`, `AdjustedTopLeftHeaderBorderStyle`, `AdvancedCellBorderStyle`, `AdvancedColumnHeadersBorderStyle`, `AdvancedRowHeadersBorderStyle`, `AreAllCellsSelected(bool)`, `AutoGenerateColumnsChanged`, `AutoResizeColumnHeadersHeight()`, `AutoResizeColumnHeadersHeight(bool, bool)`, `AutoResizeColumnHeadersHeight(int)`, `AutoResizeColumnHeadersHeight(int, bool, bool)`, `AutoResizeColumns()`, `AutoResizeColumns(DataGridViewAutoSizeColumnsMode)`, `AutoResizeColumns(DataGridViewAutoSizeColumnsMode, bool)`, `AutoResizeRowHeadersWidth(DataGridViewRowHeadersWidthSizeMode)`, `AutoResizeRowHeadersWidth(DataGridViewRowHeadersWidthSizeMode, bool, bool)`, `AutoResizeRowHeadersWidth(int, DataGridViewRowHeadersWidthSizeMode)`, `AutoResizeRowHeadersWidth(int, DataGridViewRowHeadersWidthSizeMode, bool, bool)`, `AutoResizeRows()`, `AutoResizeRows(DataGridViewAutoSizeRowsMode)`, `AutoResizeRows(DataGridViewAutoSizeRowsMode, bool)`, `AutoResizeRows(int, int, DataGridViewAutoSizeRowMode, bool)`, `CreateColumnsInstance()`, `CreateRowsInstance()`, `DisplayedColumnCount(bool)`, `DisplayedRowCount(bool)`, `EditingPanel`, `EndEdit()`, `EndEdit(DataGridViewDataErrorContexts)`, `FirstDisplayedCell`, `FirstDisplayedScrollingColumnHiddenWidth`, `FirstDisplayedScrollingColumnIndex`, `FirstDisplayedScrollingRowIndex`, `GetCellCount(DataGridViewElementStates)`, `GetCellDisplayRectangle(int, int, bool)` (3), `GetColumnDisplayRectangle(int, bool)`, `GetRowDisplayRectangle(int, bool)`, `HitTest(int, int)`, `HorizontalScrollBar`, `HorizontalScrollingOffset`, `InvalidateCell(DataGridViewCell)`, `InvalidateCell(int, int)`, `InvalidateColumn(int)`, `InvalidateRow(int)`, `IsCurrentCellInEditMode` (1), `NotifyCurrentCellDirty(bool)` (1), `OnAutoGenerateColumnsChanged(EventArgs)`, `OnCellStyleContentChanged(DataGridViewCellStyleContentChangedEventArgs)`, `OnColumnDividerWidthChanged(DataGridViewColumnEventArgs)`, `OnColumnHeaderCellChanged(DataGridViewColumnEventArgs)`, `OnColumnHeadersBorderStyleChanged(EventArgs)`, `OnColumnHeadersDefaultCellStyleChanged(EventArgs)`, `OnColumnHeadersHeightChanged(EventArgs)`, `OnColumnHeadersHeightSizeModeChanged(DataGridViewAutoSizeModeEventArgs)`, `OnRowDividerHeightChanged(DataGridViewRowEventArgs)`, `OnRowHeaderCellChanged(DataGridViewRowEventArgs)`, `OnRowHeadersBorderStyleChanged(EventArgs)`, `OnRowHeadersDefaultCellStyleChanged(EventArgs)`, `OnRowHeadersWidthChanged(EventArgs)`, `OnRowHeadersWidthSizeModeChanged(DataGridViewAutoSizeModeEventArgs)`, `OnRowStateChanged(int, DataGridViewRowStateChangedEventArgs)`, `OnRowUnshared(DataGridViewRowEventArgs)`, `ProcessAKey(Keys)`, `ProcessControlShiftF10Keys(Keys)`, `ProcessDataGridViewKey(KeyEventArgs)`, `ProcessDeleteKey(Keys)`, `ProcessDownKey(Keys)`, `ProcessEndKey(Keys)`, `ProcessEnterKey(Keys)`, `ProcessEscapeKey(Keys)`, `ProcessF2Key(Keys)`, `ProcessF3Key(Keys)`, `ProcessHomeKey(Keys)`, `ProcessInsertKey(Keys)`, `ProcessLeftKey(Keys)`, `ProcessNextKey(Keys)`, `ProcessPriorKey(Keys)`, `ProcessRightKey(Keys)`, `ProcessSpaceKey(Keys)`, `ProcessTabKey(Keys)`, `ProcessUpKey(Keys)`, `ProcessZeroKey(Keys)`, `RefreshEdit()`, `SetCurrentCellAddressCore(int, int, bool, bool, bool)`, `SetSelectedCellCore(int, int, bool)`, `SetSelectedColumnCore(int, bool)`, `SetSelectedRowCore(int, bool)`, `TopLeftHeaderCell`, `UpdateCellErrorText(int, int)`, `UpdateCellValue(int, int)`, `UpdateRowErrorText(int)`, `UpdateRowErrorText(int, int)`, `UpdateRowHeightInfo(int, bool)`, `UserSetCursor`, `VerticalScrollBar`, `VerticalScrollingOffset`
- `CommitEdit(DataGridViewDataErrorContexts)`: NativeForms has it with other parameters
- `BeginEdit(bool)`, `OnDataError(bool, DataGridViewDataErrorEventArgs)`, `PaintBackground(Graphics, Rectangle, Rectangle)`, `Sort(IComparer)`: NativeForms has it with other parameters or not overridable
- `this[int, int] (set)`, `this[string, int] (set)`: an assignment: NativeForms has no setter
- `RowHeaderCellChanged`: unsupported in the mapping: Row headers are painted by the grid; there is no header cell object to change.
- `ColumnHeaderCellChanged`: unsupported in the mapping: The header is painted from HeaderText; there is no header cell object to change.

Rewritten (58):

- `OnAllowUserToAddRowsChanged(EventArgs)`: an override runs from the `AllowUserToAddRowsChanged` event
- `OnAllowUserToDeleteRowsChanged(EventArgs)`: an override runs from the `AllowUserToDeleteRowsChanged` event
- `OnAllowUserToOrderColumnsChanged(EventArgs)`: an override runs from the `AllowUserToOrderColumnsChanged` event
- `OnAllowUserToResizeColumnsChanged(EventArgs)`: an override runs from the `AllowUserToResizeColumnsChanged` event
- `OnAllowUserToResizeRowsChanged(EventArgs)`: an override runs from the `AllowUserToResizeRowsChanged` event
- `OnAlternatingRowsDefaultCellStyleChanged(EventArgs)`: an override runs from the `AlternatingRowsDefaultCellStyleChanged` event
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
- `ColumnCount` (2): read: `Columns.Count`

Mapped (239): `.ctor()` (5), `AllowUserToAddRows`, `AllowUserToAddRowsChanged`, `AllowUserToDeleteRows`, `AllowUserToDeleteRowsChanged`, `AllowUserToOrderColumns`, `AllowUserToOrderColumnsChanged`, `AllowUserToResizeColumns`, `AllowUserToResizeColumnsChanged`, `AllowUserToResizeRows`, `AllowUserToResizeRowsChanged`, `AlternatingRowsDefaultCellStyle`, `AlternatingRowsDefaultCellStyleChanged`, `AutoGenerateColumns`, `AutoResizeColumn(int)`, `AutoResizeColumn(int, DataGridViewAutoSizeColumnMode)`, `AutoResizeColumn(int, DataGridViewAutoSizeColumnMode, bool)`, `AutoResizeRow(int)`, `AutoResizeRow(int, DataGridViewAutoSizeRowMode)`, `AutoResizeRow(int, DataGridViewAutoSizeRowMode, bool)`, `AutoSizeColumnModeChanged`, `AutoSizeColumnsMode`, `AutoSizeColumnsModeChanged`, `AutoSizeRowsMode`, `AutoSizeRowsModeChanged`, `BackColorChanged`, `BackgroundColor`, `BackgroundColorChanged`, `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `BorderStyle`, `BorderStyleChanged`, `CancelEdit()`, `CancelRowEdit`, `CellBeginEdit` (1), `CellBorderStyle`, `CellBorderStyleChanged`, `CellClick`, `CellContentClick`, `CellContentDoubleClick`, `CellContextMenuStripChanged`, `CellContextMenuStripNeeded`, `CellDoubleClick`, `CellEndEdit` (1), `CellEnter`, `CellErrorTextChanged`, `CellErrorTextNeeded`, `CellFormatting`, `CellLeave`, `CellMouseClick`, `CellMouseDoubleClick`, `CellMouseDown`, `CellMouseEnter`, `CellMouseLeave`, `CellMouseMove`, `CellMouseUp`, `CellPainting` (1), `CellParsing`, `CellStateChanged`, `CellStyleChanged`, `CellToolTipTextChanged`, `CellToolTipTextNeeded`, `CellValidated`, `CellValidating`, `CellValueChanged`, `CellValueNeeded` (1), `CellValuePushed`, `ClearSelection()`, `ClearSelection(int, int, bool)`, `ClipboardCopyMode`, `ColumnAdded`, `ColumnContextMenuStripChanged`, `ColumnDataPropertyNameChanged`, `ColumnDefaultCellStyleChanged`, `ColumnDisplayIndexChanged`, `ColumnDividerDoubleClick`, `ColumnHeaderMouseClick`, `ColumnHeaderMouseDoubleClick`, `ColumnHeadersBorderStyle`, `ColumnHeadersBorderStyleChanged`, `ColumnHeadersDefaultCellStyle` (4), `ColumnHeadersDefaultCellStyleChanged`, `ColumnHeadersHeight` (2), `ColumnHeadersHeightChanged`, `ColumnHeadersHeightSizeMode` (5), `ColumnHeadersHeightSizeModeChanged`, `ColumnHeadersVisible`, `ColumnMinimumWidthChanged`, `ColumnNameChanged`, `ColumnRemoved`, `ColumnSortModeChanged`, `ColumnStateChanged`, `ColumnToolTipTextChanged`, `ColumnWidthChanged`, `Columns` (21), `CurrentCell` (7), `CurrentCellAddress` (1), `CurrentCellChanged`, `CurrentCellDirtyStateChanged`, `CurrentRow`, `DataBindingComplete`, `DataError`, `DataMember`, `DataMemberChanged`, `DataSource` (5), `DataSourceChanged`, `DefaultCellStyle`, `DefaultCellStyleChanged`, `DefaultValuesNeeded`, `EditMode`, `EditModeChanged`, `EditingControl` (1), `EditingControlShowing` (1), `EnableHeadersVisualStyles`, `FontChanged`, `ForeColorChanged`, `GetClipboardContent()`, `GridColor`, `GridColorChanged`, `IsCurrentCellDirty`, `IsCurrentRowDirty`, `MultiSelect`, `MultiSelectChanged`, `NewRowIndex`, `NewRowNeeded`, `OnCancelRowEdit(QuestionEventArgs)`, `OnCellBeginEdit(DataGridViewCellCancelEventArgs)`, `OnCellClick(DataGridViewCellEventArgs)`, `OnCellContentClick(DataGridViewCellEventArgs)`, `OnCellContentDoubleClick(DataGridViewCellEventArgs)`, `OnCellDoubleClick(DataGridViewCellEventArgs)`, `OnCellEndEdit(DataGridViewCellEventArgs)`, `OnCellErrorTextNeeded(DataGridViewCellErrorTextNeededEventArgs)`, `OnCellFormatting(DataGridViewCellFormattingEventArgs)`, `OnCellMouseClick(DataGridViewCellMouseEventArgs)`, `OnCellMouseDoubleClick(DataGridViewCellMouseEventArgs)`, `OnCellMouseDown(DataGridViewCellMouseEventArgs)`, `OnCellMouseEnter(DataGridViewCellEventArgs)`, `OnCellMouseLeave(DataGridViewCellEventArgs)`, `OnCellMouseMove(DataGridViewCellMouseEventArgs)`, `OnCellMouseUp(DataGridViewCellMouseEventArgs)`, `OnCellPainting(DataGridViewCellPaintingEventArgs)`, `OnCellParsing(DataGridViewCellParsingEventArgs)`, `OnCellValidated(DataGridViewCellEventArgs)`, `OnCellValidating(DataGridViewCellValidatingEventArgs)`, `OnCellValueChanged(DataGridViewCellEventArgs)`, `OnCellValueNeeded(DataGridViewCellValueEventArgs)`, `OnCellValuePushed(DataGridViewCellValueEventArgs)`, `OnColumnDividerDoubleClick(DataGridViewColumnDividerDoubleClickEventArgs)`, `OnColumnHeaderMouseClick(DataGridViewCellMouseEventArgs)`, `OnColumnHeaderMouseDoubleClick(DataGridViewCellMouseEventArgs)`, `OnCurrentCellChanged(EventArgs)`, `OnCurrentCellDirtyStateChanged(EventArgs)`, `OnDataBindingComplete(DataGridViewBindingCompleteEventArgs)`, `OnDataMemberChanged(EventArgs)`, `OnDefaultValuesNeeded(DataGridViewRowEventArgs)`, `OnEditingControlShowing(DataGridViewEditingControlShowingEventArgs)`, `OnNewRowNeeded(DataGridViewRowEventArgs)`, `OnRowDividerDoubleClick(DataGridViewRowDividerDoubleClickEventArgs)`, `OnRowErrorTextNeeded(DataGridViewRowErrorTextNeededEventArgs)`, `OnRowHeaderMouseClick(DataGridViewCellMouseEventArgs)`, `OnRowHeaderMouseDoubleClick(DataGridViewCellMouseEventArgs)`, `OnRowPostPaint(DataGridViewRowPostPaintEventArgs)`, `OnRowPrePaint(DataGridViewRowPrePaintEventArgs)`, `OnRowValidated(DataGridViewCellEventArgs)`, `OnRowValidating(DataGridViewCellCancelEventArgs)`, `OnRowsAdded(DataGridViewRowsAddedEventArgs)`, `OnRowsRemoved(DataGridViewRowsRemovedEventArgs)`, `OnSelectionChanged(EventArgs)`, `OnSortCompare(DataGridViewSortCompareEventArgs)`, `OnSorted(EventArgs)`, `OnUserAddedRow(DataGridViewRowEventArgs)`, `OnUserDeletedRow(DataGridViewRowEventArgs)`, `OnUserDeletingRow(DataGridViewRowCancelEventArgs)`, `Padding`, `PaddingChanged`, `ReadOnly` (1), `ReadOnlyChanged`, `RowContextMenuStripChanged`, `RowContextMenuStripNeeded`, `RowCount` (1), `RowDefaultCellStyleChanged`, `RowDirtyStateNeeded`, `RowDividerDoubleClick`, `RowEnter`, `RowErrorTextChanged`, `RowErrorTextNeeded`, `RowHeaderMouseClick`, `RowHeaderMouseDoubleClick`, `RowHeadersBorderStyle`, `RowHeadersBorderStyleChanged`, `RowHeadersDefaultCellStyle`, `RowHeadersDefaultCellStyleChanged`, `RowHeadersVisible`, `RowHeadersWidth`, `RowHeadersWidthChanged`, `RowHeadersWidthSizeMode`, `RowHeadersWidthSizeModeChanged`, `RowHeightChanged`, `RowHeightInfoNeeded`, `RowHeightInfoPushed`, `RowLeave`, `RowMinimumHeightChanged`, `RowPostPaint`, `RowPrePaint`, `RowStateChanged`, `RowTemplate` (1), `RowValidated`, `RowValidating`, `Rows` (16), `RowsAdded`, `RowsDefaultCellStyle`, `RowsDefaultCellStyleChanged`, `RowsRemoved`, `Scroll` (1), `ScrollBars`, `SelectAll()`, `SelectedCells`, `SelectedColumns`, `SelectedRows`, `SelectionChanged`, `SelectionMode`, `ShowCellErrors`, `ShowCellToolTips`, `ShowEditingIcon`, `ShowRowErrors`, `Sort(DataGridViewColumn, ListSortDirection)`, `SortCompare`, `SortOrder`, `Sorted`, `SortedColumn`, `StandardTab`, `TextChanged`, `UserAddedRow`, `UserDeletedRow`, `UserDeletingRow`, `VirtualMode` (1), `this[int, int]`, `this[string, int]`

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

missing: no `DataGridView.HitTestInfo` in NativeForms; missing ones: DataGridView (#715)

Missing (6): every member

#### `DataGridViewAdvancedBorderStyle`

missing: no `DataGridViewAdvancedBorderStyle` in NativeForms; missing ones: DataGridView (#715)

Missing (6): every member

#### `DataGridViewAdvancedCellBorderStyle`

missing: no `DataGridViewAdvancedCellBorderStyle` in NativeForms; missing ones: DataGridView (#715)

Missing (8): every member

#### `DataGridViewAutoSizeColumnMode`

mapped: → `DataGridViewAutoSizeColumnMode`

Mapped (8): every member

#### `DataGridViewAutoSizeColumnModeEventArgs`

mapped: → `DataGridViewAutoSizeColumnModeEventArgs`

Mapped (3): every member

#### `DataGridViewAutoSizeColumnModeEventHandler`

mapped: → `System.EventHandler<DataGridViewAutoSizeColumnModeEventArgs>`

#### `DataGridViewAutoSizeColumnsMode`

mapped: → `DataGridViewAutoSizeColumnMode`; missing ones: DataGridView (#715)

Missing (1):

- `ColumnHeader`: no NativeForms value

Mapped (6): `AllCells`, `AllCellsExceptHeader`, `DisplayedCells`, `DisplayedCellsExceptHeader`, `Fill`, `None`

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

missing: no `DataGridViewAutoSizeRowMode` in NativeForms; missing ones: DataGridView (#715)

Missing (3): every member

#### `DataGridViewAutoSizeRowsMode`

mapped: → `DataGridViewAutoSizeRowsMode`; missing ones: DataGridView (#715)

Missing (2):

- `AllHeaders`, `DisplayedHeaders`: no NativeForms value

Mapped (5): `AllCells`, `AllCellsExceptHeaders`, `DisplayedCells`, `DisplayedCellsExceptHeaders`, `None`

#### `DataGridViewBand`

missing: no `DataGridViewBand` in NativeForms; missing ones: DataGridView (#715)

Missing (10):

- `Clone()`, `DefaultHeaderCellType`, `Displayed`, `Dispose()`, `Dispose(bool)`, `HasDefaultCellStyle`, `HeaderCellCore`, `IsRow`
- `InheritedStyle`, `Selected`: NativeForms has it only on `DataGridViewRow`

Mapped (8): `ContextMenuStrip`, `DefaultCellStyle`, `Frozen`, `Index` (4), `ReadOnly`, `Resizable`, `Tag`, `Visible`

#### `DataGridViewBindingCompleteEventArgs`

mapped: → `DataGridViewBindingCompleteEventArgs`

Mapped (2): every member

#### `DataGridViewBindingCompleteEventHandler`

mapped: → `System.EventHandler<DataGridViewBindingCompleteEventArgs>`

#### `DataGridViewButtonCell`

missing: no `DataGridViewButtonCell` in NativeForms; missing ones: DataGridView (#715)

Missing (3): every member

#### `DataGridViewButtonCell.DataGridViewButtonCellAccessibleObject`

missing: no `DataGridViewButtonCellAccessibleObject` in NativeForms; missing ones: DataGridView (#715)

Missing (1): every member

#### `DataGridViewButtonColumn`

mapped: → `DataGridViewColumn`

Rewritten (2):

- `FlatStyle`: dropped: The button is painted in the platform's own theme.
- `.ctor()`: in `InitializeComponent`: a `DataGridViewColumn` of `Kind` Button

Mapped (2): `Text`, `UseColumnTextForButtonValue`

#### `DataGridViewCell` (6)

mapped: → `DataGridViewCell`; missing ones: DataGridView (#715)

Missing (85):

- `.ctor()`, `AccessibilityObject`, `AdjustCellBorderStyle(DataGridViewAdvancedBorderStyle, DataGridViewAdvancedBorderStyle, bool, bool, bool, bool)`, `BorderWidths(DataGridViewAdvancedBorderStyle)`, `ClickUnsharesRow(DataGridViewCellEventArgs)`, `Clone()`, `ContentBounds`, `ContentClickUnsharesRow(DataGridViewCellEventArgs)`, `ContentDoubleClickUnsharesRow(DataGridViewCellEventArgs)`, `CreateAccessibilityInstance()`, `DefaultNewRowValue`, `DetachEditingControl()`, `Displayed`, `Dispose()`, `Dispose(bool)`, `DoubleClickUnsharesRow(DataGridViewCellEventArgs)`, `EditType` (1), `EditedFormattedValue`, `EnterUnsharesRow(int, bool)`, `ErrorIconBounds`, `FormattedValueType`, `Frozen`, `GetClipboardContent(int, bool, bool, bool, bool, string)`, `GetContentBounds(Graphics, DataGridViewCellStyle, int)`, `GetContentBounds(int)`, `GetEditedFormattedValue(int, DataGridViewDataErrorContexts)`, `GetErrorIconBounds(Graphics, DataGridViewCellStyle, int)`, `GetErrorText(int)`, `GetFormattedValue(object, int, ref DataGridViewCellStyle, TypeConverter, TypeConverter, DataGridViewDataErrorContexts)`, `GetInheritedContextMenuStrip(int)`, `GetInheritedState(int)`, `GetInheritedStyle(DataGridViewCellStyle, int, bool)`, `GetPreferredSize(Graphics, DataGridViewCellStyle, int, Size)`, `GetSize(int)`, `GetValue(int)`, `HasStyle`, `InheritedState`, `InitializeEditingControl(int, object, DataGridViewCellStyle)` (2), `IsInEditMode`, `KeyDownUnsharesRow(KeyEventArgs, int)`, `KeyEntersEditMode(KeyEventArgs)`, `KeyPressUnsharesRow(KeyPressEventArgs, int)`, `KeyUpUnsharesRow(KeyEventArgs, int)`, `LeaveUnsharesRow(int, bool)`, `MeasureTextHeight(Graphics, string, Font, int, TextFormatFlags)`, `MeasureTextHeight(Graphics, string, Font, int, TextFormatFlags, out bool)`, `MeasureTextPreferredSize(Graphics, string, Font, float, TextFormatFlags)`, `MeasureTextSize(Graphics, string, Font, TextFormatFlags)`, `MeasureTextWidth(Graphics, string, Font, int, TextFormatFlags)`, `MouseClickUnsharesRow(DataGridViewCellMouseEventArgs)`, `MouseDoubleClickUnsharesRow(DataGridViewCellMouseEventArgs)`, `MouseDownUnsharesRow(DataGridViewCellMouseEventArgs)`, `MouseEnterUnsharesRow(int)`, `MouseLeaveUnsharesRow(int)`, `MouseMoveUnsharesRow(DataGridViewCellMouseEventArgs)`, `MouseUpUnsharesRow(DataGridViewCellMouseEventArgs)`, `OnClick(DataGridViewCellEventArgs)`, `OnContentClick(DataGridViewCellEventArgs)`, `OnContentDoubleClick(DataGridViewCellEventArgs)`, `OnDoubleClick(DataGridViewCellEventArgs)`, `OnEnter(int, bool)`, `OnKeyDown(KeyEventArgs, int)`, `OnKeyPress(KeyPressEventArgs, int)`, `OnKeyUp(KeyEventArgs, int)`, `OnLeave(int, bool)`, `OnMouseClick(DataGridViewCellMouseEventArgs)`, `OnMouseDoubleClick(DataGridViewCellMouseEventArgs)`, `OnMouseDown(DataGridViewCellMouseEventArgs)`, `OnMouseEnter(int)`, `OnMouseLeave(int)`, `OnMouseMove(DataGridViewCellMouseEventArgs)`, `OnMouseUp(DataGridViewCellMouseEventArgs)`, `Paint(Graphics, Rectangle, Rectangle, int, DataGridViewElementStates, object, object, string, DataGridViewCellStyle, DataGridViewAdvancedBorderStyle, DataGridViewPaintParts)`, `PaintBorder(Graphics, Rectangle, Rectangle, DataGridViewCellStyle, DataGridViewAdvancedBorderStyle)`, `PaintErrorIcon(Graphics, Rectangle, Rectangle, string)`, `ParseFormattedValue(object, DataGridViewCellStyle, TypeConverter, TypeConverter)`, `PositionEditingControl(bool, bool, Rectangle, Rectangle, DataGridViewCellStyle, bool, bool, bool, bool)`, `PositionEditingPanel(Rectangle, Rectangle, DataGridViewCellStyle, bool, bool, bool, bool)`, `PreferredSize`, `Resizable`, `SetValue(int, object)`, `Size`, `ValueType`, `Visible`
- `Selected (set)`: an assignment: NativeForms has no setter

Mapped (14): `ColumnIndex` (3), `ContextMenuStrip`, `ErrorText`, `FormattedValue`, `InheritedStyle`, `OwningColumn` (1), `OwningRow`, `ReadOnly`, `RowIndex` (1), `Selected`, `Style`, `Tag`, `ToolTipText`, `Value` (4)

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

Mapped (2): `this[int]` (5), `this[string]`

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

#### `DataGridViewCellEventArgs` (1)

mapped: → `DataGridViewCellEventArgs`

Mapped (3): every member; used: `ColumnIndex` (1)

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

#### `DataGridViewCellMouseEventArgs`

mapped: → `DataGridViewCellMouseEventArgs`; missing ones: DataGridView (#715)

Missing (1):

- `.ctor(int, int, int, int, MouseEventArgs)`: NativeForms' constructors take other arguments

Mapped (2): `ColumnIndex`, `RowIndex`

#### `DataGridViewCellMouseEventHandler`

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

#### `DataGridViewCellStyle` (2)

mapped: → `DataGridViewCellStyle`; missing ones: DataGridView (#715)

Missing (1):

- `IsFormatProviderDefault`

Rewritten (2):

- `Clone()`: translated: Reading a value copies it; new DataGridViewCellStyle(other) becomes (other), or (other) with { … } with an initializer.
- `ApplyStyle(DataGridViewCellStyle)`: translated: The style takes every member the other one sets; the changed value is written back to the property, or to every property a local was read from or given to, as WinForms' shared style would change there. A field or parameter it cannot write back is reported.

Mapped (17): `.ctor()`, `.ctor(DataGridViewCellStyle)`, `Alignment` (2), `BackColor` (2), `DataSourceNullValue`, `Font` (2), `ForeColor` (2), `Format`, `FormatProvider`, `IsDataSourceNullValueDefault`, `IsNullValueDefault`, `NullValue`, `Padding`, `SelectionBackColor`, `SelectionForeColor`, `Tag`, `WrapMode`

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

#### `DataGridViewCellValueEventArgs` (1)

mapped: → `DataGridViewCellValueEventArgs`

Mapped (4): every member; used: `ColumnIndex` (1), `RowIndex` (1), `Value` (1)

#### `DataGridViewCellValueEventHandler` (1)

mapped: → `System.EventHandler<DataGridViewCellValueEventArgs>`

#### `DataGridViewCheckBoxCell`

missing: no `DataGridViewCheckBoxCell` in NativeForms; missing ones: DataGridView (#715)

Missing (11): every member

#### `DataGridViewCheckBoxCell.DataGridViewCheckBoxCellAccessibleObject`

missing: no `DataGridViewCheckBoxCellAccessibleObject` in NativeForms; missing ones: DataGridView (#715)

Missing (1): every member

#### `DataGridViewCheckBoxColumn`

mapped: → `DataGridViewColumn`

Rewritten (2):

- `FlatStyle`: dropped: The check box is painted in the platform's own theme.
- `.ctor()`: in `InitializeComponent`: a `DataGridViewColumn` of `Kind` Check

Mapped (5): `.ctor(bool)`, `FalseValue`, `IndeterminateValue`, `ThreeState`, `TrueValue`

#### `DataGridViewClipboardCopyMode`

mapped: → `DataGridViewClipboardCopyMode`

Mapped (4): every member

#### `DataGridViewColumn` (2)

mapped: → `DataGridViewColumn`; missing ones: DataGridView (#715)

Missing (8):

- `CellType`, `Disposed`, `GetPreferredWidth(DataGridViewAutoSizeColumnMode, bool)`, `InheritedAutoSizeMode`, `IsDataBound`, `Site`
- `CellTemplate` (8): unsupported in the mapping: The grid keeps no cell objects; the column's Kind and selectors stand for the template.
- `HeaderCell`: unsupported in the mapping: The header is painted from HeaderText; there is no header cell object.

Rewritten (2):

- `DividerWidth`: dropped: Columns have no divider of their own; the grid lines separate them.
- `.ctor()`: in `InitializeComponent`: a `DataGridViewColumn` of `Kind` Text

Mapped (12): `.ctor(DataGridViewCell)` (1), `AutoSizeMode`, `DataPropertyName`, `DisplayIndex`, `FillWeight`, `HeaderText` (9), `MinimumWidth`, `Name` (1), `SortMode`, `ToolTipText`, `ValueType` (1), `Width` (9)

#### `DataGridViewColumnCollection`

mapped: → `DataGridViewColumnCollection`; missing ones: DataGridView (#715)

Missing (10):

- `.ctor(DataGridView)`, `DataGridView`, `GetColumnCount(DataGridViewElementStates)`, `GetColumnsWidth(DataGridViewElementStates)`, `GetFirstColumn(DataGridViewElementStates)`, `GetFirstColumn(DataGridViewElementStates, DataGridViewElementStates)`, `GetLastColumn(DataGridViewElementStates, DataGridViewElementStates)`, `GetNextColumn(DataGridViewColumn, DataGridViewElementStates, DataGridViewElementStates)`, `GetPreviousColumn(DataGridViewColumn, DataGridViewElementStates, DataGridViewElementStates)`, `OnCollectionChanged(CollectionChangeEventArgs)`

Rewritten (1):

- `CollectionChanged`: dropped: ColumnAdded and ColumnRemoved report the same changes on the grid.

Mapped (14): `Add(DataGridViewColumn)` (9), `Add(string, string)` (7), `AddRange(params DataGridViewColumn[])`, `Clear()`, `Contains(DataGridViewColumn)`, `Contains(string)`, `CopyTo(DataGridViewColumn[], int)`, `IndexOf(DataGridViewColumn)`, `Insert(int, DataGridViewColumn)`, `Remove(DataGridViewColumn)`, `Remove(string)`, `RemoveAt(int)`, `this[int]` (1), `this[string]` (4)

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

missing: no `DataGridViewColumnHeaderCell` in NativeForms; missing ones: DataGridView (#715)

Missing (2): every member

#### `DataGridViewColumnHeaderCell.DataGridViewColumnHeaderCellAccessibleObject`

missing: no `DataGridViewColumnHeaderCellAccessibleObject` in NativeForms; missing ones: DataGridView (#715)

Missing (1): every member

#### `DataGridViewColumnHeadersHeightSizeMode` (5)

mapped: → `DataGridViewColumnHeadersHeightSizeMode`

Mapped (3): every member; used: `AutoSize` (4), `EnableResizing` (1)

#### `DataGridViewColumnSortMode`

mapped: → `DataGridViewColumnSortMode`

Mapped (3): every member

#### `DataGridViewColumnStateChangedEventArgs`

mapped: → `DataGridViewColumnStateChangedEventArgs`

Mapped (3): every member

#### `DataGridViewColumnStateChangedEventHandler`

mapped: → `System.EventHandler<DataGridViewColumnStateChangedEventArgs>`

#### `DataGridViewComboBoxCell`

missing: no `DataGridViewComboBoxCell` in NativeForms; missing ones: DataGridView (#715)

Missing (12): every member

#### `DataGridViewComboBoxCell.DataGridViewComboBoxCellAccessibleObject`

missing: no `DataGridViewComboBoxCellAccessibleObject` in NativeForms; missing ones: DataGridView (#715)

Missing (1): every member

#### `DataGridViewComboBoxCell.ObjectCollection`

mapped: → `ComponentModel.ObservableList<object?>` (through `DataGridViewComboBoxColumn.Items`)

Mapped (15): every member

#### `DataGridViewComboBoxColumn`

mapped: → `DataGridViewColumn`

Rewritten (2):

- `FlatStyle`: dropped: The cell is painted in the platform's own theme.
- `.ctor()`: in `InitializeComponent`: a `DataGridViewColumn` of `Kind` ComboBox

Mapped (10): `AutoComplete`, `DataSource`, `DisplayMember`, `DisplayStyle`, `DisplayStyleForCurrentCellOnly`, `DropDownWidth`, `Items`, `MaxDropDownItems`, `Sorted`, `ValueMember`

#### `DataGridViewComboBoxDisplayStyle`

mapped: → `DataGridViewComboBoxDisplayStyle`

Mapped (3): every member

#### `DataGridViewComboBoxEditingControl`

missing: no `DataGridViewComboBoxEditingControl` in NativeForms; missing ones: DataGridView (#715)

Missing (11): every member

#### `DataGridViewContentAlignment` (11)

mapped: → `Drawing.ContentAlignment`; missing ones: DataGridView (#715)

Missing (1):

- `NotSet`: no NativeForms value

Mapped (9): `BottomCenter` (2), `BottomLeft` (1), `BottomRight` (1), `MiddleCenter` (1), `MiddleLeft` (1), `MiddleRight` (1), `TopCenter` (1), `TopLeft` (1), `TopRight` (1)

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

- `.ctor()`, `OnDataGridViewChanged()`, `RaiseCellClick(DataGridViewCellEventArgs)`, `RaiseCellContentClick(DataGridViewCellEventArgs)`, `RaiseCellContentDoubleClick(DataGridViewCellEventArgs)`, `RaiseCellValueChanged(DataGridViewCellEventArgs)`, `RaiseDataError(DataGridViewDataErrorEventArgs)`, `RaiseMouseWheel(MouseEventArgs)`, `State`

Mapped (1): `DataGridView` (21)

#### `DataGridViewElementStates`

mapped: → `DataGridViewElementStates`

Mapped (8): every member

#### `DataGridViewHeaderBorderStyle`

mapped: → `DataGridViewHeaderBorderStyle`

Mapped (5): every member

#### `DataGridViewHeaderCell`

missing: no `DataGridViewHeaderCell` in NativeForms; missing ones: DataGridView (#715)

Missing (2): every member

#### `DataGridViewHitTestType`

missing: no `DataGridViewHitTestType` in NativeForms; missing ones: DataGridView (#715)

Missing (7): every member

#### `DataGridViewImageCell`

missing: no `DataGridViewImageCell` in NativeForms; missing ones: DataGridView (#715)

Missing (5): every member

#### `DataGridViewImageCell.DataGridViewImageCellAccessibleObject`

missing: no `DataGridViewImageCellAccessibleObject` in NativeForms; missing ones: DataGridView (#715)

Missing (1): every member

#### `DataGridViewImageCellLayout`

mapped: → `DataGridViewImageCellLayout`

Mapped (4): every member

#### `DataGridViewImageColumn`

mapped: → `DataGridViewColumn`

Rewritten (2):

- `ValuesAreIcons`: dropped: Icons and images are both IImage values, so the cells need not be told which.
- `.ctor()`: in `InitializeComponent`: a `DataGridViewColumn` of `Kind` Image

Mapped (5): `.ctor(bool)`, `Description`, `Icon`, `Image`, `ImageLayout`

#### `DataGridViewLinkCell`

missing: no `DataGridViewLinkCell` in NativeForms; missing ones: DataGridView (#715)

Missing (8): every member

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

#### `DataGridViewRow`

mapped: → `DataGridViewRow`; missing ones: DataGridView (#715)

Missing (17):

- `.ctor()`, `AccessibilityObject`, `AdjustRowHeaderBorderStyle(DataGridViewAdvancedBorderStyle, DataGridViewAdvancedBorderStyle, bool, bool, bool, bool)`, `CreateAccessibilityInstance()`, `CreateCells(DataGridView)`, `CreateCells(DataGridView, params object[])`, `CreateCellsInstance()`, `DrawFocus(Graphics, Rectangle, Rectangle, int, DataGridViewElementStates, DataGridViewCellStyle, bool)`, `GetContextMenuStrip(int)`, `GetErrorText(int)`, `GetPreferredHeight(int, DataGridViewAutoSizeRowMode, bool)`, `GetState(int)`, `HeaderCell`, `Paint(Graphics, Rectangle, Rectangle, int, DataGridViewElementStates, bool, bool)`, `PaintCells(Graphics, Rectangle, Rectangle, int, DataGridViewElementStates, bool, bool, DataGridViewPaintParts)`, `PaintHeader(Graphics, Rectangle, Rectangle, int, DataGridViewElementStates, bool, bool, DataGridViewPaintParts)`, `SetValues(params object[])`

Rewritten (1):

- `DividerHeight`: dropped: Rows have no divider of their own; the grid lines separate them.

Mapped (6): `Cells` (5), `DataBoundItem`, `ErrorText`, `Height` (1), `IsNewRow`, `MinimumHeight`

#### `DataGridViewRow.DataGridViewRowAccessibleObject`

missing: no `DataGridViewRow.DataGridViewRowAccessibleObject` in NativeForms; missing ones: DataGridView (#715)

Missing (3): every member

#### `DataGridViewRowCancelEventArgs`

mapped: → `DataGridViewRowCancelEventArgs`; missing ones: DataGridView (#715)

Missing (2):

- `Row`
- `.ctor(DataGridViewRow)`: NativeForms' constructors take other arguments

#### `DataGridViewRowCancelEventHandler`

mapped: → `System.EventHandler<DataGridViewRowCancelEventArgs>`

#### `DataGridViewRowCollection`

mapped: → `DataGridViewRowCollection`; missing ones: DataGridView (#715)

Missing (22):

- `.ctor(DataGridView)`, `AddCopies(int, int)`, `AddCopy(int)`, `AddRange(params DataGridViewRow[])`, `CopyTo(DataGridViewRow[], int)`, `DataGridView`, `GetFirstRow(DataGridViewElementStates)`, `GetFirstRow(DataGridViewElementStates, DataGridViewElementStates)`, `GetLastRow(DataGridViewElementStates)`, `GetNextRow(int, DataGridViewElementStates)`, `GetNextRow(int, DataGridViewElementStates, DataGridViewElementStates)`, `GetPreviousRow(int, DataGridViewElementStates)`, `GetPreviousRow(int, DataGridViewElementStates, DataGridViewElementStates)`, `GetRowCount(DataGridViewElementStates)`, `GetRowState(int)`, `GetRowsHeight(DataGridViewElementStates)`, `InsertCopies(int, int, int)`, `InsertCopy(int, int)`, `InsertRange(int, params DataGridViewRow[])`, `List`, `OnCollectionChanged(CollectionChangeEventArgs)`, `SharedRow(int)` (5)

Rewritten (1):

- `CollectionChanged`: dropped: RowsAdded and RowsRemoved report the same changes on the grid.

Mapped (14): `Add()` (1), `Add(DataGridViewRow)`, `Add(int)`, `Add(params object[])`, `Clear()`, `Contains(DataGridViewRow)`, `Count` (5), `IndexOf(DataGridViewRow)`, `Insert(int, DataGridViewRow)`, `Insert(int, int)`, `Insert(int, params object[])`, `Remove(DataGridViewRow)`, `RemoveAt(int)`, `this[int]`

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

#### `DataGridViewRowEventArgs`

mapped: → `DataGridViewRowEventArgs`; missing ones: DataGridView (#715)

Missing (2):

- `Row`
- `.ctor(DataGridViewRow)`: NativeForms' constructors take other arguments

#### `DataGridViewRowEventHandler`

mapped: → `System.EventHandler<DataGridViewRowEventArgs>`

#### `DataGridViewRowHeaderCell`

missing: no `DataGridViewRowHeaderCell` in NativeForms; missing ones: DataGridView (#715)

Missing (1): every member

#### `DataGridViewRowHeaderCell.DataGridViewRowHeaderCellAccessibleObject`

missing: no `DataGridViewRowHeaderCellAccessibleObject` in NativeForms; missing ones: DataGridView (#715)

Missing (1): every member

#### `DataGridViewRowHeadersWidthSizeMode`

mapped: → `DataGridViewRowHeadersWidthSizeMode`

Mapped (5): every member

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

#### `DataGridViewRowsAddedEventArgs`

mapped: → `DataGridViewRowsAddedEventArgs`

Mapped (3): every member

#### `DataGridViewRowsAddedEventHandler`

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

Mapped (3): `Contains(DataGridViewCell)`, `CopyTo(DataGridViewCell[], int)`, `this[int]`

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

#### `DataGridViewSelectionMode`

mapped: → `DataGridViewSelectionMode`

Mapped (5): every member

#### `DataGridViewSortCompareEventArgs`

mapped: → `DataGridViewSortCompareEventArgs`

Mapped (7): every member

#### `DataGridViewSortCompareEventHandler`

mapped: → `System.EventHandler<DataGridViewSortCompareEventArgs>`

#### `DataGridViewTextBoxCell` (1)

missing: no `DataGridViewTextBoxCell` in NativeForms; missing ones: DataGridView (#715)

Missing (2): every member; used: `.ctor()` (1)

#### `DataGridViewTextBoxCell.DataGridViewTextBoxCellAccessibleObject`

missing: no `DataGridViewTextBoxCellAccessibleObject` in NativeForms; missing ones: DataGridView (#715)

Missing (1): every member

#### `DataGridViewTextBoxColumn` (7)

mapped: → `DataGridViewColumn`

Rewritten (1):

- `.ctor()` (5): in `InitializeComponent`: a `DataGridViewColumn` of `Kind` Text

Mapped (2): `MaxInputLength`, `SortMode`

#### `DataGridViewTextBoxEditingControl`

mapped: → `DataGridViewTextBoxEditingControl`; missing ones: DataGridView (#715)

Missing (4):

- `ApplyCellStyleToEditingControl(DataGridViewCellStyle)`, `EditingControlWantsInputKey(Keys, bool)`, `EditingPanelCursor`, `RepositionEditingControlOnValueChange`

Mapped (7): `.ctor()`, `EditingControlDataGridView`, `EditingControlFormattedValue`, `EditingControlRowIndex`, `EditingControlValueChanged`, `GetEditingControlFormattedValue(DataGridViewDataErrorContexts)`, `PrepareEditingControlForEdit(bool)`

#### `DataGridViewTopLeftHeaderCell`

missing: no `DataGridViewTopLeftHeaderCell` in NativeForms; missing ones: DataGridView (#715)

Missing (1): every member

#### `DataGridViewTopLeftHeaderCell.DataGridViewTopLeftHeaderCellAccessibleObject`

missing: no `DataGridViewTopLeftHeaderCellAccessibleObject` in NativeForms; missing ones: DataGridView (#715)

Missing (1): every member

#### `DataGridViewTriState` (13)

mapped: → `DataGridViewTriState`

Mapped (3): every member; used: `False` (1), `NotSet` (4), `True` (2)

#### `DataObject`

mapped: → `DataObject`; missing ones: Drag and drop and the clipboard (#764)

Missing (22):

- `ContainsAudio()`, `ContainsFileDropList()`, `GetAudioStream()`, `GetFileDropList()`, `SetAudio(Stream)`, `SetAudio(byte[])`, `SetDataAsJson<T>(T)`, `SetDataAsJson<T>(string, T)`, `SetFileDropList(StringCollection)`, `TryGetData<T>(out T)`, `TryGetData<T>(string, Func<TypeName, Type>, bool, out T)`, `TryGetData<T>(string, bool, out T)`, `TryGetData<T>(string, out T)`, `TryGetDataCore<T>(string, Func<TypeName, Type>, bool, out T)`
- `ContainsText(TextDataFormat)`, `GetData(string, bool)`, `GetDataPresent(string, bool)`, `GetFormats(bool)`, `GetText(TextDataFormat)`, `SetData(object)`, `SetData(string, bool, object)`, `SetText(string, TextDataFormat)`: NativeForms has it with other parameters or not overridable

Mapped (16): `.ctor()`, `.ctor(object)`, `.ctor(string, object)`, `ContainsImage()`, `ContainsText()`, `GetData(Type)`, `GetData(string)`, `GetDataPresent(Type)`, `GetDataPresent(string)`, `GetFormats()`, `GetImage()`, `GetText()`, `SetData(Type, object)`, `SetData(string, object)`, `SetImage(Image)`, `SetText(string)`

#### `DataObjectExtensions`

missing: no `DataObjectExtensions` in NativeForms; missing ones: Drag and drop and the clipboard (#764)

Missing (4): every member

#### `DataSourceUpdateMode`

mapped: → `DataSourceUpdateMode`

Mapped (3): every member

#### `DateBoldEventArgs`

missing: no `DateBoldEventArgs` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (3): every member

#### `DateBoldEventHandler`

missing: no `System.EventHandler<DateBoldEventArgs>` in NativeForms; missing ones: Remaining controls and types (#771)

#### `DateRangeEventArgs`

mapped: → `DateRangeEventArgs`

Mapped (3): every member

#### `DateRangeEventHandler`

mapped: → `System.EventHandler<DateRangeEventArgs>`

#### `DateTimePicker`

mapped: → `DateTimePicker`; missing ones: Remaining controls and types (#771)

Missing (9):

- `DefaultMonthBackColor`, `DefaultTitleBackColor`, `DefaultTitleForeColor`, `DefaultTrailingForeColor`, `MaxDateTime`, `MaximumDateTime`, `MinDateTime`, `MinimumDateTime`, `PreferredHeight`

Mapped (39): `.ctor()`, `BackColorChanged`, `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `CalendarFont`, `CalendarForeColor`, `CalendarMonthBackground`, `CalendarTitleBackColor`, `CalendarTitleForeColor`, `CalendarTrailingForeColor`, `Checked`, `Click`, `CloseUp`, `CustomFormat`, `DoubleClick`, `DropDown`, `DropDownAlign`, `ForeColorChanged`, `Format`, `FormatChanged`, `MaxDate`, `MinDate`, `MouseClick`, `MouseDoubleClick`, `OnCloseUp(EventArgs)`, `OnDropDown(EventArgs)`, `OnFormatChanged(EventArgs)`, `OnRightToLeftLayoutChanged(EventArgs)`, `OnValueChanged(EventArgs)`, `Padding`, `PaddingChanged`, `Paint`, `RightToLeftLayout`, `RightToLeftLayoutChanged`, `ShowCheckBox`, `ShowUpDown`, `TextChanged`, `Value`, `ValueChanged`

#### `DateTimePicker.DateTimePickerAccessibleObject`

missing: no `DateTimePicker.DateTimePickerAccessibleObject` in NativeForms; missing ones: Accessibility objects (#269)

Missing (1): every member

#### `DateTimePickerFormat`

mapped: → `DateTimePickerFormat`

Mapped (4): every member

#### `Day`

mapped: → `System.DayOfWeek`; missing ones: Remaining controls and types (#771)

Missing (1):

- `Default`: no NativeForms value

Mapped (7): `Friday`, `Monday`, `Saturday`, `Sunday`, `Thursday`, `Tuesday`, `Wednesday`

#### `DialogResult` (3)

mapped: → `DialogResult`; missing ones: Remaining controls and types (#771)

Missing (1):

- `Continue`: no NativeForms value

Mapped (9): `Abort`, `Cancel` (1), `Ignore`, `No`, `None` (1), `OK` (1), `Retry`, `TryAgain`, `Yes`

#### `DockStyle` (18)

mapped: → `DockStyle`

Mapped (6): every member; used: `Bottom` (1), `Fill` (17)

#### `DockingAttribute`

missing: no `DockingAttribute` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (4): every member

#### `DockingBehavior`

missing: no `DockingBehavior` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (3): every member

#### `DomainUpDown`

mapped: → `DomainUpDown`; missing ones: Lists, trees and image lists (#765)

Missing (1):

- `OnSelectedItemChanged(object, EventArgs)`: NativeForms has it with other parameters

Mapped (9): `.ctor()`, `Items`, `Padding`, `PaddingChanged`, `SelectedIndex`, `SelectedItem`, `SelectedItemChanged`, `Sorted`, `Wrap`

#### `DomainUpDown.DomainItemAccessibleObject`

missing: no `DomainUpDown.DomainItemAccessibleObject` in NativeForms; missing ones: Accessibility objects (#269)

Missing (1): every member

#### `DomainUpDown.DomainUpDownAccessibleObject`

missing: no `DomainUpDown.DomainUpDownAccessibleObject` in NativeForms; missing ones: Accessibility objects (#269)

Missing (1): every member

#### `DomainUpDown.DomainUpDownItemCollection`

mapped: → `ComponentModel.ObservableList<string>` (through `DomainUpDown.Items`)

#### `DpiChangedEventArgs`

mapped: → `DpiChangedEventArgs`

Mapped (3): every member

#### `DpiChangedEventHandler`

mapped: → `System.EventHandler<DpiChangedEventArgs>`

#### `DragAction`

mapped: → `DragAction`

Mapped (3): every member

#### `DragDropEffects`

mapped: → `DragDropEffects`; missing ones: Drag and drop and the clipboard (#764)

Missing (1):

- `Scroll`

Mapped (5): `All`, `Copy`, `Link`, `Move`, `None`

#### `DragEventArgs`

mapped: → `DragEventArgs`; missing ones: Drag and drop and the clipboard (#764)

Missing (6):

- `DropImageType`, `KeyState`, `Message`, `MessageReplacementToken`
- `.ctor(IDataObject, int, int, int, DragDropEffects, DragDropEffects)`, `.ctor(IDataObject, int, int, int, DragDropEffects, DragDropEffects, DropImageType, string, string)`: NativeForms' constructors take other arguments

Mapped (5): `AllowedEffect`, `Data`, `Effect`, `X`, `Y`

#### `DragEventHandler`

mapped: → `System.EventHandler<DragEventArgs>`

#### `DrawItemEventArgs`

mapped: → `DrawItemEventArgs`; missing ones: Lists, trees and image lists (#765)

Missing (4):

- `.ctor(Graphics, Font, Rectangle, int, DrawItemState)`, `.ctor(Graphics, Font, Rectangle, int, DrawItemState, Color, Color)`, `Dispose()`, `Dispose(bool)`

Mapped (9): `BackColor`, `Bounds`, `DrawBackground()`, `DrawFocusRectangle()`, `Font`, `ForeColor`, `Graphics`, `Index`, `State`

#### `DrawItemEventHandler`

mapped: → `System.EventHandler<DrawItemEventArgs>`

#### `DrawItemState`

mapped: → `DrawItemState`

Mapped (12): every member

#### `DrawListViewColumnHeaderEventArgs`

mapped: → `DrawListViewColumnHeaderEventArgs`; missing ones: Lists, trees and image lists (#765)

Missing (1):

- `DrawText(TextFormatFlags)`: NativeForms has it with other parameters

Mapped (12): `.ctor(Graphics, Rectangle, int, ColumnHeader, ListViewItemStates, Color, Color, Font)`, `BackColor`, `Bounds`, `ColumnIndex`, `DrawBackground()`, `DrawDefault`, `DrawText()`, `Font`, `ForeColor`, `Graphics`, `Header`, `State`

#### `DrawListViewColumnHeaderEventHandler`

mapped: → `System.EventHandler<DrawListViewColumnHeaderEventArgs>`

#### `DrawListViewItemEventArgs`

mapped: → `DrawListViewItemEventArgs`; missing ones: Lists, trees and image lists (#765)

Missing (1):

- `DrawText(TextFormatFlags)`: NativeForms has it with other parameters

Mapped (10): `.ctor(Graphics, ListViewItem, Rectangle, int, ListViewItemStates)`, `Bounds`, `DrawBackground()`, `DrawDefault`, `DrawFocusRectangle()`, `DrawText()`, `Graphics`, `Item`, `ItemIndex`, `State`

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

#### `DrawMode`

mapped: → `DrawMode`

Mapped (3): every member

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

#### `DropImageType`

missing: no `DropImageType` in NativeForms; missing ones: Drag and drop and the clipboard (#764)

Missing (8): every member

#### `ErrorBlinkStyle`

mapped: → `ErrorBlinkStyle`

Mapped (3): every member

#### `ErrorIconAlignment`

mapped: → `ErrorIconAlignment`

Mapped (6): every member

#### `ErrorProvider`

mapped: → `ErrorProvider`; missing ones: Application, input and system services (#769)

Missing (7):

- `BindToDataAndErrors(object, string)`, `CanExtend(object)`, `HasErrors`, `UpdateBinding()`
- `.ctor(ContainerControl)`: NativeForms' constructors take other arguments
- `DataMember`, `DataSource`: unsupported in the mapping: No currency manager; set the messages from the view model's validation with SetError.

Rewritten (3):

- `OnRightToLeftChanged(EventArgs)`: an override runs from the `RightToLeftChanged` event
- `ContainerControl`: dropped: Each icon goes into the parent of the control it marks; there is no container to name.
- `.ctor(IContainer)`: in `InitializeComponent`: created, then added to the form's component container

Mapped (14): `.ctor()`, `BlinkRate`, `BlinkStyle`, `Clear()`, `GetError(Control)`, `GetIconAlignment(Control)`, `GetIconPadding(Control)`, `Icon`, `RightToLeft`, `RightToLeftChanged`, `SetError(Control, string)`, `SetIconAlignment(Control, ErrorIconAlignment)`, `SetIconPadding(Control, int)`, `Tag`

#### `FeatureSupport`

missing: no `FeatureSupport` in NativeForms; missing ones: Application, input and system services (#769)

Missing (7): every member

#### `FileDialog`

mapped: → `FileDialog`; missing ones: Application, input and system services (#769)

Missing (6):

- `ClientGuid`, `CustomPlaces`, `EventFileOk`, `Instance`, `Options`
- `FileNames`: NativeForms has it only on `OpenFileDialog`

Mapped (21): `AddExtension`, `AddToRecent`, `AutoUpgradeEnabled`, `CheckFileExists`, `CheckPathExists`, `DefaultExt`, `DereferenceLinks`, `FileName`, `FileOk`, `Filter`, `FilterIndex`, `InitialDirectory`, `OkRequiresInteraction`, `OnFileOk(CancelEventArgs)`, `RestoreDirectory`, `ShowHelp`, `ShowHiddenFiles`, `ShowPinnedPlaces`, `SupportMultiDottedExtensions`, `Title`, `ValidateNames`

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

Missing (5): every member

#### `FlatStyle`

mapped: → `FlatStyle`

Mapped (4): every member

#### `FlowDirection`

mapped: → `FlowDirection`

Mapped (4): every member

#### `FlowLayoutPanel`

mapped: → `FlowLayoutPanel`; missing ones: Control, form and layout members (#770)

Missing (2):

- `GetFlowBreak(Control)`, `SetFlowBreak(Control, bool)`

Mapped (3): `.ctor()`, `FlowDirection`, `WrapContents`

#### `FlowLayoutSettings`

missing: no `FlowLayoutSettings` in NativeForms; missing ones: Control, form and layout members (#770)

Missing (4): every member

#### `FolderBrowserDialog`

mapped: → `FolderBrowserDialog`; missing ones: Application, input and system services (#769)

Missing (1):

- `ClientGuid`

Mapped (15): `.ctor()`, `AddToRecent`, `AutoUpgradeEnabled`, `Description`, `HelpRequest`, `InitialDirectory`, `Multiselect`, `OkRequiresInteraction`, `RootFolder`, `SelectedPath`, `SelectedPaths`, `ShowHiddenFiles`, `ShowNewFolderButton`, `ShowPinnedPlaces`, `UseDescriptionForTitle`

#### `FontDialog`

mapped: → `FontDialog`; missing ones: Application, input and system services (#769)

Missing (2):

- `EventApply`, `Options`

Rewritten (1):

- `OnApply(EventArgs)`: an override runs from the `Apply` event

Mapped (17): `.ctor()`, `AllowScriptChange`, `AllowSimulations`, `AllowVectorFonts`, `AllowVerticalFonts`, `Apply`, `Color`, `FixedPitchOnly`, `Font`, `FontMustExist`, `MaxSize`, `MinSize`, `ScriptsOnly`, `ShowApply`, `ShowColor`, `ShowEffects`, `ShowHelp`

#### `Form` (7)

mapped: → `Form`; missing ones: Control, form and layout members (#770)

Missing (28):

- `AddOwnedForm(Form)`, `AllowTransparency`, `ApplyAutoScaling()`, `CenterToParent()`, `CenterToScreen()`, `DesktopBounds`, `DesktopLocation`, `GetAutoScaleSize(Font)`, `IsRestrictedWindow`, `MenuComplete`, `MenuStart`, `MergedMenu`, `Modal`, `OnClosed(EventArgs)`, `OnClosing(CancelEventArgs)`, `OnGetDpiScaledSize(int, int, ref Size)`, `OnMenuComplete(EventArgs)`, `OnMenuStart(EventArgs)`, `OwnedForms`, `RemoveOwnedForm(Form)`, `RestoreBounds`, `SetDesktopBounds(int, int, int, int)`, `SetDesktopLocation(int, int)`, `ShowAsync(IWin32Window)`, `ShowDialogAsync()`, `ShowDialogAsync(IWin32Window)`, `ShowWithoutActivation`, `TopLevel`

Rewritten (3):

- `AutoScaleBaseSize`: translated: The .NET 1.x font measure becomes AutoScaleDimensions with AutoScaleMode.Font, the width scaled by 6/5 from the pangram measure to the average character width (5 × 13, MS Sans Serif 8.25, becomes 6 × 13); in InitializeComponent the import writes the literal values.
- `AutoScale`: translated: The .NET 1.x scaling switch: false turns scaling off (AutoScaleMode.None).
- `Menu`: translated: The MainMenu becomes a MenuStrip docked at the top of the client area. In InitializeComponent the form grows by the strip's height and its other controls move down, so the layout keeps its place (#468).

Mapped (98): `.ctor()`, `AcceptButton` (1), `Activate()`, `ActivateMdiChild(Form)`, `Activated`, `ActiveForm`, `ActiveMdiChild`, `AutoSizeChanged`, `AutoSizeMode`, `AutoValidateChanged`, `CancelButton` (1), `ClientSize` (8), `Close()`, `Closed`, `Closing`, `ControlBox`, `Deactivate`, `DialogResult` (1), `DpiChanged`, `FormBorderColor`, `FormBorderColorChanged`, `FormBorderStyle`, `FormCaptionBackColor`, `FormCaptionBackColorChanged`, `FormCaptionTextColor`, `FormCaptionTextColorChanged`, `FormClosed`, `FormClosing`, `FormCornerPreference`, `FormCornerPreferenceChanged`, `FormScreenCaptureMode`, `HelpButton`, `HelpButtonClicked`, `Icon`, `InputLanguageChanged`, `InputLanguageChanging`, `IsMdiChild`, `IsMdiContainer`, `KeyPreview`, `LayoutMdi(MdiLayout)`, `Load` (6), `Location`, `MainMenuStrip`, `Margin`, `MarginChanged`, `MaximizeBox`, `MaximizedBounds`, `MaximizedBoundsChanged`, `MaximumSizeChanged`, `MdiChildActivate`, `MdiChildren`, `MdiChildrenMinimizedAnchorBottom`, `MdiParent`, `MinimizeBox`, `MinimumSizeChanged`, `OnActivated(EventArgs)`, `OnDeactivate(EventArgs)`, `OnDpiChanged(DpiChangedEventArgs)`, `OnFormBorderColorChanged(EventArgs)`, `OnFormCaptionBackColorChanged(EventArgs)`, `OnFormCaptionTextColorChanged(EventArgs)`, `OnFormClosed(FormClosedEventArgs)`, `OnFormClosing(FormClosingEventArgs)`, `OnFormCornerPreferenceChanged(EventArgs)`, `OnHelpButtonClicked(CancelEventArgs)`, `OnInputLanguageChanged(InputLanguageChangedEventArgs)`, `OnInputLanguageChanging(InputLanguageChangingEventArgs)`, `OnLoad(EventArgs)`, `OnMaximizedBoundsChanged(EventArgs)`, `OnMaximumSizeChanged(EventArgs)`, `OnMdiChildActivate(EventArgs)`, `OnMinimumSizeChanged(EventArgs)`, `OnResizeBegin(EventArgs)`, `OnResizeEnd(EventArgs)`, `OnRightToLeftLayoutChanged(EventArgs)`, `OnShown(EventArgs)`, `Opacity`, `Owner`, `ResizeBegin`, `ResizeEnd`, `RightToLeftLayout`, `RightToLeftLayoutChanged`, `Show(IWin32Window)`, `ShowDialog()`, `ShowDialog(IWin32Window)`, `ShowIcon`, `ShowInTaskbar`, `Shown`, `Size`, `SizeGripStyle`, `StartPosition`, `TabIndex`, `TabIndexChanged`, `TabStop`, `TabStopChanged`, `TopMost`, `TransparencyKey`, `WindowState`

#### `Form.ControlCollection`

missing: no `Form.ControlCollection` in NativeForms; missing ones: Control, form and layout members (#770)

Missing (1): every member

#### `FormBorderStyle`

mapped: → `FormBorderStyle`

Mapped (7): every member

#### `FormClosedEventArgs`

mapped: → `FormClosedEventArgs`

Mapped (2): every member

#### `FormClosedEventHandler`

mapped: → `System.EventHandler<FormClosedEventArgs>`

#### `FormClosingEventArgs`

mapped: → `FormClosingEventArgs`; missing ones: Control, form and layout members (#770)

Missing (1):

- `.ctor(CloseReason, bool)`: NativeForms' constructors take other arguments

Mapped (1): `CloseReason`

#### `FormClosingEventHandler`

mapped: → `System.EventHandler<FormClosingEventArgs>`

#### `FormCollection`

mapped: → `FormCollection`; missing ones: Control, form and layout members (#770)

Missing (1):

- `.ctor()`

Mapped (2): `this[int]`, `this[string]`

#### `FormCornerPreference`

mapped: → `FormCornerPreference`

Mapped (4): every member

#### `FormStartPosition`

mapped: → `FormStartPosition`; missing ones: Control, form and layout members (#770)

Missing (2):

- `WindowsDefaultBounds`, `WindowsDefaultLocation`: no NativeForms value

Mapped (3): `CenterParent`, `CenterScreen`, `Manual`

#### `FormWindowState`

mapped: → `FormWindowState`

Mapped (3): every member

#### `FrameStyle`

missing: no `FrameStyle` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (2): every member

#### `GetChildAtPointSkip`

mapped: → `GetChildAtPointSkip`

Mapped (4): every member

#### `GiveFeedbackEventArgs`

mapped: → `GiveFeedbackEventArgs`; missing ones: Drag and drop and the clipboard (#764)

Missing (4):

- `CursorOffset`, `DragImage`, `UseDefaultDragImage`
- `.ctor(DragDropEffects, bool, Bitmap, Point, bool)`: NativeForms' constructors take other arguments

Mapped (3): `.ctor(DragDropEffects, bool)`, `Effect`, `UseDefaultCursors`

#### `GiveFeedbackEventHandler`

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

#### `GroupBox` (2)

mapped: → `GroupBox`

Rewritten (1):

- `UseCompatibleTextRendering`: dropped: NativeForms has one text renderer; there is no GDI+ compatibility mode to choose.

Mapped (18): `.ctor()` (1), `AutoSizeChanged`, `AutoSizeMode`, `Click`, `DoubleClick`, `FlatStyle`, `KeyDown`, `KeyPress`, `KeyUp`, `MouseClick`, `MouseDoubleClick`, `MouseDown`, `MouseEnter`, `MouseLeave`, `MouseMove`, `MouseUp`, `TabStop` (1), `TabStopChanged`

#### `GroupBoxRenderer`

missing: no `GroupBoxRenderer` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (8): every member

#### `HScrollBar`

mapped: → `HScrollBar`

Mapped (1): every member

#### `HScrollProperties`

mapped: → `HScrollProperties`; missing ones: Control, form and layout members (#770)

Missing (1):

- `.ctor(ScrollableControl)`

#### `HandledMouseEventArgs`

missing: no `HandledMouseEventArgs` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (2):

- `.ctor(MouseButtons, int, int, int, int)`, `.ctor(MouseButtons, int, int, int, int, bool)`

Mapped (1): `Handled`

#### `Help`

mapped: → `Help`

Mapped (6): every member

#### `HelpEventArgs`

mapped: → `HelpEventArgs`

Mapped (3): every member

#### `HelpEventHandler`

mapped: → `System.EventHandler<HelpEventArgs>`

#### `HelpNavigator`

mapped: → `HelpNavigator`

Mapped (7): every member

#### `HelpProvider`

mapped: → `HelpProvider`

Mapped (13): every member

#### `HighDpiMode` (1)

rewritten: goes with the `Application.SetHighDpiMode` call it is an argument of

Rewritten (5):

- `DpiUnaware`, `DpiUnawareGdiScaled`, `PerMonitor`, `PerMonitorV2`, `SystemAware` (1): goes with the `Application.SetHighDpiMode` call it is an argument of

#### `HorizontalAlignment` (4)

mapped: → `Drawing.ContentAlignment`

Mapped (3): every member; used: `Center` (1), `Left` (1), `Right` (1)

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

#### `IBindableComponent`

mapped: → `IBindableComponent`

Mapped (2): every member

#### `IButtonControl`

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

mapped: → `IDataGridViewEditingControl`; missing ones: DataGridView (#715)

Missing (4):

- `ApplyCellStyleToEditingControl(DataGridViewCellStyle)` (1), `EditingControlWantsInputKey(Keys, bool)` (1), `EditingPanelCursor` (1), `RepositionEditingControlOnValueChange` (1)

Mapped (6): `EditingControlDataGridView` (1), `EditingControlFormattedValue` (1), `EditingControlRowIndex` (1), `EditingControlValueChanged` (1), `GetEditingControlFormattedValue(DataGridViewDataErrorContexts)` (1), `PrepareEditingControlForEdit(bool)` (1)

#### `IDataObject`

mapped: → `IDataObject`; missing ones: Drag and drop and the clipboard (#764)

Missing (5):

- `GetData(string, bool)`, `GetDataPresent(string, bool)`, `GetFormats(bool)`, `SetData(object)`, `SetData(string, bool, object)`: NativeForms has it with other parameters or not overridable

Mapped (7): `GetData(Type)`, `GetData(string)`, `GetDataPresent(Type)`, `GetDataPresent(string)`, `GetFormats()`, `SetData(Type, object)`, `SetData(string, object)`

#### `IDropTarget`

missing: no `IDropTarget` in NativeForms; missing ones: Drag and drop and the clipboard (#764)

Missing (4): every member

#### `IFeatureSupport`

missing: no `IFeatureSupport` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (3): every member

#### `IFileReaderService`

missing: no `IFileReaderService` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (1): every member

#### `IMessageFilter`

mapped: → `IMessageFilter`

Mapped (1): every member

#### `ITypedDataObject`

missing: no `ITypedDataObject` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (4): every member

#### `IWin32Window`

mapped: → `IWin32Window`

Mapped (1): every member

#### `IWindowTarget`

missing: no `IWindowTarget` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (2): every member

#### `ImageIndexConverter`

missing: no `ImageIndexConverter` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (2): every member

#### `ImageKeyConverter`

missing: no `ImageKeyConverter` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (2): every member

#### `ImageLayout`

mapped: → `ImageLayout`

Mapped (5): every member

#### `ImageList`

mapped: → `ImageList`; missing ones: Lists, trees and image lists (#765)

Missing (7):

- `Draw(Graphics, Point, int)`, `Draw(Graphics, int, int, int)`, `Draw(Graphics, int, int, int, int, int)`, `Handle`, `HandleCreated`, `Images`, `RecreateHandle`

Rewritten (1):

- `ImageStream`: translated: A stream from the .resx becomes one AddPng per image, keyed by Images.SetKeyName; in code the stream is the list itself, and assigning one copies its images.

Mapped (6): `.ctor()`, `.ctor(IContainer)`, `ColorDepth`, `ImageSize`, `Tag`, `TransparentColor`

#### `ImageList.ImageCollection`

missing: no `ImageList.ImageCollection` in NativeForms; missing ones: Lists, trees and image lists (#765)

Missing (22):

- `Add(Icon)`, `Add(Image)`, `Add(Image, Color)`, `Add(string, Icon)`, `Add(string, Image)`, `AddRange(params Image[])`, `AddStrip(Image)`, `Clear()`, `Contains(Image)`, `ContainsKey(string)`, `Count`, `Empty`, `GetEnumerator()`, `IndexOf(Image)`, `IndexOfKey(string)`, `IsReadOnly`, `Keys`, `Remove(Image)`, `RemoveAt(int)`, `RemoveByKey(string)`, `this[int]`, `this[string]`

Rewritten (1):

- `SetKeyName(int, string)`: in `InitializeComponent`: the resource rewriter names the images it took from the stream

#### `ImageListStreamer`

missing: no `ImageListStreamer` in NativeForms; missing ones: Lists, trees and image lists (#765)

Missing (1):

- `Dispose()`

Out of scope (1):

- `GetObjectData(SerializationInfo, StreamingContext)`: binary serialization, obsolete in .NET (SYSLIB0051)

#### `ImeContext`

missing: no `ImeContext` in NativeForms; missing ones: Text editing (TextBoxBase, RichTextBox, MaskedTextBox, IME) (#766)

Missing (6): every member

#### `ImeMode`

missing: no `ImeMode` in NativeForms; missing ones: Text editing (TextBoxBase, RichTextBox, MaskedTextBox, IME) (#766)

Missing (14): every member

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

#### `InvalidateEventArgs`

missing: no `InvalidateEventArgs` in NativeForms; missing ones: Control, form and layout members (#770)

Missing (2): every member

#### `InvalidateEventHandler`

missing: no `System.EventHandler<InvalidateEventArgs>` in NativeForms; missing ones: Remaining controls and types (#771)

#### `ItemActivation`

mapped: → `ItemActivation`

Mapped (3): every member

#### `ItemBoundsPortion`

missing: no `ItemBoundsPortion` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (4): every member

#### `ItemChangedEventArgs`

missing: no `ItemChangedEventArgs` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (1): every member

#### `ItemChangedEventHandler`

missing: no `System.EventHandler<ItemChangedEventArgs>` in NativeForms; missing ones: Remaining controls and types (#771)

#### `ItemCheckEventArgs`

mapped: → `ItemCheckEventArgs`

Mapped (4): every member

#### `ItemCheckEventHandler`

mapped: → `System.EventHandler<ItemCheckEventArgs>`

#### `ItemCheckedEventArgs`

mapped: → `ItemCheckedEventArgs`

Mapped (2): every member

#### `ItemCheckedEventHandler`

mapped: → `System.EventHandler<ItemCheckedEventArgs>`

#### `ItemDragEventArgs`

mapped: → `ItemDragEventArgs`; missing ones: Drag and drop and the clipboard (#764)

Missing (1):

- `.ctor(MouseButtons)`: NativeForms' constructors take other arguments

Mapped (3): `.ctor(MouseButtons, object)`, `Button`, `Item`

#### `ItemDragEventHandler`

mapped: → `System.EventHandler<ItemDragEventArgs>`

#### `KeyEventArgs`

mapped: → `KeyEventArgs`; missing ones: Application, input and system services (#769)

Missing (2):

- `SuppressKeyPress`
- `.ctor(Keys)`: NativeForms' constructors take other arguments

Rewritten (2):

- `KeyValue`: `(int)KeyCode`
- `Modifiers`: the modifier bits of `KeyData`

Mapped (6): `Alt`, `Control`, `Handled`, `KeyCode`, `KeyData`, `Shift`

#### `KeyEventHandler`

mapped: → `System.EventHandler<KeyEventArgs>`

#### `KeyPressEventArgs` (2)

mapped: → `KeyPressEventArgs`; missing ones: Application, input and system services (#769)

Missing (1):

- `KeyChar (set)`: an assignment: NativeForms has no setter

Mapped (3): `.ctor(char)`, `Handled` (2), `KeyChar` (2)

#### `KeyPressEventHandler` (1)

mapped: → `System.EventHandler<KeyPressEventArgs>`

#### `Keys` (9)

mapped: → `Keys`

Mapped (194): every member; used: `Delete` (1), `End` (1), `Home` (1), `KeyCode` (1), `Left` (1), `Next` (1), `Prior` (1), `Right` (1)

#### `KeysConverter`

missing: no `KeysConverter` in NativeForms; missing ones: Application, input and system services (#769)

Missing (2): every member

#### `Label` (50)

mapped: → `Label`; missing ones: Remaining controls and types (#771)

Missing (5):

- `CalcImageRenderBounds(Image, Rectangle, ContentAlignment)`, `DrawImage(Graphics, Image, Rectangle, ContentAlignment)`, `ImeModeChanged`, `PreferredWidth`, `RenderTransparent`

Rewritten (2):

- `UseCompatibleTextRendering`: dropped: NativeForms has one text renderer; there is no GDI+ compatibility mode to choose.
- `ImeMode`: dropped: The platform's input method handles text entry; NativeForms has no per-control IME mode.

Mapped (23): `.ctor()` (23), `AutoEllipsis`, `AutoSizeChanged`, `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `BorderStyle`, `FlatStyle`, `Image`, `ImageAlign`, `ImageIndex`, `ImageKey`, `ImageList`, `KeyDown`, `KeyPress`, `KeyUp`, `LiveSetting`, `OnTextAlignChanged(EventArgs)`, `PreferredHeight`, `TabStop`, `TabStopChanged`, `TextAlign` (16), `TextAlignChanged`, `UseMnemonic`

#### `LabelEditEventArgs`

mapped: → `LabelEditEventArgs`; missing ones: Lists, trees and image lists (#765)

Missing (1):

- `.ctor(int)`: NativeForms' constructors take other arguments

Mapped (4): `.ctor(int, string)`, `CancelEdit`, `Item`, `Label`

#### `LabelEditEventHandler`

mapped: → `System.EventHandler<LabelEditEventArgs>`

#### `LayoutEventArgs` (1)

mapped: → `LayoutEventArgs`; missing ones: Control, form and layout members (#770)

Missing (1):

- `AffectedComponent`

Mapped (4): `.ctor(Control, string)`, `.ctor(IComponent, string)`, `AffectedControl`, `AffectedProperty`

#### `LayoutEventHandler`

mapped: → `System.EventHandler<LayoutEventArgs>`

#### `LayoutSettings`

missing: no `LayoutSettings` in NativeForms; missing ones: Control, form and layout members (#770)

Missing (2): every member

#### `LeftRightAlignment`

mapped: → `LeftRightAlignment`

Mapped (2): every member

#### `LinkArea`

mapped: → `LinkArea`

Mapped (7): every member

#### `LinkArea.LinkAreaConverter`

missing: no `LinkAreaConverter` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (1): every member

#### `LinkBehavior`

mapped: → `LinkBehavior`

Mapped (4): every member

#### `LinkClickedEventArgs`

mapped: → `LinkClickedEventArgs`; missing ones: Text editing (TextBoxBase, RichTextBox, MaskedTextBox, IME) (#766)

Missing (3):

- `LinkLength`, `LinkStart`
- `.ctor(string, int, int)`: NativeForms' constructors take other arguments

Mapped (2): `.ctor(string)`, `LinkText`

#### `LinkClickedEventHandler`

mapped: → `System.EventHandler<LinkClickedEventArgs>`

#### `LinkConverter`

missing: no `LinkConverter` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (1): every member

#### `LinkLabel`

mapped: → `LinkLabel`; missing ones: Remaining controls and types (#771)

Missing (2):

- `OverrideCursor`, `PointInLink(int, int)`

Rewritten (1):

- `UseCompatibleTextRendering`: dropped: NativeForms has one text renderer; there is no GDI+ compatibility mode to choose.

Mapped (15): `.ctor()`, `ActiveLinkColor`, `DisabledLinkColor`, `FlatStyle`, `LinkArea`, `LinkBehavior`, `LinkClicked`, `LinkColor`, `LinkVisited`, `Links`, `OnLinkClicked(LinkLabelLinkClickedEventArgs)`, `Padding`, `TabStop`, `TabStopChanged`, `VisitedLinkColor`

#### `LinkLabel.Link`

mapped: → `LinkLabel.Link`

Mapped (11): every member

#### `LinkLabel.LinkCollection`

mapped: → `LinkLabel.LinkCollection`; missing ones: Remaining controls and types (#771)

Missing (1):

- `.ctor(LinkLabel)`

Mapped (17): `Add(LinkLabel.Link)`, `Add(int, int)`, `Add(int, int, object)`, `Clear()`, `Contains(LinkLabel.Link)`, `ContainsKey(string)`, `Count`, `GetEnumerator()`, `IndexOf(LinkLabel.Link)`, `IndexOfKey(string)`, `IsReadOnly`, `LinksAdded`, `Remove(LinkLabel.Link)`, `RemoveAt(int)`, `RemoveByKey(string)`, `this[int]`, `this[string]`

#### `LinkLabelLinkClickedEventArgs`

mapped: → `LinkLabelLinkClickedEventArgs`

Mapped (4): every member

#### `LinkLabelLinkClickedEventHandler`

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

#### `ListBox`

mapped: → `ListBox`; missing ones: Lists, trees and image lists (#765)

Missing (17):

- `AddItemsCore(object[])`, `BeginUpdate()`, `CreateItemCollection()`, `CustomTabOffsets`, `DefaultItemHeight`, `EndUpdate()`, `FindString(string)`, `FindString(string, int)`, `FindStringExact(string)`, `FindStringExact(string, int)`, `NoMatches`, `PreferredHeight`, `Sort()`, `UseCustomTabOffsets`, `WmReflectCommand(ref Message)`
- `IndexFromPoint(Point)`: NativeForms has it with other parameters
- `TopIndex (set)`: an assignment: NativeForms has no setter

Mapped (37): `.ctor()`, `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `BorderStyle`, `ClearSelected()`, `Click`, `ColumnWidth`, `DrawItem`, `DrawMode`, `GetItemHeight(int)`, `GetItemRectangle(int)`, `GetSelected(int)`, `HorizontalExtent`, `HorizontalScrollbar`, `IndexFromPoint(int, int)`, `IntegralHeight`, `ItemHeight`, `Items`, `MeasureItem`, `MouseClick`, `MultiColumn`, `OnDrawItem(DrawItemEventArgs)`, `OnMeasureItem(MeasureItemEventArgs)`, `Padding`, `PaddingChanged`, `Paint`, `ScrollAlwaysVisible`, `SelectedIndexChanged`, `SelectedIndices`, `SelectedItem`, `SelectedItems`, `SelectionMode`, `SetSelected(int, bool)`, `Sorted`, `TextChanged`, `TopIndex`, `UseTabStops`

#### `ListBox.IntegerCollection`

missing: no `ListBox.IntegerCollection` in NativeForms; missing ones: Lists, trees and image lists (#765)

Missing (12): every member

#### `ListBox.ObjectCollection`

mapped: → `ComponentModel.ObservableList<object?>` (through `ListBox.Items`); missing ones: Lists, trees and image lists (#765)

Missing (2):

- `.ctor(ListBox, ListBox.ObjectCollection)`, `.ctor(ListBox, object[])`: NativeForms' constructors take other arguments

Mapped (15): `.ctor(ListBox)`, `Add(object)`, `AddRange(ListBox.ObjectCollection)`, `AddRange(params object[])`, `Clear()`, `Contains(object)`, `CopyTo(object[], int)`, `Count`, `GetEnumerator()`, `IndexOf(object)`, `Insert(int, object)`, `IsReadOnly`, `Remove(object)`, `RemoveAt(int)`, `this[int]`

#### `ListBox.SelectedIndexCollection`

mapped: → `System.Collections.Generic.IReadOnlyList<int>` (through `ListBox.SelectedIndices`); missing ones: Lists, trees and image lists (#765)

Missing (8):

- `.ctor(ListBox)`, `Add(int)`, `Clear()`, `Contains(int)`, `CopyTo(Array, int)`, `IndexOf(int)`, `IsReadOnly`, `Remove(int)`

Mapped (3): `Count`, `GetEnumerator()`, `this[int]`

#### `ListBox.SelectedObjectCollection`

mapped: → `System.Collections.Generic.IReadOnlyList<object?>` (through `ListBox.SelectedItems`); missing ones: Lists, trees and image lists (#765)

Missing (9):

- `.ctor(ListBox)`, `Add(object)`, `Clear()`, `Contains(object)`, `CopyTo(Array, int)`, `IndexOf(object)`, `IsReadOnly`, `Remove(object)`
- `this[int] (set)`: an assignment: NativeForms has no setter

Mapped (3): `Count`, `GetEnumerator()`, `this[int]`

#### `ListControl`

mapped: → `ListControl`; missing ones: Lists, trees and image lists (#765)

Missing (10):

- `AllowSelection`, `DataManager`, `FilterItemOnProperty(object)`, `FilterItemOnProperty(object, string)`, `OnSelectedIndexChanged(EventArgs)`, `RefreshItem(int)`, `RefreshItems()`, `SetItemCore(int, object)`, `SetItemsCore(IList)`
- `.ctor()`: NativeForms' constructors are protected

Rewritten (8):

- `OnDataSourceChanged(EventArgs)`: an override runs from the `DataSourceChanged` event
- `OnDisplayMemberChanged(EventArgs)`: an override runs from the `DisplayMemberChanged` event
- `OnFormatInfoChanged(EventArgs)`: an override runs from the `FormatInfoChanged` event
- `OnFormatStringChanged(EventArgs)`: an override runs from the `FormatStringChanged` event
- `OnFormat(ListControlConvertEventArgs)`: an override runs from the `Format` event
- `OnFormattingEnabledChanged(EventArgs)`: an override runs from the `FormattingEnabledChanged` event
- `OnSelectedValueChanged(EventArgs)`: an override runs from the `SelectedValueChanged` event
- `OnValueMemberChanged(EventArgs)`: an override runs from the `ValueMemberChanged` event

Mapped (17): `DataSource`, `DataSourceChanged`, `DisplayMember`, `DisplayMemberChanged`, `Format`, `FormatInfo`, `FormatInfoChanged`, `FormatString`, `FormatStringChanged`, `FormattingEnabled`, `FormattingEnabledChanged`, `GetItemText(object)`, `SelectedIndex`, `SelectedValue`, `SelectedValueChanged`, `ValueMember`, `ValueMemberChanged`

#### `ListControlConvertEventArgs`

mapped: → `ListControlConvertEventArgs`

Mapped (2): every member

#### `ListControlConvertEventHandler`

mapped: → `System.EventHandler<ListControlConvertEventArgs>`

#### `ListView`

mapped: → `ListView`; missing ones: Lists, trees and image lists (#765)

Missing (20):

- `AutoResizeColumn(int, ColumnHeaderAutoResizeStyle)`, `AutoResizeColumns(ColumnHeaderAutoResizeStyle)`, `BeginUpdate()`, `Clear()`, `EndUpdate()`, `FindNearestItem(SearchDirectionHint, Point)`, `FindNearestItem(SearchDirectionHint, int, int)`, `FocusedItem`, `GetItemRect(int)`, `GetItemRect(int, ItemBoundsPortion)`, `HitTest(Point)`, `HitTest(int, int)`, `InsertionMark`, `ListViewItemSorter`, `RealizeProperties()`, `RedrawItems(int, int, bool)`, `TopItem`, `UpdateExtendedStyles()`, `UseCompatibleStateImageBehavior`
- `ArrangeIcons(ListViewAlignment)`: NativeForms has it with other parameters

Rewritten (1):

- `OnRetrieveVirtualItem(RetrieveVirtualItemEventArgs)`: an override runs from the `RetrieveVirtualItem` event

Mapped (95): `.ctor()`, `Activation`, `AfterLabelEdit`, `Alignment`, `AllowColumnReorder`, `ArrangeIcons()`, `AutoArrange`, `BackgroundImageLayoutChanged`, `BackgroundImageTiled`, `BeforeLabelEdit`, `BorderStyle`, `CacheVirtualItems`, `CheckBoxes`, `CheckedIndices`, `CheckedItems`, `ColumnClick`, `ColumnReordered`, `ColumnWidthChanged`, `ColumnWidthChanging`, `Columns`, `DrawColumnHeader`, `DrawItem`, `DrawSubItem`, `EnsureVisible(int)`, `FindItemWithText(string)`, `FindItemWithText(string, bool, int)`, `FindItemWithText(string, bool, int, bool)`, `FullRowSelect`, `GetItemAt(int, int)`, `GridLines`, `GroupCollapsedStateChanged`, `GroupImageList`, `GroupTaskLinkClick`, `Groups`, `HeaderStyle`, `HideSelection`, `HotTracking`, `HoverSelection`, `ItemActivate`, `ItemCheck`, `ItemChecked`, `ItemDrag`, `ItemMouseHover`, `ItemSelectionChanged`, `Items`, `LabelEdit`, `LabelWrap`, `LargeImageList`, `MultiSelect`, `OnAfterLabelEdit(LabelEditEventArgs)`, `OnBeforeLabelEdit(LabelEditEventArgs)`, `OnCacheVirtualItems(CacheVirtualItemsEventArgs)`, `OnColumnClick(ColumnClickEventArgs)`, `OnColumnReordered(ColumnReorderedEventArgs)`, `OnColumnWidthChanged(ColumnWidthChangedEventArgs)`, `OnColumnWidthChanging(ColumnWidthChangingEventArgs)`, `OnDrawColumnHeader(DrawListViewColumnHeaderEventArgs)`, `OnDrawItem(DrawListViewItemEventArgs)`, `OnDrawSubItem(DrawListViewSubItemEventArgs)`, `OnGroupCollapsedStateChanged(ListViewGroupEventArgs)`, `OnGroupTaskLinkClick(ListViewGroupEventArgs)`, `OnItemActivate(EventArgs)`, `OnItemCheck(ItemCheckEventArgs)`, `OnItemChecked(ItemCheckedEventArgs)`, `OnItemDrag(ItemDragEventArgs)`, `OnItemMouseHover(ListViewItemMouseHoverEventArgs)`, `OnItemSelectionChanged(ListViewItemSelectionChangedEventArgs)`, `OnRightToLeftLayoutChanged(EventArgs)`, `OnSearchForVirtualItem(SearchForVirtualItemEventArgs)`, `OnSelectedIndexChanged(EventArgs)`, `OnVirtualItemsSelectionRangeChanged(ListViewVirtualItemsSelectionRangeChangedEventArgs)`, `OwnerDraw`, `Padding`, `PaddingChanged`, `Paint`, `RetrieveVirtualItem`, `RightToLeftLayout`, `RightToLeftLayoutChanged`, `Scrollable`, `SearchForVirtualItem`, `SelectedIndexChanged`, `SelectedIndices`, `SelectedItems`, `ShowGroups`, `ShowItemToolTips`, `SmallImageList`, `Sort()`, `Sorting`, `StateImageList`, `TextChanged`, `TileSize`, `View`, `VirtualItemsSelectionRangeChanged`, `VirtualListSize`, `VirtualMode`

#### `ListView.CheckedIndexCollection`

mapped: → `System.Collections.Generic.IReadOnlyList<int>` (through `ListView.CheckedIndices`); missing ones: Lists, trees and image lists (#765)

Missing (4):

- `.ctor(ListView)`, `Contains(int)`, `IndexOf(int)`, `IsReadOnly`

Mapped (3): `Count`, `GetEnumerator()`, `this[int]`

#### `ListView.CheckedListViewItemCollection`

mapped: → `System.Collections.Generic.IReadOnlyList<ListViewItem>` (through `ListView.CheckedItems`); missing ones: Lists, trees and image lists (#765)

Missing (7):

- `.ctor(ListView)`, `Contains(ListViewItem)`, `ContainsKey(string)`, `CopyTo(Array, int)`, `IndexOf(ListViewItem)`, `IndexOfKey(string)`, `IsReadOnly`

Mapped (4): `Count`, `GetEnumerator()`, `this[int]`, `this[string]`

#### `ListView.ColumnHeaderCollection`

mapped: → `ComponentModel.ObservableList<ColumnHeader>` (through `ListView.Columns`); missing ones: Lists, trees and image lists (#765)

Missing (15):

- `ContainsKey(string)`, `IndexOfKey(string)`, `RemoveByKey(string)`
- `Insert(int, string, int)`, `Insert(int, string, int, HorizontalAlignment)`, `Insert(int, string, string)`, `Insert(int, string, string, int)`, `Insert(int, string, string, int, HorizontalAlignment, int)`, `Insert(int, string, string, int, HorizontalAlignment, string)`: NativeForms has it with other parameters
- `Add(string, int)`, `Add(string, int, HorizontalAlignment)`, `Add(string, string)`, `Add(string, string, int)`, `Add(string, string, int, HorizontalAlignment, int)`, `Add(string, string, int, HorizontalAlignment, string)`: NativeForms has it with other parameters or not overridable

Mapped (16): `.ctor(ListView)`, `Add(ColumnHeader)`, `Add(string)`, `AddRange(params ColumnHeader[])`, `Clear()`, `Contains(ColumnHeader)`, `Count`, `GetEnumerator()`, `IndexOf(ColumnHeader)`, `Insert(int, ColumnHeader)`, `Insert(int, string)`, `IsReadOnly`, `Remove(ColumnHeader)`, `RemoveAt(int)`, `this[int]`, `this[string]`

#### `ListView.ListViewItemCollection`

mapped: → `ComponentModel.ObservableList<ListViewItem>` (through `ListView.Items`); missing ones: Lists, trees and image lists (#765)

Missing (12):

- `ContainsKey(string)`, `Find(string, bool)`, `IndexOfKey(string)`, `RemoveByKey(string)`
- `Insert(int, string, int)`, `Insert(int, string, string)`: NativeForms has it with other parameters
- `Add(string, int)`, `Add(string, string)`, `Add(string, string, int)`, `Add(string, string, string)`, `Insert(int, string, string, int)`, `Insert(int, string, string, string)`: NativeForms has it with other parameters or not overridable

Mapped (18): `.ctor(ListView)`, `Add(ListViewItem)`, `Add(string)`, `AddRange(ListView.ListViewItemCollection)`, `AddRange(params ListViewItem[])`, `Clear()`, `Contains(ListViewItem)`, `CopyTo(Array, int)`, `Count`, `GetEnumerator()`, `IndexOf(ListViewItem)`, `Insert(int, ListViewItem)`, `Insert(int, string)`, `IsReadOnly`, `Remove(ListViewItem)`, `RemoveAt(int)`, `this[int]`, `this[string]`

#### `ListView.SelectedIndexCollection`

mapped: → `System.Collections.Generic.IReadOnlyList<int>` (through `ListView.SelectedIndices`); missing ones: Lists, trees and image lists (#765)

Missing (8):

- `.ctor(ListView)`, `Add(int)`, `Clear()`, `Contains(int)`, `CopyTo(Array, int)`, `IndexOf(int)`, `IsReadOnly`, `Remove(int)`

Mapped (3): `Count`, `GetEnumerator()`, `this[int]`

#### `ListView.SelectedListViewItemCollection`

mapped: → `System.Collections.Generic.IReadOnlyList<ListViewItem>` (through `ListView.SelectedItems`); missing ones: Lists, trees and image lists (#765)

Missing (8):

- `.ctor(ListView)`, `Clear()`, `Contains(ListViewItem)`, `ContainsKey(string)`, `CopyTo(Array, int)`, `IndexOf(ListViewItem)`, `IndexOfKey(string)`, `IsReadOnly`

Mapped (4): `Count`, `GetEnumerator()`, `this[int]`, `this[string]`

#### `ListViewAlignment`

mapped: → `ListViewAlignment`

Mapped (4): every member

#### `ListViewGroup`

mapped: → `ListViewGroup`; missing ones: Lists, trees and image lists (#765)

Missing (7):

- `FooterAlignment`, `HeaderAlignment`, `Items`, `ListView`, `Name`
- `.ctor(string, HorizontalAlignment)`, `.ctor(string, string)`: NativeForms' constructors take other arguments

Mapped (10): `.ctor()`, `.ctor(string)`, `CollapsedState`, `Footer`, `Header`, `Subtitle`, `Tag`, `TaskLink`, `TitleImageIndex`, `TitleImageKey`

#### `ListViewGroupCollapsedState`

mapped: → `ListViewGroupCollapsedState`

Mapped (3): every member

#### `ListViewGroupCollection`

mapped: → `ComponentModel.ObservableList<ListViewGroup>` (through `ListView.Groups`); missing ones: Lists, trees and image lists (#765)

Missing (1):

- `Add(string, string)`: NativeForms has it with other parameters

Mapped (14): `Add(ListViewGroup)`, `AddRange(ListViewGroupCollection)`, `AddRange(params ListViewGroup[])`, `Clear()`, `Contains(ListViewGroup)`, `CopyTo(Array, int)`, `Count`, `GetEnumerator()`, `IndexOf(ListViewGroup)`, `Insert(int, ListViewGroup)`, `Remove(ListViewGroup)`, `RemoveAt(int)`, `this[int]`, `this[string]`

#### `ListViewGroupEventArgs`

mapped: → `ListViewGroupEventArgs`

Mapped (2): every member

#### `ListViewHitTestInfo`

missing: no `ListViewHitTestInfo` in NativeForms; missing ones: Lists, trees and image lists (#765)

Missing (4): every member

#### `ListViewHitTestLocations`

missing: no `ListViewHitTestLocations` in NativeForms; missing ones: Lists, trees and image lists (#765)

Missing (8): every member

#### `ListViewInsertionMark`

missing: no `ListViewInsertionMark` in NativeForms; missing ones: Lists, trees and image lists (#765)

Missing (5): every member

#### `ListViewItem`

mapped: → `ListViewItem`; missing ones: Lists, trees and image lists (#765)

Missing (20):

- `BackColor`, `Bounds`, `Clone()`, `Deserialize(SerializationInfo, StreamingContext)`, `EnsureVisible()`, `FindNearestItem(SearchDirectionHint)`, `Focused`, `Font`, `ForeColor`, `GetBounds(ItemBoundsPortion)`, `GetSubItemAt(int, int)`, `ImageList`, `IndentCount`, `Index`, `ListView`, `Name`, `Position`, `Remove()`, `Serialize(SerializationInfo, StreamingContext)`, `UseItemStyleForSubItems`

Mapped (34): `.ctor()`, `.ctor(ListViewGroup)`, `.ctor(ListViewItem.ListViewSubItem[], int)`, `.ctor(ListViewItem.ListViewSubItem[], int, ListViewGroup)`, `.ctor(ListViewItem.ListViewSubItem[], string)`, `.ctor(ListViewItem.ListViewSubItem[], string, ListViewGroup)`, `.ctor(SerializationInfo, StreamingContext)`, `.ctor(string)`, `.ctor(string, ListViewGroup)`, `.ctor(string, int)`, `.ctor(string, int, ListViewGroup)`, `.ctor(string, string)`, `.ctor(string, string, ListViewGroup)`, `.ctor(string[])`, `.ctor(string[], ListViewGroup)`, `.ctor(string[], int)`, `.ctor(string[], int, Color, Color, Font)`, `.ctor(string[], int, Color, Color, Font, ListViewGroup)`, `.ctor(string[], int, ListViewGroup)`, `.ctor(string[], string)`, `.ctor(string[], string, Color, Color, Font)`, `.ctor(string[], string, Color, Color, Font, ListViewGroup)`, `.ctor(string[], string, ListViewGroup)`, `BeginEdit()`, `Checked`, `Group`, `ImageIndex`, `ImageKey`, `Selected`, `StateImageIndex`, `SubItems`, `Tag`, `Text`, `ToolTipText`

#### `ListViewItem.ListViewSubItem`

missing: no `ListViewSubItem` in NativeForms; missing ones: Lists, trees and image lists (#765)

Missing (11): every member

#### `ListViewItem.ListViewSubItemCollection`

mapped: → `System.Collections.Generic.List<string>` (through `ListViewItem.SubItems`); missing ones: Lists, trees and image lists (#765)

Missing (5):

- `ContainsKey(string)`, `IndexOfKey(string)`, `RemoveByKey(string)`
- `Add(string, Color, Color, Font)`, `AddRange(string[], Color, Color, Font)`: NativeForms has it with other parameters

Mapped (16): `.ctor(ListViewItem)`, `Add(ListViewItem.ListViewSubItem)`, `Add(string)`, `AddRange(params ListViewItem.ListViewSubItem[])`, `AddRange(params string[])`, `Clear()`, `Contains(ListViewItem.ListViewSubItem)`, `Count`, `GetEnumerator()`, `IndexOf(ListViewItem.ListViewSubItem)`, `Insert(int, ListViewItem.ListViewSubItem)`, `IsReadOnly`, `Remove(ListViewItem.ListViewSubItem)`, `RemoveAt(int)`, `this[int]`, `this[string]`

#### `ListViewItemConverter`

missing: no `ListViewItemConverter` in NativeForms; missing ones: Lists, trees and image lists (#765)

Missing (1): every member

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

missing: no `ListViewItemStateImageIndexConverter` in NativeForms; missing ones: Lists, trees and image lists (#765)

Missing (1): every member

#### `ListViewItemStates`

mapped: → `ListViewItemStates`

Mapped (9): every member

#### `ListViewVirtualItemsSelectionRangeChangedEventArgs`

mapped: → `ListViewVirtualItemsSelectionRangeChangedEventArgs`

Mapped (4): every member

#### `ListViewVirtualItemsSelectionRangeChangedEventHandler`

mapped: → `System.EventHandler<ListViewVirtualItemsSelectionRangeChangedEventArgs>`

#### `MainMenu`

mapped: → `MenuStrip`; missing ones: Removed .NET Framework controls (Menu, DataGrid, StatusBar, ToolBar) (#762)

Missing (5):

- `CloneMenu()`, `GetForm()`, `OnCollapse(EventArgs)`
- `.ctor(IContainer)`, `.ctor(MenuItem[])`: NativeForms' constructors take other arguments

Mapped (3): `.ctor()`, `Collapse`, `RightToLeft`

#### `MaskFormat`

mapped: → `MaskFormat`

Mapped (4): every member

#### `MaskInputRejectedEventArgs`

mapped: → `MaskInputRejectedEventArgs`

Mapped (3): every member

#### `MaskInputRejectedEventHandler`

mapped: → `System.EventHandler<MaskInputRejectedEventArgs>`

#### `MaskedTextBox` (3)

mapped: → `MaskedTextBox`; missing ones: Text editing (TextBoxBase, RichTextBox, MaskedTextBox, IME) (#766)

Missing (4):

- `FormatProvider`, `GetFirstCharIndexFromLine(int)`, `GetFirstCharIndexOfCurrentLine()`, `MaskedTextProvider`

Rewritten (3):

- `OnIsOverwriteModeChanged(EventArgs)`: an override runs from the `IsOverwriteModeChanged` event
- `OnMaskChanged(EventArgs)`: an override runs from the `MaskChanged` event
- `OnTextAlignChanged(EventArgs)`: an override runs from the `TextAlignChanged` event

Mapped (40): `.ctor()` (1), `.ctor(MaskedTextProvider)`, `.ctor(string)`, `AcceptsTab`, `AcceptsTabChanged`, `AllowPromptAsInput`, `AsciiOnly`, `BeepOnError`, `CanUndo`, `ClearUndo()`, `Culture`, `CutCopyMaskFormat`, `HidePromptOnLeave`, `InsertKeyMode`, `IsOverwriteMode`, `IsOverwriteModeChanged`, `Lines`, `Mask` (3), `MaskChanged`, `MaskCompleted`, `MaskFull`, `MaskInputRejected`, `MultilineChanged`, `PasswordChar`, `PromptChar` (1), `ReadOnly`, `RejectInputOnFirstFailure`, `ResetOnPrompt`, `ResetOnSpace`, `ScrollToCaret()`, `SkipLiterals`, `TextAlign` (1), `TextAlignChanged`, `TextMaskFormat`, `TypeValidationCompleted`, `Undo()`, `UseSystemPasswordChar`, `ValidateText()`, `ValidatingType` (2), `WordWrap`

#### `MdiClient`

mapped: → `MdiClient`

Mapped (3): every member

#### `MdiClient.ControlCollection`

missing: no `MdiClient.ControlCollection` in NativeForms; missing ones: Control, form and layout members (#770)

Missing (1): every member

#### `MdiLayout`

mapped: → `MdiLayout`

Mapped (4): every member

#### `MeasureItemEventArgs`

mapped: → `MeasureItemEventArgs`; missing ones: Lists, trees and image lists (#765)

Missing (2):

- `.ctor(Graphics, int)`, `.ctor(Graphics, int, int)`

Mapped (4): `Graphics`, `Index`, `ItemHeight`, `ItemWidth`

#### `MeasureItemEventHandler`

mapped: → `System.EventHandler<MeasureItemEventArgs>`

#### `Menu`

missing: no `Menu` in NativeForms; missing ones: Removed .NET Framework controls (Menu, DataGrid, StatusBar, ToolBar) (#762)

Missing (15):

- `.ctor(MenuItem[])`, `CloneMenu(Menu)`, `CreateMenuHandle()`, `FindHandle`, `FindMenuItem(int, nint)`, `FindMergePosition(int)`, `FindShortcut`, `GetContextMenu()`, `GetMainMenu()`, `IsParent`, `MdiListItem`, `MergeMenu(Menu)`
- `Handle`: NativeForms has it only on `MenuStrip`
- `Name`: NativeForms has it only on `MenuStrip`, `ToolStripMenuItem`
- `ProcessCmdKey(ref Message, Keys)`: NativeForms has no message-based key preprocessing; handle KeyDown (with KeyPreview on the form).

Rewritten (1):

- `MenuItems`: with `Add` or `AddRange` on a main menu, context menu or menu item: the `Items` or `DropDownItems` of its tool strip successor (#468)

Mapped (1): `Tag`

#### `Menu.MenuItemCollection`

missing: no `MenuItemCollection` in NativeForms; missing ones: Removed .NET Framework controls (Menu, DataGrid, StatusBar, ToolBar) (#762)

Missing (17):

- `.ctor(Menu)`, `Add(string, MenuItem[])`, `Clear()`, `Contains(MenuItem)`, `ContainsKey(string)`, `CopyTo(Array, int)`, `Count`, `Find(string, bool)`, `GetEnumerator()`, `IndexOf(MenuItem)`, `IndexOfKey(string)`, `IsReadOnly`, `Remove(MenuItem)`, `RemoveAt(int)`, `RemoveByKey(string)`, `this[int]`, `this[string]`

Rewritten (5):

- `AddRange(MenuItem[])`: `AddRange` on the tool strip successor's items (#468)
- `Add(string, EventHandler)`: `Add` of a new `ToolStripMenuItem` with the handler (#468)
- `Add(string)`: `Add` of a new `ToolStripMenuItem`, or of a `ToolStripSeparator` for "-" (#468)
- `Add(MenuItem)`: `Add` on the tool strip successor's items (#468)
- `Add(int, MenuItem)`: `Insert` on the tool strip successor's items (#468)

#### `MenuGlyph`

missing: no `MenuGlyph` in NativeForms; missing ones: Removed .NET Framework controls (Menu, DataGrid, StatusBar, ToolBar) (#762)

Missing (5): every member

#### `MenuItem`

mapped: → `ToolStripMenuItem`; missing ones: Removed .NET Framework controls (Menu, DataGrid, StatusBar, ToolBar) (#762)

Missing (23):

- `BarBreak`, `Break`, `CloneMenu()`, `CloneMenu(MenuItem)`, `MenuID`, `MergeMenu()`, `MergeMenu(MenuItem)`, `Mnemonic`, `OnDrawItem(DrawItemEventArgs)`, `OnInitMenuPopup(EventArgs)`, `OnMeasureItem(MeasureItemEventArgs)`, `OnPopup(EventArgs)`, `OnSelect(EventArgs)`, `Parent`, `PerformSelect()`
- `DefaultItem`: unsupported in the mapping: Menu items have no font of their own yet (ToolStripItem.Font, #552), so the default item is not shown in bold.
- `Select`: unsupported in the mapping: Menu items raise no event when the pointer or the keyboard highlights them.
- `MergeType`: unsupported in the mapping: Menu merging waits on ToolStripItem.MergeAction (#552).
- `MergeOrder`: unsupported in the mapping: Menu merging waits on ToolStripItem.MergeIndex (#552).
- `DrawItem`, `OwnerDraw`: unsupported in the mapping: The menu draws its items in the theme; there is no owner draw.
- `MeasureItem`: unsupported in the mapping: The menu measures its items itself; there is no owner draw.
- `MdiList`: unsupported in the mapping: Waits on MDI and MenuStrip.MdiWindowListItem (#550).

Rewritten (2):

- `Index`: translated
- `RadioCheck`: translated: The item shows a bullet in a CheckedGroup. In InitializeComponent each run of radio items between separators is a group of its own; checking one unchecks the others, which WinForms left to the handler.

Mapped (16): `.ctor()`, `.ctor(MenuMerge, int, Shortcut, string, EventHandler, EventHandler, EventHandler, MenuItem[])`, `.ctor(string)`, `.ctor(string, EventHandler)`, `.ctor(string, EventHandler, Shortcut)`, `.ctor(string, MenuItem[])`, `Checked`, `Click`, `Enabled`, `OnClick(EventArgs)`, `PerformClick()`, `Popup`, `Shortcut`, `ShowShortcut`, `Text`, `Visible`

#### `MenuMerge`

missing: no `MenuMerge` in NativeForms; missing ones: Removed .NET Framework controls (Menu, DataGrid, StatusBar, ToolBar) (#762)

Missing (4): every member

#### `MenuStrip`

mapped: → `MenuStrip`

Mapped (10): every member

#### `MergeAction`

mapped: → `MergeAction`

Mapped (5): every member

#### `Message` (1)

mapped: → `Message`; missing ones: Application, input and system services (#769)

Missing (1):

- `GetLParam(Type)`

Mapped (9): `Create(nint, int, nint, nint)`, `Equals(Message)`, `HWnd`, `LParam`, `Msg` (1), `Result`, `WParam`, `op_Equality(Message, Message)`, `op_Inequality(Message, Message)`

#### `MessageBox` (2)

mapped: → `MessageBox`; missing ones: Application, input and system services (#769)

Missing (7):

- `Show(IWin32Window, string, string, MessageBoxButtons, MessageBoxIcon, MessageBoxDefaultButton, MessageBoxOptions, string)`, `Show(IWin32Window, string, string, MessageBoxButtons, MessageBoxIcon, MessageBoxDefaultButton, MessageBoxOptions, string, HelpNavigator)`, `Show(IWin32Window, string, string, MessageBoxButtons, MessageBoxIcon, MessageBoxDefaultButton, MessageBoxOptions, string, HelpNavigator, object)`, `Show(IWin32Window, string, string, MessageBoxButtons, MessageBoxIcon, MessageBoxDefaultButton, MessageBoxOptions, string, string)`, `Show(string, string, MessageBoxButtons, MessageBoxIcon, MessageBoxDefaultButton, MessageBoxOptions, string, HelpNavigator)`, `Show(string, string, MessageBoxButtons, MessageBoxIcon, MessageBoxDefaultButton, MessageBoxOptions, string, HelpNavigator, object)`, `Show(string, string, MessageBoxButtons, MessageBoxIcon, MessageBoxDefaultButton, MessageBoxOptions, string, string)`: NativeForms has it with other parameters

Mapped (14): `Show(IWin32Window, string)`, `Show(IWin32Window, string, string)`, `Show(IWin32Window, string, string, MessageBoxButtons)`, `Show(IWin32Window, string, string, MessageBoxButtons, MessageBoxIcon)`, `Show(IWin32Window, string, string, MessageBoxButtons, MessageBoxIcon, MessageBoxDefaultButton)`, `Show(IWin32Window, string, string, MessageBoxButtons, MessageBoxIcon, MessageBoxDefaultButton, MessageBoxOptions)`, `Show(string)` (1), `Show(string, string)` (1), `Show(string, string, MessageBoxButtons)`, `Show(string, string, MessageBoxButtons, MessageBoxIcon)`, `Show(string, string, MessageBoxButtons, MessageBoxIcon, MessageBoxDefaultButton)`, `Show(string, string, MessageBoxButtons, MessageBoxIcon, MessageBoxDefaultButton, MessageBoxOptions)`, `Show(string, string, MessageBoxButtons, MessageBoxIcon, MessageBoxDefaultButton, MessageBoxOptions, bool)`, `Show(string, string, MessageBoxButtons, MessageBoxIcon, MessageBoxDefaultButton, MessageBoxOptions, string)`

#### `MessageBoxButtons`

mapped: → `MessageBoxButtons`; missing ones: Application, input and system services (#769)

Missing (1):

- `CancelTryContinue`

Mapped (6): `AbortRetryIgnore`, `OK`, `OKCancel`, `RetryCancel`, `YesNo`, `YesNoCancel`

#### `MessageBoxDefaultButton`

mapped: → `MessageBoxDefaultButton`

Mapped (4): every member

#### `MessageBoxIcon`

mapped: → `MessageBoxIcon`; missing ones: Application, input and system services (#769)

Missing (4):

- `Asterisk`, `Exclamation`, `Hand`, `Stop`

Mapped (5): `Error`, `Information`, `None`, `Question`, `Warning`

#### `MessageBoxOptions`

mapped: → `MessageBoxOptions`

Mapped (4): every member

#### `MethodInvoker`

mapped: → `System.Action`

#### `MonthCalendar`

mapped: → `MonthCalendar`; missing ones: Remaining controls and types (#771)

Missing (7):

- `GetDisplayRange(bool)`, `HitTest(Point)`, `HitTest(int, int)`, `ImeModeChanged`, `SetCalendarDimensions(int, int)`, `SingleMonthSize`, `TodayDateSet`

Rewritten (2):

- `ImeMode`: dropped: The platform's input method handles text entry; NativeForms has no per-control IME mode.
- `SetDate(DateTime)`: translated

Mapped (49): `.ctor()`, `AddAnnuallyBoldedDate(DateTime)`, `AddBoldedDate(DateTime)`, `AddMonthlyBoldedDate(DateTime)`, `AnnuallyBoldedDates`, `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `BoldedDates`, `CalendarDimensions`, `Click`, `DateChanged`, `DateSelected`, `DoubleClick`, `FirstDayOfWeek`, `MaxDate`, `MaxSelectionCount`, `MinDate`, `MonthlyBoldedDates`, `MouseClick`, `MouseDoubleClick`, `OnDateChanged(DateRangeEventArgs)`, `OnDateSelected(DateRangeEventArgs)`, `OnRightToLeftLayoutChanged(EventArgs)`, `Padding`, `PaddingChanged`, `Paint`, `RemoveAllAnnuallyBoldedDates()`, `RemoveAllBoldedDates()`, `RemoveAllMonthlyBoldedDates()`, `RemoveAnnuallyBoldedDate(DateTime)`, `RemoveBoldedDate(DateTime)`, `RemoveMonthlyBoldedDate(DateTime)`, `RightToLeftLayout`, `RightToLeftLayoutChanged`, `ScrollChange`, `SelectionEnd`, `SelectionRange`, `SelectionStart`, `SetSelectionRange(DateTime, DateTime)`, `ShowToday`, `ShowTodayCircle`, `ShowWeekNumbers`, `Size`, `TextChanged`, `TitleBackColor`, `TitleForeColor`, `TodayDate`, `TrailingForeColor`, `UpdateBoldedDates()`

#### `MonthCalendar.HitArea`

missing: no `MonthCalendar.HitArea` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (13): every member

#### `MonthCalendar.HitTestInfo`

missing: no `MonthCalendar.HitTestInfo` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (3): every member

#### `MouseButtons`

mapped: → `MouseButtons`

Mapped (6): every member

#### `MouseEventArgs`

mapped: → `MouseEventArgs`

Mapped (7): every member

#### `MouseEventHandler`

mapped: → `System.EventHandler<MouseEventArgs>`

#### `NativeWindow`

out of scope: Win32 window subclassing; a NativeForms control has no window procedure of its own to replace

Out of scope (13):

- `.ctor()`, `AssignHandle(nint)`, `CreateHandle(CreateParams)`, `DefWndProc(ref Message)`, `DestroyHandle()`, `FromHandle(nint)`, `Handle`, `OnHandleChange()`, `OnThreadException(Exception)`, `ReleaseHandle()`, `WmDpiChangedAfterParent(ref Message)`, `WmDpiChangedBeforeParent(ref Message)`, `WndProc(ref Message)`: Win32 window subclassing; a NativeForms control has no window procedure of its own to replace

#### `NavigateEventArgs`

missing: no `NavigateEventArgs` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (2): every member

#### `NavigateEventHandler`

missing: no `System.EventHandler<NavigateEventArgs>` in NativeForms; missing ones: Remaining controls and types (#771)

#### `NodeLabelEditEventArgs`

mapped: → `NodeLabelEditEventArgs`; missing ones: Lists, trees and image lists (#765)

Missing (1):

- `.ctor(TreeNode)`: NativeForms' constructors take other arguments

Mapped (4): `.ctor(TreeNode, string)`, `CancelEdit`, `Label`, `Node`

#### `NodeLabelEditEventHandler`

mapped: → `System.EventHandler<NodeLabelEditEventArgs>`

#### `NotifyIcon`

mapped: → `NotifyIcon`

Rewritten (3):

- `.ctor(IContainer)`: in `InitializeComponent`: created, then added to the form's component container
- `MouseClick`, `MouseDoubleClick`: translated: Raised for the primary button only; the position is 0, 0, as in WinForms.

Mapped (19): `.ctor()`, `BalloonTipClicked`, `BalloonTipClosed`, `BalloonTipIcon`, `BalloonTipShown`, `BalloonTipText`, `BalloonTipTitle`, `Click`, `ContextMenuStrip`, `DoubleClick`, `Icon`, `MouseDown`, `MouseMove`, `MouseUp`, `ShowBalloonTip(int)`, `ShowBalloonTip(int, string, string, ToolTipIcon)`, `Tag`, `Text`, `Visible`

#### `NumericUpDown`

mapped: → `NumericUpDown`; missing ones: Remaining controls and types (#771)

Missing (3):

- `BeginInit()`, `EndInit()`, `ParseEditText()`

Mapped (14): `.ctor()`, `Accelerations`, `DecimalPlaces`, `Hexadecimal`, `Increment`, `Maximum`, `Minimum`, `OnValueChanged(EventArgs)`, `Padding`, `PaddingChanged`, `TextChanged`, `ThousandsSeparator`, `Value`, `ValueChanged`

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

#### `OpenFileDialog`

mapped: → `OpenFileDialog`; missing ones: Application, input and system services (#769)

Missing (3):

- `OpenFile()`, `SafeFileName`, `SafeFileNames`

Mapped (6): `.ctor()`, `Multiselect`, `ReadOnlyChecked`, `SelectReadOnly`, `ShowPreview`, `ShowReadOnly`

#### `Orientation`

mapped: → `Orientation`

Mapped (2): every member

#### `OwnerDrawPropertyBag`

missing: no `OwnerDrawPropertyBag` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (5):

- `BackColor`, `Copy(OwnerDrawPropertyBag)`, `Font`, `ForeColor`, `IsEmpty()`

Out of scope (1):

- `.ctor(SerializationInfo, StreamingContext)`: binary serialization, obsolete in .NET (SYSLIB0051)

#### `Padding`

mapped: → `Padding`; missing ones: Control, form and layout members (#770)

Missing (7):

- `Add(Padding, Padding)`, `Empty`, `Size`, `Subtract(Padding, Padding)`, `op_Addition(Padding, Padding)`, `op_Subtraction(Padding, Padding)`
- `All (set)`: an assignment: NativeForms has no setter

Mapped (12): `.ctor(int)`, `.ctor(int, int, int, int)`, `All`, `Bottom`, `Equals(Padding)`, `Horizontal`, `Left`, `Right`, `Top`, `Vertical`, `op_Equality(Padding, Padding)`, `op_Inequality(Padding, Padding)`

#### `PaddingConverter`

missing: no `PaddingConverter` in NativeForms; missing ones: Control, form and layout members (#770)

Missing (1): every member

#### `PageSetupDialog`

mapped: → `PageSetupDialog`

Mapped (12): every member

#### `PaintEventArgs` (3)

mapped: → `PaintEventArgs`; missing ones: Control, form and layout members (#770)

Missing (2):

- `Dispose()`, `Dispose(bool)`

Mapped (3): `.ctor(Graphics, Rectangle)`, `ClipRectangle`, `Graphics` (6)

#### `PaintEventHandler` (1)

mapped: → `System.EventHandler<PaintEventArgs>`

#### `Panel` (2)

mapped: → `Panel`

Mapped (9): every member; used: `.ctor()` (1)

#### `PictureBox`

mapped: → `PictureBox`; missing ones: Remaining controls and types (#771)

Missing (1):

- `ImeModeChanged`

Rewritten (1):

- `ImeMode`: dropped: The platform's input method handles text entry; NativeForms has no per-control IME mode.

Mapped (34): `.ctor()`, `BorderStyle`, `CancelAsync()`, `CausesValidation`, `CausesValidationChanged`, `Enter`, `ErrorImage`, `FontChanged`, `ForeColorChanged`, `Image`, `ImageLocation`, `InitialImage`, `KeyDown`, `KeyPress`, `KeyUp`, `Leave`, `Load()`, `Load(string)`, `LoadAsync()`, `LoadAsync(string)`, `LoadCompleted`, `LoadProgressChanged`, `OnLoadCompleted(AsyncCompletedEventArgs)`, `OnLoadProgressChanged(ProgressChangedEventArgs)`, `OnSizeModeChanged(EventArgs)`, `RightToLeftChanged`, `SizeMode`, `SizeModeChanged`, `TabIndex`, `TabIndexChanged`, `TabStop`, `TabStopChanged`, `TextChanged`, `WaitOnLoad`

#### `PictureBoxSizeMode`

mapped: → `PictureBoxSizeMode`

Mapped (5): every member

#### `PopupEventArgs`

mapped: → `PopupEventArgs`; missing ones: Remaining controls and types (#771)

Missing (3):

- `.ctor(IWin32Window, Control, bool, Size)`, `AssociatedWindow`, `IsBalloon`

Mapped (2): `AssociatedControl`, `ToolTipSize`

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

#### `PreviewKeyDownEventArgs`

mapped: → `PreviewKeyDownEventArgs`; missing ones: Application, input and system services (#769)

Missing (1):

- `KeyValue`

Mapped (8): `.ctor(Keys)`, `Alt`, `Control`, `IsInputKey`, `KeyCode`, `KeyData`, `Modifiers`, `Shift`

#### `PreviewKeyDownEventHandler`

mapped: → `System.EventHandler<PreviewKeyDownEventArgs>`

#### `PrintControllerWithStatusDialog`

missing: no `PrintControllerWithStatusDialog` in NativeForms; missing ones: Printing (#767)

Missing (2): every member

#### `PrintDialog`

mapped: → `PrintDialog`

Mapped (11): every member

#### `PrintPreviewControl`

mapped: → `PrintPreviewControl`

Rewritten (1):

- `UseAntiAlias`: dropped: The preview always draws pages anti-aliased, as every backend draws text and curves; there is no aliased mode to choose.

Mapped (12): `.ctor()`, `AutoZoom`, `Columns`, `Document`, `InvalidatePreview()`, `OnStartPageChanged(EventArgs)`, `Rows`, `StartPage`, `StartPageChanged`, `TabStop`, `TextChanged`, `Zoom`

#### `PrintPreviewDialog`

mapped: → `PrintPreviewDialog`; missing ones: Printing (#767)

Missing (1):

- `ImeModeChanged`

Rewritten (3):

- `ImeMode`: dropped: The platform's input method handles text entry; NativeForms has no per-control IME mode.
- `UseAntiAlias`: dropped: The preview always draws pages anti-aliased, as every backend draws text and curves; there is no aliased mode to choose.
- `AutoScale`: translated: The .NET 1.x scaling switch: false turns scaling off (AutoScaleMode.None).

Mapped (62): `.ctor()`, `AcceptButton`, `AccessibleDescription`, `AccessibleName`, `AccessibleRole`, `AutoScrollMargin`, `AutoScrollMinSize`, `AutoSizeChanged`, `AutoValidateChanged`, `BackColorChanged`, `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `CancelButton`, `CausesValidation`, `CausesValidationChanged`, `ContextMenuStripChanged`, `ControlBox`, `CursorChanged`, `DataBindings`, `DockChanged`, `DockPadding`, `Document`, `Enabled`, `EnabledChanged`, `FontChanged`, `ForeColorChanged`, `FormBorderStyle`, `HelpButton`, `Icon`, `IsMdiContainer`, `KeyPreview`, `Location`, `LocationChanged`, `Margin`, `MarginChanged`, `MaximizeBox`, `MaximumSize`, `MaximumSizeChanged`, `MinimizeBox`, `MinimumSize`, `MinimumSizeChanged`, `Opacity`, `Padding`, `PaddingChanged`, `PrintPreviewControl`, `RightToLeftChanged`, `RightToLeftLayoutChanged`, `ShowInTaskbar`, `Size`, `SizeChanged`, `SizeGripStyle`, `StartPosition`, `TabStop`, `TabStopChanged`, `Tag`, `TextChanged`, `TopMost`, `TransparencyKey`, `UseWaitCursor`, `Visible`, `VisibleChanged`, `WindowState`

#### `ProfessionalColorTable`

missing: no `ProfessionalColorTable` in NativeForms; missing ones: ToolStrip, menus and their renderers (#761)

Missing (59): every member

#### `ProfessionalColors`

missing: no `ProfessionalColors` in NativeForms; missing ones: ToolStrip, menus and their renderers (#761)

Missing (57): every member

#### `ProgressBar`

mapped: → `ProgressBar`; missing ones: Remaining controls and types (#771)

Missing (2):

- `ImeModeChanged`, `Increment(int)`

Rewritten (1):

- `ImeMode`: dropped: The platform's input method handles text entry; NativeForms has no per-control IME mode.

Mapped (29): `.ctor()`, `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `CausesValidation`, `CausesValidationChanged`, `DoubleClick`, `Enter`, `FontChanged`, `KeyDown`, `KeyPress`, `KeyUp`, `Leave`, `MarqueeAnimationSpeed`, `Maximum`, `Minimum`, `MouseDoubleClick`, `OnRightToLeftLayoutChanged(EventArgs)`, `Padding`, `PaddingChanged`, `Paint`, `PerformStep()`, `RightToLeftLayout`, `RightToLeftLayoutChanged`, `Step`, `Style`, `TabStop`, `TabStopChanged`, `TextChanged`, `Value`

#### `ProgressBarRenderer`

missing: no `ProgressBarRenderer` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (7): every member

#### `ProgressBarStyle`

mapped: → `ProgressBarStyle`

Mapped (3): every member

#### `PropertyGrid`

mapped: → `PropertyGrid`; missing ones: Remaining controls and types (#771)

Missing (20):

- `BrowsableAttributes`, `CanShowCommands`, `ContextMenuDefaultLocation`, `CreatePropertyTab(Type)`, `DefaultTabType`, `DrawFlatToolbar`, `OnComComponentNameChanged(ComponentRenameEventArgs)`, `OnNotifyPropertyValueUIItemsChanged(object, EventArgs)`, `OnPropertyTabChanged(PropertyTabChangedEventArgs)`, `OnSelectedGridItemChanged(SelectedGridItemChangedEventArgs)`, `PropertyTabs`, `RefreshTabs(PropertyTabScope)`, `ResetSelectedProperty()`, `SelectedGridItem`, `SelectedTab`, `ShowEventsButton(bool)`, `ShowPropertyPageImage`, `SortByCategoryImage`, `SortByPropertyImage`, `ToolStripRenderer`

Rewritten (2):

- `PropertyTabChanged`: dropped: A NativeForms grid has the one Properties tab, so no tab change can happen; WinForms adds other tabs only through PropertyTabs, which does not carry over.
- `UseCompatibleTextRendering`: dropped: NativeForms has one text renderer; there is no GDI+ compatibility mode to choose.

Mapped (52): `.ctor()`, `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `CanShowVisualStyleGlyphs`, `CategoryForeColor`, `CategorySplitterColor`, `CollapseAllGridItems()`, `CommandsActiveLinkColor`, `CommandsBackColor`, `CommandsBorderColor`, `CommandsDisabledLinkColor`, `CommandsForeColor`, `CommandsLinkColor`, `CommandsVisible`, `CommandsVisibleIfAvailable`, `Controls`, `DisabledItemForeColor`, `ExpandAllGridItems()`, `ForeColorChanged`, `HelpBackColor`, `HelpBorderColor`, `HelpForeColor`, `HelpVisible`, `KeyDown`, `KeyPress`, `KeyUp`, `LargeButtons`, `LineColor`, `MouseDown`, `MouseEnter`, `MouseLeave`, `MouseMove`, `MouseUp`, `OnPropertySortChanged(EventArgs)`, `OnPropertyValueChanged(PropertyValueChangedEventArgs)`, `OnSelectedObjectsChanged(EventArgs)`, `Padding`, `PaddingChanged`, `PropertySort`, `PropertySortChanged`, `PropertyValueChanged`, `SelectedGridItemChanged`, `SelectedItemWithFocusBackColor`, `SelectedItemWithFocusForeColor`, `SelectedObject`, `SelectedObjects`, `SelectedObjectsChanged`, `TextChanged`, `ToolbarVisible`, `ViewBackColor`, `ViewBorderColor`, `ViewForeColor`

#### `PropertyGrid.PropertyTabCollection`

missing: no `PropertyGrid.PropertyTabCollection` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (7): every member

#### `PropertyManager`

mapped: → `PropertyManager`; missing ones: Data binding (#716)

Missing (1):

- `.ctor()`

#### `PropertySort`

mapped: → `PropertySort`

Mapped (4): every member

#### `PropertyTabChangedEventArgs`

mapped: → `System.EventArgs`; missing ones: Remaining controls and types (#771)

Missing (3):

- `NewTab`, `OldTab`
- `.ctor(PropertyTab, PropertyTab)`: NativeForms' constructors take other arguments

#### `PropertyTabChangedEventHandler`

mapped: → `System.EventHandler<System.EventArgs>`

#### `PropertyValueChangedEventArgs`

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

#### `QueryAccessibilityHelpEventHandler`

mapped: → `System.EventHandler<QueryAccessibilityHelpEventArgs>`

#### `QueryContinueDragEventArgs`

mapped: → `QueryContinueDragEventArgs`

Mapped (4): every member

#### `QueryContinueDragEventHandler`

mapped: → `System.EventHandler<QueryContinueDragEventArgs>`

#### `QuestionEventArgs`

mapped: → `QuestionEventArgs`

Mapped (3): every member

#### `QuestionEventHandler`

mapped: → `System.EventHandler<QuestionEventArgs>`

#### `RadioButton`

mapped: → `RadioButton`

Mapped (12): every member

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

Mapped (3): every member

#### `RetrieveVirtualItemEventHandler`

mapped: → `System.EventHandler<RetrieveVirtualItemEventArgs>`

#### `RichTextBox`

mapped: → `RichTextBox`; missing ones: Text editing (TextBoxBase, RichTextBox, MaskedTextBox, IME) (#766)

Missing (32):

- `CanPaste(DataFormats.Format)`, `CanRedo`, `CreateRichEditOleCallback()`, `DrawToBitmap(Bitmap, Rectangle)`, `Find(char[])`, `Find(char[], int)`, `Find(char[], int, int)`, `Find(string)`, `Find(string, RichTextBoxFinds)`, `Find(string, int, RichTextBoxFinds)`, `Find(string, int, int, RichTextBoxFinds)`, `LanguageOption`, `LoadFile(Stream, RichTextBoxStreamType)`, `LoadFile(string)`, `LoadFile(string, RichTextBoxStreamType)`, `OnImeChange(EventArgs)`, `Redo()`, `RedoActionName`, `RichTextShortcutsEnabled`, `SaveFile(Stream, RichTextBoxStreamType)`, `SaveFile(string)`, `SaveFile(string, RichTextBoxStreamType)`, `SelectedRtf`, `SelectionBackColor`, `SelectionCharOffset`, `SelectionFont`, `SelectionHangingIndent`, `SelectionIndent`, `SelectionRightIndent`, `SelectionTabs`, `SelectionType`, `UndoActionName`

Rewritten (1):

- `ImeChange`: dropped: Raised only by Rich Edit 1.0 for an IME change; the Rich Edit control NativeForms hosts never sends it, so a handler would never run.

Mapped (35): `.ctor()`, `AutoWordSelection`, `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `BulletIndent`, `ContentsResized`, `DetectUrls`, `DragDrop`, `DragEnter`, `DragLeave`, `DragOver`, `EnableAutoDragDrop`, `GiveFeedback`, `HScroll`, `LinkClicked`, `OnContentsResized(ContentsResizedEventArgs)`, `OnHScroll(EventArgs)`, `OnLinkClicked(LinkClickedEventArgs)`, `OnProtected(EventArgs)`, `OnSelectionChanged(EventArgs)`, `OnVScroll(EventArgs)`, `Paste(DataFormats.Format)`, `Protected`, `QueryContinueDrag`, `RightMargin`, `Rtf`, `ScrollBars`, `SelectionAlignment`, `SelectionBullet`, `SelectionChanged`, `SelectionColor`, `SelectionProtected`, `ShowSelectionMargin`, `VScroll`, `ZoomFactor`

#### `RichTextBoxFinds`

missing: no `RichTextBoxFinds` in NativeForms; missing ones: Text editing (TextBoxBase, RichTextBox, MaskedTextBox, IME) (#766)

Missing (5): every member

#### `RichTextBoxLanguageOptions`

missing: no `RichTextBoxLanguageOptions` in NativeForms; missing ones: Text editing (TextBoxBase, RichTextBox, MaskedTextBox, IME) (#766)

Missing (7): every member

#### `RichTextBoxScrollBars`

mapped: → `RichTextBoxScrollBars`

Mapped (7): every member

#### `RichTextBoxSelectionAttribute`

missing: no `RichTextBoxSelectionAttribute` in NativeForms; missing ones: Text editing (TextBoxBase, RichTextBox, MaskedTextBox, IME) (#766)

Missing (3): every member

#### `RichTextBoxSelectionTypes`

missing: no `RichTextBoxSelectionTypes` in NativeForms; missing ones: Text editing (TextBoxBase, RichTextBox, MaskedTextBox, IME) (#766)

Missing (5): every member

#### `RichTextBoxStreamType`

missing: no `RichTextBoxStreamType` in NativeForms; missing ones: Text editing (TextBoxBase, RichTextBox, MaskedTextBox, IME) (#766)

Missing (5): every member

#### `RichTextBoxWordPunctuations`

missing: no `RichTextBoxWordPunctuations` in NativeForms; missing ones: Text editing (TextBoxBase, RichTextBox, MaskedTextBox, IME) (#766)

Missing (4): every member

#### `RightToLeft`

mapped: → `RightToLeft`

Mapped (3): every member

#### `RowStyle` (4)

mapped: → `RowStyle`

Mapped (4): every member; used: `.ctor(SizeType, float)` (4)

#### `SaveFileDialog`

mapped: → `SaveFileDialog`; missing ones: Application, input and system services (#769)

Missing (1):

- `OpenFile()`

Mapped (5): `.ctor()`, `CheckWriteAccess`, `CreatePrompt`, `ExpandedMode`, `OverwritePrompt`

#### `Screen`

mapped: → `Screen`

Mapped (17): every member

#### `ScreenCaptureMode`

mapped: → `ScreenCaptureMode`

Mapped (3): every member

#### `ScreenOrientation`

missing: no `ScreenOrientation` in NativeForms; missing ones: Application, input and system services (#769)

Missing (4): every member

#### `ScrollBar`

mapped: → `ScrollBar`; missing ones: Control, form and layout members (#770)

Missing (4):

- `ImeModeChanged`, `ScaleScrollBarForDpiChange`, `UpdateScrollInfo()`
- `.ctor()`: NativeForms' constructors are protected

Rewritten (1):

- `ImeMode`: dropped: The platform's input method handles text entry; NativeForms has no per-control IME mode.

Mapped (25): `AutoSizeChanged`, `BackColorChanged`, `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `Click`, `DoubleClick`, `FontChanged`, `ForeColorChanged`, `LargeChange`, `Maximum`, `Minimum`, `MouseClick`, `MouseDoubleClick`, `MouseDown`, `MouseMove`, `MouseUp`, `OnScroll(ScrollEventArgs)`, `OnValueChanged(EventArgs)`, `Paint`, `Scroll`, `SmallChange`, `TabStop`, `TextChanged`, `Value`, `ValueChanged`

#### `ScrollBarRenderer`

missing: no `ScrollBarRenderer` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (13): every member

#### `ScrollBars`

mapped: → `ScrollBars`

Mapped (4): every member

#### `ScrollButton`

missing: no `ScrollButton` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (6): every member

#### `ScrollEventArgs` (1)

mapped: → `ScrollEventArgs`; missing ones: Control, form and layout members (#770)

Missing (1):

- `NewValue (set)`: an assignment: NativeForms has no setter

Mapped (8): `.ctor(ScrollEventType, int)`, `.ctor(ScrollEventType, int, ScrollOrientation)`, `.ctor(ScrollEventType, int, int)`, `.ctor(ScrollEventType, int, int, ScrollOrientation)`, `NewValue`, `OldValue`, `ScrollOrientation`, `Type`

#### `ScrollEventHandler` (1)

mapped: → `System.EventHandler<ScrollEventArgs>`

#### `ScrollEventType`

mapped: → `ScrollEventType`

Mapped (9): every member

#### `ScrollOrientation`

mapped: → `ScrollOrientation`

Mapped (2): every member

#### `ScrollProperties`

mapped: → `ScrollProperties`; missing ones: Control, form and layout members (#770)

Missing (1):

- `.ctor(ScrollableControl)`: NativeForms' constructors are protected

Mapped (8): `Enabled`, `LargeChange`, `Maximum`, `Minimum`, `ParentControl`, `SmallChange`, `Value`, `Visible`

#### `ScrollableControl`

missing: no `ScrollableControl` in NativeForms; missing ones: Control, form and layout members (#770)

Missing (15):

- `AdjustFormScrollbars(bool)`, `GetScrollState(int)`, `ScrollStateAutoScrolling`, `ScrollStateFullDrag`, `ScrollStateHScrollVisible`, `ScrollStateUserHasScrolled`, `ScrollStateVScrollVisible`, `SetScrollState(int, bool)`
- `.ctor()`: NativeForms has it only on `BindingNavigator`, `ContextMenuStrip`, `DomainUpDown`, `FlowLayoutPanel` and 14 more
- `AutoScrollPosition`, `DockPadding`, `HorizontalScroll`, `ScrollControlIntoView(Control)`, `SetAutoScrollMargin(int, int)`, `VerticalScroll`: NativeForms has it only on `FlowLayoutPanel`, `Form`, `Panel`, `PrintPreviewDialog` and 4 more

Mapped (9): `AutoScroll`, `AutoScrollMargin`, `AutoScrollMinSize`, `HScroll`, `OnScroll(ScrollEventArgs)`, `Scroll`, `ScrollToControl(Control)`, `SetDisplayRectLocation(int, int)`, `VScroll`

#### `ScrollableControl.DockPaddingEdges`

mapped: → `DockPaddingEdges`

Mapped (5): every member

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

#### `SelectionMode`

mapped: → `SelectionMode`

Mapped (4): every member

#### `SelectionRange`

mapped: → `SelectionRange`

Mapped (5): every member

#### `SelectionRangeConverter`

missing: no `SelectionRangeConverter` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (1): every member

#### `SendKeys`

mapped: → `SendKeys`

Mapped (3): every member

#### `Shortcut`

rewritten: converted to `Keys` where a menu item takes it (#468)

Rewritten (154):

- `Alt0`, `Alt1`, `Alt2`, `Alt3`, `Alt4`, `Alt5`, `Alt6`, `Alt7`, `Alt8`, `Alt9`, `AltBksp`, `AltDownArrow`, `AltF1`, `AltF10`, `AltF11`, `AltF12`, `AltF2`, `AltF3`, `AltF4`, `AltF5`, `AltF6`, `AltF7`, `AltF8`, `AltF9`, `AltLeftArrow`, `AltRightArrow`, `AltUpArrow`, `Ctrl0`, `Ctrl1`, `Ctrl2`, `Ctrl3`, `Ctrl4`, `Ctrl5`, `Ctrl6`, `Ctrl7`, `Ctrl8`, `Ctrl9`, `CtrlA`, `CtrlB`, `CtrlC`, `CtrlD`, `CtrlDel`, `CtrlE`, `CtrlF`, `CtrlF1`, `CtrlF10`, `CtrlF11`, `CtrlF12`, `CtrlF2`, `CtrlF3`, `CtrlF4`, `CtrlF5`, `CtrlF6`, `CtrlF7`, `CtrlF8`, `CtrlF9`, `CtrlG`, `CtrlH`, `CtrlI`, `CtrlIns`, `CtrlJ`, `CtrlK`, `CtrlL`, `CtrlM`, `CtrlN`, `CtrlO`, `CtrlP`, `CtrlQ`, `CtrlR`, `CtrlS`, `CtrlShift0`, `CtrlShift1`, `CtrlShift2`, `CtrlShift3`, `CtrlShift4`, `CtrlShift5`, `CtrlShift6`, `CtrlShift7`, `CtrlShift8`, `CtrlShift9`, `CtrlShiftA`, `CtrlShiftB`, `CtrlShiftC`, `CtrlShiftD`, `CtrlShiftE`, `CtrlShiftF`, `CtrlShiftF1`, `CtrlShiftF10`, `CtrlShiftF11`, `CtrlShiftF12`, `CtrlShiftF2`, `CtrlShiftF3`, `CtrlShiftF4`, `CtrlShiftF5`, `CtrlShiftF6`, `CtrlShiftF7`, `CtrlShiftF8`, `CtrlShiftF9`, `CtrlShiftG`, `CtrlShiftH`, `CtrlShiftI`, `CtrlShiftJ`, `CtrlShiftK`, `CtrlShiftL`, `CtrlShiftM`, `CtrlShiftN`, `CtrlShiftO`, `CtrlShiftP`, `CtrlShiftQ`, `CtrlShiftR`, `CtrlShiftS`, `CtrlShiftT`, `CtrlShiftU`, `CtrlShiftV`, `CtrlShiftW`, `CtrlShiftX`, `CtrlShiftY`, `CtrlShiftZ`, `CtrlT`, `CtrlU`, `CtrlV`, `CtrlW`, `CtrlX`, `CtrlY`, `CtrlZ`, `Del`, `F1`, `F10`, `F11`, `F12`, `F2`, `F3`, `F4`, `F5`, `F6`, `F7`, `F8`, `F9`, `Ins`, `None`, `ShiftDel`, `ShiftF1`, `ShiftF10`, `ShiftF11`, `ShiftF12`, `ShiftF2`, `ShiftF3`, `ShiftF4`, `ShiftF5`, `ShiftF6`, `ShiftF7`, `ShiftF8`, `ShiftF9`, `ShiftIns`: converted to `Keys` where a menu item takes it (#468)

#### `SizeGripStyle`

mapped: → `SizeGripStyle`

Mapped (3): every member

#### `SizeType` (8)

mapped: → `SizeType`

Mapped (3): every member; used: `Percent` (8)

#### `SortOrder`

mapped: → `SortOrder`

Mapped (3): every member

#### `SplitContainer`

mapped: → `SplitContainer`; missing ones: Control, form and layout members (#770)

Missing (6):

- `AutoScrollPosition`, `BeginInit()`, `EndInit()`, `SplitterRectangle`
- `OnSplitterMoved(SplitterEventArgs)`, `OnSplitterMoving(SplitterCancelEventArgs)`: NativeForms has a method of that name

Rewritten (2):

- `AutoScrollMargin`, `AutoScrollMinSize`: dropped: Only counts while AutoScroll is on, which WinForms hides on a split container: it does not scroll its own content.

Mapped (27): `.ctor()`, `AutoSizeChanged`, `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `BorderStyle`, `ControlAdded`, `ControlRemoved`, `Controls`, `Dock`, `FixedPanel`, `IsSplitterFixed`, `Orientation`, `Padding`, `PaddingChanged`, `Panel1`, `Panel1Collapsed`, `Panel1MinSize`, `Panel2`, `Panel2Collapsed`, `Panel2MinSize`, `SplitterDistance`, `SplitterIncrement`, `SplitterMoved`, `SplitterMoving`, `SplitterWidth`, `TabStop`, `TextChanged`

#### `Splitter`

mapped: → `Splitter`; missing ones: Control, form and layout members (#770)

Missing (1):

- `ImeModeChanged`

Rewritten (1):

- `ImeMode`: dropped: The platform's input method handles text entry; NativeForms has no per-control IME mode.

Mapped (21): `.ctor()`, `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `BorderStyle`, `Enter`, `FontChanged`, `ForeColorChanged`, `KeyDown`, `KeyPress`, `KeyUp`, `Leave`, `MinExtra`, `MinSize`, `OnSplitterMoved(SplitterEventArgs)`, `OnSplitterMoving(SplitterEventArgs)`, `SplitPosition`, `SplitterMoved`, `SplitterMoving`, `TabStop`, `TabStopChanged`, `TextChanged`

#### `SplitterCancelEventArgs`

mapped: → `SplitterCancelEventArgs`

Mapped (5): every member

#### `SplitterCancelEventHandler`

mapped: → `System.EventHandler<SplitterCancelEventArgs>`

#### `SplitterEventArgs`

mapped: → `SplitterEventArgs`

Mapped (5): every member

#### `SplitterEventHandler`

mapped: → `System.EventHandler<SplitterEventArgs>`

#### `SplitterPanel`

mapped: → `Panel`; missing ones: Control, form and layout members (#770)

Missing (2):

- `.ctor(SplitContainer)`: NativeForms' constructors take other arguments
- `Parent (set)`: an assignment: NativeForms has no setter

Mapped (22): `Anchor`, `AutoSize`, `AutoSizeChanged`, `BorderStyle`, `Dock`, `DockChanged`, `DockPadding`, `Height`, `Location`, `LocationChanged`, `MaximumSize`, `MinimumSize`, `Name`, `Parent`, `Size`, `TabIndex`, `TabIndexChanged`, `TabStop`, `TabStopChanged`, `Visible`, `VisibleChanged`, `Width`

#### `StatusBar`

mapped: → `StatusStrip`; missing ones: Removed .NET Framework controls (Menu, DataGrid, StatusBar, ToolBar) (#762)

Missing (5):

- `ImeModeChanged`, `OnDrawItem(StatusBarDrawItemEventArgs)`, `OnPanelClick(StatusBarPanelClickEventArgs)`, `Panels`
- `DrawItem`: unsupported in the mapping: Owner-drawn panels have no counterpart; the label shows its text.

Rewritten (3):

- `ImeMode`: dropped: The platform's input method handles text entry; NativeForms has no per-control IME mode.
- `PanelClick`, `ShowPanels`: translated

Mapped (8): `.ctor()`, `BackColorChanged`, `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `ForeColorChanged`, `Paint`, `SizingGrip`, `TabStop`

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

#### `StatusStrip`

mapped: → `StatusStrip`; missing ones: ToolStrip, menus and their renderers (#761)

Missing (2):

- `OnSpringTableLayoutCore()`, `SizeGripBounds`

Mapped (9): `.ctor()`, `CanOverflow`, `GripStyle`, `LayoutStyle`, `Padding`, `PaddingChanged`, `ShowItemToolTips`, `SizingGrip`, `Stretch`

#### `StructFormat`

missing: no `StructFormat` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (3): every member

#### `SystemColorMode`

missing: no `SystemColorMode` in NativeForms; missing ones: Application, input and system services (#769)

Missing (3): every member

#### `SystemInformation`

mapped: → `SystemInformation`; missing ones: Application, input and system services (#769)

Missing (68):

- `ActiveWindowTrackingDelay`, `ArrangeDirection`, `ArrangeStartingPosition`, `BootMode`, `BorderMultiplierFactor`, `CaptionButtonSize`, `CaretWidth`, `DbcsEnabled`, `DebugOS`, `FontSmoothingContrast`, `FontSmoothingType`, `GetBorderSizeForDpi(int)`, `GetHorizontalScrollBarArrowWidthForDpi(int)`, `GetHorizontalScrollBarHeightForDpi(int)`, `GetMenuFontForDpi(int)`, `GetVerticalScrollBarWidthForDpi(int)`, `HorizontalFocusThickness`, `HorizontalResizeBorderThickness`, `HorizontalScrollBarThumbWidth`, `IconHorizontalSpacing`, `IconSpacingSize`, `IconVerticalSpacing`, `IsActiveWindowTrackingEnabled`, `IsComboBoxAnimationEnabled`, `IsDropShadowEnabled`, `IsFlatMenuEnabled`, `IsFontSmoothingEnabled`, `IsHotTrackingEnabled`, `IsIconTitleWrappingEnabled`, `IsKeyboardPreferred`, `IsListBoxSmoothScrollingEnabled`, `IsMenuAnimationEnabled`, `IsMenuFadeEnabled`, `IsMinimizeRestoreAnimationEnabled`, `IsSelectionFadeEnabled`, `IsSnapToDefaultEnabled`, `IsTitleBarGradientEnabled`, `IsToolTipAnimationEnabled`, `KanjiWindowHeight`, `MaxWindowTrackSize`, `MenuAccessKeysUnderlined`, `MenuBarButtonSize`, `MenuButtonSize`, `MenuCheckSize`, `MidEastEnabled`, `MinWindowTrackSize`, `MinimizedWindowSize`, `MinimizedWindowSpacingSize`, `MinimumWindowSize`, `MouseSpeed`, `MouseWheelScrollDelta`, `NativeMouseWheelSupport`, `Network`, `PenWindows`, `PopupMenuAlignment`, `PowerStatus`, `ScreenOrientation`, `Secure`, `ShowSounds`, `SizingBorderWidth`, `SmallCaptionButtonSize`, `ToolWindowCaptionButtonSize`, `UIEffectsEnabled`, `UserInteractive`, `VerticalFocusThickness`, `VerticalResizeBorderThickness`, `VerticalScrollBarArrowHeightForDpi(int)`, `VerticalScrollBarThumbHeight`

Mapped (42): `Border3DSize`, `BorderSize`, `CaptionHeight`, `CaretBlinkTime`, `ComputerName`, `CursorSize`, `DoubleClickSize`, `DoubleClickTime`, `DragFullWindows`, `DragSize`, `FixedFrameBorderSize`, `FrameBorderSize`, `HighContrast`, `HorizontalScrollBarArrowWidth`, `HorizontalScrollBarHeight`, `IconSize`, `KeyboardDelay`, `KeyboardSpeed`, `MenuFont`, `MenuHeight`, `MenuShowDelay`, `MonitorCount`, `MonitorsSameDisplayFormat`, `MouseButtons`, `MouseButtonsSwapped`, `MouseHoverSize`, `MouseHoverTime`, `MousePresent`, `MouseWheelPresent`, `MouseWheelScrollLines`, `PrimaryMonitorMaximizedWindowSize`, `PrimaryMonitorSize`, `RightAlignedMenus`, `SmallIconSize`, `TerminalServerSession`, `ToolWindowCaptionHeight`, `UserDomainName`, `UserName`, `VerticalScrollBarArrowHeight`, `VerticalScrollBarWidth`, `VirtualScreen`, `WorkingArea`

#### `SystemParameter`

missing: no `SystemParameter` in NativeForms; missing ones: Application, input and system services (#769)

Missing (11): every member

#### `TabAlignment`

mapped: → `TabAlignment`

Mapped (4): every member

#### `TabAppearance`

mapped: → `TabAppearance`

Mapped (3): every member

#### `TabControl`

mapped: → `TabControl`; missing ones: Control, form and layout members (#770)

Missing (13):

- `DeselectTab(TabPage)`, `DeselectTab(int)`, `DeselectTab(string)`, `GetControl(int)`, `GetItems()`, `GetItems(Type)`, `GetToolTipText(object)`, `RemoveAll()`, `SelectTab(TabPage)`, `SelectTab(int)`, `SelectTab(string)`, `TabCount`, `UpdateTabSelection(bool)`

Mapped (37): `.ctor()`, `Alignment`, `Appearance`, `BackColorChanged`, `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `Deselected`, `Deselecting`, `DrawItem`, `DrawMode`, `ForeColorChanged`, `GetTabRect(int)`, `HotTrack`, `ImageList`, `ItemSize`, `Multiline`, `OnDeselected(TabControlEventArgs)`, `OnDeselecting(TabControlCancelEventArgs)`, `OnDrawItem(DrawItemEventArgs)`, `OnRightToLeftLayoutChanged(EventArgs)`, `OnSelected(TabControlEventArgs)`, `OnSelectedIndexChanged(EventArgs)`, `OnSelecting(TabControlCancelEventArgs)`, `Padding`, `Paint`, `RightToLeftLayout`, `RightToLeftLayoutChanged`, `RowCount`, `Selected`, `SelectedIndex`, `SelectedIndexChanged`, `SelectedTab`, `Selecting`, `ShowToolTips`, `SizeMode`, `TabPages`, `TextChanged`

#### `TabControl.ControlCollection`

missing: no `TabControl.ControlCollection` in NativeForms; missing ones: Control, form and layout members (#770)

Missing (1): every member

#### `TabControl.TabPageCollection`

mapped: → `TabPageCollection` (through `TabControl.TabPages`); missing ones: Control, form and layout members (#770)

Missing (16):

- `.ctor(TabControl)`, `Contains(TabPage)`, `ContainsKey(string)`, `IndexOfKey(string)`, `Insert(int, TabPage)`, `Insert(int, string)`, `Insert(int, string, string)`, `Insert(int, string, string, int)`, `Insert(int, string, string, string)`, `IsReadOnly`, `RemoveAt(int)`, `RemoveByKey(string)`
- `Add(string, string)`, `Add(string, string, int)`, `Add(string, string, string)`: NativeForms has it with other parameters
- `this[int] (set)`: an assignment: NativeForms has no setter

Mapped (10): `Add(TabPage)`, `Add(string)`, `AddRange(params TabPage[])`, `Clear()`, `Count`, `GetEnumerator()`, `IndexOf(TabPage)`, `Remove(TabPage)`, `this[int]`, `this[string]`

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

#### `TabDrawMode`

mapped: → `TabDrawMode`

Mapped (2): every member

#### `TabPage`

mapped: → `TabPage`; missing ones: Control, form and layout members (#770)

Missing (1):

- `GetTabPageOfComponent(object)`

Rewritten (1):

- `UseVisualStyleBackColor`: dropped: NativeForms always draws in the current theme; there is no classic look to opt out of.

Mapped (19): `.ctor()`, `.ctor(string)`, `AutoSizeChanged`, `DockChanged`, `Enabled`, `EnabledChanged`, `ImageIndex`, `ImageKey`, `Location`, `LocationChanged`, `PreferredSize`, `TabIndex`, `TabIndexChanged`, `TabStop`, `TabStopChanged`, `TextChanged`, `ToolTipText`, `Visible`, `VisibleChanged`

#### `TabPage.TabPageControlCollection`

missing: no `TabPage.TabPageControlCollection` in NativeForms; missing ones: Control, form and layout members (#770)

Missing (1): every member

#### `TabRenderer`

missing: no `TabRenderer` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (10): every member

#### `TabSizeMode`

mapped: → `TabSizeMode`

Mapped (3): every member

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

Mapped (2): `Add(ColumnStyle)` (4), `this[int]`

#### `TableLayoutControlCollection`

mapped: → `TableLayoutControlCollection`; missing ones: Control, form and layout members (#770)

Missing (1):

- `.ctor(TableLayoutPanel)`

Mapped (2): `Add(Control, int, int)` (16), `Container`

#### `TableLayoutPanel` (2)

mapped: → `TableLayoutPanel`; missing ones: Control, form and layout members (#770)

Missing (10):

- `GetColumn(Control)` (2), `GetColumnWidths()`, `GetControlFromPosition(int, int)` (1), `GetPositionFromControl(Control)`, `GetRow(Control)` (2), `GetRowHeights()`, `LayoutSettings`, `SetColumn(Control, int)`, `SetRow(Control, int)`
- `SetCellPosition(Control, TableLayoutPanelCellPosition)`: NativeForms has it with other parameters

Mapped (16): `.ctor()` (1), `BorderStyle`, `CellBorderStyle` (1), `CellPaint`, `ColumnCount` (1), `ColumnStyles` (4), `Controls` (18), `GetCellPosition(Control)`, `GetColumnSpan(Control)`, `GetRowSpan(Control)`, `GrowStyle`, `OnCellPaint(TableLayoutCellPaintEventArgs)`, `RowCount` (1), `RowStyles` (4), `SetColumnSpan(Control, int)`, `SetRowSpan(Control, int)`

#### `TableLayoutPanelCellBorderStyle` (1)

mapped: → `TableLayoutPanelCellBorderStyle`

Mapped (7): every member; used: `Inset` (1)

#### `TableLayoutPanelCellPosition`

mapped: → `TableLayoutPanelCellPosition`

Mapped (6): every member

#### `TableLayoutPanelGrowStyle`

mapped: → `TableLayoutPanelGrowStyle`

Mapped (3): every member

#### `TableLayoutRowStyleCollection`

mapped: → `TableLayoutStyleCollection<RowStyle>` (through `TableLayoutPanel.RowStyles`); missing ones: Control, form and layout members (#770)

Missing (5):

- `Contains(RowStyle)`, `IndexOf(RowStyle)`, `Insert(int, RowStyle)`, `Remove(RowStyle)`
- `this[int] (set)`: an assignment: NativeForms has no setter

Mapped (2): `Add(RowStyle)` (4), `this[int]`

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

#### `TaskDialog`

mapped: → `TaskDialog`; missing ones: Application, input and system services (#769)

Missing (4):

- `Handle`, `ShowDialogAsync(IWin32Window, TaskDialogPage, TaskDialogStartupLocation)`, `ShowDialogAsync(TaskDialogPage, TaskDialogStartupLocation)`, `ShowDialogAsync(nint, TaskDialogPage, TaskDialogStartupLocation)`

Mapped (4): `Close()`, `ShowDialog(IWin32Window, TaskDialogPage, TaskDialogStartupLocation)`, `ShowDialog(TaskDialogPage, TaskDialogStartupLocation)`, `ShowDialog(nint, TaskDialogPage, TaskDialogStartupLocation)`

#### `TaskDialogButton`

mapped: → `TaskDialogButton`

Mapped (22): every member

#### `TaskDialogButtonCollection`

mapped: → `TaskDialogButtonCollection`

Mapped (2): every member

#### `TaskDialogCommandLinkButton`

mapped: → `TaskDialogCommandLinkButton`

Mapped (3): every member

#### `TaskDialogControl`

mapped: → `TaskDialogControl`

Mapped (2): every member

#### `TaskDialogExpander`

mapped: → `TaskDialogExpander`

Mapped (8): every member

#### `TaskDialogExpanderPosition`

mapped: → `TaskDialogExpanderPosition`

Mapped (2): every member

#### `TaskDialogFootnote`

mapped: → `TaskDialogFootnote`

Mapped (5): every member

#### `TaskDialogIcon`

mapped: → `TaskDialogIcon`; missing ones: Application, input and system services (#769)

Missing (1):

- `IconHandle`

Mapped (14): `.ctor(Bitmap)`, `.ctor(Icon)`, `.ctor(nint)`, `Dispose()`, `Error`, `Information`, `None`, `Shield`, `ShieldBlueBar`, `ShieldErrorRedBar`, `ShieldGrayBar`, `ShieldSuccessGreenBar`, `ShieldWarningYellowBar`, `Warning`

#### `TaskDialogLinkClickedEventArgs`

mapped: → `TaskDialogLinkClickedEventArgs`

Mapped (2): every member

#### `TaskDialogPage`

mapped: → `TaskDialogPage`

Mapped (27): every member

#### `TaskDialogProgressBar`

mapped: → `TaskDialogProgressBar`

Mapped (7): every member

#### `TaskDialogProgressBarState`

mapped: → `TaskDialogProgressBarState`

Mapped (6): every member

#### `TaskDialogRadioButton`

mapped: → `TaskDialogRadioButton`

Mapped (6): every member

#### `TaskDialogRadioButtonCollection`

mapped: → `TaskDialogRadioButtonCollection`

Mapped (2): every member

#### `TaskDialogStartupLocation`

mapped: → `TaskDialogStartupLocation`

Mapped (2): every member

#### `TaskDialogVerificationCheckBox`

mapped: → `TaskDialogVerificationCheckBox`

Mapped (6): every member

#### `TextBox` (11)

mapped: → `TextBox`; missing ones: Text editing (TextBoxBase, RichTextBox, MaskedTextBox, IME) (#766)

Missing (1):

- `AutoCompleteCustomSource (set)`: an assignment: NativeForms has no setter

Rewritten (1):

- `OnTextAlignChanged(EventArgs)`: an override runs from the `TextAlignChanged` event

Mapped (13): `.ctor()` (4), `AcceptsReturn`, `AutoCompleteCustomSource`, `AutoCompleteMode`, `AutoCompleteSource`, `CharacterCasing`, `PasswordChar`, `Paste(string)`, `PlaceholderText`, `ScrollBars`, `TextAlign`, `TextAlignChanged`, `UseSystemPasswordChar`

#### `TextBoxBase`

missing: no `TextBoxBase` in NativeForms; missing ones: Text editing (TextBoxBase, RichTextBox, MaskedTextBox, IME) (#766)

Missing (15):

- `ContainsNavigationKeyCode(Keys)`, `GetCharFromPosition(Point)`, `GetCharIndexFromPosition(Point)`, `GetFirstCharIndexFromLine(int)`, `GetFirstCharIndexOfCurrentLine()`, `GetLineFromCharIndex(int)`, `GetPositionFromCharIndex(int)`, `OnAcceptsTabChanged(EventArgs)`, `OnBorderStyleChanged(EventArgs)`, `OnHideSelectionChanged(EventArgs)`, `OnModifiedChanged(EventArgs)`, `OnMultilineChanged(EventArgs)`, `OnReadOnlyChanged(EventArgs)`, `PreferredHeight`, `TextLength`

Mapped (39): `AcceptsTab`, `AcceptsTabChanged`, `AppendText(string)`, `AutoSizeChanged`, `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `BorderStyle`, `BorderStyleChanged`, `CanUndo`, `Clear()`, `ClearUndo()`, `Click`, `Copy()`, `Cut()`, `DeselectAll()`, `HideSelection`, `HideSelectionChanged`, `Lines`, `MaxLength`, `Modified`, `ModifiedChanged`, `MouseClick`, `Multiline`, `MultilineChanged`, `Padding`, `PaddingChanged`, `Paint`, `Paste()`, `ReadOnly`, `ReadOnlyChanged`, `ScrollToCaret()`, `Select(int, int)`, `SelectAll()` (1), `SelectedText`, `SelectionLength` (4), `SelectionStart` (4), `ShortcutsEnabled`, `Undo()`, `WordWrap`

#### `TextBoxRenderer`

missing: no `TextBoxRenderer` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (6): every member

#### `TextDataFormat`

missing: no `TextDataFormat` in NativeForms; missing ones: Drag and drop and the clipboard (#764)

Missing (5): every member

#### `TextFormatFlags`

mapped: → `WinForms.Drawing.TextFormatFlags`

Mapped (28): every member

#### `TextImageRelation`

mapped: → `Drawing.TextImageRelation`

Mapped (5): every member

#### `TextRenderer`

mapped: → `WinForms.Drawing.TextRenderer`

Mapped (28): every member

#### `ThreadExceptionDialog`

mapped: → `ThreadExceptionDialog`

Mapped (2): every member

#### `TickStyle`

mapped: → `TickStyle`

Mapped (4): every member

#### `Timer` (2)

mapped: → `Timer`

Rewritten (2):

- `OnTick(EventArgs)`: an override runs from the `Tick` event
- `.ctor(IContainer)` (1): in `InitializeComponent`: created, then added to the form's component container

Mapped (7): `.ctor()`, `Enabled` (1), `Interval` (1), `Start()` (1), `Stop()` (1), `Tag`, `Tick` (1)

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

#### `ToolStrip` (2)

mapped: → `ToolStrip`; missing ones: ToolStrip, menus and their renderers (#761)

Missing (26):

- `AutoScrollPosition`, `CreateLayoutSettings(ToolStripLayoutStyle)`, `DefaultDock`, `DefaultGripMargin`, `DisplayedItems`, `GetItemAt(Point)`, `GetItemAt(int, int)`, `GetNextItem(ToolStripItem, ArrowDirection)`, `GripDisplayStyle`, `HorizontalScroll`, `IsCurrentlyDragging`, `IsDropDown`, `LayoutSettings`, `MaxItemSize`, `Orientation`, `OverflowButton`, `ResetMinimumSize()`, `RestoreFocus()`, `SetAutoScrollMargin(int, int)`, `SetDisplayedItems()`, `SetItemLocation(ToolStripItem, Point)`, `SetItemParent(ToolStripItem, ToolStrip)`, `VerticalScroll`
- `DefaultShowItemToolTips`: NativeForms has a property of that name
- `DefaultDropDownDirection`: NativeForms has it only on `ContextMenuStrip`, `ToolStripDropDownMenu`, `ToolStripDropDown`
- `.ctor(params ToolStripItem[])`: NativeForms' constructors take other arguments

Rewritten (3):

- `AllowClickThrough`: dropped: NativeForms strips always act on the click that activates their window, which is what AllowClickThrough = true asks for; the designer writes it only then.
- `AutoScrollMargin`, `AutoScrollMinSize`: dropped: Only counts while AutoScroll is on, which WinForms hides on a tool strip: it does not scroll its own content.

Mapped (49): `.ctor()` (1), `AllowItemReorder`, `AllowMerge`, `AutoSizeChanged`, `BackColor`, `BeginDrag`, `CanOverflow`, `CausesValidation`, `CausesValidationChanged`, `ControlAdded`, `ControlRemoved`, `Controls`, `CreateDefaultItem(string, Image, EventHandler)`, `CursorChanged`, `EndDrag`, `ForeColor`, `ForeColorChanged`, `GetChildAtPoint(Point)`, `GetChildAtPoint(Point, GetChildAtPointSkip)`, `GripMargin`, `GripRectangle`, `GripStyle`, `HasChildren`, `ImageList`, `ImageScalingSize`, `ItemAdded`, `ItemClicked`, `ItemRemoved`, `Items` (1), `LayoutCompleted`, `LayoutStyle`, `LayoutStyleChanged`, `OnBeginDrag(EventArgs)`, `OnEndDrag(EventArgs)`, `OnItemAdded(ToolStripItemEventArgs)`, `OnItemClicked(ToolStripItemClickedEventArgs)`, `OnItemRemoved(ToolStripItemEventArgs)`, `OnLayoutCompleted(EventArgs)`, `OnLayoutStyleChanged(EventArgs)`, `OnPaintGrip(PaintEventArgs)`, `OnRendererChanged(EventArgs)`, `PaintGrip`, `RenderMode`, `Renderer`, `RendererChanged`, `ShowItemToolTips`, `Stretch`, `TabStop`, `TextDirection`

#### `ToolStrip.ToolStripAccessibleObject`

missing: no `ToolStrip.ToolStripAccessibleObject` in NativeForms; missing ones: Accessibility objects (#269)

Missing (1): every member

#### `ToolStripArrowRenderEventArgs`

mapped: → `ToolStripArrowRenderEventArgs`; missing ones: ToolStrip, menus and their renderers (#761)

Missing (3):

- `.ctor(Graphics, ToolStripItem, Rectangle, Color, ArrowDirection)`
- `ArrowRectangle (set)`, `Direction (set)`: an assignment: NativeForms has no setter

Mapped (5): `ArrowColor`, `ArrowRectangle`, `Direction`, `Graphics`, `Item`

#### `ToolStripArrowRenderEventHandler`

mapped: → `System.EventHandler<ToolStripArrowRenderEventArgs>`

#### `ToolStripButton` (8)

mapped: → `ToolStripButton`; missing ones: ToolStrip, menus and their renderers (#761)

Missing (2):

- `.ctor(string, Image)`, `.ctor(string, Image, EventHandler, string)`: NativeForms' constructors take other arguments

Rewritten (2):

- `OnCheckStateChanged(EventArgs)`: an override runs from the `CheckStateChanged` event
- `OnCheckedChanged(EventArgs)`: an override runs from the `CheckedChanged` event

Mapped (10): `.ctor()` (4), `.ctor(Image)`, `.ctor(string)`, `.ctor(string, Image, EventHandler)`, `AutoToolTip`, `CheckOnClick`, `CheckState`, `CheckStateChanged`, `Checked`, `CheckedChanged`

#### `ToolStripComboBox`

mapped: → `ToolStripComboBox`; missing ones: ToolStrip, menus and their renderers (#761)

Missing (4):

- `OnSelectionChangeCommitted(EventArgs)`
- `.ctor(Control)`, `.ctor(string)`: NativeForms' constructors take other arguments
- `AutoCompleteCustomSource (set)`: an assignment: NativeForms has no setter

Rewritten (5):

- `OnDropDownClosed(EventArgs)`: an override runs from the `DropDownClosed` event
- `OnDropDownStyleChanged(EventArgs)`: an override runs from the `DropDownStyleChanged` event
- `OnDropDown(EventArgs)`: an override runs from the `DropDown` event
- `OnSelectedIndexChanged(EventArgs)`: an override runs from the `SelectedIndexChanged` event
- `OnTextUpdate(EventArgs)`: an override runs from the `TextUpdate` event

Mapped (35): `.ctor()`, `AutoCompleteCustomSource`, `AutoCompleteMode`, `AutoCompleteSource`, `BeginUpdate()`, `ComboBox`, `DoubleClick`, `DropDown`, `DropDownClosed`, `DropDownHeight`, `DropDownStyle`, `DropDownStyleChanged`, `DropDownWidth`, `DroppedDown`, `EndUpdate()`, `FindString(string)`, `FindString(string, int)`, `FindStringExact(string)`, `FindStringExact(string, int)`, `FlatStyle`, `GetItemHeight(int)`, `IntegralHeight`, `Items`, `MaxDropDownItems`, `MaxLength`, `Select(int, int)`, `SelectAll()`, `SelectedIndex`, `SelectedIndexChanged`, `SelectedItem`, `SelectedText`, `SelectionLength`, `SelectionStart`, `Sorted`, `TextUpdate`

#### `ToolStripContainer`

missing: no `ToolStripContainer` in NativeForms; missing ones: ToolStrip, menus and their renderers (#761)

Missing (11):

- `.ctor()`, `BottomToolStripPanel`, `BottomToolStripPanelVisible`, `ContentPanel`, `Controls`, `LeftToolStripPanel`, `LeftToolStripPanelVisible`, `RightToolStripPanel`, `RightToolStripPanelVisible`, `TopToolStripPanel`, `TopToolStripPanelVisible`

Mapped (14): `AutoScrollMargin`, `AutoScrollMinSize`, `BackColor`, `BackColorChanged`, `BackgroundImage`, `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `CausesValidation`, `CausesValidationChanged`, `ContextMenuStrip`, `ContextMenuStripChanged`, `CursorChanged`, `ForeColor`, `ForeColorChanged`

#### `ToolStripContentPanel`

missing: no `ToolStripContentPanel` in NativeForms; missing ones: ToolStrip, menus and their renderers (#761)

Missing (7):

- `.ctor()`, `Load`, `OnLoad(EventArgs)`, `OnRendererChanged(EventArgs)`, `RenderMode`, `Renderer`, `RendererChanged`

Mapped (13): `AutoScrollMargin`, `AutoScrollMinSize`, `AutoSizeChanged`, `CausesValidation`, `CausesValidationChanged`, `DockChanged`, `Location`, `LocationChanged`, `Name`, `TabIndex`, `TabIndexChanged`, `TabStop`, `TabStopChanged`

#### `ToolStripContentPanelRenderEventArgs`

missing: no `ToolStripContentPanelRenderEventArgs` in NativeForms; missing ones: ToolStrip, menus and their renderers (#761)

Missing (4): every member

#### `ToolStripContentPanelRenderEventHandler`

missing: no `System.EventHandler<ToolStripContentPanelRenderEventArgs>` in NativeForms; missing ones: ToolStrip, menus and their renderers (#761)

#### `ToolStripControlHost`

mapped: → `ToolStripControlHost`; missing ones: ToolStrip, menus and their renderers (#761)

Missing (6):

- `ControlAlign`, `Focused`, `OnHostedControlResize(EventArgs)`, `OnSubscribeControlEvents(Control)`, `OnUnsubscribeControlEvents(Control)`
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

Mapped (22): `.ctor(Control)`, `CausesValidation`, `Control`, `DisplayStyle`, `DisplayStyleChanged`, `DoubleClickEnabled`, `Enter`, `Focus()`, `GotFocus`, `ImageAlign`, `ImageScaling`, `ImageTransparentColor`, `KeyDown`, `KeyPress`, `KeyUp`, `Leave`, `LostFocus`, `RightToLeftAutoMirrorImage`, `TextAlign`, `TextImageRelation`, `Validated`, `Validating`

#### `ToolStripControlHost.ToolStripHostedControlAccessibleObject`

missing: no `ToolStripControlHost.ToolStripHostedControlAccessibleObject` in NativeForms; missing ones: Accessibility objects (#269)

Missing (1): every member

#### `ToolStripDropDown`

mapped: → `ToolStripDropDown`; missing ones: ToolStrip, menus and their renderers (#761)

Missing (45):

- `AllowItemReorder`, `AllowTransparency`, `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `BindingContextChanged`, `CanOverflow`, `ChangeUICues`, `ContextMenuStrip`, `ContextMenuStripChanged`, `DockChanged`, `Enter`, `FontChanged`, `ForeColorChanged`, `GiveFeedback`, `GripDisplayStyle`, `GripMargin`, `GripRectangle`, `GripStyle`, `HelpRequested`, `ImeModeChanged`, `IsAutoGenerated`, `KeyDown`, `KeyPress`, `KeyUp`, `Leave`, `Location`, `Opacity`, `OverflowButton`, `Region`, `RegionChanged`, `Scroll`, `Stretch`, `StyleChanged`, `TabIndex`, `TabIndexChanged`, `TabStopChanged`, `TextChanged`, `TopLevel`, `TopMost`, `Validated`, `Validating`, `Visible`
- `Show()`, `Show(Point)`: NativeForms has it with other parameters
- `OwnerItem (set)`: an assignment: NativeForms has no setter

Mapped (19): `.ctor()`, `AutoClose`, `Close()`, `Close(ToolStripDropDownCloseReason)`, `Closed`, `Closing`, `DropShadowEnabled`, `OnClosed(ToolStripDropDownClosedEventArgs)`, `OnClosing(ToolStripDropDownClosingEventArgs)`, `OnOpened(EventArgs)`, `OnOpening(CancelEventArgs)`, `Opened`, `Opening`, `OwnerItem`, `Show(Control, Point)`, `Show(Control, Point, ToolStripDropDownDirection)`, `Show(Control, int, int)`, `Show(Point, ToolStripDropDownDirection)`, `Show(int, int)`

#### `ToolStripDropDown.ToolStripDropDownAccessibleObject`

missing: no `ToolStripDropDown.ToolStripDropDownAccessibleObject` in NativeForms; missing ones: Accessibility objects (#269)

Missing (1): every member

#### `ToolStripDropDownButton`

mapped: → `ToolStripDropDownButton`; missing ones: ToolStrip, menus and their renderers (#761)

Missing (4):

- `.ctor(string, Image)`, `.ctor(string, Image, EventHandler)`, `.ctor(string, Image, EventHandler, string)`, `.ctor(string, Image, params ToolStripItem[])`: NativeForms' constructors take other arguments

Mapped (5): `.ctor()`, `.ctor(Image)`, `.ctor(string)`, `AutoToolTip`, `ShowDropDownArrow`

#### `ToolStripDropDownCloseReason`

mapped: → `ToolStripDropDownCloseReason`

Mapped (5): every member

#### `ToolStripDropDownClosedEventArgs`

mapped: → `ToolStripDropDownClosedEventArgs`

Mapped (2): every member

#### `ToolStripDropDownClosedEventHandler`

mapped: → `System.EventHandler<ToolStripDropDownClosedEventArgs>`

#### `ToolStripDropDownClosingEventArgs`

mapped: → `ToolStripDropDownClosingEventArgs`

Mapped (2): every member

#### `ToolStripDropDownClosingEventHandler`

mapped: → `System.EventHandler<ToolStripDropDownClosingEventArgs>`

#### `ToolStripDropDownDirection`

mapped: → `ToolStripDropDownDirection`

Mapped (7): every member

#### `ToolStripDropDownItem`

mapped: → `ToolStripDropDownItem`; missing ones: ToolStrip, menus and their renderers (#761)

Missing (11):

- `CreateDefaultDropDown()`, `DropDownDirection`, `DropDownLocation`, `HasDropDown`, `HideDropDown()`, `OnDropDownHide(EventArgs)`, `OnDropDownShow(EventArgs)`, `ShowDropDown()`
- `.ctor(string, Image, EventHandler)`, `.ctor(string, Image, EventHandler, string)`, `.ctor(string, Image, params ToolStripItem[])`: NativeForms' constructors are protected

Mapped (11): `.ctor()`, `DropDown`, `DropDownClosed`, `DropDownItemClicked`, `DropDownItems`, `DropDownOpened`, `DropDownOpening`, `HasDropDownItems`, `OnDropDownClosed(EventArgs)`, `OnDropDownItemClicked(ToolStripItemClickedEventArgs)`, `OnDropDownOpened(EventArgs)`

#### `ToolStripDropDownItemAccessibleObject`

missing: no `ToolStripDropDownItemAccessibleObject` in NativeForms; missing ones: Accessibility objects (#269)

Missing (1): every member

#### `ToolStripDropDownMenu`

mapped: → `ToolStripDropDownMenu`; missing ones: ToolStrip, menus and their renderers (#761)

Missing (1):

- `LayoutStyle`

Mapped (3): `.ctor()`, `ShowCheckMargin`, `ShowImageMargin`

#### `ToolStripGripDisplayStyle`

mapped: → `ToolStripGripDisplayStyle`

Mapped (2): every member

#### `ToolStripGripRenderEventArgs`

mapped: → `ToolStripGripRenderEventArgs`; missing ones: ToolStrip, menus and their renderers (#761)

Missing (1):

- `.ctor(Graphics, ToolStrip)`

Mapped (3): `GripBounds`, `GripDisplayStyle`, `GripStyle`

#### `ToolStripGripRenderEventHandler`

mapped: → `System.EventHandler<ToolStripGripRenderEventArgs>`

#### `ToolStripGripStyle`

mapped: → `ToolStripGripStyle`

Mapped (2): every member

#### `ToolStripItem` (1)

mapped: → `ToolStripItem`; missing ones: ToolStrip, menus and their renderers (#761)

Missing (70):

- `AccessibilityObject`, `AccessibleDefaultActionDescription`, `AllowDrop`, `Anchor`, `CanSelect`, `ContentRectangle`, `CreateAccessibilityInstance()`, `DefaultMargin`, `DefaultPadding`, `DefaultSize`, `DismissWhenClicked`, `DoDragDrop(object, DragDropEffects)`, `DoDragDrop(object, DragDropEffects, Bitmap, Point, bool)`, `Dock`, `DragDrop`, `DragEnter`, `DragLeave`, `DragOver`, `GetCurrentParent()`, `GetPreferredSize(Size)`, `GiveFeedback`, `Height`, `Invalidate()`, `Invalidate(Rectangle)`, `IsDisposed`, `IsInputChar(char)`, `IsInputKey(Keys)`, `IsOnDropDown`, `IsOnOverflow`, `OnBoundsChanged()`, `OnDragDrop(DragEventArgs)`, `OnDragEnter(DragEventArgs)`, `OnDragLeave(EventArgs)`, `OnDragOver(DragEventArgs)`, `OnFontChanged(EventArgs)`, `OnGiveFeedback(GiveFeedbackEventArgs)`, `OnLayout(LayoutEventArgs)`, `OnOwnerFontChanged(EventArgs)`, `OnParentBackColorChanged(EventArgs)`, `OnParentChanged(ToolStrip, ToolStrip)`, `OnParentEnabledChanged(EventArgs)`, `OnParentForeColorChanged(EventArgs)`, `OnParentRightToLeftChanged(EventArgs)`, `OnQueryContinueDrag(QueryContinueDragEventArgs)`, `OnRequestCommandExecute(EventArgs)`, `Parent`, `ProcessMnemonic(char)`, `QueryContinueDrag`, `Renderer`, `ResetBackColor()`, `ResetDisplayStyle()`, `ResetFont()`, `ResetForeColor()`, `ResetImage()`, `ResetMargin()`, `ResetPadding()`, `ResetRightToLeft()`, `ResetTextDirection()`, `Select()`, `SetBounds(Rectangle)`, `SetVisibleCore(bool)`, `ShowKeyboardCues`
- `DefaultAutoToolTip`, `DefaultDisplayStyle`: NativeForms has a property of that name
- `Width`: NativeForms has it only on `ToolStripProgressBarItem`
- `ProcessCmdKey(ref Message, Keys)`, `ProcessDialogKey(Keys)`: NativeForms has no message-based key preprocessing; handle KeyDown (with KeyPreview on the form).
- `.ctor(string, Image, EventHandler)`, `.ctor(string, Image, EventHandler, string)`: NativeForms' constructors are protected
- `Owner (set)`: an assignment: NativeForms has no setter

Mapped (94): `.ctor()`, `AccessibleDescription`, `AccessibleName`, `AccessibleRole`, `Alignment`, `AutoSize`, `AutoToolTip`, `Available`, `AvailableChanged`, `BackColor`, `BackColorChanged`, `BackgroundImage`, `BackgroundImageLayout`, `Bounds`, `Click` (4), `Command`, `CommandCanExecuteChanged`, `CommandChanged`, `CommandParameter`, `CommandParameterChanged`, `DisplayStyle` (4), `DisplayStyleChanged`, `DoubleClick`, `DoubleClickEnabled`, `Enabled`, `EnabledChanged`, `Font`, `ForeColor`, `ForeColorChanged`, `Image` (4), `ImageAlign`, `ImageIndex`, `ImageKey`, `ImageScaling`, `ImageTransparentColor` (4), `LocationChanged`, `Margin`, `MergeAction`, `MergeIndex`, `MouseDown`, `MouseEnter`, `MouseHover`, `MouseLeave`, `MouseMove`, `MouseUp`, `Name` (4), `OnAvailableChanged(EventArgs)`, `OnBackColorChanged(EventArgs)`, `OnClick(EventArgs)`, `OnCommandCanExecuteChanged(EventArgs)`, `OnCommandChanged(EventArgs)`, `OnCommandParameterChanged(EventArgs)`, `OnDisplayStyleChanged(EventArgs)`, `OnDoubleClick(EventArgs)`, `OnEnabledChanged(EventArgs)`, `OnForeColorChanged(EventArgs)`, `OnLocationChanged(EventArgs)`, `OnMouseDown(MouseEventArgs)`, `OnMouseEnter(EventArgs)`, `OnMouseHover(EventArgs)`, `OnMouseLeave(EventArgs)`, `OnMouseMove(MouseEventArgs)`, `OnMouseUp(MouseEventArgs)`, `OnOwnerChanged(EventArgs)`, `OnPaint(PaintEventArgs)`, `OnRightToLeftChanged(EventArgs)`, `OnSelectedChanged(EventArgs)`, `OnTextChanged(EventArgs)`, `OnVisibleChanged(EventArgs)`, `Overflow`, `Owner`, `OwnerChanged`, `OwnerItem`, `Padding`, `Paint`, `PerformClick()`, `Placement`, `Pressed`, `QueryAccessibilityHelp`, `RightToLeft`, `RightToLeftAutoMirrorImage`, `RightToLeftChanged`, `Selected`, `SelectedChanged`, `Size` (4), `Tag`, `Text` (4), `TextAlign`, `TextChanged`, `TextDirection`, `TextImageRelation`, `ToolTipText`, `Visible`, `VisibleChanged`

#### `ToolStripItem.ToolStripItemAccessibleObject`

missing: no `ToolStripItem.ToolStripItemAccessibleObject` in NativeForms; missing ones: Accessibility objects (#269)

Missing (2): every member

#### `ToolStripItemAlignment`

mapped: → `ToolStripItemAlignment`

Mapped (2): every member

#### `ToolStripItemClickedEventArgs`

mapped: → `ToolStripItemClickedEventArgs`

Mapped (2): every member

#### `ToolStripItemClickedEventHandler`

mapped: → `System.EventHandler<ToolStripItemClickedEventArgs>`

#### `ToolStripItemCollection`

mapped: → `ToolStripItemCollection`; missing ones: ToolStrip, menus and their renderers (#761)

Missing (1):

- `.ctor(ToolStrip, ToolStripItem[])`: NativeForms' constructors take other arguments

Mapped (20): `Add(Image)`, `Add(ToolStripItem)`, `Add(string)`, `Add(string, Image)`, `Add(string, Image, EventHandler)`, `AddRange(ToolStripItemCollection)`, `AddRange(params ToolStripItem[])` (1), `Clear()`, `Contains(ToolStripItem)`, `ContainsKey(string)`, `CopyTo(ToolStripItem[], int)`, `Find(string, bool)`, `IndexOf(ToolStripItem)`, `IndexOfKey(string)`, `Insert(int, ToolStripItem)`, `Remove(ToolStripItem)`, `RemoveAt(int)`, `RemoveByKey(string)`, `this[int]`, `this[string]`

#### `ToolStripItemDisplayStyle` (4)

mapped: → `ToolStripItemDisplayStyle`

Mapped (4): every member; used: `Text` (4)

#### `ToolStripItemEventArgs`

mapped: → `ToolStripItemEventArgs`

Mapped (2): every member

#### `ToolStripItemEventHandler`

mapped: → `System.EventHandler<ToolStripItemEventArgs>`

#### `ToolStripItemImageRenderEventArgs`

mapped: → `ToolStripItemImageRenderEventArgs`; missing ones: ToolStrip, menus and their renderers (#761)

Missing (2):

- `.ctor(Graphics, ToolStripItem, Image, Rectangle)`, `.ctor(Graphics, ToolStripItem, Rectangle)`

Mapped (2): `Image`, `ImageRectangle`

#### `ToolStripItemImageRenderEventHandler`

mapped: → `System.EventHandler<ToolStripItemImageRenderEventArgs>`

#### `ToolStripItemImageScaling`

mapped: → `ToolStripItemImageScaling`

Mapped (2): every member

#### `ToolStripItemOverflow`

mapped: → `ToolStripItemOverflow`

Mapped (3): every member

#### `ToolStripItemPlacement`

mapped: → `ToolStripItemPlacement`

Mapped (3): every member

#### `ToolStripItemRenderEventArgs`

mapped: → `ToolStripItemRenderEventArgs`; missing ones: ToolStrip, menus and their renderers (#761)

Missing (1):

- `.ctor(Graphics, ToolStripItem)`

Mapped (3): `Graphics`, `Item`, `ToolStrip`

#### `ToolStripItemRenderEventHandler`

mapped: → `System.EventHandler<ToolStripItemRenderEventArgs>`

#### `ToolStripItemTextRenderEventArgs`

mapped: → `ToolStripItemTextRenderEventArgs`; missing ones: ToolStrip, menus and their renderers (#761)

Missing (7):

- `.ctor(Graphics, ToolStripItem, string, Rectangle, Color, Font, ContentAlignment)`, `.ctor(Graphics, ToolStripItem, string, Rectangle, Color, Font, TextFormatFlags)`, `TextFormat`
- `Text (set)`, `TextDirection (set)`, `TextFont (set)`, `TextRectangle (set)`: an assignment: NativeForms has no setter

Mapped (5): `Text`, `TextColor`, `TextDirection`, `TextFont`, `TextRectangle`

#### `ToolStripItemTextRenderEventHandler`

mapped: → `System.EventHandler<ToolStripItemTextRenderEventArgs>`

#### `ToolStripLabel`

mapped: → `ToolStripLabel`; missing ones: ToolStrip, menus and their renderers (#761)

Missing (4):

- `.ctor(string, Image)`, `.ctor(string, Image, bool)`, `.ctor(string, Image, bool, EventHandler)`, `.ctor(string, Image, bool, EventHandler, string)`: NativeForms' constructors take other arguments

Mapped (9): `.ctor()`, `.ctor(Image)`, `.ctor(string)`, `ActiveLinkColor`, `IsLink`, `LinkBehavior`, `LinkColor`, `LinkVisited`, `VisitedLinkColor`

#### `ToolStripLayoutStyle`

mapped: → `ToolStripLayoutStyle`

Mapped (5): every member

#### `ToolStripManager`

mapped: → `ToolStripManager`; missing ones: ToolStrip, menus and their renderers (#761)

Missing (8):

- `FindToolStrip(string)`, `IsShortcutDefined(Keys)`, `IsValidShortcut(Keys)`, `LoadSettings(Form)`, `LoadSettings(Form, string)`, `SaveSettings(Form)`, `SaveSettings(Form, string)`, `VisualStylesEnabled`

Mapped (8): `Merge(ToolStrip, ToolStrip)`, `Merge(ToolStrip, string)`, `RenderMode`, `Renderer`, `RendererChanged`, `RevertMerge(ToolStrip)`, `RevertMerge(ToolStrip, ToolStrip)`, `RevertMerge(string)`

#### `ToolStripManagerRenderMode`

missing: no `ToolStripManagerRenderMode` in NativeForms; missing ones: ToolStrip, menus and their renderers (#761)

Missing (3): every member

#### `ToolStripMenuItem`

mapped: → `ToolStripMenuItem`; missing ones: ToolStrip, menus and their renderers (#761)

Missing (1):

- `IsMdiWindowListEntry`

Rewritten (2):

- `OnCheckStateChanged(EventArgs)`: an override runs from the `CheckStateChanged` event
- `OnCheckedChanged(EventArgs)`: an override runs from the `CheckedChanged` event

Mapped (17): `.ctor()`, `.ctor(Image)`, `.ctor(string)`, `.ctor(string, Image)`, `.ctor(string, Image, EventHandler)`, `.ctor(string, Image, EventHandler, Keys)`, `.ctor(string, Image, EventHandler, string)`, `.ctor(string, Image, params ToolStripItem[])`, `CheckOnClick`, `CheckState`, `CheckStateChanged`, `Checked`, `CheckedChanged`, `Overflow`, `ShortcutKeyDisplayString`, `ShortcutKeys`, `ShowShortcutKeys`

#### `ToolStripOverflow`

missing: no `ToolStripOverflow` in NativeForms; missing ones: ToolStrip, menus and their renderers (#761)

Missing (1): every member

#### `ToolStripOverflowButton`

missing: no `ToolStripOverflowButton` in NativeForms; missing ones: ToolStrip, menus and their renderers (#761)

Mapped (1): every member

#### `ToolStripPanel`

missing: no `ToolStripPanel` in NativeForms; missing ones: ToolStrip, menus and their renderers (#761)

Missing (17):

- `.ctor()`, `AutoSizeChanged`, `BeginInit()`, `EndInit()`, `Join(ToolStrip)`, `Join(ToolStrip, Point)`, `Join(ToolStrip, int)`, `Join(ToolStrip, int, int)`, `Locked`, `OnRendererChanged(EventArgs)`, `Orientation`, `PointToRow(Point)`, `RenderMode`, `Renderer`, `RendererChanged`, `RowMargin`, `Rows`

Mapped (7): `AutoScrollMargin`, `AutoScrollMinSize`, `TabIndex`, `TabIndexChanged`, `TabStop`, `TabStopChanged`, `TextChanged`

#### `ToolStripPanel.ToolStripPanelRowCollection`

missing: no `ToolStripPanelRowCollection` in NativeForms; missing ones: ToolStrip, menus and their renderers (#761)

Missing (13): every member

#### `ToolStripPanelRenderEventArgs`

missing: no `ToolStripPanelRenderEventArgs` in NativeForms; missing ones: ToolStrip, menus and their renderers (#761)

Missing (4): every member

#### `ToolStripPanelRenderEventHandler`

missing: no `System.EventHandler<ToolStripPanelRenderEventArgs>` in NativeForms; missing ones: ToolStrip, menus and their renderers (#761)

#### `ToolStripPanelRow`

missing: no `ToolStripPanelRow` in NativeForms; missing ones: ToolStrip, menus and their renderers (#761)

Missing (17): every member

#### `ToolStripProfessionalRenderer`

mapped: → `ToolStripProfessionalRenderer`; missing ones: ToolStrip, menus and their renderers (#761)

Missing (3):

- `ColorTable`, `RoundedEdges`
- `.ctor(ProfessionalColorTable)`: NativeForms' constructors take other arguments

Mapped (1): `.ctor()`

#### `ToolStripProgressBar`

mapped: → `ToolStripProgressBarItem`; missing ones: ToolStrip, menus and their renderers (#761)

Missing (2):

- `ProgressBar`
- `.ctor(string)`: NativeForms' constructors take other arguments

Rewritten (5):

- `KeyDown`, `KeyPress`, `KeyUp`, `Validated`, `Validating`: dropped: A progress bar takes no focus or keys; WinForms hides the event too.

Mapped (15): `.ctor()`, `Increment(int)`, `LocationChanged`, `MarqueeAnimationSpeed`, `Maximum`, `Minimum`, `OnRightToLeftLayoutChanged(EventArgs)`, `OwnerChanged`, `PerformStep()`, `RightToLeftLayout`, `RightToLeftLayoutChanged`, `Step`, `Style`, `TextChanged`, `Value`

#### `ToolStripRenderEventArgs`

mapped: → `ToolStripRenderEventArgs`; missing ones: ToolStrip, menus and their renderers (#761)

Missing (3):

- `.ctor(Graphics, ToolStrip)`, `.ctor(Graphics, ToolStrip, Rectangle, Color)`, `ConnectedArea`

Mapped (4): `AffectedBounds`, `BackColor`, `Graphics`, `ToolStrip`

#### `ToolStripRenderEventHandler`

mapped: → `System.EventHandler<ToolStripRenderEventArgs>`

#### `ToolStripRenderMode`

mapped: → `ToolStripRenderMode`

Mapped (4): every member

#### `ToolStripRenderer`

mapped: → `ToolStripRenderer`; missing ones: ToolStrip, menus and their renderers (#761)

Missing (45):

- `CreateDisabledImage(Image)`, `DrawImageMargin(ToolStripRenderEventArgs)`, `DrawItemCheck(ToolStripItemImageRenderEventArgs)`, `DrawLabelBackground(ToolStripItemRenderEventArgs)`, `DrawMenuItemBackground(ToolStripItemRenderEventArgs)`, `DrawStatusStripSizingGrip(ToolStripRenderEventArgs)`, `DrawToolStripContentPanelBackground(ToolStripContentPanelRenderEventArgs)`, `DrawToolStripPanelBackground(ToolStripPanelRenderEventArgs)`, `DrawToolStripStatusLabelBackground(ToolStripItemRenderEventArgs)`, `Initialize(ToolStrip)`, `InitializeContentPanel(ToolStripContentPanel)`, `InitializeItem(ToolStripItem)`, `InitializePanel(ToolStripPanel)`, `Offset2X`, `Offset2Y`, `OnRenderImageMargin(ToolStripRenderEventArgs)`, `OnRenderItemCheck(ToolStripItemImageRenderEventArgs)`, `OnRenderLabelBackground(ToolStripItemRenderEventArgs)`, `OnRenderMenuItemBackground(ToolStripItemRenderEventArgs)`, `OnRenderStatusStripSizingGrip(ToolStripRenderEventArgs)`, `OnRenderToolStripContentPanelBackground(ToolStripContentPanelRenderEventArgs)`, `OnRenderToolStripPanelBackground(ToolStripPanelRenderEventArgs)`, `OnRenderToolStripStatusLabelBackground(ToolStripItemRenderEventArgs)`, `RenderArrow`, `RenderButtonBackground`, `RenderDropDownButtonBackground`, `RenderGrip`, `RenderImageMargin`, `RenderItemBackground`, `RenderItemCheck`, `RenderItemImage`, `RenderItemText`, `RenderLabelBackground`, `RenderMenuItemBackground`, `RenderOverflowButtonBackground`, `RenderSeparator`, `RenderSplitButtonBackground`, `RenderStatusStripSizingGrip`, `RenderToolStripBackground`, `RenderToolStripBorder`, `RenderToolStripContentPanelBackground`, `RenderToolStripPanelBackground`, `RenderToolStripStatusLabelBackground`, `ScaleArrowOffsetsIfNeeded()`, `ScaleArrowOffsetsIfNeeded(int)`

Mapped (25): `.ctor()`, `DrawArrow(ToolStripArrowRenderEventArgs)`, `DrawButtonBackground(ToolStripItemRenderEventArgs)`, `DrawDropDownButtonBackground(ToolStripItemRenderEventArgs)`, `DrawGrip(ToolStripGripRenderEventArgs)`, `DrawItemBackground(ToolStripItemRenderEventArgs)`, `DrawItemImage(ToolStripItemImageRenderEventArgs)`, `DrawItemText(ToolStripItemTextRenderEventArgs)`, `DrawOverflowButtonBackground(ToolStripItemRenderEventArgs)`, `DrawSeparator(ToolStripSeparatorRenderEventArgs)`, `DrawSplitButton(ToolStripItemRenderEventArgs)`, `DrawToolStripBackground(ToolStripRenderEventArgs)`, `DrawToolStripBorder(ToolStripRenderEventArgs)`, `OnRenderArrow(ToolStripArrowRenderEventArgs)`, `OnRenderButtonBackground(ToolStripItemRenderEventArgs)`, `OnRenderDropDownButtonBackground(ToolStripItemRenderEventArgs)`, `OnRenderGrip(ToolStripGripRenderEventArgs)`, `OnRenderItemBackground(ToolStripItemRenderEventArgs)`, `OnRenderItemImage(ToolStripItemImageRenderEventArgs)`, `OnRenderItemText(ToolStripItemTextRenderEventArgs)`, `OnRenderOverflowButtonBackground(ToolStripItemRenderEventArgs)`, `OnRenderSeparator(ToolStripSeparatorRenderEventArgs)`, `OnRenderSplitButtonBackground(ToolStripItemRenderEventArgs)`, `OnRenderToolStripBackground(ToolStripRenderEventArgs)`, `OnRenderToolStripBorder(ToolStripRenderEventArgs)`

#### `ToolStripSeparator`

mapped: → `ToolStripSeparator`

Mapped (16): every member

#### `ToolStripSeparatorRenderEventArgs`

mapped: → `ToolStripSeparatorRenderEventArgs`; missing ones: ToolStrip, menus and their renderers (#761)

Missing (1):

- `.ctor(Graphics, ToolStripSeparator, bool)`

Mapped (1): `Vertical`

#### `ToolStripSeparatorRenderEventHandler`

mapped: → `System.EventHandler<ToolStripSeparatorRenderEventArgs>`

#### `ToolStripSplitButton`

mapped: → `ToolStripSplitButton`; missing ones: ToolStrip, menus and their renderers (#761)

Missing (13):

- `ButtonBounds`, `ButtonPressed`, `ButtonSelected`, `DropDownButtonBounds`, `DropDownButtonPressed`, `DropDownButtonSelected`, `ResetDropDownButtonWidth()`, `SplitterBounds`
- `OnButtonDoubleClick(EventArgs)`: NativeForms has a method of that name
- `.ctor(string, Image)`, `.ctor(string, Image, EventHandler)`, `.ctor(string, Image, EventHandler, string)`, `.ctor(string, Image, params ToolStripItem[])`: NativeForms' constructors take other arguments

Rewritten (1):

- `OnDefaultItemChanged(EventArgs)`: an override runs from the `DefaultItemChanged` event

Mapped (11): `.ctor()`, `.ctor(Image)`, `.ctor(string)`, `AutoToolTip`, `ButtonClick`, `ButtonDoubleClick`, `DefaultItem`, `DefaultItemChanged`, `DropDownButtonWidth`, `OnButtonClick(EventArgs)`, `PerformButtonClick()`

#### `ToolStripSplitButton.ToolStripSplitButtonAccessibleObject`

missing: no `ToolStripSplitButton.ToolStripSplitButtonAccessibleObject` in NativeForms; missing ones: Accessibility objects (#269)

Missing (1): every member

#### `ToolStripStatusLabel`

mapped: → `ToolStripStatusLabel`; missing ones: ToolStrip, menus and their renderers (#761)

Missing (2):

- `.ctor(string, Image)`, `.ctor(string, Image, EventHandler, string)`: NativeForms' constructors take other arguments

Mapped (9): `.ctor()`, `.ctor(Image)`, `.ctor(string)`, `.ctor(string, Image, EventHandler)`, `Alignment`, `BorderSides`, `BorderStyle`, `LiveSetting`, `Spring`

#### `ToolStripStatusLabelBorderSides`

mapped: → `ToolStripStatusLabelBorderSides`

Mapped (6): every member

#### `ToolStripSystemRenderer`

mapped: → `ToolStripSystemRenderer`

Mapped (1): every member

#### `ToolStripTextBox`

mapped: → `ToolStripTextBox`; missing ones: ToolStrip, menus and their renderers (#761)

Missing (17):

- `CanUndo`, `ClearUndo()`, `Copy()`, `Cut()`, `DeselectAll()`, `GetCharFromPosition(Point)`, `GetCharIndexFromPosition(Point)`, `GetFirstCharIndexFromLine(int)`, `GetFirstCharIndexOfCurrentLine()`, `GetLineFromCharIndex(int)`, `GetPositionFromCharIndex(int)`, `Paste()`, `ScrollToCaret()`, `Undo()`
- `.ctor(Control)`, `.ctor(string)`: NativeForms' constructors take other arguments
- `AutoCompleteCustomSource (set)`: an assignment: NativeForms has no setter

Rewritten (7):

- `OnAcceptsTabChanged(EventArgs)`: an override runs from the `AcceptsTabChanged` event
- `OnBorderStyleChanged(EventArgs)`: an override runs from the `BorderStyleChanged` event
- `OnHideSelectionChanged(EventArgs)`: an override runs from the `HideSelectionChanged` event
- `OnModifiedChanged(EventArgs)`: an override runs from the `ModifiedChanged` event
- `OnMultilineChanged(EventArgs)`: an override runs from the `MultilineChanged` event
- `OnReadOnlyChanged(EventArgs)`: an override runs from the `ReadOnlyChanged` event
- `Lines`: translated: The lines are the text split at its line breaks, and joined with Environment.NewLine, as in WinForms.

Mapped (32): `.ctor()`, `AcceptsReturn`, `AcceptsTab`, `AcceptsTabChanged`, `AppendText(string)`, `AutoCompleteCustomSource`, `AutoCompleteMode`, `AutoCompleteSource`, `BorderStyle`, `BorderStyleChanged`, `CharacterCasing`, `Clear()`, `HideSelection`, `HideSelectionChanged`, `MaxLength`, `Modified`, `ModifiedChanged`, `Multiline`, `MultilineChanged`, `ReadOnly`, `ReadOnlyChanged`, `Select(int, int)`, `SelectAll()`, `SelectedText`, `SelectionLength`, `SelectionStart`, `ShortcutsEnabled`, `TextBox`, `TextBoxTextAlign`, `TextBoxTextAlignChanged`, `TextLength`, `WordWrap`

#### `ToolStripTextDirection`

mapped: → `ToolStripTextDirection`

Mapped (4): every member

#### `ToolTip`

mapped: → `ToolTip`; missing ones: Application, input and system services (#769)

Missing (10):

- `CanExtend(object)`, `RemoveAll()`, `Show(string, IWin32Window)`, `Show(string, IWin32Window, Point)`, `Show(string, IWin32Window, Point, int)`, `Show(string, IWin32Window, int)`, `Show(string, IWin32Window, int, int)`, `Show(string, IWin32Window, int, int, int)`, `StopTimer()`
- `Hide(IWin32Window)`: NativeForms has it with other parameters

Out of scope (1):

- `CreateParams`: Win32 window class and style bits; each backend creates its own native widgets

Rewritten (2):

- `ShowAlways`: dropped: Tips always show, over an inactive form too, which is what ShowAlways = true asks for; the designer writes nothing for the default.
- `.ctor(IContainer)`: in `InitializeComponent`: created, then added to the form's component container

Mapped (20): `.ctor()`, `Active`, `AutoPopDelay`, `AutomaticDelay`, `BackColor`, `Draw`, `ForeColor`, `GetToolTip(Control)`, `InitialDelay`, `IsBalloon`, `OwnerDraw`, `Popup`, `ReshowDelay`, `SetToolTip(Control, string)`, `StripAmpersands`, `Tag`, `ToolTipIcon`, `ToolTipTitle`, `UseAnimation`, `UseFading`

#### `ToolTipIcon`

mapped: → `ToolTipIcon`

Mapped (4): every member

#### `TrackBar`

mapped: → `TrackBar`; missing ones: Remaining controls and types (#771)

Missing (4):

- `BeginInit()`, `EndInit()`, `ImeModeChanged`, `SetRange(int, int)`

Rewritten (1):

- `ImeMode`: dropped: The platform's input method handles text entry; NativeForms has no per-control IME mode.

Mapped (29): `.ctor()`, `AutoSizeChanged`, `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `Click`, `DoubleClick`, `FontChanged`, `ForeColorChanged`, `LargeChange`, `Maximum`, `Minimum`, `MouseClick`, `MouseDoubleClick`, `OnRightToLeftLayoutChanged(EventArgs)`, `OnScroll(EventArgs)`, `OnValueChanged(EventArgs)`, `Orientation`, `Padding`, `PaddingChanged`, `Paint`, `RightToLeftLayout`, `RightToLeftLayoutChanged`, `Scroll`, `SmallChange`, `TextChanged`, `TickFrequency`, `TickStyle`, `Value`, `ValueChanged`

#### `TrackBarRenderer`

missing: no `TrackBarRenderer` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (15): every member

#### `TreeNode`

mapped: → `TreeNode`; missing ones: Lists, trees and image lists (#765)

Missing (26):

- `BeginEdit()`, `Bounds`, `Clone()`, `ContextMenuStrip`, `Deserialize(SerializationInfo, StreamingContext)`, `EndEdit(bool)`, `FirstNode`, `FromHandle(TreeView, nint)`, `GetNodeCount(bool)`, `Handle`, `Index`, `IsEditing`, `IsSelected`, `IsVisible`, `LastNode`, `Name`, `NextNode`, `NextVisibleNode`, `NodeFont`, `PrevNode`, `PrevVisibleNode`, `Remove()`, `Serialize(SerializationInfo, StreamingContext)`
- `.ctor(string, TreeNode[])`, `.ctor(string, int, int)`, `.ctor(string, int, int, TreeNode[])`: NativeForms' constructors take other arguments

Out of scope (1):

- `.ctor(SerializationInfo, StreamingContext)`: binary serialization, obsolete in .NET (SYSLIB0051)

Mapped (26): `.ctor()`, `.ctor(string)`, `BackColor`, `Checked`, `Collapse()`, `Collapse(bool)`, `EnsureVisible()`, `Expand()`, `ExpandAll()`, `ForeColor`, `FullPath`, `ImageIndex`, `ImageKey`, `IsExpanded`, `Level`, `Nodes`, `Parent`, `SelectedImageIndex`, `SelectedImageKey`, `StateImageIndex`, `StateImageKey`, `Tag`, `Text`, `Toggle()`, `ToolTipText`, `TreeView`

#### `TreeNodeCollection`

mapped: → `TreeNodeCollection`; missing ones: Lists, trees and image lists (#765)

Missing (18):

- `Contains(TreeNode)`, `ContainsKey(string)`, `CopyTo(Array, int)`, `Find(string, bool)`, `IndexOfKey(string)`, `IsReadOnly`, `RemoveByKey(string)`
- `Add(string, string)`, `Add(string, string, int)`, `Add(string, string, int, int)`, `Add(string, string, string)`, `Add(string, string, string, string)`, `Insert(int, string, string)`, `Insert(int, string, string, int)`, `Insert(int, string, string, int, int)`, `Insert(int, string, string, string)`, `Insert(int, string, string, string, string)`: NativeForms has it with other parameters or not overridable
- `this[int] (set)`: an assignment: NativeForms has no setter

Mapped (13): `Add(TreeNode)`, `Add(string)`, `AddRange(params TreeNode[])`, `Clear()`, `Count`, `GetEnumerator()`, `IndexOf(TreeNode)`, `Insert(int, TreeNode)`, `Insert(int, string)`, `Remove(TreeNode)`, `RemoveAt(int)`, `this[int]`, `this[string]`

#### `TreeNodeConverter`

missing: no `TreeNodeConverter` in NativeForms; missing ones: Lists, trees and image lists (#765)

Missing (1): every member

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

#### `TreeView`

mapped: → `TreeView`; missing ones: Lists, trees and image lists (#765)

Missing (11):

- `BeginUpdate()`, `EndUpdate()`, `GetItemRenderStyles(TreeNode, int)`, `GetNodeCount(bool)`, `HitTest(Point)`, `HitTest(int, int)`, `Sort()`, `Sorted`, `TopNode`, `TreeViewNodeSorter`, `VisibleCount`

Mapped (68): `.ctor()`, `AfterCheck`, `AfterCollapse`, `AfterExpand`, `AfterLabelEdit`, `AfterSelect`, `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `BeforeCheck`, `BeforeCollapse`, `BeforeExpand`, `BeforeLabelEdit`, `BeforeSelect`, `BorderStyle`, `CheckBoxes`, `CollapseAll()`, `DrawMode`, `DrawNode`, `ExpandAll()`, `FullRowSelect`, `GetNodeAt(Point)`, `GetNodeAt(int, int)`, `HideSelection`, `HotTracking`, `ImageIndex`, `ImageKey`, `ImageList`, `Indent`, `ItemDrag`, `ItemHeight`, `LabelEdit`, `LineColor`, `NodeMouseClick`, `NodeMouseDoubleClick`, `NodeMouseHover`, `Nodes`, `OnAfterCheck(TreeViewEventArgs)`, `OnAfterCollapse(TreeViewEventArgs)`, `OnAfterExpand(TreeViewEventArgs)`, `OnAfterLabelEdit(NodeLabelEditEventArgs)`, `OnAfterSelect(TreeViewEventArgs)`, `OnBeforeCheck(TreeViewCancelEventArgs)`, `OnBeforeCollapse(TreeViewCancelEventArgs)`, `OnBeforeExpand(TreeViewCancelEventArgs)`, `OnBeforeLabelEdit(NodeLabelEditEventArgs)`, `OnBeforeSelect(TreeViewCancelEventArgs)`, `OnDrawNode(DrawTreeNodeEventArgs)`, `OnItemDrag(ItemDragEventArgs)`, `OnNodeMouseClick(TreeNodeMouseClickEventArgs)`, `OnNodeMouseDoubleClick(TreeNodeMouseClickEventArgs)`, `OnNodeMouseHover(TreeNodeMouseHoverEventArgs)`, `OnRightToLeftLayoutChanged(EventArgs)`, `Padding`, `PaddingChanged`, `Paint`, `PathSeparator`, `RightToLeftLayout`, `RightToLeftLayoutChanged`, `Scrollable`, `SelectedImageIndex`, `SelectedImageKey`, `SelectedNode`, `ShowLines`, `ShowNodeToolTips`, `ShowPlusMinus`, `ShowRootLines`, `StateImageList`, `TextChanged`

#### `TreeViewAction`

missing: no `TreeViewAction` in NativeForms; missing ones: Lists, trees and image lists (#765)

Missing (5): every member

#### `TreeViewCancelEventArgs`

mapped: → `TreeViewCancelEventArgs`; missing ones: Lists, trees and image lists (#765)

Missing (2):

- `Action`
- `.ctor(TreeNode, bool, TreeViewAction)`: NativeForms' constructors take other arguments

Mapped (1): `Node`

#### `TreeViewCancelEventHandler`

mapped: → `System.EventHandler<TreeViewCancelEventArgs>`

#### `TreeViewDrawMode`

mapped: → `TreeViewDrawMode`

Mapped (3): every member

#### `TreeViewEventArgs`

mapped: → `TreeViewEventArgs`; missing ones: Lists, trees and image lists (#765)

Missing (2):

- `Action`
- `.ctor(TreeNode, TreeViewAction)`: NativeForms' constructors take other arguments

Mapped (2): `.ctor(TreeNode)`, `Node`

#### `TreeViewEventHandler`

mapped: → `System.EventHandler<TreeViewEventArgs>`

#### `TreeViewHitTestInfo`

missing: no `TreeViewHitTestInfo` in NativeForms; missing ones: Lists, trees and image lists (#765)

Missing (3): every member

#### `TreeViewHitTestLocations`

missing: no `TreeViewHitTestLocations` in NativeForms; missing ones: Lists, trees and image lists (#765)

Missing (11): every member

#### `TreeViewImageIndexConverter`

missing: no `TreeViewImageIndexConverter` in NativeForms; missing ones: Lists, trees and image lists (#765)

Missing (1): every member

#### `TreeViewImageKeyConverter`

missing: no `TreeViewImageKeyConverter` in NativeForms; missing ones: Lists, trees and image lists (#765)

Missing (1): every member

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

#### `UICuesEventHandler`

mapped: → `System.EventHandler<UICuesEventArgs>`

#### `UnhandledExceptionMode`

mapped: → `UnhandledExceptionMode`

Mapped (3): every member

#### `UpDownBase`

mapped: → `UpDownBase`; missing ones: Remaining controls and types (#771)

Missing (11):

- `ChangingText`, `DockPadding`, `OnChanged(object, EventArgs)`, `OnTextBoxKeyDown(object, KeyEventArgs)`, `OnTextBoxKeyPress(object, KeyPressEventArgs)`, `OnTextBoxLostFocus(object, EventArgs)`, `OnTextBoxResize(object, EventArgs)`, `OnTextBoxTextChanged(object, EventArgs)`
- `Select(int, int)`: NativeForms has it with other parameters
- `.ctor()`: NativeForms' constructors are protected
- `UserEdit (set)`: an assignment: NativeForms has no setter

Rewritten (2):

- `AutoScrollMargin`, `AutoScrollMinSize`: dropped: Only counts while AutoScroll is on, which WinForms hides on an up-down control: it does not scroll its own content.

Mapped (18): `AutoSizeChanged`, `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `BorderStyle`, `DownButton()`, `InterceptArrowKeys`, `MouseEnter`, `MouseHover`, `MouseLeave`, `MouseMove`, `PreferredHeight`, `ReadOnly`, `TextAlign`, `UpButton()`, `UpDownAlign`, `UpdateEditText()`, `UserEdit`, `ValidateEditText()`

#### `UpDownEventArgs`

missing: no `UpDownEventArgs` in NativeForms; missing ones: Remaining controls and types (#771)

Missing (2): every member

#### `UpDownEventHandler`

missing: no `System.EventHandler<UpDownEventArgs>` in NativeForms; missing ones: Remaining controls and types (#771)

#### `UserControl` (2)

mapped: → `UserControl`

Mapped (8): every member; used: `Load` (1)

#### `VScrollBar`

mapped: → `VScrollBar`

Mapped (2): every member

#### `VScrollProperties`

mapped: → `VScrollProperties`; missing ones: Control, form and layout members (#770)

Missing (1):

- `.ctor(ScrollableControl)`

#### `ValidationConstraints`

mapped: → `ValidationConstraints`

Mapped (6): every member

#### `View`

mapped: → `ListViewView`

Mapped (5): every member

#### `WebBrowser`

mapped: → `WebView`; missing ones: WebBrowser and the HTML document (#544)

Missing (32):

- `CanGoBackChanged`, `CanGoForwardChanged`, `Document`, `DocumentStream`, `DocumentType`, `EncryptionLevel`, `EncryptionLevelChanged`, `GoHome()`, `GoSearch()`, `IsBusy`, `IsOffline`, `ObjectForScripting`, `OnCanGoBackChanged(EventArgs)`, `OnCanGoForwardChanged(EventArgs)`, `OnEncryptionLevelChanged(EventArgs)`, `OnFileDownload(EventArgs)`, `OnStatusTextChanged(EventArgs)`, `ReadyState`, `ShowPageSetupDialog()`, `ShowPrintDialog()`, `ShowPrintPreviewDialog()`, `ShowPropertiesDialog()`, `ShowSaveAsDialog()`, `StatusText`, `StatusTextChanged`, `Version`
- `Navigate(Uri, bool)`, `Navigate(Uri, string)`, `Navigate(Uri, string, byte[], string)`, `Navigate(string, bool)`, `Navigate(string, string)`, `Navigate(string, string, byte[], string)`: NativeForms has it with other parameters

Rewritten (3):

- `ScriptErrorsSuppressed`: translated: As in Windows Forms it silences every dialog the page opens (alert, confirm, prompt); script errors themselves never show a dialog in these engines.
- `Refresh(WebBrowserRefreshOption)`: translated: Reloads the page; the refresh options are not passed.
- `DocumentText`: translated: Setting it shows the HTML; the engines hand a document's text out only asynchronously (ExecuteScriptAsync).

Mapped (31): `.ctor()`, `AllowNavigation`, `AllowWebBrowserDrop`, `CanGoBack`, `CanGoForward`, `DocumentCompleted`, `DocumentTitle`, `DocumentTitleChanged`, `FileDownload`, `GoBack()`, `GoForward()`, `IsWebBrowserContextMenuEnabled`, `Navigate(Uri)`, `Navigate(string)`, `Navigated`, `Navigating`, `NewWindow`, `OnDocumentCompleted(WebBrowserDocumentCompletedEventArgs)`, `OnDocumentTitleChanged(EventArgs)`, `OnNavigated(WebBrowserNavigatedEventArgs)`, `OnNavigating(WebBrowserNavigatingEventArgs)`, `OnNewWindow(CancelEventArgs)`, `OnProgressChanged(WebBrowserProgressChangedEventArgs)`, `Padding`, `PaddingChanged`, `Print()`, `ProgressChanged`, `ScrollBarsEnabled`, `Stop()`, `Url`, `WebBrowserShortcutsEnabled`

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

#### `WebBrowserNavigatingEventArgs`

mapped: → `WebViewNavigatingEventArgs`

Rewritten (1):

- `Url`: a `Uri` of the address `WebView` passes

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

#### `IWindowsFormsEditorService`

out of scope: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

Out of scope (3):

- `CloseDropDown()`, `DropDownControl(Control)`, `ShowDialog(Form)`: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

#### `PropertyTab`

out of scope: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

Out of scope (12):

- `.ctor()`, `Bitmap`, `CanExtend(object)`, `Components`, `Dispose()`, `Dispose(bool)`, `GetDefaultProperty(object)`, `GetProperties(ITypeDescriptorContext, object, Attribute[])`, `GetProperties(object)`, `GetProperties(object, Attribute[])`, `HelpKeyword`, `TabName`: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

#### `ToolStripItemDesignerAvailability`

out of scope: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

Out of scope (6):

- `All`, `ContextMenuStrip`, `MenuStrip`, `None`, `StatusStrip`, `ToolStrip`: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

#### `ToolStripItemDesignerAvailabilityAttribute`

out of scope: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

Out of scope (4):

- `.ctor()`, `.ctor(ToolStripItemDesignerAvailability)`, `Default`, `ItemAdditionVisibility`: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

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

Mapped (2): `Count` (1), `GetEnumerator()`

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

#### `VisualStyleElement`

missing: no `VisualStyleElement` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (4): every member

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

#### `VisualStyleElement.Window`

missing: no `Window` in NativeForms; missing ones: Visual styles and control renderers (#763)

#### `VisualStyleElement.Window.Caption`

missing: no `Caption` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (3): every member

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

#### `VisualStyleRenderer`

missing: no `VisualStyleRenderer` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (41): every member

#### `VisualStyleState`

missing: no `VisualStyleState` in NativeForms; missing ones: Visual styles and control renderers (#763)

Missing (4): every member
