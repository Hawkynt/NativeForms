# Hawkynt.NativeForms.WinForms

[![NuGet](https://img.shields.io/nuget/v/Hawkynt.NativeForms.WinForms)](https://www.nuget.org/packages/Hawkynt.NativeForms.WinForms/)
[![NuGet downloads](https://img.shields.io/nuget/dt/Hawkynt.NativeForms.WinForms)](https://www.nuget.org/packages/Hawkynt.NativeForms.WinForms/)
[![License](https://img.shields.io/badge/license-LGPL--3.0--or--later-blue)](https://www.gnu.org/licenses/lgpl-3.0.html)
[![CI](https://img.shields.io/github/actions/workflow/status/Hawkynt/NativeForms/ci.yml?branch=main&label=CI)](https://github.com/Hawkynt/NativeForms/actions/workflows/ci.yml)

> WinForms members NativeForms controls do not carry themselves, as C# extension members and shim types on top of the toolkit, for projects imported from WinForms.

## 📦 Installation

```bash
dotnet add package Hawkynt.NativeForms.WinForms
```

You rarely add it by hand: the [NativeForms designer](https://www.nuget.org/packages/Hawkynt.NativeForms.Designer/) adds the reference when it imports a WinForms project whose code uses one of these members, and leaves it out otherwise.

## ✨ Features

- WinForms members keep their WinForms shape (`form.UseWaitCursor = true;`), so imported code compiles unchanged.
- `Control.Region`: kept on the control and read back; no backend shapes the control by it yet, so it stays rectangular.
- `Control.LogicalToDeviceUnits(int | Size)`: the toolkit's `LogicalToDevice` under the WinForms name.
- C# 14 extension members on the toolkit's own types, and small view types where WinForms groups members into an object (`FlatAppearance`); no subclasses of the controls.
- State an extension property needs lives in the control's lazy appearance slot (`AttachedProperty<T>`): a control that never uses the member pays nothing.
- GDI+ painting (`Hawkynt.NativeForms.WinForms.Drawing`): a `Graphics` over the toolkit's `IGraphics` with `Pen`, `Brush`/`SolidBrush`/`LinearGradientBrush`, `HatchBrush` (all 53 styles), `TextureBrush`, `PathGradientBrush`, `Brushes`, `Pens`, `SystemBrushes`, `SystemPens`, theme-backed `SystemColors`, `StringFormat`, `GraphicsPath`, `Matrix`, `Region`, `TextRenderer` and `ControlPaint`, so imported `Paint`, `DrawItem` and `OnPaint` code draws natively on every backend. World transforms (text and images rotate and shear with them), clipping (with `ExcludeClip` holes), `Save`/`Restore`, paths with holes, `Graphics.FromImage` over an off-screen `Bitmaps.Create` bitmap and `MeasureCharacterRanges` are honoured; a repaint with the same pens and brushes allocates nothing.
- `ImageAttributes` on `DrawImage`: colour key, `ColorMap` remap tables, `ColorMatrix` (with the grey options), gamma and threshold, per `ColorAdjustType`, recoloured once and reused while nothing changes.
- GDI+'s `Font` members on the toolkit's immutable font: `Name`, `Size`, `Bold`, `Italic`, `Height` and `GetHeight` (the line the backend measures), `Clone`, `Dispose` and `FontFamily`; a `FontFamily` shim with the platform's generic faces that builds toolkit fonts and knows the font's own em, ascent, descent and line spacing.
- WinForms' `DrawText(TextFormatFlags)` on the list view's owner-draw arguments (`DrawListViewItemEventArgs`, `DrawListViewSubItemEventArgs`, `DrawListViewColumnHeaderEventArgs`): the flags' alignment places the text.
- GDI+'s image members on the toolkit's `IImage`: `IImage.FromFile`/`FromStream` (decoded in-house), `Clone`, `GetPixel` and, on a `Bitmaps.Create` bitmap, `SetPixel`.
- Custom dash patterns: `Pen.DashPattern` and `DashOffset` cut every stroke into dashes in multiples of the width.
- `ImageAnimator`: handlers hear each frame change of an animated image, so a paint handler that draws it repaints in step.
- Path points and types as GDI+ has them, curves and markers kept: `PathTypes`, `PathData`, a `GraphicsPath` built from points and types, `GraphicsPathIterator`, `Flatten`, `Reverse`, `Warp`, `Widen` with every cap, join, dash and inset, and the `IsOutlineVisible` hit test.
- Font collections: `InstalledFontCollection` and `FontFamily.Families` list what the platform has installed, `PrivateFontCollection` brings fonts along from files or memory.
- GDI+'s converters without reflection: `FontConverter`, `ImageConverter`, `IconConverter`, `ImageFormatConverter`, with GDI+'s texts and bytes.
- `new Bitmap(width, height, stride, format, scan0)` as `Bitmaps.Create`: what the code writes into the memory shows when the bitmap is next drawn or read; call `Bitmaps.Refresh(bitmap)` before a control repaints it. `new Bitmap(type, resource)` as `Bitmaps.FromResource`.
- Text as a path: `GraphicsPath.AddString` turns text into the font's own outlines, wrapped, aligned, trimmed, set with tab stops, hotkeys and underlines as GDI+ does it, from TrueType and PostScript fonts.
- `BeginContainer`/`EndContainer`, curves by segment, span overloads, `MeasureString` with the characters and lines that fit, and every `DrawImage`: onto three points, a part in any unit, with a `DrawImageAbort` or an `Effect`.
- Line caps: GDI+'s anchors, `CustomLineCap` and `AdjustableArrowCap`, and the parallel lines of a `CompoundArray`, drawn and widened.
- `Region.GetRegionData` and `new Region(data)` in GDI+'s own byte format, and `Region.Equals` by area.
- GDI+'s icons: `new Icon(file, stream or icon[, size])` as `Icons`, `ToBitmap`, and every image's `Size`, `Tag` and resolution.
- `LockBits`/`UnlockBits` with `BitmapData` in GDI+'s byte layout, in every `PixelFormat` GDI+ keeps a bitmap in, from 1-bit indexed to 64-bit.
- GDI+'s palettes: `ColorPalette` with the fixed halftones and `CreateOptimalPalette`, `Image.Palette`, indexed bitmaps, and `ConvertFormat` with every `DitherType`, with GDI+'s own pixels; `WithFormat` and `WithPalette` for a changed copy of any image (assigned by the importer).
- `Image.Save` as PNG, JPEG, BMP (alpha kept), GIF, TIFF or an icon, encoded in-house, with GDI+'s `ImageFormat`, or with an `ImageCodecInfo` and `EncoderParameters`: JPEG quality and lossless turns, TIFF compression and colour depth, `SaveAdd` for pages and frames.
- What a loaded image knows: `RawFormat`, `Flags`, its frames (`GetFrameCount`, `SelectActiveFrame`) and its Exif, TIFF, GIF and PNG `PropertyItems`, which can be read, set and saved.
- `BufferedGraphics` for code that buffers a frame by hand: an off-screen bitmap rendered onto the surface.
- `LateBound` for code converted from Visual Basic: `Object` values compare by the types they have at run time, as `Option Strict Off` did, without reflection.
- `SystemFonts`: every role is the theme's user interface font.
- GDI+'s image edits as copies: `RotateFlip` and `MakeTransparent` (assigned by the importer), `Clone(rectangle, format)` and `GetThumbnailImage`.
- GDI+'s image effects (`System.Drawing.Imaging.Effects`): blur, sharpen, tint, levels, colour balance, brightness and contrast, the eight curves, lookup tables and colour matrices, with GDI+'s own pixels; `ApplyEffect` on a `Bitmaps.Create` bitmap, `WithEffect` for a changed copy of any image (assigned by the importer).
- `PrinterSettings.IsDirectPrintingSupported` for an image or a format: always `false`, as every page is drawn by the document.
- `WebBrowser`'s members on the toolkit's `WebView`: `ReadyState`, `EncryptionLevel`, `IsOffline`, `GoHome`, `GoSearch`, `Navigate` into a new window, a named frame or with a request, the engine's `Version`, and the print, page setup, properties and save dialogs.
- `WebBrowser.Document` and its HTML objects (`HtmlDocument`, `HtmlElement`, `HtmlWindow`, `HtmlHistory`, the collections and event arguments) over the page's scripts, and `DocumentText`, `DocumentStream`, `DocumentType`.
- `Graphics.FromHwnd`: a control's surface by its handle, or an off-screen one that measures text for any other handle.
- Visual styles (`Hawkynt.NativeForms.WinForms.Drawing.VisualStyles`): WinForms' `VisualStyleElement` catalogue and a `VisualStyleRenderer` that draws each element through the toolkit's theme parts and colours, with text, fonts, sizes and margins from the theme, so owner-drawn buttons, fields, tabs and task-dialog panels look native on every backend.
- Control renderers (`ButtonRenderer`, `CheckBoxRenderer`, `RadioButtonRenderer`, `GroupBoxRenderer`, `TextBoxRenderer`, `ComboBoxRenderer`, `ProgressBarRenderer`, `ScrollBarRenderer`, `TabRenderer`, `TrackBarRenderer`) that draw each part through the toolkit's theme parts, with captions and focus cues in the theme's colours.
- The .NET Framework menus' members on their successors (`MenuStrip`, `ContextMenuStrip`, `ToolStripMenuItem`): `IsParent`, `Mnemonic`, `DefaultItem` in the bold menu font, `MdiList` and `MdiListItem`, `GetMainMenu`, `GetContextMenu`, `CloneMenu`, and `MergeMenu`/`FindMergePosition` with the .NET Framework's merge rules over `MergeAction` and `MergeIndex`.
- The .NET Framework status bar's `StatusBarPanelAutoSize`, `StatusBarPanelBorderStyle` and `StatusBarPanelStyle` enums, which translated panel code reads back, and `MinWidth` on `ToolStripStatusLabel`: the narrowest a fixed-width label gets.
- The .NET Framework tool bar's `Appearance`, `TextAlign` (each item's `TextImageRelation`) and `ButtonSize` (every button's size) on `ToolStrip`, with the `ToolBarAppearance`, `ToolBarTextAlign` and `ToolBarButtonStyle` enums.
- `SynchronizeInvoke`: a control as the `ISynchronizeInvoke` that `SynchronizingObject` of a `System.Timers.Timer`, `FileSystemWatcher` or `Process` takes, so their events come on the UI thread (assigned by the importer).
- `BindableComponent`, the base of an own component with `DataBindings` and a `BindingContext`, and `BaseCollection`, the base of a read-only collection over an `ArrayList`.
- `SystemIcons.GetStockIcon`: the platform's own icon where `SystemIcons` has one for the stock icon, the application icon otherwise, at 16 pixels with `SmallIcon` or the size asked for.
- The .NET Framework `DataGrid`'s members on its successor, `DataGridView`: `DataGridCell`, `GridLineStyle` with `DataGridLineStyle`, `HitTest(Point)`, `GetCellBounds(DataGridCell)`, `GetCurrentCellBounds`, `BeginEdit`/`EndEdit` with a column, `IsSelected`, `UnSelect`, `IsExpanded` and a column's `MappingName`, which binds it to the field of a `DataTable`.
- `DataGrid`, `DataGridTableStyle`, `DataGridColumnStyle`, `DataGridTextBoxColumn` and `DataGridBoolColumn` of the .NET Framework for code that derives from them or uses the caption, per-grid sorting, `ListManager`, the scroll bars, related tables or several table styles: a `DataGridView` whose column styles paint, read, edit and commit their own cells. Rows with related rows expand to show links to them (`Expand`, `NavigateTo`, `NavigateBack`), with the rows navigated from as parent rows under the caption.
- `StatusBarCompat.AddPanelClick`: the .NET Framework's `StatusBar.PanelClick` on a `StatusStrip`, for every mouse button, with `StatusBarPanelClickEventArgs`.
- `ToImage` and `SaveAsImage` on every owner-drawn control, in its own size or laid out anew in another: the picture export of FrameworkExtensions' charts and diagrams.
- `List<T>`'s methods (`Find`, `RemoveAll`, `Sort`, `ConvertAll`, …) for the toolkit's own collections, in `Hawkynt.NativeForms.WinForms.Collections`.
- No reflection: trim- and NativeAOT-safe.

## 🚀 Quick start

```csharp
using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Drawing;           // TextFormatFlags, shared with the toolkit's strip renderers
using Hawkynt.NativeForms.WinForms;
using Hawkynt.NativeForms.WinForms.Drawing;

form.UseWaitCursor = true;   // the form and every child show the wait cursor
form.UseWaitCursor = false;  // each gets its own cursor back

go.FlatAppearance.BorderSize = 0;                       // WinForms' shape for go.FlatBorderSize
go.FlatAppearance.MouseOverBackColor = Color.AliceBlue; // and for go.FlatMouseOverBackColor

// A converted Paint handler: GDI+'s shape on the toolkit's IGraphics.
panel.Paint += (sender, e) => {
  using var g = new Graphics(e.Graphics);
  using var pen = new Pen(Color.Blue, 2);
  g.FillRectangle(Brushes.Red, new Rectangle(4, 4, 40, 20));
  g.DrawLine(pen, 4, 30, 44, 30);
  TextRenderer.DrawText(g, "&Save", font, new Rectangle(4, 34, 80, 20), Color.Black, TextFormatFlags.VerticalCenter);
};
```

## 📚 API reference

<!-- API:BEGIN generated by Hawkynt/RepositoryTemplate/package-readme — edit the XML docs in source, not here -->

Every public and protected member of all 437 types, generated from the built assembly and its XML documentation, is in [REFERENCE.md](https://github.com/Hawkynt/NativeForms/blob/main/NativeForms.WinForms/REFERENCE.md).

<!-- API:END -->

## 🔌 Dependencies

- [Hawkynt.NativeForms](https://www.nuget.org/packages/Hawkynt.NativeForms/)

## ⚠️ Limitations

- GDI+ drawing is approximated where `IGraphics` has no counterpart: a `Region` is a set of rectangles (a path's is its box), and clipping to one clips to its bounds less the gaps between them; a `LinearGradientBrush` of two colours fills rectangles horizontally or vertically (whichever is nearer its angle) and other shapes in its middle colour, while one with a `Blend` (or a triangle or bell shape), several `InterpolationColors`, a transform or a mirrored `WrapMode` fills every shape at its own angle, tiled beyond its rectangle; pen caps and joins, compositing and quality settings are kept but change nothing. An off-screen bitmap is opaque and starts white rather than transparent, and only one made by `Bitmaps.Create` (an imported `new Bitmap(width, height)`) can be drawn on; a character range over several lines measures as the box around its parts. `Graphics.FromHdc` is not offered (a device context is a Win32 handle); the importer keeps code that uses it under `#if WINFORMS_ORIGINAL`. A `Graphics` around a control's `CreateGraphics()` (`ControlGraphics`) disposes it with itself; off Win32 its drawing shows at the control's next repaint.
- GDI+ drawing is approximated where `IGraphics` has no counterpart: a clip `Region` is its bounding rectangle; a `LinearGradientBrush` fills rectangles horizontally or vertically (whichever is nearer its angle) and other shapes in its middle colour; pen caps, joins, alignment and miter limit, compositing and quality settings are kept but change nothing, and a pen transform only scales the stroke width. An off-screen bitmap is opaque and starts white rather than transparent, and only one made by `Bitmaps.Create` (an imported `new Bitmap(width, height)`) can be drawn on; a character range over several lines measures as the box around its parts. `Graphics.FromHwnd`/`FromHdc` are not offered; the importer keeps code that uses them under `#if WINFORMS_ORIGINAL`. A `Graphics` around a control's `CreateGraphics()` (`ControlGraphics`) disposes it with itself; off Win32 its drawing shows at the control's next repaint.
- Only members the WinForms importer maps to the compatibility tier are here; see [winforms-import.md](https://github.com/Hawkynt/NativeForms/blob/main/docs/winforms-import.md) for the tier of every member.

## ❤️ Support

If this project saves you time or money, consider supporting its development:

[![GitHub Sponsors](https://img.shields.io/badge/GitHub-Sponsor-EA4AAA?logo=githubsponsors)](https://github.com/sponsors/Hawkynt)
[![PayPal](https://img.shields.io/badge/PayPal-Donate-00457C?logo=paypal)](https://www.paypal.me/hawkynt)

## 📜 License

The code is licensed under LGPL-3.0-or-later — see the repository [LICENSE](https://github.com/Hawkynt/NativeForms/blob/main/LICENSE).
