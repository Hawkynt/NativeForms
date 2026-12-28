namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>GDI+'s <c>System.Drawing.Drawing2D.SmoothingMode</c>. Kept for imported code; every NativeForms backend anti-aliases curves and keeps rectangles pixel-exact whatever it says.</summary>
public enum SmoothingMode {
  /// <summary>Not a valid mode.</summary>
  Invalid = -1,
  /// <summary>No anti-aliasing requested.</summary>
  Default = 0,
  /// <summary>Speed over quality.</summary>
  HighSpeed = 1,
  /// <summary>Quality over speed.</summary>
  HighQuality = 2,
  /// <summary>No anti-aliasing.</summary>
  None = 3,
  /// <summary>Anti-aliased.</summary>
  AntiAlias = 4,
}

/// <summary>GDI+'s <c>System.Drawing.Drawing2D.InterpolationMode</c>. Kept for imported code; <see cref="NearestNeighbor"/> draws images crisp, every other value smooth.</summary>
public enum InterpolationMode {
  /// <summary>Not a valid mode.</summary>
  Invalid = -1,
  /// <summary>The default filter.</summary>
  Default = 0,
  /// <summary>Low quality.</summary>
  Low = 1,
  /// <summary>High quality.</summary>
  High = 2,
  /// <summary>Bilinear.</summary>
  Bilinear = 3,
  /// <summary>Bicubic.</summary>
  Bicubic = 4,
  /// <summary>Nearest neighbour: enlarged pixels stay square.</summary>
  NearestNeighbor = 5,
  /// <summary>Prefiltered bilinear.</summary>
  HighQualityBilinear = 6,
  /// <summary>Prefiltered bicubic.</summary>
  HighQualityBicubic = 7,
}

/// <summary>GDI+'s <c>System.Drawing.Drawing2D.CompositingQuality</c>. Kept for imported code; it changes nothing.</summary>
public enum CompositingQuality {
  /// <summary>Not a valid value.</summary>
  Invalid = -1,
  /// <summary>The default.</summary>
  Default = 0,
  /// <summary>Speed over quality.</summary>
  HighSpeed = 1,
  /// <summary>Quality over speed.</summary>
  HighQuality = 2,
  /// <summary>Gamma-corrected blending.</summary>
  GammaCorrected = 3,
  /// <summary>Linear blending.</summary>
  AssumeLinear = 4,
}

/// <summary>GDI+'s <c>System.Drawing.Drawing2D.CompositingMode</c>. Kept for imported code; drawing always blends over what is there.</summary>
public enum CompositingMode {
  /// <summary>Blend over the background.</summary>
  SourceOver = 0,
  /// <summary>Overwrite the background.</summary>
  SourceCopy = 1,
}

/// <summary>GDI+'s <c>System.Drawing.Drawing2D.PixelOffsetMode</c>. Kept for imported code; it changes nothing.</summary>
public enum PixelOffsetMode {
  /// <summary>Not a valid value.</summary>
  Invalid = -1,
  /// <summary>The default.</summary>
  Default = 0,
  /// <summary>Speed over quality.</summary>
  HighSpeed = 1,
  /// <summary>Quality over speed.</summary>
  HighQuality = 2,
  /// <summary>No offset.</summary>
  None = 3,
  /// <summary>Half a pixel.</summary>
  Half = 4,
}

/// <summary>GDI+'s <c>System.Drawing.Text.TextRenderingHint</c>. Kept for imported code; NativeForms has one text renderer per platform.</summary>
public enum TextRenderingHint {
  /// <summary>The system's setting.</summary>
  SystemDefault = 0,
  /// <summary>Grid-fitted, without anti-aliasing.</summary>
  SingleBitPerPixelGridFit = 1,
  /// <summary>Without anti-aliasing.</summary>
  SingleBitPerPixel = 2,
  /// <summary>Grid-fitted and anti-aliased.</summary>
  AntiAliasGridFit = 3,
  /// <summary>Anti-aliased.</summary>
  AntiAlias = 4,
  /// <summary>ClearType.</summary>
  ClearTypeGridFit = 5,
}

/// <summary>GDI+'s <c>System.Drawing.Drawing2D.LinearGradientMode</c>: the direction a <see cref="LinearGradientBrush"/> runs in.</summary>
public enum LinearGradientMode {
  /// <summary>Left to right.</summary>
  Horizontal = 0,
  /// <summary>Top to bottom.</summary>
  Vertical = 1,
  /// <summary>Top left to bottom right; drawn left to right.</summary>
  ForwardDiagonal = 2,
  /// <summary>Top right to bottom left; drawn right to left.</summary>
  BackwardDiagonal = 3,
}

/// <summary>GDI+'s <c>System.Drawing.Drawing2D.CoordinateSpace</c>: the spaces <c>Graphics.TransformPoints</c> converts between.</summary>
public enum CoordinateSpace {
  /// <summary>Before the world transform.</summary>
  World = 0,
  /// <summary>After the world transform; drawing is in pixels, so the same as the device.</summary>
  Page = 1,
  /// <summary>The surface's pixels.</summary>
  Device = 2,
}

/// <summary>GDI+'s <c>System.Drawing.Drawing2D.CombineMode</c>: how a new clip joins the current one.</summary>
public enum CombineMode {
  /// <summary>The new clip replaces the old.</summary>
  Replace = 0,
  /// <summary>The overlap of both.</summary>
  Intersect = 1,
  /// <summary>Both together (their bounding box here).</summary>
  Union = 2,
  /// <summary>Either but not both (the bounding box of both here).</summary>
  Xor = 3,
  /// <summary>The old minus the new (the new one's box, under a rotation).</summary>
  Exclude = 4,
  /// <summary>The new minus the old (the new clip here).</summary>
  Complement = 5,
}

/// <summary>GDI+'s <c>System.Drawing.Drawing2D.MatrixOrder</c>: whether an operation applies before or after the transform.</summary>
public enum MatrixOrder {
  /// <summary>The new operation applies first.</summary>
  Prepend = 0,
  /// <summary>The new operation applies last.</summary>
  Append = 1,
}

/// <summary>GDI+'s <c>System.Drawing.Drawing2D.DashCap</c>. Accepted by <see cref="Pen.SetLineCap"/> for imported code; dashes end as the backend ends them.</summary>
public enum DashCap {
  /// <summary>Flat.</summary>
  Flat = 0,
  /// <summary>Round.</summary>
  Round = 2,
  /// <summary>Triangle.</summary>
  Triangle = 3,
}

/// <summary>GDI+'s <c>System.Drawing.Drawing2D.LineCap</c>. Kept on a <see cref="Pen"/> for imported code; lines end as the backend ends them.</summary>
public enum LineCap {
  /// <summary>Flat.</summary>
  Flat = 0,
  /// <summary>Square.</summary>
  Square = 1,
  /// <summary>Round.</summary>
  Round = 2,
  /// <summary>Triangle.</summary>
  Triangle = 3,
  /// <summary>No anchor.</summary>
  NoAnchor = 0x10,
  /// <summary>Square anchor.</summary>
  SquareAnchor = 0x11,
  /// <summary>Round anchor.</summary>
  RoundAnchor = 0x12,
  /// <summary>Diamond anchor.</summary>
  DiamondAnchor = 0x13,
  /// <summary>Arrow anchor.</summary>
  ArrowAnchor = 0x14,
  /// <summary>The anchor bits.</summary>
  AnchorMask = 0xF0,
  /// <summary>A custom cap.</summary>
  Custom = 0xFF,
}

/// <summary>GDI+'s <c>System.Drawing.Drawing2D.LineJoin</c>. It counts in <see cref="GraphicsPath.Widen(Pen)"/>; drawn corners join as the backend joins them.</summary>
public enum LineJoin {
  /// <summary>Mitred.</summary>
  Miter = 0,
  /// <summary>Bevelled.</summary>
  Bevel = 1,
  /// <summary>Rounded.</summary>
  Round = 2,
  /// <summary>Mitred, clipped.</summary>
  MiterClipped = 3,
}

/// <summary>GDI+'s <c>System.Drawing.Drawing2D.PenType</c>: the kind of brush a <see cref="Pen"/> was made from.</summary>
public enum PenType {
  /// <summary>A solid colour.</summary>
  SolidColor = 0,
  /// <summary>A hatch.</summary>
  HatchFill = 1,
  /// <summary>A texture.</summary>
  TextureFill = 2,
  /// <summary>A path gradient.</summary>
  PathGradient = 3,
  /// <summary>A linear gradient.</summary>
  LinearGradient = 4,
}

/// <summary>GDI+'s <c>System.Drawing.Drawing2D.PenAlignment</c>. It counts in <see cref="GraphicsPath.Widen(Pen)"/>; drawn strokes are centred on the line.</summary>
public enum PenAlignment {
  /// <summary>Centred on the line.</summary>
  Center = 0,
  /// <summary>Inside the shape.</summary>
  Inset = 1,
  /// <summary>Outside the shape.</summary>
  Outset = 2,
  /// <summary>Left of the line.</summary>
  Left = 3,
  /// <summary>Right of the line.</summary>
  Right = 4,
}

/// <summary>GDI+'s <c>System.Drawing.Drawing2D.WarpMode</c>: how <see cref="GraphicsPath"/> fills the quadrilateral.</summary>
public enum WarpMode {
  /// <summary>In perspective: straight lines stay straight.</summary>
  Perspective = 0,
  /// <summary>Evenly along each edge: lines at an angle bend.</summary>
  Bilinear = 1,
}

/// <summary>GDI+'s <c>System.Drawing.Drawing2D.QualityMode</c>: the values its quality enumerations share.</summary>
public enum QualityMode {
  /// <summary>No valid mode.</summary>
  Invalid = -1,
  /// <summary>The default.</summary>
  Default = 0,
  /// <summary>Fast.</summary>
  Low = 1,
  /// <summary>Good.</summary>
  High = 2,
}

/// <summary>GDI+'s <c>System.Drawing.Drawing2D.FlushIntention</c>: whether <see cref="Graphics.Flush(FlushIntention)"/> waits; nothing is buffered here, so there is nothing to wait for.</summary>
public enum FlushIntention {
  /// <summary>Starts drawing what is buffered.</summary>
  Flush = 0,
  /// <summary>Waits until it is drawn.</summary>
  Sync = 1,
}

/// <summary>GDI+'s <c>System.Drawing.StringAlignment</c>: where text sits along one axis of its layout rectangle.</summary>
public enum StringAlignment {
  /// <summary>At the start: left or top.</summary>
  Near = 0,
  /// <summary>Centred.</summary>
  Center = 1,
  /// <summary>At the end: right or bottom.</summary>
  Far = 2,
}

/// <summary>GDI+'s <c>System.Drawing.StringTrimming</c>: how text that does not fit is cut.</summary>
public enum StringTrimming {
  /// <summary>Not trimmed (clipped).</summary>
  None = 0,
  /// <summary>At a character (clipped here).</summary>
  Character = 1,
  /// <summary>At a word (clipped here).</summary>
  Word = 2,
  /// <summary>With an ellipsis.</summary>
  EllipsisCharacter = 3,
  /// <summary>With an ellipsis after a word (an ellipsis after a character here).</summary>
  EllipsisWord = 4,
  /// <summary>With an ellipsis in the middle (at the end here).</summary>
  EllipsisPath = 5,
}

/// <summary>GDI+'s <c>System.Drawing.StringFormatFlags</c>. <see cref="NoWrap"/> keeps text on one line; the others are kept for imported code.</summary>
[Flags]
public enum StringFormatFlags {
  /// <summary>Right to left.</summary>
  DirectionRightToLeft = 0x1,
  /// <summary>Vertical text.</summary>
  DirectionVertical = 0x2,
  /// <summary>Glyphs may overhang the box.</summary>
  FitBlackBox = 0x4,
  /// <summary>Control characters are shown.</summary>
  DisplayFormatControl = 0x20,
  /// <summary>No font fallback.</summary>
  NoFontFallback = 0x400,
  /// <summary>Trailing spaces are measured.</summary>
  MeasureTrailingSpaces = 0x800,
  /// <summary>No wrapping at the box's width.</summary>
  NoWrap = 0x1000,
  /// <summary>Only whole lines.</summary>
  LineLimit = 0x2000,
  /// <summary>Not clipped to the box.</summary>
  NoClip = 0x4000,
}

/// <summary>GDI+'s <c>System.Drawing.Text.HotkeyPrefix</c>: what an ampersand in drawn text does.</summary>
public enum HotkeyPrefix {
  /// <summary>Drawn as it is.</summary>
  None = 0,
  /// <summary>Marks the next character as the hotkey; the ampersand is not drawn.</summary>
  Show = 1,
  /// <summary>Not drawn.</summary>
  Hide = 2,
}

/// <summary>WinForms' <c>System.Windows.Forms.ButtonState</c>: how <see cref="ControlPaint"/> draws a button, check box or radio button.</summary>
[Flags]
public enum ButtonState {
  /// <summary>Raised and enabled.</summary>
  Normal = 0,
  /// <summary>Greyed out.</summary>
  Inactive = 0x100,
  /// <summary>Pressed.</summary>
  Pushed = 0x200,
  /// <summary>Checked.</summary>
  Checked = 0x400,
  /// <summary>Flat.</summary>
  Flat = 0x4000,
  /// <summary>Every flag.</summary>
  All = Flat | Checked | Pushed | Inactive,
}

/// <summary>WinForms' <c>System.Windows.Forms.CaptionButton</c>: the window caption button <c>ControlPaint.DrawCaptionButton</c> draws.</summary>
public enum CaptionButton {
  /// <summary>Close.</summary>
  Close = 0,
  /// <summary>Minimize.</summary>
  Minimize = 1,
  /// <summary>Maximize.</summary>
  Maximize = 2,
  /// <summary>Restore.</summary>
  Restore = 3,
  /// <summary>Help.</summary>
  Help = 4,
}

/// <summary>WinForms' <c>System.Windows.Forms.MenuGlyph</c>: the menu glyph <c>ControlPaint.DrawMenuGlyph</c> draws.</summary>
public enum MenuGlyph {
  /// <summary>The submenu arrow.</summary>
  Arrow = 0,
  /// <summary>The check mark.</summary>
  Checkmark = 1,
  /// <summary>The bullet.</summary>
  Bullet = 2,
  /// <summary>The smallest value.</summary>
  Min = Arrow,
  /// <summary>The largest value.</summary>
  Max = Bullet,
}

/// <summary>WinForms' <c>System.Windows.Forms.ScrollButton</c>: the scroll arrow button <c>ControlPaint.DrawScrollButton</c> draws.</summary>
public enum ScrollButton {
  /// <summary>Points up.</summary>
  Up = 0,
  /// <summary>Points down.</summary>
  Down = 1,
  /// <summary>Points left.</summary>
  Left = 2,
  /// <summary>Points right.</summary>
  Right = 3,
  /// <summary>The smallest value.</summary>
  Min = Up,
  /// <summary>The largest value.</summary>
  Max = Right,
}

/// <summary>WinForms' <c>System.Windows.Forms.ButtonBorderStyle</c>: the line <c>ControlPaint.DrawBorder</c> draws.</summary>
public enum ButtonBorderStyle {
  /// <summary>No border.</summary>
  None = 0,
  /// <summary>Dotted.</summary>
  Dotted = 1,
  /// <summary>Dashed.</summary>
  Dashed = 2,
  /// <summary>Solid.</summary>
  Solid = 3,
  /// <summary>Sunken: dark top and left, light bottom and right.</summary>
  Inset = 4,
  /// <summary>Raised: light top and left, dark bottom and right.</summary>
  Outset = 5,
}

/// <summary>WinForms' <c>System.Windows.Forms.Border3DSide</c>: the sides <c>ControlPaint.DrawBorder3D</c> draws, with Win32's <c>BF_</c> values.</summary>
[Flags]
public enum Border3DSide {
  /// <summary>The left side.</summary>
  Left = 0x1,
  /// <summary>The top side.</summary>
  Top = 0x2,
  /// <summary>The right side.</summary>
  Right = 0x4,
  /// <summary>The bottom side.</summary>
  Bottom = 0x8,
  /// <summary>The inside, filled in the control colour.</summary>
  Middle = 0x800,
  /// <summary>Every side and the inside.</summary>
  All = Left | Top | Right | Bottom | Middle,
}

/// <summary>GDI+'s <c>System.Drawing.GraphicsUnit</c>. Kept for imported code; NativeForms draws in pixels.</summary>
public enum GraphicsUnit {
  /// <summary>World units.</summary>
  World = 0,
  /// <summary>The display's unit.</summary>
  Display = 1,
  /// <summary>Pixels.</summary>
  Pixel = 2,
  /// <summary>Points (1/72 inch).</summary>
  Point = 3,
  /// <summary>Inches.</summary>
  Inch = 4,
  /// <summary>Document units (1/300 inch).</summary>
  Document = 5,
  /// <summary>Millimetres.</summary>
  Millimeter = 6,
}
