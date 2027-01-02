namespace Hawkynt.NativeForms.Design;

// The GDI+ table (#470). docs/winforms-import.md lists it by area (NATIVEFORMS_REGENERATE_DOCS=1 rewrites it).
public sealed partial class GdiPlusMapping {
  /// <summary>The mapping NativeForms ships.</summary>
  public static GdiPlusMapping Default { get; } = new(CreateTypes());

  private static GdiPlusMemberMap Ok(string member, string area) => new(member, WinFormsTier.Compat, area);

  private static GdiPlusMemberMap Native(string member, string area) => new(member, WinFormsTier.Native, area);

  /// <summary>Why the CMYK output channel members of ImageAttributes have no counterpart.</summary>
  internal const string NoCmyk = "CMYK output channels and ICC colour profiles have no counterpart: every backend draws in RGB.";

  /// <summary>Why a member that takes or makes a Win32 GDI handle has no counterpart.</summary>
  internal const string ScreenDrawing = "Reversible (XOR) drawing straight onto the screen, outside any window: Wayland and macOS give no client the screen to draw on, so a rubber band is drawn on the control's own canvas and repainted away.";

  internal const string Win32Handles = "A Win32 GDI handle (HDC, HFONT, LOGFONT, HBITMAP, HICON, HRGN, HBRUSH, HPALETTE) has no counterpart: each backend owns its native objects.";

  /// <summary>Why metafile members and types have no counterpart.</summary>
  internal const string NoMetafiles = "Metafiles (EMF, WMF) are recordings of Windows GDI calls; NativeForms draws through each platform's own graphics and plays none back.";

  /// <summary>Why drawing on or capturing the screen outside a window has no counterpart.</summary>
  internal const string NoScreen = "Drawing on or capturing the screen outside the application's windows has no counterpart: Wayland and macOS let an application draw only in its own windows.";

  /// <summary>Why device-context state and cached device bitmaps have no counterpart.</summary>
  internal const string NoDeviceContext = "GDI device-context state and device-dependent cached bitmaps have no counterpart: each backend owns its drawing state.";

  /// <summary>Why designer adornments and toolbox pictures have no counterpart.</summary>
  internal const string NoDesignerChrome = "A Visual Studio designer adornment or toolbox picture; the NativeForms designer draws its own.";

  /// <summary>Why icons inside executables have no counterpart.</summary>
  internal const string NoExecutableIcons = "Icons inside executables and DLLs are Win32 resources; IImage.ExtractAssociatedIcon gives a file's own icon on every platform.";

  /// <summary>Why digit substitution has no counterpart.</summary>
  internal const string NoDigitSubstitution = "Digits are shaped by the platform's text engine for the user's locale; there is no per-string substitution to set.";

  /// <summary>Why <c>StringUnit</c> has no counterpart.</summary>
  internal const string NoStringUnit = "No public member takes a StringUnit: text is measured and drawn in pixels.";

  /// <summary>The notes of members and types that are out of scope for good, not merely unsupported yet.</summary>
  internal static readonly HashSet<string> OutOfScopeNotes = [Win32Handles, NoCmyk, NoMetafiles, NoScreen, NoDeviceContext, NoDesignerChrome, NoExecutableIcons, NoDigitSubstitution, NoStringUnit];

  private static GdiPlusMemberMap No(string member, string area, string note) => new(member, WinFormsTier.Unsupported, area, note);

  private static IEnumerable<GdiPlusTypeMap> CreateTypes() => [
    new("System.Drawing.Graphics", "Hawkynt.NativeForms.WinForms.Drawing.Graphics", "shapes") {
      Note = "Wraps the handler's IGraphics once per call (`using var g = new Graphics(e.Graphics)`). Coordinates are rounded to device pixels; an outline covers Width + 1 by Height + 1 pixels as in GDI+. The clip is a rectangle less the rectangles ExcludeClip cuts out of it; MeasureCharacterRanges measures ranges on the lines DrawString lays out; FromImage draws on a bitmap from Bitmaps.Create.",
      Members = [
        Ok("Clear", "shapes"),
        Ok("DrawArc", "shapes"),
        Ok("DrawBezier", "shapes"),
        Ok("DrawBeziers", "shapes"),
        Ok("DrawClosedCurve", "shapes"),
        Ok("DrawCurve", "shapes"),
        Ok("DrawEllipse", "shapes"),
        Ok("DrawLine", "shapes"),
        Ok("DrawLines", "shapes"),
        Ok("DrawPie", "shapes"),
        Ok("DrawPolygon", "shapes"),
        Ok("DrawRectangle", "shapes"),
        Ok("DrawRectangles", "shapes"),
        Ok("DrawRoundedRectangle", "shapes"),
        Ok("FillClosedCurve", "shapes"),
        Ok("FillEllipse", "shapes"),
        Ok("FillPie", "shapes"),
        Ok("FillPolygon", "shapes"),
        Ok("FillRectangle", "shapes"),
        Ok("FillRectangles", "shapes"),
        Ok("FillRoundedRectangle", "shapes"),
        Ok("FillRegion", "shapes"),
        Ok("DrawString", "text"),
        Ok("MeasureString", "text"),
        Ok("MeasureCharacterRanges", "text"),
        Ok("DrawIcon", "images"),
        Ok("DrawIconUnstretched", "images"),
        Ok("DrawImage", "images"),
        Ok("DrawImageUnscaled", "images"),
        Ok("DrawImageUnscaledAndClipped", "images"),
        No("EnumerateMetafileProc", "images", NoMetafiles),
        No("DrawCachedBitmap", "images", NoDeviceContext),
        Ok("DrawPath", "paths"),
        Ok("FillPath", "paths"),
        Ok("Transform", "transforms"),
        Ok("TranslateTransform", "transforms"),
        Ok("ScaleTransform", "transforms"),
        Ok("RotateTransform", "transforms"),
        Ok("MultiplyTransform", "transforms"),
        Ok("ResetTransform", "transforms"),
        Ok("PageUnit", "transforms"),
        Ok("PageScale", "transforms"),
        Ok("TransformElements", "transforms"),
        Ok("TransformPoints", "transforms"),
        Ok("Clip", "clipping"),
        Ok("ClipBounds", "clipping"),
        Ok("VisibleClipBounds", "clipping"),
        Ok("IsClipEmpty", "clipping"),
        Ok("IsVisibleClipEmpty", "clipping"),
        Ok("SetClip", "clipping"),
        Ok("ResetClip", "clipping"),
        Ok("IntersectClip", "clipping"),
        Ok("TranslateClip", "clipping"),
        Ok("IsVisible", "clipping"),
        Ok("ExcludeClip", "clipping"),
        Ok("SmoothingMode", "compositing"),
        Ok("TextRenderingHint", "compositing"),
        Ok("InterpolationMode", "compositing"),
        Ok("CompositingQuality", "compositing"),
        Ok("CompositingMode", "compositing"),
        Ok("PixelOffsetMode", "compositing"),
        Ok("TextContrast", "compositing"),
        Ok("RenderingOrigin", "compositing"),
        Ok("Save", "state"),
        Ok("Restore", "state"),
        Ok("BeginContainer", "state"),
        Ok("EndContainer", "state"),
        Ok("Flush", "state"),
        Ok("Dispose", "state"),
        Ok("DpiX", "state"),
        Ok("DpiY", "state"),
        Ok("GetNearestColor", "state"),
        No("FromHdc", "state", Win32Handles),
        Ok("FromHwnd", "state"),
        Ok("FromImage", "state"),
        No("GetHdc", "state", Win32Handles),
        No("ReleaseHdc", "state", Win32Handles),
        No("GetHalftonePalette", "state", Win32Handles),
        No("CopyFromScreen", "state", NoScreen),
        No("EnumerateMetafile", "state", NoMetafiles),
        No("AddMetafileComment", "state", NoMetafiles),
        No("GetContextInfo", "state", NoDeviceContext),
      ],
    },
    new("System.Drawing.Pen", "Hawkynt.NativeForms.WinForms.Drawing.Pen", "pens and brushes") {
      Note = "Holds no native resource; `using` blocks and Dispose stay and do nothing. A DashPattern (DashStyle.Custom) is cut into solid dashes in multiples of the width, from DashOffset, the phase running on across corners; dashes end flat. A pen transform scales the stroke width by its area; Alignment and MiterLimit are kept, strokes centred; GraphicsPath.Widen honours both. Anchors, custom caps and the lines of a CompoundArray are drawn as filled outlines.",
      Members = [
        Ok("Color", "pens and brushes"),
        Ok("Width", "pens and brushes"),
        Ok("Brush", "pens and brushes"),
        Ok("DashStyle", "pens and brushes"),
        Ok("StartCap", "pens and brushes"),
        Ok("EndCap", "pens and brushes"),
        Ok("LineJoin", "pens and brushes"),
        Ok("SetLineCap", "pens and brushes"),
        Ok("Clone", "pens and brushes"),
        Ok("Dispose", "pens and brushes"),
        Ok("Alignment", "pens and brushes"),
        Ok("CompoundArray", "pens and brushes"),
        Ok("CustomEndCap", "pens and brushes"),
        Ok("CustomStartCap", "pens and brushes"),
        Ok("DashPattern", "pens and brushes"),
        Ok("DashOffset", "pens and brushes"),
        Ok("DashCap", "pens and brushes"),
        Ok("MiterLimit", "pens and brushes"),
        Ok("PenType", "pens and brushes"),
        Ok("Transform", "transforms"),
        Ok("MultiplyTransform", "transforms"),
        Ok("ResetTransform", "transforms"),
        Ok("RotateTransform", "transforms"),
        Ok("ScaleTransform", "transforms"),
        Ok("TranslateTransform", "transforms"),
      ],
    },
    new("System.Drawing.Brush", "Hawkynt.NativeForms.WinForms.Drawing.Brush", "pens and brushes") {
      Note = "Holds no native resource.",
      Members = [
        Ok("Clone", "pens and brushes"),
        Ok("Dispose", "pens and brushes"),
      ],
    },
    new("System.Drawing.SolidBrush", "Hawkynt.NativeForms.WinForms.Drawing.SolidBrush", "pens and brushes") {
      Members = [
        Ok("Color", "pens and brushes"),
        Ok("Clone", "pens and brushes"),
      ],
    },
    new("System.Drawing.Brushes", "Hawkynt.NativeForms.WinForms.Drawing.Brushes", "pens and brushes") {
      Note = "One shared, unchangeable instance per named colour.",
      AllMembers = true,
    },
    new("System.Drawing.Pens", "Hawkynt.NativeForms.WinForms.Drawing.Pens", "pens and brushes") {
      Note = "One shared, unchangeable instance per named colour.",
      AllMembers = true,
    },
    new("System.Drawing.SystemBrushes", "Hawkynt.NativeForms.WinForms.Drawing.SystemBrushes", "pens and brushes") {
      Note = "In the colour the NativeForms theme gives the system colour now.",
      AllMembers = true,
    },
    new("System.Drawing.SystemPens", "Hawkynt.NativeForms.WinForms.Drawing.SystemPens", "pens and brushes") {
      Note = "In the colour the NativeForms theme gives the system colour now.",
      AllMembers = true,
    },
    new("System.Drawing.ImageAnimator", "Hawkynt.NativeForms.WinForms.Drawing.ImageAnimator", "images") {
      Note = "One UI-thread timer raises the handlers when an animated image's time-derived frame changes; an image draws the frame its time selects, so UpdateFrames has nothing to do.",
      AllMembers = true,
    },
    new("System.Drawing.SystemIcons", "Hawkynt.NativeForms.Drawing.SystemIcons", "images") {
      Note = "The platform's own icons as shared IImages at 32 pixels: Win32 LoadIcon, the GTK icon theme, the Cocoa alert and application icons; GetStockIcon gives a new one of the nearest of them at the size asked for.",
      Members = [
        Native("Application", "images"),
        Native("Asterisk", "images"),
        Native("Error", "images"),
        Native("Exclamation", "images"),
        Native("Hand", "images"),
        Native("Information", "images"),
        Native("Question", "images"),
        Native("Shield", "images"),
        Native("Warning", "images"),
        Native("WinLogo", "images"),
        Ok("GetStockIcon", "images"),
      ],
    },
    new("System.Drawing.StockIconId", "Hawkynt.NativeForms.WinForms.Drawing.StockIconId", "images") {
      Note = "GDI+'s values; the stock icons with a SystemIcons counterpart give the platform's own icon, the rest the application icon.",
      AllMembers = true,
    },
    new("System.Drawing.StockIconOptions", "Hawkynt.NativeForms.WinForms.Drawing.StockIconOptions", "images") {
      Note = "GDI+'s values; SmallIcon gives 16 pixels, LinkOverlay and Selected are dropped.",
      AllMembers = true,
    },
    new("System.Drawing.SystemFonts", "Hawkynt.NativeForms.WinForms.Drawing.SystemFonts", "text") {
      Note = "Every role is the theme's user interface font, the one the controls draw with.",
      AllMembers = true,
    },
    new("System.Drawing.SystemColors", "Hawkynt.NativeForms.WinForms.Drawing.SystemColors", "pens and brushes") {
      Note = "In code-behind, read from the NativeForms theme (application theme, else the desktop's); colours the theme has no role for keep System.Drawing's value. `UseAlternativeColorSet` gives .NET's dark set whatever the theme is. Designer files keep System.Drawing.SystemColors.",
      AllMembers = true,
    },
    new("System.Drawing.Drawing2D.LinearGradientBrush", "Hawkynt.NativeForms.WinForms.Drawing.LinearGradientBrush", "gradients") {
      Note = "A rectangle is filled with IGraphics.FillGradient along the axis nearer the brush's angle; other shapes in the middle colour. Shaped by a blend, made of several colours, transformed or mirrored, the gradient is computed into device pixels at the brush's angle, through its transform, tiled beyond its rectangle, and fills every shape through a PixelPattern.",
      Members = [
        Ok("LinearColors", "gradients"),
        Ok("Rectangle", "gradients"),
        Ok("GammaCorrection", "gradients"),
        Ok("Clone", "gradients"),
        Ok("Blend", "gradients"),
        Ok("InterpolationColors", "gradients"),
        Ok("SetBlendTriangularShape", "gradients"),
        Ok("SetSigmaBellShape", "gradients"),
        Ok("WrapMode", "gradients"),
        Ok("Transform", "transforms"),
        Ok("MultiplyTransform", "transforms"),
        Ok("ResetTransform", "transforms"),
        Ok("RotateTransform", "transforms"),
        Ok("ScaleTransform", "transforms"),
        Ok("TranslateTransform", "transforms"),
      ],
    },
    new("System.Drawing.Drawing2D.LinearGradientMode", "Hawkynt.NativeForms.WinForms.Drawing.LinearGradientMode", "gradients") {
      Note = "The diagonal modes are drawn along the nearer axis.",
      AllMembers = true,
    },
    new("System.Drawing.Drawing2D.HatchBrush", "Hawkynt.NativeForms.WinForms.Drawing.HatchBrush", "hatches") {
      Note = "GDI+'s 8 × 8 patterns (the diagonals anti-aliased), repeated from Graphics.RenderingOrigin in device pixels through IGraphics.FillPath with a PixelPattern.",
      Members = [
        Ok("HatchStyle", "hatches"),
        Ok("ForegroundColor", "hatches"),
        Ok("BackgroundColor", "hatches"),
        Ok("Clone", "hatches"),
      ],
    },
    new("System.Drawing.Drawing2D.HatchStyle", "Hawkynt.NativeForms.WinForms.Drawing.HatchStyle", "hatches") {
      Note = "All 53 styles, with GDI+'s values.",
      AllMembers = true,
    },
    new("System.Drawing.TextureBrush", "Hawkynt.NativeForms.WinForms.Drawing.TextureBrush", "hatches") {
      Note = "The image's pixels (IImage.TryCopyPixels), or a part of them, placed by the brush's transform and the world transform and repeated by its WrapMode through IGraphics.FillPath with a PixelPattern.",
      Members = [
        Ok("Image", "hatches"),
        Ok("WrapMode", "hatches"),
        Ok("Transform", "transforms"),
        Ok("MultiplyTransform", "transforms"),
        Ok("ResetTransform", "transforms"),
        Ok("RotateTransform", "transforms"),
        Ok("ScaleTransform", "transforms"),
        Ok("TranslateTransform", "transforms"),
        Ok("Clone", "hatches"),
      ],
    },
    new("System.Drawing.Drawing2D.PathGradientBrush", "Hawkynt.NativeForms.WinForms.Drawing.PathGradientBrush", "gradients") {
      Note = "Computed into pixels over the brush's box for each fill (a fan of triangles from the centre to each boundary edge) and filled through IGraphics.FillPath with a PixelPattern; FocusScales grows the centre by the mean of its two scales.",
      Members = [
        Ok("CenterColor", "gradients"),
        Ok("CenterPoint", "gradients"),
        Ok("SurroundColors", "gradients"),
        Ok("Rectangle", "gradients"),
        Ok("Blend", "gradients"),
        Ok("InterpolationColors", "gradients"),
        Ok("FocusScales", "gradients"),
        Ok("WrapMode", "gradients"),
        Ok("SetBlendTriangularShape", "gradients"),
        Ok("SetSigmaBellShape", "gradients"),
        Ok("Transform", "transforms"),
        Ok("MultiplyTransform", "transforms"),
        Ok("ResetTransform", "transforms"),
        Ok("RotateTransform", "transforms"),
        Ok("ScaleTransform", "transforms"),
        Ok("TranslateTransform", "transforms"),
        Ok("Clone", "gradients"),
      ],
    },
    new("System.Drawing.Drawing2D.Blend", "Hawkynt.NativeForms.WinForms.Drawing.Blend", "gradients") {
      Note = "Shapes a PathGradientBrush; a LinearGradientBrush still blends two colours linearly.",
      AllMembers = true,
    },
    new("System.Drawing.Drawing2D.ColorBlend", "Hawkynt.NativeForms.WinForms.Drawing.ColorBlend", "gradients") {
      Note = "Colours a PathGradientBrush; a LinearGradientBrush still blends two colours linearly.",
      AllMembers = true,
    },
    new("System.Drawing.Drawing2D.WrapMode", "Hawkynt.NativeForms.WinForms.Drawing.WrapMode", "gradients") {
      Note = "Honoured by TextureBrush and PathGradientBrush; a LinearGradientBrush is clamped.",
      AllMembers = true,
    },
    new("System.Drawing.StringFormat", "Hawkynt.NativeForms.WinForms.Drawing.StringFormat", "text") {
      Note = "Alignment and LineAlignment become the toolkit's ContentAlignment; text wraps between words unless NoWrap is set; the ellipsis trimmings become TextTrimming.Ellipsis. Text with tab stops is drawn a line per hard break. GraphicsPath.AddString lays text out as GDI+ does, with every trimming, flag and stop.",
      Members = [
        Ok("Alignment", "text"),
        Ok("LineAlignment", "text"),
        Ok("FormatFlags", "text"),
        Ok("Trimming", "text"),
        Ok("HotkeyPrefix", "text"),
        Ok("GenericDefault", "text"),
        Ok("GenericTypographic", "text"),
        Ok("Clone", "text"),
        Ok("Dispose", "text"),
        Ok("SetTabStops", "text"),
        Ok("GetTabStops", "text"),
        Ok("SetMeasurableCharacterRanges", "text"),
        No("DigitSubstitutionLanguage", "text", NoDigitSubstitution),
        No("DigitSubstitutionMethod", "text", NoDigitSubstitution),
        No("SetDigitSubstitution", "text", NoDigitSubstitution),
      ],
    },
    new("System.Drawing.StringAlignment", "Hawkynt.NativeForms.WinForms.Drawing.StringAlignment", "text") {
      AllMembers = true,
    },
    new("System.Drawing.StringTrimming", "Hawkynt.NativeForms.WinForms.Drawing.StringTrimming", "text") {
      AllMembers = true,
    },
    new("System.Drawing.StringFormatFlags", "Hawkynt.NativeForms.WinForms.Drawing.StringFormatFlags", "text") {
      AllMembers = true,
    },
    new("System.Drawing.GraphicsUnit", "Hawkynt.NativeForms.WinForms.Drawing.GraphicsUnit", "transforms") {
      AllMembers = true,
    },
    new("System.Drawing.Text.HotkeyPrefix", "Hawkynt.NativeForms.WinForms.Drawing.HotkeyPrefix", "text") {
      Note = "Show and Hide both leave the ampersand out; no underline is drawn.",
      AllMembers = true,
    },
    new("System.Drawing.Text.TextRenderingHint", "Hawkynt.NativeForms.WinForms.Drawing.TextRenderingHint", "compositing") {
      Note = "Kept; every platform has one text renderer.",
      AllMembers = true,
    },
    new("System.Drawing.Drawing2D.SmoothingMode", "Hawkynt.NativeForms.WinForms.Drawing.SmoothingMode", "compositing") {
      Note = "Kept; it changes nothing.",
      AllMembers = true,
    },
    new("System.Drawing.Drawing2D.InterpolationMode", "Hawkynt.NativeForms.WinForms.Drawing.InterpolationMode", "compositing") {
      Note = "NearestNeighbor draws images crisp; every other value is kept and changes nothing.",
      AllMembers = true,
    },
    new("System.Drawing.Drawing2D.CompositingQuality", "Hawkynt.NativeForms.WinForms.Drawing.CompositingQuality", "compositing") {
      Note = "Kept; it changes nothing.",
      AllMembers = true,
    },
    new("System.Drawing.Drawing2D.CompositingMode", "Hawkynt.NativeForms.WinForms.Drawing.CompositingMode", "compositing") {
      Note = "Kept; it changes nothing.",
      AllMembers = true,
    },
    new("System.Drawing.Drawing2D.PixelOffsetMode", "Hawkynt.NativeForms.WinForms.Drawing.PixelOffsetMode", "compositing") {
      Note = "Kept; it changes nothing.",
      AllMembers = true,
    },
    new("System.Drawing.Drawing2D.LineCap", "Hawkynt.NativeForms.WinForms.Drawing.LineCap", "pens and brushes") {
      Note = "The anchors are drawn, and every cap is in the outline GraphicsPath.Widen makes; a plain line ends as the backend draws it.",
      AllMembers = true,
    },
    new("System.Drawing.Drawing2D.LineJoin", "Hawkynt.NativeForms.WinForms.Drawing.LineJoin", "pens and brushes") {
      Note = "Every join is in the outline GraphicsPath.Widen makes; a plain line joins as the backend draws it.",
      AllMembers = true,
    },
    new("System.Drawing.Drawing2D.DashStyle", "Hawkynt.NativeForms.Drawing.DashStyle", "pens and brushes") {
      Note = "The toolkit's own dash styles; Custom is the package pen's DashPattern, which the package cuts into dashes itself.",
      AllMembers = true,
    },
    new("System.Drawing.Drawing2D.FillMode", "Hawkynt.NativeForms.Drawing.FillMode", "paths") {
      Note = "The toolkit's own fill rules (IGraphics.FillPath).",
      AllMembers = true,
    },
    new("System.Drawing.Drawing2D.PathPointType", "Hawkynt.NativeForms.WinForms.Drawing.PathPointType", "paths") {
      Note = "GDI+'s values; a path keeps its curves and markers.",
      AllMembers = true,
    },
    new("System.Drawing.Drawing2D.PathData", "Hawkynt.NativeForms.WinForms.Drawing.PathData", "paths") {
      AllMembers = true,
    },
    new("System.Drawing.Drawing2D.GraphicsPath", "Hawkynt.NativeForms.WinForms.Drawing.GraphicsPath", "paths") {
      Note = "Points, types, flattening, outlines and warps as GDI+ makes them; a fill covers every figure as one shape by FillMode, so an inner figure is a hole by default.",
      Members = [
        Ok("AddArc", "paths"),
        Ok("AddBezier", "paths"),
        Ok("AddBeziers", "paths"),
        Ok("AddClosedCurve", "paths"),
        Ok("AddCurve", "paths"),
        Ok("AddEllipse", "paths"),
        Ok("AddLine", "paths"),
        Ok("AddLines", "paths"),
        Ok("AddPath", "paths"),
        Ok("AddPie", "paths"),
        Ok("AddPolygon", "paths"),
        Ok("AddRectangle", "paths"),
        Ok("AddRectangles", "paths"),
        Ok("AddRoundedRectangle", "paths"),
        Ok("CloseAllFigures", "paths"),
        Ok("CloseFigure", "paths"),
        Ok("StartFigure", "paths"),
        Ok("Reset", "paths"),
        Ok("FillMode", "paths"),
        Ok("Flatten", "paths"),
        Ok("GetBounds", "paths"),
        Ok("GetLastPoint", "paths"),
        Ok("IsVisible", "paths"),
        Ok("PathPoints", "paths"),
        Ok("PointCount", "paths"),
        Ok("Transform", "paths"),
        Ok("Clone", "paths"),
        Ok("Dispose", "paths"),
        Ok("AddString", "paths"),
        Ok("ClearMarkers", "paths"),
        Ok("SetMarkers", "paths"),
        Ok("GetPathPoints", "paths"),
        Ok("GetPathTypes", "paths"),
        Ok("PathTypes", "paths"),
        Ok("PathData", "paths"),
        Ok("IsOutlineVisible", "paths"),
        Ok("Reverse", "paths"),
        Ok("Warp", "paths"),
        Ok("Widen", "paths"),
      ],
    },
    new("System.Drawing.Drawing2D.Matrix", "Hawkynt.NativeForms.WinForms.Drawing.Matrix", "transforms") {
      Note = "Row-vector convention and MatrixOrder as in GDI+.",
      Members = [
        Ok("Elements", "transforms"),
        Ok("OffsetX", "transforms"),
        Ok("OffsetY", "transforms"),
        Ok("IsIdentity", "transforms"),
        Ok("IsInvertible", "transforms"),
        Ok("Reset", "transforms"),
        Ok("Translate", "transforms"),
        Ok("Scale", "transforms"),
        Ok("Rotate", "transforms"),
        Ok("RotateAt", "transforms"),
        Ok("Shear", "transforms"),
        Ok("Multiply", "transforms"),
        Ok("Invert", "transforms"),
        Ok("TransformPoints", "transforms"),
        Ok("TransformVectors", "transforms"),
        Ok("Clone", "transforms"),
        Ok("Dispose", "transforms"),
        Ok("MatrixElements", "transforms"),
        Ok("VectorTransformPoints", "transforms"),
      ],
    },
    new("System.Drawing.Drawing2D.MatrixOrder", "Hawkynt.NativeForms.WinForms.Drawing.MatrixOrder", "transforms") {
      AllMembers = true,
    },
    new("System.Drawing.Drawing2D.GraphicsState", "Hawkynt.NativeForms.WinForms.Drawing.GraphicsState", "state") {
      AllMembers = true,
    },
    new("System.Drawing.Drawing2D.GraphicsContainer", "Hawkynt.NativeForms.WinForms.Drawing.GraphicsContainer", "state") {
      AllMembers = true,
    },
    new("System.Drawing.Drawing2D.CombineMode", "Hawkynt.NativeForms.WinForms.Drawing.CombineMode", "clipping") {
      Note = "Union and Xor clip to the box around both; Exclude keeps the current clip.",
      AllMembers = true,
    },
    new("System.Drawing.Region", "Hawkynt.NativeForms.WinForms.Drawing.Region", "clipping") {
      Note = "A set of disjoint rectangles, combined exactly; a region from a path is the box around it. Clipping to one clips to its bounds less the gaps between its rectangles; filling it fills each. RegionData is GDI+'s, byte for byte, with the shapes it was made of.",
      Members = [
        Ok("Intersect", "clipping"),
        Ok("Union", "clipping"),
        Ok("Translate", "clipping"),
        Ok("MakeEmpty", "clipping"),
        Ok("MakeInfinite", "clipping"),
        Ok("GetBounds", "clipping"),
        Ok("IsEmpty", "clipping"),
        Ok("IsInfinite", "clipping"),
        Ok("IsVisible", "clipping"),
        Ok("Clone", "clipping"),
        Ok("Dispose", "clipping"),
        Ok("Complement", "clipping"),
        Ok("Exclude", "clipping"),
        Ok("Xor", "clipping"),
        Ok("Transform", "clipping"),
        Ok("GetRegionScans", "clipping"),
        No("FromHrgn", "clipping", Win32Handles),
        No("GetHrgn", "clipping", Win32Handles),
        No("ReleaseHrgn", "clipping", Win32Handles),
        Ok("GetRegionData", "clipping"),
        Ok("Equals", "clipping"),
      ],
    },
    new("System.Drawing.Drawing2D.CustomLineCap", "Hawkynt.NativeForms.WinForms.Drawing.CustomLineCap", "pens and brushes") {
      Note = "The figure is drawn and widened as GDI+ does: a cap with both figures shows the stroked one, and the line under a cap ends flat.",
      AllMembers = true,
    },
    new("System.Drawing.Drawing2D.AdjustableArrowCap", "Hawkynt.NativeForms.WinForms.Drawing.AdjustableArrowCap", "pens and brushes") {
      AllMembers = true,
    },
    new("System.Drawing.Drawing2D.GraphicsPathIterator", "Hawkynt.NativeForms.WinForms.Drawing.GraphicsPathIterator", "paths") {
      AllMembers = true,
    },
    new("System.Drawing.Drawing2D.WarpMode", "Hawkynt.NativeForms.WinForms.Drawing.WarpMode", "paths") {
      AllMembers = true,
    },
    new("System.Drawing.Drawing2D.RegionData", "Hawkynt.NativeForms.WinForms.Drawing.RegionData", "clipping") {
      Note = "GDI+'s bytes; damaged ones are refused with its ExternalException.",
      AllMembers = true,
    },
    new("System.Drawing.Drawing2D.QualityMode", "Hawkynt.NativeForms.WinForms.Drawing.QualityMode", "compositing") {
      AllMembers = true,
    },
    new("System.Drawing.Drawing2D.FlushIntention", "Hawkynt.NativeForms.WinForms.Drawing.FlushIntention", "state") {
      Note = "Every call is drawn at once, so there is nothing to flush.",
      AllMembers = true,
    },
    new("System.Drawing.Drawing2D.PenAlignment", "Hawkynt.NativeForms.WinForms.Drawing.PenAlignment", "pens and brushes") {
      Note = "GDI+'s values; drawn strokes are centred, GraphicsPath.Widen honours Inset.",
      AllMembers = true,
    },
    new("System.Drawing.Drawing2D.PenType", "Hawkynt.NativeForms.WinForms.Drawing.PenType", "pens and brushes") {
      Note = "GDI+'s values; the kind of brush the pen was made from.",
      AllMembers = true,
    },
    new("System.Drawing.Drawing2D.DashCap", "Hawkynt.NativeForms.WinForms.Drawing.DashCap", "pens and brushes") {
      Note = "In the outline GraphicsPath.Widen makes; drawn dashes end flat.",
      AllMembers = true,
    },
    new("System.Drawing.Drawing2D.CoordinateSpace", "Hawkynt.NativeForms.WinForms.Drawing.CoordinateSpace", "transforms") {
      Note = "World before the world transform, page and device after it: drawing is in pixels, so page and device are the same.",
      AllMembers = true,
    },
    new("System.Drawing.Imaging.ImageAttributes", "Hawkynt.NativeForms.WinForms.Drawing.ImageAttributes", "images") {
      Note = "DrawImage with attributes recolours the image's pixels first, in GDI+'s order: colour key, remap table, colour matrices (SkipGrays, AltGrays), gamma, threshold; per ColorAdjustType, an image taking its Bitmap settings over the default ones. The recoloured copy is kept until the image or a setting changes. The wrap mode is kept; images are drawn clamped to their edges.",
      Members = [
        Ok("ClearBrushRemapTable", "images"),
        Ok("ClearColorKey", "images"),
        Ok("ClearColorMatrix", "images"),
        Ok("ClearGamma", "images"),
        Ok("ClearNoOp", "images"),
        Ok("ClearRemapTable", "images"),
        Ok("ClearThreshold", "images"),
        Ok("Clone", "images"),
        Ok("Dispose", "images"),
        Ok("SetBrushRemapTable", "images"),
        Ok("SetColorKey", "images"),
        Ok("SetColorMatrices", "images"),
        Ok("SetColorMatrix", "images"),
        Ok("SetGamma", "images"),
        Ok("SetNoOp", "images"),
        Ok("SetRemapTable", "images"),
        Ok("SetThreshold", "images"),
        Ok("SetWrapMode", "images"),
        No("SetOutputChannel", "images", NoCmyk),
        No("ClearOutputChannel", "images", NoCmyk),
        No("SetOutputChannelColorProfile", "images", NoCmyk),
        No("ClearOutputChannelColorProfile", "images", NoCmyk),
        Ok("GetAdjustedPalette", "images"),
      ],
    },
    new("System.Drawing.Imaging.ColorMatrix", "Hawkynt.NativeForms.WinForms.Drawing.ColorMatrix", "images") {
      Note = "Applied in 1/256 steps, as GDI+ does.",
      AllMembers = true,
    },
    new("System.Drawing.Imaging.ColorMap", "Hawkynt.NativeForms.WinForms.Drawing.ColorMap", "images") {
      AllMembers = true,
    },
    new("System.Drawing.Imaging.ColorMapType", "Hawkynt.NativeForms.WinForms.Drawing.ColorMapType", "images") {
      AllMembers = true,
    },
    new("System.Drawing.Imaging.ColorMatrixFlag", "Hawkynt.NativeForms.WinForms.Drawing.ColorMatrixFlag", "images") {
      AllMembers = true,
    },
    new("System.Drawing.Imaging.Effects.Effect", "Hawkynt.NativeForms.WinForms.Drawing.Effect", "images") {
      Note = "ApplyEffect on an assignable bitmap becomes bitmap = bitmap.WithEffect(effect), as a loaded image never changes; elsewhere it edits an off-screen bitmap in place.",
      AllMembers = true,
    },
    new("System.Drawing.Imaging.Effects.BlurEffect", "Hawkynt.NativeForms.WinForms.Drawing.BlurEffect", "images") {
      Note = "GDI+'s own pixels, its quirk below a radius of 20 included: only the rows blur, not the columns.",
      AllMembers = true,
    },
    new("System.Drawing.Imaging.Effects.SharpenEffect", "Hawkynt.NativeForms.WinForms.Drawing.SharpenEffect", "images") {
      Note = "GDI+'s own pixels, on the same blur.",
      AllMembers = true,
    },
    new("System.Drawing.Imaging.Effects.BrightnessContrastEffect", "Hawkynt.NativeForms.WinForms.Drawing.BrightnessContrastEffect", "images") {
      AllMembers = true,
    },
    new("System.Drawing.Imaging.Effects.ColorBalanceEffect", "Hawkynt.NativeForms.WinForms.Drawing.ColorBalanceEffect", "images") {
      AllMembers = true,
    },
    new("System.Drawing.Imaging.Effects.ColorLookupTableEffect", "Hawkynt.NativeForms.WinForms.Drawing.ColorLookupTableEffect", "images") {
      AllMembers = true,
    },
    new("System.Drawing.Imaging.Effects.ColorMatrixEffect", "Hawkynt.NativeForms.WinForms.Drawing.ColorMatrixEffect", "images") {
      AllMembers = true,
    },
    new("System.Drawing.Imaging.Effects.GrayScaleEffect", "Hawkynt.NativeForms.WinForms.Drawing.GrayScaleEffect", "images") {
      AllMembers = true,
    },
    new("System.Drawing.Imaging.Effects.InvertEffect", "Hawkynt.NativeForms.WinForms.Drawing.InvertEffect", "images") {
      AllMembers = true,
    },
    new("System.Drawing.Imaging.Effects.LevelsEffect", "Hawkynt.NativeForms.WinForms.Drawing.LevelsEffect", "images") {
      Note = "GDI+'s tables; a value may differ by one step at a rounding edge.",
      AllMembers = true,
    },
    new("System.Drawing.Imaging.Effects.SepiaEffect", "Hawkynt.NativeForms.WinForms.Drawing.SepiaEffect", "images") {
      AllMembers = true,
    },
    new("System.Drawing.Imaging.Effects.TintEffect", "Hawkynt.NativeForms.WinForms.Drawing.TintEffect", "images") {
      AllMembers = true,
    },
    new("System.Drawing.Imaging.Effects.VividEffect", "Hawkynt.NativeForms.WinForms.Drawing.VividEffect", "images") {
      AllMembers = true,
    },
    new("System.Drawing.Imaging.Effects.ColorCurveEffect", "Hawkynt.NativeForms.WinForms.Drawing.ColorCurveEffect", "images") {
      AllMembers = true,
    },
    new("System.Drawing.Imaging.Effects.CurveChannel", "Hawkynt.NativeForms.WinForms.Drawing.CurveChannel", "images") {
      AllMembers = true,
    },
    new("System.Drawing.Imaging.Effects.BlackSaturationCurveEffect", "Hawkynt.NativeForms.WinForms.Drawing.BlackSaturationCurveEffect", "images") {
      AllMembers = true,
    },
    new("System.Drawing.Imaging.Effects.ContrastCurveEffect", "Hawkynt.NativeForms.WinForms.Drawing.ContrastCurveEffect", "images") {
      AllMembers = true,
    },
    new("System.Drawing.Imaging.Effects.DensityCurveEffect", "Hawkynt.NativeForms.WinForms.Drawing.DensityCurveEffect", "images") {
      AllMembers = true,
    },
    new("System.Drawing.Imaging.Effects.ExposureCurveEffect", "Hawkynt.NativeForms.WinForms.Drawing.ExposureCurveEffect", "images") {
      AllMembers = true,
    },
    new("System.Drawing.Imaging.Effects.HighlightCurveEffect", "Hawkynt.NativeForms.WinForms.Drawing.HighlightCurveEffect", "images") {
      AllMembers = true,
    },
    new("System.Drawing.Imaging.Effects.MidtoneCurveEffect", "Hawkynt.NativeForms.WinForms.Drawing.MidtoneCurveEffect", "images") {
      AllMembers = true,
    },
    new("System.Drawing.Imaging.Effects.ShadowCurveEffect", "Hawkynt.NativeForms.WinForms.Drawing.ShadowCurveEffect", "images") {
      AllMembers = true,
    },
    new("System.Drawing.Imaging.Effects.WhiteSaturationCurveEffect", "Hawkynt.NativeForms.WinForms.Drawing.WhiteSaturationCurveEffect", "images") {
      AllMembers = true,
    },
    new("System.Drawing.RotateFlipType", "Hawkynt.NativeForms.WinForms.Drawing.RotateFlipType", "images") {
      Note = "GDI+'s values; image.RotateFlip(type) becomes image = image.RotateFlipped(type), as a NativeForms image never changes.",
      AllMembers = true,
    },
    new("System.Drawing.Imaging.PixelFormat", "Hawkynt.NativeForms.WinForms.Drawing.PixelFormat", "images") {
      Note = "GDI+'s values; an image is drawn as 32-bit ARGB and keeps its GDI+ format, palette and indices beside it, and LockBits and ConvertFormat convert to and from every format GDI+ keeps a bitmap in (not the 16-bit grey and CMYK ones).",
      AllMembers = true,
    },
    new("System.Drawing.Imaging.ImageFormat", "Hawkynt.NativeForms.WinForms.Drawing.ImageFormat", "images") {
      Note = "GDI+'s GUIDs and names; Save encodes PNG, baseline JPEG, BMP, GIF, TIFF and icons in-house, a JPEG, GIF or TIFF as GDI+ writes it; a format without an encoder is refused for a stream and written as PNG to a file, as in GDI+.",
      AllMembers = true,
    },
    new("System.Drawing.Imaging.Encoder", "Hawkynt.NativeForms.WinForms.Drawing.Encoder", "images") {
      Note = "GDI+'s GUIDs; quality and lossless turn (JPEG), compression, colour depth, CMYK and pages (TIFF) and frames (GIF) are honoured, and what an encoder of GDI+ ignores is ignored.",
      AllMembers = true,
    },
    new("System.Drawing.Imaging.EncoderParameter", "Hawkynt.NativeForms.WinForms.Drawing.EncoderParameter", "images") {
      Note = "Keeps its values in managed memory, so Dispose releases nothing.",
      AllMembers = true,
    },
    new("System.Drawing.Imaging.EncoderParameters", "Hawkynt.NativeForms.WinForms.Drawing.EncoderParameters", "images") {
      AllMembers = true,
    },
    new("System.Drawing.Imaging.EncoderParameterValueType", "Hawkynt.NativeForms.WinForms.Drawing.EncoderParameterValueType", "images") {
      Note = "GDI+'s values.",
      AllMembers = true,
    },
    new("System.Drawing.Imaging.EncoderValue", "Hawkynt.NativeForms.WinForms.Drawing.EncoderValue", "images") {
      Note = "GDI+'s values.",
      AllMembers = true,
    },
    new("System.Drawing.Imaging.ImageCodecInfo", "Hawkynt.NativeForms.WinForms.Drawing.ImageCodecInfo", "images") {
      Note = "GDI+'s built-in codecs with their GUIDs, names, extensions and signatures; the encoders and decoders themselves are the package's own.",
      AllMembers = true,
    },
    new("System.Drawing.Imaging.ImageCodecFlags", "Hawkynt.NativeForms.WinForms.Drawing.ImageCodecFlags", "images") {
      Note = "GDI+'s values.",
      AllMembers = true,
    },
    new("System.Drawing.Imaging.ImageFlags", "Hawkynt.NativeForms.WinForms.Drawing.ImageFlags", "images") {
      Note = "GDI+'s values.",
      AllMembers = true,
    },
    new("System.Drawing.Imaging.FrameDimension", "Hawkynt.NativeForms.WinForms.Drawing.FrameDimension", "images") {
      Note = "GDI+'s GUIDs; an animated GIF has frames in time, a TIFF pages.",
      AllMembers = true,
    },
    new("System.Drawing.Imaging.PropertyItem", "Hawkynt.NativeForms.WinForms.Drawing.PropertyItem", "images") {
      Note = "The Exif, TIFF, GIF and PNG properties of a loaded image, copied; its constructor is public.",
      AllMembers = true,
    },
    new("System.Drawing.Imaging.ImageLockMode", "Hawkynt.NativeForms.WinForms.Drawing.ImageLockMode", "images") {
      AllMembers = true,
    },
    new("System.Drawing.Imaging.BitmapData", "Hawkynt.NativeForms.WinForms.Drawing.BitmapData", "images") {
      Note = "A copy of the locked pixels in GDI+'s byte order; written pixels go into an off-screen bitmap on UnlockBits, and a loaded image locks for reading only.",
      AllMembers = true,
    },
    new("System.Drawing.Imaging.ColorAdjustType", "Hawkynt.NativeForms.WinForms.Drawing.ColorAdjustType", "images") {
      AllMembers = true,
    },
    new("System.Drawing.Imaging.ColorChannelFlag", "Hawkynt.NativeForms.WinForms.Drawing.ColorChannelFlag", "images") {
      Note = "Named only; SetOutputChannel has no counterpart.",
      AllMembers = true,
    },
    new("System.Drawing.BufferedGraphics", "Hawkynt.NativeForms.WinForms.Drawing.BufferedGraphics", "state") {
      Note = "An off-screen bitmap of the allocated rectangle, drawn in the target's coordinates and rendered onto the target; every NativeForms surface is double-buffered already.",
      Members = [
        Ok("Graphics", "state"),
        Ok("Render", "state"),
        Ok("Dispose", "state"),
      ],
    },
    new("System.Drawing.BufferedGraphicsContext", "Hawkynt.NativeForms.WinForms.Drawing.BufferedGraphicsContext", "state") {
      Note = "Allocates a buffer per call; MaximumBuffer is kept and Invalidate does nothing, as no buffer is shared.",
      Members = [
        Ok("Allocate", "state"),
        Ok("MaximumBuffer", "state"),
        Ok("Invalidate", "state"),
        Ok("Dispose", "state"),
      ],
    },
    new("System.Drawing.BufferedGraphicsManager", "Hawkynt.NativeForms.WinForms.Drawing.BufferedGraphicsManager", "state") {
      Members = [
        Ok("Current", "state"),
      ],
    },
    new("System.Drawing.FontFamily", "Hawkynt.NativeForms.WinForms.Drawing.FontFamily", "text") {
      Note = "A family name, which converts to the name where the toolkit's font takes one (`new Font(family, 9f)`); the generic families are the platform's faces; every style is available, as the backend synthesises it; metrics are the font's own, in its design units; `new FontFamily(name)` takes any name, installed or not, as the platform finds a font for it.",
      Members = [
        Ok("Name", "text"),
        Ok("GetName", "text"),
        Ok("GenericSansSerif", "text"),
        Ok("GenericSerif", "text"),
        Ok("GenericMonospace", "text"),
        Ok("IsStyleAvailable", "text"),
        Ok("GetEmHeight", "text"),
        Ok("GetLineSpacing", "text"),
        Ok("Dispose", "text"),
        Ok("GetCellAscent", "text"),
        Ok("GetCellDescent", "text"),
        Ok("Families", "text"),
        Ok("GetFamilies", "text"),
      ],
    },
    new("System.Drawing.Text.GenericFontFamilies", "Hawkynt.NativeForms.WinForms.Drawing.GenericFontFamilies", "text") {
      AllMembers = true,
    },
    new("System.Drawing.Text.PrivateFontCollection", "Hawkynt.NativeForms.WinForms.Drawing.PrivateFontCollection", "text") {
      AllMembers = true,
      Note = "The platform lends the fonts of the file or the memory to the process until it ends, so they are also found by name; a variable font is there under its own name, without its named instances.",
    },
    new("System.Drawing.Text.InstalledFontCollection", "Hawkynt.NativeForms.WinForms.Drawing.InstalledFontCollection", "text") {
      AllMembers = true,
      Note = "The outline families the platform lists (GDI, fontconfig, Core Text).",
    },
    new("System.Drawing.Text.FontCollection", "Hawkynt.NativeForms.WinForms.Drawing.FontCollection", "text") {
      AllMembers = true,
      Note = "The families, sorted by name.",
    },
    new("System.Drawing.Imaging.Metafile", null, "images") {
      Note = NoMetafiles,
    },
    new("System.Drawing.Imaging.MetafileHeader", null, "images") {
      Note = NoMetafiles,
    },
    new("System.Drawing.Imaging.MetaHeader", null, "images") {
      Note = NoMetafiles,
    },
    new("System.Drawing.Imaging.WmfPlaceableFileHeader", null, "images") {
      Note = NoMetafiles,
    },
    new("System.Drawing.Imaging.EmfType", null, "images") {
      Note = NoMetafiles,
    },
    new("System.Drawing.Imaging.EmfPlusRecordType", null, "images") {
      Note = NoMetafiles,
    },
    new("System.Drawing.Imaging.MetafileFrameUnit", null, "images") {
      Note = NoMetafiles,
    },
    new("System.Drawing.Imaging.PlayRecordCallback", null, "images") {
      Note = NoMetafiles,
    },
    new("System.Drawing.Imaging.CachedBitmap", null, "images") {
      Note = NoDeviceContext,
    },
    new("System.Drawing.FontConverter", "Hawkynt.NativeForms.WinForms.Drawing.FontConverter", "text") {
      AllMembers = true,
      Note = "A font to and from its text and properties; sizes are read as points, whatever their unit. `TypeDescriptor.GetConverter(typeof(Font))` becomes `new FontConverter()`.",
    },
    new("System.Drawing.FontConverter.FontNameConverter", "Hawkynt.NativeForms.WinForms.Drawing.FontNameConverter", "text") {
      AllMembers = true,
      Note = "The installed families by name.",
    },
    new("System.Drawing.FontConverter.FontUnitConverter", "Hawkynt.NativeForms.WinForms.Drawing.FontUnitConverter", "text") {
      AllMembers = true,
      Note = "The units a font size may have.",
    },
    new("System.Drawing.IconConverter", "Hawkynt.NativeForms.WinForms.Drawing.IconConverter", "images") {
      AllMembers = true,
      Note = "An icon to and from the bytes of an icon file; `TypeDescriptor.GetConverter(typeof(Icon))` becomes `new IconConverter()`.",
    },
    new("System.Drawing.ImageConverter", "Hawkynt.NativeForms.WinForms.Drawing.ImageConverter", "images") {
      AllMembers = true,
      Note = "An image to and from the bytes of its file, also of a picture Access stored; `TypeDescriptor.GetConverter(typeof(Image))` becomes `new ImageConverter()`.",
    },
    new("System.Drawing.ImageFormatConverter", "Hawkynt.NativeForms.WinForms.Drawing.ImageFormatConverter", "images") {
      AllMembers = true,
      Note = "A format to and from its name.",
    },
    new("System.Drawing.Graphics.EnumerateMetafileProc", null, "images") {
      Note = NoMetafiles,
    },
    new("System.Drawing.Imaging.MetafileType", null, "images") {
      Note = NoMetafiles,
    },
    new("System.Drawing.StringDigitSubstitute", null, "text") {
      Note = NoDigitSubstitution,
    },
    new("System.Drawing.StringUnit", null, "text") {
      Note = NoStringUnit,
    },
    new("System.Drawing.Imaging.ColorPalette", "Hawkynt.NativeForms.WinForms.Drawing.ColorPalette", "images") {
      Note = "The colours of an indexed image: GDI+'s fixed palettes by PaletteType, own colours, and CreateOptimalPalette with GDI+'s median cut.",
      AllMembers = true,
    },
    new("System.Drawing.Imaging.PaletteFlags", "Hawkynt.NativeForms.WinForms.Drawing.PaletteFlags", "images") {
      Note = "GDI+'s values.",
      AllMembers = true,
    },
    new("System.Drawing.Imaging.ColorMode", "Hawkynt.NativeForms.WinForms.Drawing.ColorMode", "images") {
      Note = "GDI+'s values, which no member takes.",
      AllMembers = true,
    },
    new("System.Drawing.Imaging.PaletteType", "Hawkynt.NativeForms.WinForms.Drawing.PaletteType", "images") {
      Note = "GDI+'s values.",
      AllMembers = true,
    },
    new("System.Drawing.Imaging.DitherType", "Hawkynt.NativeForms.WinForms.Drawing.DitherType", "images") {
      Note = "GDI+'s values; every dither gives GDI+'s own pixels.",
      AllMembers = true,
    },
    new("System.Drawing.CopyPixelOperation", null, "state") {
      Note = NoScreen,
    },
    new("System.Drawing.ToolboxBitmapAttribute", null, "images") {
      Note = NoDesignerChrome,
    },
    new("System.Drawing.BitmapSuffixInSameAssemblyAttribute", null, "images") {
      Note = NoDesignerChrome,
    },
    new("System.Drawing.BitmapSuffixInSatelliteAssemblyAttribute", null, "images") {
      Note = NoDesignerChrome,
    },
    new("System.Drawing.CharacterRange", "Hawkynt.NativeForms.WinForms.Drawing.CharacterRange", "text") {
      AllMembers = true,
    },
    new("System.Drawing.Color", "System.Drawing.Color", "shapes") {
      Note = "The same System.Drawing.Primitives type.",
      AllMembers = true,
    },
    new("System.Drawing.Point", "System.Drawing.Point", "shapes") {
      Note = "The same System.Drawing.Primitives type.",
      AllMembers = true,
    },
    new("System.Drawing.PointF", "System.Drawing.PointF", "shapes") {
      Note = "The same System.Drawing.Primitives type.",
      AllMembers = true,
    },
    new("System.Drawing.Size", "System.Drawing.Size", "shapes") {
      Note = "The same System.Drawing.Primitives type.",
      AllMembers = true,
    },
    new("System.Drawing.SizeF", "System.Drawing.SizeF", "shapes") {
      Note = "The same System.Drawing.Primitives type.",
      AllMembers = true,
    },
    new("System.Drawing.Rectangle", "System.Drawing.Rectangle", "shapes") {
      Note = "The same System.Drawing.Primitives type.",
      AllMembers = true,
    },
    new("System.Drawing.RectangleF", "System.Drawing.RectangleF", "shapes") {
      Note = "The same System.Drawing.Primitives type.",
      AllMembers = true,
    },
    new("System.Drawing.KnownColor", "System.Drawing.KnownColor", "shapes") {
      Note = "The same System.Drawing.Primitives type.",
      AllMembers = true,
    },
    new("System.Drawing.ColorTranslator", "System.Drawing.ColorTranslator", "shapes") {
      Note = "The same System.Drawing.Primitives type.",
      AllMembers = true,
    },
    new("System.Drawing.Font", "Hawkynt.NativeForms.Drawing.Font", "text") {
      Note = "The toolkit's font through the WinForms mapping's font conversion; the package reads it in GDI+'s shape (Name, Size, Bold, Height as the line the backend measures in 96-DPI pixels). Clone is the font itself and Dispose does nothing: a NativeForms font is an immutable value.",
      AllMembers = true,
      Members = [
        Ok("Name", "text"),
        Ok("FontFamily", "text"),
        Ok("OriginalFontName", "text"),
        Ok("SystemFontName", "text"),
        Ok("Size", "text"),
        Ok("Unit", "text"),
        Ok("Bold", "text"),
        Ok("Italic", "text"),
        Ok("Underline", "text"),
        Ok("Strikeout", "text"),
        Ok("IsSystemFont", "text"),
        Ok("GdiCharSet", "text"),
        Ok("GdiVerticalFont", "text"),
        Ok("Height", "text"),
        Ok("GetHeight", "text"),
        Ok("Clone", "text"),
        Ok("Dispose", "text"),
        No("FromHdc", "text", Win32Handles),
        No("FromHfont", "text", Win32Handles),
        No("FromLogFont", "text", Win32Handles),
        No("ToHfont", "text", Win32Handles),
        No("ToLogFont", "text", Win32Handles),
      ],
    },
    new("System.Drawing.FontStyle", "Hawkynt.NativeForms.Drawing.FontStyle", "text") {
      AllMembers = true,
    },
    new("System.Drawing.ContentAlignment", "Hawkynt.NativeForms.Drawing.ContentAlignment", "text") {
      AllMembers = true,
    },
    new("System.Drawing.Graphics.DrawImageAbort", "Hawkynt.NativeForms.WinForms.Drawing.DrawImageAbort", "images") {
      Note = "Asked once, before an image is drawn.",
      AllMembers = true,
    },
    new("System.Drawing.Image.GetThumbnailImageAbort", "Hawkynt.NativeForms.WinForms.Drawing.GetThumbnailImageAbort", "images") {
      Note = "Never called, as in GDI+.",
      AllMembers = true,
    },
    new("System.Drawing.Image", "Hawkynt.NativeForms.Drawing.IImage", "images") {
      Note = "The toolkit's image through the WinForms mapping's image conversion. The package loads one (FromFile, FromStream: decoded in-house, an animated GIF or ANI as an AnimatedImage) and copies it (Clone), and reads its Size, Tag and resolution (96 DPI); writes it (Save: PNG, JPEG, BMP, GIF, TIFF or an icon, encoded in-house, with an encoder's settings, and SaveAdd for further frames); reads and sets its property items; gives its frames, the selected one being drawn; a member IImage lacks fails the compiler check, and a drawing method using one is kept whole.",
      AllMembers = true,
      Members = [
        Ok("FromFile", "images"),
        Ok("FromStream", "images"),
        Ok("Clone", "images"),
        Ok("Size", "images"),
        Ok("PhysicalDimension", "images"),
        Ok("HorizontalResolution", "images"),
        Ok("VerticalResolution", "images"),
        Ok("Tag", "images"),
        Ok("PixelFormat", "images"),
        Ok("Palette", "images"),
        Ok("GetPixelFormatSize", "images"),
        Ok("IsAlphaPixelFormat", "images"),
        Ok("IsCanonicalPixelFormat", "images"),
        Ok("IsExtendedPixelFormat", "images"),
        Ok("RawFormat", "images"),
        Ok("GetThumbnailImage", "images"),
        Ok("GetBounds", "images"),
        Ok("Save", "images"),
        Ok("SaveAdd", "images"),
        Ok("Flags", "images"),
        Ok("FrameDimensionsList", "images"),
        Ok("GetFrameCount", "images"),
        Ok("SelectActiveFrame", "images"),
        Ok("GetEncoderParameterList", "images"),
        Ok("PropertyIdList", "images"),
        Ok("PropertyItems", "images"),
        Ok("GetPropertyItem", "images"),
        Ok("SetPropertyItem", "images"),
        Ok("RemovePropertyItem", "images"),
        No("FromHbitmap", "images", Win32Handles),
      ],
    },
    new("System.Drawing.Bitmap", "Hawkynt.NativeForms.Drawing.IImage", "images") {
      Note = "The toolkit's image through the WinForms mapping's image conversion; `new Bitmap(width, height)` in drawing code and `new Bitmap(image[, size])` become the package's opaque off-screen `Bitmaps.Create`, `new Bitmap(file, stream or resource)` the loaded image (`Bitmaps.FromFile`, `FromStream`, `FromResource`), a bitmap over the caller's pixels an off-screen one that takes them up when it is drawn or read (`Bitmaps.Refresh` for a control that shows it). GetPixel reads any image; SetPixel and LockBits for writing work on an off-screen bitmap, as a loaded image never changes; RotateFlip, MakeTransparent, ApplyEffect, ConvertFormat and setting Palette assign the changed copy the package makes. A member IImage lacks fails the compiler check, and a drawing method using one is kept whole.",
      AllMembers = true,
      Members = [
        Ok("GetPixel", "images"),
        Ok("SetPixel", "images"),
        Ok("LockBits", "images"),
        Ok("UnlockBits", "images"),
        Ok("Clone", "images"),
        Ok("SetResolution", "images"),
        Ok("ApplyEffect", "images"),
        Ok("ConvertFormat", "images"),
        No("GetHbitmap", "images", Win32Handles),
        No("GetHicon", "images", Win32Handles),
        No("FromHicon", "images", Win32Handles),
        No("FromResource", "images", Win32Handles),
      ],
    },
    new("System.Drawing.Icon", "Hawkynt.NativeForms.Drawing.IImage", "images") {
      Note = "The toolkit's image through the WinForms mapping's image conversion; Icon.ExtractAssociatedIcon is IImage.ExtractAssociatedIcon, the platform's file icon; `new Icon(file, stream or icon[, size])` or a resource becomes the package's `Icons`, ToBitmap a copy that keeps the transparency, Save an icon file. A member IImage lacks (ExtractIcon) fails the compiler check, and a drawing method using one is kept whole.",
      AllMembers = true,
      Members = [
        Ok("ToBitmap", "images"),
        No("ExtractIcon", "images", NoExecutableIcons),
        Ok("Size", "images"),
        Ok("Save", "images"),
        No("FromHandle", "images", Win32Handles),
        No("Handle", "images", Win32Handles),
      ],
    },
    new("System.Drawing.IDeviceContext", null, "state") {
      Note = Win32Handles,
      Members = [
        No("GetHdc", "state", Win32Handles),
        No("ReleaseHdc", "state", Win32Handles),
      ],
    },
    new("System.Windows.Forms.TextRenderer", "Hawkynt.NativeForms.WinForms.Drawing.TextRenderer", "text") {
      Note = "TextFormatFlags become the toolkit's alignment, word break and ellipsis; a rectangle without flags centres the text, as in WinForms; hotkey ampersands are not drawn.",
      Members = [
        Ok("DrawText", "text"),
        Ok("MeasureText", "text"),
      ],
    },
    new("System.Windows.Forms.TextFormatFlags", "Hawkynt.NativeForms.Drawing.TextFormatFlags", "text") {
      Note = "Alignment, WordBreak, SingleLine, the ellipses and the prefix flags are honoured; the others are kept.",
      AllMembers = true,
    },
    new("System.Windows.Forms.ControlPaint", "Hawkynt.NativeForms.WinForms.Drawing.ControlPaint", "shapes") {
      Note = "Shades follow WinForms' HLS rules; button, check box, radio button, combo and scroll arrow faces come from the platform's theme parts where the surface has them; caption and menu glyphs and the designer adornments are drawn in lines as WinForms draws them.",
      Members = [
        Ok("Light", "shapes"),
        Ok("LightLight", "shapes"),
        Ok("Dark", "shapes"),
        Ok("DarkDark", "shapes"),
        Ok("DrawBorder", "shapes"),
        Ok("DrawBorder3D", "shapes"),
        Ok("DrawButton", "shapes"),
        Ok("DrawCheckBox", "shapes"),
        Ok("DrawRadioButton", "shapes"),
        Ok("DrawFocusRectangle", "shapes"),
        Ok("DrawStringDisabled", "shapes"),
        Ok("DrawSizeGrip", "shapes"),
        Ok("ContrastControlDark", "shapes"),
        No("CreateHBitmap16Bit", "shapes", Win32Handles),
        No("CreateHBitmapColorMask", "shapes", Win32Handles),
        No("CreateHBitmapTransparencyMask", "shapes", Win32Handles),
        Ok("DrawCaptionButton", "shapes"),
        Ok("DrawComboButton", "shapes"),
        Ok("DrawContainerGrabHandle", "shapes"),
        Ok("DrawGrabHandle", "shapes"),
        Ok("DrawGrid", "shapes"),
        Ok("DrawImageDisabled", "shapes"),
        Ok("DrawLockedFrame", "shapes"),
        Ok("DrawMenuGlyph", "shapes"),
        Ok("DrawMixedCheckBox", "shapes"),
        No("DrawReversibleFrame", "shapes", ScreenDrawing),
        No("DrawReversibleLine", "shapes", ScreenDrawing),
        Ok("DrawScrollButton", "shapes"),
        Ok("DrawSelectionFrame", "shapes"),
        Ok("DrawVisualStyleBorder", "shapes"),
        No("FillReversibleRectangle", "shapes", ScreenDrawing),
      ],
    },
    new("System.Windows.Forms.ButtonState", "Hawkynt.NativeForms.WinForms.Drawing.ButtonState", "shapes") {
      AllMembers = true,
    },
    new("System.Windows.Forms.ButtonBorderStyle", "Hawkynt.NativeForms.WinForms.Drawing.ButtonBorderStyle", "shapes") {
      AllMembers = true,
    },
    new("System.Windows.Forms.Border3DSide", "Hawkynt.NativeForms.WinForms.Drawing.Border3DSide", "shapes") {
      AllMembers = true,
    },
    new("System.Windows.Forms.VisualStyles.VisualStyleElement", "Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.VisualStyleElement", "visual styles") {
      Note = "WinForms' element catalogue with its uxtheme class names and part and state numbers, every nested class included; CreateElement makes any other.",
      AllMembers = true,
      Nested = true,
    },
    new("System.Windows.Forms.VisualStyles.VisualStyleRenderer", "Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.VisualStyleRenderer", "visual styles") {
      Note = "The common control classes (button, edit, combo box, scroll bar, spin, header, tree, progress, track bar, tab) draw as the toolkit's theme parts, which the platform's visual style paints where the surface has one; window captions and frames, task-dialog panels, bars and menus are painted from the theme's colours, as are text, fonts, sizes and margins.",
      Members = [
        Ok("Class", "visual styles"),
        Ok("DrawBackground", "visual styles"),
        Ok("DrawEdge", "visual styles"),
        Ok("DrawImage", "visual styles"),
        Ok("DrawParentBackground", "visual styles"),
        Ok("DrawText", "visual styles"),
        Ok("GetBackgroundContentRectangle", "visual styles"),
        Ok("GetBackgroundExtent", "visual styles"),
        Ok("GetBackgroundRegion", "visual styles"),
        Ok("GetBoolean", "visual styles"),
        Ok("GetColor", "visual styles"),
        Ok("GetEnumValue", "visual styles"),
        Ok("GetFilename", "visual styles"),
        Ok("GetFont", "visual styles"),
        Ok("GetInteger", "visual styles"),
        Ok("GetMargins", "visual styles"),
        Ok("GetPartSize", "visual styles"),
        Ok("GetPoint", "visual styles"),
        Ok("GetString", "visual styles"),
        Ok("GetTextExtent", "visual styles"),
        Ok("GetTextMetrics", "visual styles"),
        Ok("HitTestBackground", "visual styles"),
        Ok("IsBackgroundPartiallyTransparent", "visual styles"),
        Ok("IsElementDefined", "visual styles"),
        Ok("IsSupported", "visual styles"),
        Ok("LastHResult", "visual styles"),
        Ok("Part", "visual styles"),
        Ok("SetParameters", "visual styles"),
        Ok("State", "visual styles"),
        No("Handle", "visual styles", Win32Handles),
      ],
    },
    new("System.Windows.Forms.VisualStyles.VisualStyleInformation", "Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.VisualStyleInformation", "visual styles") {
      Note = "Styles are always supported and on; the colours come from the theme, the descriptive texts of a Windows .msstyles file are empty.",
      AllMembers = true,
    },
    new("System.Windows.Forms.VisualStyles.TextMetrics", "Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.TextMetrics", "visual styles") {
      AllMembers = true,
    },
    new("System.Windows.Forms.VisualStyles.BooleanProperty", "Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.BooleanProperty", "visual styles") {
      AllMembers = true,
    },
    new("System.Windows.Forms.VisualStyles.ColorProperty", "Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.ColorProperty", "visual styles") {
      AllMembers = true,
    },
    new("System.Windows.Forms.VisualStyles.EnumProperty", "Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.EnumProperty", "visual styles") {
      AllMembers = true,
    },
    new("System.Windows.Forms.VisualStyles.FilenameProperty", "Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.FilenameProperty", "visual styles") {
      AllMembers = true,
    },
    new("System.Windows.Forms.VisualStyles.FontProperty", "Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.FontProperty", "visual styles") {
      AllMembers = true,
    },
    new("System.Windows.Forms.VisualStyles.IntegerProperty", "Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.IntegerProperty", "visual styles") {
      AllMembers = true,
    },
    new("System.Windows.Forms.VisualStyles.MarginProperty", "Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.MarginProperty", "visual styles") {
      AllMembers = true,
    },
    new("System.Windows.Forms.VisualStyles.PointProperty", "Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.PointProperty", "visual styles") {
      AllMembers = true,
    },
    new("System.Windows.Forms.VisualStyles.StringProperty", "Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.StringProperty", "visual styles") {
      AllMembers = true,
    },
    new("System.Windows.Forms.VisualStyles.BackgroundType", "Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.BackgroundType", "visual styles") {
      AllMembers = true,
    },
    new("System.Windows.Forms.VisualStyles.BorderType", "Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.BorderType", "visual styles") {
      AllMembers = true,
    },
    new("System.Windows.Forms.VisualStyles.ContentAlignment", "Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.ContentAlignment", "visual styles") {
      AllMembers = true,
    },
    new("System.Windows.Forms.VisualStyles.EdgeEffects", "Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.EdgeEffects", "visual styles") {
      AllMembers = true,
    },
    new("System.Windows.Forms.VisualStyles.Edges", "Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.Edges", "visual styles") {
      AllMembers = true,
    },
    new("System.Windows.Forms.VisualStyles.EdgeStyle", "Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.EdgeStyle", "visual styles") {
      AllMembers = true,
    },
    new("System.Windows.Forms.VisualStyles.FillType", "Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.FillType", "visual styles") {
      AllMembers = true,
    },
    new("System.Windows.Forms.VisualStyles.GlyphFontSizingType", "Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.GlyphFontSizingType", "visual styles") {
      AllMembers = true,
    },
    new("System.Windows.Forms.VisualStyles.GlyphType", "Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.GlyphType", "visual styles") {
      AllMembers = true,
    },
    new("System.Windows.Forms.VisualStyles.HitTestCode", "Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.HitTestCode", "visual styles") {
      AllMembers = true,
    },
    new("System.Windows.Forms.VisualStyles.HitTestOptions", "Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.HitTestOptions", "visual styles") {
      AllMembers = true,
    },
    new("System.Windows.Forms.VisualStyles.HorizontalAlign", "Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.HorizontalAlign", "visual styles") {
      AllMembers = true,
    },
    new("System.Windows.Forms.VisualStyles.IconEffect", "Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.IconEffect", "visual styles") {
      AllMembers = true,
    },
    new("System.Windows.Forms.VisualStyles.ImageOrientation", "Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.ImageOrientation", "visual styles") {
      AllMembers = true,
    },
    new("System.Windows.Forms.VisualStyles.ImageSelectType", "Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.ImageSelectType", "visual styles") {
      AllMembers = true,
    },
    new("System.Windows.Forms.VisualStyles.OffsetType", "Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.OffsetType", "visual styles") {
      AllMembers = true,
    },
    new("System.Windows.Forms.VisualStyles.SizingType", "Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.SizingType", "visual styles") {
      AllMembers = true,
    },
    new("System.Windows.Forms.VisualStyles.TextShadowType", "Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.TextShadowType", "visual styles") {
      AllMembers = true,
    },
    new("System.Windows.Forms.VisualStyles.ThemeSizeType", "Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.ThemeSizeType", "visual styles") {
      AllMembers = true,
    },
    new("System.Windows.Forms.VisualStyles.TrueSizeScalingType", "Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.TrueSizeScalingType", "visual styles") {
      AllMembers = true,
    },
    new("System.Windows.Forms.VisualStyles.VerticalAlignment", "Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.VerticalAlignment", "visual styles") {
      AllMembers = true,
    },
    new("System.Windows.Forms.VisualStyles.TextMetricsCharacterSet", "Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.TextMetricsCharacterSet", "visual styles") {
      AllMembers = true,
    },
    new("System.Windows.Forms.VisualStyles.TextMetricsPitchAndFamilyValues", "Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.TextMetricsPitchAndFamilyValues", "visual styles") {
      AllMembers = true,
    },
    new("System.Windows.Forms.VisualStyles.ToolBarState", "Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.ToolBarState", "visual styles") {
      AllMembers = true,
    },
    new("System.Windows.Forms.VisualStyles.VisualStyleState", "Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.VisualStyleState", "visual styles") {
      AllMembers = true,
    },
    new("System.Windows.Forms.CaptionButton", "Hawkynt.NativeForms.WinForms.Drawing.CaptionButton", "shapes") {
      AllMembers = true,
    },
    new("System.Windows.Forms.MenuGlyph", "Hawkynt.NativeForms.WinForms.Drawing.MenuGlyph", "shapes") {
      AllMembers = true,
    },
    new("System.Windows.Forms.ScrollButton", "Hawkynt.NativeForms.WinForms.Drawing.ScrollButton", "shapes") {
      AllMembers = true,
    },
    new("System.Windows.Forms.ButtonRenderer", "Hawkynt.NativeForms.WinForms.Drawing.ButtonRenderer", "visual styles") {
      AllMembers = true,
    },
    new("System.Windows.Forms.CheckBoxRenderer", "Hawkynt.NativeForms.WinForms.Drawing.CheckBoxRenderer", "visual styles") {
      AllMembers = true,
    },
    new("System.Windows.Forms.RadioButtonRenderer", "Hawkynt.NativeForms.WinForms.Drawing.RadioButtonRenderer", "visual styles") {
      AllMembers = true,
    },
    new("System.Windows.Forms.GroupBoxRenderer", "Hawkynt.NativeForms.WinForms.Drawing.GroupBoxRenderer", "visual styles") {
      AllMembers = true,
    },
    new("System.Windows.Forms.TextBoxRenderer", "Hawkynt.NativeForms.WinForms.Drawing.TextBoxRenderer", "visual styles") {
      AllMembers = true,
    },
    new("System.Windows.Forms.ComboBoxRenderer", "Hawkynt.NativeForms.WinForms.Drawing.ComboBoxRenderer", "visual styles") {
      AllMembers = true,
    },
    new("System.Windows.Forms.ProgressBarRenderer", "Hawkynt.NativeForms.WinForms.Drawing.ProgressBarRenderer", "visual styles") {
      AllMembers = true,
    },
    new("System.Windows.Forms.ScrollBarRenderer", "Hawkynt.NativeForms.WinForms.Drawing.ScrollBarRenderer", "visual styles") {
      AllMembers = true,
    },
    new("System.Windows.Forms.TabRenderer", "Hawkynt.NativeForms.WinForms.Drawing.TabRenderer", "visual styles") {
      AllMembers = true,
    },
    new("System.Windows.Forms.TrackBarRenderer", "Hawkynt.NativeForms.WinForms.Drawing.TrackBarRenderer", "visual styles") {
      AllMembers = true,
    },
    new("System.Windows.Forms.VisualStyles.PushButtonState", "Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.PushButtonState", "visual styles") {
      AllMembers = true,
    },
    new("System.Windows.Forms.VisualStyles.CheckBoxState", "Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.CheckBoxState", "visual styles") {
      AllMembers = true,
    },
    new("System.Windows.Forms.VisualStyles.RadioButtonState", "Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.RadioButtonState", "visual styles") {
      AllMembers = true,
    },
    new("System.Windows.Forms.VisualStyles.GroupBoxState", "Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.GroupBoxState", "visual styles") {
      AllMembers = true,
    },
    new("System.Windows.Forms.VisualStyles.TextBoxState", "Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.TextBoxState", "visual styles") {
      AllMembers = true,
    },
    new("System.Windows.Forms.VisualStyles.ComboBoxState", "Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.ComboBoxState", "visual styles") {
      AllMembers = true,
    },
    new("System.Windows.Forms.VisualStyles.ScrollBarArrowButtonState", "Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.ScrollBarArrowButtonState", "visual styles") {
      AllMembers = true,
    },
    new("System.Windows.Forms.VisualStyles.ScrollBarState", "Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.ScrollBarState", "visual styles") {
      AllMembers = true,
    },
    new("System.Windows.Forms.VisualStyles.ScrollBarSizeBoxState", "Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.ScrollBarSizeBoxState", "visual styles") {
      AllMembers = true,
    },
    new("System.Windows.Forms.VisualStyles.TabItemState", "Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.TabItemState", "visual styles") {
      AllMembers = true,
    },
    new("System.Windows.Forms.VisualStyles.TrackBarThumbState", "Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.TrackBarThumbState", "visual styles") {
      AllMembers = true,
    },
  ];
}
